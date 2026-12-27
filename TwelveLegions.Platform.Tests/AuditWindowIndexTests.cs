using System.Reflection;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

public sealed class AuditWindowIndexTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CurrentSchemaCoversWindowTieOrderAndPreservesLegacyRows(bool legacy)
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        var initialize = typeof(L12PlatformStore).GetMethod("InitializeStorageSchema",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        if (legacy)
        {
            Execute(db, """
                CREATE TABLE admin_audit_events(id TEXT PRIMARY KEY,created_utc TEXT NOT NULL,
                    category TEXT NOT NULL,outcome TEXT NOT NULL,actor_id TEXT NOT NULL,
                    command_id TEXT,correlation_id TEXT,payload_json TEXT NOT NULL,payload_sha256 TEXT NOT NULL);
                CREATE INDEX ix_admin_audit_created ON admin_audit_events(created_utc DESC);
                """);
        }
        else initialize.Invoke(null, [db]);
        // Query fixture only. The ledger payload validator is covered by its own suite.
        Execute(db, """
            WITH RECURSIVE n(i) AS (VALUES(0) UNION ALL SELECT i+1 FROM n WHERE i<5001)
            INSERT INTO admin_audit_events
            SELECT printf('%08d',i),'2026-01-01T00:00:00.0000000+00:00','admin','succeeded',
                'fixture',NULL,NULL,'{}','fixture-checksum' FROM n;
            """);
        var before = Read(db, "SELECT id||payload_json||payload_sha256 FROM admin_audit_events ORDER BY id");
        initialize.Invoke(null, [db]);
        initialize.Invoke(null, [db]);
        Assert.Equal(before, Read(db, "SELECT id||payload_json||payload_sha256 FROM admin_audit_events ORDER BY id"));
        Assert.Empty(Read(db, "SELECT name FROM sqlite_master WHERE name='ix_admin_audit_created'"));
        Assert.Equal(new[] { "created_utc", "id" },
            Read(db, "SELECT name FROM pragma_index_info('ix_admin_audit_created_id') ORDER BY seqno"));
        // An older binary recreates its old index without changing table format.
        Execute(db, "CREATE INDEX IF NOT EXISTS ix_admin_audit_created ON admin_audit_events(created_utc DESC);");
        initialize.Invoke(null, [db]);
        Assert.Empty(Read(db, "SELECT name FROM sqlite_master WHERE name='ix_admin_audit_created'"));
        Assert.Equal(before, Read(db, "SELECT id||payload_json||payload_sha256 FROM admin_audit_events ORDER BY id"));
        const string window = "SELECT id FROM admin_audit_events ORDER BY created_utc DESC,id DESC LIMIT 5000";
        Assert.Equal(Enumerable.Range(2, 5000).Reverse().Select(i => i.ToString("D8")), Read(db, window));
        using var cmd = db.CreateCommand();
        cmd.CommandText = "EXPLAIN QUERY PLAN " +
            "SELECT id,created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256 " +
            "FROM admin_audit_events ORDER BY created_utc DESC,id DESC LIMIT 5000";
        using var r = cmd.ExecuteReader();
        var plan = new List<string>();
        while (r.Read()) plan.Add(r.GetString(3));
        Assert.Contains(plan, row => row.Contains("ix_admin_audit_created_id", StringComparison.Ordinal));
        Assert.DoesNotContain(plan, row => row.Contains("TEMP B-TREE", StringComparison.OrdinalIgnoreCase));
    }

    private static string[] Read(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = sql;
        using var r = cmd.ExecuteReader(); var rows = new List<string>();
        while (r.Read()) rows.Add(r.GetString(0));
        return rows.ToArray();
    }
    private static void Execute(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery();
    }
}
