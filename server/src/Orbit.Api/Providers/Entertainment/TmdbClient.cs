using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Orbit.Api.Data;

namespace Orbit.Api.Providers.Entertainment;

public sealed class TmdbOptions
{
    /// <summary>A v3 API key or a v4 read access token (starts with "eyJ").</summary>
    public string? ApiKey { get; set; }
    /// <summary>Regions whose availability is stored; readers choose one in Settings.</summary>
    public string[] Regions { get; set; } = ["CA", "US", "GB", "AU", "IN"];
}

public sealed record TmdbDetails(
    string? Overview, string? PosterUrl, string? BackdropUrl, double? VoteAverage, int? VoteCount,
    long? Revenue, int? Runtime, IReadOnlyList<string> Genres, Dictionary<string, List<WatchProvider>> Providers);

/// <summary>
/// Optional enrichment. When a TMDB key is configured ORBIT uses it for high-resolution
/// artwork, TMDB audience ratings, and JustWatch-sourced streaming availability for the
/// configured region. Without a key everything else still works and availability is
/// shown as "not verified" rather than guessed.
/// </summary>
public sealed class TmdbClient(HttpClient http, IOptions<TmdbOptions> options, ILogger<TmdbClient> log)
{
    private readonly TmdbOptions _o = options.Value;
    public bool Configured => !string.IsNullOrWhiteSpace(_o.ApiKey);

    public async Task<TmdbDetails?> DetailsAsync(bool movie, int id, CancellationToken ct)
    {
        if (!Configured) return null;
        var kind = movie ? "movie" : "tv";
        var url = $"https://api.themoviedb.org/3/{kind}/{id}?append_to_response=watch/providers&language=en-US";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (_o.ApiKey!.StartsWith("eyJ", StringComparison.Ordinal))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _o.ApiKey);
        else
            req.RequestUri = new Uri(url + "&api_key=" + Uri.EscapeDataString(_o.ApiKey));

        try
        {
            using var res = await http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) { log.LogWarning("TMDB {Kind}/{Id}: {Status}", kind, id, res.StatusCode); return null; }
            using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var r = doc.RootElement;
            string? Str(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

            var providers = new Dictionary<string, List<WatchProvider>>();
            if (r.TryGetProperty("watch/providers", out var wp) && wp.TryGetProperty("results", out var results))
            {
                foreach (var code in _o.Regions)
                {
                    if (!results.TryGetProperty(code, out var region)) { providers[code] = []; continue; }
                    var list = new List<WatchProvider>();
                    foreach (var (type, label) in new[] { ("flatrate", "Stream"), ("free", "Free"), ("ads", "With ads"), ("rent", "Rent"), ("buy", "Buy") })
                    {
                        if (!region.TryGetProperty(type, out var arr)) continue;
                        foreach (var p in arr.EnumerateArray())
                        {
                            var name = Str(p, "provider_name");
                            if (name is null || list.Any(x => x.Name == name)) continue;
                            var logo = Str(p, "logo_path");
                            list.Add(new WatchProvider(name, label, logo is null ? null : "https://image.tmdb.org/t/p/w92" + logo));
                        }
                    }
                    providers[code] = list;
                }
            }

            var poster = Str(r, "poster_path");
            var backdrop = Str(r, "backdrop_path");
            int? runtime = r.TryGetProperty("runtime", out var rt) && rt.ValueKind == JsonValueKind.Number ? rt.GetInt32() : null;
            return new TmdbDetails(
                Str(r, "overview"),
                poster is null ? null : "https://image.tmdb.org/t/p/w780" + poster,
                backdrop is null ? null : "https://image.tmdb.org/t/p/w1280" + backdrop,
                r.TryGetProperty("vote_average", out var va) && va.ValueKind == JsonValueKind.Number ? va.GetDouble() : null,
                r.TryGetProperty("vote_count", out var vc) && vc.ValueKind == JsonValueKind.Number ? vc.GetInt32() : null,
                r.TryGetProperty("revenue", out var rev) && rev.ValueKind == JsonValueKind.Number && rev.GetInt64() > 0 ? rev.GetInt64() : null,
                runtime,
                r.TryGetProperty("genres", out var g) ? g.EnumerateArray().Select(x => Str(x, "name") ?? "").Where(x => x != "").ToList() : [],
                providers);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            log.LogWarning("TMDB {Kind}/{Id} failed: {Error}", kind, id, ex.Message);
            return null;
        }
    }
}
