using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    // The production operator creates this regular file in root-owned /run only
    // after checking the live commit. No HTTP trigger or persistent enable flag.
    internal static bool ValidAuditRequest(string release, string directory, string text,
        DateTimeOffset written, DateTimeOffset now)
        => release.Length == 40 && release.All(char.IsAsciiHexDigit)
            && directory.StartsWith("/opt/legion12-releases/" + release + "-", StringComparison.Ordinal)
            && directory.EndsWith("/publish", StringComparison.Ordinal)
            && text.Length == 73 && text.StartsWith(release + " ", StringComparison.Ordinal)
            && Guid.TryParseExact(text.AsSpan(41), "N", out _)
            && written <= now && now - written < TimeSpan.FromMinutes(45);

    internal async Task CheckAuditCatchUpAsync(CancellationToken token)
    {
        const string signal = "/run/legion12-audit-catchup.request";
        if (!OperatingSystem.IsLinux() || _platform is null || !File.Exists(signal)) return;
        var request = new FileInfo(signal);
        var now = _utcNow();
        if (request.LinkTarget is not null || request.Length != 73 ||
            (File.GetUnixFileMode(signal) & (UnixFileMode.OtherWrite | UnixFileMode.GroupWrite)) != 0) return;
        var text = await File.ReadAllTextAsync(signal, token);
        if (!ValidAuditRequest(L12RuntimeBuildVersion.Capture().ServerRelease,
                Environment.CurrentDirectory, text, request.LastWriteTimeUtc, now)) return;
        if (!TryDeploymentGuard(admission: true, out var guard)) return;
        using var deployment = guard;
        bool Busy() => !_recorder.InactivityWriteAvailable || _rooms.Values.Any(room => room.Game is not null);
        if (Busy() || _platform.EffectiveOperationsPolicy().Maintenance.Active) return;
        await _recorder.RunAuditCatchUpAsync(text, now, Busy, async (cursor, ct) =>
        {
            var holds = await _recorder.ReadAuditRetentionHoldsAsync(ct);
            if (Busy()) return new L12AuditLifecycleResult(0, 0, 0, cursor, Deferred: true);
            return _platform.RunAuditLifecycle(now, holds, ct, Busy, cursor);
        }, token);
    }
}

public sealed partial class MatchRecorder
{
    // Keep the operator receipt distinct from the natural window. One bounded
    // pass per minute. A crash in "running" requires inspection, never replay.
    internal async Task RunAuditCatchUpAsync(string request, DateTimeOffset now, Func<bool> busy,
        Func<long, CancellationToken, Task<L12AuditLifecycleResult>> work, CancellationToken token)
    {
        if (busy() || !_dailyStorageMaintenanceGate.Wait(0)) return;
        try
        {
            if (busy()) return;
            await using var connection = await OpenWriteConnectionAsync(token, inactivityMaintenance: true);
            using var schema = connection.CreateCommand();
            schema.CommandText = """
                CREATE TABLE IF NOT EXISTS storage_audit_catchup(
                    singleton_id INTEGER PRIMARY KEY CHECK(singleton_id=1), request TEXT NOT NULL,
                    started_utc TEXT NOT NULL, finished_utc TEXT, outcome TEXT NOT NULL,
                    cursor INTEGER NOT NULL, passes INTEGER NOT NULL, scanned INTEGER NOT NULL,
                    archived INTEGER NOT NULL, mirrors INTEGER NOT NULL);
                """;
            await schema.ExecuteNonQueryAsync(token);
            if (busy()) return;
            using var claim = connection.CreateCommand();
            claim.CommandText = """
                INSERT INTO storage_audit_catchup VALUES(1,$request,$now,NULL,'running',0,1,0,0,0)
                ON CONFLICT(singleton_id) DO UPDATE SET
                    cursor=CASE WHEN request=$request THEN cursor ELSE 0 END,
                    passes=CASE WHEN request=$request THEN passes+1 ELSE 1 END,
                    scanned=CASE WHEN request=$request THEN scanned ELSE 0 END,
                    archived=CASE WHEN request=$request THEN archived ELSE 0 END,
                    mirrors=CASE WHEN request=$request THEN mirrors ELSE 0 END,
                    request=$request, started_utc=$now, finished_utc=NULL, outcome='running'
                WHERE (request<>$request AND outcome<>'running') OR
                    (request=$request AND outcome IN ('pending','yielded','slice-timeout')
                        AND passes<32 AND julianday(started_utc)<=julianday($now,'-50 seconds'))
                RETURNING cursor;
                """;
            claim.Parameters.AddWithValue("$request", request);
            claim.Parameters.AddWithValue("$now", now.ToString("O"));
            if (await claim.ExecuteScalarAsync(token) is not long cursor) return;
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
            budget.CancelAfter(TimeSpan.FromSeconds(3));
            var outcome = "failed";
            var result = new L12AuditLifecycleResult(0, 0, 0, cursor);
            try
            {
                if (busy()) { outcome = "yielded"; return; }
                result = await work(cursor, budget.Token);
                outcome = result.Deferred ? "yielded" : result.NextCursor == 0 ? "completed" : "pending";
            }
            catch (OperationCanceledException) when (budget.IsCancellationRequested && !token.IsCancellationRequested)
            {
                outcome = "slice-timeout";
            }
            finally
            {
                using var finish = connection.CreateCommand();
                finish.CommandText = """
                    UPDATE storage_audit_catchup SET finished_utc=$finished,
                        outcome=CASE WHEN passes>=32 AND $result IN ('pending','yielded','slice-timeout')
                            THEN 'limit' ELSE $result END,
                        cursor=$cursor, scanned=scanned+$scanned, archived=archived+$archived, mirrors=mirrors+$changed
                    WHERE singleton_id=1 AND request=$request AND started_utc=$started AND outcome='running';
                    """;
                finish.Parameters.AddWithValue("$finished", _utcNow().ToString("O"));
                finish.Parameters.AddWithValue("$result", outcome);
                finish.Parameters.AddWithValue("$cursor", result.NextCursor);
                finish.Parameters.AddWithValue("$scanned", result.Scanned);
                finish.Parameters.AddWithValue("$archived", result.Archived);
                finish.Parameters.AddWithValue("$changed", result.MirrorChanged ? 1 : 0);
                finish.Parameters.AddWithValue("$request", request);
                finish.Parameters.AddWithValue("$started", now.ToString("O"));
                if (await finish.ExecuteNonQueryAsync(CancellationToken.None) != 1)
                    throw new InvalidOperationException("Audit catch-up claim changed");
            }
        }
        finally { _dailyStorageMaintenanceGate.Release(); }
    }
}
