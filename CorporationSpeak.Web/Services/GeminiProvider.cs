using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CorporateSpeak.Models;
using Microsoft.Extensions.Options;

namespace CorporateSpeak.Services;

/// <summary>
/// Google AI Studio (Gemini) provider using the free "generateContent" REST endpoint.
/// Gemini has no dedicated system role, so the system prompt is folded into the first
/// user turn via systemInstruction.
/// </summary>
public sealed class GeminiProvider : ILlmProvider
{
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/models";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;
    private readonly LlmOptions _opts;

    public GeminiProvider(IHttpClientFactory httpFactory, IOptions<LlmOptions> opts)
    {
        _http = httpFactory.CreateClient();
        _opts = opts.Value;
    }

    public async Task<string> CompleteAsync(IReadOnlyList<ChatMessage> messages, GenerationSettings settings, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_opts.GeminiApiKey))
        {
            throw new LlmException("Gemini API key is not configured. Set Llm:GeminiApiKey (or Llm__GeminiApiKey in .env).");
        }

        var model = string.IsNullOrWhiteSpace(settings.Model) ? _opts.GeminiModel : settings.Model!.Trim();

        var systemText = string.Join("\n\n", messages
            .Where(m => m.Role == ChatRole.System)
            .Select(m => m.Content));

        var contents = messages
            .Where(m => m.Role != ChatRole.System)
            .Select(m => new GeminiContent(
                Role: m.Role == ChatRole.Assistant ? "model" : "user",
                Parts: new[] { new GeminiPart(m.Content) }))
            .ToList();

        var body = new GeminiRequest(
            Contents: contents,
            SystemInstruction: string.IsNullOrWhiteSpace(systemText)
                ? null
                : new GeminiContent(null, new[] { new GeminiPart(systemText) }),
            GenerationConfig: new GeminiGenerationConfig(settings.Temperature, settings.MaxTokens));

        var url = $"{Endpoint}/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(_opts.GeminiApiKey)}";

        using var content = new StringContent(JsonSerializer.Serialize(body, JsonOpts), Encoding.UTF8, "application/json");

        HttpResponseMessage resp;
        try
        {
            resp = await _http.PostAsync(url, content, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new LlmException("Could not reach the Gemini API.", ex);
        }

        var json = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new LlmException($"Gemini API returned {(int)resp.StatusCode}: {Truncate(json)}");
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var text = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new LlmException("Gemini returned an empty response.");
            }
            return text;
        }
        catch (Exception ex) when (ex is not LlmException)
        {
            throw new LlmException($"Could not parse the Gemini response: {Truncate(json)}", ex);
        }
    }

    private static string Truncate(string s) => s.Length <= 400 ? s : s[..400] + "…";

    // --- Wire format ---------------------------------------------------------

    private sealed record GeminiRequest(
        [property: JsonPropertyName("contents")] List<GeminiContent> Contents,
        [property: JsonPropertyName("systemInstruction")] GeminiContent? SystemInstruction,
        [property: JsonPropertyName("generationConfig")] GeminiGenerationConfig GenerationConfig);

    private sealed record GeminiContent(
        [property: JsonPropertyName("role")] string? Role,
        [property: JsonPropertyName("parts")] GeminiPart[] Parts);

    private sealed record GeminiPart(
        [property: JsonPropertyName("text")] string Text);

    private sealed record GeminiGenerationConfig(
        [property: JsonPropertyName("temperature")] double Temperature,
        [property: JsonPropertyName("maxOutputTokens")] int MaxOutputTokens);
}
