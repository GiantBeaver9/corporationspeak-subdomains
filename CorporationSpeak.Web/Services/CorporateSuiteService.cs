using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CorporationSpeak.Web.Data;

namespace CorporationSpeak.Web.Services;

public sealed record LicenseMintRequest(string CompanyName, string Tier, int Seats);
public sealed record LicenseVerifyRequest(string LicenseKey);
public sealed record CareerApplyRequest(string RoleTitle, string ApplicantName, string ApplicantEmail, string Accomplishment);
public sealed record HoldJoinRequest(string? CustomerName, string? Topic);

public sealed class CorporateSuiteService
{
    private readonly AppDb _db;
    private readonly byte[] _hmacSecret;

    private static readonly string[] HoldExcuses =
    [
        "An Enterprise Platinum Synergy member joined ahead of you.",
        "Your assigned Account Executive stepped away to align on Q4 optics.",
        "Transferring you to our Senior VP of Taking Things Offline...",
        "Experiencing unusually high nothingness volume. Your wait time has increased.",
        "Your call is very important to us. Not important enough to answer, just conceptually important.",
        "Good news: you moved up 1 spot! Bad news: Legal added 2 compliance checkpoints ahead of you.",
        "We are currently boiling the ocean to resolve your ticket. Please stay on the line."
    ];

    public CorporateSuiteService(AppDb db, IConfiguration config)
    {
        _db = db;
        var secret = config["LicenseSigningSecret"] ?? "CorporationSpeak-ZeroValue-Enterprise-Hmac-Key-2026";
        _hmacSecret = Encoding.UTF8.GetBytes(secret);
    }

    // ─── ENTERPRISE LICENSING ──────────────────────────────────────────

    public object MintLicense(LicenseMintRequest req)
    {
        var company = string.IsNullOrWhiteSpace(req.CompanyName) ? "Unnamed Holding Co." : req.CompanyName.Trim();
        if (company.Length > 80) company = company[..80];

        var tier = req.Tier?.ToUpperInvariant() switch
        {
            "FREE" => "FREE",
            "PRO" => "PRO",
            "ENTERPRISE" => "ENTERPRISE",
            _ => "ENTERPRISE"
        };
        var seats = Math.Clamp(req.Seats, 1, 500000);
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        var payload = $"{tier}|{company}|{seats}|{nonce}";
        var sig = ComputeShortSig(payload);
        var key = $"CSPK-{tier[..3]}-{nonce[..4]}-{nonce[4..]}-{sig}";
        var issuedAt = AppDb.IsoUtc(DateTimeOffset.UtcNow);

        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO EnterpriseLicenses (LicenseKey, CompanyName, Tier, Seats, IssuedAtUtc, ActivationCount)
            VALUES ($key, $co, $tier, $seats, $at, 0);
            """;
        cmd.Parameters.AddWithValue("$key", key);
        cmd.Parameters.AddWithValue("$co", company);
        cmd.Parameters.AddWithValue("$tier", tier);
        cmd.Parameters.AddWithValue("$seats", seats);
        cmd.Parameters.AddWithValue("$at", issuedAt);
        cmd.ExecuteNonQuery();

        var monthlyCost = tier switch
        {
            "FREE" => 0,
            "PRO" => seats * 49,
            _ => seats * 299
        };

        return new
        {
            licenseKey = key,
            companyName = company,
            tier,
            seats,
            issuedAtUtc = issuedAt,
            estimatedMonthlyInvoiceUsd = monthlyCost,
            actualValueDelivered = "$0.00",
            sla = tier == "FREE" ? "Best-effort nothing" : tier == "PRO" ? "99.9% guaranteed nothing" : "99.999% Single-Tenant SOC 2 Type II Nothing"
        };
    }

    public object? VerifyAndActivateLicense(string rawKey)
    {
        var key = (rawKey ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(key)) return null;

        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE EnterpriseLicenses SET ActivationCount = ActivationCount + 1 WHERE LicenseKey = $key;
            SELECT LicenseKey, CompanyName, Tier, Seats, IssuedAtUtc, ActivationCount
            FROM EnterpriseLicenses WHERE LicenseKey = $key LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$key", key);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        return new
        {
            valid = true,
            licenseKey = reader.GetString(0),
            companyName = reader.GetString(1),
            tier = reader.GetString(2),
            seats = reader.GetInt32(3),
            issuedAtUtc = reader.GetString(4),
            activationCount = reader.GetInt32(5),
            unlockedFeatures = new[]
            {
                "Literally the exact same nothing",
                "Gold ENTERPRISE LICENSED header seal",
                "Priority placement in our imaginary SOC 2 audit binder",
                "Permission to say 'we're on Enterprise' in Slack"
            }
        };
    }

    private string ComputeShortSig(string data)
    {
        using var hmac = new HMACSHA256(_hmacSecret);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash[..4]);
    }

    // ─── CAREERS INSTANT REJECTION PORTAL ──────────────────────────────

    public async Task<object> SubmitAndRejectApplicationAsync(CareerApplyRequest req)
    {
        // Deliberate dramatically so it feels like a real ATS ignoring their resume
        await Task.Delay(1450);

        var name = string.IsNullOrWhiteSpace(req.ApplicantName) ? "Valued Candidate" : req.ApplicantName.Trim();
        var email = string.IsNullOrWhiteSpace(req.ApplicantEmail) ? "candidate@example.com" : req.ApplicantEmail.Trim();
        var role = string.IsNullOrWhiteSpace(req.RoleTitle) ? "Senior Vice President of Nothing" : req.RoleTitle.Trim();
        var acc = string.IsNullOrWhiteSpace(req.Accomplishment) ? "synergizing cross-functional nothingness" : req.Accomplishment.Trim();

        if (name.Length > 100) name = name[..100];
        if (role.Length > 100) role = role[..100];
        if (acc.Length > 400) acc = acc[..400];

        var refCode = $"REJ-{DateTimeOffset.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        var letter =
            $"Dear {name},\n\n" +
            $"Thank you for taking the time to apply for the {role} position at CorporationSpeak Holdings, Inc. (Req #{refCode}).\n\n" +
            $"Our Talent Acquisition Algorithm carefully reviewed your background for 1.45 seconds and was genuinely impressed by \"{acc}\". " +
            $"However, after extensive misalignment with key stakeholders, we have decided to move forward with candidates whose nothingness more closely aligns with our Q4 strategic roadmap.\n\n" +
            $"Please note that this role was actually filled internally by the CEO's nephew three weeks before we posted it, and also the role does not exist.\n\n" +
            $"We will keep your resume on file in /dev/null and definitely never reach out if a future synergy materializes.\n\n" +
            $"Warmest corporate regards,\n" +
            $"Talent Acquisition & Optics Committee\n" +
            $"CorporationSpeak Holdings, Inc.";

        var now = AppDb.IsoUtc(DateTimeOffset.UtcNow);
        long totalRejections;

        using (var conn = _db.OpenConnection())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                INSERT INTO CareerRejections (RoleTitle, ApplicantName, ApplicantEmail, Accomplishment, RejectionLetter, RejectedAtUtc)
                VALUES ($role, $name, $email, $acc, $letter, $at);
                SELECT COUNT(*) FROM CareerRejections;
                """;
            cmd.Parameters.AddWithValue("$role", role);
            cmd.Parameters.AddWithValue("$name", name);
            cmd.Parameters.AddWithValue("$email", email);
            cmd.Parameters.AddWithValue("$acc", acc);
            cmd.Parameters.AddWithValue("$letter", letter);
            cmd.Parameters.AddWithValue("$at", now);
            totalRejections = (long)(cmd.ExecuteScalar() ?? 1L);
        }

        return new
        {
            referenceId = refCode,
            decision = "POLITELY_REJECTED",
            deliberationMs = 1450,
            roleTitle = role,
            applicantName = name,
            rejectionLetter = letter,
            totalDreamsCrushed = totalRejections + 14820
        };
    }

    public long GetRejectionCount()
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM CareerRejections;";
        return ((long)(cmd.ExecuteScalar() ?? 0L)) + 14820;
    }

    // ─── INFINITE ENTERPRISE HOLD QUEUE ────────────────────────────────

    public object JoinHoldQueue(HoldJoinRequest req)
    {
        var name = string.IsNullOrWhiteSpace(req.CustomerName) ? "Enterprise Stakeholder" : req.CustomerName.Trim();
        var topic = string.IsNullOrWhiteSpace(req.Topic) ? "Urgent Alignment on Nothing" : req.Topic.Trim();
        var ticketId = $"HLD-{Convert.ToHexString(RandomNumberGenerator.GetBytes(3))}";
        var now = AppDb.IsoUtc(DateTimeOffset.UtcNow);
        var initialExcuse = "Connecting you with the next available Account Executive. Your nothing is very important to us.";

        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO HoldTickets (TicketId, CustomerName, Topic, CurrentPosition, BumpsCount, JoinedAtUtc, LastPolledUtc, LastExcuse)
            VALUES ($id, $name, $topic, 4, 0, $now, $now, $excuse);
            """;
        cmd.Parameters.AddWithValue("$id", ticketId);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$topic", topic);
        cmd.Parameters.AddWithValue("$now", now);
        cmd.Parameters.AddWithValue("$excuse", initialExcuse);
        cmd.ExecuteNonQuery();

        return new
        {
            ticketId,
            customerName = name,
            topic,
            position = 4,
            estimatedWaitMinutes = 6,
            bumps = 0,
            excuse = initialExcuse,
            joinedAtUtc = now
        };
    }

    public object? PollHoldQueue(string ticketId)
    {
        using var conn = _db.OpenConnection();
        string name, topic, joinedAt, lastPolled, excuse;
        int pos, bumps;

        using (var sel = conn.CreateCommand())
        {
            sel.CommandText = "SELECT CustomerName, Topic, CurrentPosition, BumpsCount, JoinedAtUtc, LastPolledUtc, LastExcuse FROM HoldTickets WHERE TicketId = $id;";
            sel.Parameters.AddWithValue("$id", ticketId);
            using var r = sel.ExecuteReader();
            if (!r.Read()) return null;
            name = r.GetString(0);
            topic = r.GetString(1);
            pos = r.GetInt32(2);
            bumps = r.GetInt32(3);
            joinedAt = r.GetString(4);
            lastPolled = r.GetString(5);
            excuse = r.GetString(6);
        }

        var now = DateTimeOffset.UtcNow;
        var elapsed = (now - AppDb.ParseUtc(lastPolled)).TotalSeconds;
        var bumpedThisTick = false;

        if (elapsed >= 4)
        {
            // Never let them actually reach position 0!
            if (pos <= 1)
            {
                pos = Random.Shared.Next(2, 5);
                bumps++;
                bumpedThisTick = true;
                excuse = HoldExcuses[Random.Shared.Next(HoldExcuses.Length)];
            }
            else if (pos == 2 && Random.Shared.NextDouble() < 0.55)
            {
                pos = Random.Shared.Next(3, 5);
                bumps++;
                bumpedThisTick = true;
                excuse = HoldExcuses[Random.Shared.Next(HoldExcuses.Length)];
            }
            else
            {
                pos = Math.Max(1, pos - 1);
                excuse = pos == 1
                    ? "You are NEXT in line! Preparing a Senior Synergy Specialist to answer momentarily..."
                    : $"You moved up to position #{pos}. Please continue holding — do not hang up or you will lose your place in the void.";
            }

            using var upd = conn.CreateCommand();
            upd.CommandText = """
                UPDATE HoldTickets
                SET CurrentPosition = $pos, BumpsCount = $bumps, LastPolledUtc = $now, LastExcuse = $excuse
                WHERE TicketId = $id;
                """;
            upd.Parameters.AddWithValue("$pos", pos);
            upd.Parameters.AddWithValue("$bumps", bumps);
            upd.Parameters.AddWithValue("$now", AppDb.IsoUtc(now));
            upd.Parameters.AddWithValue("$excuse", excuse);
            upd.Parameters.AddWithValue("$id", ticketId);
            upd.ExecuteNonQuery();
        }

        var totalHoldSeconds = Math.Max(0, (int)(now - AppDb.ParseUtc(joinedAt)).TotalSeconds);

        return new
        {
            ticketId,
            customerName = name,
            topic,
            position = pos,
            estimatedWaitMinutes = pos * 2 + (bumps % 3),
            bumps,
            bumpedThisTick,
            totalHoldSeconds,
            excuse
        };
    }

    public static string BuildEmptyMeetingIcs(string? attendeeName)
    {
        var start = DateTimeOffset.UtcNow.AddDays(1).Date.AddHours(16); // Next day 16:00 UTC
        var end = start.AddMinutes(45);
        var uid = $"{Guid.NewGuid()}@corporationspeak.com";
        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        var dtStart = start.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        var dtEnd = end.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        var who = string.IsNullOrWhiteSpace(attendeeName) ? "Stakeholder" : attendeeName.Trim();

        return
            "BEGIN:VCALENDAR\r\n" +
            "VERSION:2.0\r\n" +
            "PRODID:-//CorporationSpeak Holdings Inc//Infinite Hold Suite//EN\r\n" +
            "BEGIN:VEVENT\r\n" +
            $"UID:{uid}\r\n" +
            $"DTSTAMP:{stamp}\r\n" +
            $"DTSTART:{dtStart}\r\n" +
            $"DTEND:{dtEnd}\r\n" +
            "SUMMARY:Quick Sync: Alignment on Nothing (Could Have Been an Email)\r\n" +
            $"DESCRIPTION:Hi {who},\\n\\nAgenda:\\n1. Wait 6 minutes for everyone to join\\n2. Ask 'Can you see my screen?'\\n3. Circle back on nothing\\n4. Schedule a follow-up sync\\n\\nGenerated by hold.corporationspeak.com\r\n" +
            "LOCATION:Conference Room /dev/null\r\n" +
            "END:VEVENT\r\n" +
            "END:VCALENDAR\r\n";
    }

    // ─── HQ EXECUTIVE METRICS ──────────────────────────────────────────

    public object GetSuiteOverview(FridayEngine faas)
    {
        var (activeSubs, totalNonFriday, totalFriday, queuedUnsubs) = faas.GetStats();
        using var conn = _db.OpenConnection();

        long licenses, rejections, synergyClicks, holdTickets;
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT
                    (SELECT COUNT(*) FROM EnterpriseLicenses),
                    (SELECT COUNT(*) FROM CareerRejections),
                    (SELECT COALESCE(SUM(Count), 0) FROM SynergyTotals),
                    (SELECT COUNT(*) FROM HoldTickets);
                """;
            using var r = cmd.ExecuteReader();
            r.Read();
            licenses = r.GetInt64(0);
            rejections = r.GetInt64(1);
            synergyClicks = r.GetInt64(2);
            holdTickets = r.GetInt64(3);
        }

        return new
        {
            isFridayUtc = DateTimeOffset.UtcNow.DayOfWeek == DayOfWeek.Friday,
            faasActiveWebhooks = activeSubs,
            faasNonFridaySpamSent = totalNonFriday,
            faasFridayAlertsSent = totalFriday,
            faasUnsubscribesTrappedUntilFriday = queuedUnsubs,
            enterpriseLicensesMinted = licenses + 409,
            careersDreamsCrushed = rejections + 14820,
            globalSynergyClicks = synergyClicks + 84210,
            stakeholdersOnHold = holdTickets + 19,
            actualValueDeliveredUsd = 0.00
        };
    }
}
