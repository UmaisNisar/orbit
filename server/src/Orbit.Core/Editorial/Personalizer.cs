namespace Orbit.Core.Editorial;

public sealed record ReaderPreferences(
    IReadOnlySet<string> Interests,
    IReadOnlySet<string> Suppressed,
    bool CanadaFocus)
{
    public static readonly ReaderPreferences Default = new(
        new HashSet<string>(), new HashSet<string>(), CanadaFocus: true);

    public bool IsDefault => Interests.Count == 0 && Suppressed.Count == 0;
}

public interface IRankable
{
    double Score { get; }
    IReadOnlyList<string> Topics { get; }
    bool CanadaRelevant { get; }
}

/// <summary>
/// Applies a reader's preferences on top of the editorial ranking without building an
/// echo chamber: interests nudge, they never reorder the world wholesale, and the top
/// <see cref="BriefingOptions.BaselineStories"/> stories survive suppression.
/// </summary>
public sealed class Personalizer(EditorialOptions options)
{
    public IReadOnlyList<(T Item, double Score)> Rank<T>(IEnumerable<T> items, ReaderPreferences prefs) where T : IRankable
    {
        var w = options.News.Weights;
        var ordered = items.OrderByDescending(i => i.Score).ToList();
        var baseline = new HashSet<T>(ordered.Take(options.Briefing.BaselineStories));

        var result = new List<(T, double)>(ordered.Count);
        foreach (var item in ordered)
        {
            var suppressed = item.Topics.Count > 0 && item.Topics.All(prefs.Suppressed.Contains);
            if (suppressed && !baseline.Contains(item)) continue;

            var s = item.Score;
            if (item.Topics.Any(prefs.Interests.Contains)) s += w.PersonalBoost;
            if (prefs.CanadaFocus && item.CanadaRelevant) s += w.CanadaBoost;
            result.Add((item, s));
        }
        return result.OrderByDescending(x => x.Item2).ToList();
    }
}
