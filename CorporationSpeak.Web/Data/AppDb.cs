using System.Globalization;
using Microsoft.Data.Sqlite;

namespace CorporationSpeak.Web.Data;

public sealed class AppDb
{
    public string ConnectionString { get; }

    public AppDb(IWebHostEnvironment env, IConfiguration config)
    {
        var configured = config.GetConnectionString("Default");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            ConnectionString = configured;
        }
        else
        {
            var dataDir = Path.Combine(env.ContentRootPath, "App_Data");
            Directory.CreateDirectory(dataDir);
            var dbPath = Path.Combine(dataDir, "corporationspeak.db");
            ConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Cache = SqliteCacheMode.Shared
            }.ToString();
        }
    }

    public SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(ConnectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode = WAL; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    public void Initialize()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS FaasSubscriptions (
                Id TEXT PRIMARY KEY,
                Url TEXT NOT NULL,
                Format TEXT NOT NULL,
                TimeZoneId TEXT NOT NULL,
                IntervalSeconds INTEGER NOT NULL,
                Persona TEXT NOT NULL,
                UnsubscribeToken TEXT NOT NULL UNIQUE,
                InboxId TEXT NULL,
                IsActive INTEGER NOT NULL DEFAULT 1,
                PauseReason TEXT NULL,
                UnsubscribeRequestedAtUtc TEXT NULL,
                CreatedAtUtc TEXT NOT NULL,
                ExpiresAtUtc TEXT NOT NULL,
                LastSentUtc TEXT NULL,
                LastFridayNotifiedDate TEXT NULL,
                WasFridayLastTick INTEGER NOT NULL DEFAULT 0,
                NonFridayCount INTEGER NOT NULL DEFAULT 0,
                FridayCount INTEGER NOT NULL DEFAULT 0,
                ConsecutiveFailures INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS FaasDeliveries (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SubscriptionId TEXT NOT NULL,
                InboxId TEXT NULL,
                SentAtUtc TEXT NOT NULL,
                IsFriday INTEGER NOT NULL,
                StatusCode INTEGER NOT NULL,
                LatencyMs INTEGER NOT NULL,
                PayloadJson TEXT NOT NULL,
                ErrorMessage TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_FaasDeliveries_SentAt ON FaasDeliveries(SentAtUtc DESC);
            CREATE INDEX IF NOT EXISTS IX_FaasDeliveries_Inbox ON FaasDeliveries(InboxId, Id DESC);

            CREATE TABLE IF NOT EXISTS StatusChecks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                TargetKey TEXT NOT NULL,
                TargetName TEXT NOT NULL,
                TargetUrl TEXT NOT NULL,
                CheckedAtUtc TEXT NOT NULL,
                StatusCode INTEGER NOT NULL,
                IsHealthy INTEGER NOT NULL,
                LatencyMs INTEGER NOT NULL,
                Summary TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_StatusChecks_Key ON StatusChecks(TargetKey, Id DESC);

            CREATE TABLE IF NOT EXISTS EnterpriseLicenses (
                LicenseKey TEXT PRIMARY KEY,
                CompanyName TEXT NOT NULL,
                Tier TEXT NOT NULL,
                Seats INTEGER NOT NULL,
                IssuedAtUtc TEXT NOT NULL,
                ActivationCount INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS CareerRejections (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                RoleTitle TEXT NOT NULL,
                ApplicantName TEXT NOT NULL,
                ApplicantEmail TEXT NOT NULL,
                Accomplishment TEXT NOT NULL,
                RejectionLetter TEXT NOT NULL,
                RejectedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS SynergyClicks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                PhraseKey TEXT NOT NULL,
                PhraseLabel TEXT NOT NULL,
                DisplayName TEXT NOT NULL,
                ClickedAtUtc TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS SynergyTotals (
                PhraseKey TEXT PRIMARY KEY,
                PhraseLabel TEXT NOT NULL,
                Count INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS HoldTickets (
                TicketId TEXT PRIMARY KEY,
                CustomerName TEXT NOT NULL,
                Topic TEXT NOT NULL,
                CurrentPosition INTEGER NOT NULL,
                BumpsCount INTEGER NOT NULL DEFAULT 0,
                JoinedAtUtc TEXT NOT NULL,
                LastPolledUtc TEXT NOT NULL,
                LastExcuse TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();

        SeedSynergyTotals(conn);
    }

    private static void SeedSynergyTotals(SqliteConnection conn)
    {
        var phrases = new (string Key, string Label)[]
        {
            ("circle-back", "Circle Back"),
            ("take-offline", "Take This Offline"),
            ("boil-ocean", "Boil the Ocean"),
            ("put-a-pin", "Put a Pin in It"),
            ("per-last-email", "Per My Last Email"),
            ("move-needle", "Move the Needle"),
            ("touch-base", "Touch Base"),
            ("synergize", "Synergize")
        };

        foreach (var (key, label) in phrases)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT OR IGNORE INTO SynergyTotals (PhraseKey, PhraseLabel, Count)
                VALUES ($key, $label, 0);
                """;
            cmd.Parameters.AddWithValue("$key", key);
            cmd.Parameters.AddWithValue("$label", label);
            cmd.ExecuteNonQuery();
        }
    }

    public static string IsoUtc(DateTimeOffset dto) =>
        dto.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    public static DateTimeOffset ParseUtc(string raw) =>
        DateTimeOffset.Parse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
