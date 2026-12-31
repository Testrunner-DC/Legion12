namespace TwelveLegions.Server;

internal static partial class L12RankedBotStrategy
{
    // Frequencies per power band (<=2k, <=4k, >4k), then HP (1,2,3,4+).
    // Observed blocks include cases with no legal blocker, so never use these
    // frequencies to infer a card in the other player's hand or to waive lethal.
    internal sealed record BattleRates(int[] Face, int[] Block, int[] OpposingBlock)
    {
        private static bool Rates(int[]? values,int length) =>
            values?.Length==length && values.All(x=>x is >=0 and <=100);
        internal bool Valid => Rates(Face,3) && Rates(Block,12) && Rates(OpposingBlock,12);
        private static int Band(int power) => power<=2000 ? 0 : power<=4000 ? 1 : 2;
        private static int Index(int power,int hp) => 4*Band(power)+Math.Clamp(hp,1,4)-1;
        internal int Guard(int power,int hp) => Block[Index(power,hp)];
        internal int Risk(int power,int hp) => OpposingBlock[Index(power,hp)];
        internal int Pressure(int power,int hp,bool canBlock)
        {
            int preference=Face[Band(power)]-60;
            int risk=canBlock ? Risk(power,hp) : 0;
            return Math.Clamp(preference+(45-risk)/2+(hp<=2 ? 12 : 0),-35,35);
        }
    }

    internal static List<string> GuardChoice(L12CardInstance[] hand,L12PendingDefense attack,
        int hp,Model model,BattleRates prior)
    {
        if (attack.Target.Type!="master" || attack.SureHit || attack.MasterDamage<=0) return [];
        var ids=SelectBlock(hand,attack,hp,model,3);
        if (hp<=attack.MasterDamage || ids.Count==0) return ids;
        int spare=hand.Length-attack.DefenseExtraDiscardRequired-ids.Count;
        int score=prior.Guard(attack.AttackValue,hp)+Math.Min(3,spare)*6
            + (hp-attack.MasterDamage<=2 ? 25 : 0) + (attack.MasterDamage>1 ? 20 : 0);
        return score>=60+20*(ids.Count-1) ? ids : [];
    }

    // Approximate the next opposing attack wave from public bodies. Never
    // hold back our only deployment when there is no friendly board.
    internal static string? GuardReserve(L12CardInstance[] hand,L12CardInstance[] foes,
        int hp,int allies,BattleRates prior)
    {
        if (allies==0 || foes.Length==0) return null;
        int potential=foes.Where(c=>!c.Hidden).Sum(c=>L12StructuredCardSemantics.HasEffectiveStrongAttack(c) ? 2 : 1);
        if (hp>potential+1) return null;
        foreach (var threat in foes.Where(c=>!c.Hidden && c.CurrentTroops>0 && !c.HasSureHit)
                     .OrderByDescending(c=>L12StructuredCardSemantics.HasEffectiveStrongAttack(c))
                     .ThenByDescending(c=>c.CurrentTroops))
        {
            if (hp>potential && prior.Guard(threat.CurrentTroops,hp)<55) continue;
            var guard=hand.Where(c=>c.CardType=="legion" && c.CurrentTroops>=threat.CurrentTroops)
                .MinBy(c=>c.CurrentTroops);
            if (guard!=null) return guard.InstanceId;
        }
        return null;
    }
}
