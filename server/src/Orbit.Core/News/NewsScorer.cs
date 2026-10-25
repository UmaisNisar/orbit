using Orbit.Core.Editorial;

namespace Orbit.Core.News;

public enum Reach { Local, National, International, Global }

public enum Development { New, MajorUpdate, MinorUpdate, Ongoing }

/// <summary>
/// An editorial assessment of a story, either from the synthesiser (grounded in the
/// reports) or from the deterministic fallback. Impact and urgency are on a 1–5 rubric
/// the synthesiser is given explicitly; see <see cref="Rubric"/>.
/// </summary>
public sealed record Assessment(
    int Impact,
    int Urgency,
    Reach Reach,
    Development Development,
    bool IsNoise,
    bool CanadaRelevant,
    IReadOnlyList<string> Topics,
    bool FromSynthesis);

public sealed record StoryMember(string SourceId, string Title, string Excerpt, DateTimeOffset PublishedAt);

public sealed record StoryInput(
    NewsCategory Category,
    IReadOnlyList<StoryMember> Members,
    DateTimeOffset FirstSeen,
    Assessment? Synthesised);

public sealed record ScoreComponents(
    double Impact, double Corroboration, double Reach, double Urgency,
    double Credibility, double Freshness, double Novelty);

public sealed record StoryScore(
    double Score,
    ScoreComponents Components,
    Assessment Assessment,
    bool MeetsEvidenceFloor,
    int SourceCount,
    int RegionCount,
    DateTimeOffset LastReportAt,
    IReadOnlyList<string> Reasons);

public sealed class NewsScorer(NewsOptions options)
{
    public static readonly string Rubric =
        "Impact 5: affects tens of millions of people or reshapes international relations, markets or a field (war outbreak, major election result, central-bank decision in a G7 economy, pandemic declaration, frontier AI release used by hundreds of millions). " +
        "Impact 4: national-scale consequence or a significant international development. " +
        "Impact 3: notable but contained. Impact 2: niche. Impact 1: trivial or human-interest. " +
        "Urgency 5: unfolding now with immediate consequences; 3: this week; 1: no time pressure.";

    public StoryScore Score(StoryInput story, DateTimeOffset now)
    {
        var sources = story.Members.Select(m => m.SourceId).Distinct().ToList();
        var catalog = sources.Select(SourceCatalog.Find).Where(s => s is not null).Select(s => s!).ToList();
        var regions = catalog.Select(s => s.Region).Distinct().Count();
        var last = story.Members.Max(m => m.PublishedAt);

        var a = story.Synthesised ?? Heuristic(story, regions);

        var impact = (a.Impact - 1) / 4.0;
        var urgency = (a.Urgency - 1) / 4.0;
        var reach = a.Reach switch { Reach.Global => 1.0, Reach.International => 0.72, Reach.National => 0.42, _ => 0.15 };
        var corroboration = Math.Min(1.0, Math.Log2(sources.Count + 1) / Math.Log2(12));
        var tiers = catalog.Select(s => SourceCatalog.TierWeight(s.Tier)).DefaultIfEmpty(0.45).ToList();
        var credibility = 0.6 * tiers.Max() + 0.4 * tiers.Average();
        var halfLife = story.Category == NewsCategory.World ? options.WorldHalfLifeHours : options.TechHalfLifeHours;
        var ageHours = Math.Max(0, (now - last).TotalHours);
        var freshness = Math.Exp(-Math.Log(2) * ageHours / halfLife);
        var novelty = a.Development switch
        {
            Development.New => (now - story.FirstSeen).TotalHours < 24 ? 1.0 : 0.6,
            Development.MajorUpdate => 0.85,
            Development.MinorUpdate => 0.35,
            _ => 0.25,
        };

        var w = options.Weights;
        var total = w.Impact + w.Corroboration + w.Reach + w.Urgency + w.Credibility + w.Freshness + w.Novelty;
        var score = (w.Impact * impact + w.Corroboration * corroboration + w.Reach * reach + w.Urgency * urgency +
                     w.Credibility * credibility + w.Freshness * freshness + w.Novelty * novelty) / total;
        if (a.IsNoise) score *= 0.35;

        var bestTier = catalog.Count == 0 ? 3 : catalog.Min(s => s.Tier);
        // A lone report clears the floor only when the synthesis (not a keyword guess) judged it consequential.
        var tierLimit = story.Category == NewsCategory.Tech ? options.TechSingleSourceMinTier : options.SingleSourceMinTier;
        var meetsFloor = sources.Count >= options.MinSources ||
                         (a.FromSynthesis && bestTier <= tierLimit && a.Impact >= options.SingleSourceMinImpact);

        var components = new ScoreComponents(impact, corroboration, reach, urgency, credibility, freshness, novelty);
        return new StoryScore(Math.Round(score, 4), components, a, meetsFloor, sources.Count, regions, last,
            Reasons(a, sources.Count, regions, ageHours, story, now));
    }

    /// <summary>
    /// Plain-language reasons, each backed by a measured fact. The order is the order
    /// they're shown; the first is the headline reason.
    /// </summary>
    private static List<string> Reasons(Assessment a, int sources, int regions, double ageHours, StoryInput story, DateTimeOffset now)
    {
        var r = new List<string>();
        if (a.FromSynthesis && a.Impact >= 4)
            r.Add(a.Reach == Reach.Global ? "Assessed as high impact with global reach" : "Assessed as high impact");
        if (sources >= 3)
            r.Add(regions >= 3
                ? $"Reported independently by {sources} outlets in {regions} regions"
                : $"Reported independently by {sources} outlets");
        else if (sources == 2)
            r.Add("Confirmed by two independent outlets");
        if ((now - story.FirstSeen).TotalHours < 12)
            r.Add("New in the last 12 hours");
        else if (a.Development == Development.MajorUpdate && ageHours < 12)
            r.Add("Significant new development today");
        if (a.Urgency >= 4 && a.FromSynthesis)
            r.Add("Unfolding now");
        return r;
    }

    // ── Deterministic fallback ──────────────────────────────────────────────

    private static readonly string[] HighImpactCues =
    [
        " war ", " invasion ", " ceasefire ", " coup ", " earthquake ", " tsunami ", " pandemic ", " outbreak ", " sanctions ",
        " interest rate", " central bank", " federal reserve", " bank of canada", " election result", " wins election",
        " supreme court", " death toll", " killed ", " hurricane ", " nuclear ", " resigns ", " impeach", " martial law",
        " default ", " recession ", " ransomware ", " breach ", " zero-day", " antitrust ", " ban ",
    ];

    private static readonly string[] UrgentCues =
    [
        " breaking ", " live ", " evacuat", " warning ", " emergency ", " missile", " strike", " attack", " fire ", " flood",
        " storm ", " shooting", " explosion", " crash ",
    ];

    private static readonly string[] NoiseCues =
    [
        " deal ", " deals ", " discount", " sale ", " % off", " best ", " review ", " hands-on", " how to ", " quiz", " recipe",
        " horoscope", " podcast", " newsletter", " celebrity", " kardashian", " royal baby", " gift guide", " what to watch",
        " opinion ", " column", " letters ", " crossword", " wordle", " gallery", " in pictures", " the week in", " promo code",
        " coupon", " giveaway", " unboxing", " leak suggests", " rumor", " rumour", " teaser",
    ];

    public static Assessment Heuristic(StoryInput story, int regionCount)
    {
        var text = " " + string.Join(" ", story.Members.Select(m => Text.Normalize(m.Title + " " + m.Excerpt))) + " ";
        var titles = " " + string.Join(" ", story.Members.Select(m => Text.Normalize(m.Title))) + " ";
        var sources = story.Members.Select(m => m.SourceId).Distinct().Count();

        var impactHits = HighImpactCues.Count(c => text.Contains(c, StringComparison.Ordinal));
        var urgentHits = UrgentCues.Count(c => titles.Contains(c, StringComparison.Ordinal));
        var noiseHits = NoiseCues.Count(c => titles.Contains(c, StringComparison.Ordinal));

        var impact = 2 + Math.Min(2, impactHits) + (sources >= 5 ? 1 : 0);
        var urgency = 2 + Math.Min(2, urgentHits);
        var reach = regionCount >= 3 ? Reach.Global : regionCount == 2 ? Reach.International : Reach.National;
        var topics = Topics.Guess(story.Members[0].Title, string.Join(" ", story.Members.Select(m => m.Excerpt)), story.Category, 2);
        var canada = Topics.Guess(string.Join(" ", story.Members.Select(m => m.Title)), "", story.Category, 3).Contains("canada");

        return new Assessment(
            Math.Clamp(impact, 1, 5), Math.Clamp(urgency, 1, 5), reach, Development.New,
            IsNoise: noiseHits > 0 && impactHits == 0,
            CanadaRelevant: canada,
            Topics: topics,
            FromSynthesis: false);
    }
}
