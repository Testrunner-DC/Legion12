using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    [Theory]
    [InlineData("S01-0016", "S02-0517")]
    [InlineData("S01-0019", "ST05-03")]
    [InlineData("S01-0224", "S01-0213")]
    [InlineData("S02-0106", "S01-0316")]
    public void BloodEagleDeclarationAfterSeveralDeathsMatchesRestoredState(string response, string peer)
    {
        var game = CreateGame(Catalog.Cards[response], 41229);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        foreach (var side in game.State.Players)
        {
            foreach (var row in side.Field) Array.Clear(row);
            foreach (var card in side.Hand.Concat(side.Graveyard).Concat(side.Library))
                card.OwnerIndex = side.PlayerIndex;
            side.Morale.RemoveRange(8, 8);
        }
        L12CardInstance Make(string id, string key, int seat)
        {
            var card = Invoke<L12CardInstance>(game, "CreatePlayerCard", id, key, seat);
            card.OwnerIndex = seat;
            card.SummonRound = -1;
            return card;
        }

        opponent.Field[0][0] = Make(peer, "peer", 1);
        opponent.Field[0][1] = Make("S02-0515", "helen", 1);
        opponent.Field[0][2] = Make("S01-0004", "victim", 1);
        player.Field[0][2] = Make("S01-0002", "ally", 0);
        foreach (var (seat, id, slot) in new[] { (1, "S01-0320", 0), (1, "S02-0016", 1), (0, "S01-0019", 1) })
        {
            var trap = Make(id, $"trap-{seat}-{slot}", seat);
            trap.Hidden = true;
            trap.SetRound = 1;
            game.State.Players[seat].Field[1][slot] = trap;
        }
        player.Hand.Add(Make("S02-0011", "arrows", 0));
        player.Hand.Insert(0, Make(response, "focus", 0));
        Assert.True(game.Handle(0, new L12Command("playCard", "focus", Row: 1, Slot: 0)).Accepted);
        Assert.True(game.Handle(0, new L12Command("playCard", "arrows")).Accepted);

        var checkedDeclaration = false;
        for (int i = 0; i < 40 && game.State.PendingPrompts.Count > 0; i++)
        {
            var prompt = game.State.PendingPrompts[0];
            var choices = SelectChoices(game, prompt,
                prompt.Kind == "order" || prompt.SourceCardId == "S02-0011" ? "maximum" : "minimum");
            if (prompt.Kind == "response" && prompt.ValidChoices.Contains("trap-0-1"))
                choices = ["trap-0-1"];
            if (prompt.Continuation == "effect-lethal-replacement")
                choices = ["hand-1-0"];
            var cmd = BuildPromptCommand(prompt, choices);
            var restored = RestoreInteraction(game);
            var result = game.Handle(prompt.PlayerIndex, cmd);
            Assert.True(result.Accepted, result.Error);
            Assert.True(restored.Handle(prompt.PlayerIndex, cmd).Accepted);
            Assert.Equal(game.ComputeStateHash(), restored.ComputeStateHash());
            Assert.Equal(game.SerializeFullState(), restored.SerializeFullState());
            if (prompt.SourceCardId == "S01-0320") checkedDeclaration = true;
        }
        Assert.True(checkedDeclaration);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.Single(opponent.Graveyard, c => c.InstanceId == "trap-1-0");
        Assert.Equal("helen", opponent.Field[0][1]?.InstanceId);
    }

    [Theory]
    [InlineData("S01-01M1", "nonLethal", 4, false)]
    [InlineData("S01-01M1", "nonLethal", 4, true)]
    [InlineData("S01-01M2", "mengpoSilence", 1, false)]
    [InlineData("S01-01M2", "mengpoSilence", 1, true)]
    public void PrideReturnCannotConsumeTheOnlySurchargeResource(string masterId, string ability,
        int count, bool restore)
    {
        var game = CreateGame(Catalog.Cards[masterId], 5534);
        var player = game.State.Players[0];
        foreach (var card in player.Morale) card.Tapped = true;
        player.Morale[0].Tapped = false;
        game.State.ActiveDisaster = Card(Catalog.Cards["S02-DS06"], "pride");
        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: ability)).Accepted);
        if (ability == "mengpoSilence")
        {
            var target = Assert.Single(game.State.PendingPrompts);
            Assert.True(game.Handle(0, BuildPromptCommand(target, ["field-1-0"])).Accepted);
        }
        if (restore) game = RestoreInteraction(game);
        player = game.State.Players[0];
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("active-return-choice", prompt.Continuation);
        var ids = player.Morale.Select(m => m.InstanceId).ToList();
        var bad = BuildPromptCommand(prompt, ids.Take(count).ToList());
        AssertRejectedSubmissionIsAtomic(game, 0, bad, "surcharge");
        Assert.Same(prompt, Assert.Single(game.State.PendingPrompts));
        var cancel = RestoreInteraction(game);
        Assert.True(cancel.Handle(0, BuildPromptCommand(prompt, ["cancel"])).Accepted);
        Assert.Equal(0, cancel.State.Players[0].ReturnedMoraleThisTurn);
        Assert.False(cancel.State.Players[0].Morale[0].Tapped);
        var retry = BuildPromptCommand(prompt, ids.Skip(1).Take(count).ToList());
        Assert.True(game.Handle(0, retry).Accepted);
        Assert.Equal(count, player.ReturnedMoraleThisTurn);
        Assert.Equal(ids.Count - count, player.Morale.Count);
        Assert.True(player.Morale[0].Tapped);
        AssertRejectedSubmissionIsAtomic(game, 0, retry, "duplicate-return");
    }

    [Fact]
    public void RuneGainAndPaymentRespectThreeEvenAfterAnInvalidCheckpoint()
    {
        var tactic = Catalog.Cards["S02-0622"];
        var game = CreateGame(tactic, 1613);
        var player = game.State.Players[0];
        player.SpecialZones.Runes = 2;
        L12S2ZoneOps.GainRunes(player, 2);
        Assert.Equal(3, player.SpecialZones.Runes);
        L12S2ZoneOps.GainRunes(player, 1);
        Assert.Equal(3, player.SpecialZones.Runes);
        player.Hand.Add(Card(tactic, "magic"));
        player.Morale.Clear();
        var target = new L12AttackTarget("legion", "field-1-0");
        var invalid = new L12Command("playCard", "magic", Choice: "runes:4", Target: target);
        AssertRejectedSubmissionIsAtomic(game, 0, invalid, "four-runes");
        var legal = RestoreInteraction(game);
        Assert.True(legal.Handle(0, invalid with { Choice = "runes:3" }).Accepted);
        Assert.Equal(0, legal.State.Players[0].SpecialZones.Runes);

        // Only this corruption probe injects an impossible balance into a checkpoint.
        player.SpecialZones.Runes = 4;
        var restored = RestoreInteraction(game);
        var before = restored.SerializeFullState();
        Assert.False(L12S2ZoneOps.SpendRunes(restored.State.Players[0], 4));
        Assert.Equal(before, restored.SerializeFullState());
        AssertRejectedSubmissionIsAtomic(restored, 0, invalid, "corrupt-rune-balance");
        Assert.True(restored.Handle(0, invalid with { Choice = null }).Accepted);
        var prompt = Assert.Single(restored.State.PendingPrompts);
        Assert.Equal(3, prompt.MaxChoose);
        Assert.DoesNotContain("rune:4", prompt.ValidChoices);
    }

    [Theory]
    [InlineData("runes:4")]
    [InlineData("runes:99")]
    [InlineData("runes:-1")]
    [InlineData("runes:xyz")]
    [InlineData("runes:1|runes:0")]
    [InlineData("runes:2147483648")]
    public void InvalidRuneDeclarationDoesNotSilentlyChangeThePrice(string choice)
    {
        var tactic = Catalog.Cards["S02-0622"];
        var game = CreateGame(tactic, 1612);
        var player = game.State.Players[0];
        player.Morale.RemoveRange(5, player.Morale.Count - 5);
        player.Hand.Add(Card(tactic, "magic"));
        player.SpecialZones.Runes = 1;
        var cmd = new L12Command("playCard", "magic", Choice: choice,
            Target: new L12AttackTarget("legion", "field-1-0"));
        AssertRejectedSubmissionIsAtomic(game, 0, cmd, "invalid-rune-count");
        Assert.True(game.Handle(0, cmd with { Choice = "runes:1" }).Accepted);
        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Equal(3, player.Morale.Count(m => m.Tapped));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    public void InfiltratorKeepsItsOwnerThroughManualPayment(int actor, bool restore)
    {
        var definition = Catalog.Cards["S01-0004"];
        var game = CreateGame(definition, 6420);
        game.State.ActivePlayer = actor;
        var player = game.State.Players[actor];
        var spy = Card(definition, "spy");
        spy.OwnerIndex = actor;
        game.State.Players[1 - actor].Field[0][2] = spy;
        player.TemporaryMorale = 1;
        player.Morale.RemoveRange(2, player.Morale.Count - 2);
        var play = new L12Command("activateAbility", "spy", Ability: "destroyInfiltrator");
        Assert.True(game.Handle(actor, play).Accepted);
        if (restore) game = RestoreInteraction(game);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("active-morale-choice", prompt.Continuation);
        var cancel = RestoreInteraction(game);
        Assert.True(cancel.Handle(actor, BuildPromptCommand(prompt, ["cancel"])).Accepted);
        Assert.All(cancel.State.Players[actor].Morale, m => Assert.False(m.Tapped));
        Assert.Equal("spy", cancel.State.Players[1 - actor].Field[0][2]?.InstanceId);
        player = game.State.Players[actor];
        var cmd = BuildPromptCommand(prompt, player.Morale.Select(m => m.InstanceId).ToList());
        Assert.True(game.Handle(actor, cmd).Accepted);
        Assert.Single(player.Graveyard, c => c.InstanceId == "spy");
        Assert.Null(game.State.Players[1 - actor].Field[0][2]);
        Assert.Equal(1, player.TemporaryMorale);
        Assert.All(player.Morale, m => Assert.True(m.Tapped));
        AssertRejectedSubmissionIsAtomic(game, actor, cmd, "duplicate-payment");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FactionAndPhysicalMoraleShareOneUseAcrossRecovery(bool physicalFirst)
    {
        var game = new L12GameEngine(Catalog, "faction-turn", "USAGE", 8861, ["甲", "乙"],
            new int[] { 0, 1 }, skipPreparation: true, autoPassEmptyResponses: true,
            stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);
        var player = game.State.Players[0];
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        foreach (var c in player.MoraleDeck.Take(4).ToArray())
        {
            player.MoraleDeck.Remove(c);
            player.Morale.Add(c);
        }
        // Removal leaves a free slot in the live set. A restored set has no such slot.
        player.UsedAbilities.Add("expired");
        player.UsedAbilities.Add("remaining");
        player.UsedAbilities.Remove("expired");
        var restored = RestoreInteraction(game);
        var cmd = new L12Command("activateAbility", physicalFirst ? player.Morale[0].InstanceId : "faction-0",
            Ability: "factionAddActive");
        Assert.True(game.Handle(0, cmd).Accepted);
        Assert.True(restored.Handle(0, cmd).Accepted);
        Assert.Equal(game.SerializeFullState(), restored.SerializeFullState());
        Assert.Equal(game.ComputeStateHash(), restored.ComputeStateHash());
        Assert.Equal(5, player.Morale.Count);
        Assert.Equal(2, player.Morale.Count(m => m.Tapped));
        var other = physicalFirst ? "faction-0" : player.Morale.First(m => !m.Tapped).InstanceId;
        AssertRejectedSubmissionIsAtomic(RestoreInteraction(game), 0,
            cmd with { CardInstanceId = other }, "faction-second-use");
    }

    [Theory]
    [InlineData("S01-0320", "sun", 8000, 4000, 0)]
    [InlineData("S01-0420", "sun", 8000, 5000, 0)]
    [InlineData("S01-0420", "ally", 8000, 5000, -2)]
    public void SummonTurnProtectionOnlyShieldsTheProtectedLegion(string counterId, string target,
        int sunTroops, int allyTroops, int allyCostDelta)
    {
        var source = Catalog.Cards["S01-0201"];
        var game = CreateGame(source, 7622);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        foreach (var side in game.State.Players)
        {
            foreach (var row in side.Field) Array.Clear(row);
            side.Graveyard.Clear();
            side.Hand.Clear();
        }
        player.Morale.RemoveRange(8, player.Morale.Count - 8);
        player.Hand.Add(Card(source, "sun"));
        var ally = Card(Catalog.Cards["S01-0002"], "ally");
        ally.SummonRound = 1;
        player.Field[0][1] = ally;
        var victim = Card(Catalog.Cards["S01-0002"], "victim");
        victim.OwnerIndex = 1;
        enemy.Field[0][0] = victim;
        var trap = Card(Catalog.Cards[counterId], "trap");
        trap.OwnerIndex = 1;
        trap.Hidden = true;
        trap.SetRound = game.State.Round - 1;
        enemy.Field[1][0] = trap;
        var handBefore = enemy.Hand.Count;
        Assert.True(game.Handle(0, new L12Command("playCard", "sun", Row: 0, Slot: 0)).Accepted);
        var enter = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, BuildPromptCommand(enter, ["victim"])).Accepted);
        if (counterId == "S01-0420")
        {
            Assert.True(game.Handle(0, new L12Command("attack", "ally", Target: new L12AttackTarget("master"))).Accepted);
            if (game.State.Phase == L12Phase.Defense && game.State.PendingPrompts.Count == 0)
                Assert.True(game.Handle(1, new L12Command("resolveDefense")).Accepted);
        }
        game = RestoreInteraction(game);
        var reaction = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, BuildPromptCommand(reaction, [counterId == "S01-0320" ? "mode:use" : target])).Accepted);
        Assert.Empty(game.State.EffectStack);
        enemy = game.State.Players[1];
        Assert.Single(enemy.Graveyard, c => c.InstanceId == "victim");
        Assert.Single(enemy.Graveyard, c => c.InstanceId == "trap");
        if (counterId == "S01-0420") Assert.Equal(handBefore + 1, enemy.Hand.Count);
        var front = game.State.Players[0].Field[0];
        Assert.Equal(sunTroops, front[0]!.Troops);
        Assert.Equal(0, front[0]!.CostModifier);
        Assert.Equal(allyTroops, front[1]!.Troops);
        Assert.Equal(allyCostDelta, front[1]!.CostModifier);
    }

    [Theory]
    [InlineData("S01-0201", true)]
    [InlineData("S01-0202", true)]
    [InlineData("ST02-01", true)]
    [InlineData("S01-0201", false)]
    public void TrojanHorseRespectsCurrentSummonTurnProtection(string id, bool current)
    {
        var game = CreateGame(Catalog.Cards[id], 6337);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        foreach (var side in game.State.Players)
        {
            foreach (var row in side.Field) Array.Clear(row);
            side.Hand.Clear();
        }
        var ally = Card(Catalog.Cards["S01-0002"], "ally");
        ally.SummonRound = 1;
        player.Field[0][0] = ally;
        var sun = Card(Catalog.Cards[id], "sun");
        sun.SummonRound = current ? game.State.Round : game.State.Round - 1;
        player.Field[0][1] = sun;
        var trap = Card(Catalog.Cards["S02-0523"], "horse");
        trap.OwnerIndex = 1;
        trap.Hidden = true;
        trap.SetRound = game.State.Round - 1;
        enemy.Field[1][0] = trap;
        _ = game.SerializeFullState();
        var before = sun.Troops;
        Assert.True(game.Handle(0, new L12Command("attack", "ally", Target: new L12AttackTarget("master"))).Accepted);
        if (game.State.Phase == L12Phase.Defense && game.State.PendingPrompts.Count == 0)
            Assert.True(game.Handle(1, new L12Command("resolveDefense")).Accepted);
        foreach (var pick in new[] { "mode:use", "1:1" })
        {
            var q = Assert.Single(game.State.PendingPrompts);
            Assert.True(game.Handle(1, BuildPromptCommand(q, [pick])).Accepted);
        }
        var restored = RestoreInteraction(game);
        var sideAfter = restored.State.Players[0];
        Assert.Equal("horse", sideAfter.Field[1][1]?.InstanceId);
        Assert.Equal(4000, sideAfter.Field[0][0]!.Troops);
        Assert.Equal(current ? before : before - 1000, sideAfter.Field[0][1]!.Troops);
    }
}
