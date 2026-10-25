using Orbit.Core.Entertainment;
using Orbit.Core.News;

namespace Orbit.Api.Data;

public sealed class Article
{
    public required string Id { get; set; }            // stable hash of the canonical URL
    public required string SourceId { get; set; }
    public NewsCategory Category { get; set; }
    public required string Url { get; set; }
    public required string Title { get; set; }
    public string Excerpt { get; set; } = "";
    public string? ImageUrl { get; set; }
    public string? FeedTopic { get; set; }
    public DateTimeOffset PublishedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    public string? StoryId { get; set; }
}

public sealed class Story
{
    public required string Id { get; set; }
    public NewsCategory Category { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastReportAt { get; set; }

    /// <summary>When the story last gained a new outlet or a major development — not just a re-publish.</summary>
    public DateTimeOffset LastMaterialChangeAt { get; set; }

    public string Headline { get; set; } = "";
    public string Summary { get; set; } = "";
    public string? ImageUrl { get; set; }
    public string? ImageSourceId { get; set; }

    public StorySynthesis? Synthesis { get; set; }
    public string? SynthesisKey { get; set; }
    public DateTimeOffset? SynthesizedAt { get; set; }

    public double Score { get; set; }
    public bool MeetsFloor { get; set; }
    public int SourceCount { get; set; }
    public int RegionCount { get; set; }
    public int Impact { get; set; }
    public int Urgency { get; set; }
    public Reach Reach { get; set; }
    public Development Development { get; set; }
    public bool IsNoise { get; set; }
    public bool CanadaRelevant { get; set; }
    public List<string> Topics { get; set; } = [];
    public List<string> Reasons { get; set; } = [];
    public string? ChangeNote { get; set; }
}

/// <summary>An AI-assisted synthesis, constrained to the reports it was given; see StorySynthesizer.</summary>
public sealed class StorySynthesis
{
    public string Headline { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<SynthFact> KeyFacts { get; set; } = [];
    public string WhyItMatters { get; set; } = "";
    public string? WhatChanged { get; set; }
    public List<string> Uncertain { get; set; } = [];
    public string? Background { get; set; }
    public string? Implications { get; set; }
    public List<string> WatchNext { get; set; } = [];
    public List<SynthPerspective> Perspectives { get; set; } = [];
    public string Model { get; set; } = "";
    public DateTimeOffset GeneratedAt { get; set; }
}

public sealed class SynthFact
{
    public string Text { get; set; } = "";
    /// <summary>"fact" — reported as established; "claim" — attributed to a party.</summary>
    public string Kind { get; set; } = "fact";
    public List<string> Sources { get; set; } = [];
}

public sealed class SynthPerspective
{
    public string SourceId { get; set; } = "";
    public string Angle { get; set; } = "";
}

public sealed class Title
{
    public required string Id { get; set; }             // "film-Q123" / "tv-4567"
    public TitleKind Kind { get; set; }
    public required string Name { get; set; }
    public int? Year { get; set; }
    public TitleData Data { get; set; } = new();
    public TitleSignals? Signals { get; set; }
    public bool Qualifies { get; set; }
    public bool Upcoming { get; set; }
    public double Rank { get; set; }
    public List<TitleLabel> Labels { get; set; } = [];
    public List<string> Reasons { get; set; } = [];
    public string? ReceptionNote { get; set; }
    public DateTimeOffset FirstQualifiedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class TitleData
{
    public string? Overview { get; set; }
    public string? OverviewSource { get; set; }
    public List<string> Genres { get; set; } = [];
    public int? RuntimeMinutes { get; set; }
    public string? PosterUrl { get; set; }
    public string? BackdropUrl { get; set; }
    public string? ImageCredit { get; set; }
    public DateOnly? ReleaseDate { get; set; }
    public string? Status { get; set; }                 // "In theatres", "Streaming", "Airing", "Ended", "Upcoming"
    public string? Network { get; set; }
    public bool NetworkIsStreaming { get; set; }
    public string? Format { get; set; }                 // "Weekly · 8 episodes" etc.
    public int? CurrentSeason { get; set; }
    public DateOnly? SeasonPremiere { get; set; }
    public DateOnly? NextEpisodeDate { get; set; }
    public string? NextEpisodeLabel { get; set; }
    public DateOnly? LastEpisodeDate { get; set; }
    public List<string> Directors { get; set; } = [];
    public List<string> Cast { get; set; } = [];
    public List<ReviewScore> Reviews { get; set; } = [];
    public long? WorldwideGross { get; set; }
    public string? GrossAsOf { get; set; }
    /// <summary>Availability by region code. A region absent from the map means "not verified", never "unavailable".</summary>
    public Dictionary<string, List<WatchProvider>> Providers { get; set; } = [];
    public string? ProvidersSource { get; set; }
    public List<TitleLink> Links { get; set; } = [];
    public string? WikidataId { get; set; }
    public string? WikipediaTitle { get; set; }
    public int? TmdbId { get; set; }
    public int? TvmazeId { get; set; }
    public string? ImdbId { get; set; }
    public List<int> ViewsSeries { get; set; } = [];  // last 30 days of daily page views, oldest first
}

public sealed record WatchProvider(string Name, string Type, string? LogoUrl);

public sealed record TitleLink(string Label, string Url);

public sealed class IngestionRun
{
    public long Id { get; set; }
    public required string Job { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public string Status { get; set; } = "running";    // running | ok | partial | failed
    public int Items { get; set; }
    public string? Detail { get; set; }
}

public sealed class FeedStatus
{
    public required string Url { get; set; }
    public required string SourceId { get; set; }
    public DateTimeOffset? LastSuccessAt { get; set; }
    public DateTimeOffset? LastErrorAt { get; set; }
    public string? LastError { get; set; }
    public int LastItemCount { get; set; }
}
