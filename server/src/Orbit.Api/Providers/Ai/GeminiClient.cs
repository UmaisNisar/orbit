using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orbit.Api.Providers.Ai;

public sealed class GeminiOptions
{
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "gemini-2.5-flash";
    public string FallbackModel { get; set; } = "gemini-2.5-flash-lite";

    /// <summary>Calls per UTC day before ORBIT stops asking (free-tier protection).</summary>
    public int DailyCallBudget { get; set; } = 220;
}

public sealed class GeminiUnavailableException(string message) : Exception(message);

/// <summary>
/// Minimal Gemini generateContent client with a JSON response schema. Falls back to a
/// lighter model when the primary is overloaded or rate-limited, and keeps a daily call
/// budget so a busy news day can't exhaust the free tier.
/// </summary>
public sealed class GeminiClient(HttpClient http, Microsoft.Extensions.Options.IOptions<GeminiOptions> options, ILogger<GeminiClient> log)
{
    private readonly GeminiOptions _o = options.Value;
    private static int _calls;
    private static DateOnly _day;
    private static readonly Lock Gate = new();

    public bool Configured => !string.IsNullOrWhiteSpace(_o.ApiKey);

    public async Task<(JsonNode Result, string Model)> GenerateJsonAsync(string system, string prompt, JsonObject schema, CancellationToken ct)
    {
        if (!Configured) throw new GeminiUnavailableException("Gemini API key not configured");
        ReserveCall();

        var models = new[] { _o.Model, _o.FallbackModel }.Distinct();
        Exception? last = null;
        foreach (var model in models)
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    return (await CallAsync(model, system, prompt, schema, ct), model);
                }
                catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable or HttpStatusCode.InternalServerError)
                {
                    last = ex;
                    log.LogWarning("Gemini {Model} returned {Status}; attempt {Attempt}", model, ex.StatusCode, attempt + 1);
                    await Task.Delay(TimeSpan.FromSeconds(4 * (attempt + 1)), ct);
                }
                catch (JsonException ex)
                {
                    last = ex;
                    log.LogWarning("Gemini {Model} returned malformed JSON", model);
                }
            }
        }
        throw new GeminiUnavailableException(last?.Message ?? "Gemini failed");
    }

    private void ReserveCall()
    {
        lock (Gate)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (_day != today) { _day = today; _calls = 0; }
            if (_calls >= _o.DailyCallBudget) throw new GeminiUnavailableException("Daily Gemini budget reached");
            _calls++;
        }
    }

    private async Task<JsonNode> CallAsync(string model, string system, string prompt, JsonObject schema, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = system }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = prompt }),
            }),
            ["generationConfig"] = new JsonObject
            {
                ["temperature"] = 0.2,
                ["responseMimeType"] = "application/json",
                ["responseSchema"] = schema.DeepClone(),
            },
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        req.Headers.Add("x-goog-api-key", _o.ApiKey);

        using var res = await http.SendAsync(req, ct);
        var text = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new HttpRequestException($"Gemini {(int)res.StatusCode}: {Truncate(text)}", null, res.StatusCode);

        var root = JsonNode.Parse(text);
        var output = root?["candidates"]?[0]?["content"]?["parts"]?.AsArray()
            .Select(p => p?["text"]?.GetValue<string>())
            .FirstOrDefault(t => !string.IsNullOrEmpty(t));
        if (output is null) throw new JsonException("No text in Gemini response");
        return JsonNode.Parse(output) ?? throw new JsonException("Empty JSON");
    }

    private static string Truncate(string s) => s.Length > 300 ? s[..300] : s;
}
