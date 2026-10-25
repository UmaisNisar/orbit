using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Orbit.Api.Data;
using Orbit.Api.Providers.Ai;
using Orbit.Api.Providers.Entertainment;
using Orbit.Core;
using Orbit.Core.Editorial;
using Orbit.Core.Entertainment;

namespace Orbit.Api.Jobs;

/// <summary>
/// Finds the films and series that clear ORBIT's must-watch bar. Candidates come from
/// Wikidata (films released in the window, with Wikipedia articles in many languages)
/// and TVmaze (series with episodes airing now); every signal used to judge them is a
/// public measurement — page views, recorded review scores, infobox box office, viewer
/// episode ratings — and the reasons shown to readers are built from those numbers.
/// </summary>
public sealed class EntertainmentPipeline(
    OrbitDb db,
    WikimediaClient wiki,
    TvmazeClient tvmaze,
    TmdbClient tmdb,
    TitleWriter writer,
    IOptions<EditorialOptions> editorial,
    TimeProvider clock,
    ILogger<EntertainmentPipeline> log)
{
    private const string RottenTomatoes = "Q105584";
    private const string Metacritic = "Q150248";
    private readonly EditorialOptions _o = editorial.Value;

    public sealed record Report(int Movies, int Tv, string? MovieError, string? TvError);

    /// <summary>Films and series are independent: one provider failing doesn't stop the other.</summary>
    public async Task<Report> RunAsync(CancellationToken ct)
    {
        int movies = 0, tv = 0;
        string? movieError = null, tvError = null;
        try { movies = await MoviesAsync(ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Movie cycle failed"); movieError = ex.Message; db.ChangeTracker.Clear(); }
        try { tv = await TvAsync(ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "TV cycle failed"); tvError = ex.Message; }
        if (movieError is not null && tvError is not null) throw new InvalidOperationException($"Film: {movieError}; TV: {tvError}");
        return new Report(movies, tv, movieError, tvError);
    }

    // ── Movies ──────────────────────────────────────────────────────────────

    private sealed class FilmCandidate
    {
        public required string Qid;
        public required string Name;
        public DateOnly First;
        public DateOnly? UsRelease;
        public int Sitelinks;
        public string? EnwikiTitle;
        public int? TmdbId;
        public string? Imdb;
        public int? DurationMinutes;
        public List<string> Genres = [];
        public int? Tomatometer; public DateOnly? TomatometerAsOf;
        public int? Metascore; public DateOnly? MetascoreAsOf;
        public List<int>? Views;
    }

    public async Task<int> MoviesAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var mo = _o.Movies;
        var start = today.AddDays(-mo.ReleaseWindowDays);
        var end = today.AddDays(mo.UpcomingDays);

        var candidateRows = await wiki.SparqlAsync($$"""
            SELECT ?film (MIN(?all) AS ?first) (SAMPLE(?sl) AS ?links) WHERE {
              ?film wdt:P577 ?d . FILTER(?d >= "{{start:yyyy-MM-dd}}T00:00:00Z"^^xsd:dateTime && ?d <= "{{end:yyyy-MM-dd}}T00:00:00Z"^^xsd:dateTime)
              VALUES ?cls { wd:Q11424 wd:Q29168811 wd:Q202866 wd:Q24869 }
              ?film wdt:P31 ?cls ; wikibase:sitelinks ?sl . FILTER(?sl >= {{mo.MinSitelinks}})
              ?film wdt:P577 ?all .
            } GROUP BY ?film HAVING (MIN(?all) >= "{{start:yyyy-MM-dd}}T00:00:00Z"^^xsd:dateTime)
            ORDER BY DESC(?links) LIMIT 150
            """, ct);

        var films = new Dictionary<string, FilmCandidate>();
        foreach (var r in candidateRows)
        {
            var qid = r.Qid("film")!;
            films[qid] = new FilmCandidate
            {
                Qid = qid, Name = qid,
                First = ParseDate(r["first"]) ?? today,
                Sitelinks = int.Parse(r["links"] ?? "0", CultureInfo.InvariantCulture),
            };
        }
        if (films.Count == 0) { log.LogWarning("No film candidates from Wikidata"); return 0; }

        var values = string.Join(' ', films.Keys.Select(q => "wd:" + q));
        var details = await wiki.SparqlAsync($$"""
            SELECT ?film ?filmLabel ?enwiki ?tmdb ?imdb ?dur (GROUP_CONCAT(DISTINCT ?genreLabel; separator="|") AS ?genres) WHERE {
              VALUES ?film { {{values}} }
              OPTIONAL { ?enwiki schema:about ?film ; schema:isPartOf <https://en.wikipedia.org/> . }
              OPTIONAL { ?film wdt:P4947 ?tmdb }
              OPTIONAL { ?film wdt:P345 ?imdb }
              OPTIONAL { ?film wdt:P2047 ?dur }
              OPTIONAL { ?film wdt:P136 ?genre . ?genre rdfs:label ?genreLabel FILTER(LANG(?genreLabel) = "en") }
              SERVICE wikibase:label { bd:serviceParam wikibase:language "en". }
            } GROUP BY ?film ?filmLabel ?enwiki ?tmdb ?imdb ?dur
            """, ct);
        foreach (var r in details)
        {
            if (!films.TryGetValue(r.Qid("film")!, out var f)) continue;
            f.Name = r["filmLabel"] ?? f.Name;
            f.EnwikiTitle ??= r["enwiki"] is { } u ? Uri.UnescapeDataString(u[(u.LastIndexOf("/wiki/", StringComparison.Ordinal) + 6)..]).Replace('_', ' ') : null;
            f.TmdbId ??= int.TryParse(r["tmdb"], out var t) ? t : null;
            f.Imdb ??= r["imdb"];
            f.DurationMinutes ??= double.TryParse(r["dur"], CultureInfo.InvariantCulture, out var d) ? (int)d : null;
            if (r["genres"] is { Length: > 0 } g)
                f.Genres = g.Split('|').Select(CleanGenre).Where(x => x is not null).Select(x => x!).Distinct()
                    .OrderBy(GenreRank).Take(3).ToList();
        }

        await ReviewsAsync(films, values, ct);
        await UsReleaseAsync(films, values, ct);

        // Page views: one call per film, a few at a time.
        var yesterday = today.AddDays(-1);
        await Parallel.ForEachAsync(films.Values.Where(f => f.EnwikiTitle is not null),
            new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = ct },
            async (f, token) => f.Views = (await wiki.PageviewsAsync(f.EnwikiTitle!, yesterday, 30, token))?.ToList());

        var scorer = new TitleScorer(_o);
        var now = clock.GetUtcNow();
        var existing = await db.Titles.Where(t => t.Kind == TitleKind.Movie).ToDictionaryAsync(t => t.Id, ct);
        var seen = new HashSet<string>();
        var qualifying = 0;

        // Only spend detail calls on films with real attention.
        var shortlist = films.Values
            .Where(f => f.EnwikiTitle is not null && f.Views is not null && f.Name != f.Qid)
            .Where(f => Avg(f.Views!, 30) >= 2500 || (IsUpcoming(f, today) && Avg(f.Views!, 7) >= 5000))
            .ToList();

        var enriched = new ConcurrentDictionary<string, (PageSummary? Summary, Infobox? Box, string? Lead, TmdbDetails? Tmdb)>();
        await Parallel.ForEachAsync(shortlist, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (f, token) =>
        {
            var summary = await wiki.SummaryAsync(f.EnwikiTitle!, token);
            var box = await wiki.InfoboxAsync(f.EnwikiTitle!, token);
            var lead = await wiki.LeadTextAsync(f.EnwikiTitle!, token);
            var tm = f.TmdbId is { } id ? await tmdb.DetailsAsync(true, id, token) : null;
            enriched[f.Qid] = (summary, box, lead, tm);
        });

        foreach (var f in shortlist)
        {
            var (summary, box, lead, tm) = enriched.GetValueOrDefault(f.Qid);
            var release = f.UsRelease ?? f.First;
            var gross = box?.BoxOfficeUsd ?? tm?.Revenue;
            var signals = new TitleSignals
            {
                Kind = TitleKind.Movie,
                ReleaseDate = release,
                Sitelinks = f.Sitelinks,
                ViewsLast7 = Avg(f.Views!, 7),
                ViewsPrior23 = AvgRange(f.Views!, 7, 30),
                ViewsLast30 = Avg(f.Views!, 30),
                WorldwideGross = gross,
                GrossSource = box?.BoxOfficeUsd is not null ? "Wikipedia" : tm?.Revenue is not null ? "TMDB" : null,
                Tomatometer = f.Tomatometer,
                Metascore = f.Metascore,
                AudienceAverage = tm?.VoteAverage,
                AudienceVotes = tm?.VoteCount,
                AudienceSource = tm is null ? null : "TMDB",
            };
            var verdict = scorer.Movie(signals, today);
            var id = "film-" + f.Qid;
            seen.Add(id);
            if (!existing.TryGetValue(id, out var row))
            {
                row = new Title { Id = id, Kind = TitleKind.Movie, Name = f.Name, FirstQualifiedAt = now };
                db.Titles.Add(row);
            }
            if (verdict.Qualifies && !row.Qualifies) row.FirstQualifiedAt = now;
            row.Name = f.Name;
            row.Year = release.Year;
            row.Signals = signals;
            row.Qualifies = verdict.Qualifies;
            row.Upcoming = verdict.Upcoming;
            row.Rank = verdict.Rank;
            row.Labels = verdict.Labels.ToList();
            row.Reasons = verdict.Reasons.ToList();
            row.ReceptionNote = verdict.ReceptionNote;
            row.UpdatedAt = now;

            var data = row.Data;
            data.WikidataId = f.Qid;
            data.WikipediaTitle = f.EnwikiTitle;
            data.TmdbId = f.TmdbId;
            data.ImdbId = f.Imdb;
            data.ReleaseDate = release;
            data.Genres = tm?.Genres is { Count: > 0 } tg ? tg.Take(3).ToList() : f.Genres;
            data.RuntimeMinutes = box?.RuntimeMinutes ?? tm?.Runtime ?? f.DurationMinutes;
            data.Directors = box?.Directors.Take(2).ToList() ?? [];
            data.Cast = box?.Starring.Take(5).ToList() ?? [];
            data.WorldwideGross = gross;
            data.GrossAsOf = gross is null ? null : signals.GrossSource == "Wikipedia" ? $"Wikipedia, {today:MMM d}" : $"TMDB, {today:MMM d}";
            data.Reviews = Reviews(f);
            data.ViewsSeries = f.Views!;
            data.Status = verdict.Upcoming ? $"In theatres {release:MMM d}" : today.DayNumber - release.DayNumber <= 60 ? "In theatres" : "Released";
            if (tm?.PosterUrl is not null)
            {
                data.PosterUrl = tm.PosterUrl; data.BackdropUrl = tm.BackdropUrl; data.ImageCredit = "TMDB";
            }
            else if (summary?.ImageUrl is not null)
            {
                data.PosterUrl = summary.ImageUrl; data.BackdropUrl = null; data.ImageCredit = "Wikipedia (non-free poster, used for identification)";
            }
            if (tm is not null)
            {
                data.Providers = tm.Providers;
                data.ProvidersSource = "JustWatch via TMDB";
            }
            if (data.OverviewSource is null or "wikipedia-lead" && lead is not null)
            {
                data.Overview = TitleWriter.FallbackPremise(lead, summary?.Description);
                data.OverviewSource = "wikipedia-lead";
                writer.Queue(row, lead);
            }
            data.Links = Links(f.EnwikiTitle, f.Imdb, f.TmdbId is { } tid ? $"https://www.themoviedb.org/movie/{tid}" : null, null, f.Name);
            row.Data = data;
            if (verdict.Qualifies) qualifying++;
        }

        foreach (var (id, row) in existing)
            if (!seen.Contains(id) && row.Qualifies) { row.Qualifies = false; row.UpdatedAt = now; }

        await db.SaveChangesAsync(ct);
        await writer.FlushAsync(ct);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Movies: {Candidates} candidates, {Shortlist} measured, {Qualifying} qualify", films.Count, shortlist.Count, qualifying);
        return qualifying;
    }

    private async Task ReviewsAsync(Dictionary<string, FilmCandidate> films, string values, CancellationToken ct)
    {
        var rows = await wiki.SparqlAsync($$"""
            SELECT ?film ?score ?by ?when WHERE {
              VALUES ?film { {{values}} }
              ?film p:P444 ?st . ?st ps:P444 ?score ; pq:P447 ?by .
              VALUES ?by { wd:{{RottenTomatoes}} wd:{{Metacritic}} }
              OPTIONAL { ?st pq:P585 ?when }
            }
            """, ct);
        foreach (var r in rows)
        {
            if (!films.TryGetValue(r.Qid("film")!, out var f)) continue;
            var when = ParseDate(r["when"]);
            var score = r["score"] ?? "";
            if (r.Qid("by") == RottenTomatoes && score.EndsWith('%') && int.TryParse(score.TrimEnd('%'), out var pct))
            {
                if (f.TomatometerAsOf is null || (when is not null && when > f.TomatometerAsOf)) { f.Tomatometer = pct; f.TomatometerAsOf = when; }
            }
            else if (r.Qid("by") == Metacritic && score.EndsWith("/100") && int.TryParse(score[..^4], out var ms))
            {
                if (f.MetascoreAsOf is null || (when is not null && when > f.MetascoreAsOf)) { f.Metascore = ms; f.MetascoreAsOf = when; }
            }
        }
    }

    private async Task UsReleaseAsync(Dictionary<string, FilmCandidate> films, string values, CancellationToken ct)
    {
        // P577 qualified with place of publication = United States (Q30), or worldwide (Q13780930).
        var rows = await wiki.SparqlAsync($$"""
            SELECT ?film (MIN(?d) AS ?us) WHERE {
              VALUES ?film { {{values}} }
              ?film p:P577 ?st . ?st ps:P577 ?d ; pq:P291 ?place . VALUES ?place { wd:Q30 wd:Q13780930 }
            } GROUP BY ?film
            """, ct);
        foreach (var r in rows)
            if (films.TryGetValue(r.Qid("film")!, out var f)) f.UsRelease = ParseDate(r["us"]);
    }

    private static List<ReviewScore> Reviews(FilmCandidate f)
    {
        var list = new List<ReviewScore>();
        if (f.Tomatometer is { } t) list.Add(new ReviewScore("Rotten Tomatoes", $"{t}%", t, f.TomatometerAsOf));
        if (f.Metascore is { } m) list.Add(new ReviewScore("Metacritic", $"{m}", m, f.MetascoreAsOf));
        return list;
    }

    private static bool IsUpcoming(FilmCandidate f, DateOnly today) => (f.UsRelease ?? f.First) > today;

    // ── TV ──────────────────────────────────────────────────────────────────

    private static readonly HashSet<string> ExcludedTypes = new(StringComparer.OrdinalIgnoreCase)
    { "News", "Talk Show", "Sports", "Variety", "Award Show", "Panel Show", "Game Show" };

    public async Task<int> TvAsync(CancellationToken ct)
    {
        var to = _o.Tv;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var shows = new ConcurrentDictionary<int, TvmazeShow>();

        var days = Enumerable.Range(-to.AiringLookbackDays, to.AiringLookbackDays + to.AiringLookaheadDays + 1).Select(today.AddDays).ToList();
        var requests = new List<(DateOnly Day, string? Country, bool Web)>();
        foreach (var d in days)
        {
            requests.Add((d, null, true));                                // streaming, worldwide
            if (d.DayNumber % 2 == 0)                                      // weekly broadcast shows are caught every other day
                foreach (var c in new[] { "US", "GB", "CA" }) requests.Add((d, c, false));
        }
        await Parallel.ForEachAsync(requests, new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = ct }, async (req, token) =>
        {
            foreach (var s in await tvmaze.ScheduleAsync(req.Day, req.Country, req.Web, token))
                if (s.Weight >= to.MinTvmazeWeight && (s.Type is null || !ExcludedTypes.Contains(s.Type)))
                    shows.TryAdd(s.Id, s);
        });
        if (shows.IsEmpty) { log.LogWarning("No TV candidates from TVmaze"); return 0; }

        var detail = new ConcurrentDictionary<int, (TvmazeShow Show, List<TvmazeEpisode> Episodes, string? Background)>();
        await Parallel.ForEachAsync(shows.Keys, new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = ct }, async (id, token) =>
        {
            if (await tvmaze.ShowAsync(id, token) is { } d) detail[id] = d;
        });

        // Map TVmaze → Wikidata for Wikipedia attention and recorded reviews.
        var tvValues = string.Join(' ', detail.Keys.Select(i => $"\"{i}\""));
        var wd = await wiki.SparqlAsync($$"""
            SELECT ?tvm ?item ?enwiki ?sl ?tmdb WHERE {
              VALUES ?tvm { {{tvValues}} }
              ?item wdt:P8600 ?tvm ; wikibase:sitelinks ?sl .
              OPTIONAL { ?enwiki schema:about ?item ; schema:isPartOf <https://en.wikipedia.org/> . }
              OPTIONAL { ?item wdt:P4983 ?tmdb }
            }
            """, ct);
        var wdByTvm = wd.Where(r => r["tvm"] is not null).GroupBy(r => int.Parse(r["tvm"]!, CultureInfo.InvariantCulture)).ToDictionary(g => g.Key, g => g.First());

        var reviewByItem = new Dictionary<string, (int? Rt, int? Mc)>();
        if (wdByTvm.Count > 0)
        {
            var items = string.Join(' ', wdByTvm.Values.Select(r => "wd:" + r.Qid("item")));
            var rows = await wiki.SparqlAsync($$"""
                SELECT ?item ?score ?by WHERE {
                  VALUES ?item { {{items}} }
                  ?item p:P444 ?st . ?st ps:P444 ?score ; pq:P447 ?by . VALUES ?by { wd:{{RottenTomatoes}} wd:{{Metacritic}} }
                }
                """, ct);
            foreach (var r in rows)
            {
                var q = r.Qid("item")!; var s = r["score"] ?? "";
                var cur = reviewByItem.GetValueOrDefault(q);
                if (r.Qid("by") == RottenTomatoes && s.EndsWith('%') && int.TryParse(s.TrimEnd('%'), out var p)) cur.Rt = Math.Max(cur.Rt ?? 0, p);
                if (r.Qid("by") == Metacritic && s.EndsWith("/100") && int.TryParse(s[..^4], out var m)) cur.Mc = Math.Max(cur.Mc ?? 0, m);
                reviewByItem[q] = cur;
            }
        }

        var yesterday = today.AddDays(-1);
        var views = new ConcurrentDictionary<int, List<int>>();
        await Parallel.ForEachAsync(wdByTvm, new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = ct }, async (kv, token) =>
        {
            if (kv.Value["enwiki"] is not { } u) return;
            var title = Uri.UnescapeDataString(u[(u.LastIndexOf("/wiki/", StringComparison.Ordinal) + 6)..]).Replace('_', ' ');
            if (await wiki.PageviewsAsync(title, yesterday, 30, token) is { } v) views[kv.Key] = v.ToList();
        });

        var scorer = new TitleScorer(_o);
        var now = clock.GetUtcNow();
        var existing = await db.Titles.Where(t => t.Kind == TitleKind.Tv).ToDictionaryAsync(t => t.Id, ct);
        var seen = new HashSet<string>();
        var qualifying = 0;

        foreach (var (id, (show, episodes, background)) in detail)
        {
            var aired = episodes.Where(e => e.Airdate is { } a && a <= today).ToList();
            var upcoming = episodes.Where(e => e.Airdate is { } a && a > today).OrderBy(e => e.Airdate).ToList();
            var last = aired.OrderByDescending(e => e.Airdate).FirstOrDefault();
            var next = upcoming.FirstOrDefault();
            var recent = last?.Airdate is { } la && today.DayNumber - la.DayNumber <= to.AiringLookbackDays;
            var soon = next?.Airdate is { } na && na.DayNumber - today.DayNumber <= to.AiringLookaheadDays;
            if (!recent && !soon) continue;

            var season = recent ? last!.Season : next!.Season;
            var seasonEps = episodes.Where(e => e.Season == season && e.Type != "insignificant_special").ToList();
            var premiere = seasonEps.Where(e => e.Airdate is not null).Min(e => e.Airdate);
            var rated = seasonEps.Where(e => e.Rating is not null && e.Airdate <= today).ToList();
            var wdRow = wdByTvm.GetValueOrDefault(id);
            var rev = wdRow?.Qid("item") is { } qi ? reviewByItem.GetValueOrDefault(qi) : default;
            var v = views.GetValueOrDefault(id);

            var signals = new TitleSignals
            {
                Kind = TitleKind.Tv,
                ReleaseDate = show.Premiered,
                Sitelinks = wdRow?["sl"] is { } sl ? int.Parse(sl, CultureInfo.InvariantCulture) : null,
                ViewsLast7 = v is null ? null : Avg(v, 7),
                ViewsPrior23 = v is null ? null : AvgRange(v, 7, 30),
                ViewsLast30 = v is null ? null : Avg(v, 30),
                Tomatometer = rev.Rt,
                Metascore = rev.Mc,
                SeriesLevelReviews = true,
                TvmazeWeight = show.Weight,
                CurrentSeason = season,
                SeasonPremiere = premiere,
                SeasonRating = rated.Count > 0 ? Math.Round(rated.Average(e => e.Rating!.Value), 1) : null,
                SeasonRatedEpisodes = rated.Count,
                IsReality = show.Type is "Reality",
            };
            if (premiere > today) continue; // not started yet: not "must watch" until there is something to watch

            var verdict = scorer.Tv(signals, today);
            var tid = "tv-" + id;
            seen.Add(tid);
            if (!existing.TryGetValue(tid, out var row))
            {
                row = new Title { Id = tid, Kind = TitleKind.Tv, Name = show.Name, FirstQualifiedAt = now };
                db.Titles.Add(row);
            }
            if (verdict.Qualifies && !row.Qualifies) row.FirstQualifiedAt = now;
            row.Name = show.Name;
            row.Year = show.Premiered?.Year;
            row.Signals = signals;
            row.Qualifies = verdict.Qualifies;
            row.Upcoming = false;
            row.Rank = verdict.Rank;
            row.Labels = verdict.Labels.ToList();
            row.Reasons = verdict.Reasons.ToList();
            row.ReceptionNote = verdict.ReceptionNote;
            row.UpdatedAt = now;

            var tmdbId = wdRow?["tmdb"] is { } tm && int.TryParse(tm, out var tmi) ? tmi : (int?)null;
            var tmd = verdict.Qualifies && tmdbId is { } ti ? await tmdb.DetailsAsync(false, ti, ct) : null;

            var data = row.Data;
            data.TvmazeId = id;
            data.TmdbId = tmdbId;
            data.ImdbId = show.Imdb;
            data.WikidataId = wdRow?.Qid("item");
            data.WikipediaTitle = wdRow?["enwiki"] is { } wu ? Uri.UnescapeDataString(wu[(wu.LastIndexOf("/wiki/", StringComparison.Ordinal) + 6)..]).Replace('_', ' ') : null;
            data.Genres = show.Genres.Take(3).ToList();
            data.RuntimeMinutes = show.AverageRuntime ?? show.Runtime;
            data.Network = show.WebChannel ?? show.Network;
            data.NetworkIsStreaming = show.WebChannel is not null;
            data.CurrentSeason = season;
            data.SeasonPremiere = premiere;
            data.LastEpisodeDate = last?.Airdate;
            data.NextEpisodeDate = next?.Airdate;
            data.NextEpisodeLabel = next is null ? null : $"S{next.Season} · E{next.Number}";
            data.Format = Format(seasonEps, today);
            data.Status = Status(show, seasonEps, next, today);
            data.ReleaseDate = show.Premiered;
            data.Reviews = [];
            if (rev.Rt is { } rt) data.Reviews.Add(new ReviewScore("Rotten Tomatoes (series)", $"{rt}%", rt, null));
            if (rev.Mc is { } mc) data.Reviews.Add(new ReviewScore("Metacritic (series)", $"{mc}", mc, null));
            if (signals.SeasonRating is { } sr) data.Reviews.Add(new ReviewScore($"TVmaze viewers (season {season})", $"{sr:0.0}/10", (int)(sr * 10), today));
            data.ViewsSeries = v ?? [];
            if (tmd?.PosterUrl is not null) { data.PosterUrl = tmd.PosterUrl; data.BackdropUrl = tmd.BackdropUrl ?? background; data.ImageCredit = "TMDB"; }
            else { data.PosterUrl = show.ImageOriginal ?? show.ImageMedium; data.BackdropUrl = background; data.ImageCredit = "TVmaze"; }
            if (tmd is not null) { data.Providers = tmd.Providers; data.ProvidersSource = "JustWatch via TMDB"; }
            var summaryText = Text.StripHtml(show.Summary);
            if (data.OverviewSource is null or "tvmaze" && summaryText.Length > 0)
            {
                data.Overview = Text.Truncate(summaryText, 320);
                data.OverviewSource = "tvmaze";
                writer.Queue(row, summaryText);
            }
            data.Links = Links(data.WikipediaTitle, show.Imdb, tmdbId is { } x ? $"https://www.themoviedb.org/tv/{x}" : null, show.Url, show.Name);
            row.Data = data;
            if (verdict.Qualifies) qualifying++;
        }

        foreach (var (id, row) in existing)
            if (!seen.Contains(id) && row.Qualifies) { row.Qualifies = false; row.UpdatedAt = now; }

        await db.SaveChangesAsync(ct);
        await writer.FlushAsync(ct);
        await db.SaveChangesAsync(ct);
        log.LogInformation("TV: {Candidates} airing candidates, {Qualifying} qualify", detail.Count, qualifying);
        return qualifying;
    }

    private static string? Format(List<TvmazeEpisode> eps, DateOnly today)
    {
        if (eps.Count == 0) return null;
        var dates = eps.Where(e => e.Airdate is not null).Select(e => e.Airdate!.Value).Distinct().ToList();
        if (dates.Count == 1) return $"All {eps.Count} episodes released at once";
        var aired = eps.Count(e => e.Airdate <= today);
        return aired >= eps.Count ? $"{eps.Count}-episode season, complete" : $"Weekly · {aired} of {eps.Count} episodes out";
    }

    private static string Status(TvmazeShow show, List<TvmazeEpisode> eps, TvmazeEpisode? next, DateOnly today)
    {
        if (next?.Airdate is { } n && eps.Any(e => e.Airdate <= today)) return $"New episode {n:MMM d}";
        if (next?.Airdate is { } n2) return $"Returns {n2:MMM d}";
        return show.Status == "Ended" ? "Final season" : "Season complete";
    }

    // ── Shared helpers ──────────────────────────────────────────────────────

    private static List<TitleLink> Links(string? enwiki, string? imdb, string? tmdbUrl, string? tvmazeUrl, string name)
    {
        var links = new List<TitleLink>();
        if (enwiki is not null) links.Add(new("Wikipedia", $"https://en.wikipedia.org/wiki/{Uri.EscapeDataString(enwiki.Replace(' ', '_'))}"));
        if (imdb is not null) links.Add(new("IMDb", $"https://www.imdb.com/title/{imdb}/"));
        if (tvmazeUrl is not null) links.Add(new("TVmaze", tvmazeUrl));
        if (tmdbUrl is not null) links.Add(new("TMDB", tmdbUrl));
        links.Add(new("Where to watch (JustWatch)", $"https://www.justwatch.com/ca/search?q={Uri.EscapeDataString(name)}"));
        return links;
    }

    private static double Avg(List<int> v, int lastDays) => v.TakeLast(Math.Min(lastDays, v.Count)).DefaultIfEmpty(0).Average();

    /// <summary>Average of days [from, to) counted back from the most recent.</summary>
    private static double AvgRange(List<int> v, int from, int to)
    {
        var slice = v.Take(Math.Max(0, v.Count - from)).TakeLast(to - from).ToList();
        return slice.Count == 0 ? 0 : slice.Average();
    }

    private static DateOnly? ParseDate(string? iso) =>
        iso is { Length: >= 10 } && DateOnly.TryParse(iso[..10], CultureInfo.InvariantCulture, out var d) ? d : null;

    // Wikidata lists genres in no particular order; lead with the most descriptive ones.
    private static readonly string[] GenrePriority =
    [
        "Superhero", "Animated", "Science Fiction", "Horror", "Thriller", "Action", "Adventure", "War", "Crime", "Mystery",
        "Musical", "Biographical", "Historical", "Romance", "Fantasy", "Documentary", "Drama", "Comedy",
    ];

    private static int GenreRank(string g)
    {
        var i = Array.FindIndex(GenrePriority, p => g.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        return i < 0 ? GenrePriority.Length : i;
    }

    private static string? CleanGenre(string g)
    {
        g = g.Replace(" film", "", StringComparison.OrdinalIgnoreCase).Replace(" movie", "", StringComparison.OrdinalIgnoreCase).Trim();
        if (g.Length < 3 || g.Contains("feature", StringComparison.OrdinalIgnoreCase)) return null;
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(g);
    }
}
