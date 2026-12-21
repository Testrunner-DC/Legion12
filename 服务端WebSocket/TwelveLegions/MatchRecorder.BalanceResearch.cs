using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // Neither account and match keys nor full deck signatures leave the grouping pass.
    private sealed record DesignSeat(string Match, string Player, string Master, string Opponent,
        bool Won, int Initiative, string Signature, double? Duration);
    private sealed record DesignCount(int N, int Wins);
    private sealed record DesignCard(string Id, int N, int Wins, int Copies);
    private sealed record DesignPair(string A, string B, DesignCount Both, DesignCount OnlyA,
        DesignCount OnlyB, DesignCount Neither, double Gap);
    private sealed record DesignTrend(string MasterId, long Samples, long NonMirror, long Wins);
    private sealed record DesignBaseline(L12EnvironmentSummary Environment, L12VersionScope VersionScope,
        L12AnalyticsOutcomes? Outcomes, List<DesignTrend> Masters, Dictionary<string,DesignCount> Popularity);

    private static DesignBaseline Baseline(SqliteConnection db, SqliteTransaction tx,
        L12CardAnalyticsQuery q, L12AnalyticsOutcomes? outcomes)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT master_id,COUNT(*),SUM(other),SUM(other AND winner=player_index) FROM
              (SELECT *,CASE WHEN NULLIF(trim(opponent_master_id),'') IS NOT NULL
               AND master_id<>opponent_master_id THEN 1 ELSE 0 END other FROM temp.l12_analytics_eligible)
            WHERE nullif(trim(master_id),'') IS NOT NULL GROUP BY master_id ORDER BY master_id;
            """;
        List<DesignTrend> rows = [];
        using (var reader = cmd.ExecuteReader())
            while (reader.Read()) rows.Add(new(reader.GetString(0),reader.GetInt64(1),reader.GetInt64(2),reader.GetInt64(3)));
        cmd.CommandText = """
            SELECT card_id,COUNT(*),SUM(won) FROM (SELECT e.match_id,e.player_index,d.card_id,
              MAX(e.winner=e.player_index) won
              FROM temp.l12_analytics_eligible e CROSS JOIN match_deck_cards d
              ON d.match_id=e.match_id AND d.player_index=e.player_index
              WHERE d.section='main' GROUP BY e.match_id,e.player_index,d.card_id)
            GROUP BY card_id;
            """;
        Dictionary<string,DesignCount> usage = [];
        using (var reader = cmd.ExecuteReader())
            while(reader.Read()) usage[reader.GetString(0)] = new(reader.GetInt32(1),reader.GetInt32(2));
        return new(ReadEnvironmentSummary(db,tx,q), ReadVersionScope(db,q,null,tx),outcomes,rows,usage);
    }

    private sealed record DesignBuild(string MasterId, DesignCount Score,
        IReadOnlyList<L12DeckCardSnapshot> Cards, int Players, double? Seconds, object[] Opponents);
    private sealed record DesignCombo(string MasterId, DesignPair Pair);
    private sealed record DesignHeat(string Id, int N, int Wins, int Masters, int? Previous, int? PreviousWins);

    private sealed record Research(object Overview, Dictionary<string,object> Masters,
        DesignBuild[] Decks, DesignHeat[] Cards, DesignCombo[] Combos, long Samples, long? OldSamples, int Minimum)
    {
        public object Read(string group, int page, string? sort, string? direction)
        {
            object PageOf<T>(T[] pool, Func<T, double?>? metric)
            {
                if (page < 1 || page > Math.Max(1,(pool.Length+9)/10)) throw new ArgumentException("观察页码无效");
                var rows = BalanceOrder(pool, metric, direction);
                return new { Total = pool.Length, Page = page, Items = rows.Skip((page-1)*10).Take(10).ToArray() };
            }

            if (group == "research") return Overview;
            if (group.StartsWith("source:",StringComparison.Ordinal) &&
                Masters.TryGetValue(group[7..],out var master)) return master;
            return group switch
            {
                "builds" => PageOf<DesignBuild>(Decks, sort switch
                {
                    "samples" => x => x.Score.N,
                    "win-rate" => x => (double)x.Score.Wins / x.Score.N,
                    "players" => x => x.Players,
                    "seconds" => x => x.Seconds,
                    _ => null
                }),
                "combinations" => PageOf<DesignCombo>(Combos, sort switch
                {
                    "gap" => x => x.Pair.Gap,
                    "samples" => x => x.Pair.Both.N,
                    "win-rate" => x => (double)x.Pair.Both.Wins / x.Pair.Both.N,
                    _ => null
                }),
                "card-trends" => PageOf<DesignHeat>(Cards, sort switch
                {
                    "samples" => x => x.N,
                    "win-rate" => x => (double)x.Wins / x.N,
                    "masters" => x => x.Masters,
                    "usage-change" => x => OldSamples > 0 && x.Previous >= Minimum
                        ? (double)x.N / Samples - (double?)x.Previous / OldSamples : null,
                    "win-change" => x => x.Previous >= Minimum
                        ? (double)x.Wins / x.N - (double?)x.PreviousWins / x.Previous : null,
                    _ => null
                }),
                _ => throw new ArgumentException("未知观察分组")
            };
        }
    }

    private async Task<Research> PrepareResearchAsync(L12CardAnalyticsQuery scope, L12PlatformStore platform,
        L12EnvironmentSummary expected,
        CancellationToken token)
    {
        var duration = scope.ToUtc - scope.FromUtc;
        DesignBaseline? before = null;
        if (duration?.TotalDays is 7 or 30 && scope.SeasonId is null)
            before = await ReadStudyProjectionAsync("balance-before",scope with
                { ToUtc=scope.FromUtc, FromUtc=scope.FromUtc-duration },token,new(),Baseline,scheduled:true);
        return await ReadStudyProjectionAsync("balance-evidence",scope,token,new(),(db,tx,q,outcomes) =>
        {
            var env = ReadEnvironmentSummary(db,tx,q);
            if (env != expected) throw CardAnalyticsUnavailableException.Changed();
            if (env.Samples > 40000) throw new ArgumentException("深度观察超过四万份，请缩短范围");
            using var cmd = db.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                WITH ordered AS (
                    SELECT e.match_id,e.player_index,d.section,d.card_id,d.quantity
                    FROM temp.l12_analytics_eligible e JOIN match_deck_cards d
                      ON e.match_id=d.match_id AND e.player_index=d.player_index
                    ORDER BY e.match_id,e.player_index,d.section,d.card_id),
                variants AS (
                    SELECT match_id,player_index,group_concat(section||':'||card_id||'x'||quantity,'|') signature
                    FROM ordered GROUP BY match_id,player_index)
                SELECT e.match_id,coalesce(e.account_id,''),coalesce(e.master_id,''),
                    coalesce(e.opponent_master_id,''),e.winner=e.player_index,
                    CASE WHEN e.first_player=e.player_index THEN 1 WHEN e.first_player IN(0,1) THEN 2 ELSE 0 END,
                    v.signature,(julianday(m.ended_utc)-julianday(m.started_utc))*86400
                FROM temp.l12_analytics_eligible e JOIN matches m ON m.match_id=e.match_id
                JOIN variants v ON e.match_id=v.match_id AND e.player_index=v.player_index;
                """;
            List<DesignSeat> seats = [];
            using(var rows = cmd.ExecuteReader())
                while(rows.Read()) seats.Add(new(rows.GetString(0),rows.GetString(1),rows.GetString(2),rows.GetString(3),
                    rows.GetBoolean(4),rows.GetInt32(5),rows.GetString(6),
                    rows.IsDBNull(7) || rows.GetDouble(7)<0 ? null : Math.Round(rows.GetDouble(7),1)));
            if (seats.Count != env.Samples) throw new InvalidDataException("构筑样本范围不一致");
            var tiers = platform.StudyTiers(seats.Where(s=>s.Player.Length>0).Select(s=>(s.Match,s.Player)).ToHashSet(),token);
            var zone = ReadTempo(db,tx,seats);
            return ResearchFromSeats(seats,tiers,before,zone,env,Math.Max(30,q.MinimumSampleSize),token);
        },scheduled:true);
    }

    private static object ReadTempo(SqliteConnection db, SqliteTransaction tx, List<DesignSeat> seats)
    {
        var games = seats.DistinctBy(s=>s.Match).ToArray();
        var seconds = games.Where(s=>s.Duration.HasValue).Select(s=>s.Duration!.Value).Order().ToArray();
        using var cmd = db.CreateCommand();
        cmd.Transaction=tx;
        cmd.CommandText = $"""
            SELECT {OutcomeFields} FROM (SELECT DISTINCT match_id FROM temp.l12_analytics_eligible) s
            JOIN matches m ON m.match_id=s.match_id {OutcomeJoin};
            """;
        List<int> rounds = [];
        var early = 0;
        var concessions = 0;
        var known = 0;
        using var rows=cmd.ExecuteReader();
        while(rows.Read())
        {
            var reason = VerifiedOutcome(rows,0,out var round);
            if (round.HasValue) rounds.Add(round.Value);
            if(reason!="surrender") continue;
            concessions++;
            if(round.HasValue) known++;
            if(round<=3) early++;
        }
        int n=seconds.Length;
        return new { Matches=games.Length,Timed=n,Median=n==0?(double?)null:(seconds[n/2]+seconds[(n-1)/2])/2,
            Short=seconds.Count(t=>t<300), Long=seconds.Count(t=>t>=1200),
            Mirrors=games.Count(s=>s.Master!="" && s.Master==s.Opponent),
            RoundSamples=rounds.Count, AverageRound=rounds.Count==0?(double?)null:rounds.Average(),
            Rounds=rounds.GroupBy(x=>Math.Min(x,20)).OrderBy(g=>g.Key).Select(g=>new{Round=g.Key,N=g.Count()}).ToArray(),
            Concessions=concessions, Known=known, Early=early };
    }

    private static DesignCount DesignTotals(IEnumerable<DesignSeat> seats)
    {
        int n=0,w=0;
        foreach(var seat in seats){ n++; if(seat.Won) w++; }
        return new(n,w);
    }

    internal static double? CombinationGap(int minimum, params (int N,int Wins)[] groups)
    {
        if (groups.Length!=4 || groups.Any(g=>g.N<minimum || g.N<=0 || g.Wins<0 || g.Wins>g.N)) return null;
        return (double)groups[0].Wins/groups[0].N - groups.Skip(1).Max(g=>(double)g.Wins/g.N);
    }

    private static List<DesignPair> FindPairs(DesignCount all, IReadOnlyList<DesignCard> cards,
        List<(string[] Ids,DesignCount Score)> variants, int minimum, CancellationToken token)
    {
        List<DesignPair> result = [];
        if(all.N<4*minimum) return result;
        var possible = cards.Where(c=>c.N>=2*minimum && all.N-c.N>=2*minimum).ToDictionary(c=>c.Id);
        Dictionary<(string A,string B),(int N,int W)> both = [];
        foreach(var v in variants)
        {
            token.ThrowIfCancellationRequested();
            var ids=v.Ids.Where(possible.ContainsKey).Order(StringComparer.Ordinal).ToArray();
            for(int i=0;i<ids.Length;i++)
            for(int j=i+1;j<ids.Length;j++)
            {
                var key = (ids[i],ids[j]);
                var prev = both.GetValueOrDefault(key);
                both[key]=(prev.N+v.Score.N,prev.W+v.Score.Wins);
            }
        }
        foreach(var ((a,b),(n,w)) in both)
        {
            var x=possible[a]; var y=possible[b];
            var left=(x.N-n,x.Wins-w); var right=(y.N-n,y.Wins-w);
            var neither=(all.N-x.N-y.N+n,all.Wins-x.Wins-y.Wins+w);
            if (CombinationGap(minimum,(n,w),left,right,neither) is not double gap || gap < .05) continue;
            result.Add(new(a,b,new(n,w),new(left.Item1,left.Item2),new(right.Item1,right.Item2),
                new(neither.Item1,neither.Item2),gap));
        }
        return result.OrderByDescending(x=>x.Gap).ThenByDescending(x=>x.Both.N).ThenBy(x=>x.A,StringComparer.Ordinal)
            .ThenBy(x=>x.B,StringComparer.Ordinal).ToList();
    }

    private static Research ResearchFromSeats(List<DesignSeat> seats, Dictionary<(string,string),string> tiers,
        DesignBaseline? before, object zone, L12EnvironmentSummary env, int minimum, CancellationToken token)
    {
        List<object> overview = [];
        Dictionary<string,object> details = [];
        List<(int N,DesignBuild Row)> decks = [];
        List<(double Gap,DesignCombo Row)> combos = [];
        Dictionary<string,List<DesignCard>> usage = [];
        var allBuilds = 0;
        var ranked = seats.Where(s=>!string.IsNullOrWhiteSpace(s.Master)).GroupBy(s=>s.Master)
            .OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal);
        foreach(var group in ranked)
        {
            token.ThrowIfCancellationRequested();
            var id = group.Key;
            var all = DesignTotals(group);
            var nonMirror = group.Where(s=>s.Opponent!="" && s.Opponent!=id).ToArray();
            var players = group.Where(s=>!string.IsNullOrWhiteSpace(s.Player))
                .GroupBy(s=>s.Player.Trim(),StringComparer.OrdinalIgnoreCase).Select(g=>DesignTotals(g)).ToArray();
            var opponents = nonMirror.GroupBy(s=>s.Opponent)
                .Select(g=>new { MasterId=g.Key, Score=DesignTotals(g), First=DesignTotals(g.Where(s=>s.Initiative==1)),
                    Second=DesignTotals(g.Where(s=>s.Initiative==2)) })
                .OrderByDescending(x=>x.Score.Wins).ThenByDescending(x=>x.Score.N).ThenBy(x=>x.MasterId,StringComparer.Ordinal).ToArray();
            var splits = group.GroupBy(s=>tiers.GetValueOrDefault((s.Match,s.Player),"未知"))
                .Select(g=>new { Label=g.Key, Score=DesignTotals(g) }).OrderByDescending(x=>x.Score.N).ToArray();
            List<(string[] Ids,DesignCount Score)> variants = [];
            Dictionary<string,DesignCard> totals = [];
            foreach(var variant in group.GroupBy(s=>s.Signature).OrderByDescending(g=>g.Count())
                .ThenBy(g=>g.Key,StringComparer.Ordinal))
            {
                token.ThrowIfCancellationRequested();
                var score = DesignTotals(variant);
                var list = ParseDeckSignature(variant.Key);
                var main = list.Where(c=>c.Section=="main").GroupBy(c=>c.CardId).ToArray();
                variants.Add((main.Select(c=>c.Key).ToArray(),score));
                foreach(var card in main)
                {
                    var key=card.Key;
                    var last=totals.GetValueOrDefault(key);
                    totals[key]=new(key,(last?.N??0)+score.N,(last?.Wins??0)+score.Wins,
                        (last?.Copies??0)+score.N*card.Sum(c=>c.Quantity));
                }
                if(score.N>=minimum)
                    decks.Add((score.N,new(id, score, list,
                        variant.Where(s=>s.Player!="").Select(s=>s.Player).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                        variant.Average(s=>s.Duration),
                        variant.Where(s=>s.Opponent!="" && s.Opponent!=id).GroupBy(s=>s.Opponent)
                            .OrderByDescending(g=>g.Count()).Take(5).Select(g=>new{MasterId=g.Key,Score=DesignTotals(g)}).ToArray())));
            }
            var cards=totals.Values.OrderByDescending(c=>c.N).ThenBy(c=>c.Id,StringComparer.Ordinal).ToArray();
            foreach(var card in cards)
            {
                if(!usage.TryGetValue(card.Id,out var sets)) usage[card.Id]=sets=[];
                sets.Add(card);
            }
            foreach(var pair in FindPairs(all,cards,variants,minimum,token))
                combos.Add((pair.Gap,new(id,pair)));
            var head=variants[0].Score;
            allBuilds+=variants.Count;
            var summary=new { MasterId=id, Score=all, NonMirror=DesignTotals(nonMirror),
                First=DesignTotals(group.Where(s=>s.Initiative==1)),Second=DesignTotals(group.Where(s=>s.Initiative==2)),
                PlayerRate=players.Select(x=>(double?)x.Wins/x.N).Average(),
                Peak=players.Select(x=>x.N).DefaultIfEmpty().Max(), Known=players.Sum(x=>x.N), Players=players.Length,
                Variants=variants.Count, Head=head, Rest=new DesignCount(all.N-head.N,all.Wins-head.Wins),
                Tied=variants.Count>1 && head.N==variants[1].Score.N,
                Seconds=group.Average(s=>s.Duration), Opponents=opponents.Length,
                Top=opponents.FirstOrDefault()?.MasterId, Contribution=opponents.FirstOrDefault()?.Score.Wins??0,
                Favored=opponents.Count(x=>x.Score.N>=minimum && x.Score.Wins>=x.Score.N*.55),
                Unfavored=opponents.Count(x=>x.Score.N>=minimum && x.Score.Wins<=x.Score.N*.45),
                Qualified=opponents.Count(x=>x.Score.N>=minimum) };
            overview.Add(summary);
            details[id]=new { MasterId=id, Opponents=opponents, Tiers=splits, Core=cards.Take(8).ToArray(),
                HeadCards=variants[0].Ids };
        }
        var trends = usage.Select(kv =>
        {
            var prior = before?.Popularity.GetValueOrDefault(kv.Key);
            return new DesignHeat(kv.Key, kv.Value.Sum(x=>x.N), kv.Value.Sum(x=>x.Wins),
                kv.Value.Count(x=>x.N>=minimum), before?.Environment.Samples > 0 ? prior?.N ?? 0 : null,
                prior?.Wins);
        }).Where(x=>x.N>=minimum).OrderByDescending(x=>x.N).ThenBy(x=>x.Id,StringComparer.Ordinal).ToArray();
        var builds=decks.OrderByDescending(x=>x.N).ToArray();
        return new Research(new { Tempo=zone, Before=before==null?null:new{before.Environment,before.VersionScope,
            before.Outcomes,before.Masters}, Masters=overview, Variants=allBuilds, Cards=usage.Count,
            TopFive=builds.Length>=5?builds.Take(5).Sum(x=>x.N):(int?)null, Combinations=combos.Count },
            details,builds.Select(x=>x.Row).ToArray(),trends,combos.OrderByDescending(x=>x.Gap).Select(x=>x.Row).ToArray(),
            env.Samples,before?.Environment.Samples,minimum);
    }
}
