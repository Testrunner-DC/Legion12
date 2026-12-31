using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    [Fact]
    public void ATransformedMasterAttacksUsingOnlyCurrentLegalEdges()
    {
        var game=new L12GameEngine(Catalog,"return","test",52,["A","B"],new int[]{0,0},skipPreparation:true);
        game.State.Phase=L12Phase.Main;
        game.State.ActivePlayer=0;
        var wukong=new L12CardInstance { InstanceId="staff", CardId="S02-01M1", CardType="master",
            Name="Sun",Faction="tianting",IsMasterLegion=true,BaseTroops=3000,Troops=3000 };
        var target=Unit("target",2000);
        var view=game.SnapshotFor(0) with {LegalAttackTargets=new() { ["staff"]=["target","master"] }};
        ((object?[][])((dynamic)view.Players[0]).field)[0][0]=wukong;
        ((object?[][])((dynamic)view.Players[1]).field)[0][0]=target;
        var model=new Model([],[],[],[],[],[],50,30,20);
        var plan=Baseline with { Rhythm=1,Finish=1 };
        var move=Decide(Catalog,view,model,plan,new());
        Assert.Equal("attack",move.Type);
        Assert.Equal("staff",move.CardInstanceId);
        Assert.Equal("master",move.Target?.Type);
        view.LegalAttackTargets["staff"]=["target"];
        Assert.Equal("legion",Decide(Catalog,view,model,plan,new()).Target?.Type);
        view.LegalAttackTargets.Clear();
        Assert.Null(MasterStrike(view,[wukong],[target],1,2,false));
        wukong.IsMasterLegion=false;
        Assert.False(BattleUnit(wukong));
    }

    [Fact]
    public void CoveredLegionsAreNotTargetsAndFieldSwordsAreUnits()
    {
        var hidden=Unit("covered",2000);
        hidden.Hidden=true;
        Assert.False(BattleUnit(hidden));
        var sword=new L12CardInstance {InstanceId="s",CardId="S01-0417",CardType="artifact",
            Faction="gaotianyuan",Name="sword"};
        Assert.True(BattleUnit(sword));
        sword.Hidden=true;
        Assert.False(BattleUnit(sword));
    }

    [Fact]
    public void ReturnTappedMoraleFirstAndKeepEnoughForReset()
    {
        var g=new L12GameEngine(Catalog,"funds","test",50,["A","B"],new int[]{0,0},skipPreparation:true);
        var me=g.State.Players[0];
        me.Morale.Clear();
        for (int i=0;i<6;i++) me.Morale.Add(new L12MoraleCard {InstanceId="m"+i,CardId="S01-01R1",Tapped=i>=3});
        me.Relic=new L12CardInstance {InstanceId="pot",CardId="S02-0104",Name="pot",CardType="artifact",Faction="tianting"};
        g.State.Players[1].Hp=1;
        var v=g.SnapshotFor(0);
        string[] options=me.Morale.Select(c=>c.InstanceId).ToArray();
        Assert.Equal(["m3","m4"],TransformPayment(v,options,6,false));
        Assert.Equal(["m3","m4","m5"],TransformPayment(v,options,6,true));
        Assert.Null(TransformPayment(v,["m4"],6,true));
        var memory=new Memory();
        memory.Begin(v.TurnSerial);
        memory.Record(new("activateAbility","pot",Ability:"shennongReset"),v);
        Assert.True(memory.ResetTried);
        memory.Record(new("activateAbility","master-0",Ability:"wukongTransform"),v);
        Assert.False(memory.ResetTried);
    }

    [Fact]
    public void TheSecondVisibleAttackerChangesDefenseAndCannotBeCountedTwice()
    {
        var g=new L12GameEngine(Catalog,"risk","test",51,["A","B"],new int[]{0,0},skipPreparation:true);
        var attack=new L12PendingDefense { AttackerPlayer=1,AttackerInstanceId="a",Target=new("master"),MasterDamage=1 };
        var view=g.SnapshotFor(0);
        var row=((object?[][])((dynamic)view.Players[1]).field)[0];
        row[0]=Unit("a",4000);
        Assert.False(GuardNow(view,attack,2));
        var other=Unit("b",2000);
        row[1]=other;
        Assert.True(GuardNow(view,attack,2));
        other.Hidden=true;
        Assert.False(GuardNow(view,attack,2));
        attack.SureHit=true;
        Assert.False(GuardNow(view,attack,1));
    }

    [Fact]
    public void FollowWeightsNeedAPreviousPlayAndAnEnabledPolicy()
    {
        var card=Unit("next",2000);
        var model=new Model([],[],[],[],[],[],50,30,20,Follow:new(){ ["a>"+card.CardId]=16 });
        Assert.Equal(0,FollowBonus(model,Baseline,"a",card));
        var plan=Baseline with { Rhythm=2 };
        Assert.Equal(0,FollowBonus(model,plan,null,card));
        Assert.Equal(16,FollowBonus(model,plan,"a",card));
    }
}
