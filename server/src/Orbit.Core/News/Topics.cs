namespace Orbit.Core.News;

public sealed record Topic(string Key, string Label, NewsCategory Category, string[] Keywords);

/// <summary>
/// The fixed topic vocabulary. The synthesiser must choose from these keys, and the
/// keyword lists give a deterministic fallback when no synthesis is available.
/// Keywords are matched against lower-cased, whole tokens or phrases.
/// </summary>
public static class Topics
{
    public static readonly IReadOnlyList<Topic> All =
    [
        new("geopolitics", "Geopolitics", NewsCategory.World,
            ["diplomacy", "diplomatic", "summit", "sanctions", "treaty", "foreign minister", "ambassador", "nato", "united nations", "un security council", "g7", "g20", "bilateral", "tariff", "tariffs"]),
        new("conflict", "Conflict & security", NewsCategory.World,
            ["war", "ceasefire", "airstrike", "airstrikes", "missile", "missiles", "troops", "military", "invasion", "drone", "drones", "hostages", "militants", "insurgents", "shelling", "offensive", "army", "attack", "attacks", "killed"]),
        new("politics", "Elections & government", NewsCategory.World,
            ["election", "elections", "vote", "voters", "parliament", "president", "prime minister", "government", "minister", "coalition", "opposition", "referendum", "congress", "senate", "legislation", "impeachment", "cabinet", "ballot"]),
        new("economy", "Economy & business", NewsCategory.World,
            ["economy", "inflation", "interest rate", "interest rates", "central bank", "federal reserve", "gdp", "recession", "unemployment", "jobs report", "stocks", "markets", "bond", "bonds", "trade", "earnings", "merger", "acquisition", "oil prices", "currency"]),
        new("climate", "Climate & environment", NewsCategory.World,
            ["climate", "emissions", "carbon", "warming", "heatwave", "drought", "wildfire", "wildfires", "cop", "renewable", "fossil fuel", "biodiversity", "deforestation", "glacier", "flood", "flooding", "hurricane", "typhoon", "cyclone"]),
        new("disasters", "Disasters & emergencies", NewsCategory.World,
            ["earthquake", "tsunami", "eruption", "volcano", "landslide", "evacuation", "evacuated", "death toll", "rescue", "collapse", "explosion", "crash", "derailment"]),
        new("science", "Science", NewsCategory.World,
            ["scientists", "researchers", "study", "discovery", "astronomers", "telescope", "nasa", "esa", "fossil", "species", "physics", "genome", "spacecraft", "mission", "moon", "mars"]),
        new("health", "Health", NewsCategory.World,
            ["health", "virus", "outbreak", "pandemic", "vaccine", "vaccines", "disease", "who", "hospital", "cancer", "drug", "fda", "measles", "cholera", "mpox", "bird flu"]),
        new("justice", "Law & society", NewsCategory.World,
            ["court", "supreme court", "judge", "ruling", "trial", "verdict", "lawsuit", "rights", "protest", "protests", "police", "immigration", "migrants", "refugees", "asylum", "sentenced", "charged"]),
        new("culture", "Arts & culture", NewsCategory.World,
            ["festival", "museum", "award", "awards", "prize", "nobel", "olympics", "world cup", "pope", "vatican", "heritage"]),
        new("canada", "Canada", NewsCategory.World,
            ["canada", "canadian", "canadians", "ottawa", "toronto", "montreal", "vancouver", "calgary", "edmonton", "ontario", "quebec", "british columbia", "alberta", "manitoba", "saskatchewan", "nova scotia", "new brunswick", "newfoundland", "carney", "poilievre", "bank of canada", "rcmp"]),

        new("ai", "Artificial intelligence", NewsCategory.Tech,
            ["ai", "artificial intelligence", "openai", "anthropic", "chatgpt", "claude", "gemini", "llm", "llms", "large language model", "deepmind", "machine learning", "neural", "chatbot", "chatbots", "agentic", "agents", "model", "models", "copilot", "mistral", "deepseek", "xai", "grok"]),
        new("bigtech", "Big tech", NewsCategory.Tech,
            ["apple", "google", "alphabet", "microsoft", "amazon", "meta", "nvidia", "tesla", "samsung", "tiktok", "bytedance", "netflix", "x", "twitter", "spacex", "musk", "zuckerberg", "antitrust"]),
        new("hardware", "Consumer tech", NewsCategory.Tech,
            ["iphone", "android", "pixel", "galaxy", "laptop", "macbook", "ipad", "headset", "smartphone", "wearable", "smartwatch", "console", "playstation", "xbox", "nintendo", "switch", "ev", "electric vehicle"]),
        new("chips", "Computing & chips", NewsCategory.Tech,
            ["chip", "chips", "semiconductor", "semiconductors", "tsmc", "intel", "amd", "arm", "qualcomm", "gpu", "gpus", "quantum", "supercomputer", "data center", "data centers", "datacenter", "foundry"]),
        new("software", "Software & platforms", NewsCategory.Tech,
            ["software", "update", "ios", "windows", "macos", "linux", "open source", "developer", "developers", "browser", "chrome", "app store", "github", "programming", "api"]),
        new("security", "Cybersecurity", NewsCategory.Tech,
            ["hack", "hacked", "hackers", "breach", "ransomware", "malware", "vulnerability", "vulnerabilities", "zero-day", "exploit", "cyberattack", "cybersecurity", "phishing", "spyware", "leak", "leaked", "patch", "cve"]),
        new("robotics", "Robotics & automation", NewsCategory.Tech,
            ["robot", "robots", "robotics", "humanoid", "autonomous", "self-driving", "robotaxi", "waymo", "automation", "drone delivery"]),
        new("space", "Space & engineering", NewsCategory.Tech,
            ["rocket", "launch", "satellite", "satellites", "starship", "orbit", "spacecraft", "fusion", "battery", "batteries", "nuclear"]),
        new("policy", "Tech policy", NewsCategory.Tech,
            ["regulation", "regulators", "regulator", "ban", "fine", "fined", "eu", "european commission", "ftc", "doj", "privacy", "copyright", "lawsuit", "court", "act", "bill", "law", "competition"]),
    ];

    private static readonly Dictionary<string, Topic> ByKey = All.ToDictionary(t => t.Key);

    public static Topic? Find(string key) => ByKey.GetValueOrDefault(key);

    public static bool IsValid(string key) => ByKey.ContainsKey(key);

    /// <summary>
    /// Deterministic topic guess from text. Returns up to <paramref name="max"/> topic keys
    /// for the category, best first, each needing at least two keyword hits (or one hit
    /// in the title) so a single stray word doesn't tag a story.
    /// </summary>
    public static IReadOnlyList<string> Guess(string title, string body, NewsCategory category, int max = 2)
    {
        var titleText = " " + Text.Normalize(title) + " ";
        var bodyText = " " + Text.Normalize(body) + " ";
        var scored = new List<(string Key, double Score)>();
        foreach (var topic in All)
        {
            // Canada is a cross-cutting tag; allow it on tech stories too.
            if (topic.Category != category && topic.Key != "canada") continue;
            double s = 0;
            foreach (var kw in topic.Keywords)
            {
                var needle = " " + kw + " ";
                if (titleText.Contains(needle, StringComparison.Ordinal)) s += 2;
                if (bodyText.Contains(needle, StringComparison.Ordinal)) s += 1;
            }
            if (s >= 2) scored.Add((topic.Key, s));
        }
        return scored.OrderByDescending(x => x.Score).Take(max).Select(x => x.Key).ToList();
    }
}
