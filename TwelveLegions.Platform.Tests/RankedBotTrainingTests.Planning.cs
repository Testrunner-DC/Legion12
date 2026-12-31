using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    [Fact]
    public void SaveAnAffordableBlockerWithoutAbandoningAnEmptyField()
    {
        L12CardInstance[] hand = [Unit("large",6000),Unit("match",4000),Unit("small",1000)];
        L12CardInstance[] foes = [Unit("enemy",4000)];
        Assert.Null(ReserveBlocker(hand,foes,1,0,2));
        Assert.Null(ReserveBlocker(hand,foes,1,1,0));
        Assert.Null(ReserveBlocker(hand,foes,4,1,2));
        Assert.Null(ReserveBlocker(hand,[Unit("enemy",7000)],1,1,2));
        Assert.Equal("match",ReserveBlocker(hand,foes,2,1,1));
    }

    [Fact]
    public void PlanTwoAttacksAndRecheckTargetsWithoutUsingPrivateIdentities()
    {
        var game = new L12GameEngine(Catalog,"plan","test",43,["A","B"],new int[]{0,0},skipPreparation:true);
        var opponent = game.State.Players[1];
        opponent.Hand.Clear();
        opponent.Hand.Add(Unit("secret",1000));
        L12CardInstance[] own = [Unit("flex",6000),Unit("fixed",5000)];
        L12CardInstance[] foes = [Unit("big",4000),Unit("small",2000)];
        L12GameSnapshot View() => game.SnapshotFor(0) with { LegalAttackTargets = new()
        {
            ["flex"] = ["big","small"], ["fixed"] = ["big"]
        }};
        var position = View();
        Assert.Equal("big",ChooseAttack(position,own,foes,6,2,3,false)!.Target!.InstanceId);
        var first = PlanAttacks(position,own,foes,6,2,2,false)!;
        Assert.Equal("fixed",first.CardInstanceId);
        opponent.Hand[0]=Unit("different",9000);
        Assert.Equal(first,PlanAttacks(View(),own,foes,6,2,2,false));
        position.LegalAttackTargets.Remove("fixed");
        position.LegalAttackTargets["flex"] = ["small"];
        Assert.Equal("small",PlanAttacks(position,own,[foes[1]],6,2,2,false)!.Target!.InstanceId);
        position.LegalAttackTargets["flex"] = ["master","small"];
        Assert.Equal("master",PlanAttacks(position,own,foes,1,2,2,true)!.Target!.Type);
        Assert.Null(PlanAttacks(position,own,foes,2,2,2,true));
    }

    [Fact]
    public void PublicBlockRiskCanChangeAttackWithoutKnowingTheHand()
    {
        var game = new L12GameEngine(Catalog,"risk","test",44,["A","B"],new int[]{0,0},skipPreparation:true);
        var hand = game.State.Players[1].Hand;
        hand.Clear();
        L12Command Choose() => PlanAttacks(game.SnapshotFor(0) with
            {LegalAttackTargets = new() {["attacker"]=["master","target"]}},
            [Unit("attacker",2000)],[Unit("target",2000)],7,2,1,false)!;
        Assert.Equal("master",Choose().Target!.Type);
        hand.AddRange([Unit("one",2000),Unit("two",1000),Unit("three",2000)]);
        for (int i=0;i<3;i++)
        {
            var trap=Unit("covered"+i,0);
            trap.Hidden=true;
            game.State.Players[1].Field[1][i]=trap;
        }
        Assert.Equal("legion",Choose().Target!.Type);
    }

    [Fact]
    public void UseProjectedTargetsAndSpentMoraleForMasterChoices()
    {
        var g = new L12GameEngine(Catalog,"plans","test",17,["A","B"],new int[]{0,0},skipPreparation:true);
        var owner=g.State.Players[0];
        owner.Morale.Clear();
        for(int i=0;i<6;i++)
            owner.Morale.Add(new L12MoraleCard {InstanceId="m"+i,CardId="S01-01R1",Tapped=i>=3});
        var other=g.State.Players[1];
        other.Hp=5;
        other.Field[0][0]=Unit("weak",1000);
        other.Field[0][1]=Unit("threat",4000);
        var model=new Model([],[],[],[],[],[],0,0,0);
        var plan=Baseline with {Sequence=2};
        List<string>? Choose(string source,string[] ids,int min,int max) =>
            PlanPrompt(Catalog,g.SnapshotFor(0),plan,model,source,"active-target",ids,min,max,new Dictionary<string,string>());
        Assert.Equal(["threat"],Choose("S01-01M2",["weak","threat"],0,1));
        Assert.Equal(["weak"],Choose("S01-01M2",["weak"],0,1));
        Assert.Equal(["m3","m4","m5","m0"],Choose("S02-01M1",owner.Morale.Select(c=>c.InstanceId).ToArray(),2,6));
        Assert.Equal(["m1","m2"],Choose("S02-01M1",["m2","m1"],2,2));
        other.Hand.Clear();
        Assert.Equal(["threat"],Choose("S01-01M2",["weak","threat"],0,1));
    }

    [Fact]
    public void ConsiderUnobservedCountersAndPreserveTheLastDiscardForDanger()
    {
        var model=new Model([],[],[],[],[],[],0,0,0);
        var card=new L12CardInstance {InstanceId="c",CardId="S01-0016",CardType="tactic",
            Name="counter",Faction="neutral",IsCounterTactic=true};
        Assert.Equal(0,CounterValue(card,model,0,true,1,1));
        Assert.True(CounterValue(card,model,1,false,3,4)>0);
        Assert.Equal(0,CounterValue(card,model,2,false,3,4));
        Assert.True(CounterValue(card,model,2,true,3,4)>0);
        Assert.True(CounterValue(card,model,2,false,1,1)>0);
        var g = new L12GameEngine(Catalog,"guard","test",18,["A","B"],new int[]{0,0},skipPreparation:true);
        foreach (string[] offered in new[] { new[]{"pass"}, new[]{"missing","pass"} })
            Assert.Equal(["pass"],PlanPrompt(Catalog,g.SnapshotFor(0),Baseline with {Counters=2},
                model,null,"response",offered,1,1,new Dictionary<string,string>()));
        g.State.Players[0].Graveyard.Add(Unit("guard",2000));
        List<string>? Select(string[] options) => PlanPrompt(Catalog,g.SnapshotFor(0),Baseline with {Counters=2},
            model,"S01-0223","optional-card",options,1,1,new Dictionary<string,string>());
        Assert.Equal(["guard"],Select(["mode:none","guard"]));
        Assert.Null(Select(["mode:none"]));
    }

    [Fact]
    public void SequenceAndCounterPlansCompleteRealGamesWithOnlyPlayerViews()
    {
        var config = L12OperationsPolicyDefaults.FromCatalog(Catalog);
        var date=DateTimeOffset.Parse("2027-01-01T00:00:00+08:00");
        var policy=Policy(new Draft("sandbox",1,"draft",date,date.AddDays(10),config.DisasterCardIds.ToArray(),[]));
        var model=new Model([],[],[],[],[],[],50,20,10);
        var picks=Catalog.PresetDecks.Where(d=>L12DeckValidator.TryValidatePreset(Catalog,d,out _)).Take(2).Select(d=>new Selection(d,0,0,[],[])).ToArray();
        var plans=new[]{Baseline with {Sequence=1,Counters=2,Lookahead=1},Baseline with {Sequence=2,Counters=1,Lookahead=2}};
        for(int seat=0;seat<2;seat++)
            Assert.True(Spar(policy,picks,[model,model],0,1,seat,99001,plans[0],[],[],plans).Commands>0);
    }


    private static IEnumerable<Weights> PlanningCandidates(Weights previous, bool guards, bool sequences)
    {
        yield return previous;
        if (sequences)
        {
            foreach (int sequence in new[] {0,1,2})
            foreach (int counters in new[] {0,1,2})
                yield return previous with {Sequence=sequence, Counters=counters};
            yield break;
        }
        foreach (int depth in new[]{0,1,2})
        foreach (int reserve in new[]{0,1,2})
        {
            var plan = previous with {Lookahead=depth, Reserve=reserve};
            yield return plan;
            if (guards)
            {
                yield return plan with {GuardTempo=1, Defense=3};
                yield return plan with {GuardTempo=2, Defense=2, Economy=1};
            }
        }
    }

    // Local, opt-in comparison. Keep each generation's seats and seeds fixed while
    // comparing plans. Only a net improvement on new deals can replace a plan.
    [Fact]
    public void TrainAgainstFrozenGenerations()
    {
        if (Environment.GetEnvironmentVariable("L12_PLANNING_SOURCE") is not { } root) return;
        string archive = Environment.GetEnvironmentVariable("L12_PLANNING_HISTORY")!;
        string dest = Environment.GetEnvironmentVariable("L12_PLANNING_OUTPUT")!;
        bool sequences = Environment.GetEnvironmentVariable("L12_TRAIN_SEQUENCES") == "1";
        int seed = sequences ? 950000 : 820000;
        Assert.True(Path.IsPathFullyQualified(dest) && !Directory.EnumerateFileSystemEntries(dest).Any());
        var draft = JsonSerializer.Deserialize<Draft>(File.ReadAllText(Path.Join(root,"draft.json")),Json)!;
        var policy = Policy(draft);
        var pool = Assert.IsType<L12RankedBots>(L12RankedBots.Load(Catalog,root));
        var source = L12RankedBots.Ids.Take(Masters.Length).Select(pool.For).ToArray();
        var picks = source.Select(e => new Selection(e.Deck,0,0,[],[])).ToArray();
        var models = source.Select(e => e.Model).ToArray();
        var prior = source.Select(e => e.Weights).ToArray();
        var historical = Assert.IsType<L12RankedBots>(L12RankedBots.Load(Catalog,archive));
        var history = L12RankedBots.Ids.Take(Masters.Length).Select(historical.For).ToArray();
        for (int i=0; i<source.Length; i++)
        {
            Assert.Equal(JsonSerializer.Serialize(source[i].Deck,Json),JsonSerializer.Serialize(history[i].Deck,Json));
            Assert.Equal(JsonSerializer.Serialize(source[i].Model,Json),JsonSerializer.Serialize(history[i].Model,Json));
        }
        var earlier = history.Select(e=>e.Weights).ToArray();
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = 5 };
        var active = new HashSet<string>();
        var timings = new List<double>();
        var sync = new object();
        int games = 0;
        Trial Play(int i, Weights plan, Weights[] rivals, int offset, int pairs)
        {
            var times = new List<double>();
            var seen = new HashSet<string>();
            int wins=0, losses=0, invalid=0, actions=0, multi=0, longest=0;
            var net = new int[pairs];
            for (int j=0; j<pairs; j++)
            for (int seat=0; seat<2; seat++)
            {
                var rival = (i+1+j%5)%6;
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
        var grids = prior.Select((w,i) => PlanningCandidates(w, Masters[i]=="S01-02M3", sequences).Distinct().ToArray()).ToArray();
        Trial[][] Round(Weights[][] pool, Weights[] rivals, int offset, int pairs)
        {
            var trials = pool.Select(row => new Trial[row.Length]).ToArray();
            Parallel.ForEach(pool.SelectMany((row,i)=>row.Select((plan,j)=>(i,j,plan))),parallel,
                e=>trials[e.i][e.j]=Play(e.i,e.plan,rivals,offset,pairs));
            return trials;
        }
        void Write(string name, object value) =>
            File.WriteAllText(Path.Join(dest,name+".json"),JsonSerializer.Serialize(value,Json));
        var screen = Round(grids,prior,0,15);
        Write("screen",screen);
        var finalists = screen.Select(row => row.Skip(1).OrderByDescending(t=>t.Net)
            .ThenBy(t=>t.Rejected/(double)t.Commands).Take(3).Select(t=>t.Plan).Prepend(row[0].Plan).ToArray()).ToArray();
        var leaders = screen.Select(row=>row.MaxBy(t=>t.Net)!.Plan).ToArray();
        var recent = Round(finalists,prior,1000,20);
        var older = Round(finalists,earlier,2000,10);
        var evolving = Round(finalists,leaders,3000,20);
        var chosen = finalists.Select((row,i)=>row[Enumerable.Range(0,row.Length)
            .MaxBy(j=>recent[i][j].Net + older[i][j].Net + evolving[i][j].Net)]).ToArray();
        Write("finalists",new {recent,older,evolving,chosen});
        var results = new object[prior.Length];
        Parallel.For(0,prior.Length,parallel,i=>
        {
            Trial[] Assess(Weights w) => [Play(i,w,prior,4000,30),Play(i,w,earlier,5000,15),Play(i,w,chosen,6000,30)];
            var before = Assess(prior[i]);
            var after = chosen[i]==prior[i] ? before : Assess(chosen[i]);
            int oldNet=before.Sum(t=>t.Net), newNet=after.Sum(t=>t.Net);
            bool use=newNet>oldNet;
            results[i]=new {master=Masters[i],before,after,oldNet,newNet,use};
            // Retain the exact deck, selection metadata and model used to train.
            var file=Path.Join(root,Masters[i]+".json");
            var export=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            export["baseline"]=JsonSerializer.SerializeToNode(prior[i],Json);
            export["candidate"]=JsonSerializer.SerializeToNode(chosen[i],Json);
            export["before"]=oldNet;
            export["after"]=newNet;
            Write(Masters[i],export);
        });
        timings.Sort();
        Assert.True(active.SetEquals(policy.DisasterCardIds));
        File.Copy(Path.Join(root,"season.json"),Path.Join(dest,"season.json"));
        Assert.NotNull(L12RankedBots.Load(Catalog,dest));
        Write("result",new {games,seed,results,decisionP95=timings[timings.Count*95/100]});
    }
}
