using System.Net;
using System.Text.Json;

namespace Orbit.Api.Providers.Entertainment;

public sealed record TvmazeShow(
    int Id, string Name, string Url, string? Type, string? Language, List<string> Genres, string? Status,
    int? Runtime, int? AverageRuntime, DateOnly? Premiered, DateOnly? Ended, double? Rating, int Weight,
    string? Network, string? NetworkCountry, string? WebChannel, string? Summary, string? ImageMedium,
    string? ImageOriginal, string? Imdb, int? TheTvdb);

public sealed record TvmazeEpisode(int Season, int? Number, DateOnly? Airdate, double? Rating, string? Type);

/// <summary>TVmaze (CC BY-SA, credited in the UI). Rate limit is 20 calls / 10 s per IP; 429s are retried.</summary>
public sealed class TvmazeClient(HttpClient http, ILogger<TvmazeClient> log)
{
    private static readonly SemaphoreSlim Gate = new(4, 4);

    private async Task<JsonDocument?> GetAsync(string path, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                using var res = await http.GetAsync("https://api.tvmaze.com" + path, ct);
                if (res.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2 + attempt * 2), ct);
                    continue;
                }
                if (res.StatusCode == HttpStatusCode.NotFound) return null;
                res.EnsureSuccessStatusCode();
                return await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            }
            log.LogWarning("TVmaze kept rate-limiting {Path}", path);
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>Shows with an episode on <paramref name="date"/>. Null country = streaming (web) schedule worldwide.</summary>
    public async Task<IReadOnlyList<TvmazeShow>> ScheduleAsync(DateOnly date, string? country, bool web, CancellationToken ct)
    {
        var path = web
            ? $"/schedule/web?date={date:yyyy-MM-dd}" + (country is null ? "" : $"&country={country}")
            : $"/schedule?date={date:yyyy-MM-dd}&country={country}";
        using var doc = await GetAsync(path, ct);
        if (doc is null) return [];
        var list = new List<TvmazeShow>();
        foreach (var ep in doc.RootElement.EnumerateArray())
        {
            var show = ep.TryGetProperty("_embedded", out var emb) ? emb.GetProperty("show") : ep.TryGetProperty("show", out var s) ? s : default;
            if (show.ValueKind == JsonValueKind.Object) list.Add(ParseShow(show));
        }
        return list;
    }

    public async Task<(TvmazeShow Show, List<TvmazeEpisode> Episodes, string? Background)?> ShowAsync(int id, CancellationToken ct)
    {
        using var doc = await GetAsync($"/shows/{id}?embed[]=episodes&embed[]=images", ct);
        if (doc is null) return null;
        var root = doc.RootElement;
        var show = ParseShow(root);
        var episodes = new List<TvmazeEpisode>();
        string? background = null;
        if (root.TryGetProperty("_embedded", out var emb))
        {
            if (emb.TryGetProperty("episodes", out var eps))
                foreach (var e in eps.EnumerateArray())
                    episodes.Add(new TvmazeEpisode(
                        e.GetProperty("season").GetInt32(),
                        e.TryGetProperty("number", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt32() : null,
                        Date(e, "airdate"),
                        e.TryGetProperty("rating", out var r) && r.TryGetProperty("average", out var avg) && avg.ValueKind == JsonValueKind.Number ? avg.GetDouble() : null,
                        Str(e, "type")));
            if (emb.TryGetProperty("images", out var imgs))
            {
                // Prefer the main landscape background, then any background, at its largest rendition.
                var bg = imgs.EnumerateArray()
                    .Where(i => Str(i, "type") == "background")
                    .OrderByDescending(i => i.TryGetProperty("main", out var m) && m.GetBoolean())
                    .FirstOrDefault();
                if (bg.ValueKind == JsonValueKind.Object && bg.TryGetProperty("resolutions", out var res))
                    background = res.TryGetProperty("original", out var o) ? Str(o, "url") : null;
            }
        }
        return (show, episodes, background);
    }

    private static TvmazeShow ParseShow(JsonElement s)
    {
        string? network = null, country = null, web = null;
        if (s.TryGetProperty("network", out var net) && net.ValueKind == JsonValueKind.Object)
        {
            network = Str(net, "name");
            if (net.TryGetProperty("country", out var c) && c.ValueKind == JsonValueKind.Object) country = Str(c, "code");
        }
        if (s.TryGetProperty("webChannel", out var wc) && wc.ValueKind == JsonValueKind.Object) web = Str(wc, "name");
        string? med = null, orig = null;
        if (s.TryGetProperty("image", out var img) && img.ValueKind == JsonValueKind.Object) { med = Str(img, "medium"); orig = Str(img, "original"); }
        string? imdb = null; int? tvdb = null;
        if (s.TryGetProperty("externals", out var ext) && ext.ValueKind == JsonValueKind.Object)
        {
            imdb = Str(ext, "imdb");
            tvdb = ext.TryGetProperty("thetvdb", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetInt32() : null;
        }
        return new TvmazeShow(
            s.GetProperty("id").GetInt32(), Str(s, "name") ?? "", Str(s, "url") ?? "", Str(s, "type"), Str(s, "language"),
            s.TryGetProperty("genres", out var g) ? g.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x != "").ToList() : [],
            Str(s, "status"),
            Int(s, "runtime"), Int(s, "averageRuntime"), Date(s, "premiered"), Date(s, "ended"),
            s.TryGetProperty("rating", out var r) && r.TryGetProperty("average", out var a) && a.ValueKind == JsonValueKind.Number ? a.GetDouble() : null,
            Int(s, "weight") ?? 0, network, country, web, Str(s, "summary"), med, orig, imdb, tvdb);
    }

    private static string? Str(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static int? Int(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
    private static DateOnly? Date(JsonElement e, string p) => Str(e, p) is { Length: 10 } d && DateOnly.TryParse(d, out var x) ? x : null;
}
