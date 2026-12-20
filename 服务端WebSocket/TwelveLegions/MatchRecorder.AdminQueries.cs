using Microsoft.Data.Sqlite;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    public const long MaximumInlineReplayCommands = 1_500;
    public const long MaximumInlineReplayBytes = 32L * 1024 * 1024;
    public const int MaximumReplayPageCommands = 100;
    public const long MaximumReplayPageBytes = 4L * 1024 * 1024;
    private const string AdminDrawPredicate = """
        (m.rule_draw=1 OR EXISTS(
            SELECT 1 FROM match_events conclusion
            WHERE conclusion.match_id=m.match_id
              AND conclusion.player_index=-1 AND conclusion.accepted=1
              AND json_extract(CASE WHEN json_valid(conclusion.command_json)=1
                      THEN conclusion.command_json ELSE '{}' END,'$.type')='authorityConclusion'
              AND json_extract(CASE WHEN json_valid(conclusion.command_json)=1
                      THEN conclusion.command_json ELSE '{}' END,'$.agreedDraw')=1
        ))
        """;
    private static readonly string AdminMatchSelect = BuildAdminSelect(includeConclusion: false);
    private static readonly string AdminArchiveSelect = BuildAdminSelect(includeConclusion: true);

    // Only the archive may return these fields. Do not add settlement data to card statistics.
    private static string BuildAdminSelect(bool includeConclusion) => $"""
        SELECT m.match_id,m.mode_id,m.started_utc,m.ended_utc,m.winner,m.error,
               (SELECT COUNT(*) FROM match_events e WHERE e.match_id=m.match_id),
               p0.account_id,p0.display_name,p0.master_id,p0.deck_name,
               p1.account_id,p1.display_name,p1.master_id,p1.deck_name,
               CASE WHEN {AdminDrawPredicate} THEN 1 ELSE 0 END
               {(includeConclusion ? ", m.match_id,m.winner,m.season_id,m.ended_utc,o.payload_json,o.payload_hash" : "")}
        FROM matches m
        JOIN match_participants p0 ON p0.match_id=m.match_id AND p0.player_index=0
        JOIN match_participants p1 ON p1.match_id=m.match_id AND p1.player_index=1
        {(includeConclusion ? OutcomeJoin : "")}
        """;

    private static readonly string[] AnalyticsLimitations =
    [
        "区域移动和军团伤害使用命令边界状态差分；命令内的中间变化只标记为部分覆盖",
        "缺少权威来源的伤害事实只记录受击对象，并标记为部分覆盖",
        "公共效果入口加入手牌为精确事实；旧入口或直接移动只保留命令边界部分事实",
        "无法与存活堆叠项关联的空结算只标记为部分覆盖",
        "类型化击杀来源为精确事实；其他离场路径可能只表现为部分区域移动",
        "没有不可变构筑快照的旧对局不会进入单卡统计，且不会补造事实",
        "胜率差只表示观察到的相关性，不表示卡牌造成了胜负变化",
        "对照按主宰、卡效版本、对方主宰与先后手分层，以携带方样本权重汇总；没有可比对照的分层不补值",
        "重复玩家和同局双方并非独立样本；没有可靠依赖修正区间时只展示描述性差值，不判定正负收益",
        "排位分段和对手隐藏分值未写入 matches.db，当前无法用于强度校正",
        "仅分析具有新采样资格及卡效版本的排位对局；非排位和旧数据不纳入，也不回填",
    ];

    public async Task<L12AdminMatchPage> ListAdminMatchesAsync(L12AdminMatchQuery query)
    {
        var normalized = query with { Limit = Math.Clamp(query.Limit, 1, 200) };
        var totalWhere = BuildAdminMatchWhere(normalized with { Cursor = null }, includeCursor: false,
            out var totalParameters);
        var pageWhere = BuildAdminMatchWhere(normalized, includeCursor: true, out var pageParameters);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        var count = connection.CreateCommand();
        count.CommandText = $"SELECT COUNT(*) FROM matches m WHERE {totalWhere};";
        AddParameters(count, totalParameters);
        var total = Convert.ToInt64(await count.ExecuteScalarAsync());

        var command = connection.CreateCommand();
        command.CommandText = $"""
            {AdminArchiveSelect}
            WHERE {pageWhere}
            ORDER BY m.started_utc DESC,m.match_id DESC
            LIMIT $take;
            """;
        AddParameters(command, pageParameters);
        command.Parameters.AddWithValue("$take", normalized.Limit + 1);
        var items = new List<L12AdminMatchSummary>();
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) items.Add(ReadAdminMatchSummary(reader));

        var hasMore = items.Count > normalized.Limit;
        if (hasMore) items.RemoveAt(items.Count - 1);
        var nextCursor = hasMore && items.Count > 0
            ? EncodeCursor(items[^1].StartedUtc, items[^1].MatchId)
            : null;
        return new L12AdminMatchPage(items, total, nextCursor);
    }

    public Task<L12AdminMatchPage> ListAdminMatchesForAccountAsync(string accountId,
        L12AdminMatchQuery query)
    {
        if (string.IsNullOrWhiteSpace(accountId)) throw new ArgumentException("账号 ID 不能为空", nameof(accountId));
        if (string.Equals(query.ModeId?.Trim(), "sandbox", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult(new L12AdminMatchPage([], 0, null));
        return ListAdminMatchesAsync(query with { AccountId = accountId.Trim(), Player = null });
    }

    public async Task<L12AdminMatchDetail?> GetAdminMatchAsync(string matchId, bool includeReplay = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(matchId)) return null;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        using var transaction = connection.BeginTransaction(deferred: true);
        var summaryCommand = connection.CreateCommand();
        summaryCommand.Transaction = transaction;
        summaryCommand.CommandText = $"""
            {AdminArchiveSelect}
            WHERE m.match_id=$match;
            """;
        summaryCommand.Parameters.AddWithValue("$match", matchId);
        L12AdminMatchSummary summary;
        await using (var reader = await summaryCommand.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken)) return null;
            summary = ReadAdminMatchSummary(reader);
        }

        var sandbox = string.Equals(summary.ModeId, "sandbox", StringComparison.Ordinal);
        var replayReadable = summary.EndedUtc is not null || sandbox;
        var participants = await ReadParticipantDetailsAsync(connection, matchId, summary, replayReadable,
            transaction, cancellationToken);
        var disasterSetup = await ReadDisasterSummaryInSnapshotAsync(connection, transaction, summary,
            cancellationToken);
        if (!replayReadable)
        {
            return new L12AdminMatchDetail(summary, participants, [], [],
                EmptyCoverage(privateDuringActiveMatch: true), disasterSetup);
        }

        var facts = sandbox ? [] : await ReadCardFactsAsync(connection, matchId, transaction, cancellationToken);
        var coverage = sandbox ? EmptyCoverage(privateDuringActiveMatch: false)
            : await ReadCoverageAsync(connection, matchId, privateDuringActiveMatch: false, transaction: transaction,
                cancellationToken: cancellationToken);
        transaction.Commit();
        // Replay payload retains its separate compatibility/size checks, after the metadata snapshot.
        if (includeReplay) await EnsureInlineReplayWithinLimitsAsync(connection, matchId);
        var replay = includeReplay ? (await GetMatchAsync(matchId))?.Commands ?? [] : [];
        cancellationToken.ThrowIfCancellationRequested();
        return new L12AdminMatchDetail(summary, participants, replay, facts, coverage, disasterSetup);
    }

    private static async Task EnsureInlineReplayWithinLimitsAsync(SqliteConnection connection, string matchId)
    {
        var storageVersion = await ReadStorageVersionAsync(connection, matchId);
        var command = connection.CreateCommand();
        command.CommandText = storageVersion >= JournalStorageVersion
            ? """
                SELECT COUNT(*),COALESCE(SUM(
                    length(CAST(command_json AS BLOB))+length(CAST(state_hash AS BLOB))
                    +length(CAST(received_utc AS BLOB))+COALESCE(length(CAST(error AS BLOB)),0)
                ),0) + COUNT(*) * COALESCE((
                    SELECT MAX(uncompressed_bytes) FROM match_state_checkpoints
                    WHERE match_id=$match
                ),0)
                FROM match_events WHERE match_id=$match;
                """
            : """
                SELECT COUNT(*),COALESCE(SUM(
                    length(CAST(command_json AS BLOB))+length(CAST(state_json AS BLOB))
                    +length(CAST(state_hash AS BLOB))+length(CAST(received_utc AS BLOB))
                    +COALESCE(length(CAST(error AS BLOB)),0)
                ),0)
                FROM match_events WHERE match_id=$match;
                """;
        command.Parameters.AddWithValue("$match", matchId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return;
        var count = reader.GetInt64(0);
        var bytes = reader.GetInt64(1);
        if (count > MaximumInlineReplayCommands || bytes > MaximumInlineReplayBytes)
            throw new L12ReplayPayloadTooLargeException(matchId, count, bytes,
                MaximumInlineReplayCommands, MaximumInlineReplayBytes);
    }

    // A rejected command can delay a checkpoint beyond the nominal interval.
    // Use a stored boundary inside the already-authorized page. Never extend the
    // request, materialize states here, or trust a checkpoint to skip validation.
    private static async Task<long> ReplayBoundaryAsync(SqliteConnection connection, string matchId,
        List<long> sequences, int count, bool align, CancellationToken cancellationToken)
    {
        var last = sequences[count - 1];
        if (!align || count < CheckpointInterval) return last;
        using var query = connection.CreateCommand();
        query.CommandText = """
            SELECT sequence FROM match_state_checkpoints
            WHERE match_id=$match AND sequence BETWEEN $first AND $last
            ORDER BY sequence DESC LIMIT 1;
            """;
        query.Parameters.AddWithValue("$match", matchId);
        query.Parameters.AddWithValue("$first", sequences[Math.Max(count - CheckpointInterval, (count - 1) / 2)]);
        query.Parameters.AddWithValue("$last", last);
        return await query.ExecuteScalarAsync(cancellationToken) is long boundary
            && sequences.BinarySearch(0, count, boundary, null) >= 0 ? boundary : last;
    }

    public async Task<L12AdminReplayPage?> GetAdminReplayPageAsync(string matchId, string? cursor,
        int limit = 50, CancellationToken cancellationToken = default, bool alignCheckpoints = false)
    {
        if (string.IsNullOrWhiteSpace(matchId)) return null;
        var normalizedMatchId = matchId.Trim();
        var take = Math.Clamp(limit, 1, MaximumReplayPageCommands);
        var afterSequence = DecodeReplayCursor(normalizedMatchId, cursor);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var storageVersion = await ReadStorageVersionAsync(connection, normalizedMatchId, cancellationToken);

        var metadata = connection.CreateCommand();
        metadata.CommandText = storageVersion >= JournalStorageVersion
            ? """
                SELECT COUNT(e.id),COALESCE(SUM(
                    length(CAST(e.command_json AS BLOB))+length(CAST(e.state_hash AS BLOB))
                    +length(CAST(e.received_utc AS BLOB))+COALESCE(length(CAST(e.error AS BLOB)),0)
                    +COALESCE((SELECT MAX(c.uncompressed_bytes)
                               FROM match_state_checkpoints c WHERE c.match_id=m.match_id),0)
                ),0)
                FROM matches m LEFT JOIN match_events e ON e.match_id=m.match_id
                WHERE m.match_id=$match AND (m.mode_id='sandbox' OR m.ended_utc IS NOT NULL)
                GROUP BY m.match_id;
                """
            : """
                SELECT COUNT(e.id),COALESCE(SUM(
                    length(CAST(e.command_json AS BLOB))+length(CAST(e.state_json AS BLOB))
                    +length(CAST(e.state_hash AS BLOB))+length(CAST(e.received_utc AS BLOB))
                    +COALESCE(length(CAST(e.error AS BLOB)),0)
                ),0)
                FROM matches m LEFT JOIN match_events e ON e.match_id=m.match_id
                WHERE m.match_id=$match AND (m.mode_id='sandbox' OR m.ended_utc IS NOT NULL)
                GROUP BY m.match_id;
                """;
        metadata.Parameters.AddWithValue("$match", normalizedMatchId);
        long totalCommands;
        long totalBytes;
        await using (var metadataReader = await metadata.ExecuteReaderAsync(cancellationToken))
        {
            if (!await metadataReader.ReadAsync(cancellationToken)) return null;
            totalCommands = metadataReader.GetInt64(0);
            totalBytes = metadataReader.GetInt64(1);
        }

        // Size the candidate rows without selecting either JSON payload. This keeps an
        // oversized state out of the managed process entirely and lets us reject it
        // before GetString/JsonDocument.Parse. Only the accepted <=4 MiB sequence range
        // is selected by the second query below.
        var sizing = connection.CreateCommand();
        sizing.CommandText = storageVersion >= JournalStorageVersion
            ? """
                SELECT length(CAST(command_json AS BLOB))+length(CAST(state_hash AS BLOB))
                         +length(CAST(received_utc AS BLOB))+COALESCE(length(CAST(error AS BLOB)),0)
                         +COALESCE((SELECT MAX(uncompressed_bytes) FROM match_state_checkpoints
                                   WHERE match_id=$match),0),sequence
                FROM match_events
                WHERE match_id=$match AND sequence>$after
                ORDER BY sequence
                LIMIT $take;
                """
            : """
                SELECT length(CAST(command_json AS BLOB))+length(CAST(state_json AS BLOB))
                         +length(CAST(state_hash AS BLOB))+length(CAST(received_utc AS BLOB))
                         +COALESCE(length(CAST(error AS BLOB)),0),sequence
                FROM match_events
                WHERE match_id=$match AND sequence>$after
                ORDER BY sequence
                LIMIT $take;
                """;
        sizing.Parameters.AddWithValue("$match", normalizedMatchId);
        sizing.Parameters.AddWithValue("$after", afterSequence);
        sizing.Parameters.AddWithValue("$take", take + 1);
        var sequences = new List<long>(take);
        long pageBytes = 0;
        var hasMore = false;
        await using (var sizingReader = await sizing.ExecuteReaderAsync(cancellationToken))
        {
            while (await sizingReader.ReadAsync(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var rowBytes = sizingReader.GetInt64(0);
                if (sequences.Count >= take || pageBytes + rowBytes > MaximumReplayPageBytes)
                {
                    hasMore = true;
                    if (sequences.Count == 0)
                        throw new L12ReplayPayloadTooLargeException(matchId, totalCommands, rowBytes,
                            MaximumReplayPageCommands, MaximumReplayPageBytes);
                    break;
                }
                pageBytes += rowBytes;
                sequences.Add(sizingReader.GetInt64(1));
            }
        }

        var items = new List<L12RecordedCommand>(sequences.Count);
        if (sequences.Count > 0)
        {
            if (storageVersion >= JournalStorageVersion)
            {
                pageBytes = 0;
                var last = await ReplayBoundaryAsync(connection, normalizedMatchId, sequences, sequences.Count,
                    alignCheckpoints && hasMore, cancellationToken);
                var reconstructed = await ReconstructJournalCommandsAsync(connection,
                    normalizedMatchId, last, afterSequence, cancellationToken);
                foreach (var item in reconstructed.Where(item => item.Sequence > afterSequence))
                {
                    // Length of the exact stored UTF-8 slices. Do not expand every
                    // full-state frame to a UTF-16 string just to count its bytes.
                    var rowBytes = (long)JsonMarshal.GetRawUtf8Value(item.Command).Length
                                   + JsonMarshal.GetRawUtf8Value(item.State).Length
                                   + Encoding.UTF8.GetByteCount(item.StateHash)
                                   + Encoding.UTF8.GetByteCount(item.ReceivedUtc)
                                   + Encoding.UTF8.GetByteCount(item.Error ?? string.Empty);
                    if (items.Count >= take || pageBytes + rowBytes > MaximumReplayPageBytes)
                    {
                        hasMore = true;
                        if (items.Count == 0)
                            throw new L12ReplayPayloadTooLargeException(matchId, totalCommands, rowBytes,
                                MaximumReplayPageCommands, MaximumReplayPageBytes);
                        break;
                    }
                    pageBytes += rowBytes;
                    items.Add(item);
                }
            }
            else
            {
                var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT sequence,received_utc,player_index,command_json,accepted,error,revision,state_hash,state_json
                    FROM match_events
                    WHERE match_id=$match AND sequence>$after AND sequence<=$last
                    ORDER BY sequence;
                    """;
                command.Parameters.AddWithValue("$match", normalizedMatchId);
                command.Parameters.AddWithValue("$after", afterSequence);
                command.Parameters.AddWithValue("$last", sequences[^1]);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using var commandDocument = JsonDocument.Parse(reader.GetString(3));
                    using var stateDocument = JsonDocument.Parse(reader.GetString(8));
                    items.Add(new L12RecordedCommand(
                        reader.GetInt64(0), reader.GetString(1), reader.IsDBNull(2) ? -1 : reader.GetInt32(2),
                        commandDocument.RootElement.Clone(), reader.GetInt32(4) == 1,
                        reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetInt64(6), reader.GetString(7),
                        stateDocument.RootElement.Clone()));
                }
            }
        }
        var nextCursor = hasMore && items.Count > 0
            ? EncodeReplayCursor(normalizedMatchId, items[^1].Sequence)
            : null;
        return new L12AdminReplayPage(items, nextCursor, take, pageBytes, totalCommands, totalBytes);
    }

    private static string EncodeReplayCursor(string matchId, long sequence)
        => Base64UrlEncode($"{matchId}\n{sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)}");

    private static long DecodeReplayCursor(string matchId, string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor)) return -1;
        try
        {
            var value = Base64UrlDecode(cursor.Trim());
            var separator = value.LastIndexOf('\n');
            if (separator > 0 && string.Equals(value[..separator], matchId, StringComparison.Ordinal)
                && long.TryParse(value[(separator + 1)..], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var sequence) && sequence >= 0)
                return sequence;
        }
        catch (Exception error) when (error is FormatException or ArgumentException) { }
        throw new ArgumentException("回放分页游标无效", nameof(cursor));
    }

    public Task<IReadOnlyList<L12MatchSummary>> ListMatchesForAccountAsync(
        string accountId, string legacyPlayerName, int limit = PlayerReplayWindowSize) =>
        ListRecentPlayerReplayMatchesAsync(accountId, legacyPlayerName, limit);

    public Task<L12MatchDetail?> GetMatchForAccountAsync(
        string matchId, string accountId, string legacyPlayerName)
        => GetMatchForAccountAsync(matchId, accountId, legacyPlayerName, CancellationToken.None);

    public async Task<L12MatchDetail?> GetMatchForAccountAsync(
        string matchId, string accountId, string legacyPlayerName, CancellationToken cancellationToken)
    {
        var viewer = await ReadPlayerReplayViewerAsync(matchId, accountId, legacyPlayerName, cancellationToken);
        if (viewer < 0) return null;
        var detail = await GetMatchAsync(matchId, cancellationToken);
        if (detail is null) return null;
        var commands = new List<L12RecordedCommand>(detail.Commands.Count);
        foreach (var command in detail.Commands)
        {
            cancellationToken.ThrowIfCancellationRequested();
            commands.Add(ProjectPlayerReplayCommand(command, viewer));
        }
        return new L12MatchDetail(SanitizePlayerReplaySummary(detail.Match), commands, viewer);
    }

    private async Task<int> ReadPlayerReplayViewerAsync(string matchId, string accountId,
        string legacyPlayerName, CancellationToken cancellationToken)
    {
        // The URL must obey the same age-and-count ownership window as the list.
        // Check expiry before trying to reconstruct a journal whose checkpoints were pruned.
        if (!await IsWithinRecentPlayerReplayWindowAsync(matchId, accountId, legacyPlayerName, cancellationToken)
            || await IsPlayerReplayPayloadExpiredAsync(matchId, cancellationToken)) return -1;
        var viewer = -1;
        await using (var connection = new SqliteConnection(_connectionString))
        {
            await connection.OpenAsync(cancellationToken);
            var visible = connection.CreateCommand();
            visible.CommandText = $"""
                SELECT CASE
                    WHEN {PlayerReplayOwner0Sql}=$account THEN 0
                    WHEN {PlayerReplayOwner1Sql}=$account THEN 1
                    ELSE -1 END
                FROM matches m
                WHERE m.match_id=$match AND m.ended_utc IS NOT NULL AND m.mode_id <> 'sandbox';
                """;
            visible.Parameters.AddWithValue("$match", matchId);
            visible.Parameters.AddWithValue("$account", accountId);
            var scalar = await visible.ExecuteScalarAsync(cancellationToken);
            if (scalar is null) return -1;
            viewer = Convert.ToInt32(scalar);
        }
        return viewer is 0 or 1 ? viewer : -1;
    }

    private static L12RecordedCommand ProjectPlayerReplayCommand(L12RecordedCommand command, int viewer)
        => command with
        {
            Command = SanitizeRecordedCommand(command.Command, command.PlayerIndex == viewer),
            State = SanitizeRecordedState(command.State, viewer),
        };

    private static readonly JsonSerializerOptions PlayerReplayWireJson =
        new(new Microsoft.AspNetCore.Http.Json.JsonOptions().SerializerOptions);

    public async Task<L12PlayerReplayPage?> GetPlayerReplayPageAsync(string matchId, string accountId,
        string legacyPlayerName, string? cursor, int limit = 50, CancellationToken cancellationToken = default,
        bool alignCheckpoints = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var viewer = await ReadPlayerReplayViewerAsync(matchId, accountId, legacyPlayerName, cancellationToken);
        if (viewer < 0) return null;
        var page = await ReadProjectedReplayPageAsync(matchId, viewer, null, cursor, limit, cancellationToken, alignCheckpoints);
        return await ReadPlayerReplayViewerAsync(matchId, accountId, legacyPlayerName, cancellationToken) == viewer
            ? page : null;
    }

    private async Task<L12PlayerReplayPage?> ReadProjectedReplayPageAsync(string matchId, int viewer,
        TournamentReplaySeat? seat, string? cursor, int limit, CancellationToken cancellationToken, bool alignCheckpoints)
    {
        var after = DecodeReplayCursor(matchId, cursor);
        var take = Math.Clamp(limit, 1, MaximumReplayPageCommands);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var originalSummary = await ReadReplaySummaryAsync(connection, matchId, cancellationToken);
        if (originalSummary is null) return null;
        var summary = SanitizePlayerReplaySummary(originalSummary);
        if (seat != null) summary = summary with { RoomCode = "", Player0 = seat.NameA, Player1 = seat.NameB,
            FinalHash = null, Error = null };
        var storageVersion = await ReadStorageVersionAsync(connection, matchId, cancellationToken);
        var items = new List<L12RecordedCommand>(take);
        long pageBytes = 2; // Exact wire items array: brackets, commas, and projected objects only.
        var hasMore = false;
        bool Accept(L12RecordedCommand raw)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var projected = seat == null ? ProjectPlayerReplayCommand(raw, viewer) : TournamentFrame(raw, seat);
            // Stream to the existing bounded counter instead of retaining a second
            // large wire buffer. An oversized continuation belongs to the next page.
            using var counter = new ReplayInputSizer(matchId, MaximumReplayPageBytes);
            try { JsonSerializer.Serialize(counter, projected, PlayerReplayWireJson); }
            catch (L12ReplayPayloadTooLargeException) when (items.Count > 0)
            {
                hasMore = true;
                return false;
            }
            var candidateBytes = pageBytes + counter.Length + (items.Count == 0 ? 0 : 1);
            // Reserve the actual public envelope with the longest possible cursor for this row.
            var envelope = new L12PlayerReplayPage(summary, [], EncodeReplayCursor(matchId, raw.Sequence),
                take, candidateBytes, summary.CommandCount, viewer);
            var envelopeBytes = JsonSerializer.SerializeToUtf8Bytes(envelope, PlayerReplayWireJson).LongLength - 2;
            if (candidateBytes + envelopeBytes > MaximumReplayPageBytes)
            {
                if (items.Count == 0) throw PlayerReplayInputTooLarge(matchId);
                hasMore = true;
                return false;
            }
            items.Add(projected);
            pageBytes = candidateBytes;
            return true;
        }

        // Fetch one sequence of lookahead, never raw-size pre-cut a player's public page.
        var bounds = connection.CreateCommand();
        bounds.CommandText = """
            SELECT sequence FROM match_events WHERE match_id=$match AND sequence>$after
            ORDER BY sequence LIMIT $take;
            """;
        bounds.Parameters.AddWithValue("$match", matchId);
        bounds.Parameters.AddWithValue("$after", after);
        bounds.Parameters.AddWithValue("$take", take + 1);
        var sequences = new List<long>(take + 1);
        await using (var rows = await bounds.ExecuteReaderAsync(cancellationToken))
            while (await rows.ReadAsync(cancellationToken)) sequences.Add(rows.GetInt64(0));
        if (sequences.Count > take) hasMore = true;
        if (sequences.Count > 0)
        {
            var last = sequences[Math.Min(take, sequences.Count) - 1];
            if (storageVersion >= JournalStorageVersion)
            {
                last = await ReplayBoundaryAsync(connection, matchId, sequences, Math.Min(take, sequences.Count),
                    alignCheckpoints && hasMore, cancellationToken);
                await ReconstructJournalCommandsAsync(connection, matchId, last, after, cancellationToken,
                    Accept, MaximumReplayPageBytes);
            }
            else
            {
                var rowsCommand = connection.CreateCommand();
                rowsCommand.CommandText = """
                    SELECT sequence,received_utc,player_index,command_json,accepted,error,revision,state_hash,state_json,
                        length(CAST(command_json AS BLOB))+length(CAST(state_json AS BLOB))
                        +length(CAST(state_hash AS BLOB))+length(CAST(received_utc AS BLOB))
                        +COALESCE(length(CAST(error AS BLOB)),0)
                    FROM match_events WHERE match_id=$match AND sequence>$after AND sequence<=$last ORDER BY sequence;
                    """;
                rowsCommand.Parameters.AddWithValue("$match", matchId);
                rowsCommand.Parameters.AddWithValue("$after", after);
                rowsCommand.Parameters.AddWithValue("$last", last);
                await using var rows = await rowsCommand.ExecuteReaderAsync(cancellationToken);
                while (await rows.ReadAsync(cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (rows.GetInt64(9) > MaximumReplayPageBytes) throw PlayerReplayInputTooLarge(matchId);
                    using var command = JsonDocument.Parse(rows.GetString(3));
                    using var state = JsonDocument.Parse(rows.GetString(8));
                    if (!Accept(new L12RecordedCommand(rows.GetInt64(0), rows.GetString(1), rows.GetInt32(2),
                            command.RootElement.Clone(), rows.GetInt32(4) == 1,
                            rows.IsDBNull(5) ? null : rows.GetString(5), rows.GetInt64(6), rows.GetString(7),
                            state.RootElement.Clone()))) break;
                }
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new L12PlayerReplayPage(summary, items,
            hasMore && items.Count > 0 ? EncodeReplayCursor(matchId, items[^1].Sequence) : null,
            take, pageBytes, summary.CommandCount, viewer);
    }

    private static L12ReplayPayloadTooLargeException PlayerReplayInputTooLarge(string matchId)
        => new(matchId, 0, 0, MaximumReplayPageCommands, MaximumReplayPageBytes);

    private static string BuildAdminMatchWhere(L12AdminMatchQuery query, bool includeCursor,
        out Dictionary<string, object> parameters)
    {
        parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        var requestedMode = query.ModeId?.Trim().ToLowerInvariant();
        var clauses = new List<string>
        {
            requestedMode == "sandbox" ? "m.mode_id='sandbox'" : "m.mode_id <> 'sandbox'",
        };
        if (!string.IsNullOrWhiteSpace(requestedMode) && requestedMode != "sandbox")
        {
            clauses.Add("m.mode_id=$mode");
            parameters["$mode"] = requestedMode;
        }
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            switch (query.Status.Trim().ToLowerInvariant())
            {
                case "ongoing": clauses.Add("m.ended_utc IS NULL"); break;
                case "completed":
                    clauses.Add($"m.ended_utc IS NOT NULL AND m.error IS NULL AND (m.mode_id='sandbox' OR m.winner IN (0,1) OR {AdminDrawPredicate})");
                    break;
                case "invalid":
                    clauses.Add($"m.ended_utc IS NOT NULL AND (m.error IS NOT NULL OR (m.mode_id<>'sandbox' AND m.winner IS NULL AND NOT {AdminDrawPredicate}))");
                    break;
                default: throw new ArgumentException("对局状态筛选无效", nameof(query));
            }
        }
        if (!string.IsNullOrWhiteSpace(query.AccountId))
        {
            clauses.Add("EXISTS(SELECT 1 FROM match_participants pa WHERE pa.match_id=m.match_id AND pa.account_id=$account)");
            parameters["$account"] = query.AccountId.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.Player))
        {
            clauses.Add("EXISTS(SELECT 1 FROM match_participants pp WHERE pp.match_id=m.match_id AND (pp.account_id LIKE $player ESCAPE '\\' OR pp.display_name LIKE $player ESCAPE '\\'))");
            parameters["$player"] = $"%{EscapeLike(query.Player.Trim())}%";
        }
        if (!string.IsNullOrWhiteSpace(query.MasterId))
        {
            clauses.Add("EXISTS(SELECT 1 FROM match_participants pm WHERE pm.match_id=m.match_id AND pm.master_id=$master)");
            parameters["$master"] = query.MasterId.Trim();
        }
        if (query.Winner is { } winner)
        {
            if (winner is < 0 or > 1) throw new ArgumentException("胜者序号筛选无效", nameof(query));
            clauses.Add("m.winner=$winner");
            parameters["$winner"] = winner;
        }
        if (query.FromUtc is { } from)
        {
            clauses.Add("m.started_utc >= $from");
            parameters["$from"] = from.ToUniversalTime().ToString("O");
        }
        if (query.ToUtc is { } to)
        {
            clauses.Add("m.started_utc < $to");
            parameters["$to"] = to.ToUniversalTime().ToString("O");
        }
        if (!string.IsNullOrWhiteSpace(query.RulesVersion))
        {
            clauses.Add("m.rules_version=$rulesVersion");
            parameters["$rulesVersion"] = query.RulesVersion.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.SeasonId))
        {
            clauses.Add("m.season_id=$seasonId");
            parameters["$seasonId"] = query.SeasonId.Trim();
        }
        if (query.RequireDecisiveResult) clauses.Add("m.winner IN (0,1)");
        if (query.RequireAnalyticsEligible)
        {
            clauses.Add("m.mode_id='ranked' AND m.analytics_version>=2");
            clauses.Add("m.effect_version IS NOT NULL AND trim(m.effect_version)<>'' AND lower(trim(m.effect_version))<>'unknown'");
        }
        if (!string.IsNullOrWhiteSpace(query.EffectVersion))
        {
            clauses.Add(BalanceEnvironments.Condition(query.EffectVersion.Trim(), parameters));
        }
        if (!string.IsNullOrWhiteSpace(query.OpponentMasterId))
        {
            // Both seats must exist, including when filtering for a mirror.
            var seat = string.IsNullOrWhiteSpace(query.MasterId) ? "" : "AND own.master_id=$master";
            clauses.Add($"""
                EXISTS(SELECT 1 FROM match_participants own
                    JOIN match_participants rival ON rival.match_id=own.match_id AND rival.player_index<>own.player_index
                    WHERE own.match_id=m.match_id {seat} AND rival.master_id=$opponent)
                """);
            parameters["$opponent"] = query.OpponentMasterId.Trim();
        }
        if (!string.IsNullOrWhiteSpace(query.FactKind) && string.IsNullOrWhiteSpace(query.CardId))
            throw new ArgumentException("检索行为需要指定卡牌编号", nameof(query));
        if (!string.IsNullOrWhiteSpace(query.CardId))
        {
            // Hidden hands and decks must not be inferable by querying ongoing games.
            clauses.Add("m.ended_utc IS NOT NULL AND m.mode_id <> 'sandbox'");
            var ownerClauses = new List<string> { "owner.match_id=m.match_id" };
            if (!string.IsNullOrWhiteSpace(query.MasterId)) ownerClauses.Add("owner.master_id=$master");
            if (!string.IsNullOrWhiteSpace(query.OpponentMasterId)) ownerClauses.Add("opponent.master_id=$opponent");
            if (!string.IsNullOrWhiteSpace(query.AccountId)) ownerClauses.Add("owner.account_id=$account");
            if (!string.IsNullOrWhiteSpace(query.CardOwnerMasterId))
            {
                ownerClauses.Add("owner.master_id=$cardOwnerMaster");
                parameters["$cardOwnerMaster"] = query.CardOwnerMasterId.Trim();
            }
            if (!string.IsNullOrWhiteSpace(query.CardOwnerOpponentMasterId))
            {
                ownerClauses.Add("opponent.master_id=$cardOwnerOpponentMaster");
                parameters["$cardOwnerOpponentMaster"] = query.CardOwnerOpponentMasterId.Trim();
            }
            if (!string.IsNullOrWhiteSpace(query.CardOwnerInitiative))
            {
                var initiative = query.CardOwnerInitiative.Trim().ToLowerInvariant();
                if (initiative is not ("first" or "second"))
                    throw new ArgumentException("先后手筛选必须是 first 或 second", nameof(query));
                ownerClauses.Add(initiative == "first"
                    ? "m.first_player=owner.player_index"
                    : "m.first_player IS NOT NULL AND m.first_player<>owner.player_index");
            }
            var kind = query.FactKind?.Trim().ToLowerInvariant();
            if (kind is null or "" or "deck-included")
            {
                ownerClauses.Add("""
                    owner.deck_snapshot_coverage='exact' AND EXISTS(
                        SELECT 1 FROM match_deck_cards dc WHERE dc.match_id=owner.match_id
                          AND dc.player_index=owner.player_index AND dc.card_id=$card)
                    """);
            }
            else
            {
                // Match the exact-only durable counters produced by CompactCardFacts.
                var column = kind switch
                {
                    "draw" => "drawn", "play" => "played", "activate" => "activated_sample",
                    "resolve" => "resolved_sample", "negate" => "negated_sample", "fizzle" => "fizzled_sample",
                    _ => throw new ArgumentException("卡牌行为筛选无效", nameof(query)),
                };
                ownerClauses.Add($"""
                    (EXISTS(SELECT 1 FROM match_card_fact_summaries sf WHERE sf.match_id=owner.match_id
                        AND sf.player_index=owner.player_index AND sf.card_id=$card AND sf.{column}=1)
                     OR (NOT EXISTS(SELECT 1 FROM match_card_fact_compactions cf WHERE cf.match_id=owner.match_id)
                         AND EXISTS(SELECT 1 FROM match_card_facts f WHERE f.match_id=owner.match_id
                            AND f.player_index=owner.player_index AND f.card_id=$card
                            AND f.kind=$factKind AND f.coverage='exact')))
                    """);
                parameters["$factKind"] = kind;
            }
            clauses.Add($"""
                EXISTS(SELECT 1 FROM match_participants owner
                    JOIN match_participants opponent ON opponent.match_id=owner.match_id
                        AND opponent.player_index<>owner.player_index
                    WHERE {string.Join(" AND ", ownerClauses)})
                """);
            parameters["$card"] = query.CardId.Trim();
        }
        if (includeCursor && !string.IsNullOrWhiteSpace(query.Cursor))
        {
            var cursor = DecodeCursor(query.Cursor);
            clauses.Add("(m.started_utc < $cursorUtc OR (m.started_utc=$cursorUtc AND m.match_id < $cursorId))");
            parameters["$cursorUtc"] = cursor.StartedUtc;
            parameters["$cursorId"] = cursor.MatchId;
        }
        return string.Join(" AND ", clauses);
    }

    private static void AddParameters(SqliteCommand command, IReadOnlyDictionary<string, object> parameters)
    {
        foreach (var parameter in parameters)
            command.Parameters.AddWithValue(parameter.Key, parameter.Value);
    }

    private static L12AdminMatchSummary ReadAdminMatchSummary(SqliteDataReader reader)
    {
        var startedUtc = reader.GetString(2);
        var endedUtc = reader.IsDBNull(3) ? null : reader.GetString(3);
        var winner = reader.IsDBNull(4) ? (int?)null : reader.GetInt32(4);
        var error = reader.IsDBNull(5) ? null : reader.GetString(5);
        var mode = reader.GetString(1);
        var draw = ReadLong(reader, 15) == 1;
        var status = endedUtc is null ? "ongoing"
            : error is not null || winner is null && mode != "sandbox" && !draw
                ? "invalid" : "completed";
        var hideDeck = endedUtc is null && mode != "sandbox";
        var players = new[]
        {
            new L12AdminMatchPlayer(0, reader.IsDBNull(7) ? null : reader.GetString(7), reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9), hideDeck || reader.IsDBNull(10) ? null : reader.GetString(10),
                MatchResult(status, winner, 0)),
            new L12AdminMatchPlayer(1, reader.IsDBNull(11) ? null : reader.GetString(11), reader.GetString(12),
                reader.IsDBNull(13) ? null : reader.GetString(13), hideDeck || reader.IsDBNull(14) ? null : reader.GetString(14),
                MatchResult(status, winner, 1)),
        };
        int? finalRound = null;
        var reason = mode == "ranked" && endedUtc is not null && reader.FieldCount > 16
            ? VerifiedOutcome(reader, 16, out finalRound) : null;
        return new L12AdminMatchSummary(reader.GetString(0), reader.GetString(1), status, players,
            startedUtc, endedUtc, DurationSeconds(startedUtc, endedUtc), reader.GetInt32(6), error,
            finalRound, reason);
    }

    private static string MatchResult(string status, int? winner, int playerIndex)
        => status switch
        {
            "ongoing" => "ongoing",
            "invalid" => "invalid",
            _ when winner == playerIndex => "win",
            _ when winner is 0 or 1 => "loss",
            _ => "draw",
        };

    private static int? DurationSeconds(string startedUtc, string? endedUtc)
        => endedUtc is not null
           && DateTimeOffset.TryParse(startedUtc, out var started)
           && DateTimeOffset.TryParse(endedUtc, out var ended)
            ? Math.Max(0, (int)Math.Round((ended - started).TotalSeconds))
            : null;

    private static async Task<IReadOnlyList<L12MatchParticipantDetail>> ReadParticipantDetailsAsync(
        SqliteConnection connection, string matchId, L12AdminMatchSummary summary, bool includePrivate,
        SqliteTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        var cards = new Dictionary<int, List<L12DeckCardSnapshot>>();
        if (includePrivate)
        {
            var deckCommand = connection.CreateCommand();
            deckCommand.Transaction = transaction;
            deckCommand.CommandText = """
                SELECT player_index,card_id,quantity,section FROM match_deck_cards
                WHERE match_id=$match ORDER BY player_index,section,card_id;
                """;
            deckCommand.Parameters.AddWithValue("$match", matchId);
            await using var deckReader = await deckCommand.ExecuteReaderAsync(cancellationToken);
            while (await deckReader.ReadAsync(cancellationToken))
            {
                var playerIndex = deckReader.GetInt32(0);
                if (!cards.TryGetValue(playerIndex, out var list)) cards[playerIndex] = list = [];
                list.Add(new L12DeckCardSnapshot(deckReader.GetString(1), deckReader.GetInt32(2),
                    deckReader.GetString(3)));
            }
        }

        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT player_index,account_id,display_name,master_id,master_name,deck_name,deck_snapshot_coverage
            FROM match_participants WHERE match_id=$match ORDER BY player_index;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        var participants = new List<L12MatchParticipantDetail>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var playerIndex = reader.GetInt32(0);
            var player = summary.Players.Single(item => item.PlayerIndex == playerIndex);
            participants.Add(new L12MatchParticipantDetail(playerIndex,
                reader.IsDBNull(1) ? null : reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                includePrivate && !reader.IsDBNull(5) ? reader.GetString(5) : null,
                player.Result, includePrivate && cards.TryGetValue(playerIndex, out var deck) ? deck : [],
                reader.GetString(6)));
        }
        return participants;
    }

    private static async Task<IReadOnlyList<L12CardFactView>> ReadCardFactsAsync(
        SqliteConnection connection, string matchId, SqliteTransaction? transaction = null,
        CancellationToken cancellationToken = default)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT kind,command_sequence,revision,round,turn,phase,occurred_utc,player_index,account_id,
                   card_id,card_instance_id,related_card_id,related_instance_id,source_zone,destination_zone,
                   amount,coverage,metadata_json
            FROM match_card_facts WHERE match_id=$match ORDER BY command_sequence,id;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        var facts = new List<L12CardFactView>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            facts.Add(new L12CardFactView(reader.GetString(0), reader.GetInt64(1), reader.GetInt64(2),
                reader.GetInt32(3), reader.GetInt32(4), reader.GetString(5), reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetInt32(7), reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9), reader.IsDBNull(10) ? null : reader.GetString(10),
                reader.IsDBNull(11) ? null : reader.GetString(11), reader.IsDBNull(12) ? null : reader.GetString(12),
                reader.IsDBNull(13) ? null : reader.GetString(13), reader.IsDBNull(14) ? null : reader.GetString(14),
                reader.IsDBNull(15) ? null : reader.GetInt32(15), reader.GetString(16),
                ParseJsonElement(reader.GetString(17))));
        }
        return facts;
    }

    private static async Task<L12AnalyticsCoverage> ReadCoverageAsync(SqliteConnection connection,
        string? matchId = null, bool privateDuringActiveMatch = false,
        SqliteTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            SELECT
                SUM(CASE WHEN coverage='exact' THEN 1 ELSE 0 END),
                SUM(CASE WHEN coverage='inferred' THEN 1 ELSE 0 END),
                SUM(CASE WHEN coverage='partial' THEN 1 ELSE 0 END)
            FROM match_card_facts
            {(matchId is null ? string.Empty : "WHERE match_id=$match")};
            """;
        if (matchId is not null) command.Parameters.AddWithValue("$match", matchId);
        long exact = 0, inferred = 0, partial = 0;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                exact = reader.IsDBNull(0) ? 0 : reader.GetInt64(0);
                inferred = reader.IsDBNull(1) ? 0 : reader.GetInt64(1);
                partial = reader.IsDBNull(2) ? 0 : reader.GetInt64(2);
            }
        }
        var decks = connection.CreateCommand();
        decks.Transaction = transaction;
        decks.CommandText = $"""
            SELECT
                SUM(CASE WHEN deck_snapshot_coverage='exact' THEN 1 ELSE 0 END),
                SUM(CASE WHEN deck_snapshot_coverage<>'exact' THEN 1 ELSE 0 END)
            FROM match_participants
            {(matchId is null ? string.Empty : "WHERE match_id=$match")};
            """;
        if (matchId is not null) decks.Parameters.AddWithValue("$match", matchId);
        long exactDecks = 0, inferredDecks = 0;
        await using (var reader = await decks.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                exactDecks = reader.IsDBNull(0) ? 0 : reader.GetInt64(0);
                inferredDecks = reader.IsDBNull(1) ? 0 : reader.GetInt64(1);
            }
        }
        var metrics = new[]
        {
            new L12AnalyticsMetricCoverage("all-card-facts", "fact", exactDecks + inferredDecks,
                exact + inferred + partial, exact, inferred, partial),
        };
        return new L12AnalyticsCoverage(L12CardFactKinds.SchemaVersion, L12CardFactKinds.Supported,
            exact, inferred, partial, exactDecks, inferredDecks, privateDuringActiveMatch,
            metrics, AnalyticsLimitations);
    }

    private static L12AnalyticsCoverage EmptyCoverage(bool privateDuringActiveMatch)
        => new(L12CardFactKinds.SchemaVersion, L12CardFactKinds.Supported, 0, 0, 0, 0, 0,
            privateDuringActiveMatch, [], AnalyticsLimitations);

    private static JsonElement ParseJsonElement(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
        catch (JsonException) { return JsonSerializer.SerializeToElement(new { invalid = true }); }
    }

    private static string EncodeCursor(string startedUtc, string matchId)
        => Base64UrlEncode($"{startedUtc}\n{matchId}");

    private static (string StartedUtc, string MatchId) DecodeCursor(string cursor)
    {
        try
        {
            var decoded = Base64UrlDecode(cursor);
            var separator = decoded.IndexOf('\n');
            if (separator <= 0 || separator == decoded.Length - 1)
                throw new FormatException();
            return (decoded[..separator], decoded[(separator + 1)..]);
        }
        catch (Exception error) when (error is FormatException or ArgumentException)
        {
            throw new ArgumentException("分页游标无效", nameof(cursor));
        }
    }

    private static string Base64UrlEncode(string value)
        => Convert.ToBase64String(Encoding.UTF8.GetBytes(value)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Base64UrlDecode(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 += new string('=', (4 - base64.Length % 4) % 4);
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }

    private static string EscapeLike(string value)
        => value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
}
