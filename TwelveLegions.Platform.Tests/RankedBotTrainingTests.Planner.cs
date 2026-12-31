using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    [Fact]
    public void FactionPlansConsumeTheActingSeatProjection()
    {
        var game=new L12GameEngine(Catalog,"power","test",150,["A","B"],new int[]{0,0},skipPreparation:true);
        game.State.Phase=L12Phase.Main;
        game.State.ActivePlayer=0;
        var player=game.State.Players[0];
        player.Hand.Clear();
        player.TemporaryMorale=5;
        var view=game.SnapshotFor(0);
        var model=new Model([],[],[],[],[],[],50,30,20);
        var memory=new Memory();
        Assert.NotEqual("faction-0",Decide(Catalog,view,model,Baseline,memory).CardInstanceId);
        var plan=Baseline with { Planner=16 };
        var ability=Decide(Catalog,view,model,plan,memory);
        Assert.Equal("faction-0",ability.CardInstanceId);
        memory.Record(ability,view);
        Assert.NotEqual(ability.Ability,Decide(Catalog,view,model,plan,memory).Ability);
    }

    [Fact]
    public void OneBlockDoesNotCoverTwoAttacksOrSureHit()
    {
        Assert.True(ReplyRisk(2,5000,[],[3000],[2],[false])<1);
        Assert.True(ReplyRisk(2,5000,[],[3000],[2],[true])>4);
        Assert.True(ReplyRisk(1,5000,[],[3000,3000],[1,1],[false,false])>4);
        Assert.Equal(0d,ReplyRisk(1,0,[],[0],[2],[true]));
        Assert.True(ReplyRisk(7,0,[3000],[4000],[1],[false])>ReplyRisk(7,0,[5000],[4000],[1],[false]));
    }

    [Fact]
    public void ProjectedLethalChangesTheAttackWithoutReadingRivalHand()
    {
        var game=new L12GameEngine(Catalog,"reply","test",151,["A","B"],new int[]{0,0},skipPreparation:true);
        game.State.Players[0].Hp=1;
        game.State.Players[0].Hand.Clear();
        var me=Unit("mine",4000);
        var foe=Unit("danger",3000);
        var value=new double[Position.Width];
        value[1]=1;
        string? Pick(bool enabled, string[] edges)
        {
            var view=game.SnapshotFor(0) with { LegalAttackTargets=new() { ["mine"]=edges } };
            ((object?[][])((dynamic)view.Players[0]).field)[0][0]=me;
            ((object?[][])((dynamic)view.Players[1]).field)[0][0]=foe;
            return SearchCombat(view,[me],[foe],value,1,reply:enabled)?.Target?.Type;
        }
        Assert.Equal("master",Pick(false,["master","danger"]));
        Assert.Equal("legion",Pick(true,["master","danger"]));
        game.State.Players[1].Hand[0]=Unit("secret",9000);
        Assert.Equal("legion",Pick(true,["master","danger"]));
        Assert.Equal("master",Pick(true,["master"]));
        Assert.Equal(4000,me.CurrentTroops);
        Assert.Equal(3000,foe.CurrentTroops);
    }

    [Fact]
    public void SuppressionPrefersReachablePowerWithinOfferedTargets()
    {
        var game=new L12GameEngine(Catalog,"silence","test",154,["A","B"],new int[]{0,0},skipPreparation:true);
        var view=game.SnapshotFor(0);
        ((object?[][])((dynamic)view.Players[0]).field)[0][0]=Unit("mine",3000);
        var field=((object?[][])((dynamic)view.Players[1]).field)[0];
        field[0]=Unit("big",4000);
        field[1]=Unit("small",2000);
        field[2]=Unit("tiny",1000);
        Assert.Equal("small",SuppressionTarget(view,["big","small","tiny"]));
        Assert.Equal("big",SuppressionTarget(view,["big"]));
        Assert.Null(SuppressionTarget(view,["mine"]));
    }

    [Fact]
    public void AComboNeedsEnoughMoraleAndTwoFreeSlots()
    {
        var a=Unit("a",3000);
        var b=new L12CardInstance { InstanceId="b", CardId="S01-0214", Name="other",
            CardType="legion", Faction="egypt", BaseTroops=4000, Troops=4000 };
        a.PlayCost=b.PlayCost=2;
        var model=new Model([],[],new() { ["S01-0212>S01-0214"]=32 },[],[],[],50,30,20);
        object?[][] field=[[null,null],[null,null]];
        L12Command? Pick(int mana)=>DeploymentOrder([b,a],field,mana,5,model,
            Baseline with { Planner=2, Depth=2 },null,0);
        Assert.Equal("a",Pick(4)!.CardInstanceId);
        Assert.Equal("b",Pick(3)!.CardInstanceId);
        field[0][0]=new object();
        Assert.Equal("b",Pick(4)!.CardInstanceId);
        Assert.Null(Pick(1));
    }
}
