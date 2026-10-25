using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Orbit.Api.Jobs;
using Orbit.Api.Services;
using Orbit.Core.Editorial;
using Orbit.Core.Entertainment;
using Orbit.Core.News;

namespace Orbit.Api.Endpoints;

public sealed class AdminOptions
{
    /// <summary>Shared secret for POST /api/admin/refresh. Empty disables the endpoint.</summary>
    public string? RefreshKey { get; set; }
}

public static class Api
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(60);

    public static void MapOrbitApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/briefing", (string? depth, string? interests, string? suppress, string? canada, string? culture, ReadService read, IMemoryCache cache, HttpContext http, CancellationToken ct) =>
        {
            var prefs = Prefs(interests, suppress, canada);
            var deep = depth == "deep";
            var withCulture = culture is not ("0" or "false");
            return Cached(http, cache, $"briefing:{deep}:{withCulture}:{Key(prefs)}", () => read.BriefingAsync(deep, prefs, withCulture, ct));
        });

        api.MapGet("/trends", (ReadService read, IMemoryCache cache, HttpContext http, CancellationToken ct) =>
            Cached(http, cache, "trends", () => read.TrendsAsync(ct)));

        api.MapGet("/trends/{id}", async (string id, ReadService read, IMemoryCache cache, HttpContext http, CancellationToken ct) =>
        {
            if (id.Length is < 4 or > 16 || !id.All(char.IsLetterOrDigit)) return Results.NotFound();
            var detail = await cache.GetOrCreateAsync($"trend:{id}", e => { e.AbsoluteExpirationRelativeToNow = CacheFor; return read.TrendAsync(id, ct); });
            if (detail is null) return Results.NotFound(new { error = "This trend is no longer in ORBIT." });
            SetCacheHeaders(http);
            return Results.Ok(detail);
        });

        api.MapGet("/stories", (string category, string? topic, string? interests, string? suppress, string? canada, int? page, int? pageSize,
            ReadService read, IMemoryCache cache, HttpContext http, CancellationToken ct) =>
        {
            if (!TryCategory(category, out var cat)) return Task.FromResult(Results.BadRequest(new { error = "category must be 'world' or 'tech'" }));
            if (topic is not null && !Topics.IsValid(topic)) return Task.FromResult(Results.BadRequest(new { error = "unknown topic" }));
            var p = Math.Max(1, page ?? 1);
            var size = Math.Clamp(pageSize ?? 30, 5, 60);
            var prefs = Prefs(interests, suppress, canada);
            return Cached(http, cache, $"stories:{cat}:{topic}:{p}:{size}:{Key(prefs)}", () => read.FeedAsync(cat, topic, prefs, p, size, ct));
        });

        api.MapGet("/stories/{id}", async (string id, ReadService read, IMemoryCache cache, HttpContext http, CancellationToken ct) =>
        {
            if (id.Length is < 4 or > 16 || !id.All(char.IsLetterOrDigit)) return Results.NotFound();
            var detail = await cache.GetOrCreateAsync($"story:{id}", e => { e.AbsoluteExpirationRelativeToNow = CacheFor; return read.StoryAsync(id, ct); });
            if (detail is null) return Results.NotFound(new { error = "This story is no longer in ORBIT's window." });
            SetCacheHeaders(http);
            return Results.Ok(detail);
        });

        api.MapGet("/titles", (string kind, ReadService read, IMemoryCache cache, HttpContext http, CancellationToken ct) =>
        {
            TitleKind? k = kind switch { "movie" => TitleKind.Movie, "tv" => TitleKind.Tv, _ => null };
            if (k is null) return Task.FromResult(Results.BadRequest(new { error = "kind must be 'movie' or 'tv'" }));
            return Cached(http, cache, $"titles:{k}", () => read.TitlesAsync(k.Value, ct));
        });

        api.MapGet("/titles/{id}", async (string id, ReadService read, IMemoryCache cache, HttpContext http, CancellationToken ct) =>
        {
            if (id.Length > 32 || !id.All(c => char.IsLetterOrDigit(c) || c == '-')) return Results.NotFound();
            var detail = await cache.GetOrCreateAsync($"title:{id}", e => { e.AbsoluteExpirationRelativeToNow = CacheFor; return read.TitleAsync(id, ct); });
            if (detail is null) return Results.NotFound(new { error = "Title not found." });
            SetCacheHeaders(http);
            return Results.Ok(detail);
        });

        api.MapGet("/search", async (string? q, string? type, ReadService read, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(q)) return Results.Ok(new { query = "", hits = Array.Empty<object>() });
            if (q.Length > 100) return Results.BadRequest(new { error = "query too long" });
            if (type is not (null or "all" or "world" or "tech" or "movie" or "tv" or "culture")) return Results.BadRequest(new { error = "unknown type" });
            return Results.Ok(await read.SearchAsync(q, type, ct));
        });

        api.MapGet("/topics", () => Topics.All.Select(t => new { t.Key, t.Label, Category = t.Category.ToString().ToLowerInvariant() }));

        api.MapGet("/methodology", (IOptions<EditorialOptions> o, ReadService read) => new
        {
            editorial = o.Value,
            culture = read.Coverage(),
            sources = SourceCatalog.All.Select(s => new { s.Id, s.Name, s.Homepage, s.Tier, s.Region, feeds = s.Feeds.Count }),
            topics = Topics.All.Select(t => new { t.Key, t.Label, Category = t.Category.ToString().ToLowerInvariant() }),
        });

        api.MapGet("/status", async (ReadService read, IngestionCoordinator coordinator, CancellationToken ct) =>
            Results.Ok(await read.SystemAsync(coordinator, ct)));

        // Wakes the service and runs whatever is stale (or a named job). Called by the scheduled
        // GitHub Action; returns immediately so the caller doesn't hold a connection open.
        api.MapPost("/admin/refresh", (string? job, HttpContext http, IOptions<AdminOptions> admin, IngestionCoordinator coordinator,
            IngestionWorker worker, IHostApplicationLifetime life) =>
        {
            var key = admin.Value.RefreshKey;
            var given = http.Request.Headers["X-Orbit-Key"].ToString();
            if (string.IsNullOrEmpty(key) || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(key)))
                return Results.Unauthorized();
            _ = Task.Run(async () =>
            {
                if (job is not null && IngestionCoordinator.Jobs.Contains(job))
                    await coordinator.RunAsync(job, life.ApplicationStopping);
                else
                    await worker.RunIfStaleAsync(life.ApplicationStopping);
            });
            return Results.Accepted(value: new { started = job ?? "stale" });
        });
    }

    private static async Task<IResult> Cached<T>(HttpContext http, IMemoryCache cache, string key, Func<Task<T>> factory)
    {
        var value = await cache.GetOrCreateAsync(key, e => { e.AbsoluteExpirationRelativeToNow = CacheFor; return factory(); });
        SetCacheHeaders(http);
        return Results.Ok(value);
    }

    private static void SetCacheHeaders(HttpContext http) =>
        http.Response.Headers.CacheControl = "public, max-age=60, stale-while-revalidate=600";

    private static bool TryCategory(string s, out NewsCategory c)
    {
        c = s == "tech" ? NewsCategory.Tech : NewsCategory.World;
        return s is "world" or "tech";
    }

    private static ReaderPreferences Prefs(string? interests, string? suppress, string? canada)
    {
        static HashSet<string> Parse(string? csv) => (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(Topics.IsValid).Take(25).ToHashSet();
        return new ReaderPreferences(Parse(interests), Parse(suppress), canada is not ("0" or "false"));
    }

    private static string Key(ReaderPreferences p) =>
        string.Join(',', p.Interests.Order()) + "|" + string.Join(',', p.Suppressed.Order()) + "|" + p.CanadaFocus;
}
