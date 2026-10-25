namespace Orbit.Core.Editorial;

/// <summary>
/// Every threshold, weight and window the relevance engine uses. Bound from the
/// "Editorial" section of configuration so the filter can be tuned without code
/// changes; the defaults here are the shipped editorial policy and are also what
/// the /api/methodology endpoint publishes.
/// </summary>
public sealed class EditorialOptions
{
    public NewsOptions News { get; set; } = new();
    public MovieOptions Movies { get; set; } = new();
    public TvOptions Tv { get; set; } = new();
    public CultureOptions Culture { get; set; } = new();
    public BriefingOptions Briefing { get; set; } = new();
}

public sealed class NewsOptions
{
    /// <summary>Articles older than this are never ingested.</summary>
    public int MaxArticleAgeHours { get; set; } = 72;

    /// <summary>How long a story stays eligible for feeds after its last new report.</summary>
    public int StoryWindowHours { get; set; } = 60;

    /// <summary>Recency half-life per category, in hours.</summary>
    public double WorldHalfLifeHours { get; set; } = 20;
    public double TechHalfLifeHours { get; set; } = 30;

    /// <summary>Two stories whose synthesised headline and summary are this similar are merged.</summary>
    public double MergeSimilarity { get; set; } = 0.42;

    /// <summary>Minimum TF-IDF cosine similarity for an article to join a story.</summary>
    public double ClusterSimilarity { get; set; } = 0.30;

    /// <summary>Only compare against stories updated within this window.</summary>
    public int ClusterLookbackHours { get; set; } = 72;

    /// <summary>
    /// Evidence floor for a story to appear anywhere: either this many independent
    /// outlets, or one outlet of at least <see cref="SingleSourceMinTier"/> plus an
    /// impact assessment of <see cref="SingleSourceMinImpact"/> or more.
    /// </summary>
    public int MinSources { get; set; } = 2;
    public int SingleSourceMinTier { get; set; } = 1;

    /// <summary>Tech outlets break distinct stories more often than they corroborate each other, so tier 2 may stand alone there.</summary>
    public int TechSingleSourceMinTier { get; set; } = 2;
    public int SingleSourceMinImpact { get; set; } = 4;

    /// <summary>Signal weights. They are relative; the engine normalises them.</summary>
    public NewsWeights Weights { get; set; } = new();

    /// <summary>A story whose final relevance falls below this is not shown in feeds.</summary>
    public double FeedThreshold { get; set; } = 0.30;

    /// <summary>How many stories per category get an AI-assisted synthesis each cycle.</summary>
    public int SynthesisBudgetWorld { get; set; } = 36;
    public int SynthesisBudgetTech { get; set; } = 24;

    /// <summary>Don't re-synthesise a story more often than this, even if it grows.</summary>
    public int ResynthesisCooldownMinutes { get; set; } = 90;
}

public sealed class NewsWeights
{
    public double Impact { get; set; } = 0.26;
    public double Corroboration { get; set; } = 0.20;
    public double Reach { get; set; } = 0.14;
    public double Urgency { get; set; } = 0.12;
    public double Credibility { get; set; } = 0.10;
    public double Freshness { get; set; } = 0.12;
    public double Novelty { get; set; } = 0.06;

    /// <summary>Added for an explicit interest match; subtracted is handled by suppression.</summary>
    public double PersonalBoost { get; set; } = 0.10;
    public double CanadaBoost { get; set; } = 0.08;
}

public sealed class MovieOptions
{
    /// <summary>Films first released within this many days back (and up to <see cref="UpcomingDays"/> ahead) are candidates.</summary>
    public int ReleaseWindowDays { get; set; } = 150;
    public int UpcomingDays { get; set; } = 45;

    /// <summary>Wikipedia language editions with an article — a proxy for global reach. Below this a film is not considered.</summary>
    public int MinSitelinks { get; set; } = 12;

    /// <summary>Average daily English Wikipedia page views (last 30 days) needed for sustained-interest claims.</summary>
    public int SustainedInterestViews { get; set; } = 15000;

    /// <summary>Average daily views over the last 7 days for an "interest rising" claim, alongside <see cref="RisingRatio"/>.</summary>
    public int RisingMinViews { get; set; } = 20000;
    public double RisingRatio { get; set; } = 1.6;

    /// <summary>Worldwide gross, in USD, to be labelled a commercial hit.</summary>
    public long CommercialHitGross { get; set; } = 400_000_000;

    /// <summary>Critical acclaim: Rotten Tomatoes Tomatometer and/or Metacritic Metascore.</summary>
    public int AcclaimTomatometer { get; set; } = 90;
    public int AcclaimMetascore { get; set; } = 80;
    public int AcclaimMinViews { get; set; } = 4000;

    /// <summary>Audience favourite: TMDB user average with a minimum vote count (only when TMDB is configured).</summary>
    public double AudienceAverage { get; set; } = 7.6;
    public int AudienceMinVotes { get; set; } = 1500;

    /// <summary>Anticipated: unreleased, with this many average daily views.</summary>
    public int AnticipatedViews { get; set; } = 25000;

    /// <summary>A hard ceiling so the section stays curated, not a catalogue.</summary>
    public int MaxTitles { get; set; } = 12;
}

public sealed class TvOptions
{
    /// <summary>Shows with an episode in this window (days back / ahead) are candidates.</summary>
    public int AiringLookbackDays { get; set; } = 21;
    public int AiringLookaheadDays { get; set; } = 10;

    /// <summary>TVmaze popularity weight (0–100) a show must reach to be considered at all.</summary>
    public int MinTvmazeWeight { get; set; } = 92;

    public int SustainedInterestViews { get; set; } = 12000;
    public int RisingMinViews { get; set; } = 18000;
    public double RisingRatio { get; set; } = 1.6;

    /// <summary>Critical acclaim thresholds (via Wikidata review scores).</summary>
    public int AcclaimTomatometer { get; set; } = 90;
    public int AcclaimMetascore { get; set; } = 80;

    /// <summary>Current season audience rating from TVmaze episode ratings.</summary>
    public double SeasonRating { get; set; } = 8.0;
    public int SeasonRatedEpisodes { get; set; } = 2;

    public int MaxTitles { get; set; } = 12;
}

public sealed class BriefingOptions
{
    public int QuickLeadStories { get; set; } = 6;
    public int DeepLeadStories { get; set; } = 12;
    public int QuickEntertainment { get; set; } = 4;

    /// <summary>
    /// Personalisation never removes the world's most important stories: this many
    /// top stories per category are kept even if they match a suppressed topic.
    /// </summary>
    public int BaselineStories { get; set; } = 3;

    /// <summary>Reading speed used for the "minutes" estimate.</summary>
    public int WordsPerMinute { get; set; } = 230;
}

public sealed class CultureOptions
{
    /// <summary>Reports older than this aren't ingested, and trends quiet for longer leave the list.</summary>
    public int WindowDays { get; set; } = 7;

    /// <summary>Evidence floor: this many independent outlets, a Know Your Meme entry, or one outlet plus a measured platform signal.</summary>
    public int MinOutlets { get; set; } = 2;

    /// <summary>Explainer's 1–5 rubric: 2 = recognisable within a large online community.</summary>
    public int MinSignificance { get; set; } = 2;

    /// <summary>A Know Your Meme entry with no other coverage or signal needs at least this significance.</summary>
    public int KymOnlyMinSignificance { get; set; } = 3;

    /// <summary>Online controversies need wider relevance than other trends.</summary>
    public int ControversyMinSignificance { get; set; } = 3;

    public double RecencyHalfLifeHours { get; set; } = 60;

    /// <summary>Status thresholds.</summary>
    public int EmergingHours { get; set; } = 96;
    public int WidespreadOutlets { get; set; } = 3;
    public int FadingAfterHours { get; set; } = 96;

    /// <summary>A Mastodon hashtag counts as rising when today's accounts are this many times the prior six-day average.</summary>
    public double MastodonRisingRatio { get; set; } = 3.0;
    public int MastodonMinAccounts { get; set; } = 25;

    /// <summary>Trends that get an AI explainer per cycle, and how many reach the list and the brief.</summary>
    public int ExplainBudget { get; set; } = 24;
    public int MaxTrends { get; set; } = 12;
    public int BriefingTrends { get; set; } = 3;

    public CultureWeights Weights { get; set; } = new();
}

public sealed class CultureWeights
{
    public double Spread { get; set; } = 0.32;
    public double Velocity { get; set; } = 0.24;
    public double Recency { get; set; } = 0.18;
    public double Significance { get; set; } = 0.18;
    public double Novelty { get; set; } = 0.08;
}
