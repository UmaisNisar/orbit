using System.Text.Json.Nodes;
using Orbit.Api.Data;
using Orbit.Api.Providers.Ai;
using Orbit.Api.Providers.News;
using Orbit.Core;
using Orbit.Core.Editorial;
using Orbit.Core.News;

namespace Orbit.Tests;

public class ClusteringTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
    private static int _n;
    private static ClusterArticle A(string source, string title, string excerpt, int minutes = 0) =>
        new($"a{++_n}", source, title, excerpt, T0.AddMinutes(minutes), NewsCategory.World, null);

    [Fact]
    public void Reports_of_the_same_event_from_different_outlets_form_one_story()
    {
        var incoming = new[]
        {
            A("bbc", "Venezuelan opposition leader María Corina Machado returns after months in exile", "Machado appeared at a church in Lara state."),
            A("guardian", "Exiled opposition leader María Corina Machado returns to Venezuela", "The Nobel laureate announced her return on social media.", 20),
            A("france24", "Opposition leader Machado returns to Venezuela after 10 months in exile", "Machado returned on Sunday.", 40),
        };
        var result = new StoryClusterer(new NewsOptions()).Assign([], incoming);
        Assert.Single(result.Select(r => r.ClusterId).Distinct());
    }

    [Fact]
    public void Stories_that_share_vocabulary_but_not_actors_stay_apart()
    {
        var incoming = new[]
        {
            A("bbc", "Brazilians vote in tight presidential election runoff", "Lula faces Bolsonaro in Brazil's runoff."),
            A("guardian", "Bulgarian presidential election heads to run-off after record low turnout", "Bulgaria's vote was inconclusive.", 15),
        };
        var result = new StoryClusterer(new NewsOptions()).Assign([], incoming);
        Assert.Equal(2, result.Select(r => r.ClusterId).Distinct().Count());
    }

    [Fact]
    public void Existing_story_ids_are_kept_when_new_reports_join()
    {
        var existing = new[] { A("bbc", "Earthquake strikes off the coast of Japan, tsunami warning issued", "A magnitude 7.1 earthquake struck.") with { ClusterId = "stable1234" } };
        var incoming = new[] { A("nyt", "Japan earthquake triggers tsunami warning along coast", "The 7.1 magnitude quake struck off Japan.", 30) };
        var result = new StoryClusterer(new NewsOptions()).Assign(existing, incoming);
        Assert.Equal("stable1234", result.Single().ClusterId);
        Assert.False(result.Single().NewCluster);
    }

    [Fact]
    public void Merger_folds_a_duplicate_into_the_better_sourced_story()
    {
        var stories = new[]
        {
            new MergeCandidate("big", NewsCategory.World, "British Columbia Conservatives win majority in snap provincial election", "The Conservatives won a majority in B.C.", 3, T0),
            new MergeCandidate("small", NewsCategory.World, "Conservatives win majority in British Columbia election", "B.C. Conservatives secured a majority.", 1, T0.AddHours(1)),
            new MergeCandidate("other", NewsCategory.World, "Storms disrupt travel across northern Europe", "Two storms hit.", 2, T0),
        };
        var merges = new StoryMerger(new NewsOptions()).Find(stories);
        var m = Assert.Single(merges);
        Assert.Equal(("small", "big"), (m.From, m.Into));
    }
}

public class ScoringTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);

    private static StoryInput Story(NewsCategory cat, Assessment? a, params string[] sources) => new(
        cat, sources.Select(s => new StoryMember(s, "Headline", "Excerpt", Now.AddHours(-1))).ToList(), Now.AddHours(-2), a);

    private static Assessment Synth(int impact) => new(impact, 3, Reach.International, Development.New, false, false, ["politics"], true);

    [Fact]
    public void Two_independent_outlets_clear_the_evidence_floor()
    {
        var score = new NewsScorer(new NewsOptions()).Score(Story(NewsCategory.World, null, "bbc", "guardian"), Now);
        Assert.True(score.MeetsEvidenceFloor);
    }

    [Fact]
    public void A_lone_report_needs_a_synthesised_high_impact_judgement()
    {
        var scorer = new NewsScorer(new NewsOptions());
        Assert.False(scorer.Score(Story(NewsCategory.World, null, "bbc"), Now).MeetsEvidenceFloor);
        Assert.False(scorer.Score(Story(NewsCategory.World, Synth(3), "bbc"), Now).MeetsEvidenceFloor);
        Assert.True(scorer.Score(Story(NewsCategory.World, Synth(4), "bbc"), Now).MeetsEvidenceFloor);
        // Tier-2 outlets can stand alone in Tech, not in World.
        Assert.False(scorer.Score(Story(NewsCategory.World, Synth(5), "aljazeera"), Now).MeetsEvidenceFloor);
        Assert.True(scorer.Score(Story(NewsCategory.Tech, Synth(4), "verge"), Now).MeetsEvidenceFloor);
    }

    [Fact]
    public void Noise_is_heavily_discounted_and_reasons_cite_measured_facts()
    {
        var scorer = new NewsScorer(new NewsOptions());
        var real = scorer.Score(Story(NewsCategory.World, Synth(4), "bbc", "guardian", "nyt"), Now);
        var noise = scorer.Score(Story(NewsCategory.World, Synth(4) with { IsNoise = true }, "bbc", "guardian", "nyt"), Now);
        Assert.True(noise.Score < real.Score * 0.5);
        Assert.Contains(real.Reasons, r => r.Contains("3 outlets"));
    }

    [Fact]
    public void Personalisation_never_removes_the_baseline_top_stories()
    {
        var items = Enumerable.Range(0, 6).Select(i => new Item(1 - i * 0.1, ["conflict"])).ToList();
        var prefs = new ReaderPreferences(new HashSet<string>(), new HashSet<string> { "conflict" }, false);
        var ranked = new Personalizer(new EditorialOptions()).Rank(items, prefs);
        Assert.Equal(3, ranked.Count);
        Assert.Equal(items.Take(3), ranked.Select(r => r.Item));
    }

    private sealed record Item(double Score, IReadOnlyList<string> Topics) : IRankable
    {
        public bool CanadaRelevant => false;
    }
}

public class SynthesisValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);

    private static SynthesisInput Input() => new("s1", NewsCategory.World,
    [
        new Article { Id = "a1", SourceId = "bbc", Url = "https://bbc.example/1", Title = "Audi to build $4 billion factory in Georgia", Excerpt = "The plant will create 4,500 jobs.", PublishedAt = Now },
        new Article { Id = "a2", SourceId = "guardian", Url = "https://guardian.example/1", Title = "Audi plans US plant", Excerpt = "Audi's CEO said the factory responds to tariffs.", PublishedAt = Now },
    ], null);

    [Fact]
    public void Facts_with_figures_absent_from_their_cited_reports_are_dropped()
    {
        var json = JsonNode.Parse("""
        {
          "id": "s1", "section": "World", "headline": "Audi to build $4 billion SUV factory in Georgia",
          "summary": "Audi will build a $4 billion plant creating 4,500 jobs.",
          "keyFacts": [
            { "text": "The plant will create 4,500 jobs.", "kind": "fact", "sources": [1] },
            { "text": "The plant will cost $7 billion.", "kind": "fact", "sources": [1] },
            { "text": "Audi's CEO said it responds to tariffs.", "kind": "claim", "sources": [2] },
            { "text": "An uncited statement.", "kind": "fact", "sources": [] }
          ],
          "whyItMatters": "It adds 9,000 indirect jobs.",
          "topics": ["economy", "nonsense"], "impact": 4, "urgency": 2, "reach": "national", "development": "new",
          "isNoise": false, "canadaRelevant": false
        }
        """)!;
        var r = StorySynthesizer.Validate(Input(), json, "test", Now);
        Assert.Equal(2, r.Synthesis.KeyFacts.Count);
        Assert.DoesNotContain(r.Synthesis.KeyFacts, f => f.Text.Contains("$7"));
        Assert.Equal("claim", r.Synthesis.KeyFacts[1].Kind);
        Assert.Equal("", r.Synthesis.WhyItMatters);      // "9,000" isn't in the reporting
        Assert.Equal(["economy"], r.Assessment.Topics);   // unknown topics are discarded
        Assert.Equal(3, r.DroppedFacts);
    }

    [Fact]
    public void An_ungrounded_headline_falls_back_to_the_most_credible_outlet()
    {
        var json = JsonNode.Parse("""{ "id": "s1", "headline": "Audi to build $9 billion plant", "summary": "Audi plans a plant.", "keyFacts": [], "whyItMatters": "", "topics": [], "impact": 3, "urgency": 2, "reach": "national", "development": "new", "isNoise": false, "canadaRelevant": false }""")!;
        var r = StorySynthesizer.Validate(Input(), json, "test", Now);
        Assert.Equal("Audi to build $4 billion factory in Georgia", r.Synthesis.Headline);
    }
}

public class FeedReaderTests
{
    [Fact]
    public void Parses_rss2_with_media_and_rfc822_dates()
    {
        var xml = """
            <rss version="2.0" xmlns:media="http://search.yahoo.com/mrss/"><channel>
              <item><title>Storm &amp; floods</title><link>https://ex.com/a?utm_source=rss&amp;id=7#top</link>
                <description><![CDATA[<p>Heavy rain fell.</p> Continue reading...]]></description>
                <pubDate>Sun, 25 Oct 2026 14:05:00 GMT</pubDate>
                <media:content url="https://img.ex/s.jpg" width="140"/><media:content url="https://img.ex/l.jpg" width="1200"/></item>
            </channel></rss>
            """;
        var item = Assert.Single(FeedReader.Parse(xml));
        Assert.Equal("Storm & floods", item.Title);
        Assert.Equal("Heavy rain fell.", item.Excerpt);
        Assert.Equal("https://img.ex/l.jpg", item.ImageUrl);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 14, 5, 0, TimeSpan.Zero), item.PublishedAt);
        Assert.Equal("https://ex.com/a?id=7", FeedReader.Canonical(item.Url));
    }

    [Fact]
    public void Parses_atom_and_rdf()
    {
        var atom = """<feed xmlns="http://www.w3.org/2005/Atom"><entry><title>Chip news</title><link rel="alternate" href="https://ex.com/c"/><published>2026-10-25T09:00:00Z</published><summary>Text</summary></entry></feed>""";
        var rdf = """<rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns="http://purl.org/rss/1.0/" xmlns:dc="http://purl.org/dc/elements/1.1/"><item rdf:about="https://dw.ex/x"><title>DW item</title><link>https://dw.ex/x</link><dc:date>2026-10-25T10:00:00+02:00</dc:date></item></rdf:RDF>""";
        Assert.Equal("https://ex.com/c", Assert.Single(FeedReader.Parse(atom)).Url);
        var dw = Assert.Single(FeedReader.Parse(rdf));
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 8, 0, 0, TimeSpan.Zero), dw.PublishedAt);
    }

    [Theory]
    [InlineData("Sun, 25 Oct 2026 10:00:00 EDT", 14)]
    [InlineData("Sun, 25 Oct 2026 10:00:00 +0100", 9)]
    [InlineData("2026-10-25T10:00:00.000Z", 10)]
    public void Dates_in_many_formats_resolve_to_utc(string raw, int utcHour) =>
        Assert.Equal(utcHour, FeedReader.ParseDate(raw)!.Value.UtcDateTime.Hour);

    [Fact]
    public void Oversized_cdn_renditions_are_capped() =>
        Assert.Equal("https://cdn.ex/dims3/default/resize/1600x/quality/85/x.jpg", FeedReader.SizeImage("https://cdn.ex/dims3/default/resize/8127x5418!/quality/85/x.jpg"));
}

public class TextTests
{
    [Fact]
    public void Entities_ignore_the_sentence_initial_capital() =>
        Assert.Equal(new HashSet<string> { "japan", "nhk" }, Text.Entities("Earthquake hits Japan, NHK reports"));

    [Fact]
    public void Topic_guess_needs_more_than_one_stray_word()
    {
        Assert.Contains("canada", Topics.Guess("Ottawa announces new housing plan", "Canadian provinces react.", NewsCategory.World));
        Assert.Empty(Topics.Guess("A quiet day", "Nothing much happened.", NewsCategory.World));
    }
}
