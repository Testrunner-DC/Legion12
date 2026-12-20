using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

internal sealed record LabLimit(string Master, string Card, int Copies);
internal sealed record LabFilter(
    int Top = 4, string Master = "", string Opponent = "", int Initiative = 0,
    string Tier = "", bool SameTier = false, int Experience = 0, bool Mirrors = false,
    string[]? Exclude = null, string[]? Focus = null, LabLimit[][]? Plans = null,
    bool Details = false, string Field = "all")
{
    internal static LabFilter Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 3600) throw new ArgumentException("研究条件过长或为空");
        try
        {
            var x = JsonSerializer.Deserialize<LabFilter>(json, JsonSerializerOptions.Web)
                ?? throw new ArgumentException("研究条件为空");
            static bool Id(string? key) => key is { Length: > 0 and <= 64 }
                && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
            if (x.Top is < 0 or > 32 || x.Initiative is < 0 or > 2 || x.Experience is < 0 or > 10000
                || x.Field is not ("all" or "hot" or "rest") || x.Tier is not {Length: <= 64}
                || x.Master != "" && !Id(x.Master) || x.Opponent != "" && !Id(x.Opponent)
                || x.Exclude?.Length > 40 || x.Focus?.Length > 3 || x.Plans?.Length > 3
                || (x.Focus ?? []).Concat(x.Exclude ?? []).Any(k => !Id(k))
                || x.Focus?.Distinct().Count() != x.Focus?.Length
                || (x.Plans ?? []).Any(p => p == null || p.Length > 12 ||
                    p.Any(r => r == null || r.Master != "" && !Id(r.Master) || !Id(r.Card) || r.Copies is < 0 or > 3)
                    || p.DistinctBy(r => (r.Master,r.Card)).Count() != p.Length))
                throw new ArgumentException("研究条件无效，每套方案最多十二条主牌规则");
            return x;
        }
        catch (JsonException) { throw new ArgumentException("研究条件格式无效"); }
    }
}

public sealed partial class MatchRecorder
{
    private sealed record LabSeat(string Match, int Index, string Player, string Master,
        string Opponent, int Initiative, bool Won, string Version, string Start)
    {
        public Dictionary<string,int> Main { get; } = new();
        public List<string> Parts { get; } = [];
        public string Signature { get; set; } = "";
        public string Tier { get; set; } = "未知";
        public bool EqualTier { get; set; }
        public int Prior { get; set; }
    }

    private sealed record LabScore(int N, int Wins, int Players);
    private static LabScore Score(IEnumerable<LabSeat> seats)
    {
        int n = 0, w = 0;
        HashSet<string> players = [];
        foreach (var s in seats)
        {
            n++;
            if (s.Won) w++;
            if (s.Player.Length > 0) players.Add(s.Player);
        }
        return new(n,w,players.Count);
    }

    internal Task<object> ReadBalanceLabAsync(L12CardAnalyticsQuery query, L12PlatformStore? platform,
        LabFilter filter, CancellationToken token, CardAnalyticsRequestTiming clock)
        => ReadCancellableStudyAsync<object>("balance-lab:"+JsonSerializer.Serialize(filter),BalanceScope(query),token,clock,
            (db,tx,q,_,work) => ProjectLab(db,tx,platform,filter,work));

    private static object ProjectLab(SqliteConnection db, SqliteTransaction tx,
        L12PlatformStore? platform, LabFilter f, CancellationToken token)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT match_id,player_index,coalesce(account_id,''),master_id,opponent_master_id,
                CASE WHEN first_player=player_index THEN 1 WHEN first_player IN (0,1) THEN 2 ELSE 0 END,
                winner=player_index,effect_version,started_utc
            FROM temp.l12_analytics_eligible
            WHERE nullif(trim(master_id),'') IS NOT NULL AND nullif(trim(opponent_master_id),'') IS NOT NULL
            ORDER BY started_utc,match_id,player_index LIMIT 40001;
            """;
        List<LabSeat> pool = [];
        using (var r = cmd.ExecuteReader())
            while (r.Read())
                pool.Add(new(r.GetString(0),r.GetInt32(1),r.GetString(2),r.GetString(3),r.GetString(4),
                    r.GetInt32(5),r.GetBoolean(6),r.GetString(7),r.GetString(8)));
        if (pool.Count > 40000) throw new ArgumentException("超过四万份构筑，请缩小日期范围");
        var tiers = platform?.StudyTiers(pool.Where(s=>s.Player!="").Select(s=>(s.Match,s.Player)).ToHashSet(),token) ?? [];
        var seats = pool.ToDictionary(s=>(s.Match,s.Index));
        Dictionary<(string,string),int> experience = [];
        foreach (var s in pool)
        {
            s.Tier = tiers.GetValueOrDefault((s.Match,s.Player),"未知");
            s.EqualTier = s.Tier is not ("未知" or "定级中") && seats.TryGetValue((s.Match,1-s.Index),out var other)
                && tiers.GetValueOrDefault((s.Match,other.Player)) == s.Tier;
            if (s.Player=="") continue;
            var k=(s.Player,s.Master);
            s.Prior = experience.GetValueOrDefault(k);
            experience[k]=s.Prior+1;
        }
        var hot = pool.GroupBy(s=>s.Master).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal)
            .Take(f.Top).Select(g=>g.Key).ToArray();
        var comparison = pool.Where(s=>(f.Mirrors || s.Master!=s.Opponent)
            && (f.Opponent=="" || s.Opponent==f.Opponent) && !(f.Exclude ?? []).Contains(s.Opponent)
            && (f.Field=="all" || hot.Contains(s.Opponent)==(f.Field=="hot"))
            && (f.Initiative==0 || s.Initiative==f.Initiative)
            && (f.Tier=="" || s.Tier==f.Tier) && (!f.SameTier || s.EqualTier)
            && s.Prior>=f.Experience).ToArray();
        var selected = comparison.Where(s=>f.Master=="" || f.Master==s.Master).ToArray();
        var selectedByKey = selected.ToDictionary(s=>(s.Match,s.Index));
        cmd.CommandText = """
            SELECT e.match_id,e.player_index,d.section,d.card_id,d.quantity
            FROM temp.l12_analytics_eligible e JOIN match_deck_cards d
              ON e.match_id=d.match_id AND e.player_index=d.player_index
            ORDER BY e.match_id,e.player_index,d.section,d.card_id
            """;
        using (var r = cmd.ExecuteReader())
            while (r.Read())
            {
                token.ThrowIfCancellationRequested();
                if (!selectedByKey.TryGetValue((r.GetString(0),r.GetInt32(1)),out var s)) continue;
                var section=r.GetString(2); var card=r.GetString(3); var qty=r.GetInt32(4);
                s.Parts.Add($"{section}:{card}x{qty}");
                if (section=="main") s.Main[card]=qty;
            }
        foreach (var s in selected) { s.Signature=s.Master+"|"+string.Join('|',s.Parts); s.Parts.Clear(); }
        var missing = selected.Count(s=>s.Main.Count==0);
        var full = selected.Where(s=>s.Main.Count>0).ToArray();
        var byPlayer = comparison.Where(s=>s.Player!="").ToLookup(s=>s.Player);
        var cards = new List<LabCard>();
        var masters = selected.GroupBy(s=>s.Master).Select(group =>
        {
            token.ThrowIfCancellationRequested();
            var players = group.Where(s=>s.Player!="").GroupBy(s=>s.Player)
                .OrderByDescending(p=>p.Count()).ThenBy(p=>p.Key,StringComparer.Ordinal).ToArray();
            var top = players.Take(3).Select(p=>p.Key).ToArray();
            var control = players.Select(p=>(Here:p.ToArray(), Other:byPlayer[p.Key].Where(s=>s.Master!=group.Key).ToArray()))
                .Where(p=>p.Other.Length>0).ToArray();
            static double Win(IEnumerable<LabSeat> a) => a.Average(s=>s.Won?1d:0d);
            var builds=group.Where(s=>s.Main.Count>0).ToArray();
            var signatures=builds.GroupBy(s=>s.Signature).OrderByDescending(g=>g.Count()).ToArray();
            var ids=builds.SelectMany(s=>s.Main.Keys).Distinct().Order(StringComparer.Ordinal).ToArray();
            foreach (var id in ids)
            {
                token.ThrowIfCancellationRequested();
                if (cards.Count>=4096) throw new ArgumentException("主宰与单卡组合过多，请按主宰查询");
                cards.Add(MeasureLabCard(group.Key,id,builds,top.FirstOrDefault()));
            }
            return new {
                Master=group.Key, All=Score(group), Known=players.Sum(p=>p.Count()),
                First=Score(group.Where(s=>s.Initiative==1)),Second=Score(group.Where(s=>s.Initiative==2)),
                Popular=Score(group.Where(s=>hot.Contains(s.Opponent))),Rest=Score(group.Where(s=>!hot.Contains(s.Opponent))),
                Peak=players.FirstOrDefault()?.Count()??0,
                WithoutOne=Score(group.Where(s=>s.Player!=top.FirstOrDefault())),
                WithoutThree=Score(group.Where(s=>!top.Contains(s.Player))),
                Equal=players.Length>0?players.Average(p=>Win(p)):(double?)null,
                Matched=control.Length, PersonalDelta=control.Length==0?(double?)null:control.Average(p=>Win(p.Here)-Win(p.Other)),
                Decks=signatures.Length, DeckSamples=builds.Length, TopDeck=signatures.FirstOrDefault()?.Count()??0,
                Variants=signatures.Take(6).Select(g=>new { Score=Score(g), Cards=g.First().Main }).ToArray(),
                Breadth=ids.Length, Opponents=group.GroupBy(s=>s.Opponent).Select(g=>new {Id=g.Key,Score=Score(g)}).ToArray()
            };
        }).ToArray();
        LabAdjust(cards.SelectMany(x=>new[]{x.Carry,x.Third}).ToArray());
        var focus=f.Focus??[];
        var combos=full.GroupBy(s=>(s.Master,Key:string.Join("/",focus.Select(k=>s.Main.GetValueOrDefault(k)))))
            .Select(g=>new { Master=g.Key.Master,g.Key.Key,Score=Score(g) }).ToArray();
        var focused=full.Where(s=>focus.All(s.Main.ContainsKey)).ToArray();
        return new {
            Generated=DateTimeOffset.UtcNow, Hot=hot, Tiers=pool.Select(s=>s.Tier).Distinct().Order().ToArray(),
            Scope=pool.Count, Selected=selected.Length, Matches=selected.DistinctBy(s=>s.Match).Count(),
            Mirrors=pool.Count(s=>s.Master==s.Opponent), Missing=missing, Versions=selected.Select(s=>s.Version).Distinct().Count(),
            Masters=masters, Cards=cards, Combos=combos,
            Plans=(f.Plans??[]).Select(plan=>MeasurePlan(full,plan)).ToArray(),
            Details=f.Details?LabDetails(cmd,focused,focus,token):null
        };
    }

    private static object MeasurePlan(LabSeat[] seats, LabLimit[] plan)
    {
        int Excess(LabSeat s) => plan.Where(r=>r.Master==s.Master ||
            r.Master=="" && !plan.Any(t=>t.Master==s.Master && t.Card==r.Card))
            .Sum(r=>Math.Max(0,s.Main.GetValueOrDefault(r.Card)-r.Copies));
        var affected=seats.Where(s=>Excess(s)>0).ToArray();
        return new {
            Total=Score(affected), Decks=affected.Select(s=>s.Signature).Distinct().Count(),
            Replacements=affected.Sum(Excess),
            Breakdown=affected.GroupBy(s=>s.Master).Select(g=>new {
                Master=g.Key, Score=Score(g), Decks=g.DistinctBy(s=>s.Signature).Count(),
                Alternatives=seats.Where(s=>s.Master==g.Key && Excess(s)==0)
                    .SelectMany(s=>s.Main.Keys).Where(k=>!plan.Any(r=>r.Card==k))
                    .GroupBy(k=>k).OrderByDescending(t=>t.Count()).ThenBy(t=>t.Key,StringComparer.Ordinal)
                    .Take(5).Select(t=>new {Id=t.Key,N=t.Count()}).ToArray()
            }).ToArray()
        };
    }
}
