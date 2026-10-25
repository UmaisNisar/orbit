namespace Orbit.Api.Contracts;

// These records are the public API contract; web/src/lib/types.ts mirrors them.

public sealed record SourceRef(string Id, string Name, int Tier);

public sealed record TopicRef(string Key, string Label);

public sealed record StoryCard(
    string Id,
    string Category,
    string Headline,
    string Summary,
    string? ImageUrl,
    string? ImageCredit,
    IReadOnlyList<TopicRef> Topics,
    int SourceCount,
    IReadOnlyList<SourceRef> Sources,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastReportAt,
    DateTimeOffset LastMaterialChangeAt,
    bool Developing,
    string? WhyItMatters,
    string? Background,
    string? ChangeNote,
    IReadOnlyList<string> Reasons,
    bool Synthesized,
    bool CanadaRelevant,
    string Significance);

public sealed record ReportDto(
    string SourceId, string SourceName, int Tier, string Region, string Title, string Url, string Excerpt,
    DateTimeOffset PublishedAt, DateTimeOffset? UpdatedAt);

public sealed record FactDto(string Text, string Kind, IReadOnlyList<SourceRef> Sources);

public sealed record PerspectiveDto(SourceRef Source, string Angle);

public sealed record AssessmentDto(string Impact, string Urgency, string Reach, string Development);

public sealed record StoryDetail(
    StoryCard Story,
    IReadOnlyList<FactDto> KeyFacts,
    string? WhatChanged,
    IReadOnlyList<string> Uncertain,
    string? Implications,
    IReadOnlyList<string> WatchNext,
    IReadOnlyList<PerspectiveDto> Perspectives,
    AssessmentDto Assessment,
    IReadOnlyList<ReportDto> Reports,
    IReadOnlyList<StoryCard> Related,
    string? SynthesisModel,
    DateTimeOffset? SynthesizedAt);

public sealed record LabelDto(string Key, string Label);

public sealed record ReviewDto(string Outlet, string Display, int Normalized, DateOnly? AsOf);

public sealed record ProviderDto(string Name, string Type, string? LogoUrl);

public sealed record TitleCard(
    string Id,
    string Kind,
    string Name,
    int? Year,
    string? PosterUrl,
    string? BackdropUrl,
    string? ImageCredit,
    IReadOnlyList<string> Genres,
    int? RuntimeMinutes,
    string? Overview,
    IReadOnlyList<LabelDto> Labels,
    IReadOnlyList<string> Reasons,
    string? ReceptionNote,
    IReadOnlyList<ReviewDto> Reviews,
    string? Status,
    string? Network,
    bool NetworkIsStreaming,
    string? Format,
    DateOnly? ReleaseDate,
    bool Upcoming,
    int? CurrentSeason,
    DateOnly? NextEpisodeDate,
    IReadOnlyDictionary<string, List<ProviderDto>> Providers,
    DateTimeOffset FirstQualifiedAt,
    DateTimeOffset UpdatedAt);

public sealed record EvidenceDto(
    double? ViewsLast30, double? ViewsLast7, double? ViewsPrior, int? Sitelinks, long? WorldwideGross, string? GrossAsOf,
    int? TvmazeWeight, double? SeasonRating, int? SeasonRatedEpisodes, IReadOnlyList<int> ViewsSeries);

public sealed record LinkDto(string Label, string Url);

public sealed record TitleDetail(
    TitleCard Title,
    IReadOnlyList<string> Directors,
    IReadOnlyList<string> Cast,
    IReadOnlyList<LinkDto> Links,
    EvidenceDto Evidence,
    DateOnly? SeasonPremiere,
    DateOnly? LastEpisodeDate,
    string? NextEpisodeLabel,
    string? OverviewSource,
    string? ProvidersSource,
    bool Qualifies);

public sealed record DataStatus(
    string Mode,
    DateTimeOffset? NewsUpdatedAt,
    DateTimeOffset? EntertainmentUpdatedAt,
    DateTimeOffset? CultureUpdatedAt,
    bool AiSynthesis,
    bool StreamingAvailability,
    bool Stale,
    IReadOnlyList<string> Notices);

public sealed record Briefing(
    DateTimeOffset GeneratedAt,
    string Depth,
    int ReadingMinutes,
    StoryCard? Lead,
    IReadOnlyList<StoryCard> Top,
    IReadOnlyList<StoryCard> AlsoNotable,
    IReadOnlyList<TitleCard> Screen,
    IReadOnlyList<TrendCard> Culture,
    int WorldCount,
    int TechCount,
    DataStatus Status);

public sealed record StoryFeed(
    string Category,
    IReadOnlyList<StoryCard> Stories,
    IReadOnlyList<TopicRef> Topics,
    int Total,
    int Page,
    int PageSize,
    DataStatus Status);

public sealed record TitleFeed(
    string Kind,
    IReadOnlyList<TitleCard> Titles,
    IReadOnlyList<TitleCard> Upcoming,
    int CandidatesConsidered,
    DataStatus Status);

public sealed record SearchHit(string Type, string Id, string Title, string? Subtitle, string? ImageUrl, DateTimeOffset? Date, string? Category);

public sealed record SearchResults(string Query, IReadOnlyList<SearchHit> Hits);

public sealed record FeedHealth(string SourceId, string SourceName, string Url, DateTimeOffset? LastSuccessAt, DateTimeOffset? LastErrorAt, string? LastError, int LastItemCount);

public sealed record RunDto(string Job, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string Status, int Items, string? Detail);

public sealed record SystemStatus(DataStatus Data, IReadOnlyList<RunDto> RecentRuns, IReadOnlyList<FeedHealth> Feeds, bool NewsRunning, bool EntertainmentRunning);

public sealed record SignalDto(string Platform, string Label, string Detail, bool Rising, string? Url, IReadOnlyList<int>? Series);

public sealed record TrendCard(
    string Id,
    string Name,
    string? Kind,
    string Summary,
    string? ImageUrl,
    string? ImageCredit,
    string? Status,
    IReadOnlyList<SignalDto> Signals,
    int SourceCount,
    IReadOnlyList<SourceRef> Sources,
    bool DocumentedByKym,
    bool Sensitive,
    bool Resurfacing,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastReportAt);

public sealed record OriginDto(string Text, string Certainty, string? SourceName, string? Url);

public sealed record TrendDetail(
    TrendCard Trend,
    string WhatItIs,
    OriginDto? Origin,
    string? Meaning,
    string? HowUsed,
    string? WhyNow,
    string? SafetyNote,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<ReportDto> Reports,
    IReadOnlyList<TrendCard> Related,
    bool Qualifies,
    string? Model,
    DateTimeOffset? ExplainedAt);

public sealed record TrendCoverage(IReadOnlyList<string> Checked, IReadOnlyList<string> NotConfigured, IReadOnlyList<string> NotAvailable);

public sealed record TrendFeed(IReadOnlyList<TrendCard> Trends, int Considered, TrendCoverage Coverage, DataStatus Status);
