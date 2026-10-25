using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Orbit.Api.Data;
using Orbit.Api.Providers.News;
using Orbit.Core.News;

namespace Orbit.Api.Jobs;

/// <summary>
/// Fetches the feeds of the given categories and stores new articles: URL canonicalisation,
/// de-duplication, date sanity and feed-health bookkeeping. Shared by the news and the
/// internet-culture pipelines so both treat publishers identically.
/// </summary>
public sealed class ArticleIngestor(OrbitDb db, IHttpClientFactory httpFactory, ILogger<ArticleIngestor> log)
{
    public async Task<(int Fetched, List<Article> Fresh, int FeedErrors)> IngestAsync(
        IReadOnlyCollection<NewsCategory> categories, int maxAgeHours, DateTimeOffset now, CancellationToken ct,
        Func<string, bool>? skipTitle = null)
    {
        var (items, errors) = await FetchAllAsync(categories, now, ct);
        if (skipTitle is not null) items = items.Where(i => !skipTitle(i.Item.Title)).ToList();
        var fresh = await StoreAsync(items, maxAgeHours, now, ct);
        return (items.Count, fresh, errors);
    }

    // ── 1. Fetch ────────────────────────────────────────────────────────────

    public sealed record Fetched(NewsSource Source, SourceFeed Feed, FeedItem Item);

    private async Task<(List<Fetched> Items, int Errors)> FetchAllAsync(IReadOnlyCollection<NewsCategory> categories, DateTimeOffset now, CancellationToken ct)
    {
        var http = httpFactory.CreateClient("feeds");
        var bag = new ConcurrentBag<Fetched>();
        var statuses = new ConcurrentDictionary<string, FeedStatus>();
        var feeds = SourceCatalog.All.SelectMany(s => s.Feeds.Where(f => categories.Contains(f.Category)).Select(f => (Source: s, Feed: f))).ToList();

        await Parallel.ForEachAsync(feeds, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct }, async (pair, token) =>
        {
            var status = new FeedStatus { Url = pair.Feed.Url, SourceId = pair.Source.Id };
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
                cts.CancelAfter(TimeSpan.FromSeconds(25));
                var xml = await http.GetStringAsync(pair.Feed.Url, cts.Token);
                var parsed = FeedReader.Parse(xml);
                foreach (var item in parsed) bag.Add(new Fetched(pair.Source, pair.Feed, item));
                status.LastSuccessAt = now;
                status.LastItemCount = parsed.Count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
            {
                status.LastErrorAt = now;
                status.LastError = ex.GetType().Name + ": " + Truncate(ex.Message, 200);
                log.LogWarning("Feed {Url} failed: {Error}", pair.Feed.Url, status.LastError);
            }
            statuses[pair.Feed.Url] = status;
        });

        var existing = await db.FeedStatuses.ToDictionaryAsync(f => f.Url, ct);
        foreach (var s in statuses.Values)
        {
            if (!existing.TryGetValue(s.Url, out var row)) { db.FeedStatuses.Add(s); continue; }
            if (s.LastSuccessAt is not null) { row.LastSuccessAt = s.LastSuccessAt; row.LastItemCount = s.LastItemCount; }
            if (s.LastErrorAt is not null) { row.LastErrorAt = s.LastErrorAt; row.LastError = s.LastError; }
        }
        await db.SaveChangesAsync(ct);
        return (bag.ToList(), statuses.Values.Count(s => s.LastErrorAt is not null));
    }

    // ── 2. Store ────────────────────────────────────────────────────────────

    private async Task<List<Article>> StoreAsync(List<Fetched> items, int maxAgeHours, DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = now.AddHours(-maxAgeHours);
        var candidates = new Dictionary<string, Article>();
        foreach (var f in items)
        {
            var published = f.Item.PublishedAt ?? f.Item.UpdatedAt;
            // Undated items can't be placed in time honestly; skip them.
            if (published is null || published < cutoff) continue;
            if (published > now.AddMinutes(30)) published = now; // clock-skewed feeds
            if (IsBoilerplate(f.Item.Title)) continue;

            var url = FeedReader.Canonical(f.Item.Url);
            var id = FeedReader.IdFor(url);
            if (candidates.ContainsKey(id)) continue; // same URL in two of a publisher's feeds
            candidates[id] = new Article
            {
                Id = id,
                SourceId = f.Source.Id,
                Category = f.Feed.Category,
                Url = url,
                Title = f.Item.Title,
                Excerpt = f.Item.Excerpt,
                ImageUrl = SafeImage(f.Item.ImageUrl),
                FeedTopic = f.Feed.DefaultTopic,
                PublishedAt = published.Value,
                UpdatedAt = f.Item.UpdatedAt is { } u && u > published.Value.AddMinutes(5) ? u : null,
                FetchedAt = now,
            };
        }

        var ids = candidates.Keys.ToList();
        var known = await db.Articles.Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        var fresh = new List<Article>();
        foreach (var (id, a) in candidates)
        {
            if (known.TryGetValue(id, out var row))
            {
                // Track publisher updates without treating them as new reports.
                if (a.UpdatedAt is { } upd && (row.UpdatedAt is null || upd > row.UpdatedAt)) row.UpdatedAt = upd;
                if (row.ImageUrl is null && a.ImageUrl is not null) row.ImageUrl = a.ImageUrl;
                continue;
            }
            // Same headline from the same publisher under a different URL is a duplicate, not corroboration.
            fresh.Add(a);
        }

        var titleKeys = fresh.Select(a => a.SourceId + "|" + a.Title).ToList();
        var since = now.AddHours(-maxAgeHours);
        var dupes = await db.Articles.Where(a => a.PublishedAt > since && titleKeys.Contains(a.SourceId + "|" + a.Title))
            .Select(a => a.SourceId + "|" + a.Title).ToListAsync(ct);
        var dupeSet = dupes.ToHashSet();
        fresh = fresh.Where(a => !dupeSet.Contains(a.SourceId + "|" + a.Title)).ToList();

        db.Articles.AddRange(fresh);
        await db.SaveChangesAsync(ct);
        return fresh;
    }

    private static bool IsBoilerplate(string title)
    {
        var t = title.ToLowerInvariant();
        return t.StartsWith("quiz:") || t.StartsWith("crossword") || t.Contains("newsletter") || t.StartsWith("the morning:") ||
               t.StartsWith("wordle") || t.StartsWith("letters:") || t.Contains("horoscope") || t.StartsWith("photos:");
    }

    private static string? SafeImage(string? url) =>
        url is not null && Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http")
            ? FeedReader.SizeImage(u.ToString().Replace("http://", "https://"))
            : null;

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n];
}
