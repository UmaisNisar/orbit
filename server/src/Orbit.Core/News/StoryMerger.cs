using Orbit.Core.Editorial;

namespace Orbit.Core.News;

public sealed record MergeCandidate(string Id, NewsCategory Category, string Headline, string Summary, int SourceCount, DateTimeOffset FirstSeen);

public sealed record Merge(string From, string Into);

/// <summary>
/// Second-pass deduplication. The clusterer decides from a single article at a time; once
/// stories have neutral, synthesised headlines, two stories about the same event become
/// much easier to recognise. Merges go into the story with more outlets (older on ties),
/// so the surviving ID is the one most people have seen.
/// </summary>
public sealed class StoryMerger(NewsOptions options)
{
    public IReadOnlyList<Merge> Find(IReadOnlyList<MergeCandidate> stories)
    {
        var docs = stories.Select(s => (Story: s, Tokens: Text.Tokens(s.Headline + " " + s.Headline + " " + s.Summary).ToList(), Entities: Text.Entities(s.Headline))).ToList();
        var df = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var d in docs)
            foreach (var t in d.Tokens.Distinct()) df[t] = df.GetValueOrDefault(t) + 1;
        var n = Math.Max(1, docs.Count);
        var vectors = docs.Select(d =>
        {
            var v = d.Tokens.GroupBy(t => t).ToDictionary(g => g.Key, g => (1 + Math.Log(g.Count())) * Math.Log(1.0 + n / (double)df[g.Key]));
            var norm = Math.Sqrt(v.Values.Sum(x => x * x));
            return norm == 0 ? v : v.ToDictionary(kv => kv.Key, kv => kv.Value / norm);
        }).ToList();

        var absorbed = new HashSet<string>();
        var merges = new List<Merge>();
        var order = Enumerable.Range(0, docs.Count)
            .OrderByDescending(i => docs[i].Story.SourceCount).ThenBy(i => docs[i].Story.FirstSeen).ToList();

        foreach (var i in order)
        {
            var a = docs[i];
            if (absorbed.Contains(a.Story.Id)) continue;
            foreach (var j in order)
            {
                if (i == j) continue;
                var b = docs[j];
                if (absorbed.Contains(b.Story.Id) || a.Story.Category != b.Story.Category) continue;
                if (Math.Abs((a.Story.FirstSeen - b.Story.FirstSeen).TotalHours) > 48) continue;
                if (b.Story.SourceCount > a.Story.SourceCount) continue; // only fold smaller into larger
                var sim = Cosine(vectors[i], vectors[j]);
                if (sim < options.MergeSimilarity) continue;
                if (sim < options.MergeSimilarity + 0.2 && !a.Entities.Overlaps(b.Entities)) continue;
                merges.Add(new Merge(b.Story.Id, a.Story.Id));
                absorbed.Add(b.Story.Id);
            }
        }
        return merges;
    }

    private static double Cosine(Dictionary<string, double> a, Dictionary<string, double> b)
    {
        if (a.Count > b.Count) (a, b) = (b, a);
        double dot = 0;
        foreach (var (k, v) in a)
            if (b.TryGetValue(k, out var w)) dot += v * w;
        return dot;
    }
}
