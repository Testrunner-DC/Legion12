namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // One vote per player, even if a player supplied many games. Compare only within
    // the same opposing master, initiative and effect version. Ties have no vote.
    internal sealed record LabTest(int Players, int Plus, int Minus, int Samples, double? Delta, double? P)
    {
        public double? Q { get; set; }
    }

    private sealed record LabCard(string Master, string Id, LabScore[] Buckets, LabScore[] WithoutOne,
        LabTest Carry, LabTest Third);

    internal static double? LabSign(int plus, int minus)
    {
        var n = plus + minus;
        if (n == 0) return null;
        // Sum the smaller binomial tail on a log scale, including the outcome.
        double logTerm = -n * Math.Log(2), sum = Math.Exp(logTerm);
        for (int i = 1; i <= Math.Min(plus,minus); i++)
        {
            logTerm += Math.Log((double)(n-i+1)/i);
            sum += Math.Exp(logTerm);
        }
        return Math.Min(1,2*sum);
    }

    internal static void LabAdjust(LabTest[] tests)
    {
        var sorted = tests.Where(t=>t.P.HasValue).OrderBy(t=>t.P).ToArray();
        double q = 1;
        for (int i=sorted.Length-1;i>=0;i--)
        {
            q=Math.Min(q,sorted[i].P!.Value*sorted.Length/(i+1));
            sorted[i].Q=q;
        }
    }

    private static LabCard MeasureLabCard(string master,string id,LabSeat[] seats,string? top)
    {
        int Qty(LabSeat s) => s.Main.GetValueOrDefault(id);
        LabScore[] Split(IEnumerable<LabSeat> group)
        {
            var byCount=group.ToLookup(Qty);
            return Enumerable.Range(0,4).Select(i=>Score(byCount[i])).ToArray();
        }
        LabTest Compare(bool third)
        {
            var people=new Dictionary<string,(double diff,double weight)>();
            int n=0;
            foreach (var g in seats.Where(s=>s.Player!="" && s.Initiative!=0 && (!third || Qty(s) is 2 or 3))
                .GroupBy(s=>(s.Player,s.Opponent,s.Initiative,s.Version)))
            {
                int high=0, low=0, highWins=0, lowWins=0;
                foreach(var s in g)
                {
                    if (Qty(s)>(third?2:0)) { high++; if(s.Won) highWins++; }
                    else { low++; if(s.Won) lowWins++; }
                }
                if (high==0 || low==0) continue;
                var prev=people.GetValueOrDefault(g.Key.Player);
                n+=high+low;
                people[g.Key.Player]=(prev.diff+((double)highWins*low-(double)lowWins*high)/(high+low),
                    prev.weight+(double)high*low/(high+low));
            }
            var deltas=people.Values.Select(x=>x.diff/x.weight).ToArray();
            int plus=deltas.Count(x=>x>1e-10),minus=deltas.Count(x=>x< -1e-10);
            return new(deltas.Length,plus,minus,n,deltas.Length==0?null:deltas.Average(),LabSign(plus,minus));
        }
        return new(master,id,Split(seats),Split(seats.Where(s=>s.Player!=top)),Compare(false),Compare(true));
    }
}
