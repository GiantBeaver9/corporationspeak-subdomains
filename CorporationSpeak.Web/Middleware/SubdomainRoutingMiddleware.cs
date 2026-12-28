using System.Globalization;

namespace CorporateSpeak.Middleware;

public sealed class SubdomainAndCorporateHeadersMiddleware
{
    private readonly RequestDelegate _next;

    // Maps every subdomain of corporationspeak.com to its canonical path on the unified app.
    // Visiting https://<sub >.corporationspeak.com/ transparently rewrites "/" to the target route
    // while keeping /api, /hubs, /css, /js, and all static assets working on every host.
    private static readonly Dictionary<string, string> SubdomainMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // Subdomains Suite
        ["hq"] = "/hq",
        ["subdomains"] = "/hq",
        ["greg"] = "/greg",
        ["rock"] = "/greg",
        ["nothing"] = "/nothing",
        ["faas"] = "/faas",
        ["friday"] = "/faas",
        ["status"] = "/status",
        ["enterprise"] = "/enterprise",
        ["careers"] = "/reject",
        ["jobs"] = "/reject",
        ["reject"] = "/reject",
        ["sync"] = "/sync",
        ["synergy"] = "/sync",
        ["hold"] = "/hold",
        ["support"] = "/hold",
        ["docs"] = "/docs",
        ["links"] = "/links",
        ["portal"] = "/links",
        ["intranet"] = "/links",
        ["directory"] = "/links",
        ["random"] = "/random",

        // Classic CorporationSpeak Suite (all ~21 tools also reachable as dedicated subdomains)
        ["email"] = "/email",
        ["jira"] = "/jiraautomation",
        ["jiraautomation"] = "/jiraautomation",
        ["agile"] = "/jiraautomation",
        ["flex"] = "/accomplishment",
        ["accomplishment"] = "/accomplishment",
        ["oracle"] = "/oracle",
        ["agenda"] = "/agenda",
        ["uncode"] = "/uncode",
        ["meeting"] = "/meeting",
        ["slogan"] = "/slogan",
        ["slogans"] = "/slogan",
        ["mfc"] = "/mfc",
        ["fun"] = "/mfc",
        ["broadcast"] = "/broadcast",
        ["translate"] = "/translate",
        ["translator"] = "/translate",
        ["chart"] = "/chart",
        ["dashboard"] = "/chart",
        ["donate"] = "/donate",
        ["invest"] = "/donate",
        ["cancel"] = "/cancel",
        ["consent"] = "/consent",
        ["values"] = "/values",
        ["glossary"] = "/glossary",
        ["orgchart"] = "/orgchart",
        ["contact"] = "/contact",
        ["admin"] = "/admin"
    };

    public SubdomainAndCorporateHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Always stamp signature CorporationSpeak headers on every response
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["Server"] = "CorporationSpeak/0.0.0 (MiddleManagement)";
            headers["X-Correlation-Id"] = Guid.NewGuid().ToString();
            headers["X-Request-Id"] = Guid.NewGuid().ToString();
            headers["X-Trace-Id"] = Guid.NewGuid().ToString();
            headers["X-Synergy-Level"] = "0";
            headers["X-Action-Items-Completed"] = "0";
            headers["X-Circle-Back"] = "eventually";
            headers["X-Story-Points"] = (Random.Shared.NextDouble() * 21.0 + 0.5).ToString("0.000", CultureInfo.InvariantCulture);
            headers["X-Is-Friday-Utc"] = (DateTimeOffset.UtcNow.DayOfWeek == DayOfWeek.Friday).ToString().ToLowerInvariant();
            return Task.CompletedTask;
        });

        var host = context.Request.Host.Host;
        var path = context.Request.Path.Value ?? "/";

        if (path == "/" || path == "/index.html")
        {
            var firstDot = host.IndexOf('.');
            if (firstDot > 0)
            {
                var sub = host[..firstDot];
                if (SubdomainMap.TryGetValue(sub, out var targetPath))
                {
                    context.Request.Path = targetPath;
                }
            }
        }

        await _next(context);
    }
}
