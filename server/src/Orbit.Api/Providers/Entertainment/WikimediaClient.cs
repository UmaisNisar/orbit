using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace Orbit.Api.Providers.Entertainment;

public sealed record SparqlRow(IReadOnlyDictionary<string, string> Values)
{
    public string? this[string key] => Values.GetValueOrDefault(key);
    public string? Qid(string key) => this[key] is { } uri ? uri[(uri.LastIndexOf('/') + 1)..] : null;
}

public sealed record PageSummary(string Title, string? Description, string? Extract, string? ImageUrl, int? ImageWidth, string PageUrl);

public sealed record Infobox(
    long? BoxOfficeUsd, string? BoxOfficeText, int? RuntimeMinutes,
    IReadOnlyList<string> Directors, IReadOnlyList<string> Starring);

/// <summary>
/// Wikidata (CC0) for identities, release dates and recorded review scores; Wikipedia
/// (CC BY-SA) for summaries and infobox figures; Wikimedia pageviews as a transparent,
/// public measure of how many people are reading about a title.
/// </summary>
public sealed partial class WikimediaClient(HttpClient http, ILogger<WikimediaClient> log)
{
    public async Task<IReadOnlyList<SparqlRow>> SparqlAsync(string query, CancellationToken ct)
    {
        // The public query service returns the odd 502/429 under load; those are worth a retry.
        HttpResponseMessage? res = null;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://query.wikidata.org/sparql")
            {
                Content = new FormUrlEncodedContent([new("query", query)]),
            };
            req.Headers.Accept.ParseAdd("application/sparql-results+json");
            res?.Dispose();
            res = await http.SendAsync(req, ct);
            if ((int)res.StatusCode < 500 && res.StatusCode != System.Net.HttpStatusCode.TooManyRequests) break;
            log.LogWarning("Wikidata SPARQL returned {Status}; retrying", (int)res.StatusCode);
            await Task.Delay(TimeSpan.FromSeconds(5 * (attempt + 1)), ct);
        }
        using var _ = res;
        res!.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var rows = new List<SparqlRow>();
        foreach (var b in doc.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray())
        {
            var dict = new Dictionary<string, string>();
            foreach (var p in b.EnumerateObject())
                dict[p.Name] = p.Value.GetProperty("value").GetString() ?? "";
            rows.Add(new SparqlRow(dict));
        }
        return rows;
    }

    /// <summary>Daily human page views on English Wikipedia, oldest first; missing days are zero.</summary>
    public async Task<IReadOnlyList<int>?> PageviewsAsync(string title, DateOnly end, int days, CancellationToken ct)
    {
        var start = end.AddDays(-(days - 1));
        var url = $"https://wikimedia.org/api/rest_v1/metrics/pageviews/per-article/en.wikipedia/all-access/user/{Uri.EscapeDataString(title.Replace(' ', '_'))}/daily/{start:yyyyMMdd}00/{end:yyyyMMdd}00";
        try
        {
            using var res = await GetWithBackoffAsync(url, ct);
            if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return Enumerable.Repeat(0, days).ToList();
            if (!res.IsSuccessStatusCode)
            {
                log.LogWarning("Pageviews for {Title} returned {Status}", title, (int)res.StatusCode);
                return null;
            }
            using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var byDay = new Dictionary<DateOnly, int>();
            foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
            {
                var ts = item.GetProperty("timestamp").GetString()!;
                var day = DateOnly.ParseExact(ts[..8], "yyyyMMdd", CultureInfo.InvariantCulture);
                byDay[day] = item.GetProperty("views").GetInt32();
            }
            return Enumerable.Range(0, days).Select(i => byDay.GetValueOrDefault(start.AddDays(i))).ToList();
        }
        catch (HttpRequestException ex)
        {
            log.LogDebug("Pageviews failed for {Title}: {Error}", title, ex.Message);
            return null;
        }
    }

    // Hosted egress IPs are shared, so Wikimedia's per-IP limits can bite even at low volume.
    // Requests are spaced through one gate and retried with backoff on 429/503.
    private static readonly SemaphoreSlim Gate = new(3, 3);

    private async Task<HttpResponseMessage> GetWithBackoffAsync(string url, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            await Gate.WaitAsync(ct);
            HttpResponseMessage res;
            try { res = await http.GetAsync(url, ct); }
            finally { Gate.Release(); }
            if (res.StatusCode is not (System.Net.HttpStatusCode.TooManyRequests or System.Net.HttpStatusCode.ServiceUnavailable) || attempt >= 4)
                return res;
            var wait = res.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(Math.Pow(2, attempt + 1));
            res.Dispose();
            await Task.Delay(wait > TimeSpan.FromSeconds(30) ? TimeSpan.FromSeconds(30) : wait, ct);
        }
    }

    public async Task<PageSummary?> SummaryAsync(string title, CancellationToken ct)
    {
        try
        {
            using var resp = await GetWithBackoffAsync($"https://en.wikipedia.org/api/rest_v1/page/summary/{Uri.EscapeDataString(title.Replace(' ', '_'))}", ct);
            resp.EnsureSuccessStatusCode();
            var res = await resp.Content.ReadFromJsonAsync<JsonElement>(ct);
            string? Str(JsonElement e, string p) => e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            string? image = null; int? width = null;
            if (res.TryGetProperty("originalimage", out var img))
            {
                image = Str(img, "source");
                width = img.TryGetProperty("width", out var w) ? w.GetInt32() : null;
            }
            var page = res.TryGetProperty("content_urls", out var cu) ? cu.GetProperty("desktop").GetProperty("page").GetString()! : $"https://en.wikipedia.org/wiki/{Uri.EscapeDataString(title)}";
            return new PageSummary(Str(res, "title") ?? title, Str(res, "description"), Str(res, "extract"), image, width, page);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            log.LogDebug("Summary failed for {Title}: {Error}", title, ex.Message);
            return null;
        }
    }

    /// <summary>The plain-text lead section, which usually carries the premise.</summary>
    public async Task<string?> LeadTextAsync(string title, CancellationToken ct)
    {
        try
        {
            var url = $"https://en.wikipedia.org/w/api.php?action=query&format=json&formatversion=2&prop=extracts&exintro=1&explaintext=1&redirects=1&titles={Uri.EscapeDataString(title)}";
            using var resp = await GetWithBackoffAsync(url, ct);
            resp.EnsureSuccessStatusCode();
            var res = await resp.Content.ReadFromJsonAsync<JsonElement>(ct);
            var page = res.GetProperty("query").GetProperty("pages")[0];
            return page.TryGetProperty("extract", out var e) ? e.GetString() : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    public async Task<Infobox?> InfoboxAsync(string title, CancellationToken ct)
    {
        try
        {
            var url = $"https://en.wikipedia.org/w/api.php?action=parse&format=json&formatversion=2&prop=text&section=0&redirects=1&page={Uri.EscapeDataString(title)}";
            using var resp = await GetWithBackoffAsync(url, ct);
            resp.EnsureSuccessStatusCode();
            var res = await resp.Content.ReadFromJsonAsync<JsonElement>(ct);
            var html = res.GetProperty("parse").GetProperty("text").GetString();
            if (html is null) return null;
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            var rows = doc.DocumentNode.SelectNodes("//table[contains(@class,'infobox')]//tr");
            if (rows is null) return null;

            string? boxText = null; long? box = null; int? runtime = null;
            var directors = new List<string>(); var starring = new List<string>();
            foreach (var tr in rows)
            {
                var th = tr.SelectSingleNode("th")?.InnerText.Trim();
                var td = tr.SelectSingleNode("td");
                if (th is null || td is null) continue;
                foreach (var sup in td.SelectNodes(".//sup") ?? Enumerable.Empty<HtmlNode>()) sup.Remove();
                var text = System.Net.WebUtility.HtmlDecode(td.InnerText).Trim();
                switch (th)
                {
                    case "Box office":
                        boxText = SpaceRx().Replace(text, " ");
                        box = ParseMoney(boxText);
                        break;
                    case "Running time":
                        var m = MinutesRx().Match(text);
                        if (m.Success) runtime = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                        break;
                    case "Directed by":
                        directors = Names(td);
                        break;
                    case "Starring":
                        starring = Names(td).Take(6).ToList();
                        break;
                }
            }
            return new Infobox(box, boxText, runtime, directors, starring);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException)
        {
            log.LogDebug("Infobox failed for {Title}: {Error}", title, ex.Message);
            return null;
        }
    }

    private static List<string> Names(HtmlNode td)
    {
        var items = td.SelectNodes(".//li") ?? td.SelectNodes(".//a");
        var list = items?.Select(n => System.Net.WebUtility.HtmlDecode(n.InnerText).Trim())
            .Where(s => s.Length is > 1 and < 60 && !s.StartsWith('[')).Distinct().ToList() ?? [];
        if (list.Count == 0)
        {
            var single = System.Net.WebUtility.HtmlDecode(td.InnerText).Trim();
            if (single.Length is > 1 and < 60) list.Add(single);
        }
        return list;
    }

    /// <summary>"$1.016 billion", "$344.9 million", "US$28,000,000" → USD. Ranges take the upper figure.</summary>
    public static long? ParseMoney(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        // Only trust dollar figures; "¥" or "₹" grosses would need conversion we don't do.
        var m = MoneyRx().Matches(text).LastOrDefault();
        if (m is null) return null;
        if (!decimal.TryParse(m.Groups["n"].Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var n)) return null;
        var mult = m.Groups["u"].Value.ToLowerInvariant() switch { "billion" => 1_000_000_000m, "million" => 1_000_000m, _ => 1m };
        return (long)(n * mult);
    }

    [GeneratedRegex(@"(?:US)?\$\s?(?<n>[\d][\d,]*(?:\.\d+)?)(?:[–-][\d.,]+)?\s*(?<u>billion|million)?", RegexOptions.IgnoreCase)]
    private static partial Regex MoneyRx();
    [GeneratedRegex(@"(\d{2,3})\s*min")]
    private static partial Regex MinutesRx();
    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRx();
}
