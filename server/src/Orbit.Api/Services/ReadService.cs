using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orbit.Api.Contracts;
using Orbit.Api.Data;
using Orbit.Api.Jobs;
using Orbit.Api.Providers.Ai;
using Orbit.Api.Providers.Entertainment;
using Orbit.Core;
using Orbit.Core.Editorial;
using Orbit.Core.Culture;
using Orbit.Core.Entertainment;
using Orbit.Core.News;

namespace Orbit.Api.Services;

/// <summary>Builds the API's read models from the stored, already-ranked data.</summary>
public sealed class ReadService(
    OrbitDb db,
    IOptions<EditorialOptions> editorial,
    IOptions<SchedulingOptions> scheduling,
    GeminiClient gemini,
    TmdbClient tmdb,
    IEnumerable<Orbit.Api.Providers.Culture.ITrendSignalSource> signalSources,
    TimeProvider clock)
{
    private readonly EditorialOptions _o = editorial.Value;

    private sealed record Ranked(Story Story) : IRankable
    {
        public double Score => Story.Score;
        public IReadOnlyList<string> Topics => Story.Topics;
        public bool CanadaRelevant => Story.CanadaRelevant;
    }

    // ── Stories ─────────────────────────────────────────────────────────────

    private async Task<List<Story>> LiveStoriesAsync(NewsCategory? category, CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddHours(-_o.News.StoryWindowHours);
        var q = db.Stories.AsNoTracking().Where(s => s.LastReportAt > since && s.MeetsFloor && !s.IsNoise && s.Score >= _o.News.FeedThreshold);
        if (category is { } c) q = q.Where(s => s.Category == c);
        return await q.OrderByDescending(s => s.Score).Take(300).ToListAsync(ct);
    }

    private async Task<Dictionary<string, List<SourceRef>>> SourcesForAsync(IEnumerable<string> storyIds, CancellationToken ct)
    {
        var ids = storyIds.ToList();
        var rows = await db.Articles.AsNoTracking().Where(a => ids.Contains(a.StoryId!))
            .Select(a => new { a.StoryId, a.SourceId }).Distinct().ToListAsync(ct);
        return rows.GroupBy(r => r.StoryId!).ToDictionary(g => g.Key, g => g
            .Select(r => SourceCatalog.Find(r.SourceId)).Where(s => s is not null)
            .OrderBy(s => s!.Tier).Select(s => new SourceRef(s!.Id, s.Name, s.Tier)).ToList());
    }

    private StoryCard Card(Story s, List<SourceRef>? sources, bool deep)
    {
        var now = clock.GetUtcNow();
        var image = s.ImageUrl;
        var credit = s.ImageSourceId is { } src ? SourceCatalog.Find(src)?.Name : null;
        var significance = s.Impact >= 5 || s.Score >= 0.66 ? "major" : s.Score >= 0.5 ? "significant" : "notable";
        return new StoryCard(
            s.Id, s.Category.ToString().ToLowerInvariant(), s.Headline, s.Summary, image, credit,
            s.Topics.Select(Topics.Find).Where(t => t is not null).Select(t => new TopicRef(t!.Key, t.Label)).ToList(),
            s.SourceCount, sources ?? [], s.FirstSeenAt, s.LastReportAt, s.LastMaterialChangeAt,
            Developing: s.Urgency >= 4 && now - s.LastReportAt < TimeSpan.FromHours(6),
            WhyItMatters: string.IsNullOrWhiteSpace(s.Synthesis?.WhyItMatters) ? null : s.Synthesis!.WhyItMatters,
            Background: deep ? s.Synthesis?.Background : null,
            ChangeNote: now - s.LastMaterialChangeAt < TimeSpan.FromHours(18) ? s.ChangeNote : null,
            Reasons: s.Reasons, Synthesized: s.Synthesis is not null, CanadaRelevant: s.CanadaRelevant,
            Significance: significance);
    }

    public async Task<StoryFeed> FeedAsync(NewsCategory category, string? topic, ReaderPreferences prefs, int page, int pageSize, CancellationToken ct)
    {
        var stories = await LiveStoriesAsync(category, ct);
        var ranked = new Personalizer(_o).Rank(stories.Select(s => new Ranked(s)), prefs).Select(x => x.Item.Story).ToList();
        var topics = ranked.SelectMany(s => s.Topics).GroupBy(t => t).OrderByDescending(g => g.Count())
            .Select(g => Topics.Find(g.Key)).Where(t => t is not null && (t.Category == category || t.Key == "canada"))
            .Select(t => new TopicRef(t!.Key, t.Label)).ToList();
        if (topic is not null) ranked = ranked.Where(s => s.Topics.Contains(topic)).ToList();

        var slice = ranked.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var sources = await SourcesForAsync(slice.Select(s => s.Id), ct);
        return new StoryFeed(category.ToString().ToLowerInvariant(),
            slice.Select(s => Card(s, sources.GetValueOrDefault(s.Id), deep: false)).ToList(),
            topics, ranked.Count, page, pageSize, await StatusAsync(ct));
    }

    public async Task<StoryDetail?> StoryAsync(string id, CancellationToken ct)
    {
        var s = await db.Stories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return null;
        var articles = await db.Articles.AsNoTracking().Where(a => a.StoryId == id).OrderByDescending(a => a.PublishedAt).ToListAsync(ct);
        var reports = articles
            .Select(a => (Article: a, Source: SourceCatalog.Find(a.SourceId)))
            .Where(x => x.Source is not null)
            .OrderBy(x => x.Source!.Tier).ThenByDescending(x => x.Article.PublishedAt)
            .Select(x => new ReportDto(x.Source!.Id, x.Source.Name, x.Source.Tier, x.Source.Region, x.Article.Title, x.Article.Url,
                x.Article.Excerpt, x.Article.PublishedAt, x.Article.UpdatedAt))
            .ToList();
        var sources = reports.Select(r => new SourceRef(r.SourceId, r.SourceName, r.Tier)).DistinctBy(r => r.Id).ToList();

        // Related: recent stories sharing a topic and some headline vocabulary.
        var since = clock.GetUtcNow().AddDays(-7);
        var pool = await db.Stories.AsNoTracking()
            .Where(x => x.Id != id && x.LastReportAt > since && x.MeetsFloor && !x.IsNoise && x.Topics.Any(t => s.Topics.Contains(t)))
            .OrderByDescending(x => x.Score).Take(60).ToListAsync(ct);
        // Related means the same actors or place, not just the same vocabulary.
        var mine = Text.Tokens(s.Headline + " " + s.Summary).ToHashSet();
        var myEntities = Text.Entities(s.Headline + ". " + s.Summary);
        var related = pool
            .Select(x => (Story: x, Overlap: Text.Tokens(x.Headline + " " + x.Summary).Distinct().Count(mine.Contains),
                Shared: Text.Entities(x.Headline + ". " + x.Summary).Count(myEntities.Contains)))
            .Where(x => x.Shared >= 2 || (x.Shared >= 1 && x.Overlap >= 4))
            .Select(x => (x.Story, Overlap: x.Overlap + x.Shared * 3))
            .OrderByDescending(x => x.Overlap).ThenByDescending(x => x.Story.Score)
            .Take(4).Select(x => x.Story).ToList();
        var relatedSources = await SourcesForAsync(related.Select(r => r.Id), ct);

        var syn = s.Synthesis;
        SourceRef Ref(string sid) => sources.FirstOrDefault(x => x.Id == sid) ?? new SourceRef(sid, SourceCatalog.Find(sid)?.Name ?? sid, SourceCatalog.Find(sid)?.Tier ?? 3);

        return new StoryDetail(
            Card(s, sources, deep: true),
            syn?.KeyFacts.Select(f => new FactDto(f.Text, f.Kind, f.Sources.Select(Ref).ToList())).ToList() ?? [],
            syn?.WhatChanged,
            syn?.Uncertain ?? [],
            syn?.Implications,
            syn?.WatchNext ?? [],
            syn?.Perspectives.Select(p => new PerspectiveDto(Ref(p.SourceId), p.Angle)).ToList() ?? [],
            new AssessmentDto(
                s.Impact switch { >= 5 => "Very high", 4 => "High", 3 => "Moderate", 2 => "Limited", _ => "Minor" },
                s.Urgency switch { >= 5 => "Unfolding now", 4 => "Developing", 3 => "This week", _ => "No time pressure" },
                s.Reach switch { Reach.Global => "Global", Reach.International => "International", Reach.National => "National", _ => "Local" },
                s.Development switch { Development.New => "New story", Development.MajorUpdate => "Major development", Development.MinorUpdate => "Minor update", _ => "Ongoing" }),
            reports,
            related.Select(r => Card(r, relatedSources.GetValueOrDefault(r.Id), false)).ToList(),
            syn?.Model, s.SynthesizedAt);
    }

    // ── Briefing ────────────────────────────────────────────────────────────

    public async Task<Briefing> BriefingAsync(bool deep, ReaderPreferences prefs, bool culture, CancellationToken ct)
    {
        var b = _o.Briefing;
        var stories = await LiveStoriesAsync(null, ct);
        var ranked = new Personalizer(_o).Rank(stories.Select(s => new Ranked(s)), prefs).Select(x => x.Item.Story).ToList();

        var topCount = deep ? b.DeepLeadStories : b.QuickLeadStories;
        var lead = ranked.FirstOrDefault();
        var rest = ranked.Skip(1).ToList();

        // Balance: the briefing needs both the world and technology, whatever the raw order says.
        var minTech = deep ? 3 : 2;
        var minWorld = deep ? 5 : 3;
        var top = new List<Story>();
        top.AddRange(rest.Where(s => s.Category == NewsCategory.World).Take(minWorld));
        top.AddRange(rest.Where(s => s.Category == NewsCategory.Tech).Take(minTech));
        foreach (var s in rest)
        {
            if (top.Count >= topCount - 1) break;
            if (!top.Contains(s)) top.Add(s);
        }
        // Canada: if the reader wants Canadian coverage, make sure the top Canadian story is in.
        if (prefs.CanadaFocus && lead?.CanadaRelevant != true && !top.Any(s => s.CanadaRelevant))
        {
            var canadian = rest.FirstOrDefault(s => s.CanadaRelevant && s.Score >= _o.News.FeedThreshold + 0.08);
            if (canadian is not null) top.Add(canadian);
        }
        top = top.OrderBy(ranked.IndexOf).ToList();

        var used = top.Select(s => s.Id).Append(lead?.Id).ToHashSet();
        var also = rest.Where(s => !used.Contains(s.Id)).Take(deep ? 8 : 4).ToList();

        var screenLimit = deep ? 6 : b.QuickEntertainment;
        var screen = await db.Titles.AsNoTracking().Where(t => t.Qualifies && !t.Upcoming)
            .OrderByDescending(t => t.Rank).Take(24).ToListAsync(ct);
        // Interleave film and TV, newest qualifiers first among equals.
        var films = screen.Where(t => t.Kind == TitleKind.Movie).ToList();
        var shows = screen.Where(t => t.Kind == TitleKind.Tv).ToList();
        var mixed = new List<Title>();
        for (var i = 0; mixed.Count < screenLimit && (i < films.Count || i < shows.Count); i++)
        {
            if (i < shows.Count) mixed.Add(shows[i]);
            if (mixed.Count < screenLimit && i < films.Count) mixed.Add(films[i]);
        }

        var all = new[] { lead }.Where(x => x is not null).Select(x => x!).Concat(top).Concat(also).ToList();
        var sources = await SourcesForAsync(all.Select(s => s.Id), ct);
        var leadCard = lead is null ? null : Card(lead, sources.GetValueOrDefault(lead.Id), deep);
        var topCards = top.Select(s => Card(s, sources.GetValueOrDefault(s.Id), deep)).ToList();
        var alsoCards = also.Select(s => Card(s, sources.GetValueOrDefault(s.Id), false)).ToList();
        var screenCards = mixed.Select(TitleCard).ToList();
        // The brief's culture section is the light counterpoint: no sensitive trends there.
        var cultureCards = culture ? await TopTrendsAsync(_o.Culture.BriefingTrends, ct, includeSensitive: false) : [];

        var words = new[] { leadCard }.Concat(topCards).Where(c => c is not null)
            .Sum(c => Text.WordCount(c!.Headline) + Text.WordCount(c.Summary) + Text.WordCount(c.WhyItMatters) + Text.WordCount(c.Background))
            + alsoCards.Sum(c => Text.WordCount(c.Headline))
            + screenCards.Sum(c => Text.WordCount(c.Name) + Text.WordCount(c.Overview) + 12)
            + cultureCards.Sum(c => Text.WordCount(c.Name) + Text.WordCount(c.Summary));
        var minutes = Math.Max(1, (int)Math.Round(words / (double)b.WordsPerMinute));

        return new Briefing(clock.GetUtcNow(), deep ? "deep" : "quick", minutes, leadCard, topCards, alsoCards, screenCards, cultureCards,
            stories.Count(s => s.Category == NewsCategory.World), stories.Count(s => s.Category == NewsCategory.Tech),
            await StatusAsync(ct));
    }

    // ── Internet culture ────────────────────────────────────────────────────

    private async Task<List<TrendCard>> TopTrendsAsync(int take, CancellationToken ct, bool includeSensitive = true)
    {
        var since = clock.GetUtcNow().AddDays(-_o.Culture.WindowDays);
        var q = db.Trends.AsNoTracking().Where(t => t.Qualifies && t.LastReportAt > since);
        if (!includeSensitive) q = q.Where(t => t.Safety != "sensitive");
        var trends = await q.OrderByDescending(t => t.Score).Take(take).ToListAsync(ct);
        // A sensitive trend never takes the lead position, whatever its score: the highest
        // non-sensitive trend leads and the rest keep their order.
        var lead = trends.FindIndex(t => t.Safety != "sensitive");
        if (lead > 0)
        {
            var first = trends[lead];
            trends.RemoveAt(lead);
            trends.Insert(0, first);
        }
        var sources = await SourcesForAsync(trends.Select(t => t.Id), ct);
        return trends.Select(t => TrendCardOf(t, sources.GetValueOrDefault(t.Id))).ToList();
    }

    private static string? StatusKey(TrendStatus? s) => s switch
    {
        TrendStatus.Emerging => "emerging", TrendStatus.Spreading => "spreading", TrendStatus.Widespread => "widespread",
        TrendStatus.Fading => "fading", TrendStatus.Resurfacing => "resurfacing", _ => null,
    };

    private static string? KindKey(TrendKind? k) => k switch
    {
        TrendKind.Meme => "meme", TrendKind.ViralMoment => "viral-moment", TrendKind.Slang => "slang",
        TrendKind.CreatorTrend => "creator-trend", TrendKind.OnlineControversy => "online-controversy", _ => null,
    };

    private static TrendCard TrendCardOf(Trend t, List<SourceRef>? sources) => new(
        t.Id, t.Name, KindKey(t.Kind), t.Summary, t.ImageUrl,
        t.ImageSourceId is { } src ? SourceCatalog.Find(src)?.Name : null,
        StatusKey(t.Status),
        t.Signals.Select(s => new SignalDto(s.Platform, s.Label, s.Detail, s.Rising, s.Url, s.Series)).ToList(),
        t.SourceCount, sources ?? [], t.DocumentedByKym, t.Safety == "sensitive", t.Resurfacing, t.FirstSeenAt, t.LastReportAt);

    /// <summary>What ORBIT can and can't see, stated plainly on the Culture page.</summary>
    public TrendCoverage Coverage()
    {
        var names = new Dictionary<string, string>
        {
            ["bluesky"] = "Bluesky trending topics",
            ["mastodon"] = "Mastodon trending hashtags",
            ["google-trends"] = "Google trending searches (US, Canada, UK)",
            ["reddit"] = "Reddit r/OutOfTheLoop",
        };
        var sources = signalSources.ToList();
        var checkedList = new List<string> { "Know Your Meme entries and explainers", "Internet-culture reporting from 12 outlets" };
        checkedList.AddRange(sources.Where(s => s.Configured).Select(s => names.GetValueOrDefault(s.Platform, s.Platform)));
        return new TrendCoverage(
            checkedList,
            sources.Where(s => !s.Configured).Select(s => names.GetValueOrDefault(s.Platform, s.Platform)).ToList(),
            ["TikTok", "Instagram", "X", "YouTube"]);
    }

    public async Task<TrendFeed> TrendsAsync(CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddDays(-_o.Culture.WindowDays);
        var considered = await db.Trends.CountAsync(t => t.LastReportAt > since && t.Explainer != null, ct);
        return new TrendFeed(await TopTrendsAsync(_o.Culture.MaxTrends, ct), considered, Coverage(), await StatusAsync(ct));
    }

    public async Task<TrendDetail?> TrendAsync(string id, CancellationToken ct)
    {
        var t = await db.Trends.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null || t.Safety == "excluded") return null;
        var articles = await db.Articles.AsNoTracking().Where(a => a.StoryId == id).ToListAsync(ct);
        var reports = articles
            .Select(a => (Article: a, Source: SourceCatalog.Find(a.SourceId)))
            .Where(x => x.Source is not null)
            .OrderBy(x => x.Article.SourceId == "kym" ? 0 : 1).ThenBy(x => x.Source!.Tier).ThenByDescending(x => x.Article.PublishedAt)
            .Select(x => new ReportDto(x.Source!.Id, x.Source.Name, x.Source.Tier, x.Source.Region, x.Article.Title, x.Article.Url,
                x.Article.Excerpt, x.Article.PublishedAt, x.Article.UpdatedAt))
            .ToList();
        var sources = reports.Select(r => new SourceRef(r.SourceId, r.SourceName, r.Tier)).DistinctBy(r => r.Id).ToList();
        var related = (await TopTrendsAsync(8, ct)).Where(r => r.Id != id).Take(3).ToList();
        var e = t.Explainer;
        var origin = e?.Origin is { } o
            ? new OriginDto(o.Text, o.Certainty, o.SourceId is null ? null : SourceCatalog.Find(o.SourceId)?.Name, o.Url)
            : null;
        return new TrendDetail(
            TrendCardOf(t, sources), e?.WhatItIs ?? t.Summary, origin, e?.Meaning, e?.HowUsed, e?.WhyNow, t.SafetyNote,
            t.Reasons, reports, related, t.Qualifies, e?.Model, e?.GeneratedAt);
    }

    // ── Titles ──────────────────────────────────────────────────────────────

    private static readonly Dictionary<TitleLabel, string> LabelNames = new()
    {
        [TitleLabel.CommercialHit] = "Commercial hit",
        [TitleLabel.CriticallyAcclaimed] = "Critically acclaimed",
        [TitleLabel.AudienceFavourite] = "Audience favourite",
        [TitleLabel.CulturalPhenomenon] = "Cultural phenomenon",
        [TitleLabel.RisingInterest] = "Interest rising",
        [TitleLabel.Anticipated] = "Highly anticipated",
        [TitleLabel.AcclaimedSeason] = "Acclaimed season",
        [TitleLabel.MajorNewSeason] = "Major new season",
        [TitleLabel.WidelyFollowed] = "Widely followed",
    };

    public static TitleCard TitleCard(Title t)
    {
        var d = t.Data;
        return new TitleCard(
            t.Id, t.Kind == TitleKind.Movie ? "movie" : "tv", t.Name, t.Year, d.PosterUrl, d.BackdropUrl, d.ImageCredit, d.Genres,
            d.RuntimeMinutes, d.Overview,
            t.Labels.Select(l => new LabelDto(Camel(l.ToString()), LabelNames[l])).ToList(),
            t.Reasons, t.ReceptionNote,
            d.Reviews.Select(r => new ReviewDto(r.Outlet, r.Display, r.Normalized, r.AsOf)).ToList(),
            d.Status, d.Network, d.NetworkIsStreaming, d.Format, d.ReleaseDate, t.Upcoming, d.CurrentSeason, d.NextEpisodeDate,
            d.Providers.ToDictionary(kv => kv.Key, kv => kv.Value.Select(p => new ProviderDto(p.Name, p.Type, p.LogoUrl)).ToList()),
            t.FirstQualifiedAt, t.UpdatedAt);
    }

    private static string Camel(string s) => char.ToLowerInvariant(s[0]) + s[1..];

    public async Task<TitleFeed> TitlesAsync(TitleKind kind, CancellationToken ct)
    {
        var rows = await db.Titles.AsNoTracking().Where(t => t.Kind == kind).ToListAsync(ct);
        var max = kind == TitleKind.Movie ? _o.Movies.MaxTitles : _o.Tv.MaxTitles;
        var qualifying = rows.Where(t => t.Qualifies && !t.Upcoming).OrderByDescending(t => t.Rank).Take(max).Select(TitleCard).ToList();
        var upcoming = rows.Where(t => t.Qualifies && t.Upcoming).OrderBy(t => t.Data.ReleaseDate).Take(6).Select(TitleCard).ToList();
        return new TitleFeed(kind == TitleKind.Movie ? "movie" : "tv", qualifying, upcoming, rows.Count, await StatusAsync(ct));
    }

    public async Task<TitleDetail?> TitleAsync(string id, CancellationToken ct)
    {
        var t = await db.Titles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return null;
        var d = t.Data;
        var s = t.Signals;
        return new TitleDetail(TitleCard(t), d.Directors, d.Cast, d.Links.Select(l => new LinkDto(l.Label, l.Url)).ToList(),
            new EvidenceDto(s?.ViewsLast30, s?.ViewsLast7, s?.ViewsPrior23, s?.Sitelinks, d.WorldwideGross, d.GrossAsOf, s?.TvmazeWeight,
                s?.SeasonRating, s?.SeasonRatedEpisodes, d.ViewsSeries),
            d.SeasonPremiere, d.LastEpisodeDate, d.NextEpisodeLabel, d.OverviewSource, d.ProvidersSource, t.Qualifies);
    }

    // ── Search ──────────────────────────────────────────────────────────────

    public async Task<SearchResults> SearchAsync(string query, string? type, CancellationToken ct)
    {
        var q = query.Trim();
        var hits = new List<SearchHit>();
        if (q.Length < 2) return new SearchResults(q, hits);
        var since = clock.GetUtcNow().AddDays(-21);

        if (type is null or "all" or "world" or "tech")
        {
            var stories = db.Stories.AsNoTracking().Where(s => s.LastReportAt > since && s.MeetsFloor);
            if (type is "world") stories = stories.Where(s => s.Category == NewsCategory.World);
            if (type is "tech") stories = stories.Where(s => s.Category == NewsCategory.Tech);
            var found = await stories
                .Where(s => EF.Functions.ToTsVector("english", s.Headline + " " + s.Summary).Matches(EF.Functions.WebSearchToTsQuery("english", q))
                            || EF.Functions.ILike(s.Headline, "%" + q + "%"))
                .OrderByDescending(s => s.Score).Take(25)
                .Select(s => new { s.Id, s.Headline, s.Summary, s.ImageUrl, s.LastReportAt, s.Category, s.IsNoise })
                .ToListAsync(ct);
            hits.AddRange(found.Where(s => !s.IsNoise).Select(s => new SearchHit("story", s.Id, s.Headline, Text.Truncate(s.Summary, 160), s.ImageUrl, s.LastReportAt, s.Category.ToString().ToLowerInvariant())));
        }
        if (type is null or "all" or "culture")
        {
            var norm = Text.Normalize(q);
            var trends = await db.Trends.AsNoTracking()
                .Where(t => t.Qualifies && t.LastReportAt > since && (EF.Functions.ILike(t.Name, "%" + q + "%") || EF.Functions.ILike(t.Summary, "%" + q + "%") || t.Keywords.Any(k => k.Contains(norm))))
                .OrderByDescending(t => t.Score).Take(12).ToListAsync(ct);
            hits.AddRange(trends.Select(t => new SearchHit("trend", t.Id, t.Name, Text.Truncate(t.Summary, 160), t.ImageUrl, t.LastReportAt, "culture")));
        }
        if (type is null or "all" or "movie" or "tv")
        {
            var titles = db.Titles.AsNoTracking().Where(t => t.Qualifies);
            if (type is "movie") titles = titles.Where(t => t.Kind == TitleKind.Movie);
            if (type is "tv") titles = titles.Where(t => t.Kind == TitleKind.Tv);
            var found = await titles.Where(t => EF.Functions.ILike(t.Name, "%" + q + "%")).Take(15).ToListAsync(ct);
            // Genres and premises live in JSON; match them in memory over the small qualifying set.
            var all = await titles.ToListAsync(ct);
            var norm = Text.Normalize(q);
            found.AddRange(all.Where(t => !found.Contains(t) &&
                (t.Data.Genres.Any(g => Text.Normalize(g).Contains(norm)) || Text.Normalize(t.Data.Overview).Contains(norm) || t.Data.Cast.Any(c => Text.Normalize(c).Contains(norm)))));
            hits.AddRange(found.DistinctBy(t => t.Id).Select(t => new SearchHit(t.Kind == TitleKind.Movie ? "movie" : "tv", t.Id, t.Name,
                string.Join(" · ", new[] { t.Year?.ToString(), string.Join(", ", t.Data.Genres.Take(2)) }.Where(x => !string.IsNullOrEmpty(x))),
                t.Data.PosterUrl, t.UpdatedAt, null)));
        }
        return new SearchResults(q, hits);
    }

    // ── Status ──────────────────────────────────────────────────────────────

    public async Task<DataStatus> StatusAsync(CancellationToken ct)
    {
        var runs = await db.IngestionRuns.AsNoTracking()
            .Where(r => r.Status == "ok" || r.Status == "partial")
            .GroupBy(r => r.Job).Select(g => new { g.Key, Last = g.Max(r => r.FinishedAt) }).ToListAsync(ct);
        var news = runs.FirstOrDefault(r => r.Key == IngestionCoordinator.NewsJob)?.Last;
        var ent = runs.FirstOrDefault(r => r.Key == IngestionCoordinator.EntertainmentJob)?.Last;
        var culture = runs.FirstOrDefault(r => r.Key == IngestionCoordinator.CultureJob)?.Last;
        var now = clock.GetUtcNow();
        var stale = news is null || now - news > TimeSpan.FromMinutes(scheduling.Value.NewsIntervalMinutes * 6);

        var notices = new List<string>();
        if (news is null) notices.Add("News has not been fetched yet.");
        else if (stale) notices.Add($"News was last refreshed {Ago(now - news.Value)} ago.");
        if (!gemini.Configured) notices.Add("AI-assisted summaries are off; stories show the publisher's own excerpt.");
        if (!tmdb.Configured) notices.Add("Streaming availability isn't verified (no TMDB key configured).");
        return new DataStatus("live", news, ent, culture, gemini.Configured, tmdb.Configured, stale, notices);
    }

    public async Task<SystemStatus> SystemAsync(IngestionCoordinator coordinator, CancellationToken ct)
    {
        var runs = await db.IngestionRuns.AsNoTracking().OrderByDescending(r => r.StartedAt).Take(12)
            .Select(r => new RunDto(r.Job, r.StartedAt, r.FinishedAt, r.Status, r.Items, r.Detail)).ToListAsync(ct);
        var feeds = await db.FeedStatuses.AsNoTracking().ToListAsync(ct);
        return new SystemStatus(await StatusAsync(ct), runs,
            feeds.OrderBy(f => f.SourceId).Select(f => new FeedHealth(f.SourceId, SourceCatalog.Find(f.SourceId)?.Name ?? f.SourceId, f.Url,
                f.LastSuccessAt, f.LastErrorAt, f.LastError, f.LastItemCount)).ToList(),
            coordinator.IsRunning(IngestionCoordinator.NewsJob), coordinator.IsRunning(IngestionCoordinator.EntertainmentJob));
    }

    private static string Ago(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours} h" : $"{(int)t.TotalMinutes} min";
}
