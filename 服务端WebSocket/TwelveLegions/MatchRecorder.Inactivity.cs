using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    internal sealed class InactivityCommit
    {
        internal bool Attempted;
        internal bool Committed;
    }
    private int _foregroundAppendOwners;
    private CancellationTokenSource? _inactivityWriteCancellation;

    // Reuse the one authoritative writer gate; maintenance never queues ahead of gameplay.
    internal bool InactivityWriteAvailable => Volatile.Read(ref _foregroundAppendOwners) == 0
        && _appendWriteGate.CurrentCount > 0;

    private void InterruptInactivityWrite()
    {
        var cancellation = Volatile.Read(ref _inactivityWriteCancellation);
        try { cancellation?.Cancel(); }
        catch (ObjectDisposedException) { } // A completed owner disposed after the read.
    }

    // Let only one prepared start queue behind the current writer. A burst
    // of starts cannot occupy every position ahead of an active room's move.
    // Once admitted, a start keeps its place among appends and completions.
    private readonly SemaphoreSlim _startAdmission = new(1, 1);

    private async Task EnterForegroundAppendAsync(bool start = false)
    {
        Interlocked.Increment(ref _foregroundAppendOwners);
        InterruptInactivityWrite();
        try
        {
            if (start) await _startAdmission.WaitAsync();
            try { await _appendWriteGate.WaitAsync(); }
            finally { if (start) _startAdmission.Release(); }
        }
        catch { Interlocked.Decrement(ref _foregroundAppendOwners); throw; }
    }

    // Owned exclusively under _appendWriteGate. Only a queued foreground
    // write can inherit an open handle, never an active transaction or result.
    private AppendWriter? _queuedWriter;

    private sealed class AppendWriter(Microsoft.Data.Sqlite.SqliteConnection connection) : IDisposable
    {
        public Microsoft.Data.Sqlite.SqliteConnection Connection { get; } = connection;
        public SqliteCommand? Context;
        public SqliteCommand? EventInsert;
        public SqliteCommand? RequestInsert;
        public SqliteCommand? ActionInsert;

        // Hold only compiled statements across a handoff. Each append binds
        // every value again, including null errors and optional request ids.
        public void ClearBindings()
        {
            Clear(EventInsert);
            Clear(RequestInsert);
            Clear(ActionInsert);

            static void Clear(SqliteCommand? insert)
            {
                if (insert is null) return;
                insert.Transaction = null;
                insert.Parameters.Clear();
            }
        }
        public int Uses;
        public void Dispose()
        {
            try
            {
                Context?.Dispose();
                EventInsert?.Dispose();
                RequestInsert?.Dispose();
                ActionInsert?.Dispose();
            }
            finally { Connection.Dispose(); }
        }
    }

    private async ValueTask<AppendWriter> TakeAppendWriterAsync()
    {
        var writer = _queuedWriter;
        _queuedWriter = null;
        return writer ?? new AppendWriter(await OpenWriteConnectionAsync());
    }

    private void ExitForegroundAppend(AppendWriter? writer = null, bool committed = false, bool append = false)
    {
        try
        {
            int queued = Interlocked.Decrement(ref _foregroundAppendOwners);
            // CompleteAsync also uses this gate, but opens its own connection.
            // It drains any handoff rather than passing it over another operation.
            if (_queuedWriter is { } unused)
            {
                _queuedWriter = null;
                unused.Dispose();
            }
            if (writer is null) return;
            if (committed && queued > 0 && ++writer.Uses < 32 && writer.Context is { } command)
            {
                try
                {
                    command.Transaction = null;
                    command.Parameters["$match"].Value = "";
                    writer.ClearBindings();
                    _queuedWriter = writer;
                }
                catch { writer.Dispose(); throw; }
            }
            else writer.Dispose();
        }
        finally
        {
            if (append) L12SyntheticRecorderObservation.Record(L12SyntheticRecorderObservation.Append,
                L12SyntheticRecorderObservation.HoldEnded);
            _appendWriteGate.Release();
        }
    }

    internal async Task<bool> VerifyInactivityRecoveryAsync(L12GameEngine engine, CancellationToken token = default)
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(_connectionString);
        await connection.OpenAsync(token);
        var command = connection.CreateCommand();
        command.CommandText = "SELECT mode_id,ended_utc,winner,final_hash FROM matches WHERE match_id=$match;";
        command.Parameters.AddWithValue("$match", engine.State.MatchId);
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token) || reader.GetString(0) is not ("friendly" or "casual"))
            throw new InvalidDataException("无活动恢复缺少原模式记录");
        var completed = !reader.IsDBNull(1);
        if (completed != (engine.State.Phase == L12Phase.GameOver)
            || completed && (!reader.IsDBNull(2) || engine.State.Winner is not null
                || engine.State.EndedByAgreedDraw || reader.IsDBNull(3)
                || !string.Equals(reader.GetString(3), engine.ComputeStateHash(), StringComparison.Ordinal)))
            throw new InvalidDataException("无活动恢复的日志与赛果不一致");
        return completed;
    }

    internal Task<bool> TryAppendInactivityDrawAsync(L12GameEngine candidate, long sequence, InactivityCommit commit,
        CancellationToken cancellationToken = default)
    {
        if (candidate.State.Phase != L12Phase.GameOver || candidate.State.Winner is not null
            || candidate.State.EndedByAgreedDraw
            || candidate.UnpersistedEvents.LastOrDefault()?.Type != "game-draw")
            throw new InvalidOperationException("无活动结算必须是尚未提交的权威平局候选");
        return AppendWithCardFactsAsync(candidate, sequence, -1, JsonSerializer.Serialize(new
        {
            type = "authorityConclusion", reason = candidate.State.WinnerReason,
            winner = (int?)null, agreedDraw = false, inactivityDraw = true,
        }), CommandResult.Ok(), null, null, null, false, null,
            inactivityCommit: commit, maintenanceCancellation: cancellationToken);
    }
}
