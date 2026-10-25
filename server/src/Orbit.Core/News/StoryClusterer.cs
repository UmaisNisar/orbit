using Orbit.Core.Editorial;

namespace Orbit.Core.News;

public sealed record ClusterArticle(
    string Id,
    string SourceId,
    string Title,
    string Excerpt,
    DateTimeOffset PublishedAt,
    NewsCategory Category,
    string? ClusterId);

public sealed record ClusterAssignment(string ArticleId, string ClusterId, bool NewCluster);

/// <summary>
/// Groups reports about the same underlying event. Incremental: articles that already
/// belong to a story keep it, so story IDs (and the URLs people saved) stay stable; new
/// articles join the most similar recent story or start a new one.
///
/// Similarity is TF-IDF cosine over headline (weighted double) and excerpt, gated by
/// shared capitalised names so two unrelated stories that share vocabulary
/// ("election results") don't merge.
/// </summary>
public sealed class StoryClusterer(NewsOptions options, Func<string>? newId = null)
{
    private readonly Func<string> _newId = newId ?? ShortId.New;

    private sealed class Cluster
    {
        public required string Id;
        public NewsCategory Category;
        public DateTimeOffset LastUpdated;
        public readonly Dictionary<string, double> Sum = new(StringComparer.Ordinal);
        public readonly Dictionary<string, int> Entities = new(StringComparer.Ordinal);
        public readonly HashSet<string> Sources = new(StringComparer.Ordinal);
        public int Size;
        public double Norm;

        public void Add(Dictionary<string, double> v, HashSet<string> entities, string sourceId, DateTimeOffset at)
        {
            foreach (var (k, w) in v) Sum[k] = Sum.GetValueOrDefault(k) + w;
            foreach (var e in entities) Entities[e] = Entities.GetValueOrDefault(e) + 1;
            Sources.Add(sourceId);
            Size++;
            if (at > LastUpdated) LastUpdated = at;
            Norm = Math.Sqrt(Sum.Values.Sum(x => x * x));
        }

        public double Cosine(Dictionary<string, double> v)
        {
            if (Norm == 0) return 0;
            double dot = 0;
            foreach (var (k, w) in v)
                if (Sum.TryGetValue(k, out var s)) dot += w * s;
            return dot / Norm; // v is already unit length
        }
    }

    public IReadOnlyList<ClusterAssignment> Assign(IReadOnlyList<ClusterArticle> existing, IReadOnlyList<ClusterArticle> incoming)
    {
        var all = existing.Concat(incoming).ToList();
        var idf = BuildIdf(all);

        var clusters = new Dictionary<string, Cluster>(StringComparer.Ordinal);
        foreach (var a in existing.Where(a => a.ClusterId is not null).OrderBy(a => a.PublishedAt))
        {
            if (!clusters.TryGetValue(a.ClusterId!, out var c))
                clusters[a.ClusterId!] = c = new Cluster { Id = a.ClusterId!, Category = a.Category };
            c.Add(Vector(a, idf), Text.Entities(a.Title), a.SourceId, a.PublishedAt);
        }

        var result = new List<ClusterAssignment>(incoming.Count);
        foreach (var a in incoming.OrderBy(a => a.PublishedAt))
        {
            var v = Vector(a, idf);
            var ents = Text.Entities(a.Title);
            var lookback = a.PublishedAt.AddHours(-options.ClusterLookbackHours);

            Cluster? best = null;
            double bestSim = 0;
            foreach (var c in clusters.Values)
            {
                if (c.LastUpdated < lookback) continue;
                var sim = c.Cosine(v);
                // Crossing World/Tech needs stronger evidence than staying within a category.
                if (c.Category != a.Category) sim -= 0.12;
                if (sim > bestSim) { bestSim = sim; best = c; }
            }

            var joins = best is not null && bestSim >= options.ClusterSimilarity &&
                        (bestSim >= options.ClusterSimilarity + 0.22 || SharesEntity(best, ents));

            if (joins)
            {
                best!.Add(v, ents, a.SourceId, a.PublishedAt);
                result.Add(new ClusterAssignment(a.Id, best.Id, false));
            }
            else
            {
                var c = new Cluster { Id = _newId(), Category = a.Category };
                c.Add(v, ents, a.SourceId, a.PublishedAt);
                clusters[c.Id] = c;
                result.Add(new ClusterAssignment(a.Id, c.Id, true));
            }
        }
        return result;
    }

    private static bool SharesEntity(Cluster c, HashSet<string> ents)
    {
        if (ents.Count == 0) return true; // nothing to contradict the textual match
        foreach (var e in ents)
            if (c.Entities.ContainsKey(e)) return true;
        return false;
    }

    private static Dictionary<string, double> BuildIdf(List<ClusterArticle> docs)
    {
        var df = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var d in docs)
            foreach (var t in Text.Tokens(d.Title + " " + d.Excerpt).Distinct())
                df[t] = df.GetValueOrDefault(t) + 1;
        var n = Math.Max(1, docs.Count);
        return df.ToDictionary(kv => kv.Key, kv => Math.Log(1.0 + n / (double)kv.Value), StringComparer.Ordinal);
    }

    private static Dictionary<string, double> Vector(ClusterArticle a, Dictionary<string, double> idf)
    {
        var tf = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var t in Text.Tokens(a.Title)) tf[t] = tf.GetValueOrDefault(t) + 2.0;
        foreach (var t in Text.Tokens(a.Excerpt)) tf[t] = tf.GetValueOrDefault(t) + 1.0;
        var v = new Dictionary<string, double>(tf.Count, StringComparer.Ordinal);
        foreach (var (t, f) in tf)
            v[t] = (1 + Math.Log(f)) * idf.GetValueOrDefault(t, 1.0);
        var norm = Math.Sqrt(v.Values.Sum(x => x * x));
        if (norm > 0)
            foreach (var k in v.Keys.ToList()) v[k] /= norm;
        return v;
    }
}

public static class ShortId
{
    private const string Alphabet = "abcdefghijkmnpqrstuvwxyz23456789";

    public static string New()
    {
        Span<byte> bytes = stackalloc byte[10];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        Span<char> chars = stackalloc char[10];
        for (var i = 0; i < 10; i++) chars[i] = Alphabet[bytes[i] % Alphabet.Length];
        return new string(chars);
    }
}
