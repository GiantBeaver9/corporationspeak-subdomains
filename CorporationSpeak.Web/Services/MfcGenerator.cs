using System.Globalization;
using System.Text;
using CorporateSpeak.Models;

namespace CorporateSpeak.Services;

/// <summary>
/// Formats a Mandatory Fun Committee activity into a real, downloadable .ics calendar invite
/// scheduled at a deliberately terrible time. The activity itself is LLM-invented; only the
/// time and .ics assembly are deterministic here.
/// </summary>
public static class MfcGenerator
{
    private static readonly int[] Hours = { 7, 8, 16, 17 };
    private static readonly int[] Minutes = { 17, 43, 47, 53 };

    public static MfcInvite BuildInvite(MfcActivity act)
    {
        const int duration = 90;

        // The date is ALWAYS a Friday (peak weekend-ruining energy); the time is random.
        var today = DateTime.UtcNow.Date;
        var daysUntilFriday = ((int)DayOfWeek.Friday - (int)today.DayOfWeek + 7) % 7;
        if (daysUntilFriday == 0) daysUntilFriday = 7; // never today — always the coming Friday
        var start = today.AddDays(daysUntilFriday)
            .AddHours(Hours[Random.Shared.Next(Hours.Length)])
            .AddMinutes(Minutes[Random.Shared.Next(Minutes.Length)]);
        var end = start.AddMinutes(duration);

        var when = start.ToString("dddd, MMM d · h:mm tt", CultureInfo.InvariantCulture);
        var ics = BuildIcs(act, start, end);
        return new MfcInvite(act.Title, act.Description, when, duration, ics);
    }

    private static string BuildIcs(MfcActivity act, DateTime start, DateTime end)
    {
        static string Local(DateTime d) => d.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var uid = Guid.NewGuid().ToString("N") + "@corporatespeak";

        var description = act.Description +
            "\n\nRSVP: Yes / I'll Bring the Tsunami. Attendance is mandatory. Fun is not optional.";

        var sb = new StringBuilder();
        sb.Append("BEGIN:VCALENDAR\r\n");
        sb.Append("VERSION:2.0\r\n");
        sb.Append("PRODID:-//CorporateSpeak//Mandatory Fun Committee//EN\r\n");
        sb.Append("CALSCALE:GREGORIAN\r\n");
        sb.Append("METHOD:REQUEST\r\n");
        sb.Append("BEGIN:VEVENT\r\n");
        sb.Append($"UID:{uid}\r\n");
        sb.Append($"DTSTAMP:{stamp}\r\n");
        sb.Append($"DTSTART:{Local(start)}\r\n");
        sb.Append($"DTEND:{Local(end)}\r\n");
        sb.Append($"SUMMARY:{Esc("[MANDATORY] " + act.Title)}\r\n");
        sb.Append($"DESCRIPTION:{Esc(description)}\r\n");
        sb.Append("LOCATION:Breakout Room B / Your Home / Nowhere to Hide\r\n");
        sb.Append("ORGANIZER;CN=Mandatory Fun Committee:mailto:mfc@corporatespeak.invalid\r\n");
        sb.Append("STATUS:CONFIRMED\r\n");
        sb.Append("TRANSP:OPAQUE\r\n");
        sb.Append("END:VEVENT\r\n");
        sb.Append("END:VCALENDAR\r\n");
        return sb.ToString();
    }

    // Description/summary escaping per RFC 5545: backslash, semicolon, comma, and newlines.
    private static string Esc(string s) => s
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\r", string.Empty)
        .Replace("\n", "\\n");
}
