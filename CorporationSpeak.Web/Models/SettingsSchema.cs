namespace CorporateSpeak.Models;

/// <summary>
/// Declarative description of one editable setting. The admin panel renders itself
/// from this — so adding a knob is a matter of adding a property to <see cref="Calibration"/>
/// and a line here, never hand-editing the HTML form.
/// </summary>
public sealed record SettingField(
    string Key,
    string Label,
    string Type,                 // "text" | "number" | "select" | "bool" | "textarea"
    string? Help = null,
    double? Min = null,
    double? Max = null,
    string[]? Options = null,
    int Rows = 0);

public sealed record SettingGroup(string Title, bool Wide, SettingField[] Fields);

/// <summary>
/// The single source of truth for the calibration console layout. Keys must match
/// <see cref="Calibration"/> property names exactly (that's how values round-trip).
/// </summary>
public static class SettingsSchema
{
    public static readonly SettingGroup[] Groups =
    {
        new("Models", false, new[]
        {
            new SettingField("Provider", "Provider", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("ManagerAModel", "Manager A model", "text", Help: "blank = provider default"),
            new SettingField("ManagerBModel", "Manager B model", "text", Help: "blank = provider default"),
            new SettingField("Temperature", "Temperature", "number", Min: 0, Max: 2),
            new SettingField("MaxTokens", "Max tokens / line", "number", Min: 16, Max: 2048),
        }),
        new("Personas", false, new[]
        {
            new SettingField("ManagerAName", "Manager A name", "text"),
            new SettingField("ManagerATitle", "Manager A title", "text"),
            new SettingField("ManagerBName", "Manager B name", "text"),
            new SettingField("ManagerBTitle", "Manager B title", "text"),
            new SettingField("Topic", "Topic / agenda", "text"),
        }),
        new("Pacing", false, new[]
        {
            new SettingField("TurnDelaySeconds", "Seconds before each line", "number", Min: 1, Max: 120),
            new SettingField("ContextWindowTurns", "Context lines sent (max 4)", "number", Min: 1, Max: 4),
        }),
        new("Interjector", false, new[]
        {
            new SettingField("InterjectorEnabled", "Enabled", "bool"),
            new SettingField("InterjectorName", "Name", "text"),
            new SettingField("InterjectorTitle", "Title", "text"),
            new SettingField("InterjectorLine", "Line he always says", "textarea", Rows: 2),
            new SettingField("InterjectorMinTurns", "Min messages between drop-ins", "number", Min: 1, Max: 100),
            new SettingField("InterjectorMaxTurns", "Max messages between drop-ins", "number", Min: 1, Max: 100),
        }),
        new("Prompts", true, new[]
        {
            new SettingField("SystemPromptTemplate", "System prompt", "textarea", Rows: 14,
                Help: "placeholders: {selfName} {selfTitle} {otherName} {otherTitle} {topic} {turnNumber}"),
            new SettingField("OpeningLinePrompt", "Opening line prompt", "textarea", Rows: 3, Help: "placeholder: {topic}"),
        }),
        new("Email generator (/email)", true, new[]
        {
            new SettingField("EmailEnabled", "Enabled", "bool"),
            new SettingField("EmailLabel", "Dropdown label", "text"),
            new SettingField("EmailProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" },
                Help: "own backend, independent of the show (Hugging Face scales; Gemini free is capped at 20/day)"),
            new SettingField("EmailModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("EmailMaxTokens", "Max tokens / email", "number", Min: 64, Max: 2048),
            new SettingField("EmailOptions", "Confession options (one per line)", "textarea", Rows: 6),
            new SettingField("EmailSystemPrompt", "Email system prompt", "textarea", Rows: 10),
        }),
        new("Jira generator (/jiraautomation)", true, new[]
        {
            new SettingField("JiraEnabled", "Enabled", "bool"),
            new SettingField("JiraProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("JiraModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("JiraMaxTokens", "Max tokens / ticket", "number", Min: 128, Max: 4000),
            new SettingField("JiraSystemPrompt", "Scrum Master system prompt", "textarea", Rows: 12),
        }),
        new("Oracle of Occupational Obsolescence (/oracle)", true, new[]
        {
            new SettingField("OracleEnabled", "Enabled", "bool"),
            new SettingField("OracleProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("OracleModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("OracleMaxTokens", "Max tokens / output", "number", Min: 64, Max: 1024),
            new SettingField("OracleSystemPrompt", "Oracle system prompt", "textarea", Rows: 12),
        }),

        new("Accomplishment inflator (/accomplishment)", true, new[]
        {
            new SettingField("AccomplishmentEnabled", "Enabled", "bool"),
            new SettingField("AccomplishmentProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("AccomplishmentModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("AccomplishmentMaxTokens", "Max tokens / output", "number", Min: 64, Max: 2048),
            new SettingField("AccomplishmentSystemPrompt", "Ghostwriter system prompt", "textarea", Rows: 12),
        }),
        new("Agenda generator (/agenda)", true, new[]
        {
            new SettingField("AgendaEnabled", "Enabled", "bool"),
            new SettingField("AgendaProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("AgendaModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("AgendaMaxTokens", "Max tokens / agenda", "number", Min: 128, Max: 2048),
            new SettingField("AgendaVibes", "Organizer vibes (one per line)", "textarea", Rows: 5),
            new SettingField("AgendaSystemPrompt", "Scheduler system prompt", "textarea", Rows: 12),
        }),
        new("Enterprise Obfuscator (/uncode)", true, new[]
        {
            new SettingField("UncodeEnabled", "Enabled", "bool"),
            new SettingField("UncodeProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("UncodeModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("UncodeMaxTokens", "Max tokens / output", "number", Min: 128, Max: 2048),
            new SettingField("UncodeSystemPrompt", "Architect system prompt", "textarea", Rows: 12),
        }),
        new("Meeting generator (/meeting)", true, new[]
        {
            new SettingField("MeetingEnabled", "Enabled", "bool"),
            new SettingField("MeetingProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("MeetingModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("MeetingMaxTokens", "Max tokens / invite", "number", Min: 64, Max: 2048),
            new SettingField("MeetingPreReadLinks", "Pre-read links (one per line)", "textarea", Rows: 5),
            new SettingField("MeetingSystemPrompt", "BMG system prompt", "textarea", Rows: 10),
        }),
        new("Slogan engine (/slogan) + marquee", true, new[]
        {
            new SettingField("SloganEnabled", "Slogan page enabled", "bool"),
            new SettingField("MarqueeEnabled", "Suite-wide marquee enabled", "bool"),
            new SettingField("MarqueePhrases", "Marquee phrase pool (one per line — each session locks one)", "textarea", Rows: 10),
            new SettingField("SloganColumnA", "Reel 1 — openers (one per line)", "textarea", Rows: 8),
            new SettingField("SloganColumnB", "Reel 2 — connectors (one per line)", "textarea", Rows: 8),
            new SettingField("SloganColumnC", "Reel 3 — payoffs (one per line)", "textarea", Rows: 8),
        }),
        new("Mandatory Fun Committee (/mfc)", true, new[]
        {
            new SettingField("MfcEnabled", "Enabled", "bool"),
            new SettingField("MfcProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("MfcModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("MfcMaxTokens", "Max tokens / activity", "number", Min: 64, Max: 2048),
            new SettingField("MfcSystemPrompt", "Committee system prompt", "textarea", Rows: 10),
            new SettingField("MfcActivities", "Example activities — few-shot style (Title :: Description)", "textarea", Rows: 8),
            new SettingField("MfcAnimals", "Synergistic-animal avatars (one per line)", "textarea", Rows: 6),
        }),
        new("Broadcast engine (/broadcast)", true, new[]
        {
            new SettingField("BroadcastEnabled", "Enabled", "bool"),
            new SettingField("BroadcastProvider", "Provider (own backend)", "select", Options: new[] { "gemini", "huggingface" }),
            new SettingField("BroadcastModel", "Model", "text", Help: "blank = Manager A's model (scales on Hugging Face)"),
            new SettingField("BroadcastMaxTokens", "Max tokens / email", "number", Min: 128, Max: 2048),
            new SettingField("BroadcastTitles", "Sender titles — dropdown 1 (one per line)", "textarea", Rows: 7),
            new SettingField("BroadcastReasons", "Reasons — dropdown 2 (Reality :: Euphemism [:: legal])", "textarea", Rows: 7),
            new SettingField("BroadcastSystemPrompt", "Shit-Sandwich system prompt", "textarea", Rows: 12),
        }),
        new("Executive Dashboard (/chart)", true, new[]
        {
            new SettingField("ChartEnabled", "Enabled", "bool"),
            new SettingField("ChartRealMetrics", "Real financial metrics — Y1 / left axis (one per line)", "textarea", Rows: 6),
            new SettingField("ChartBullshitMetrics", "Bullshit metrics — Y2 / right axis (one per line)", "textarea", Rows: 6),
            new SettingField("ChartTimeframes", "X-axis timeframes (one per line)", "textarea", Rows: 6),
            new SettingField("ChartInsightsGrowth", "Insights — growth ({real}/{bullshit})", "textarea", Rows: 4),
            new SettingField("ChartInsightsDecline", "Insights — decline ({real}/{bullshit})", "textarea", Rows: 4),
            new SettingField("ChartInsightsStagnation", "Insights — stagnation ({real}/{bullshit})", "textarea", Rows: 4),
        }),
        new("Corporate Translator (/translate)", true, new[]
        {
            new SettingField("TranslatorEnabled", "Enabled", "bool"),
            new SettingField("TranslatorOutput", "The one deterministic 'translation'", "textarea", Rows: 3),
            new SettingField("TranslatorLoadingSteps", "Fake loading steps (one per line)", "textarea", Rows: 4),
        }),
        new("Donations (/donate)", false, new[]
        {
            new SettingField("DonationEnabled", "Enabled", "bool"),
            new SettingField("DonationPaypalEmail", "PayPal account email (receives donations)", "text", Help: "The PayPal email the money lands in. Blank = the donate button stays disabled."),
            new SettingField("DonationPaypalHostedButtonId", "PayPal hosted button id (optional)", "text", Help: "If set, overrides the email. Note: PayPal ignores the per-tier amount for hosted buttons."),
            new SettingField("DonationCurrency", "Currency code", "text", Help: "e.g. USD, EUR, GBP"),
        }),
    };

    /// <summary>Schema plus the per-field default value (from a fresh Calibration) for reset affordances.</summary>
    public static object Describe()
    {
        var defaults = new Calibration();
        var type = typeof(Calibration);
        return Groups.Select(g => new
        {
            title = g.Title,
            wide = g.Wide,
            fields = g.Fields.Select(f => new
            {
                key = f.Key,
                label = f.Label,
                type = f.Type,
                help = f.Help,
                min = f.Min,
                max = f.Max,
                options = f.Options,
                rows = f.Rows,
                @default = type.GetProperty(f.Key)?.GetValue(defaults),
            }),
        });
    }
}
