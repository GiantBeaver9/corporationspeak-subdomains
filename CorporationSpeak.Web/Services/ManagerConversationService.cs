using System.Globalization;
using System.Text.RegularExpressions;
using CorporateSpeak.Models;

namespace CorporateSpeak.Services;

/// <summary>
/// Turns the browser-held transcript into a prompt and asks the active LLM for the next
/// line. All the character — the personas, the prompts, the models — comes from the live
/// calibration, so it can be tuned from the console without a redeploy.
/// </summary>
public sealed class ManagerConversationService
{
    private readonly GeminiProvider _gemini;
    private readonly HuggingFaceProvider _huggingFace;
    private readonly CalibrationStore _store;

    public ManagerConversationService(GeminiProvider gemini, HuggingFaceProvider huggingFace, CalibrationStore store)
    {
        _gemini = gemini;
        _huggingFace = huggingFace;
        _store = store;
    }

    public Task<string> GenerateNextTurnAsync(NextTurnRequest req, CancellationToken ct)
        => GenerateAsync(req.Speaker, req.Topic, req.History, req.TurnNumber, _store.Get(), ct);

    /// <summary>Used by the calibration console's "test" button with an unsaved calibration.</summary>
    public Task<string> GeneratePreviewAsync(string speaker, Calibration calibration, CancellationToken ct)
        => GenerateAsync(speaker, calibration.Topic, history: null, turnNumber: 1, calibration, ct);

    /// <summary>Turns a confession into weaponized corporate safety-speak (the /email feature).</summary>
    public async Task<string> GenerateEmailAsync(string confession, Calibration cal, CancellationToken ct)
    {
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.EmailSystemPrompt),
            new(ChatRole.User, confession),
        };
        var model = ResolveModel(cal.EmailModel, cal.EmailProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.EmailMaxTokens);
        // Email uses its own provider (e.g. free Gemini), independent of the show.
        var reply = await SelectProvider(cal.EmailProvider).CompleteAsync(messages, settings, ct);
        return reply.Trim();
    }

    /// <summary>Inflates a trivial task into an Agile labyrinth (the /jiraautomation feature).</summary>
    public async Task<string> GenerateJiraAsync(JiraRequest req, Calibration cal, CancellationToken ct)
    {
        var task = (req.Task ?? string.Empty).Trim();
        var points = Math.Clamp(req.StoryPoints, -100.0, 100.0);
        var pts = points.ToString("0.000", CultureInfo.InvariantCulture);

        var directives = new List<string>
        {
            $"Trivial task from the user: \"{task}\"",
            "",
            $"Assign exactly {pts} story points to the primary user story — this exact precise decimal, never a round or Fibonacci number.",
            $"Include a \"Why {pts}?\" section that itemizes the score into a base number of points for the physical keystrokes plus small fractional add-ons for absurd reasons (cognitive load, holding space for a previous developer's mistake, async alignment to merge the PR) that add up to exactly {pts}.",
        };
        directives.Add(req.Blockers
            ? "Invent at least two non-existent cross-team blockers (e.g. \"Blocked by DevOps until staging's chronological integrity is synced with the atomic clock API\", \"Legal must confirm the change introduces no trademark infringement\") and include a \"Dependencies / Blockers:\" section."
            : "Do NOT include any Dependencies or Blockers section.");
        if (req.Stakeholders)
        {
            directives.Add("Add an acceptance criterion requiring written sign-off from at least three unrelated VPs before any development can begin.");
        }

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.JiraSystemPrompt),
            new(ChatRole.User, string.Join("\n", directives)),
        };
        var model = ResolveModel(cal.JiraModel, cal.JiraProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.JiraMaxTokens);
        var reply = await SelectProvider(cal.JiraProvider).CompleteAsync(messages, settings, ct);
        return reply.Trim();
    }

    /// <summary>Inflates one honest sentence into LinkedIn/résumé bait (the /accomplishment feature).</summary>
    public async Task<string> GenerateAccomplishmentAsync(AccomplishmentRequest req, Calibration cal, CancellationToken ct)
    {
        var input = (req.Input ?? string.Empty).Trim();
        var isResume = string.Equals(req.Format, "resume", StringComparison.OrdinalIgnoreCase);

        var directives = new List<string>
        {
            $"The mundane, honest thing the user actually did: \"{input}\"",
            "",
            "Inflate it into a maximally impressive corporate accomplishment. Never reveal how small or ordinary it really was.",
            isResume
                ? "Format: 2 to 4 résumé bullet points, each on its own line starting with \"- \" and a DIFFERENT power verb. No header, no intro line — only the bullets."
                : "Format: a single insufferable LinkedIn humblebrag post. Short punchy lines, one idea per line, building to a faux-humble \"and honestly? I'm just grateful\" flourish.",
        };
        if (req.Metrics)
        {
            directives.Add("Fabricate specific, impressive-sounding metrics (percentages, dollar figures, hours saved, headcount, scale). Precision sells the lie — use exact numbers, never round ones.");
        }
        if (req.Hashtags)
        {
            directives.Add(isResume
                ? "This is a résumé: absolutely NO hashtags and NO emojis."
                : "End with 5 to 7 breathless hashtags (#Leadership #Synergy #GrowthMindset ...) and sprinkle in a few tasteful emojis.");
        }

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.AccomplishmentSystemPrompt),
            new(ChatRole.User, string.Join("\n", directives)),
        };
        var model = ResolveModel(cal.AccomplishmentModel, cal.AccomplishmentProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.AccomplishmentMaxTokens);
        var reply = await SelectProvider(cal.AccomplishmentProvider).CompleteAsync(messages, settings, ct);
        return reply.Trim();
    }

    /// <summary>The Oracle of Occupational Obsolescence: why the given job is already being automated (/oracle).</summary>
    public async Task<string> GenerateOracleAsync(OracleRequest req, Calibration cal, CancellationToken ct)
    {
        var job = (req.Job ?? string.Empty).Trim();
        var directives = new List<string>
        {
            $"The human's job title: \"{job}\"",
            "",
            "Pronounce the single most dystopian, specific reason this exact job is already being automated away. The job is not safe. Follow your system rules precisely — 2 to 4 cold sentences, plain text, output only the verdict.",
        };
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.OracleSystemPrompt),
            new(ChatRole.User, string.Join("\n", directives)),
        };
        var model = ResolveModel(cal.OracleModel, cal.OracleProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.OracleMaxTokens);
        var reply = await SelectProvider(cal.OracleProvider).CompleteAsync(messages, settings, ct);
        return reply.Trim();
    }

    /// <summary>Stretches zero content across a whole meeting, scheduled to the second (/agenda).</summary>
    public async Task<string> GenerateAgendaAsync(AgendaRequest req, Calibration cal, CancellationToken ct)
    {
        var minutes = Math.Clamp(req.Minutes, 5, 240);
        var start = new TimeSpan(10, 0, 0);
        var end = start + TimeSpan.FromMinutes(minutes);
        var startStr = start.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        var endStr = end.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        var vibe = (req.Vibe ?? string.Empty).Trim();

        var directives = new List<string>
        {
            $"Meeting length: {minutes} minutes.",
            $"Start time: {startStr}. Hard stop: {endStr}. Every block is timed to the second and the blocks must exactly and contiguously fill {startStr} to {endStr}.",
            $"The organizer's vibe: \"{vibe}\" — sustain this energy through the entire agenda.",
        };
        if (req.GuiltInvite)
        {
            directives.Add("Include a block where an entirely unnecessary attendee is invited to the meeting purely to establish dominance and make them feel watched.");
        }

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.AgendaSystemPrompt),
            new(ChatRole.User, string.Join("\n", directives)),
        };
        var model = ResolveModel(cal.AgendaModel, cal.AgendaProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.AgendaMaxTokens);
        var reply = await SelectProvider(cal.AgendaProvider).CompleteAsync(messages, settings, ct);
        return reply.Trim();
    }

    /// <summary>Turns clean code into over-engineered enterprise anti-code (the /uncode feature).</summary>
    public async Task<string> GenerateUncodeAsync(string code, Calibration cal, CancellationToken ct)
    {
        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.UncodeSystemPrompt),
            new(ChatRole.User, code.Trim()),
        };
        var model = ResolveModel(cal.UncodeModel, cal.UncodeProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.UncodeMaxTokens);
        var reply = await SelectProvider(cal.UncodeProvider).CompleteAsync(messages, settings, ct);
        return reply.Trim();
    }

    /// <summary>Writes a company-wide "Shit-Sandwich" announcement email (the /broadcast feature).</summary>
    public async Task<string> GenerateBroadcastAsync(string title, BroadcastReason reason, Calibration cal, CancellationToken ct)
    {
        var user =
            $"Sender's role: {title}.\n" +
            $"The real, unspoken situation you must NEVER state plainly: {reason.Reality}\n\n" +
            "Invent an absurd euphemistic official framing that completely hides this, then write the company-wide announcement email announcing that framing, following the Shit-Sandwich structure exactly.";

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.BroadcastSystemPrompt),
            new(ChatRole.User, user),
        };
        var model = ResolveModel(cal.BroadcastModel, cal.BroadcastProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.BroadcastMaxTokens);
        var reply = await SelectProvider(cal.BroadcastProvider).CompleteAsync(messages, settings, ct);
        return reply.Trim();
    }

    /// <summary>Invents a fresh, absurd team-building activity via the LLM, then wraps it in a
    /// deterministically-scheduled .ics invite (the /mfc feature).</summary>
    public async Task<MfcInvite> GenerateMfcInviteAsync(Calibration cal, CancellationToken ct)
    {
        // A few example activities as style anchors (the model invents a NEW one).
        var examples = cal.MfcActivityList().ToList();
        var shuffled = examples.OrderBy(_ => Random.Shared.Next()).Take(3).ToList();
        var exampleText = shuffled.Count > 0
            ? "Examples of the vibe (invent something NEW, do not reuse these):\n" +
              string.Join("\n", shuffled.Select(a => $"- {a.Title}: {a.Description}"))
            : string.Empty;

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.MfcSystemPrompt),
            new(ChatRole.User, (exampleText + "\n\nInvent one new mandatory team-building activity now.").Trim()),
        };
        var model = ResolveModel(cal.MfcModel, cal.MfcProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.MfcMaxTokens);
        var reply = await SelectProvider(cal.MfcProvider).CompleteAsync(messages, settings, ct);

        var titleMatch = Regex.Match(reply, @"(?im)^\s*TITLE\s*:\s*(.+?)\s*$");
        var descMatch = Regex.Match(reply, @"(?is)DESCRIPTION\s*:\s*(.+)$");
        var title = titleMatch.Success ? titleMatch.Groups[1].Value.Trim() : "Mandatory Synergy Immersion";
        var description = descMatch.Success ? descMatch.Groups[1].Value.Trim() : reply.Trim();

        return MfcGenerator.BuildInvite(new MfcActivity(title, description));
    }

    private static readonly int[] MeetingPrimes = { 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47 };
    private static readonly int[] MeetingHours = { 8, 9, 11, 12, 14, 15, 16 };
    private static readonly int[] MeetingMinutes = { 13, 17, 23, 31, 37, 41, 43, 47, 53 };

    /// <summary>Generates a terrifying, meaningless meeting invite. The time (a prime-minute
    /// duration at an upsetting o'clock) and the pre-read link are chosen deterministically so
    /// they always land; the LLM only supplies the buzzword title, attendees, and ransom note.</summary>
    public async Task<MeetingResult> GenerateMeetingAsync(bool recursion, Calibration cal, CancellationToken ct)
    {
        var duration = MeetingPrimes[Random.Shared.Next(MeetingPrimes.Length)];
        var start = new TimeSpan(MeetingHours[Random.Shared.Next(MeetingHours.Length)],
                                 MeetingMinutes[Random.Shared.Next(MeetingMinutes.Length)], 0);
        var end = start + TimeSpan.FromMinutes(duration);
        var baseDate = new DateTime(2001, 1, 1);
        string Fmt(TimeSpan t) => (baseDate + t).ToString("h:mm tt", CultureInfo.InvariantCulture);
        var when = $"{Fmt(start)} – {Fmt(end)}";

        var links = cal.MeetingPreReadLinkList();
        var link = links.Count > 0
            ? links[Random.Shared.Next(links.Count)]
            : "https://en.wikipedia.org/wiki/Heat_death_of_the_universe";

        var directives = new List<string>
        {
            "Fixed facts for this meeting:",
            $"- Scheduled: {when} ({duration} minutes).",
            $"- Recursive Synergy: {(recursion ? "ON" : "OFF")}.",
        };
        if (recursion)
        {
            directives.Add("- Because Recursive Synergy is ON, the DESCRIPTION must state that the sole objective of this meeting is to finalize the agenda for a larger, longer meeting next week.");
        }
        directives.Add("Output only the TITLE:, REQUIRED:, and DESCRIPTION: lines.");

        var messages = new List<ChatMessage>
        {
            new(ChatRole.System, cal.MeetingSystemPrompt),
            new(ChatRole.User, string.Join("\n", directives)),
        };
        var model = ResolveModel(cal.MeetingModel, cal.MeetingProvider, cal);
        var settings = new GenerationSettings(model, cal.Temperature, cal.MeetingMaxTokens);
        var reply = await SelectProvider(cal.MeetingProvider).CompleteAsync(messages, settings, ct);

        string? OneLine(string label)
        {
            var m = Regex.Match(reply, @"(?im)^\s*" + label + @"\s*:\s*(.+?)\s*$");
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }
        var descMatch = Regex.Match(reply, @"(?is)DESCRIPTION\s*:\s*(.+)$");
        var description = descMatch.Success ? descMatch.Groups[1].Value.Trim() : reply.Trim();

        return new MeetingResult(
            Title: OneLine("TITLE") ?? "Urgent: Cross-Functional Paradigm Sync",
            Required: OneLine("REQUIRED") ?? "Global VP of Legal Compliance, Interim Director of Agile Transformations",
            Description: description,
            When: when,
            DurationMinutes: duration,
            PreReadUrl: link,
            Recursion: recursion);
    }

    private async Task<string> GenerateAsync(
        string speaker, string? topicOverride, List<TranscriptLine>? history, int turnNumber,
        Calibration cal, CancellationToken ct)
    {
        var speakingA = string.Equals(speaker, "A", StringComparison.OrdinalIgnoreCase);

        var selfName = speakingA ? cal.ManagerAName : cal.ManagerBName;
        var selfTitle = speakingA ? cal.ManagerATitle : cal.ManagerBTitle;
        var otherName = speakingA ? cal.ManagerBName : cal.ManagerAName;
        var otherTitle = speakingA ? cal.ManagerBTitle : cal.ManagerATitle;
        var model = speakingA ? cal.ManagerAModel : cal.ManagerBModel;

        var topic = string.IsNullOrWhiteSpace(topicOverride) ? cal.Topic : topicOverride!.Trim();

        // The full system prompt is re-sent on EVERY round trip (each call is stateless),
        // never just on the opening turn. With only a few lines of context, this is what
        // keeps both managers in character instead of drifting into collapse.
        var system = Fill(cal.SystemPromptTemplate, selfName, selfTitle, otherName, otherTitle, topic, turnNumber);

        var messages = new List<ChatMessage> { new(ChatRole.System, system) };

        // Only replay the most recent lines so token cost stays bounded even though the
        // on-screen chat scrolls forever.
        if (history is { Count: > 0 })
        {
            // Hard cap: never feed back more than a handful of lines, or the two models
            // start echoing each other and collapse into gibberish.
            var window = Math.Clamp(cal.ContextWindowTurns, 1, Calibration.MaxContextWindowTurns);
            var recent = history.Count > window ? history.GetRange(history.Count - window, window) : history;
            foreach (var line in recent)
            {
                var isSelf = string.Equals(line.Speaker, speaker, StringComparison.OrdinalIgnoreCase);
                messages.Add(new ChatMessage(isSelf ? ChatRole.Assistant : ChatRole.User, line.Text));
            }
        }
        else
        {
            // Opening line: nothing to react to yet.
            messages.Add(new ChatMessage(ChatRole.User, Fill(cal.OpeningLinePrompt, selfName, selfTitle, otherName, otherTitle, topic, turnNumber)));
        }

        var provider = SelectProvider(cal.Provider);
        var settings = new GenerationSettings(model, cal.Temperature, cal.MaxTokens);

        var reply = await provider.CompleteAsync(messages, settings, ct);
        return Sanitize(reply, selfName);
    }

    private ILlmProvider SelectProvider(string provider) =>
        provider?.Trim().ToLowerInvariant() switch
        {
            "huggingface" or "hf" => _huggingFace,
            _ => _gemini,
        };

    private static bool IsHuggingFace(string? provider) =>
        provider?.Trim().ToLowerInvariant() is "huggingface" or "hf";

    /// <summary>
    /// Resolves the model a persona tool should use. An explicit per-tool model always wins.
    /// Otherwise, on Hugging Face, every persona falls back to Manager A's model — one knob
    /// drives the whole suite and nothing hits Gemini's hard 20-requests/day free-tier cap.
    /// On Gemini a blank stays blank (the provider picks its own default).
    /// </summary>
    private static string? ResolveModel(string? toolModel, string? provider, Calibration cal)
    {
        if (!string.IsNullOrWhiteSpace(toolModel)) return toolModel.Trim();
        if (IsHuggingFace(provider) && !string.IsNullOrWhiteSpace(cal.ManagerAModel))
            return cal.ManagerAModel!.Trim();
        return null;
    }

    private static string Fill(
        string template, string selfName, string selfTitle,
        string otherName, string otherTitle, string topic, int turnNumber) =>
        template
            .Replace("{selfName}", selfName)
            .Replace("{selfTitle}", selfTitle)
            .Replace("{otherName}", otherName)
            .Replace("{otherTitle}", otherTitle)
            .Replace("{topic}", topic)
            .Replace("{turnNumber}", turnNumber.ToString());

    /// <summary>
    /// Strips a leading "Name:" label the model sometimes adds despite instructions,
    /// and trims stray surrounding quotes/whitespace.
    /// </summary>
    private static string Sanitize(string reply, string selfName)
    {
        var text = reply.Trim();

        var prefix = selfName + ":";
        if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            text = text[prefix.Length..].TrimStart();
        }

        if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
        {
            text = text[1..^1].Trim();
        }

        return text.Length == 0 ? "Great point — let's circle back on that offline." : text;
    }
}
