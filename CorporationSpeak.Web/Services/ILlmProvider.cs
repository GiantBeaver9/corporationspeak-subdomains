namespace CorporateSpeak.Services;

/// <summary>Role of a chat message in the provider-neutral format.</summary>
public enum ChatRole
{
    System,
    User,
    Assistant,
}

public sealed record ChatMessage(ChatRole Role, string Content);

/// <summary>Per-call generation settings resolved from the live calibration.</summary>
/// <param name="Model">Model id to use, or null/empty to use the provider's configured default.</param>
public sealed record GenerationSettings(string? Model, double Temperature, int MaxTokens);

/// <summary>Abstraction over a chat-completion backend (Gemini, Hugging Face, ...).</summary>
public interface ILlmProvider
{
    /// <summary>Generates a single assistant reply for the given conversation.</summary>
    Task<string> CompleteAsync(IReadOnlyList<ChatMessage> messages, GenerationSettings settings, CancellationToken ct);
}
