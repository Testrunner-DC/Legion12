using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    private static L12CardInstance Unit(string id, int troops) => new()
    {
        InstanceId=id, CardId="S01-0212", Name="guard", CardType="legion",
        Faction="egypt", BaseTroops=troops, Troops=troops
    };

    [Fact]
    public void SurviveLethalWithTwoLegionsAndIgnoreTheOpposingHand()
    {
        var game = new L12GameEngine(Catalog,"two-guards","test",23,["A","B"],new int[]{0,0},
            skipPreparation:true,stateFormatVersion:L12PersistenceContract.CurrentStateFormatVersion);
        var s=game.State;
        s.ActivePlayer=1;
        s.Phase=L12Phase.Defense;
        s.Round=5;
        s.TurnSerial=10;
        var defender=s.Players[0];
        defender.Hp=1;
        defender.Hand.Clear();
        defender.Hand.AddRange([Unit("first",2000),Unit("second",3000)]);
        s.Players[1].Field[0][0]=Unit("enemy",5000);
        s.PendingDefense=new L12PendingDefense
        {
            AttackerPlayer=1,AttackerInstanceId="enemy",Target=new("master"),AttackValue=5000,
            Stage=L12CombatStage.DefenseChoice
        };
        var model=new Model([],[],[],[],[],[],50,20,20);
        L12Command Command(Weights w) => Decide(Catalog,game.SnapshotFor(0),model,w,new());
        var plan=Baseline with {Defense=1};
        Assert.Empty(Command(Baseline).CardInstanceIds!);
        var action=Command(plan);
        Assert.Equal(2,action.CardInstanceIds!.Count);
        s.Players[1].Hand.Clear();
        Assert.Equal(action.CardInstanceIds,Command(plan).CardInstanceIds);
        var result=game.Handle(0,action);
        Assert.True(result.Accepted,result.Error);
        Assert.Equal(1,defender.Hp);
        Assert.Empty(defender.Hand);
    }

    [Fact]
    public void BlockOnlyWhenAffordableAndSaveTheMostValuableLegion()
    {
        var model=new Model([],[],[],[],[],[],50,20,20);
        L12CardInstance[] hand=[Unit("save",8000),Unit("small",2000),Unit("fit",4000)];
        var defense=new L12PendingDefense
        {
            AttackerPlayer=1,AttackerInstanceId="a",Target=new("master"),AttackValue=4000,MasterDamage=2
        };
        Assert.Equal(["fit"],SelectBlock(hand,defense,2,model,1));
        defense.AttackValue=10000;
        defense.DefenseExtraDiscardRequired=2;
        Assert.Empty(SelectBlock(hand,defense,2,model,1));
        defense.DefenseExtraDiscardRequired=1;
        Assert.Equal(2,SelectBlock(hand,defense,2,model,1).Count);
        defense.SureHit=true;
        Assert.Empty(SelectBlock(hand,defense,2,model,1));
    }

    [Fact]
    public void GlobalAttackSelectionHonorsLegalTargetsAndLethalPressure()
    {
        var game=new L12GameEngine(Catalog,"attacks","test",42,["A","B"],new int[]{0,0},skipPreparation:true);
        var view=game.SnapshotFor(0) with { LegalAttackTargets=new()
        {
            ["small"]=["foe"], ["large"]=["foe","master"]
        }};
        L12CardInstance[] own=[Unit("small",2000),Unit("large",5000)];
        L12CardInstance[] foe=[Unit("foe",4000)];
        var clear=ChooseAttack(view,own,foe,6,3,3,false);
        Assert.Equal("large",clear!.CardInstanceId);
        Assert.Equal("foe",clear.Target!.InstanceId);
        Assert.Null(ChooseAttack(view,own,foe,6,3,3,true));
        var finish=ChooseAttack(view,own,foe,1,3,3,true);
        Assert.Equal("large",finish!.CardInstanceId);
        Assert.Equal("master",finish.Target!.Type);
        view.LegalAttackTargets["large"]=["foe"];
        Assert.Null(ChooseAttack(view,own,foe,1,3,3,true));
    }

    private sealed record Trial(Weights Plan, int Wins, int Losses, int Games, int Rejected,
        int Commands, int MultiBlocks, int Longest, int[] PairResults)
    {
        public int Net => Wins - Losses;
    }

    private static IEnumerable<Weights> ChallengePlans(Weights previous)
    {
        yield return previous;
        yield return previous with { Defense = 2 };
        yield return previous with { Economy = 1 };
        foreach (var combat in new[] { 1, 2, 3, 4 })
        {
            yield return previous with { Combat = combat, Defense = 1 };
            yield return previous with { Combat = combat, Defense = 2, Economy = 1 };
            yield return previous with { Combat = combat, Defense = 3, Economy = 2 };
            yield return previous with { Combat = combat, Defense = 2, Economy = 2,
                KeepThreshold = 55, TransformAt = 6 };
        }
    }

    // An opt-in offline run starts from the previous validated package. Each round
    // freezes both the opponents and the seat-paired seeds before any game is played.
    [Fact]
    public void ChallengePreviousGeneration()
    {
        if (Environment.GetEnvironmentVariable("L12_CHALLENGE_SOURCE") is not { } root) return;
        string dest = Environment.GetEnvironmentVariable("L12_CHALLENGE_OUTPUT")!;
        Assert.True(Path.IsPathFullyQualified(dest) && !Directory.EnumerateFileSystemEntries(dest).Any());
        int seed = int.Parse(Environment.GetEnvironmentVariable("L12_CHALLENGE_SEED") ?? "361000");
        Assert.InRange(seed,1,1000000000);
        var draft = JsonSerializer.Deserialize<Draft>(File.ReadAllText(Path.Join(root,"draft.json")),Json)!;
        var policy = Policy(draft);
        var pool = Assert.IsType<L12RankedBots>(L12RankedBots.Load(Catalog,root));
        var source = L12RankedBots.Ids.Take(Masters.Length).Select(pool.For).ToArray();
        var picks = source.Select(e => new Selection(e.Deck,0,0,[],[])).ToArray();
        var models = source.Select(e => e.Model).ToArray();
        var prior = source.Select(e => e.Weights).ToArray();
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = 5 };
        var active = new HashSet<string>();
        var timings = new List<double>();
        var sync = new object();
        int games = 0;
        Trial Play(int i, Weights plan, Weights[] rivals, int offset, int pairs, bool mirror = false)
        {
            var times = new List<double>();
            var seen = new HashSet<string>();
            int wins=0, losses=0, invalid=0, actions=0, multi=0, longest=0;
            var net = new int[pairs];
            for (int j=0; j<pairs; j++)
            for (int seat=0; seat<2; seat++)
            {
                var rival = mirror ? i : (i+1+j%5)%6;
                var trial = Spar(policy,picks,models,i,rival,seat,seed+offset+i*100+j,plan,times,seen,rivals,
                    (cmd,_) => { if (cmd.Type=="resolveDefense" && cmd.CardInstanceIds is {Count: > 1}) multi++; });
                if (trial.Value>0) wins++;
                if (trial.Value<0) losses++;
                net[j]+=trial.Value;
                invalid+=trial.Rejected;
                actions+=trial.Commands;
                longest=Math.Max(longest,trial.Commands);
            }
            lock (sync)
            {
                active.UnionWith(seen);
                timings.AddRange(times);
                games+=pairs*2;
            }
            return new(plan,wins,losses,pairs*2,invalid,actions,multi,longest,net);
        }
        var grids = prior.Select(w => ChallengePlans(w).Distinct().ToArray()).ToArray();
        var screen = grids.Select(row => new Trial[row.Length]).ToArray();
        Parallel.ForEach(grids.SelectMany((row,i) => row.Select((plan,j) => (i,j,plan))),parallel,
            e => screen[e.i][e.j] = Play(e.i,e.plan,prior,0,10));
        File.WriteAllText(Path.Join(dest,"screen.json"),JsonSerializer.Serialize(screen,Json));
        static IEnumerable<Trial> Best(IEnumerable<Trial> data) => data.OrderByDescending(t=>t.Net)
            .ThenBy(t=>t.Rejected/(double)t.Commands);
        var leaders = screen.Select(row => Best(row).First().Plan).ToArray();
        var finalists = screen.Select((row,i) => Best(row).Where(t=>t.Plan!=prior[i]).Take(3)
            .Select(t=>t.Plan).Prepend(prior[i]).ToArray()).ToArray();
        var gate = finalists.Select(row => new Trial[row.Length]).ToArray();
        Parallel.ForEach(finalists.SelectMany((row,i)=>row.Select((plan,j)=>(i,j,plan))),parallel,
            e => gate[e.i][e.j] = Play(e.i,e.plan,leaders,1000,30));
        File.WriteAllText(Path.Join(dest,"qualifying.json"),JsonSerializer.Serialize(gate,Json));
        var chosen = gate.Select(row => Best(row).First().Net > row[0].Net ? Best(row).First().Plan : row[0].Plan).ToArray();
        // No objective based on mimicking a person or capping the strongest master.
        // Compare against each of the other five old and selected decks plus the previous mirror.
        var results = new object[6];
        Parallel.For(0,6,parallel,i =>
        {
            Trial[] Assess(Weights w) => [Play(i,w,prior,2000,40),Play(i,w,chosen,3000,40),Play(i,w,prior,4000,20,true)];
            var before=Assess(prior[i]);
            var after=Assess(chosen[i]);
            var oldNet=before.Sum(x=>x.Net);
            var newNet=after.Sum(x=>x.Net);
            bool use = newNet>oldNet;
            results[i] = new { master=Masters[i], before, after, oldNet, newNet, use };
            var export = new { policy.VersionId, selection = new {deck=picks[i].Deck}, model=models[i],
                baseline=prior[i], candidate=use ? chosen[i] : prior[i], before=oldNet, after=newNet };
            File.WriteAllText(Path.Join(dest,Masters[i]+".json"),JsonSerializer.Serialize(export,Json));
        });
        timings.Sort();
        Assert.True(active.SetEquals(policy.DisasterCardIds));
        var report = new { games, seed, results, decisionP95=timings[timings.Count*95/100] };
        File.Copy(Path.Join(root,"season.json"),Path.Join(dest,"season.json"));
        Assert.NotNull(L12RankedBots.Load(Catalog,dest));
        File.WriteAllText(Path.Join(dest,"result.json"),JsonSerializer.Serialize(report,Json));
    }
}
