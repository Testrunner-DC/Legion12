using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // Summaries keep the first name seen for each master. Preserve the reverse
    // ix_matches_admin_status tie order even when the planner uses seat indexes.
    internal const string StatisticsSummaryOrder =
        " ORDER BY m.ended_utc DESC, m.started_utc ASC, m.match_id ASC";

    internal const string PlayerStatisticsSelect = """
        SELECT m.mode_id,m.winner,m.first_player,m.ended_utc,
               CASE WHEN m.account_0=$account OR (m.account_0 IS NULL AND m.player_0=$player) THEN 0 ELSE 1 END AS player_index,
               COALESCE(p.master_id,''),COALESCE(p.master_name,''),
               CASE WHEN p.account_id=$account AND
                 ((p.player_index=0 AND m.account_0=$account) OR (p.player_index=1 AND m.account_1=$account))
                 THEN p.deck_name END
        FROM matches m
        LEFT JOIN match_participants p ON p.match_id=m.match_id
          AND p.player_index=CASE WHEN m.account_0=$account OR (m.account_0 IS NULL AND m.player_0=$player) THEN 0 ELSE 1 END
        WHERE m.ended_utc IS NOT NULL AND COALESCE(m.error,'')='' AND COALESCE(m.mode_id,'legacy')<>'sandbox'
          AND (m.account_0=$account OR m.account_1=$account
               OR (m.account_0 IS NULL AND m.player_0=$player)
               OR (m.account_1 IS NULL AND m.player_1=$player))
        """;

    internal Task<L12PlayerStatisticsView> ReadPlayerStatisticsAsync(
        L12PlayerStatisticsQuery query, CancellationToken cancellationToken) =>
        PlayerStatisticsAsync(query.AccountId, query.LegacyPlayerName, query.Scope.ExcludedMatches,
            query.Scope.ExcludedAccounts, query.Range, query.Scope.Season, cancellationToken);

    public async Task<L12PlayerStatisticsView> PlayerStatisticsAsync(string accountId, string legacyPlayerName,
        IReadOnlyCollection<string>? excludedMatchIds = null,
        IReadOnlyCollection<string>? excludedAccountIds = null,
        string range = "all",
        L12SeasonConfig? currentSeason = null,
        CancellationToken cancellationToken = default)
    {
        var window = L12StatisticsWindow.ForPlayer(range, currentSeason, _utcNow().ToUniversalTime());
        var (_, fromUtc, untilUtc, seasonId) = window;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var command = connection.CreateCommand();
        var exclusions = string.Empty;
        if (excludedMatchIds is { Count: > 0 })
        {
            exclusions += "\n  AND NOT EXISTS(SELECT 1 FROM json_each($excludedMatches) excluded WHERE excluded.value=m.match_id)";
            command.Parameters.AddWithValue("$excludedMatches", System.Text.Json.JsonSerializer.Serialize(
                excludedMatchIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal)));
        }
        if (excludedAccountIds is { Count: > 0 })
        {
            exclusions += "\n  AND NOT EXISTS(SELECT 1 FROM json_each($excludedAccounts) excluded "
                + "WHERE excluded.value=m.account_0 OR excluded.value=m.account_1)";
            command.Parameters.AddWithValue("$excludedAccounts", System.Text.Json.JsonSerializer.Serialize(
                excludedAccountIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal)));
        }
        if (fromUtc.HasValue)
        {
            exclusions += "\n  AND julianday(m.ended_utc)>=julianday($fromUtc)";
            command.Parameters.AddWithValue("$fromUtc", fromUtc.Value.ToString("O"));
        }
        if (untilUtc.HasValue)
        {
            exclusions += "\n  AND julianday(m.ended_utc)<=julianday($untilUtc)";
            command.Parameters.AddWithValue("$untilUtc", untilUtc.Value.ToString("O"));
        }
        if (!string.IsNullOrWhiteSpace(seasonId))
        {
            exclusions += "\n  AND m.season_id=$seasonId";
            command.Parameters.AddWithValue("$seasonId", seasonId);
        }
        command.CommandText = PlayerStatisticsSelect + exclusions + StatisticsSummaryOrder;
        command.Parameters.AddWithValue("$account", accountId);
        command.Parameters.AddWithValue("$player", legacyPlayerName);
        var summary = new L12StatisticsSummary();
        var decks = new Dictionary<(string Name, string MasterId), (string MasterName, L12StatTotals Totals)>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var result = ReadStatOutcome(reader);
            var masterId = reader.GetString(5);
            var masterName = summary.Add(result, summary.NeedsTimestamp ? reader.GetString(3) : null,
                masterId, reader.GetString(6));
            // Personal names must never come from a legacy username match or a friend's record.
            if (masterName is null || reader.IsDBNull(7) || string.IsNullOrWhiteSpace(reader.GetString(7))) continue;
            var key = (reader.GetString(7).Trim(), masterId);
            if (!decks.TryGetValue(key, out var deck))
            {
                deck = (masterName, new());
                decks.Add(key, deck);
            }
            deck.Totals.Add(result);
        }
        return summary.View(window, decks.Select(pair =>
                new L12PlayerDeckStatistics(pair.Key.Name, pair.Key.MasterId, pair.Value.MasterName,
                    pair.Value.Totals.Overall, pair.Value.Totals.Ranked))
            .OrderByDescending(item => item.Overall.Games).ThenBy(item => item.Name, StringComparer.Ordinal).ToArray());
    }

    // Both explicit projections use (mode, winner, first, ended, seat, master id, master name).
    private static L12StatOutcome ReadStatOutcome(SqliteDataReader reader) =>
        new(reader.GetInt32(4), reader.IsDBNull(1) ? null : reader.GetInt32(1),
            reader.IsDBNull(2) ? null : reader.GetInt32(2),
            string.Equals(reader.GetString(0), "ranked", StringComparison.OrdinalIgnoreCase));
}
