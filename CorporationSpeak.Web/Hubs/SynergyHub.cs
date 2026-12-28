using CorporationSpeak.Web.Data;
using Microsoft.AspNetCore.SignalR;

namespace CorporationSpeak.Web.Hubs;

public sealed record SynergySnapshot(
    long TotalClicks,
    double AlignmentIndex,
    List<SynergyPhraseCount> Phrases,
    List<SynergyEventItem> RecentEvents);

public sealed record SynergyPhraseCount(string Key, string Label, long Count);
public sealed record SynergyEventItem(long Id, string PhraseKey, string PhraseLabel, string DisplayName, string ClickedAtUtc);

public sealed class SynergyStore
{
    private readonly AppDb _db;

    private static readonly Dictionary<string, string> AllowedPhrases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["circle-back"] = "Circle Back",
        ["take-offline"] = "Take This Offline",
        ["boil-ocean"] = "Boil the Ocean",
        ["put-a-pin"] = "Put a Pin in It",
        ["per-last-email"] = "Per My Last Email",
        ["move-needle"] = "Move the Needle",
        ["touch-base"] = "Touch Base",
        ["synergize"] = "Synergize"
    };

    public SynergyStore(AppDb db) => _db = db;

    public SynergyEventItem? RecordClick(string phraseKey, string? displayName)
    {
        var normalizedKey = (phraseKey ?? "").Trim().ToLowerInvariant();
        if (!AllowedPhrases.TryGetValue(normalizedKey, out var label))
            return null;

        var who = string.IsNullOrWhiteSpace(displayName) ? "Anonymous VP" : displayName.Trim();
        if (who.Length > 40) who = who[..40];

        var now = AppDb.IsoUtc(DateTimeOffset.UtcNow);
        using var conn = _db.OpenConnection();
        using var tx = conn.BeginTransaction();

        using (var upd = conn.CreateCommand())
        {
            upd.Transaction = tx;
            upd.CommandText = "UPDATE SynergyTotals SET Count = Count + 1 WHERE PhraseKey = $key;";
            upd.Parameters.AddWithValue("$key", normalizedKey);
            upd.ExecuteNonQuery();
        }

        long id;
        using (var ins = conn.CreateCommand())
        {
            ins.Transaction = tx;
            ins.CommandText = """
                INSERT INTO SynergyClicks (PhraseKey, PhraseLabel, DisplayName, ClickedAtUtc)
                VALUES ($key, $label, $who, $at);
                SELECT last_insert_rowid();
                """;
            ins.Parameters.AddWithValue("$key", normalizedKey);
            ins.Parameters.AddWithValue("$label", label);
            ins.Parameters.AddWithValue("$who", who);
            ins.Parameters.AddWithValue("$at", now);
            id = (long)(ins.ExecuteScalar() ?? 0L);
        }

        using (var trim = conn.CreateCommand())
        {
            trim.Transaction = tx;
            trim.CommandText = "DELETE FROM SynergyClicks WHERE Id NOT IN (SELECT Id FROM SynergyClicks ORDER BY Id DESC LIMIT 100);";
            trim.ExecuteNonQuery();
        }

        tx.Commit();
        return new SynergyEventItem(id, normalizedKey, label, who, now);
    }

    public SynergySnapshot GetSnapshot()
    {
        var phrases = new List<SynergyPhraseCount>();
        var events = new List<SynergyEventItem>();
        long total = 0;

        using var conn = _db.OpenConnection();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT PhraseKey, PhraseLabel, Count FROM SynergyTotals ORDER BY Count DESC, PhraseLabel ASC;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var c = r.GetInt64(2);
                total += c;
                phrases.Add(new SynergyPhraseCount(r.GetString(0), r.GetString(1), c));
            }
        }

        using (var cmd2 = conn.CreateCommand())
        {
            cmd2.CommandText = "SELECT Id, PhraseKey, PhraseLabel, DisplayName, ClickedAtUtc FROM SynergyClicks ORDER BY Id DESC LIMIT 20;";
            using var r = cmd2.ExecuteReader();
            while (r.Read())
            {
                events.Add(new SynergyEventItem(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4)));
            }
        }

        // Meaningless executive KPI index that approaches 99.9% asymptotically
        var index = Math.Round(94.2 + (5.79 * (1.0 - Math.Exp(-(total + 12) / 120.0))), 2);
        return new SynergySnapshot(total, index, phrases, events);
    }
}

public sealed class SynergyHub : Hub
{
    private readonly SynergyStore _store;

    public SynergyHub(SynergyStore store) => _store = store;

    public override async Task OnConnectedAsync()
    {
        await Clients.Caller.SendAsync("SynergySnapshot", _store.GetSnapshot());
        await base.OnConnectedAsync();
    }

    public async Task TriggerBuzzword(string phraseKey, string? displayName)
    {
        var item = _store.RecordClick(phraseKey, displayName);
        if (item is null) return;
        var snapshot = _store.GetSnapshot();
        await Clients.All.SendAsync("SynergyUpdate", new { latest = item, snapshot });
    }
}
