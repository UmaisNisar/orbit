namespace Orbit.Core.News;

/// <summary>
/// Which pipeline a feed belongs to. World and Tech feed the news stories; Culture feeds
/// Internet Culture trends, which are ranked and explained separately.
/// </summary>
public enum NewsCategory { World, Tech, Culture }

/// <summary>
/// Credibility tiers are editorial judgements about a publisher's reporting standards,
/// not about any single article. Tier 1: established newsrooms with corrections policies
/// and original international reporting. Tier 2: reputable national or specialist
/// outlets. Tier 3: trade press and commentary-heavy sites, useful for corroboration
/// but never sufficient on their own.
/// </summary>
public sealed record NewsSource(
    string Id,
    string Name,
    string Homepage,
    int Tier,
    string Region,
    IReadOnlyList<SourceFeed> Feeds);

public sealed record SourceFeed(string Url, NewsCategory Category, string? DefaultTopic = null);

public static class SourceCatalog
{
    private static SourceFeed W(string url, string? topic = null) => new(url, NewsCategory.World, topic);
    private static SourceFeed T(string url, string? topic = null) => new(url, NewsCategory.Tech, topic);
    private static SourceFeed C(string url) => new(url, NewsCategory.Culture);

    public static readonly IReadOnlyList<NewsSource> All =
    [
        // ── World: international newsrooms ────────────────────────────────
        new("bbc", "BBC News", "https://www.bbc.com/news", 1, "UK",
            [W("https://feeds.bbci.co.uk/news/world/rss.xml"),
             W("https://feeds.bbci.co.uk/news/business/rss.xml", "economy"),
             W("https://feeds.bbci.co.uk/news/science_and_environment/rss.xml", "science"),
             T("https://feeds.bbci.co.uk/news/technology/rss.xml")]),
        new("guardian", "The Guardian", "https://www.theguardian.com", 1, "UK",
            [W("https://www.theguardian.com/world/rss"),
             W("https://www.theguardian.com/environment/rss", "climate"),
             W("https://www.theguardian.com/business/rss", "economy"),
             T("https://www.theguardian.com/technology/rss")]),
        new("nyt", "The New York Times", "https://www.nytimes.com", 1, "US",
            [W("https://rss.nytimes.com/services/xml/rss/nyt/World.xml"),
             T("https://rss.nytimes.com/services/xml/rss/nyt/Technology.xml")]),
        new("npr", "NPR", "https://www.npr.org", 1, "US",
            [W("https://feeds.npr.org/1004/rss.xml")]),
        new("aljazeera", "Al Jazeera", "https://www.aljazeera.com", 2, "Middle East",
            [W("https://www.aljazeera.com/xml/rss/all.xml")]),
        new("dw", "Deutsche Welle", "https://www.dw.com", 1, "Europe",
            [W("https://rss.dw.com/rdf/rss-en-all")]),
        new("france24", "France 24", "https://www.france24.com", 1, "Europe",
            [W("https://www.france24.com/en/rss")]),
        new("euronews", "Euronews", "https://www.euronews.com", 2, "Europe",
            [W("https://www.euronews.com/rss")]),
        new("politico-eu", "Politico Europe", "https://www.politico.eu", 2, "Europe",
            [W("https://www.politico.eu/feed/", "politics")]),
        new("economist", "The Economist", "https://www.economist.com", 1, "UK",
            [W("https://www.economist.com/the-world-this-week/rss.xml")]),
        new("scmp", "South China Morning Post", "https://www.scmp.com", 2, "Asia",
            [W("https://www.scmp.com/rss/91/feed")]),
        new("japantimes", "The Japan Times", "https://www.japantimes.co.jp", 2, "Asia",
            [W("https://www.japantimes.co.jp/feed/")]),
        new("thehindu", "The Hindu", "https://www.thehindu.com", 2, "South Asia",
            [W("https://www.thehindu.com/news/international/feeder/default.rss")]),
        new("abc-au", "ABC News (Australia)", "https://www.abc.net.au/news", 1, "Oceania",
            [W("https://www.abc.net.au/news/feed/51120/rss.xml")]),
        new("cnbc", "CNBC", "https://www.cnbc.com", 2, "US",
            [W("https://www.cnbc.com/id/100727362/device/rss/rss.html", "economy")]),
        new("semafor", "Semafor", "https://www.semafor.com", 2, "US",
            [W("https://www.semafor.com/rss.xml")]),

        // ── World: science, health, climate specialists ───────────────────
        new("nature", "Nature", "https://www.nature.com", 1, "Global",
            [W("https://www.nature.com/nature.rss", "science")]),
        new("stat", "STAT", "https://www.statnews.com", 2, "US",
            [W("https://www.statnews.com/feed/", "health")]),
        new("insideclimate", "Inside Climate News", "https://insideclimatenews.org", 2, "US",
            [W("https://insideclimatenews.org/feed/", "climate")]),
        new("quanta", "Quanta Magazine", "https://www.quantamagazine.org", 2, "Global",
            [W("https://www.quantamagazine.org/feed/", "science")]),

        // ── Canada ────────────────────────────────────────────────────────
        new("cbc", "CBC News", "https://www.cbc.ca/news", 1, "Canada",
            [W("https://www.cbc.ca/webfeed/rss/rss-world"),
             W("https://www.cbc.ca/webfeed/rss/rss-canada", "canada"),
             T("https://www.cbc.ca/webfeed/rss/rss-technology")]),
        new("globeandmail", "The Globe and Mail", "https://www.theglobeandmail.com", 1, "Canada",
            [W("https://www.theglobeandmail.com/arc/outboundfeeds/rss/category/canada/", "canada")]),
        new("globalnews", "Global News", "https://globalnews.ca", 2, "Canada",
            [W("https://globalnews.ca/feed/", "canada")]),

        // ── Tech ──────────────────────────────────────────────────────────
        new("ars", "Ars Technica", "https://arstechnica.com", 1, "US",
            [T("https://feeds.arstechnica.com/arstechnica/index")]),
        new("verge", "The Verge", "https://www.theverge.com", 2, "US",
            [T("https://www.theverge.com/rss/index.xml")]),
        new("wired", "Wired", "https://www.wired.com", 2, "US",
            [T("https://www.wired.com/feed/rss")]),
        new("techcrunch", "TechCrunch", "https://techcrunch.com", 2, "US",
            [T("https://techcrunch.com/feed/")]),
        new("mittr", "MIT Technology Review", "https://www.technologyreview.com", 1, "US",
            [T("https://www.technologyreview.com/feed/")]),
        new("ieee", "IEEE Spectrum", "https://spectrum.ieee.org", 1, "Global",
            [T("https://spectrum.ieee.org/feeds/feed.rss")]),
        new("engadget", "Engadget", "https://www.engadget.com", 3, "US",
            [T("https://www.engadget.com/rss.xml")]),
        new("register", "The Register", "https://www.theregister.com", 2, "UK",
            [T("https://www.theregister.com/headlines.atom")]),
        new("404media", "404 Media", "https://www.404media.co", 2, "US",
            [T("https://www.404media.co/rss/")]),
        new("bleeping", "BleepingComputer", "https://www.bleepingcomputer.com", 2, "US",
            [T("https://www.bleepingcomputer.com/feed/", "security")]),
        new("therecord", "The Record", "https://therecord.media", 2, "US",
            [T("https://therecord.media/feed", "security")]),
        new("hackernews-thn", "The Hacker News", "https://thehackernews.com", 3, "Global",
            [T("https://feeds.feedburner.com/TheHackersNews", "security")]),

        // ── Internet culture ──────────────────────────────────────────────
        // Know Your Meme's editors research and confirm meme entries, so its feeds are the
        // closest thing to a reference work for memes. The rest are outlets that cover
        // online culture as a beat.
        new("kym", "Know Your Meme", "https://knowyourmeme.com", 1, "Global",
            [C("https://knowyourmeme.com/memes.rss"), C("https://knowyourmeme.com/newsfeed.rss")]),
        new("dailydot", "The Daily Dot", "https://www.dailydot.com", 2, "US",
            [C("https://www.dailydot.com/feed/")]),
        new("verge-culture", "The Verge", "https://www.theverge.com", 2, "US",
            [C("https://www.theverge.com/rss/creators/index.xml"), C("https://www.theverge.com/rss/web/index.xml")]),
        new("wired-culture", "Wired", "https://www.wired.com", 2, "US",
            [C("https://www.wired.com/feed/category/culture/latest/rss")]),
        new("rollingstone", "Rolling Stone", "https://www.rollingstone.com", 2, "US",
            [C("https://www.rollingstone.com/culture/feed/")]),
        new("vox", "Vox", "https://www.vox.com", 2, "US",
            [C("https://www.vox.com/rss/culture/index.xml")]),
        new("mashable", "Mashable", "https://mashable.com", 2, "US",
            [C("https://mashable.com/feeds/rss/all")]),
        new("usermag", "User Mag", "https://www.usermag.co", 3, "US",
            [C("https://www.usermag.co/feed")]),
        new("linkinbio", "Link in Bio", "https://www.linkinbio.news", 3, "US",
            [C("https://www.linkinbio.news/feed")]),
        new("embedded", "Embedded", "https://embedded.substack.com", 3, "US",
            [C("https://embedded.substack.com/feed")]),
        new("dexerto", "Dexerto", "https://www.dexerto.com", 3, "Global",
            [C("https://www.dexerto.com/feed/")]),
        new("kotaku", "Kotaku", "https://kotaku.com", 3, "US",
            [C("https://kotaku.com/rss")]),
        new("polygon", "Polygon", "https://www.polygon.com", 2, "US",
            [C("https://www.polygon.com/rss/index.xml")]),
    ];

    private static readonly Dictionary<string, NewsSource> ById = All.ToDictionary(s => s.Id);

    public static NewsSource? Find(string id) => ById.GetValueOrDefault(id);

    /// <summary>Tier 1 = 1.0, tier 2 = 0.75, tier 3 = 0.45.</summary>
    public static double TierWeight(int tier) => tier switch { 1 => 1.0, 2 => 0.75, _ => 0.45 };
}
