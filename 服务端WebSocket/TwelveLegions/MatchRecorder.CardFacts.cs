using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    private sealed record PendingCardFact(
        string MatchId,
        string FactKey,
        string Kind,
        long CommandSequence,
        long Revision,
        int Round,
        int Turn,
        string Phase,
        string OccurredUtc,
        int? PlayerIndex,
        string? AccountId,
        string? CardId,
        string? CardInstanceId,
        string? RelatedCardId,
        string? RelatedInstanceId,
        string? SourceZone,
        string? DestinationZone,
        int? Amount,
        string Coverage,
        string MetadataJson);

    private sealed record CardLocation(
        int PlayerIndex,
        string CardId,
        string InstanceId,
        string Zone,
        int Troops);

    private static async Task InitializeAnalyticsSchemaAsync(SqliteConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS match_recorder_schema (
                component TEXT PRIMARY KEY,
                version INTEGER NOT NULL,
                migrated_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS match_participants (
                match_id TEXT NOT NULL,
                player_index INTEGER NOT NULL,
                account_id TEXT,
                display_name TEXT NOT NULL,
                master_id TEXT,
                master_name TEXT,
                deck_name TEXT NOT NULL,
                deck_snapshot_coverage TEXT NOT NULL DEFAULT 'legacy-unavailable',
                PRIMARY KEY(match_id, player_index),
                FOREIGN KEY(match_id) REFERENCES matches(match_id) ON DELETE CASCADE
            );
            CREATE TABLE IF NOT EXISTS match_deck_cards (
                match_id TEXT NOT NULL,
                player_index INTEGER NOT NULL,
                section TEXT NOT NULL,
                card_id TEXT NOT NULL,
                quantity INTEGER NOT NULL,
                PRIMARY KEY(match_id, player_index, section, card_id),
                FOREIGN KEY(match_id, player_index) REFERENCES match_participants(match_id, player_index)
                    ON DELETE CASCADE
            );
            CREATE TABLE IF NOT EXISTS match_card_facts (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                match_id TEXT NOT NULL,
                fact_key TEXT NOT NULL,
                command_sequence INTEGER NOT NULL,
                revision INTEGER NOT NULL,
                round INTEGER NOT NULL,
                turn INTEGER NOT NULL,
                phase TEXT NOT NULL,
                occurred_utc TEXT NOT NULL,
                kind TEXT NOT NULL,
                player_index INTEGER,
                account_id TEXT,
                card_id TEXT,
                card_instance_id TEXT,
                related_card_id TEXT,
                related_instance_id TEXT,
                source_zone TEXT,
                destination_zone TEXT,
                amount INTEGER,
                coverage TEXT NOT NULL,
                metadata_json TEXT NOT NULL DEFAULT '{}',
                FOREIGN KEY(match_id) REFERENCES matches(match_id) ON DELETE CASCADE,
                UNIQUE(match_id, fact_key)
            );
            CREATE INDEX IF NOT EXISTS ix_matches_admin_started
                ON matches(mode_id, started_utc DESC, match_id DESC);
            CREATE INDEX IF NOT EXISTS ix_matches_admin_status
                ON matches(ended_utc, started_utc DESC, match_id DESC);
            -- Each seat supports account lookups and the legacy (NULL account, exact name) branch.
            CREATE INDEX IF NOT EXISTS ix_matches_account_player_0
                ON matches(account_0, player_0);
            CREATE INDEX IF NOT EXISTS ix_matches_account_player_1
                ON matches(account_1, player_1);
            CREATE INDEX IF NOT EXISTS ix_match_participants_account
                ON match_participants(account_id, match_id, player_index);
            CREATE INDEX IF NOT EXISTS ix_match_participants_name
                ON match_participants(display_name, match_id, player_index);
            CREATE INDEX IF NOT EXISTS ix_match_participants_master
                ON match_participants(master_id, match_id, player_index);
            CREATE INDEX IF NOT EXISTS ix_match_deck_cards_analytics_owner
                ON match_deck_cards(match_id, player_index, card_id, quantity);
            -- Card analytics starts from eligible seats. Retire the old card-first
            -- index only after the covering seat index is available.
            DROP INDEX IF EXISTS main.ix_match_deck_cards_card;
            CREATE INDEX IF NOT EXISTS ix_match_card_facts_match_sequence
                ON match_card_facts(match_id, command_sequence, id);
            CREATE INDEX IF NOT EXISTS ix_match_card_facts_card_kind
                ON match_card_facts(card_id, kind, match_id, player_index);
            CREATE INDEX IF NOT EXISTS ix_match_card_facts_analytics_owner
                ON match_card_facts(match_id, player_index, card_id, kind, turn, coverage);
            CREATE INDEX IF NOT EXISTS ix_matches_analytics_scope
                ON matches(mode_id, started_utc, season_id, rules_version, first_player, match_id)
                WHERE ended_utc IS NOT NULL AND error IS NULL;
            """;
        await command.ExecuteNonQueryAsync();

        // An empty participant table needs the original sequential migration. On
        // reopen, merge the two ordered key indexes before fetching wide rows.
        // A schema version alone cannot tell us whether either seat is missing.
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM match_participants);";
        var hasParticipants = Convert.ToInt64(await command.ExecuteScalarAsync()) != 0;
        for (var seat = 0; seat < 2; seat++)
        {
            var missing = hasParticipants ? $"""
                WHERE match_id IN (
                    SELECT match_id FROM matches
                    EXCEPT SELECT match_id FROM match_participants WHERE player_index={seat}
                    ORDER BY match_id)
                """ : "";
            command.CommandText = $"""
                INSERT OR IGNORE INTO match_participants(
                    match_id,player_index,account_id,display_name,master_id,master_name,deck_name,deck_snapshot_coverage)
                SELECT match_id,{seat},account_{seat},player_{seat},NULL,NULL,deck_{seat},'legacy-unavailable'
                FROM matches {missing};
                """;
            await command.ExecuteNonQueryAsync();
        }
        command.CommandText = """
            INSERT INTO match_recorder_schema(component,version,migrated_utc)
            VALUES('match-analytics',2,$utc)
            ON CONFLICT(component) DO UPDATE SET
                version=MAX(version,excluded.version), migrated_utc=excluded.migrated_utc;
            """;
        command.Parameters.AddWithValue("$utc", DateTimeOffset.UtcNow.ToString("O"));
        await command.ExecuteNonQueryAsync();
        await InitializeAnalyticsCompactionSchemaAsync(connection);
    }

    private static async Task PersistMatchStartAnalyticsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        L12GameState state,
        IReadOnlyList<L12PresetDeckDefinition>? decks,
        string? account0,
        string? account1,
        string occurredUtc,
        IReadOnlyList<L12CardFactSignal> initialSignals, bool ranked)
    {
        if (decks is not null && decks.Count != 2)
            throw new ArgumentException("正式对局构筑快照必须恰好包含两名玩家", nameof(decks));

        // Only parameter values change between groups. Keep the prepared insert
        // local to this start transaction, including both players and all sections.
        using var deckCard = connection.CreateCommand();
        deckCard.Transaction = transaction;
        deckCard.CommandText = """
            INSERT INTO match_deck_cards(match_id,player_index,section,card_id,quantity)
            VALUES($match,$player,$section,$card,$quantity);
            """;
        deckCard.Parameters.AddWithValue("$match", state.MatchId);
        var seat = deckCard.Parameters.Add("$player", SqliteType.Integer);
        var zone = deckCard.Parameters.Add("$section", SqliteType.Text);
        var card = deckCard.Parameters.Add("$card", SqliteType.Text);
        var quantity = deckCard.Parameters.Add("$quantity", SqliteType.Integer);
        for (var playerIndex = 0; playerIndex < 2; playerIndex++)
        {
            var player = state.Players[playerIndex];
            var accountId = playerIndex == 0 ? account0 : account1;
            var coverage = decks is null ? "inferred" : "exact";
            using var participant = connection.CreateCommand();
            participant.Transaction = transaction;
            participant.CommandText = """
                INSERT INTO match_participants(
                    match_id,player_index,account_id,display_name,master_id,master_name,deck_name,deck_snapshot_coverage)
                VALUES($match,$player,$account,$name,$master,$masterName,$deck,$coverage);
                """;
            participant.Parameters.AddWithValue("$match", state.MatchId);
            participant.Parameters.AddWithValue("$player", playerIndex);
            participant.Parameters.AddWithValue("$account", (object?)accountId ?? DBNull.Value);
            participant.Parameters.AddWithValue("$name", player.Name);
            participant.Parameters.AddWithValue("$master", player.MasterId);
            participant.Parameters.AddWithValue("$masterName", player.MasterName);
            participant.Parameters.AddWithValue("$deck", player.DeckName);
            participant.Parameters.AddWithValue("$coverage", coverage);
            await participant.ExecuteNonQueryAsync();

            seat.Value = playerIndex;
            var sections = decks is null
                ? InferDeckSections(player)
                : DeckSections(decks[playerIndex]);
            foreach (var section in sections)
            {
                zone.Value = section.Key;
                foreach (var group in section.Value
                             .Where(cardId => !string.IsNullOrWhiteSpace(cardId))
                             .GroupBy(cardId => cardId, StringComparer.OrdinalIgnoreCase)
                             .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
                {
                    card.Value = group.Key;
                    quantity.Value = group.Count();
                    await deckCard.ExecuteNonQueryAsync();
                }
            }
        }

        // The SQL guard only accepts ranked facts. Preserve signal validation
        // and the durable watermark without encoding rows that cannot be inserted.
        if (!ranked)
        {
            foreach (var signal in initialSignals) ValidateFactKind(signal.Kind);
            return;
        }
        if (initialSignals.Count == 0) return;
        using var insert = CreateFactInsert(connection, transaction);
        foreach (var signal in initialSignals)
        {
            await InsertFactAsync(insert, new PendingCardFact(
                state.MatchId, $"signal:{signal.Sequence}", signal.Kind, 0, signal.Revision,
                signal.Round, signal.Turn, signal.Phase, occurredUtc,
                signal.PlayerIndex, null, signal.CardId, signal.CardInstanceId, null, null,
                signal.SourceZone, signal.DestinationZone, signal.Amount, signal.Coverage,
                JsonSerializer.Serialize(signal.Data ?? new Dictionary<string, string>())));
        }
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> DeckSections(L12PresetDeckDefinition deck)
        => new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["main"] = deck.CardIds,
            ["morale"] = deck.MoraleIds,
            ["special"] = deck.SpecialIds,
        };

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> InferDeckSections(L12PlayerState player)
    {
        var prefix = $"p{player.PlayerIndex}-c";
        var main = EnumeratePlayerCards(player)
            .Where(card => card.InstanceId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .GroupBy(card => card.InstanceId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First().CardId)
            .ToArray();
        var morale = player.MoraleDeck.Concat(player.Morale)
            .GroupBy(card => card.InstanceId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First().CardId)
            .ToArray();
        var special = player.SpecialZones.Trials
            .Where(card => card.InstanceId.StartsWith($"p{player.PlayerIndex}-special-",
                StringComparison.OrdinalIgnoreCase))
            .Select(card => card.CardId)
            .ToArray();
        return new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["main"] = main,
            ["morale"] = morale,
            ["special"] = special,
        };
    }

    // Copy only the canonical bytes already flowing through the hash. Never
    // queue for scratch space or retain partial JSON. At most 8 MiB in use
    // across recorders, independent of the four preparation/commit slots.
    internal sealed class CheckpointCapture : Stream
    {
        internal const int CapacityBytes = 256 * 1024;
        private static readonly SemaphoreSlim Available = new(32, 32);
        private byte[]? _buffer;
        private int _length;

        internal ReadOnlyMemory<byte> Bytes => _length > 0
            ? _buffer.AsMemory(0, _length) : ReadOnlyMemory<byte>.Empty;

        public override void Write(byte[] buffer, int offset, int count) =>
            Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> bytes)
        {
            if (_length < 0 || bytes.IsEmpty) return;
            if (bytes.Length > CapacityBytes - _length || (_buffer is null && !Available.Wait(0)))
            {
                Dispose();
                return;
            }
            if (_buffer is null)
            {
                try { _buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(CapacityBytes); }
                catch { Available.Release(); throw; }
            }
            bytes.CopyTo(_buffer.AsSpan(_length));
            _length += bytes.Length;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _length = -1;
                if (_buffer is { } buffer)
                {
                    _buffer = null;
                    System.Buffers.ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
                    Available.Release();
                }
            }
            base.Dispose(disposing);
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override void Flush() { }
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    // Bound in-flight preparation through commit. Checkpoint rooms wait outside
    // the writer; ordinary events never consume a preparation slot.
    private readonly SemaphoreSlim _checkpointPreparationSlots = new(4, 4);

    private async ValueTask<CheckpointPreparationSlot> ReserveCheckpointPreparationAsync()
    {
        // Saturated preparation must not fall back to compression inside the
        // shared writer. Only checkpoint rooms queue here, before write admission.
        await _checkpointPreparationSlots.WaitAsync();
        return new CheckpointPreparationSlot(_checkpointPreparationSlots);
    }

    private sealed class CheckpointPreparationSlot(SemaphoreSlim slots) : IDisposable
    {
        public void Dispose() => slots.Release();
    }

    private async Task<bool> AppendWithCardFactsAsync(L12GameEngine engine, long sequence, int playerIndex,
        string commandJson, CommandResult result, L12RankedRuntimeCheckpoint? rankedRuntime,
        L12RankedSettlementEnvelope? rankedSettlement, string? requestId,
        bool stateChangedOnRejection, L12ResponsePreferenceOutboxEnvelope? responsePreference,
        L12DisasterDecisionOrigin disasterOrigin = L12DisasterDecisionOrigin.Player,
        InactivityCommit? inactivityCommit = null, CancellationToken maintenanceCancellation = default)
    {
        if (sequence <= 0)
            throw new ArgumentOutOfRangeException(nameof(sequence), sequence,
                "对局命令序号必须从 1 开始，0 保留给初始检查点");
        var inactivityMaintenance = inactivityCommit is not null;
        if (!inactivityMaintenance) InterruptInactivityWrite();
        var appendStartedAt = L12PerformanceMetrics.Start();
        var journalV2 = UsesJournalV2(engine);
        var lightweightRejection = journalV2 && !result.Accepted && !stateChangedOnRejection;
        var writeCheckpoint = false;
        string? checkpointStateJson = null;
        var serializationStartedAt = L12PerformanceMetrics.Start();
        var stateJson = journalV2 ? "{}" : engine.SerializeFullState();
        bool CheckpointExpected() =>
            _factLocationBaselines.TryGetValue(engine.State.MatchId, out var baseline)
                && baseline.LastCheckpoint is long last
                ? sequence - last >= CheckpointInterval
                : sequence % CheckpointInterval == 0;
        var anticipateCheckpoint = !inactivityMaintenance && journalV2 && !lightweightRejection
            && (engine.State.Phase == L12Phase.GameOver || CheckpointExpected());
        using var capture = anticipateCheckpoint ? new CheckpointCapture() : null;
        var stateHash = capture is null ? engine.ComputeStateHash() : engine.ComputeStateHashTo(capture);
        PreparedCheckpoint? preparedCheckpoint = null;
        if (inactivityMaintenance)
        {
            if (!journalV2) throw new InvalidOperationException("无活动终局需要可恢复的v2日志");
            checkpointStateJson = engine.SerializeFullState();
            preparedCheckpoint = await PrepareCheckpointAsync(checkpointStateJson, engine);
            maintenanceCancellation.ThrowIfCancellationRequested();
            StorageFailureInjector?.Invoke("before-inactivity-write-admission");
        }
        // Opening a maintenance connection and preparing its checkpoint never owns the shared writer.
        await using var maintenanceConnection = inactivityMaintenance
            ? await OpenWriteConnectionAsync(maintenanceCancellation, inactivityMaintenance: true) : null;
        using var budget = inactivityMaintenance
            ? CancellationTokenSource.CreateLinkedTokenSource(maintenanceCancellation) : null;
        if (budget is not null) budget.CancelAfter(TimeSpan.FromMilliseconds(250));
        L12PerformanceMetrics.Duration("persistence.serialize-and-hash", serializationStartedAt);
        L12PerformanceMetrics.Bytes("persistence.command-state-json", stateJson.Length);

        using var preparation = anticipateCheckpoint ? await ReserveCheckpointPreparationAsync() : null;
        if (preparation is not null)
        {
            // Follow postponed checkpoints outside the writer. Recovery and retries
            // can still miss this prediction, so retain the transactional fallback.
            var started = L12PerformanceMetrics.Start();
            var captured = capture?.Bytes ?? default;
            if (captured.IsEmpty) checkpointStateJson = engine.SerializeFullState();
            L12PerformanceMetrics.Duration("persistence.checkpoint-serialize", started);
            preparedCheckpoint = captured.IsEmpty
                ? await PrepareCheckpointAsync(checkpointStateJson!, engine)
                : await CompressCheckpointAsync(captured, System.Text.Encoding.UTF8.GetCharCount(captured.Span), engine);
            capture?.Dispose();
            StorageFailureInjector?.Invoke("after-foreground-checkpoint-preparation");
        }
        // This room owns the engine until commit. Capture only the value fields used by
        // facts before competing for SQLite. The previous baseline is still read inside.
        var currentLocations = CaptureLocations(engine.State);
        L12SyntheticRecorderObservation.Record(L12SyntheticRecorderObservation.Append,
            L12SyntheticRecorderObservation.WaitStarted);
        var timing = MatchWriteTiming.Begin();
        if (inactivityMaintenance)
        {
            if (!InactivityWriteAvailable || !_appendWriteGate.Wait(0)) return false;
            Volatile.Write(ref _inactivityWriteCancellation, budget);
        }
        else await EnterForegroundAppendAsync();
        timing.Acquired();
        L12SyntheticRecorderObservation.Record(L12SyntheticRecorderObservation.Append,
            L12SyntheticRecorderObservation.Acquired);
        AppendWriter? writer = null;
        var reusable = false;
        try
        {
            if (inactivityMaintenance && Volatile.Read(ref _foregroundAppendOwners) != 0) return false;
            budget?.Token.ThrowIfCancellationRequested();
            if (!inactivityMaintenance) writer = await TakeAppendWriterAsync();
            var connection = maintenanceConnection ?? writer!.Connection;
            using var interrupt = inactivityMaintenance
                ? new CardAnalyticsNativeCancellation(connection, budget!.Token) : null;
            timing.RequestingTransaction();
            await using var transaction = inactivityMaintenance ? connection.BeginTransaction(deferred: true)
                : (SqliteTransaction)await connection.BeginTransactionAsync();
            timing.TransactionStarted();
            if (inactivityMaintenance)
            {
                // Native single-step acquisition: provider retry loops must not hold the gameplay gate.
                SQLitePCL.raw.sqlite3_busy_timeout(connection.Handle!, 0);
                var acquired = SQLitePCL.raw.sqlite3_exec(connection.Handle!,
                    "UPDATE matches SET match_id=match_id WHERE 0;");
                if (acquired is SQLitePCL.raw.SQLITE_BUSY or SQLitePCL.raw.SQLITE_LOCKED) return false;
                if (acquired != SQLitePCL.raw.SQLITE_OK)
                    throw new InvalidOperationException($"无活动事务写准入失败：{acquired}");
                budget!.Token.ThrowIfCancellationRequested();
                var scope = connection.CreateCommand();
                scope.Transaction = transaction;
                scope.CommandText = "SELECT mode_id FROM matches WHERE match_id=$match;";
                scope.Parameters.AddWithValue("$match", engine.State.MatchId);
                if (await scope.ExecuteScalarAsync() is not string mode || mode is not ("friendly" or "casual"))
                    throw new InvalidOperationException("无活动平局仅适用于好友和休闲对局");
            }
            var transactionStartedAt = L12PerformanceMetrics.Start();
            using var maintenanceRead = inactivityMaintenance ? CreateAppendContext(connection) : null;
            var contextRead = maintenanceRead ?? (writer!.Context ??= CreateAppendContext(connection));
            var (identityReplacements, durableSignal, lastCheckpointSequence, previous, sameFirst, sandboxActive, ranked) =
                await ReadAppendContextAsync(contextRead, transaction, engine.State, sequence, journalV2 && !lightweightRejection);
            if (identityReplacements.Count > 0)
            {
                // Never save a precompressed candidate containing a newly scrubbed identity.
                if (inactivityMaintenance) return false;
                preparedCheckpoint = null;
                commandJson = ApplyIdentityReplacements(commandJson, identityReplacements);
                stateJson = ApplyIdentityReplacements(stateJson, identityReplacements);
            }
            if (journalV2) ValidateJournalV2CommandStateJson(stateJson);

            if (previous is not null)
            {
                var same = previous.PlayerIndex == playerIndex
                    && previous.Accepted == result.Accepted
                    && previous.Revision == engine.State.Revision
                    && string.Equals(previous.Hash, stateHash, StringComparison.Ordinal)
                    && string.Equals(previous.RequestId, requestId, StringComparison.Ordinal);
                if (!same)
                    throw new InvalidOperationException("同一对局命令序号的重复写入与已记录状态冲突");
                await PersistDisasterObservationsAsync(connection, transaction, engine, sequence,
                    result.Accepted, disasterOrigin, duplicate: true);
                if (rankedSettlement is not null)
                    await VerifyRankedCompletionAsync(connection, transaction, rankedSettlement, stateHash);
                if (responsePreference is not null)
                    await InsertOrVerifyResponsePreferenceOutboxAsync(connection, transaction, responsePreference);
                if (inactivityCommit is not null)
                {
                    await CompleteMatchInTransactionAsync(connection, transaction, engine, stateHash);
                    budget!.Token.ThrowIfCancellationRequested();
                    inactivityCommit.Attempted = true;
                }
                timing.Committing();
                await transaction.CommitAsync();
                timing.Committed();
                if (inactivityCommit is not null)
                {
                    inactivityCommit.Committed = true;
                    _factLocationBaselines.TryRemove(engine.State.MatchId, out _);
                    InvalidateLiveAnalyticsCache();
                    engine.MarkEventsPersisted(engine.State.EventSequence);
                    engine.MarkCardFactsPersisted(engine.CardFactSignalSequence);
                }
                engine.ClearDisasterSetupObservations();
                engine.DiscardRecordedCommandTiming();
                return true;
            }

            var authorityConclusion = playerIndex == -1 && result.Accepted
                                      && IsAuthorityConclusionCommand(commandJson);
            var recordedTiming = authorityConclusion
                ? null : engine.TakeRecordedCommandTiming(result, validateResult: journalV2);
            if (authorityConclusion) engine.DiscardRecordedCommandTiming();
            if (journalV2 && !authorityConclusion && recordedTiming is null)
                throw new InvalidOperationException("v2 对局命令缺少权威执行时刻，拒绝持久化");
            var occurredUtc = (recordedTiming?.OccurredUtc ?? _utcNow().ToUniversalTime()).ToString("O");

            if (journalV2 && !lightweightRejection)
            {
                writeCheckpoint = engine.State.Phase == L12Phase.GameOver
                                  || sequence - lastCheckpointSequence >= CheckpointInterval;
                if (writeCheckpoint)
                {
                    if (preparedCheckpoint is null)
                    {
                        // A missed prediction or a newly scrubbed identity needs a
                        // fresh candidate inside the transaction. Never reuse raw bytes.
                        var started = L12PerformanceMetrics.Start();
                        checkpointStateJson ??= engine.SerializeFullState();
                        L12PerformanceMetrics.Duration("persistence.checkpoint-serialize", started);
                        checkpointStateJson = ApplyIdentityReplacements(
                            checkpointStateJson, identityReplacements);
                    }
                    L12PerformanceMetrics.Bytes("persistence.checkpoint-json",
                        preparedCheckpoint?.JsonChars ?? checkpointStateJson!.Length);
                }
            }

            string? previousStateJson = null;
            FactBaseline? previousBaseline = null;
            Dictionary<string, CardLocation>? previousLocations = null;
            long lastSignalSequence;
            if (journalV2)
            {
                lastSignalSequence = durableSignal;
                if (!_factLocationBaselines.TryGetValue(engine.State.MatchId, out previousBaseline))
                    throw new InvalidOperationException("追加日志缺少内存事实基线，必须先完成权威恢复");
                previousLocations = previousBaseline.Locations;
            }
            else
            {
                var context = connection.CreateCommand();
                context.Transaction = transaction;
                context.CommandText = """
                    SELECT COALESCE(
                               (SELECT state_json FROM match_events
                                WHERE match_id=$match ORDER BY sequence DESC LIMIT 1),
                               initial_state_json,
                               '{}'),
                           last_fact_signal_sequence
                    FROM matches WHERE match_id=$match;
                    """;
                context.Parameters.AddWithValue("$match", engine.State.MatchId);
                await using var reader = await context.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) throw new KeyNotFoundException("找不到待追加的正式对局记录");
                previousStateJson = reader.IsDBNull(0) ? "{}" : reader.GetString(0);
                lastSignalSequence = reader.GetInt64(1);
            }

            using var standaloneEvent = writer is null ? connection.CreateCommand() : null;
            var append = standaloneEvent ?? (writer!.EventInsert ??= connection.CreateCommand());
            append.Transaction = transaction;
            if (append.CommandText.Length == 0)
                append.CommandText = """
                    INSERT INTO match_events(match_id, sequence, received_utc, player_index, command_json, accepted,
                                             error, revision, state_hash, state_json,request_id)
                    VALUES($id,$seq,$utc,$player,$json,$accepted,$error,$revision,$hash,$state,$requestId);
                    """;
            append.Parameters.AddWithValue("$id", engine.State.MatchId);
            append.Parameters.AddWithValue("$seq", sequence);
            append.Parameters.AddWithValue("$utc", occurredUtc);
            append.Parameters.AddWithValue("$player", playerIndex);
            append.Parameters.AddWithValue("$json", commandJson);
            append.Parameters.AddWithValue("$accepted", result.Accepted ? 1 : 0);
            append.Parameters.AddWithValue("$error", (object?)result.Error ?? DBNull.Value);
            append.Parameters.AddWithValue("$revision", engine.State.Revision);
            append.Parameters.AddWithValue("$hash", stateHash);
            append.Parameters.AddWithValue("$state", stateJson);
            append.Parameters.AddWithValue("$requestId", (object?)requestId ?? DBNull.Value);
            await append.ExecuteNonQueryAsync();
            if (requestId is not null)
            {
                using var standaloneRequest = writer is null ? connection.CreateCommand() : null;
                var request = standaloneRequest ?? (writer!.RequestInsert ??= connection.CreateCommand());
                request.Transaction = transaction;
                if (request.CommandText.Length == 0)
                    request.CommandText = """
                        INSERT INTO match_action_requests(
                            match_id,player_index,request_id,command_sequence,accepted,error,revision,state_hash,created_utc)
                        VALUES($match,$player,$request,$sequence,$accepted,$error,$revision,$hash,$utc);
                        """;
                request.Parameters.AddWithValue("$match", engine.State.MatchId);
                request.Parameters.AddWithValue("$player", playerIndex);
                request.Parameters.AddWithValue("$request", requestId);
                request.Parameters.AddWithValue("$sequence", sequence);
                request.Parameters.AddWithValue("$accepted", result.Accepted ? 1 : 0);
                request.Parameters.AddWithValue("$error", (object?)result.Error ?? DBNull.Value);
                request.Parameters.AddWithValue("$revision", engine.State.Revision);
                request.Parameters.AddWithValue("$hash", stateHash);
                request.Parameters.AddWithValue("$utc", occurredUtc);
                await request.ExecuteNonQueryAsync();
            }
            StorageFailureInjector?.Invoke(rankedRuntime is null
                ? "after-match-command-write" : "after-ranked-command-write");

            var newSignals = engine.CardFactSignals.Where(signal => signal.Sequence > lastSignalSequence).ToArray();
            // Legacy journals still validate the prior state through delta extraction.
            // V2 checks the authoritative mode in this same write transaction.
            if (!ranked && journalV2)
            {
                foreach (var signal in newSignals) ValidateFactKind(signal.Kind);
            }
            else
            {
                var explicitFacts = newSignals
                    .Where(signal => signal.CardInstanceId is not null)
                    .Select(signal => (signal.Kind, signal.CardInstanceId!))
                    .ToHashSet();
                IReadOnlyList<PendingCardFact> deltas = lightweightRejection ? [] : ExtractDeltaFacts(
                    previousLocations ?? CaptureLocations(previousStateJson!), currentLocations,
                    engine.State, sequence, occurredUtc, explicitFacts);
                using var factInsert = deltas.Count + newSignals.Length == 0
                    ? null : CreateFactInsert(connection, transaction);
                foreach (var fact in deltas)
                    await InsertFactAsync(factInsert!, fact);

                foreach (var signal in newSignals)
                {
                    await InsertFactAsync(factInsert!, new PendingCardFact(
                        engine.State.MatchId, $"signal:{signal.Sequence}", signal.Kind, sequence, signal.Revision,
                        signal.Round, signal.Turn, signal.Phase, occurredUtc,
                        signal.PlayerIndex, null, signal.CardId, signal.CardInstanceId, null, null,
                        signal.SourceZone, signal.DestinationZone, signal.Amount, signal.Coverage,
                        ApplyIdentityReplacements(
                            JsonSerializer.Serialize(signal.Data ?? new Dictionary<string, string>()),
                            identityReplacements)));
                }
            }

            // The same transaction read both preconditions. No in-memory room
            // mode or prior append can suppress a first-player change or sandbox touch.
            if (!sameFirst || newSignals.Length != 0)
            {
                var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = """
                    UPDATE matches SET first_player=$first,last_fact_signal_sequence=$signal
                    WHERE match_id=$match;
                    """;
                update.Parameters.AddWithValue("$first", engine.State.FirstPlayer);
                update.Parameters.AddWithValue("$signal", newSignals.Length == 0
                    ? lastSignalSequence : newSignals.Max(signal => signal.Sequence));
                update.Parameters.AddWithValue("$match", engine.State.MatchId);
                await update.ExecuteNonQueryAsync();
            }
            if (sandboxActive)
                await TouchSandboxRecordingAsync(connection, transaction, engine.State.MatchId, occurredUtc);
            StorageFailureInjector?.Invoke(rankedRuntime is null
                ? "after-match-fact-write" : "after-ranked-fact-write");

            if (rankedRuntime is not null)
                await UpsertRankedRuntimeAsync(connection, transaction, rankedRuntime);
            await PersistDisasterObservationsAsync(connection, transaction, engine, sequence,
                result.Accepted, disasterOrigin);
            if (rankedSettlement is not null)
            {
                await CompleteRankedMatchAndEnqueueAsync(connection, transaction, engine, rankedSettlement);
                await FinalizeDisasterCaptureAsync(connection, transaction, engine.State.MatchId);
                if (!await HasCardFactCompactionAsync(connection, transaction, engine.State.MatchId))
                    await CompactCardFactsForMatchAsync(connection, transaction, engine.State.MatchId, occurredUtc, engine);
            }
            if (responsePreference is not null)
                await InsertOrVerifyResponsePreferenceOutboxAsync(connection, transaction, responsePreference);
            if (journalV2)
            {
                await PersistActionEventsAsync(connection, transaction, engine, sequence, occurredUtc,
                    identityReplacements, writer);
                StorageFailureInjector?.Invoke(rankedRuntime is null
                    ? "after-match-action-event-write" : "after-ranked-action-event-write");
                if (writeCheckpoint)
                {
                    budget?.Token.ThrowIfCancellationRequested();
                    await PersistCheckpointAsync(connection, transaction, engine, sequence, stateHash,
                        checkpointStateJson, occurredUtc, preparedCheckpoint);
                    StorageFailureInjector?.Invoke(rankedRuntime is null
                        ? "after-match-checkpoint-write" : "after-ranked-checkpoint-write");
                }
            }
            if (inactivityMaintenance)
            {
                budget!.Token.ThrowIfCancellationRequested();
                await CompleteMatchInTransactionAsync(connection, transaction, engine, stateHash);
                StorageFailureInjector?.Invoke("before-match-complete-commit");
            }
            StorageFailureInjector?.Invoke(rankedSettlement is null
                ? rankedRuntime is null ? "before-match-command-commit" : "before-ranked-command-commit"
                : "before-ranked-final-commit");
            budget?.Token.ThrowIfCancellationRequested();
            if (inactivityCommit is not null) inactivityCommit.Attempted = true;
            if (inactivityMaintenance) StorageFailureInjector?.Invoke("before-inactivity-native-commit");
            timing.Committing();
            await transaction.CommitAsync();
            timing.Committed();
            if (inactivityMaintenance) StorageFailureInjector?.Invoke("after-inactivity-native-commit");
            if (inactivityCommit is not null) inactivityCommit.Committed = true;
            engine.ClearDisasterSetupObservations();
            L12PerformanceMetrics.Duration("persistence.transaction", transactionStartedAt);
            if (rankedSettlement is not null || inactivityMaintenance) InvalidateLiveAnalyticsCache();
            L12PerformanceMetrics.Duration("persistence.total", appendStartedAt);
            if (journalV2)
            {
                if (rankedSettlement is null && !inactivityMaintenance)
                {
                    var lastCheckpoint = lightweightRejection ? previousBaseline!.LastCheckpoint
                        : writeCheckpoint ? sequence : lastCheckpointSequence;
                    _factLocationBaselines[engine.State.MatchId] = new(currentLocations, lastCheckpoint);
                }
                else
                    _factLocationBaselines.TryRemove(engine.State.MatchId, out _);
                engine.MarkEventsPersisted(engine.State.EventSequence);
                engine.MarkCardFactsPersisted(engine.CardFactSignalSequence);
            }
            reusable = !inactivityMaintenance;
            return true;
        }
        catch
        {
            // Includes any failure while disposing transaction-scoped resources.
            reusable = false;
            throw;
        }
        finally
        {
            if (inactivityMaintenance)
            {
                L12SyntheticRecorderObservation.Record(L12SyntheticRecorderObservation.Append,
                    L12SyntheticRecorderObservation.HoldEnded);
                Interlocked.CompareExchange(ref _inactivityWriteCancellation, null, budget);
                _appendWriteGate.Release();
            }
            else ExitForegroundAppend(writer, reusable, append: true);
            timing.Released(inactivityMaintenance ? MatchWriteKind.Maintenance : MatchWriteKind.Append);
        }
    }

    private static bool IsAuthorityConclusionCommand(string commandJson)
    {
        try
        {
            using var document = JsonDocument.Parse(commandJson);
            var root = document.RootElement;
            var type = root.TryGetProperty("type", out var lowerType) ? lowerType
                : root.TryGetProperty("Type", out var upperType) ? upperType : default;
            return type.ValueKind == JsonValueKind.String
                   && string.Equals(type.GetString(), "authorityConclusion",
                       StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed record ExistingAppend(int PlayerIndex, bool Accepted, long Revision, string Hash, string? RequestId);

    private static SqliteCommand CreateAppendContext(SqliteConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.player_0, m.player_1, m.identity_scrubbed, m.last_fact_signal_sequence,
                   CASE WHEN $check THEN COALESCE(
                       (SELECT MAX(sequence) FROM match_state_checkpoints WHERE match_id=$match),0) ELSE 0 END,
                   e.sequence, e.player_index, e.accepted, e.revision, e.state_hash, e.request_id,
                   m.first_player, EXISTS(SELECT 1 FROM sandbox_recordings
                       WHERE match_id=m.match_id AND status='active'), m.mode_id='ranked'
            FROM matches AS m
            LEFT JOIN match_events AS e ON e.match_id=m.match_id AND e.sequence=$sequence
            WHERE m.match_id=$match;
            """;
        command.Parameters.Add("$match", SqliteType.Text);
        command.Parameters.Add("$sequence", SqliteType.Integer);
        command.Parameters.Add("$check", SqliteType.Integer);
        return command;
    }

    // Read all preconditions from the same transaction. No cached watermark or
    // room-local identity can override a deletion or a previously committed retry.
    private static async ValueTask<(IReadOnlyList<(string Value, string Replacement)> Replacements,
        long Signal, long Checkpoint, ExistingAppend? Previous, bool SameFirst, bool SandboxActive, bool Ranked)>
        ReadAppendContextAsync(
        SqliteCommand command, SqliteTransaction transaction, L12GameState state, long sequence, bool checkpoint)
    {
        command.Transaction = transaction;
        command.Parameters["$match"].Value = state.MatchId;
        command.Parameters["$sequence"].Value = sequence;
        command.Parameters["$check"].Value = checkpoint;
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new KeyNotFoundException("找不到待追加的正式对局记录");
        var signal = reader.GetInt64(3);
        var boundary = reader.GetInt64(4);
        var previous = reader.IsDBNull(5) ? null : new ExistingAppend(reader.GetInt32(6), reader.GetInt32(7) == 1,
            reader.GetInt64(8), reader.GetString(9), reader.IsDBNull(10) ? null : reader.GetString(10));
        var sameFirst = !reader.IsDBNull(11) && reader.GetInt64(11) == state.FirstPlayer;
        var sandboxActive = reader.GetBoolean(12);
        var ranked = reader.GetBoolean(13);
        if (reader.GetInt32(2) != 1) return ([], signal, boundary, previous, sameFirst, sandboxActive, ranked);

        var replacements = new List<(string Value, string Replacement)>();
        for (var playerIndex = 0; playerIndex < state.Players.Length; playerIndex++)
        {
            var persistedName = reader.GetString(playerIndex);
            var inMemoryName = state.Players[playerIndex].Name;
            if (!string.IsNullOrEmpty(inMemoryName)
                && !string.Equals(inMemoryName, persistedName, StringComparison.Ordinal))
                replacements.Add((inMemoryName, persistedName));
        }
        return (replacements, signal, boundary, previous, sameFirst, sandboxActive, ranked);
    }

    private static string ApplyIdentityReplacements(string json,
        IReadOnlyList<(string Value, string Replacement)> replacements)
    {
        foreach (var replacement in replacements)
            json = ScrubJsonString(json, replacement.Value, replacement.Replacement);
        return json;
    }

    private static void ValidateFactKind(string kind)
    {
        if (!L12CardFactKinds.Supported.Contains(kind, StringComparer.Ordinal))
            throw new InvalidDataException($"未登记的对局卡牌事实类型：{kind}");
    }

    // Scope statement reuse to one transaction. No gameplay data or prepared
    // commands are handed to the following room by the append writer.
    private static SqliteCommand CreateFactInsert(SqliteConnection connection, SqliteTransaction transaction)
    {
        var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT OR IGNORE INTO match_card_facts(
                match_id,fact_key,command_sequence,revision,round,turn,phase,occurred_utc,kind,player_index,account_id,
                card_id,card_instance_id,related_card_id,related_instance_id,source_zone,destination_zone,
                amount,coverage,metadata_json)
            SELECT $match,$key,$sequence,$revision,$round,$turn,$phase,$utc,$kind,$player,$account,$card,$instance,
                   $relatedCard,$relatedInstance,$source,$destination,$amount,$coverage,$metadata
            WHERE EXISTS(SELECT 1 FROM matches m WHERE m.match_id=$match
                AND m.mode_id='ranked' AND m.analytics_version>=2
                AND m.effect_version IS NOT NULL AND trim(m.effect_version)<>''
                AND lower(trim(m.effect_version))<>'unknown');
            """;
        return insert;
    }

    private static async Task InsertFactAsync(SqliteCommand insert, PendingCardFact fact)
    {
        ValidateFactKind(fact.Kind);
        insert.Parameters.Clear();
        insert.Parameters.AddWithValue("$match", fact.MatchId);
        insert.Parameters.AddWithValue("$key", fact.FactKey);
        insert.Parameters.AddWithValue("$sequence", fact.CommandSequence);
        insert.Parameters.AddWithValue("$revision", fact.Revision);
        insert.Parameters.AddWithValue("$round", fact.Round);
        insert.Parameters.AddWithValue("$turn", fact.Turn);
        insert.Parameters.AddWithValue("$phase", fact.Phase);
        insert.Parameters.AddWithValue("$utc", fact.OccurredUtc);
        insert.Parameters.AddWithValue("$kind", fact.Kind);
        insert.Parameters.AddWithValue("$player", (object?)fact.PlayerIndex ?? DBNull.Value);
        insert.Parameters.AddWithValue("$account", (object?)fact.AccountId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$card", (object?)fact.CardId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$instance", (object?)fact.CardInstanceId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$relatedCard", (object?)fact.RelatedCardId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$relatedInstance", (object?)fact.RelatedInstanceId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$source", (object?)fact.SourceZone ?? DBNull.Value);
        insert.Parameters.AddWithValue("$destination", (object?)fact.DestinationZone ?? DBNull.Value);
        insert.Parameters.AddWithValue("$amount", (object?)fact.Amount ?? DBNull.Value);
        insert.Parameters.AddWithValue("$coverage", fact.Coverage);
        insert.Parameters.AddWithValue("$metadata", fact.MetadataJson);
        await insert.ExecuteNonQueryAsync();
    }

    private static IReadOnlyList<PendingCardFact> ExtractDeltaFacts(
        IReadOnlyDictionary<string, CardLocation> previous,
        IReadOnlyDictionary<string, CardLocation> current,
        L12GameState currentState,
        long commandSequence,
        string occurredUtc,
        IReadOnlySet<(string Kind, string InstanceId)> explicitFacts)
    {
        var facts = new List<PendingCardFact>();
        var ordinal = 0;

        // Sort only potential delta producers. Keep the old ordinal order for
        // generated/moved/damaged cards and then for cards that disappeared.
        bool Changed(KeyValuePair<string, CardLocation> pair) =>
            !previous.TryGetValue(pair.Key, out var prior)
            || prior.Zone != pair.Value.Zone || prior.Troops > pair.Value.Troops;
        foreach (var pair in current.Where(Changed).OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var currentCard = pair.Value;
            if (!previous.TryGetValue(pair.Key, out var previousCard))
            {
                facts.Add(DeltaFact("zone-move", ++ordinal, currentState, commandSequence,
                    occurredUtc, currentCard, null, null, currentCard.Zone,
                    coverage: "partial", metadata: new { origin = "generated", timing = "command-boundary" }));
                continue;
            }

            if (!string.Equals(previousCard.Zone, currentCard.Zone, StringComparison.Ordinal))
            {
                facts.Add(DeltaFact("zone-move", ++ordinal, currentState, commandSequence,
                    occurredUtc, currentCard, null, previousCard.Zone,
                    currentCard.Zone, coverage: "partial", metadata: new { timing = "command-boundary" }));
                if (currentCard.Zone == "hand"
                    && !explicitFacts.Contains(("draw", currentCard.InstanceId))
                    && !explicitFacts.Contains(("search-or-hand-add", currentCard.InstanceId)))
                {
                    facts.Add(DeltaFact("search-or-hand-add", ++ordinal, currentState,
                        commandSequence, occurredUtc, currentCard, null,
                        previousCard.Zone, "hand", coverage: "partial",
                        metadata: new { reason = "authoritative-zone-transition" }));
                }
            }

            if (currentCard.Troops < previousCard.Troops)
            {
                facts.Add(DeltaFact("damage", ++ordinal, currentState, commandSequence,
                    occurredUtc, currentCard, null, currentCard.Zone,
                    currentCard.Zone, previousCard.Troops - currentCard.Troops, "partial",
                    new { role = "target", sourceAttribution = "unavailable" }));
            }
        }

        foreach (var pair in previous.Where(pair => !current.ContainsKey(pair.Key))
                     .OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var card = pair.Value;
            facts.Add(DeltaFact("zone-move", ++ordinal, currentState, commandSequence,
                occurredUtc, card, null, card.Zone, "vanished",
                coverage: "partial", metadata: new { destination = "untracked-or-vanished", timing = "command-boundary" }));
        }
        return facts;
    }

    private static PendingCardFact DeltaFact(string kind, int ordinal, L12GameState state,
        long commandSequence, string occurredUtc, CardLocation card, string? accountId,
        string? sourceZone, string? destinationZone, int? amount = null, string coverage = "exact",
        object? metadata = null)
        => new(state.MatchId, $"delta:{commandSequence}:{ordinal}", kind, commandSequence, state.Revision,
            state.Round, state.TurnSerial, state.Phase.ToString(), occurredUtc, card.PlayerIndex, accountId,
            card.CardId, card.InstanceId, null, null,
            sourceZone, destinationZone, amount, coverage,
            JsonSerializer.Serialize(metadata ?? new { }));

    private static Dictionary<string, CardLocation> CaptureLocations(L12GameState state)
    {
        var result = new Dictionary<string, CardLocation>(StringComparer.Ordinal);
        foreach (var player in state.Players)
        {
            AddCards(result, player.PlayerIndex, "library", player.Library);
            AddCards(result, player.PlayerIndex, "hand", player.Hand);
            for (var row = 0; row < player.Field.Length; row++)
                for (var slot = 0; slot < player.Field[row].Length; slot++)
                    if (player.Field[row][slot] is { } card)
                        AddCard(result, player.PlayerIndex, $"field:{row}:{slot}", card);
            if (player.Relic is { } relic) AddCard(result, player.PlayerIndex, "relic", relic);
            if (player.MasterLegionState is { } master) AddCard(result, player.PlayerIndex, "master", master);
            AddCards(result, player.PlayerIndex, "extra-relic", player.ExtraRelics);
            AddCards(result, player.PlayerIndex, "resolving", player.Resolving);
            AddCards(result, player.PlayerIndex, "graveyard", player.Graveyard);
            AddCards(result, player.PlayerIndex, "removed", player.Removed);
            AddCards(result, player.PlayerIndex, "special:god-power", player.SpecialZones.GodPower);
            AddCards(result, player.PlayerIndex, "special:trials", player.SpecialZones.Trials);
            AddCards(result, player.PlayerIndex, "special:canopic", player.SpecialZones.CanopicProgress);
        }
        return result;
    }

    private static Dictionary<string, CardLocation> CaptureLocations(string stateJson)
    {
        var result = new Dictionary<string, CardLocation>(StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(stateJson);
            if (!TryProperty(document.RootElement, "Players", "players", out var players)
                || players.ValueKind != JsonValueKind.Array) return result;
            var fallbackIndex = 0;
            foreach (var player in players.EnumerateArray())
            {
                var playerIndex = TryProperty(player, "PlayerIndex", "playerIndex", out var indexElement)
                                  && indexElement.TryGetInt32(out var parsedIndex)
                    ? parsedIndex : fallbackIndex;
                AddJsonArray(result, playerIndex, player, "Library", "library", "library");
                AddJsonArray(result, playerIndex, player, "Hand", "hand", "hand");
                AddJsonArray(result, playerIndex, player, "ExtraRelics", "extraRelics", "extra-relic");
                AddJsonArray(result, playerIndex, player, "Resolving", "resolving", "resolving");
                AddJsonArray(result, playerIndex, player, "Graveyard", "graveyard", "graveyard");
                AddJsonArray(result, playerIndex, player, "Removed", "removed", "removed");
                if (TryProperty(player, "Relic", "relic", out var relic)
                    && relic.ValueKind == JsonValueKind.Object)
                    AddJsonCard(result, playerIndex, "relic", relic);
                if (TryProperty(player, "MasterLegionState", "masterLegionState", out var master)
                    && master.ValueKind == JsonValueKind.Object)
                    AddJsonCard(result, playerIndex, "master", master);
                if (TryProperty(player, "Field", "field", out var field)
                    && field.ValueKind == JsonValueKind.Array)
                {
                    var row = 0;
                    foreach (var rowElement in field.EnumerateArray())
                    {
                        var slot = 0;
                        if (rowElement.ValueKind == JsonValueKind.Array)
                            foreach (var card in rowElement.EnumerateArray())
                            {
                                if (card.ValueKind == JsonValueKind.Object)
                                    AddJsonCard(result, playerIndex, $"field:{row}:{slot}", card);
                                slot++;
                            }
                        row++;
                    }
                }
                if (TryProperty(player, "SpecialZones", "specialZones", out var special)
                    && special.ValueKind == JsonValueKind.Object)
                {
                    AddJsonArray(result, playerIndex, special, "GodPower", "godPower", "special:god-power");
                    AddJsonArray(result, playerIndex, special, "Trials", "trials", "special:trials");
                    AddJsonArray(result, playerIndex, special, "CanopicProgress", "canopicProgress", "special:canopic");
                }
                fallbackIndex++;
            }
        }
        catch (JsonException)
        {
            // A legacy row may not contain a compatible initial snapshot. New snapshots remain exact;
            // this command's delta is then intentionally reported as inferred.
        }
        return result;
    }

    private static void AddJsonArray(Dictionary<string, CardLocation> result, int playerIndex,
        JsonElement parent, string pascal, string camel, string zone)
    {
        if (!TryProperty(parent, pascal, camel, out var array) || array.ValueKind != JsonValueKind.Array) return;
        foreach (var card in array.EnumerateArray())
            if (card.ValueKind == JsonValueKind.Object) AddJsonCard(result, playerIndex, zone, card);
    }

    private static void AddJsonCard(Dictionary<string, CardLocation> result, int playerIndex,
        string zone, JsonElement card)
    {
        var instanceId = ReadString(card, "InstanceId", "instanceId");
        var cardId = ReadString(card, "CardId", "cardId");
        if (string.IsNullOrWhiteSpace(instanceId) || string.IsNullOrWhiteSpace(cardId)) return;
        var troops = ReadInt(card, "Troops", "troops");
        result[instanceId] = new CardLocation(playerIndex, cardId, instanceId, zone, troops);
        if (TryProperty(card, "AttachedCards", "attachedCards", out var attached)
            && attached.ValueKind == JsonValueKind.Array)
            foreach (var child in attached.EnumerateArray())
                if (child.ValueKind == JsonValueKind.Object)
                    AddJsonCard(result, playerIndex, $"{zone}:attached:{instanceId}", child);
    }

    private static void AddCards(Dictionary<string, CardLocation> result, int playerIndex,
        string zone, IEnumerable<L12CardInstance> cards)
    {
        foreach (var card in cards) AddCard(result, playerIndex, zone, card);
    }

    private static void AddCard(Dictionary<string, CardLocation> result, int playerIndex,
        string zone, L12CardInstance card)
    {
        result[card.InstanceId] = new CardLocation(playerIndex, card.CardId, card.InstanceId, zone, card.Troops);
        foreach (var attached in card.AttachedCards)
            AddCard(result, attached.OwnerIndex ?? playerIndex, $"{zone}:attached:{card.InstanceId}", attached);
    }

    private static IEnumerable<L12CardInstance> EnumeratePlayerCards(L12PlayerState player)
    {
        IEnumerable<L12CardInstance> roots = player.Library.Concat(player.Hand)
            .Concat(player.Field.SelectMany(row => row).OfType<L12CardInstance>())
            .Concat(player.Relic is null ? [] : [player.Relic])
            .Concat(player.MasterLegionState is null ? [] : [player.MasterLegionState])
            .Concat(player.ExtraRelics).Concat(player.Resolving).Concat(player.Graveyard).Concat(player.Removed)
            .Concat(player.SpecialZones.GodPower).Concat(player.SpecialZones.Trials)
            .Concat(player.SpecialZones.CanopicProgress);
        foreach (var card in roots)
        {
            yield return card;
            foreach (var attached in EnumerateAttached(card)) yield return attached;
        }
    }

    private static IEnumerable<L12CardInstance> EnumerateAttached(L12CardInstance card)
    {
        foreach (var attached in card.AttachedCards)
        {
            yield return attached;
            foreach (var nested in EnumerateAttached(attached)) yield return nested;
        }
    }

    private async Task<int> AnonymizeIdentityAsync(string? accountId, string playerName, string anonymousName)
    {
        if (string.IsNullOrWhiteSpace(accountId) && string.IsNullOrWhiteSpace(playerName)) return 0;
        await using var connection = await OpenWriteConnectionAsync();
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();
        var targets = new List<(string MatchId, int PlayerIndex)>();
        var select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = """
            SELECT m.match_id,0
            FROM matches m
            LEFT JOIN match_participants p ON p.match_id=m.match_id AND p.player_index=0
            WHERE ($account IS NOT NULL AND COALESCE(p.account_id,m.account_0)=$account)
               OR ($name <> '' AND COALESCE(p.display_name,m.player_0)=$name
                   AND ($account IS NULL OR COALESCE(p.account_id,m.account_0) IS NULL))
            UNION
            SELECT m.match_id,1
            FROM matches m
            LEFT JOIN match_participants p ON p.match_id=m.match_id AND p.player_index=1
            WHERE ($account IS NOT NULL AND COALESCE(p.account_id,m.account_1)=$account)
               OR ($name <> '' AND COALESCE(p.display_name,m.player_1)=$name
                   AND ($account IS NULL OR COALESCE(p.account_id,m.account_1) IS NULL));
            """;
        select.Parameters.AddWithValue("$account", (object?)accountId ?? DBNull.Value);
        select.Parameters.AddWithValue("$name", playerName);
        await using (var reader = await select.ExecuteReaderAsync())
            while (await reader.ReadAsync()) targets.Add((reader.GetString(0), reader.GetInt32(1)));

        foreach (var match in targets.Select(target => target.MatchId).Distinct(StringComparer.Ordinal))
        {
            var playerIndexes = targets.Where(target => target.MatchId == match)
                .Select(target => target.PlayerIndex).Distinct().ToArray();
            foreach (var playerIndex in playerIndexes)
            {
                var updateMatch = connection.CreateCommand();
                updateMatch.Transaction = transaction;
                updateMatch.CommandText = playerIndex == 0
                    ? "UPDATE matches SET player_0=$anonymous,deck_0='已清理牌库',account_0=NULL,identity_scrubbed=1 WHERE match_id=$match;"
                    : "UPDATE matches SET player_1=$anonymous,deck_1='已清理牌库',account_1=NULL,identity_scrubbed=1 WHERE match_id=$match;";
                updateMatch.Parameters.AddWithValue("$anonymous", anonymousName);
                updateMatch.Parameters.AddWithValue("$match", match);
                await updateMatch.ExecuteNonQueryAsync();

                var updateParticipant = connection.CreateCommand();
                updateParticipant.Transaction = transaction;
                updateParticipant.CommandText = """
                    UPDATE match_participants
                    SET account_id=NULL,display_name=$anonymous,deck_name='已清理牌库'
                    WHERE match_id=$match AND player_index=$player;
                    UPDATE match_card_facts SET account_id=NULL
                    WHERE match_id=$match AND player_index=$player;
                    """;
                updateParticipant.Parameters.AddWithValue("$anonymous", anonymousName);
                updateParticipant.Parameters.AddWithValue("$match", match);
                updateParticipant.Parameters.AddWithValue("$player", playerIndex);
                await updateParticipant.ExecuteNonQueryAsync();
            }

            var snapshots = new List<(long Id, string Command, string State)>();
            var selectEvents = connection.CreateCommand();
            selectEvents.Transaction = transaction;
            selectEvents.CommandText = "SELECT id,command_json,state_json FROM match_events WHERE match_id=$match;";
            selectEvents.Parameters.AddWithValue("$match", match);
            await using (var reader = await selectEvents.ExecuteReaderAsync())
                while (await reader.ReadAsync())
                    snapshots.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
            foreach (var recorded in snapshots)
            {
                var updateEvent = connection.CreateCommand();
                updateEvent.Transaction = transaction;
                updateEvent.CommandText = "UPDATE match_events SET command_json=$command,state_json=$state WHERE id=$id;";
                updateEvent.Parameters.AddWithValue("$command", ScrubJsonString(recorded.Command, playerName, anonymousName));
                updateEvent.Parameters.AddWithValue("$state", ScrubJsonString(recorded.State, playerName, anonymousName));
                updateEvent.Parameters.AddWithValue("$id", recorded.Id);
                await updateEvent.ExecuteNonQueryAsync();
            }
            var scrubInitial = connection.CreateCommand();
            scrubInitial.Transaction = transaction;
            scrubInitial.CommandText = "SELECT initial_state_json FROM matches WHERE match_id=$match;";
            scrubInitial.Parameters.AddWithValue("$match", match);
            var initial = await scrubInitial.ExecuteScalarAsync() as string;
            if (!string.IsNullOrWhiteSpace(initial))
            {
                var updateInitial = connection.CreateCommand();
                updateInitial.Transaction = transaction;
                updateInitial.CommandText = "UPDATE matches SET initial_state_json=$state WHERE match_id=$match;";
                updateInitial.Parameters.AddWithValue("$state", ScrubJsonString(initial, playerName, anonymousName));
                updateInitial.Parameters.AddWithValue("$match", match);
                await updateInitial.ExecuteNonQueryAsync();
            }
            await ScrubJournalIdentityAsync(connection, transaction, match, playerName, anonymousName);
        }

        await transaction.CommitAsync();
        InvalidateAnalyticsCache();
        return targets.Select(target => target.MatchId).Distinct(StringComparer.Ordinal).Count();
    }
}
