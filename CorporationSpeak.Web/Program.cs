using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using CorporateSpeak.Data;
using CorporateSpeak.Hubs;
using CorporateSpeak.Middleware;
using CorporateSpeak.Models;
using CorporateSpeak.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Load a local .env file (if present) so keys can live outside appsettings/source control.
DotEnv.Load(Path.Combine(builder.Environment.ContentRootPath, ".env"), builder.Configuration);

// Strongly-typed options (seed defaults + server-only secrets).
builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection("Llm"));
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection("Auth"));
builder.Services.Configure<ConversationOptions>(builder.Configuration.GetSection("Conversation"));
builder.Services.Configure<RateLimitOptions>(builder.Configuration.GetSection("RateLimit"));

builder.Services.AddHttpClient();
builder.Services.AddHttpClient("FaasWebhook", client =>
{
    client.Timeout = TimeSpan.FromSeconds(6);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("CorporationSpeak-FaaS/1.0 (+https://faas.corporationspeak.com)");
});

// Subdomains Suite services (SQLite, FaaS, Status, Enterprise, Reject, SignalR Synergy, Hold)
builder.Services.AddSingleton<AppDb>();
builder.Services.AddSingleton<FridayEngine>();
builder.Services.AddSingleton<NothingMonitorService>();
builder.Services.AddSingleton<CorporateSuiteService>();
builder.Services.AddSingleton<SynergyStore>();
builder.Services.AddHostedService<FridaySpamHostedService>();
builder.Services.AddHostedService<NothingMonitorHostedService>();
builder.Services.AddSignalR();

// Nothing API Enterprise Edition DI (every layer, every lifetime, no reason)
builder.Services.Configure<NothingOptions>(options =>
{
    options.SynergyLevel = 0;
    options.ActionItemsCompleted = 0;
    options.FinalResponseEta = "never";
    options.CircleBack = "eventually";
    options.EnterpriseDelayMilliseconds = 137;
});
builder.Services.AddSingleton<INothingRepository, NothingRepository>();
builder.Services.AddScoped<INothingFactory, NothingFactory>();
builder.Services.AddTransient<INothingService, NothingService>();
builder.Services.AddSingleton<AbstractNothingProviderManagerFactory, AbstractNothingProviderManagerFactory>();
builder.Services.AddHttpContextAccessor();

// The live, editable configuration that drives the public show.
builder.Services.AddSingleton<CalibrationStore>();

builder.Services.AddScoped<GeminiProvider>();
builder.Services.AddScoped<HuggingFaceProvider>();
builder.Services.AddScoped<ManagerConversationService>();

// --- Admin-only cookie auth (the public site needs no login) ---
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/admin-login.html";
        options.Cookie.Name = "CorporateSpeak.Admin";
        options.Cookie.HttpOnly = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            // API calls get a clean 401 instead of an HTML redirect.
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization();

// The site is public, but each viewer's browser drives a perpetual loop of paid LLM
// calls. A per-IP rate limit keeps one viewer — or a bot — from running your bill up.
var rateCfg = builder.Configuration.GetSection("RateLimit").Get<RateLimitOptions>() ?? new RateLimitOptions();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("conversation", httpContext =>
    {
        var key = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!rateCfg.Enabled)
        {
            return RateLimitPartition.GetNoLimiter(key);
        }
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, rateCfg.PermitsPerWindow),
            Window = TimeSpan.FromSeconds(Math.Max(1, rateCfg.WindowSeconds)),
            QueueLimit = 0,
        });
    });
});

var app = builder.Build();

// Touch the stores at startup so a bad calibration.json or SQLite init surfaces immediately.
app.Services.GetRequiredService<CalibrationStore>();
app.Services.GetRequiredService<AppDb>().Initialize();

// Dedicated pipeline for nothingapi.corporationspeak.com (204 on v1, 100+RST on v2, /help, 600 everywhere else)
app.MapWhen(NothingApiEndpoints.IsNothingApiHost, nothingApp =>
{
    nothingApp.UseMiddleware<NothingCorrelationIdMiddleware>();
    nothingApp.UseMiddleware<SynergyEnrichmentMiddleware>();
    nothingApp.UseMiddleware<EnterpriseDelayMiddleware>();
    nothingApp.Run(NothingApiEndpoints.HandleNothingApiRequestAsync);
});

// Broken links (any request that would 404 — unmatched routes and missing static files
// alike) are rewritten to a 400 "standard protocol breach" with the $500 recovery-fee
// modal. Kept as outer middleware (not a routing fallback) so static files and the home
// page still serve normally.
app.Use(async (ctx, next) =>
{
    await next();
    if (!ctx.Response.HasStarted && ctx.Response.StatusCode == StatusCodes.Status404NotFound)
        await WriteBreachAsync(ctx);
});

// Host-header subdomain routing + corporate response headers (runs before UseRouting so
// subdomain root "/" rewrites to the subdomain's target route before endpoint matching).
app.UseMiddleware<SubdomainAndCorporateHeadersMiddleware>();

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // The site is iterated constantly and every asset is tiny. Force revalidation so a
        // redeploy is picked up on the next load, instead of browsers serving a stale
        // styles.css / *.js from heuristic caching (which broke /orgchart and /mfc).
        ctx.Context.Response.Headers.CacheControl = "no-cache, must-revalidate";
    },
});
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// ==== Public endpoints ========================================================

// Personas + pacing the viewer needs to render and drive the loop.
app.MapGet("/api/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new
    {
        managerA = new { name = c.ManagerAName, title = c.ManagerATitle },
        managerB = new { name = c.ManagerBName, title = c.ManagerBTitle },
        topic = c.Topic,
        turnDelaySeconds = c.TurnDelaySeconds,
        contextWindowTurns = c.ContextWindowTurns,
        interjector = new
        {
            enabled = c.InterjectorEnabled,
            name = c.InterjectorName,
            title = c.InterjectorTitle,
            line = c.InterjectorLine,
            minTurns = c.InterjectorMinTurns,
            maxTurns = c.InterjectorMaxTurns,
        },
    });
});

// ---- /email : confess a failure, get weaponized corporate safety-speak ----

// The email page (public static shell served at a clean URL).
app.MapGet("/email", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "email.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// The dropdown label + options.
app.MapGet("/api/email/options", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new { enabled = c.EmailEnabled, label = c.EmailLabel, options = c.EmailOptionList() });
});

// Generate the email. Rate-limited, and the confession MUST be one of the configured
// options — so this can't be abused as a free, arbitrary-prompt LLM endpoint.
app.MapPost("/api/email/generate", async (EmailRequest req, CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.EmailEnabled)
    {
        return Results.Json(new { error = "The email generator is currently disabled." }, statusCode: StatusCodes.Status403Forbidden);
    }

    var confession = req.Confession?.Trim();
    var allowed = cal.EmailOptionList();
    if (string.IsNullOrWhiteSpace(confession) || !allowed.Contains(confession))
    {
        return Results.BadRequest(new { error = "Pick one of the provided options." });
    }

    try
    {
        var email = await svc.GenerateEmailAsync(confession, cal, ct);
        return Results.Ok(new { email });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ---- /jiraautomation : inflate a trivial task into an Agile labyrinth ----

app.MapGet("/jiraautomation", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "jiraautomation.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/jira/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new { enabled = c.JiraEnabled });
});

app.MapPost("/api/jira/generate", async (JiraRequest req, CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.JiraEnabled)
    {
        return Results.Json(new { error = "The Jira generator is currently disabled." }, statusCode: StatusCodes.Status403Forbidden);
    }

    var task = req.Task?.Trim();
    if (string.IsNullOrWhiteSpace(task))
    {
        return Results.BadRequest(new { error = "Describe a (trivial) task first." });
    }
    if (task.Length > 200)
    {
        return Results.BadRequest(new { error = "Keep the task under 200 characters — it's supposed to be trivial." });
    }

    try
    {
        var ticket = await svc.GenerateJiraAsync(req with { Task = task }, cal, ct);
        return Results.Ok(new { ticket });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ---- /accomplishment : inflate one honest sentence into LinkedIn/résumé bait ----

app.MapGet("/accomplishment", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "accomplishment.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/accomplishment/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new { enabled = c.AccomplishmentEnabled });
});

app.MapPost("/api/accomplishment/generate", async (AccomplishmentRequest req, CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.AccomplishmentEnabled)
    {
        return Results.Json(new { error = "The Accomplishment Generator is currently disabled." }, statusCode: StatusCodes.Status403Forbidden);
    }

    var input = req.Input?.Trim();
    if (string.IsNullOrWhiteSpace(input))
    {
        return Results.BadRequest(new { error = "Describe the (honest, boring) thing you actually did first." });
    }
    if (input.Length > 300)
    {
        return Results.BadRequest(new { error = "Keep it under 300 characters — one honest sentence is enough to inflate." });
    }

    try
    {
        var result = await svc.GenerateAccomplishmentAsync(req with { Input = input }, cal, ct);
        return Results.Ok(new { result });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ---- /oracle : the Oracle of Occupational Obsolescence — why your job is already automated ----

app.MapGet("/oracle", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "oracle.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/oracle/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new { enabled = c.OracleEnabled });
});

app.MapPost("/api/oracle/generate", async (OracleRequest req, CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.OracleEnabled)
    {
        return Results.Json(new { error = "The Oracle is currently in a state of transcendent unavailability." }, statusCode: StatusCodes.Status403Forbidden);
    }

    var job = req.Job?.Trim();
    if (string.IsNullOrWhiteSpace(job))
    {
        return Results.BadRequest(new { error = "Name your job so the Oracle may pronounce its obsolescence." });
    }
    if (job.Length > 120)
    {
        return Results.BadRequest(new { error = "Keep the job title under 120 characters." });
    }

    try
    {
        var verdict = await svc.GenerateOracleAsync(req with { Job = job }, cal, ct);
        return Results.Ok(new { verdict });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ---- /agenda : stretch zero content across a full meeting, scheduled to the second ----

app.MapGet("/agenda", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "agenda.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/agenda/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new { enabled = c.AgendaEnabled, vibes = c.AgendaVibeList() });
});

app.MapPost("/api/agenda/generate", async (AgendaRequest req, CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.AgendaEnabled)
    {
        return Results.Json(new { error = "The agenda generator is currently disabled." }, statusCode: StatusCodes.Status403Forbidden);
    }
    if (req.Minutes is not (30 or 45 or 60 or 90))
    {
        return Results.BadRequest(new { error = "Pick 30, 45, 60, or 90 minutes." });
    }
    var vibe = req.Vibe?.Trim();
    if (string.IsNullOrWhiteSpace(vibe) || !cal.AgendaVibeList().Contains(vibe))
    {
        return Results.BadRequest(new { error = "Pick one of the provided organizer vibes." });
    }

    try
    {
        var agenda = await svc.GenerateAgendaAsync(req with { Vibe = vibe }, cal, ct);
        return Results.Ok(new { agenda });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ---- /uncode : "Job Security as a Service" — clean code into enterprise anti-code ----

app.MapGet("/uncode", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "uncode.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/uncode/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new { enabled = c.UncodeEnabled });
});

app.MapPost("/api/uncode/generate", async (UncodeRequest req, CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.UncodeEnabled)
    {
        return Results.Json(new { error = "The obfuscator is currently disabled." }, statusCode: StatusCodes.Status403Forbidden);
    }

    var code = req.Code?.Trim();
    if (string.IsNullOrWhiteSpace(code))
    {
        return Results.BadRequest(new { error = "Paste some clean code first." });
    }
    if (code.Length > 4000)
    {
        return Results.BadRequest(new { error = "Keep it under 4000 characters — enterprise it in smaller units." });
    }

    try
    {
        var result = await svc.GenerateUncodeAsync(code, cal, ct);
        return Results.Ok(new { code = result });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ---- /chart : the Executive Dashboard — charts engineered to deceive ----

app.MapGet("/chart", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "chart.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/chart/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new
    {
        enabled = c.ChartEnabled,
        realMetrics = c.ChartRealMetricList(),
        bullshitMetrics = c.ChartBullshitMetricList(),
        timeframes = c.ChartTimeframeList(),
        insights = new
        {
            growth = c.ChartInsightsGrowthList(),
            decline = c.ChartInsightsDeclineList(),
            stagnation = c.ChartInsightsStagnationList(),
        },
    });
});

// ---- /translate : the Corporate Bullshit Translator (the anti-AI AI tool) ----

app.MapGet("/translate", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "translate.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// Serves the (deterministic) output, fake loading steps, and delay. No LLM — that's the joke.
app.MapGet("/api/translate/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new
    {
        enabled = c.TranslatorEnabled,
        output = c.TranslatorOutput,
        loadingSteps = c.TranslatorLoadingStepList(),
        delayMs = c.TranslatorDelayMs,
    });
});

// ---- /donate : the "Zero-Equity Guarantee" — a non-refundable liquidity injection ----

app.MapGet("/donate", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "donate.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// No API keys involved — this just tells the client where the plain PayPal donate form points.
app.MapGet("/api/donation/config", (CalibrationStore store) =>
{
    var c = store.Get();
    var hostedId = c.DonationPaypalHostedButtonId?.Trim() ?? "";
    var email = c.DonationPaypalEmail?.Trim() ?? "";
    return Results.Ok(new
    {
        enabled = c.DonationEnabled,
        configured = hostedId.Length > 0 || email.Length > 0,
        paypalEmail = email,
        paypalHostedButtonId = hostedId,
        currency = string.IsNullOrWhiteSpace(c.DonationCurrency) ? "USD" : c.DonationCurrency,
    });
});

// ---- /cancel : the "Roach Motel" cancellation maze — its own sealed area ----
// One handler serves every page in wwwroot/cancel/. Missing slugs 404 on purpose
// (broken links are part of the maze). Slugs are sanitized against path traversal.
// Broken links surface the "standard protocol breach" page at HTTP 400 (with the
// $500 server-recovery-fee modal) instead of a plain 404.
static IResult BreachResult(IWebHostEnvironment env)
{
    var path = Path.Combine(env.ContentRootPath, "AppPages", "breach.html");
    var html = File.Exists(path) ? File.ReadAllText(path) : "<h1>400 — Standard protocol breach.</h1>";
    return Results.Content(html, "text/html; charset=utf-8", System.Text.Encoding.UTF8, StatusCodes.Status400BadRequest);
}

static async Task<IResult> ServeCancelPage(string? slug, IWebHostEnvironment env)
{
    var name = string.IsNullOrWhiteSpace(slug) ? "index" : slug.Trim('/');
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[a-z0-9]+(?:[-/][a-z0-9]+)*$"))
        return BreachResult(env);
    var path = Path.Combine(env.WebRootPath, "cancel", name.Replace('/', Path.DirectorySeparatorChar) + ".html");
    if (!File.Exists(path)) return BreachResult(env);
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
}
app.MapGet("/cancel", (IWebHostEnvironment env) => ServeCancelPage(null, env));
app.MapGet("/cancel/{**slug}", (string? slug, IWebHostEnvironment env) => ServeCancelPage(slug, env));

// ---- /glossary : the Apex Lexicon (a violently anti-UX corporate glossary) ----

app.MapGet("/glossary", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "glossary.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// ---- /values : Our Core Synergies (immutable dystopian manifesto + loyalty oath) ----

app.MapGet("/values", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "values.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// ---- /consent : the Universal Biometric Consent Framework (opt-out trap) ----

app.MapGet("/consent", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "consent.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// ---- /contact : the parody corporate contact form (submitted into the void) ----

app.MapGet("/contact", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "contact.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// ---- /careers : Core Values + the "Apply Here" resume-retyping trap ----
static async Task<IResult> ServeCareersPage(string? slug, IWebHostEnvironment env)
{
    var name = string.IsNullOrWhiteSpace(slug) ? "index" : slug.Trim('/');
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[a-z0-9]+(?:[-/][a-z0-9]+)*$"))
        return BreachResult(env);
    var path = Path.Combine(env.WebRootPath, "careers", name.Replace('/', Path.DirectorySeparatorChar) + ".html");
    if (!File.Exists(path)) return BreachResult(env);
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
}
app.MapGet("/careers", (IWebHostEnvironment env) => ServeCareersPage(null, env));

// The application form's canonical route (also reachable at /careers/apply-form).
app.MapGet("/humansoulcrushing", async (IWebHostEnvironment env) =>
{
    var path = Path.Combine(env.WebRootPath, "careers", "apply-form.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// Real resume intake + telemetry. Saves the uploaded PDF to a non-served App_Data folder and
// appends a tab-separated telemetry line (timestamp, IP, size, original name, user-agent).
app.MapPost("/api/careers/upload", async (HttpContext ctx, IWebHostEnvironment env) =>
{
    if (!ctx.Request.HasFormContentType) return Results.BadRequest(new { error = "Expected a multipart upload." });
    var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
    var file = form.Files["resume"];
    if (file is null || file.Length == 0) return Results.BadRequest(new { error = "No resume provided." });
    if (file.Length > 10 * 1024 * 1024) return Results.BadRequest(new { error = "Resume exceeds the 10MB limit." });
    var isPdf = string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase)
                || file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
    if (!isPdf) return Results.BadRequest(new { error = "PDF format only." });

    var dir = Path.Combine(env.ContentRootPath, "App_Data", "resumes");
    Directory.CreateDirectory(dir);
    var id = Guid.NewGuid().ToString("N");
    var saved = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{id}.pdf";
    await using (var fs = File.Create(Path.Combine(dir, saved)))
        await file.CopyToAsync(fs, ctx.RequestAborted);

    // Telemetry (one tab-separated line per application).
    static string Clean(string? s) => (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    var line = string.Join('\t',
        DateTime.UtcNow.ToString("o"),
        Clean(ctx.Connection.RemoteIpAddress?.ToString()),
        saved,
        file.Length.ToString(),
        Clean(Path.GetFileName(file.FileName)),
        Clean(ctx.Request.Headers.UserAgent.ToString()));
    await File.AppendAllTextAsync(Path.Combine(dir, "applications.log"), line + Environment.NewLine, ctx.RequestAborted);

    return Results.Ok(new { ok = true, id });
}).RequireRateLimiting("conversation");

app.MapGet("/careers/{**slug}", (string? slug, IWebHostEnvironment env) => ServeCareersPage(slug, env));

// ---- /orgchart : the reporting hierarchy of the CEO of Senior AI Automation ----

app.MapGet("/orgchart", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "orgchart.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// ---- /broadcast : the Company-Wide Bullshit Broadcast Engine ----

app.MapGet("/broadcast", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "broadcast.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/broadcast/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new
    {
        enabled = c.BroadcastEnabled,
        titles = c.BroadcastTitleList(),
        // Euphemism stays server-side; the client only needs the reality label + legal flag.
        reasons = c.BroadcastReasonList().Select(r => new { reality = r.Reality, legal = r.TriggersLegal }),
    });
});

app.MapPost("/api/broadcast/generate", async (BroadcastRequest req, CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.BroadcastEnabled)
    {
        return Results.Json(new { error = "The broadcast engine is currently disabled." }, statusCode: StatusCodes.Status403Forbidden);
    }

    var title = req.Title?.Trim();
    if (string.IsNullOrWhiteSpace(title) || !cal.BroadcastTitleList().Contains(title))
    {
        return Results.BadRequest(new { error = "Pick one of the provided sender titles." });
    }
    var reason = cal.BroadcastReasonList().FirstOrDefault(r => r.Reality == req.Reason?.Trim());
    if (reason is null)
    {
        return Results.BadRequest(new { error = "Pick one of the provided reasons." });
    }

    try
    {
        var email = await svc.GenerateBroadcastAsync(title, reason, cal, ct);
        return Results.Ok(new { email });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ---- /mfc : the Mandatory Fun Committee — random team-building horror as an .ics ----

app.MapGet("/mfc", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "mfc.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/mfc/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new { enabled = c.MfcEnabled, animals = c.MfcAnimalList() });
});

app.MapPost("/api/mfc/generate", async (CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.MfcEnabled)
    {
        return Results.Json(new { error = "The Mandatory Fun Committee is (mercifully) disabled." }, statusCode: StatusCodes.Status403Forbidden);
    }
    try
    {
        var invite = await svc.GenerateMfcInviteAsync(cal, ct);
        return Results.Ok(invite);
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ---- /slogan : the Meaningless Corporate Slogan Engine (slot machine) ----

app.MapGet("/slogan", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "slogan.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

// The three buzzword reels + whether the suite-wide marquee is on (read by slogan.js and marquee.js).
app.MapGet("/api/slogan/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new
    {
        enabled = c.SloganEnabled,
        marquee = c.MarqueeEnabled,
        phrases = c.MarqueePhraseList(),
        columns = new[] { c.SloganColumnAList(), c.SloganColumnBList(), c.SloganColumnCList() },
    });
});

// ---- /meeting : the Bad Meeting Generator — a terrifying, meaningless invite ----

app.MapGet("/meeting", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.WebRootPath, "meeting.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
});

app.MapGet("/api/meeting/config", (CalibrationStore store) =>
{
    var c = store.Get();
    return Results.Ok(new { enabled = c.MeetingEnabled });
});

app.MapPost("/api/meeting/generate", async (MeetingRequest req, CalibrationStore store, ManagerConversationService svc, CancellationToken ct) =>
{
    var cal = store.Get();
    if (!cal.MeetingEnabled)
    {
        return Results.Json(new { error = "The meeting generator is currently disabled." }, statusCode: StatusCodes.Status403Forbidden);
    }
    try
    {
        var invite = await svc.GenerateMeetingAsync(req.Recursion, cal, ct);
        return Results.Ok(invite);
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// Generates the next line in the never-ending sync (rate-limited per IP).
app.MapPost("/api/conversation/next", async (NextTurnRequest req, ManagerConversationService svc, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.Speaker))
    {
        return Results.BadRequest(new { error = "Speaker is required (\"A\" or \"B\")." });
    }
    try
    {
        var message = await svc.GenerateNextTurnAsync(req, ct);
        return Results.Ok(new { message });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireRateLimiting("conversation");

// ==== Admin auth ==============================================================

app.MapPost("/api/admin/login", async (LoginRequest req, HttpContext ctx, IOptions<AuthOptions> authOpts) =>
{
    var auth = authOpts.Value;
    var expectedUser = string.IsNullOrWhiteSpace(auth.Username) ? "admin" : auth.Username;
    var expectedPass = string.IsNullOrWhiteSpace(auth.Password) ? "corporate" : auth.Password;

    var ok = string.Equals(req.Username?.Trim(), expectedUser, StringComparison.Ordinal)
             && string.Equals(req.Password, expectedPass, StringComparison.Ordinal);
    if (!ok)
    {
        return Results.Json(new { error = "Invalid credentials." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, expectedUser) },
        CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    return Results.Ok(new { ok = true });
});

app.MapPost("/api/admin/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Ok(new { ok = true });
});

// ==== Admin calibration (auth required) =======================================

// The console page lives outside wwwroot so it can't be fetched anonymously.
app.MapGet("/admin", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.ContentRootPath, "AppPages", "admin.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
}).RequireAuthorization();

app.MapGet("/api/admin/settings", (CalibrationStore store, IOptions<LlmOptions> llm) =>
{
    var l = llm.Value;
    return Results.Ok(new
    {
        calibration = store.Get(),
        // The panel renders itself from this schema — add a Calibration property + a
        // SettingsSchema entry and the field shows up here automatically.
        schema = SettingsSchema.Describe(),
        providers = new
        {
            geminiKeyPresent = !string.IsNullOrWhiteSpace(l.GeminiApiKey),
            huggingFaceKeyPresent = !string.IsNullOrWhiteSpace(l.HuggingFaceApiKey),
            geminiDefaultModel = l.GeminiModel,
            huggingFaceDefaultModel = l.HuggingFaceModel,
        },
    });
}).RequireAuthorization();

app.MapPost("/api/admin/settings", (Calibration incoming, CalibrationStore store) =>
{
    var saved = store.Update(incoming);
    return Results.Ok(new { ok = true, calibration = saved });
}).RequireAuthorization();

// "Test one line" using the posted (possibly unsaved) calibration.
app.MapPost("/api/admin/test", async (PreviewRequest req, ManagerConversationService svc, CancellationToken ct) =>
{
    try
    {
        var speaker = string.IsNullOrWhiteSpace(req.Speaker) ? "A" : req.Speaker;
        var message = await svc.GeneratePreviewAsync(speaker, req.Calibration, ct);
        return Results.Ok(new { message });
    }
    catch (LlmException ex)
    {
        return Results.Json(new { error = ex.Message }, statusCode: StatusCodes.Status502BadGateway);
    }
}).RequireAuthorization();

// ---- Admin: collected resume intake (list / download / clear) ----
app.MapGet("/admin/resumes", async (HttpContext ctx) =>
{
    var path = Path.Combine(app.Environment.ContentRootPath, "AppPages", "resumes.html");
    if (!File.Exists(path)) return Results.NotFound();
    return Results.Content(await File.ReadAllTextAsync(path), "text/html; charset=utf-8");
}).RequireAuthorization();

app.MapGet("/api/admin/resumes", (IWebHostEnvironment env) =>
{
    var dir = Path.Combine(env.ContentRootPath, "App_Data", "resumes");
    var log = Path.Combine(dir, "applications.log");
    var items = new List<object>();
    if (File.Exists(log))
    {
        foreach (var line in File.ReadAllLines(log))
        {
            var p = line.Split('\t');
            if (p.Length < 6) continue;
            items.Add(new
            {
                timestamp = p[0],
                ip = p[1],
                file = p[2],
                size = long.TryParse(p[3], out var sz) ? sz : 0,
                originalName = p[4],
                userAgent = p[5],
                exists = File.Exists(Path.Combine(dir, p[2])),
            });
        }
    }
    items.Reverse();   // newest first
    return Results.Ok(new { count = items.Count, items });
}).RequireAuthorization();

app.MapGet("/api/admin/resumes/file/{name}", (string name, IWebHostEnvironment env) =>
{
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^\d{8}-\d{6}-[a-f0-9]{32}\.pdf$"))
        return Results.NotFound();
    var full = Path.Combine(env.ContentRootPath, "App_Data", "resumes", name);
    if (!File.Exists(full)) return Results.NotFound();
    return Results.File(full, "application/pdf", name);
}).RequireAuthorization();

app.MapGet("/api/admin/resumes/download-all", (IWebHostEnvironment env) =>
{
    var dir = Path.Combine(env.ContentRootPath, "App_Data", "resumes");
    if (!Directory.Exists(dir)) return Results.NotFound();
    var pdfs = Directory.GetFiles(dir, "*.pdf");
    var log = Path.Combine(dir, "applications.log");
    if (pdfs.Length == 0 && !File.Exists(log)) return Results.NotFound();

    var ms = new MemoryStream();
    using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
    {
        void AddEntry(string sourcePath, string entryName)
        {
            var entry = zip.CreateEntry(entryName, System.IO.Compression.CompressionLevel.Optimal);
            using var es = entry.Open();
            using var fs = File.OpenRead(sourcePath);
            fs.CopyTo(es);
        }
        foreach (var f in pdfs)
            AddEntry(f, "resumes/" + Path.GetFileName(f));
        if (File.Exists(log))
            AddEntry(log, "applications.log");
    }
    ms.Position = 0;
    return Results.File(ms, "application/zip", $"corporatespeak-resumes-{DateTime.UtcNow:yyyyMMdd-HHmmss}.zip");
}).RequireAuthorization();

app.MapPost("/api/admin/resumes/clear", (IWebHostEnvironment env) =>
{
    var dir = Path.Combine(env.ContentRootPath, "App_Data", "resumes");
    var removed = 0;
    if (Directory.Exists(dir))
    {
        foreach (var f in Directory.GetFiles(dir, "*.pdf")) { File.Delete(f); removed++; }
        var log = Path.Combine(dir, "applications.log");
        if (File.Exists(log)) File.Delete(log);
    }
    return Results.Ok(new { ok = true, removed });
}).RequireAuthorization();

// ==== Subdomains Suite pages, SignalR hub, and APIs ===========================

string GetPublicBaseUrl(HttpContext ctx)
{
    var configured = app.Configuration["PublicBaseUrl"];
    if (!string.IsNullOrWhiteSpace(configured) && !ctx.Request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) && ctx.Request.Host.Host != "127.0.0.1")
        return configured.TrimEnd('/');
    return $"{ctx.Request.Scheme}://{ctx.Request.Host}";
}

IResult ServeSubdomainPage(string fileName)
{
    var path = Path.Combine(app.Environment.WebRootPath, fileName);
    if (!File.Exists(path)) return Results.NotFound();
    return Results.File(path, "text/html; charset=utf-8");
}

app.MapMethods("/", ["GET", "HEAD"], () => ServeSubdomainPage("index.html"));
app.MapGet("/hq", () => ServeSubdomainPage("hq.html"));
app.MapGet("/faas", () => ServeSubdomainPage("faas.html"));
app.MapGet("/friday", () => ServeSubdomainPage("faas.html"));
app.MapGet("/faas/unsubscribe/{token}", () => ServeSubdomainPage("unsubscribed.html"));
app.MapGet("/status", () => ServeSubdomainPage("status.html"));
app.MapGet("/enterprise", () => ServeSubdomainPage("enterprise.html"));
app.MapGet("/reject", () => ServeSubdomainPage("reject.html"));
app.MapGet("/sync", () => ServeSubdomainPage("sync.html"));
app.MapGet("/hold", () => ServeSubdomainPage("hold.html"));
app.MapGet("/docs", () => ServeSubdomainPage("docs.html"));
app.MapGet("/nothing", () => ServeSubdomainPage("nothing.html"));
app.MapGet("/greg", () => ServeSubdomainPage("greg.html"));
app.MapGet("/links", () => ServeSubdomainPage("links.html"));

// Random Roulette redirect: randomly picks a real tool OR a random user localhost:<1..65535> port!
app.MapGet("/random", () =>
{
    if (Random.Shared.NextDouble() < 0.35)
    {
        var port = Random.Shared.NextDouble() < 0.25 ? 3000 : Random.Shared.Next(1, 65536);
        string[] localPaths = ["/", "/synergy", "/admin", "/api/v1/nothing", "/payroll", "/graphql", "/dashboard", "/audit"];
        var localPath = localPaths[Random.Shared.Next(localPaths.Length)];
        return Results.Redirect($"http://localhost:{port}{localPath}");
    }

    string[] internalRoutes =
    [
        "/", "/hq", "/links", "/faas", "/greg", "/nothing", "/status", "/enterprise", "/reject",
        "/sync", "/hold", "/docs", "/email", "/jiraautomation", "/accomplishment", "/oracle",
        "/agenda", "/uncode", "/meeting", "/slogan", "/mfc", "/broadcast", "/translate", "/chart",
        "/donate", "/cancel", "/consent", "/values", "/glossary", "/orgchart", "/careers", "/contact"
    ];
    return Results.Redirect(internalRoutes[Random.Shared.Next(internalRoutes.Length)]);
});

// Direct path aliases for Nothing API (so v1/v2 also work locally without Host header spoofing)
app.Map("/api/v1/nothing/{**rest}", async (HttpContext ctx) =>
{
    await Task.Delay(137, ctx.RequestAborted);
    await NothingApiEndpoints.ExecuteNothingEndpointAsync(ctx, isV1: true);
});
app.Map("/api/v2/nothing/{**rest}", async (HttpContext ctx) =>
{
    await Task.Delay(137, ctx.RequestAborted);
    await NothingApiEndpoints.ExecuteNothingEndpointAsync(ctx, isV1: false);
});

app.MapHub<SynergyHub>("/hubs/synergy");

app.MapGet("/api/overview", (CorporateSuiteService suite, FridayEngine faas) =>
    Results.Ok(suite.GetSuiteOverview(faas)));

// Friday as a Service (FaaS) API
app.MapGet("/api/faas/status", (string? tz, FridayEngine faas) =>
{
    var (isFriday, localNow, dayName, hoursUntil, localDate) = FridayEngine.EvaluateFriday(tz);
    var (activeSubs, totalNonFri, totalFri, queuedUnsubs) = faas.GetStats();
    return Results.Ok(new
    {
        isFriday,
        dayOfWeek = dayName,
        localDate,
        localTime = localNow.ToString("O"),
        timeZone = string.IsNullOrWhiteSpace(tz) ? "America/Los_Angeles" : tz,
        hoursUntilFriday = hoursUntil,
        activeSubscriptions = activeSubs,
        totalNonFridaySpamSent = totalNonFri,
        totalFridayAlertsSent = totalFri,
        unsubscribesTrappedUntilFriday = queuedUnsubs
    });
});

app.MapGet("/api/faas/subscriptions", (FridayEngine faas) =>
{
    var subs = faas.ListRecentSubscriptions(20).Select(s => new
    {
        s.Id,
        url = s.InboxId is not null ? $"(Built-in Live Inbox #{s.InboxId})" : MaskUrl(s.Url),
        s.Format,
        s.TimeZoneId,
        s.IntervalSeconds,
        s.Persona,
        s.InboxId,
        s.IsActive,
        s.PauseReason,
        unsubscribePending = !string.IsNullOrWhiteSpace(s.UnsubscribeRequestedAtUtc),
        s.UnsubscribeRequestedAtUtc,
        s.CreatedAtUtc,
        s.LastSentUtc,
        s.NonFridayCount,
        s.FridayCount,
        s.ConsecutiveFailures,
        demoUnsubscribeToken = s.InboxId is not null ? s.UnsubscribeToken : null
    });
    return Results.Ok(subs);
});

app.MapPost("/api/faas/subscriptions", async (FaasCreateRequest req, HttpContext ctx, FridayEngine faas) =>
{
    var baseUrl = GetPublicBaseUrl(ctx);
    var (sub, error) = await faas.CreateSubscriptionAsync(req, baseUrl);
    if (error is not null || sub is null)
        return Results.BadRequest(new { error = error ?? "Could not register webhook." });

    return Results.Created($"/api/faas/subscriptions/{sub.Id}", new
    {
        sub.Id,
        sub.Url,
        sub.Format,
        sub.TimeZoneId,
        sub.IntervalSeconds,
        sub.Persona,
        sub.InboxId,
        sub.IsActive,
        sub.NonFridayCount,
        sub.FridayCount,
        unsubscribeUrl = $"{baseUrl}/faas/unsubscribe/{sub.UnsubscribeToken}",
        unsubscribeToken = sub.UnsubscribeToken,
        unsubscribePolicy = "Unsubscribes are processed exclusively on Fridays."
    });
});

app.MapGet("/api/faas/deliveries", (string? inboxId, FridayEngine faas) =>
    Results.Ok(faas.ListDeliveries(inboxId, 40)));

app.MapGet("/api/faas/inbox/{inboxId}", (string inboxId, FridayEngine faas) =>
    Results.Ok(faas.ListDeliveries(inboxId, 40)));

app.MapPost("/api/faas/subscriptions/{id}/ping", async (string id, bool? simulateFriday, HttpContext ctx, FridayEngine faas) =>
{
    var sub = faas.GetById(id);
    if (sub is null) return Results.NotFound(new { error = "Subscription not found." });
    var delivery = await faas.DispatchSingleAsync(sub, GetPublicBaseUrl(ctx), simulateFriday == true);
    return Results.Ok(delivery);
});

app.MapPost("/api/faas/unsubscribe/{token}", (string token, bool? force, FridayEngine faas) =>
{
    var res = faas.RequestUnsubscribe(token, forceEmergencyKill: force == true);
    if (!res.Found)
        return Results.NotFound(new { status = res.Status, message = res.Message, ticketId = res.TicketId });

    var body = new
    {
        status = res.Status,
        processedImmediately = res.ProcessedImmediately,
        ticketId = res.TicketId,
        dayOfWeek = res.DayName,
        hoursUntilFriday = res.HoursUntilFriday,
        message = res.Message
    };

    return res.ProcessedImmediately
        ? Results.Ok(body)
        : Results.Accepted(value: body);
});

app.MapGet("/api/faas/unsubscribe/{token}/info", (string token, FridayEngine faas) =>
{
    var sub = faas.GetByUnsubscribeToken(token);
    if (sub is null) return Results.NotFound(new { error = "Unsubscribe token not found." });
    var (isFriday, _, dayName, hoursUntil, _) = FridayEngine.EvaluateFriday(sub.TimeZoneId);
    return Results.Ok(new
    {
        sub.Id,
        sub.TimeZoneId,
        sub.IsActive,
        sub.PauseReason,
        unsubscribePending = !string.IsNullOrWhiteSpace(sub.UnsubscribeRequestedAtUtc),
        sub.UnsubscribeRequestedAtUtc,
        sub.NonFridayCount,
        isFriday,
        dayOfWeek = dayName,
        hoursUntilFriday = hoursUntil
    });
});

app.MapPost("/api/faas/tick", async (HttpContext ctx, FridayEngine faas, IConfiguration config) =>
{
    var requiredSecret = config["TickSecret"];
    if (!string.IsNullOrWhiteSpace(requiredSecret))
    {
        var provided = ctx.Request.Headers["X-Tick-Secret"].ToString();
        if (string.IsNullOrEmpty(provided)) provided = ctx.Request.Query["secret"].ToString();
        if (!string.Equals(provided, requiredSecret, StringComparison.Ordinal))
            return Results.Unauthorized();
    }

    var count = await faas.ProcessDueSubscriptionsAsync(GetPublicBaseUrl(ctx), ctx.RequestAborted);
    return Results.Ok(new { tickedAtUtc = DateTimeOffset.UtcNow, dispatched = count });
});

// Status Page for Nothing API
app.MapGet("/api/status", (NothingMonitorService monitor) =>
{
    var components = monitor.GetComponentStatuses();
    var allOk = components.All(c => c.Status == "Operational");
    return Results.Ok(new
    {
        overallStatus = allOk ? "All Systems Delivering Nothing" : "Partial Content Leakage Detected",
        overallHealthy = allOk,
        checkedAtUtc = DateTimeOffset.UtcNow,
        components,
        incidents = new[]
        {
            new
            {
                id = "INC-2026-1214",
                severity = "SEV-1 (CRITICAL VALUE LEAK)",
                date = "Dec 14, 2026",
                title = "nothingapi.corporationspeak.com inadvertently returned 1 trailing space (0x20)",
                status = "Resolved — Byte Incinerated",
                duration = "4 minutes, 12 seconds",
                rootCause = "A junior engineer accidentally introduced meaningful output during a Q4 refactor. Our automated Zero-Value Firewall flagged the rogue 0x20 whitespace byte, quarantined the App Pool, and purged the byte back into /dev/null.",
                actionItems = new[]
                {
                    "Added strict Content-Length == 0 assertion to CI/CD pipeline",
                    "Scheduled 3 mandatory 90-minute alignment syncs that could have been emails",
                    "Downgraded X-Synergy-Level from 0.001 back to 0"
                }
            },
            new
            {
                id = "INC-2026-1129",
                severity = "SEV-2 (PREMATURE OFFBOARDING)",
                date = "Nov 29, 2026",
                title = "Subscriber attempted to unsubscribe on a Tuesday",
                status = "Mitigated — Policy §4.2 Enforced",
                duration = "0 seconds (Blocked)",
                rootCause = "An external stakeholder clicked 'Unsubscribe' 74 hours prior to Friday. The Friday-Only Offboarding Gate rejected the request with HTTP 202 Accepted and escalated non-Friday reminder frequency by 0%.",
                actionItems = new[]
                {
                    "Sent 114 follow-up webhooks reassuring the user it was still Tuesday",
                    "Updated FAQ to clarify that Fridays occur approximately once per week"
                }
            },
            new
            {
                id = "INC-2026-1003",
                severity = "SEV-3 (UNSYNERGISTIC TRAFFIC)",
                date = "Oct 03, 2026",
                title = "Elevated volume of HTTP 600 Unsynergistic responses on root endpoint",
                status = "Working As Designed",
                duration = "Ongoing since launch",
                rootCause = "Clients persisted in calling GET / instead of /api/v1/nothing or /api/v2/nothing. Legal advised continuing to emit HTTP 600 Unsynergistic indefinitely.",
                actionItems = new[]
                {
                    "Circle back after talking to legal",
                    "Keep Deprecation: true and Sunset: eventually headers active forever"
                }
            }
        }
    });
});

app.MapPost("/api/status/probe", async (NothingMonitorService monitor, CancellationToken ct) =>
{
    await monitor.RunProbeCycleAsync(ct);
    return Results.Ok(new { probedAtUtc = DateTimeOffset.UtcNow, components = monitor.GetComponentStatuses() });
});

// Docs Live Raw-HTTP Playground
app.MapPost("/api/docs/probe", async (DocsProbeRequest req, NothingMonitorService monitor, CancellationToken ct) =>
{
    var result = await monitor.ProbeRawHttpAsync(
        req.Host ?? "nothingapi.corporationspeak.com",
        80,
        req.Path ?? "/api/v1/nothing",
        req.Method ?? "GET",
        "any",
        ct);
    return Results.Ok(result);
});

// Enterprise Licensing API
app.MapPost("/api/enterprise/license", (LicenseMintRequest req, CorporateSuiteService suite) =>
    Results.Ok(suite.MintLicense(req)));

app.MapPost("/api/enterprise/verify", (LicenseVerifyRequest req, CorporateSuiteService suite) =>
{
    var verified = suite.VerifyAndActivateLicense(req.LicenseKey);
    return verified is null
        ? Results.NotFound(new { valid = false, error = "License key not found in our SOC 2 imaginary ledger." })
        : Results.Ok(verified);
});

// Instant Rejection Careers API (careers.corporationspeak.com & /reject)
app.MapGet("/api/careers/stats", (CorporateSuiteService suite) =>
    Results.Ok(new { totalDreamsCrushed = suite.GetRejectionCount() }));

app.MapPost("/api/careers/apply", async (CareerApplyRequest req, CorporateSuiteService suite) =>
    Results.Ok(await suite.SubmitAndRejectApplicationAsync(req)));

// Synergy Board REST fallback
app.MapGet("/api/synergy/snapshot", (SynergyStore store) => Results.Ok(store.GetSnapshot()));

app.MapPost("/api/synergy/click", async (SynergyClickRequest req, SynergyStore store, IHubContext<SynergyHub> hub) =>
{
    var item = store.RecordClick(req.PhraseKey ?? "", req.DisplayName);
    if (item is null) return Results.BadRequest(new { error = "Unrecognized corporate buzzword." });
    var snapshot = store.GetSnapshot();
    await hub.Clients.All.SendAsync("SynergyUpdate", new { latest = item, snapshot });
    return Results.Ok(new { latest = item, snapshot });
});

// Infinite Hold Queue API
app.MapPost("/api/hold/join", (HoldJoinRequest req, CorporateSuiteService suite) =>
    Results.Ok(suite.JoinHoldQueue(req)));

app.MapGet("/api/hold/{ticketId}", (string ticketId, CorporateSuiteService suite) =>
{
    var state = suite.PollHoldQueue(ticketId);
    return state is null ? Results.NotFound(new { error = "Hold ticket expired into the void." }) : Results.Ok(state);
});

app.MapGet("/api/hold/invite.ics", (string? name) =>
{
    var ics = CorporateSuiteService.BuildEmptyMeetingIcs(name);
    return Results.File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", "alignment-on-nothing.ics");
});

// ---- Broken links: any unmatched route becomes a 400 "standard protocol breach" ----
// Serves the breach page (with the $500 server-recovery-fee modal) at HTTP 400.
async Task WriteBreachAsync(HttpContext ctx)
{
    ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
    // API callers get JSON; everyone else gets the breach page.
    if (ctx.Request.Path.StartsWithSegments("/api"))
    {
        ctx.Response.ContentType = "application/json; charset=utf-8";
        await ctx.Response.WriteAsync("{\"error\":\"Biological nuisance has breached standard protocol. A $500 server recovery fee will now be processed.\"}");
        return;
    }
    var path = Path.Combine(app.Environment.ContentRootPath, "AppPages", "breach.html");
    ctx.Response.ContentType = "text/html; charset=utf-8";
    if (File.Exists(path)) await ctx.Response.WriteAsync(await File.ReadAllTextAsync(path));
    else await ctx.Response.WriteAsync("<h1>400 — Standard protocol breach.</h1>");
}

app.Run();

static string MaskUrl(string url)
{
    if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return "https://***";
    var pathPreview = u.AbsolutePath.Length > 18 ? u.AbsolutePath[..18] + "…" : u.AbsolutePath;
    return $"{u.Scheme}://{u.Host}{pathPreview}";
}

public sealed record DocsProbeRequest(string? Host, string? Path, string? Method);
public sealed record SynergyClickRequest(string? PhraseKey, string? DisplayName);
