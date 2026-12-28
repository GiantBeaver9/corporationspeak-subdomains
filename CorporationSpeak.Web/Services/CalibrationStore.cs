using System.Text.Json;
using CorporateSpeak.Models;
using Microsoft.Extensions.Options;

namespace CorporateSpeak.Services;

/// <summary>
/// Thread-safe, disk-backed holder for the live <see cref="Calibration"/>. Seeds from
/// appsettings/.env on first run, then persists edits to calibration.json in the content
/// root so tweaks survive app-pool recycles.
/// </summary>
public sealed class CalibrationStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private readonly string _path;
    private readonly ILogger<CalibrationStore> _log;
    private readonly object _gate = new();
    private Calibration _current;

    public CalibrationStore(
        IOptions<LlmOptions> llm,
        IOptions<ConversationOptions> conv,
        IWebHostEnvironment env,
        ILogger<CalibrationStore> log)
    {
        _log = log;
        _path = Path.Combine(env.ContentRootPath, "calibration.json");

        if (TryLoad(out var loaded))
        {
            _current = loaded!;
        }
        else
        {
            _current = SeedFrom(llm.Value, conv.Value);
            TrySave(_current); // best effort; the show still runs from memory if the disk is read-only
        }
    }

    /// <summary>Returns an isolated copy of the current calibration.</summary>
    public Calibration Get()
    {
        lock (_gate)
        {
            return _current.Clone();
        }
    }

    /// <summary>Replaces the calibration and persists it. Returns the stored copy.</summary>
    public Calibration Update(Calibration incoming)
    {
        var sanitized = Sanitize(incoming);
        lock (_gate)
        {
            _current = sanitized;
            TrySave(_current);
            return _current.Clone();
        }
    }

    private static Calibration SeedFrom(LlmOptions llm, ConversationOptions conv) => new()
    {
        Provider = string.IsNullOrWhiteSpace(llm.Provider) ? "gemini" : llm.Provider,
        ManagerAModel = conv.ManagerAModel,
        ManagerBModel = conv.ManagerBModel,
        Temperature = llm.Temperature,
        MaxTokens = llm.MaxTokens,
        ManagerAName = conv.ManagerAName,
        ManagerATitle = conv.ManagerATitle,
        ManagerBName = conv.ManagerBName,
        ManagerBTitle = conv.ManagerBTitle,
        Topic = conv.DefaultTopic,
        // Pacing + prompts keep their Calibration defaults.
    };

    /// <summary>Clamp numeric fields and normalise provider so bad input can't break the show.</summary>
    private static Calibration Sanitize(Calibration c)
    {
        var provider = c.Provider?.Trim().ToLowerInvariant();
        c.Provider = provider is "huggingface" or "hf" ? "huggingface" : "gemini";

        c.Temperature = Math.Clamp(c.Temperature, 0.0, 2.0);
        c.MaxTokens = Math.Clamp(c.MaxTokens, 16, 2048);
        c.TurnDelaySeconds = Math.Clamp(c.TurnDelaySeconds, 1, 120);
        // Hard cap the context window — a large window makes two models echo and collapse.
        c.ContextWindowTurns = Math.Clamp(c.ContextWindowTurns, 1, Calibration.MaxContextWindowTurns);

        c.ManagerAModel = string.IsNullOrWhiteSpace(c.ManagerAModel) ? null : c.ManagerAModel.Trim();
        c.ManagerBModel = string.IsNullOrWhiteSpace(c.ManagerBModel) ? null : c.ManagerBModel.Trim();

        // Interjector cadence: keep min/max sane and ordered.
        c.InterjectorMinTurns = Math.Clamp(c.InterjectorMinTurns, 1, 100);
        c.InterjectorMaxTurns = Math.Clamp(c.InterjectorMaxTurns, c.InterjectorMinTurns, 100);
        if (string.IsNullOrWhiteSpace(c.InterjectorName)) c.InterjectorName = "Jordan";
        if (string.IsNullOrWhiteSpace(c.InterjectorLine)) c.InterjectorLine = "Great work guys, I appreciate the vision. How do we actually scale this?";

        // Email generator: emails are longer than chat lines, so allow more headroom.
        var emailProvider = c.EmailProvider?.Trim().ToLowerInvariant();
        c.EmailProvider = emailProvider is "huggingface" or "hf" ? "huggingface" : "gemini";
        c.EmailMaxTokens = Math.Clamp(c.EmailMaxTokens, 64, 2048);
        c.EmailModel = string.IsNullOrWhiteSpace(c.EmailModel) ? null : c.EmailModel.Trim();
        if (string.IsNullOrWhiteSpace(c.EmailLabel)) c.EmailLabel = "How do you need to avoid getting your ego damaged today?";
        if (string.IsNullOrWhiteSpace(c.EmailOptions)) c.EmailOptions = Calibration.DefaultEmailOptions;
        if (string.IsNullOrWhiteSpace(c.EmailSystemPrompt)) c.EmailSystemPrompt = Calibration.DefaultEmailSystemPrompt;

        // Jira generator (its own backend too).
        var jiraProvider = c.JiraProvider?.Trim().ToLowerInvariant();
        c.JiraProvider = jiraProvider is "huggingface" or "hf" ? "huggingface" : "gemini";
        c.JiraMaxTokens = Math.Clamp(c.JiraMaxTokens, 128, 4000);   // DDoS alone may go to 4000
        c.JiraModel = string.IsNullOrWhiteSpace(c.JiraModel) ? null : c.JiraModel.Trim();
        if (string.IsNullOrWhiteSpace(c.JiraSystemPrompt)) c.JiraSystemPrompt = Calibration.DefaultJiraSystemPrompt;

        // Accomplishment inflator (its own backend too).
        var accProvider = c.AccomplishmentProvider?.Trim().ToLowerInvariant();
        c.AccomplishmentProvider = accProvider is "huggingface" or "hf" ? "huggingface" : "gemini";
        c.AccomplishmentMaxTokens = Math.Clamp(c.AccomplishmentMaxTokens, 64, 2048);
        c.AccomplishmentModel = string.IsNullOrWhiteSpace(c.AccomplishmentModel) ? null : c.AccomplishmentModel.Trim();
        if (string.IsNullOrWhiteSpace(c.AccomplishmentSystemPrompt)) c.AccomplishmentSystemPrompt = Calibration.DefaultAccomplishmentSystemPrompt;

        // Agenda generator (its own backend too).
        var agendaProvider = c.AgendaProvider?.Trim().ToLowerInvariant();
        c.AgendaProvider = agendaProvider is "huggingface" or "hf" ? "huggingface" : "gemini";
        c.AgendaMaxTokens = Math.Clamp(c.AgendaMaxTokens, 128, 2048);
        c.AgendaModel = string.IsNullOrWhiteSpace(c.AgendaModel) ? null : c.AgendaModel.Trim();
        if (string.IsNullOrWhiteSpace(c.AgendaVibes)) c.AgendaVibes = Calibration.DefaultAgendaVibes;
        if (string.IsNullOrWhiteSpace(c.AgendaSystemPrompt)) c.AgendaSystemPrompt = Calibration.DefaultAgendaSystemPrompt;

        // Enterprise Obfuscator (its own backend too).
        var uncodeProvider = c.UncodeProvider?.Trim().ToLowerInvariant();
        c.UncodeProvider = uncodeProvider is "huggingface" or "hf" ? "huggingface" : "gemini";
        c.UncodeMaxTokens = Math.Clamp(c.UncodeMaxTokens, 128, 2048);
        c.UncodeModel = string.IsNullOrWhiteSpace(c.UncodeModel) ? null : c.UncodeModel.Trim();
        if (string.IsNullOrWhiteSpace(c.UncodeSystemPrompt)) c.UncodeSystemPrompt = Calibration.DefaultUncodeSystemPrompt;

        // Bad Meeting Generator (its own backend too).
        var meetingProvider = c.MeetingProvider?.Trim().ToLowerInvariant();
        c.MeetingProvider = meetingProvider is "huggingface" or "hf" ? "huggingface" : "gemini";
        c.MeetingMaxTokens = Math.Clamp(c.MeetingMaxTokens, 64, 2048);
        c.MeetingModel = string.IsNullOrWhiteSpace(c.MeetingModel) ? null : c.MeetingModel.Trim();
        if (string.IsNullOrWhiteSpace(c.MeetingSystemPrompt)) c.MeetingSystemPrompt = Calibration.DefaultMeetingSystemPrompt;
        if (string.IsNullOrWhiteSpace(c.MeetingPreReadLinks)) c.MeetingPreReadLinks = Calibration.DefaultMeetingPreReadLinks;

        // Slogan engine + marquee.
        if (string.IsNullOrWhiteSpace(c.SloganColumnA)) c.SloganColumnA = Calibration.DefaultSloganColumnA;
        if (string.IsNullOrWhiteSpace(c.SloganColumnB)) c.SloganColumnB = Calibration.DefaultSloganColumnB;
        if (string.IsNullOrWhiteSpace(c.SloganColumnC)) c.SloganColumnC = Calibration.DefaultSloganColumnC;
        if (string.IsNullOrWhiteSpace(c.MarqueePhrases)) c.MarqueePhrases = Calibration.DefaultMarqueePhrases;

        // Mandatory Fun Committee.
        var mfcProvider = c.MfcProvider?.Trim().ToLowerInvariant();
        c.MfcProvider = mfcProvider is "huggingface" or "hf" ? "huggingface" : "gemini";
        c.MfcMaxTokens = Math.Clamp(c.MfcMaxTokens, 64, 2048);
        c.MfcModel = string.IsNullOrWhiteSpace(c.MfcModel) ? null : c.MfcModel.Trim();
        if (string.IsNullOrWhiteSpace(c.MfcSystemPrompt)) c.MfcSystemPrompt = Calibration.DefaultMfcSystemPrompt;
        if (string.IsNullOrWhiteSpace(c.MfcActivities)) c.MfcActivities = Calibration.DefaultMfcActivities;
        if (string.IsNullOrWhiteSpace(c.MfcAnimals)) c.MfcAnimals = Calibration.DefaultMfcAnimals;

        // Broadcast engine.
        var bcProvider = c.BroadcastProvider?.Trim().ToLowerInvariant();
        c.BroadcastProvider = bcProvider is "huggingface" or "hf" ? "huggingface" : "gemini";
        c.BroadcastMaxTokens = Math.Clamp(c.BroadcastMaxTokens, 128, 2048);
        c.BroadcastModel = string.IsNullOrWhiteSpace(c.BroadcastModel) ? null : c.BroadcastModel.Trim();
        if (string.IsNullOrWhiteSpace(c.BroadcastSystemPrompt)) c.BroadcastSystemPrompt = Calibration.DefaultBroadcastSystemPrompt;
        if (string.IsNullOrWhiteSpace(c.BroadcastTitles)) c.BroadcastTitles = Calibration.DefaultBroadcastTitles;
        if (string.IsNullOrWhiteSpace(c.BroadcastReasons)) c.BroadcastReasons = Calibration.DefaultBroadcastReasons;

        // Executive Dashboard.
        if (string.IsNullOrWhiteSpace(c.ChartRealMetrics)) c.ChartRealMetrics = Calibration.DefaultChartRealMetrics;
        if (string.IsNullOrWhiteSpace(c.ChartBullshitMetrics)) c.ChartBullshitMetrics = Calibration.DefaultChartBullshitMetrics;
        if (string.IsNullOrWhiteSpace(c.ChartTimeframes)) c.ChartTimeframes = Calibration.DefaultChartTimeframes;
        if (string.IsNullOrWhiteSpace(c.ChartInsightsGrowth)) c.ChartInsightsGrowth = Calibration.DefaultChartInsightsGrowth;
        if (string.IsNullOrWhiteSpace(c.ChartInsightsDecline)) c.ChartInsightsDecline = Calibration.DefaultChartInsightsDecline;
        if (string.IsNullOrWhiteSpace(c.ChartInsightsStagnation)) c.ChartInsightsStagnation = Calibration.DefaultChartInsightsStagnation;

        // Corporate Bullshit Translator.
        c.TranslatorDelayMs = Math.Clamp(c.TranslatorDelayMs, 0, 15000);
        if (string.IsNullOrWhiteSpace(c.TranslatorOutput)) c.TranslatorOutput = Calibration.DefaultTranslatorOutput;
        if (string.IsNullOrWhiteSpace(c.TranslatorLoadingSteps)) c.TranslatorLoadingSteps = Calibration.DefaultTranslatorLoadingSteps;

        // Donations / Zero-Equity Guarantee.
        c.DonationPaypalEmail = c.DonationPaypalEmail?.Trim() ?? "";
        c.DonationPaypalHostedButtonId = c.DonationPaypalHostedButtonId?.Trim() ?? "";
        c.DonationCurrency = string.IsNullOrWhiteSpace(c.DonationCurrency) ? "USD" : c.DonationCurrency.Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(c.SystemPromptTemplate)) c.SystemPromptTemplate = Calibration.DefaultSystemPrompt;
        if (string.IsNullOrWhiteSpace(c.OpeningLinePrompt)) c.OpeningLinePrompt = Calibration.DefaultOpeningPrompt;
        if (string.IsNullOrWhiteSpace(c.Topic)) c.Topic = "aligning on our alignment strategy";

        return c;
    }

    private bool TryLoad(out Calibration? result)
    {
        result = null;
        try
        {
            if (!File.Exists(_path)) return false;
            var json = File.ReadAllText(_path);
            var loaded = JsonSerializer.Deserialize<Calibration>(json);
            if (loaded is null) return false;
            result = Sanitize(loaded);
            return true;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not read calibration.json; falling back to seed defaults.");
            return false;
        }
    }

    private void TrySave(Calibration c)
    {
        try
        {
            File.WriteAllText(_path, JsonSerializer.Serialize(c, JsonOpts));
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not persist calibration.json (continuing in-memory).");
        }
    }
}
