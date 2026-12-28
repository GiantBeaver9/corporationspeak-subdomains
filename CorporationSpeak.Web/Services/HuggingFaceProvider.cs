using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CorporateSpeak.Models;
using Microsoft.Extensions.Options;

namespace CorporateSpeak.Services;

/// <summary>
/// Hugging Face provider using the OpenAI-compatible Inference Router
/// (https://router.huggingface.co/v1/chat/completions). Works with a HF Pro token
/// and any chat model exposed through Inference Providers.
/// </summary>
public sealed class HuggingFaceProvider : ILlmProvider
{
    private const string Endpoint = "https://router.huggingface.co/v1/chat/completions";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;
    private readonly LlmOptions _opts;

    public HuggingFaceProvider(IHttpClientFactory httpFactory, IOptions<LlmOptions> opts)
    {
        _http = httpFactory.CreateClient();
        _opts = opts.Value;
    }

    public async Task<string> CompleteAsync(IReadOnlyList<ChatMessage> messages, GenerationSettings settings, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_opts.HuggingFaceApiKey))
        {
            throw new LlmException("Hugging Face API key is not configured. Set Llm:HuggingFaceApiKey (or Llm__HuggingFaceApiKey in .env).");
        }

        var model = string.IsNullOrWhiteSpace(settings.Model) ? _opts.HuggingFaceModel : settings.Model!.Trim();

        var payload = new HfRequest(
            Model: model,
            Messages: messages.Select(m => new HfMessage(RoleName(m.Role), m.Content)).ToList(),
            Temperature: settings.Temperature,
            MaxTokens: settings.MaxTokens);

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opts.HuggingFaceApiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(payload, JsonOpts), Encoding.UTF8, "application/json");

        HttpResponseMessage resp;
        try
        {
            resp = await _http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new LlmException("Could not reach the Hugging Face API.", ex);
        }

        var json = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new LlmException($"Hugging Face API returned {(int)resp.StatusCode}: {Truncate(json)}");
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var message = doc.RootElement.GetProperty("choices")[0].GetProperty("message");

            string? text = null;
            if (message.TryGetProperty("content", out var contentEl) && contentEl.ValueKind == JsonValueKind.String)
            {
                text = contentEl.GetString();
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                // Reasoning/"thinking" models return their chain-of-thought in
                // "reasoning_content" and often no usable "content" (the answer gets
                // truncated by max_tokens mid-thought). That's not a line we can show.
                var hasReasoning = message.TryGetProperty("reasoning_content", out var rc)
                    && rc.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(rc.GetString());
                if (hasReasoning)
                {
                    throw new LlmException(
                        "That model is a reasoning/\"thinking\" model — it returned only its chain-of-thought and no reply. " +
                        "Pick a plain Instruct model (e.g. Qwen/Qwen2.5-7B-Instruct).");
                }
                throw new LlmException("Hugging Face returned an empty response.");
            }
            return text;
        }
        catch (Exception ex) when (ex is not LlmException)
        {
            throw new LlmException($"Could not parse the Hugging Face response: {Truncate(json)}", ex);
        }
    }

    private static string RoleName(ChatRole role) => role switch
    {
        ChatRole.System => "system",
        ChatRole.Assistant => "assistant",
        _ => "user",
    };

    private static string Truncate(string s) => s.Length <= 400 ? s : s[..400] + "…";

    // --- Wire format ---------------------------------------------------------

    private sealed record HfRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] List<HfMessage> Messages,
        [property: JsonPropertyName("temperature")] double Temperature,
        [property: JsonPropertyName("max_tokens")] int MaxTokens);

    private sealed record HfMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);
}
