using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Orbit.Api.Data;

namespace Orbit.Api.Providers.News;

/// <summary>
/// Feed thumbnails are often 140–240px. For the stories people actually see first, this
/// reads the publisher's own Open Graph image (the one they choose for sharing) from the
/// article page head. Only the top of the ranking is visited, a few at a time.
/// </summary>
public sealed partial class LeadImageFinder(OrbitDb db, IHttpClientFactory httpFactory, TimeProvider clock, ILogger<LeadImageFinder> log)
{
    private const int StoriesPerCycle = 40;

    public async Task FillAsync(CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddHours(-48);
        var stories = await db.Stories
            .Where(s => s.LastReportAt > since && s.MeetsFloor && !s.IsNoise)
            .OrderByDescending(s => s.Score).Take(StoriesPerCycle).ToListAsync(ct);
        var needing = stories.Where(s => s.ImageUrl is null || LooksSmall(s.ImageUrl)).ToList();
        if (needing.Count == 0) return;

        var ids = needing.Select(s => s.Id).ToList();
        var articles = (await db.Articles.AsNoTracking().Where(a => ids.Contains(a.StoryId!)).ToListAsync(ct))
            .GroupBy(a => a.StoryId!).ToDictionary(g => g.Key, g => g.ToList());
        await Parallel.ForEachAsync(needing, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (story, token) =>
        {
            if (!articles.TryGetValue(story.Id, out var arts)) return;
            if (await FindAsync(arts, token) is { } found) { story.ImageUrl = found.Url; story.ImageSourceId = found.SourceId; }
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// The best lead image for a set of reports: a larger rendition of a feed image where the
    /// CDN allows it, else the publisher's own Open Graph image from the most credible report.
    /// </summary>
    public async Task<(string Url, string SourceId)?> FindAsync(IEnumerable<Article> reports, CancellationToken ct)
    {
        var http = httpFactory.CreateClient("pages");
        foreach (var a in reports.OrderBy(a => Orbit.Core.News.SourceCatalog.Find(a.SourceId)?.Tier ?? 3).Take(3))
        {
            if (Upgrade(a.ImageUrl) is { } upgraded) return (upgraded, a.SourceId);
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(10));
                using var res = await http.GetAsync(a.Url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                if (!res.IsSuccessStatusCode) continue;
                // The <head> is enough; don't download whole articles.
                await using var stream = await res.Content.ReadAsStreamAsync(cts.Token);
                var buffer = new char[96 * 1024];
                using var reader = new StreamReader(stream);
                var read = await reader.ReadBlockAsync(buffer, cts.Token);
                var head = new string(buffer, 0, read);
                var m = OgRx().Match(head);
                if (!m.Success) m = OgRevRx().Match(head);
                if (m.Success && Uri.TryCreate(System.Net.WebUtility.HtmlDecode(m.Groups["u"].Value), UriKind.Absolute, out var u) && u.Scheme == "https")
                    return (FeedReader.SizeImage(u.ToString())!, a.SourceId);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
            {
                log.LogDebug("og:image fetch failed for {Url}: {Error}", a.Url, ex.Message);
            }
        }
        return null;
    }

    internal static bool LooksSmall(string url) =>
        url.Contains("/240/") || url.Contains("width=140") || url.Contains("/144/") || url.Contains("w=150") || url.Contains("-150x");

    /// <summary>Some CDNs encode the size in the path; ask for a larger rendition directly.</summary>
    private static string? Upgrade(string? url)
    {
        if (url is null) return null;
        if (url.Contains("ichef.bbci.co.uk") && url.Contains("/240/")) return url.Replace("/240/", "/976/");
        return null;
    }

    [GeneratedRegex("""<meta[^>]+(?:property|name)=["'](?:og:image|twitter:image)(?::src)?["'][^>]+content=["'](?<u>[^"']+)["']""", RegexOptions.IgnoreCase)]
    private static partial Regex OgRx();
    [GeneratedRegex("""<meta[^>]+content=["'](?<u>[^"']+)["'][^>]+(?:property|name)=["'](?:og:image|twitter:image)["']""", RegexOptions.IgnoreCase)]
    private static partial Regex OgRevRx();
}
