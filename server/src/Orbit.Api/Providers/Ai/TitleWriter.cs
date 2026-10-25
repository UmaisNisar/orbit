using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Orbit.Api.Data;
using Orbit.Core;

namespace Orbit.Api.Providers.Ai;

/// <summary>
/// Writes a short, spoiler-free premise for a title from its Wikipedia lead or TVmaze
/// summary. Only qualifying titles are sent, and only once: after a premise is written
/// its source becomes "ai-premise" and the pipeline stops re-queuing it.
/// </summary>
public sealed partial class TitleWriter(GeminiClient gemini, ILogger<TitleWriter> log)
{
    private readonly List<(Title Row, string Source)> _queue = [];

    private const string System = """
        You write one spoiler-free premise for each film or series, for a calm culture briefing.
        Rules: at most 38 words; present tense; describe the setup only (who, where, what they set out to do), never twists, deaths, endings or later-season events;
        use only information in the provided text; no reviews, box office, awards or production trivia; no hype words; do not start with the title.
        """;

    public void Queue(Title row, string sourceText)
    {
        if (!row.Qualifies || !gemini.Configured) return;
        if (_queue.Any(q => q.Row.Id == row.Id)) return;
        _queue.Add((row, sourceText));
    }

    public async Task FlushAsync(CancellationToken ct)
    {
        if (_queue.Count == 0) return;
        foreach (var batch in _queue.Chunk(10))
        {
            var prompt = new StringBuilder();
            foreach (var (row, src) in batch)
            {
                prompt.AppendLine($"=== id={row.Id} kind={row.Kind} title={row.Name}");
                prompt.AppendLine(Text.Truncate(src, 1800));
            }
            var schema = new JsonObject
            {
                ["type"] = "OBJECT",
                ["properties"] = new JsonObject
                {
                    ["items"] = new JsonObject
                    {
                        ["type"] = "ARRAY",
                        ["items"] = new JsonObject
                        {
                            ["type"] = "OBJECT",
                            ["properties"] = new JsonObject { ["id"] = new JsonObject { ["type"] = "STRING" }, ["premise"] = new JsonObject { ["type"] = "STRING" } },
                            ["required"] = new JsonArray("id", "premise"),
                        },
                    },
                },
                ["required"] = new JsonArray("items"),
            };
            try
            {
                var (json, _) = await gemini.GenerateJsonAsync(System, prompt.ToString(), schema, ct);
                foreach (var item in json["items"]?.AsArray() ?? [])
                {
                    var id = item?["id"]?.GetValue<string>();
                    var premise = item?["premise"]?.GetValue<string>()?.Trim();
                    var match = batch.FirstOrDefault(b => b.Row.Id == id);
                    if (match.Row is null || string.IsNullOrWhiteSpace(premise)) continue;
                    var grounded = new HashSet<string>(Text.Numbers(match.Source));
                    if (!Text.Numbers(premise).All(grounded.Contains) || Text.WordCount(premise) > 50) continue;
                    var data = match.Row.Data;
                    data.Overview = premise;
                    data.OverviewSource = "ai-premise";
                    match.Row.Data = data;
                }
            }
            catch (GeminiUnavailableException ex)
            {
                log.LogWarning("Premise writing skipped: {Reason}", ex.Message);
                break;
            }
        }
        _queue.Clear();
    }

    /// <summary>
    /// Without the model: the lead sentence that describes the story ("It follows…"),
    /// else Wikipedia's short description. Never the whole lead, which often summarises reception.
    /// </summary>
    public static string? FallbackPremise(string lead, string? description)
    {
        var sentences = SentenceRx().Split(lead.Replace('\n', ' ')).Select(s => s.Trim()).Where(s => s.Length > 20).ToList();
        var premise = sentences.FirstOrDefault(s => PremiseRx().IsMatch(s));
        if (premise is not null) return Text.Truncate(premise, 300);
        // The first sentence ("X is a 2026 film directed by…") still says more than the short description.
        if (sentences.FirstOrDefault() is { } first) return Text.Truncate(first, 300);
        return description is null ? null : char.ToUpperInvariant(description[0]) + description[1..] + ".";
    }

    [GeneratedRegex(@"(?<=[.!?])\s+(?=[A-Z])")]
    private static partial Regex SentenceRx();
    [GeneratedRegex(@"\b(follows|is about|tells the story|centers on|centres on|story of|set in|revolves around)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PremiseRx();
}
