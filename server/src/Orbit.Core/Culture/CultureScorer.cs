using Orbit.Core.Editorial;

namespace Orbit.Core.Culture;

public enum TrendStatus { Emerging, Spreading, Widespread, Fading, Resurfacing }

public enum TrendKind { Meme, ViralMoment, Slang, CreatorTrend, OnlineControversy }

/// <summary>One observation of a trend on a platform we can actually measure.</summary>
public sealed record PlatformSignal(
    string Platform,          // "bluesky", "mastodon", "google-trends", "wikipedia", "reddit"
    string Label,             // human-readable, e.g. "Trending on Bluesky"
    string Detail,            // the measured fact, e.g. "about 9,800 posts since Oct 21"
    bool Rising,              // the platform itself reports growth (status, or a measured increase)
    string? Url,
    IReadOnlyList<int>? Series = null);

/// <summary>Everything known about a trend candidate when it's ranked.</summary>
public sealed record TrendEvidence(
    int Outlets,                         // independent publishers reporting or documenting it
    bool DocumentedByKym,                // a confirmed Know Your Meme entry or explainer
    DateTimeOffset FirstReport,
    DateTimeOffset LastReport,
    int Significance,                    // 1–5, from the explainer's rubric
    bool IsInternetCulture,
    bool Excluded,                       // safety: harassment, doxxing, dangerous challenges…
    bool MerelyControversial,
    bool Resurfacing,                    // reporting says an older meme is back
    IReadOnlyList<PlatformSignal> Signals,
    TrendKind? Kind = null);

public static partial class TrendRules
{
    /// <summary>
    /// Anniversary and look-back posts ("11 Years Ago Today…", "It's Been Nine Years Since…")
    /// are retrospectives about old memes, not evidence that anything is circulating now.
    /// </summary>
    public static bool IsRetrospective(string title) => RetroRx().IsMatch(title);

    [System.Text.RegularExpressions.GeneratedRegex(@"\b(\d+|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|fifteen|twenty)\s+years?\s+(ago|since|later)\b|\bthrowback\b|\banniversary\b|\bthis day in\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex RetroRx();
}

public sealed record TrendVerdict(bool Qualifies, double Score, TrendStatus? Status, IReadOnlyList<string> Reasons);

/// <summary>
/// Ranks internet-culture trends by evidence of spread, not by how loud one post is.
/// Popularity (how many places), velocity (is it growing) and significance (will you
/// meet it elsewhere) are separate inputs; status labels are only assigned when the
/// measurements support them.
/// </summary>
public sealed class CultureScorer(CultureOptions o)
{
    public TrendVerdict Score(TrendEvidence e, DateTimeOffset now)
    {
        var reasons = new List<string>();
        var platforms = e.Signals.Select(s => s.Platform).Distinct().Count();
        var rising = e.Signals.Count(s => s.Rising);
        var ageHours = (now - e.FirstReport).TotalHours;
        var sinceLast = (now - e.LastReport).TotalHours;

        // Evidence floor: independent coverage, or a single source backed by a measured platform signal.
        // A Know Your Meme entry proves a meme exists, not that it's spreading now, so on its own it
        // needs a broader significance judgement too.
        var evidence = e.Outlets >= o.MinOutlets || (e.Outlets >= 1 && platforms >= 1) ||
                       (e.DocumentedByKym && e.Significance >= o.KymOnlyMinSignificance);
        // Online drama has to matter beyond itself to earn a place.
        var minSignificance = e.Kind == TrendKind.OnlineControversy ? o.ControversyMinSignificance : o.MinSignificance;
        var qualifies = e.IsInternetCulture && !e.Excluded && !e.MerelyControversial && evidence &&
                        e.Significance >= minSignificance && sinceLast <= o.WindowDays * 24;

        if (e.DocumentedByKym) reasons.Add("Documented by Know Your Meme");
        if (e.Outlets >= 2) reasons.Add($"Covered by {e.Outlets} independent outlets");
        foreach (var s in e.Signals) reasons.Add($"{s.Label}: {s.Detail}");

        var spread = Math.Min(1.0, (e.Outlets + platforms * 1.5 + (e.DocumentedByKym ? 1 : 0)) / 7.0);
        var velocity = Math.Min(1.0, rising / 2.0);
        var recency = Math.Exp(-Math.Log(2) * sinceLast / o.RecencyHalfLifeHours);
        var significance = (e.Significance - 1) / 4.0;
        var novelty = e.Resurfacing ? 0.5 : ageHours < 96 ? 1.0 : 0.6;
        var w = o.Weights;
        var score = (w.Spread * spread + w.Velocity * velocity + w.Recency * recency + w.Significance * significance + w.Novelty * novelty) /
                    (w.Spread + w.Velocity + w.Recency + w.Significance + w.Novelty);

        return new TrendVerdict(qualifies, Math.Round(score, 4), Status(e, platforms, rising, ageHours, sinceLast), reasons);
    }

    /// <summary>A status only when the data supports it; otherwise none is shown.</summary>
    private TrendStatus? Status(TrendEvidence e, int platforms, int rising, double ageHours, double sinceLast)
    {
        if (e.Resurfacing && e.Outlets >= 1) return TrendStatus.Resurfacing;
        var anyCooling = e.Signals.Count > 0 && rising == 0;
        if (sinceLast > o.FadingAfterHours && (anyCooling || e.Signals.Count == 0)) return TrendStatus.Fading;
        if (e.Outlets >= o.WidespreadOutlets && platforms >= 2) return TrendStatus.Widespread;
        if (rising >= 1 && (platforms >= 2 || e.Outlets >= 2)) return TrendStatus.Spreading;
        if (ageHours <= o.EmergingHours && e.Outlets <= 2 && rising >= 1) return TrendStatus.Emerging;
        return null;
    }
}
