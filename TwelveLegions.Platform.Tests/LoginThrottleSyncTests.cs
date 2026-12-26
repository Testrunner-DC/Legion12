using System.Diagnostics;
using System.Reflection;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

public sealed class LoginThrottleSyncTests(ITestOutputHelper output)
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly Type Store = typeof(L12PlatformStore);

    [Theory]
    [InlineData("UTF-8", 2048)]
    [InlineData("UTF-16le", 4)]
    [InlineData("UTF-8", 0)]
    public void UnchangedRowsStayUntouchedAndOnlyStaleKeysAreDeleted(string encoding, int count)
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        Execute(db, $"PRAGMA encoding='{encoding}';");
        Store.GetMethod("InitializeLoginThrottleSchema", Flags)!.Invoke(null, [db]);
        Execute(db, $"""
            WITH RECURSIVE seq(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM seq WHERE n<{count})
            INSERT INTO login_throttles
            SELECT printf('c:%064x',n),1,'2026-01-01T00:00:00.0000000+00:00',
                   '2026-01-01T00:01:00.0000000+00:00',
                   CASE WHEN n%2=0 THEN '2026-01-01T00:03:00.0000000+00:00' END
            FROM seq WHERE n<={count};
            """);
        var rows = Store.GetMethod("ReadLoginThrottleRows", Flags)!.Invoke(null, [db, null]);
        var sync = Store.GetMethod("SynchronizeLoginThrottleRows", Flags)!;
        Execute(db, """
            UPDATE login_throttles SET window_started_utc='2026-01-01T08:00:00.0000000+08:00'
                WHERE key=printf('c:%064x',1);
            INSERT INTO login_throttles VALUES('stale',2,'2026-01-01','2026-01-02',NULL);
            CREATE TRIGGER guard_unchanged BEFORE UPDATE ON login_throttles
                BEGIN SELECT RAISE(ABORT,'unexpected update'); END;
            """);
        using (var tx = db.BeginTransaction())
        {
            sync.Invoke(null, [db, tx, rows]);
            tx.Commit();
        }
        Assert.Equal(count, Count(db));
        var profile = Environment.GetEnvironmentVariable("L12_TEST_THROTTLE_PROFILE") == "1";
        var samples = new List<(double Time, long Bytes)>();
        for (int i = 0; i < (profile ? 24 : 1); i++)
        {
            using var tx = db.BeginTransaction();
            var before = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            sync.Invoke(null, [db, tx, rows]);
            samples.Add((Stopwatch.GetElapsedTime(start).TotalMilliseconds, GC.GetAllocatedBytesForCurrentThread() - before));
            tx.Commit();
        }
        if (profile)
        {
            var timed = samples.Skip(4).OrderBy(x => x.Time).ToArray();
            output.WriteLine($"ThrottleSync {encoding} rows={count} samples={timed.Length} medianMs={timed[9].Time:F3} p95Ms={timed[18].Time:F3} medianBytes={timed.Select(x => x.Bytes).Order().ElementAt(9)}");
        }
        Execute(db, """
            DROP TRIGGER guard_unchanged;
            UPDATE login_throttles SET failure_count=3,locked_until_utc=NULL;
            """);
        using (var tx = db.BeginTransaction())
        {
            sync.Invoke(null, [db, tx, rows]);
            tx.Commit();
        }
        Assert.Equal(count, Count(db, "failure_count=1"));
        Assert.Equal(count / 2, Count(db, "locked_until_utc IS NOT NULL"));
    }

    [Fact]
    public void MalformedObsoleteDateBlocksOrdinaryContentSave()
    {
        var root = Directory.CreateTempSubdirectory("l12-throttle-");
        {
            var store = new L12PlatformStore(Path.Combine(root.FullName, "platform.json"));
            store.SetContent("rules.notice", "before");
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder
                { DataSource = store.TransactionalStoragePath, Pooling = false }.ToString());
            db.Open();
            Execute(db, "INSERT INTO login_throttles VALUES('obsolete',2,'2026-01-01','bad-date',NULL);");
            Assert.ThrowsAny<L12PlatformStorageUnavailableException>(() => store.SetContent("rules.notice", "after"));
            Assert.Equal(1, Count(db));
            Assert.Equal("before", store.GetContent("rules.notice"));
        }
        root.Delete(true); // Keep a failed case for diagnosis.
    }

    private static long Count(SqliteConnection db, string predicate = "1")
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = $"SELECT count(*) FROM login_throttles WHERE {predicate};";
        return (long)cmd.ExecuteScalar()!;
    }

    private static void Execute(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
