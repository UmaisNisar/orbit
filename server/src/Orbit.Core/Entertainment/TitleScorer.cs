using Orbit.Core.Editorial;

namespace Orbit.Core.Entertainment;

public enum TitleKind { Movie, Tv }

/// <summary>
/// Why a title is in ORBIT. These are separate kinds of relevance on purpose:
/// a commercial hit isn't necessarily good, and an acclaimed film isn't necessarily popular.
/// </summary>
public enum TitleLabel
{
    CommercialHit,
    CriticallyAcclaimed,
    AudienceFavourite,
    CulturalPhenomenon,
    RisingInterest,
    Anticipated,
    AcclaimedSeason,
    MajorNewSeason,
    WidelyFollowed,
}

public sealed record ReviewScore(string Outlet, string Display, int Normalized, DateOnly? AsOf);

/// <summary>Every measured signal for a title. Null means "not available from any configured provider".</summary>
public sealed record TitleSignals
{
    public required TitleKind Kind { get; init; }
    public DateOnly? ReleaseDate { get; init; }
    public int? Sitelinks { get; init; }

    /// <summary>English Wikipedia daily page views (human traffic), averaged.</summary>
    public double? ViewsLast7 { get; init; }
    public double? ViewsPrior23 { get; init; }
    public double? ViewsLast30 { get; init; }

    public long? WorldwideGross { get; init; }
    public string? GrossSource { get; init; }

    public int? Tomatometer { get; init; }
    public int? Metascore { get; init; }

    public double? AudienceAverage { get; init; }
    public int? AudienceVotes { get; init; }
    public string? AudienceSource { get; init; }

    // TV
    public int? TvmazeWeight { get; init; }
    public int? CurrentSeason { get; init; }
    public DateOnly? SeasonPremiere { get; init; }
    public double? SeasonRating { get; init; }
    public int? SeasonRatedEpisodes { get; init; }
    public bool SeriesLevelReviews { get; init; }
    public bool IsReality { get; init; }
}

public sealed record TitleVerdict(
    bool Qualifies,
    bool Upcoming,
    IReadOnlyList<TitleLabel> Labels,
    IReadOnlyList<string> Reasons,
    string? ReceptionNote,
    double Rank);

public sealed class TitleScorer(EditorialOptions options)
{
    public TitleVerdict Movie(TitleSignals s, DateOnly today)
    {
        var o = options.Movies;
        var labels = new List<TitleLabel>();
        var reasons = new List<string>();
        var upcoming = s.ReleaseDate is { } d && d > today;

        if (upcoming)
        {
            if (s.ViewsLast7 >= o.AnticipatedViews)
            {
                labels.Add(TitleLabel.Anticipated);
                reasons.Add($"Highly anticipated: about {Compact(s.ViewsLast7!.Value)} people a day are reading about it on Wikipedia before release");
            }
            return new TitleVerdict(labels.Count > 0, true, labels, reasons, null, s.ViewsLast7 ?? 0);
        }

        var panned = (s.Tomatometer is { } tp && tp < 40) && (s.Metascore is null || s.Metascore < 45);
        var acclaimed = (s.Tomatometer >= o.AcclaimTomatometer || s.Metascore >= o.AcclaimMetascore) &&
                        (s.ViewsLast30 ?? 0) >= o.AcclaimMinViews;

        if (s.WorldwideGross >= o.CommercialHitGross)
        {
            labels.Add(TitleLabel.CommercialHit);
            reasons.Add($"Commercial hit: {Money(s.WorldwideGross!.Value)} worldwide at the box office");
        }
        if (acclaimed)
        {
            labels.Add(TitleLabel.CriticallyAcclaimed);
            reasons.Add("Critically acclaimed: " + CriticLine(s));
        }
        if (s.AudienceAverage >= o.AudienceAverage && s.AudienceVotes >= o.AudienceMinVotes)
        {
            labels.Add(TitleLabel.AudienceFavourite);
            reasons.Add($"Audience favourite: {s.AudienceAverage:0.0}/10 from {s.AudienceVotes:N0} {s.AudienceSource} ratings");
        }
        if (s.ViewsLast30 >= o.SustainedInterestViews && s.Sitelinks >= 40)
        {
            labels.Add(TitleLabel.CulturalPhenomenon);
            reasons.Add($"Sustained global interest: about {Compact(s.ViewsLast30!.Value)} daily Wikipedia readers over 30 days, with articles in {s.Sitelinks} languages");
        }
        if (Rising(s, o.RisingMinViews, o.RisingRatio, out var pct))
        {
            labels.Add(TitleLabel.RisingInterest);
            reasons.Add($"Interest rising: daily readers up {pct}% this week");
        }

        var hit = labels.Contains(TitleLabel.CommercialHit);
        var qualifies =
            acclaimed ||
            labels.Contains(TitleLabel.AudienceFavourite) ||
            (hit && (!panned || s.WorldwideGross >= o.CommercialHitGross * 2)) ||
            (labels.Contains(TitleLabel.CulturalPhenomenon) && !panned) ||
            // A spike alone isn't relevance: rising interest only counts alongside good reviews.
            (labels.Contains(TitleLabel.RisingInterest) && (s.Tomatometer >= 75 || s.Metascore >= 65));

        string? note = null;
        if (hit && !acclaimed && s.Tomatometer is { } t && t < 60)
            note = $"Popular, but reviews were mixed ({t}% on Rotten Tomatoes).";
        else if (acclaimed && !hit && (s.ViewsLast30 ?? 0) < o.SustainedInterestViews)
            note = "Acclaimed, though it has drawn a smaller audience than the year's blockbusters.";

        var rank = Rank(s, labels.Count);
        return new TitleVerdict(qualifies, false, labels, reasons, note, rank);
    }

    public TitleVerdict Tv(TitleSignals s, DateOnly today)
    {
        var o = options.Tv;
        var labels = new List<TitleLabel>();
        var reasons = new List<string>();

        var sustained = s.ViewsLast30 >= o.SustainedInterestViews;
        if (sustained)
        {
            labels.Add(TitleLabel.WidelyFollowed);
            reasons.Add($"Widely followed: about {Compact(s.ViewsLast30!.Value)} people a day read about it on Wikipedia over the last 30 days");
        }
        if (Rising(s, o.RisingMinViews, o.RisingRatio, out var pct))
        {
            labels.Add(TitleLabel.RisingInterest);
            reasons.Add($"Interest rising: daily readers up {pct}% this week");
        }
        if (s.SeasonRating >= o.SeasonRating && s.SeasonRatedEpisodes >= o.SeasonRatedEpisodes)
        {
            labels.Add(TitleLabel.AcclaimedSeason);
            reasons.Add($"Season {s.CurrentSeason} is rated {s.SeasonRating:0.0}/10 by TVmaze viewers across {s.SeasonRatedEpisodes} episodes");
        }
        if (s.Tomatometer >= o.AcclaimTomatometer || s.Metascore >= o.AcclaimMetascore)
        {
            labels.Add(TitleLabel.CriticallyAcclaimed);
            reasons.Add((s.SeriesLevelReviews ? "Critically acclaimed series: " : "Critically acclaimed: ") + CriticLine(s));
        }
        var freshSeason = s.SeasonPremiere is { } p && p <= today && today.DayNumber - p.DayNumber <= 21;
        if (freshSeason && (sustained || labels.Contains(TitleLabel.RisingInterest)))
        {
            labels.Add(TitleLabel.MajorNewSeason);
            reasons.Insert(0, s.CurrentSeason is > 1
                ? $"Season {s.CurrentSeason} premiered {s.SeasonPremiere:MMM d} and is drawing wide attention"
                : $"Premiered {s.SeasonPremiere:MMM d} and is drawing wide attention");
        }

        // Fan ratings run high for every long-running or reality series, so a well-rated season
        // only qualifies on its own for a young scripted show that people are also talking about.
        var attention = (s.ViewsLast30 ?? 0) >= 6000;
        var young = (s.CurrentSeason ?? 1) <= 4 && !s.IsReality;
        var standoutSeason = labels.Contains(TitleLabel.AcclaimedSeason) && young && attention &&
                             s.SeasonRating >= o.SeasonRating + 0.3 && s.SeasonRatedEpisodes >= 3;
        var qualifies =
            sustained ||
            (labels.Contains(TitleLabel.RisingInterest) && !s.IsReality) ||
            standoutSeason ||
            (labels.Contains(TitleLabel.CriticallyAcclaimed) && freshSeason && attention && young);

        string? note = null;
        if (sustained && s.SeasonRating is { } r && r < 7.0 && s.SeasonRatedEpisodes >= 2)
            note = $"Widely watched, but this season's episodes average {r:0.0}/10 with viewers.";

        return new TitleVerdict(qualifies, false, labels, reasons, note, Rank(s, labels.Count));
    }

    private static bool Rising(TitleSignals s, int minViews, double ratio, out int pct)
    {
        pct = 0;
        if (s.ViewsLast7 is not { } v7 || s.ViewsPrior23 is not { } prior || prior <= 0) return false;
        if (v7 < minViews || v7 / prior < ratio) return false;
        pct = (int)Math.Round((v7 / prior - 1) * 100 / 5.0) * 5; // to the nearest 5%; more precision would be false precision
        return true;
    }

    private static double Rank(TitleSignals s, int labelCount)
    {
        var attention = Math.Log10(1 + (s.ViewsLast30 ?? 0)) / 5.5;           // ~1.0 at 300k/day
        var critics = (s.Tomatometer ?? s.Metascore ?? 60) / 100.0;
        var money = Math.Log10(1 + (s.WorldwideGross ?? 0)) / 9.3;            // ~1.0 at $2B
        var season = (s.SeasonRating ?? 7.0) / 10.0;
        return s.Kind == TitleKind.Movie
            ? 0.45 * attention + 0.25 * critics + 0.2 * money + 0.1 * Math.Min(1, labelCount / 3.0)
            : 0.55 * attention + 0.2 * season + 0.15 * critics + 0.1 * Math.Min(1, labelCount / 3.0);
    }

    private static string CriticLine(TitleSignals s)
    {
        var parts = new List<string>();
        if (s.Tomatometer is { } t) parts.Add($"{t}% on Rotten Tomatoes");
        if (s.Metascore is { } m) parts.Add($"{m} on Metacritic");
        return string.Join(", ", parts);
    }

    public static string Money(long usd) =>
        usd >= 1_000_000_000 ? $"${usd / 1_000_000_000.0:0.##} billion" : $"${usd / 1_000_000.0:0} million";

    public static string Compact(double n) =>
        n >= 1_000_000 ? $"{n / 1_000_000:0.#} million" : n >= 10_000 ? $"{Math.Round(n / 1000):0},000" : $"{Math.Round(n / 100) * 100:N0}";
}
