using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace CorporationSpeak.Web.Services;

// =====================================================================
// nothingapi.corporationspeak.com — Nothing as a Service (Enterprise Edition)
// Merged intact from nothingapi-corporationspeak so a single ASP.NET Core
// deployment can serve nothingapi.corporationspeak.com alongside all
// other CorporationSpeak subdomains.
// =====================================================================

public sealed class NothingOptions
{
    public int SynergyLevel { get; set; }
    public int ActionItemsCompleted { get; set; }
    public string FinalResponseEta { get; set; } = "never";
    public string CircleBack { get; set; } = "eventually";
    public int EnterpriseDelayMilliseconds { get; set; } = 137;
}

public sealed record NothingRequest(string Method, string Path, string? ApiVersion, bool HasAuthorization);

public sealed record NothingResult(int StatusCode, IReadOnlyDictionary<string, string> Headers);

public interface INothingRepository
{
    Task SaveNothingAsync(NothingRequest request, CancellationToken ct = default);
}

public sealed class NothingRepository : INothingRepository
{
    // In-memory store of nothing. Thread-safe. Scalable. Pointless.
    private readonly List<NothingRequest> _nothing = [];
    private readonly object _lock = new();

    public Task SaveNothingAsync(NothingRequest request, CancellationToken ct = default)
    {
        lock (_lock)
        {
            _nothing.Add(request);
            if (_nothing.Count > 1000) _nothing.Clear(); // retention policy: forget everything
        }
        return Task.CompletedTask;
    }
}

public interface INothingFactory
{
    INothingService CreateService();
}

public sealed class NothingFactory(IServiceProvider services) : INothingFactory
{
    public INothingService CreateService() => services.GetRequiredService<INothingService>();
}

public sealed class AbstractNothingProviderManagerFactory(IServiceProvider services)
{
    public NothingProviderManager CreateProviderManager() => new(services);
}

public sealed class NothingProviderManager(IServiceProvider services)
{
    public INothingService CreateService() =>
        services.GetRequiredService<INothingFactory>().CreateService();
}

public interface INothingService
{
    Task<NothingResult> GetNothingAsync(NothingRequest request, CancellationToken ct = default);
}

public sealed class NothingService(
    INothingRepository repository,
    IOptions<NothingOptions> options,
    ILogger<NothingService> logger) : INothingService
{
    public async Task<NothingResult> GetNothingAsync(NothingRequest request, CancellationToken ct = default)
    {
        NothingOptions opts = options.Value;

        logger.LogInformation(
            "Processing {Method} {Path} through the synergy pipeline. Outcome: nothing.",
            request.Method, request.Path);

        await repository.SaveNothingAsync(request, ct);

        // Serialize the nothing to JSON, then discard it. For observability.
        string discarded = JsonSerializer.Serialize(new
        {
            nothing = (object?)null,
            synergy = opts.SynergyLevel,
            roadmap = "deferred",
        });
        _ = discarded.Length;

        // Compute story points. Three decimal places. Never Fibonacci.
        double storyPoints = Math.Round(Random.Shared.NextDouble() * 20, 3);

        var headers = new Dictionary<string, string>
        {
            ["X-Nothing-As-A-Service"] = "true",
            ["X-Final-Response"] = request.Path.Contains("/v1/", StringComparison.OrdinalIgnoreCase)
                ? "this is it. there is no body."
                : opts.FinalResponseEta,
            ["X-Synergy-Level"] = opts.SynergyLevel.ToString(),
            ["X-Action-Items-Completed"] = opts.ActionItemsCompleted.ToString(),
            ["X-Circle-Back"] = opts.CircleBack,
            ["X-Story-Points"] = storyPoints.ToString("F3"),
            ["X-Api-Version"] = request.ApiVersion ?? "unspecified (still nothing)",
            ["X-Auth-Status"] = request.HasAuthorization
                ? "credentials received and respectfully ignored"
                : "no credentials, same nothing",
            ["Access-Control-Allow-Origin"] = "*",
            ["Access-Control-Allow-Methods"] = "GET, POST, PUT, PATCH, DELETE, OPTIONS, SYNERGIZE",
            ["Cache-Control"] = "no-store, no-cache, must-revalidate, nothing",
            ["Deprecation"] = "true",
            ["Sunset"] = "eventually",
            ["Link"] = "</api/v2/nothing>; rel=\"successor-version\", </api/v1/nothing>; rel=\"predecessor-version\"",
            ["Server"] = "CorporationSpeak/0.0.0 (MiddleManagement)",
        };

        int statusCode = request.Path.StartsWith("/api/v1/nothing", StringComparison.OrdinalIgnoreCase)
            ? 204   // v1: No Content. The 200-series nothing.
            : 100;  // v2: Continue. Interim. A lie.
        return new NothingResult(StatusCode: statusCode, Headers: headers);
    }
}

public sealed class NothingCorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        ctx.Response.Headers["X-Correlation-Id"] = Guid.NewGuid().ToString();
        ctx.Response.Headers["X-Request-Id"] = Guid.NewGuid().ToString();
        ctx.Response.Headers["X-Trace-Id"] = Guid.NewGuid().ToString();
        await next(ctx);
    }
}

public sealed class SynergyEnrichmentMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        ctx.Items["SynergyEnriched"] = true;
        ctx.Items["AlignmentChecked"] = false;
        ctx.Items["StakeholdersConsulted"] = 0;
        await next(ctx);
    }
}

public sealed class EnterpriseDelayMiddleware(RequestDelegate next, IOptions<NothingOptions> options)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        // The nothing must not arrive too quickly. That would look unenterprise.
        await Task.Delay(options.Value.EnterpriseDelayMilliseconds, ctx.RequestAborted);
        await next(ctx);
    }
}

public static class NothingApiEndpoints
{
    private const string HelpText = """
        Oh. You found /help. Congratulations on reading the one page
        that explains the two endpoints. Let's take this slowly.

        Like any competent developer, one would call:

            HTTPS://nothingapi.corporationspeak.com/api/v1/nothing

        That returns 204 No Content. Which is to say, nothing, but
        politely, and with a final response, because v1 was raised
        properly. Any method works. Any subpath works. Your headers,
        your body, your authentication, your feelings: all received,
        all respectfully ignored. We hope that clears things up.

        For those who prefer their nothing with a little more drama,
        there is v2:

            HTTPS://nothingapi.corporationspeak.com/api/v2/nothing

        That returns 100 Continue and then terminates the connection.
        100 Continue is an interim response. It promises a final
        response is coming. It is not coming. If your client hangs,
        crashes, or files a support ticket, that is the API working
        as designed. Perhaps handle it. Competent developers do.

        Everything else, and we cannot stress this enough, returns:

            600 Unsynergistic

        Yes, 600. No, it is not in the RFC. Yes, we invented a new
        class of HTTP status codes. Your request did not align with
        the roadmap, so we circled back on your behalf.

        A few final notes, since apparently these are needed:

        - HTTPS:// is supported, in any capitalization, because URL
          schemes are case-insensitive, a fact we mention only because
          someone was going to ask. Loudly, apparently.
        - There is no authentication. There is nothing to protect.
        - There is no rate limit. The nothing scales.
        - There is no SLA. The nothing is always available.
        - There are no other endpoints. There is no /api/v3. Do not
          ask about /api/v3. It is on the roadmap, which is deferred.
        - If you are reading this in production, per our last email,
          this page was always here.

        We trust this has been helpful. It has not been, but we trust
        it anyway. That's synergy.
        """;

    public static bool IsNothingApiHost(HttpContext ctx)
    {
        var host = ctx.Request.Host.Host;
        var firstDot = host.IndexOf('.');
        return firstDot > 0 && host[..firstDot].Equals("nothingapi", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Matches(string path, string endpoint) =>
        path.Equals(endpoint, StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(endpoint + "/", StringComparison.OrdinalIgnoreCase);

    public static async Task HandleNothingApiRequestAsync(HttpContext ctx)
    {
        string path = ctx.Request.Path.Value ?? "/";

        bool isV1 = Matches(path, "/api/v1/nothing");
        bool isV2 = Matches(path, "/api/v2/nothing");
        bool isHelp = Matches(path, "/help");

        if (isHelp)
        {
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = "text/plain; charset=utf-8";
            ctx.Response.Headers["X-Nothing-As-A-Service"] = "true";
            ctx.Response.Headers["X-Helpfulness"] = "performative";
            await ctx.Response.WriteAsync(HelpText);
            return;
        }

        if (!isV1 && !isV2)
        {
            // 600 Unsynergistic. Not in the RFC. In the roadmap.
            ctx.Response.StatusCode = 600;
            var feature = ctx.Features.Get<IHttpResponseFeature>();
            if (feature is not null) feature.ReasonPhrase = "Unsynergistic";
            ctx.Response.Headers["X-Nothing-As-A-Service"] = "true";
            ctx.Response.Headers["X-Synergy-Level"] = "0";
            ctx.Response.Headers["X-Circle-Back"] = "eventually";
            await ctx.Response.WriteAsJsonAsync(new
            {
                error = "unsynergistic",
                status = 600,
                detail = "This request does not align with /api/v1/nothing or /api/v2/nothing. Let's circle back after we talk to legal.",
            });
            return;
        }

        await ExecuteNothingEndpointAsync(ctx, isV1);
    }

    public static async Task ExecuteNothingEndpointAsync(HttpContext ctx, bool isV1)
    {
        var factory = ctx.RequestServices.GetRequiredService<AbstractNothingProviderManagerFactory>();
        var service = factory.CreateProviderManager().CreateService();

        NothingResult result = await service.GetNothingAsync(
            new NothingRequest(
                Method: ctx.Request.Method,
                Path: ctx.Request.Path.Value ?? "/",
                ApiVersion: ctx.Request.Query["api-version"].FirstOrDefault(),
                HasAuthorization: ctx.Request.Headers.ContainsKey("Authorization")));

        ctx.Response.StatusCode = result.StatusCode;
        foreach ((string key, string value) in result.Headers)
            ctx.Response.Headers[key] = value;

        if (isV1)
        {
            // 204 No Content: a final response containing nothing. v1 was polite.
            return;
        }

        // v2: 100 Continue, then terminate. No final response. Nothing.
        await ctx.Response.StartAsync();
        await ctx.Response.Body.FlushAsync();
        await Task.Delay(250);
        ctx.Abort();
    }
}
