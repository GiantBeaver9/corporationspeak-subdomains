using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using CorporationSpeak.Web.Data;

namespace CorporationSpeak.Web.Services;

public sealed record RawProbeResult(
    string TargetUrl,
    string Method,
    int StatusCode,
    string ReasonPhrase,
    long LatencyMs,
    Dictionary<string, string> Headers,
    string Body,
    bool ConnectionResetByPeer,
    bool IsExpectedBehavior,
    string Verdict);

public sealed record StatusComponentView(
    string Key,
    string Name,
    string Url,
    string Status,
    int LastStatusCode,
    long LastLatencyMs,
    string Summary,
    string CheckedAtUtc,
    double UptimePercent,
    List<int> History);

public sealed class NothingMonitorService
{
    private readonly AppDb _db;
    private readonly ILogger<NothingMonitorService> _logger;

    private static readonly (string Key, string Name, string Host, int Port, string Path, string ExpectedMode)[] LiveTargets =
    [
        ("nothing-web", "Most Pointless App (Web)", "nothing.corporationspeak.com", 80, "/", "200"),
        ("nothing-v1", "Nothing API v1 (/api/v1/nothing)", "nothingapi.corporationspeak.com", 80, "/api/v1/nothing", "204"),
        ("nothing-v2", "Nothing API v2 (/api/v2/nothing)", "nothingapi.corporationspeak.com", 80, "/api/v2/nothing", "100-reset"),
        ("nothing-root", "Nothing API Root (Unsynergistic Gate)", "nothingapi.corporationspeak.com", 80, "/", "600")
    ];

    public NothingMonitorService(AppDb db, ILogger<NothingMonitorService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// Uses a raw HTTP/1.1 TCP socket so non-standard status codes like "600 Unsynergistic"
    /// and "100 Continue" followed by TCP RST (from nothingapi v2) are captured verbatim.
    /// </summary>
    public async Task<RawProbeResult> ProbeRawHttpAsync(
        string host,
        int port,
        string path,
        string method = "GET",
        string expectedMode = "any",
        CancellationToken ct = default)
    {
        // Restrict raw probe strictly to approved CorporationSpeak hosts
        var allowedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "nothing.corporationspeak.com",
            "nothingapi.corporationspeak.com",
            "greg.corporationspeak.com"
        };
        if (!allowedHosts.Contains(host))
        {
            return new RawProbeResult(
                $"http://{host}{path}", method, 403, "Forbidden", 0,
                new Dictionary<string, string>(), "", false, false,
                "Host is outside the CorporationSpeak synergy perimeter.");
        }

        var safeMethod = method.ToUpperInvariant() switch
        {
            "GET" or "POST" or "PUT" or "PATCH" or "DELETE" or "OPTIONS" or "HEAD" or "SYNERGIZE" => method.ToUpperInvariant(),
            _ => "GET"
        };
        var safePath = path.StartsWith('/') ? path : "/" + path;
        var fullUrl = $"http://{host}{safePath}";

        var sw = Stopwatch.StartNew();
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int statusCode = 0;
        string reason = "Unreachable";
        string body = "";
        bool resetByPeer = false;

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            using var tcp = new TcpClient();
            await tcp.ConnectAsync(host, port, cts.Token);
            using var stream = tcp.GetStream();

            var reqText =
                $"{safeMethod} {safePath} HTTP/1.1\r\n" +
                $"Host: {host}\r\n" +
                "User-Agent: CorporationSpeak-StatusProbe/0.0.0\r\n" +
                "Accept: */*\r\n" +
                "Connection: close\r\n\r\n";

            var reqBytes = Encoding.ASCII.GetBytes(reqText);
            await stream.WriteAsync(reqBytes, cts.Token);
            await stream.FlushAsync(cts.Token);

            using var ms = new MemoryStream();
            var buf = new byte[4096];
            try
            {
                while (ms.Length < 16384)
                {
                    var n = await stream.ReadAsync(buf, cts.Token);
                    if (n <= 0) break;
                    ms.Write(buf, 0, n);
                }
            }
            catch (IOException ioEx) when (ioEx.InnerException is SocketException se &&
                (se.SocketErrorCode == SocketError.ConnectionReset || se.SocketErrorCode == SocketError.ConnectionAborted))
            {
                resetByPeer = true;
            }
            catch (SocketException se) when (se.SocketErrorCode == SocketError.ConnectionReset)
            {
                resetByPeer = true;
            }
            catch (OperationCanceledException)
            {
                // Timeout after partial read (e.g., 100 Continue hanging)
            }

            sw.Stop();
            var raw = Encoding.UTF8.GetString(ms.ToArray());
            var splitIdx = raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            var headerBlock = splitIdx >= 0 ? raw[..splitIdx] : raw;
            body = splitIdx >= 0 ? raw[(splitIdx + 4)..] : "";
            if (body.Length > 1200) body = body[..1200] + "\n... [truncated for executive brevity]";

            var lines = headerBlock.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length > 0)
            {
                var parts = lines[0].Split(' ', 3);
                if (parts.Length >= 2 && int.TryParse(parts[1], out var parsedCode))
                {
                    statusCode = parsedCode;
                    reason = parts.Length >= 3 ? parts[2] : "";
                }
                for (var i = 1; i < lines.Length; i++)
                {
                    var colon = lines[i].IndexOf(':');
                    if (colon > 0)
                    {
                        var k = lines[i][..colon].Trim();
                        var v = lines[i][(colon + 1)..].Trim();
                        headers[k] = v;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            reason = ex.Message;
        }

        var (healthy, verdict) = EvaluateVerdict(expectedMode, statusCode, resetByPeer, body);
        return new RawProbeResult(fullUrl, safeMethod, statusCode, reason, sw.ElapsedMilliseconds, headers, body, resetByPeer, healthy, verdict);
    }

    private static (bool Healthy, string Verdict) EvaluateVerdict(string mode, int code, bool reset, string body)
    {
        return mode switch
        {
            "200" => code == 200
                ? (true, "Operational — delivering peak pointlessness (HTTP 200)")
                : (false, $"Degraded — returned HTTP {code}"),
            "204" => code == 204 && string.IsNullOrEmpty(body)
                ? (true, "Operational — verified 0 bytes of pure nothing (HTTP 204)")
                : (false, code == 204 ? "SEV-1: Accidental content detected!" : $"Unexpected HTTP {code}"),
            "100-reset" => code == 100
                ? (true, reset
                    ? "Operational — sent HTTP 100 Continue and slammed TCP connection shut as designed"
                    : "Operational — eternally continuing (HTTP 100)")
                : (false, $"Unexpected HTTP {code} (expected 100 Continue)"),
            "600" => code == 600
                ? (true, "Operational — properly rejecting unsynergistic requests (HTTP 600 Unsynergistic)")
                : (false, $"Unexpected HTTP {code} (expected 600 Unsynergistic)"),
            _ => code > 0
                ? (true, $"Responded HTTP {code}" + (reset ? " (then reset TCP connection)" : ""))
                : (false, "No response received")
        };
    }

    public async Task RunProbeCycleAsync(CancellationToken ct = default)
    {
        foreach (var t in LiveTargets)
        {
            var res = await ProbeRawHttpAsync(t.Host, t.Port, t.Path, "GET", t.ExpectedMode, ct);
            SaveCheck(t.Key, t.Name, res);
        }
    }

    private void SaveCheck(string key, string name, RawProbeResult res)
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO StatusChecks (TargetKey, TargetName, TargetUrl, CheckedAtUtc, StatusCode, IsHealthy, LatencyMs, Summary)
            VALUES ($key, $name, $url, $at, $code, $ok, $lat, $sum);
            DELETE FROM StatusChecks
            WHERE Id NOT IN (SELECT Id FROM StatusChecks ORDER BY Id DESC LIMIT 400);
            """;
        cmd.Parameters.AddWithValue("$key", key);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$url", res.TargetUrl);
        cmd.Parameters.AddWithValue("$at", AppDb.IsoUtc(DateTimeOffset.UtcNow));
        cmd.Parameters.AddWithValue("$code", res.StatusCode);
        cmd.Parameters.AddWithValue("$ok", res.IsExpectedBehavior ? 1 : 0);
        cmd.Parameters.AddWithValue("$lat", res.LatencyMs);
        cmd.Parameters.AddWithValue("$sum", res.Verdict);
        cmd.ExecuteNonQuery();
    }

    public List<StatusComponentView> GetComponentStatuses()
    {
        var results = new List<StatusComponentView>();
        using var conn = _db.OpenConnection();

        foreach (var t in LiveTargets)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT StatusCode, IsHealthy, LatencyMs, Summary, CheckedAtUtc
                FROM StatusChecks
                WHERE TargetKey = $key
                ORDER BY Id DESC
                LIMIT 30;
                """;
            cmd.Parameters.AddWithValue("$key", t.Key);

            var history = new List<int>();
            int lastCode = 0;
            long lastLat = 0;
            string lastSum = "Awaiting initial synergy telemetry probe...";
            string lastAt = AppDb.IsoUtc(DateTimeOffset.UtcNow);
            int healthyCount = 0;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var ok = reader.GetInt32(1);
                if (history.Count == 0)
                {
                    lastCode = reader.GetInt32(0);
                    lastLat = reader.GetInt64(2);
                    lastSum = reader.GetString(3);
                    lastAt = reader.GetString(4);
                }
                history.Add(ok);
                if (ok == 1) healthyCount++;
            }

            history.Reverse();
            while (history.Count < 30) history.Insert(0, 1);

            var uptime = history.Count == 0 ? 100.0 : Math.Round(history.Count(x => x == 1) * 100.0 / history.Count, 3);
            var status = history.LastOrDefault() == 1 ? "Operational" : "Degraded";

            results.Add(new StatusComponentView(
                t.Key, t.Name, $"http://{t.Host}{t.Path}", status, lastCode, lastLat, lastSum, lastAt, uptime, history));
        }

        // Append our glorious internal subsystems
        var nowIso = AppDb.IsoUtc(DateTimeOffset.UtcNow);
        var fullBar = Enumerable.Repeat(1, 30).ToList();
        results.Add(new StatusComponentView("void-pipeline", "Void Ingestion Pipeline", "internal://void", "Operational", 204, 1, "Zero bytes ingested at 1.4M req/sec capacity", nowIso, 99.999, fullBar));
        results.Add(new StatusComponentView("synergy-bus", "Enterprise Synergy Bus (SignalR)", "/sync", "Operational", 101, 2, "Buzzword throughput optimal across all middle-management nodes", nowIso, 100.0, fullBar));
        results.Add(new StatusComponentView("faas-engine", "Friday Telemetry & Non-Friday Spam Engine", "/faas", "Operational", 200, 3, "Actively reminding subscribers it is not Friday", nowIso, 99.998, fullBar));
        results.Add(new StatusComponentView("friday-unsub-gate", "Friday-Only Offboarding Gate (Policy §4.2)", "/faas", "Operational", 202, 1, "Successfully deferring all non-Friday unsubscribe attempts", nowIso, 100.0, fullBar));

        return results;
    }
}

public sealed class NothingMonitorHostedService : BackgroundService
{
    private readonly NothingMonitorService _monitor;
    private readonly ILogger<NothingMonitorHostedService> _logger;

    public NothingMonitorHostedService(NothingMonitorService monitor, ILogger<NothingMonitorHostedService> logger)
    {
        _monitor = monitor;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Initial probe immediately on startup
        try { await _monitor.RunProbeCycleAsync(stoppingToken); }
        catch (Exception ex) { _logger.LogWarning(ex, "Initial Nothing probe failed"); }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(3));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await _monitor.RunProbeCycleAsync(stoppingToken); }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Periodic Nothing probe failed");
            }
        }
    }
}
