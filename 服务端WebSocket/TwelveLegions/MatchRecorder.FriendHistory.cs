using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    internal async Task<L12FriendHistoryView> ReadFriendHistoryAsync(L12FriendHistoryQuery target,
        string range, CancellationToken cancellationToken)
    {
        var window = L12StatisticsWindow.ForFriend(range, target.Scope.Season, _utcNow().ToUniversalTime());
        var from = window.FromUtc;
        var until = window.UntilUtc!.Value;
        var seasonId = window.SeasonId;
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        // Both queries use one read snapshot. Neither reads a replay, journal, deck or command payload.
        using var transaction = connection.BeginTransaction(deferred: true);
        SqliteCommand Query(string projection, string joins, string suffix)
        {
            var query = connection.CreateCommand();
            query.Transaction = transaction;
            query.CommandText = $"""
                SELECT {projection} FROM matches m {joins}
                WHERE m.ended_utc IS NOT NULL AND COALESCE(m.error,'')=''
                  AND COALESCE(m.mode_id,'legacy')<>'sandbox'
                  AND (m.account_0=$account OR m.account_1=$account)
                  AND julianday(m.ended_utc)<=julianday($until)
                  AND NOT EXISTS(SELECT 1 FROM json_each($excludedMatches) e WHERE e.value=m.match_id)
                  AND NOT EXISTS(SELECT 1 FROM json_each($excludedAccounts) e WHERE e.value=m.account_0 OR e.value=m.account_1)
                """ + (from.HasValue ? " AND julianday(m.ended_utc)>=julianday($from)" : "")
                + (seasonId is not null ? " AND m.season_id=$season" : "") + suffix;
            query.Parameters.AddWithValue("$account", target.TargetId);
            query.Parameters.AddWithValue("$until", until.ToString("O"));
            query.Parameters.AddWithValue("$excludedMatches", System.Text.Json.JsonSerializer.Serialize(target.Scope.ExcludedMatches));
            query.Parameters.AddWithValue("$excludedAccounts", System.Text.Json.JsonSerializer.Serialize(target.Scope.ExcludedAccounts));
            if (from.HasValue) query.Parameters.AddWithValue("$from", from.Value.ToString("O"));
            if (seasonId is not null) query.Parameters.AddWithValue("$season", seasonId);
            return query;
        }
        var ownIndex = "CASE WHEN m.account_0=$account THEN 0 ELSE 1 END";
        var summary = new L12StatisticsSummary();
        using (var query = Query($"m.mode_id,m.winner,m.first_player,m.ended_utc,{ownIndex},COALESCE(p.master_id,''),COALESCE(p.master_name,'')",
            $"LEFT JOIN match_participants p ON p.match_id=m.match_id AND p.player_index={ownIndex}", " ORDER BY m.ended_utc DESC"))
        {
            await using var reader = await query.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                summary.Add(ReadStatOutcome(reader), summary.NeedsTimestamp ? reader.GetString(3) : null,
                    reader.GetString(5), reader.GetString(6));
            }
        }
        var recent = new List<L12FriendHistoryMatch>(10);
        using (var query = Query($"m.started_utc,m.ended_utc,CASE WHEN m.account_0=$account THEN m.player_1 ELSE m.player_0 END,COALESCE(p.master_name,''),COALESCE(o.master_name,''),m.mode_id,m.winner,{ownIndex}",
            $"LEFT JOIN match_participants p ON p.match_id=m.match_id AND p.player_index={ownIndex} LEFT JOIN match_participants o ON o.match_id=m.match_id AND o.player_index=1-({ownIndex})",
            " ORDER BY m.ended_utc DESC,m.match_id DESC LIMIT 10"))
        {
            await using var reader = await query.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var winner = reader.IsDBNull(6) ? (int?)null : reader.GetInt32(6);
                recent.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                    reader.GetString(4), reader.GetString(5), winner == reader.GetInt32(7) ? "win" : winner is 0 or 1 ? "loss" : "draw"));
            }
        }
        transaction.Commit();
        var stats = summary.View(window);
        return new(target.TargetId, target.TargetName, stats, recent);
    }
}
