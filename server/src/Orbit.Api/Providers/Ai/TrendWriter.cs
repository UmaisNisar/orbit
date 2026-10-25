using System.Text;
using System.Text.Json.Nodes;
using Orbit.Api.Data;
using Orbit.Core;
using Orbit.Core.Culture;
using Orbit.Core.News;

namespace Orbit.Api.Providers.Ai;

public sealed record TrendInput(string TrendId, IReadOnlyList<Article> Reports);

public sealed record TrendWriteResult(
    string TrendId,
    bool IsInternetCulture,
    TrendKind? Kind,
    string Name,
    TrendExplainer Explainer,
    IReadOnlyList<string> Keywords,
    int Significance,
    bool Resurfacing,
    string Safety,
    string? SafetyNote,
    bool MerelyControversial,
    IReadOnlyList<string> OutlierArticleIds,
    int Dropped);

/// <summary>
/// Explains a trend for someone who has never seen it: what it is, where it came from,
/// what it means, how people use it and why it's around now. Same rules as the news
/// synthesis — only what the reports say, numbers must be in the cited reporting — plus
/// an explicit certainty on the origin and a safety screen.
/// </summary>
public sealed class TrendWriter(GeminiClient gemini, ILogger<TrendWriter> log)
{
    public const int ReportsPerTrend = 6;
    public const int TrendsPerCall = 5;

    private const string System = """
        You are the internet-culture editor of ORBIT, a calm, trustworthy daily briefing. For each cluster of reports, explain the trend
        to a smart reader who has never encountered it, without making them feel out of touch.

        Hard rules:
        - Use ONLY information in the numbered reports. Never add origins, dates, names, numbers, platforms or quotes from memory.
        - Origin: say where and when it started only if a report states it. certainty = "documented" when a report states it plainly
          (Know Your Meme entries count), "attributed" when a report hedges or attributes it ("reportedly", "is believed to"), "unclear" otherwise
          (then write "Where it started isn't clear from the reporting.").
        - whyNow must come from the reports (a new video, a celebrity using it, a spike the report describes). If the reports don't say, leave it empty.
        - Neutral, warm, concise. No slang you don't explain. No emojis. Do not reproduce long passages.
        - If the reports are not about one trend, list off-topic report numbers in "outliers".

        Classification:
        - isInternetCulture = true only for memes, viral videos/moments, online jokes and formats, internet slang, creator-driven trends,
          and online controversies that are themselves about internet culture. Ordinary news, product launches, game reviews, deals,
          celebrity gossip with no online-culture angle, and sports results are false.
        - Reports from Know Your Meme describe internet culture by definition. Judge their significance by how widely the reports say
          the meme or moment is being used, not by whether you already know it.
        - significance: 5 = crossed into mainstream culture (TV, politics, brands); 4 = widely recognisable across platforms;
          3 = big within a large community; 2 = notable but niche; 1 = trivial.
        - resurfacing = true only if a report says an older meme is being widely used again now. Anniversary posts and
          look-backs ("ten years ago today") are not resurfacing and are not trends: set isInternetCulture = false.
        - safety: "excluded" for harassment or pile-ons targeting private individuals, doxxing, non-consensual intimate imagery, dangerous
          challenges, content sexualising minors, embarrassing content about a child, or anything that would expose a private person
          to harm. "sensitive" for real controversies, tragedies, allegations about someone's personal life or relationships, or public
          figures in conflict (write neutral context and a one-line safetyNote). Otherwise "ok".
        - merelyControversial = true when the only reason it is discussed is outrage, with no wider cultural relevance.
        - keywords: 2 to 5 short phrases people would actually search or hashtag for this trend (lowercase, no #).
        - For sensitive trends, name them neutrally after the people or event, without words like "cheating", "scandal" or "meltdown".
        - whyNow must add something the origin doesn't say; if it would only repeat the origin, leave it empty.
        """;

    private static readonly JsonObject Schema = BuildSchema();

    public bool Available => gemini.Configured;

    public async Task<IReadOnlyList<TrendWriteResult>> WriteAsync(IReadOnlyList<TrendInput> batch, DateTimeOffset now, CancellationToken ct)
    {
        var prompt = new StringBuilder($"Current time (UTC): {now:yyyy-MM-dd HH:mm}.\n");
        foreach (var t in batch)
        {
            prompt.AppendLine($"\n=== TREND id={t.TrendId} ===");
            for (var i = 0; i < t.Reports.Count; i++)
            {
                var a = t.Reports[i];
                prompt.AppendLine($"[{i + 1}] {SourceCatalog.Find(a.SourceId)?.Name ?? a.SourceId} · {a.PublishedAt:yyyy-MM-dd}");
                prompt.AppendLine($"    Title: {a.Title}");
                if (!string.IsNullOrWhiteSpace(a.Excerpt)) prompt.AppendLine($"    Excerpt: {a.Excerpt}");
            }
        }
        var (json, model) = await gemini.GenerateJsonAsync(System, prompt.ToString(), Schema, ct);
        var results = new List<TrendWriteResult>();
        foreach (var node in json["trends"]?.AsArray() ?? [])
        {
            var input = batch.FirstOrDefault(b => b.TrendId == node?["id"]?.GetValue<string>());
            if (node is null || input is null) continue;
            try { results.Add(Validate(input, node, model, now)); }
            catch (Exception ex) { log.LogWarning(ex, "Discarded trend explainer for {Id}", input.TrendId); }
        }
        return results;
    }

    internal static TrendWriteResult Validate(TrendInput input, JsonNode n, string model, DateTimeOffset now)
    {
        var reports = input.Reports;
        var grounded = new HashSet<string>(Text.Numbers(string.Join(" ", reports.Select(r => r.Title + " " + r.Excerpt))));
        var dropped = 0;
        string? Checked(string key, int maxWords)
        {
            var v = (n[key] is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : null)?.Trim();
            if (string.IsNullOrWhiteSpace(v)) return null;
            if (!Text.Numbers(v).All(grounded.Contains) || Text.WordCount(v) > maxWords * 1.5) { dropped++; return null; }
            return v;
        }

        var lead = reports.OrderBy(r => SourceCatalog.Find(r.SourceId)?.Tier ?? 3).First();
        static double Overlap(string? a, string? b)
        {
            var x = Text.Tokens(a).ToHashSet();
            var y = Text.Tokens(b).ToHashSet();
            return x.Count == 0 || y.Count == 0 ? 0 : x.Intersect(y).Count() / (double)Math.Min(x.Count, y.Count);
        }
        var name = Checked("name", 12) ?? lead.Title;
        var what = Checked("whatItIs", 50) ?? lead.Excerpt;

        TrendOrigin? origin = null;
        if (n["origin"] is JsonObject o)
        {
            var text = o["text"]?.GetValue<string>()?.Trim();
            var certainty = o["certainty"]?.GetValue<string>() switch { "documented" => "documented", "attributed" => "attributed", _ => "unclear" };
            var idx = o["report"] is JsonValue rv && rv.TryGetValue<int>(out var i) ? i : 0;
            var cited = idx >= 1 && idx <= reports.Count ? reports[idx - 1] : null;
            // A documented or attributed origin needs a report behind it, and its dates must be in that report.
            if (certainty != "unclear" && (cited is null || !Text.Numbers(text).All(new HashSet<string>(Text.Numbers(cited.Title + " " + cited.Excerpt)).Contains)))
            {
                certainty = "unclear";
                text = "Where it started isn't clear from the reporting.";
                dropped++;
            }
            if (!string.IsNullOrWhiteSpace(text))
                origin = new TrendOrigin { Text = text, Certainty = certainty, SourceId = certainty == "unclear" ? null : cited?.SourceId, Url = certainty == "unclear" ? null : cited?.Url };
        }

        var outliers = (n["outliers"]?.AsArray() ?? []).Select(x => x?.GetValue<int>() ?? 0)
            .Where(i => i >= 1 && i <= reports.Count).Select(i => reports[i - 1].Id).ToList();
        if (outliers.Count * 2 >= reports.Count) outliers.Clear();

        var keywords = (n["keywords"]?.AsArray() ?? []).Select(x => Text.Normalize(x?.GetValue<string>())).Where(k => k.Length >= 3).Distinct().Take(5).ToList();
        var kind = n["kind"]?.GetValue<string>() switch
        {
            "meme" => TrendKind.Meme, "viral-moment" => TrendKind.ViralMoment, "slang" => TrendKind.Slang,
            "creator-trend" => TrendKind.CreatorTrend, "online-controversy" => TrendKind.OnlineControversy, _ => (TrendKind?)null,
        };
        var safety = n["safety"]?.GetValue<string>() is "excluded" or "sensitive" ? n["safety"]!.GetValue<string>() : "ok";

        return new TrendWriteResult(
            input.TrendId,
            n["isInternetCulture"]?.GetValue<bool>() ?? false,
            kind,
            name.Length > 90 ? Text.Truncate(name, 90) : name,
            new TrendExplainer
            {
                WhatItIs = what,
                Origin = origin,
                Meaning = Checked("meaning", 50),
                HowUsed = Checked("howUsed", 45),
                WhyNow = Checked("whyNow", 45) is { } why && Overlap(why, origin?.Text) < 0.7 ? why : null,
                Model = model,
                GeneratedAt = now,
            },
            keywords,
            Math.Clamp(n["significance"]?.GetValue<int>() ?? 1, 1, 5),
            n["resurfacing"]?.GetValue<bool>() ?? false,
            safety,
            Checked("safetyNote", 30),
            n["merelyControversial"]?.GetValue<bool>() ?? false,
            outliers,
            dropped);
    }

    private static JsonObject BuildSchema()
    {
        static JsonObject S(string d) => new() { ["type"] = "STRING", ["description"] = d };
        static JsonObject E(params string[] v) => new() { ["type"] = "STRING", ["enum"] = new JsonArray(v.Select(x => (JsonNode)x).ToArray()) };
        static JsonObject B() => new() { ["type"] = "BOOLEAN" };
        var trend = new JsonObject
        {
            ["type"] = "OBJECT",
            ["properties"] = new JsonObject
            {
                ["id"] = S("Trend id, copied exactly"),
                ["isInternetCulture"] = B(),
                ["kind"] = E("meme", "viral-moment", "slang", "creator-trend", "online-controversy", "none"),
                ["name"] = S("What people call it, at most 8 words, e.g. the meme's name"),
                ["whatItIs"] = S("One or two sentences, at most 40 words, for someone who has never seen it"),
                ["origin"] = new JsonObject
                {
                    ["type"] = "OBJECT",
                    ["properties"] = new JsonObject { ["text"] = S("Where and when it started, one sentence"), ["certainty"] = E("documented", "attributed", "unclear"), ["report"] = new JsonObject { ["type"] = "INTEGER" } },
                    ["required"] = new JsonArray("text", "certainty"),
                },
                ["meaning"] = S("What the joke or reference means, at most 40 words"),
                ["howUsed"] = S("How people use it, at most 35 words; empty if not a reusable format"),
                ["whyNow"] = S("Why it is circulating now, from the reports only, at most 35 words"),
                ["keywords"] = new JsonObject { ["type"] = "ARRAY", ["items"] = S("search phrase") },
                ["significance"] = new JsonObject { ["type"] = "INTEGER" },
                ["resurfacing"] = B(),
                ["safety"] = E("ok", "sensitive", "excluded"),
                ["safetyNote"] = S("For sensitive trends: one neutral line of context"),
                ["merelyControversial"] = B(),
                ["outliers"] = new JsonObject { ["type"] = "ARRAY", ["items"] = new JsonObject { ["type"] = "INTEGER" } },
            },
            ["required"] = new JsonArray("id", "isInternetCulture", "kind", "name", "whatItIs", "origin", "keywords", "significance", "resurfacing", "safety", "merelyControversial"),
        };
        return new JsonObject
        {
            ["type"] = "OBJECT",
            ["properties"] = new JsonObject { ["trends"] = new JsonObject { ["type"] = "ARRAY", ["items"] = trend } },
            ["required"] = new JsonArray("trends"),
        };
    }
}
