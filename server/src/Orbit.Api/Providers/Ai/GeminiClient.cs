using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orbit.Api.Providers.Ai;

public sealed class GeminiOptions
{
    public string? ApiKey { get; set; }
    /// <summary>Tried in order. Each model has its own free-tier quota, so a chain keeps synthesis going.</summary>
    public string[] Models { get; set; } = ["gemini-2.5-flash", "gemini-flash-lite-latest", "gemini-3.5-flash-lite", "gemini-2.5-flash-lite"];

    /// <summary>Minimum spacing between calls, to stay under free-tier per-minute limits.</summary>
    public int MinIntervalMs { get; set; } = 6500;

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
    private static readonly HashSet<string> ExhaustedToday = [];
    private static readonly SemaphoreSlim Pace = new(1, 1);
    private static DateTimeOffset _lastCall;

    public bool Configured => !string.IsNullOrWhiteSpace(_o.ApiKey);

    public async Task<(JsonNode Result, string Model)> GenerateJsonAsync(string system, string prompt, JsonObject schema, CancellationToken ct)
    {
        if (!Configured) throw new GeminiUnavailableException("Gemini API key not configured");
        ReserveCall();

        Exception? last = null;
        foreach (var model in _o.Models.Distinct())
        {
            lock (Gate) if (ExhaustedToday.Contains(model)) continue;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    return (await PacedCallAsync(model, system, prompt, schema, ct), model);
                }
                catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests && ex.Message.Contains("PerDay", StringComparison.Ordinal))
                {
                    // A daily quota won't recover with a retry; move to the next model.
                    last = ex;
                    lock (Gate) ExhaustedToday.Add(model);
                    log.LogWarning("Gemini {Model} daily quota exhausted; using the next model", model);
                    break;
                }
                catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable or HttpStatusCode.InternalServerError)
                {
                    last = ex;
                    log.LogWarning("Gemini {Model} returned {Status}; attempt {Attempt}", model, ex.StatusCode, attempt + 1);
                    await Task.Delay(TimeSpan.FromSeconds(10 * (attempt + 1)), ct);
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

    private async Task<JsonNode> PacedCallAsync(string model, string system, string prompt, JsonObject schema, CancellationToken ct)
    {
        await Pace.WaitAsync(ct);
        try
        {
            var wait = _lastCall.AddMilliseconds(_o.MinIntervalMs) - DateTimeOffset.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            _lastCall = DateTimeOffset.UtcNow;
        }
        finally
        {
            Pace.Release();
        }
        return await CallAsync(model, system, prompt, schema, ct);
    }

    private void ReserveCall()
    {
        lock (Gate)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (_day != today) { _day = today; _calls = 0; ExhaustedToday.Clear(); }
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
            throw new HttpRequestException($"Gemini {(int)res.StatusCode}: {Truncate(text, 1200)}", null, res.StatusCode);

        var root = JsonNode.Parse(text);
        var output = root?["candidates"]?[0]?["content"]?["parts"]?.AsArray()
            .Select(p => p?["text"]?.GetValue<string>())
            .FirstOrDefault(t => !string.IsNullOrEmpty(t));
        if (output is null) throw new JsonException("No text in Gemini response");
        return JsonNode.Parse(output) ?? throw new JsonException("Empty JSON");
    }

    private static string Truncate(string s, int n) => s.Length > n ? s[..n] : s;
}
