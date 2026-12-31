using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    private static BattleRates Rates(int n) =>
        new([n,n,n],Enumerable.Repeat(n,12).ToArray(),Enumerable.Repeat(n,12).ToArray());

    [Fact]
    public void BattleFrequenciesAreBoundedAndBucketed()
    {
        var rates=Rates(50) with { Block=Enumerable.Range(0,12).ToArray() };
        Assert.True(rates.Valid);
        Assert.Equal(0,rates.Guard(2000,1));
        Assert.Equal(6,rates.Guard(4000,3));
        Assert.Equal(11,rates.Guard(5000,8));
        Assert.False((rates with {Face=[0,1]}).Valid);
        Assert.False((rates with {OpposingBlock=null!}).Valid);
        Assert.False(Rates(101).Valid);
        Assert.False(Rates(-1).Valid);
    }

    [Fact]
    public void BattleGuardPriorCannotOverrideLethalOrSureHit()
    {
        var model=new Model([],[],[],[],[],[],50,30,20);
        var d=new L12PendingDefense { AttackerPlayer=1,AttackerInstanceId="x",Target=new("master"),
            AttackValue=5000,MasterDamage=2 };
        L12CardInstance[] hand=[Unit("a",2000),Unit("b",3000)];
        Assert.Equal(2,GuardChoice(hand,d,2,model,Rates(0)).Count);
        Assert.Empty(GuardChoice(hand,d,7,model,Rates(0)));
        Assert.Equal(2,GuardChoice(hand,d,7,model,Rates(100)).Count);
        d.DefenseExtraDiscardRequired=1;
        Assert.Empty(GuardChoice(hand,d,2,model,Rates(100)));
        d.DefenseExtraDiscardRequired=0;
        d.SureHit=true;
        Assert.Empty(GuardChoice(hand,d,2,model,Rates(100)));
    }

    [Fact]
    public void GuardReservesForVisibleStrongAttacksButAllowsFirstDeployment()
    {
        var threat=Unit("foe",3000);
        var guard=Unit("a",3000);
        Assert.Null(GuardReserve([guard],[threat],3,1,Rates(100)));
        threat.HasStrongAttack=true;
        Assert.Equal("a",GuardReserve([guard],[threat],3,1,Rates(100)));
        Assert.Null(GuardReserve([guard],[threat],3,0,Rates(100)));
        threat.Hidden=true;
        Assert.Null(GuardReserve([guard],[threat],1,1,Rates(100)));
    }

    [Fact]
    public void AttackPreferencesRespectHiddenHandAndCurrentLegalTargets()
    {
        var game=new L12GameEngine(Catalog,"combat-rates","test",25,["A","B"],new int[]{0,0},skipPreparation:true);
        var other=game.State.Players[1];
        other.Hand.Clear();
        other.Hand.Add(Unit("secret",7000));
        var rates=Rates(0) with {Face=[100,100,100]};
        L12Command? Pick(string[] targets, BattleRates prior)
        {
            var view=game.SnapshotFor(0) with { LegalAttackTargets=new(){["a"]=targets} };
            return ChooseAttack(view,[Unit("a",2000)],[Unit("b",2000)],7,2,3,false,prior);
        }
        Assert.Equal("master",Pick(["master","b"],rates)!.Target!.Type);
        other.Hand[0]=Unit("different",1000);
        Assert.Equal("master",Pick(["master","b"],rates)!.Target!.Type);
        Assert.Equal("legion",Pick(["master","b"],Rates(0))!.Target!.Type);
        Assert.Equal("legion",Pick(["b"],rates)!.Target!.Type);
    }
}
