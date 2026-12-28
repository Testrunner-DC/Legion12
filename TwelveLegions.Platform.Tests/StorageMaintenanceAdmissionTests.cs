using Microsoft.Data.Sqlite;
using System.Reflection;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

public sealed class StorageMaintenanceAdmissionTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(15, false)]
    public async Task ForegroundWriterDefersClaimWithoutCreatingDatabase(int minutes, bool allowed)
    {
        var path = Path.Combine(Path.GetTempPath(), "l12-storage-priority", Guid.NewGuid().ToString("N"), "matches.db");
        var now = new DateTimeOffset(2026,12,28,4,0,0,TimeSpan.FromHours(8));
        await using var recorder = new MatchRecorder(path) { StorageCleanupTime = new TimeOnly(4,0) };
        var gate = (SemaphoreSlim)typeof(MatchRecorder).GetField("_appendWriteGate",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(recorder)!;
        int runs = 0;
        Task Work(CancellationToken token) { runs++; return Task.CompletedTask; }
        await gate.WaitAsync();
        try
        {
            Assert.False(await recorder.RunDailyStorageMaintenanceIfDueAsync(Work, now).WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.False(File.Exists(path));
        }
        finally { gate.Release(); }
        Assert.Equal(allowed, await recorder.RunDailyStorageMaintenanceIfDueAsync(Work, now.AddMinutes(minutes)));
        Assert.False(await recorder.RunDailyStorageMaintenanceIfDueAsync(Work, now.AddMinutes(minutes + 1)));
        Assert.Equal(allowed ? 1 : 0, runs);
    }

    [Fact]
    public async Task LastConsumerReturningAfterCancellationCannotMarkWindowCompleted()
    {
        var path = Path.Combine(Path.GetTempPath(), "l12-storage-priority", Guid.NewGuid().ToString("N"), "matches.db");
        var now = new DateTimeOffset(2026,12,28,4,0,0,TimeSpan.FromHours(8));
        await using var recorder = new MatchRecorder(path) {
            StorageCleanupTime = new TimeOnly(4,0), StorageCleanupBudget = TimeSpan.FromMilliseconds(100)
        };
        Assert.True(await recorder.RunDailyStorageMaintenanceIfDueAsync(async token =>
        {
            try { await Task.Delay(Timeout.Infinite, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }, now));
        await using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        await db.OpenAsync();
        var query = db.CreateCommand();
        query.CommandText = "SELECT outcome FROM storage_daily_maintenance;";
        Assert.Equal("budget-exhausted", await query.ExecuteScalarAsync());
    }

    [Fact]
    public async Task FinalSlicePropagatesCancellationEvenWhenItReturnsNormally()
    {
        using var budget = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            MatchRecorder.RunStorageSlicesAsync(DateTimeOffset.UtcNow, [("fixture", _ =>
            {
                budget.Cancel();
                return Task.CompletedTask;
            })], budget.Token));
    }
}
