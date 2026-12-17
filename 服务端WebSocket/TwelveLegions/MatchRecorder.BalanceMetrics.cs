using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    private sealed record BalanceDay(string Day, long Matches, long FirstSamples, long FirstWins);
    private sealed record BalanceFacts(long Exact, long Inferred, long Partial);
    private sealed record BalanceQuality(long Inclusions, long HandKnown, long HandUnknown, long NotStarted,
        int BothCount, int StrongCount, long Peak, BalanceFacts Draw, BalanceFacts Play,
        BalanceFacts Activation, BalanceFacts Settlement);

    private static BalanceQuality ReadBalanceQuality(SqliteConnection db, SqliteTransaction tx, BalanceCard[] cards)
    {
        // The same temp projection already resolves live facts vs compacted summaries.
        // Count each card type once per seat, even below the list threshold. Fact counts
        // are observations, never denominators or evidence that an action did not occur.
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"""
            SELECT COUNT(*),
                   COUNT(*) FILTER (WHERE {InHandSql} OR ({NeverInHandSql})),
                   COUNT(*) FILTER (WHERE e.hand_stage='interrupted'),
                   SUM(f.draw_exact), SUM(f.draw_inferred), SUM(f.draw_partial),
                   SUM(f.play_exact), SUM(f.play_inferred), SUM(f.play_partial),
                   SUM(f.activation_exact), SUM(f.activation_inferred), SUM(f.activation_partial),
                   SUM(f.settlement_exact), SUM(f.settlement_inferred), SUM(f.settlement_partial),
                   (SELECT COALESCE(MAX(n),0) FROM (
                       SELECT COUNT(*) n FROM temp.l12_analytics_eligible
                       WHERE NULLIF(trim(account_id),'') IS NOT NULL GROUP BY lower(trim(account_id))))
            FROM temp.l12_analytics_inclusions i
            JOIN temp.l12_analytics_eligible e ON e.match_id=i.match_id AND e.player_index=i.player_index
            LEFT JOIN temp.l12_analytics_fact_stats f ON f.card_id=i.card_id
                 AND f.match_id=i.match_id AND f.player_index=i.player_index;
            """;
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) throw new InvalidDataException("缺少平衡分析覆盖汇总");
        BalanceFacts Facts(int start) =>
            new(ReadLong(reader,start), ReadLong(reader,start+1), ReadLong(reader,start+2));
        var total = reader.GetInt64(0);
        var known = reader.GetInt64(1);
        var notStarted = reader.GetInt64(2);
        return new(total, known, total-known-notStarted, notStarted,
            cards.Count(c => c.InHandWinRateDelta.HasValue && c.Delta.HasValue),
            cards.Count(c => c.Priority == 2), reader.GetInt64(15),
            Facts(3), Facts(6), Facts(9), Facts(12));
    }

    private static List<BalanceDay>? ReadBalanceDays(SqliteConnection db, SqliteTransaction tx)
    {
        // Stored instants are UTC. Truncate subsecond precision before SQLite's date
        // conversion so 15:59:59.9999999 does not round up into the next Beijing day.
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT date(substr(started_utc,1,19),'+8 hours') day, COUNT(DISTINCT match_id),
                   COUNT(*) FILTER (WHERE first_player=player_index),
                   COUNT(*) FILTER (WHERE first_player=player_index AND winner=player_index)
            FROM temp.l12_analytics_eligible GROUP BY day ORDER BY day LIMIT 32;
            """;
        using var rows = cmd.ExecuteReader();
        List<BalanceDay> days = [];
        while (rows.Read())
        {
            // Never show a truncated trend as the whole selected range.
            if (rows.IsDBNull(0) || days.Count == 31) return null;
            days.Add(new(rows.GetString(0), rows.GetInt64(1), rows.GetInt64(2), rows.GetInt64(3)));
        }
        return days;
    }
}
