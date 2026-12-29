using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    private static readonly TimeSpan CleanupTimeZone = TimeSpan.FromHours(8);
    private static readonly TimeSpan CleanupStartWindow = TimeSpan.FromMinutes(15);
    private readonly SemaphoreSlim _dailyStorageMaintenanceGate = new(1, 1);
    private long _nextDailyStorageCheckUtcTicks;
    internal TimeOnly StorageCleanupTime { get; set; } = ReadCleanupTime();
    internal TimeSpan StorageCleanupBudget { get; set; } = ReadCleanupBudget();

    private static TimeOnly ReadCleanupTime()
    {
        var value = Environment.GetEnvironmentVariable("L12_STORAGE_CLEANUP_TIME");
        if (string.IsNullOrWhiteSpace(value)) return new TimeOnly(4, 0);
        return TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var time) ? time
            : throw new InvalidOperationException("L12_STORAGE_CLEANUP_TIME 必须为北京时间 HH:mm");
    }

    private static TimeSpan ReadCleanupBudget()
    {
        var value = Environment.GetEnvironmentVariable("L12_STORAGE_CLEANUP_BUDGET_SECONDS");
        if (string.IsNullOrWhiteSpace(value)) return TimeSpan.FromSeconds(10);
        return int.TryParse(value, out var seconds) && seconds is >= 1 and <= 60
            ? TimeSpan.FromSeconds(seconds)
            : throw new InvalidOperationException("L12_STORAGE_CLEANUP_BUDGET_SECONDS 必须为 1–60");
    }

    internal DateTimeOffset NextStorageCleanupUtc(DateTimeOffset now)
    {
        var local = now.ToOffset(CleanupTimeZone);
        var start = new DateTimeOffset(local.Date + StorageCleanupTime.ToTimeSpan(), CleanupTimeZone);
        return (start > now ? start : start.AddDays(1)).ToUniversalTime();
    }

    internal static async Task<bool> RunStorageSlicesAsync(DateTimeOffset now,
        IReadOnlyList<(string Name, Func<CancellationToken,Task> Run)> work,
        CancellationToken cancellationToken, int offset = 0, Func<bool>? shouldYield = null,
        Action<string, string, long>? observe = null)
    {
        if (work.Count == 0) return false;
        var pending = false;
        var first = (DateOnly.FromDateTime(now.ToOffset(CleanupTimeZone).Date).DayNumber + offset) % work.Count;
        // Rotate the first consumer of the fixed total budget; a busy replay task must not
        // permanently starve audit expiry (or vice versa). Never parallelize SQLite writers.
        for (var step = 0; step < work.Count; step++)
        {
            if (cancellationToken.IsCancellationRequested || shouldYield?.Invoke() == true)
            {
                for (int skip = step; skip < work.Count; skip++)
                    observe?.Invoke(work[(first + skip) % work.Count].Name,
                        cancellationToken.IsCancellationRequested ? "not-started" : "yielded", 0);
                cancellationToken.ThrowIfCancellationRequested();
                return true;
            }
            var item = work[(first + step) % work.Count];
            using var slice = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            slice.CancelAfter(TimeSpan.FromSeconds(3));
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            var result = "returned";
            try
            {
                await item.Run(slice.Token);
                if (slice.IsCancellationRequested) result = "returned-after-cancel";
            }
            catch (OperationCanceledException) when (slice.IsCancellationRequested)
            {
                result = cancellationToken.IsCancellationRequested ? "interrupted" : "slice-timeout";
            }
            catch (Exception error)
            {
                result = "failed";
                L12Log.Error("matchrecorder-storagemaintenance", $"{item.Name} deferred to next daily window: {error.GetType().Name}");
            }
            finally
            {
                pending |= result != "returned";
                // A successful callback may have no due work. Don't claim that data was purged.
                var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started);
                observe?.Invoke(item.Name, result, (long)elapsed.TotalMilliseconds);
                L12Log.Info("matchrecorder-storagemaintenance", $"Slice {item.Name} result={result} elapsedMs={elapsed.TotalMilliseconds:F1}");
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return pending;
    }

    private readonly Dictionary<string, object> _sliceResults = new();
    private readonly Dictionary<string, object> _sliceProgress = new();
    private bool _sliceFailed;
    internal void ReportStorageProgress(string name, object progress) => _sliceProgress[name] = progress;

    internal void ObserveStorageSlice(string name, string result, long elapsedMs)
    {
        _sliceResults[name] = new { result, elapsedMs };
        _sliceFailed |= result == "failed";
    }

    private bool _storageBacklog;
    private bool _storageMismatch;
    private sealed record Sweep(DateTimeOffset Window, string Outcome);
    private volatile Sweep? _lastSweep;

    private async Task LoadMaintenanceResultAsync(SqliteConnection connection)
    {
        using var inspect = connection.CreateCommand();
        inspect.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name='storage_daily_maintenance'";
        if (await inspect.ExecuteScalarAsync() is null) return;
        inspect.CommandText = "SELECT window_utc, outcome FROM storage_daily_maintenance WHERE singleton_id=1";
        await using var reader = await inspect.ExecuteReaderAsync();
        if (await reader.ReadAsync() && TryParseUtc(reader.GetString(0), out var window))
            _lastSweep = new(window, reader.GetString(1));
    }

    internal L12ServerStorageView WithMaintenanceStatus(L12ServerStorageView view)
    {
        var sweep = _lastSweep;
        if (sweep is null) return view;
        var late = view.ObservedAt > sweep.Window.AddDays(1).Add(CleanupStartWindow);
        var message = sweep.Outcome switch
        {
            "window-completed" => late ? "已错过最近一次清理窗口" : "",
            "budget-exhausted" => "清理耗尽本轮预算",
            "backlog" => "清理仍有积压",
            "mismatch" => "单卡汇总不符，已保留明细",
            "running" => "上次清理缺少完成记录",
            _ => "清理中断或失败"
        };
        var stamp = sweep.Window.ToOffset(CleanupTimeZone).ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
        if (message.Length == 0)
            return view with { Conclusion = view.Conclusion + $" · {stamp} 清理窗口已执行" };
        return view with {
            Health = view.Health == "healthy" ? "warning" : view.Health,
            Conclusion = view.Conclusion + $" · {stamp} {message}",
            RecommendedAction = "核对清理记录和下次低峰处理结果。" +
                (view.Health == "healthy" ? "" : view.RecommendedAction)
        };
    }
    private bool _inStorageWindow;
    private bool _yieldedToGameplay;

    // Only the daily owner uses this latch. Never interrupt a transaction or
    // release its lease early. Once busy, leave the rest of this pass pending.
    internal bool DeferStorageForGameplay()
    {
        if (!_inStorageWindow) return false;
        if (_yieldedToGameplay) return true;
        if (InactivityWriteAvailable) return false;
        _yieldedToGameplay = true;
        RequestStorageContinuation();
        L12Log.Info("matchrecorder-storagemaintenance", "Storage work deferred for foreground writer");
        return true;
    }
    internal int StorageSliceOffset { get; private set; }
    internal void RequestStorageContinuation() => _storageBacklog = true;

    // 正常定时调用只有时钟比较；只在低峰窗口访问计划表。先持久化当天领取记录，
    // 只有未完成的批次可在原窗口内隔分钟续跑。已完成、运行中和异常退出的领取不可重复。
    internal async Task<bool> RunDailyStorageMaintenanceIfDueAsync(
        Func<CancellationToken, Task> work, DateTimeOffset? utcNow = null,
        CancellationToken cancellationToken = default)
    {
        var now = (utcNow ?? _utcNow()).ToUniversalTime();
        if (now.UtcDateTime.Ticks < Volatile.Read(ref _nextDailyStorageCheckUtcTicks)) return false;
        var local = now.ToOffset(CleanupTimeZone);
        var start = new DateTimeOffset(local.Date + StorageCleanupTime.ToTimeSpan(), CleanupTimeZone)
            .ToUniversalTime();
        if (now < start || now >= start.Add(CleanupStartWindow))
        {
            Volatile.Write(ref _nextDailyStorageCheckUtcTicks, NextStorageCleanupUtc(now).UtcDateTime.Ticks);
            return false;
        }
        await _dailyStorageMaintenanceGate.WaitAsync(cancellationToken);
        try
        {
            if (now.UtcDateTime.Ticks < Volatile.Read(ref _nextDailyStorageCheckUtcTicks)) return false;
            // This is advisory, not a lock over the sweep. Busy foreground writers
            // retain priority. Retry only on a subsequent tick inside the original
            // window, without consuming today's durable claim or queuing a writer.
            if (!InactivityWriteAvailable) return false;
            await using var connection = await OpenWriteConnectionAsync(cancellationToken);
            if (!InactivityWriteAvailable) return false;
            var schema = connection.CreateCommand();
            schema.CommandText = """
                CREATE TABLE IF NOT EXISTS storage_daily_maintenance (
                    singleton_id INTEGER PRIMARY KEY CHECK(singleton_id=1),
                    day_key TEXT NOT NULL, window_utc TEXT NOT NULL, started_utc TEXT NOT NULL,
                    finished_utc TEXT, outcome TEXT NOT NULL);
                """;
            await schema.ExecuteNonQueryAsync(cancellationToken);
            var claim = connection.CreateCommand();
            claim.CommandText = """
                INSERT INTO storage_daily_maintenance(singleton_id,day_key,window_utc,started_utc,outcome)
                VALUES(1,$day,$window,$now,'running')
                ON CONFLICT(singleton_id) DO UPDATE SET day_key=excluded.day_key,window_utc=excluded.window_utc,
                    started_utc=excluded.started_utc,finished_utc=NULL,outcome='running'
                WHERE storage_daily_maintenance.day_key < excluded.day_key
                   OR (storage_daily_maintenance.window_utc=excluded.window_utc
                       AND storage_daily_maintenance.outcome IN ('budget-exhausted','backlog')
                       AND julianday(storage_daily_maintenance.started_utc)<=julianday(excluded.started_utc,'-1 minute'));
                """;
            claim.Parameters.AddWithValue("$window", start.ToString("O"));
            claim.Parameters.AddWithValue("$day", local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            claim.Parameters.AddWithValue("$now", now.ToString("O"));
            var claimed = await claim.ExecuteNonQueryAsync(cancellationToken) == 1;
            Volatile.Write(ref _nextDailyStorageCheckUtcTicks, start.AddDays(1).UtcDateTime.Ticks);
            if (!claimed)
            {
                Volatile.Write(ref _nextDailyStorageCheckUtcTicks, now.AddMinutes(1).UtcTicks);
                return false;
            }
            _yieldedToGameplay = false;
            _storageBacklog = false;
            _storageMismatch = false;
            _sliceResults.Clear();
            _sliceProgress.Clear();
            _sliceFailed = false;
            StorageSliceOffset = (int)(now - start).TotalMinutes;

            var outcome = "window-completed";
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            budget.CancelAfter(StorageCleanupBudget);
            try
            {
                _inStorageWindow = true;
                await work(budget.Token);
                budget.Token.ThrowIfCancellationRequested();
                if (_sliceFailed) outcome = "failed";
                else if (_storageBacklog) outcome = "backlog";
                else if (_storageMismatch) outcome = "mismatch";
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && budget.IsCancellationRequested)
            {
                outcome = "budget-exhausted";
            }
            catch
            {
                outcome = cancellationToken.IsCancellationRequested ? "interrupted" : "failed";
                throw;
            }
            finally
            {
                _inStorageWindow = false;
                using var transaction = connection.BeginTransaction();
                using var finish = connection.CreateCommand();
                finish.Transaction = transaction;
                finish.CommandText = """
                    UPDATE storage_daily_maintenance SET finished_utc=$now,outcome=$outcome
                    WHERE singleton_id=1 AND window_utc=$window AND started_utc=$started;
                    """;
                finish.Parameters.AddWithValue("$now", _utcNow().ToUniversalTime().ToString("O"));
                finish.Parameters.AddWithValue("$outcome", outcome);
                finish.Parameters.AddWithValue("$window", start.ToString("O"));
                finish.Parameters.AddWithValue("$started", now.ToString("O"));
                if (await finish.ExecuteNonQueryAsync(CancellationToken.None) != 1)
                    throw new InvalidOperationException("Storage claim changed");
                using var detail = connection.CreateCommand();
                detail.Transaction = transaction;
                detail.CommandText = """
                    CREATE TABLE IF NOT EXISTS storage_daily_detail(
                        singleton_id INTEGER PRIMARY KEY CHECK(singleton_id=1), detail_json TEXT NOT NULL);
                    INSERT INTO storage_daily_detail(singleton_id,detail_json) VALUES(1,$detail)
                        ON CONFLICT(singleton_id) DO UPDATE SET detail_json=excluded.detail_json;
                    """;
                detail.Parameters.AddWithValue("$detail", System.Text.Json.JsonSerializer.Serialize(new
                {
                    started = now, outcome, budgetMs = StorageCleanupBudget.TotalMilliseconds,
                    yielded = _yieldedToGameplay, mismatch = _storageMismatch, backlog = _storageBacklog,
                    results = _sliceResults, progress = _sliceProgress
                }));
                await detail.ExecuteNonQueryAsync(CancellationToken.None);
                transaction.Commit();
                _lastSweep = new(start, outcome);
                var next = start.AddDays(1);
                if ((outcome is "backlog" or "budget-exhausted") && now.AddMinutes(1) < start + CleanupStartWindow)
                    next = now.AddMinutes(1);
                Volatile.Write(ref _nextDailyStorageCheckUtcTicks, next.UtcTicks);
                var status = $"Daily storage cleanup: windowUtc={start:O};outcome={outcome};nextUtc={next:O}";
                if (outcome == "window-completed") L12Log.Info("matchrecorder-storagemaintenance", status);
                else L12Log.Warn("matchrecorder-storagemaintenance", status);
            }
            return true;
        }
        finally { _dailyStorageMaintenanceGate.Release(); }
    }
}
