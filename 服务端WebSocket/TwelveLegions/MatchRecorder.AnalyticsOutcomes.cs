using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    private static readonly string[] DecisiveReasons =
        ["normal", "surrender", "operation-timeout", "total-timeout", "disconnect-timeout", "other", "unknown"];

    private static string? NormalizeOutcomeExclusions(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.Length > 200) throw new ArgumentException("结束原因筛选过长");
        var keys = value.Split(',', StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal).ToArray();
        if (keys.Any(k => k != "interrupted" && !DecisiveReasons.Contains(k)))
            throw new ArgumentException("结束原因筛选无效");
        return string.Join(",", keys.Order(StringComparer.Ordinal));
    }

    // One row per visible match. Never deserialize checkpoints, commands or replay blobs.
    // A missing or unverified envelope is not evidence of a normal finish.
    private const string OutcomeFields = """
        m.match_id,m.winner,m.season_id,m.ended_utc,o.payload_json,o.payload_hash,
        EXISTS(SELECT 1 FROM match_disaster_captures c WHERE c.match_id=m.match_id
            AND c.capture_version=1 AND c.source='native' AND c.effect_version=m.effect_version
            AND c.setup_status='interrupted')
        OR (m.analytics_version=3 AND EXISTS(
            SELECT 1 FROM match_card_fact_compactions h WHERE h.match_id=m.match_id
            AND CASE WHEN json_valid(h.hand_summary_json) THEN
                json_extract(h.hand_summary_json,'$.v')=1
                AND json_extract(h.hand_summary_json,'$.stage')='interrupted' ELSE 0 END))
        """;
    private const string OutcomeJoin = """
        LEFT JOIN ranked_settlement_outbox o ON o.match_id=m.match_id AND o.status='applied'
        """;

    private static string VerifiedOutcome(SqliteDataReader row)
        => VerifiedOutcome(row, 0, out _);

    private static string VerifiedOutcome(SqliteDataReader row, int offset, out int? finalRound)
    {
        finalRound = null;
        if (row.IsDBNull(offset + 4) || row.IsDBNull(offset + 5) || row.IsDBNull(offset + 2) || row.IsDBNull(offset + 3)) return "unknown";
        var json = row.GetString(offset + 4);
        if (!string.Equals(PersistenceHash(json), row.GetString(offset + 5), StringComparison.Ordinal)) return "unknown";
        try
        {
            var result = JsonSerializer.Deserialize<L12RankedSettlementEnvelope>(json, RankedPersistenceJson);
            if (result is null) return "unknown";
            ValidateSettlement(result);
            var season = row.GetString(offset + 2);
            if (!string.Equals(result.MatchId, row.GetString(offset + 0), StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(season)
                || result.Version >= 2 && !string.Equals(result.SeasonId, season, StringComparison.OrdinalIgnoreCase)
                || result.Winner != (row.IsDBNull(offset + 1) ? (int?)null : row.GetInt32(offset + 1))
                || !DateTimeOffset.TryParse(row.GetString(offset + 3), out var ended) || ended != result.EndedAt)
                return "unknown";
            finalRound = result.FinalRound > 0 ? result.FinalRound : null;
            return result.ConclusionKind switch
            {
                var kind when L12GameEngine.IsRankedDrawConclusion(kind)
                    => result.Winner is null ? "draw" : "unknown",
                "both-operation-timeout" or "both-total-timeout" or "both-disconnect-timeout"
                    or "maintenance-invalidated" => result.Winner is null ? "invalid" : "unknown",
                "unknown" => "unknown",
                _ when result.Winner is null => "unknown",
                var kind when DecisiveReasons.Contains(kind) => kind,
                _ => "other",
            };
        }
        catch (Exception e) when (e is InvalidDataException or JsonException) { return "unknown"; }
    }

    private static bool OutcomeExcluded(string[] excluded, string reason, bool interrupted)
        => excluded.Contains(reason) || interrupted && excluded.Contains("interrupted");

    private static L12AnalyticsOutcomes ReadAndFilterOutcomes(SqliteConnection connection,
        SqliteTransaction transaction, L12CardAnalyticsQuery query, string visibleWhere,
        Dictionary<string, object> parameters, string? targetCardId, bool reuseInclusions)
    {
        var excluded = query.ExcludeOutcomes?.Split(',') ?? [];
        using var reject = connection.CreateCommand();
        reject.Transaction = transaction;
        if (excluded.Length != 0)
        {
            reject.CommandText = "CREATE TEMP TABLE l12_outcome_reject(match_id TEXT PRIMARY KEY) WITHOUT ROWID;";
            reject.ExecuteNonQuery();
            reject.CommandText = "INSERT INTO temp.l12_outcome_reject VALUES($id);";
            reject.Parameters.Add("$id", SqliteType.Text);
            reject.Prepare();
        }
        var reasons = DecisiveReasons.ToDictionary(k => k, _ => 0L);
        long visible = 0, draws = 0, invalid = 0, unfinished = 0, insufficient = 0;
        long eligible = 0, selected = 0, interrupted = 0, selectedInterrupted = 0;
        long before = 0, beforeWins = 0, after = 0, afterWins = 0;
        using var scan = connection.CreateCommand();
        scan.Transaction = transaction;
        // The environment uses distinct matches. Only the comparison uses seats carrying the
        // requested card, so a mirror contributes one match but can contribute two samples.
        var sampleTable = reuseInclusions ? "temp.l12_analytics_inclusions" : "temp.l12_analytics_eligible";
        var sample = targetCardId is null ? "" : reuseInclusions ? "AND e.card_id=$card" : """
            AND EXISTS(SELECT 1 FROM match_deck_cards d WHERE d.match_id=e.match_id
                       AND d.player_index=e.player_index AND d.card_id=$card)
            """;
        scan.CommandText = $"""
            SELECT {OutcomeFields},m.error IS NOT NULL,
                EXISTS(SELECT 1 FROM temp.l12_analytics_eligible e WHERE e.match_id=m.match_id),
                (SELECT COUNT(*) FROM {sampleTable} e WHERE e.match_id=m.match_id {sample}),
                (SELECT COUNT(*) FROM {sampleTable} e WHERE e.match_id=m.match_id
                    AND e.player_index=m.winner {sample})
            FROM matches m {OutcomeJoin}
            WHERE {visibleWhere};
            """;
        AddParameters(scan, parameters);
        if (targetCardId is not null) scan.Parameters.AddWithValue("$card", targetCardId);
        using (var rows = scan.ExecuteReader())
        {
            while (rows.Read())
            {
                visible++;
                if (rows.GetBoolean(7)) { invalid++; continue; }
                if (rows.IsDBNull(3)) { unfinished++; continue; }
                var reason = VerifiedOutcome(rows);
                if (reason == "draw") { draws++; continue; }
                if (reason == "invalid") { invalid++; continue; }
                if (!rows.GetBoolean(8)) { insufficient++; continue; }
                eligible++;
                reasons[reason]++;
                var setup = rows.GetBoolean(6);
                if (setup) interrupted++;
                var seats = rows.GetInt64(9);
                var wins = rows.GetInt64(10);
                before += seats;
                beforeWins += wins;
                if (OutcomeExcluded(excluded, reason, setup))
                {
                    reject.Parameters[0].Value = rows.GetString(0);
                    reject.ExecuteNonQuery();
                    continue;
                }
                selected++;
                if (setup) selectedInterrupted++;
                after += seats;
                afterWins += wins;
            }
        }
        if (excluded.Length != 0)
        {
            reject.Parameters.Clear();
            reject.CommandText = """
                DELETE FROM temp.l12_analytics_eligible WHERE match_id IN (SELECT match_id FROM temp.l12_outcome_reject);
                DROP TABLE temp.l12_outcome_reject;
                """;
            reject.ExecuteNonQuery();
        }
        return new(visible, draws, invalid, unfinished, insufficient, eligible, selected, interrupted,
            selectedInterrupted, reasons.AsReadOnly(), query.ExcludeOutcomes ?? "", before, beforeWins, after, afterWins);
    }

    private static List<string> RecentEligibleMatchIds(CardAnalyticsExecution execution,
        SqliteTransaction transaction, L12CardAnalyticsQuery query, string cardId)
    {
        var eligible = AnalyticsEligibleSelect(query, false, out var parameters, out _);
        var excluded = query.ExcludeOutcomes?.Split(',') ?? [];
        using var command = execution.Connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            SELECT {(excluded.Length == 0 ? "m.match_id" : OutcomeFields)}
            FROM matches m {(excluded.Length == 0 ? "" : OutcomeJoin)}
            -- Walk ix_matches_admin_started newest first. Stop only after the reader
            -- has accepted 20 outcomes. Keep the seat and its deck in the same EXISTS.
            WHERE m.mode_id='ranked'
              {(query.FromUtc is null ? "" : "AND m.started_utc >= $from")}
              {(query.ToUtc is null ? "" : "AND m.started_utc < $to")}
              AND EXISTS (
                SELECT 1 FROM ({eligible}) e
                JOIN match_deck_cards d ON d.match_id=e.match_id AND d.player_index=e.player_index
                WHERE e.match_id=m.match_id AND d.card_id=$card)
            ORDER BY m.started_utc DESC,m.match_id DESC;
            """;
        AddParameters(command, parameters);
        command.Parameters.AddWithValue("$card", cardId);
        using var rows = command.ExecuteReader();
        var ids = new List<string>(20);
        while (ids.Count < 20 && rows.Read())
        {
            execution.Check();
            if (excluded.Length == 0 || !OutcomeExcluded(excluded, VerifiedOutcome(rows), rows.GetBoolean(6)))
                ids.Add(rows.GetString(0));
        }
        return ids;
    }
}
