using Microsoft.Data.Sqlite;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace TwelveLegions.Server;

// Test-only numeric observation; the recorder has no transport, request or rule dependency.
// A disposed scope also fences inherited child ExecutionContexts from reporting later work.
internal static class L12SyntheticRecorderObservation
{
    internal const int Append = 1, Complete = 2;
    internal const int WaitStarted = 1, Acquired = 2, HoldEnded = 3;
    private static readonly AsyncLocal<Scope?> Current = new();

    internal static IDisposable? Begin(Action<int, int, long>? observer)
    {
        if (observer is null && Current.Value is null) return null;
        var scope = new Scope(Current.Value, observer);
        Current.Value = scope;
        return scope;
    }

    internal static void Record(int operation, int boundary)
    {
        var scope = Current.Value;
        if (scope?.Observer is not { } observer || Volatile.Read(ref scope.Disposed) != 0) return;
        try { observer(operation, boundary, Stopwatch.GetTimestamp()); }
        catch { } // An observer must never replace persistence or semaphore release.
    }

    private sealed class Scope(Scope? previous, Action<int, int, long>? observer) : IDisposable
    {
        internal readonly Action<int, int, long>? Observer = observer;
        internal int Disposed;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref Disposed, 1) == 0 && ReferenceEquals(Current.Value, this))
                Current.Value = previous;
        }
    }
}

internal sealed class L12StartOutcomeUnknownException(Exception inner)
    : IOException("无法确认建局提交结果", inner);

public sealed partial class MatchRecorder : IAsyncDisposable
{
    internal const long JournalSizeLimitBytes = 64L * 1024 * 1024;
    private static readonly JsonSerializerOptions RecordedStateJson = new()
    {
        PropertyNameCaseInsensitive = true,
        PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
    };
    private readonly string _connectionString;
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly SemaphoreSlim _appendWriteGate = new(1, 1);
    // LastCheckpoint is only a preparation hint. The transaction always checks the durable boundary.
    private sealed record FactBaseline(Dictionary<string, CardLocation> Locations, long? LastCheckpoint);
    private readonly ConcurrentDictionary<string, FactBaseline> _factLocationBaselines =
        new(StringComparer.OrdinalIgnoreCase);
    internal int FactLocationBaselineCount => _factLocationBaselines.Count;

    internal Action<string>? StorageFailureInjector { get; set; }

    /// <summary>玩家改名后同步对局记录里的展示名（matches.player_0/player_1 是按账号 id 存的副本）。</summary>
    public void RenameAccountPlayers(string accountId, string username)
    {
        if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(username)) return;
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE matches
               SET player_0 = CASE WHEN account_0 = $id THEN $name ELSE player_0 END,
                   player_1 = CASE WHEN account_1 = $id THEN $name ELSE player_1 END
             WHERE account_0 = $id OR account_1 = $id
            """;
        command.Parameters.AddWithValue("$id", accountId);
        command.Parameters.AddWithValue("$name", username);
        command.ExecuteNonQuery();
    }

    public MatchRecorder(string path, Func<DateTimeOffset>? utcNow = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    internal async Task<SqliteConnection> OpenWriteConnectionAsync(
        CancellationToken cancellationToken = default, bool inactivityMaintenance = false)
    {
        if (!inactivityMaintenance) InterruptInactivityWrite();
        var connection = new SqliteConnection(inactivityMaintenance
            ? new SqliteConnectionStringBuilder(_connectionString) { Pooling = false, DefaultTimeout = 1 }.ToString()
            : _connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA main.journal_size_limit={JournalSizeLimitBytes};";
            var configuredLimit = Convert.ToInt64(
                await command.ExecuteScalarAsync(cancellationToken));
            if (configuredLimit != JournalSizeLimitBytes)
                throw new InvalidOperationException("SQLite 未接受对局日志文件大小限制");
            // synchronous 是连接级设置，只能逐连接设置：WAL 下 NORMAL 仍把提交持久到操作系统，
            // 只有掉电才可能丢最后一次提交；默认 FULL 会让每条命令都做一次 fsync。
            using (var synchronous = connection.CreateCommand())
            {
                synchronous.CommandText = "PRAGMA synchronous=NORMAL;";
                await synchronous.ExecuteNonQueryAsync(cancellationToken);
            }
            using (var readBack = connection.CreateCommand())
            {
                readBack.CommandText = "PRAGMA synchronous;";
                var mode = Convert.ToInt32(await readBack.ExecuteScalarAsync(cancellationToken));
                if (mode != 1)
                    throw new InvalidOperationException("SQLite 未接受对局日志的 NORMAL 同步级别");
            }
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task InitializeAsync()
    {
        await using var connection = await OpenWriteConnectionAsync();
        var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS matches (
                match_id TEXT PRIMARY KEY, room_code TEXT NOT NULL, seed INTEGER NOT NULL,
                player_0 TEXT NOT NULL, player_1 TEXT NOT NULL, deck_0 TEXT NOT NULL, deck_1 TEXT NOT NULL,
                started_utc TEXT NOT NULL, ended_utc TEXT, winner INTEGER, final_hash TEXT, error TEXT
            );
            CREATE TABLE IF NOT EXISTS match_events (
                id INTEGER PRIMARY KEY AUTOINCREMENT, match_id TEXT NOT NULL, sequence INTEGER NOT NULL,
                received_utc TEXT NOT NULL, player_index INTEGER, command_json TEXT NOT NULL,
                accepted INTEGER NOT NULL, error TEXT, revision INTEGER NOT NULL,
                state_hash TEXT NOT NULL, state_json TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ix_match_events_sequence ON match_events(match_id, sequence);
            """;
        await command.ExecuteNonQueryAsync();
        await EnsureColumnAsync(connection, "matches", "mode_id", "TEXT NOT NULL DEFAULT 'legacy'");
        await EnsureColumnAsync(connection, "matches", "account_0", "TEXT");
        await EnsureColumnAsync(connection, "matches", "account_1", "TEXT");
        using (var quotaIndex=connection.CreateCommand())
        {
            quotaIndex.CommandText="CREATE INDEX IF NOT EXISTS ix_matches_bot_starts ON matches(started_utc) WHERE mode_id='ranked' AND account_0 GLOB 'ranked-bot-*';";
            await quotaIndex.ExecuteNonQueryAsync();
        }
        await EnsureColumnAsync(connection, "matches", "rules_version", "TEXT NOT NULL DEFAULT 'legacy'");
        await EnsureColumnAsync(connection, "matches", "effect_version", "TEXT");
        await EnsureColumnAsync(connection, "matches", "analytics_version", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(connection, "matches", "rules_policy_version", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(connection, "matches", "season_id", "TEXT");
        await EnsureColumnAsync(connection, "matches", "initial_state_json", "TEXT");
        await EnsureColumnAsync(connection, "matches", "first_player", "INTEGER");
        await EnsureColumnAsync(connection, "matches", "rule_draw", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(connection, "matches", "fact_schema_version", "INTEGER NOT NULL DEFAULT 1");
        await EnsureColumnAsync(connection, "matches", "last_fact_signal_sequence", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(connection, "matches", "storage_version", "INTEGER NOT NULL DEFAULT 1");
        await EnsureColumnAsync(connection, "matches", "hash_version", "INTEGER NOT NULL DEFAULT 1");
        await EnsureColumnAsync(connection, "matches", "identity_scrubbed", "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(connection, "match_events", "request_id", "TEXT");
        await InitializeJournalSchemaAsync(connection);
        command.CommandText = """
            CREATE INDEX IF NOT EXISTS ix_match_action_requests_readiness_cover
                ON match_action_requests(match_id, command_sequence, accepted);
            """;
        await command.ExecuteNonQueryAsync();
        await InitializeAnalyticsSchemaAsync(connection);
        await InitializeDisasterFactsAsync(connection);
        await InitializeRankedPersistenceSchemaAsync(connection);
        await InitializeSeasonIdentityMigrationSchemaAsync(connection);
        await InitializeSandboxRecordingSchemaAsync(connection, _utcNow());
        await InitializePlayerReplayRetentionSchemaAsync(connection, _utcNow());
        await InitializeGlobalAnalyticsSchemaAsync(connection);
        await InitializePublicDeckBindingsAsync(connection);
        await InitializeTournamentResultOutboxAsync(connection);
        await InitializeResponsePreferenceOutboxAsync(connection);
        await LoadMaintenanceResultAsync(connection);
    }

    public Task StartAsync(L12GameState state, string modeId = "friendly",
        string? account0 = null, string? account1 = null,
        IReadOnlyList<L12PresetDeckDefinition>? decks = null, IReadOnlyList<L12PublicDeckBinding?>? bindings = null)
        => StartCoreAsync(state, modeId, account0, account1, decks, [], null, null, bindings);

    public Task StartAsync(L12GameEngine engine, string modeId = "friendly",
        string? account0 = null, string? account1 = null,
        IReadOnlyList<L12PresetDeckDefinition>? decks = null, IReadOnlyList<L12PublicDeckBinding?>? bindings = null)
        => StartCoreAsync(engine.State, modeId, account0, account1, decks, engine.CardFactSignals, null, engine, bindings);

    internal Task StartRankedAsync(L12GameEngine engine, string account0, string account1,
        IReadOnlyList<L12PresetDeckDefinition> decks, L12RankedRuntimeCheckpoint runtime,
        IReadOnlyList<L12PublicDeckBinding?>? bindings = null)
        => StartCoreAsync(engine.State, "ranked", account0, account1, decks, engine.CardFactSignals, runtime, engine, bindings);

    internal Task StartTimedAsync(L12GameEngine engine, string modeId, string account0, string account1,
        IReadOnlyList<L12PresetDeckDefinition> decks, L12RankedRuntimeCheckpoint runtime,
        IReadOnlyList<L12PublicDeckBinding?>? bindings = null)
        => StartCoreAsync(engine.State, modeId, account0, account1, decks, engine.CardFactSignals,
            runtime, engine, bindings);

    private async Task StartCoreAsync(L12GameState state, string modeId,
        string? account0, string? account1,
        IReadOnlyList<L12PresetDeckDefinition>? decks,
        IReadOnlyList<L12CardFactSignal> initialSignals,
        L12RankedRuntimeCheckpoint? rankedRuntime,
        L12GameEngine? engine, IReadOnlyList<L12PublicDeckBinding?>? bindings)
    {
        if (state.Variant is not null && (modeId is not ("friendly" or "sandbox") || !UsesJournalV2(engine)))
            throw new ArgumentException("变体仅支持带检查点的好友房和沙盒");
        if (decks is not null && decks.Count != 2)
            throw new ArgumentException("正式对局构筑快照必须恰好包含两名玩家", nameof(decks));
        // Prepare sequence zero before taking the SQLite writer. Share the same
        // bounded preparation budget as later checkpoints through commit.
        var journalV2 = UsesJournalV2(engine);
        using var preparation = journalV2 ? await ReserveCheckpointPreparationAsync() : null;
        var initialStateHash = string.Empty;
        PreparedCheckpoint? prepared = null;
        if (journalV2)
        {
            using var capture = new CheckpointCapture();
            initialStateHash = engine!.ComputeStateHashTo(capture);
            var bytes = capture.Bytes;
            // A cached hash, oversized state or busy capture pool emits no bytes.
            prepared = bytes.IsEmpty
                ? await PrepareCheckpointAsync(engine.SerializeFullState(), engine)
                : await CompressCheckpointAsync(bytes, System.Text.Encoding.UTF8.GetCharCount(bytes.Span), engine);
        }
        // Count both start admission and SQLite writer wait in the existing metric.
        var timing = MatchWriteTiming.Begin();
        await EnterForegroundAppendAsync(start: true);
        timing.Acquired();
        var commitAttempted = false;
        try
        {
            await using var connection = await OpenWriteConnectionAsync();
            timing.RequestingTransaction();
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();
            timing.TransactionStarted();
            var started = _utcNow().ToUniversalTime();
            var startedUtc = started.ToString("O");
            var botGame = L12RankedBots.ContainsBot(account0,account1);
            if (botGame) await GuardBotStartAsync(connection,transaction,account0,account1,started);
            var normalizedMode = string.IsNullOrWhiteSpace(modeId)
                ? "friendly" : modeId.Trim().ToLowerInvariant();
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO matches(
                    match_id,room_code,seed,player_0,player_1,deck_0,deck_1,started_utc,mode_id,
                    account_0,account_1,rules_version,rules_policy_version,season_id,initial_state_json,
                    first_player,fact_schema_version,last_fact_signal_sequence,storage_version,hash_version,
                    effect_version,analytics_version)
                VALUES($id,$room,$seed,$p0,$p1,$d0,$d1,$utc,$mode,$a0,$a1,$rules,$policy,$season,
                       $initial,$first,$factSchema,$lastSignal,$storage,$hashVersion,$effectVersion,$analyticsVersion);
                """;
            command.Parameters.AddWithValue("$id", state.MatchId);
            command.Parameters.AddWithValue("$room", state.RoomCode);
            command.Parameters.AddWithValue("$seed", state.Seed);
            var other = state.Variant is { } setup ? Array.IndexOf(setup.SeatSides, 1) : 1;
            command.Parameters.AddWithValue("$p0", state.Players[0].Name);
            command.Parameters.AddWithValue("$p1", state.Players[other].Name);
            command.Parameters.AddWithValue("$d0", state.Players[0].DeckName);
            command.Parameters.AddWithValue("$d1", state.Players[other].DeckName);
            command.Parameters.AddWithValue("$utc", startedUtc);
            command.Parameters.AddWithValue("$mode", normalizedMode);
            command.Parameters.AddWithValue("$a0", (object?)account0 ?? DBNull.Value);
            command.Parameters.AddWithValue("$a1", (object?)account1 ?? DBNull.Value);
            command.Parameters.AddWithValue("$rules", string.IsNullOrWhiteSpace(state.OperationsPolicy.VersionId)
                ? $"policy:{state.OperationsPolicy.Version}" : state.OperationsPolicy.VersionId);
            command.Parameters.AddWithValue("$policy", state.OperationsPolicy.Version);
            command.Parameters.AddWithValue("$season", (object?)state.OperationsPolicy.Season.Id ?? DBNull.Value);
            // v2 already persists this exact authoritative state as the compressed sequence-zero
            // checkpoint in the same transaction. Keep the legacy column only for v1 readers.
            command.Parameters.AddWithValue("$initial", journalV2 ? DBNull.Value : JsonSerializer.Serialize(state));
            command.Parameters.AddWithValue("$first", state.Phase == L12Phase.Initiative
                ? DBNull.Value : state.FirstPlayer);
            command.Parameters.AddWithValue("$factSchema", L12CardFactKinds.SchemaVersion);
            command.Parameters.AddWithValue("$lastSignal", initialSignals.Count == 0
                ? 0 : initialSignals.Max(signal => signal.Sequence));
            command.Parameters.AddWithValue("$storage", journalV2 ? JournalStorageVersion : 1);
            command.Parameters.AddWithValue("$hashVersion", journalV2 ? 2 : 1);
            command.Parameters.AddWithValue("$effectVersion", normalizedMode == "ranked"
                ? (object?)engine?.AnalyticsEffectVersion ?? DBNull.Value : DBNull.Value);
            var analyticsVersion = botGame || normalizedMode != "ranked" || engine is null ? 0
                : journalV2 && decks is not null && CanTrackHandOrigins(state, decks) ? 3 : 2;
            command.Parameters.AddWithValue("$analyticsVersion", analyticsVersion);
            await command.ExecuteNonQueryAsync();
            // Variant state is in the same journal checkpoint. Never emit two-seat analytic rows for it.
            if (state.Variant is null)
            {
                await PersistMatchStartAnalyticsAsync(connection, transaction, state, decks, account0, account1,
                    startedUtc, initialSignals, normalizedMode == "ranked");
                await PersistDisasterStartAsync(connection, transaction, engine, normalizedMode);
                await PersistPublicDeckBindingsAsync(connection, transaction, state.MatchId, bindings);
            }
            if (normalizedMode == "sandbox")
                await InsertSandboxRecordingAsync(connection, transaction, state.MatchId, startedUtc);
            if (rankedRuntime is not null)
                await InsertRankedRuntimeAsync(connection, transaction, rankedRuntime);
            if (journalV2)
            {
                await PersistActionEventsAsync(connection, transaction, engine!, 0, startedUtc, []);
                await PersistCheckpointAsync(connection, transaction, engine!, 0, initialStateHash,
                    null, startedUtc, prepared);
            }
            StorageFailureInjector?.Invoke(rankedRuntime is null
                ? "before-match-start-commit" : "before-ranked-start-commit");
            timing.Committing();
            commitAttempted = true;
            await transaction.CommitAsync();
            StorageFailureInjector?.Invoke("after-match-start-commit");
            timing.Committed();
        }
        catch (Exception) when (commitAttempted && journalV2 && engine is not null)
        {
            // Dispose the writer before checking a potentially successful COMMIT. Never
            // submit the INSERT a second time on a lost acknowledgement.
            if (!await ConfirmInitialCommitAsync(engine)) throw;
            timing.Committed();
        }
        finally
        {
            ExitForegroundAppend();
            timing.Released(MatchWriteKind.Start);
        }
        if (journalV2) FinishInitialCommit(engine!);
        else engine?.ClearDisasterSetupObservations();
    }

    internal async Task<bool> ConfirmInitialCommitAsync(L12GameEngine engine)
    {
        try
        {
            StorageFailureInjector?.Invoke("before-start-readback");
            var state = engine.State;
            await using var db = new SqliteConnection(new SqliteConnectionStringBuilder(_connectionString)
            {
                Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 2
            }.ToString());
            await db.OpenAsync();
            using var command = db.CreateCommand();
            command.CommandText = """
                SELECT m.room_code,m.seed,c.sequence,c.revision,c.state_hash
                FROM matches m LEFT JOIN match_state_checkpoints c ON m.match_id=c.match_id
                WHERE m.match_id=$id ORDER BY c.sequence DESC LIMIT 1
                """;
            command.Parameters.AddWithValue("$id", state.MatchId);
            await using var result = await command.ExecuteReaderAsync();
            if (!await result.ReadAsync()) return false;
            if (result.GetString(0) != state.RoomCode || result.GetInt32(1) != state.Seed ||
                result.IsDBNull(2) || result.GetInt64(2) != 0 || result.GetInt64(3) != state.Revision ||
                result.GetString(4) != engine.ComputeStateHash())
                throw new InvalidDataException("建局检查点与候选对局不一致");
            return true;
        }
        catch (Exception error)
        {
            throw new L12StartOutcomeUnknownException(error);
        }
    }

    internal void FinishInitialCommit(L12GameEngine engine)
    {
        engine.ClearDisasterSetupObservations();
        var state = engine.State;
        _factLocationBaselines[state.MatchId] = new(CaptureLocations(state), 0);
        engine.MarkEventsPersisted(state.EventSequence);
        engine.MarkCardFactsPersisted(engine.CardFactSignalSequence);
    }

    public async Task AppendAsync(L12GameEngine engine, long sequence, int playerIndex, string commandJson,
        CommandResult result, string? requestId = null, bool stateChangedOnRejection = false)
    {
        await AppendWithCardFactsAsync(engine, sequence, playerIndex, commandJson, result, null, null,
            requestId, stateChangedOnRejection, null);
    }

    internal Task AppendRankedAsync(L12GameEngine engine, long sequence, int playerIndex,
        string commandJson, CommandResult result, L12RankedRuntimeCheckpoint runtime,
        L12RankedSettlementEnvelope? settlement, string? requestId = null,
        bool stateChangedOnRejection = false,
        L12DisasterDecisionOrigin disasterOrigin = L12DisasterDecisionOrigin.Player)
        => AppendWithCardFactsAsync(engine, sequence, playerIndex, commandJson, result, runtime, settlement,
            requestId, stateChangedOnRejection, null, disasterOrigin);

    internal Task AppendResponsePreferenceAsync(L12GameEngine engine, long sequence, int playerIndex,
        string commandJson, CommandResult result, L12ResponsePreferenceOutboxEnvelope envelope,
        L12RankedRuntimeCheckpoint? runtime, string? requestId)
        => AppendWithCardFactsAsync(engine, sequence, playerIndex, commandJson, result, runtime, null,
            requestId, false, envelope);

    public Task AppendAuthorityAsync(L12GameEngine engine, long sequence, string reason)
        => AppendAsync(engine, sequence, -1,
            JsonSerializer.Serialize(new
            {
                type = "authorityConclusion", reason, winner = engine.State.Winner,
                agreedDraw = engine.State.EndedByAgreedDraw,
            }), CommandResult.Ok());

    internal Task AppendRankedAuthorityAsync(L12GameEngine engine, long sequence, string reason,
        L12RankedRuntimeCheckpoint runtime, L12RankedSettlementEnvelope? settlement)
        => AppendRankedAsync(engine, sequence, -1,
            JsonSerializer.Serialize(new
            {
                type = "authorityConclusion", reason, winner = engine.State.Winner,
                agreedDraw = engine.State.EndedByAgreedDraw,
            }), CommandResult.Ok(),
            runtime, settlement);

    public async Task<bool> CompleteAsync(L12GameEngine engine, string? tournamentId = null,
        string? tournamentMatchId = null)
    {
        if (engine.State.Phase != L12Phase.GameOver)
            throw new InvalidOperationException("只能结束已经进入 GameOver 的正式对局记录");
        var completionStartedAt = L12PerformanceMetrics.Start();
        long? completionTransactionStartedAt = null;
        var finalHash = engine.ComputeStateHash();
        L12SyntheticRecorderObservation.Record(L12SyntheticRecorderObservation.Complete,
            L12SyntheticRecorderObservation.WaitStarted);
        var timing = MatchWriteTiming.Begin();
        await EnterForegroundAppendAsync();
        timing.Acquired();
        L12SyntheticRecorderObservation.Record(L12SyntheticRecorderObservation.Complete,
            L12SyntheticRecorderObservation.Acquired);
        try
        {
            await using var connection = await OpenWriteConnectionAsync();
            timing.RequestingTransaction();
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();
            timing.TransactionStarted();
            completionTransactionStartedAt = L12PerformanceMetrics.Start();
            var changed = await CompleteMatchInTransactionAsync(connection, transaction, engine,
                finalHash, tournamentId, tournamentMatchId);
            StorageFailureInjector?.Invoke("before-match-complete-commit");
            timing.Committing();
            await transaction.CommitAsync();
            timing.Committed();
            _factLocationBaselines.TryRemove(engine.State.MatchId, out _);
            InvalidateLiveAnalyticsCache();
            return changed;
        }
        finally
        {
            // Reuse the persisted V2 catalog; total includes async admission and
            // Complete as well as Append, so terminal tails are no longer invisible.
            if (completionTransactionStartedAt is { } transactionStartedAt)
                L12PerformanceMetrics.Duration("persistence.transaction", transactionStartedAt);
            L12PerformanceMetrics.Duration("persistence.total", completionStartedAt);
            L12SyntheticRecorderObservation.Record(L12SyntheticRecorderObservation.Complete,
                L12SyntheticRecorderObservation.HoldEnded);
            ExitForegroundAppend();
            timing.Released(MatchWriteKind.Complete);
        }
    }

    private async Task<bool> CompleteMatchInTransactionAsync(SqliteConnection connection,
        SqliteTransaction transaction, L12GameEngine engine, string finalHash,
        string? tournamentId = null, string? tournamentMatchId = null)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE matches SET ended_utc=$utc,winner=$winner,final_hash=$hash,first_player=$first,rule_draw=$draw
            WHERE match_id=$id AND ended_utc IS NULL;
            """;
        var completedUtc = _utcNow().ToUniversalTime().ToString("O");
        command.Parameters.AddWithValue("$utc", completedUtc);
        command.Parameters.AddWithValue("$winner", (object?)engine.State.Winner ?? DBNull.Value);
        command.Parameters.AddWithValue("$draw", engine.State.EndedByRuleDraw ? 1 : 0);
        command.Parameters.AddWithValue("$hash", finalHash);
        command.Parameters.AddWithValue("$first", engine.State.FirstPlayer);
        command.Parameters.AddWithValue("$id", engine.State.MatchId);
        var changed = await command.ExecuteNonQueryAsync() == 1;
        if (!changed)
        {
            var existing = connection.CreateCommand();
            existing.Transaction = transaction;
            existing.CommandText = "SELECT winner,final_hash,ended_utc FROM matches WHERE match_id=$id;";
            existing.Parameters.AddWithValue("$id", engine.State.MatchId);
            await using var reader = await existing.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) throw new KeyNotFoundException("找不到待结束的正式对局记录");
            var recordedWinner = reader.IsDBNull(0) ? (int?)null : reader.GetInt32(0);
            var recordedHash = reader.IsDBNull(1) ? null : reader.GetString(1);
            if (reader.IsDBNull(2) || recordedWinner != engine.State.Winner
                || !string.Equals(recordedHash, finalHash, StringComparison.Ordinal))
                throw new InvalidOperationException("重复结束请求与已记录的正式赛果冲突");
        }
        if (changed || !await HasCardFactCompactionAsync(connection, transaction, engine.State.MatchId))
            await CompactCardFactsForMatchAsync(connection, transaction, engine.State.MatchId, completedUtc, engine);
        await FinalizeDisasterCaptureAsync(connection, transaction, engine.State.MatchId);
        if (!string.IsNullOrWhiteSpace(tournamentId) && !string.IsNullOrWhiteSpace(tournamentMatchId)
            && engine.State.Winner is { } tournamentWinner)
            await UpsertTournamentResultOutboxAsync(connection, transaction, engine.State.MatchId,
                tournamentId, tournamentMatchId, tournamentWinner, completedUtc);
        return changed;
    }

    public async Task<IReadOnlyList<L12MatchSummary>> ListMatchesAsync(int limit = 50)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.match_id,m.room_code,m.player_0,m.player_1,m.deck_0,m.deck_1,
                   m.started_utc,m.ended_utc,m.winner,m.final_hash,m.error,COUNT(e.id),
                   COALESCE(NULLIF(p0.master_name,''),NULLIF(p0.master_id,'')),
                   COALESCE(NULLIF(p1.master_name,''),NULLIF(p1.master_id,''))
            FROM matches m LEFT JOIN match_events e ON e.match_id=m.match_id
            LEFT JOIN match_participants p0 ON p0.match_id=m.match_id AND p0.player_index=0
            LEFT JOIN match_participants p1 ON p1.match_id=m.match_id AND p1.player_index=1
            GROUP BY m.match_id ORDER BY m.started_utc DESC LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 200));
        var matches = new List<L12MatchSummary>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) matches.Add(ReadSummary(reader));
        return matches;
    }

    public async Task<IReadOnlyList<L12MatchSummary>> ListMatchesForPlayerAsync(string playerName, int limit = 50)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.match_id,m.room_code,m.player_0,m.player_1,m.deck_0,m.deck_1,
                   m.started_utc,m.ended_utc,m.winner,m.final_hash,m.error,COUNT(e.id),
                   COALESCE(NULLIF(p0.master_name,''),NULLIF(p0.master_id,'')),
                   COALESCE(NULLIF(p1.master_name,''),NULLIF(p1.master_id,''))
            FROM matches m LEFT JOIN match_events e ON e.match_id=m.match_id
            LEFT JOIN match_participants p0 ON p0.match_id=m.match_id AND p0.player_index=0
            LEFT JOIN match_participants p1 ON p1.match_id=m.match_id AND p1.player_index=1
            WHERE (m.player_0=$player OR m.player_1=$player) AND m.mode_id <> 'sandbox'
              AND m.ended_utc IS NOT NULL
            GROUP BY m.match_id ORDER BY m.started_utc DESC LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$player", playerName);
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 200));
        var matches = new List<L12MatchSummary>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) matches.Add(SanitizePlayerReplaySummary(ReadSummary(reader)));
        return matches;
    }

    public async Task<IReadOnlyList<L12RankingMatch>> ListRankingMatchesAsync(int limit = 500)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.match_id,m.player_0,m.player_1,m.started_utc,m.ended_utc,m.winner,
                   COALESCE(p0.master_name,''),COALESCE(p1.master_name,''),m.first_player,
                   m.storage_version,
                   CASE WHEN m.storage_version < 2 THEN e.state_json ELSE NULL END,
                   m.account_0,m.account_1
            FROM matches m
            LEFT JOIN match_participants p0 ON p0.match_id=m.match_id AND p0.player_index=0
            LEFT JOIN match_participants p1 ON p1.match_id=m.match_id AND p1.player_index=1
            LEFT JOIN match_events e ON e.id=CASE WHEN m.storage_version < 2 THEN (
                SELECT latest.id FROM match_events latest
                WHERE latest.match_id=m.match_id ORDER BY latest.sequence DESC LIMIT 1
            ) ELSE NULL END
            WHERE m.ended_utc IS NOT NULL AND m.mode_id='ranked'
              AND COALESCE(m.account_0,'') NOT LIKE 'ranked-bot-%' AND COALESCE(m.account_1,'') NOT LIKE 'ranked-bot-%'
              AND m.winner IN (0,1) AND COALESCE(m.error,'')=''
              AND NOT EXISTS (
                  SELECT 1 FROM ranked_settlement_outbox o
                  WHERE o.match_id=m.match_id
              )
            ORDER BY m.started_utc DESC LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 20_000));
        var matches = new List<L12RankingMatch>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var master0 = reader.GetString(6);
            var master1 = reader.GetString(7);
            var firstPlayer = reader.IsDBNull(8) ? 0 : reader.GetInt32(8);
            if (reader.GetInt32(9) < JournalStorageVersion && !reader.IsDBNull(10))
            {
                try
                {
                    using var state = JsonDocument.Parse(reader.GetString(10));
                    var root = state.RootElement;
                    firstPlayer = ReadInt(root, "FirstPlayer", "firstPlayer");
                    if (TryProperty(root, "Players", "players", out var players)
                        && players.ValueKind == JsonValueKind.Array)
                    {
                        if (players.GetArrayLength() > 0)
                            master0 = ReadString(players[0], "MasterName", "masterName");
                        if (players.GetArrayLength() > 1)
                            master1 = ReadString(players[1], "MasterName", "masterName");
                    }
                }
                catch (Exception error) when (error is JsonException or InvalidOperationException) { continue; }
            }
            matches.Add(new L12RankingMatch(reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetInt32(5),
                master0, master1, firstPlayer, AccountId0: reader.IsDBNull(11) ? null : reader.GetString(11),
                AccountId1: reader.IsDBNull(12) ? null : reader.GetString(12)));
        }
        return matches;
    }

    public Task<L12MatchDetail?> GetMatchAsync(string matchId)
        => GetMatchAsync(matchId, CancellationToken.None);

    public async Task<L12MatchDetail?> GetMatchAsync(string matchId, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var summary = await ReadReplaySummaryAsync(connection, matchId, cancellationToken);
        if (summary is null) return null;
        var storageVersion = await ReadStorageVersionAsync(connection, matchId, cancellationToken);
        if (storageVersion >= JournalStorageVersion)
            return new L12MatchDetail(summary,
                await ReconstructJournalCommandsAsync(connection, matchId, cancellationToken: cancellationToken));

        var eventCommand = connection.CreateCommand();
        eventCommand.CommandText = """
            SELECT sequence,received_utc,player_index,command_json,accepted,error,revision,state_hash,state_json
            FROM match_events WHERE match_id=$id ORDER BY sequence;
            """;
        eventCommand.Parameters.AddWithValue("$id", matchId);
        var events = new List<L12RecordedCommand>();
        await using var reader = await eventCommand.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var commandDocument = JsonDocument.Parse(reader.GetString(3));
            using var stateDocument = JsonDocument.Parse(reader.GetString(8));
            events.Add(new L12RecordedCommand(
                reader.GetInt64(0), reader.GetString(1), reader.GetInt32(2),
                commandDocument.RootElement.Clone(), reader.GetInt32(4) == 1,
                reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetInt64(6), reader.GetString(7),
                stateDocument.RootElement.Clone()));
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new L12MatchDetail(summary, events);
    }

    private static async Task<L12MatchSummary?> ReadReplaySummaryAsync(SqliteConnection connection,
        string matchId, CancellationToken cancellationToken)
    {
        var summaryCommand = connection.CreateCommand();
        summaryCommand.CommandText = """
            SELECT m.match_id,m.room_code,m.player_0,m.player_1,m.deck_0,m.deck_1,
                   m.started_utc,m.ended_utc,m.winner,m.final_hash,m.error,COUNT(e.id),
                   COALESCE(NULLIF(p0.master_name,''),NULLIF(p0.master_id,'')),
                   COALESCE(NULLIF(p1.master_name,''),NULLIF(p1.master_id,''))
            FROM matches m LEFT JOIN match_events e ON e.match_id=m.match_id
            LEFT JOIN match_participants p0 ON p0.match_id=m.match_id AND p0.player_index=0
            LEFT JOIN match_participants p1 ON p1.match_id=m.match_id AND p1.player_index=1
            WHERE m.match_id=$id GROUP BY m.match_id;
            """;
        summaryCommand.Parameters.AddWithValue("$id", matchId);
        await using var reader = await summaryCommand.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadSummary(reader) : null;
    }

    public async Task<L12MatchDetail?> GetMatchForPlayerAsync(string matchId, string playerName)
    {
        await using (var connection = new SqliteConnection(_connectionString))
        {
            await connection.OpenAsync();
            var visible = connection.CreateCommand();
            visible.CommandText = """
                SELECT EXISTS(
                    SELECT 1 FROM matches
                    WHERE match_id=$id AND ended_utc IS NOT NULL AND mode_id <> 'sandbox'
                      AND (player_0=$player OR player_1=$player)
                );
                """;
            visible.Parameters.AddWithValue("$id", matchId);
            visible.Parameters.AddWithValue("$player", playerName);
            if (Convert.ToInt32(await visible.ExecuteScalarAsync()) != 1) return null;
        }
        var detail = await GetMatchAsync(matchId);
        if (detail is null) return null;
        var viewer = string.Equals(detail.Match.Player0, playerName, StringComparison.OrdinalIgnoreCase) ? 0
            : string.Equals(detail.Match.Player1, playerName, StringComparison.OrdinalIgnoreCase) ? 1
            : -1;
        if (viewer < 0) return null;
        var commands = detail.Commands.Select(command => command with
        {
            Command = SanitizeRecordedCommand(command.Command, command.PlayerIndex == viewer),
            State = SanitizeRecordedState(command.State, viewer),
        }).ToArray();
        return new L12MatchDetail(SanitizePlayerReplaySummary(detail.Match), commands, viewer);
    }

    public Task<int> AnonymizePlayerAsync(string playerName, string anonymousName)
        => AnonymizeIdentityAsync(null, playerName, anonymousName);

    public Task<int> AnonymizeAccountAsync(string accountId, string playerName, string anonymousName)
        => AnonymizeIdentityAsync(accountId, playerName, anonymousName);

    private static string ScrubJsonString(string json, string value, string replacement)
    {
        try
        {
            var node = JsonNode.Parse(json);
            return ScrubNode(node, value, replacement)?.ToJsonString() ?? json;
        }
        catch { return json.Replace(value, replacement, StringComparison.Ordinal); }
    }

    private static JsonNode? ScrubNode(JsonNode? node, string value, string replacement)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(item => item.Key).ToArray())
            {
                var current = obj[key];
                var scrubbed = ScrubNode(current, value, replacement);
                if (!ReferenceEquals(current, scrubbed)) obj[key] = scrubbed;
            }
            return obj;
        }
        if (node is JsonArray array)
        {
            for (var index = 0; index < array.Count; index++)
            {
                var current = array[index];
                var scrubbed = ScrubNode(current, value, replacement);
                if (!ReferenceEquals(current, scrubbed)) array[index] = scrubbed;
            }
            return array;
        }
        if (node is JsonValue scalar && scalar.TryGetValue<string>(out var text))
            return JsonValue.Create(text.Replace(value, replacement, StringComparison.Ordinal));
        return node;
    }

    private static L12MatchSummary SanitizePlayerReplaySummary(L12MatchSummary summary)
        => summary with { Deck0 = string.Empty, Deck1 = string.Empty };

    private static JsonElement SanitizeRecordedCommand(JsonElement command, bool ownCommand)
    {
        var type = command.TryGetProperty("type", out var camel) ? camel.GetString()
            : command.TryGetProperty("Type", out var pascal) ? pascal.GetString() : string.Empty;
        if (type is "setResponsePreference" or "responseAutoClose")
            return JsonSerializer.SerializeToElement(new { type = "authorityProgress" });
        if (ownCommand) return command;
        return JsonSerializer.SerializeToElement(new { type });
    }

    private static JsonElement SanitizeRecordedState(JsonElement state, int viewer)
    {
        var root = JsonNode.Parse(state.GetRawText())?.AsObject();
        if (root is null) return state;
        L12GameState? authorityState;
        try { authorityState = JsonSerializer.Deserialize<L12GameState>(state.GetRawText(), RecordedStateJson); }
        catch (JsonException) { authorityState = null; }
        var players = root["Players"] as JsonArray;
        if (players is not null)
        {
            for (var playerIndex = 0; playerIndex < players.Count; playerIndex++)
            {
                if (players[playerIndex] is not JsonObject player) continue;
                if (player["Name"] is JsonValue nameValue && nameValue.TryGetValue<string>(out var playerName))
                    player["Name"] = L12UsernamePolicy.PublicName(playerName);
                player.Remove("DeckName");
                player.Remove("deckName");
                RedactCardArray(player["Library"] as JsonArray, "牌库");
                if (playerIndex != viewer) RedactCardArray(player["Hand"] as JsonArray, "对方手牌");
                RedactCoveredField(player["Field"] as JsonArray, playerIndex, viewer);
                if (playerIndex != viewer && player["SpecialZones"] is JsonObject special
                    && special["NezhaToken"] is JsonObject attachment && attachment["Hidden"]?.GetValue<bool>() != false)
                    special["NezhaToken"] = new JsonObject { ["Hidden"] = true };
                if (playerIndex != viewer && player["SpecialZones"] is JsonObject zones
                    && zones["Trials"] is JsonArray trials)
                {
                    for (var index = 0; index < trials.Count; index++)
                    {
                        if (trials[index] is JsonObject trial && trial["TrialCompleted"]?.GetValue<bool>() != true)
                            trials[index] = HiddenCard($"hidden-trial-{index}", "未揭示试炼");
                    }
                }
            }
        }
        RedactCardArray(root["DisasterDeck"] as JsonArray, "天灾牌库");
        RedactCardArray(root["DisasterPool"] as JsonArray, "天灾候选");
        RedactCardArray(root["SelectedDisasters"] as JsonArray, "待选天灾");
        ProjectRecordedDisastersAndEvents(root, authorityState, viewer);
        if (root["OperationsPolicy"] is JsonObject operationsPolicy)
        {
            operationsPolicy.Remove("VersionId");
            operationsPolicy.Remove("DisasterCardIds");
            operationsPolicy.Remove("FeatureFlags");
        }
        RedactRecordedStack(root["EffectStack"] as JsonArray, players, viewer);
        RedactRecordedStack(root["DeferredEffectStack"] as JsonArray, players, viewer);
        RedactCombatChoices(root["PendingDefense"] as JsonObject);
        if (root["SuspendedCombatContexts"] is JsonArray contexts)
            foreach (var context in contexts) RedactCombatChoices(context as JsonObject);
        if (root["AuthorityEvents"] is JsonArray authorityEvents)
        {
            foreach (var node in authorityEvents)
            {
                if (node is not JsonObject authority) continue;
                if (authority["Data"] is JsonObject data) data.Remove("blockIds");
                if (authority["Type"]?.GetValue<string>() != "effect-hand-add") continue;
                authority["SourceInstanceId"] = string.Empty;
                authority["TargetInstanceId"] = string.Empty;
            }
        }
        root["PendingPrompts"] = new JsonArray();
        root["PendingActivations"] = new JsonArray();
        // These are declaration work queues, not public resolved effects. They
        // contain hidden battlefield/hand identities before the reveal boundary.
        root["PendingTriggerBatches"] = new JsonArray();
        root["PendingTriggerStackCandidates"] = new JsonArray();
        // Allocation counters advance for private declarations too. Ordinary replay
        // consumes recorded frames and visible event IDs, never these authority-only
        // high-water marks. Keep them in raw archives/checkpoints, not this projection.
        foreach (var counter in new[] { "EventSequence", "PromptSequence", "StackSequence",
            "ActivationSequence", "TriggerBatchSequence", "AuthorityEventSequence" })
            root.Remove(counter);
        root["Log"] = new JsonArray();
        root.Remove("PlayerResponseModes");
        if (root["ResponseWindow"] is JsonObject responseWindow)
        {
            responseWindow.Remove("FrozenPlayerResponseModes");
            responseWindow.Remove("AutoClosePromptId");
            responseWindow.Remove("AutoCloseStackItemId");
            responseWindow.Remove("AutoClosePriorityPlayer");
            responseWindow.Remove("AutoCloseDeadlineUtc");
        }
        L12TrialProgressVisibility.RedactRecordedState(root);
        return JsonSerializer.SerializeToElement(root);
    }

    private static void ProjectRecordedDisastersAndEvents(JsonObject root,
        L12GameState? authorityState, int viewer)
    {
        if (authorityState is null)
        {
            // A legacy or malformed state that cannot be interpreted must fail closed at the
            // player replay boundary. Internal authority replay remains available via GetMatchAsync.
            root["ChosenDisasters"] = new JsonArray();
            root["Events"] = new JsonArray();
            root["LastAction"] = null;
            return;
        }

        root["ChosenDisasters"] = new JsonArray(authorityState.ChosenDisasters.Select(card =>
            L12RecipientVisibility.CanSeeDisaster(authorityState, card, viewer,
                revealAllDisasters: false)
                ? JsonSerializer.SerializeToNode(card)
                : HiddenDisaster(card.InstanceId,
                    authorityState.ChosenDisasterOwners.GetValueOrDefault(card.InstanceId,
                        card.OwnerIndex ?? -1))).ToArray());

        root["Events"] = new JsonArray(authorityState.Events
            .TakeLast(L12GameEngine.MaximumSnapshotEvents)
            .Where(actionEvent => L12RecipientVisibility.CanSeeActionEvent(actionEvent, viewer))
            .Select(actionEvent => JsonSerializer.SerializeToNode(
                L12RecipientVisibility.ProjectActionEvent(authorityState, actionEvent, viewer,
                    revealAllDisasters: false)))
            .ToArray());
        root["LastAction"] = authorityState.LastAction is null
            || !L12RecipientVisibility.CanSeeActionEvent(authorityState.LastAction, viewer)
            ? null
            : JsonSerializer.SerializeToNode(L12RecipientVisibility.ProjectActionEvent(
                authorityState, authorityState.LastAction, viewer, revealAllDisasters: false));
    }

    private static JsonObject HiddenDisaster(string instanceId, int ownerIndex) => new()
    {
        ["InstanceId"] = instanceId,
        ["Hidden"] = true,
        ["OwnerIndex"] = ownerIndex,
    };

    private static void RedactCardArray(JsonArray? cards, string label)
    {
        if (cards is null) return;
        for (var index = 0; index < cards.Count; index++)
            cards[index] = HiddenCard($"hidden-{label}-{index}", label);
    }

    private static void RedactCoveredField(JsonArray? field, int controller, int viewer)
    {
        if (field is null) return;
        foreach (var rowNode in field)
        {
            if (rowNode is not JsonArray row) continue;
            for (var slot = 0; slot < row.Count; slot++)
            {
                if (row[slot] is not JsonObject card || card["Hidden"]?.GetValue<bool>() != true) continue;
                var owner = card["OwnerIndex"] is JsonValue ownerValue && ownerValue.TryGetValue<int>(out var parsed)
                    ? parsed : controller;
                if (owner == viewer)
                {
                    card["IdentityKnown"] = true;
                    continue;
                }
                var instanceId = card["InstanceId"]?.GetValue<string>() ?? $"hidden-field-{controller}-{slot}";
                row[slot] = HiddenCard(instanceId, "覆盖的卡牌");
            }
        }
    }

    private static JsonObject HiddenCard(string instanceId, string label) => new()
    {
        ["InstanceId"] = instanceId,
        ["CardId"] = "hidden-card",
        ["Name"] = label,
        ["CardType"] = "covered",
        ["Faction"] = "hidden",
        ["ImageUrl"] = "/assets/l12/card-back-official-v3.webp",
        ["Cost"] = 0,
        ["BaseTroops"] = 0,
        ["Troops"] = 0,
        ["DisasterLevel"] = 0,
        ["Hidden"] = true,
        ["IdentityKnown"] = false,
        ["Tapped"] = false,
        ["SummonRound"] = 0,
    };

    private static void RedactCombatChoices(JsonObject? pending)
    {
        if (pending is null) return;
        // Player replay uses settled events. Pending selections can still point into a hand.
        pending.Remove("LethalReplacementSubstitutes");
        pending.Remove("DeclaredBlockIds");
    }

    private static readonly string[] PrivateCardSelectionKeys =
    [
        // The first half of a two-step return still refers to a card in hand.
        "return-card",
        "prometheus-top", "telemachusTop", "shanhe-top", "reorder-cards", "reorder-order",
        "oiran-cards", "festival-cards", "camp-top", "faction-search-top", "rune-power-top",
    ];

    private static void RedactRecordedStack(JsonArray? stack, JsonArray? players, int viewer)
    {
        if (stack is null) return;
        foreach (var node in stack)
        {
            if (node is not JsonObject item || item["Data"] is not JsonObject data) continue;
            data.Remove("blockIds");
            // Preserve public reveals in events, never use the private work list as a public fact.
            if (viewer < 0 || item["Controller"]?.GetValue<int>() != viewer)
                foreach (var key in PrivateCardSelectionKeys) data.Remove(key);
            if (data["eventType"]?.GetValue<string>() != "effect-hand-add") continue;
            item["SourceInstanceId"] = string.Empty;
            item["SourceCardId"] = string.Empty;
            item["SourceName"] = "加入手牌事件";
            var controller = item["Controller"]?.GetValue<int>() ?? viewer;
            var playerName = players?[controller]?["Name"]?.GetValue<string>() ?? "玩家";
            item["Text"] = $"{playerName}因效果将1张牌加入手牌";
            item["Targets"] = new JsonArray();
            data["targetInstanceId"] = string.Empty;
        }
    }

    private static bool TryProperty(JsonElement element, string pascal, string camel, out JsonElement value)
        => element.TryGetProperty(pascal, out value) || element.TryGetProperty(camel, out value);

    private static int ReadInt(JsonElement element, string pascal, string camel)
        => TryProperty(element, pascal, camel, out var value) && value.TryGetInt32(out var result) ? result : 0;

    private static string ReadString(JsonElement element, string pascal, string camel)
        => TryProperty(element, pascal, camel, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty : string.Empty;

    private static L12MatchSummary ReadSummary(SqliteDataReader reader) => new(
        reader.GetString(0), reader.GetString(1), L12UsernamePolicy.PublicName(reader.GetString(2)),
        L12UsernamePolicy.PublicName(reader.GetString(3)),
        reader.GetString(4), reader.GetString(5), reader.GetString(6),
        reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetInt32(8),
        reader.IsDBNull(9) ? null : reader.GetString(9), reader.IsDBNull(10) ? null : reader.GetString(10),
        reader.GetInt32(11), reader.IsDBNull(12) ? null : reader.GetString(12),
        reader.IsDBNull(13) ? null : reader.GetString(13));

    // Preserve the original recorder lifetime contract. Disposing the managed
    // gate without a holder/waiter shutdown protocol can throw after a commit.
    public ValueTask DisposeAsync() => StopSiteActivityAsync();

    private static async Task EnsureColumnAsync(SqliteConnection connection, string table, string column,
        string declaration)
    {
        var inspect = connection.CreateCommand();
        inspect.CommandText = $"PRAGMA table_info({table});";
        await using (var reader = await inspect.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return;
        var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {declaration};";
        await alter.ExecuteNonQueryAsync();
    }
}

public sealed record L12MatchSummary(
    string MatchId, string RoomCode, string Player0, string Player1, string Deck0, string Deck1,
    string StartedUtc, string? EndedUtc, int? Winner, string? FinalHash, string? Error, int CommandCount,
    string? Master0 = null, string? Master1 = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ModeId { get; init; }
}

public sealed record L12RecordedCommand(
    long Sequence, string ReceivedUtc, int PlayerIndex, JsonElement Command, bool Accepted,
    string? Error, long Revision, string StateHash, JsonElement State);

public sealed record L12MatchDetail(L12MatchSummary Match, IReadOnlyList<L12RecordedCommand> Commands,
    int? ViewerPlayerIndex = null);

public sealed record L12PlayerReplayPage(L12MatchSummary Match, IReadOnlyList<L12RecordedCommand> Items,
    string? NextCursor, int Limit, long PageBytes, long TotalCommands, int ViewerPlayerIndex);

public sealed record L12RankingMatch(
    string MatchId, string Player0, string Player1, string StartedUtc, string EndedUtc, int? Winner,
    string Master0, string Master1, int FirstPlayer, string? MasterId0 = null, string? MasterId1 = null,
    string? AccountId0 = null, string? AccountId1 = null);
