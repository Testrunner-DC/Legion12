namespace TwelveLegions.Server;

internal static partial class L12RankedBotStrategy
{
    private readonly record struct Strike(int Unit, int Target, int Tax, int Damage, bool Safe);

    // Frozen legal edges approximate a short attack sequence. Only the first edge
    // is submitted. Replan after every response, replacement or change to the field.
    internal static L12Command? SearchCombat(L12GameSnapshot view, L12CardInstance[] allies,
        L12CardInstance[] foes, double[] weights, int mode, BattleRates? rates=null, bool reply=false)
    {
        if (view.LegalAttackTargets.Count==0) return null;
        var start=Position.From(view);
        var disaster=(view.ActiveDisaster as L12CardInstance)?.CardId;
        static int Row(object player,L12CardInstance unit) =>
            ((object?[][])((dynamic)player).field)[1].Contains(unit) ? 1 : 0;
        var moves=new List<Strike>();
        for (int i=0;i<allies.Length;i++)
        {
            var a=allies[i];
            if (a.Hidden || !view.LegalAttackTargets.TryGetValue(a.InstanceId,out var targets)) continue;
            int tax=L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(disaster,a) ? 1 : 0;
            if (tax>start.Self.Hand) continue;
            int row=Row(view.Players[view.You],a);
            var p=L12StructuredCardRules.CombatProfile(a,row);
            foreach (var id in targets)
            {
                if (id=="master")
                {
                    moves.Add(new(i,-1,tax,PredictedHits(a,disaster,view.TurnSerial),a.HasSureHit));
                    continue;
                }
                int j=Array.FindIndex(foes,c=>!c.Hidden && c.InstanceId==id);
                if (j<0) continue;
                int otherRow=Row(view.Players[1-view.You],foes[j]);
                bool ranged=row==1 || otherRow==1;
                int adjust=ranged ? L12StructuredCardRules.CombatProfile(foes[j],otherRow).IncomingRangedCombatDamageAdjustment : 0;
                bool safe=p.HasAttackNoLoss || a.AttackNoLossUntilTurn>=view.TurnSerial ||
                    a.NextAttackNoLossUses>0 || ranged && p.HasRangedNoLoss;
                moves.Add(new(i,j,tax,Math.Max(0,(p.AttackTroopsSetValue ?? a.CurrentTroops)+adjust),safe));
            }
        }
        if (moves.Count==0) return null;
        int[] mine=allies.Select(c=>c.CurrentTroops).ToArray(), theirs=foes.Select(c=>c.Hidden ? 0 : c.CurrentTroops).ToArray();
        var used=new bool[mine.Length];
        static Side Update(Side side,int[] power,L12CardInstance[] units)
        {
            int count=0,sum=0,largest=0;
            for (int i=0;i<power.Length;i++)
                if (!units[i].Hidden && !units[i].IsMasterLegion && power[i]>0)
                {
                    count++;
                    sum+=power[i];
                    largest=Math.Max(largest,power[i]);
                }
            return side with {Units=count,Troops=sum,Largest=largest};
        }

        var hits=reply ? foes.Select(c=>c.Hidden ? 0 : Math.Max(0,PredictedHits(c,disaster,view.TurnSerial+1))).ToArray() : [];
        var sure=reply ? foes.Select(c=>!c.Hidden && c.HasSureHit).ToArray() : [];
        var guards=reply ? ((L12CardInstance[])((dynamic)view.Players[view.You]).hand)
            .Where(c=>c.CardType=="legion").Select(c=>c.CurrentTroops).OrderDescending().ToArray() : [];
        double Leaf(Position position)
        {
            double value=position.Score(weights);
            if (!reply || position.Other.Hp<=0) return value;
            // Price attack discards pessimistically if the paid card is not yet known.
            int spent=start.Self.Hand-position.Self.Hand;
            int guard=spent<guards.Length ? guards[spent] : 0;
            return value-ReplyRisk(position.Self.Hp,guard,mine,theirs,hits,sure);
        }

        int budget=0;
        double Evaluate(Strike m, Position pos, int remaining)
        {
            budget--;
            int before=mine[m.Unit], target=m.Target<0 ? 0 : theirs[m.Target];
            used[m.Unit]=true;
            var self=pos.Self with {Hand=pos.Self.Hand-m.Tax};
            var other=pos.Other;
            double adjustment=0;
            if (m.Target<0)
            {
                other=other with {Hp=other.Hp-m.Damage};
                if (mode>=2 && !m.Safe && pos.Other.Hand>0)
                {
                    // Estimate a possible one-card block from the public hand count.
                    var blocked=new Position(self,pos.Other with {Hand=pos.Other.Hand-1});
                    double risk=rates==null ? 0.4 : rates.Risk(before,pos.Other.Hp)/100d;
                    adjustment=risk*(blocked.Score(weights)-new Position(self,other).Score(weights));
                }
                if (rates!=null)
                    adjustment+=rates.Pressure(before,pos.Other.Hp,!m.Safe && pos.Other.Hand>0)/100d;
            }
            else
            {
                theirs[m.Target]=Math.Max(0,target-m.Damage);
                if (!m.Safe) mine[m.Unit]=Math.Max(0,before-target);
                self=Update(self,mine,allies);
                other=Update(other,theirs,foes);
                // Pressure from a surviving defender is not fully represented by
                // end-turn observations. Compare removal and clean-trade priors.
                if (theirs[m.Target]==0)
                    adjustment=mode switch
                    {
                        3 => 0.5,
                        4 => 1.15,
                        5 => mine[m.Unit]>0 ? 1.2 : 0.32,
                        _ => 0
                    };
            }
            var next=new Position(self,other);
            double best=Leaf(next);
            if (remaining>0 && other.Hp>0)
            foreach (var move in moves)
            {
                if (budget<=0) break;
                if (used[move.Unit] || move.Tax>self.Hand || move.Target>=0 && theirs[move.Target]<=0) continue;
                best=Math.Max(best,Evaluate(move,next,remaining-1));
            }
            used[m.Unit]=false;
            mine[m.Unit]=before;
            if (m.Target>=0) theirs[m.Target]=target;
            return best+adjustment;
        }

        double score=Leaf(start);
        L12Command? choice=null;
        foreach (var root in moves)
        {
            budget=Math.Max(1,240/moves.Count);
            double value=Evaluate(root,start,mode==1 ? 1 : 2);
            if (value<=score+1e-8) continue;
            score=value;
            choice=new("attack",allies[root.Unit].InstanceId,Target:root.Target<0
                ? new("master") : new("legion",foes[root.Target].InstanceId));
        }
        return choice;
    }
}
