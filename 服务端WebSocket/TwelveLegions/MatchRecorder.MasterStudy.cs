using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

internal sealed record L12StudyGroup(string Key, int Samples, int Wins, int Known, int Players, int Peak,
    double? PlayerRate, int Timed, double? AverageSeconds, int Plays, double? FirstPlayTurn,
    int FirstSamples, int FirstWins, int SecondSamples, int SecondWins, int RoundSamples, double? FirstPlayRound);
internal sealed record L12MasterStudy(string MasterId, string? Focus, string? Companion, int DeckCount,
    IReadOnlyList<L12PopularMasterDeck> Variants, L12StudyGroup All,
    IReadOnlyList<L12StudyGroup> Opponents, IReadOnlyList<L12StudyGroup> Tiers,
    IReadOnlyList<L12StudyGroup> Versions, IReadOnlyList<L12StudyGroup> Days,
    IReadOnlyList<L12StudyGroup> Combinations);

public sealed partial class L12PlatformStore
{
    // Join historical tiers by the same match and account. Never substitute a current profile.
    internal Dictionary<(string, string), string> StudyTiers(HashSet<(string, string)> requested,
        CancellationToken token)
    {
        Dictionary<(string, string), string> result = [];
        if (requested.Count == 0) return result;
        lock (_gate)
        {
            foreach (var row in _data.RankedSettlements)
            {
                token.ThrowIfCancellationRequested();
                var key = (row.MatchId, row.AccountId);
                if (!requested.Contains(key)) continue;
                var label = row.Placement ? "定级中" : row.TierBefore;
                if (!string.IsNullOrWhiteSpace(label) && !result.TryAdd(key, label)) result[key] = "未知";
            }
        }
        return result;
    }
}

public sealed partial class MatchRecorder
{
    private sealed record StudySeat(string Match, string Account, string OpponentGroup, string Version,
        string Day, int Initiative, bool Won, double? Seconds, bool Focus, bool Pair, int? FirstTurn, int? FirstRound);

    internal Task<L12MasterStudy> ReadMasterStudyAsync(L12CardAnalyticsQuery query, string? focus,
        string? pair, L12PlatformStore? platform, CancellationToken token, CardAnalyticsRequestTiming timing)
    {
        if (string.IsNullOrWhiteSpace(query.MasterId)) throw new ArgumentException("请选择一位主宰");
        if ((focus is null) != (pair is null) || focus is { Length: > 100 } || pair is { Length: > 100 }
            || (focus != null && (string.IsNullOrWhiteSpace(focus) || string.IsNullOrWhiteSpace(pair)
                || string.Equals(focus, pair, StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("请选择两张不同的卡牌");
        return ReadStudyProjectionAsync("master-study:" + pair, query, token, timing,
            (db, tx, scope, _) =>
            {
                var seats = ReadStudySeats(db, tx, focus, pair);
                if (seats.Count > 10000)
                    throw new ArgumentException("此主宰超过 10,000 份样本，请缩短时段或限定对方主宰");
                var requested = seats.Where(s => s.Account.Length > 0).Select(s => (s.Match, s.Account)).ToHashSet();
                var tiers = platform?.StudyTiers(requested, token) ?? [];
                L12StudyGroup[] Groups(Func<StudySeat, string> dimension)
                    => seats.GroupBy(dimension).OrderBy(g => g.Key, StringComparer.Ordinal)
                        .Select(g => Summarize(g.Key, g.ToArray())).ToArray();
                var (variants, count) = ReadVariants(db, tx, scope);
                var versions = Groups(s => s.Version);
                var days = Groups(s => s.Day);
                if (versions.Length > 100 || days.Length > 366)
                    throw new ArgumentException("跨越的日期或版本过多，请缩小观察范围");
                return new L12MasterStudy(scope.MasterId!, focus, pair, count, variants, Summarize("全部", seats),
                    Groups(s => s.OpponentGroup), Groups(s => tiers.GetValueOrDefault((s.Match, s.Account), "未知")),
                    versions, days, focus is null ? [] : Groups(s => (s.Focus, s.Pair) switch
                    {
                        (true, true) => "AB", (true, false) => "A", (false, true) => "B", _ => "none",
                    }));
            }, focus);
    }

    private static L12StudyGroup Summarize(string key, IReadOnlyList<StudySeat> seats)
    {
        var known = seats.Where(s => s.Account.Length > 0).GroupBy(s => s.Account, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Count: g.Count(), Rate: g.Average(s => s.Won ? 1d : 0d))).ToArray();
        return new(key, seats.Count, seats.Count(s => s.Won), known.Sum(p => p.Count), known.Length,
            known.Length == 0 ? 0 : known.Max(p => p.Count), known.Length == 0 ? null : known.Average(p => p.Rate),
            seats.Count(s => s.Seconds.HasValue), seats.Average(s => s.Seconds),
            seats.Count(s => s.FirstTurn.HasValue), seats.Average(s => s.FirstTurn),
            seats.Count(s => s.Initiative == 1), seats.Count(s => s.Initiative == 1 && s.Won),
            seats.Count(s => s.Initiative == 2), seats.Count(s => s.Initiative == 2 && s.Won),
            seats.Count(s => s.FirstRound.HasValue), seats.Average(s => s.FirstRound));
    }

    private static List<StudySeat> ReadStudySeats(SqliteConnection db, SqliteTransaction tx, string? focus, string? pair)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        var cards = focus == null ? "0,0,NULL,NULL" : """
            EXISTS(SELECT 1 FROM match_deck_cards d WHERE d.match_id=e.match_id AND d.player_index=e.player_index AND d.card_id=$focus),
            EXISTS(SELECT 1 FROM match_deck_cards d WHERE d.match_id=e.match_id AND d.player_index=e.player_index AND d.card_id=$pair),
            (SELECT f.first_play_turn FROM temp.l12_analytics_fact_stats f
             WHERE f.card_id=$focus AND f.match_id=e.match_id AND f.player_index=e.player_index AND f.played=1),
            (SELECT raw.round FROM match_card_facts raw
              WHERE raw.match_id=e.match_id AND raw.player_index=e.player_index AND raw.card_id=$focus
              AND raw.kind='play' AND raw.coverage='exact'
              AND NOT EXISTS(SELECT 1 FROM match_card_fact_compactions c WHERE c.match_id=e.match_id)
              AND EXISTS(SELECT 1 FROM temp.l12_analytics_fact_stats f WHERE f.match_id=e.match_id
                  AND f.player_index=e.player_index AND f.card_id=$focus AND f.played=1)
              ORDER BY raw.command_sequence,raw.id LIMIT 1)
            """;
        cmd.CommandText = $"""
            SELECT e.match_id,COALESCE(trim(e.account_id),''),
              CASE WHEN nullif(trim(e.opponent_master_id),'') IS NULL THEN '未知'
                   WHEN e.opponent_master_id=e.master_id THEN '镜像' ELSE '非镜像' END,
              e.effect_version || ' · ' || coalesce(nullif(e.season_id,''),'未知赛季') || ' · ' || coalesce(nullif(e.rules_version,''),'未知规则'),substr(e.started_utc,1,10),
              CASE WHEN e.first_player=e.player_index THEN 1 WHEN e.first_player IN (0,1) THEN 2 ELSE 0 END,
              e.winner=e.player_index,(julianday(m.ended_utc)-julianday(m.started_utc))*86400,
              {cards}
            FROM temp.l12_analytics_eligible e JOIN matches m ON m.match_id=e.match_id LIMIT 10001;
            """;
        if (focus != null)
        {
            cmd.Parameters.AddWithValue("$focus", focus);
            cmd.Parameters.AddWithValue("$pair", pair!);
        }
        List<StudySeat> seats = [];
        using var rows = cmd.ExecuteReader();
        while (rows.Read()) seats.Add(new(rows.GetString(0), rows.GetString(1), rows.GetString(2),
            rows.GetString(3), rows.GetString(4), rows.GetInt32(5), rows.GetBoolean(6),
            rows.IsDBNull(7) || rows.GetDouble(7) < 0 ? null : rows.GetDouble(7),
            rows.GetBoolean(8), rows.GetBoolean(9), rows.IsDBNull(10) ? null : rows.GetInt32(10),
            rows.IsDBNull(11) ? null : rows.GetInt32(11)));
        return seats;
    }

    private static (List<L12PopularMasterDeck>, int) ReadVariants(SqliteConnection db, SqliteTransaction tx, L12CardAnalyticsQuery scope)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        var order = scope.Direction == "asc" ? "ASC" : "DESC";
        var metric = scope.Sort == "win-rate"
            ? "CASE WHEN COUNT(*) >= $minimum THEN 1.0*SUM(winner=player_index)/COUNT(*) END"
            : "COUNT(*)";
        if (scope.Sort == "win-rate") cmd.Parameters.AddWithValue("$minimum", Math.Max(30,scope.MinimumSampleSize));
        cmd.CommandText = $"""
            WITH ordered AS (
                SELECT e.match_id,e.player_index,e.winner,d.section,d.card_id,d.quantity
                FROM temp.l12_analytics_eligible e JOIN match_deck_cards d
                  ON e.match_id=d.match_id AND e.player_index=d.player_index
                ORDER BY e.match_id,e.player_index,d.section,d.card_id),
            decks AS (
                SELECT match_id,player_index,winner,group_concat(section||':'||card_id||'x'||quantity,'|') sig
                FROM ordered GROUP BY match_id,player_index,winner)
            SELECT sig,COUNT(*),SUM(winner=player_index),COUNT(*) OVER()
            FROM decks GROUP BY sig ORDER BY ({metric}) IS NULL,{metric} {order},sig LIMIT 10 OFFSET $offset;
            """;
        cmd.Parameters.AddWithValue("$offset", (scope.Page - 1) * 10);
        List<L12PopularMasterDeck> result = [];
        int count = 0;
        using var rows = cmd.ExecuteReader();
        while (rows.Read())
        {
            count = rows.GetInt32(3);
            var signature = rows.GetString(0);
            var n = rows.GetInt64(1);
            var wins = rows.GetInt64(2);
            result.Add(new(signature, n, wins, Rate(wins, n), ParseDeckSignature(signature)));
        }
        if (count == 0 && scope.Page > 1) throw new ArgumentException("构筑页已变化，请重新查询");
        return (result, count);
    }
}
