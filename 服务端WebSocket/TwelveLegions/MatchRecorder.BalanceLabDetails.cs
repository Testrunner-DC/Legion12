using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    private sealed record LabRound(int Round, LabSeat Seat, L12RoundSide Own,L12RoundSide Other);
    private sealed record LabUsage(LabSeat Seat, HandRoute Flags, bool Complete, int? First,
        int? Plays,int? Instances,bool Activated,bool Resolved,bool Negated,bool Fizzled);

    // Only existing non-private battle summaries; no command replay or checkpoint state decoding.
    internal static L12ReportRound[] ClosedLabRounds(byte[]? blob)
    {
        if (blob==null || blob.Length>262144) return [];
        try
        {
            var a=JsonSerializer.Deserialize<L12ReportRound[]>(blob);
            if (a is not {Length: > 1 and <= 512}) return [];
            for(int i=0;i<a.Length;i++)
                if (a[i] is not { Sides.Length:2 } || a[i].Round<1 ||
                    i>0 && a[i-1].Round>=a[i].Round) return [];
            // Latest round is potentially incomplete, even in an ended match.
            return a[..^1];
        }
        catch(JsonException) { return []; }
    }

    private static object LabDetails(SqliteCommand cmd,LabSeat[] seats,string[] focus,CancellationToken token)
    {
        if (seats.Length>2000) throw new ArgumentException("战报细查限两千份，请选择主宰或缩短日期");
        cmd.CommandText="CREATE TEMP TABLE lab_scope(match_id TEXT,player_index INTEGER,PRIMARY KEY(match_id,player_index));";
        cmd.ExecuteNonQuery();
        cmd.CommandText="INSERT INTO temp.lab_scope VALUES($match,$idx)";
        var mid=cmd.Parameters.Add("$match",SqliteType.Text);
        var idx=cmd.Parameters.Add("$idx",SqliteType.Integer);
        foreach(var seat in seats)
        {
            token.ThrowIfCancellationRequested();
            mid.Value=seat.Match; idx.Value=seat.Index;
            cmd.ExecuteNonQuery();
        }
        cmd.Parameters.Clear();
        var lookup=seats.ToDictionary(s=>(s.Match,s.Index));
        List<LabRound> rounds=[];
        List<(LabSeat seat,string reason,int? round)> outcomes=[];
        cmd.CommandText=$"""
            SELECT {OutcomeFields},x.player_index,
              (SELECT CASE WHEN length(c.battle_report)<=262144 THEN c.battle_report END
                FROM match_state_checkpoints c WHERE c.match_id=x.match_id ORDER BY c.sequence DESC LIMIT 1)
            FROM temp.lab_scope x JOIN matches m ON m.match_id=x.match_id {OutcomeJoin}
            """;
        using(var r=cmd.ExecuteReader())
            while(r.Read())
            {
                token.ThrowIfCancellationRequested();
                var s=lookup[(r.GetString(0),r.GetInt32(7))];
                var reason=VerifiedOutcome(r,0,out var last);
                outcomes.Add((s,reason,last));
                if(r.IsDBNull(8)) continue;
                foreach(var row in ClosedLabRounds((byte[])r[8]))
                    rounds.Add(new(row.Round,s,row.Sides[s.Index],row.Sides[1-s.Index]));
            }
        var curves=rounds.GroupBy(x=>(x.Round,x.Seat.Won)).OrderBy(g=>g.Key.Round)
            .Select(g=>new { g.Key.Round,g.Key.Won,N=g.Count(),
                Hp=g.Average(x=>x.Own.Hp-x.Other.Hp),Legions=g.Average(x=>x.Own.Legions-x.Other.Legions),
                Played=g.Average(x=>x.Own.Played-x.Other.Played),Damage=g.Average(x=>x.Own.MasterDamage-x.Other.MasterDamage),
                LegionDamage=g.Average(x=>x.Own.LegionDamage-x.Other.LegionDamage) }).ToArray();
        List<(LabSeat seat,string id,string action,string origin)> disasters=[];
        cmd.CommandText="""
            SELECT x.match_id,x.player_index,c.public_card_id,d.action,d.origin,d.chosen_card_id
            FROM temp.lab_scope x JOIN match_disaster_captures c ON c.match_id=x.match_id
            JOIN temp.l12_analytics_eligible e ON e.match_id=x.match_id AND e.player_index=x.player_index
            LEFT JOIN match_disaster_decisions d ON d.match_id=x.match_id AND d.actor_index=x.player_index
                AND d.resolved_sequence IS NOT NULL AND d.chosen_card_id IS NOT NULL
            WHERE c.coverage='exact' AND c.setup_status='complete' AND c.source='native'
              AND c.capture_version=1 AND c.effect_version=e.effect_version
            """;
        HashSet<(string,int)> seen=[];
        using(var r=cmd.ExecuteReader())
            while(r.Read())
            {
                var s=lookup[(r.GetString(0),r.GetInt32(1))];
                if(seen.Add((s.Match,s.Index)) && !r.IsDBNull(2))
                    disasters.Add((s,r.GetString(2),"public",""));
                if(!r.IsDBNull(5)) disasters.Add((s,r.GetString(5),r.GetString(3),r.GetString(4)));
            }
        var known=outcomes.Where(x=>x.round is >0).ToArray();
        var survival=known.GroupBy(s=>s.round!.Value).OrderBy(g=>g.Key)
            .Select(g=>new {Round=g.Key,Reached=known.Count(x=>x.round>=g.Key),Finished=g.Count()}).ToArray();
        var usage=focus.Select(id=>LabEvents(cmd,lookup,id,token)).ToArray();
        cmd.CommandText="DROP TABLE temp.lab_scope";
        cmd.ExecuteNonQuery();
        return new {
            Total=Score(seats), Covered=rounds.Select(x=>(x.Seat.Match,x.Seat.Index)).Distinct().Count(), Curves=curves, Survival=survival,
            Outcomes=outcomes.GroupBy(x=>x.reason).Select(g=>new {Reason=g.Key,Score=Score(g.Select(x=>x.seat)),
                EarlyLoss=g.Count(x=>!x.seat.Won && x.round<=3), Known=g.Count(x=>x.round.HasValue)}).ToArray(),
            DisasterCoverage=seen.Count,
            Disasters=disasters.GroupBy(x=>(x.seat.Master,x.id,x.action,x.origin,x.seat.Initiative))
                .Select(g=>new {g.Key.Master,Id=g.Key.id,Action=g.Key.action,Origin=g.Key.origin,g.Key.Initiative,
                    Score=Score(g.Select(x=>x.seat).DistinctBy(s=>(s.Match,s.Index)))}).ToArray(),
            Usage=usage
        };
    }

    private static object LabEvents(SqliteCommand cmd,Dictionary<(string,int),LabSeat> lookup,string id,CancellationToken token)
    {
        cmd.CommandText="""
            SELECT x.match_id,x.player_index,
                CASE WHEN m.analytics_version=3 AND json_valid(h.hand_summary_json) THEN
                  CASE WHEN json_extract(h.hand_summary_json,'$.v')=1
                    AND json_extract(h.hand_summary_json,'$.stage') IN ('complete','partial')
                    THEN json_extract(h.hand_summary_json,'$.seats['||x.player_index||']."' || $id || '"') END END,
                CASE WHEN json_valid(h.hand_summary_json) THEN json_extract(h.hand_summary_json,'$.stage')='complete' END,
                s.first_play_turn,s.activated_sample,s.resolved_sample,s.negated_sample,s.fizzled_sample,
                CASE WHEN h.details_pruned_utc IS NULL AND (h.match_id IS NULL OR h.source_fact_count>0) THEN 1 ELSE 0 END,
                s.played
            FROM temp.lab_scope x JOIN matches m ON m.match_id=x.match_id
            LEFT JOIN match_card_fact_compactions h ON h.match_id=x.match_id
            LEFT JOIN match_card_fact_summaries s ON s.match_id=x.match_id AND s.player_index=x.player_index AND s.card_id=$id
            """;
        cmd.Parameters.AddWithValue("$id",id);
        List<LabUsage> items=[];
        using(var r=cmd.ExecuteReader())
            while(r.Read())
            {
                var s=lookup[(r.GetString(0),r.GetInt32(1))];
                bool Flag(int i)=>!r.IsDBNull(i) && r.GetBoolean(i);
                items.Add(new(s,r.IsDBNull(2)?0:(HandRoute)r.GetInt32(2),Flag(3),
                    r.IsDBNull(4)?null:r.GetInt32(4),Flag(9)?0:null,null,Flag(5),Flag(6),Flag(7),Flag(8)));
            }
        cmd.CommandText="""
            SELECT x.match_id,x.player_index,
              SUM(f.kind='play'),COUNT(DISTINCT CASE WHEN f.kind='play' THEN nullif(f.card_instance_id,'') END),
              MIN(CASE WHEN f.kind='play' THEN f.turn END), MAX(f.kind='activate'),MAX(f.kind='resolve'),
              MAX(f.kind='negate'),MAX(f.kind='fizzle')
            FROM temp.lab_scope x JOIN match_card_facts f ON f.match_id=x.match_id AND f.player_index=x.player_index
            WHERE f.card_id=$id AND f.coverage='exact' AND f.kind IN ('play','activate','resolve','negate','fizzle')
            GROUP BY x.match_id,x.player_index
            """;
        var pos=items.Select((u,i)=>(u,i)).ToDictionary(t=>(t.u.Seat.Match,t.u.Seat.Index),t=>t.i);
        using(var r=cmd.ExecuteReader())
            while(r.Read())
            {
                token.ThrowIfCancellationRequested();
                var i=pos[(r.GetString(0),r.GetInt32(1))];var u=items[i];
                items[i]=u with { Plays=u.Plays.HasValue?r.GetInt32(2):null,Instances=u.Plays.HasValue?r.GetInt32(3):null,
                    First=r.IsDBNull(4)?u.First:r.GetInt32(4), Activated=u.Activated||r.GetBoolean(5),
                    Resolved=u.Resolved||r.GetBoolean(6), Negated=u.Negated||r.GetBoolean(7), Fizzled=u.Fizzled||r.GetBoolean(8) };
            }
        cmd.Parameters.Clear();
        LabScore Count(Func<LabUsage,bool> test)=>Score(items.Where(test).Select(x=>x.Seat));
        var played=items.Where(u=>u.First.HasValue).ToArray();
        return new {
            Id=id, Complete=items.Count(u=>u.Complete && u.Flags!=0),
            Opening=Count(u=>(u.Flags&(HandRoute.OpeningDraw|HandRoute.OpeningDirect))!=0),
            Changed=Count(u=>u.Flags.HasFlag(HandRoute.Exchanged)), Redraw=Count(u=>u.Flags.HasFlag(HandRoute.Redrawn)),
            Draw=Count(u=>u.Flags.HasFlag(HandRoute.Drawn)),Search=Count(u=>u.Flags.HasFlag(HandRoute.Searched)),
            Never=Count(u=>u.Complete && u.Flags.HasFlag(HandRoute.Never)),
            Played=Score(played.Select(x=>x.Seat)),Turn=played.Length==0?(double?)null:played.Average(u=>u.First!.Value),
            Detailed=items.Count(u=>u.Plays>0),Twice=Count(u=>u.Plays>=2),Three=Count(u=>u.Plays>=3),
            TwoInstances=Count(u=>u.Instances>=2),ThreeInstances=Count(u=>u.Instances>=3),
            Activated=Count(u=>u.Activated),Resolved=Count(u=>u.Resolved),Negated=Count(u=>u.Negated),Fizzled=Count(u=>u.Fizzled)
        };
    }
}
