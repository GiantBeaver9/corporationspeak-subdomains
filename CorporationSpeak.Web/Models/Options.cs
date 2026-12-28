namespace CorporateSpeak.Models;

/// <summary>
/// Static, server-only configuration for the language-model backend.
/// API keys live here (from .env / appsettings) and are never editable from the web UI.
/// The model / temperature / persona fields here are just the SEED defaults used the
/// first time the app runs; after that the live values come from the calibration store.
/// </summary>
public sealed class LlmOptions
{
    /// <summary>Seed provider: "gemini" (default) or "huggingface".</summary>
    public string Provider { get; set; } = "gemini";

    // --- Gemini (Google AI Studio free tier) ---
    public string? GeminiApiKey { get; set; }
    public string GeminiModel { get; set; } = "gemini-flash-latest";

    // --- Hugging Face (OpenAI-compatible router endpoint) ---
    public string? HuggingFaceApiKey { get; set; }
    public string HuggingFaceModel { get; set; } = "Qwen/Qwen2.5-7B-Instruct";

    /// <summary>Seed upper bound on generated tokens per turn.</summary>
    public int MaxTokens { get; set; } = 160;

    /// <summary>Seed sampling temperature. Higher = more unhinged jargon.</summary>
    public double Temperature { get; set; } = 0.9;
}

/// <summary>Login for the admin / calibration console only. The public site needs no login.</summary>
public sealed class AuthOptions
{
    public string Username { get; set; } = "admin";
    public string Password { get; set; } = "corporate";
}

/// <summary>Seed personas and framing for the endless middle-management sync.</summary>
public sealed class ConversationOptions
{
    public string ManagerAName { get; set; } = "Alex";
    public string ManagerATitle { get; set; } = "VP of Strategic Initiatives";

    public string ManagerBName { get; set; } = "Sam";
    public string ManagerBTitle { get; set; } = "Director of Cross-Functional Synergy";

    /// <summary>Optional seed per-manager model overrides (e.g. two different HF models).</summary>
    public string? ManagerAModel { get; set; }
    public string? ManagerBModel { get; set; }

    public string DefaultTopic { get; set; } = "aligning on our Q3 alignment strategy";
}

/// <summary>Per-IP rate limit on the public conversation endpoint, to protect your API keys.</summary>
public sealed class RateLimitOptions
{
    public bool Enabled { get; set; } = true;
    public int PermitsPerWindow { get; set; } = 40;
    public int WindowSeconds { get; set; } = 60;
}
