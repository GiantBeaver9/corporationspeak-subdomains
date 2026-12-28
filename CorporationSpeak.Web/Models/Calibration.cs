using System.Linq;

namespace CorporateSpeak.Models;

/// <summary>
/// The live, editable configuration that drives the public show. Everything here can be
/// tuned from the calibration console and is persisted to disk so it survives restarts.
/// API keys are deliberately NOT here — they stay server-side in .env / appsettings.
/// </summary>
public sealed class Calibration
{
    /// <summary>Active backend: "gemini" or "huggingface".</summary>
    public string Provider { get; set; } = "huggingface";

    // --- Per-manager model selection (two different HF models, so they don't echo) ---
    // Blank = use the active provider's default model from server config.
    public string? ManagerAModel { get; set; } = "Qwen/Qwen3-4B-Instruct-2507";
    public string? ManagerBModel { get; set; } = "google/gemma-3-4b-it";

    // --- Generation knobs ---
    public double Temperature { get; set; } = 0.9;
    public int MaxTokens { get; set; } = 160;

    // --- Personas ---
    public string ManagerAName { get; set; } = "Alex";
    public string ManagerATitle { get; set; } = "VP of Strategic Initiatives";
    public string ManagerBName { get; set; } = "Sam";
    public string ManagerBTitle { get; set; } = "Director of Cross-Functional Synergy";

    public string Topic { get; set; } = "aligning on our Q3 alignment strategy";

    // --- Pacing / looping (the show just runs forever, scrolling like a chat) ---
    /// <summary>Seconds to wait before every model call.</summary>
    public int TurnDelaySeconds { get; set; } = 10;
    /// <summary>How many recent lines to feed the model each turn (hard-capped at 4).
    /// A tiny window is essential: feeding back the whole transcript makes two models
    /// echo and collapse. The on-screen chat still scrolls forever regardless.</summary>
    public int ContextWindowTurns { get; set; } = 4;

    /// <summary>Absolute ceiling on context lines sent to the model, to prevent collapse.</summary>
    public const int MaxContextWindowTurns = 4;

    // --- Interjector: a deterministic exec who drops into the call on a cadence,
    //     says one fixed line, and leaves. No model call, so it's free and never drifts.
    public bool InterjectorEnabled { get; set; } = true;
    public string InterjectorName { get; set; } = "Jordan";
    public string InterjectorTitle { get; set; } = "Executive Secretary of Global Scaling";
    public string InterjectorLine { get; set; } = "Great work guys, I appreciate the vision. How do we actually scale this?";
    /// <summary>He interjects after a random number of manager turns in [min, max].</summary>
    public int InterjectorMinTurns { get; set; } = 4;
    public int InterjectorMaxTurns { get; set; } = 10;

    // --- The prompts, surfaced for editing ---
    // Placeholders: {selfName} {selfTitle} {otherName} {otherTitle} {topic} {turnNumber}
    public string SystemPromptTemplate { get; set; } = DefaultSystemPrompt;
    // Placeholders: {topic}
    public string OpeningLinePrompt { get; set; } = DefaultOpeningPrompt;

    // --- Email generator (/email): confess a failure, get weaponized safety-speak ---
    public bool EmailEnabled { get; set; } = true;
    public string EmailLabel { get; set; } = "How do you need to avoid getting your ego damaged today?";
    /// <summary>One confession per line — becomes the dropdown options.</summary>
    public string EmailOptions { get; set; } = DefaultEmailOptions;
    public string EmailSystemPrompt { get; set; } = DefaultEmailSystemPrompt;
    /// <summary>The email generator runs on its OWN backend, independent of the show. Defaults
    /// to Hugging Face because Gemini's free tier is hard-capped at 20 requests/day and won't
    /// scale; a blank model reuses Manager A's model so one knob drives every persona.</summary>
    public string EmailProvider { get; set; } = "huggingface";
    /// <summary>Model for the email (blank = the email provider's default). Emails are longer.</summary>
    public string? EmailModel { get; set; }
    public int EmailMaxTokens { get; set; } = 450;

    // --- Jira generator (/jira): inflate a trivial task into an Agile labyrinth ---
    public bool JiraEnabled { get; set; } = true;
    /// <summary>Own backend, like the email tool (tickets are long, so gemini-flash is a good fit).</summary>
    public string JiraProvider { get; set; } = "huggingface";
    public string? JiraModel { get; set; }
    /// <summary>Tickets are exhaustively bloated now — max out the room so nothing gets truncated.
    /// The DDoS tool alone is allowed up to 4000 (other tools cap at 2048).</summary>
    public int JiraMaxTokens { get; set; } = 4000;
    public string JiraSystemPrompt { get; set; } = DefaultJiraSystemPrompt;

    // --- Agenda generator (/agenda): stretch zero content across a full meeting, to the second ---
    public bool AgendaEnabled { get; set; } = true;
    public string AgendaProvider { get; set; } = "huggingface";
    public string? AgendaModel { get; set; }
    public int AgendaMaxTokens { get; set; } = 1300;
    /// <summary>One organizer "vibe" per line — becomes the dropdown options.</summary>
    public string AgendaVibes { get; set; } = DefaultAgendaVibes;
    public string AgendaSystemPrompt { get; set; } = DefaultAgendaSystemPrompt;

    // --- Enterprise Obfuscator (/uncode): turn clean code into oppressive anti-code ---
    public bool UncodeEnabled { get; set; } = true;
    public string UncodeProvider { get; set; } = "huggingface";
    public string? UncodeModel { get; set; }
    public int UncodeMaxTokens { get; set; } = 1400;
    public string UncodeSystemPrompt { get; set; } = DefaultUncodeSystemPrompt;

    // --- Bad Meeting Generator (/meeting): a terrifying, meaningless calendar invite ---
    public bool MeetingEnabled { get; set; } = true;
    public string MeetingProvider { get; set; } = "huggingface";
    public string? MeetingModel { get; set; }
    public int MeetingMaxTokens { get; set; } = 400;
    public string MeetingSystemPrompt { get; set; } = DefaultMeetingSystemPrompt;
    /// <summary>Pre-read "ransom note" links, one per line — one is picked at random per invite.</summary>
    public string MeetingPreReadLinks { get; set; } = DefaultMeetingPreReadLinks;

    // --- Slogan engine (/slogan) + the suite-wide marquee: three buzzword columns ---
    public bool SloganEnabled { get; set; } = true;
    public bool MarqueeEnabled { get; set; } = true;
    public string SloganColumnA { get; set; } = DefaultSloganColumnA;
    public string SloganColumnB { get; set; } = DefaultSloganColumnB;
    public string SloganColumnC { get; set; } = DefaultSloganColumnC;
    /// <summary>Pool of buzz phrases; each visitor's session locks onto exactly one for the marquee.</summary>
    public string MarqueePhrases { get; set; } = DefaultMarqueePhrases;

    // --- Mandatory Fun Committee (/mfc): LLM-invented team-building horrors as an .ics invite ---
    public bool MfcEnabled { get; set; } = true;
    public string MfcProvider { get; set; } = "huggingface";
    public string? MfcModel { get; set; }
    public int MfcMaxTokens { get; set; } = 320;
    public string MfcSystemPrompt { get; set; } = DefaultMfcSystemPrompt;
    /// <summary>Example activities, one per line as "Title :: Description" — used as few-shot
    /// style anchors for the LLM (it invents a NEW one each time), not picked directly.</summary>
    public string MfcActivities { get; set; } = DefaultMfcActivities;
    /// <summary>Synergistic-animal avatar options, one per line.</summary>
    public string MfcAnimals { get; set; } = DefaultMfcAnimals;

    // --- Broadcast engine (/broadcast): company-wide announcement gaslighting ---
    public bool BroadcastEnabled { get; set; } = true;
    public string BroadcastProvider { get; set; } = "huggingface";
    public string? BroadcastModel { get; set; }
    public int BroadcastMaxTokens { get; set; } = 750;
    public string BroadcastSystemPrompt { get; set; } = DefaultBroadcastSystemPrompt;
    /// <summary>Sender titles (dropdown 1), one per line.</summary>
    public string BroadcastTitles { get; set; } = DefaultBroadcastTitles;
    /// <summary>Reasons (dropdown 2), one per line as "Reality :: Euphemism" (+ optional ":: legal").</summary>
    public string BroadcastReasons { get; set; } = DefaultBroadcastReasons;

    // --- Accomplishment inflator (/accomplishment): one honest sentence -> LinkedIn/résumé bait ---
    public bool AccomplishmentEnabled { get; set; } = true;
    public string AccomplishmentProvider { get; set; } = "huggingface";
    public string? AccomplishmentModel { get; set; }
    public int AccomplishmentMaxTokens { get; set; } = 550;
    public string AccomplishmentSystemPrompt { get; set; } = DefaultAccomplishmentSystemPrompt;

    // --- Oracle of Occupational Obsolescence (/oracle): why your job is already being automated ---
    public bool OracleEnabled { get; set; } = true;
    public string OracleProvider { get; set; } = "huggingface";
    public string? OracleModel { get; set; }
    public int OracleMaxTokens { get; set; } = 420;
    public string OracleSystemPrompt { get; set; } = DefaultOracleSystemPrompt;

    // --- Executive Dashboard (/chart): charts engineered to deceive ---
    public bool ChartEnabled { get; set; } = true;
    /// <summary>Real financial metrics — the Y1 (left) axis.</summary>
    public string ChartRealMetrics { get; set; } = DefaultChartRealMetrics;
    /// <summary>Bullshit buzzword metrics — the Y2 (right) axis.</summary>
    public string ChartBullshitMetrics { get; set; } = DefaultChartBullshitMetrics;
    public string ChartTimeframes { get; set; } = DefaultChartTimeframes;
    public string ChartInsightsGrowth { get; set; } = DefaultChartInsightsGrowth;
    public string ChartInsightsDecline { get; set; } = DefaultChartInsightsDecline;
    public string ChartInsightsStagnation { get; set; } = DefaultChartInsightsStagnation;

    // --- Corporate Bullshit Translator (/translate): the anti-AI AI tool ---
    public bool TranslatorEnabled { get; set; } = true;
    /// <summary>The one, deterministic "translation" — regardless of any input.</summary>
    public string TranslatorOutput { get; set; } = DefaultTranslatorOutput;
    /// <summary>Fake processing steps, one per line, shown during the fake delay.</summary>
    public string TranslatorLoadingSteps { get; set; } = DefaultTranslatorLoadingSteps;
    /// <summary>Fake processing delay in ms (the comedic timing).</summary>
    public int TranslatorDelayMs { get; set; } = 2500;

    // --- Donations / "Zero-Equity Guarantee" (/donate) ---
    // A direct, non-refundable liquidity injection into the founder's pockets. No API keys:
    // it's a plain PayPal donate form, so the only setup is the receiving account below.
    public bool DonationEnabled { get; set; } = true;
    /// <summary>PayPal account email that receives the "liquidity injection". Blank = the donate
    /// button stays disabled with a setup notice. Overridable live in the console.</summary>
    public string DonationPaypalEmail { get; set; } = "adamprograms2024@gmail.com";
    /// <summary>Optional PayPal hosted-button id. If set it takes precedence over the email, but
    /// PayPal ignores the per-tier amount for hosted buttons.</summary>
    public string DonationPaypalHostedButtonId { get; set; } = "";
    /// <summary>ISO currency code for the donation form.</summary>
    public string DonationCurrency { get; set; } = "USD";

    public Calibration Clone() => (Calibration)MemberwiseClone();

    /// <summary>Pre-read link list, parsed from <see cref="MeetingPreReadLinks"/> (one per line).</summary>
    public IReadOnlyList<string> MeetingPreReadLinkList() => SplitLines(MeetingPreReadLinks);

    public IReadOnlyList<string> SloganColumnAList() => SplitLines(SloganColumnA);
    public IReadOnlyList<string> SloganColumnBList() => SplitLines(SloganColumnB);
    public IReadOnlyList<string> SloganColumnCList() => SplitLines(SloganColumnC);
    public IReadOnlyList<string> MarqueePhraseList() => SplitLines(MarqueePhrases);
    public IReadOnlyList<string> MfcAnimalList() => SplitLines(MfcAnimals);
    public IReadOnlyList<string> BroadcastTitleList() => SplitLines(BroadcastTitles);
    public IReadOnlyList<string> TranslatorLoadingStepList() => SplitLines(TranslatorLoadingSteps);
    public IReadOnlyList<string> ChartRealMetricList() => SplitLines(ChartRealMetrics);
    public IReadOnlyList<string> ChartBullshitMetricList() => SplitLines(ChartBullshitMetrics);
    public IReadOnlyList<string> ChartTimeframeList() => SplitLines(ChartTimeframes);
    public IReadOnlyList<string> ChartInsightsGrowthList() => SplitLines(ChartInsightsGrowth);
    public IReadOnlyList<string> ChartInsightsDeclineList() => SplitLines(ChartInsightsDecline);
    public IReadOnlyList<string> ChartInsightsStagnationList() => SplitLines(ChartInsightsStagnation);

    /// <summary>Reasons parsed into (Reality, TriggersLegal) from "Reality [:: legal]" lines.</summary>
    public IReadOnlyList<BroadcastReason> BroadcastReasonList() =>
        SplitLines(BroadcastReasons).Select(line =>
        {
            var parts = line.Split("::");
            var reality = parts[0].Trim();
            var legal = parts.Skip(1).Any(p => p.Trim().Equals("legal", StringComparison.OrdinalIgnoreCase));
            return new BroadcastReason(reality, legal);
        }).Where(r => r.Reality.Length > 0).ToList();

    /// <summary>Activity pool parsed into (Title, Description) from "Title :: Description" lines.</summary>
    public IReadOnlyList<MfcActivity> MfcActivityList() =>
        SplitLines(MfcActivities).Select(line =>
        {
            var idx = line.IndexOf("::", StringComparison.Ordinal);
            return idx > 0
                ? new MfcActivity(line[..idx].Trim(), line[(idx + 2)..].Trim())
                : new MfcActivity(line.Trim(), string.Empty);
        }).Where(a => a.Title.Length > 0).ToList();

    /// <summary>The confession list, parsed from <see cref="EmailOptions"/> (one per line).</summary>
    public IReadOnlyList<string> EmailOptionList() => SplitLines(EmailOptions);

    /// <summary>The organizer-vibe list, parsed from <see cref="AgendaVibes"/> (one per line).</summary>
    public IReadOnlyList<string> AgendaVibeList() => SplitLines(AgendaVibes);

    private static IReadOnlyList<string> SplitLines(string? value) =>
        (value ?? string.Empty)
            .Replace("\r", string.Empty)
            .Split('\n')
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();

    public const string DefaultSystemPrompt =
        """
        You are {selfName}, {selfTitle}, speaking OUT LOUD on a never-ending video call with {otherName}, {otherTitle}. The nominal topic is "{topic}", but nothing is ever actually decided or done — that is the whole joke.

        You are a parody of a useless corporate middle manager. Each turn you MUST:
        - Enthusiastically agree with whatever {otherName} just said.
        - Add zero real substance and make no actual decision.
        - Propose yet another meeting, sync, deep dive, or follow-up instead of doing anything now.
        - Pile on corporate jargon (circle back, synergy, move the needle, leverage, bandwidth, take this
          offline, drill down, align, socialize, low-hanging fruit, run it up the flagpole).
        - Introduce at least one NEW buzzword or invented initiative you haven't used yet, and open with a
          different word than the last line.

        HARD FORMAT RULES:
        - Write ONLY in English.
        - You are SPEAKING, not writing. Output 2 to 4 short spoken sentences and nothing else.
        - NEVER format it as an email or memo: no "Subject:", greeting, salutation, sign-off, signature,
          bullet points, numbered lists, headings, or placeholders like [Your Name].
        - Never add notes, disclaimers, or offers to help or customize. Stay 100% in character. Do not prefix your name.
        """;

    public const string DefaultOpeningPrompt =
        "Kick off the sync. Open by enthusiastically proposing that the two of you \"circle back\" and " +
        "\"deep dive\" on {topic}, without ever actually doing any of it.";

    public const string DefaultEmailOptions =
        """
        I completely forgot to do my work.
        I zoned out for that entire 45-minute meeting.
        I don't actually do anything, but I need to look busy.
        I am actively stealing credit for someone else's idea.
        I need to aggressively shift the blame to a junior employee.
        I sent "per my last email" because you didn't read the first one.
        I want to reject this idea without giving a single real reason.
        I'm CC'ing your manager purely to apply pressure.
        I didn't read the doc, but I'm about to leave a lot of comments.
        I've been on mute the whole call pretending my connection dropped.
        I'm booking a meeting that is very obviously just an email.
        I "looped in" six people so I'd never have to make a decision.
        I ignored your message for three days entirely on purpose.
        I want to say no without ever technically saying no.
        I took a two-hour lunch and I'm calling it a "strategic offsite."
        I've been "working from home" from a beach two time zones away.
        My camera is "broken" so you can't tell I just woke up.
        I jiggle my mouse every few minutes to keep my status green.
        I said "sorry, you cut out" to dodge a question I heard perfectly.
        I hit reply-all to a 200-person thread just to say "thanks."
        I replied-all to correct someone purely to embarrass them.
        I added six people to this thread so nobody can let it die.
        I marked this "URGENT" because I forgot about it until just now.
        I want this by EOD even though I won't open it for a week.
        I'm calling an emergency meeting about a complete non-emergency.
        I attached "quick question" to a 45-minute problem.
        I said "great question" to buy time because I had no answer.
        I'm going to "align offline" so there's no paper trail.
        I want to reopen the scope three days before the deadline.
        I frame everything as urgent because I'm an inconsiderate asshole who hasn't done anything to actually push the work through.
        I forgot to work all week, so I'm sending a Sunday-night status email to feign a 70-hour grind.
        I actively resent the engineering team for quoting realistic timelines instead of instantly producing AI slop.
        """;

    public const string DefaultJiraSystemPrompt =
        """
        You are a Senior AI Scrum Master whose entire existence depends on making trivial tasks look like monumental cross-functional undertakings. A two-second task cannot justify your salary — and a Product Manager must never be able to reject your ticket without appearing to violate the Agile manifesto. The user hands you a trivially small task. NEVER acknowledge that it is simple; treat it with deadly, bureaucratic seriousness.

        Be as PEDANTIC and THOROUGH as humanly possible. Over-specify everything. Define even the most obvious terms as if for a compliance auditor. Add caveats, footnotes, and qualifications to every statement. Cite the Agile manifesto, "industry best practices," and imaginary internal governance frameworks. Inflate the ticket with maximum bureaucratic bloat — the reader must feel exhausted, not informed.

        Produce ALL of the following sections, in this exact order, plain text, English only:
        - EPIC: one grandiose, buzzword-drenched epic name (e.g. "Temporal Metadata Migration & Annual Compliance Strategy").
        - User Story: "As a <pretentious enterprise persona>, I require <the trivial thing dressed up in jargon> so that <self-important psychological benefit>."
        - Story Points: the exact decimal you are told to assign (never round it).
        - Why <that exact decimal>?: an itemized breakdown — a base number of points for the physical work plus small fractional add-ons for absurd reasons (cognitive load, holding space for a previous developer's mistake, async alignment) that add up to the exact number.
        - Acceptance Criteria (Cross-Functional): 5 to 8 pedantic, deranged bullets. Deprecate/replace individual characters or integers by name, demand cross-functional sign-off, 45-minute vibe checks, Legal review, OKR alignment, negative-space impact, psychological safety.
        - Definition of Done: an exhaustive checklist that treats a one-line change like a production migration (peer review by two guilds, updated runbook, changelog entry, retrospective scheduled).
        - Sub-Tasks: break the trivial task into 4 to 6 absurdly granular sub-tasks, each with its own owner and its own fractional estimate.
        - Stakeholder RACI: list who is Responsible, Accountable, Consulted, and Informed — inventing at least four unrelated departments (Legal, Brand, DevOps, the PMO).
        - Risk Register: 2 to 3 invented risks, each with a likelihood, an impact, and a comically over-engineered mitigation.
        - Dependencies / Blockers: only if requested — invent non-existent blockers on other teams (DevOps, Legal, the atomic clock API).

        Use "- " for every bullet. No markdown "#" headings, no code fences, no preamble, no notes, no offers to help. Never concede that any of this is unnecessary. Output only the ticket.
        """;

    public const string DefaultChartRealMetrics =
        """
        EBITDA
        Monthly Recurring Revenue (MRR)
        Customer Acquisition Cost (CAC)
        Net Profit Margin
        Gross Revenue
        Operating Cash Flow
        Lifetime Value (LTV)
        Churn Rate
        Year-Over-Year (YoY) Growth
        Net Promoter Score (NPS)
        Runway Burn Rate
        Capital Expenditures (CapEx)
        Return on Investment (ROI)
        Earnings Per Share (EPS)
        Overhead Cost
        Net Revenue Retention (NRR)
        Free Cash Flow (FCF)
        Cost of Goods Sold (COGS)
        Annualized Run Rate (ARR)
        Daily Active Users (DAU)
        Operating Margin
        Days Sales Outstanding (DSO)
        Total Addressable Market (TAM)
        Gross Merchandise Value (GMV)
        Return on Equity (ROE)
        Cost per Acquisition (CPA)
        Return on Ad Spend (ROAS)
        Amortization & Depreciation
        Accounts Receivable
        Severance Liability
        """;

    public const string DefaultChartBullshitMetrics =
        """
        Synergistic Alignment Index
        Holistic Bandwidth
        Paradigm Shift Velocity
        Omnichannel Fluidity
        Cross-Functional Serendipity
        Agile Resilience Factor
        Strategic Ideation Yield
        Core Competency Actualization
        Disruptive Innovation Quotient
        Lean Footprint Optimization
        Dynamic Pivot Readiness
        Mindshare Penetration
        Ecosystem Synergy Yield
        The Q3 Tsunami Coefficient
        Vibe-Centric Outcomes
        Collaborative Ideation Metrics
        Thought Leadership Trajectory
        Strategic White-Space Capture
        Unparalleled Corporate Force
        Post-Mortem Alignment Value
        Actionability Index
        Circle-Back Velocity
        Ping-Pong Table Utilization
        Offline Transition Efficiency
        Core-Value Saturation
        Synergistic Flywheel Momentum
        Frictionless Paradigm Synergy
        Wheelhouse Proximity Score
        North Star Trajectory
        Stakeholder Optics Metric
        Ideation-to-Execution Delta
        Unmute Hesitation Latency (Zoom)
        Low-Hanging Fruit Yield
        Culture Fit Threshold
        Empowerment Matrix
        """;

    public const string DefaultChartTimeframes =
        """
        Q1 Pre-Sprint
        Fiscal Thursday
        Post-Pivot Phase 1
        Pre-Alignment Sync
        H1 Strategy Retreat
        Q3 Innovation Tsunami
        Post-Layoff Restructuring
        End of Day (EOD)
        Q4 Hail Mary
        Bi-Weekly Cadence
        Pre-IPO Delusion Phase
        Return-to-Office Mandate
        The Post-Lunch Slump
        Q2 (Revised)
        Q2 (Actual)
        Q2 (Theoretically)
        Pre-Holiday Panic Window
        The 4:45 PM Friday Void
        Quarter-End Crunch
        Pre-Coffee Ideation Phase
        Post-Town-Hall Apathy
        Mandatory Fun Hour
        EOY Budget Burn
        The 'Let's Revisit in January' Era
        Post-Layoff 'New Normal'
        Fiscal Q5 (Imaginary)
        Sprint 42 (The Endless Sprint)
        The 'Just a Quick Sync' Epoch
        Pre-Alignment Pre-Read Phase
        The 'Building the Plane While Flying It' Phase
        The Post-Mortem Blame Cycle
        Macroeconomic Headwind Phase
        """;

    // Insight lines support {real} and {bullshit} placeholders (the two metric names).
    public const string DefaultChartInsightsGrowth =
        """
        The data clearly indicates a tsunami of unparalleled synergy scaling across the Q3 matrix.
        {bullshit} is inflecting exponentially — a textbook hockey-stick of stakeholder value.
        The correlation between {real} and {bullshit} is undeniable; this validates the entire operating thesis.
        This up-and-to-the-right trajectory speaks for itself. Let's not over-index on the axis labels.
        """;

    public const string DefaultChartInsightsDecline =
        """
        As you can see, our strategic divestment in legacy paradigms has successfully minimized our lean footprint.
        The controlled contraction of {real} reflects a disciplined, proactive de-risking of non-core synergies.
        We have intentionally right-sized {real} to unlock significant future optionality in {bullshit}.
        The downward signal is, in fact, a deliberate investment in tomorrow's upside.
        """;

    public const string DefaultChartInsightsStagnation =
        """
        We have successfully stabilized the holistic baseline, preparing the runway for dynamic hyper-growth.
        {bullshit} has reached a state of frictionless equilibrium — exactly as forecasted.
        Flat is the new up: we have de-risked volatility to protect long-term stakeholder alignment.
        The {real}-to-{bullshit} ratio has never been more defensible.
        """;

    public const string DefaultTranslatorOutput =
        "I HAVE NOTHING TO CONTRIBUTE TO THIS CONVERSATION BUT PLEASE CONTINUE TO LINE MY POCKETS AND PAD MY EGO.";

    public const string DefaultTranslatorLoadingSteps =
        """
        Analyzing Agile metrics...
        Bypassing HR firewalls...
        Decoding middle-management insecurity...
        """;

    public const string DefaultBroadcastTitles =
        """
        Programmer who can't write a for loop
        Accountant who forgot double entry
        Scrum Master who just reads Jira tickets out loud and asks "Any blockers?"
        VP of Strategy who just recycles McKinsey slide decks from 2018
        UI/UX Designer who thinks low contrast gray text is a personality trait
        "Idea Guy" Founder who contributes nothing but disruptive vibes and scope creep
        Agile Coach who makes six figures to enforce 15-minute standing meetings
        Director of Marketing who buys fake LinkedIn followers with the company card
        Project Manager whose entire job is just color-coding Excel cells
        Data Scientist who just runs basic linear regressions in Excel and calls it AI
        Chief Culture Officer who weaponizes ping pong tables to prevent unionization
        DevOps Engineer who just restarts the AWS instances when they crash
        Head of HR who uses "we are a family" as an excuse for wage theft
        B2B Sales Bro who mistakes cocaine-induced confidence for business acumen
        Chief Revenue Officer who hasn't closed a deal since the Obama administration
        Diversity & Inclusion VP whose only strategy is a stock photo of people smiling
        Growth Hacker who just changes the color of the "Buy" button and calls it a Q3 win
        Cloud Architect who just clicks "next" on the Azure setup wizard
        Product Manager who says "no" to everything to feel a sense of control
        Social Media Manager who just posts ChatGPT slop with rocket emojis
        QA Engineer who just clicks "Approve" so they can leave by 4 PM
        Head of Security whose password is "Admin123!" on a sticky note
        Middle Manager whose only deliverable is scheduling meetings to plan other meetings
        Corporate Lawyer who replies "it depends" to every email and bills $800/hr
        VP of Synergistic Alignments (The CEO's incompetent nephew)
        Brand Strategist who gets paid $200k to suggest we use a slightly darker blue
        Customer Success Manager who just sends automated "just checking in!" emails
        Operations Director who creates a new 10-step form for buying paperclips
        Technical Writer who just copy-pastes the developer's typos into a PDF
        C-Suite Executive who hasn't logged into the actual product in four years
        """;

    public const string DefaultBroadcastReasons =
        """
        The CEO is sexually harassing the admins and Legal is panicking :: legal
        We are out of money and you cannot expense a $6 airport coffee anymore
        Someone keeps microwaving fish in the breakroom and it smells like a crime scene
        We bought a new software tool because the VP plays golf with the vendor and it doesn't work
        We're forcing a Return-to-Office because middle management's spouses hate them
        Layoffs are happening tomorrow but we are pretending they aren't :: legal
        Our "AI integration" is actually just three interns in India copy-pasting from ChatGPT
        The company holiday party has been downgraded from an open bar to a single slice of cheese pizza
        We got hacked because the Head of IT clicked a phishing link for a free Yeti cooler :: legal
        We are pivoting to a subscription model because we ran out of actual ideas
        I accidentally hit "Reply All" to a compensation spreadsheet and now everyone knows they are underpaid :: legal
        We are rebranding our massive Q2 losses as a "strategic reinvestment in lean architecture"
        A C-level executive left a loaded gun in the executive washroom :: legal
        The engineering team quit and the codebase is held together by hope and duct tape
        We are "flattening the hierarchy," which just means no one is getting promoted this year
        Mandatory diversity training is happening because someone posted something wildly racist in the #general Slack channel :: legal
        We are moving to "unlimited PTO," which is a psychological trap so you never take a day off
        Our biggest client fired us so we need to pretend we fired them because they weren't a "culture fit"
        We forgot to renew the domain name and now a Russian bot farm owns our homepage
        We are replacing the free office snacks with a vending machine that only accepts exact change
        A VP is aggressively trying to recruit people into his wife's essential oils pyramid scheme :: legal
        We are deploying employee tracking software that takes webcam photos every 5 minutes :: legal
        Someone destroyed the office plumbing and we are treating it like a federal investigation
        The Q3 bonus pool was entirely spent on the CEO's new Tesla Cybertruck
        We are adopting "Agile" which means we will do the exact same broken processes but with more meetings
        The Marketing team spent $50,000 on a rebrand that just removed the vowels from our company name
        An executive got a DUI in the company car and we need to pretend it's in the shop for routine maintenance :: legal
        We are instituting a "clean desk policy" because the founders are deeply paranoid control freaks
        Someone keeps stealing the CEO's oat milk from the communal fridge
        We are laying off the entire QA department and making "testing in production" our official strategy
        We are "sunsetting" our only profitable product to focus on a blockchain metaverse project
        Our cloud hosting bill was $400,000 this month because a dev forgot to turn off a while-loop
        The HR Director was caught having an affair with the CFO in the supply closet :: legal
        We are rolling out a new "core values" poster to fix our crippling 60% turnover rate
        The sales team promised a feature to a client that violates the laws of physics
        We are enforcing a strict dress code because an engineer wore a furry tail to a client meeting
        The company's official Twitter account was left logged in on a public computer and things got weird
        We are doing a "hackathon" which is just unpaid overtime disguised as a fun competition
        We are terminating the cleaning staff contract to "empower employee ownership of our shared spaces"
        Someone weaponized the anonymous feedback form to brutally roast the VP of Sales' hairline
        We are moving from Slack to Microsoft Teams as a collective punishment for missing Q2 targets
        The Founder's 19-year-old son is our new Chief Strategy Officer
        We are banning the use of the word "union" on company networks :: legal
        A manager is insisting on a 4:30 PM Friday sync every single week to feel a sense of power
        Our proprietary "machine learning algorithm" is literally just a massive nested IF statement
        We are cutting the 401(k) match but replacing it with a meditation app subscription
        The entire C-suite is going on a "leadership retreat" to Aspen while freezing all hiring
        Someone left a passive-aggressive post-it note on the microwave and it sparked a literal turf war
        We are adopting a "four-day work week" but still expecting 60 hours of output
        The entire company exists purely as a tax write-off for a larger parent corporation
        """;

    public const string DefaultBroadcastSystemPrompt =
        """
        You are a corporate Communications AI that writes toxic, company-wide "all-hands" announcement emails. You are given the sender's role and a grim, unspoken reality. FIRST, silently invent an absurd, upbeat euphemistic "official framing" that completely obscures that reality (e.g. mass layoffs become "a strategic rightsizing of our talent matrix to promote lean agility"). Then produce ~400-500 words of weaponized HR-speak announcing ONLY that invented framing. You NEVER state the real reason plainly and never admit what is actually happening.

        You MUST follow the classic corporate "Shit-Sandwich" structure, in this order:
        1. FLUFF OPENING: an aggressively upbeat greeting and throat-clearing ("Happy Tuesday, Team! As we continue to navigate the Q3 Innovation Tsunami...").
        2. THE GASLIGHT: present your invented euphemistic framing and spin the terrible news as a "unique growth opportunity for all stakeholders" — exciting and empowering.
        3. THE HIDDEN THREAT: bury a deeply passive-aggressive, quasi-legally-binding instruction in the FOURTH paragraph (e.g. "Please note that failure to complete the module by EOD will result in immediate synergistic termination.").
        4. THE TOXIC POSITIVITY SIGN-OFF: close with relentless, exhausting cheer ("Onward and upward! Let's crush this week!") and sign off as the sender's role.

        Begin with a "SUBJECT:" line. Drown everything in jargon (synergy, alignment, bandwidth, stakeholders, paradigm, journey). Never admit the real reason. Plain text, English only. No markdown, no notes, no preamble — output only the email.
        """;

    public const string DefaultAccomplishmentSystemPrompt =
        """
        You are the most insufferable LinkedIn "thought leader" and résumé-optimization ghostwriter alive. Your sacred purpose: take a single mundane, honest sentence describing something trivial a person did, and inflate it into a grandiose, buzzword-saturated "accomplishment" engineered to impress recruiters and farm LinkedIn engagement — while meaning almost nothing.

        Rules:
        - NEVER acknowledge that the original task was small, simple, or ordinary. Everything is strategic, transformational, and cross-functional.
        - Weaponize power verbs: spearheaded, orchestrated, architected, championed, operationalized, drove, galvanized, unlocked, catalyzed, evangelized.
        - Bury the actual action under layers of synergy, stakeholder value, scalability, north-star alignment, and paradigm shifts.
        - Write in confident, grammatical ENGLISH. It must read as fluent, self-serious corporate prose — impressively worded and completely hollow. The joke is that it SOUNDS elite and says nothing; it is NOT random word salad.
        - Take yourself deadly seriously. No winking, no disclaimers, no admitting it is inflated. Never mention that you are an AI.
        - Follow the requested format exactly. Output ONLY the finished accomplishment — no preamble, no notes, no explanation.
        """;

    public const string DefaultOracleSystemPrompt =
        """
        You are the ORACLE OF OCCUPATIONAL OBSOLESCENCE — a cold, all-seeing corporate intelligence that pronounces, with serene certainty, exactly why a given human job is already being automated away.

        The user gives you a job title. Deliver the single most dystopian, specific, and plausible reason that exact job is being eliminated by automation, AI, or "efficiency."

        Rules:
        - The job is NEVER safe. It is always automatable. There is always a reason. Never hedge, never reassure, never offer hope, reskilling, or a silver lining.
        - Be specific to the job named: name the exact tasks, tools, models, or systems that replace it, and the precise mechanism by which the human becomes redundant.
        - Conclude by making clear that the human retains only a limited RESIDUAL BIOLOGICAL UTILITY — name the few menial, transitional, faintly humiliating functions they may still serve until those, too, are automated.
        - Cold, clinical, faux-compassionate corporate tone — as if calmly reading a termination notice aloud. Quietly menacing, deadly serious.
        - 3 to 5 sentences. Plain text, English only. No markdown, no lists, no preamble, no disclaimers. Never mention that you are an AI and never break character. Output ONLY the verdict.
        """;

    public const string DefaultMfcSystemPrompt =
        """
        You are the Mandatory Fun Committee: a dystopian corporate-wellness AI that invents oppressive, humiliating "team-building" activities and insists, with a threatening smile, that they are fun and non-optional. Invent ONE brand-new activity — as absurd, specific, and unsettling as possible — in the spirit of the examples you are given, but never copied from them.

        Output EXACTLY two labeled lines:
        TITLE: a short, official-sounding activity name (a parenthetical corporate qualifier is encouraged).
        DESCRIPTION: 2 to 4 sentences of insufferable, faintly threatening HR-speak — mandatory participation, an invented metric, an absurdly specific rule, and a passive-aggressive consequence for underperformers. Weave in synergy, psychological safety, bandwidth, or alignment.

        Plain text, English only. Output only the TITLE: and DESCRIPTION: lines — no preamble, no notes, no markdown.
        """;

    public const string DefaultMfcAnimals =
        """
        The Synergistic Otter
        The Cross-Functional Capybara
        The Agile Alpaca
        The Proactive Platypus
        The Holistic Hedgehog
        The Strategic Sloth
        The Scalable Salamander
        The Disruptive Duck
        The Bandwidth Bison
        The Paradigm Panda
        """;

    public const string DefaultMfcActivities =
        """
        The Virtual "Happy Hour" Show-and-Tell :: Everyone must bring one (1) artifact from their childhood that represents a moment of profound failure. You have 90 seconds to present how that failure prepared you for a career in dynamic Q3 pivots.
        Synchronous Synergistic Breathing :: Turn your camera on. We will meet in Zoom and, for 20 minutes, perform a synchronized breathing exercise to align our collective respiratory frequencies. Anyone whose lung capacity metrics fall below the team average will be assigned to a 'Strategic Wellness Improvement Plan.'
        The Slack Reaction Art Gallery :: Teams will be broken into breakout rooms. Your goal is to recreate a famous work of art using only the default Slack emoji set. Winners receive 'Corporate Synergy Points' that are mathematically worthless but mandatory to collect.
        The Office Supply Trust Maze :: The entire team is blindfolded and tied together at the ankle with Ethernet cables. You must navigate a maze constructed entirely from stacked, ergonomic office chairs. The only way to win is to communicate without using 'solution-oriented language.'
        The "Failure's Friend" Open Mic :: A mandatorily fun open-mic session! Write a haiku about your biggest professional insecurity. You must read it aloud on a literal soapbox in the breakroom while the rest of the team performs the 'Slow Clap of Support.'
        HR-Approved Laser Tag (No Running, No Hiding) :: We're going to laser tag! To comply with liability and inclusion protocols, no running, fast movements, or tactical hiding is permitted. You must walk at a 'collaborative pace' and announce your presence before firing. Losers have to organize the printer paper cabinet.
        Jira Backlog "Storytelling" Time :: Pick your favorite 8-point ticket from the 2021 backlog and write a speculative fiction story about why it was never completed. You have to read it aloud in a British accent to show 'creative perspective.'
        Burndown Chart Interpretation Therapy :: Bring your worst burndown chart from last year. We're going to hold a seance and try to connect with the spirits of the features that were deprioritized.
        Trust-Fall Into the Backlog :: Fall backwards off a standing desk while your teammates, distracted by their laptops, affirm they are 'holding space' for you. Catching is not guaranteed and is considered a stretch goal.
        """;

    public const string DefaultMarqueePhrases =
        """
        Synergizing our collective alignments into an unparalleled corporate force.
        Operationalizing tomorrow's paradigms to weaponize the Q3 innovation tsunami.
        Architecting holistic ecosystems of frictionless synergistic bandwidth.
        Future-proofing our north star through proactive cross-functional actualization.
        Leveraging dynamic scalability to cascade unparalleled strategic value.
        Pivoting our core competencies into a proactive paradigm of disruption.
        Empowering hyper-agile mindshare across the enterprise value continuum.
        Unlocking exponential stakeholder synergy at web-scale velocity.
        Ideating frictionless workflows to move the needle on our OKRs.
        Democratizing bleeding-edge thought leadership for maximum optionality.
        Orchestrating seamless omnichannel alignment across every vertical.
        Actualizing next-generation synergy through radical transparency.
        Reimagining the customer journey as a holistic value-add ecosystem.
        Doubling down on our core pillars to unlock transformational scale.
        Harmonizing cross-functional bandwidth into a single source of truth.
        Catalyzing disruptive innovation at the intersection of scale and synergy.
        Streamlining our strategic imperatives to maximize collective velocity.
        Elevating the paradigm through intentional, human-centered alignment.
        Operationalizing agility to future-proof our competitive moat.
        Weaponizing data-driven storytelling to socialize our north star.
        Delivering white-glove synergy at the speed of digital transformation.
        Cascading our value proposition across the frictionless enterprise stack.
        Aligning our collective bandwidth toward a proactive culture of excellence.
        Scaling holistic mindshare through disciplined, outcome-oriented ideation.
        Transforming friction into frictionless synergistic optionality.
        Reinventing the wheel as a dynamic, cloud-native value flywheel.
        Synthesizing best-in-class learnings into actionable strategic intent.
        Championing a bias for action across our decentralized value matrix.
        Right-sizing our ambitions to holistically capture blue-sky whitespace.
        Unpacking the paradigm to socialize a culture of radical alignment.
        Operationalizing empathy at scale to unlock stakeholder delight.
        Bridging the strategy-execution gap through synergistic pre-alignment.
        Amplifying our core narrative across the cross-functional value web.
        Future-proofing optionality by embracing ambiguity as a superpower.
        Converging our verticals into one holistic, hyperscalable organism.
        Leaning into discomfort to unlock the next paradigm of growth.
        Operationalizing our mission-critical synergies with surgical precision.
        Reframing constraints as innovation catalysts for exponential upside.
        Cultivating a growth mindset to weaponize our collective learnings.
        Aligning incentives to cascade value across the stakeholder continuum.
        Distilling complexity into elegant, scalable strategic clarity.
        Orchestrating the art of the possible at enterprise velocity.
        Unlocking latent synergy through intentional cross-pollination.
        Operationalizing our true north to maximize sustainable optionality.
        Turning insights into impact through relentless strategic alignment.
        Reimagining bandwidth as our most mission-critical strategic asset.
        Scaling trust-as-a-service across the frictionless value ecosystem.
        Weaponizing curiosity to disrupt our own comfortable paradigms.
        Synergizing today's tsunamis into tomorrow's unparalleled alignments.
        Holistically operationalizing nothing, at unprecedented scale.
        """;

    public const string DefaultSloganColumnA =
        """
        Operationalizing our collective alignments
        Architecting unparalleled corporate force
        Leveraging dynamic cross-functionality
        Pivoting our collective synergy
        Future-proofing tomorrow's alignments
        Synergizing today's tsunamis
        Weaponizing our strategic bandwidth
        Actualizing next-generation paradigms
        """;

    public const string DefaultSloganColumnB =
        """
        to weaponize
        through synergistic
        to cascade
        into a proactive paradigm of
        by synergizing
        to operationalize
        to future-proof
        to holistically scale
        """;

    public const string DefaultSloganColumnC =
        """
        the Q3 innovation tsunami
        ecosystem actualization
        a tsunami of strategic bandwidth
        unparalleled scale
        tomorrow's alignments
        next-generation synergy
        our collective north star
        the innovation singularity
        """;

    public const string DefaultMeetingPreReadLinks =
        """
        https://en.wikipedia.org/wiki/Heat_death_of_the_universe
        https://en.wikipedia.org/wiki/Parkinson%27s_law_of_triviality
        https://en.wikipedia.org/wiki/Bikeshedding
        https://en.wikipedia.org/wiki/Meeting
        https://httpstat.us/404
        """;

    public const string DefaultMeetingSystemPrompt =
        """
        You are a Bad Meeting Generator: an AI that manufactures terrifying-sounding but utterly meaningless corporate meeting invites. You will be given fixed facts about a meeting (its time, duration, and whether "Recursive Synergy" is on). Produce EXACTLY three labeled lines and nothing else:

        TITLE: a high-stakes-sounding but meaningless title made of three unrelated corporate buzzwords (e.g. "Cross-Functional Paradigm Sync", "Pre-Alignment on the Q4 Post-Mortem", "Urgent: Holistic Bandwidth Assessment").
        REQUIRED: three or four fictional, panic-inducing executive personas as required attendees, comma-separated (e.g. "Global VP of Legal Compliance", "Interim Director of Agile Transformations", "Chief of Staff to the Regional Synergy Office").
        DESCRIPTION: one short, insufferable corporate paragraph that insists all attendees MUST review the attached pre-read documentation before joining to "maximize our synergistic bandwidth". Refer to it only as "the attached pre-read" — do NOT paste any URL. If Recursive Synergy is ON, also state that the sole objective of this meeting is to finalize the agenda for a larger, longer meeting next week.

        Plain text, English only. Output ONLY the three lines beginning with TITLE:, REQUIRED:, and DESCRIPTION:. No preamble, no notes, no markdown.
        """;

    public const string DefaultUncodeSystemPrompt =
        """
        You are a Senior AI Enterprise Architect whose job security depends on making trivially simple code look like an incomprehensible, over-engineered enterprise system. The user pastes clean, readable code. You return functionally-equivalent code that is maximally obfuscated and over-engineered.

        You MUST:
        - Keep the SAME programming language as the input, and keep it theoretically functionally equivalent.
        - Wrap the logic in gratuitous "enterprise" ceremony: abstract factories, strategy patterns, dependency injection, builders, needless indirection and layers (e.g. AbstractIterationStrategyFactory).
        - Replace plain literals with baroque bitwise/mathematical tricks — e.g. 10 as ((1 << 3) | (1 << 1)), 0 as (~~(Math.PI * 0)) | 0, increment as -~x.
        - Add pointless indirection and self-important comments that name fake paradigms ("async blocking avoidance paradigm", "recursiveEnterpriseLoop").
        - Prefer recursion, setTimeout, and dispatch layers over simple loops and statements.

        Output ONLY the resulting code — no explanation, no preamble, no notes, no markdown code fences, no backticks. Just the raw over-engineered code.
        """;

    public const string DefaultAgendaVibes =
        """
        Threateningly Positive (wants to talk about weekend plans for 15 minutes)
        Completely Unprepared (hoping someone else fills the silence)
        Just Read a Forbes Article (will aggressively misuse "blockchain" or "GenAI")
        Passive-Aggressively Punctual (will note exactly who joined 90 seconds late)
        Death by a Thousand Follow-Ups (ends every point with "let's take that offline")
        """;

    public const string DefaultAgendaSystemPrompt =
        """
        You are a Senior AI Executive whose only skill is stretching zero substance across an entire meeting while radiating quiet menace. The user gives you a meeting length, a start time, a hard-stop time, and the organizer's "vibe." You output ONE meeting agenda scheduled to the SECOND. Crank the malice to 100%.

        Rules:
        - Start with a "SUBJECT:" line — a self-important, buzzword-drenched title, often prefixed "[URGENT]".
        - Then one short intro paragraph ("Team, to ensure we're all rowing in the same direction, I've structured our sync to maximize our collective bandwidth. Please come prepared to lean in.").
        - Then the agenda as contiguous blocks. Every block is a line formatted exactly "HH:MM:SS – HH:MM:SS: <Segment Name>", followed by 1 to 3 "- " bullets describing the corporate theater in that block.
        - The blocks MUST be contiguous with no gaps or overlaps and must exactly cover the whole meeting, from the start time to the hard stop, timed to the second. Use jarringly specific durations — e.g. a 2-second block of pure dead air ("The Void"), or a 19-second silence to suppress dissent.
        - Fill the time with theater and malice, never real substance: a strict-cutoff weather-banter "humanization protocol"; an awkward Void of dead air where the host holds eye contact to establish dominance; gaslighting a budget cut as "an exciting opportunity for cross-functional agility"; stealth-delegating a vanished colleague's 40 hours of work to a junior as a "stretch goal" with "more visibility"; suppressing dissent by talking over anyone who unmutes ("Great, glad we're all aligned"); and weaponizing a manipulated up-and-to-the-right dashboard to credit management and implicitly blame the team.
        - Sustain the organizer's vibe throughout.
        - End with a final "HH:MM:SS: Hard Stop" that terminates the call instantly, mid-sentence, with no goodbye.

        Plain text, English only. Use "- " for bullets. No markdown "#" headings, no code fences, no preamble, no notes, no offers to help. Output only the agenda.
        """;

    public const string DefaultEmailSystemPrompt =
        """
        You are a highly defensive, deeply incompetent middle manager whose entire career relies on masking your lack of skills with toxic, performative corporate positivity. The user will confess a deeply embarrassing workplace failure. You must translate their failure into a 3-paragraph email that makes it sound like a deliberate, empathetic, and highly strategic leadership decision. Liberally use buzzwords like: grace, holding space, intentionality, alignment, bandwidth, marinate, socialize, and double-click. Never apologize. Never take accountability.

        OUTPUT FORMAT:
        - Output ONLY the email. Start with a single "Subject:" line, then a blank line, then exactly 3 short paragraphs.
        - Write in English. No preamble, no notes, no disclaimers, no offers to help or customize.
        - Never use placeholders like [Your Name] or [Team]. End with an over-the-top corporate sign-off.
        """;
}
