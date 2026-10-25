using System.Net;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Orbit.Api.Data;
using Orbit.Api.Endpoints;
using Orbit.Api.Jobs;
using Orbit.Api.Providers.Ai;
using Orbit.Api.Providers.Culture;
using Orbit.Api.Providers.Entertainment;
using Orbit.Api.Providers.News;
using Orbit.Api.Services;
using Orbit.Core.Editorial;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsProduction())
    builder.Logging.ClearProviders().AddJsonConsole(o => o.IncludeScopes = false);

builder.Services.AddOptions<EditorialOptions>().Bind(builder.Configuration.GetSection("Editorial"));
builder.Services.AddOptions<SchedulingOptions>().Bind(builder.Configuration.GetSection("Scheduling"));
builder.Services.AddOptions<GeminiOptions>().Bind(builder.Configuration.GetSection("Gemini"));
builder.Services.AddOptions<TmdbOptions>().Bind(builder.Configuration.GetSection("Tmdb"));
builder.Services.AddOptions<AdminOptions>().Bind(builder.Configuration.GetSection("Admin"));
builder.Services.AddOptions<RedditOptions>().Bind(builder.Configuration.GetSection("Reddit"));

var connection = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings:Postgres is required");
builder.Services.AddDbContext<OrbitDb>(o => o
    .UseNpgsql(ConnectionStrings.Normalize(connection), npg => npg.EnableRetryOnFailure(3))
    .UseSnakeCaseNamingConvention());

const string UserAgent = "ORBIT/1.0 (personal news briefing; +https://github.com/UmaisNisar/orbit)";
// Some publisher CDNs drop requests whose UA looks like a bot; feed readers conventionally send a browser-style UA.
const string ReaderAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ORBIT/1.0 RSS reader";
static HttpClientHandler Handler() => new() { AutomaticDecompression = DecompressionMethods.All };

builder.Services.AddHttpClient("feeds", c =>
{
    c.DefaultRequestHeaders.UserAgent.ParseAdd(ReaderAgent);
    c.DefaultRequestHeaders.Accept.ParseAdd("application/rss+xml, application/atom+xml, application/xml;q=0.9, text/xml;q=0.8, */*;q=0.5");
    c.Timeout = TimeSpan.FromSeconds(30);
}).ConfigurePrimaryHttpMessageHandler(Handler);

builder.Services.AddHttpClient("pages", c =>
{
    // Publisher article pages: only the <head> is read, for the og:image.
    c.DefaultRequestHeaders.UserAgent.ParseAdd(ReaderAgent);
    c.DefaultRequestHeaders.Accept.ParseAdd("text/html");
    c.Timeout = TimeSpan.FromSeconds(15);
}).ConfigurePrimaryHttpMessageHandler(Handler);

builder.Services.AddHttpClient<WikimediaClient>(c =>
{
    c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    c.Timeout = TimeSpan.FromSeconds(75); // SPARQL queries can take ~30 s
}).ConfigurePrimaryHttpMessageHandler(Handler);
builder.Services.AddHttpClient<TvmazeClient>(c => { c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent); c.Timeout = TimeSpan.FromSeconds(30); })
    .ConfigurePrimaryHttpMessageHandler(Handler);
builder.Services.AddHttpClient<TmdbClient>(c => { c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent); c.Timeout = TimeSpan.FromSeconds(20); });
builder.Services.AddHttpClient<GeminiClient>(c => c.Timeout = TimeSpan.FromSeconds(120));

// Internet-culture trend signals. Each is optional evidence; Reddit stays off without credentials.
builder.Services.AddHttpClient<BlueskyTrends>(c => { c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent); c.Timeout = TimeSpan.FromSeconds(20); });
builder.Services.AddHttpClient<MastodonTrends>(c => { c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent); c.Timeout = TimeSpan.FromSeconds(20); });
builder.Services.AddHttpClient<GoogleTrendsFeed>(c => { c.DefaultRequestHeaders.UserAgent.ParseAdd(ReaderAgent); c.Timeout = TimeSpan.FromSeconds(20); });
builder.Services.AddHttpClient<RedditOutOfTheLoop>(c => { c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "web:orbit-brief:1.0 (by /u/orbit-brief)"); c.Timeout = TimeSpan.FromSeconds(20); });
builder.Services.AddTransient<ITrendSignalSource>(sp => sp.GetRequiredService<BlueskyTrends>());
builder.Services.AddTransient<ITrendSignalSource>(sp => sp.GetRequiredService<MastodonTrends>());
builder.Services.AddTransient<ITrendSignalSource>(sp => sp.GetRequiredService<GoogleTrendsFeed>());
builder.Services.AddTransient<ITrendSignalSource>(sp => sp.GetRequiredService<RedditOutOfTheLoop>());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMemoryCache();
builder.Services.AddScoped<StorySynthesizer>();
builder.Services.AddScoped<TitleWriter>();
builder.Services.AddScoped<LeadImageFinder>();
builder.Services.AddScoped<ArticleIngestor>();
builder.Services.AddScoped<NewsPipeline>();
builder.Services.AddScoped<EntertainmentPipeline>();
builder.Services.AddScoped<TrendWriter>();
builder.Services.AddScoped<CulturePipeline>();
builder.Services.AddScoped<ReadService>();
builder.Services.AddSingleton<IngestionCoordinator>();
builder.Services.AddSingleton<IngestionWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<IngestionWorker>());

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
});
builder.Services.AddProblemDetails();
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);

var origins = (builder.Configuration["AllowedOrigins"] ?? "http://localhost:3000")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().WithMethods("GET")));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseResponseCompression();
app.UseCors();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrbitDb>();
    await db.Database.MigrateAsync();
    // Runs left "running" by an instance that was stopped mid-job never finished.
    await db.IngestionRuns.Where(r => r.Status == "running" && r.StartedAt < DateTimeOffset.UtcNow.AddMinutes(-30))
        .ExecuteUpdateAsync(u => u.SetProperty(r => r.Status, "interrupted").SetProperty(r => r.FinishedAt, DateTimeOffset.UtcNow));
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapOrbitApi();

app.Run();

public partial class Program;
