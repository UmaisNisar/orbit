using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Extensions.Options;
using Orbit.Core;

namespace Orbit.Api.Providers.Culture;

/// <summary>
/// A trend as one platform reports it. Matching against ORBIT's trends happens later,
/// on <see cref="Title"/> and <see cref="Context"/>; nothing here is treated as a trend
/// on its own.
/// </summary>
public sealed record RawSignal(
    string Platform,
    string Title,
    string Context,
    string Label,
    string Detail,
    bool Rising,
    string? Url,
    IReadOnlyList<int>? Series = null,
    bool IsHashtag = false);

public interface ITrendSignalSource
{
    string Platform { get; }
    bool Configured { get; }
    Task<IReadOnlyList<RawSignal>> FetchAsync(CancellationToken ct);
}

/// <summary>
/// Bluesky's public AppView publishes trending topics (no account needed) with a post count,
/// a lifecycle status and the time it started. Status "hot" or "spiking" counts as rising.
/// </summary>
public sealed class BlueskyTrends(HttpClient http, ILogger<BlueskyTrends> log) : ITrendSignalSource
{
    public string Platform => "bluesky";
    public bool Configured => true;

    public async Task<IReadOnlyList<RawSignal>> FetchAsync(CancellationToken ct)
    {
        using var res = await http.GetAsync("https://public.api.bsky.app/xrpc/app.bsky.unspecced.getTrends?limit=25", ct);
        if (!res.IsSuccessStatusCode) { log.LogWarning("Bluesky trends returned {Status}", (int)res.StatusCode); return []; }
        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var list = new List<RawSignal>();
        foreach (var t in doc.RootElement.GetProperty("trends").EnumerateArray())
        {
            var name = Str(t, "displayName") ?? Str(t, "topic") ?? "";
            var status = Str(t, "status") ?? "";
            var posts = t.TryGetProperty("postCount", out var pc) && pc.ValueKind == JsonValueKind.Number ? pc.GetInt32() : 0;
            var started = DateTimeOffset.TryParse(Str(t, "startedAt"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var s) ? s : (DateTimeOffset?)null;
            var link = Str(t, "link");
            var detail = posts > 0
                ? $"about {Approx(posts)} posts{(started is { } st ? $" since {st:MMM d}" : "")}{(status.Length > 0 ? $", currently {status}" : "")}"
                : status;
            list.Add(new RawSignal(Platform, name, Str(t, "description") ?? "", "Trending on Bluesky", detail,
                status is "hot" or "spiking" or "rising", link is null ? null : "https://bsky.app" + link));
        }
        return list;
    }

    internal static string Approx(int n) => n >= 10_000 ? $"{Math.Round(n / 1000.0):0}k" : n >= 1000 ? $"{n / 1000.0:0.#}k" : n.ToString(CultureInfo.InvariantCulture);
    private static string? Str(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}

/// <summary>
/// Mastodon's trending hashtags (mastodon.social, public API) come with seven days of
/// usage, so growth is measured rather than assumed. Weekly ritual tags (#SilentSunday,
/// #Caturday…) recur every week and are ignored.
/// </summary>
public sealed class MastodonTrends(HttpClient http, IOptions<Orbit.Core.Editorial.EditorialOptions> options, ILogger<MastodonTrends> log) : ITrendSignalSource
{
    private static readonly string[] Weekly = ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday", "caturday", "caturday", "weekend"];

    public string Platform => "mastodon";
    public bool Configured => true;

    public async Task<IReadOnlyList<RawSignal>> FetchAsync(CancellationToken ct)
    {
        var o = options.Value.Culture;
        var list = new List<RawSignal>();
        foreach (var offset in new[] { 0, 20 })
        {
            using var res = await http.GetAsync($"https://mastodon.social/api/v1/trends/tags?limit=20&offset={offset}", ct);
            if (!res.IsSuccessStatusCode) { log.LogWarning("Mastodon trends returned {Status}", (int)res.StatusCode); break; }
            using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            foreach (var t in doc.RootElement.EnumerateArray())
            {
                var name = t.GetProperty("name").GetString() ?? "";
                if (Weekly.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
                // history is newest first; reverse to oldest-first for the series.
                var accounts = t.GetProperty("history").EnumerateArray()
                    .Select(h => int.TryParse(h.GetProperty("accounts").GetString(), out var a) ? a : 0).Reverse().ToList();
                if (accounts.Count == 0) continue;
                var today = accounts[^1];
                var prior = accounts.Take(accounts.Count - 1).DefaultIfEmpty(0).Average();
                var rising = today >= o.MastodonMinAccounts && today >= Math.Max(1, prior) * o.MastodonRisingRatio;
                var detail = prior < 1
                    ? $"#{name} used by {today} accounts today, up from almost none this week"
                    : $"#{name} used by {today} accounts today, against about {Math.Round(prior)} a day this week";
                list.Add(new RawSignal(Platform, name, "", "Trending hashtag on Mastodon", detail, rising,
                    t.TryGetProperty("url", out var u) ? u.GetString() : null, accounts, IsHashtag: true));
            }
        }
        return list;
    }
}

/// <summary>
/// Google's published "trending searches" RSS feed (an official feed, not scraped pages):
/// a search term, an approximate search volume bracket, and the news it's associated with.
/// </summary>
public sealed class GoogleTrendsFeed(HttpClient http, ILogger<GoogleTrendsFeed> log) : ITrendSignalSource
{
    private static readonly XNamespace Ht = "https://trends.google.com/trending/rss";
    private static readonly (string Geo, string Name)[] Regions = [("US", "the US"), ("CA", "Canada"), ("GB", "the UK")];

    public string Platform => "google-trends";
    public bool Configured => true;

    public async Task<IReadOnlyList<RawSignal>> FetchAsync(CancellationToken ct)
    {
        var list = new List<RawSignal>();
        foreach (var (geo, name) in Regions)
        {
            try
            {
                var xml = await http.GetStringAsync($"https://trends.google.com/trending/rss?geo={geo}", ct);
                foreach (var item in XDocument.Parse(xml).Descendants("item"))
                {
                    var title = item.Element("title")?.Value ?? "";
                    var traffic = item.Element(Ht + "approx_traffic")?.Value ?? "";
                    var news = item.Elements(Ht + "news_item").Select(n => n.Element(Ht + "news_item_title")?.Value ?? "").Where(x => x.Length > 0);
                    list.Add(new RawSignal(Platform, title, string.Join(" ", news), "Google search trend",
                        $"“{title}” is trending in {name}{(traffic.Length > 0 ? $" ({traffic} searches)" : "")}",
                        Rising: true,
                        $"https://trends.google.com/trends/explore?q={Uri.EscapeDataString(title)}&geo={geo}&date=now%207-d"));
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or System.Xml.XmlException or TaskCanceledException)
            {
                log.LogWarning("Google Trends {Geo} failed: {Error}", geo, ex.Message);
            }
        }
        return list;
    }
}

public sealed class RedditOptions
{
    /// <summary>A Reddit "script" or "web" app's client id and secret (reddit.com/prefs/apps). Both required.</summary>
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string Subreddit { get; set; } = "OutOfTheLoop";
}

/// <summary>
/// r/OutOfTheLoop is where people ask "what's the deal with X?", which makes it a strong
/// signal that a trend has reached people outside its origin community. Reddit's Data API
/// requires registered app credentials, so this source stays off until they're configured;
/// ORBIT never reads Reddit's pages directly.
/// </summary>
public sealed class RedditOutOfTheLoop(HttpClient http, IOptions<RedditOptions> options, ILogger<RedditOutOfTheLoop> log) : ITrendSignalSource
{
    private readonly RedditOptions _o = options.Value;
    private string? _token;
    private DateTimeOffset _tokenExpires;

    public string Platform => "reddit";
    public bool Configured => !string.IsNullOrWhiteSpace(_o.ClientId) && !string.IsNullOrWhiteSpace(_o.ClientSecret);

    public async Task<IReadOnlyList<RawSignal>> FetchAsync(CancellationToken ct)
    {
        if (!Configured) return [];
        if (_token is null || DateTimeOffset.UtcNow >= _tokenExpires)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://www.reddit.com/api/v1/access_token")
            {
                Content = new FormUrlEncodedContent([new("grant_type", "client_credentials")]),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_o.ClientId}:{_o.ClientSecret}")));
            using var res = await http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) { log.LogWarning("Reddit token request returned {Status}", (int)res.StatusCode); return []; }
            using var tok = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            _token = tok.RootElement.GetProperty("access_token").GetString();
            _tokenExpires = DateTimeOffset.UtcNow.AddSeconds(tok.RootElement.GetProperty("expires_in").GetInt32() - 60);
        }

        using var get = new HttpRequestMessage(HttpMethod.Get, $"https://oauth.reddit.com/r/{_o.Subreddit}/hot?limit=50&raw_json=1");
        get.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        using var resp = await http.SendAsync(get, ct);
        if (resp.StatusCode == HttpStatusCode.Unauthorized) { _token = null; return []; }
        if (!resp.IsSuccessStatusCode) { log.LogWarning("Reddit returned {Status}", (int)resp.StatusCode); return []; }
        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var list = new List<RawSignal>();
        foreach (var child in doc.RootElement.GetProperty("data").GetProperty("children").EnumerateArray())
        {
            var d = child.GetProperty("data");
            if (d.TryGetProperty("stickied", out var st) && st.GetBoolean()) continue;
            var title = d.GetProperty("title").GetString() ?? "";
            var comments = d.GetProperty("num_comments").GetInt32();
            var created = DateTimeOffset.FromUnixTimeSeconds((long)d.GetProperty("created_utc").GetDouble());
            if (DateTimeOffset.UtcNow - created > TimeSpan.FromDays(7)) continue;
            list.Add(new RawSignal(Platform, title, d.TryGetProperty("selftext", out var s) ? Text.Truncate(s.GetString() ?? "", 400) : "",
                $"Asked about on r/{_o.Subreddit}", $"{comments:N0} comments since {created:MMM d}", comments >= 200,
                "https://www.reddit.com" + d.GetProperty("permalink").GetString()));
        }
        return list;
    }
}
