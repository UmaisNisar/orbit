using System.Text;
using System.Text.Json.Nodes;
using Orbit.Api.Data;
using Orbit.Core;
using Orbit.Core.News;

namespace Orbit.Api.Providers.Ai;

public sealed record SynthesisInput(string StoryId, NewsCategory Category, IReadOnlyList<Article> Reports, StorySynthesis? Previous);

public sealed record SynthesisResult(
    string StoryId,
    StorySynthesis Synthesis,
    Assessment Assessment,
    NewsCategory Category,
    IReadOnlyList<string> OutlierArticleIds,
    int DroppedFacts);

/// <summary>
/// Turns a cluster of reports into ORBIT's story format. The model only sees headlines
/// and publisher excerpts, and every output is checked afterwards: facts must cite the
/// reports they came from, and any number in the synthesis must appear in those reports,
/// otherwise the sentence is dropped. That check is what stops a fluent summary from
/// smuggling in a figure nobody reported.
/// </summary>
public sealed class StorySynthesizer(GeminiClient gemini, ILogger<StorySynthesizer> log)
{
    public const int ReportsPerStory = 8;
    public const int StoriesPerCall = 6;

    private static readonly string System = $"""
        You are the editor of ORBIT, a calm, rigorous daily briefing. You turn clusters of news reports into neutral story summaries.

        Hard rules:
        - Use ONLY information contained in the numbered reports. Never add facts, names, numbers, dates, quotes or events from memory.
        - Background may explain widely known context in general terms, but must not introduce specific figures, dates or claims absent from the reports.
        - When something is asserted by a party (a government, company, military, police, a study's authors), present it as a claim and name who says it.
        - Distinguish clearly: facts reported as established; claims attributed to someone; your own analysis (implications) which must be hedged.
        - Neutral, precise, non-sensational language. No hype words ("shocking", "massive", "slams"). No clickbait.
        - Do not invent disagreements between outlets. Only list perspectives when reports materially differ in facts or framing.
        - If the reports are not all about the same event, list the off-topic report numbers in "outliers" and write the story about the majority.

        Editorial judgement:
        {NewsScorer.Rubric}
        Reach: local (one city/region), national (one country), international (several countries), global (worldwide consequence).
        Development: "new" (first reported in this cluster), "majorUpdate" (a significant new turn in an ongoing story), "minorUpdate", "ongoing" (continuing coverage, nothing materially new).
        isNoise = true for: shopping deals, product reviews and hands-ons, celebrity gossip, listicles, opinion columns, quizzes, routine sports results, local crime without wider consequence, routine earnings, minor app updates, small funding rounds, rumours and leaks.
        canadaRelevant = true only if Canada, Canadian institutions or Canadians are materially involved or directly affected.
        """;

    private static readonly JsonObject Schema = BuildSchema();

    public bool Available => gemini.Configured;

    public async Task<IReadOnlyList<SynthesisResult>> SynthesizeAsync(IReadOnlyList<SynthesisInput> batch, DateTimeOffset now, CancellationToken ct)
    {
        var prompt = new StringBuilder();
        prompt.AppendLine($"Current time (UTC): {now:yyyy-MM-dd HH:mm}. Write a story object for each cluster below.");
        foreach (var s in batch)
        {
            prompt.AppendLine();
            prompt.AppendLine($"=== CLUSTER id={s.StoryId} section={s.Category} ===");
            if (s.Previous is { } prev)
                prompt.AppendLine($"Previously published summary (use it to describe whatChanged): {prev.Summary}");
            for (var i = 0; i < s.Reports.Count; i++)
            {
                var a = s.Reports[i];
                var src = SourceCatalog.Find(a.SourceId);
                prompt.AppendLine($"[{i + 1}] {src?.Name ?? a.SourceId} · {a.PublishedAt:yyyy-MM-dd HH:mm} UTC");
                prompt.AppendLine($"    Headline: {a.Title}");
                if (!string.IsNullOrWhiteSpace(a.Excerpt)) prompt.AppendLine($"    Excerpt: {a.Excerpt}");
            }
        }

        var (json, model) = await gemini.GenerateJsonAsync(System, prompt.ToString(), Schema, ct);
        var results = new List<SynthesisResult>();
        foreach (var node in json["stories"]?.AsArray() ?? [])
        {
            if (node is null) continue;
            var id = node["id"]?.GetValue<string>();
            var input = batch.FirstOrDefault(b => b.StoryId == id);
            if (input is null) continue;
            try
            {
                results.Add(Validate(input, node, model, now));
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Discarded synthesis for {Story}", id);
            }
        }
        return results;
    }

    internal static SynthesisResult Validate(SynthesisInput input, JsonNode n, string model, DateTimeOffset now)
    {
        var reports = input.Reports;
        var corpus = string.Join(" ", reports.Select(r => r.Title + " " + r.Excerpt));
        var grounded = new HashSet<string>(Text.Numbers(corpus));
        bool Grounded(string? s) => string.IsNullOrEmpty(s) || Text.Numbers(s).All(grounded.Contains);

        var outliers = (n["outliers"]?.AsArray() ?? [])
            .Select(x => x?.GetValue<int>() ?? 0)
            .Where(i => i >= 1 && i <= reports.Count)
            .Select(i => reports[i - 1].Id)
            .ToList();
        // A synthesis that disowns most of its own cluster isn't trustworthy.
        if (outliers.Count * 2 >= reports.Count) outliers.Clear();

        var lead = reports.OrderBy(r => SourceCatalog.Find(r.SourceId)?.Tier ?? 3).ThenByDescending(r => r.PublishedAt).First();

        var headline = Str(n, "headline");
        if (string.IsNullOrWhiteSpace(headline) || !Grounded(headline) || headline.Length > 140) headline = lead.Title;
        var summary = Str(n, "summary");
        if (string.IsNullOrWhiteSpace(summary) || !Grounded(summary)) summary = lead.Excerpt;

        var dropped = 0;
        var facts = new List<SynthFact>();
        foreach (var f in n["keyFacts"]?.AsArray() ?? [])
        {
            var text = f?["text"]?.GetValue<string>();
            var refs = (f?["sources"]?.AsArray() ?? []).Select(x => x?.GetValue<int>() ?? 0).Where(i => i >= 1 && i <= reports.Count).Distinct().ToList();
            if (string.IsNullOrWhiteSpace(text) || refs.Count == 0) { dropped++; continue; }
            var cited = string.Join(" ", refs.Select(i => reports[i - 1].Title + " " + reports[i - 1].Excerpt));
            var citedNumbers = new HashSet<string>(Text.Numbers(cited));
            if (!Text.Numbers(text).All(citedNumbers.Contains)) { dropped++; continue; }
            facts.Add(new SynthFact
            {
                Text = text.Trim(),
                Kind = f?["kind"]?.GetValue<string>() == "claim" ? "claim" : "fact",
                Sources = refs.Select(i => reports[i - 1].SourceId).Distinct().ToList(),
            });
        }

        string? Checked(string key)
        {
            var v = Str(n, key);
            if (string.IsNullOrWhiteSpace(v)) return null;
            if (Grounded(v)) return v.Trim();
            dropped++;
            return null;
        }
        List<string> CheckedList(string key) =>
            (n[key]?.AsArray() ?? []).Select(x => x?.GetValue<string>()).Where(s => !string.IsNullOrWhiteSpace(s) && Grounded(s)).Select(s => s!.Trim()).Take(3).ToList();

        var perspectives = (n["perspectives"]?.AsArray() ?? [])
            .Select(p => (Report: p?["report"]?.GetValue<int>() ?? 0, Angle: p?["angle"]?.GetValue<string>()))
            .Where(p => p.Report >= 1 && p.Report <= reports.Count && !string.IsNullOrWhiteSpace(p.Angle) && Grounded(p.Angle))
            .Select(p => new SynthPerspective { SourceId = reports[p.Report - 1].SourceId, Angle = p.Angle!.Trim() })
            .DistinctBy(p => p.SourceId)
            .Take(4)
            .ToList();

        var topics = (n["topics"]?.AsArray() ?? []).Select(x => x?.GetValue<string>() ?? "").Where(Topics.IsValid).Distinct().Take(3).ToList();
        var category = Str(n, "section") == "Tech" ? NewsCategory.Tech : Str(n, "section") == "World" ? NewsCategory.World : input.Category;

        var assessment = new Assessment(
            Impact: Math.Clamp(Int(n, "impact", 2), 1, 5),
            Urgency: Math.Clamp(Int(n, "urgency", 2), 1, 5),
            Reach: Str(n, "reach") switch { "global" => Reach.Global, "international" => Reach.International, "national" => Reach.National, _ => Reach.Local },
            Development: Str(n, "development") switch { "majorUpdate" => Development.MajorUpdate, "minorUpdate" => Development.MinorUpdate, "ongoing" => Development.Ongoing, _ => Development.New },
            IsNoise: n["isNoise"]?.GetValue<bool>() ?? false,
            CanadaRelevant: n["canadaRelevant"]?.GetValue<bool>() ?? false,
            Topics: topics,
            FromSynthesis: true);

        var synthesis = new StorySynthesis
        {
            Headline = headline.Trim(),
            Summary = summary.Trim(),
            KeyFacts = facts.Take(5).ToList(),
            WhyItMatters = Checked("whyItMatters") ?? "",
            WhatChanged = input.Previous is null ? null : Checked("whatChanged"),
            Uncertain = CheckedList("uncertain"),
            Background = Checked("background"),
            Implications = Checked("implications"),
            WatchNext = CheckedList("watchNext"),
            Perspectives = perspectives.Count >= 2 ? perspectives : [],
            Model = model,
            GeneratedAt = now,
        };
        return new SynthesisResult(input.StoryId, synthesis, assessment, category, outliers, dropped);
    }

    private static string Str(JsonNode n, string key) => n[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
    private static int Int(JsonNode n, string key, int fallback) => n[key] is JsonValue v && v.TryGetValue<int>(out var i) ? i : fallback;

    private static JsonObject BuildSchema()
    {
        static JsonObject S(string desc) => new() { ["type"] = "STRING", ["description"] = desc };
        static JsonObject Arr(JsonObject items) => new() { ["type"] = "ARRAY", ["items"] = items };
        static JsonObject Enum(params string[] values) => new() { ["type"] = "STRING", ["enum"] = new JsonArray(values.Select(v => (JsonNode)v).ToArray()) };

        var story = new JsonObject
        {
            ["type"] = "OBJECT",
            ["properties"] = new JsonObject
            {
                ["id"] = S("Cluster id, copied exactly"),
                ["section"] = Enum("World", "Tech"),
                ["headline"] = S("Neutral, specific headline, sentence case, at most 90 characters"),
                ["summary"] = S("Two or three sentences, at most 60 words: what happened"),
                ["keyFacts"] = Arr(new JsonObject
                {
                    ["type"] = "OBJECT",
                    ["properties"] = new JsonObject
                    {
                        ["text"] = S("One fact, at most 25 words. For claims, name who claims it."),
                        ["kind"] = Enum("fact", "claim"),
                        ["sources"] = Arr(new JsonObject { ["type"] = "INTEGER" }),
                    },
                    ["required"] = new JsonArray("text", "kind", "sources"),
                }),
                ["whyItMatters"] = S("One or two sentences, at most 45 words: the concrete consequence for people, markets or the field"),
                ["whatChanged"] = S("If a previous summary is given: what is new since then, one sentence. Otherwise empty."),
                ["uncertain"] = Arr(S("A consequential open question the reports explicitly leave unresolved (not trivia such as exact dates); omit if none")),
                ["background"] = S("Two or three sentences of general context, no figures absent from the reports"),
                ["implications"] = S("One or two hedged sentences of analysis: what this could lead to"),
                ["watchNext"] = Arr(S("A concrete upcoming event mentioned in the reports")),
                ["perspectives"] = Arr(new JsonObject
                {
                    ["type"] = "OBJECT",
                    ["properties"] = new JsonObject { ["report"] = new JsonObject { ["type"] = "INTEGER" }, ["angle"] = S("How this outlet's account materially differs, one sentence") },
                    ["required"] = new JsonArray("report", "angle"),
                }),
                ["topics"] = Arr(Enum(Topics.All.Select(t => t.Key).ToArray())),
                ["impact"] = new JsonObject { ["type"] = "INTEGER" },
                ["urgency"] = new JsonObject { ["type"] = "INTEGER" },
                ["reach"] = Enum("local", "national", "international", "global"),
                ["development"] = Enum("new", "majorUpdate", "minorUpdate", "ongoing"),
                ["isNoise"] = new JsonObject { ["type"] = "BOOLEAN" },
                ["canadaRelevant"] = new JsonObject { ["type"] = "BOOLEAN" },
                ["outliers"] = Arr(new JsonObject { ["type"] = "INTEGER" }),
            },
            ["required"] = new JsonArray("id", "section", "headline", "summary", "keyFacts", "whyItMatters", "topics", "impact", "urgency", "reach", "development", "isNoise", "canadaRelevant"),
        };
        return new JsonObject
        {
            ["type"] = "OBJECT",
            ["properties"] = new JsonObject { ["stories"] = Arr(story) },
            ["required"] = new JsonArray("stories"),
        };
    }
}
