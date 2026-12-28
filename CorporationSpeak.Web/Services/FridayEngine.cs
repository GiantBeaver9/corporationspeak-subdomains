using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CorporationSpeak.Web.Data;
using Microsoft.Data.Sqlite;
using TimeZoneConverter;

namespace CorporationSpeak.Web.Services;

public sealed record FaasSubscription(
    string Id,
    string Url,
    string Format,
    string TimeZoneId,
    int IntervalSeconds,
    string Persona,
    string UnsubscribeToken,
    string? InboxId,
    bool IsActive,
    string? PauseReason,
    string? UnsubscribeRequestedAtUtc,
    string CreatedAtUtc,
    string ExpiresAtUtc,
    string? LastSentUtc,
    string? LastFridayNotifiedDate,
    bool WasFridayLastTick,
    long NonFridayCount,
    long FridayCount,
    int ConsecutiveFailures);

public sealed record FaasDelivery(
    long Id,
    string SubscriptionId,
    string? InboxId,
    string SentAtUtc,
    bool IsFriday,
    int StatusCode,
    long LatencyMs,
    string PayloadJson,
    string? ErrorMessage);

public sealed record FaasCreateRequest(
    string? Url,
    string? Format,
    string? TimeZoneId,
    int IntervalSeconds,
    string? Persona,
    bool UseBuiltInInbox);

public sealed class FridayEngine
{
    private readonly AppDb _db;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<FridayEngine> _logger;
    private readonly IConfiguration _config;
    private readonly SemaphoreSlim _tickLock = new(1, 1);

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };

    private static readonly Dictionary<string, string[]> PersonaMessages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["passive-aggressive"] =
        [
            "Per my last webhook, it is still {day}. Definitely not Friday.",
            "Just circling back to align on the fact that it remains {day}.",
            "Bumping this to the top of your inbox: still not Friday ({day}).",
            "Friendly reminder that today is {day}. We have not achieved Friday.",
            "As previously discussed {count} webhooks ago, it is not Friday.",
            "Looping in leadership to confirm it is currently {day}, not Friday."
        ],
        ["overcaffeinated-pm"] =
        [
            "Quick 5-min sync!! Checking in — status on Friday is RED (currently {day}).",
            "Let's double-click on the calendar: {hours}h until Friday. Pushing blockers!",
            "Moving the needle toward Friday! Current sprint status: {day} (blocked).",
            "Action item: wait {hours} more hours. Still {day}!",
            "Heads up team! Touching base — Friday is still in the backlog ({day})."
        ],
        ["mckinsey"] =
        [
            "Executive Summary: Following cross-functional assessment, today is {day}. Friday probability: 0.00%.",
            "Q4 Calendar Alignment Audit: Stakeholders remain {hours} hours from Friday realization.",
            "Strategic Update: Non-Friday headwinds persist through {day}. Recommend circling back.",
            "Key Takeaway: It is {day}. We are leveraging synergies to monitor Friday readiness."
        ]
    };

    private static readonly string[] PendingUnsubMessages =
    [
        "Per your pending unsubscribe request: it is STILL {day}, so unsubscribes are closed. Only {hours}h until Friday!",
        "Your offboarding ticket is in queue! Unfortunately today is {day}, not Friday. We will circle back on Friday.",
        "Still {day}. Cannot process your unsubscribe until Friday per Policy §4.2. Thank you for your patience.",
        "Update on your unsubscribe request: DENIED (Reason: {day}). Next eligible offboarding window in {hours}h."
    ];

    public FridayEngine(AppDb db, IHttpClientFactory httpFactory, ILogger<FridayEngine> logger, IConfiguration config)
    {
        _db = db;
        _httpFactory = httpFactory;
        _logger = logger;
        _config = config;
    }

    public static TimeZoneInfo ResolveTimeZone(string? tzId, out string normalizedId)
    {
        var candidate = string.IsNullOrWhiteSpace(tzId) ? "America/Los_Angeles" : tzId.Trim();
        try
        {
            var tz = TZConvert.GetTimeZoneInfo(candidate);
            normalizedId = candidate;
            return tz;
        }
        catch
        {
            normalizedId = "UTC";
            return TimeZoneInfo.Utc;
        }
    }

    public static (bool IsFriday, DateTimeOffset LocalNow, string DayName, double HoursUntilFriday, string LocalDateKey) EvaluateFriday(string? tzId)
    {
        var tz = ResolveTimeZone(tzId, out _);
        var utcNow = DateTimeOffset.UtcNow;
        var localNow = TimeZoneInfo.ConvertTime(utcNow, tz);
        var isFriday = localNow.DayOfWeek == DayOfWeek.Friday;
        var dayName = localNow.DayOfWeek.ToString();
        var dateKey = localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        double hoursUntilFriday;
        if (isFriday)
        {
            hoursUntilFriday = 0;
        }
        else
        {
            var daysAhead = ((int)DayOfWeek.Friday - (int)localNow.DayOfWeek + 7) % 7;
            if (daysAhead == 0) daysAhead = 7;
            var nextFridayLocal = localNow.Date.AddDays(daysAhead);
            var nextFridayOffset = new DateTimeOffset(nextFridayLocal, tz.GetUtcOffset(nextFridayLocal));
            hoursUntilFriday = Math.Max(0, Math.Round((nextFridayOffset - localNow).TotalHours, 2));
        }

        return (isFriday, localNow, dayName, hoursUntilFriday, dateKey);
    }

    public static async Task<(bool Ok, string? Error)> ValidateExternalWebhookUrlAsync(string rawUrl)
    {
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri))
            return (false, "Provide a valid absolute HTTP or HTTPS webhook URL.");

        if (uri.Scheme is not ("http" or "https"))
            return (false, "Only http:// and https:// webhook URLs are supported.");

        if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Loopback and internal hostnames are blocked by Enterprise SSRF Governance.");
        }

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.DnsSafeHost);
            if (addresses.Length == 0)
                return (false, "Webhook hostname did not resolve via DNS.");

            foreach (var ip in addresses)
            {
                if (IsPrivateOrReserved(ip))
                    return (false, "Target resolves to a private, loopback, or link-local IP address (blocked by SSRF policy).");
            }
        }
        catch (Exception ex)
        {
            return (false, $"Could not resolve webhook host: {ex.Message}");
        }

        return (true, null);
    }

    private static bool IsPrivateOrReserved(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return true;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            if (b[0] == 10) return true; // 10.0.0.0/8
            if (b[0] == 127) return true; // 127.0.0.0/8
            if (b[0] == 0) return true; // 0.0.0.0/8
            if (b[0] == 169 && b[1] == 254) return true; // 169.254.0.0/16
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true; // 172.16.0.0/12
            if (b[0] == 192 && b[1] == 168) return true; // 192.168.0.0/16
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return true; // CGNAT 100.64.0.0/10
            if (b[0] >= 224) return true; // Multicast / reserved
        }
        else if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast || ip.IsIPv6Teredo) return true;
            var b = ip.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC) return true; // Unique local fc00::/7
        }

        return false;
    }

    public static string DetectFormat(string url, string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested) &&
            requested is "json" or "discord" or "slack")
        {
            return requested;
        }

        if (url.Contains("discord.com/api/webhooks", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("discordapp.com/api/webhooks", StringComparison.OrdinalIgnoreCase))
            return "discord";

        if (url.Contains("hooks.slack.com/", StringComparison.OrdinalIgnoreCase))
            return "slack";

        return "json";
    }

    public async Task<(FaasSubscription? Sub, string? Error)> CreateSubscriptionAsync(FaasCreateRequest req, string publicBaseUrl)
    {
        ResolveTimeZone(req.TimeZoneId, out var tzId);

        string? inboxId = null;
        string finalUrl;
        int interval;

        if (req.UseBuiltInInbox)
        {
            inboxId = GenerateToken(8);
            finalUrl = $"{publicBaseUrl.TrimEnd('/')}/api/faas/inbox/{inboxId}";
            interval = Math.Clamp(req.IntervalSeconds, 5, 3600);
        }
        else
        {
            var rawUrl = (req.Url ?? string.Empty).Trim();
            var (ok, err) = await ValidateExternalWebhookUrlAsync(rawUrl);
            if (!ok) return (null, err);
            finalUrl = rawUrl;
            interval = Math.Clamp(req.IntervalSeconds, 15, 3600);
        }

        var format = DetectFormat(finalUrl, req.Format);
        var persona = PersonaMessages.ContainsKey(req.Persona ?? "")
            ? req.Persona!.ToLowerInvariant()
            : "passive-aggressive";

        var now = DateTimeOffset.UtcNow;
        var expires = req.UseBuiltInInbox ? now.AddHours(24) : now.AddDays(7);
        var id = GenerateToken(10);
        var unsubToken = GenerateToken(18);

        var (isFriday, _, _, _, _) = EvaluateFriday(tzId);

        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO FaasSubscriptions (
                Id, Url, Format, TimeZoneId, IntervalSeconds, Persona,
                UnsubscribeToken, InboxId, IsActive, PauseReason, UnsubscribeRequestedAtUtc,
                CreatedAtUtc, ExpiresAtUtc, LastSentUtc, LastFridayNotifiedDate,
                WasFridayLastTick, NonFridayCount, FridayCount, ConsecutiveFailures
            ) VALUES (
                $id, $url, $fmt, $tz, $interval, $persona,
                $unsub, $inbox, 1, NULL, NULL,
                $created, $expires, NULL, NULL,
                $wasFri, 0, 0, 0
            );
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$url", finalUrl);
        cmd.Parameters.AddWithValue("$fmt", format);
        cmd.Parameters.AddWithValue("$tz", tzId);
        cmd.Parameters.AddWithValue("$interval", interval);
        cmd.Parameters.AddWithValue("$persona", persona);
        cmd.Parameters.AddWithValue("$unsub", unsubToken);
        cmd.Parameters.AddWithValue("$inbox", (object?)inboxId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$created", AppDb.IsoUtc(now));
        cmd.Parameters.AddWithValue("$expires", AppDb.IsoUtc(expires));
        cmd.Parameters.AddWithValue("$wasFri", isFriday ? 1 : 0);
        cmd.ExecuteNonQuery();

        var created = GetById(id)!;

        // Immediately send the first telemetry ping so the user gets instant chaos
        await DispatchSingleAsync(created, publicBaseUrl, forceSimulateFriday: false);
        return (GetById(id), null);
    }

    public FaasSubscription? GetById(string id)
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM FaasSubscriptions WHERE Id = $id LIMIT 1;";
        cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadSub(reader) : null;
    }

    public FaasSubscription? GetByUnsubscribeToken(string token)
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM FaasSubscriptions WHERE UnsubscribeToken = $tok LIMIT 1;";
        cmd.Parameters.AddWithValue("$tok", token);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadSub(reader) : null;
    }

    public List<FaasSubscription> ListRecentSubscriptions(int limit = 25)
    {
        var list = new List<FaasSubscription>();
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM FaasSubscriptions ORDER BY CreatedAtUtc DESC LIMIT $lim;";
        cmd.Parameters.AddWithValue("$lim", limit);
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) list.Add(ReadSub(reader));
        return list;
    }

    public List<FaasDelivery> ListDeliveries(string? inboxId = null, int limit = 30)
    {
        var list = new List<FaasDelivery>();
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        if (!string.IsNullOrWhiteSpace(inboxId))
        {
            cmd.CommandText = "SELECT * FROM FaasDeliveries WHERE InboxId = $inbox ORDER BY Id DESC LIMIT $lim;";
            cmd.Parameters.AddWithValue("$inbox", inboxId);
        }
        else
        {
            cmd.CommandText = "SELECT * FROM FaasDeliveries ORDER BY Id DESC LIMIT $lim;";
        }
        cmd.Parameters.AddWithValue("$lim", limit);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new FaasDelivery(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3),
                reader.GetInt32(4) == 1,
                reader.GetInt32(5),
                reader.GetInt64(6),
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8)));
        }
        return list;
    }

    public (bool Found, bool ProcessedImmediately, string Status, string Message, string TicketId, double HoursUntilFriday, string DayName) RequestUnsubscribe(string token, bool forceEmergencyKill = false)
    {
        var sub = GetByUnsubscribeToken(token);
        if (sub is null)
            return (false, false, "not_found", "Unsubscribe token not found. Perhaps it already achieved nothingness.", "OFF-404", 0, "Unknown");

        var (isFriday, _, dayName, hoursUntilFriday, _) = EvaluateFriday(sub.TimeZoneId);
        var ticketId = $"OFF-{sub.Id[..Math.Min(6, sub.Id.Length)].ToUpperInvariant()}";

        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();

        if (!sub.IsActive)
        {
            return (true, true, "already_unsubscribed",
                "This webhook is already inactive. No further non-Friday alignment telemetry is being sent.",
                ticketId, hoursUntilFriday, dayName);
        }

        if (isFriday || forceEmergencyKill)
        {
            var reason = forceEmergencyKill && !isFriday
                ? "Emergency compliance kill-switch invoked"
                : "Unsubscribed on Friday per Policy §4.2";

            cmd.CommandText = """
                UPDATE FaasSubscriptions
                SET IsActive = 0, PauseReason = $reason, UnsubscribeRequestedAtUtc = $now
                WHERE Id = $id;
                """;
            cmd.Parameters.AddWithValue("$reason", reason);
            cmd.Parameters.AddWithValue("$now", AppDb.IsoUtc(DateTimeOffset.UtcNow));
            cmd.Parameters.AddWithValue("$id", sub.Id);
            cmd.ExecuteNonQuery();

            var msg = forceEmergencyKill && !isFriday
                ? $"Emergency Compliance Override accepted (Ticket {ticketId}). Legal is furious, but we stopped the spam immediately."
                : $"Congratulations — it is Friday! Ticket {ticketId} has been processed immediately and your webhook has been offboarded.";

            return (true, true, "unsubscribed", msg, ticketId, 0, dayName);
        }

        // NOT FRIDAY: Queue the unsubscribe for next Friday and KEEP SPAMMING!
        cmd.CommandText = """
            UPDATE FaasSubscriptions
            SET UnsubscribeRequestedAtUtc = COALESCE(UnsubscribeRequestedAtUtc, $now)
            WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$now", AppDb.IsoUtc(DateTimeOffset.UtcNow));
        cmd.Parameters.AddWithValue("$id", sub.Id);
        cmd.ExecuteNonQuery();

        return (true, false, "queued_for_friday",
            $"Unsubscribes are ONLY processed on Friday (currently {dayName} in {sub.TimeZoneId}). Ticket {ticketId} has been queued for our next Friday Offboarding Window in ~{hoursUntilFriday:0.#} hours. Non-Friday notifications will continue uninterrupted until then.",
            ticketId, hoursUntilFriday, dayName);
    }

    public async Task<int> ProcessDueSubscriptionsAsync(string publicBaseUrl, CancellationToken ct = default)
    {
        if (!await _tickLock.WaitAsync(0, ct))
            return 0;

        try
        {
            var active = new List<FaasSubscription>();
            using (var conn = _db.OpenConnection())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT * FROM FaasSubscriptions WHERE IsActive = 1;";
                using var reader = cmd.ExecuteReader();
                while (reader.Read()) active.Add(ReadSub(reader));
            }

            var dispatched = 0;
            var now = DateTimeOffset.UtcNow;

            foreach (var sub in active)
            {
                if (ct.IsCancellationRequested) break;

                // Enforce TTL expiry
                if (now >= AppDb.ParseUtc(sub.ExpiresAtUtc))
                {
                    PauseSubscription(sub.Id, "Trial subscription expired (renewable)");
                    continue;
                }

                var (isFriday, _, _, _, localDateKey) = EvaluateFriday(sub.TimeZoneId);

                if (isFriday)
                {
                    // On Friday: alert EXACTLY ONCE, then total silence until Saturday!
                    if (sub.LastFridayNotifiedDate == localDateKey)
                        continue;

                    await DispatchSingleAsync(sub, publicBaseUrl, forceSimulateFriday: false, ct);
                    dispatched++;
                }
                else
                {
                    // Not Friday: spam on configured interval!
                    if (sub.LastSentUtc is not null)
                    {
                        var elapsed = (now - AppDb.ParseUtc(sub.LastSentUtc)).TotalSeconds;
                        if (elapsed < sub.IntervalSeconds)
                            continue;
                    }

                    await DispatchSingleAsync(sub, publicBaseUrl, forceSimulateFriday: false, ct);
                    dispatched++;
                }
            }

            return dispatched;
        }
        finally
        {
            _tickLock.Release();
        }
    }

    public async Task<FaasDelivery?> DispatchSingleAsync(
        FaasSubscription sub,
        string publicBaseUrl,
        bool forceSimulateFriday,
        CancellationToken ct = default)
    {
        var (actualIsFriday, localNow, dayName, hoursUntilFriday, localDateKey) = EvaluateFriday(sub.TimeZoneId);
        var isFriday = forceSimulateFriday || actualIsFriday;
        var hasPendingUnsub = !string.IsNullOrWhiteSpace(sub.UnsubscribeRequestedAtUtc);
        var nextAlertNum = sub.NonFridayCount + 1;
        var unsubUrl = $"{publicBaseUrl.TrimEnd('/')}/faas/unsubscribe/{sub.UnsubscribeToken}";

        string message;
        if (isFriday)
        {
            message = hasPendingUnsub
                ? "it's friday. your queued unsubscribe has been processed. goodbye."
                : "it's friday.";
        }
        else if (sub.WasFridayLastTick)
        {
            message = $"Friday has concluded. It is now {dayName}. Resuming non-Friday alignment telemetry.";
        }
        else if (hasPendingUnsub)
        {
            var template = PendingUnsubMessages[(int)(nextAlertNum % PendingUnsubMessages.Length)];
            message = template
                .Replace("{day}", dayName)
                .Replace("{hours}", hoursUntilFriday.ToString("0.#", CultureInfo.InvariantCulture));
        }
        else
        {
            var pool = PersonaMessages.GetValueOrDefault(sub.Persona, PersonaMessages["passive-aggressive"]);
            var template = pool[(int)(nextAlertNum % pool.Length)];
            message = template
                .Replace("{day}", dayName)
                .Replace("{count}", nextAlertNum.ToString(CultureInfo.InvariantCulture))
                .Replace("{hours}", hoursUntilFriday.ToString("0.#", CultureInfo.InvariantCulture));
        }

        string payloadJson = BuildPayload(sub, isFriday, message, dayName, hoursUntilFriday, nextAlertNum, localNow, unsubUrl, hasPendingUnsub, forceSimulateFriday);

        var sw = Stopwatch.StartNew();
        int statusCode;
        string? errorMsg = null;

        if (!string.IsNullOrWhiteSpace(sub.InboxId))
        {
            // Built-in live inbox: record directly without self-HTTP loopback
            sw.Stop();
            statusCode = 200;
        }
        else
        {
            // Re-verify SSRF right before sending to prevent DNS rebinding
            var (safe, ssrfErr) = await ValidateExternalWebhookUrlAsync(sub.Url);
            if (!safe)
            {
                sw.Stop();
                statusCode = 0;
                errorMsg = ssrfErr;
                PauseSubscription(sub.Id, ssrfErr ?? "Blocked by SSRF policy");
            }
            else
            {
                try
                {
                    var client = _httpFactory.CreateClient("FaasWebhook");
                    using var request = new HttpRequestMessage(HttpMethod.Post, sub.Url)
                    {
                        Content = new StringContent(payloadJson, Encoding.UTF8, "application/json")
                    };
                    request.Headers.TryAddWithoutValidation("X-CorporationSpeak-Service", "Friday-as-a-Service");
                    request.Headers.TryAddWithoutValidation("X-Is-Friday", isFriday.ToString().ToLowerInvariant());
                    request.Headers.TryAddWithoutValidation("X-Alert-Number", nextAlertNum.ToString(CultureInfo.InvariantCulture));
                    request.Headers.TryAddWithoutValidation("X-Unsubscribe-Policy", "Fridays-Only");

                    using var response = await client.SendAsync(request, ct);
                    sw.Stop();
                    statusCode = (int)response.StatusCode;
                    if (!response.IsSuccessStatusCode)
                    {
                        errorMsg = $"HTTP {statusCode} {response.ReasonPhrase}";
                    }
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    statusCode = 0;
                    errorMsg = ex.Message;
                }
            }
        }

        var sentAt = AppDb.IsoUtc(DateTimeOffset.UtcNow);
        var deliveryId = RecordDeliveryAndUpdateSub(
            sub, sentAt, isFriday, forceSimulateFriday, localDateKey, statusCode, sw.ElapsedMilliseconds, payloadJson, errorMsg, hasPendingUnsub);

        return new FaasDelivery(deliveryId, sub.Id, sub.InboxId, sentAt, isFriday, statusCode, sw.ElapsedMilliseconds, payloadJson, errorMsg);
    }

    private static string BuildPayload(
        FaasSubscription sub,
        bool isFriday,
        string message,
        string dayName,
        double hoursUntilFriday,
        long alertNumber,
        DateTimeOffset localNow,
        string unsubUrl,
        bool hasPendingUnsub,
        bool simulated)
    {
        if (sub.Format == "discord")
        {
            var content = isFriday
                ? message
                : $"**[NOT FRIDAY #{alertNumber}]** {message}\n-# {dayName} • ~{hoursUntilFriday:0.#}h until Friday • [Unsubscribe (Fridays Only)]({unsubUrl})";
            return JsonSerializer.Serialize(new { username = "CorporationSpeak FaaS", content }, JsonOpts);
        }

        if (sub.Format == "slack")
        {
            var text = isFriday
                ? message
                : $"*[NOT FRIDAY #{alertNumber}]* {message} ({dayName}, ~{hoursUntilFriday:0.#}h until Friday — <{unsubUrl}|Unsubscribe on Friday>)";
            return JsonSerializer.Serialize(new { text }, JsonOpts);
        }

        if (isFriday)
        {
            var payload = new Dictionary<string, object?>
            {
                ["isFriday"] = true,
                ["message"] = message
            };
            if (simulated) payload["simulated"] = true;
            if (hasPendingUnsub) payload["unsubscribeProcessed"] = true;
            return JsonSerializer.Serialize(payload, JsonOpts);
        }

        return JsonSerializer.Serialize(new
        {
            isFriday = false,
            dayOfWeek = dayName,
            localTime = localNow.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
            timeZone = sub.TimeZoneId,
            alertNumber,
            message,
            hoursUntilFriday,
            storyPointsBurned = Math.Round(alertNumber * 0.37, 2),
            unsubscribePending = hasPendingUnsub,
            unsubscribePolicy = "Processed exclusively on Fridays",
            makeItStop = unsubUrl
        }, JsonOpts);
    }

    private long RecordDeliveryAndUpdateSub(
        FaasSubscription sub,
        string sentAtUtc,
        bool isFriday,
        bool simulated,
        string localDateKey,
        int statusCode,
        long latencyMs,
        string payloadJson,
        string? errorMsg,
        bool hasPendingUnsub)
    {
        using var conn = _db.OpenConnection();
        using var tx = conn.BeginTransaction();

        long deliveryId;
        using (var ins = conn.CreateCommand())
        {
            ins.Transaction = tx;
            ins.CommandText = """
                INSERT INTO FaasDeliveries (
                    SubscriptionId, InboxId, SentAtUtc, IsFriday, StatusCode, LatencyMs, PayloadJson, ErrorMessage
                ) VALUES ($sid, $inbox, $sent, $fri, $code, $lat, $payload, $err);
                SELECT last_insert_rowid();
                """;
            ins.Parameters.AddWithValue("$sid", sub.Id);
            ins.Parameters.AddWithValue("$inbox", (object?)sub.InboxId ?? DBNull.Value);
            ins.Parameters.AddWithValue("$sent", sentAtUtc);
            ins.Parameters.AddWithValue("$fri", isFriday ? 1 : 0);
            ins.Parameters.AddWithValue("$code", statusCode);
            ins.Parameters.AddWithValue("$lat", latencyMs);
            ins.Parameters.AddWithValue("$payload", payloadJson);
            ins.Parameters.AddWithValue("$err", (object?)errorMsg ?? DBNull.Value);
            deliveryId = (long)(ins.ExecuteScalar() ?? 0L);
        }

        // Keep delivery table bounded for shared hosting disk safety
        using (var trim = conn.CreateCommand())
        {
            trim.Transaction = tx;
            trim.CommandText = """
                DELETE FROM FaasDeliveries
                WHERE Id NOT IN (SELECT Id FROM FaasDeliveries ORDER BY Id DESC LIMIT 500);
                """;
            trim.ExecuteNonQuery();
        }

        var succeeded = statusCode >= 200 && statusCode < 300;
        var nextFailures = succeeded ? 0 : sub.ConsecutiveFailures + 1;
        var shouldAutoPause = nextFailures >= 10 || statusCode is 404 or 410;
        var completeFridayUnsub = isFriday && !simulated && hasPendingUnsub;

        using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            if (completeFridayUnsub)
            {
                upd.CommandText = """
                    UPDATE FaasSubscriptions
                    SET LastSentUtc = $sent,
                        LastFridayNotifiedDate = $fdate,
                        WasFridayLastTick = 1,
                        FridayCount = FridayCount + 1,
                        ConsecutiveFailures = 0,
                        IsActive = 0,
                        PauseReason = 'Queued unsubscribe processed on Friday per Policy §4.2'
                    WHERE Id = $id;
                    """;
                upd.Parameters.AddWithValue("$sent", sentAtUtc);
                upd.Parameters.AddWithValue("$fdate", localDateKey);
                upd.Parameters.AddWithValue("$id", sub.Id);
            }
            else if (isFriday && !simulated)
            {
                upd.CommandText = """
                    UPDATE FaasSubscriptions
                    SET LastSentUtc = $sent,
                        LastFridayNotifiedDate = $fdate,
                        WasFridayLastTick = 1,
                        FridayCount = FridayCount + 1,
                        ConsecutiveFailures = $fails,
                        IsActive = CASE WHEN $pause = 1 THEN 0 ELSE IsActive END,
                        PauseReason = CASE WHEN $pause = 1 THEN $preason ELSE PauseReason END
                    WHERE Id = $id;
                    """;
                upd.Parameters.AddWithValue("$sent", sentAtUtc);
                upd.Parameters.AddWithValue("$fdate", localDateKey);
                upd.Parameters.AddWithValue("$fails", nextFailures);
                upd.Parameters.AddWithValue("$pause", shouldAutoPause ? 1 : 0);
                upd.Parameters.AddWithValue("$preason", shouldAutoPause ? $"Auto-paused after delivery error ({errorMsg})" : DBNull.Value);
                upd.Parameters.AddWithValue("$id", sub.Id);
            }
            else if (!simulated)
            {
                upd.CommandText = """
                    UPDATE FaasSubscriptions
                    SET LastSentUtc = $sent,
                        WasFridayLastTick = 0,
                        NonFridayCount = NonFridayCount + 1,
                        ConsecutiveFailures = $fails,
                        IsActive = CASE WHEN $pause = 1 THEN 0 ELSE IsActive END,
                        PauseReason = CASE WHEN $pause = 1 THEN $preason ELSE PauseReason END
                    WHERE Id = $id;
                    """;
                upd.Parameters.AddWithValue("$sent", sentAtUtc);
                upd.Parameters.AddWithValue("$fails", nextFailures);
                upd.Parameters.AddWithValue("$pause", shouldAutoPause ? 1 : 0);
                upd.Parameters.AddWithValue("$preason", shouldAutoPause ? $"Auto-paused after repeated failures ({errorMsg})" : DBNull.Value);
                upd.Parameters.AddWithValue("$id", sub.Id);
            }
            else
            {
                upd.CommandText = "UPDATE FaasSubscriptions SET FridayCount = FridayCount + 1 WHERE Id = $id;";
                upd.Parameters.AddWithValue("$id", sub.Id);
            }

            upd.ExecuteNonQuery();
        }

        tx.Commit();
        return deliveryId;
    }

    private void PauseSubscription(string id, string reason)
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE FaasSubscriptions SET IsActive = 0, PauseReason = $reason WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$reason", reason);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public (long ActiveSubs, long TotalNonFriday, long TotalFriday, long QueuedUnsubs) GetStats()
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
                COALESCE(SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END), 0),
                COALESCE(SUM(NonFridayCount), 0),
                COALESCE(SUM(FridayCount), 0),
                COALESCE(SUM(CASE WHEN IsActive = 1 AND UnsubscribeRequestedAtUtc IS NOT NULL THEN 1 ELSE 0 END), 0)
            FROM FaasSubscriptions;
            """;
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return (0, 0, 0, 0);
        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3));
    }

    private static FaasSubscription ReadSub(SqliteDataReader r) => new(
        r.GetString(0),
        r.GetString(1),
        r.GetString(2),
        r.GetString(3),
        r.GetInt32(4),
        r.GetString(5),
        r.GetString(6),
        r.IsDBNull(7) ? null : r.GetString(7),
        r.GetInt32(8) == 1,
        r.IsDBNull(9) ? null : r.GetString(9),
        r.IsDBNull(10) ? null : r.GetString(10),
        r.GetString(11),
        r.GetString(12),
        r.IsDBNull(13) ? null : r.GetString(13),
        r.IsDBNull(14) ? null : r.GetString(14),
        r.GetInt32(15) == 1,
        r.GetInt64(16),
        r.GetInt64(17),
        r.GetInt32(18));

    private static string GenerateToken(int byteCount) =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(byteCount)).ToLowerInvariant();
}

public sealed class FridaySpamHostedService : BackgroundService
{
    private readonly FridayEngine _engine;
    private readonly IConfiguration _config;
    private readonly ILogger<FridaySpamHostedService> _logger;

    public FridaySpamHostedService(FridayEngine engine, IConfiguration config, ILogger<FridaySpamHostedService> logger)
    {
        _engine = engine;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var baseUrl = _config["PublicBaseUrl"] ?? "http://faas.corporationspeak.com";
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await _engine.ProcessDueSubscriptionsAsync(baseUrl, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "FridaySpamHostedService tick encountered an error");
            }
        }
    }
}
