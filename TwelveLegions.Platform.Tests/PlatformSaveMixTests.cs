using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PlatformSaveMixTests(ITestOutputHelper output)
{
    private readonly record struct Sample(double TotalMs, double TransactionMs, long Allocated, long Updates, long Deletes);

    [Theory]
    [InlineData("empty")]
    [InlineData("small-change")]
    [InlineData("partial-expiry")]
    [InlineData("full-expiry")]
    [InlineData("mixed")]
    public async Task OrdinarySavePreservesActiveRowsAndRemovesExpiredRows(string workload)
    {
        bool measure = Environment.GetEnvironmentVariable("L12_TEST_SAVE_MIX") == "1";
        int rows = measure ? 2048 : 8;
        int keep = workload switch { "empty" or "full-expiry" => 0, "partial-expiry" => rows / 4, _ => rows };
        int expire = workload == "empty" ? 0 : rows - keep;
        int iterations = measure ? 24 : 2;
        var root = Directory.CreateTempSubdirectory("l12-save-mix-");
        {
            var path = Path.Combine(root.FullName, "platform.json");
            var seed = new L12PlatformStore(path);
            var account = seed.Register("localmix", "Password123!").Account!;
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder
                { DataSource = seed.TransactionalStoragePath, Pooling = false }.ToString());
            db.Open();
            var now = DateTimeOffset.UtcNow;
            AddRows(db, "c", keep, now);
            var store = new L12PlatformStore(path);
            long initial = store.StorageStatus().StorageRevision;
            var admin = new List<Sample>();
            var settings = new List<Sample>();
            for (int n = 0; n < iterations; n++)
            {
                // SQL setup is outside the sample. The stale rows are absent from the
                // in-memory generation, as they would be after pruning.
                if (expire > 0) AddRows(db, "u", expire, now.AddDays(-2));
                if (workload == "small-change")
                    Execute(db, "UPDATE login_throttles SET failure_count=2 WHERE key=printf('c:%064x',1);");
                var value = $"entry-{n}";
                void SaveContent() => store.SetContent("rules.notice", value);
                if (workload == "mixed")
                {
                    var volume = n % 2 == 0 ? 0.23 : 0.67;
                    var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    async Task<Sample> Run(Action action)
                    {
                        await start.Task;
                        return Measure(action);
                    }
                    var a = Run(SaveContent);
                    var b = Run(() => store.ApplyAudioPreferences(account.Id, new(SfxVolume: volume)));
                    start.SetResult();
                    await Task.WhenAll(a, b);
                    admin.Add(await a);
                    settings.Add(await b);
                }
                else admin.Add(Measure(SaveContent));
                Assert.Equal(keep, Scalar(db, "SELECT count(*) FROM login_throttles;"));
                Assert.Equal(keep, Scalar(db, "SELECT count(*) FROM login_throttles WHERE key LIKE 'c:%' AND failure_count=1;"));
            }
            var recovered = new L12PlatformStore(path);
            Assert.Equal(initial + admin.Count + settings.Count, recovered.StorageStatus().StorageRevision);
            Assert.Equal($"entry-{iterations - 1}", recovered.GetContent("rules.notice"));
            if (settings.Count > 0) Assert.Equal(0.67, recovered.Account(account.Id)!.AudioPreferences!.SfxVolume);
            if (measure)
            {
                Report(workload, "Admin", admin);
                if (settings.Count > 0) Report(workload, "Settings", settings);
            }
        }
        root.Delete(true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActualLoginPrunesExpiredBucketsButPreservesLockedAndCurrentKeys(bool success)
    {
        var root = Directory.CreateTempSubdirectory("l12-prune-mix-");
        {
            var path = Path.Combine(root.FullName, "platform.json");
            var seed = new L12PlatformStore(path);
            Assert.True(seed.Register("localmix", "Password123!").Success);
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder
                { DataSource = seed.TransactionalStoragePath, Pooling = false }.ToString());
            db.Open();
            var now = DateTimeOffset.UtcNow;
            AddRows(db, "u", 16, now.AddDays(-2));
            AddRows(db, "c", 2, now);
            using (var protect = db.CreateCommand())
            {
                protect.CommandText = "UPDATE login_throttles SET locked_until_utc=$future WHERE key=printf('u:%064x',1);";
                protect.Parameters.AddWithValue("$future", now.AddHours(1).ToString("O", CultureInfo.InvariantCulture));
                Assert.Equal(1, protect.ExecuteNonQuery());
            }
            var store = new L12PlatformStore(path);
            Assert.Equal(success, store.Login("localmix", success ? "Password123!" : "wrong").Success);
            // A denial creates two current buckets. It must not remove the two active
            // synthetic buckets or the old one still carrying a future lock.
            Assert.Equal(success ? 3 : 5, Scalar(db, "SELECT count(*) FROM login_throttles;"));
            Assert.Equal(1, Scalar(db, "SELECT count(*) FROM login_throttles WHERE key=printf('u:%064x',1) AND locked_until_utc IS NOT NULL;"));
            Assert.Equal(2, Scalar(db, "SELECT count(*) FROM login_throttles WHERE key IN (printf('c:%064x',1),printf('c:%064x',2));"));
            Assert.Equal(0, Scalar(db, "SELECT count(*) FROM login_throttles WHERE key=printf('u:%064x',2);"));
        }
        root.Delete(true);
    }

    [Fact]
    public void DamagedDateInLastStaleRowBlocksTheWholeSave()
    {
        var root = Directory.CreateTempSubdirectory("l12-stale-date-");
        {
            var store = new L12PlatformStore(Path.Combine(root.FullName, "platform.json"));
            using var db = new SqliteConnection(new SqliteConnectionStringBuilder
                { DataSource = store.TransactionalStoragePath, Pooling = false }.ToString());
            db.Open();
            AddRows(db, "c", 4, DateTimeOffset.UtcNow.AddDays(-2));
            Execute(db, "UPDATE login_throttles SET locked_until_utc='bad' WHERE key=printf('c:%064x',4);");
            var before = store.StorageStatus().StorageRevision;
            Assert.ThrowsAny<L12PlatformStorageUnavailableException>(() => store.SetContent("rules.notice", "rejected"));
            Assert.Equal(4, Scalar(db, "SELECT count(*) FROM login_throttles;"));
            Assert.Equal(before, Scalar(db, "SELECT storage_revision FROM platform_state;"));
        }
        root.Delete(true);
    }

    private static Sample Measure(Action action)
    {
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        action();
        double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var sql = scope.Complete();
        Assert.Equal(1, sql.Connections);
        Assert.Equal(0, sql.InstrumentationErrors);
        return new Sample(elapsed, sql.TransactionNanoseconds / 1e6, allocated, sql.UpdateRows, sql.DeleteRows);
    }

    private void Report(string workload, string entry, List<Sample> samples)
    {
        var timed = samples.Skip(4).OrderBy(x => x.TotalMs).ToArray();
        var tx = timed.Select(x => x.TransactionMs).Order().ToArray();
        var outside = timed.Select(x => x.TotalMs - x.TransactionMs).Order().ToArray();
        output.WriteLine(FormattableString.Invariant(
            $"SaveMix {workload} {entry} n={timed.Length} median={timed[9].TotalMs:F3} p95={timed[18].TotalMs:F3} txMedian={tx[9]:F3} tx95={tx[18]:F3} outside95={outside[18]:F3} bytes={timed.Select(x => x.Allocated).Order().ElementAt(9)} deletes={timed[9].Deletes} updates={timed[9].Updates}"));
    }

    private static void AddRows(SqliteConnection db, string kind, int count, DateTimeOffset stamp)
    {
        if (count == 0) return;
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            WITH RECURSIVE seq(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM seq WHERE n<$count)
            INSERT INTO login_throttles
            SELECT $kind||printf(':%064x',n),1,$stamp,$stamp,NULL FROM seq;
            """;
        cmd.Parameters.AddWithValue("$kind", kind);
        cmd.Parameters.AddWithValue("$count", count);
        cmd.Parameters.AddWithValue("$stamp", stamp.ToString("O", CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();
    }

    private static void Execute(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static long Scalar(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        return (long)cmd.ExecuteScalar()!;
    }
}
