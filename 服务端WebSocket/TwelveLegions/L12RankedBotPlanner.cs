namespace TwelveLegions.Server;

internal static partial class L12RankedBotStrategy
{
    // Keep old bundles bit-for-bit on the previous policy. A missing learned
    // position model uses this small prior only when reply search is requested.
    private const int Reply = 1, Chain = 2, Targeting = 4;
    private static readonly double[] ReplyPrior =
        [0, .32, .18, .24, .15, .09, .06, .1, .06, .16, .11, .1, -.22, .1];

    // Estimate two adverse replies: race with all surviving visible threats,
    // or trade into our largest vulnerable unit. Reach and future triggers
    // are unknown. Budget at most one one-card block, never inspect rival cards.
    internal static double ReplyRisk(int hp, int guard, int[] own, int[] enemy, int[] hits, bool[] sure)
    {
        int total=0, prevented=0, trade=0;
        for (int j=0;j<enemy.Length;j++)
        {
            if (enemy[j]<=0) continue;
            total+=hits[j];
            if (!sure[j] && guard>=enemy[j]) prevented=Math.Max(prevented,hits[j]);
            foreach (int power in own)
                if (power>0 && power<enemy[j]) trade=Math.Max(trade,power);
        }
        int damage=total-prevented;
        return Math.Max((damage>=hp ? 4 : 0)+damage*.19+prevented*.08,
            trade>0 ? .26+Math.Min(.55,trade/12000d) : 0);
    }

    internal static string? SuppressionTarget(L12GameSnapshot view, string[] choices)
    {
        var own=((object?[][])((dynamic)view.Players[view.You]).field)
            .SelectMany(row=>row).OfType<L12CardInstance>().Where(c=>!c.Hidden && c.CardType=="legion").ToArray();
        var enemy=((object?[][])((dynamic)view.Players[1-view.You]).field)
            .SelectMany(row=>row).OfType<L12CardInstance>()
            .Where(c=>!c.Hidden && c.CardType=="legion" && choices.Contains(c.InstanceId));
        return enemy.OrderByDescending(c=>own.Any(a=>!a.Tapped && a.CurrentTroops>=c.CurrentTroops))
            .ThenByDescending(c=>c.CurrentTroops).FirstOrDefault()?.InstanceId;
    }
}
