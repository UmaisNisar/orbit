using Orbit.Api.Providers.Entertainment;
using Orbit.Core.Editorial;
using Orbit.Core.Entertainment;

namespace Orbit.Tests;

public class MovieRules
{
    private static readonly DateOnly Today = new(2026, 10, 25);
    private static readonly TitleScorer Scorer = new(new EditorialOptions());

    private static TitleSignals Film(Action<TitleSignalsBuilder> f)
    {
        var b = new TitleSignalsBuilder();
        f(b);
        return b.Build();
    }

    [Fact]
    public void A_billion_dollar_hit_qualifies_and_says_why()
    {
        var v = Scorer.Movie(Film(b => { b.Gross = 2_520_000_000; b.Rt = 90; b.V30 = 30000; b.Links = 56; }), Today);
        Assert.True(v.Qualifies);
        Assert.Contains(TitleLabel.CommercialHit, v.Labels);
        Assert.Contains(v.Reasons, r => r.Contains("$2.52 billion"));
    }

    [Fact]
    public void A_panned_modest_hit_does_not_qualify_but_a_mega_hit_does_with_a_note()
    {
        Assert.False(Scorer.Movie(Film(b => { b.Gross = 450_000_000; b.Rt = 25; b.Mc = 30; b.V30 = 9000; }), Today).Qualifies);
        var mega = Scorer.Movie(Film(b => { b.Gross = 1_100_000_000; b.Rt = 30; b.V30 = 20000; }), Today);
        Assert.True(mega.Qualifies);
        Assert.Contains("mixed", mega.ReceptionNote);
    }

    [Fact]
    public void A_spike_in_interest_alone_is_not_enough()
    {
        var spike = Film(b => { b.V7 = 60000; b.Prior = 10000; b.V30 = 20000; });
        Assert.False(Scorer.Movie(spike, Today).Qualifies);
        Assert.True(Scorer.Movie(spike with { Tomatometer = 88 }, Today).Qualifies);
    }

    [Fact]
    public void Acclaim_needs_some_audience_attention()
    {
        Assert.False(Scorer.Movie(Film(b => { b.Rt = 98; b.V30 = 900; }), Today).Qualifies);
        Assert.True(Scorer.Movie(Film(b => { b.Rt = 98; b.V30 = 6000; }), Today).Qualifies);
    }

    [Fact]
    public void Upcoming_films_qualify_only_as_anticipated()
    {
        var v = Scorer.Movie(Film(b => { b.Release = Today.AddDays(20); b.V7 = 40000; }), Today);
        Assert.True(v.Qualifies && v.Upcoming);
        Assert.Equal([TitleLabel.Anticipated], v.Labels);
    }

    [Theory]
    [InlineData("$1.016 billion", 1_016_000_000L)]
    [InlineData("$344.9 million[3]", 344_900_000L)]
    [InlineData("US$28,000,000", 28_000_000L)]
    [InlineData("¥1.2 billion", null)]
    public void Box_office_text_is_parsed_in_dollars_only(string text, long? expected) =>
        Assert.Equal(expected, WikimediaClient.ParseMoney(text));
}

public class TvRules
{
    private static readonly DateOnly Today = new(2026, 10, 25);
    private static readonly TitleScorer Scorer = new(new EditorialOptions());

    private static TitleSignals Show(int season, double? rating, int rated, double? v30, bool reality = false, DateOnly? premiere = null) => new()
    {
        Kind = TitleKind.Tv, CurrentSeason = season, SeasonRating = rating, SeasonRatedEpisodes = rated, ViewsLast30 = v30,
        ViewsLast7 = v30, ViewsPrior23 = v30, IsReality = reality, SeasonPremiere = premiere,
    };

    [Fact]
    public void Fan_ratings_alone_do_not_qualify_long_running_or_reality_shows()
    {
        Assert.False(Scorer.Tv(Show(23, 8.4, 4, 9000), Today).Qualifies);          // a long-running procedural
        Assert.False(Scorer.Tv(Show(2, 8.8, 7, 9000, reality: true), Today).Qualifies);
        Assert.True(Scorer.Tv(Show(2, 8.6, 4, 9000), Today).Qualifies);            // a young scripted standout
    }

    [Fact]
    public void Wide_attention_qualifies_and_a_fresh_season_is_called_out()
    {
        var v = Scorer.Tv(Show(4, 7.5, 2, 30000, premiere: Today.AddDays(-10)) with { ViewsLast7 = 50000, ViewsPrior23 = 20000 }, Today);
        Assert.True(v.Qualifies);
        Assert.Contains(TitleLabel.MajorNewSeason, v.Labels);
        Assert.StartsWith("Season 4 premiered", v.Reasons[0]);
    }
}

public sealed class TitleSignalsBuilder
{
    public long? Gross; public int? Rt; public int? Mc; public double? V30; public double? V7; public double? Prior; public int? Links; public DateOnly? Release;

    public TitleSignals Build() => new()
    {
        Kind = TitleKind.Movie, WorldwideGross = Gross, Tomatometer = Rt, Metascore = Mc, ViewsLast30 = V30,
        ViewsLast7 = V7 ?? V30, ViewsPrior23 = Prior ?? V30, Sitelinks = Links ?? 20, ReleaseDate = Release ?? new DateOnly(2026, 9, 1),
    };
}
