using System.Text.Json.Nodes;
using Orbit.Api.Data;
using Orbit.Api.Providers.Ai;
using Orbit.Core.Culture;
using Orbit.Core.Editorial;

namespace Orbit.Tests;

public class CultureRules
{
    private static readonly DateTimeOffset Now = new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly CultureScorer Scorer = new(new CultureOptions());

    private static TrendEvidence E(int outlets = 1, bool kym = false, int significance = 3, params PlatformSignal[] signals) =>
        new(outlets, kym, Now.AddHours(-30), Now.AddHours(-6), significance, IsInternetCulture: true, Excluded: false,
            MerelyControversial: false, Resurfacing: false, signals);

    private static PlatformSignal Sig(string platform, bool rising = true) => new(platform, $"On {platform}", "measured", rising, null);

    [Fact]
    public void One_unsupported_report_is_not_a_trend()
    {
        Assert.False(Scorer.Score(E(outlets: 1), Now).Qualifies);
        Assert.True(Scorer.Score(E(outlets: 2), Now).Qualifies);
        Assert.True(Scorer.Score(E(outlets: 1, signals: Sig("bluesky")), Now).Qualifies);
    }

    [Fact]
    public void A_know_your_meme_entry_alone_needs_broad_significance()
    {
        Assert.False(Scorer.Score(E(outlets: 1, kym: true, significance: 2), Now).Qualifies);
        Assert.True(Scorer.Score(E(outlets: 1, kym: true, significance: 3), Now).Qualifies);
    }

    [Fact]
    public void Exclusions_and_drama_never_qualify()
    {
        Assert.False(Scorer.Score(E(outlets: 4) with { Excluded = true }, Now).Qualifies);
        Assert.False(Scorer.Score(E(outlets: 4) with { MerelyControversial = true }, Now).Qualifies);
        Assert.False(Scorer.Score(E(outlets: 4) with { IsInternetCulture = false }, Now).Qualifies);
        Assert.False(Scorer.Score(E(outlets: 3, significance: 2) with { Kind = TrendKind.OnlineControversy }, Now).Qualifies);
        Assert.True(Scorer.Score(E(outlets: 3, significance: 3) with { Kind = TrendKind.OnlineControversy }, Now).Qualifies);
    }

    [Fact]
    public void Status_is_only_assigned_when_the_data_supports_it()
    {
        Assert.Null(Scorer.Score(E(outlets: 2), Now).Status);                                                  // no measured growth: no label
        Assert.Equal(TrendStatus.Spreading, Scorer.Score(E(outlets: 2, signals: Sig("bluesky")), Now).Status);
        Assert.Equal(TrendStatus.Widespread, Scorer.Score(E(outlets: 3, signals: [Sig("bluesky"), Sig("google-trends")]), Now).Status);
        var old = E(outlets: 2, signals: Sig("bluesky", rising: false)) with { LastReport = Now.AddDays(-5) };
        Assert.Equal(TrendStatus.Fading, Scorer.Score(old, Now).Status);
    }

    [Fact]
    public void Reasons_name_the_measurements()
    {
        var v = Scorer.Score(E(outlets: 3, kym: true, signals: new PlatformSignal("google-trends", "Google search trend", "“six seven” is trending in the US (200K+ searches)", true, null)), Now);
        Assert.Contains("Documented by Know Your Meme", v.Reasons);
        Assert.Contains("Covered by 3 independent outlets", v.Reasons);
        Assert.Contains(v.Reasons, r => r.Contains("200K+ searches"));
    }

    [Theory]
    [InlineData("11 Years Ago Today, The Guy She Told You Not To Worry About Stepped Into The Picture", true)]
    [InlineData("It's Been Nine Years Since Mom Found The Piss Drawer", true)]
    [InlineData("The 'South Park Nostalgia Trend' Showing Kyle Looking At An Old Photo Explained", false)]
    [InlineData("Two Goats Hired To Clear An Overgrown Lot In Japan", false)]
    public void Anniversary_posts_are_retrospectives(string title, bool retro) => Assert.Equal(retro, TrendRules.IsRetrospective(title));
}

public class TrendMatching
{
    [Fact]
    public void Phrases_match_whole_words_and_hashtags_match_exactly()
    {
        string[] k = ["six seven", "67 meme"];
        Assert.True(TrendMatcher.Matches(k, "Six seven", "Kids keep saying it", false));
        Assert.False(TrendMatcher.Matches(k, "Sixty-seven people injured", "", false));
        Assert.True(TrendMatcher.Matches(["nagi and pokke"], "NagiAndPokke", "", true));
        Assert.False(TrendMatcher.Matches(["goats"], "goats", "", true));             // too short for a tag match
    }

    [Fact]
    public void Common_single_words_never_match()
    {
        Assert.False(TrendMatcher.Matches(["trending"], "Trending now", "everything trending", false));
        Assert.False(TrendMatcher.Matches(["halloween"], "Halloween costumes", "", false));
        Assert.False(TrendMatcher.Matches(["pokke"], "Pokke the goat", "", false));      // single words under 7 letters are too ambiguous
        Assert.True(TrendMatcher.Matches(["labubus"], "Labubus sell out again", "", false));
    }
}

public class TrendExplainerValidation
{
    private static readonly DateTimeOffset Now = new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);

    private static TrendInput Input() => new("t1",
    [
        new Article { Id = "k", SourceId = "kym", Url = "https://kym.example/goats", Title = "Two Goats Named Nagi And Pokke Hired In Japan", Excerpt = "A railway company hired the goats in October 2026 to clear grass.", PublishedAt = Now },
        new Article { Id = "d", SourceId = "dailydot", Url = "https://dd.example/goats", Title = "The goat employees everyone loves", Excerpt = "Fans have made fan art of the pair.", PublishedAt = Now },
    ]);

    [Fact]
    public void Documented_origins_must_be_backed_by_the_cited_report()
    {
        var ok = JsonNode.Parse("""{"id":"t1","isInternetCulture":true,"kind":"viral-moment","name":"Nagi and Pokke","whatItIs":"Two goats hired to clear grass.","origin":{"text":"A Japanese railway company hired them in October 2026.","certainty":"documented","report":1},"keywords":["Nagi and Pokke"],"significance":3,"resurfacing":false,"safety":"ok","merelyControversial":false}""")!;
        var r = TrendWriter.Validate(Input(), ok, "test", Now);
        Assert.Equal("documented", r.Explainer.Origin!.Certainty);
        Assert.Equal("https://kym.example/goats", r.Explainer.Origin.Url);
        Assert.Equal(["nagi and pokke"], r.Keywords);

        var invented = JsonNode.Parse("""{"id":"t1","isInternetCulture":true,"kind":"viral-moment","name":"Nagi and Pokke","whatItIs":"Two goats.","origin":{"text":"It began on TikTok in 2019.","certainty":"documented","report":2},"keywords":[],"significance":3,"resurfacing":false,"safety":"ok","merelyControversial":false}""")!;
        var r2 = TrendWriter.Validate(Input(), invented, "test", Now);
        Assert.Equal("unclear", r2.Explainer.Origin!.Certainty);   // 2019 isn't in report 2
        Assert.Null(r2.Explainer.Origin.Url);
    }
}
