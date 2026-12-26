using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    public static IEnumerable<object[]> PromotionPairs()
    {
        foreach (var id in new[] { "S02-0501", "S02-0503", "S02-0505", "S02-0507", "ST05-01" })
        {
            var name = Catalog.Cards[id].NameZh.Replace("·晋升", "", StringComparison.Ordinal);
            var foundation = Catalog.Cards.Values.Single(c => c.NameZh == name && c.CardType == "legion");
            foreach (var actor in new[] { 0, 1 })
                foreach (var change in new[] { "boost", "damage", "reduction", "set", "aura", "spent-aura" })
                    yield return [actor, foundation.Id, id, change];
        }
    }

    [Theory]
    [MemberData(nameof(PromotionPairs))]
    public void PromotionRebuildsTroopsOnTheNewCard(int actor, string id, string upper, string change)
    {
        var game = Round16Game(actor);
        var player = game.State.Players[actor];
        var unit = player.Field[0][0] = OriginCard(game, id, "unit", actor);
        player.Hand.Add(OriginCard(game, upper, "promoted", actor));
        unit.Tapped = true;
        unit.AttacksThisTurn = 1;
        unit.HasShock = true;
        unit.HasStrongAttack = true;
        if (id == "S02-0512") Assert.True(L12StructuredCardRules.HasTaunt(unit, 0));
        if (change == "boost") player.Hand.Add(OriginCard(game, "S01-0118", "march", actor));
        if (change == "damage") L12DerivedStats.ApplyTroopsDamage(unit, 1000);
        if (change == "reduction")
        {
            unit.TimedModifiers.Add(new() { TroopsDelta = -1000, Source = "减兵", ExpiresAfterTurn = game.State.TurnSerial });
            unit.Troops -= 1000;
        }
        if (change == "set")
        {
            unit.PersistentTroopsBeforeOverride = unit.Troops;
            unit.Troops = 3000;
            unit.SetTroopsValue = 3000;
            unit.SetTroopsUntilTurn = game.State.TurnSerial;
        }
        bool hasAura = change is "aura" or "spent-aura";
        if (hasAura)
        {
            player.Field[0][1] = OriginCard(game, "S02-0516", "aura", actor);
            _ = game.SnapshotFor(actor);
            Assert.Equal(unit.BaseTroops + 1000, unit.Troops);
            if (change == "spent-aura")
            {
                L12DerivedStats.ApplyTroopsDamage(unit, 1000);
                Assert.Equal(1000, unit.ContinuousTroopsBonusConsumed);
            }
        }

        var pair = new ReconnectingPair(game);
        List<string>? Select(L12Prompt p) => p.ValidChoices.Contains("unit")
            ? ["unit"] : SelectChoices(game, p, "decline");
        if (change == "boost")
        {
            pair.Resolve(actor, new("playCard", "march"), Select);
            Assert.Equal(unit.BaseTroops + 2000, unit.Troops);
        }
        pair.Resolve(actor, new("playCard", "promoted"), Select);
        var top = player.Field[0][0]!;
        Assert.Equal("promoted", top.InstanceId);
        Assert.Same(unit, Assert.Single(top.AttachedCards));
        Assert.Equal(top.BaseTroops + (hasAura ? 1000 : 0), top.Troops);
        Assert.Equal(0, top.ContinuousTroopsBonusConsumed);
        Assert.Empty(top.TimedModifiers);
        Assert.Null(top.SetTroopsValue);
        Assert.Null(top.PersistentTroopsBeforeOverride);
        Assert.Equal(hasAura ? 1 : 0, top.ContinuousTroopsBonusLayers.Count);
        Assert.True(top.Tapped);
        Assert.Equal(1, top.AttacksThisTurn);
        Assert.Equal(unit.SummonRound, top.SummonRound);
        Assert.True(top.HasShock);
        Assert.True(top.HasStrongAttack);
        if (id == "S02-0512") Assert.False(L12StructuredCardRules.HasTaunt(top, 0));
        pair.Resolve(actor, new("endTurn"), p => SelectChoices(game, p, "decline"));
        var restored = RestoreInteraction(game).State.Players[actor].Field[0][0]!;
        Assert.Equal(top.BaseTroops + (hasAura ? 1000 : 0), restored.Troops);
        Assert.False(restored.HasShock);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PromotionKeepsIndependentTauntUntilItsOriginalExpiry(int actor)
    {
        var game = Round16Game(actor);
        var player = game.State.Players[actor];
        var unit = player.Field[0][0] = OriginCard(game, "S02-0512", "unit", actor);
        player.Hand.Add(OriginCard(game, "ST05-01", "top", actor));
        unit.TauntUntilTurn = int.MaxValue;
        unit.TauntExpiresAtPlayerTurnEnd = actor;
        unit.TauntGrantedTurnSerial = game.State.TurnSerial;
        var pair = new ReconnectingPair(game);
        List<string>? Select(L12Prompt p) => p.ValidChoices.Contains("unit")
            ? ["unit"] : SelectChoices(game, p, "decline");
        pair.Resolve(actor, new("playCard", "top"), Select);
        var top = player.Field[0][0]!;
        Assert.Equal("top", top.InstanceId);
        Assert.True(L12StructuredCardRules.HasTaunt(top, 0));
        Assert.True(L12StructuredCardRules.HasTaunt(top, 1));
        pair.Resolve(actor, new("endTurn"), Select);
        Assert.True(L12StructuredCardRules.HasTaunt(top, 0));
        pair.Resolve(1 - actor, new("endTurn"), Select);
        pair.Resolve(actor, new("endTurn"), Select);
        Assert.False(L12StructuredCardRules.HasTaunt(top, 0));
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    [InlineData(0, true, false)]
    [InlineData(1, true, false)]
    [InlineData(0, true, true)]
    [InlineData(1, true, true)]
    public void PromotionKeepsAttackEligibilityAndReturnsBothCards(int actor, bool fresh, bool charge)
    {
        var game = Round16Game(actor);
        var player = game.State.Players[actor];
        var unit = player.Field[0][0] = OriginCard(game, "S02-0504", "unit", actor);
        unit.SummonRound = game.State.Round - (fresh ? 0 : 1);
        unit.HasCharge = charge;
        var ally = player.Field[0][2] = OriginCard(game, "S01-0003", "ally", actor);
        player.Hand.Add(OriginCard(game, "S02-0503", "promoted", actor));
        player.Hand.Add(OriginCard(game, "S01-0118", "march", actor));
        player.Hand.Add(OriginCard(game, "S01-0009", "transfer", actor));
        List<string>? Select(L12Prompt p) => p.ValidChoices.Contains("unit")
            ? ["unit"] : SelectChoices(game, p, "decline");
        ResolveOriginCommand(game, actor, new("playCard", "march"), Select);
        L12DerivedStats.ApplyTroopsDamage(unit, 1000);
        Assert.Equal(5000, unit.Troops);
        var pair = new ReconnectingPair(game);
        pair.Resolve(actor, new("playCard", "promoted"), Select);
        var top = player.Field[0][0]!;
        Assert.Equal(8000, top.Troops);
        Assert.False(top.Tapped);
        Assert.Equal(charge, top.HasCharge);
        var attack = new L12Command("attack", "promoted", Target:new("master"));
        var branch = new ReconnectingPair(RestoreInteraction(game));
        branch.Step(actor, attack, !fresh || charge);
        var returned = false;
        pair.Resolve(actor, new("playCard", "transfer"), p =>
        {
            if (p.ValidChoices.Contains("promoted") && !returned)
            {
                returned = true;
                return ["promoted"];
            }
            return p.ValidChoices.Contains("ally") ? ["ally"] : null;
        });
        Assert.Null(player.Field[0][0]);
        Assert.Equal(ally.BaseTroops + 2000, ally.Troops);
        foreach (var key in new[] { "promoted", "unit" })
        {
            var card = Assert.Single(player.Hand, c => c.InstanceId == key);
            Assert.Empty(card.AttachedCards);
            Assert.Empty(card.TimedModifiers);
            Assert.Equal(card.BaseTroops, card.Troops);
        }
    }
}
