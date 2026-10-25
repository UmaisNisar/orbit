using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orbit.Api.Data;
using Orbit.Api.Providers.Ai;
using Orbit.Api.Providers.News;
using Orbit.Core.Editorial;
using Orbit.Core.News;

namespace Orbit.Api.Jobs;

public sealed record PipelineReport(int Fetched, int NewArticles, int NewStories, int Synthesized, int FeedErrors, string? Note);

/// <summary>
/// One news cycle: fetch every feed, store new articles, cluster them into stories,
/// score every live story, synthesise the most important, find lead images, prune.
/// Each stage tolerates partial failure — a dead feed or an AI outage degrades the
/// briefing, it doesn't stop it.
/// </summary>
public sealed class NewsPipeline(
    OrbitDb db,
    IHttpClientFactory httpFactory,
    StorySynthesizer synthesizer,
    LeadImageFinder images,
    IOptions<EditorialOptions> editorial,
    TimeProvider clock,
    ILogger<NewsPipeline> log)
{
    private readonly NewsOptions _o = editorial.Value.News;

    public async Task<PipelineReport> RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var (items, feedErrors) = await FetchAllAsync(now, ct);
        var newArticles = await StoreAsync(items, now, ct);
        var newStories = await ClusterAsync(newArticles, now, ct);
        await ScoreAsync(now, ct);
        var merged = await MergeAsync(now, ct);
        var synthesized = await SynthesizeAsync(now, ct);
        merged += await MergeAsync(now, ct);
        if (synthesized > 0 || merged > 0) await ScoreAsync(now, ct);
        await images.FillAsync(ct);
        await PruneAsync(now, ct);

        log.LogInformation("News cycle: {Fetched} items, {New} new articles, {Stories} new stories, {Synth} synthesised, {Errors} feed errors",
            items.Count, newArticles.Count, newStories, synthesized, feedErrors);
        return new PipelineReport(items.Count, newArticles.Count, newStories, synthesized, feedErrors,
            synthesizer.Available ? null : "AI synthesis not configured; showing publisher excerpts");
    }

    // ── 1. Fetch ────────────────────────────────────────────────────────────

    private sealed record Fetched(NewsSource Source, SourceFeed Feed, FeedItem Item);

    private async Task<(List<Fetched> Items, int Errors)> FetchAllAsync(DateTimeOffset now, CancellationToken ct)
    {
        var http = httpFactory.CreateClient("feeds");
        var bag = new ConcurrentBag<Fetched>();
        var statuses = new ConcurrentDictionary<string, FeedStatus>();
        var feeds = SourceCatalog.All.SelectMany(s => s.Feeds.Select(f => (Source: s, Feed: f))).ToList();

        await Parallel.ForEachAsync(feeds, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct }, async (pair, token) =>
        {
            var status = new FeedStatus { Url = pair.Feed.Url, SourceId = pair.Source.Id };
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
                cts.CancelAfter(TimeSpan.FromSeconds(25));
                var xml = await http.GetStringAsync(pair.Feed.Url, cts.Token);
                var parsed = FeedReader.Parse(xml);
                foreach (var item in parsed) bag.Add(new Fetched(pair.Source, pair.Feed, item));
                status.LastSuccessAt = now;
                status.LastItemCount = parsed.Count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
            {
                status.LastErrorAt = now;
                status.LastError = ex.GetType().Name + ": " + Truncate(ex.Message, 200);
                log.LogWarning("Feed {Url} failed: {Error}", pair.Feed.Url, status.LastError);
            }
            statuses[pair.Feed.Url] = status;
        });

        var existing = await db.FeedStatuses.ToDictionaryAsync(f => f.Url, ct);
        foreach (var s in statuses.Values)
        {
            if (!existing.TryGetValue(s.Url, out var row)) { db.FeedStatuses.Add(s); continue; }
            if (s.LastSuccessAt is not null) { row.LastSuccessAt = s.LastSuccessAt; row.LastItemCount = s.LastItemCount; }
            if (s.LastErrorAt is not null) { row.LastErrorAt = s.LastErrorAt; row.LastError = s.LastError; }
        }
        await db.SaveChangesAsync(ct);
        return (bag.ToList(), statuses.Values.Count(s => s.LastErrorAt is not null));
    }

    // ── 2. Store ────────────────────────────────────────────────────────────

    private async Task<List<Article>> StoreAsync(List<Fetched> items, DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = now.AddHours(-_o.MaxArticleAgeHours);
        var candidates = new Dictionary<string, Article>();
        foreach (var f in items)
        {
            var published = f.Item.PublishedAt ?? f.Item.UpdatedAt;
            // Undated items can't be placed in time honestly; skip them.
            if (published is null || published < cutoff) continue;
            if (published > now.AddMinutes(30)) published = now; // clock-skewed feeds
            if (IsBoilerplate(f.Item.Title)) continue;

            var url = FeedReader.Canonical(f.Item.Url);
            var id = FeedReader.IdFor(url);
            if (candidates.ContainsKey(id)) continue; // same URL in two of a publisher's feeds
            candidates[id] = new Article
            {
                Id = id,
                SourceId = f.Source.Id,
                Category = f.Feed.Category,
                Url = url,
                Title = f.Item.Title,
                Excerpt = f.Item.Excerpt,
                ImageUrl = SafeImage(f.Item.ImageUrl),
                FeedTopic = f.Feed.DefaultTopic,
                PublishedAt = published.Value,
                UpdatedAt = f.Item.UpdatedAt is { } u && u > published.Value.AddMinutes(5) ? u : null,
                FetchedAt = now,
            };
        }

        var ids = candidates.Keys.ToList();
        var known = await db.Articles.Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        var fresh = new List<Article>();
        foreach (var (id, a) in candidates)
        {
            if (known.TryGetValue(id, out var row))
            {
                // Track publisher updates without treating them as new reports.
                if (a.UpdatedAt is { } upd && (row.UpdatedAt is null || upd > row.UpdatedAt)) row.UpdatedAt = upd;
                if (row.ImageUrl is null && a.ImageUrl is not null) row.ImageUrl = a.ImageUrl;
                continue;
            }
            // Same headline from the same publisher under a different URL is a duplicate, not corroboration.
            fresh.Add(a);
        }

        var titleKeys = fresh.Select(a => a.SourceId + "|" + a.Title).ToList();
        var since = now.AddHours(-_o.MaxArticleAgeHours);
        var dupes = await db.Articles.Where(a => a.PublishedAt > since && titleKeys.Contains(a.SourceId + "|" + a.Title))
            .Select(a => a.SourceId + "|" + a.Title).ToListAsync(ct);
        var dupeSet = dupes.ToHashSet();
        fresh = fresh.Where(a => !dupeSet.Contains(a.SourceId + "|" + a.Title)).ToList();

        db.Articles.AddRange(fresh);
        await db.SaveChangesAsync(ct);
        return fresh;
    }

    private static bool IsBoilerplate(string title)
    {
        var t = title.ToLowerInvariant();
        return t.StartsWith("quiz:") || t.StartsWith("crossword") || t.Contains("newsletter") || t.StartsWith("the morning:") ||
               t.StartsWith("wordle") || t.StartsWith("letters:") || t.Contains("horoscope") || t.StartsWith("photos:");
    }

    private static string? SafeImage(string? url) =>
        url is not null && Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http")
            ? FeedReader.SizeImage(u.ToString().Replace("http://", "https://"))
            : null;

    // ── 3. Cluster ──────────────────────────────────────────────────────────

    private async Task<int> ClusterAsync(List<Article> fresh, DateTimeOffset now, CancellationToken ct)
    {
        if (fresh.Count == 0) return 0;
        var lookback = now.AddHours(-_o.ClusterLookbackHours - 12);
        var existing = await db.Articles.AsNoTracking()
            .Where(a => a.StoryId != null && a.PublishedAt > lookback)
            .Select(a => new ClusterArticle(a.Id, a.SourceId, a.Title, a.Excerpt, a.PublishedAt, a.Category, a.StoryId))
            .ToListAsync(ct);
        var incoming = fresh.Select(a => new ClusterArticle(a.Id, a.SourceId, a.Title, a.Excerpt, a.PublishedAt, a.Category, null)).ToList();

        var assignments = new StoryClusterer(_o).Assign(existing, incoming);
        var byId = fresh.ToDictionary(a => a.Id);
        var newStories = 0;
        var touched = new HashSet<string>();
        foreach (var asg in assignments)
        {
            var article = byId[asg.ArticleId];
            article.StoryId = asg.ClusterId;
            touched.Add(asg.ClusterId);
            if (asg.NewCluster)
            {
                newStories++;
                db.Stories.Add(new Story
                {
                    Id = asg.ClusterId,
                    Category = article.Category,
                    FirstSeenAt = article.PublishedAt,
                    LastReportAt = article.PublishedAt,
                    LastMaterialChangeAt = article.PublishedAt,
                    Headline = article.Title,
                    Summary = article.Excerpt,
                    ImageUrl = article.ImageUrl,
                    ImageSourceId = article.ImageUrl is null ? null : article.SourceId,
                });
            }
        }
        await db.SaveChangesAsync(ct);

        // An existing story that gains a new outlet has materially changed.
        var touchedIds = touched.ToList();
        var stories = await db.Stories.Where(s => touchedIds.Contains(s.Id)).ToListAsync(ct);
        var sourcesByStory = await db.Articles.Where(a => touchedIds.Contains(a.StoryId!))
            .GroupBy(a => a.StoryId!).Select(g => new { g.Key, Sources = g.Select(a => a.SourceId).Distinct().Count(), Last = g.Max(a => a.PublishedAt) })
            .ToDictionaryAsync(x => x.Key, ct);
        foreach (var s in stories)
        {
            if (!sourcesByStory.TryGetValue(s.Id, out var agg)) continue;
            if (agg.Sources > s.SourceCount && s.SourceCount > 0) s.LastMaterialChangeAt = agg.Last;
            s.LastReportAt = agg.Last;
            s.SourceCount = agg.Sources;
        }
        await db.SaveChangesAsync(ct);
        return newStories;
    }

    // ── 4. Score ────────────────────────────────────────────────────────────

    private async Task ScoreAsync(DateTimeOffset now, CancellationToken ct)
    {
        var since = now.AddHours(-_o.StoryWindowHours - 24);
        var stories = await db.Stories.Where(s => s.LastReportAt > since).ToListAsync(ct);
        var ids = stories.Select(s => s.Id).ToList();
        var members = (await db.Articles.AsNoTracking().Where(a => ids.Contains(a.StoryId!)).ToListAsync(ct))
            .GroupBy(a => a.StoryId!).ToDictionary(g => g.Key, g => g.ToList());
        var scorer = new NewsScorer(_o);

        foreach (var s in stories)
        {
            if (!members.TryGetValue(s.Id, out var arts) || arts.Count == 0) { s.Score = 0; s.MeetsFloor = false; continue; }
            Assessment? synthesised = s.Synthesis is null ? null : new Assessment(
                s.Impact, s.Urgency, s.Reach, s.Development, s.IsNoise, s.CanadaRelevant, s.Topics, true);
            var input = new StoryInput(s.Category,
                arts.Select(a => new StoryMember(a.SourceId, a.Title, a.Excerpt, a.PublishedAt)).ToList(),
                s.FirstSeenAt, synthesised);
            var score = scorer.Score(input, now);

            s.Score = score.Score;
            s.MeetsFloor = score.MeetsEvidenceFloor;
            s.SourceCount = score.SourceCount;
            s.RegionCount = score.RegionCount;
            s.LastReportAt = score.LastReportAt;
            s.Reasons = score.Reasons.ToList();
            if (s.Synthesis is null)
            {
                s.Impact = score.Assessment.Impact;
                s.Urgency = score.Assessment.Urgency;
                s.Reach = score.Assessment.Reach;
                s.Development = score.Assessment.Development;
                s.IsNoise = score.Assessment.IsNoise;
                s.CanadaRelevant = score.Assessment.CanadaRelevant;
                var feedTopics = arts.Select(a => a.FeedTopic).Where(t => t is not null).Select(t => t!);
                s.Topics = score.Assessment.Topics.Concat(feedTopics).Distinct().Take(3).ToList();

                // Without a synthesis, the most credible outlet's own headline and excerpt lead.
                var lead = arts.OrderBy(a => SourceCatalog.Find(a.SourceId)?.Tier ?? 3).ThenBy(a => a.PublishedAt).First();
                s.Headline = lead.Title;
                s.Summary = lead.Excerpt;
            }
            if (s.ImageUrl is null)
            {
                var withImage = arts.Where(a => a.ImageUrl is not null)
                    .OrderBy(a => SourceCatalog.Find(a.SourceId)?.Tier ?? 3).FirstOrDefault();
                if (withImage is not null) { s.ImageUrl = withImage.ImageUrl; s.ImageSourceId = withImage.SourceId; }
            }
        }
        await db.SaveChangesAsync(ct);
    }

    // ── 5. Synthesise ───────────────────────────────────────────────────────

    private async Task<int> SynthesizeAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (!synthesizer.Available) return 0;
        var since = now.AddHours(-_o.StoryWindowHours);
        var cooldown = now.AddMinutes(-_o.ResynthesisCooldownMinutes);

        var candidates = new List<Story>();
        foreach (var (cat, budget) in new[] { (NewsCategory.World, _o.SynthesisBudgetWorld), (NewsCategory.Tech, _o.SynthesisBudgetTech) })
        {
            candidates.AddRange(await db.Stories
                .Where(s => s.Category == cat && s.LastReportAt > since && s.MeetsFloor && !s.IsNoise)
                .OrderByDescending(s => s.Score).Take(budget).ToListAsync(ct));
        }
        // Single-source stories can't clear the evidence floor without a synthesis judging their
        // impact, so give the most promising recent ones in each section a look.
        foreach (var (cat, take) in new[] { (NewsCategory.World, 10), (NewsCategory.Tech, 16) })
        {
            candidates.AddRange(await db.Stories
                .Where(s => s.Category == cat && s.LastReportAt > now.AddHours(-18) && !s.MeetsFloor && s.Synthesis == null && s.SourceCount == 1)
                .OrderByDescending(s => s.Score).Take(take).ToListAsync(ct));
        }

        var ids = candidates.Select(s => s.Id).Distinct().ToList();
        var members = (await db.Articles.Where(a => ids.Contains(a.StoryId!)).ToListAsync(ct))
            .GroupBy(a => a.StoryId!).ToDictionary(g => g.Key, g => g.ToList());

        var queue = new List<SynthesisInput>();
        foreach (var s in candidates.DistinctBy(s => s.Id))
        {
            if (!members.TryGetValue(s.Id, out var arts)) continue;
            var key = SynthesisKey(arts);
            if (s.SynthesisKey == key) continue;
            if (s.SynthesizedAt > cooldown) continue;
            var reports = arts
                .GroupBy(a => a.SourceId).Select(g => g.OrderByDescending(a => a.PublishedAt).First())
                .OrderBy(a => SourceCatalog.Find(a.SourceId)?.Tier ?? 3).ThenByDescending(a => a.PublishedAt)
                .Take(StorySynthesizer.ReportsPerStory).ToList();
            queue.Add(new SynthesisInput(s.Id, s.Category, reports, s.Synthesis));
        }

        var done = 0;
        var byId = candidates.DistinctBy(s => s.Id).ToDictionary(s => s.Id);
        foreach (var batch in queue.Chunk(StorySynthesizer.StoriesPerCall))
        {
            IReadOnlyList<SynthesisResult> results;
            try
            {
                results = await synthesizer.SynthesizeAsync(batch, now, ct);
            }
            catch (GeminiUnavailableException ex)
            {
                log.LogWarning("Synthesis stopped: {Reason}", ex.Message);
                break;
            }

            foreach (var r in results)
            {
                var s = byId[r.StoryId];
                var arts = members[r.StoryId];
                if (r.OutlierArticleIds.Count > 0)
                {
                    // Misclustered reports are released; the next cycle re-clusters them.
                    foreach (var a in arts.Where(a => r.OutlierArticleIds.Contains(a.Id))) a.StoryId = null;
                    arts = arts.Where(a => !r.OutlierArticleIds.Contains(a.Id)).ToList();
                }
                var previousHeadline = s.Synthesis?.Headline;
                s.Synthesis = r.Synthesis;
                s.SynthesisKey = SynthesisKey(arts);
                s.SynthesizedAt = now;
                s.Headline = r.Synthesis.Headline;
                s.Summary = r.Synthesis.Summary;
                s.Category = r.Category;
                s.Impact = r.Assessment.Impact;
                s.Urgency = r.Assessment.Urgency;
                s.Reach = r.Assessment.Reach;
                s.Development = r.Assessment.Development;
                s.IsNoise = r.Assessment.IsNoise;
                s.CanadaRelevant = r.Assessment.CanadaRelevant;
                if (r.Assessment.Topics.Count > 0) s.Topics = r.Assessment.Topics.ToList();
                if (r.Assessment.Development == Development.MajorUpdate)
                {
                    s.LastMaterialChangeAt = arts.Max(a => a.PublishedAt);
                    s.ChangeNote = r.Synthesis.WhatChanged;
                }
                done++;
                if (r.DroppedFacts > 0)
                    log.LogInformation("Story {Id}: dropped {N} ungrounded statements (was: {Prev})", s.Id, r.DroppedFacts, previousHeadline);
            }
            await db.SaveChangesAsync(ct);
        }

        // Orphaned articles (released outliers) are re-clustered on the next cycle.
        var orphans = await db.Articles.Where(a => a.StoryId == null && a.PublishedAt > now.AddHours(-_o.MaxArticleAgeHours)).ToListAsync(ct);
        if (orphans.Count > 0) await ClusterAsync(orphans, now, ct);
        return done;
    }

    // ── Merge duplicates ────────────────────────────────────────────────────

    private async Task<int> MergeAsync(DateTimeOffset now, CancellationToken ct)
    {
        var since = now.AddHours(-_o.StoryWindowHours);
        var stories = await db.Stories.Where(s => s.LastReportAt > since && !s.IsNoise)
            .OrderByDescending(s => s.Score).Take(400).ToListAsync(ct);
        var merges = new StoryMerger(_o).Find(stories
            .Select(s => new MergeCandidate(s.Id, s.Category, s.Headline, s.Summary, s.SourceCount, s.FirstSeenAt)).ToList());
        if (merges.Count == 0) return 0;

        var byId = stories.ToDictionary(s => s.Id);
        foreach (var m in merges)
        {
            await db.Articles.Where(a => a.StoryId == m.From).ExecuteUpdateAsync(u => u.SetProperty(a => a.StoryId, m.Into), ct);
            var into = byId[m.Into];
            var from = byId[m.From];
            into.FirstSeenAt = from.FirstSeenAt < into.FirstSeenAt ? from.FirstSeenAt : into.FirstSeenAt;
            into.LastMaterialChangeAt = now;
            into.SynthesisKey = null;   // re-synthesise with the combined reporting
            into.SynthesizedAt = null;
            db.Stories.Remove(from);
            log.LogInformation("Merged story {From} into {Into}: {Headline}", m.From, m.Into, into.Headline);
        }
        await db.SaveChangesAsync(ct);

        var ids = merges.Select(m => m.Into).Distinct().ToList();
        var counts = await db.Articles.Where(a => ids.Contains(a.StoryId!)).GroupBy(a => a.StoryId!)
            .Select(g => new { g.Key, Sources = g.Select(a => a.SourceId).Distinct().Count() }).ToListAsync(ct);
        foreach (var c in counts) byId[c.Key].SourceCount = c.Sources;
        await db.SaveChangesAsync(ct);
        return merges.Count;
    }

    private static string SynthesisKey(IEnumerable<Article> arts) =>
        string.Join(',', arts.Select(a => a.SourceId).Distinct().Order()) + "#" + arts.Count();

    // ── 6. Prune ────────────────────────────────────────────────────────────

    private async Task PruneAsync(DateTimeOffset now, CancellationToken ct)
    {
        var articleCutoff = now.AddDays(-21);
        var storyCutoff = now.AddDays(-21);
        await db.Articles.Where(a => a.PublishedAt < articleCutoff).ExecuteDeleteAsync(ct);
        await db.Stories.Where(s => s.LastReportAt < storyCutoff).ExecuteDeleteAsync(ct);
        await db.IngestionRuns.Where(r => r.StartedAt < now.AddDays(-14)).ExecuteDeleteAsync(ct);
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n];
}
