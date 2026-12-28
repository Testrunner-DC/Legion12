using Microsoft.Data.Sqlite;
using System.Diagnostics;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // Detailed facts are short-lived diagnostic material. Ranked analytic matches are compacted
    // before pruning, so long-term reports continue to use the durable per-match summaries.
    internal static readonly TimeSpan DetailedCardFactRetention = TimeSpan.FromDays(7);
    internal static readonly TimeSpan NonAnalyticCardFactRetention = TimeSpan.FromDays(3);
    private readonly SemaphoreSlim _cardFactMaintenanceGate = new(1, 1);
    private long _nextCardFactMaintenanceUtcTicks = DateTimeOffset.MinValue.UtcDateTime.Ticks;
    internal sealed record CardFactMaintenanceSnapshot(DateTimeOffset CheckedAt, int Compacted,
        int Pruned, int Batches, DateTimeOffset? OldestPendingEndedAt, bool BudgetReached);
    internal CardFactMaintenanceSnapshot? LastCardFactMaintenance { get; private set; }

    private static async Task InitializeAnalyticsCompactionSchemaAsync(SqliteConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            CREATE INDEX IF NOT EXISTS ix_matches_cleanup_ended ON matches(ended_utc,match_id)
                WHERE ended_utc IS NOT NULL;
            CREATE TABLE IF NOT EXISTS match_card_fact_summaries (
                match_id TEXT NOT NULL,
                player_index INTEGER NOT NULL,
                card_id TEXT NOT NULL,
                drawn INTEGER NOT NULL,
                played INTEGER NOT NULL,
                activated_sample INTEGER NOT NULL,
                settled_sample INTEGER NOT NULL,
                resolved_sample INTEGER NOT NULL,
                negated_sample INTEGER NOT NULL,
                fizzled_sample INTEGER NOT NULL,
                observed_sample INTEGER NOT NULL,
                first_draw_turn INTEGER,
                first_play_turn INTEGER,
                activated INTEGER NOT NULL,
                resolved INTEGER NOT NULL,
                negated INTEGER NOT NULL,
                fizzled INTEGER NOT NULL,
                exact_facts INTEGER NOT NULL,
                inferred_facts INTEGER NOT NULL,
                partial_facts INTEGER NOT NULL,
                draw_exact INTEGER NOT NULL,
                draw_inferred INTEGER NOT NULL,
                draw_partial INTEGER NOT NULL,
                play_exact INTEGER NOT NULL,
                play_inferred INTEGER NOT NULL,
                play_partial INTEGER NOT NULL,
                activation_exact INTEGER NOT NULL,
                activation_inferred INTEGER NOT NULL,
                activation_partial INTEGER NOT NULL,
                settlement_exact INTEGER NOT NULL,
                settlement_inferred INTEGER NOT NULL,
                settlement_partial INTEGER NOT NULL,
                PRIMARY KEY(match_id,player_index,card_id),
                FOREIGN KEY(match_id) REFERENCES matches(match_id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS ix_match_card_fact_summaries_card
                ON match_card_fact_summaries(card_id,match_id,player_index);
            CREATE TABLE IF NOT EXISTS match_card_fact_compactions (
                match_id TEXT PRIMARY KEY,
                summary_schema_version INTEGER NOT NULL,
                source_fact_count INTEGER NOT NULL,
                source_fact_max_id INTEGER NOT NULL,
                compacted_utc TEXT NOT NULL,
                details_pruned_utc TEXT,
                FOREIGN KEY(match_id) REFERENCES matches(match_id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS ix_match_card_fact_compactions_prune
                ON match_card_fact_compactions(details_pruned_utc,compacted_utc,match_id);
            """;
        await command.ExecuteNonQueryAsync();
        await EnsureColumnAsync(connection, "match_card_fact_compactions", "hand_summary_json", "TEXT");
    }

    private const string SummaryColumns = """
                match_id,player_index,card_id,drawn,played,activated_sample,settled_sample,
                resolved_sample,negated_sample,fizzled_sample,observed_sample,first_draw_turn,
                first_play_turn,activated,resolved,negated,fizzled,exact_facts,inferred_facts,
                partial_facts,draw_exact,draw_inferred,draw_partial,play_exact,play_inferred,
                play_partial,activation_exact,activation_inferred,activation_partial,
                settlement_exact,settlement_inferred,settlement_partial
                """;
    private const string SummarySelect = """
            SELECT f.match_id,f.player_index,f.card_id,
                   MAX(CASE WHEN f.kind='draw' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   MAX(CASE WHEN f.kind='play' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   MAX(CASE WHEN f.kind='activate' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   MAX(CASE WHEN f.kind IN ('resolve','negate','fizzle') AND f.coverage='exact' THEN 1 ELSE 0 END),
                   MAX(CASE WHEN f.kind='resolve' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   MAX(CASE WHEN f.kind='negate' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   MAX(CASE WHEN f.kind='fizzle' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   MAX(CASE WHEN f.kind IN ('draw','play','activate','resolve','negate','fizzle') THEN 1 ELSE 0 END),
                   MIN(CASE WHEN f.kind='draw' AND f.coverage='exact' THEN f.turn END),
                   MIN(CASE WHEN f.kind='play' AND f.coverage='exact' THEN f.turn END),
                   SUM(CASE WHEN f.kind='activate' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='resolve' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='negate' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='fizzle' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.coverage='exact' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.coverage='inferred' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.coverage='partial' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='draw' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='draw' AND f.coverage='inferred' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='draw' AND f.coverage='partial' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='play' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='play' AND f.coverage='inferred' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='play' AND f.coverage='partial' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='activate' AND f.coverage='exact' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='activate' AND f.coverage='inferred' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind='activate' AND f.coverage='partial' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind IN ('resolve','negate','fizzle') AND f.coverage='exact' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind IN ('resolve','negate','fizzle') AND f.coverage='inferred' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN f.kind IN ('resolve','negate','fizzle') AND f.coverage='partial' THEN 1 ELSE 0 END)
            FROM match_card_facts f
            JOIN match_deck_cards d
              ON d.match_id=f.match_id AND d.player_index=f.player_index AND d.card_id=f.card_id
            JOIN matches m ON m.match_id=f.match_id
            WHERE f.match_id=$match AND f.player_index IS NOT NULL AND f.card_id IS NOT NULL
              AND f.kind<>'deck-included'
              AND m.mode_id='ranked' AND m.analytics_version>=2
              AND m.effect_version IS NOT NULL AND trim(m.effect_version)<>''
              AND lower(trim(m.effect_version))<>'unknown'
              AND m.ended_utc IS NOT NULL AND m.error IS NULL
              AND m.winner IN (0,1)
            GROUP BY f.match_id,f.player_index,f.card_id
            """;

    // Recompute from immutable facts under the deleting transaction. Verify both
    // directions so an absent card, an extra card or an altered counter stops deletion.
    private static async Task<bool> SummaryMatchesAsync(SqliteConnection db, SqliteTransaction tx,
        string matchId, CancellationToken token)
    {
        using var check = db.CreateCommand();
        check.Transaction = tx;
        check.CommandText = $"""
            WITH expected({SummaryColumns}) AS ({SummarySelect}),
                 stored AS (SELECT {SummaryColumns} FROM match_card_fact_summaries WHERE match_id=$match)
            SELECT EXISTS(SELECT 1 FROM match_card_fact_compactions
                          WHERE match_id=$match AND summary_schema_version=1 AND details_pruned_utc IS NULL
                            AND source_fact_count=(SELECT COUNT(*) FROM match_card_facts WHERE match_id=$match)
                            AND source_fact_max_id=(SELECT MAX(id) FROM match_card_facts WHERE match_id=$match))
               AND NOT EXISTS(SELECT * FROM expected EXCEPT SELECT * FROM stored)
               AND NOT EXISTS(SELECT * FROM stored EXCEPT SELECT * FROM expected);
            """;
        check.Parameters.AddWithValue("$match", matchId);
        return Convert.ToInt64(await check.ExecuteScalarAsync(token)) == 1;
    }

    private static async Task CompactCardFactsForMatchAsync(SqliteConnection connection,
        SqliteTransaction transaction, string matchId, string compactedUtc, L12GameEngine? engine = null)
    {
        var clear = connection.CreateCommand();
        clear.Transaction = transaction;
        clear.CommandText = "DELETE FROM match_card_fact_summaries WHERE match_id=$match;";
        clear.Parameters.AddWithValue("$match", matchId);
        await clear.ExecuteNonQueryAsync();

        var summarize = connection.CreateCommand();
        summarize.Transaction = transaction;
        summarize.CommandText = $"INSERT INTO match_card_fact_summaries({SummaryColumns}) {SummarySelect}";
        summarize.Parameters.AddWithValue("$match", matchId);
        await summarize.ExecuteNonQueryAsync();

        var mark = connection.CreateCommand();
        mark.Transaction = transaction;
        mark.CommandText = """
            INSERT INTO match_card_fact_compactions(
                match_id,summary_schema_version,source_fact_count,source_fact_max_id,compacted_utc,hand_summary_json)
            SELECT m.match_id,1,
                   (SELECT COUNT(*) FROM match_card_facts f WHERE f.match_id=m.match_id),
                   (SELECT COALESCE(MAX(f.id),0) FROM match_card_facts f WHERE f.match_id=m.match_id),
                   $utc,$handSummary
            FROM matches m
            WHERE m.match_id=$match
              AND m.mode_id='ranked' AND m.analytics_version>=2
              AND m.effect_version IS NOT NULL AND trim(m.effect_version)<>''
              AND lower(trim(m.effect_version))<>'unknown'
              AND m.ended_utc IS NOT NULL AND m.error IS NULL
              AND m.winner IN (0,1)
            ON CONFLICT(match_id) DO UPDATE SET
                summary_schema_version=excluded.summary_schema_version,
                source_fact_count=excluded.source_fact_count,
                source_fact_max_id=excluded.source_fact_max_id,
                compacted_utc=excluded.compacted_utc,
                hand_summary_json=COALESCE(match_card_fact_compactions.hand_summary_json,excluded.hand_summary_json),
                details_pruned_utc=NULL;
            """;
        mark.Parameters.AddWithValue("$match", matchId);
        mark.Parameters.AddWithValue("$utc", compactedUtc);
        var handSummary = engine is null ? null : await BuildHandSummaryAsync(connection, transaction, engine);
        mark.Parameters.AddWithValue("$handSummary", (object?)handSummary ?? DBNull.Value);
        await mark.ExecuteNonQueryAsync();
    }

    private static async Task<bool> HasCardFactCompactionAsync(SqliteConnection connection,
        SqliteTransaction transaction, string matchId)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM match_card_fact_compactions WHERE match_id=$match;";
        command.Parameters.AddWithValue("$match", matchId);
        return Convert.ToInt64(await command.ExecuteScalarAsync()) == 1;
    }

    internal async Task<int> CompactCompletedCardFactsBatchAsync(int limit = 100,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenWriteConnectionAsync(cancellationToken);
        var select = connection.CreateCommand();
        select.CommandText = """
            SELECT m.match_id
            FROM matches m
            WHERE m.mode_id='ranked' AND m.analytics_version>=2
              AND m.effect_version IS NOT NULL AND trim(m.effect_version)<>''
              AND lower(trim(m.effect_version))<>'unknown'
              AND m.ended_utc IS NOT NULL AND m.error IS NULL
              AND m.winner IN (0,1)
              AND NOT EXISTS(SELECT 1 FROM match_card_fact_compactions c WHERE c.match_id=m.match_id)
            ORDER BY m.ended_utc,m.match_id
            LIMIT $limit;
            """;
        select.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 500));
        var matchIds = new List<string>();
        await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken)) matchIds.Add(reader.GetString(0));

        var compacted = 0;
        foreach (var matchId in matchIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DeferStorageForGameplay()) break;
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            await CompactCardFactsForMatchAsync(connection, transaction, matchId,
                _utcNow().ToUniversalTime().ToString("O"));
            await transaction.CommitAsync(cancellationToken);
            compacted++;
        }
        return compacted;
    }

    internal Task<int> PruneCompactedCardFactDetailsAsync(DateTimeOffset? utcNow = null,
        int limit = 100, CancellationToken cancellationToken = default)
        => PrunePageAsync(new FactCursor(), utcNow, limit, cancellationToken);

    private sealed class FactCursor
    {
        internal string Ended = "", Id = "";
        internal int Read, Blocked;
    }

    private async Task<int> PrunePageAsync(FactCursor cursor, DateTimeOffset? utcNow,
        int limit, CancellationToken cancellationToken)
    {
        var now = (utcNow ?? _utcNow()).ToUniversalTime();
        var analyticCutoff = now.Subtract(DetailedCardFactRetention).ToString("O");
        var nonAnalyticCutoff = now.Subtract(NonAnalyticCardFactRetention).ToString("O");
        await using var connection = await OpenWriteConnectionAsync(cancellationToken);
        var select = connection.CreateCommand();
        select.CommandText = """
            WITH candidates AS (
                SELECT m.match_id,m.ended_utc,
                       CASE WHEN m.mode_id='ranked' AND m.analytics_version>=2
                              AND m.effect_version IS NOT NULL AND trim(m.effect_version)<>''
                              AND lower(trim(m.effect_version))<>'unknown'
                              AND m.error IS NULL AND m.winner IN (0,1)
                            THEN 1 ELSE 0 END AS requires_summary
                FROM matches m
                WHERE m.mode_id IN ('casual','friendly','ranked') AND m.ended_utc IS NOT NULL
                  AND m.ended_utc<$nonAnalyticCutoff
                  AND (m.mode_id<>'ranked' OR m.ended_utc<$analyticCutoff)
                  AND (m.ended_utc,m.match_id)>($after,$afterId)
                  AND NOT EXISTS (SELECT 1 FROM match_card_fact_compactions done
                                  WHERE done.match_id=m.match_id AND done.details_pruned_utc IS NOT NULL)
                  AND EXISTS(SELECT 1 FROM match_card_facts f WHERE f.match_id=m.match_id)
            )
            SELECT candidate.match_id,candidate.requires_summary,candidate.ended_utc
            FROM candidates candidate
            WHERE (candidate.requires_summary=0 AND candidate.ended_utc<$nonAnalyticCutoff)
               OR (candidate.requires_summary=1 AND candidate.ended_utc<$analyticCutoff
                   AND EXISTS(
                       SELECT 1 FROM match_card_fact_compactions compacted
                       WHERE compacted.match_id=candidate.match_id
                         AND compacted.details_pruned_utc IS NULL))
            ORDER BY candidate.ended_utc,candidate.match_id
            LIMIT $limit;
            """;
        select.Parameters.AddWithValue("$analyticCutoff", analyticCutoff);
        select.Parameters.AddWithValue("$nonAnalyticCutoff", nonAnalyticCutoff);
        select.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 500));
        select.Parameters.AddWithValue("$after", cursor.Ended);
        select.Parameters.AddWithValue("$afterId", cursor.Id);
        var candidates = new List<(string MatchId, bool RequiresSummary, string Ended)>();
        await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
                candidates.Add((reader.GetString(0), reader.GetInt32(1) == 1, reader.GetString(2)));
        cursor.Read = candidates.Count;

        var pruned = 0;
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DeferStorageForGameplay()) break;
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
            cursor.Ended = candidate.Ended;
            cursor.Id = candidate.MatchId;
            if (candidate.RequiresSummary && !await SummaryMatchesAsync(connection, transaction,
                    candidate.MatchId, cancellationToken))
            {
                cursor.Blocked++;
                if (cursor.Blocked == 1)
                    L12Log.Warn("matchrecorder-storagemaintenance", "Card summary mismatch; detail retained");
                continue;
            }
            var delete = connection.CreateCommand();
            delete.Transaction = transaction;
            delete.CommandText = """
                DELETE FROM match_card_facts WHERE match_id=$match AND EXISTS(
                    SELECT 1 FROM matches m WHERE m.match_id=$match
                      AND m.mode_id IN ('casual','friendly','ranked') AND m.ended_utc IS NOT NULL
                      AND (m.mode_id<>'ranked' OR m.ended_utc<$analyticCutoff)
                      AND NOT EXISTS (SELECT 1 FROM ranked_recovery_quarantine r WHERE r.match_id=m.match_id)
                      AND NOT EXISTS (SELECT 1 FROM ranked_settlement_outbox o WHERE o.match_id=m.match_id AND o.status<>'applied')
                      AND NOT EXISTS (SELECT 1 FROM ranked_match_runtime r WHERE r.match_id=m.match_id
                          AND (r.status<>'completed' OR NOT EXISTS(SELECT 1 FROM ranked_settlement_outbox o WHERE o.match_id=m.match_id)))
                      AND CASE WHEN m.mode_id='ranked' AND m.analytics_version>=2
                              AND m.effect_version IS NOT NULL AND trim(m.effect_version)<>''
                              AND lower(trim(m.effect_version))<>'unknown'
                              AND m.error IS NULL AND m.winner IN (0,1)
                            THEN 1 ELSE 0 END=$requiresSummary
                      AND (($requiresSummary=0 AND m.ended_utc<$nonAnalyticCutoff)
                           OR ($requiresSummary=1 AND m.ended_utc<$analyticCutoff AND EXISTS(
                               SELECT 1 FROM match_card_fact_compactions c
                               WHERE c.match_id=m.match_id AND c.details_pruned_utc IS NULL))));
                """;
            delete.Parameters.AddWithValue("$match", candidate.MatchId);
            delete.Parameters.AddWithValue("$requiresSummary", candidate.RequiresSummary ? 1 : 0);
            delete.Parameters.AddWithValue("$nonAnalyticCutoff", nonAnalyticCutoff);
            delete.Parameters.AddWithValue("$analyticCutoff", analyticCutoff);
            if (await delete.ExecuteNonQueryAsync(cancellationToken) == 0)
            {
                await transaction.CommitAsync(cancellationToken);
                continue;
            }
            var mark = connection.CreateCommand();
            mark.Transaction = transaction;
            mark.CommandText = """
                UPDATE match_card_fact_compactions SET details_pruned_utc=$utc
                WHERE match_id=$match AND details_pruned_utc IS NULL;
                """;
            mark.Parameters.AddWithValue("$utc", now.ToString("O"));
            mark.Parameters.AddWithValue("$match", candidate.MatchId);
            var marked = await mark.ExecuteNonQueryAsync(cancellationToken);
            if (candidate.RequiresSummary && marked != 1)
                throw new InvalidOperationException("单卡事实清理标记冲突");
            await transaction.CommitAsync(cancellationToken);
            pruned++;
        }
        return pruned;
    }

    internal async Task<(int Compacted, int Pruned)> RunCardFactStorageMaintenanceIfDueAsync(
        DateTimeOffset? utcNow = null, CancellationToken cancellationToken = default,
        TimeSpan? timeBudget = null, int maxBatches = 20)
    {
        var now = (utcNow ?? _utcNow()).ToUniversalTime();
        if (now.UtcDateTime.Ticks < Volatile.Read(ref _nextCardFactMaintenanceUtcTicks))
            return (0, 0);

        await _cardFactMaintenanceGate.WaitAsync(cancellationToken);
        try
        {
            if (now.UtcDateTime.Ticks < Volatile.Read(ref _nextCardFactMaintenanceUtcTicks))
                return (0, 0);
            // 每场独立事务；预算只决定是否开启下一小批，不中断已经开始的事务。
            // 因而这是调度软预算，不是单条 SQLite 查询或 WAL 的硬上限。
            var budget = timeBudget ?? TimeSpan.FromSeconds(2);
            if (budget < TimeSpan.Zero || budget > TimeSpan.FromSeconds(5))
                throw new ArgumentOutOfRangeException(nameof(timeBudget));
            maxBatches = Math.Clamp(maxBatches, 1, 20);
            var timer = Stopwatch.StartNew();
            var compacted = 0;
            var pruned = 0;
            var batches = 0;
            var cursor = new FactCursor();
            var backlogLikely = false;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (DeferStorageForGameplay()) return (compacted, pruned);
                var compactedBatch = await CompactCompletedCardFactsBatchAsync(25, cancellationToken);
                compacted += compactedBatch;
                if (DeferStorageForGameplay()) return (compacted, pruned);
                var prunedBatch = await PrunePageAsync(cursor, now, 25, cancellationToken);
                pruned += prunedBatch;
                if (DeferStorageForGameplay()) return (compacted, pruned);
                batches++;
                backlogLikely = compactedBatch == 25 || cursor.Read == 25;
                if (!backlogLikely) break;
            } while (batches < maxBatches && timer.Elapsed < budget);

            var oldestPending = await ReadOldestPendingCardFactMaintenanceAsync(now, cancellationToken);
            var budgetReached = backlogLikely && (batches == maxBatches || timer.Elapsed >= budget);
            LastCardFactMaintenance = new(now, compacted, pruned, batches, oldestPending, budgetReached);
            if (_inStorageWindow && budgetReached) RequestStorageContinuation();
            if (cursor.Blocked != 0) _storageMismatch = true;
            Volatile.Write(ref _nextCardFactMaintenanceUtcTicks,
                (_inStorageWindow && budgetReached ? now.AddMinutes(1) : NextStorageCleanupUtc(now)).UtcDateTime.Ticks);
            L12Log.Info("matchrecorder-cardanalyticsstorage", $"Card fact maintenance: compacted={compacted};pruned={pruned};batches={batches};"
                + $"oldestPendingEndedUtc={oldestPending?.ToString("O") ?? "none"};budgetReached={budgetReached}");
            return (compacted, pruned);
        }
        finally
        {
            _cardFactMaintenanceGate.Release();
        }
    }

    private async Task<DateTimeOffset?> ReadOldestPendingCardFactMaintenanceAsync(
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var connection = await OpenWriteConnectionAsync(cancellationToken);
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.ended_utc FROM matches m
            WHERE m.mode_id IN ('casual','friendly','ranked') AND m.ended_utc IS NOT NULL
              AND CASE WHEN m.mode_id='ranked' AND m.analytics_version>=2
                        AND m.effect_version IS NOT NULL AND trim(m.effect_version)<>''
                        AND lower(trim(m.effect_version))<>'unknown'
                        AND m.error IS NULL AND m.winner IN (0,1)
                THEN (NOT EXISTS(SELECT 1 FROM match_card_fact_compactions c WHERE c.match_id=m.match_id)
                      OR (m.ended_utc<$analyticCutoff
                          AND EXISTS(SELECT 1 FROM match_card_facts f WHERE f.match_id=m.match_id)))
                ELSE ((m.mode_id<>'ranked' OR m.ended_utc<$analyticCutoff) AND m.ended_utc<$nonAnalyticCutoff
                      AND EXISTS(SELECT 1 FROM match_card_facts f WHERE f.match_id=m.match_id)) END
            ORDER BY m.ended_utc,m.match_id LIMIT 1;
            """;
        command.Parameters.AddWithValue("$analyticCutoff", now.Subtract(DetailedCardFactRetention).ToString("O"));
        command.Parameters.AddWithValue("$nonAnalyticCutoff", now.Subtract(NonAnalyticCardFactRetention).ToString("O"));
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is string utc ? DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture) : null;
    }
}
