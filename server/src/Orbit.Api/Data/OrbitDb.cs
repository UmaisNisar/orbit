using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Orbit.Core.Entertainment;

namespace Orbit.Api.Data;

public sealed class OrbitDb(DbContextOptions<OrbitDb> options) : DbContext(options)
{
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<Story> Stories => Set<Story>();
    public DbSet<Title> Titles => Set<Title>();
    public DbSet<Trend> Trends => Set<Trend>();
    public DbSet<IngestionRun> IngestionRuns => Set<IngestionRun>();
    public DbSet<FeedStatus> FeedStatuses => Set<FeedStatus>();

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Article>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(40);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => x.Url).IsUnique();
            e.HasIndex(x => x.StoryId);
            e.HasIndex(x => x.PublishedAt);
        });

        b.Entity<Story>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(16);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Reach).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Development).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Synthesis).HasColumnType("jsonb").HasConversion(JsonConverter<StorySynthesis?>(), JsonComparer<StorySynthesis?>());
            e.Property(x => x.Reasons).HasColumnType("jsonb").HasConversion(JsonConverter<List<string>>(), JsonComparer<List<string>>());
            e.HasIndex(x => new { x.Category, x.LastReportAt });
            e.HasIndex(x => x.Score);
        });

        b.Entity<Title>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(32);
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(8);
            e.Property(x => x.Data).HasColumnType("jsonb").HasConversion(JsonConverter<TitleData>(), JsonComparer<TitleData>());
            e.Property(x => x.Signals).HasColumnType("jsonb").HasConversion(JsonConverter<TitleSignals?>(), JsonComparer<TitleSignals?>());
            e.Property(x => x.Labels).HasColumnType("jsonb").HasConversion(JsonConverter<List<TitleLabel>>(), JsonComparer<List<TitleLabel>>());
            e.Property(x => x.Reasons).HasColumnType("jsonb").HasConversion(JsonConverter<List<string>>(), JsonComparer<List<string>>());
            e.HasIndex(x => new { x.Kind, x.Qualifies });
        });

        b.Entity<Trend>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(16);
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Safety).HasMaxLength(12);
            e.Property(x => x.Explainer).HasColumnType("jsonb").HasConversion(JsonConverter<TrendExplainer?>(), JsonComparer<TrendExplainer?>());
            e.Property(x => x.Signals).HasColumnType("jsonb").HasConversion(JsonConverter<List<Orbit.Core.Culture.PlatformSignal>>(), JsonComparer<List<Orbit.Core.Culture.PlatformSignal>>());
            e.Property(x => x.Reasons).HasColumnType("jsonb").HasConversion(JsonConverter<List<string>>(), JsonComparer<List<string>>());
            e.HasIndex(x => new { x.Qualifies, x.Score });
        });

        b.Entity<IngestionRun>(e => e.HasIndex(x => new { x.Job, x.StartedAt }));
        b.Entity<FeedStatus>(e => e.HasKey(x => x.Url));
    }

    private static ValueConverter<T, string> JsonConverter<T>() => new(
        v => JsonSerializer.Serialize(v, Json),
        v => JsonSerializer.Deserialize<T>(v, Json)!);

    private static ValueComparer<T> JsonComparer<T>() => new(
        (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
        v => JsonSerializer.Serialize(v, Json).GetHashCode(),
        v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Json), Json)!);
}

public static class ConnectionStrings
{
    /// <summary>Neon hands out postgres:// URIs; Npgsql wants key=value pairs.</summary>
    public static string Normalize(string raw)
    {
        if (!raw.StartsWith("postgres://", StringComparison.Ordinal) && !raw.StartsWith("postgresql://", StringComparison.Ordinal))
            return raw;
        var uri = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);
        var parts = new List<string>
        {
            $"Host={uri.Host}",
            $"Port={(uri.Port > 0 ? uri.Port : 5432)}",
            $"Database={uri.AbsolutePath.TrimStart('/')}",
            $"Username={Uri.UnescapeDataString(userInfo[0])}",
        };
        if (userInfo.Length > 1) parts.Add($"Password={Uri.UnescapeDataString(userInfo[1])}");
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        parts.Add($"SSL Mode={(query["sslmode"] is { Length: > 0 } m ? Pascal(m) : "Require")}");
        parts.Add("Maximum Pool Size=10");
        parts.Add("Keepalive=30");
        return string.Join(';', parts);
    }

    private static string Pascal(string mode) => mode switch
    {
        "require" => "Require",
        "verify-full" => "VerifyFull",
        "verify-ca" => "VerifyCA",
        "prefer" => "Prefer",
        "disable" => "Disable",
        _ => "Require",
    };
}
