using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

internal sealed record L12PersistedCheckpoint(
    long Sequence,
    long Revision,
    string StateHash,
    string StateJson,
    long RandomDrawCount,
    L12RandomState RandomState,
    long CardFactSignalSequence,
    bool AutoPassEmptyResponses,
    bool ConcealHiddenResponseAvailability, byte[]? Report = null);

internal sealed record L12PersistedActionRequest(
    int PlayerIndex, string RequestId, bool Accepted, string? Error, long Revision);
internal sealed record L12JournalRecoveryState(
    L12GameEngine Engine, long CommandSequence,
    IReadOnlyList<L12PersistedActionRequest> ProcessedRequests);

internal sealed record L12StoredCheckpointRow(
    long Sequence,
    long Revision,
    string StateHash,
    string StateEncoding,
    byte[] StateBlob,
    int UncompressedBytes,
    long RandomDrawCount,
    long CardFactSignalSequence,
    bool AutoPassEmptyResponses,
    bool ConcealHiddenResponseAvailability,
    int RandomStateVersion,
    byte[]? RandomStateBlob, byte[]? Report = null);

internal readonly record struct L12JournalDurableBounds(
    long? EventSequence,
    long? RequestSequence,
    long? ActionEventSequence,
    long? CheckpointSequence)
{
    internal long UpperBound => new[]
    {
        EventSequence ?? 0,
        RequestSequence ?? 0,
        ActionEventSequence ?? 0,
        CheckpointSequence ?? 0,
    }.Max();
}

internal sealed record L12ReplayIncompatibilityEvidence(
    string Reason,
    long? Sequence,
    string? CommandType,
    string Dimension);

public sealed partial class MatchRecorder
{
    private const string ReplayIncompatibleMarker = "l12.replay-incompatible";
    private const string ReplayIncompatibleReason = "l12.replay-incompatible.reason";
    private const string ReplayIncompatibleSequence = "l12.replay-incompatible.sequence";
    private const string ReplayIncompatibleCommandType = "l12.replay-incompatible.command-type";
    private const string ReplayIncompatibleDimension = "l12.replay-incompatible.dimension";
    internal const int JournalStorageVersion = L12PersistenceContract.CurrentJournalStorageVersion;
    internal const int CheckpointInterval = 32;
    private readonly object _journalCatalogGate = new();
    private L12Catalog? _journalCatalog;
    private bool _journalCatalogExplicitlyAttached;

    internal static bool TryGetReplayIncompatibility(Exception error,
        out L12ReplayIncompatibilityEvidence? evidence)
    {
        evidence = null;
        if (error is not InvalidDataException
            || error.Data[ReplayIncompatibleMarker] is not true) return false;
        evidence = new L12ReplayIncompatibilityEvidence(
            SafeReplayIncompatibilityReason(error.Data[ReplayIncompatibleReason] as string),
            error.Data[ReplayIncompatibleSequence] is long sequence ? sequence : null,
            SafeReplayCommandType(error.Data[ReplayIncompatibleCommandType] as string),
            SafeReplayIncompatibilityDimension(error.Data[ReplayIncompatibleDimension] as string));
        return true;
    }

    private static void MarkReplayIncompatible(InvalidDataException error, string reason,
        long? sequence, string? commandType, string dimension)
    {
        error.Data[ReplayIncompatibleMarker] = true;
        error.Data[ReplayIncompatibleReason] = SafeReplayIncompatibilityReason(reason);
        if (sequence is not null) error.Data[ReplayIncompatibleSequence] = sequence.Value;
        if (!string.IsNullOrWhiteSpace(commandType))
            error.Data[ReplayIncompatibleCommandType] = SafeReplayCommandType(commandType)!;
        error.Data[ReplayIncompatibleDimension] = SafeReplayIncompatibilityDimension(dimension);
    }

    private static string SafeReplayIncompatibilityReason(string? reason)
        => reason is "checkpoint-load" or "checkpoint-validation" or "command-sequence"
            or "command-type" or "command-replay" or "command-validation"
            ? reason : "journal-reconstruction";

    private static string SafeReplayIncompatibilityDimension(string? dimension)
        => dimension is "checkpoint" or "sequence" or "command-payload" or "accepted"
            or "revision" or "state-hash"
            ? dimension : "stored-record";

    private static string? SafeReplayCommandType(string? commandType)
    {
        if (commandType is null) return null;
        if (string.Equals(commandType, "authorityConclusion", StringComparison.OrdinalIgnoreCase))
            return "authorityConclusion";
        if (string.Equals(commandType, "setResponsePreference", StringComparison.OrdinalIgnoreCase))
            return "setResponsePreference";
        if (string.Equals(commandType, "responseAutoClose", StringComparison.OrdinalIgnoreCase))
            return "responseAutoClose";
        return commandType switch
        {
            "resolvePrompt" or "mulligan" or "advancePhase" or "playCard" or "attack"
                or "resolveDefense" or "move" or "cavalryMove" or "activateAbility"
                or "flipHidden" or "endTurn" or "surrender"
                or "addCard" or "placeCard" or "moveHandCard" or "playHandCard"
                or "destroyCard" or "returnCardToHand" or "resetCardEffects"
                or "setCardState" or "setTroops" or "startAttack" or "readyAll"
                or "restAll" or "destroyAll" or "addMorale" or "readyMorale"
                or "restMorale" or "draw" or "mill" or "shuffleLibrary" or "setLife"
                or "setDisaster" or "triggerDisaster" or "replaceDisaster" or "setPhase"
                or "nextPhase" => commandType,
            _ => "unknown",
        };
    }

    internal void AttachCatalog(L12Catalog catalog)
    {
        lock (_journalCatalogGate)
        {
            if (_journalCatalogExplicitlyAttached && !ReferenceEquals(_journalCatalog, catalog))
                throw new InvalidOperationException("对局记录器不能在运行中切换卡牌目录");
            _journalCatalog = catalog;
            _journalCatalogExplicitlyAttached = true;
        }
    }

    private L12Catalog ResolveJournalCatalog()
    {
        lock (_journalCatalogGate)
        {
            if (_journalCatalog is not null) return _journalCatalog;
            var bundledData = Path.Combine(AppContext.BaseDirectory, "Data");
            if (!Directory.Exists(bundledData))
                throw new InvalidOperationException("读取 v2 回放前必须绑定权威卡牌目录");
            return _journalCatalog = L12Catalog.Load(bundledData);
        }
    }

    internal void RegisterRecoveredEngine(L12GameEngine engine)
    {
        engine.ClearDisasterSetupObservations();
        if (!UsesJournalV2(engine)) return;
        _factLocationBaselines[engine.State.MatchId] = new(CaptureLocations(engine.State), null);
        engine.MarkEventsPersisted(engine.State.EventSequence);
        engine.MarkCardFactsPersisted(engine.CardFactSignalSequence);
    }

    private static async Task InitializeJournalSchemaAsync(SqliteConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS match_state_checkpoints (
                match_id TEXT NOT NULL,
                sequence INTEGER NOT NULL,
                revision INTEGER NOT NULL,
                state_hash TEXT NOT NULL,
                state_encoding TEXT NOT NULL,
                state_blob BLOB NOT NULL,
                uncompressed_bytes INTEGER NOT NULL,
                random_draw_count INTEGER NOT NULL,
                random_state_version INTEGER NOT NULL DEFAULT 0,
                random_state_blob BLOB,
                card_fact_signal_sequence INTEGER NOT NULL,
                auto_pass_empty_responses INTEGER NOT NULL,
                conceal_hidden_response_availability INTEGER NOT NULL,
                created_utc TEXT NOT NULL,
                PRIMARY KEY(match_id, sequence),
                FOREIGN KEY(match_id) REFERENCES matches(match_id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS ix_match_state_checkpoints_latest
                ON match_state_checkpoints(match_id, sequence DESC);
            CREATE TABLE IF NOT EXISTS match_action_events (
                match_id TEXT NOT NULL,
                event_sequence INTEGER NOT NULL,
                command_sequence INTEGER NOT NULL,
                revision INTEGER NOT NULL,
                event_json TEXT NOT NULL,
                created_utc TEXT NOT NULL,
                PRIMARY KEY(match_id, event_sequence),
                FOREIGN KEY(match_id) REFERENCES matches(match_id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS ix_match_action_events_command
                ON match_action_events(match_id, command_sequence);
            CREATE TABLE IF NOT EXISTS match_action_requests (
                match_id TEXT NOT NULL,
                player_index INTEGER NOT NULL,
                request_id TEXT NOT NULL,
                command_sequence INTEGER NOT NULL,
                accepted INTEGER NOT NULL,
                error TEXT,
                revision INTEGER NOT NULL,
                state_hash TEXT NOT NULL,
                created_utc TEXT NOT NULL,
                PRIMARY KEY(match_id, player_index, request_id),
                FOREIGN KEY(match_id) REFERENCES matches(match_id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS ix_match_action_requests_recent
                ON match_action_requests(match_id, command_sequence DESC);
            CREATE TRIGGER IF NOT EXISTS trg_match_events_v2_sparse_state
            BEFORE INSERT ON match_events
            WHEN NEW.state_json <> '{}'
              AND COALESCE((SELECT storage_version FROM matches WHERE match_id=NEW.match_id),1) >= 2
            BEGIN
                SELECT RAISE(ABORT, 'v2 match_events.state_json must remain {}');
            END;
            """;
        await command.ExecuteNonQueryAsync();
        await EnsureColumnAsync(connection, "match_state_checkpoints", "random_state_version",
            "INTEGER NOT NULL DEFAULT 0");
        await EnsureColumnAsync(connection, "match_state_checkpoints", "random_state_blob", "BLOB");
        await EnsureColumnAsync(connection, "match_state_checkpoints", "battle_report", "BLOB");
    }

    private static bool UsesJournalV2(L12GameEngine? engine)
        => engine?.State.StateFormatVersion >= JournalStorageVersion;

    internal static void ValidateJournalV2CommandStateJson(string stateJson)
    {
        if (string.Equals(stateJson, "{}", StringComparison.Ordinal)) return;
        L12PerformanceMetrics.Value("persistence.v2-state-json-anomaly", 1);
        L12Log.Error("matchrecorder-journal", "[L12存储异常] v2 普通命令 state_json 非空对象，已拒绝持久化。");
        throw new InvalidDataException("v2 普通命令 state_json 必须保持为 '{}'");
    }

    private static async Task PersistActionEventsAsync(SqliteConnection connection,
        SqliteTransaction transaction, L12GameEngine engine, long commandSequence,
        string occurredUtc, IReadOnlyList<(string Value, string Replacement)> identityReplacements,
        AppendWriter? writer = null)
    {
        using var standalone = writer is null ? connection.CreateCommand() : null;
        foreach (var actionEvent in engine.UnpersistedEvents)
        {
            var journalEvent = new Dictionary<string, object?>
            {
                ["Sequence"] = actionEvent.Sequence,
                ["Type"] = actionEvent.Type,
                ["PlayerIndex"] = actionEvent.PlayerIndex,
                ["Text"] = actionEvent.Text,
                ["Cards"] = actionEvent.Cards.Select(card => new
                {
                    card.CardId,
                    card.InstanceId,
                }).ToArray(),
            };
            static void AddOptional(Dictionary<string, object?> values, string key, object? value)
            {
                if (value is not null) values[key] = value;
            }
            AddOptional(journalEvent, "OriginZone", actionEvent.OriginZone);
            AddOptional(journalEvent, "EffectText", actionEvent.EffectText);
            AddOptional(journalEvent, "EffectSceneId", actionEvent.EffectSceneId);
            AddOptional(journalEvent, "EffectAbilityId", actionEvent.EffectAbilityId);
            AddOptional(journalEvent, "EffectSegmentId", actionEvent.EffectSegmentId);
            AddOptional(journalEvent, "EffectSegmentIndex", actionEvent.EffectSegmentIndex);
            AddOptional(journalEvent, "EffectSegmentCount", actionEvent.EffectSegmentCount);
            AddOptional(journalEvent, "EffectBranchId", actionEvent.EffectBranchId);
            AddOptional(journalEvent, "EffectBranchLabel", actionEvent.EffectBranchLabel);
            AddOptional(journalEvent, "EffectResultStatus", actionEvent.EffectResultStatus);
            AddOptional(journalEvent, "PlayerLogGroupId", actionEvent.PlayerLogGroupId);
            AddOptional(journalEvent, "PlayerLogTiming", actionEvent.PlayerLogTiming);
            AddOptional(journalEvent, "PlayerLogDecisionLabel", actionEvent.PlayerLogDecisionLabel);
            AddOptional(journalEvent, "PlayerLogSemantic", actionEvent.PlayerLogSemantic);
            var insert = standalone ?? (writer!.ActionInsert ??= connection.CreateCommand());
            insert.Transaction = transaction;
            insert.Parameters.Clear();
            if (insert.CommandText.Length == 0)
                insert.CommandText = """
                    INSERT INTO match_action_events(
                        match_id,event_sequence,command_sequence,revision,event_json,created_utc)
                    VALUES($match,$event,$command,$revision,$json,$utc);
                    """;
            insert.Parameters.AddWithValue("$match", engine.State.MatchId);
            insert.Parameters.AddWithValue("$event", actionEvent.Sequence);
            insert.Parameters.AddWithValue("$command", commandSequence);
            insert.Parameters.AddWithValue("$revision", engine.State.Revision);
            insert.Parameters.AddWithValue("$json", ApplyIdentityReplacements(
                JsonSerializer.Serialize(journalEvent), identityReplacements));
            insert.Parameters.AddWithValue("$utc", occurredUtc);
            await insert.ExecuteNonQueryAsync();
        }
    }

    private sealed record PreparedCheckpoint(byte[] Compressed, int RawBytes, int JsonChars, byte[]? BattleReport);

    private static Task<PreparedCheckpoint> PrepareCheckpointAsync(string stateJson, L12GameEngine engine) =>
        CompressCheckpointAsync(Encoding.UTF8.GetBytes(stateJson), stateJson.Length, engine);

    private static async Task<PreparedCheckpoint> CompressCheckpointAsync(ReadOnlyMemory<byte> raw, int jsonChars, L12GameEngine engine)
    {
        using var output = new MemoryStream();
        using (var brotli = new BrotliStream(output, CompressionLevel.Fastest, leaveOpen: true))
            await brotli.WriteAsync(raw);
        return new(output.ToArray(), raw.Length, jsonChars, engine.EncodeReport());
    }

    private static async Task PersistCheckpointAsync(SqliteConnection connection,
        SqliteTransaction transaction, L12GameEngine engine, long commandSequence,
        string stateHash, string? stateJson, string occurredUtc, PreparedCheckpoint? prepared = null)
    {
        var randomState = engine.RandomState
            ?? throw new InvalidOperationException("v2 检查点缺少可持久化随机状态");
        prepared ??= await PrepareCheckpointAsync(stateJson ?? throw new ArgumentNullException(nameof(stateJson)), engine);
        var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO match_state_checkpoints(
                match_id,sequence,revision,state_hash,state_encoding,state_blob,uncompressed_bytes,
                random_draw_count,card_fact_signal_sequence,auto_pass_empty_responses,
                conceal_hidden_response_availability,created_utc,random_state_version,random_state_blob,battle_report)
            VALUES($match,$sequence,$revision,$hash,'json-br-v1',$state,$bytes,$random,$facts,$autoPass,$conceal,$utc,
                   $randomStateVersion,$randomState,$report)
            ON CONFLICT(match_id,sequence) DO UPDATE SET
                revision=excluded.revision,state_hash=excluded.state_hash,
                state_encoding=excluded.state_encoding,state_blob=excluded.state_blob,
                uncompressed_bytes=excluded.uncompressed_bytes,
                random_draw_count=excluded.random_draw_count,
                card_fact_signal_sequence=excluded.card_fact_signal_sequence,
                auto_pass_empty_responses=excluded.auto_pass_empty_responses,
                conceal_hidden_response_availability=excluded.conceal_hidden_response_availability,
                created_utc=excluded.created_utc,
                random_state_version=excluded.random_state_version,
                random_state_blob=excluded.random_state_blob,battle_report=excluded.battle_report;
            """;
        insert.Parameters.AddWithValue("$match", engine.State.MatchId);
        insert.Parameters.AddWithValue("$sequence", commandSequence);
        insert.Parameters.AddWithValue("$revision", engine.State.Revision);
        insert.Parameters.AddWithValue("$hash", stateHash);
        insert.Parameters.AddWithValue("$state", prepared.Compressed);
        insert.Parameters.AddWithValue("$bytes", prepared.RawBytes);
        insert.Parameters.AddWithValue("$random", engine.RandomDrawCount);
        insert.Parameters.AddWithValue("$randomStateVersion", randomState.Version);
        insert.Parameters.AddWithValue("$report", (object?)prepared.BattleReport ?? DBNull.Value);
        insert.Parameters.AddWithValue("$randomState", L12DeterministicRandom.EncodeState(randomState));
        insert.Parameters.AddWithValue("$facts", engine.CardFactSignalSequence);
        insert.Parameters.AddWithValue("$autoPass", engine.AutoPassEmptyResponses ? 1 : 0);
        insert.Parameters.AddWithValue("$conceal", engine.ConcealHiddenResponseAvailability ? 1 : 0);
        insert.Parameters.AddWithValue("$utc", occurredUtc);
        await insert.ExecuteNonQueryAsync();
    }

    internal async Task<L12PersistedCheckpoint?> LoadLatestCheckpointAsync(string matchId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT sequence,revision,state_hash,state_encoding,state_blob,uncompressed_bytes,
                   random_draw_count,card_fact_signal_sequence,auto_pass_empty_responses,
                   conceal_hidden_response_availability,random_state_version,random_state_blob,battle_report
            FROM match_state_checkpoints WHERE match_id=$match
            ORDER BY sequence DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        if (!string.Equals(reader.GetString(3), "json-br-v1", StringComparison.Ordinal))
            throw new InvalidDataException("对局检查点编码版本不受支持");
        var expectedBytes = reader.GetInt32(5);
        await using var input = new MemoryStream((byte[])reader[4], writable: false);
        await using var brotli = new BrotliStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream(expectedBytes);
        await brotli.CopyToAsync(output, cancellationToken);
        if (output.Length != expectedBytes) throw new InvalidDataException("对局检查点长度校验失败");
        return new L12PersistedCheckpoint(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
            Encoding.UTF8.GetString(output.GetBuffer(), 0, checked((int)output.Length)), reader.GetInt64(6), ReadRandomState(reader),
            reader.GetInt64(7),
            reader.GetInt32(8) == 1, reader.GetInt32(9) == 1,
            reader.FieldCount > 12 && !reader.IsDBNull(12) ? (byte[])reader[12] : null);
    }

    internal async Task<IReadOnlyList<L12PersistedActionRequest>> LoadProcessedActionRequestsAsync(
        string matchId, int limit = 256, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT player_index,request_id,accepted,error,revision
            FROM match_action_requests
            WHERE match_id=$match
            ORDER BY command_sequence DESC LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 1024));
        var result = new List<L12PersistedActionRequest>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            result.Add(new L12PersistedActionRequest(reader.GetInt32(0), reader.GetString(1),
                reader.GetInt32(2) == 1, reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetInt64(4)));
        result.Reverse();
        return result;
    }

    private async Task<IReadOnlyList<L12RecordedCommand>> ReconstructJournalCommandsAsync(
        SqliteConnection connection, string matchId, long lastSequence = long.MaxValue,
        long afterSequence = 0,
        CancellationToken cancellationToken = default,
        Func<L12RecordedCommand, bool>? acceptProjectedFrame = null, long? maximumInputBytes = null)
    {
        var catalog = ResolveJournalCatalog();
        long? incompatibleSequence = null;
        string? incompatibleCommandType = null;
        var incompatibleReason = "checkpoint-load";
        var incompatibleDimension = "checkpoint";
        try
        {
        // 账号匿名化会按隐私要求改写历史快照中的显示名。旧 hash 仍作为脱敏前的
        // 审计锚点保留，但不能再用来验证已明确标记过的脱敏副本。
        var verifyStateHashes = !await IsIdentityScrubbedAsync(connection, matchId, cancellationToken);
        var checkpointCommand = connection.CreateCommand();
        checkpointCommand.CommandText = """
            SELECT sequence,revision,state_hash,state_encoding,state_blob,uncompressed_bytes,
                   random_draw_count,card_fact_signal_sequence,auto_pass_empty_responses,
                   conceal_hidden_response_availability,random_state_version,random_state_blob
            FROM match_state_checkpoints
            WHERE match_id=$match AND sequence<=$after
            ORDER BY sequence DESC LIMIT 1;
            """;
        checkpointCommand.Parameters.AddWithValue("$match", matchId);
        checkpointCommand.Parameters.AddWithValue("$after", Math.Max(0, afterSequence));
        L12PersistedCheckpoint initial;
        await using (var reader = await checkpointCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
                throw new InvalidDataException("v2 对局缺少可用检查点");
            initial = await ReadCheckpointAsync(reader, cancellationToken, maximumInputBytes, matchId);
        }
        incompatibleSequence = initial.Sequence;
        incompatibleReason = "checkpoint-validation";
        var engine = L12GameEngine.RestoreCheckpoint(catalog, initial.StateJson,
            initial.RandomState, initial.CardFactSignalSequence,
            initial.AutoPassEmptyResponses, initial.ConcealHiddenResponseAvailability, _utcNow);
        if (engine.State.Revision != initial.Revision
            || (verifyStateHashes
                && !string.Equals(engine.ComputeStateHash(), initial.StateHash, StringComparison.Ordinal)))
            throw new InvalidDataException("v2 初始检查点哈希不一致");

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT sequence,received_utc,player_index,command_json,accepted,error,revision,state_hash
            FROM match_events
            WHERE match_id=$match AND sequence>$checkpoint AND sequence<=$last
            ORDER BY sequence;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        command.Parameters.AddWithValue("$checkpoint", initial.Sequence);
        command.Parameters.AddWithValue("$last", lastSequence);
        var result = new List<L12RecordedCommand>();
        var expectedSequence = initial.Sequence;
        using var pageBuffer = maximumInputBytes is { } budget ? new ReplayInputBuffer(matchId, budget) : null;
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sequence = rows.GetInt64(0);
            incompatibleSequence = sequence;
            incompatibleCommandType = null;
            incompatibleReason = "command-sequence";
            incompatibleDimension = "sequence";
            if (sequence != ++expectedSequence) throw new InvalidDataException("v2 命令序号不连续");
            var commandJson = rows.GetString(3);
            if (maximumInputBytes is { } commandLimit && Encoding.UTF8.GetByteCount(commandJson) > commandLimit)
                throw PlayerReplayInputTooLarge(matchId);
            var receivedUtc = DateTimeOffset.Parse(rows.GetString(1));
            using var commandDocument = JsonDocument.Parse(commandJson);
            var commandRoot = commandDocument.RootElement;
            var type = commandRoot.TryGetProperty("type", out var lowerType)
                ? lowerType.GetString()
                : commandRoot.TryGetProperty("Type", out var upperType) ? upperType.GetString() : null;
            incompatibleReason = "command-type";
            incompatibleDimension = "command-payload";
            if (string.IsNullOrWhiteSpace(type)) throw new InvalidDataException("v2 命令缺少类型");
            incompatibleCommandType = type;
            incompatibleReason = "command-replay";
            incompatibleDimension = "command-payload";
            var accepted = rows.GetInt32(4) == 1;
            var outcome = ReplayJournalCommand(engine, rows.GetInt32(2), type, commandRoot,
                receivedUtc, accepted);
            var revision = rows.GetInt64(6);
            var stateHash = rows.GetString(7);
            var acceptedMatches = outcome.Accepted == accepted;
            var revisionMatches = engine.State.Revision == revision;
            var hashMatches = !verifyStateHashes
                              || string.Equals(engine.ComputeStateHash(), stateHash,
                                  StringComparison.Ordinal);
            if (!acceptedMatches || !revisionMatches || !hashMatches)
            {
                incompatibleReason = "command-validation";
                incompatibleDimension = !acceptedMatches ? "accepted"
                    : !revisionMatches ? "revision" : "state-hash";
                throw new InvalidDataException($"v2 命令重放校验失败：{sequence}");
            }
            cancellationToken.ThrowIfCancellationRequested();
            // A page may start between checkpoints. Validate the prefix exactly as before,
            // but no reader consumes its frames. Keep the player input guard (including
            // envelope overhead) without constructing a JsonDocument or cloning its state.
            if (sequence <= afterSequence)
            {
                if (maximumInputBytes is { } prefixLimit)
                {
                    using var sizing = new ReplayInputSizer(matchId, prefixLimit);
                    JsonSerializer.Serialize(sizing, new
                    {
                        Sequence = sequence, ReceivedUtc = rows.GetString(1), PlayerIndex = rows.GetInt32(2),
                        Command = commandRoot, Accepted = accepted, Error = rows.IsDBNull(5) ? null : rows.GetString(5),
                        Revision = revision, StateHash = stateHash, State = engine.State,
                    });
                }
                continue;
            }
            var state = pageBuffer is not null
                ? SerializeBoundedReplayState(engine.State, pageBuffer)
                : JsonSerializer.SerializeToElement(engine.State);
            var item = new L12RecordedCommand(sequence, rows.GetString(1), rows.GetInt32(2),
                commandRoot.Clone(), accepted, rows.IsDBNull(5) ? null : rows.GetString(5),
                revision, stateHash, state);
            if (maximumInputBytes is { } frameLimit)
            {
                using var frameBuffer = new ReplayInputSizer(matchId, frameLimit);
                JsonSerializer.Serialize(frameBuffer, item);
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (acceptProjectedFrame is null) result.Add(item);
            else if (!acceptProjectedFrame(item)) break;
        }
        return result;
        }
        catch (InvalidDataException error)
        {
            MarkReplayIncompatible(error, incompatibleReason, incompatibleSequence,
                incompatibleCommandType, incompatibleDimension);
            throw;
        }
    }

    internal async Task<L12JournalRecoveryState?> LoadJournalEngineAsync(string matchId,
        CancellationToken cancellationToken = default)
    {
        var catalog = ResolveJournalCatalog();
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        if (await ReadStorageVersionAsync(connection, matchId, cancellationToken) < JournalStorageVersion)
            return null;
        var verifyStateHashes = !await IsIdentityScrubbedAsync(connection, matchId, cancellationToken);
        var bounds = await ReadJournalDurableBoundsAsync(connection, matchId, cancellationToken);
        ValidateJournalDurableBounds(bounds);
        var durableUpperBound = bounds.UpperBound;
        var beforeSequence = long.MaxValue;
        Exception? latestCheckpointDamage = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stored = await LoadStoredCheckpointBeforeAsync(connection, matchId, beforeSequence,
                cancellationToken);
            if (stored is null) break;
            beforeSequence = stored.Sequence;

            // Storage/random/state format incompatibility is a contract boundary, not physical damage.
            // It must fail explicitly instead of being hidden by an older checkpoint.
            ValidateCheckpointCompatibility(stored);
            L12PersistedCheckpoint checkpoint;
            L12GameEngine engine;
            try
            {
                checkpoint = await DecodeStoredCheckpointAsync(stored, cancellationToken);
                engine = L12GameEngine.RestoreCheckpoint(catalog, checkpoint.StateJson,
                    checkpoint.RandomState, checkpoint.CardFactSignalSequence,
                    checkpoint.AutoPassEmptyResponses, checkpoint.ConcealHiddenResponseAvailability,
                    _utcNow);
                engine.RestoreReport(checkpoint.Report);
                if (engine.State.Revision != checkpoint.Revision
                    || (verifyStateHashes
                        && !string.Equals(engine.ComputeStateHash(), checkpoint.StateHash,
                            StringComparison.Ordinal)))
                    throw new InvalidDataException("v2 恢复检查点哈希不一致");
            }
            catch (Exception error) when (IsRecoverableCheckpointDamage(error))
            {
                latestCheckpointDamage ??= error;
                continue;
            }

            var recoveredSequence = await ReplayJournalTailAsync(connection, matchId, checkpoint.Sequence,
                durableUpperBound, engine, verifyStateHashes, cancellationToken);
            RegisterRecoveredEngine(engine);
            return new L12JournalRecoveryState(engine, recoveredSequence,
                await LoadProcessedActionRequestsThroughAsync(connection, matchId, recoveredSequence,
                    cancellationToken));
        }

        throw new InvalidDataException("v2 对局没有可验证的状态检查点", latestCheckpointDamage);
    }

    private static async Task<L12JournalDurableBounds> ReadJournalDurableBoundsAsync(
        SqliteConnection connection, string matchId, CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                (SELECT MAX(sequence) FROM match_events WHERE match_id=$match),
                (SELECT MAX(command_sequence) FROM match_action_requests WHERE match_id=$match),
                (SELECT MAX(command_sequence) FROM match_action_events WHERE match_id=$match),
                (SELECT MAX(sequence) FROM match_state_checkpoints WHERE match_id=$match);
            """;
        command.Parameters.AddWithValue("$match", matchId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            throw new InvalidDataException("v2 对局无法读取耐久已提交边界");
        return new L12JournalDurableBounds(
            reader.IsDBNull(0) ? null : reader.GetInt64(0),
            reader.IsDBNull(1) ? null : reader.GetInt64(1),
            reader.IsDBNull(2) ? null : reader.GetInt64(2),
            reader.IsDBNull(3) ? null : reader.GetInt64(3));
    }

    private static void ValidateJournalDurableBounds(L12JournalDurableBounds bounds)
    {
        var eventUpperBound = bounds.EventSequence ?? 0;
        if ((bounds.RequestSequence ?? 0) > eventUpperBound
            || (bounds.ActionEventSequence ?? 0) > eventUpperBound
            || (bounds.CheckpointSequence ?? 0) > eventUpperBound
                && (bounds.CheckpointSequence ?? 0) > 0)
            throw new InvalidDataException("v2 日志缺少耐久已提交边界对应的命令记录");
    }

    private static async Task<L12StoredCheckpointRow?> LoadStoredCheckpointBeforeAsync(
        SqliteConnection connection, string matchId, long beforeSequence,
        CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT sequence,revision,state_hash,state_encoding,state_blob,uncompressed_bytes,
                   random_draw_count,card_fact_signal_sequence,auto_pass_empty_responses,
                   conceal_hidden_response_availability,random_state_version,random_state_blob,battle_report
            FROM match_state_checkpoints
            WHERE match_id=$match AND sequence<$before
            ORDER BY sequence DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        command.Parameters.AddWithValue("$before", beforeSequence);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return new L12StoredCheckpointRow(
            reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2), reader.GetString(3),
            (byte[])reader[4], reader.GetInt32(5), reader.GetInt64(6), reader.GetInt64(7),
            reader.GetInt32(8) == 1, reader.GetInt32(9) == 1, reader.GetInt32(10),
            reader.IsDBNull(11) ? null : (byte[])reader[11],
            reader.IsDBNull(12) ? null : (byte[])reader[12]);
    }

    private static void ValidateCheckpointCompatibility(L12StoredCheckpointRow checkpoint)
    {
        if (!string.Equals(checkpoint.StateEncoding, "json-br-v1", StringComparison.Ordinal))
            throw new InvalidDataException("对局检查点编码版本不受支持");
        if (checkpoint.RandomStateVersion != L12DeterministicRandom.StateVersion)
            throw new InvalidDataException("随机状态版本不受支持");
    }

    private static async Task<L12PersistedCheckpoint> DecodeStoredCheckpointAsync(
        L12StoredCheckpointRow checkpoint, CancellationToken cancellationToken)
    {
        if (checkpoint.UncompressedBytes < 0)
            throw new InvalidDataException("对局检查点长度校验失败");
        var stateJson = await DecompressStateAsync(checkpoint.StateBlob,
            checkpoint.UncompressedBytes, cancellationToken);
        if (checkpoint.RandomStateBlob is null)
            throw new InvalidDataException("随机状态载荷缺失");
        var randomState = L12DeterministicRandom.DecodeState(checkpoint.RandomStateVersion,
            checkpoint.RandomStateBlob, checkpoint.RandomDrawCount);
        return new L12PersistedCheckpoint(checkpoint.Sequence, checkpoint.Revision,
            checkpoint.StateHash, stateJson, checkpoint.RandomDrawCount, randomState,
            checkpoint.CardFactSignalSequence, checkpoint.AutoPassEmptyResponses,
            checkpoint.ConcealHiddenResponseAvailability, checkpoint.Report);
    }

    private static bool IsRecoverableCheckpointDamage(Exception error)
        => error is JsonException
            || error is InvalidDataException invalidData
                && !string.Equals(invalidData.Message, L12PersistenceContract.ExpiredReplayMessage,
                    StringComparison.Ordinal);

    private static async Task<long> ReplayJournalTailAsync(SqliteConnection connection,
        string matchId, long checkpointSequence, long durableUpperBound, L12GameEngine engine,
        bool verifyStateHashes, CancellationToken cancellationToken)
    {
        if (checkpointSequence > durableUpperBound)
            throw new InvalidDataException("v2 检查点超出耐久已提交边界");
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT sequence,received_utc,player_index,command_json,accepted,revision,state_hash
            FROM match_events
            WHERE match_id=$match AND sequence>$after AND sequence<=$upper
            ORDER BY sequence;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        command.Parameters.AddWithValue("$after", checkpointSequence);
        command.Parameters.AddWithValue("$upper", durableUpperBound);
        var expectedSequence = checkpointSequence;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var sequence = reader.GetInt64(0);
            if (sequence != ++expectedSequence) throw new InvalidDataException("v2 恢复尾部命令序号不连续");
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(reader.GetString(3));
            }
            catch (JsonException error)
            {
                throw new InvalidDataException($"v2 恢复命令 JSON 损坏：{sequence}", error);
            }
            using (document)
            {
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException($"v2 恢复命令 JSON 结构无效：{sequence}");
                var typeElement = root.TryGetProperty("type", out var lowerType) ? lowerType
                    : root.TryGetProperty("Type", out var upperType) ? upperType : default;
                var type = typeElement.ValueKind == JsonValueKind.String
                    ? typeElement.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(type))
                    throw new InvalidDataException("v2 恢复命令缺少类型");
                var receivedUtc = DateTimeOffset.Parse(reader.GetString(1));
                var outcome = ReplayJournalCommand(engine, reader.GetInt32(2), type, root,
                    receivedUtc, reader.GetInt32(4) == 1);
                if (outcome.Accepted != (reader.GetInt32(4) == 1)
                    || engine.State.Revision != reader.GetInt64(5)
                    || (verifyStateHashes
                        && !string.Equals(engine.ComputeStateHash(), reader.GetString(6),
                            StringComparison.Ordinal)))
                    throw new InvalidDataException($"v2 恢复尾部校验失败：{sequence}");
            }
        }
        if (expectedSequence != durableUpperBound)
            throw new InvalidDataException("v2 恢复尾链未达到耐久已提交边界");
        return expectedSequence;
    }

    private static async Task<IReadOnlyList<L12PersistedActionRequest>>
        LoadProcessedActionRequestsThroughAsync(SqliteConnection connection, string matchId,
            long recoveredSequence, CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT player_index,request_id,accepted,error,revision
            FROM match_action_requests
            WHERE match_id=$match AND command_sequence<=$sequence
            ORDER BY command_sequence DESC,player_index DESC,request_id DESC LIMIT 256;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        command.Parameters.AddWithValue("$sequence", recoveredSequence);
        var result = new List<L12PersistedActionRequest>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            result.Add(new L12PersistedActionRequest(reader.GetInt32(0), reader.GetString(1),
                reader.GetInt32(2) == 1, reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetInt64(4)));
        result.Reverse();
        return result;
    }

    private static CommandResult ReplayJournalCommand(L12GameEngine engine, int playerIndex,
        string type, JsonElement commandRoot, DateTimeOffset receivedUtc, bool accepted)
    {
        var internalCommand = L12RecordedCommandOrigin.AllowsInternalReplay(type, playerIndex, accepted);
        if (internalCommand && string.Equals(type, "responseAutoClose", StringComparison.OrdinalIgnoreCase))
        {
            var recorded = L12ResponseAutoCloseRecordedCommand.Parse(commandRoot);
            return engine.ReplayRecordedCommand(recorded.ObservedAtUtc, () =>
            {
                engine.TryExpireResponseAutoClose(recorded.PromptId, recorded.StackItemId,
                    recorded.PriorityPlayer, recorded.DeadlineUtc, recorded.ObservedAtUtc);
                return CommandResult.Ok();
            });
        }

        return engine.ReplayRecordedCommand(receivedUtc, () =>
        {
            if (internalCommand && string.Equals(type, "tournamentResumeResponse", StringComparison.Ordinal))
                return engine.ResumeTournamentResponseClock(
                    commandRoot.GetProperty("pausedAtUtc").GetDateTimeOffset(),
                    commandRoot.GetProperty("resumedAtUtc").GetDateTimeOffset());
            if (internalCommand && string.Equals(type, "authorityConclusion", StringComparison.OrdinalIgnoreCase))
            {
                var winner = commandRoot.TryGetProperty("winner", out var winnerElement)
                    && winnerElement.ValueKind == JsonValueKind.Number
                    ? winnerElement.GetInt32() : (int?)null;
                var reason = commandRoot.TryGetProperty("reason", out var reasonElement)
                    ? reasonElement.GetString() ?? "服务端权威裁决" : "服务端权威裁决";
                var agreedDraw = commandRoot.TryGetProperty("agreedDraw", out var drawElement)
                    && drawElement.ValueKind == JsonValueKind.True;
                var inactivityDraw = commandRoot.TryGetProperty("inactivityDraw", out var inactivityElement)
                    && inactivityElement.ValueKind == JsonValueKind.True;
                if (inactivityDraw)
                {
                    if (agreedDraw || winner is not null)
                        throw new InvalidDataException("无活动平局不能同时声明协议平局或胜者");
                    engine.ConcludeInactivityDrawByAuthority(reason);
                }
                else if (agreedDraw) engine.ConcludeAgreedDrawByAuthority(reason);
                else engine.ConcludeByAuthority(winner, reason);
                return CommandResult.Ok();
            }
            if (internalCommand && string.Equals(type, "setResponsePreference", StringComparison.OrdinalIgnoreCase))
            {
                var mode = commandRoot.TryGetProperty("responseMode", out var modeElement)
                    ? modeElement.GetString() : null;
                return engine.ApplyResponsePreference(playerIndex, mode);
            }
            if (playerIndex == -1)
            {
                var gm = commandRoot.Deserialize<L12GmCommand>(new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                }) ?? throw new InvalidDataException("v2 GM 命令载荷为空");
                return engine.HandleGm(gm);
            }
            var gameCommand = commandRoot.Deserialize<L12Command>(new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            }) ?? throw new InvalidDataException("v2 对局命令载荷为空");
            return engine.Handle(playerIndex, gameCommand);
        });
    }

    private static async Task<int> ReadStorageVersionAsync(SqliteConnection connection,
        string matchId, CancellationToken cancellationToken = default)
    {
        var command = connection.CreateCommand();
        command.CommandText = "SELECT storage_version FROM matches WHERE match_id=$match;";
        command.Parameters.AddWithValue("$match", matchId);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null ? 1 : Convert.ToInt32(value);
    }

    private static async Task<bool> IsIdentityScrubbedAsync(SqliteConnection connection,
        string matchId, CancellationToken cancellationToken = default)
    {
        var command = connection.CreateCommand();
        command.CommandText = "SELECT identity_scrubbed FROM matches WHERE match_id=$match;";
        command.Parameters.AddWithValue("$match", matchId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken) ?? 0) == 1;
    }

    private static async Task ScrubJournalIdentityAsync(SqliteConnection connection,
        SqliteTransaction transaction, string matchId, string playerName, string anonymousName)
    {
        var events = new List<(long Sequence, string Json)>();
        var selectEvents = connection.CreateCommand();
        selectEvents.Transaction = transaction;
        selectEvents.CommandText = "SELECT event_sequence,event_json FROM match_action_events WHERE match_id=$match;";
        selectEvents.Parameters.AddWithValue("$match", matchId);
        await using (var reader = await selectEvents.ExecuteReaderAsync())
            while (await reader.ReadAsync()) events.Add((reader.GetInt64(0), reader.GetString(1)));
        foreach (var actionEvent in events)
        {
            var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE match_action_events SET event_json=$json
                WHERE match_id=$match AND event_sequence=$sequence;
                """;
            update.Parameters.AddWithValue("$json",
                ScrubJsonString(actionEvent.Json, playerName, anonymousName));
            update.Parameters.AddWithValue("$match", matchId);
            update.Parameters.AddWithValue("$sequence", actionEvent.Sequence);
            await update.ExecuteNonQueryAsync();
        }

        var checkpoints = new List<(long Sequence, byte[] Blob, int Bytes)>();
        var selectCheckpoints = connection.CreateCommand();
        selectCheckpoints.Transaction = transaction;
        selectCheckpoints.CommandText = """
            SELECT sequence,state_blob,uncompressed_bytes,state_encoding
            FROM match_state_checkpoints WHERE match_id=$match;
            """;
        selectCheckpoints.Parameters.AddWithValue("$match", matchId);
        await using (var reader = await selectCheckpoints.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                if (!string.Equals(reader.GetString(3), "json-br-v1", StringComparison.Ordinal))
                    throw new InvalidDataException("匿名化遇到不支持的检查点编码");
                checkpoints.Add((reader.GetInt64(0), (byte[])reader[1], reader.GetInt32(2)));
            }
        }
        foreach (var checkpoint in checkpoints)
        {
            var json = await DecompressStateAsync(checkpoint.Blob, checkpoint.Bytes);
            var scrubbed = ScrubJsonString(json, playerName, anonymousName);
            var raw = Encoding.UTF8.GetBytes(scrubbed);
            byte[] compressed;
            using (var output = new MemoryStream())
            {
                using (var brotli = new BrotliStream(output, CompressionLevel.Fastest, leaveOpen: true))
                    await brotli.WriteAsync(raw);
                compressed = output.ToArray();
            }
            var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE match_state_checkpoints SET state_blob=$state,uncompressed_bytes=$bytes
                WHERE match_id=$match AND sequence=$sequence;
                """;
            update.Parameters.AddWithValue("$state", compressed);
            update.Parameters.AddWithValue("$bytes", raw.Length);
            update.Parameters.AddWithValue("$match", matchId);
            update.Parameters.AddWithValue("$sequence", checkpoint.Sequence);
            await update.ExecuteNonQueryAsync();
        }
    }

    private static async Task<string> DecompressStateAsync(byte[] blob, int expectedBytes,
        CancellationToken cancellationToken = default)
    {
        await using var input = new MemoryStream(blob, writable: false);
        await using var brotli = new BrotliStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream(expectedBytes);
        await brotli.CopyToAsync(output, cancellationToken);
        if (output.Length != expectedBytes) throw new InvalidDataException("对局检查点长度校验失败");
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static async Task<L12PersistedCheckpoint> ReadCheckpointAsync(SqliteDataReader reader,
        CancellationToken cancellationToken, long? maximumInputBytes = null, string? matchId = null)
    {
        if (!string.Equals(reader.GetString(3), "json-br-v1", StringComparison.Ordinal))
            throw new InvalidDataException("对局检查点编码版本不受支持");
        var expectedBytes = reader.GetInt32(5);
        if (maximumInputBytes is { } limit && (expectedBytes < 0 || expectedBytes > limit
                || reader.GetBytes(4, 0, null, 0, 0) > limit))
            throw PlayerReplayInputTooLarge(matchId!);
        await using var input = new MemoryStream((byte[])reader[4], writable: false);
        await using var brotli = new BrotliStream(input, CompressionMode.Decompress);
        using var output = maximumInputBytes is { } maximum
            ? new ReplayInputBuffer(matchId!, maximum) : new MemoryStream(expectedBytes);
        await brotli.CopyToAsync(output, cancellationToken);
        if (output.Length != expectedBytes) throw new InvalidDataException("对局检查点长度校验失败");
        return new L12PersistedCheckpoint(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
            Encoding.UTF8.GetString(output.GetBuffer(), 0, checked((int)output.Length)), reader.GetInt64(6), ReadRandomState(reader),
            reader.GetInt64(7),
            reader.GetInt32(8) == 1, reader.GetInt32(9) == 1,
            reader.FieldCount > 12 && !reader.IsDBNull(12) ? (byte[])reader[12] : null);
    }

    private static JsonElement SerializeBoundedReplayState(object state, ReplayInputBuffer output)
    {
        // One bounded buffer per page, never shared across users. Clone the
        // element before the next frame overwrites the backing memory.
        output.SetLength(0);
        JsonSerializer.Serialize(output, state);
        using var document = JsonDocument.Parse(output.GetBuffer().AsMemory(0, checked((int)output.Length)));
        return document.RootElement.Clone();
    }

    // This check only needs the exact encoded length. Never retain a second copy of a
    // potentially multi-megabyte frame just to discard it after checking the input limit.
    private sealed class ReplayInputSizer(string matchId, long maximumBytes) : Stream
    {
        private long _written;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _written;
        public override long Position { get => _written; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => Count(count);
        public override void Write(ReadOnlySpan<byte> buffer) => Count(buffer.Length);
        private void Count(int count)
        {
            if (count > maximumBytes - _written) throw PlayerReplayInputTooLarge(matchId);
            _written += count;
        }
    }

    // Opt-in player-page input protection. Legacy/admin decoders retain their original path.
    private sealed class ReplayInputBuffer(string matchId, long maximumBytes) : MemoryStream
    {
        private void Check(int count)
        {
            if (Position + count > maximumBytes) throw PlayerReplayInputTooLarge(matchId);
        }
        public override void Write(byte[] buffer, int offset, int count)
        {
            Check(count);
            base.Write(buffer, offset, count);
        }
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Check(buffer.Length);
            base.Write(buffer);
        }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(buffer.Span);
            return ValueTask.CompletedTask;
        }
    }

    private static L12RandomState ReadRandomState(SqliteDataReader reader)
    {
        var version = reader.GetInt32(10);
        if (version == 0)
            throw new InvalidDataException("v2 检查点缺少完整随机状态，已拒绝不确定恢复");
        if (reader.IsDBNull(11)) throw new InvalidDataException("随机状态载荷缺失");
        return L12DeterministicRandom.DecodeState(version, (byte[])reader[11], reader.GetInt64(6));
    }
}
