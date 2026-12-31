using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Server.L12RankedBotStrategy;

namespace TwelveLegions.Platform.Tests;

public sealed partial class RankedBotTrainingTests
{
    [Fact]
    public void ValueModelIsOptionalButMustBeCompleteAndFiniteWhenUsed()
    {
        Assert.True(L12RankedBots.ValidValue(null,false));
        Assert.False(L12RankedBots.ValidValue(null,true));
        Assert.False(L12RankedBots.ValidValue([1,2],true));
        var coefficients=new double[Position.Width];
        Assert.True(L12RankedBots.ValidValue(coefficients,true));
        foreach (var v in new[] {double.NaN,double.PositiveInfinity,-11})
        {
            coefficients[^1]=v;
            Assert.False(L12RankedBots.ValidValue(coefficients,false));
        }
    }

    [Fact]
    public void CombatSearchUsesOnlyVisibleCardsAndLegalEdges()
    {
        var game=new L12GameEngine(Catalog,"public","test",33,["A","B"],new int[]{0,0},skipPreparation:true);
        var me=Unit("me",4000);
        var foe=Unit("foe",2000);
        var other=game.State.Players[1];
        other.Hand.Clear();
        other.Hand.Add(Unit("secret",5000));
        var weights=new double[Position.Width];
        weights[3]=1;
        (double[],string?) Probe(string[] edges)
        {
            var v=game.SnapshotFor(0) with {LegalAttackTargets=new() {["me"]=edges}};
            // Isolate the projected position from setup-specific continuous modifiers.
            ((object?[][])((dynamic)v.Players[0]).field)[0][0]=me;
            ((object?[][])((dynamic)v.Players[1]).field)[0][0]=foe;
            var x=new double[Position.Width];
            Position.From(v).Encode(x);
            var move=SearchCombat(v,[me],[foe],weights,2);
            return (x,move?.Target?.Type);
        }
        var (original,pick)=Probe(["master","foe"]);
        Assert.Equal("legion",pick);
        Assert.Equal(2,original[4]);
        other.Hand[0]=Unit("another",1000);
        var (changed,second)=Probe(["master","foe"]);
        Assert.Equal(original,changed);
        Assert.Equal(pick,second);
        Assert.Null(Probe(["master"]).Item2);
        weights[1]=5;
        Assert.Equal("master",Probe(["master","foe"]).Item2);
        Assert.Equal(4000,me.Troops);
        Assert.Equal(2000,foe.Troops);
    }

    [Fact]
    public void SearchCanCombineAttacksButNeverSpendsTheSameUnitTwice()
    {
        var game=new L12GameEngine(Catalog,"pair","test",38,["A","B"],new int[]{0,0},skipPreparation:true);
        var a=Unit("first",2000);
        var b=Unit("second",2000);
        a.NextAttackNoLossUses=b.NextAttackNoLossUses=1;
        var target=Unit("other",4000);
        var v=game.SnapshotFor(0) with {LegalAttackTargets=new() {["first"]=["other"]}};
        var field=(object?[][])((dynamic)v.Players[0]).field;
        field[0][0]=a;
        field[0][1]=b;
        ((object?[][])((dynamic)v.Players[1]).field)[0][0]=target;
        var weights=new double[Position.Width];
        weights[3]=1;
        Assert.Null(SearchCombat(v,[a,b],[target],weights,1));
        v.LegalAttackTargets.Add("second",["other"]);
        Assert.Equal("first",SearchCombat(v,[a,b],[target],weights,1)!.CardInstanceId);
        Assert.Equal(1,a.NextAttackNoLossUses);
        Assert.Equal(4000,target.Troops);
    }

    [Fact]
    public void GuardLockedAgainstReadyingIsNotAnAvailableTarget()
    {
        var game=new L12GameEngine(Catalog,"locked","test",40,["A","B"],new int[]{0,0},skipPreparation:true);
        var p=game.State.Players[0];
        game.State.Phase=L12Phase.Main;
        game.State.ActivePlayer=0;
        game.State.TurnSerial=7;
        p.Relic=new L12CardInstance { InstanceId="ankh", CardId="S01-0215", Name="ankh", Faction="taiyangcheng",
            CardType="artifact", Abilities=[new("ankhReady","ready")] };
        var guard=Unit("locked",3000);
        guard.Tapped=true;
        p.Field[0][0]=guard;
        p.Hand.Clear();
        p.Hand.AddRange([Unit("one",1000),Unit("two",2000)]);
        var model=new Model([],[],[],[],[],[],50,30,20);
        L12Command Pick()
        {
            var view=game.SnapshotFor(0);
            var memory=new Memory();
            memory.Begin(view.TurnSerial);
            foreach (var a in (IEnumerable<L12AbilityView>)((dynamic)view.Players[0]).master.abilities)
                memory.Record(new("activateAbility","master-0",Ability:a.Id),view);
            return Decide(Catalog,view,model,Baseline with {GuardTempo=1,CheckCosts=true,Economy=0},memory);
        }
        guard.CannotReadyByEffectUntilTurn=7;
        Assert.NotEqual("ankhReady",Pick().Ability);
        guard.CannotReadyByEffectUntilTurn=6;
        Assert.Equal("ankhReady",Pick().Ability);
    }
}
