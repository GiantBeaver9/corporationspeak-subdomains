namespace CorporateSpeak.Models;

public sealed record LoginRequest(string? Username, string? Password);

/// <summary>One line of the transcript as tracked by the browser.</summary>
public sealed record TranscriptLine(string Speaker, string Text);

/// <summary>Request for the next line in the sync.</summary>
public sealed record NextTurnRequest(
    string Speaker,                 // "A" or "B" — who is about to speak
    string? Topic,                  // optional per-run topic override
    List<TranscriptLine>? History,  // everything said so far, oldest first
    int TurnNumber                  // 1-based index of the turn being generated
);

/// <summary>Calibration console "test one line" request (uses the posted, possibly unsaved settings).</summary>
public sealed record PreviewRequest(string Speaker, Calibration Calibration);

/// <summary>/email request: the confession the user picked from the dropdown.</summary>
public sealed record EmailRequest(string? Confession);

/// <summary>/jiraautomation request: a trivial task + the inflation toggles (story points are a decimal).</summary>
public sealed record JiraRequest(string? Task, double StoryPoints, bool Blockers, bool Stakeholders);

/// <summary>/agenda request: a meeting length, the organizer's vibe, and the guilt-invite toggle.</summary>
public sealed record AgendaRequest(int Minutes, string? Vibe, bool GuiltInvite);

/// <summary>/uncode request: clean code to be "enterprise-ified" into oppressive anti-code.</summary>
public sealed record UncodeRequest(string? Code);

/// <summary>/meeting request: the only user input is the "Enable Recursive Synergy" toggle.</summary>
public sealed record MeetingRequest(bool Recursion);

/// <summary>The assembled bad-meeting invite (LLM flavor + deterministic time/link).</summary>
public sealed record MeetingResult(
    string Title, string Required, string Description,
    string When, int DurationMinutes, string PreReadUrl, bool Recursion);

/// <summary>One Mandatory Fun Committee activity.</summary>
public sealed record MfcActivity(string Title, string Description);

/// <summary>A generated MFC invite: a random activity + a downloadable .ics.</summary>
public sealed record MfcInvite(string Title, string Description, string When, int DurationMinutes, string Ics);

/// <summary>One /broadcast reason: the grim reality, and whether it CC's Legal. The euphemistic
/// "official framing" is invented by the LLM at generation time.</summary>
public sealed record BroadcastReason(string Reality, bool TriggersLegal);

/// <summary>/broadcast request: the sender's title and the selected reality.</summary>
public sealed record BroadcastRequest(string? Title, string? Reason);

/// <summary>/accomplishment request: an honest sentence + how to inflate it.
/// Format is "linkedin" (a humblebrag post) or "resume" (bullet points).</summary>
public sealed record AccomplishmentRequest(string? Input, string? Format, bool Metrics, bool Hashtags);
public sealed record OracleRequest(string? Job);

/// <summary>Raised when an upstream LLM call fails in a way worth surfacing to the UI.</summary>
public sealed class LlmException : Exception
{
    public LlmException(string message) : base(message) { }
    public LlmException(string message, Exception inner) : base(message, inner) { }
}
