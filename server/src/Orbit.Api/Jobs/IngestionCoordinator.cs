using Microsoft.EntityFrameworkCore;
using Orbit.Api.Data;

namespace Orbit.Api.Jobs;

public sealed class SchedulingOptions
{
    public int NewsIntervalMinutes { get; set; } = 30;
    public int EntertainmentIntervalHours { get; set; } = 8;
    public int CultureIntervalMinutes { get; set; } = 60;
    public bool RunInBackground { get; set; } = true;
}

/// <summary>
/// Runs ingestion jobs one at a time, records each run, and lets the scheduled worker
/// and the authenticated refresh endpoint share the same path. A job that is already
/// running is never started twice.
/// </summary>
public sealed class IngestionCoordinator(IServiceScopeFactory scopes, TimeProvider clock, ILogger<IngestionCoordinator> log)
{
    public const string NewsJob = "news";
    public const string EntertainmentJob = "entertainment";
    public const string CultureJob = "culture";
    public static readonly string[] Jobs = [NewsJob, EntertainmentJob, CultureJob];

    private readonly Dictionary<string, SemaphoreSlim> _gates = Jobs.ToDictionary(j => j, _ => new SemaphoreSlim(1, 1));

    public bool IsRunning(string job) => _gates[job].CurrentCount == 0;

    public async Task<bool> RunAsync(string job, CancellationToken ct)
    {
        var gate = _gates[job];
        if (!await gate.WaitAsync(0, ct)) return false;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<OrbitDb>();

            // During a deploy two instances can overlap; a session-level advisory lock makes
            // sure only one of them ingests. The connection stays open for the whole run.
            await db.Database.OpenConnectionAsync(ct);
            var lockKey = 7_241_001L + Array.IndexOf(Jobs, job);
            var locked = await db.Database.SqlQueryRaw<bool>("SELECT pg_try_advisory_lock({0}) AS \"Value\"", lockKey).SingleAsync(ct);
            if (!locked)
            {
                log.LogInformation("Job {Job} is running on another instance; skipping", job);
                return false;
            }

            var run = new IngestionRun { Job = job, StartedAt = clock.GetUtcNow() };
            db.IngestionRuns.Add(run);
            await db.SaveChangesAsync(ct);

            try
            {
                if (job == NewsJob)
                {
                    var report = await scope.ServiceProvider.GetRequiredService<NewsPipeline>().RunAsync(ct);
                    run.Items = report.NewArticles;
                    run.Status = report.FeedErrors > 0 ? "partial" : "ok";
                    run.Detail = $"{report.Fetched} items fetched, {report.NewArticles} new, {report.NewStories} new stories, {report.Synthesized} synthesised, {report.FeedErrors} feed errors" +
                                 (report.Note is null ? "" : $". {report.Note}");
                }
                else if (job == CultureJob)
                {
                    var r = await scope.ServiceProvider.GetRequiredService<CulturePipeline>().RunAsync(ct);
                    run.Items = r.NewArticles;
                    run.Status = r.SignalErrors.Count > 0 ? "partial" : "ok";
                    run.Detail = $"{r.NewArticles} new reports, {r.NewTrends} new trends, {r.Explained} explained, {r.Qualifying} qualify; signals from {string.Join(", ", r.SignalSources)}" +
                                 (r.SignalErrors.Count > 0 ? $"; failed: {Trim(string.Join("; ", r.SignalErrors))}" : "");
                }
                else
                {
                    var r = await scope.ServiceProvider.GetRequiredService<EntertainmentPipeline>().RunAsync(ct);
                    run.Items = r.Movies + r.Tv;
                    run.Status = r.MovieError is null && r.TvError is null ? "ok" : "partial";
                    run.Detail = (r.MovieError is null ? $"{r.Movies} films" : $"films failed ({Trim(r.MovieError)})") + " and " +
                                 (r.TvError is null ? $"{r.Tv} series qualify" : $"series failed ({Trim(r.TvError)})");
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Job {Job} failed", job);
                run.Status = "failed";
                run.Detail = ex.GetType().Name + ": " + (ex.Message.Length > 300 ? ex.Message[..300] : ex.Message);
                db.ChangeTracker.Clear();
                db.IngestionRuns.Attach(run);
                db.Entry(run).State = EntityState.Modified;
            }
            run.FinishedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(CancellationToken.None);
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock({0})", [lockKey], CancellationToken.None);
            return true;
        }
        finally
        {
            gate.Release();
        }
    }

    private static string Trim(string s) => s.Length > 120 ? s[..120] : s;

    public async Task<DateTimeOffset?> LastSuccessAsync(string job, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrbitDb>();
        return await db.IngestionRuns.Where(r => r.Job == job && (r.Status == "ok" || r.Status == "partial"))
            .MaxAsync(r => (DateTimeOffset?)r.FinishedAt, ct);
    }
}

/// <summary>
/// Keeps data fresh while the API is awake. On hosts that sleep when idle the external
/// scheduler (a GitHub Actions cron calling /api/admin/refresh) wakes the service and
/// this worker catches up on whatever is stale.
/// </summary>
public sealed class IngestionWorker(IngestionCoordinator coordinator, Microsoft.Extensions.Options.IOptions<SchedulingOptions> options, TimeProvider clock, ILogger<IngestionWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.RunInBackground) return;
        await Task.Delay(TimeSpan.FromSeconds(8), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                await RunIfStaleAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Scheduled ingestion tick failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunIfStaleAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var o = options.Value;
        var news = await coordinator.LastSuccessAsync(IngestionCoordinator.NewsJob, ct);
        if (news is null || now - news > TimeSpan.FromMinutes(o.NewsIntervalMinutes))
            await coordinator.RunAsync(IngestionCoordinator.NewsJob, ct);
        var culture = await coordinator.LastSuccessAsync(IngestionCoordinator.CultureJob, ct);
        if (culture is null || now - culture > TimeSpan.FromMinutes(o.CultureIntervalMinutes))
            await coordinator.RunAsync(IngestionCoordinator.CultureJob, ct);
        var ent = await coordinator.LastSuccessAsync(IngestionCoordinator.EntertainmentJob, ct);
        if (ent is null || now - ent > TimeSpan.FromHours(o.EntertainmentIntervalHours))
            await coordinator.RunAsync(IngestionCoordinator.EntertainmentJob, ct);
    }
}
