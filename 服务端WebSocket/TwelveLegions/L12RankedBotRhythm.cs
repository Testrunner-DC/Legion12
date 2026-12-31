namespace TwelveLegions.Server;

internal static partial class L12RankedBotStrategy
{
    private const int TransformPlan=1, FollowPlan=2, GuardPlan=4, StrikePlan=8;

    internal static bool BattleUnit(L12CardInstance c) =>
        !c.Hidden && (c.CardType=="legion" || c.IsMasterLegion || c.CardId=="S01-0417");

    internal static List<string>? TransformPayment(L12GameSnapshot view,string[] options,int max,bool trade)
    {
        dynamic player=view.Players[view.You];
        var legal=((object[])player.morale).Where(x=>options.Contains((string)((dynamic)x).InstanceId))
            .OrderByDescending(x=>(bool)((dynamic)x).Tapped).Select(x=>(string)((dynamic)x).InstanceId).ToArray();
        int cap=Math.Min(max,legal.Length);
        if (cap<2) return null;
        dynamic enemy=view.Players[1-view.You];
        int cost=2;
        if (trade)
        {
            // Avoid returning the last three morale needed for a reset plus a second attack.
            int reserve=player.Relic is L12CardInstance {CardId:"S02-0104",Tapped:false} && cap>=5 ? 3 : 0;
            int limit=cap-reserve;
            var units=((object?[][])enemy.field).SelectMany(row=>row).OfType<L12CardInstance>()
                .Where(c=>BattleUnit(c) && c.CurrentTroops>0);
            int reachable=units.Where(c=>c.CurrentTroops<=limit*1000)
                .Select(c=>(c.CurrentTroops+999)/1000).DefaultIfEmpty(2).Max();
            cost=(int)enemy.master.Hp<=1 ? limit : Math.Max(2,reachable);
        }
        return legal.Take(cost).ToList();
    }

    // A visible second hit can make a cheap block now more valuable than a
    // later block against a larger attacker. No assumed rival hand contents.
    internal static bool GuardNow(L12GameSnapshot view,L12PendingDefense pending,int hp)
    {
        if (pending.SureHit || pending.Target.Type!="master" || pending.MasterDamage<=0) return false;
        if (hp<=pending.MasterDamage) return true;
        var field=(object?[][])((dynamic)view.Players[1-view.You]).field;
        int incoming=pending.MasterDamage;
        foreach (var unit in field.SelectMany(row=>row).OfType<L12CardInstance>())
        {
            if (!BattleUnit(unit) || unit.Tapped || unit.InstanceId==pending.AttackerInstanceId) continue;
            incoming+=Math.Max(0,PredictedHits(unit,(view.ActiveDisaster as L12CardInstance)?.CardId,view.TurnSerial));
        }
        return incoming>=hp;
    }

    internal static int FollowBonus(Model model, Weights w,string? previous,L12CardInstance card) =>
        (w.Rhythm & FollowPlan)==0 || previous==null ? 0 :
        model.Follow?.GetValueOrDefault(previous+">"+card.CardId) ?? 0;

    // Only use edges the engine offers now. Attack before reset to free the
    // master zone. Re-evaluate after responses and after the return trigger.
    internal static L12Command? MasterStrike(L12GameSnapshot view,L12CardInstance[] allies,
        L12CardInstance[] foes,int hp,int hand,bool trade)
    {
        var me=allies.FirstOrDefault(c=>c.IsMasterLegion && c.CardId=="S02-01M1" && !c.Hidden);
        if (me==null || !view.LegalAttackTargets.TryGetValue(me.InstanceId,out var edges) ||
            hand==0 && L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(
                (view.ActiveDisaster as L12CardInstance)?.CardId,me)) return null;
        bool direct=edges.Contains("master");
        if (!direct || trade && hp>2)
        {
            var target=foes.Where(c=>!c.Hidden && edges.Contains(c.InstanceId) && (!direct || c.CurrentTroops<=me.CurrentTroops))
                .MaxBy(c=>c.CurrentTroops<=me.CurrentTroops ? c.CurrentTroops : -c.CurrentTroops);
            if (target!=null) return new("attack",me.InstanceId,Target:new("legion",target.InstanceId));
        }
        return direct ? new("attack",me.InstanceId,Target:new("master")) : null;
    }
}
