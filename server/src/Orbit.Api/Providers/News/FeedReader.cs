using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Orbit.Core;

namespace Orbit.Api.Providers.News;

public sealed record FeedItem(
    string Url,
    string Title,
    string Excerpt,
    string? ImageUrl,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? UpdatedAt);

/// <summary>
/// Reads RSS 2.0, RSS 1.0 (RDF) and Atom without trusting any of them to follow their
/// spec: dates come in a dozen formats, images hide in four different elements, and
/// some excerpts are full HTML articles.
/// </summary>
public static partial class FeedReader
{
    private static readonly XNamespace Atom = "http://www.w3.org/2005/Atom";
    private static readonly XNamespace Media = "http://search.yahoo.com/mrss/";
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    private static readonly XNamespace Content = "http://purl.org/rss/1.0/modules/content/";
    private static readonly XNamespace Rss1 = "http://purl.org/rss/1.0/";

    public static IReadOnlyList<FeedItem> Parse(string xml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(xml), settings);
        var doc = XDocument.Load(reader);
        var root = doc.Root ?? throw new FormatException("Empty feed");

        IEnumerable<XElement> items = root.Name.LocalName switch
        {
            "feed" => root.Elements(Atom + "entry"),
            "RDF" => root.Elements(Rss1 + "item"),
            _ => root.Element("channel")?.Elements("item") ?? [],
        };

        var list = new List<FeedItem>();
        foreach (var item in items)
        {
            var parsed = root.Name.LocalName == "feed" ? ParseAtom(item) : ParseRss(item);
            if (parsed is not null) list.Add(parsed);
        }
        return list;
    }

    private static FeedItem? ParseRss(XElement item)
    {
        var title = Clean(Child(item, "title"));
        var link = Child(item, "link")?.Trim();
        if (string.IsNullOrEmpty(link)) link = item.Attribute(XName.Get("about", "http://www.w3.org/1999/02/22-rdf-syntax-ns#"))?.Value;
        if (string.IsNullOrEmpty(link) || string.IsNullOrEmpty(title)) return null;

        var descHtml = Child(item, "description") ?? "";
        var contentHtml = item.Element(Content + "encoded")?.Value ?? "";
        var excerpt = Excerpt(descHtml.Length > 0 ? descHtml : contentHtml);

        var published = ParseDate(Child(item, "pubDate") ?? item.Element(Dc + "date")?.Value);
        var updated = ParseDate(item.Element(Atom + "updated")?.Value);

        return new FeedItem(link, title, excerpt, Image(item, descHtml + contentHtml), published, updated);
    }

    private static FeedItem? ParseAtom(XElement entry)
    {
        var title = Clean(entry.Element(Atom + "title")?.Value);
        var link = entry.Elements(Atom + "link")
            .FirstOrDefault(l => (string?)l.Attribute("rel") is null or "alternate")?.Attribute("href")?.Value;
        if (string.IsNullOrEmpty(link) || string.IsNullOrEmpty(title)) return null;

        var summaryHtml = entry.Element(Atom + "summary")?.Value ?? entry.Element(Atom + "content")?.Value ?? "";
        var published = ParseDate(entry.Element(Atom + "published")?.Value);
        var updated = ParseDate(entry.Element(Atom + "updated")?.Value);
        return new FeedItem(link, title, Excerpt(summaryHtml), Image(entry, summaryHtml), published ?? updated, updated);
    }

    private static string? Child(XElement e, string local) =>
        e.Elements().FirstOrDefault(x => x.Name.LocalName == local && x.Name.Namespace != Media)?.Value;

    private static string Clean(string? s) => Text.StripHtml(s);

    /// <summary>First ~2 sentences, never the whole article some feeds stuff into the description.</summary>
    private static string Excerpt(string html)
    {
        var text = Text.StripHtml(html);
        text = ContinueRx().Replace(text, "").Trim();
        text = TrailerRx().Replace(text, "").Trim();
        return Text.Truncate(text, 420);
    }

    private static string? Image(XElement item, string html)
    {
        string? best = null;
        var bestWidth = 0;

        foreach (var m in item.Descendants().Where(d => d.Name == Media + "content" || d.Name == Media + "thumbnail"))
        {
            var url = m.Attribute("url")?.Value;
            if (string.IsNullOrEmpty(url)) continue;
            var medium = m.Attribute("medium")?.Value;
            var type = m.Attribute("type")?.Value;
            if (medium is not null && medium != "image") continue;
            if (type is not null && !type.StartsWith("image", StringComparison.Ordinal)) continue;
            var width = int.TryParse(m.Attribute("width")?.Value, out var w) ? w : 300;
            if (width > bestWidth) { best = url; bestWidth = width; }
        }
        if (best is not null) return best;

        var enclosure = item.Elements("enclosure").FirstOrDefault(e => ((string?)e.Attribute("type"))?.StartsWith("image") == true);
        if (enclosure?.Attribute("url")?.Value is { Length: > 0 } enc) return enc;

        var img = ImgRx().Match(html);
        return img.Success ? System.Net.WebUtility.HtmlDecode(img.Groups[1].Value) : null;
    }

    private static readonly string[] DateFormats =
    [
        "ddd, dd MMM yyyy HH:mm:ss zzz", "ddd, d MMM yyyy HH:mm:ss zzz", "dd MMM yyyy HH:mm:ss zzz",
        "ddd, dd MMM yyyy HH:mm zzz", "ddd, dd MMM yyyy HH:mm:ss", "yyyy-MM-ddTHH:mm:sszzz", "yyyy-MM-ddTHH:mm:ss.fffzzz",
        "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-dd HH:mm:ss",
    ];

    private static readonly Dictionary<string, string> Zones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GMT"] = "+00:00", ["UT"] = "+00:00", ["UTC"] = "+00:00", ["Z"] = "+00:00",
        ["EST"] = "-05:00", ["EDT"] = "-04:00", ["CST"] = "-06:00", ["CDT"] = "-05:00",
        ["MST"] = "-07:00", ["MDT"] = "-06:00", ["PST"] = "-08:00", ["PDT"] = "-07:00",
        ["BST"] = "+01:00", ["CET"] = "+01:00", ["CEST"] = "+02:00", ["IST"] = "+05:30", ["JST"] = "+09:00",
        ["AEST"] = "+10:00", ["AEDT"] = "+11:00", ["HKT"] = "+08:00",
    };

    public static DateTimeOffset? ParseDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var s = raw.Trim();
        // "+0000" -> "+00:00" and named zones -> offsets, so one set of formats covers them.
        s = OffsetRx().Replace(s, m => $"{m.Groups[1].Value}{m.Groups[2].Value}:{m.Groups[3].Value}");
        var zone = ZoneRx().Match(s);
        if (zone.Success && Zones.TryGetValue(zone.Groups[1].Value, out var off))
            s = s[..zone.Index] + " " + off;

        if (DateTimeOffset.TryParseExact(s, DateFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal, out var exact))
            return exact.ToUniversalTime();
        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var loose))
            return loose.ToUniversalTime();
        return null;
    }

    /// <summary>Strips tracking parameters and fragments so the same story URL dedupes.</summary>
    public static string Canonical(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return url.Trim();
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var keep = query.AllKeys
            .Where(k => k is not null && !k.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) &&
                        k is not ("at_medium" or "at_campaign" or "ref" or "cmp" or "src" or "CMP" or "ito" or "traffic_source" or "smid" or "partner"))
            .Select(k => $"{k}={Uri.EscapeDataString(query[k!] ?? "")}");
        var q = string.Join('&', keep);
        var builder = new UriBuilder(uri) { Query = q, Fragment = "", Scheme = "https", Port = -1 };
        return builder.Uri.ToString();
    }

    /// <summary>
    /// Some image CDNs serve whatever size the feed asked for — occasionally the 8000px
    /// original. Where the size lives in the path, cap it so a phone doesn't download a poster.
    /// </summary>
    public static string? SizeImage(string? url)
    {
        if (url is null) return null;
        url = BrightspotRx().Replace(url, "/resize/1600x/");
        return url;
    }

    public static string IdFor(string canonicalUrl) =>
        Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(canonicalUrl)))[..24];

    [GeneratedRegex(@"\s*(Continue reading|Read more|Read full story|The post .* appeared first on .*|\[…\]|\[\.\.\.\])[\.…]*\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex ContinueRx();
    [GeneratedRegex(@"\s*(Article URL|Comments URL|Points|# Comments):.*$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailerRx();
    [GeneratedRegex("<img[^>]+src=[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase)]
    private static partial Regex ImgRx();
    [GeneratedRegex(@"/resize/\d{4,5}x\d{3,5}!?/")]
    private static partial Regex BrightspotRx();
    [GeneratedRegex(@"([+-])(\d{2})(\d{2})$")]
    private static partial Regex OffsetRx();
    [GeneratedRegex(@"\s([A-Z]{1,4})$")]
    private static partial Regex ZoneRx();
}
