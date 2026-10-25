using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orbit.Api.Data;
using Orbit.Api.Providers.Ai;
using Orbit.Api.Providers.Culture;
using Orbit.Api.Providers.News;
using Orbit.Core;
using Orbit.Core.Culture;
using Orbit.Core.Editorial;
using Orbit.Core.News;

namespace Orbit.Api.Jobs;

public sealed record CultureReport(int NewArticles, int NewTrends, int Explained, int Qualifying, IReadOnlyList<string> SignalSources, IReadOnlyList<string> SignalErrors);

/// <summary>
/// One internet-culture cycle. Reporting and Know Your Meme entries are the candidates —
/// nothing becomes a trend because a platform says a word is popular. Platform trend data
/// (Bluesky, Mastodon, Google search trends, and Reddit when configured) is then matched
/// against each explained trend as evidence of spread and velocity.
/// </summary>
public sealed class CulturePipeline(
    OrbitDb db,
    ArticleIngestor ingestor,
    TrendWriter writer,
    IOptions<GeminiOptions> gemini,
    IEnumerable<ITrendSignalSource> signalSources,
    LeadImageFinder images,
    IOptions<EditorialOptions> editorial,
    TimeProvider clock,
    ILogger<CulturePipeline> log)
{
    private readonly CultureOptions _o = editorial.Value.Culture;
    private readonly NewsOptions _news = editorial.Value.News;

    public async Task<CultureReport> RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var (_, fresh, _) = await ingestor.IngestAsync([NewsCategory.Culture], _o.WindowDays * 24, now, ct, TrendRules.IsRetrospective);
        var newTrends = await ClusterAsync(fresh, now, ct);
        await AggregateAsync(now, ct);
        var explained = await ExplainAsync(now, ct);
        await MergeAsync(now, ct);
        var (sources, errors) = await ScoreAsync(now, ct);
        await FillImagesAsync(now, ct);
        await db.Trends.Where(t => t.LastReportAt < now.AddDays(-21)).ExecuteDeleteAsync(ct);
        var qualifying = await db.Trends.CountAsync(t => t.Qualifies, ct);
        log.LogInformation("Culture cycle: {New} new reports, {Trends} new trends, {Explained} explained, {Q} qualify", fresh.Count, newTrends, explained, qualifying);
        return new CultureReport(fresh.Count, newTrends, explained, qualifying, sources, errors);
    }

    // ── Cluster reports into trends ─────────────────────────────────────────

    private async Task<int> ClusterAsync(List<Article> fresh, DateTimeOffset now, CancellationToken ct)
    {
        if (fresh.Count == 0) return 0;
        var lookback = now.AddDays(-_o.WindowDays - 1);
        var existing = await db.Articles.AsNoTracking()
            .Where(a => a.Category == NewsCategory.Culture && a.StoryId != null && a.PublishedAt > lookback)
            .Select(a => new ClusterArticle(a.Id, a.SourceId, a.Title, a.Excerpt, a.PublishedAt, a.Category, a.StoryId))
            .ToListAsync(ct);
        var incoming = fresh.Select(a => new ClusterArticle(a.Id, a.SourceId, a.Title, a.Excerpt, a.PublishedAt, a.Category, null)).ToList();
        // Culture coverage is spread over days, not hours, so look further back than news does.
        var options = new NewsOptions { ClusterSimilarity = _news.ClusterSimilarity, ClusterLookbackHours = _o.WindowDays * 24 };
        var byId = fresh.ToDictionary(a => a.Id);
        var created = 0;
        foreach (var asg in new StoryClusterer(options).Assign(existing, incoming))
        {
            var a = byId[asg.ArticleId];
            a.StoryId = asg.ClusterId;
            if (!asg.NewCluster) continue;
            created++;
            db.Trends.Add(new Trend
            {
                Id = asg.ClusterId,
                FirstSeenAt = a.PublishedAt,
                LastReportAt = a.PublishedAt,
                Name = a.Title,
                Summary = a.Excerpt,
                ImageUrl = a.ImageUrl,
                ImageSourceId = a.ImageUrl is null ? null : a.SourceId,
                UpdatedAt = now,
            });
        }
        await db.SaveChangesAsync(ct);
        return created;
    }

    private async Task AggregateAsync(DateTimeOffset now, CancellationToken ct)
    {
        var since = now.AddDays(-_o.WindowDays - 1);
        var trends = await db.Trends.Where(t => t.LastReportAt > since).ToListAsync(ct);
        var ids = trends.Select(t => t.Id).ToList();
        var arts = (await db.Articles.AsNoTracking().Where(a => ids.Contains(a.StoryId!)).ToListAsync(ct))
            .GroupBy(a => a.StoryId!).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var t in trends)
        {
            if (!arts.TryGetValue(t.Id, out var list) || list.Count == 0) continue;
            t.SourceCount = list.Select(a => a.SourceId).Distinct().Count();
            t.LastReportAt = list.Max(a => a.PublishedAt);
            t.FirstSeenAt = list.Min(a => a.PublishedAt);
            t.DocumentedByKym = list.Any(a => a.SourceId == "kym");
            if (t.ImageUrl is null)
            {
                // Know Your Meme's image is usually the meme itself; prefer it.
                var img = list.Where(a => a.ImageUrl is not null).OrderBy(a => a.SourceId == "kym" ? 0 : 1).ThenBy(a => SourceCatalog.Find(a.SourceId)?.Tier ?? 3).FirstOrDefault();
                if (img is not null) { t.ImageUrl = img.ImageUrl; t.ImageSourceId = img.SourceId; }
            }
        }
        await db.SaveChangesAsync(ct);
    }

    // ── Explain ─────────────────────────────────────────────────────────────

    private async Task<int> ExplainAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (!writer.Available) return 0;
        var since = now.AddDays(-_o.WindowDays);
        var cooldown = now.AddHours(-3);
        // Spend explainer calls where the evidence is: Know Your Meme entries and multi-outlet coverage first.
        var candidates = await db.Trends
            .Where(t => t.LastReportAt > since && t.Safety != "excluded" && (t.IsInternetCulture || t.Explainer == null))
            .OrderByDescending(t => (t.DocumentedByKym ? 3 : 0) + t.SourceCount).ThenByDescending(t => t.LastReportAt)
            .Take(_o.ExplainBudget * 2).ToListAsync(ct);
        var ids = candidates.Select(t => t.Id).ToList();
        var arts = (await db.Articles.Where(a => ids.Contains(a.StoryId!)).ToListAsync(ct)).GroupBy(a => a.StoryId!).ToDictionary(g => g.Key, g => g.ToList());

        // Explanations written by a fallback model (when the primary's quota ran out) are redone
        // by the primary model later, so a busy day doesn't lock in a weaker classification.
        var primary = gemini.Value.Models.FirstOrDefault();
        var upgrades = await db.Trends
            .Where(t => t.LastReportAt > since && t.Explainer != null && t.SynthesizedAt < now.AddHours(-6) && t.Safety != "excluded")
            .ToListAsync(ct);
        upgrades = upgrades.Where(t => t.Explainer!.Model != primary).OrderByDescending(t => (t.DocumentedByKym ? 3 : 0) + t.SourceCount).Take(_o.ExplainBudget / 3).ToList();
        foreach (var u in upgrades.Where(u => candidates.All(c => c.Id != u.Id))) candidates.Add(u);
        var upgradeIds = upgrades.Select(u => u.Id).ToList();
        foreach (var a in await db.Articles.Where(a => upgradeIds.Contains(a.StoryId!)).ToListAsync(ct))
            if (!arts.TryGetValue(a.StoryId!, out var l)) arts[a.StoryId!] = [a]; else if (l.All(x => x.Id != a.Id)) l.Add(a);

        var queue = new List<TrendInput>();
        foreach (var t in candidates)
        {
            if (!arts.TryGetValue(t.Id, out var list)) continue;
            var key = string.Join(',', list.Select(a => a.Id).Order());
            var upgrade = upgrades.Contains(t);
            if (!upgrade && (t.SynthesisKey == key || t.SynthesizedAt > cooldown)) continue;
            var reports = list.GroupBy(a => a.SourceId).Select(g => g.OrderByDescending(a => a.PublishedAt).First())
                .OrderBy(a => a.SourceId == "kym" ? 0 : 1).ThenBy(a => SourceCatalog.Find(a.SourceId)?.Tier ?? 3)
                .Take(TrendWriter.ReportsPerTrend).ToList();
            queue.Add(new TrendInput(t.Id, reports));
            if (queue.Count >= _o.ExplainBudget) break;
        }

        var done = 0;
        var byId = candidates.ToDictionary(t => t.Id);
        foreach (var batch in queue.Chunk(TrendWriter.TrendsPerCall))
        {
            IReadOnlyList<TrendWriteResult> results;
            try { results = await writer.WriteAsync(batch, now, ct); }
            catch (GeminiUnavailableException ex) { log.LogWarning("Trend explainers stopped: {Reason}", ex.Message); break; }
            foreach (var r in results)
            {
                var t = byId[r.TrendId];
                var list = arts[r.TrendId];
                foreach (var a in list.Where(a => r.OutlierArticleIds.Contains(a.Id))) a.StoryId = null;
                // Know Your Meme documents internet culture by definition; the model only judges its significance.
                t.IsInternetCulture = r.IsInternetCulture || list.Any(a => a.SourceId == "kym");
                t.Kind = r.Kind;
                t.Name = r.Name;
                t.Summary = r.Explainer.WhatItIs;
                t.Explainer = r.Explainer;
                t.Keywords = r.Keywords.ToList();
                t.Significance = r.Significance;
                t.Resurfacing = r.Resurfacing;
                t.Safety = r.Safety;
                t.SafetyNote = r.SafetyNote;
                t.MerelyControversial = r.MerelyControversial;
                t.SynthesisKey = string.Join(',', list.Where(a => !r.OutlierArticleIds.Contains(a.Id)).Select(a => a.Id).Order());
                t.SynthesizedAt = now;
                done++;
            }
            await db.SaveChangesAsync(ct);
        }

        // Released outliers start their own trends next cycle.
        var orphans = await db.Articles.Where(a => a.Category == NewsCategory.Culture && a.StoryId == null && a.PublishedAt > since).ToListAsync(ct);
        if (orphans.Count > 0) await ClusterAsync(orphans, now, ct);
        return done;
    }

    private async Task MergeAsync(DateTimeOffset now, CancellationToken ct)
    {
        var trends = await db.Trends.Where(t => t.LastReportAt > now.AddDays(-_o.WindowDays) && t.Explainer != null).ToListAsync(ct);
        var merges = new StoryMerger(_news).Find(trends.Select(t => new MergeCandidate(t.Id, NewsCategory.Culture, t.Name, t.Summary, t.SourceCount, t.FirstSeenAt)).ToList());
        if (merges.Count == 0) return;
        var byId = trends.ToDictionary(t => t.Id);
        foreach (var m in merges)
        {
            await db.Articles.Where(a => a.StoryId == m.From).ExecuteUpdateAsync(u => u.SetProperty(a => a.StoryId, m.Into), ct);
            byId[m.Into].SynthesisKey = null;
            byId[m.Into].SynthesizedAt = null;
            db.Trends.Remove(byId[m.From]);
        }
        await db.SaveChangesAsync(ct);
        await AggregateAsync(now, ct);
    }

    // ── Signals and ranking ─────────────────────────────────────────────────

    private async Task<(List<string> Sources, List<string> Errors)> ScoreAsync(DateTimeOffset now, CancellationToken ct)
    {
        var raw = new List<RawSignal>();
        var used = new List<string>();
        var errors = new List<string>();
        foreach (var source in signalSources.Where(s => s.Configured))
        {
            try
            {
                var items = await source.FetchAsync(ct);
                raw.AddRange(items);
                used.Add(source.Platform);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException)
            {
                errors.Add($"{source.Platform}: {ex.Message}");
                log.LogWarning("Signal source {Platform} failed: {Error}", source.Platform, ex.Message);
            }
        }

        var scorer = new CultureScorer(_o);
        var trends = await db.Trends.Where(t => t.LastReportAt > now.AddDays(-_o.WindowDays - 1)).ToListAsync(ct);
        foreach (var t in trends)
        {
            var keywords = t.Keywords.Count > 0 ? t.Keywords : [];
            var matched = keywords.Count == 0 ? [] : raw
                .Where(s => TrendMatcher.Matches(keywords.Append(t.Name), s.Title, s.Context, s.IsHashtag))
                .GroupBy(s => s.Platform)
                .Select(g => g.OrderByDescending(s => s.Rising).First())   // one signal per platform: the strongest
                .Select(s => new PlatformSignal(s.Platform, s.Label, s.Detail, s.Rising, s.Url, s.Series))
                .ToList();
            t.Signals = matched;

            var verdict = scorer.Score(new TrendEvidence(
                t.SourceCount, t.DocumentedByKym, t.FirstSeenAt, t.LastReportAt, t.Significance,
                IsInternetCulture: t.Explainer is not null && (t.IsInternetCulture || t.DocumentedByKym),
                Excluded: t.Safety == "excluded",
                t.MerelyControversial, t.Resurfacing, matched, t.Kind), now);
            t.Qualifies = verdict.Qualifies;
            // Sensitive trends are listed with context, but never pushed to the top by their own heat.
            t.Score = t.Safety == "sensitive" ? Math.Round(verdict.Score * 0.75, 4) : verdict.Score;
            t.Status = verdict.Status;
            t.Reasons = verdict.Reasons.ToList();
            t.UpdatedAt = now;
        }
        await db.SaveChangesAsync(ct);
        return (used, errors);
    }

    private async Task FillImagesAsync(DateTimeOffset now, CancellationToken ct)
    {
        var top = await db.Trends.Where(t => t.Qualifies).OrderByDescending(t => t.Score).Take(_o.MaxTrends).ToListAsync(ct);
        var needing = top.Where(t => t.ImageUrl is null || LeadImageFinder.LooksSmall(t.ImageUrl)).ToList();
        if (needing.Count == 0) return;
        var ids = needing.Select(t => t.Id).ToList();
        var arts = (await db.Articles.AsNoTracking().Where(a => ids.Contains(a.StoryId!)).ToListAsync(ct)).GroupBy(a => a.StoryId!).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var t in needing)
            if (arts.TryGetValue(t.Id, out var list) && await images.FindAsync(list, ct) is { } found)
            {
                t.ImageUrl = found.Url;
                t.ImageSourceId = found.SourceId;
            }
        await db.SaveChangesAsync(ct);
    }
}
