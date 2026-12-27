using System.Collections;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

public sealed class RowSynchronizationBatchTests(ITestOutputHelper output)
{
    private static readonly Type Store = typeof(L12PlatformStore);
    private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Static;

    [Theory]
    [InlineData(false, "UTF-8", false)]
    [InlineData(false, "UTF-8", true)]
    [InlineData(true, "UTF-8", false)]
    [InlineData(true, "UTF-8", true)]
    [InlineData(false, "UTF-16le", false)]
    [InlineData(false, "UTF-16le", true)]
    [InlineData(true, "UTF-16le", false)]
    [InlineData(true, "UTF-16le", true)]
    public void ChangedRowsKeepDistinctValuesAndRollBackTogether(bool sessions, string encoding, bool insert)
    {
        using var db = Open(sessions, encoding, 32);
        var rows = Read(db, sessions);
        Mutate(rows, sessions);
        if (insert) Execute(db, sessions ? "DELETE FROM account_sessions" : "DELETE FROM login_throttles");
        var before = Dump(db, sessions);
        using (var tx = db.BeginTransaction())
        {
            Sync(db, tx, sessions, rows);
            // Dispose without commit must undo every update.
        }
        Assert.Equal(before, Dump(db, sessions));
        using (var tx = db.BeginTransaction()) { Sync(db, tx, sessions, rows); tx.Commit(); }
        Assert.NotEqual(before, Dump(db, sessions));
        var after = Read(db, sessions);
        for (var i = 0; i < rows.Count; i++)
        {
            var a = rows[i]!; var b = after[i]!;
            foreach (var prop in a.GetType().GetProperties())
                Assert.Equal(prop.GetValue(a), prop.GetValue(b));
        }
        var changed = Dump(db, sessions);
        using (var tx = db.BeginTransaction()) { Sync(db, tx, sessions, rows); tx.Commit(); }
        Assert.Equal(changed, Dump(db, sessions));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedLaterRowDoesNotPartiallyCommitEarlierWrites(bool sessions)
    {
        using var db = Open(sessions, "UTF-8", 32);
        var rows = Read(db, sessions);
        Mutate(rows, sessions);
        var table = sessions ? "account_sessions" : "login_throttles";
        Execute(db, $"CREATE TRIGGER fail_later BEFORE UPDATE ON {table} WHEN NEW.{(sessions ? "id" : "key")}='0016' BEGIN SELECT RAISE(ABORT,'later row'); END;");
        var before = Dump(db, sessions);
        using (var tx = db.BeginTransaction())
        {
            var error = Assert.Throws<TargetInvocationException>(() => Sync(db, tx, sessions, rows));
            var sqlite = Assert.IsType<SqliteException>(error.InnerException);
            Assert.Equal(19, sqlite.SqliteErrorCode);
            Assert.Equal(1811, sqlite.SqliteExtendedErrorCode);
            Assert.Contains("later row", sqlite.Message);
        }
        Assert.Equal(before, Dump(db, sessions));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 2048)]
    [InlineData(true, 2048)]
    public void ProfileChangedRows(bool sessions, int count)
    {
        if (Environment.GetEnvironmentVariable("L12_TEST_ROW_BATCH_PROFILE") != "1") return;
        using var db = Open(sessions, "UTF-8", count);
        var rows = Read(db, sessions);
        var samples = new List<(double Ms, long Bytes)>();
        for (var i = 0; i < 24; i++)
        {
            Mutate(rows, sessions);
            using var tx = db.BeginTransaction();
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var at = Stopwatch.GetTimestamp();
            Sync(db, tx, sessions, rows);
            samples.Add((Stopwatch.GetElapsedTime(at).TotalMilliseconds, GC.GetAllocatedBytesForCurrentThread() - bytes));
            tx.Commit();
        }
        var timed = samples.Skip(4).OrderBy(x => x.Ms).ToArray();
        output.WriteLine($"ROW_BATCH sessions={sessions} count={count} medianMs={timed[9].Ms:F3} p95Ms={timed[18].Ms:F3} medianBytes={timed.Select(x => x.Bytes).Order().ElementAt(9)}");
        Assert.Equal(count, Read(db, sessions).Count);
    }

    private static SqliteConnection Open(bool sessions, string encoding, int count)
    {
        var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        Execute(db, $"PRAGMA encoding='{encoding}';");
        Store.GetMethod(sessions ? "InitializeAccountSessionSchema" : "InitializeLoginThrottleSchema", Flags)!.Invoke(null, [db]);
        for (var i = 0; i < count; i++)
        {
            var date = "2026-01-01T00:00:00.0000000+00:00";
            Execute(db, sessions
                ? $"INSERT INTO account_sessions VALUES('{i:D4}','hash-{i}','account-{i}','{date}','{date}',NULL,'password',{i});"
                : $"INSERT INTO login_throttles VALUES('{i:D4}',{i},'{date}','{date}',NULL);");
        }
        return db;
    }
    private static IList Read(SqliteConnection db, bool sessions)
        => (IList)Store.GetMethod(sessions ? "ReadAccountSessionRows" : "ReadLoginThrottleRows", Flags)!.Invoke(null, [db, null])!;
    private static void Sync(SqliteConnection db, SqliteTransaction tx, bool sessions, IList rows)
        => Store.GetMethod(sessions ? "SynchronizeAccountSessionRows" : "SynchronizeLoginThrottleRows", Flags)!.Invoke(null, [db, tx, rows]);
    private static void Mutate(IList rows, bool sessions)
    {
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i]!; var type = row.GetType();
            var number = type.GetProperty(sessions ? "PermissionVersion" : "FailureCount")!;
            number.SetValue(row, (int)number.GetValue(row)! + 1);
            var nullable = type.GetProperty(sessions ? "RevokedAt" : "LockedUntil")!;
            nullable.SetValue(row, nullable.GetValue(row) is null && i % 2 == 0
                ? new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero).AddMinutes(i) : null);
        }
    }
    private static string Dump(SqliteConnection db, bool sessions)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sessions ? "SELECT * FROM account_sessions ORDER BY id" : "SELECT * FROM login_throttles ORDER BY key";
        using var r = cmd.ExecuteReader();
        var parts = new List<string>();
        while (r.Read()) for (var i = 0; i < r.FieldCount; i++) parts.Add(r.GetValue(i).ToString()!);
        return string.Join("|", parts);
    }
    private static void Execute(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery();
    }
}
