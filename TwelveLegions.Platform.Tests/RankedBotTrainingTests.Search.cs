using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    [Fact]
    public void FinishUsesDamageAndRechecksTheLegalTargetList()
    {
        var game=new L12GameEngine(Catalog,"finite","test",17,["A","B"],new int[]{0,0},skipPreparation:true);
        var view=game.SnapshotFor(0) with { LegalAttackTargets=new() { ["a"]=["master"], ["b"]=["master"] } };
        var big=Unit("a",7000);
        var strong=Unit("b",2000);
        strong.HasStrongAttack=true;
        Assert.Equal("b",FindFinish(view,[big,strong],2,2,1)!.CardInstanceId);
        Assert.NotNull(FindFinish(view,[big,strong],3,2,1));
        Assert.Null(FindFinish(view,[big,strong],4,2,1));
        view.LegalAttackTargets.Remove("b");
        Assert.Null(FindFinish(view,[big,strong],2,2,1));
    }

    [Fact]
    public void CounterRiskUsesPublicCoverageOnly()
    {
        var game=new L12GameEngine(Catalog,"counter","test",19,["A","B"],new int[]{0,0},skipPreparation:true);
        var other=game.State.Players[1];
        var model=new Model([],[],[],[],[],[],50,30,20,CounterRates:new() { [other.MasterId]=66 });
        Assert.Equal(0,ResponseRisk(game.SnapshotFor(0),model));
        var cover=Unit("hidden",2000);
        cover.Hidden=true;
        other.Field[1][0]=cover;
        Assert.Equal(66,ResponseRisk(game.SnapshotFor(0),model));
        var replaced=Unit("unknown",8000);
        replaced.Hidden=true;
        other.Field[1][0]=replaced;
        Assert.Equal(66,ResponseRisk(game.SnapshotFor(0),model));
    }

    [Fact]
    public void TurnPlanningProtectsAffordableDefenseButAllowsAnEmptyBoardToDeploy()
    {
        var small=Unit("small",1000);
        var large=Unit("large",6000);
        var foe=Unit("foe",5000);
        var model=new Model(new() { [large.CardId]=45 },[],[],[],[],[],50,30,20,new() { [large.CardId]=40 });
        Assert.True(Redraw(large,model,Baseline));
        Assert.False(Redraw(large,model,Baseline with {Read=1}));
        Assert.Null(SaveForNextTurn([small,large],[foe],1,5,6,0,model,1));
        Assert.Equal("large",SaveForNextTurn([small,large],[foe],1,5,6,1,model,1));
    }

    [Fact]
    public void ASharedRelicChoiceAndAnUnavailableRearSlotAreNotRetried()
    {
        var game=new L12GameEngine(Catalog,"costs","test",20,["A","B"],new int[]{0,0},skipPreparation:true);
        var p=game.State.Players[0];
        game.State.Phase=L12Phase.Main;
        game.State.ActivePlayer=0;
        p.Hand.Clear();
        p.TemporaryMorale=10;
        var relic=new L12CardInstance { InstanceId="sword", CardId="S01-0417", Name="sword", Faction="gaotianyuan",
            CardType="artifact", Abilities=[new("kusanagiStrong","strong")] };
        p.Relic=relic;
        p.Field[0][0]=new L12CardInstance { InstanceId="ally", CardId="S01-0401", Name="ally", Faction="gaotianyuan",
            CardType="legion", Troops=2000, BaseTroops=2000 };
        var model=new Model([],[],[],[],[],[],50,30,20);
        var memory=new Memory();
        var view=game.SnapshotFor(0);
        memory.Begin(view.TurnSerial);
        memory.Record(new("activateAbility","sword",Ability:"kusanagiDebuff"),view);
        L12Command Pick(Weights w)=>Decide(Catalog,view,model,w,memory);
        var plan=Baseline with {Depth=1,Sequence=1};
        Assert.Equal("kusanagiStrong",Pick(Baseline with {Sequence=1}).Ability);
        Assert.NotEqual("kusanagiStrong",Pick(plan).Ability);

        p.Relic=null;
        p.Hand.Add(new L12CardInstance { InstanceId="ranged",CardId="S01-0214", Name="ranged", Faction="taiyangcheng",
            CardType="legion", BaseTroops=3000,Troops=3000 });
        game.State.ActiveDisaster=new L12CardInstance { InstanceId="land",CardId="S01-DS03",
            Name="land", Faction="universal", CardType="destruction" };
        view=game.SnapshotFor(0);
        var command=Pick(plan with {Sequence=2});
        Assert.Equal("ranged",command.CardInstanceId);
        Assert.Equal(0,command.Row);
    }

    [Fact]
    public void ThreeStepSearchPlaysBothSidesUsingRealLegalityAndHiddenHandChecks()
    {
        var start=DateTimeOffset.Parse("2027-01-01T00:00:00+08:00");
        var rules=L12OperationsPolicyDefaults.FromCatalog(Catalog);
        var policy=Policy(new Draft("league",1,"draft",start,start.AddDays(15),rules.DisasterCardIds.ToArray(),[]));
        var model=new Model([],[],[],[],[],[],50,30,20,[],[]);
        var picks=Catalog.PresetDecks.Where(d=>L12DeckValidator.TryValidatePreset(Catalog,d,out _))
            .Take(2).Select(d=>new Selection(d,0,0,[],[])).ToArray();
        Weights[] pool=[Baseline with { Finish=1,Depth=2,Read=1,Future=1,Sequence=1 },
            Baseline with { Finish=2,Depth=1,Read=2,Future=2,Sequence=2 }];
        for(int seat=0;seat<2;seat++)
        {
            var stats=new Attempts();
            var result=Spar(policy,picks,[model,model],0,1,seat,99014,pool[0],[],[],pool,attempts:stats);
            Assert.InRange(stats.Commands,1,result.Commands);
            Assert.InRange(stats.Errors.Values.Sum(),0,result.Rejected);
        }
    }

    [Fact]
    public void DeploymentOnlySearchReservesBothManaAndSlots()
    {
        var one=Unit("one",4000);
        var two=Unit("two",4000);
        var big=Unit("big",6000);
        one.PlayCost=two.PlayCost=2;
        big.PlayCost=4;
        var model=new Model([],[],[],[],[],[],50,30,20);
        var plan=Baseline with {Depth=3};
        object?[][] board=[[null,null],[null,null]];
        L12Command? Choose(int available)=>DeploymentOrder([big,one,two],board,available,5,model,plan,null,0);
        Assert.Equal("one",Choose(4)!.CardInstanceId);
        Assert.Null(Choose(1));
        board[0][0]=new object();
        Assert.Equal("big",Choose(4)!.CardInstanceId);
        Assert.Equal(1,Choose(4)!.Slot);
        Assert.Equal("one",SaveForNextTurn([one],[],5,3,4,2,model,3));
        Assert.Null(SaveForNextTurn([one],[],5,3,4,0,model,3));
    }
}
