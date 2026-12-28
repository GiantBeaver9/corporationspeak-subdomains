using System.Text;
using CorporationSpeak.Web.Data;
using CorporationSpeak.Web.Hubs;
using CorporationSpeak.Web.Middleware;
using CorporationSpeak.Web.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<AppDb>();
builder.Services.AddSingleton<FridayEngine>();
builder.Services.AddSingleton<NothingMonitorService>();
builder.Services.AddSingleton<CorporateSuiteService>();
builder.Services.AddSingleton<SynergyStore>();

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

builder.Services.AddHostedService<FridaySpamHostedService>();
builder.Services.AddHostedService<NothingMonitorHostedService>();

builder.Services.AddSignalR();

builder.Services.AddHttpClient("FaasWebhook", client =>
{
    client.Timeout = TimeSpan.FromSeconds(6);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("CorporationSpeak-FaaS/1.0 (+http://faas.corporationspeak.com)");
});

var app = builder.Build();

// Initialize SQLite schema in App_Data
app.Services.GetRequiredService<AppDb>().Initialize();

// Dedicated pipeline for nothingapi.corporationspeak.com (204 on v1, 100+RST on v2, /help, 600 everywhere else)
app.MapWhen(NothingApiEndpoints.IsNothingApiHost, nothingApp =>
{
    nothingApp.UseMiddleware<NothingCorrelationIdMiddleware>();
    nothingApp.UseMiddleware<SynergyEnrichmentMiddleware>();
    nothingApp.UseMiddleware<EnterpriseDelayMiddleware>();
    nothingApp.Run(NothingApiEndpoints.HandleNothingApiRequestAsync);
});

app.UseMiddleware<SubdomainAndCorporateHeadersMiddleware>();
app.UseStaticFiles();
app.UseRouting();

string GetPublicBaseUrl(HttpContext ctx)
{
    var configured = app.Configuration["PublicBaseUrl"];
    if (!string.IsNullOrWhiteSpace(configured) && !ctx.Request.Host.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) && ctx.Request.Host.Host != "127.0.0.1")
        return configured.TrimEnd('/');
    return $"{ctx.Request.Scheme}://{ctx.Request.Host}";
}

IResult ServePage(string fileName)
{
    var path = Path.Combine(app.Environment.WebRootPath, fileName);
    if (!File.Exists(path)) return Results.NotFound();
    return Results.File(path, "text/html; charset=utf-8");
}

// ─── HTML PAGE ROUTES ──────────────────────────────────────────────────
app.MapGet("/", () => ServePage("index.html"));
app.MapGet("/faas", () => ServePage("faas.html"));
app.MapGet("/friday", () => ServePage("faas.html"));
app.MapGet("/faas/unsubscribe/{token}", () => ServePage("unsubscribed.html"));
app.MapGet("/status", () => ServePage("status.html"));
app.MapGet("/enterprise", () => ServePage("enterprise.html"));
app.MapGet("/careers", () => ServePage("careers.html"));
app.MapGet("/sync", () => ServePage("sync.html"));
app.MapGet("/hold", () => ServePage("hold.html"));
app.MapGet("/docs", () => ServePage("docs.html"));
app.MapGet("/nothing", () => ServePage("nothing.html"));
app.MapGet("/greg", () => ServePage("greg.html"));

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

// ─── SIGNALR HUB ───────────────────────────────────────────────────────
app.MapHub<SynergyHub>("/hubs/synergy");

// ─── HQ OVERVIEW API ───────────────────────────────────────────────────
app.MapGet("/api/overview", (CorporateSuiteService suite, FridayEngine faas) =>
    Results.Ok(suite.GetSuiteOverview(faas)));

// ─── FRIDAY AS A SERVICE (FaaS) API ────────────────────────────────────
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
        // Expose unsubscribe token ONLY for built-in sandbox demos so anyone can test Friday-only unsubscribe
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

    // 202 Accepted when queued until Friday; 200 OK when actually unsubscribed on Friday (or override)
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

// ─── STATUS PAGE FOR NOTHING API ───────────────────────────────────────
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

// ─── DOCS LIVE RAW-HTTP PLAYGROUND ─────────────────────────────────────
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

// ─── ENTERPRISE LICENSING API ──────────────────────────────────────────
app.MapPost("/api/enterprise/license", (LicenseMintRequest req, CorporateSuiteService suite) =>
    Results.Ok(suite.MintLicense(req)));

app.MapPost("/api/enterprise/verify", (LicenseVerifyRequest req, CorporateSuiteService suite) =>
{
    var verified = suite.VerifyAndActivateLicense(req.LicenseKey);
    return verified is null
        ? Results.NotFound(new { valid = false, error = "License key not found in our SOC 2 imaginary ledger." })
        : Results.Ok(verified);
});

// ─── CAREERS INSTANT REJECTION API ─────────────────────────────────────
app.MapGet("/api/careers/stats", (CorporateSuiteService suite) =>
    Results.Ok(new { totalDreamsCrushed = suite.GetRejectionCount() }));

app.MapPost("/api/careers/apply", async (CareerApplyRequest req, CorporateSuiteService suite) =>
    Results.Ok(await suite.SubmitAndRejectApplicationAsync(req)));

// ─── SYNERGY BOARD REST FALLBACK ───────────────────────────────────────
app.MapGet("/api/synergy/snapshot", (SynergyStore store) => Results.Ok(store.GetSnapshot()));

app.MapPost("/api/synergy/click", async (SynergyClickRequest req, SynergyStore store, IHubContext<SynergyHub> hub) =>
{
    var item = store.RecordClick(req.PhraseKey ?? "", req.DisplayName);
    if (item is null) return Results.BadRequest(new { error = "Unrecognized corporate buzzword." });
    var snapshot = store.GetSnapshot();
    await hub.Clients.All.SendAsync("SynergyUpdate", new { latest = item, snapshot });
    return Results.Ok(new { latest = item, snapshot });
});

// ─── INFINITE HOLD QUEUE API ───────────────────────────────────────────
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

// ─── HTTP 600 UNSYNERGISTIC FALLBACK FOR UNKNOWN /api/* ROUTES ─────────
app.Map("/api/{**rest}", async (HttpContext ctx) =>
{
    ctx.Response.StatusCode = 600;
    var reasonFeature = ctx.Features.Get<IHttpResponseFeature>();
    if (reasonFeature is not null) reasonFeature.ReasonPhrase = "Unsynergistic";
    ctx.Response.ContentType = "application/json; charset=utf-8";
    await ctx.Response.WriteAsync(
        """{"error":"unsynergistic","status":600,"detail":"This endpoint does not align with Q4 deliverables. Let's circle back after we talk to legal."}""");
});

app.Run();

static string MaskUrl(string url)
{
    if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return "https://***";
    var pathPreview = u.AbsolutePath.Length > 18 ? u.AbsolutePath[..18] + "…" : u.AbsolutePath;
    return $"{u.Scheme}://{u.Host}{pathPreview}";
}

public sealed record DocsProbeRequest(string? Host, string? Path, string? Method);
public sealed record SynergyClickRequest(string? PhraseKey, string? DisplayName);
