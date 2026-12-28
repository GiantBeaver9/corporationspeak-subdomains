using System.Globalization;

namespace CorporationSpeak.Web.Middleware;

public sealed class SubdomainAndCorporateHeadersMiddleware
{
    private readonly RequestDelegate _next;

    private static readonly Dictionary<string, string> SubdomainMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["faas"] = "/faas",
        ["friday"] = "/faas",
        ["status"] = "/status",
        ["enterprise"] = "/enterprise",
        ["careers"] = "/careers",
        ["jobs"] = "/careers",
        ["sync"] = "/sync",
        ["synergy"] = "/sync",
        ["hold"] = "/hold",
        ["support"] = "/hold",
        ["docs"] = "/docs",
        ["nothing"] = "/nothing",
        ["greg"] = "/greg"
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

        // Subdomain routing: when visiting https://faas.corporationspeak.com/ (root path),
        // transparently rewrite "/" to "/faas" while keeping /api, /hubs, /css, /js working everywhere.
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
