using TwelveLegions.Server;
using System.Text.Json;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class S2UniversalEffectsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task InvalidatedHandBlockDoesNotLeakThroughPostAttackWindow(int actor)
    {
        var game = Create(seed: 6220 + actor, stateFormatVersion: 2);
        var other = 1 - actor;
        var player = game.State.Players[actor];
        var defender = game.State.Players[other];
        player.Hand.Clear();
        defender.Hand.Clear();
        AddMorale(player, 8);
        game.State.ActivePlayer = game.State.FirstPlayer = actor;
        game.State.Phase = L12Phase.Main;
        game.State.Round = 2;
        var attacker = Instance("S01-0101", "public-attacker");
        attacker.OwnerIndex = actor;
        attacker.SummonRound = 0;
        player.Field[0][0] = attacker;
        var counter = SetCounter(game, actor, "S02-0015");
        counter.OwnerIndex = actor;
        var blocker = Instance("S01-0101", "secret-blocker");
        blocker.OwnerIndex = other;
        var extra = Instance("S01-0002", "secret-extra");
        extra.OwnerIndex = other;
        defender.Hand.AddRange([blocker, extra]);
        Assert.True(game.Handle(actor, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var before = game.SnapshotFor(actor);
        var directory = Path.Combine(Path.GetTempPath(), "l12-tests", Guid.NewGuid().ToString("N"));
        await using var recorder = new MatchRecorder(Path.Combine(directory, "matches.db"));
        await recorder.InitializeAsync();
        await recorder.StartAsync(game);
        var block = new L12Command("resolveDefense", CardInstanceIds: [blocker.InstanceId]);
        var result = game.Handle(other, block);
        Assert.True(result.Accepted, result.Error);
        await recorder.AppendAsync(game, 1, other, JsonSerializer.Serialize(block), result);
        var response = Assert.Single(game.State.PendingPrompts);
        var use = new L12Command("resolvePrompt", PromptId: response.PromptId, Choice: counter.InstanceId);
        var accepted = game.Handle(actor, use);
        Assert.True(accepted.Accepted, accepted.Error);
        await recorder.AppendAsync(game, 2, actor, JsonSerializer.Serialize(use), accepted);
        var tax = Assert.Single(game.State.PendingPrompts);
        var decline = new L12Command("resolvePrompt", PromptId: tax.PromptId, Choice: "decline");
        var declined = game.Handle(other, decline);
        Assert.True(declined.Accepted, declined.Error);
        await recorder.AppendAsync(game, 3, other, JsonSerializer.Serialize(decline), declined);
        Assert.Contains(blocker, defender.Hand);
        Assert.NotNull(game.State.PendingDefense);
        Assert.Equal("S01-0101", Assert.Single(game.State.PendingPrompts).SourceCardId);
        Assert.DoesNotContain(blocker.InstanceId, JsonSerializer.Serialize(game.SnapshotFor(actor)));
        Assert.DoesNotContain(blocker.InstanceId, JsonSerializer.Serialize(game.SnapshotForSpectator()));
        Assert.DoesNotContain(blocker.InstanceId, JsonSerializer.Serialize(before));
        Assert.Contains(blocker.InstanceId, JsonSerializer.Serialize(game.SnapshotFor(other)));
        game.ConcludeByAuthority(actor, "回放投影测试结束");
        await recorder.CompleteAsync(game);
        var detail = Assert.IsType<L12MatchDetail>(await recorder.GetMatchForPlayerAsync(
            game.State.MatchId, actor == 0 ? "甲" : "乙"));
        Assert.Equal(3, detail.Commands.Count);
        Assert.All(detail.Commands, frame => Assert.DoesNotContain(blocker.InstanceId, frame.State.GetRawText()));
    }

    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed = 6201, bool autoPassEmptyResponses = true,
        int stateFormatVersion = 0)
        => new(Catalog, "s2-effects", "S2TEST", seed, ["甲", "乙"], [4, 4], skipPreparation: true,
            autoPassEmptyResponses: autoPassEmptyResponses, stateFormatVersion: stateFormatVersion);

    private static L12GameEngine CreateTianting(int seed)
        => new(Catalog, "s2-tianting", "S2TT", seed, ["甲", "乙"], [0, 0], skipPreparation: true);

    private static L12CardInstance TakeCard(L12GameEngine game, int playerIndex, string cardId)
    {
        var player = game.State.Players[playerIndex];
        var card = player.Hand.Concat(player.Library).FirstOrDefault(candidate => candidate.CardId == cardId)
            ?? Instance(cardId, $"test-{playerIndex}-{cardId}-{Guid.NewGuid():N}");
        player.Hand.Remove(card);
        player.Library.Remove(card);
        player.Hand.Add(card);
        return card;
    }

    private static void AddMorale(L12PlayerState player, int count)
    {
        while (player.Morale.Count < count)
        {
            var morale = player.MoraleDeck[0];
            player.MoraleDeck.RemoveAt(0);
            morale.Tapped = false;
            player.Morale.Add(morale);
        }
    }

    private static L12CardInstance SetCounter(L12GameEngine game, int playerIndex, string cardId, int slot = 0)
    {
        var card = TakeCard(game, playerIndex, cardId);
        var player = game.State.Players[playerIndex];
        player.Hand.Remove(card);
        card.Hidden = true;
        card.SetRound = 0;
        player.Field[1][slot] = card;
        return card;
    }

    private static L12CardInstance Instance(string cardId, string instanceId)
    {
        var card = Catalog.Cards[cardId];
        return new L12CardInstance
        {
            InstanceId = instanceId,
            CardId = card.Id,
            Name = card.NameZh,
            CardType = card.CardType,
            Faction = card.Faction,
            ImageUrl = card.ImageUrl,
            Cost = card.Cost ?? 0,
            EffectText = card.Effect,
            BaseTroops = card.Troops ?? 0,
            Troops = card.Troops ?? 0,
            DisasterLevel = card.DisasterLevel ?? 0,
        };
    }

    [Fact]
    public void ExorcistRaisesTheOpponentsNextActiveTacticCost()
    {
        var game = Create();
        var owner = 0;
        var enemy = 1;
        var exorcist = TakeCard(game, owner, "S02-0001");
        AddMorale(game.State.Players[owner], 3);
        game.State.ActivePlayer = owner;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(owner, new L12Command("playCard", exorcist.InstanceId, Row: 0, Slot: 0)).Accepted);
        Assert.Equal(1, game.State.Players[enemy].NextActiveTacticSurcharge);

        var idea = TakeCard(game, enemy, "S02-0014");
        AddMorale(game.State.Players[enemy], 3);
        game.State.ActivePlayer = enemy;
        game.State.Phase = L12Phase.Main;
        Assert.False(game.Handle(enemy, new L12Command("playCard", idea.InstanceId)).Accepted);

        AddMorale(game.State.Players[enemy], 4);
        Assert.True(game.Handle(enemy, new L12Command("playCard", idea.InstanceId)).Accepted);
    }

    [Fact]
    public void ExorcistMayReturnAfterAnOpposingTacticFinishesResolving()
    {
        var game = Create(seed: 6209);
        var tacticPlayer = game.State.Players[0];
        var exorcistOwner = game.State.Players[1];
        var tactic = TakeCard(game, 0, "S02-0014");
        var exorcist = TakeCard(game, 1, "S02-0001");
        exorcistOwner.Hand.Remove(exorcist);
        exorcist.SummonRound = 0;
        exorcistOwner.Field[0][0] = exorcist;
        AddMorale(tacticPlayer, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        Assert.Equal(1, prompt.PlayerIndex);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "mode:use")).Accepted);
        PassResponses(game);

        Assert.Null(exorcistOwner.Field[0][0]);
        Assert.Contains(exorcist, exorcistOwner.Hand);
        var declaration = Assert.Single(game.State.Events, entry => entry.Type == "effect-trigger"
            && entry.Cards.Any(card => card.InstanceId == exorcist.InstanceId));
        Assert.NotNull(declaration.EffectSceneId);
        Assert.Equal(1, declaration.EffectSegmentIndex);
        Assert.Equal(1, declaration.EffectSegmentCount);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == exorcist.InstanceId));
        Assert.Equal("resolved", result.EffectResultStatus);
        Assert.Equal(declaration.EffectSceneId, result.EffectSceneId);
    }

    [Fact]
    public void ExorcistDeclineIsDistinctAndDoesNotCreateAnEmptyStack()
    {
        var game = Create(seed: 62091);
        var tacticPlayer = game.State.Players[0];
        var exorcistOwner = game.State.Players[1];
        var tactic = TakeCard(game, 0, "S02-0014");
        var exorcist = TakeCard(game, 1, "S02-0001");
        exorcistOwner.Hand.Remove(exorcist);
        exorcist.SummonRound = 0;
        exorcistOwner.Field[0][0] = exorcist;
        AddMorale(tacticPlayer, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "mode:none")).Accepted);

        Assert.Same(exorcist, exorcistOwner.Field[0][0]);
        Assert.DoesNotContain(game.State.EffectStack,
            item => item.SourceInstanceId == exorcist.InstanceId);
        var declined = Assert.Single(game.State.Events, entry => entry.Type == "effect-declined"
            && entry.Cards.Any(card => card.InstanceId == exorcist.InstanceId));
        Assert.Equal("declined", declined.EffectResultStatus);
        Assert.NotNull(declined.EffectSceneId);
        Assert.False(game.Handle(1,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "mode:use")).Accepted);
    }

    [Fact]
    public void ExorcistSourceLeavingDuringResponseFailsInsteadOfReturningItsSnapshot()
    {
        var game = Create(seed: 62092, autoPassEmptyResponses: false);
        var tacticPlayer = game.State.Players[0];
        var exorcistOwner = game.State.Players[1];
        var tactic = TakeCard(game, 0, "S02-0014");
        var exorcist = TakeCard(game, 1, "S02-0001");
        exorcistOwner.Hand.Remove(exorcist);
        exorcist.SummonRound = 0;
        exorcistOwner.Field[0][0] = exorcist;
        AddMorale(tacticPlayer, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        PassResponses(game);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "mode:use")).Accepted);
        Assert.Single(game.State.EffectStack);
        exorcistOwner.Field[0][0] = null;
        exorcistOwner.Graveyard.Add(exorcist);
        PassResponses(game);

        Assert.DoesNotContain(exorcistOwner.Hand, card => card.InstanceId == exorcist.InstanceId);
        Assert.Contains(exorcistOwner.Graveyard, card => card.InstanceId == exorcist.InstanceId);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == exorcist.InstanceId));
        Assert.Equal("failed", result.EffectResultStatus);
    }

    [Fact]
    public void ExorcistNegatedResultKeepsTheSourceOnTheBattlefield()
    {
        var game = Create(seed: 62093, autoPassEmptyResponses: false);
        var tacticPlayer = game.State.Players[0];
        var exorcistOwner = game.State.Players[1];
        var tactic = TakeCard(game, 0, "S02-0014");
        var exorcist = TakeCard(game, 1, "S02-0001");
        exorcistOwner.Hand.Remove(exorcist);
        exorcist.SummonRound = 0;
        exorcistOwner.Field[0][0] = exorcist;
        AddMorale(tacticPlayer, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        PassResponses(game);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "mode:use")).Accepted);
        Assert.Single(game.State.EffectStack).Negated = true;
        PassResponses(game);

        Assert.Same(exorcist, exorcistOwner.Field[0][0]);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == exorcist.InstanceId));
        Assert.Equal("negated", result.EffectResultStatus);
    }

    [Fact]
    public void ExorcistTriggerResumesOnceAfterCheckpointAndRejectsTheOldResponsePrompt()
    {
        var game = Create(seed: 62094, autoPassEmptyResponses: false);
        var tacticPlayer = game.State.Players[0];
        var exorcistOwner = game.State.Players[1];
        var tactic = TakeCard(game, 0, "S02-0014");
        var exorcist = TakeCard(game, 1, "S02-0001");
        exorcistOwner.Hand.Remove(exorcist);
        exorcist.SummonRound = 0;
        exorcistOwner.Field[0][0] = exorcist;
        AddMorale(tacticPlayer, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        PassResponses(game);
        var activation = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1,
            new L12Command("resolvePrompt", PromptId: activation.PromptId, Choice: "mode:use")).Accepted);
        var response = Assert.Single(game.State.PendingPrompts, prompt => prompt.Kind == "response");
        var random = game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0);
        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");

        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint, random,
            game.CardFactSignalSequence, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false);
        PassResponses(game);

        Assert.Contains(game.State.Players[1].Hand,
            card => card.InstanceId == exorcist.InstanceId);
        Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectResultStatus == "resolved"
            && entry.Cards.Any(card => card.InstanceId == exorcist.InstanceId));
        Assert.False(game.Handle(response.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: response.PromptId, Choice: "pass")).Accepted);
    }

    [Fact]
    public void CourtMagicianCanRestToSealAllCounterTactics()
    {
        var game = Create(seed: 6202);
        var magician = TakeCard(game, 0, "S02-0003");
        AddMorale(game.State.Players[0], 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        Assert.True(game.Handle(0, new L12Command("playCard", magician.InstanceId, Row: 0, Slot: 0)).Accepted);

        Assert.True(game.Handle(0, new L12Command("activateAbility", magician.InstanceId, Ability: "disableCounters")).Accepted);
        Assert.True(magician.Tapped);
        Assert.Equal(int.MaxValue, game.State.CounterTacticsDisabledUntilTurnSerial);
        Assert.Equal(0, game.State.CounterTacticsDisabledExpiresAtPlayerTurnStart);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MagiciansPuppetMayRestFromHandAndRetargetAMasterAttack(bool sureHit)
    {
        var game = Create(seed: 6215);
        var attacker = Instance("S02-0003", "puppet-test-attacker");
        attacker.HasSureHit = sureHit;
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var puppet = TakeCard(game, 1, "S02-0005");
        var support = Instance("S02-0003", "puppet-test-support");
        support.SummonRound = 0;
        game.State.Players[1].Field[1][1] = support;
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var responsePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(1, responsePrompt.PlayerIndex);
        Assert.Contains(puppet.InstanceId, responsePrompt.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: responsePrompt.PromptId,
            Choice: puppet.InstanceId)).Accepted);

        var slotPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("stack-response-puppet-slot", slotPrompt.Continuation);
        Assert.Contains("cancel", slotPrompt.ValidChoices);
        Assert.All(slotPrompt.ValidChoices.Where(choice => choice != "cancel"),
            choice => Assert.StartsWith("0:", choice));
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: "0:1")).Accepted);

        if (sureHit)
        {
            // No block/support window remains: combat may finish immediately after the
            // legal retarget, so the puppet can already have died rather than still be on field.
            Assert.Contains(game.State.Events, entry => entry.Type == "cost"
                && entry.Cards.Any(card => card.InstanceId == puppet.InstanceId)
                && entry.Text.Contains("支付", StringComparison.Ordinal));
            Assert.DoesNotContain(puppet, game.State.Players[1].Hand);
            Assert.Contains(puppet, game.State.Players[1].Graveyard);
            Assert.Null(game.State.PendingDefense);
            return;
        }
        Assert.Same(puppet, game.State.Players[1].Field[0][1]);
        Assert.True(puppet.Tapped);
        Assert.DoesNotContain(puppet, game.State.Players[1].Hand);
        Assert.Equal("legion", game.State.PendingDefense?.Target.Type);
        Assert.Equal(puppet.InstanceId, game.State.PendingDefense?.Target.InstanceId);
        Assert.Equal(L12Phase.Defense, game.State.Phase);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == puppet.InstanceId));
        Assert.Equal("resolved", result.EffectResultStatus);
        Assert.Equal(1, result.EffectSegmentIndex);
        Assert.Equal(1, result.EffectSegmentCount);
    }

    [Fact]
    [L12AbilityEvidence("S02-0005:ability:opponent-attacks-master:806afb384f303aee",
        "normal", "reconnect", "duplicate-submit", "single-candidate-choice")]
    public void MagiciansPuppetResponseRestoresAndStillRequiresItsOnlyLegalSlot()
    {
        var game = Create(seed: 62150);
        var attacker = Instance("S02-0003", "puppet-lifecycle-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var puppet = TakeCard(game, 1, "S02-0005");
        game.State.Players[1].Field[0][0] = Instance("S02-0003", "puppet-lifecycle-front-0");
        game.State.Players[1].Field[0][1] = Instance("S02-0003", "puppet-lifecycle-front-1");
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var responsePrompt = Assert.Single(game.State.PendingPrompts);
        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence);
        responsePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(puppet.InstanceId, responsePrompt.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: responsePrompt.PromptId,
            Choice: puppet.InstanceId)).Accepted);

        var slotPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(["0:2", "cancel"], slotPrompt.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: "0:2")).Accepted);
        Assert.False(game.Handle(1, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: "0:2")).Accepted);

        // Retargeting can make a hand response legal for the first time. Explicitly
        // decline the reopened defender timing before asserting the combat outcome.
        PassResponses(game);

        var restoredPuppet = Assert.Single(game.State.Players[1].Graveyard,
            card => card.InstanceId == puppet.InstanceId);
        Assert.Equal(puppet.InstanceId, restoredPuppet.InstanceId);
        Assert.Null(game.State.PendingDefense);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectResultStatus == "resolved"
            && entry.Cards.Any(card => card.InstanceId == restoredPuppet.InstanceId));
    }

    [Fact]
    [L12AbilityEvidence("S02-0005:ability:opponent-attacks-master:806afb384f303aee", "target-invalidated")]
    public void MagiciansPuppetRetargetFailsWhenItsPaidFieldStateLeavesBeforeSettlement()
    {
        var game = Create(seed: 62152);
        var attacker = Instance("S02-0003", "puppet-stale-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var negate = SetCounter(game, 0, "S01-0016");
        game.State.Players[0].Hand.Add(Instance("S02-0007", "puppet-stale-negate-cost"));
        var puppet = TakeCard(game, 1, "S02-0005");
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var responsePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: responsePrompt.PromptId,
            Choice: puppet.InstanceId)).Accepted);
        var slotPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: "0:1")).Accepted);

        var counterWindow = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(negate.InstanceId, counterWindow.ValidChoices);
        var paidPuppet = Assert.IsType<L12CardInstance>(game.State.Players[1].Field[0][1]);
        game.State.Players[1].Field[0][1] = null;
        game.State.Players[1].Graveyard.Add(paidPuppet);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: counterWindow.PromptId,
            Choice: "pass")).Accepted);
        PassResponses(game);

        Assert.Equal("master", game.State.PendingDefense?.Target.Type);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectResultStatus == "failed"
            && entry.Cards.Any(card => card.InstanceId == puppet.InstanceId));
    }

    private static void PassResponses(L12GameEngine game)
    {
        while (game.State.PendingPrompts.FirstOrDefault()?.Kind == "response")
        {
            var prompt = game.State.PendingPrompts[0];
            Assert.True(game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "pass")).Accepted);
        }
    }

    [Fact]
    public void MagiciansPuppetMayCancelBeforeCommittingAndReturnsToTheSameResponseWindow()
    {
        var game = Create(seed: 62151);
        var attacker = Instance("S02-0003", "puppet-cancel-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var puppet = TakeCard(game, 1, "S02-0005");
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var responsePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: responsePrompt.PromptId,
            Choice: puppet.InstanceId)).Accepted);
        var slotPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: "cancel")).Accepted);

        var resumedResponse = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("response", resumedResponse.Kind);
        Assert.Equal(1, resumedResponse.PlayerIndex);
        Assert.Contains(puppet.InstanceId, resumedResponse.ValidChoices);
        Assert.Contains(puppet, game.State.Players[1].Hand);
        Assert.False(puppet.Tapped);
        Assert.Equal("master", game.State.PendingDefense?.Target.Type);
    }

    [Fact]
    [L12AbilityEvidence("S02-0005:ability:opponent-attacks-master:806afb384f303aee", "no-target")]
    public void MagiciansPuppetIsNotOfferedWithoutAnEmptyFrontSlot()
    {
        var game = Create(seed: 6216);
        var attacker = Instance("S02-0003", "puppet-full-front-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        TakeCard(game, 1, "S02-0005");
        for (var slot = 0; slot < 3; slot++)
            game.State.Players[1].Field[0][slot] = Instance("S02-0003", $"front-occupant-{slot}");
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);

        Assert.Empty(game.State.PendingPrompts);
        Assert.Equal(L12Phase.Defense, game.State.Phase);
        Assert.Equal("master", game.State.PendingDefense?.Target.Type);
    }

    [Fact]
    [L12AbilityEvidence("S02-0005:ability:opponent-attacks-master:806afb384f303aee", "negated")]
    public void NegatedMagiciansPuppetKeepsItsPaidRestedEntryAndDoesNotRetarget()
    {
        var game = Create(seed: 6217);
        var attacker = Instance("S02-0003", "puppet-negate-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var negate = Instance("S01-0016", "puppet-negate-counter");
        negate.Hidden = true;
        negate.SetRound = 0;
        game.State.Players[0].Field[1][0] = negate;
        game.State.Players[0].Hand.Add(Instance("S02-0007", "puppet-negate-discard"));
        var puppet = TakeCard(game, 1, "S02-0005");
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var puppetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: puppetPrompt.PromptId,
            Choice: puppet.InstanceId)).Accepted);
        var slotPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: "0:1")).Accepted);

        var negatePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(0, negatePrompt.PlayerIndex);
        Assert.Contains(negate.InstanceId, negatePrompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: negatePrompt.PromptId,
            Choice: negate.InstanceId)).Accepted);
        var discardPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discardPrompt.PromptId,
            Choice: "puppet-negate-discard")).Accepted);

        Assert.DoesNotContain(puppet, game.State.Players[1].Hand);
        Assert.Same(puppet, game.State.Players[1].Field[0][1]);
        Assert.True(puppet.Tapped);
        Assert.Equal("master", game.State.PendingDefense?.Target.Type);
        Assert.Equal(L12Phase.Defense, game.State.Phase);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == puppet.InstanceId));
        Assert.Equal("negated", result.EffectResultStatus);
    }

    [Fact]
    public void LandlordsCoercionInvalidatesBlockWhenDefenderDeclinesExtraDiscard()
    {
        var game = Create(seed: 6220);
        var attacker = Instance("S02-0004", "coercion-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var counter = SetCounter(game, 0, "S02-0015");
        var blocker = Instance("S02-0004", "coercion-blocker");
        game.State.Players[1].Hand.Add(blocker);
        var hpBefore = game.State.Players[1].Hp;
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [blocker.InstanceId])).Accepted);
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(counter.InstanceId, response.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: response.PromptId, Choice: counter.InstanceId)).Accepted);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-landlord-extra-discard", discard.Data["action"]);
        var counterStack = Assert.Single(game.State.EffectStack,
            item => item.SourceInstanceId == counter.InstanceId);
        Assert.Equal("response:S02-0015", counterStack.Data["compositePlan"]);
        Assert.Equal("landlord-coercion", counterStack.Data["atomicFlow"]);
        Assert.Equal("mode:pending", counterStack.Data["declared:mode"]);
        Assert.False(string.IsNullOrWhiteSpace(counterStack.Data["presentationSceneId"]));
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: discard.PromptId, Choice: "decline")).Accepted);
        var duplicate = game.Handle(1, new L12Command("resolvePrompt",
            PromptId: discard.PromptId, Choice: "decline"));

        Assert.False(duplicate.Accepted);
        Assert.Equal(hpBefore - 1, game.State.Players[1].Hp);
        Assert.Contains(blocker, game.State.Players[1].Hand);
        Assert.Contains(counter, game.State.Players[0].Graveyard);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == counter.InstanceId));
        Assert.Equal("resolved", result.EffectResultStatus);
        Assert.Equal("抵挡/支援无效", result.EffectBranchLabel);
        Assert.Equal("对方未额外弃置手牌，本次抵挡/支援无效", result.EffectText);
    }

    [Fact]
    public void LandlordsCoercionDiscardBranchKeepsTheDefenseValidAndPublishesNoPrivateIdentity()
    {
        var game = Create(seed: 6228);
        var attacker = Instance("S02-0004", "coercion-discard-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var counter = SetCounter(game, 0, "S02-0015");
        var blocker = Instance("S02-0004", "coercion-discard-blocker");
        var extra = Instance("S02-0006", "coercion-private-extra");
        game.State.Players[1].Hand.Add(blocker);
        game.State.Players[1].Hand.Add(extra);
        var hpBefore = game.State.Players[1].Hp;
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var defense = game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [blocker.InstanceId]));
        Assert.True(defense.Accepted, defense.Error);
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: response.PromptId,
            Choice: counter.InstanceId)).Accepted);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.True(discard.IsPrivate);
        Assert.Contains(extra.InstanceId, discard.ValidChoices);
        Assert.DoesNotContain(blocker.InstanceId, discard.ValidChoices);
        var discardPromptId = discard.PromptId;
        var counterId = counter.InstanceId;
        var blockerId = blocker.InstanceId;
        var extraId = extra.InstanceId;

        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
        var restoredDiscard = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(discardPromptId, restoredDiscard.PromptId);
        Assert.True(restoredDiscard.IsPrivate);
        Assert.Contains(extraId, restoredDiscard.ValidChoices);
        Assert.DoesNotContain(blockerId, restoredDiscard.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: restoredDiscard.PromptId,
            Choice: extra.InstanceId)).Accepted);

        Assert.Equal(hpBefore, game.State.Players[1].Hp);
        Assert.Contains(game.State.Players[1].Graveyard, card => card.InstanceId == blockerId);
        Assert.Contains(game.State.Players[1].Graveyard, card => card.InstanceId == extraId);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == counterId));
        Assert.Equal("resolved", result.EffectResultStatus);
        Assert.Equal("额外弃置手牌", result.EffectBranchLabel);
        Assert.Equal("对方额外弃置1张手牌，本次抵挡/支援继续", result.EffectText);
        Assert.DoesNotContain(extraId, result.EffectText, StringComparison.Ordinal);
    }

    [Fact]
    public void NegatedLandlordsCoercionNeverOpensItsDiscardPromptAndKeepsTheDefenseValid()
    {
        var game = Create(seed: 6229);
        var attacker = Instance("S02-0004", "coercion-negated-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var coercion = SetCounter(game, 0, "S02-0015");
        var blocker = Instance("S02-0004", "coercion-negated-blocker");
        var discardCost = Instance("S02-0006", "coercion-negated-cost");
        game.State.Players[1].Hand.Add(blocker);
        game.State.Players[1].Hand.Add(discardCost);
        var hpBefore = game.State.Players[1].Hp;
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var negate = SetCounter(game, 1, "S01-0016");
        Assert.True(game.Handle(1, new L12Command("resolveDefense",
            CardInstanceIds: [blocker.InstanceId])).Accepted);
        var coercionPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(coercion.InstanceId, coercionPrompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt",
            PromptId: coercionPrompt.PromptId, Choice: coercion.InstanceId)).Accepted);

        var negatePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(negate.InstanceId, negatePrompt.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt",
            PromptId: negatePrompt.PromptId, Choice: negate.InstanceId)).Accepted);
        var negateCost = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt",
            PromptId: negateCost.PromptId, Choice: discardCost.InstanceId)).Accepted);

        Assert.DoesNotContain(game.State.PendingPrompts,
            prompt => prompt.Data.GetValueOrDefault("action") == "s2-landlord-extra-discard");
        Assert.Equal(hpBefore, game.State.Players[1].Hp);
        Assert.Contains(game.State.Players[1].Graveyard, card => card.InstanceId == blocker.InstanceId);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == coercion.InstanceId));
        Assert.Equal("negated", result.EffectResultStatus);
        Assert.Equal("等待对方选择", result.EffectBranchLabel);
    }

    [Fact]
    public void AttackerMayCounterDefenderAttackReactionAndAmbushTheOpponentsAmbushEffect()
    {
        var game = Create(seed: 6225);
        var attacker = Instance("S02-0004", "response-chain-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var attackerAmbush = SetCounter(game, 0, "S01-0019", slot: 0);
        var absoluteDefense = SetCounter(game, 0, "S01-0016", slot: 1);
        TakeCard(game, 0, "S01-0103");
        var secondAmbush = SetCounter(game, 1, "S01-0019");
        var defenderLegion = Instance("S02-0006", "response-chain-defender");
        defenderLegion.SummonRound = 0;
        game.State.Players[1].Field[0][0] = defenderLegion;
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);

        var defenderResponse = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(secondAmbush.InstanceId, defenderResponse.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: defenderResponse.PromptId,
            Choice: secondAmbush.InstanceId)).Accepted);

        var declaredTarget = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", declaredTarget.Continuation);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: declaredTarget.PromptId,
            Choice: defenderLegion.InstanceId)).Accepted);

        var attackerResponse = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(0, attackerResponse.PlayerIndex);
        Assert.Contains(absoluteDefense.InstanceId, attackerResponse.ValidChoices);
        Assert.Contains(attackerAmbush.InstanceId, attackerResponse.ValidChoices);
    }

    [Fact]
    public void SamePlayerCanUseTwoS2CountersAtTheSameOriginalAuthorityTiming()
    {
        var game = Create(seed: 6226);
        var attacker = Instance("S02-0004", "s2-chain-attacker");
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var first = SetCounter(game, 0, "S02-0015", slot: 0);
        var second = SetCounter(game, 0, "S02-0015", slot: 1);
        var blocker = Instance("S02-0004", "s2-chain-blocker");
        game.State.Players[1].Hand.Add(blocker);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [blocker.InstanceId])).Accepted);

        var firstResponse = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(first.InstanceId, firstResponse.ValidChoices);
        Assert.Contains(second.InstanceId, firstResponse.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: firstResponse.PromptId,
            Choice: first.InstanceId)).Accepted);

        // 对方无合法响应时会被公共响应框架自动让过，优先权直接回到原玩家。
        var secondResponse = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(0, secondResponse.PlayerIndex);
        Assert.Contains(second.InstanceId, secondResponse.ValidChoices);
    }

    [Fact]
    public void S2CounterTacticCanBeSetNormallyInABackLineSlot()
    {
        var game = Create(seed: 6227);
        var counter = TakeCard(game, 0, "S02-0017");
        AddMorale(game.State.Players[0], 2);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("playCard", counter.InstanceId, Row: 1, Slot: 1));

        Assert.True(result.Accepted, result.Error);
        Assert.Same(counter, game.State.Players[0].Field[1][1]);
        Assert.True(counter.Hidden);
        Assert.DoesNotContain(counter, game.State.Players[0].Hand);
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0016")]
    [Trait("L12Evidence", "entry:public-response-mode-declaration")]
    public void RuinedRitualSuppressesADeckSummonedLegionsEnterEffectAndReducesTroops()
    {
        var game = new L12GameEngine(Catalog, "s2-ruin", "S2RUIN", 6221, ["甲", "乙"], [0, 4], skipPreparation: true);
        var liJing = TakeCard(game, 0, "S01-0103");
        var summoned = game.State.Players[0].Hand.Concat(game.State.Players[0].Library)
            .First(card => card.CardId == "S01-0105");
        game.State.Players[0].Hand.Remove(summoned);
        game.State.Players[0].Library.Remove(summoned);
        game.State.Players[0].Library.Insert(0, summoned);
        var counter = SetCounter(game, 1, "S02-0016");
        AddMorale(game.State.Players[0], 8);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", liJing.InstanceId, Row: 0, Slot: 0)).Accepted);
        var declaration = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        var choice = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("lijing-choice", choice.Data["action"]);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: choice.PromptId, Choice: "recruit")).Accepted);
        var returnPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("resource-return", returnPrompt.Kind);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: returnPrompt.PromptId,
            CardInstanceIds: [returnPrompt.ValidChoices[0]])).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("lijing-slot", slot.Data["action"]);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "0:1")).Accepted);
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(counter.InstanceId, response.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: response.PromptId, Choice: counter.InstanceId)).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", mode.Continuation);
        Assert.DoesNotContain(counter, game.State.Players[1].Resolving);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:suppress")).Accepted);
        PassResponses(game);

        Assert.Null(game.State.Players[0].Field[0][1]);
        Assert.Contains(summoned, game.State.Players[0].Graveyard);
        Assert.Equal(summoned.BaseTroops, summoned.Troops);
        Assert.DoesNotContain(game.State.EffectStack, item => item.SourceInstanceId == summoned.InstanceId && item.Trigger == "enter");
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0017")]
    [Trait("L12Evidence", "entry:anonymous-opponent-hand-response-declaration")]
    public void SupplyPlunderReturnsAnOpposingHandCardToTopAndDraws()
    {
        var game = Create(seed: 6222);
        var idea = TakeCard(game, 0, "S02-0014");
        while (game.State.Players[0].Hand.Count > 4)
        {
            var extra = game.State.Players[0].Hand.First(card => card.InstanceId != idea.InstanceId);
            game.State.Players[0].Hand.Remove(extra);
            game.State.Players[0].Library.Add(extra);
        }
        var counter = SetCounter(game, 1, "S02-0017");
        var enemyHandBefore = game.State.Players[1].Hand.Count;
        AddMorale(game.State.Players[0], 3);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", idea.InstanceId)).Accepted);
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(counter.InstanceId, response.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: response.PromptId, Choice: counter.InstanceId)).Accepted);
        var select = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", select.Continuation);
        var trueHandIds = game.State.Players[0].Hand.Select(card => card.InstanceId).ToHashSet(StringComparer.Ordinal);
        Assert.All(select.ValidChoices, choice => Assert.DoesNotContain(choice, trueHandIds));
        var anonymousChoices = select.ValidChoices.Where(choice => choice != "skip").ToArray();
        Assert.Equal(anonymousChoices.Length, select.HiddenChoiceMap.Count);
        Assert.All(anonymousChoices, choice =>
        {
            Assert.StartsWith("对方手牌 ", select.Data[choice]);
            Assert.Equal("/assets/l12/card-back-official-v3.webp", select.Data[$"{choice}:image"]);
            Assert.DoesNotContain(game.State.Players[0].Hand.Select(card => card.Name),
                name => select.Data[choice].Contains(name, StringComparison.Ordinal));
        });
        var visibleSnapshot = JsonSerializer.Serialize(game.SnapshotFor(1));
        Assert.DoesNotContain(game.State.Players[0].Hand.Select(card => card.InstanceId), visibleSnapshot.Contains);
        Assert.DoesNotContain(game.State.Players[0].Hand.Select(card => card.Name), visibleSnapshot.Contains);
        var anonymousSlot = anonymousChoices[0];
        var returnedId = select.HiddenChoiceMap[anonymousSlot];
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: select.PromptId, Choice: anonymousSlot)).Accepted);
        PassResponses(game);

        Assert.Equal(returnedId, game.State.Players[0].Library[0].InstanceId);
        Assert.Equal(enemyHandBefore + 1, game.State.Players[1].Hand.Count);
        var resolvedSnapshot = JsonSerializer.Serialize(game.SnapshotFor(1));
        Assert.DoesNotContain(returnedId, resolvedSnapshot, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0018")]
    [Trait("L12Evidence", "entry:independent-response-segments")]
    public void PoisonActivationNegatesAnEffectReadyAndForcesDiscard()
    {
        var game = new L12GameEngine(Catalog, "s2-poison", "S2POISON", 6223, ["甲", "乙"], [0, 4], skipPreparation: true);
        var attacker = TakeCard(game, 0, "S01-0101");
        game.State.Players[0].Hand.Remove(attacker);
        attacker.SummonRound = 0;
        game.State.Players[0].Field[0][0] = attacker;
        var poison = SetCounter(game, 1, "S02-0018");
        AddMorale(game.State.Players[0], 8);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [])).Accepted);
        var ready = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", ready.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: ready.PromptId, Choice: "mode:use")).Accepted);
        var returnCost = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: returnCost.PromptId,
            CardInstanceIds: returnCost.ValidChoices.Take(4).ToList())).Accepted);
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(poison.InstanceId, response.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: response.PromptId, Choice: poison.InstanceId)).Accepted);
        var discard = Assert.Single(game.State.PendingPrompts);
        var discardedId = discard.ValidChoices[0];
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discard.PromptId, Choice: discardedId)).Accepted);

        Assert.True(attacker.Tapped);
        Assert.Contains(game.State.Players[0].Graveyard, card => card.InstanceId == discardedId);
    }

    [Fact]
    public void ChaoticArrowsSelectsAndKillsUpToThreePrintedLowTroopLegions()
    {
        var game = Create(seed: 6203);
        var tactic = TakeCard(game, 0, "S02-0011");
        AddMorale(game.State.Players[0], 3);
        game.State.Players[1].Field[0][0] = Instance("S02-0005", "target-a");
        game.State.Players[1].Field[0][1] = Instance("S02-0007", "target-b");
        game.State.Players[1].Field[1][2] = Instance("S01-0003", "target-c");
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        var declaredTargets = prompt.ValidChoices.Where(choice => choice != "skip").ToList();
        Assert.Equal(3, declaredTargets.Count);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            CardInstanceIds: declaredTargets)).Accepted);
        Assert.All(game.State.Players[1].Field.SelectMany(row => row), card => Assert.Null(card));
        Assert.Equal(3, game.State.Players[1].Graveyard.Count);
    }

    [Theory]
    [InlineData("S02-0004", 5000)]
    [InlineData("S02-0007", 2000)]
    public void FrontDefendersGainTroopsForTheWholeOpposingTurnWithoutStacking(string cardId, int printedTroops)
    {
        var game = Create(seed: 6204);
        var defender = game.State.Players[1];
        var target = Instance(cardId, $"front-{cardId}");
        defender.Field[0][0] = target;

        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        game.SnapshotFor(0);
        Assert.Equal(printedTroops + 1000, target.Troops);

        game.SnapshotFor(0);
        Assert.Equal(printedTroops + 1000, target.Troops);

        game.State.ActivePlayer = 1;
        game.SnapshotFor(1);
        Assert.Equal(printedTroops, target.Troops);
    }

    [Theory]
    [InlineData("S01-0107", 1000)]
    [InlineData("S01-0212", 1000)]
    [InlineData("S01-0312", 1000)]
    [InlineData("S02-0004", 1000)]
    [InlineData("S02-0007", 1000)]
    [InlineData("S02-0519", 2000)]
    [InlineData("S02-0615", 1000)]
    public void OpponentTurnStaticTroopsRemainActiveOutsideCombat(string cardId, int bonus)
    {
        var game = Create(seed: 62041);
        var owner = game.State.Players[1];
        var target = Instance(cardId, $"opponent-turn-{cardId}");
        owner.Field[0][0] = target;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        game.SnapshotFor(0);
        Assert.Null(game.State.PendingDefense);
        Assert.Equal(target.BaseTroops + bonus, target.Troops);
        if (cardId == "S01-0212") Assert.Equal(target.Cost + 1, target.CurrentCost);

        game.SnapshotFor(1);
        Assert.Equal(target.BaseTroops + bonus, target.Troops);

        game.State.ActivePlayer = 1;
        game.SnapshotFor(1);
        Assert.Equal(target.BaseTroops, target.Troops);
        if (cardId == "S01-0212") Assert.Equal(target.Cost, target.CurrentCost);
    }

    [Fact]
    public void MenesOpponentTurnBonusTracksWhetherA_tombGuardExists()
    {
        var game = Create(seed: 62042);
        var owner = game.State.Players[1];
        var menes = Instance("S01-0203", "menes-static");
        owner.Field[0][0] = menes;
        game.State.ActivePlayer = 0;

        game.SnapshotFor(0);
        Assert.Equal(menes.BaseTroops + 1000, menes.Troops);

        owner.Field[1][0] = Instance("S01-0212", "tomb-guard-static");
        game.SnapshotFor(0);
        Assert.Equal(menes.BaseTroops, menes.Troops);
    }

    [Fact]
    public void HannibalContinuouslyBuffsOnlyAdjacentLegions()
    {
        var game = Create(seed: 62043);
        var owner = game.State.Players[0];
        var left = Instance("S02-0004", "hannibal-left");
        var hannibal = Instance("S02-0516", "hannibal-source");
        var right = Instance("S02-0004", "hannibal-right");
        owner.Field[0][0] = left;
        owner.Field[0][1] = hannibal;
        owner.Field[0][2] = right;
        game.State.ActivePlayer = owner.PlayerIndex;

        game.SnapshotFor(0);
        Assert.Equal(left.BaseTroops + 1000, left.Troops);
        Assert.Equal(hannibal.BaseTroops, hannibal.Troops);
        Assert.Equal(right.BaseTroops + 1000, right.Troops);
    }

    [Fact]
    public void RingDiscardsThenSearchesAUniversalCardAndShuffles()
    {
        var game = Create(seed: 6205);
        var player = game.State.Players[0];
        var ring = TakeCard(game, 0, "S02-0008");
        AddMorale(player, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", ring.InstanceId)).Accepted);
        var optionalPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", optionalPrompt.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: optionalPrompt.PromptId,
            Choice: "mode:use")).Accepted);
        var discardPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", discardPrompt.Continuation);
        var discardedId = discardPrompt.ValidChoices[0];
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discardPrompt.PromptId,
            CardInstanceIds: [discardedId])).Accepted);
        PassResponses(game);

        var searchPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-ring-search", searchPrompt.Data["action"]);
        var searchedId = searchPrompt.ValidChoices[0];
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: searchPrompt.PromptId,
            CardInstanceIds: [searchedId])).Accepted);

        Assert.Contains(player.Graveyard, card => card.InstanceId == discardedId);
        Assert.Contains(player.Hand, card => card.InstanceId == searchedId && card.Faction == "universal");
        Assert.Same(ring, player.Relic);
    }

    [Fact]
    public void RingMayDeclineItsOptionalEntryEffectWithoutDiscarding()
    {
        var game = Create(seed: 62051);
        var player = game.State.Players[0];
        var ring = TakeCard(game, 0, "S02-0008");
        AddMorale(player, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        var handIds = player.Hand.Where(card => card.InstanceId != ring.InstanceId)
            .Select(card => card.InstanceId).ToArray();

        Assert.True(game.Handle(0, new L12Command("playCard", ring.InstanceId)).Accepted);
        var optionalPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: optionalPrompt.PromptId,
            Choice: "mode:none")).Accepted);

        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.Equal(handIds, player.Hand.Select(card => card.InstanceId));
        Assert.Same(ring, player.Relic);
    }

    [Fact]
    public void BlackLotusAdjustsDisasterAndMayBecomeTappedMorale()
    {
        var game = Create(seed: 6212, stateFormatVersion: 2);
        var player = game.State.Players[0];
        var lotus = TakeCard(game, 0, "S02-0010");
        AddMorale(player, 4);
        game.State.DisasterValue = 4;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", lotus.InstanceId)).Accepted);
        var disasterPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", disasterPrompt.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: disasterPrompt.PromptId, Choice: "1")).Accepted);
        Assert.Equal(5, game.State.DisasterValue);
        var valueEvent = Assert.Single(game.State.Events, entry => entry.PlayerDisasterValue is not null);
        Assert.Equal(new L12PlayerDisasterValue(4, 5), valueEvent.PlayerDisasterValue);
        Assert.Equal("disaster-value", valueEvent.Type);
        var restored = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence);
        Assert.Equal(valueEvent.PlayerDisasterValue,
            Assert.Single(restored.SnapshotFor(1).RecentEvents,
                entry => entry.Sequence == valueEvent.Sequence).PlayerDisasterValue);

        var moralePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", moralePrompt.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: moralePrompt.PromptId,
            Choice: "mode:morale")).Accepted);

        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "resource-payment");
        var converted = Assert.Single(player.Morale, card => card.CardId == "S02-0010");
        Assert.True(converted.Tapped);
        Assert.DoesNotContain(player.Graveyard, card => card.InstanceId == lotus.InstanceId);
    }

    [Fact]
    public void BlackLotusCanReserveThreeTemporaryMoraleWhileItsBaseCostUsesTheFourth()
    {
        var game = Create(seed: 62121);
        var player = game.State.Players[0];
        var lotus = TakeCard(game, 0, "S02-0010");
        player.Morale.Clear();
        player.TemporaryMorale = 4;
        game.State.DisasterValue = 4;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", lotus.InstanceId)).Accepted);
        var disasterPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: disasterPrompt.PromptId,
            Choice: "0")).Accepted);
        var moralePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: moralePrompt.PromptId,
            Choice: "mode:morale")).Accepted);
        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "resource-payment");
        Assert.Equal(0, player.TemporaryMorale);
        var converted = Assert.Single(player.Morale, card => card.CardId == "S02-0010");
        Assert.True(converted.Tapped);
        Assert.DoesNotContain(player.Graveyard, card => card.InstanceId == lotus.InstanceId);
    }

    [Fact]
    public void BlackLotusKeepsItsDisasterAdjustmentWhenTheLaterMoraleCostCannotBePaid()
    {
        var game = Create(seed: 62122);
        var player = game.State.Players[0];
        var lotus = TakeCard(game, 0, "S02-0010");
        player.Morale.Clear();
        AddMorale(player, lotus.Cost);
        game.State.DisasterValue = 4;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", lotus.InstanceId)).Accepted);
        var disasterPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: disasterPrompt.PromptId,
            Choice: "1")).Accepted);

        Assert.Equal(5, game.State.DisasterValue);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Contains(lotus, player.Graveyard);
        Assert.Equal(lotus.Cost, player.Morale.Count(card => card.Tapped));
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0010,S01-0016")]
    [Trait("L12Evidence", "composite-segment:independent-response")]
    public void AbsoluteDefenseMayNegateBlackLotusMoraleSegmentWithoutUndoingTheDisasterAdjustment()
    {
        var game = Create(seed: 62123);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var lotus = TakeCard(game, 0, "S02-0010");
        var absoluteDefense = SetCounter(game, 1, "S01-0016");
        var discard = Instance("S01-0005", "black-lotus-absolute-defense-cost");
        opponent.Hand.Clear();
        opponent.Hand.Add(discard);
        AddMorale(player, 4);
        game.State.DisasterValue = 4;
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", lotus.InstanceId)).Accepted);
        var disasterDeclaration = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", disasterDeclaration.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: disasterDeclaration.PromptId,
            Choice: "1")).Accepted);
        var firstResponse = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.PlayerIndex == 1 && prompt.Kind == "response");
        Assert.Contains(absoluteDefense.InstanceId, firstResponse.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: firstResponse.PromptId,
            Choice: "pass")).Accepted);

        Assert.Equal(5, game.State.DisasterValue);
        var moraleDeclaration = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", moraleDeclaration.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: moraleDeclaration.PromptId,
            Choice: "mode:morale")).Accepted);

        var secondResponse = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.PlayerIndex == 1 && prompt.Kind == "response");
        Assert.Contains(absoluteDefense.InstanceId, secondResponse.ValidChoices);
        Assert.Equal("black-lotus-morale", game.State.EffectStack[^1].Data["atomicFlow"]);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: secondResponse.PromptId,
            Choice: absoluteDefense.InstanceId)).Accepted);
        var discardPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("stack-response-discard", discardPrompt.Continuation);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: discardPrompt.PromptId,
            Choice: discard.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Equal(5, game.State.DisasterValue);
        Assert.DoesNotContain(player.Morale, morale => morale.CardId == "S02-0010");
        Assert.Contains(player.Graveyard, card => card.InstanceId == lotus.InstanceId);
        Assert.Equal(4, player.Morale.Count(card => card.Tapped));
    }

    [Fact]
    public void ReturnedBlackLotusGoesToGraveyardInsteadOfMoraleDeck()
    {
        var game = CreateTianting(seed: 6213);
        var player = game.State.Players[0];
        var lotus = Instance("S02-0010", "lotus-return-test");
        var qianyang = Instance("S02-0105", "qianyang-return-test");
        var target = Instance("S02-0003", "lotus-return-target");
        player.Hand.Add(lotus);
        player.Hand.Add(qianyang);
        game.State.Players[1].Field[0][0] = target;
        AddMorale(player, 8);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", lotus.InstanceId)).Accepted);
        var disasterPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: disasterPrompt.PromptId, Choice: "0")).Accepted);
        var moralePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: moralePrompt.PromptId,
            Choice: "mode:morale")).Accepted);
        var converted = Assert.Single(player.Morale, card => card.CardId == "S02-0010");
        player.Morale.Remove(converted);
        player.Morale.Insert(0, converted);

        Assert.True(game.Handle(0, new L12Command("playCard", qianyang.InstanceId)).Accepted);
        var killTarget = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: killTarget.PromptId,
            CardInstanceIds: [target.InstanceId])).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:draw")).Accepted);
        var returnPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("resource-return", returnPrompt.Kind);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: returnPrompt.PromptId,
            CardInstanceIds: [converted.InstanceId])).Accepted);
        PassResponses(game);

        Assert.Contains(player.Graveyard, card => card.InstanceId == lotus.InstanceId && card.CardId == "S02-0010");
        Assert.DoesNotContain(player.MoraleDeck, card => card.InstanceId == lotus.InstanceId);
    }

    [Fact]
    [L12AbilityEvidence("S02-0009:ability:play:ff53cfd909161da1", "normal", "multi-target-applicability",
        "presentation-consumers")]
    public void DefenseDeploymentSetsUpToTwoCounterTacticsWithoutTheirNormalSetCost()
    {
        var game = Create(seed: 6206);
        var player = game.State.Players[0];
        var deployment = TakeCard(game, 0, "S02-0009");
        var firstCounter = TakeCard(game, 0, "S02-0015");
        var secondCounter = TakeCard(game, 0, "S02-0016");
        AddMorale(player, 2);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", deployment.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            CardInstanceIds: [firstCounter.InstanceId, secondCounter.InstanceId])).Accepted);
        var firstSlot = Assert.Single(game.State.PendingPrompts);
        Assert.Contains($"〈{firstCounter.Name}〉", firstSlot.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("第1张", firstSlot.Text, StringComparison.Ordinal);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: firstSlot.PromptId,
            Choice: "1:0")).Accepted);
        var secondSlot = Assert.Single(game.State.PendingPrompts);
        Assert.Contains($"〈{secondCounter.Name}〉", secondSlot.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("第2张", secondSlot.Text, StringComparison.Ordinal);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: secondSlot.PromptId,
            Choice: "1:1")).Accepted);

        var covered = player.Field[1].Where(card => card is not null).Cast<L12CardInstance>().ToArray();
        Assert.Equal(2, covered.Length);
        Assert.All(covered, card => Assert.True(card.Hidden));
        Assert.Contains(covered, card => card.InstanceId == firstCounter.InstanceId);
        Assert.Contains(covered, card => card.InstanceId == secondCounter.InstanceId);
        Assert.Contains(player.Graveyard, card => card.InstanceId == deployment.InstanceId);
        var results = game.State.Events.Where(entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == deployment.InstanceId)).ToArray();
        Assert.Equal(2, results.Length);
        Assert.All(results, result =>
        {
            Assert.Equal("S02-0009:ability:play:ff53cfd909161da1", result.EffectAbilityId);
            Assert.False(string.IsNullOrWhiteSpace(result.EffectSceneId));
            Assert.Equal("resolved", result.EffectResultStatus);
        });
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0009")]
    [Trait("L12Evidence", "entry:defense-deployment-independent-revalidation")]
    [L12AbilityEvidence("S02-0009:ability:play:ff53cfd909161da1",
        "target-invalidated", "slot-invalidated", "independent-target-settlement")]
    public void DefenseDeploymentKeepsOneValidCounterAndItsIndependentDrawWhenAnotherDeclaredCounterExpires()
    {
        var game = Create(seed: 62061, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        player.Graveyard.Clear();
        player.Field[0] = new L12CardInstance?[3];
        player.Field[1] = new L12CardInstance?[3];
        var deployment = Instance("S02-0009", "defense-independent-source");
        var stale = Instance("S02-0015", "defense-independent-stale");
        var valid = Instance("S01-0016", "defense-independent-valid");
        var draw = Instance("S01-0003", "defense-independent-draw");
        player.Hand.AddRange([deployment, stale, valid]);
        player.Library.Add(draw);
        AddMorale(player, deployment.Cost);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", deployment.InstanceId)).Accepted);
        var hand = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: hand.PromptId,
            CardInstanceIds: [stale.InstanceId, valid.InstanceId])).Accepted);
        var firstSlot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: firstSlot.PromptId,
            Choice: "1:0")).Accepted);
        var secondSlot = Assert.Single(game.State.PendingPrompts);
        Assert.DoesNotContain("1:0", secondSlot.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: secondSlot.PromptId,
            Choice: "1:1")).Accepted);

        Assert.True(player.Hand.Remove(stale));
        player.Graveyard.Add(stale);
        player.Field[1][0] = Instance("S01-0003", "defense-independent-occupied");
        PassResponses(game);

        Assert.Same(valid, player.Field[1][1]);
        Assert.Contains(stale, player.Graveyard);
        Assert.Contains(draw, player.Hand);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect"
            && entry.Text.Contains("其余对象继续结算", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0009")]
    [Trait("L12Evidence", "entry:defense-deployment-zero-selection")]
    [L12AbilityEvidence("S02-0009:ability:play:ff53cfd909161da1", "no-target")]
    public void DefenseDeploymentMayChooseZeroCountersAndStillResolvesItsIndependentDraw()
    {
        var game = Create(seed: 62062, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        player.Graveyard.Clear();
        player.Field[0] = new L12CardInstance?[3];
        player.Field[1] = new L12CardInstance?[3];
        var deployment = Instance("S02-0009", "defense-zero-source");
        var draw = Instance("S01-0003", "defense-zero-draw");
        player.Hand.Add(deployment);
        player.Library.Add(draw);
        AddMorale(player, deployment.Cost);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", deployment.InstanceId)).Accepted);
        var selection = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(0, selection.MinChoose);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: selection.PromptId,
            CardInstanceIds: [])).Accepted);
        PassResponses(game);

        Assert.Contains(draw, player.Hand);
        Assert.Empty(player.Field[1].OfType<L12CardInstance>());
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0009")]
    [Trait("L12Evidence", "entry:defense-deployment-negated")]
    [L12AbilityEvidence("S02-0009:ability:play:ff53cfd909161da1", "negated")]
    public void DefenseDeploymentStopsBeforeSettingTheDeclaredCounterWhenActuallyNegated()
    {
        var game = Create(seed: 62063, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        player.Hand.Clear();
        player.Library.Clear();
        player.Graveyard.Clear();
        player.Field[0] = new L12CardInstance?[3];
        player.Field[1] = new L12CardInstance?[3];
        opponent.Hand.Clear();
        opponent.Field[1] = new L12CardInstance?[3];
        var deployment = Instance("S02-0009", "defense-negated-source");
        var counter = Instance("S02-0015", "defense-negated-entry");
        player.Hand.AddRange([deployment, counter]);
        AddMorale(player, deployment.Cost);
        var absoluteDefense = Instance("S01-0016", "defense-negated-absolute");
        absoluteDefense.Hidden = true;
        absoluteDefense.SetRound = 0;
        var discard = Instance("S01-0003", "defense-negated-discard");
        opponent.Field[1][0] = absoluteDefense;
        opponent.Hand.Add(discard);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", deployment.InstanceId)).Accepted);
        var selection = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: selection.PromptId,
            CardInstanceIds: [counter.InstanceId])).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "1:0")).Accepted);

        var ownPriority = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: ownPriority.PromptId, Choice: "pass")).Accepted);
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(1, response.PlayerIndex);
        Assert.Contains(absoluteDefense.InstanceId, response.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: response.PromptId,
            Choice: absoluteDefense.InstanceId)).Accepted);
        var discardPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(discard.InstanceId, discardPrompt.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: discardPrompt.PromptId,
            Choice: discard.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Contains(counter, player.Hand);
        Assert.DoesNotContain(counter, player.Field.SelectMany(row => row).OfType<L12CardInstance>());
        Assert.Contains(discard, opponent.Graveyard);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-negated"
            && entry.EffectResultStatus == "negated");
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0009")]
    [Trait("L12Evidence", "entry:defense-deployment-reconnect-duplicate")]
    [L12AbilityEvidence("S02-0009:ability:play:ff53cfd909161da1", "reconnect", "duplicate-submit")]
    public void DefenseDeploymentRestoresItsDeclaredCounterAndRejectsTheConsumedSelectionPrompt()
    {
        var game = Create(seed: 62064, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        player.Graveyard.Clear();
        player.Field[0] = new L12CardInstance?[3];
        player.Field[1] = new L12CardInstance?[3];
        var deployment = Instance("S02-0009", "defense-restore-source");
        var counter = Instance("S02-0015", "defense-restore-counter");
        player.Hand.AddRange([deployment, counter]);
        AddMorale(player, deployment.Cost);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", deployment.InstanceId)).Accepted);
        var selection = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: selection.PromptId,
            CardInstanceIds: [counter.InstanceId])).Accepted);
        Assert.False(game.Handle(0, new L12Command("resolvePrompt", PromptId: selection.PromptId,
            CardInstanceIds: [counter.InstanceId])).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "1:0")).Accepted);

        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0),
            game.CardFactSignalSequence, autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
        PassResponses(game);

        Assert.Equal(counter.InstanceId, game.State.Players[0].Field[1][0]?.InstanceId);
    }

    [Fact]
    [L12AbilityEvidence("S02-0012:ability:granted:e5bb0cce96aba072", "normal", "presentation-consumers")]
    public void PrayerRitualPublicRevealRequiresBothPlayersToAcknowledgeTheCard()
    {
        var game = Create(seed: 6207);
        var player = game.State.Players[0];
        var prayer = TakeCard(game, 0, "S02-0012");
        var disaster = Instance("S01-DS01", "prayer-disaster");
        game.State.DisasterDeck.Add(disaster);
        AddMorale(player, 1);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", prayer.InstanceId)).Accepted);
        var consent = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(1, consent.PlayerIndex);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: consent.PromptId, Choice: "agree")).Accepted);

        Assert.Equal(2, game.State.PendingPrompts.Count);
        Assert.All(game.State.PendingPrompts, prompt =>
        {
            Assert.Equal("s2-prayer-public-confirm", prompt.Continuation);
            Assert.Equal(disaster.InstanceId, prompt.Data["previewCardId"]);
            Assert.Equal("information-card", prompt.Data["previewPresentation"]);
        });
        foreach (var prompt in game.State.PendingPrompts.ToArray())
            Assert.True(game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                CardInstanceIds: [])).Accepted);

        Assert.Empty(game.State.PendingPrompts);
        Assert.Contains(player.Graveyard, card => card.InstanceId == prayer.InstanceId);
        Assert.Same(disaster, game.State.DisasterDeck[0]);
    }

    [Fact]
    [L12AbilityEvidence("S02-0012:ability:granted:1c5ef0343f70615c", "normal", "presentation-consumers")]
    public void PrayerRitualCanSpendMoraleForAPrivatePreviewAfterRefusal()
    {
        var game = Create(seed: 6208);
        var player = game.State.Players[0];
        var prayer = TakeCard(game, 0, "S02-0012");
        var disaster = Instance("S01-DS02", "private-prayer-disaster");
        game.State.DisasterDeck.Add(disaster);
        AddMorale(player, 2);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", prayer.InstanceId)).Accepted);
        var consent = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: consent.PromptId, Choice: "refuse")).Accepted);
        var payment = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", payment.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: payment.PromptId, Choice: "mode:use")).Accepted);
        // 两张士气均为本次费用且没有选择差异，公共费用组件应直接支付。
        PassResponses(game);

        var preview = Assert.Single(game.State.PendingPrompts);
        Assert.True(preview.IsPrivate);
        Assert.Equal(disaster.InstanceId, preview.Data["previewCardId"]);
        Assert.Equal("information-card", preview.Data["previewPresentation"]);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: preview.PromptId,
            CardInstanceIds: [])).Accepted);
        Assert.Contains(player.Graveyard, card => card.InstanceId == prayer.InstanceId);
    }

    [Fact]
    [L12AbilityEvidence("S02-0012:ability:granted:e5bb0cce96aba072", "negated")]
    public void PrayerRitualNegationStopsThePublicBranchBeforeConsentOrDisclosure()
    {
        var game = Create(seed: 62081, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var prayer = TakeCard(game, 0, "S02-0012");
        var disaster = Instance("S01-DS01", "prayer-negated-disaster");
        game.State.DisasterDeck.Insert(0, disaster);
        AddMorale(player, 1);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", prayer.InstanceId)).Accepted);
        Assert.Single(game.State.EffectStack).Negated = true;
        PassResponses(game);

        Assert.Empty(game.State.PendingPrompts);
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "reveal"
            && entry.Cards.Any(card => card.InstanceId == disaster.InstanceId));
        Assert.Same(disaster, game.State.DisasterDeck[0]);
    }

    [Fact]
    [L12AbilityEvidence("S02-0012:ability:granted:e5bb0cce96aba072", "no-target")]
    [L12AbilityEvidence("S02-0012:ability:granted:1c5ef0343f70615c", "no-target", "payment-cancel")]
    public void PrayerRitualHandlesAnEmptyDisasterDeckAndDeclinedPrivatePaymentWithoutStalling()
    {
        var publicGame = Create(seed: 62082);
        var publicPlayer = publicGame.State.Players[0];
        var publicPrayer = TakeCard(publicGame, 0, "S02-0012");
        publicGame.State.DisasterDeck.Clear();
        AddMorale(publicPlayer, 1);
        publicGame.State.ActivePlayer = 0;
        publicGame.State.Phase = L12Phase.Main;

        Assert.True(publicGame.Handle(0, new L12Command("playCard", publicPrayer.InstanceId)).Accepted);
        var publicConsent = Assert.Single(publicGame.State.PendingPrompts);
        Assert.True(publicGame.Handle(1, new L12Command("resolvePrompt",
            PromptId: publicConsent.PromptId, Choice: "agree")).Accepted);
        Assert.Empty(publicGame.State.PendingPrompts);
        Assert.Empty(publicGame.State.EffectStack);

        var noTargetGame = Create(seed: 62083);
        var noTargetPlayer = noTargetGame.State.Players[0];
        var noTargetPrayer = TakeCard(noTargetGame, 0, "S02-0012");
        noTargetGame.State.DisasterDeck.Clear();
        AddMorale(noTargetPlayer, 2);
        noTargetGame.State.ActivePlayer = 0;
        noTargetGame.State.Phase = L12Phase.Main;
        Assert.True(noTargetGame.Handle(0, new L12Command("playCard", noTargetPrayer.InstanceId)).Accepted);
        var refusal = Assert.Single(noTargetGame.State.PendingPrompts);
        Assert.True(noTargetGame.Handle(1, new L12Command("resolvePrompt",
            PromptId: refusal.PromptId, Choice: "refuse")).Accepted);
        Assert.Empty(noTargetGame.State.PendingPrompts);
        Assert.Empty(noTargetGame.State.PendingActivations);

        var cancelGame = Create(seed: 62084);
        var cancelPlayer = cancelGame.State.Players[0];
        var cancelPrayer = TakeCard(cancelGame, 0, "S02-0012");
        cancelGame.State.DisasterDeck.Insert(0, Instance("S01-DS02", "prayer-cancel-disaster"));
        AddMorale(cancelPlayer, 2);
        cancelGame.State.ActivePlayer = 0;
        cancelGame.State.Phase = L12Phase.Main;
        Assert.True(cancelGame.Handle(0, new L12Command("playCard", cancelPrayer.InstanceId)).Accepted);
        var cancelConsent = Assert.Single(cancelGame.State.PendingPrompts);
        Assert.True(cancelGame.Handle(1, new L12Command("resolvePrompt",
            PromptId: cancelConsent.PromptId, Choice: "refuse")).Accepted);
        var privateDeclaration = Assert.Single(cancelGame.State.PendingPrompts);
        var tappedBeforeDecline = cancelPlayer.Morale.Count(card => card.Tapped);
        Assert.True(cancelGame.Handle(0, new L12Command("resolvePrompt",
            PromptId: privateDeclaration.PromptId, Choice: "mode:none")).Accepted);
        Assert.Equal(tappedBeforeDecline, cancelPlayer.Morale.Count(card => card.Tapped));
        Assert.Empty(cancelGame.State.PendingPrompts);
        Assert.Empty(cancelGame.State.EffectStack);
    }

    [Fact]
    [L12AbilityEvidence("S02-0012:ability:granted:e5bb0cce96aba072", "reconnect", "duplicate-submit")]
    public void PrayerPublicAcknowledgementsSurviveRestoreAndRejectDuplicateConfirmation()
    {
        var game = Create(seed: 62085);
        var player = game.State.Players[0];
        var prayer = TakeCard(game, 0, "S02-0012");
        game.State.DisasterDeck.Insert(0, Instance("S01-DS01", "prayer-public-restore"));
        AddMorale(player, 1);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        Assert.True(game.Handle(0, new L12Command("playCard", prayer.InstanceId)).Accepted);
        var consent = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: consent.PromptId,
            Choice: "agree")).Accepted);
        Assert.Equal(2, game.State.PendingPrompts.Count);

        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence);
        var first = game.State.PendingPrompts.OrderBy(prompt => prompt.PlayerIndex).First();
        Assert.True(game.Handle(first.PlayerIndex, new L12Command("resolvePrompt",
            PromptId: first.PromptId, CardInstanceIds: [])).Accepted);
        Assert.False(game.Handle(first.PlayerIndex, new L12Command("resolvePrompt",
            PromptId: first.PromptId, CardInstanceIds: [])).Accepted);
        var second = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(second.PlayerIndex, new L12Command("resolvePrompt",
            PromptId: second.PromptId, CardInstanceIds: [])).Accepted);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
    }

    [Fact]
    [L12AbilityEvidence("S02-0012:ability:granted:1c5ef0343f70615c", "reconnect", "duplicate-submit")]
    public void PrayerPrivateDeclarationAndPreviewSurviveRestoreAndRejectConsumedPrompts()
    {
        var game = Create(seed: 62086);
        var player = game.State.Players[0];
        var prayer = TakeCard(game, 0, "S02-0012");
        game.State.DisasterDeck.Insert(0, Instance("S01-DS02", "prayer-private-restore"));
        AddMorale(player, 2);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        Assert.True(game.Handle(0, new L12Command("playCard", prayer.InstanceId)).Accepted);
        var consent = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: consent.PromptId,
            Choice: "refuse")).Accepted);

        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence);
        var declaration = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
            Choice: "mode:use")).Accepted);
        Assert.False(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);

        var preview = Assert.Single(game.State.PendingPrompts);
        var previewCheckpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, previewCheckpoint,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: preview.PromptId,
            CardInstanceIds: [])).Accepted);
        Assert.False(game.Handle(0, new L12Command("resolvePrompt", PromptId: preview.PromptId,
            CardInstanceIds: [])).Accepted);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
    }

    [Fact]
    public void HolyLockAttachesToAnEnemyArtifactDisablesItAndCanBeDiscarded()
    {
        var game = Create(seed: 6214);
        var owner = game.State.Players[0];
        var opponent = game.State.Players[1];
        var holyLock = TakeCard(game, 0, "S02-0013");
        var artifact = Instance("S01-0117", "holy-lock-target");
        opponent.Relic = artifact;
        AddMorale(owner, 2);
        AddMorale(opponent, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", holyLock.InstanceId)).Accepted);
        var attachPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", attachPrompt.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: attachPrompt.PromptId,
            CardInstanceIds: [artifact.InstanceId])).Accepted);

        Assert.Contains(holyLock, artifact.AttachedCards);
        Assert.DoesNotContain(holyLock, owner.Graveyard);
        Assert.False(game.Handle(1, new L12Command("activateAbility", artifact.InstanceId, Ability: "artifactDraw")).Accepted);

        game.State.ActivePlayer = 1;
        Assert.True(game.Handle(1, new L12Command("activateAbility", artifact.InstanceId, Ability: "discardHolyLock")).Accepted);
        Assert.Empty(artifact.AttachedCards);
        Assert.Contains(holyLock, owner.Graveyard);
    }

    [Fact]
    public void ShennongDingCanResetOneUsedMasterAbility()
    {
        var game = CreateTianting(seed: 6210);
        var player = game.State.Players[0];
        var shennong = Instance("S02-0104", "shennong-test");
        player.Hand.Add(shennong);
        AddMorale(player, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", shennong.InstanceId)).Accepted);
        var drawPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", drawPrompt.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: drawPrompt.PromptId,
            Choice: "mode:none")).Accepted);

        var usedKey = "active:master-0:drawCycle";
        player.UsedAbilities.Add(usedKey);
        Assert.True(game.Handle(0, new L12Command("activateAbility", shennong.InstanceId, Ability: "shennongReset")).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            CardInstanceIds: ["drawCycle"])).Accepted);
        var returnPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("resource-return", returnPrompt.Kind);
        var returned = player.Morale.First(card => card.InstanceId == returnPrompt.ValidChoices[0]);
        returned.CannotUntapUntilRound = game.State.Round + 2;
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: returnPrompt.PromptId,
            CardInstanceIds: [returned.InstanceId])).Accepted);

        Assert.True(shennong.Tapped);
        Assert.DoesNotContain(usedKey, player.UsedAbilities);
        Assert.Equal(2, player.Morale.Count);
        var returnedToDeck = Assert.Single(player.MoraleDeck, card => card.InstanceId == returned.InstanceId);
        Assert.False(returnedToDeck.Tapped);
        Assert.Equal(0, returnedToDeck.CannotUntapUntilRound);
    }

    [Fact]
    public void QianKunYangKillsByPrintedTroopsThenMayReturnMoraleToDraw()
    {
        var game = CreateTianting(seed: 6211);
        var player = game.State.Players[0];
        var tactic = Instance("S02-0105", "qianyang-test");
        var target = Instance("S02-0003", "qianyang-target");
        player.Hand.Add(tactic);
        game.State.Players[1].Field[0][0] = target;
        AddMorale(player, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var killTarget = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: killTarget.PromptId,
            CardInstanceIds: [target.InstanceId])).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:draw")).Accepted);
        var returnPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("resource-return", returnPrompt.Kind);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: returnPrompt.PromptId,
            CardInstanceIds: [returnPrompt.ValidChoices[0]])).Accepted);
        PassResponses(game);

        Assert.Contains(target, game.State.Players[1].Graveyard);
        Assert.Equal(2, player.Morale.Count);
        Assert.Contains(tactic, player.Graveyard);
    }

    [Fact]
    public void QianKunYangKeepsItsKillWhenTheLaterReturnCostCannotBePaid()
    {
        var game = CreateTianting(seed: 62111);
        var player = game.State.Players[0];
        var tactic = Instance("S02-0105", "qianyang-staged-cost");
        var target = Instance("S02-0003", "qianyang-staged-target");
        player.Hand.Clear();
        player.Hand.Add(tactic);
        game.State.Players[1].Field[0][0] = target;
        player.Morale.Clear();
        player.TemporaryMorale = tactic.Cost;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var killTarget = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: killTarget.PromptId,
            CardInstanceIds: [target.InstanceId])).Accepted);

        Assert.Empty(game.State.PendingPrompts);
        Assert.Contains(target, game.State.Players[1].Graveyard);
        Assert.Contains(tactic, player.Graveyard);
        Assert.Empty(player.Morale);
        Assert.Equal(0, player.TemporaryMorale);
    }
}
