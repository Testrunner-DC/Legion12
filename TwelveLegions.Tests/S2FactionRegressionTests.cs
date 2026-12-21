using TwelveLegions.Server;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class S2FactionRegressionTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed = 6301, bool? autoPassEmptyResponses = null)
        => new(Catalog, "s2-faction", "S2FACTION", seed, ["甲", "乙"], [0, 0], skipPreparation: true,
            autoPassEmptyResponses: autoPassEmptyResponses);

    private static JsonElement FieldCardView(L12GameEngine game, int viewer, int playerIndex, int row, int slot)
        => JsonSerializer.SerializeToElement(game.SnapshotFor(viewer),
                new JsonSerializerOptions(JsonSerializerDefaults.Web))
            .GetProperty("players")[playerIndex].GetProperty("field")[row][slot];

    private static L12GameEngine CreateWithFirstMaster(string masterId, int seed, int stateFormatVersion = 0)
    {
        var baseDeck = Catalog.DeckAt(0);
        var firstDeck = new L12PresetDeckDefinition
        {
            Name = $"{masterId}测试牌库",
            MasterId = masterId,
            CardIds = [.. baseDeck.CardIds],
            MoraleIds = [.. baseDeck.MoraleIds],
            SpecialIds = [.. baseDeck.SpecialIds],
        };
        var game = new L12GameEngine(Catalog, "s2-faction", "S2FACTION", seed,
            ["甲", "乙"], [firstDeck, baseDeck], skipPreparation: true, stateFormatVersion: stateFormatVersion);
        game.State.ActivePlayer = 0;
        return game;
    }

    private static L12CardInstance Card(string id, string instanceId)
    {
        var definition = Catalog.Cards[id];
        return new L12CardInstance
        {
            InstanceId = instanceId,
            CardId = definition.Id,
            Name = definition.NameZh,
            CardType = definition.CardType,
            Faction = definition.Faction,
            ImageUrl = definition.ImageUrl,
            Cost = definition.Cost ?? 0,
            EffectText = definition.Effect,
            Traits = [.. definition.Traits],
            Profession = definition.Profession,
            BaseTroops = definition.Troops ?? 0,
            Troops = definition.Troops ?? 0,
            DisasterLevel = definition.DisasterLevel ?? 0,
            TrialValue = definition.TrialValue ?? 0,
            CannotAttack = definition.Id is "S02-0005" or "S02-0007" or "S02-0201" or "S02-0603",
        };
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

    private static void PassResponses(L12GameEngine game)
    {
        while (game.State.PendingPrompts.FirstOrDefault()?.Kind == "response")
        {
            var prompt = game.State.PendingPrompts[0];
            Assert.True(game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "pass")).Accepted);
        }
    }

    private static L12StackItem PushEffect(L12GameEngine game, int controller, L12CardInstance source,
        string trigger, string text, Dictionary<string, string> data)
    {
        var method = typeof(L12GameEngine).GetMethod("PushEffect", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        return Assert.IsType<L12StackItem>(method.Invoke(game,
            [controller, source, trigger, text, null, data]));
    }

    private static void InvokePrivate(L12GameEngine game, string methodName, params object?[] args)
    {
        var method = typeof(L12GameEngine).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method.Invoke(game, args);
    }

    [Fact]
    public void ArthurDeathDeclaresHandCardAndBattlefieldSlotBeforeEnteringStack()
    {
        var game = Create(63000);
        var player = game.State.Players[0];
        player.Hand.Clear();
        var knight = Card("S02-0604", "arthur-declared-knight");
        player.Hand.Add(knight);
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-0601", Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var arthur = Assert.IsType<L12CardInstance>(player.Field[0][0]);

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: arthur.InstanceId)).Accepted);
        PassResponses(game);
        var modePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", modePrompt.Continuation);
        Assert.Contains("mode:use", modePrompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: modePrompt.PromptId,
            Choice: "mode:use")).Accepted);
        var cardPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", cardPrompt.Continuation);
        Assert.Contains(knight.InstanceId, cardPrompt.ValidChoices);
        Assert.DoesNotContain(game.State.EffectStack, item => item.SourceCardId == "S02-0601");

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: cardPrompt.PromptId,
            Choice: knight.InstanceId)).Accepted);
        var slotPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("slot", slotPrompt.Kind);
        var slot = slotPrompt.ValidChoices[0];
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: slot)).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(knight, player.Hand);
        Assert.Contains(player.Field.SelectMany(row => row), card => card?.InstanceId == knight.InstanceId && !card.Tapped);
    }

    [Fact]
    public void TheseusDeathDeclaresPromotionRecoveryAndRevealsItBeforeResolution()
    {
        var game = Create(63001);
        var player = game.State.Players[0];
        var promotion = Card("S02-0501", "theseus-declared-promotion");
        player.Graveyard.Add(promotion);
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-0518", Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var theseus = Assert.IsType<L12CardInstance>(player.Field[0][0]);

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: theseus.InstanceId)).Accepted);
        PassResponses(game);
        var modePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", modePrompt.Continuation);
        Assert.Contains("mode:use", modePrompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: modePrompt.PromptId,
            Choice: "mode:use")).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        Assert.Contains(promotion.InstanceId, prompt.ValidChoices);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: promotion.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Contains(promotion, player.Hand);
        Assert.DoesNotContain(promotion, player.Graveyard);
        Assert.Contains(game.State.Events, entry => entry.Type == "return"
            && entry.Cards.Any(card => card.InstanceId == promotion.InstanceId));
        Assert.Contains(game.State.Events, entry => entry.Type == "reveal"
            && entry.Cards.Any(card => card.InstanceId == promotion.InstanceId));
    }

    [Fact]
    public void HeraclesMayDeclineItsDrawTwoDiscardOneEnterEffect()
    {
        var game = Create(63010);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        player.Library.AddRange([Card("S02-0503", "heracles-draw-one"), Card("S02-0504", "heracles-draw-two")]);

        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-0502", Row: 0, Slot: 0)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        Assert.Contains("mode:none", prompt.ValidChoices);
        Assert.Equal(2, player.Library.Count);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: "mode:none")).Accepted);
        Assert.Empty(player.Hand);
        Assert.Equal(2, player.Library.Count);
        Assert.Empty(game.State.PendingPrompts);
    }

    [Fact]
    public void GoldenScarabEnterEffectSummonsStartingGraveyardBeetleToChosenSlot()
    {
        var game = Create(63011);
        var player = game.State.Players[0];
        var beetle = Card("S02-0201", "golden-scarab-beetle");
        beetle.OwnerIndex = 0;
        player.Graveyard.Add(beetle);

        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-0205")).Accepted);
        PassResponses(game);

        var chooseCard = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", chooseCard.Continuation);
        Assert.Contains(beetle.InstanceId, chooseCard.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: chooseCard.PromptId,
            Choice: beetle.InstanceId)).Accepted);
        var chooseSlot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", chooseSlot.Continuation);
        Assert.Equal(beetle.InstanceId, chooseSlot.Data["previewCardId"]);
        Assert.Equal("handled-card", chooseSlot.Data["previewPresentation"]);
        var destination = Assert.Single(chooseSlot.ValidChoices.Take(1));
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: chooseSlot.PromptId,
            Choice: destination)).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(beetle, player.Graveyard);
        Assert.Contains(player.Field.SelectMany(row => row), card => card?.InstanceId == beetle.InstanceId && !card.Tapped);
    }

    [Fact]
    public void GoldScarabBlocksOtherArtifactsButAllowsAnotherGoldScarab()
    {
        var game = Create(630111);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Relic = Card("S02-0205", "artifact-blocker-scarab");
        var differentArtifact = Card("S02-0520", "blocked-different-scarab");
        var sameArtifact = Card("S02-0205", "allowed-same-scarab");
        player.Hand.AddRange([differentArtifact, sameArtifact]);
        AddMorale(player, sameArtifact.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var snapshot = JsonSerializer.SerializeToElement(game.SnapshotFor(0),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var hand = snapshot.GetProperty("players")[0].GetProperty("hand");
        var blockedView = hand.EnumerateArray().Single(card =>
            card.GetProperty("instanceId").GetString() == differentArtifact.InstanceId);
        var allowedView = hand.EnumerateArray().Single(card =>
            card.GetProperty("instanceId").GetString() == sameArtifact.InstanceId);
        Assert.StartsWith("〈黄金圣甲虫〉", blockedView.GetProperty("playBlockedReason").GetString());
        Assert.Equal(JsonValueKind.Null, allowedView.GetProperty("playBlockedReason").ValueKind);

        var differentResult = game.Handle(0, new L12Command("playCard", differentArtifact.InstanceId));
        var sameResult = game.Handle(0, new L12Command("playCard", sameArtifact.InstanceId));
        Assert.False(differentResult.Accepted);
        Assert.True(sameResult.Accepted, sameResult.Error);
        Assert.StartsWith("〈黄金圣甲虫〉", differentResult.Error);
        Assert.Contains(differentArtifact, player.Hand);
        Assert.DoesNotContain(sameArtifact, player.Hand);
    }

    [Fact]
    public void GoldenScarabDebuffDoesNotRestTheArtifactUsesItsOwnTurnKeyAndKillsAtZero()
    {
        var game = Create(630113);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var scarab = Card("S02-0205", "scarab-debuff-source");
        var discard = Card("S02-0003", "scarab-debuff-discard");
        var target = Card("S02-0005", "scarab-debuff-target");
        player.Relic = scarab;
        player.Hand.Clear();
        player.Hand.Add(discard);
        opponent.Field[0][0] = target;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", scarab.InstanceId,
            Ability: "scarabDebuff")).Accepted);
        var discardPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discardPrompt.PromptId,
            Choice: discard.InstanceId)).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            CardInstanceIds: [target.InstanceId])).Accepted);
        PassResponses(game);

        Assert.False(scarab.Tapped);
        Assert.Contains(discard, player.Graveyard);
        Assert.Contains(target, opponent.Graveyard);
        Assert.False(game.Handle(0, new L12Command("activateAbility", scarab.InstanceId,
            Ability: "scarabDebuff")).Accepted);
        Assert.DoesNotContain($"active:{scarab.InstanceId}:scarabSummon", player.UsedAbilities);
    }

    [Theory]
    [InlineData(false, true, "以休整〈陵墓守卫〉支付1士气")]
    [InlineData(true, false, "消耗1士气；额外休整〈陵墓守卫〉")]
    [InlineData(true, true, "以休整〈陵墓守卫〉支付1士气；额外休整〈陵墓守卫〉")]
    public void MedjedResponseSeparatesThePaidGuardFromThePublicTargetAfterRestore(
        bool strong, bool payWithGuard, string expectedCost)
    {
        var game = CreateWithFirstMaster("S01-02M3", 630116, stateFormatVersion: 2);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        player.Morale.Clear();
        if (payWithGuard) player.Field[0][2] = Card("S01-0212", "pay");
        else AddMorale(player, 1);
        if (strong) player.Field[0][1] = Card("S01-0212", "extra");
        opponent.Field[0][1] = Card("S02-0601", "victim");
        opponent.Field[1][2] = Card("S01-0016", "counter");
        opponent.Hand.Add(Card("S01-0001", "discard"));
        game.State.Round = 8;
        game.State.Phase = L12Phase.Main;

        void Choose(string choice)
        {
            var prompt = Assert.Single(game.State.PendingPrompts);
            var result = game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                PromptId: prompt.PromptId, Choice: choice));
            Assert.True(result.Accepted, result.Error);
        }

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "medjedDebuff")).Accepted);
        Choose(strong ? "mode:strong" : "mode:normal");
        if (strong) Choose("extra");
        Choose("victim");
        if (game.State.PendingPrompts.SingleOrDefault()?.PlayerIndex == 0) Choose("pass");

        for (var step = 0; step < 2; step++)
        {
            if (step == 1)
                game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
                    game.RandomState!.Value, game.CardFactSignalSequence,
                    autoPassEmptyResponses: true, concealHiddenResponseAvailability: false);
            var response = Assert.Single(game.State.PendingPrompts);
            Assert.Equal(1, response.PlayerIndex);
            Assert.Contains("counter", response.ValidChoices);
            Assert.Equal(expectedCost, response.Data["responsePaidCostSummary"]);
            Assert.Contains("你的前排中格〈亚瑟王〉", response.Text);
            Assert.Equal("[\"victim\"]", response.Data["responseTargetIds"]);
            var stack = JsonSerializer.SerializeToElement(game.SnapshotFor(1),
                new JsonSerializerOptions(JsonSerializerDefaults.Web)).GetProperty("effectStack")[0];
            Assert.Equal("victim", Assert.Single(stack.GetProperty("publicTargetIds").EnumerateArray()).GetString());
            Assert.Contains("你的前排中格〈亚瑟王〉",
                Assert.Single(stack.GetProperty("publicTargetLabels").EnumerateArray()).GetString());
        }
        PassResponses(game);
        Assert.Equal(strong ? 2000 : 4000, game.State.Players[1].Field[0][1]!.Troops);
    }

    [Fact]
    public void MedjedDeclaresStrongModeGuardAndTargetBeforePayingAtomically()
    {
        var game = CreateWithFirstMaster("S01-02M3", 630114);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        AddMorale(player, 1);
        var guard = Card("S01-0212", "medjed-strong-guard");
        var target = Card("S02-0601", "medjed-debuff-target");
        player.Field[0][0] = guard;
        opponent.Field[0][0] = target;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "medjedDebuff")).Accepted);
        var modePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(["mode:normal", "mode:strong", "skip"], modePrompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: modePrompt.PromptId,
            Choice: "mode:strong")).Accepted);
        var guardPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(guard.InstanceId, guardPrompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: guardPrompt.PromptId,
            Choice: guard.InstanceId)).Accepted);
        Assert.False(guard.Tapped);
        Assert.All(player.Morale, morale => Assert.False(morale.Tapped));

        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        PassResponses(game);

        Assert.True(guard.Tapped);
        Assert.Single(player.Morale, morale => morale.Tapped);
        Assert.Equal(2000, target.Troops);
        Assert.DoesNotContain(game.State.PendingPrompts,
            prompt => prompt.Data.GetValueOrDefault("action") is "medjed-extra-choice" or "medjed-extra-guard");
    }

    [Fact]
    public void MedjedNormalModeMayUseATombGuardAsItsOrdinaryOneResourcePayment()
    {
        var game = CreateWithFirstMaster("S01-02M3", 630115);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        player.Morale.Clear();
        var guard = Card("S01-0212", "medjed-normal-resource");
        var target = Card("S02-0601", "medjed-normal-target");
        player.Field[0][0] = guard;
        opponent.Field[0][0] = target;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "medjedDebuff")).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.DoesNotContain("mode:strong", mode.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:normal")).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        PassResponses(game);

        Assert.True(guard.Tapped);
        Assert.Equal(4000, target.Troops);
    }

    [Fact]
    public void AndvaranautBlocksEveryArtifactFromHandAndReachesTheSnapshot()
    {
        var game = Create(630112);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Relic = Card("S02-0305", "artifact-blocker-ring");
        var differentArtifact = Card("S02-0520", "blocked-different-ring");
        var sameArtifact = Card("S02-0305", "blocked-same-ring");
        player.Hand.AddRange([differentArtifact, sameArtifact]);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var snapshot = JsonSerializer.SerializeToElement(game.SnapshotFor(0),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var hand = snapshot.GetProperty("players")[0].GetProperty("hand");
        Assert.All(hand.EnumerateArray(), card =>
            Assert.StartsWith("〈安德华拉诺特〉", card.GetProperty("playBlockedReason").GetString()));

        foreach (var card in player.Hand.ToArray())
        {
            var result = game.Handle(0, new L12Command("playCard", card.InstanceId));
            Assert.False(result.Accepted);
            Assert.StartsWith("〈安德华拉诺特〉", result.Error);
            Assert.Contains(card, player.Hand);
        }
    }

    [Theory]
    [InlineData("S01-0301", true)]
    [InlineData("S01-0309", true)]
    [InlineData("S02-0203", true)]
    [InlineData("S02-0301", true)]
    [InlineData("S02-0402", true)]
    [InlineData("S02-0512", true)]
    public void OptionalDeathDrawClusterMayDeclineWithoutDrawingOrDiscarding(string cardId,
        bool usesPublicDeclaration)
    {
        var game = Create(63012);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        player.Library.Add(Card("S02-0504", $"optional-death-draw-{cardId}"));
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, cardId, Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var source = Assert.IsType<L12CardInstance>(player.Field[0][0]);

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0, CardInstanceId: source.InstanceId)).Accepted);
        if (usesPublicDeclaration)
        {
            var declaration = Assert.Single(game.State.PendingPrompts);
            Assert.Equal("pending-activation", declaration.Continuation);
            Assert.Contains("mode:none", declaration.ValidChoices);
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
                Choice: "mode:none")).Accepted);
        }
        else
        {
            PassResponses(game);
            var prompt = Assert.Single(game.State.PendingPrompts);
            Assert.Equal("s2-optional-death-draw", prompt.Data["action"]);
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                Choice: "no")).Accepted);
        }
        Assert.Empty(player.Hand);
        Assert.Single(player.Library);
        Assert.Empty(game.State.PendingPrompts);
    }

    [Theory]
    [InlineData("S01-0301")]
    [InlineData("S01-0309")]
    [InlineData("S02-0203")]
    [InlineData("S02-0402")]
    [InlineData("S02-0512")]
    public void VerifiedOptionalDeathDrawResumesAfterYesAndDrawsExactlyOnce(string cardId)
    {
        var game = Create(63013);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        var drawn = Card("S02-0504", $"verified-optional-draw-{cardId}");
        player.Library.Add(drawn);
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, cardId, Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var source = Assert.IsType<L12CardInstance>(player.Field[0][0]);

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0, CardInstanceId: source.InstanceId)).Accepted);
        var declaration = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", declaration.Continuation);
        Assert.Contains("mode:use", declaration.ValidChoices);
        Assert.Empty(player.Hand);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        Assert.Same(drawn, Assert.Single(player.Hand));
        Assert.Empty(player.Library);
        Assert.Empty(game.State.PendingPrompts);
    }

    [Theory]
    [InlineData("S02-0509", 0, 1)]
    [InlineData("S02-0512", 0, 1)]
    [InlineData("S02-0518", 0, 1)]
    [InlineData("S02-0510", 5, 3)]
    public void StructuredHandConditionsDriveDisplayedPlayCost(string cardId, int godPowerCount, int discount)
    {
        var game = Create(63011 + godPowerCount);
        var player = game.State.Players[0];
        var card = Card(cardId, $"structured-cost-{cardId}");
        player.Hand.Clear();
        player.Hand.Add(card);
        AddMorale(player, Math.Max(1, godPowerCount));
        foreach (var morale in player.Morale.Take(godPowerCount)) morale.IsGodPower = true;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var view = game.SnapshotFor(0).Players[0];
        var hand = Assert.IsType<L12CardInstance[]>(view.GetType().GetProperty("hand")!.GetValue(view));
        Assert.Equal(card.Cost - discount, Assert.Single(hand).PlayCost);
    }

    [Fact]
    public void OdysseusZeroGodPowerDiscountPaysTheStructuredCost()
    {
        var game = Create(63016);
        var player = game.State.Players[0];
        var card = Card("S02-0509", "structured-cost-odysseus");
        player.Hand.Clear();
        player.Hand.Add(card);
        AddMorale(player, card.Cost - 1);
        foreach (var morale in player.Morale)
        {
            morale.IsGodPower = false;
            morale.Tapped = false;
        }
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0));

        Assert.True(result.Accepted, result.Error);
        Assert.Equal(card.Cost - 1, player.Morale.Count(morale => morale.Tapped));
    }

    [Theory]
    [InlineData("S01-0107")]
    [InlineData("S01-0204")]
    [InlineData("S01-0312")]
    [InlineData("S02-0004")]
    [InlineData("S02-0007")]
    [InlineData("S02-0302")]
    [InlineData("S02-0512")]
    [InlineData("S02-0615")]
    public void EveryPrintedFrontRowTauntUsesTheSharedLegalTargetRule(string cardId)
    {
        var game = Create(63017);
        var attacker = Card("S02-0003", $"taunt-attacker-{cardId}");
        var taunt = Card(cardId, $"taunt-target-{cardId}");
        attacker.SummonRound = -1;
        game.State.Players[1].Field[0][0] = attacker;
        game.State.Players[0].Field[0][1] = taunt;
        game.State.ActivePlayer = 1;
        game.State.Phase = L12Phase.Main;

        var legalTargets = game.SnapshotFor(1).LegalAttackTargets[attacker.InstanceId];

        Assert.Contains(taunt.InstanceId, legalTargets);
        Assert.DoesNotContain("master", legalTargets);
    }

    [Fact]
    public void PrintedFrontRowTauntStopsApplyingAfterMovingToTheBackRow()
    {
        var game = Create(63018);
        var attacker = Card("S02-0003", "back-taunt-attacker");
        var aeneas = Card("S02-0512", "back-row-aeneas");
        attacker.SummonRound = -1;
        game.State.Players[1].Field[0][0] = attacker;
        game.State.Players[0].Field[1][1] = aeneas;
        game.State.ActivePlayer = 1;
        game.State.Phase = L12Phase.Main;

        var legalTargets = game.SnapshotFor(1).LegalAttackTargets[attacker.InstanceId];

        Assert.False(L12StructuredCardRules.HasTaunt(aeneas, 1));
        Assert.Contains("master", legalTargets);
    }
    [Fact]
    public void FaithZealotDiscardedByEffectTriggersFreeMasterAbilityWithoutUsingItsTurnCount()
    {
        var game = Create(6310);
        var player = game.State.Players[0];
        player.Hand.Clear();
        var heracles = Card("S02-0502", "faith-heracles");
        var zealot = Card("S02-0006", "faith-zealot-effect-discard");
        player.Hand.AddRange([heracles, zealot]);
        AddMorale(player, heracles.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", heracles.InstanceId, Row: 0, Slot: 0)).Accepted);
        var optional = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", optional.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: optional.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", discard.Continuation);
        Assert.Equal("post-draw-private", discard.Data["declarationTiming"]);
        Assert.DoesNotContain("skip", discard.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discard.PromptId, Choice: zealot.InstanceId)).Accepted);
        PassResponses(game);

        var faith = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", faith.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: faith.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        faith = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-faith-zealot", faith.Data["action"]);
        Assert.Contains("drawCycle", faith.ValidChoices);
        var moraleBefore = player.Morale.Select(card => (card.InstanceId, card.Tapped)).ToArray();
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: faith.PromptId, Choice: "drawCycle")).Accepted);
        PassResponses(game);

        Assert.Equal(moraleBefore, player.Morale.Select(card => (card.InstanceId, card.Tapped)).ToArray());
        Assert.DoesNotContain("active:master-0:drawCycle", player.UsedAbilities);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("无视全部消耗触发") && entry.Text.Contains("杨戬"));
        Assert.Contains(game.State.PendingPrompts, prompt => prompt.Data.GetValueOrDefault("action") == "yangjian-return-card");
    }

    [Fact]
    public void FaithZealotDiscardedByEffectCannotBypassThorChargeHealthCondition()
    {
        var game = CreateWithFirstMaster("S02-03M1", 63101);
        var player = game.State.Players[0];
        player.Hp = 4;
        player.Hand.Clear();
        var heracles = Card("S02-0502", "faith-thor-heracles");
        var zealot = Card("S02-0006", "faith-thor-zealot");
        player.Hand.AddRange([heracles, zealot]);
        AddMorale(player, heracles.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", heracles.InstanceId, Row: 0, Slot: 0)).Accepted);
        var optional = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: optional.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discard.PromptId,
            Choice: zealot.InstanceId)).Accepted);
        PassResponses(game);

        var faithDeclaration = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: faithDeclaration.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        var faith = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Data.GetValueOrDefault("action") == "s2-faith-zealot");
        Assert.Contains("thorCharge", faith.ValidChoices);
        Assert.Equal("我方主宰血量需要不高于3", faith.Data["disabledChoice:thorCharge"]);
        var result = game.Handle(0, new L12Command("resolvePrompt", PromptId: faith.PromptId,
            Choice: "thorCharge"));

        Assert.True(result.Accepted, result.Error);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-failed"
            && entry.Text.Contains("不高于3", StringComparison.Ordinal));
        Assert.Null(game.State.FreeMasterActivation);
        Assert.DoesNotContain(game.State.EffectStack,
            item => item.Data.GetValueOrDefault("ability") == "thorCharge");
        Assert.DoesNotContain(player.UsedAbilities, key => key.Contains("thorCharge", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void FaithZealotDiscardedAsAColonCostDoesNotTrigger()
    {
        var game = Create(6311);
        var player = game.State.Players[0];
        player.Hand.Clear();
        var naotora = Card("S02-0402", "faith-cost-naotora");
        var zealot = Card("S02-0006", "faith-zealot-cost-discard");
        var target = Card("S02-0401", "faith-cost-ready-target");
        target.Tapped = true;
        player.Hand.AddRange([naotora, zealot]);
        player.Field[0][1] = target;
        AddMorale(player, naotora.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", naotora.InstanceId, Row: 0, Slot: 0)).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:use")).Accepted);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", discard.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discard.PromptId, Choice: zealot.InstanceId)).Accepted);
        var ready = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", ready.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: ready.PromptId, Choice: target.InstanceId)).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Data.GetValueOrDefault("action") == "s2-faith-zealot");
        Assert.DoesNotContain(player.UsedAbilities, key => key.Contains("faith-zealot", StringComparison.OrdinalIgnoreCase));
        Assert.False(target.Tapped);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FaithZealotSameBatchCopiesShareNameButDecliningFirstLeavesSecondAvailable(bool declineFirst)
    {
        var game = Create(63111);
        var player = game.State.Players[0];
        var beowulf = Card("S01-0301", "faith-double-mill-source");
        var first = Card("S02-0006", "faith-double-first");
        var second = Card("S02-0006", "faith-double-second");
        player.Hand.Clear();
        player.Library.Clear();
        player.Hand.Add(beowulf);
        player.Library.AddRange([first, second, Card("S01-0001", "faith-double-draw")]);
        AddMorale(player, beowulf.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", beowulf.InstanceId,
            Row: 0, Slot: 0)).Accepted);

        var declarations = 0;
        var generatedChoices = 0;
        for (var safety = 0; safety < 20; safety++)
        {
            PassResponses(game);
            if (game.State.PendingPrompts.Count == 0) break;
            var prompt = Assert.Single(game.State.PendingPrompts);
            if (prompt.Kind == "trigger-order")
            {
                Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                    CardInstanceIds: prompt.ValidChoices.ToList())).Accepted);
                continue;
            }
            if (prompt.Continuation == "pending-activation")
            {
                Assert.Equal("S02-0006", Assert.Single(game.State.PendingActivations).SourceCardId);
                declarations++;
                Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                    Choice: declineFirst && declarations == 1 ? "mode:none" : "mode:use")).Accepted);
                continue;
            }
            Assert.Equal("s2-faith-zealot", prompt.Data.GetValueOrDefault("action"));
            generatedChoices++;
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                Choice: "skip")).Accepted);
        }

        Assert.Equal(declineFirst ? 2 : 1, declarations);
        Assert.Equal(1, generatedChoices);
        Assert.Contains("card-name:S02-0006", player.UsedAbilities);
        Assert.DoesNotContain(player.UsedAbilities, key => key.StartsWith("trigger:faith-zealot:"));
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.PendingActivations);
        Assert.Empty(game.State.EffectStack);
        Assert.Empty(game.State.PendingTriggerBatches);
        Assert.Empty(game.State.PendingTriggerStackCandidates);
    }

    [Fact]
    [L12AbilityEvidence("S02-0622:ability:play:d5226a525c565d25",
        "normal", "single-candidate-choice", "presentation-consumers")]
    public void MistletoeCharmDeclaresRunesBeforePayingAndThenDebuffsTarget()
    {
        var game = Create(6312);
        var player = game.State.Players[0];
        var tactic = Card("S02-0622", "mistletoe-charm");
        var target = Card("S02-0004", "mistletoe-target");
        player.Hand.Clear();
        player.Hand.Add(tactic);
        game.State.Players[1].Field[0][0] = target;
        player.SpecialZones.Runes = 2;
        AddMorale(player, 1);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", targetPrompt.Continuation);
        Assert.Contains(target.InstanceId, targetPrompt.ValidChoices);
        Assert.Contains(tactic, player.Hand);
        Assert.Equal(2, player.SpecialZones.Runes);
        Assert.Equal(1, player.Morale.Count(card => !card.Tapped));
        Assert.Empty(game.State.EffectStack);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        var runePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-mistletoe-rune-cost", runePrompt.Continuation);
        Assert.Equal("resource-payment", runePrompt.Kind);
        Assert.Equal(["rune:1", "rune:2", "cancel"], runePrompt.ValidChoices);
        var runePayment = game.Handle(0, new L12Command("resolvePrompt", PromptId: runePrompt.PromptId,
            CardInstanceIds: ["rune:1", "rune:2"]));
        Assert.True(runePayment.Accepted, runePayment.Error);
        if (game.State.EffectStack.Count > 0)
            Assert.Equal(target.InstanceId, game.State.EffectStack[^1].Data["target"]);
        PassResponses(game);

        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Single(player.Morale, card => card.Tapped);
        Assert.Null(game.State.Players[1].Field[0][0]);
        Assert.Contains(target, game.State.Players[1].Graveyard);
        Assert.Equal(target.BaseTroops, target.Troops);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-activation"
            && entry.Cards.Any(card => card.CardId == tactic.CardId));
    }

    [Fact]
    [L12AbilityEvidence("S02-0622:ability:play:d5226a525c565d25", "no-target")]
    public void MistletoeCharmCannotStartWithoutALegalOpponentLegionAndPaysNothing()
    {
        var game = Create(63123);
        var player = game.State.Players[0];
        var tactic = Card("S02-0622", "mistletoe-no-target");
        player.Hand.Clear();
        player.Hand.Add(tactic);
        player.SpecialZones.Runes = 2;
        AddMorale(player, tactic.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var before = game.SerializeFullState();
        var play = game.Handle(0, new L12Command("playCard", tactic.InstanceId));

        Assert.False(play.Accepted);
        Assert.Equal(before, game.SerializeFullState());
        Assert.Contains(tactic, player.Hand);
        Assert.Equal(2, player.SpecialZones.Runes);
        Assert.All(player.Morale, morale => Assert.False(morale.Tapped));
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
    }

    [Fact]
    [L12AbilityEvidence("S02-0622:ability:hand-play:5b5e4bf8f495f21a",
        "payment-cancel", "duplicate-submit", "reconnect")]
    public void MistletoeRunePaymentCanCancelAfterReconnectWithoutChargingOrStaleReplay()
    {
        var game = Create(63124, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var tactic = Card("S02-0622", "mistletoe-cancel-reconnect");
        var target = Card("S02-0602", "mistletoe-cancel-target");
        player.Hand.Clear();
        player.Hand.Add(tactic);
        game.State.Players[1].Field[0][0] = target;
        player.SpecialZones.Runes = 2;
        AddMorale(player, tactic.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        var payment = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("cancel", payment.ValidChoices);

        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
        var restoredPlayer = game.State.Players[0];
        var restoredPayment = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(payment.PromptId, restoredPayment.PromptId);
        var cancel = new L12Command("resolvePrompt", PromptId: restoredPayment.PromptId, Choice: "cancel");
        Assert.True(game.Handle(0, cancel).Accepted);
        Assert.False(game.Handle(0, cancel).Accepted);

        Assert.Contains(restoredPlayer.Hand, card => card.InstanceId == tactic.InstanceId);
        Assert.Equal(2, restoredPlayer.SpecialZones.Runes);
        Assert.All(restoredPlayer.Morale, morale => Assert.False(morale.Tapped));
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.PendingActivations);
        Assert.Empty(game.State.EffectStack);
    }

    [Theory]
    [InlineData(true, "S02-0622")]
    [InlineData(false, "S02-0622")]
    [L12AbilityEvidence("S02-0622:ability:play:d5226a525c565d25", "negated", "target-invalidated")]
    public void MistletoePaidEffectKeepsItsCostWhenNegatedOrItsDeclaredTargetLeaves(bool negate, string _)
    {
        var game = Create(63125 + (negate ? 1 : 0), autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var tactic = Card("S02-0622", $"mistletoe-paid-{negate}");
        var target = Card("S02-0602", $"mistletoe-paid-target-{negate}");
        player.Hand.Clear();
        player.Hand.Add(tactic);
        enemy.Field[0][0] = target;
        player.SpecialZones.Runes = 1;
        AddMorale(player, tactic.Cost - 1);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        var runePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: runePrompt.PromptId,
            CardInstanceIds: ["rune:1"])).Accepted);
        var item = Assert.Single(game.State.EffectStack);
        if (negate)
            item.Negated = true;
        else
        {
            enemy.Field[0][0] = null;
            enemy.Graveyard.Add(target);
        }
        PassResponses(game);

        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Equal(tactic.Cost - 2, player.Morale.Count(morale => morale.Tapped));
        Assert.DoesNotContain(player.Hand, card => card.InstanceId == tactic.InstanceId);
        Assert.Equal(target.BaseTroops, target.Troops);
        if (!negate)
            Assert.Contains(game.State.Events, entry => entry.Type == "effect-failed"
                && entry.EffectResultStatus == "failed");
    }

    [Fact]
    public void GawainConsumesTheRunesClickedOnTheBoard()
    {
        var game = Create(63121);
        var player = game.State.Players[0];
        var gawain = Card("S02-0607", "gawain-rune-payment");
        gawain.SummonRound = 0;
        player.Field[0][0] = gawain;
        player.SpecialZones.Runes = 3;
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", gawain.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var runePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", runePrompt.Continuation);
        Assert.Equal(["rune-count:1", "rune-count:2", "rune-count:3", "skip"], runePrompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: runePrompt.PromptId,
            Choice: "rune-count:2")).Accepted);
        PassResponses(game);

        Assert.Equal(1, player.SpecialZones.Runes);
        Assert.Equal(gawain.BaseTroops + 2000, gawain.Troops);
        Assert.Equal(3, game.State.PendingDefense?.MasterDamage);
    }

    [Fact]
    public void PromotionSelectsAFoundationPaysGodPowerAndBatchesBothEntryTriggers()
    {
        var game = Create(6313);
        var player = game.State.Players[0];
        var foundation = Card("S02-0502", "promotion-foundation");
        var promoted = Card("S02-0501", "promotion-card");
        var shown = Card("S02-0504", "promotion-shown-legion");
        var target = Card("S01-0002", "promotion-target");
        foundation.SummonRound = 2;
        player.Field[0][1] = foundation;
        player.Hand.Clear();
        player.Hand.AddRange([promoted, shown]);
        game.State.Players[1].Field[0][0] = target;
        for (var index = 0; index < 2; index++)
        {
            var morale = new L12MoraleCard
            {
                InstanceId = $"promotion-power-{index}", CardId = "S02-05C1", Tapped = false, IsGodPower = true,
            };
            player.Morale.Add(morale);
        }
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", promoted.InstanceId)).Accepted);
        var foundationPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-promotion-foundation", foundationPrompt.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: foundationPrompt.PromptId,
            Choice: foundation.InstanceId)).Accepted);

        Assert.Same(promoted, player.Field[0][1]);
        Assert.DoesNotContain(promoted, player.Hand);
        Assert.Contains(foundation, promoted.AttachedCards);
        Assert.Equal(foundation.SummonRound, promoted.SummonRound);
        Assert.All(player.Morale.Where(card => card.CardId == "S02-05C1"), card =>
        {
            Assert.True(card.Tapped);
            Assert.False(card.IsGodPower);
        });
        var triggerOrder = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("trigger-batch-order", triggerOrder.Continuation);
        Assert.Equal(2, triggerOrder.ValidChoices.Count);

        var promotionTrigger = triggerOrder.ValidChoices.Single(id =>
            triggerOrder.Data.GetValueOrDefault($"trigger:{id}") == "promotion-enter");
        var enterTrigger = triggerOrder.ValidChoices.Single(id =>
            triggerOrder.Data.GetValueOrDefault($"trigger:{id}") == "enter");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: triggerOrder.PromptId,
            CardInstanceIds: [enterTrigger, promotionTrigger])).Accepted);

        while (game.State.PendingPrompts.FirstOrDefault()?.Continuation == "pending-activation")
        {
            var declaration = game.State.PendingPrompts[0];
            var choice = declaration.ValidChoices.Contains("mode:use") ? "mode:use"
                : declaration.ValidChoices.Contains(shown.InstanceId) ? shown.InstanceId
                : target.InstanceId;
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
                Choice: choice)).Accepted);
        }

        Assert.Equal(2, game.State.Events.Count(entry => entry.Type == "stack-push"
            && entry.Cards.Any(card => card.InstanceId == promoted.InstanceId)));
    }

    [Fact]
    public void HeraclesPromotionRevealIsPublicAndDoesNotBlockOnOpponentConfirmation()
    {
        var game = Create(63132);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var foundation = Card("S02-0502", "heracles-reveal-foundation");
        var promoted = Card("S02-0501", "heracles-reveal-promotion");
        var shown = Card("S02-0503", "heracles-revealed-legion");
        var target = Card("S02-0504", "heracles-reveal-target");
        player.Field[0][0] = foundation;
        opponent.Field[0][0] = target;
        player.Hand.Clear();
        player.Hand.AddRange([promoted, shown]);
        for (var index = 0; index < 2; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"heracles-reveal-power-{index}", CardId = "S02-05C1", IsGodPower = true,
            });
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", promoted.InstanceId)).Accepted);
        var foundationPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: foundationPrompt.PromptId,
            Choice: foundation.InstanceId)).Accepted);
        var triggerOrder = Assert.Single(game.State.PendingPrompts);
        var promotionTrigger = triggerOrder.ValidChoices.Single(id =>
            triggerOrder.Data.GetValueOrDefault($"trigger:{id}") == "promotion-enter");
        var enterTrigger = triggerOrder.ValidChoices.Single(id =>
            triggerOrder.Data.GetValueOrDefault($"trigger:{id}") == "enter");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: triggerOrder.PromptId,
            CardInstanceIds: [promotionTrigger, enterTrigger])).Accepted);
        while (game.State.PendingPrompts.FirstOrDefault()?.Continuation == "pending-activation")
        {
            var declaration = game.State.PendingPrompts[0];
            var choice = declaration.ValidChoices.Contains("mode:use") ? "mode:use"
                : declaration.ValidChoices.Contains(shown.InstanceId) ? shown.InstanceId
                : target.InstanceId;
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
                Choice: choice)).Accepted);
        }
        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "information-confirm");
        var revealEvent = Assert.Single(game.State.Events, actionEvent => actionEvent.Type == "reveal"
            && actionEvent.Cards.Any(card => card.InstanceId == shown.InstanceId));
        Assert.Contains("赫拉克勒斯·晋升展示", revealEvent.Text);
        Assert.Contains("〈阿喀琉斯·晋升〉", revealEvent.Text);
        PassResponses(game);
    }

    [Fact]
    public void AchillesMayAttackLegionsOnSummonOnlyWhenItEnteredByPromotion()
    {
        var ordinaryGame = Create(63130);
        var ordinaryPlayer = ordinaryGame.State.Players[0];
        ordinaryPlayer.Hand.Clear();
        var ordinary = Card("S02-0503", "achilles-ordinary-entry");
        ordinaryPlayer.Hand.Add(ordinary);
        AddMorale(ordinaryPlayer, ordinary.Cost);
        ordinaryGame.State.ActivePlayer = 0;
        ordinaryGame.State.Phase = L12Phase.Main;

        Assert.True(ordinaryGame.Handle(0, new L12Command("playCard", ordinary.InstanceId, Row: 0, Slot: 0)).Accepted);
        PassResponses(ordinaryGame);
        Assert.Equal(-1, ordinary.CanAttackLegionsOnSummonUntilTurn);

        var promotionGame = Create(63131);
        var promotionPlayer = promotionGame.State.Players[0];
        var foundation = Card("S02-0504", "achilles-promotion-foundation");
        var promoted = Card("S02-0503", "achilles-promotion-entry");
        var enemy = Card("S02-0604", "achilles-promotion-target");
        foundation.SummonRound = -1;
        promotionPlayer.Field[0][0] = foundation;
        promotionGame.State.Players[1].Field[0][0] = enemy;
        promotionPlayer.Hand.Clear();
        promotionPlayer.Hand.Add(promoted);
        for (var index = 0; index < 2; index++)
            promotionPlayer.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"achilles-god-power-{index}", CardId = "S02-05C1", IsGodPower = true,
            });
        promotionGame.State.ActivePlayer = 0;
        promotionGame.State.Phase = L12Phase.Main;

        Assert.True(promotionGame.Handle(0, new L12Command("playCard", promoted.InstanceId)).Accepted);
        var chooseFoundation = Assert.Single(promotionGame.State.PendingPrompts);
        Assert.True(promotionGame.Handle(0, new L12Command("resolvePrompt", PromptId: chooseFoundation.PromptId,
            Choice: foundation.InstanceId)).Accepted);
        PassResponses(promotionGame);

        Assert.Equal(promotionGame.State.TurnSerial, promoted.CanAttackLegionsOnSummonUntilTurn);
        Assert.Contains(enemy.InstanceId,
            promotionGame.SnapshotFor(0).LegalAttackTargets[promoted.InstanceId]);
    }

    [Fact]
    public void AchillesIncreasesFinalIncomingRangedCombatDamageByOneThousand()
    {
        var game = Create(63132);
        var attacker = Card("S02-0003", "achilles-ranged-attacker");
        var achilles = Card("S02-0503", "achilles-ranged-target");
        attacker.Troops = 7000;
        attacker.SummonRound = -1;
        achilles.SummonRound = -1;
        game.State.Players[0].Field[1][0] = attacker;
        game.State.Players[1].Field[0][0] = achilles;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", achilles.InstanceId))).Accepted);
        PassResponses(game);

        Assert.Null(game.State.Players[1].Field[0][0]);
        Assert.Contains(achilles, game.State.Players[1].Graveyard);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("受到远程进攻")
            && entry.Text.Contains("最终战斗伤害由 7000 增为 8000"));

        var supportedGame = Create(63133);
        var supportedAttacker = Card("S02-0003", "achilles-supported-attacker");
        var supportedAchilles = Card("S02-0503", "achilles-supported-target");
        var supporter = Card("S02-0004", "achilles-supporter");
        supportedAttacker.Troops = 7000;
        supportedAttacker.SummonRound = -1;
        supportedAchilles.SummonRound = -1;
        supporter.SummonRound = -1;
        supportedGame.State.Players[0].Field[1][0] = supportedAttacker;
        supportedGame.State.Players[1].Field[0][0] = supportedAchilles;
        supportedGame.State.Players[1].Field[1][0] = supporter;
        supportedGame.State.ActivePlayer = 0;
        supportedGame.State.Phase = L12Phase.Main;

        Assert.True(supportedGame.Handle(0, new L12Command("attack", supportedAttacker.InstanceId,
            Target: new L12AttackTarget("legion", supportedAchilles.InstanceId))).Accepted);
        PassResponses(supportedGame);
        Assert.Equal(L12Phase.Defense, supportedGame.State.Phase);
        Assert.Equal(8000, supportedAchilles.Troops);
        Assert.True(supportedGame.Handle(1, new L12Command("resolveDefense",
            SupportInstanceId: supporter.InstanceId)).Accepted);

        Assert.Equal(supportedAchilles.BaseTroops, supportedAchilles.Troops);
        Assert.Same(supportedAchilles, supportedGame.State.Players[1].Field[0][0]);
    }

    [Fact]
    public void AchillesGainsTemporaryFrontRowTauntAfterKillingALegion()
    {
        var game = Create(63134);
        var achilles = Card("S02-0503", "achilles-kill-attacker");
        var victim = Card("S02-0005", "achilles-kill-victim");
        achilles.SummonRound = -1;
        victim.SummonRound = -1;
        game.State.Players[0].Field[0][0] = achilles;
        game.State.Players[1].Field[0][0] = victim;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", achilles.InstanceId,
            Target: new L12AttackTarget("legion", victim.InstanceId))).Accepted);
        PassResponses(game);

        Assert.Contains(victim, game.State.Players[1].Graveyard);
        Assert.True(achilles.TauntUntilTurn > game.State.TurnSerial);
        Assert.Equal(-1, achilles.TauntExpiresAtPlayerTurnStart);
        Assert.Equal(0, achilles.TauntExpiresAtPlayerTurnEnd);
        Assert.Equal(game.State.TurnSerial, achilles.TauntGrantedTurnSerial);
        Assert.True(achilles.TauntRequiresFrontRow);
        Assert.True(L12StructuredCardRules.HasTaunt(achilles, 0));
        Assert.False(L12StructuredCardRules.HasTaunt(achilles, 1));

        var enemyAttacker = Card("S02-0003", "achilles-taunt-enemy");
        enemyAttacker.SummonRound = -1;
        game.State.Players[1].Field[0][1] = enemyAttacker;
        game.State.ActivePlayer = 1;
        game.State.Phase = L12Phase.Main;
        var attackMaster = game.Handle(1, new L12Command("attack", enemyAttacker.InstanceId,
            Target: new L12AttackTarget("master")));

        Assert.False(attackMaster.Accepted);
        Assert.Contains("挑衅", attackMaster.Error);
    }

    [Fact]
    public void AchillesDoesNotGainTauntWhenMercenaryBlocksWithoutAKill()
    {
        var game = Create(631340);
        var attackerPlayer = game.State.Players[0];
        var defender = game.State.Players[1];
        var achilles = Card("S02-0503", "achilles-mercenary-attacker");
        var target = Card("S02-0005", "achilles-mercenary-target");
        var mercenary = Card("S01-0002", "achilles-mercenary-response");
        achilles.SummonRound = target.SummonRound = -1;
        attackerPlayer.Field[0][0] = achilles;
        defender.Field[0][0] = target;
        defender.Hand.Clear();
        defender.Hand.Add(mercenary);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", achilles.InstanceId,
            Target: new L12AttackTarget("legion", target.InstanceId))).Accepted);

        L12Prompt? mercenaryWindow = null;
        for (var step = 0; step < 20 && mercenaryWindow is null; step++)
        {
            var prompt = game.State.PendingPrompts.FirstOrDefault();
            if (prompt is null) continue;
            if (prompt.Kind == "response" && prompt.ValidChoices.Contains(mercenary.InstanceId))
            {
                mercenaryWindow = prompt;
                break;
            }
            var choice = prompt.Kind == "response" ? "pass"
                : prompt.ValidChoices.Contains("skip") ? "skip"
                : prompt.ValidChoices.Contains("no") ? "no"
                : prompt.ValidChoices[0];
            Assert.True(game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice)).Accepted);
        }

        Assert.NotNull(mercenaryWindow);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: mercenaryWindow!.PromptId,
            Choice: mercenary.InstanceId)).Accepted);
        for (var step = 0; step < 20 && game.State.PendingPrompts.Count > 0; step++)
        {
            var prompt = game.State.PendingPrompts[0];
            var choice = prompt.Kind == "response" ? "pass"
                : prompt.ValidChoices.Contains("skip") ? "skip"
                : prompt.ValidChoices.Contains("no") ? "no"
                : prompt.ValidChoices[0];
            Assert.True(game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice)).Accepted);
        }

        Assert.Same(target, defender.Field[0][0]);
        Assert.Contains(mercenary, defender.Graveyard);
        Assert.Equal(-1, achilles.TauntUntilTurn);
        Assert.Equal(-1, achilles.TauntExpiresAtPlayerTurnStart);
        Assert.False(achilles.TauntRequiresFrontRow);
        Assert.DoesNotContain(game.State.Events, entry => entry.Text.Contains("因击杀军团")
            && entry.Cards.Any(card => card.InstanceId == achilles.InstanceId));
    }

    [Fact]
    public void AchillesTauntExpiresAtEndOfItsControllersNextTurnIncludingExtraTurns()
    {
        var game = Create(631341);
        var achilles = Card("S02-0503", "achilles-extra-turn-attacker");
        var victim = Card("S02-0005", "achilles-extra-turn-victim");
        achilles.SummonRound = -1;
        victim.SummonRound = -1;
        game.State.Players[0].Field[0][0] = achilles;
        game.State.Players[1].Field[0][0] = victim;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", achilles.InstanceId,
            Target: new L12AttackTarget("legion", victim.InstanceId))).Accepted);
        PassResponses(game);
        Assert.Equal(0, achilles.TauntExpiresAtPlayerTurnEnd);

        game.State.ExtraTurnsForPlayer = 0;
        Assert.True(game.Handle(0, new L12Command("endTurn")).Accepted);

        Assert.Equal(0, game.State.ActivePlayer);
        Assert.True(L12StructuredCardRules.HasTaunt(achilles, 0));
        Assert.Equal(0, achilles.TauntExpiresAtPlayerTurnEnd);

        Assert.True(game.Handle(0, new L12Command("endTurn")).Accepted);

        Assert.Equal(1, game.State.ActivePlayer);
        Assert.Equal(-1, achilles.TauntUntilTurn);
        Assert.Equal(-1, achilles.TauntExpiresAtPlayerTurnStart);
        Assert.Equal(-1, achilles.TauntExpiresAtPlayerTurnEnd);
    }

    [Fact]
    public void PrideSurchargeCannotReuseTheThreeTombGuardsDiscardedByIsis()
    {
        var game = CreateWithFirstMaster("S01-02M1", 631342);
        var player = game.State.Players[0];
        player.Morale.Clear();
        var initialGuardGraves = player.Graveyard.Count(card => card.CardId == "S01-0212");
        for (var slot = 0; slot < 3; slot++)
            player.Field[0][slot] = Card("S01-0212", $"isis-pride-reserved-{slot}");
        player.Graveyard.Add(Card("S01-0216", "isis-pride-canopic"));
        game.State.ActiveDisaster = Card("S02-DS06", "isis-pride-disaster");
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "isisCanopic"));

        Assert.True(result.Accepted, result.Error);
        var canopic = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: canopic.PromptId,
            Choice: "isis-pride-canopic")).Accepted);
        var reward = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: reward.PromptId,
            Choice: "mode:heal")).Accepted);
        Assert.Contains(game.State.Events, entry => entry.Type == "ability-rejected"
            && entry.Text.Contains("傲慢之罪", StringComparison.Ordinal));
        Assert.Equal(3, player.Field.SelectMany(row => row).Count(card => card?.CardId == "S01-0212"));
        Assert.Equal(initialGuardGraves, player.Graveyard.Count(card => card.CardId == "S01-0212"));
    }

    [Fact]
    public void PrideSurchargeMayUseAnAdditionalActiveTombGuardForIsis()
    {
        var game = CreateWithFirstMaster("S01-02M1", 631343);
        var player = game.State.Players[0];
        player.Morale.Clear();
        var initialGuardGraves = player.Graveyard.Count(card => card.CardId == "S01-0212");
        for (var slot = 0; slot < 3; slot++)
            player.Field[0][slot] = Card("S01-0212", $"isis-pride-cost-front-{slot}");
        player.Field[1][0] = Card("S01-0212", "isis-pride-surcharge-guard");
        player.Graveyard.Add(Card("S01-0216", "isis-pride-guard-canopic"));
        game.State.ActiveDisaster = Card("S02-DS06", "isis-pride-guard-disaster");
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "isisCanopic"));

        Assert.True(result.Accepted, result.Error);
        var guards = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: guards.PromptId,
            CardInstanceIds: ["isis-pride-cost-front-0", "isis-pride-cost-front-1", "isis-pride-cost-front-2"])).Accepted);
        var canopic = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: canopic.PromptId,
            Choice: "isis-pride-guard-canopic")).Accepted);
        var reward = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: reward.PromptId,
            Choice: "mode:heal")).Accepted);
        Assert.Equal(initialGuardGraves + 3, player.Graveyard.Count(card => card.CardId == "S01-0212"));
        var remaining = Assert.Single(player.Field.SelectMany(row => row), card => card?.CardId == "S01-0212");
        Assert.True(remaining!.Tapped);
    }

    [Fact]
    public void CuchulainnEnterGrantsFrontRowImmortalityUntilNextTurnStart()
    {
        var game = Create(631344);

        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-0611", Row: 0, Slot: 0)).Accepted);
        PassResponses(game);

        var cuchulainn = Assert.IsType<L12CardInstance>(game.State.Players[0].Field[0][0]);
        Assert.Equal(1, cuchulainn.ImmortalUses);
        Assert.Equal(int.MaxValue, cuchulainn.ImmortalUntilTurn);
        Assert.Equal(0, cuchulainn.ImmortalExpiresAtPlayerTurnStart);
        Assert.True(cuchulainn.ImmortalRequiresFrontRow);

        game.State.Players[0].Field[0][0] = null;
        game.State.Players[0].Field[1][0] = cuchulainn;
        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: cuchulainn.InstanceId)).Accepted);
        Assert.Contains(cuchulainn, game.State.Players[0].Graveyard);
    }

    [Fact]
    public void OdysseusMayRevealATacticFromHandToGainOneThousandOnAttack()
    {
        var game = Create(63135);
        var player = game.State.Players[0];
        var odysseus = Card("S02-0509", "odysseus-attack");
        var tactic = Card("S02-0522", "odysseus-shown-tactic");
        odysseus.SummonRound = -1;
        player.Field[0][0] = odysseus;
        player.Hand.Clear();
        player.Hand.Add(tactic);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", odysseus.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var activate = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", activate.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: activate.PromptId,
            Choice: "mode:use")).Accepted);
        var show = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(tactic.InstanceId, show.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: show.PromptId,
            Choice: tactic.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Contains(tactic, player.Hand);
        Assert.Equal(odysseus.BaseTroops + 1000, odysseus.Troops);
        Assert.Contains(game.State.Events, entry => entry.Type == "reveal" && entry.Cards.Any(card => card.CardId == tactic.CardId));
    }

    [Fact]
    public void ForgeDiscountIsAppliedToAndConsumedByTheNextPromotion()
    {
        var game = Create(6314);
        var player = game.State.Players[0];
        var forge = Card("S02-0520", "forge-discount-source");
        var foundation = Card("S02-0506", "forge-promotion-foundation");
        var promoted = Card("S02-0505", "forge-promotion-card");
        player.Relic = forge;
        player.Field[0][0] = foundation;
        player.Hand.Clear();
        player.Hand.Add(promoted);
        AddMorale(player, 1);
        player.Morale[0].IsGodPower = true;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", forge.InstanceId,
            Ability: "forgePromotionDiscount")).Accepted);
        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "resource-payment");
        PassResponses(game);
        Assert.Equal(1, player.NextS2PromotionGodPowerDiscount);

        Assert.True(game.Handle(0, new L12Command("playCard", promoted.InstanceId)).Accepted);
        var chooseFoundation = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: chooseFoundation.PromptId,
            Choice: foundation.InstanceId)).Accepted);

        Assert.Same(promoted, player.Field[0][0]);
        Assert.Equal(0, player.NextS2PromotionGodPowerDiscount);
        Assert.True(player.Morale[0].Tapped);
        Assert.True(player.Morale[0].IsGodPower);
    }

    [Fact]
    public void ForgeDeclaresItsReadyAfterKillTargetBeforePayingAndEnteringTheStack()
    {
        var game = Create(6315);
        var player = game.State.Players[0];
        var forge = Card("S02-0520", "forge-ready-source");
        var target = Card("S02-0502", "forge-ready-target");
        player.Relic = forge;
        player.Field[0][0] = target;
        AddMorale(player, 1);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", forge.InstanceId,
            Ability: "forgeReadyOnKill")).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", targetPrompt.Continuation);
        Assert.False(forge.Tapped);
        Assert.DoesNotContain(player.Morale, morale => morale.Tapped);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        Assert.True(forge.Tapped);
        Assert.Single(player.Morale, morale => morale.Tapped);
        PassResponses(game);
        Assert.Equal(game.State.TurnSerial, target.ReadyAfterNextKillUntilTurn);
    }

    [Theory]
    [InlineData("S02-0101")]
    [InlineData("S02-0504")]
    public void FrontRowPrintedProtectionRejectsLowTroopMasterAttack(string protectorId)
    {
        var game = Create(6316);
        var attacker = Card("S02-0003", "low-troop-attacker");
        var protector = Card(protectorId, $"protector-{protectorId}");
        attacker.SummonRound = -1;
        game.State.Players[0].Field[0][0] = attacker;
        game.State.Players[1].Field[0][0] = protector;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var attack = game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master")));

        Assert.False(attack.Accepted);
        Assert.Contains("兵力不高于2000", attack.Error);
    }

    [Fact]
    public void HelenWithGodPowerMakesOpponentChooseAndDiscardOneCard()
    {
        var game = Create(6317);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var helen = Card("S02-0515", "helen-entry");
        var discarded = Card("S02-0001", "helen-discard-target");
        player.Hand.Clear();
        player.Hand.Add(helen);
        opponent.Hand.Clear();
        opponent.Hand.Add(discarded);
        AddMorale(player, helen.Cost);
        player.Morale.Add(new L12MoraleCard
        {
            InstanceId = "helen-god-power", CardId = "S02-05C1", Tapped = false, IsGodPower = true,
        });
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", helen.InstanceId, Row: 0, Slot: 0)).Accepted);
        var payment = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("resource-payment", payment.Kind);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: payment.PromptId,
            CardInstanceIds: player.Morale.Where(card => !card.IsGodPower && !card.Tapped)
                .Take(helen.Cost).Select(card => card.InstanceId).ToList())).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(1, prompt.PlayerIndex);
        Assert.Equal(L12OpponentHandDiscardTriggerEffects.Continuation, prompt.Data["action"]);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: discarded.InstanceId)).Accepted);

        Assert.DoesNotContain(discarded, opponent.Hand);
        Assert.Contains(discarded, opponent.Graveyard);
    }

    [Fact]
    public void CanuteSelectsUpToTwoDifferentlyNamedAsgardLegionsAndTriggersTheirDeathEffects()
    {
        var game = Create(6318);
        var player = game.State.Players[0];
        var canute = Card("S02-0303", "canute-entry");
        var beowulf = Card("S02-0301", "canute-beowulf");
        var duplicate = Card("S02-0301", "canute-beowulf-duplicate");
        player.Hand.Clear();
        player.Hand.Add(canute);
        player.Library.Insert(0, Card("S02-0302", "canute-death-draw"));
        player.Graveyard.AddRange([beowulf, duplicate]);
        AddMorale(player, canute.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", canute.InstanceId, Row: 0, Slot: 0,
            Choice: "normal-cost")).Accepted);
        var choose = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", choose.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: choose.PromptId,
            Choice: "mode:use")).Accepted);
        choose = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", choose.Continuation);

        var invalid = game.Handle(0, new L12Command("resolvePrompt", PromptId: choose.PromptId,
            CardInstanceIds: [beowulf.InstanceId, duplicate.InstanceId]));
        Assert.False(invalid.Accepted);
        Assert.Contains("非同名", invalid.Error);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: choose.PromptId,
            CardInstanceIds: [beowulf.InstanceId])).Accepted);
        PassResponses(game);

        var optional = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", optional.Continuation);
        Assert.Contains("mode:use", optional.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: optional.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", discard.Continuation);
        Assert.Equal("hand-card", discard.Kind);
        Assert.DoesNotContain("skip", discard.ValidChoices);
        Assert.False(discard.Data.ContainsKey("action"));
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("卡纽特大帝触发了1张军团"));
    }

    [Fact]
    public void OkitaEntersWithChargeAndTemporaryTroopsWhenGrassSwordIsInFront()
    {
        var game = Create(6319);
        var player = game.State.Players[0];
        var sword = Card("S01-0417", "okita-grass-sword");
        var okita = Card("S02-0403", "okita-entry");
        player.Field[0][0] = sword;
        player.Hand.Clear();
        player.Hand.Add(okita);
        AddMorale(player, okita.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", okita.InstanceId, Row: 0, Slot: 1)).Accepted);

        Assert.True(okita.HasCharge);
        Assert.Equal(okita.BaseTroops + 1000, okita.Troops);
        Assert.Contains(okita.TimedModifiers, modifier => modifier.Source == "冲田总司" && modifier.TroopsDelta == 1000);
    }

    [Fact]
    public void OkitaAttackMayPlayEligibleTopGaotianyuanLegionForFree()
    {
        var game = Create(63191);
        var player = game.State.Players[0];
        var okita = Card("S02-0403", "okita-attack-play");
        var tomoe = Card("S01-0410", "okita-top-tomoe");
        okita.SummonRound = -1;
        player.Field[0][0] = okita;
        player.Library.Clear();
        player.Library.Add(tomoe);
        var moraleBefore = player.Morale.Count(card => !card.Tapped);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", okita.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-okita-top", mode.Data["action"]);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "play")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", slot.Continuation);
        Assert.Single(game.State.PendingActivations,
            activation => activation.Ability == "effect-generated-free-play"
                && activation.PlayCardInstanceId == tomoe.InstanceId);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: slot.ValidChoices[0])).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(tomoe, player.Library);
        Assert.Contains(player.Field.SelectMany(row => row), card => card?.InstanceId == tomoe.InstanceId);
        Assert.True(tomoe.HasCharge);
        Assert.Equal(moraleBefore, player.Morale.Count(card => !card.Tapped));
        Assert.Contains(game.State.Events, entry => entry.Type == "reveal" && entry.Cards.Any(card => card.CardId == tomoe.CardId));
        Assert.Contains(game.State.Events, entry => entry.Type == "play" && entry.Cards.Any(card => card.CardId == tomoe.CardId));
    }

    [Fact]
    public void OkitaAttackAddsIneligibleTopCardToHand()
    {
        var game = Create(63192);
        var player = game.State.Players[0];
        var okita = Card("S02-0403", "okita-attack-hand");
        var squire = Card("S02-0609", "okita-top-squire");
        okita.SummonRound = -1;
        player.Field[0][0] = okita;
        player.Library.Clear();
        player.Library.Add(squire);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", okita.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(squire, player.Library);
        Assert.Contains(squire, player.Hand);
        Assert.Contains(game.State.Events, entry => entry.Type == "reveal" && entry.Cards.Any(card => card.CardId == squire.CardId));
        Assert.Contains(game.State.AuthorityEvents, entry => entry.Type == "effect-hand-add"
            && entry.TargetInstanceId == squire.InstanceId);
    }

    [Fact]
    public void MercenaryResponseDoesNotSwallowOkitasAttackTrigger()
    {
        var game = Create(63193);
        var attackerPlayer = game.State.Players[0];
        var defender = game.State.Players[1];
        var okita = Card("S02-0403", "okita-mercenary-attacker");
        var target = Card("S01-0102", "okita-mercenary-target");
        var mercenary = Card("S01-0002", "okita-mercenary-response");
        var squire = Card("S02-0609", "okita-mercenary-top");
        okita.SummonRound = target.SummonRound = 0;
        attackerPlayer.Field[0][0] = okita;
        attackerPlayer.Library.Clear();
        attackerPlayer.Library.Add(squire);
        defender.Field[0][0] = target;
        defender.Hand.Clear();
        defender.Hand.Add(mercenary);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", okita.InstanceId,
            Target: new L12AttackTarget("legion", target.InstanceId))).Accepted);

        L12Prompt? mercenaryWindow = null;
        for (var step = 0; step < 20 && mercenaryWindow is null; step++)
        {
            var prompt = game.State.PendingPrompts.FirstOrDefault();
            if (prompt is null) continue;
            if (prompt.Kind == "response" && prompt.ValidChoices.Contains(mercenary.InstanceId))
            {
                mercenaryWindow = prompt;
                break;
            }
            var choice = prompt.Kind == "response" ? "pass"
                : prompt.ValidChoices.Contains("skip") ? "skip"
                : prompt.ValidChoices.Contains("no") ? "no"
                : prompt.ValidChoices[0];
            Assert.True(game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice)).Accepted);
        }

        Assert.NotNull(mercenaryWindow);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: mercenaryWindow!.PromptId,
            Choice: mercenary.InstanceId)).Accepted);
        for (var step = 0; step < 20 && !attackerPlayer.Hand.Contains(squire); step++)
        {
            var prompt = game.State.PendingPrompts.FirstOrDefault();
            if (prompt is null) continue;
            var choice = prompt.Kind == "response" ? "pass"
                : prompt.ValidChoices.Contains("skip") ? "skip"
                : prompt.ValidChoices.Contains("no") ? "no"
                : prompt.ValidChoices[0];
            Assert.True(game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice)).Accepted);
        }

        Assert.Contains(squire, attackerPlayer.Hand);
        Assert.Contains(game.State.AuthorityEvents, entry => entry.Type == "effect-hand-add"
            && entry.TargetInstanceId == squire.InstanceId);
        Assert.Contains(mercenary, defender.Graveyard);
    }

    [Fact]
    public void AsgardEntryThatCanAttackMasterDoesNotGainGeneralCharge()
    {
        var game = Create();
        var player = game.State.Players[0];
        var card = Card("S02-0301", "s2-asgard-master-attack");
        player.Hand.Add(card);
        AddMorale(player, card.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0));
        Assert.True(play.Accepted, play.Error);
        Assert.False(card.HasCharge);
        Assert.Equal(game.State.TurnSerial, card.CanAttackMasterOnSummonUntilTurn);
        Assert.True(game.Handle(0, new L12Command("attack", card.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
    }

    [Fact]
    public void RolloOffersTheFullEligibleGraveyardAndDiscountsByTheOrderedReturnCount()
    {
        var game = Create(630211);
        var player = game.State.Players[0];
        var rollo = Card("S02-0302", "rollo-discount-entry");
        var graveCards = Enumerable.Range(0, 10)
            .Select(index => Card("S01-0301", $"rollo-grave-{index}"))
            .ToArray();
        player.Hand.Clear();
        player.Graveyard.Clear();
        player.Hand.Add(rollo);
        player.Graveyard.AddRange(graveCards);
        AddMorale(player, 4);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", rollo.InstanceId, Row: 0, Slot: 0)).Accepted);
        var gravePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-rollo-grave-cost", gravePrompt.Continuation);
        Assert.Equal(11, gravePrompt.ValidChoices.Count);
        Assert.Contains("cancel", gravePrompt.ValidChoices);
        Assert.Equal(8, gravePrompt.MaxChoose);
        var ordered = graveCards.Take(8).Reverse().Select(card => card.InstanceId).ToList();
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: gravePrompt.PromptId,
            CardInstanceIds: ordered)).Accepted);

        Assert.Same(rollo, player.Field[0][0]);
        Assert.All(player.Morale, morale => Assert.True(morale.Tapped));
        Assert.Equal(ordered, player.Library.TakeLast(8).Select(card => card.InstanceId));
        Assert.Equal(graveCards.Skip(8), player.Graveyard);
    }

    [Fact]
    public void ThorHammerGraveyardAbilityDeclaresOrderedCostThenSlotOnBoard()
    {
        var game = CreateWithFirstMaster("S02-03M1", 63021);
        var player = game.State.Players[0];
        player.Graveyard.Clear();
        var hammer = Card("S02-0301", "thor-hammer-grave");
        var first = Card("S02-0001", "thor-hammer-cost-1");
        var second = Card("S02-0002", "thor-hammer-cost-2");
        var third = Card("S02-0003", "thor-hammer-cost-3");
        player.Graveyard.AddRange([hammer, first, second, third]);
        game.State.Phase = L12Phase.Main;

        var snapshotJson = JsonSerializer.Serialize(game.SnapshotFor(0));
        Assert.Contains("thorHammerRevive", snapshotJson);

        var begin = game.Handle(0, new L12Command("activateAbility", hammer.InstanceId,
            Ability: "thorHammerRevive"));
        Assert.True(begin.Accepted, begin.Error);
        var costPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("order", costPrompt.Kind);
        Assert.Equal("pending-activation", costPrompt.Continuation);
        Assert.DoesNotContain(hammer.InstanceId, costPrompt.ValidChoices);
        Assert.Empty(game.State.EffectStack);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: costPrompt.PromptId,
            CardInstanceIds: [second.InstanceId, first.InstanceId, third.InstanceId])).Accepted);
        var slotPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("slot", slotPrompt.Kind);
        Assert.Equal("pending-activation", slotPrompt.Continuation);
        Assert.Contains(hammer, player.Graveyard);
        Assert.Equal([hammer, first, second, third], player.Graveyard);
        Assert.Empty(game.State.EffectStack);
        var slot = slotPrompt.ValidChoices[0];
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: slot)).Accepted);
        Assert.Equal(new[] { second.InstanceId, first.InstanceId, third.InstanceId },
            player.Library.TakeLast(3).Select(card => card.InstanceId).ToArray());
        PassResponses(game);

        Assert.DoesNotContain(hammer, player.Graveyard);
        Assert.Contains(player.Field.SelectMany(row => row), card => card?.InstanceId == hammer.InstanceId && !card.Tapped);
        Assert.Equal(new[] { second.InstanceId, first.InstanceId, third.InstanceId },
            player.Library.TakeLast(3).Select(card => card.InstanceId).ToArray());
        Assert.Equal(game.State.TurnSerial, hammer.CanAttackMasterOnSummonUntilTurn);
    }

    [Fact]
    public void AsgardEntryHealsMaster()
    {
        var game = Create(6302);
        var player = game.State.Players[0];
        player.Hp = player.MaxHp - 2;
        var card = Card("S02-0302", "s2-asgard-heal");
        player.Hand.Add(card);
        AddMorale(player, card.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0));
        Assert.True(play.Accepted, play.Error);
        Assert.Equal(player.MaxHp - 1, player.Hp);
    }

    [Fact]
    public void GoldenHaraldDeathHealsMasterThroughTheSharedAtomicRuntime()
    {
        var game = Create(63022);
        var player = game.State.Players[0];
        player.Hp = player.MaxHp - 2;
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S01-0302", Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var harald = Assert.IsType<L12CardInstance>(player.Field[0][0]);

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: harald.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Equal(player.MaxHp - 1, player.Hp);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("金发哈拉尔", StringComparison.Ordinal));
    }

    [Fact]
    public void SquireDeathAdvancesTheCurrentTrialThroughTheSharedAtomicRuntime()
    {
        var game = Create(63023);
        var player = game.State.Players[0];
        var trial = Card("S02-06S4", "squire-death-trial");
        player.SpecialZones.Trials.Clear();
        player.SpecialZones.Trials.Add(trial);
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-0609", Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var squire = Assert.IsType<L12CardInstance>(player.Field[0][0]);

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: squire.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Equal(1, trial.TrialProgress);
        Assert.Equal(1, player.SpecialZones.TrialLevel);
        Assert.Contains(game.State.Events, entry => entry.Type == "trial" && entry.Text.Contains("0 → 1", StringComparison.Ordinal));
    }

    [Fact]
    public void JoanDeathHealsBothMastersThroughTheSharedAtomicRuntime()
    {
        var game = Create(63024);
        game.State.Players[0].Hp = game.State.Players[0].MaxHp - 2;
        game.State.Players[1].Hp = game.State.Players[1].MaxHp - 2;
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-0613", Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var joan = Assert.IsType<L12CardInstance>(game.State.Players[0].Field[0][0]);

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: joan.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Equal(game.State.Players[0].MaxHp - 1, game.State.Players[0].Hp);
        Assert.Equal(game.State.Players[1].MaxHp - 1, game.State.Players[1].Hp);
    }

    [Fact]
    public void RagnarEntryGainsChargeThroughTheSharedAtomicRuntimeWhenMasterIsLow()
    {
        var game = Create(63025);
        var player = game.State.Players[0];
        player.Hp = 7;
        var ragnar = Card("S01-0303", "ragnar-atomic-entry");
        player.Hand.Add(ragnar);
        AddMorale(player, ragnar.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", ragnar.InstanceId, Row: 0, Slot: 0,
            Choice: "normal-cost"));

        Assert.True(play.Accepted, play.Error);
        PassResponses(game);
        Assert.True(ragnar.HasCharge);
    }

    [Fact]
    public void RuthlessHaraldEntryDamageIsOptionalAndUsesTheSharedAtomicRuntime()
    {
        var game = Create(63026);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        player.Hp = 5;
        opponent.Hp = 8;
        var harald = Card("S01-0304", "ruthless-harald-atomic-entry");
        player.Hand.Add(harald);
        AddMorale(player, harald.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", harald.InstanceId, Row: 0, Slot: 0,
            Choice: "normal-cost"));
        Assert.True(play.Accepted, play.Error);
        var optional = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", optional.Continuation);
        Assert.Contains("mode:use", optional.ValidChoices);
        Assert.Equal(8, opponent.Hp);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: optional.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);

        Assert.Equal(7, opponent.Hp);
    }

    [Fact]
    public void GoldenHaraldAttackGainsStrongAttackThroughTheSharedAtomicRuntime()
    {
        var game = Create(63027);
        var player = game.State.Players[0];
        player.Hp = 6;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S01-0302", Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var harald = Assert.IsType<L12CardInstance>(player.Field[0][0]);
        harald.SummonRound = game.State.Round - 1;
        harald.Tapped = false;

        var attack = game.Handle(0, new L12Command("attack", harald.InstanceId,
            Target: new L12AttackTarget("master")));

        Assert.True(attack.Accepted, attack.Error);
        Assert.True(harald.HasStrongAttack);
        Assert.Equal(2, game.State.PendingDefense?.MasterDamage);
    }

    [Theory]
    [InlineData("S01-0303", 8)]
    [InlineData("S01-0304", 8)]
    public void AsgardConditionalEntryAtomsDoNothingWhenTheirConditionIsFalse(string cardId, int opponentHp)
    {
        var game = Create(cardId == "S01-0303" ? 63028 : 63029);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        player.Hp = 8;
        opponent.Hp = opponentHp;
        var card = Card(cardId, $"{cardId}-false-condition");
        player.Hand.Add(card);
        AddMorale(player, card.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0,
            Choice: "normal-cost"));

        Assert.True(play.Accepted, play.Error);
        PassResponses(game);
        Assert.False(card.HasCharge);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Equal(opponentHp, opponent.Hp);
    }

    [Fact]
    public void MiyamotoEntryGainsChargeOnlyWhenNoOtherFrontLegionExists()
    {
        var emptyFront = Create(63030);
        var emptyPlayer = emptyFront.State.Players[0];
        emptyPlayer.Hp = 8;
        var miyamoto = Card("S01-0405", "miyamoto-atomic-entry");
        emptyPlayer.Hand.Add(miyamoto);
        AddMorale(emptyPlayer, miyamoto.Cost);
        emptyFront.State.ActivePlayer = 0;
        emptyFront.State.Phase = L12Phase.Main;

        var accepted = emptyFront.Handle(0, new L12Command("playCard", miyamoto.InstanceId, Row: 0, Slot: 0));
        Assert.True(accepted.Accepted, accepted.Error);
        PassResponses(emptyFront);
        Assert.True(miyamoto.HasCharge);

        var occupiedFront = Create(63031);
        var occupiedPlayer = occupiedFront.State.Players[0];
        Assert.True(occupiedFront.HandleGm(new L12GmCommand("placeCard", 0, "S01-0302", Row: 0, Slot: 1,
            TriggerEffects: false)).Accepted);
        var blockedMiyamoto = Card("S01-0405", "miyamoto-blocked-entry");
        occupiedPlayer.Hand.Add(blockedMiyamoto);
        AddMorale(occupiedPlayer, blockedMiyamoto.Cost);
        occupiedFront.State.ActivePlayer = 0;
        occupiedFront.State.Phase = L12Phase.Main;

        accepted = occupiedFront.Handle(0, new L12Command("playCard", blockedMiyamoto.InstanceId, Row: 0, Slot: 0));
        Assert.True(accepted.Accepted, accepted.Error);
        PassResponses(occupiedFront);
        Assert.False(blockedMiyamoto.HasCharge);
    }

    [Fact]
    public void AsgardTacticMillsBeforeItDebuffsTheChosenEnemy()
    {
        var game = Create(6303);
        var player = game.State.Players[0];
        var tactic = Card("S02-0307", "s2-asgard-curse");
        var milled = Card("S02-0007", "s2-asgard-milled");
        var target = Card("S02-0004", "s2-asgard-target");
        player.Hand.Add(tactic);
        player.Library.Insert(0, milled);
        game.State.Players[1].Field[0][0] = target;
        AddMorale(player, tactic.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: target.InstanceId)).Accepted);
        Assert.Contains(milled, player.Graveyard);
        // The target is a front-row defender, so its existing opposing-turn +1000
        // continuous modifier remains alongside this tactic's -3000 modifier.
        Assert.Equal(target.BaseTroops - 2000, target.Troops);
    }

    [Fact]
    public void OtherworldMerlinEntryAddsARuneAndCannotAttack()
    {
        var game = Create(6304);
        var player = game.State.Players[0];
        var card = Card("S02-0603", "s2-otherworld-merlin-entry");
        player.Hand.Add(card);
        AddMorale(player, card.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0)).Accepted);
        Assert.Equal(1, player.SpecialZones.Runes);
        Assert.Same(card, player.Field[0][0]);
        Assert.True(card.CannotAttack);
    }

    [Theory]
    [InlineData("S02-0603")]
    [InlineData("S02-0606")]
    [InlineData("S02-0607")]
    [InlineData("S02-0618")]
    public void OtherworldMandatoryEntryRuneCardsShareTheVerifiedRuntime(string cardId)
    {
        var game = Create(63040 + cardId[^1]);
        var player = game.State.Players[0];
        var card = Card(cardId, $"verified-rune-entry-{cardId}");
        player.Hand.Clear();
        player.Hand.Add(card);
        AddMorale(player, card.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0));
        PassResponses(game);

        Assert.True(result.Accepted, result.Error);
        Assert.Equal(1, player.SpecialZones.Runes);
        Assert.Same(card, player.Field[0][0]);
        Assert.Contains(game.State.Events, entry => entry.Type == "runes" && entry.Cards.Any(eventCard => eventCard.CardId == cardId)
            && entry.Text.Contains("获得1符文", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("yes", 1)]
    [InlineData("no", 0)]
    public void AmakineOptionalEntryRuneUsesTheVerifiedOptionalContinuation(string choice, int expectedRunes)
    {
        var game = Create(63047 + expectedRunes);
        var player = game.State.Players[0];
        var amakine = Card("S02-0616", $"verified-amakine-{choice}");
        player.Hand.Clear();
        player.Hand.Add(amakine);
        AddMorale(player, amakine.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", amakine.InstanceId, Row: 1, Slot: 0));

        Assert.True(play.Accepted, play.Error);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        Assert.Contains("mode:use", prompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: choice == "yes" ? "mode:use" : "mode:none")).Accepted);
        PassResponses(game);
        Assert.Equal(expectedRunes, player.SpecialZones.Runes);
        Assert.Empty(game.State.PendingPrompts);
    }

    [Theory]
    [InlineData("rune", 1, false)]
    [InlineData("trial", 0, true)]
    [InlineData("skip", 0, false)]
    public void ConstanceEntryChoosesExactlyOneRuneOrTrialMode(string choice, int expectedRunes, bool expectedTapped)
    {
        var game = Create(63048 + expectedRunes);
        var player = game.State.Players[0];
        var constance = Card("S02-0614", $"constance-entry-{choice}");
        var trial = Card("S02-06S5", $"constance-trial-{choice}");
        player.Hand.Clear();
        player.Hand.Add(constance);
        player.SpecialZones.Trials.Clear();
        player.SpecialZones.Trials.Add(trial);
        AddMorale(player, constance.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", constance.InstanceId,
            Row: 0, Slot: 0)).Accepted);
        PassResponses(game);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: choice switch
            {
                "rune" => "mode:rune",
                "trial" => "mode:trial",
                _ => "mode:none",
            })).Accepted);
        PassResponses(game);

        Assert.Equal(expectedRunes, player.SpecialZones.Runes);
        Assert.Equal(expectedTapped, constance.Tapped);
        Assert.Equal(choice == "trial" ? constance.TrialValue : 0, trial.TrialProgress);
    }

    [Fact]
    public void ScathachEntryChargeUsesTheVerifiedKeywordRuntime()
    {
        var game = Create(63049);
        var player = game.State.Players[0];
        var scathach = Card("S02-0612", "verified-scathach-charge");
        player.Hand.Clear();
        player.Hand.Add(scathach);
        AddMorale(player, scathach.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", scathach.InstanceId, Row: 0, Slot: 0));
        PassResponses(game);

        Assert.True(play.Accepted, play.Error);
        Assert.True(scathach.HasCharge);
        Assert.Same(scathach, player.Field[0][0]);
        Assert.Contains(game.State.Events, entry => entry.Cards.Any(card => card.CardId == "S02-0612")
            && entry.Text.Contains("获得冲锋", StringComparison.Ordinal));
    }

    [Fact]
    public void MerlinDeclaresModeAndTargetBeforeSpendingRune()
    {
        var game = Create(6308);
        var player = game.State.Players[0];
        var merlin = Card("S02-0603", "s2-otherworld-merlin-active");
        var targetDefinition = Catalog.Cards.Values.First(card => card.CardType == "legion"
            && card.Troops >= 6000 && card.Id is not "S02-0519");
        var target = Card(targetDefinition.Id, "s2-otherworld-merlin-target");
        player.Field[0][0] = merlin;
        player.SpecialZones.Runes = 1;
        game.State.Players[1].Field[0][0] = target;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", merlin.InstanceId, Ability: "merlinRune")).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId, Choice: "mode:debuff")).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId, Choice: target.InstanceId)).Accepted);
        Assert.True(merlin.Tapped);
        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Same(target, game.State.Players[1].Field[0][0]);
        Assert.Equal(target.BaseTroops - 3000, target.Troops);
    }

    [Fact]
    public void MerlinChoiceIsPublicBeforeAbsoluteDefenseMayRespond()
    {
        var game = Create(63082);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var merlin = Card("S02-0603", "s2-merlin-public-choice");
        var target = Card("S02-0502", "s2-merlin-public-target");
        var absoluteDefense = Card("S01-0016", "s2-merlin-absolute-defense");
        absoluteDefense.Hidden = true;
        absoluteDefense.SetRound = 0;
        player.Field[0][0] = merlin;
        player.SpecialZones.Runes = 1;
        opponent.Field[0][0] = target;
        opponent.Field[1][0] = absoluteDefense;
        opponent.Hand.Add(Card("S01-0003", "s2-merlin-response-discard"));
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", merlin.InstanceId,
            Ability: "merlinRune")).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(0, mode.PlayerIndex);
        Assert.DoesNotContain(absoluteDefense.InstanceId, mode.ValidChoices);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:debuff")).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(0, targetPrompt.PlayerIndex);
        Assert.Contains(target.InstanceId, targetPrompt.ValidChoices);
        Assert.DoesNotContain(absoluteDefense.InstanceId, targetPrompt.ValidChoices);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(1, response.PlayerIndex);
        Assert.Equal("response", response.Kind);
        Assert.Contains(absoluteDefense.InstanceId, response.ValidChoices);
        Assert.Contains("消耗1符文", response.Data["responsePaidCostSummary"], StringComparison.Ordinal);
        Assert.Contains($"休整〈{merlin.Name}〉", response.Data["responsePaidCostSummary"], StringComparison.Ordinal);
        Assert.Contains("Cost（已支付）", response.Text, StringComparison.Ordinal);
        Assert.Contains("本回合兵力-3000", response.Text, StringComparison.Ordinal);
        Assert.Equal(target.BaseTroops, target.Troops);
    }

    [Fact]
    public void MistletoeCharmMaySpendZeroRunesAndPayItsPrintedMoraleCost()
    {
        var game = Create(63120);
        var player = game.State.Players[0];
        var tactic = Card("S02-0622", "mistletoe-zero-runes");
        var target = Card("S02-0602", "mistletoe-zero-target");
        player.Hand.Clear();
        player.Hand.Add(tactic);
        game.State.Players[1].Field[0][0] = target;
        player.SpecialZones.Runes = 2;
        AddMorale(player, tactic.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        var runePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(0, runePrompt.MinChoose);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: runePrompt.PromptId,
            CardInstanceIds: [])).Accepted);
        PassResponses(game);

        Assert.Equal(2, player.SpecialZones.Runes);
        Assert.Equal(tactic.Cost, player.Morale.Count(card => card.Tapped));
        Assert.Equal(2000, target.Troops);
    }

    [Fact]
    public void MistletoeCharmMaySpendThreeRunesToReachZeroCostWithoutMorale()
    {
        var game = Create(63122);
        var player = game.State.Players[0];
        var tactic = Card("S02-0622", "mistletoe-three-runes");
        var target = Card("S02-0602", "mistletoe-three-target");
        player.Hand.Clear();
        player.Hand.Add(tactic);
        game.State.Players[1].Field[0][0] = target;
        player.Morale.Clear();
        player.SpecialZones.Runes = 3;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var handView = Assert.Single((L12CardInstance[])typeof(L12GameEngine)
            .GetMethod("SnapshotHand", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(game, [0])!);
        Assert.Equal(0, handView.MinimumPlayCost);
        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        var runePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(["rune:1", "rune:2", "rune:3", "cancel"], runePrompt.ValidChoices);
        var payment = game.Handle(0, new L12Command("resolvePrompt", PromptId: runePrompt.PromptId,
            CardInstanceIds: ["rune:1", "rune:2", "rune:3"]));
        Assert.True(payment.Accepted, payment.Error);
        PassResponses(game);

        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Empty(player.Morale);
        Assert.Equal(2000, target.Troops);
        Assert.Empty(game.State.PendingPrompts);
    }

    [Fact]
    public void OtherworldRuneOptionsUseEffectTextAndCanBeCancelledBeforeAutomaticPayment()
    {
        var game = CreateWithFirstMaster("S02-06M1", 63081);
        var player = game.State.Players[0];
        player.Morale.Clear();
        player.MoraleDeck.Clear();
        player.MoraleDeck.Add(new L12MoraleCard { InstanceId = "otherworld-faction", CardId = "S02-06C1" });
        player.SpecialZones.Runes = 1;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(0, new L12Command("activateAbility", "faction-0", Ability: "runeUse"));
        Assert.True(activation.Accepted, activation.Error);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("消耗1符文：当前试炼进度+1", mode.Data["mode:trial"]);
        Assert.Equal("消耗1符文：抽取1张牌", mode.Data["mode:draw"]);
        Assert.Contains("skip", mode.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "skip")).Accepted);

        Assert.Equal(1, player.SpecialZones.Runes);
        Assert.Empty(game.State.PendingActivations);
        Assert.DoesNotContain(player.UsedAbilities, key => key.Contains("runeUse", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("S02-0513")]
    [InlineData("S02-0518")]
    [InlineData("S02-0520")]
    [L12AbilityEvidence("S02-0513:ability:enter:eef83ec51f2ef093",
        "normal", "single-candidate-choice", "black-lotus-excluded")]
    [L12AbilityEvidence("S02-0518:ability:enter:6e9ddf89fefa712f",
        "normal", "single-candidate-choice", "rested-only-filter", "black-lotus-excluded")]
    [L12AbilityEvidence("S02-0520:ability:enter:361ec387b847ecee",
        "normal", "single-candidate-choice", "black-lotus-excluded")]
    public void OlympusFlipEntryUsesOneCancellableTargetChoiceBeforeResponse(string cardId)
    {
        var game = Create(6305, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var card = Card(cardId, $"s2-olympus-flip-entry-{cardId}");
        player.Hand.Add(card);
        player.Morale.Clear();
        for (var index = 0; index < card.Cost + 1; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"olympus-flip-morale-{index}", CardId = "S02-05C1A",
                Tapped = cardId == "S02-0518" && index == card.Cost,
            });
        var lotus = new L12MoraleCard
        {
            InstanceId = $"olympus-flip-lotus-{cardId}", CardId = "S02-0010",
            Tapped = true,
        };
        player.Morale.Add(lotus);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        Assert.Contains("skip", prompt.ValidChoices);
        Assert.DoesNotContain(lotus.InstanceId, prompt.ValidChoices);
        Assert.Single(game.State.PendingPrompts);
        var morale = player.Morale.First(candidate => prompt.ValidChoices.Contains(candidate.InstanceId));
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: morale.InstanceId)).Accepted);
        Assert.False(morale.IsGodPower);
        PassResponses(game);
        Assert.True(morale.IsGodPower);
    }

    [Theory]
    [InlineData("S02-0513")]
    [InlineData("S02-0518")]
    [InlineData("S02-0520")]
    [L12AbilityEvidence("S02-0513:ability:enter:eef83ec51f2ef093", "no-target")]
    [L12AbilityEvidence("S02-0518:ability:enter:6e9ddf89fefa712f", "no-target")]
    [L12AbilityEvidence("S02-0520:ability:enter:361ec387b847ecee", "no-target")]
    public void OptionalEntryMoraleFlipWithNoGodPowerFaceCandidateEndsAsSkipped(string cardId)
    {
        var game = Create(63051);
        var player = game.State.Players[0];
        var card = Card(cardId, $"s2-olympus-no-flip-target-{cardId}");
        player.Hand.Add(card);
        player.Morale.Clear();
        for (var index = 0; index < card.Cost; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"olympus-no-flip-cost-{index}", CardId = "S01-01C1",
            });
        player.Morale.Add(new L12MoraleCard
        {
            InstanceId = "olympus-no-flip-lotus", CardId = "S02-0010", Tapped = true,
        });
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0)).Accepted);
        PassResponses(game);

        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.DoesNotContain(player.Morale, morale => morale.IsGodPower);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-noop"
            && entry.Text.Contains("没有合法处理对象", StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "effect-failed"
            && entry.Text.Contains(card.Name, StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "effect-failed"
            && entry.Cards.Any(candidate => candidate.InstanceId == card.InstanceId));
    }

    [Theory]
    [InlineData("S02-0513")]
    [InlineData("S02-0518")]
    [InlineData("S02-0520")]
    [L12AbilityEvidence("S02-0513:ability:enter:eef83ec51f2ef093",
        "duplicate-submit", "reconnect", "presentation-consumers")]
    [L12AbilityEvidence("S02-0518:ability:enter:6e9ddf89fefa712f",
        "duplicate-submit", "reconnect", "presentation-consumers")]
    [L12AbilityEvidence("S02-0520:ability:enter:361ec387b847ecee",
        "duplicate-submit", "reconnect", "presentation-consumers")]
    public void OptionalEntryMoraleFlipRestoresItsChoiceAndPresentation(string cardId)
    {
        var game = Create(63052, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var card = Card(cardId, $"restored-entry-flip-{cardId}");
        player.Hand.Add(card);
        player.Morale.Clear();
        for (var index = 0; index < card.Cost; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"restored-entry-cost-{cardId}-{index}", CardId = "S02-05C1A",
            });
        var target = new L12MoraleCard
        {
            InstanceId = $"restored-entry-target-{cardId}", CardId = "S02-05C1A",
            Tapped = cardId == "S02-0518",
        };
        player.Morale.Add(target);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);
        Assert.Contains(target.InstanceId, prompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        var declaration = Assert.Single(game.State.Events, entry => entry.EffectResultStatus == "declared"
            && entry.Cards.Any(candidate => candidate.InstanceId == card.InstanceId));
        Assert.False(string.IsNullOrWhiteSpace(declaration.EffectSceneId));
        var promptId = prompt.PromptId;
        game = L12GameEngine.RestoreCheckpoint(Catalog,
            game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,"),
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);

        Assert.False(game.Handle(0, new L12Command("resolvePrompt", PromptId: promptId,
            Choice: target.InstanceId)).Accepted);
        PassResponses(game);
        Assert.True(game.State.Players[0].Morale.Single(morale => morale.InstanceId == target.InstanceId).IsGodPower);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectSceneId == declaration.EffectSceneId);
        Assert.Equal("resolved", result.EffectResultStatus);
        Assert.Equal(declaration.EffectSceneId, result.EffectSceneId);
    }

    [Theory]
    [InlineData("S02-0513", true)]
    [InlineData("S02-0513", false)]
    [InlineData("S02-0518", true)]
    [InlineData("S02-0518", false)]
    [InlineData("S02-0520", true)]
    [InlineData("S02-0520", false)]
    [L12AbilityEvidence("S02-0513:ability:enter:eef83ec51f2ef093", "negated", "target-invalidated")]
    [L12AbilityEvidence("S02-0518:ability:enter:6e9ddf89fefa712f", "negated", "target-invalidated")]
    [L12AbilityEvidence("S02-0520:ability:enter:361ec387b847ecee", "negated", "target-invalidated")]
    public void OptionalEntryMoraleFlipDistinguishesNegationFromStaleChoice(string cardId, bool negate)
    {
        var game = Create(63053 + (negate ? 1 : 0), autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var card = Card(cardId, $"entry-flip-outcome-{cardId}-{negate}");
        player.Hand.Add(card);
        player.Morale.Clear();
        for (var index = 0; index < card.Cost; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"entry-outcome-cost-{cardId}-{index}", CardId = "S02-05C1A",
            });
        var target = new L12MoraleCard
        {
            InstanceId = $"entry-outcome-target-{cardId}", CardId = "S02-05C1A",
            Tapped = cardId == "S02-0518",
        };
        player.Morale.Add(target);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0)).Accepted);
        var targetPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: targetPrompt.PromptId,
            Choice: target.InstanceId)).Accepted);
        var declaration = Assert.Single(game.State.Events, entry => entry.EffectResultStatus == "declared"
            && entry.EffectSceneId?.StartsWith($"{cardId}:ability:enter:", StringComparison.Ordinal) == true);
        if (negate)
        {
            Assert.Single(game.State.EffectStack, item => item.SourceInstanceId == card.InstanceId).Negated = true;
            PassResponses(game);
            Assert.False(target.IsGodPower);
        }
        else
        {
            target.IsGodPower = true;
            PassResponses(game);
        }

        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectSceneId == declaration.EffectSceneId);
        Assert.Equal(negate ? "negated" : "failed", result.EffectResultStatus);
    }

    [Fact]
    [L12AbilityEvidence("S02-0521:ability:play:4ae24413479102d1", "normal")]
    public void GloryRoadFlipsUpToThreeChosenMoraleThenPaysTwoChosenGodPowerAndSearchesOlympus()
    {
        var game = Create(6361);
        var player = game.State.Players[0];
        var road = Card("S02-0521", "glory-road");
        var olympus = Card("S02-0519", "glory-road-olympus");
        var other = Card("S02-0301", "glory-road-other");
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Clear();
        player.Hand.Add(road);
        player.Library.AddRange([other, olympus]);
        for (var index = 0; index < 7; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"glory-morale-{index}", CardId = "S02-05C1A", Tapped = false,
            });
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", road.InstanceId)).Accepted);
        var flip = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(3, flip.MaxChoose);
        var flipIds = player.Morale.Where(card => !card.Tapped && flip.ValidChoices.Contains(card.InstanceId))
            .Take(3).Select(card => card.InstanceId).ToArray();
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: flip.PromptId,
            CardInstanceIds: flipIds.ToList())).Accepted);
        PassResponses(game);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:search")).Accepted);
        var payment = Assert.Single(game.State.PendingPrompts);
        var paidIds = payment.ValidChoices.Take(2).ToArray();
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: payment.PromptId,
            CardInstanceIds: paidIds.ToList())).Accepted);
        PassResponses(game);
        var search = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-glory-search", search.Data["action"]);
        Assert.Equal([olympus.InstanceId], search.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: search.PromptId,
            Choice: olympus.InstanceId)).Accepted);

        Assert.Contains(olympus, player.Hand);
        Assert.Contains(other, player.Library);
        Assert.All(player.Morale.Where(card => paidIds.Contains(card.InstanceId)), card =>
        {
            Assert.True(card.Tapped);
            Assert.False(card.IsGodPower);
        });
        Assert.Single(player.Morale, card => flipIds.Contains(card.InstanceId) && card.IsGodPower && !card.Tapped);
    }

    [Fact]
    [L12AbilityEvidence("S02-0521:ability:play:4ae24413479102d1",
        "duplicate-submit", "reconnect", "single-candidate-choice", "presentation-consumers")]
    public void GloryRoadSoleFlipCandidateStillRequiresChoiceAndRestoresTheSegment()
    {
        var game = Create(63614, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var road = Card("S02-0521", "glory-road-restored-single");
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Clear();
        player.Hand.Add(road);
        for (var index = 0; index < road.Cost; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"glory-lotus-payment-{index}", CardId = "S02-0010",
            });
        var target = new L12MoraleCard
        {
            InstanceId = "glory-restored-only-target", CardId = "ST05-C1",
        };
        player.Morale.Add(target);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", road.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal([target.InstanceId], prompt.ValidChoices.Where(choice => choice != "skip"));
        var promptId = prompt.PromptId;
        game = L12GameEngine.RestoreCheckpoint(Catalog,
            game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,"),
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);

        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: promptId,
            CardInstanceIds: [target.InstanceId])).Accepted);
        Assert.False(game.Handle(0, new L12Command("resolvePrompt", PromptId: promptId,
            CardInstanceIds: [target.InstanceId])).Accepted);
        var declaration = Assert.Single(game.State.Events, entry => entry.EffectResultStatus == "declared"
            && entry.EffectSceneId?.StartsWith("S02-0521:ability:play:", StringComparison.Ordinal) == true);
        PassResponses(game);

        Assert.True(game.State.Players[0].Morale.Single(morale => morale.InstanceId == target.InstanceId).IsGodPower);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectSceneId == declaration.EffectSceneId);
        Assert.Equal("resolved", result.EffectResultStatus);
    }

    [Fact]
    [L12AbilityEvidence("S02-0521:ability:play:4ae24413479102d1", "no-target")]
    public void GloryRoadWithNoGodPowerFaceCandidateCompletesItsFirstSegmentAsSkipped()
    {
        var game = Create(63615, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var road = Card("S02-0521", "glory-road-no-target");
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Clear();
        player.Hand.Add(road);
        for (var index = 0; index < road.Cost; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"glory-no-target-payment-{index}", CardId = "S02-0010",
            });
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", road.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.DoesNotContain(prompt.ValidChoices, choice => choice != "skip");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            CardInstanceIds: [])).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(player.Morale, morale => morale.IsGodPower);
        Assert.True(game.State.Events.Any(entry => entry.Type == "effect-result"
                && entry.EffectResultStatus is "skipped" or "declined"),
            string.Join(Environment.NewLine, game.State.Events.Select(entry =>
                $"{entry.Type}: {entry.EffectResultStatus ?? "-"} | {entry.Text}")));
    }

    [Fact]
    [L12AbilityEvidence("S02-0521:ability:play:4ae24413479102d1", "negated")]
    public void NegatedGloryRoadFlipSegmentChangesNoDeclaredMoraleFace()
    {
        var game = Create(63616, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var road = Card("S02-0521", "glory-road-negated-flip");
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Clear();
        player.Hand.Add(road);
        for (var index = 0; index < road.Cost; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"glory-negated-payment-{index}", CardId = "S01-01C1",
            });
        var target = new L12MoraleCard
        {
            InstanceId = "glory-negated-target", CardId = "S02-05C1A",
        };
        player.Morale.Add(target);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", road.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            CardInstanceIds: [target.InstanceId])).Accepted);
        Assert.Single(game.State.EffectStack).Negated = true;
        PassResponses(game);

        Assert.False(target.IsGodPower);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectResultStatus == "negated");
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0521:god-power-identity")]
    [L12AbilityEvidence("S02-0521:ability:play:4ae24413479102d1",
        "candidate-generation", "black-lotus-excluded", "multi-target-applicability")]
    public void GloryRoadNeverOffersBlackLotusAsAMoraleFlipTarget()
    {
        var game = Create(63612);
        var player = game.State.Players[0];
        var road = Card("S02-0521", "glory-road-identity");
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Clear();
        player.Hand.Add(road);
        for (var index = 0; index < road.Cost + 3; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"glory-identity-cost-{index}", CardId = "S02-05C1A",
            });
        var lotus = new L12MoraleCard
        {
            InstanceId = "glory-identity-black-lotus", CardId = "S02-0010",
        };
        player.Morale.Add(lotus);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", road.InstanceId)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);

        Assert.Equal(3, prompt.MaxChoose);
        Assert.DoesNotContain(lotus.InstanceId, prompt.ValidChoices);
        Assert.All(prompt.ValidChoices.Where(id => id != "skip"), id =>
            Assert.True(Catalog.MoraleIdentities.CanUseGodPowerFace(
                player.Morale.Single(card => card.InstanceId == id).CardId)));
    }

    [Fact]
    [L12AbilityEvidence("S02-0521:ability:play:4ae24413479102d1",
        "target-invalidated", "multi-target-independent-revalidation")]
    public void GloryRoadRevalidatesEveryDeclaredFaceAndKeepsLegalTargets()
    {
        var game = Create(63613, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        var road = Card("S02-0521", "glory-road-revalidation");
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Clear();
        player.Hand.Add(road);
        for (var index = 0; index < road.Cost + 3; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"glory-revalidation-{index}", CardId = "S02-05C1A",
            });
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", road.InstanceId)).Accepted);
        PassResponses(game);
        var prompt = Assert.Single(game.State.PendingPrompts);
        var selected = prompt.ValidChoices.Where(id => id != "skip").Take(3).ToArray();
        Assert.Equal(3, selected.Length);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            CardInstanceIds: selected.ToList())).Accepted);
        var original = player.Morale.Single(card => card.InstanceId == selected[0]);
        player.Morale.Remove(original);
        var invalid = new L12MoraleCard
        {
            InstanceId = original.InstanceId, CardId = "S02-0010", Tapped = original.Tapped,
        };
        player.Morale.Add(invalid);
        Assert.Same(invalid, player.Morale.Single(card => card.InstanceId == selected[0]));
        Assert.False(Catalog.MoraleIdentities.CanUseGodPowerFace(invalid.CardId));
        PassResponses(game);

        Assert.False(invalid.IsGodPower);
        Assert.All(player.Morale.Where(card => selected.Skip(1).Contains(card.InstanceId)),
            card => Assert.True(card.IsGodPower));
        Assert.True(game.State.Events.Any(entry => entry.Type == "effect"
                && entry.Text.Contains("1个已声明士气对象", StringComparison.Ordinal)
                && entry.Text.Contains("其余对象继续结算", StringComparison.Ordinal)),
            string.Join(Environment.NewLine, game.State.Events.Select(entry => $"{entry.Type}: {entry.Text}")));
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0521:independent-segment-declaration")]
    public void GloryRoadKeepsItsFlipSegmentWhenTheLaterGodPowerCostCannotBePaid()
    {
        var game = Create(63611);
        var player = game.State.Players[0];
        var road = Card("S02-0521", "glory-road-rested-flips");
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Clear();
        player.Hand.Add(road);
        for (var index = 0; index < 3; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"glory-rested-{index}", CardId = "S02-05C1A", Tapped = true,
            });
        for (var index = 0; index < road.Cost; index++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"glory-base-cost-{index}", CardId = "S02-05C1A", Tapped = false,
            });
        var restedIds = player.Morale.Where(card => card.Tapped).Select(card => card.InstanceId).ToList();
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", road.InstanceId)).Accepted);
        var flip = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(3, flip.MaxChoose);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: flip.PromptId,
            CardInstanceIds: restedIds)).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(road, player.Hand);
        Assert.Contains(road, player.Graveyard);
        Assert.All(player.Morale.Where(card => restedIds.Contains(card.InstanceId)), card =>
        {
            Assert.True(card.Tapped);
            Assert.True(card.IsGodPower);
        });
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-result"
            && entry.EffectSegmentIndex == 1 && entry.EffectResultStatus == "resolved"
            && entry.Cards.Any(card => card.InstanceId == road.InstanceId));
    }

    [Fact]
    public void RichardEntryAdvancesTrialAttachesUpToThreeSquiresFromAllZonesAndGainsImmortality()
    {
        var game = Create(6362);
        var player = game.State.Players[0];
        var richard = Card("S02-0608", "richard-entry");
        var fieldSquire = Card("S02-0609", "richard-field-squire");
        var handSquire = Card("S02-0609", "richard-hand-squire");
        var graveSquire = Card("S02-0609", "richard-grave-squire");
        var librarySquire = Card("S02-0609", "richard-library-squire");
        var trial = Card("S02-06S4", "richard-trial");
        player.Hand.Clear();
        player.Library.Clear();
        player.Graveyard.Clear();
        player.Morale.Clear();
        player.SpecialZones.Trials.Clear();
        player.SpecialZones.Trials.Add(trial);
        player.Hand.AddRange([richard, handSquire]);
        player.Library.Add(librarySquire);
        player.Graveyard.Add(graveSquire);
        player.Field[0][1] = fieldSquire;
        for (var index = 0; index < richard.Cost; index++)
            player.Morale.Add(new L12MoraleCard { InstanceId = $"richard-cost-{index}", CardId = "S02-06C1" });
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", richard.InstanceId, Row: 0, Slot: 0)).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("最多3张", mode.Text);
        Assert.Equal("pending-activation", mode.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        var attach = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-richard-entry-attach", attach.Data["action"]);
        Assert.Equal("战场", attach.Data[$"{fieldSquire.InstanceId}:zone"]);
        Assert.Equal("手牌", attach.Data[$"{handSquire.InstanceId}:zone"]);
        Assert.Equal("墓地", attach.Data[$"{graveSquire.InstanceId}:zone"]);
        var beforeMixed = game.SerializeFullState();
        var mixed = game.Handle(0, new L12Command("resolvePrompt", PromptId: attach.PromptId,
            CardInstanceIds: ["skip", handSquire.InstanceId]));
        Assert.False(mixed.Accepted, $"跳过与叠放混选被受理，实际叠放 {richard.AttachedCards.Count} 张");
        Assert.Equal(beforeMixed, game.SerializeFullState());
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: attach.PromptId,
            CardInstanceIds: [fieldSquire.InstanceId, handSquire.InstanceId, graveSquire.InstanceId])).Accepted);

        Assert.Equal(2, trial.TrialProgress);
        Assert.Equal(1, richard.ImmortalUses);
        Assert.True(richard.ImmortalUntilTurn > game.State.TurnSerial);
        Assert.Equal(3, richard.AttachedCards.Count);
        Assert.Null(player.Field[0][1]);
        Assert.DoesNotContain(handSquire, player.Hand);
        Assert.DoesNotContain(graveSquire, player.Graveyard);
        Assert.Contains(librarySquire, player.Library);
    }

    [Fact]
    public void RichardAttackDiscardsChosenAttachedSquiresAndDefensePaysAnExtraChosenHandCard()
    {
        var game = Create(6363);
        var attackerPlayer = game.State.Players[0];
        var defender = game.State.Players[1];
        var richard = Card("S02-0608", "richard-attack");
        richard.SummonRound = 0;
        var firstSquire = Card("S02-0609", "richard-attack-squire-a");
        var secondSquire = Card("S02-0609", "richard-attack-squire-b");
        richard.AttachedCards.AddRange([firstSquire, secondSquire]);
        attackerPlayer.Field[0][0] = richard;
        var blocker = Card("S02-0608", "richard-blocker");
        blocker.Troops = 12000;
        var extra = Card("S02-0001", "richard-extra-discard");
        var responseCounter = Card("S01-0016", "richard-cost-response-counter");
        responseCounter.Hidden = true;
        responseCounter.SetRound = 0;
        defender.Field[1][0] = responseCounter;
        defender.Hand.Clear();
        defender.Hand.AddRange([blocker, extra]);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        var hpBefore = defender.Hp;

        Assert.True(game.Handle(0, new L12Command("attack", richard.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var order = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("trigger-order", order.Kind);
        var defenseCandidate = order.ValidChoices.Single(id => order.Data[id].Contains("抵挡", StringComparison.Ordinal));
        var squireCandidate = order.ValidChoices.Single(id => id != defenseCandidate);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: order.PromptId,
            CardInstanceIds: [defenseCandidate, squireCandidate])).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:use")).Accepted);
        var attackEffect = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", attackEffect.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: attackEffect.PromptId,
            CardInstanceIds: [firstSquire.InstanceId, secondSquire.InstanceId])).Accepted);
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("response", response.Kind);
        Assert.Equal("弃置战场上的〈侍从骑士〉×2", response.Data["responsePaidCostSummary"]);
        Assert.Contains("Cost（已支付）：弃置战场上的〈侍从骑士〉×2", response.Text,
            StringComparison.Ordinal);
        var paidResponseStart = response.Text.LastIndexOf("Cost（已支付）", StringComparison.Ordinal);
        Assert.True(paidResponseStart >= 0);
        var paidResponse = response.Text[paidResponseStart..];
        Assert.Contains("每弃置1张", paidResponse, StringComparison.Ordinal);
        Assert.DoesNotContain("可弃置下方任意数量", paidResponse, StringComparison.Ordinal);
        PassResponses(game);
        Assert.Equal(richard.BaseTroops + 2000, richard.Troops);
        Assert.Empty(richard.AttachedCards);
        Assert.Contains(firstSquire, attackerPlayer.Graveyard);
        Assert.Contains(secondSquire, attackerPlayer.Graveyard);

        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [blocker.InstanceId])).Accepted);
        PassResponses(game);
        var extraCost = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-richard-defense-extra-discard", extraCost.Data["action"]);
        Assert.DoesNotContain(blocker.InstanceId, extraCost.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: extraCost.PromptId,
            Choice: extra.InstanceId)).Accepted);

        Assert.Equal(hpBefore, defender.Hp);
        Assert.Contains(blocker, defender.Graveyard);
        Assert.Contains(extra, defender.Graveyard);
    }

    [Fact]
    public void RichardMakesDefenseInvalidWhenNoSeparateHandCardCanPayTheExtraCost()
    {
        var game = Create(6364);
        var attackerPlayer = game.State.Players[0];
        var defender = game.State.Players[1];
        var richard = Card("S02-0608", "richard-unpaid");
        richard.SummonRound = 0;
        attackerPlayer.Field[0][0] = richard;
        var blocker = Card("S02-0608", "richard-only-blocker");
        blocker.Troops = 9000;
        defender.Hand.Clear();
        defender.Hand.Add(blocker);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;
        var hpBefore = defender.Hp;

        Assert.True(game.Handle(0, new L12Command("attack", richard.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var order = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("trigger-order", order.Kind);
        Assert.Equal(2, order.ValidChoices.Count);
        var defenseId = Assert.Single(order.ValidChoices, id => order.Data[id].Contains("抵挡", StringComparison.Ordinal));
        var squireId = Assert.Single(order.ValidChoices, id => id != defenseId);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: order.PromptId,
            CardInstanceIds: [defenseId, squireId])).Accepted);
        PassResponses(game);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [blocker.InstanceId])).Accepted);
        PassResponses(game);

        Assert.Equal(hpBefore - 1, defender.Hp);
        Assert.Contains(blocker, defender.Hand);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("额外弃牌费用", StringComparison.Ordinal));
    }

    [Fact]
    public void AristotleDiscountIsConsumedByTheNextOlympusLegion()
    {
        var game = Create(6306);
        var player = game.State.Players[0];
        var aristotle = Card("S02-0513", "s2-aristotle");
        var next = Card("S02-0518", "s2-theseus");
        player.Field[0][0] = aristotle;
        player.Hand.Add(next);
        AddMorale(player, Math.Max(1, next.Cost - 1));
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", aristotle.InstanceId, Ability: "aristotleDiscount")).Accepted);
        Assert.Equal(1, player.NextS2OlympusLegionDiscount);
        Assert.True(game.Handle(0, new L12Command("playCard", next.InstanceId, Row: 0, Slot: 1)).Accepted);
        Assert.Equal(0, player.NextS2OlympusLegionDiscount);
        Assert.Same(next, player.Field[0][1]);
    }

    [Fact]
    public void OtherworldArthurEntryHasChargeAndPairDiscountApplies()
    {
        var game = Create(6307);
        var player = game.State.Players[0];
        var percival = Card("S02-0611", "s2-percival");
        var arthur = Card("S02-0612", "s2-arthur");
        player.Field[0][0] = percival;
        player.Hand.Add(arthur);
        AddMorale(player, Math.Max(0, arthur.Cost - 2));
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", arthur.InstanceId, Row: 0, Slot: 1)).Accepted);
        Assert.True(arthur.HasCharge);
    }

    [Fact]
    public void ArthurEntryUsesOneRuneInsteadOfMoraleForKingsSword()
    {
        var game = Create(6308);
        var player = game.State.Players[0];
        var arthur = Card("S02-0601", "s2-arthur-rune-cost");
        player.Hand.Add(arthur);
        AddMorale(player, arthur.Cost);
        player.SpecialZones.Runes = 1;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", arthur.InstanceId, Row: 0, Slot: 0));
        Assert.True(play.Accepted, play.Error);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", prompt.Continuation);

        var moraleAfterPlayingArthur = player.Morale.Count(card => !card.Tapped);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: "mode:use")).Accepted);
        var rune = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: rune.PromptId,
            Choice: "rune-count:1")).Accepted);
        PassResponses(game);

        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Equal(moraleAfterPlayingArthur, player.Morale.Count(card => !card.Tapped));
        Assert.Contains(arthur.AttachedCards, card => card.CardId == "S02-06S2");
    }

    [Fact]
    public void KingsSwordLimitOneConsumesSecondRuneButDoesNotMoveOrDuplicateTheSword()
    {
        var game = Create(63081);
        var player = game.State.Players[0];
        var firstArthur = Card("S02-0601", "arthur-with-existing-sword");
        var sword = Card("S02-06S2", "only-kings-sword");
        firstArthur.AttachedCards.Add(sword);
        player.Field[0][0] = firstArthur;
        var secondArthur = Card("S02-0601", "second-arthur");
        player.Hand.Add(secondArthur);
        AddMorale(player, secondArthur.Cost);
        player.SpecialZones.Runes = 1;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", secondArthur.InstanceId, Row: 0, Slot: 1)).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: "mode:use")).Accepted);
        var rune = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: rune.PromptId,
            Choice: "rune-count:1")).Accepted);
        PassResponses(game);

        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Same(sword, Assert.Single(firstArthur.AttachedCards));
        Assert.Empty(secondArthur.AttachedCards);
        Assert.Single(player.Field.SelectMany(row => row).Where(card => card is not null)
            .SelectMany(card => card!.AttachedCards), card => card.CardId == "S02-06S2");
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-noop" && entry.Text.Contains("Limit 1"));
    }

    [Fact]
    public void RestedAmakineProtectsOnlyActiveTrialLegionsFromAttack()
    {
        var game = Create(6309);
        var attackerPlayer = game.State.ActivePlayer;
        var defenderPlayer = 1 - attackerPlayer;
        var attacker = Card("S02-0004", "amakine-test-attacker");
        attacker.SummonRound = 0;
        game.State.Players[attackerPlayer].Field[0][0] = attacker;
        var amakine = Card("S02-0616", "amakine-protector");
        amakine.Tapped = true;
        var galahad = Card("S02-0604", "amakine-trial-legion");
        game.State.Players[defenderPlayer].Field[0][0] = galahad;
        game.State.Players[defenderPlayer].Field[1][0] = amakine;
        game.State.Phase = L12Phase.Main;

        var protectedAttack = game.Handle(attackerPlayer, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", galahad.InstanceId)));
        Assert.False(protectedAttack.Accepted);
        Assert.Contains("阿麦金", protectedAttack.Error);

        galahad.Tapped = true;
        var restedTargetAttack = game.Handle(attackerPlayer, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", galahad.InstanceId)));
        Assert.True(restedTargetAttack.Accepted, restedTargetAttack.Error);
    }

    [Fact]
    public void AmakineShowsTheTopOtherworldCardAndCanAddItToHand()
    {
        var game = Create(6310);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var amakine = Card("S02-0616", "amakine-top-source");
        var top = Card("S02-0619", "amakine-top-card");
        player.Field[0][0] = amakine;
        player.Library.Insert(0, top);
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(playerIndex, new L12Command("activateAbility", amakine.InstanceId, Ability: "amakineTop"));
        Assert.True(activation.Accepted, activation.Error);
        Assert.True(amakine.Tapped);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-amakine-top-place", prompt.Data["action"]);
        Assert.Equal(top.InstanceId, prompt.Data["previewCardId"]);
        Assert.Contains("hand", prompt.ValidChoices);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "hand")).Accepted);
        Assert.Contains(top, player.Hand);
        Assert.DoesNotContain(top, player.Library);
        Assert.Contains(game.SnapshotFor(1).RecentEvents, entry => entry.Type == "reveal"
            && entry.Cards.Any(card => card.InstanceId == top.InstanceId));
    }

    [Fact]
    public void AmakineCannotTakeAnOtherworldCardWithAnAdditionalTrait()
    {
        var game = Create(63101);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var amakine = Card("S02-0616", "amakine-only-trait-source");
        var roundTableKnight = Card("S02-0602", "amakine-extra-trait-card");
        player.Field[0][0] = amakine;
        player.Library.Insert(0, roundTableKnight);
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(playerIndex, new L12Command("activateAbility", amakine.InstanceId,
            Ability: "amakineTop"));

        Assert.True(activation.Accepted, activation.Error);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.DoesNotContain("hand", prompt.ValidChoices);
        Assert.Contains("top", prompt.ValidChoices);
        Assert.Contains("bottom", prompt.ValidChoices);
        Assert.Contains(game.SnapshotFor(1).RecentEvents, entry => entry.Type == "reveal"
            && entry.Cards.Any(card => card.InstanceId == roundTableKnight.InstanceId));
    }

    [Fact]
    public void AmakineCountsFactionAndExtraTraitsButNotProfessionOrTrialValue()
    {
        var game = Create(63102);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var amakine = Card("S02-0616", "amakine-trait-dimensions-source");
        var finn = Card("S02-0610", "amakine-profession-trial-target");
        Assert.NotNull(finn.Profession);
        Assert.True(finn.TrialValue > 0);
        player.Field[0][0] = amakine;
        player.Library.Insert(0, finn);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(playerIndex, new L12Command("activateAbility", amakine.InstanceId,
            Ability: "amakineTop")).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("hand", prompt.ValidChoices);
    }

    [Fact]
    public void AmakineTreatsARingConvertedUniversalCardAsOnlyOtherworld()
    {
        var game = CreateWithFirstMaster("S02-06M1", 63103);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var amakine = Card("S02-0616", "amakine-ring-source");
        var universal = Card("S02-0003", "amakine-ring-universal");
        player.Field[0][0] = amakine;
        player.Relic = Card("S02-0008", "amakine-ring");
        player.Library.Insert(0, universal);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(playerIndex, new L12Command("activateAbility", amakine.InstanceId,
            Ability: "amakineTop")).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("hand", prompt.ValidChoices);
    }

    [Theory]
    [InlineData("杨戬专属")]
    [InlineData("哪吒专属")]
    public void MasterExclusiveLabelsAreAdditionalTraitsForOnlyTraitRules(string exclusiveTrait)
    {
        var game = CreateWithFirstMaster("S02-06M1", 63104);
        var player = game.State.Players[game.State.ActivePlayer];
        var otherworld = Card("S02-0610", $"exclusive-trait-{exclusiveTrait}");
        otherworld.Traits.Add(exclusiveTrait);

        Assert.Contains(exclusiveTrait, L12StructuredCardRules.EffectiveTraits(player, otherworld));
        Assert.False(L12StructuredCardRules.HasOnlyEffectiveFactionTrait(player, otherworld, "otherworld"));
    }

    [Fact]
    public void GalahadCanPayItselfAfterTheGrailTrialToDrawAndHeal()
    {
        var game = Create(6311);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var galahad = Card("S02-0604", "galahad-grail-source");
        var grail = Card("S02-06S4", "completed-grail");
        grail.TrialCompleted = true;
        player.SpecialZones.Trials.Clear();
        player.SpecialZones.Trials.Add(grail);
        player.Field[0][0] = galahad;
        player.Hp = player.MaxHp - 1;
        var handBefore = player.Hand.Count;
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(playerIndex, new L12Command("activateAbility", galahad.InstanceId, Ability: "galahadGrailReward"));
        Assert.True(activation.Accepted, activation.Error);
        var healMode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: healMode.PromptId,
            Choice: "mode:heal")).Accepted);
        PassResponses(game);
        Assert.Contains(galahad, player.Graveyard);
        Assert.Null(player.Field[0][0]);
        Assert.Equal(handBefore + 1, player.Hand.Count);
        Assert.Equal(player.MaxHp, player.Hp);
    }

    [Fact]
    public void GalahadGrailRewardAbilityAppearsOnlyAfterGrailTrialCompleted()
    {
        var game = Create(63111);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var galahad = Card("S02-0604", "galahad-grail-ability-view");
        player.Field[0][0] = galahad;
        game.State.Phase = L12Phase.Main;

        static JsonElement Ability(JsonElement snapshot, int playerIndex)
            => snapshot.GetProperty("players")[playerIndex].GetProperty("field")[0][0]
                .GetProperty("abilities").EnumerateArray()
                .Single(item => item.GetProperty("id").GetString() == "galahadGrailReward");

        var before = Ability(JsonSerializer.SerializeToElement(game.SnapshotFor(playerIndex),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)), playerIndex);
        Assert.False(before.GetProperty("enabled").GetBoolean());
        Assert.Contains("尚未完成", before.GetProperty("disabledReason").GetString());

        var grail = Card("S02-06S4", "completed-grail-for-ability-view");
        grail.TrialCompleted = true;
        player.SpecialZones.Trials.Add(grail);
        var after = Ability(JsonSerializer.SerializeToElement(game.SnapshotFor(playerIndex),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)), playerIndex);
        Assert.True(after.GetProperty("enabled").GetBoolean());
    }

    [Fact]
    public void FortuneSearchesArtifactAndUesugiOrdersTheRestAndEmpowersTheNextUesugi()
    {
        var game = Create(6312);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        player.Hand.Clear();
        player.Library.Clear();
        var tactic = Card("S02-0405", "fortune-source");
        var artifact = Card("S02-0404", "fortune-artifact");
        var uesugi = Card("S01-0403", "fortune-uesugi");
        var first = Card("S02-0402", "fortune-first");
        var second = Card("S02-0403", "fortune-second");
        var third = Card("S02-0406", "fortune-third");
        player.Hand.Add(tactic);
        player.Library.AddRange([artifact, first, uesugi, second, third]);
        AddMorale(player, tactic.Cost + Math.Max(0, uesugi.Cost - 2));
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(playerIndex, new L12Command("playCard", tactic.InstanceId)).Accepted);
        PassResponses(game);
        var artifactPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-fortune-artifact", artifactPrompt.Data["action"]);
        Assert.Equal(string.Join('|', artifact.InstanceId, first.InstanceId, uesugi.InstanceId, second.InstanceId, third.InstanceId),
            artifactPrompt.Data["displayCardIds"]);
        Assert.Equal([artifact.InstanceId], artifactPrompt.ValidChoices);
        Assert.Equal("只能选择【圣物】卡牌", artifactPrompt.Data[$"disabledChoice:{first.InstanceId}"]);
        Assert.False(artifactPrompt.Data.ContainsKey($"disabledChoice:{artifact.InstanceId}"));
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: artifactPrompt.PromptId,
            Choice: artifact.InstanceId)).Accepted);

        var uesugiPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-fortune-uesugi", uesugiPrompt.Data["action"]);
        Assert.Equal("只能选择〈上杉谦信〉", uesugiPrompt.Data[$"disabledChoice:{first.InstanceId}"]);
        Assert.False(uesugiPrompt.Data.ContainsKey($"disabledChoice:{uesugi.InstanceId}"));
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: uesugiPrompt.PromptId,
            Choice: uesugi.InstanceId)).Accepted);

        var orderPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("all-bottom", orderPrompt.Data["placementMode"]);
        var bottomOrder = new List<string> { third.InstanceId, first.InstanceId, second.InstanceId };
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: orderPrompt.PromptId,
            BottomCardInstanceIds: bottomOrder)).Accepted);

        Assert.Contains(artifact, player.Hand);
        Assert.Contains(uesugi, player.Hand);
        Assert.Equal(bottomOrder, player.Library.Select(card => card.InstanceId));
        Assert.Contains("s2-fortune-next-uesugi", player.UsedAbilities);

        Assert.True(game.Handle(playerIndex, new L12Command("playCard", uesugi.InstanceId, Row: 0, Slot: 0)).Accepted);
        Assert.True(uesugi.HasCharge);
        Assert.DoesNotContain("s2-fortune-next-uesugi", player.UsedAbilities);
    }

    [Fact]
    public void MimirSpringRequiresTwoDamageThenHealsDrawsAndCanMillTwo()
    {
        var game = Create(6313);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        player.Hand.Clear();
        player.Library.Clear();
        var spring = Card("S02-0306", "mimir-source");
        var draw = Card("S02-0301", "mimir-draw");
        var millOne = Card("S02-0302", "mimir-mill-one");
        var millTwo = Card("S02-0303", "mimir-mill-two");
        player.Hand.Add(spring);
        player.Library.AddRange([draw, millOne, millTwo]);
        AddMorale(player, spring.Cost);
        player.Hp = player.MaxHp - 2;
        player.MasterDamageTakenThisTurn = 1;
        player.MasterDamageTakenOutsideDisasterThisTurn = 1;
        game.State.Phase = L12Phase.Main;

        var tooEarly = game.Handle(playerIndex, new L12Command("playCard", spring.InstanceId));
        Assert.False(tooEarly.Accepted);
        Assert.Contains(spring, player.Hand);

        player.MasterDamageTakenThisTurn = 2;
        player.MasterDamageTakenOutsideDisasterThisTurn = 2;
        Assert.True(game.Handle(playerIndex, new L12Command("playCard", spring.InstanceId)).Accepted);
        var declaration = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", declaration.Continuation);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
            Choice: "mode:mill")).Accepted);
        PassResponses(game);

        Assert.Equal(player.MaxHp - 1, player.Hp);
        Assert.Contains(draw, player.Hand);
        Assert.Contains(millOne, player.Graveyard);
        Assert.Contains(millTwo, player.Graveyard);
        Assert.Contains("s2-mimir-used", player.UsedAbilities);
    }

    [Fact]
    public void MimirSpringIgnoresDisasterOnlyDamage()
    {
        var game = Create(63131);
        var player = game.State.Players[game.State.ActivePlayer];
        var spring = Card("S02-0306", "mimir-disaster-only");
        player.Hand.Clear();
        player.Hand.Add(spring);
        AddMorale(player, spring.Cost);
        player.MasterDamageTakenThisTurn = 2;
        player.MasterDamageTakenOutsideDisasterThisTurn = 0;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(game.State.ActivePlayer, new L12Command("playCard", spring.InstanceId));

        Assert.False(result.Accepted);
        Assert.Contains(spring, player.Hand);
        Assert.Contains("累计伤害不足", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void MargaretReactsToOrdinaryCombatDamageButNotDisasterOnlyDamage()
    {
        var ordinary = Create(63132);
        var ordinaryPlayer = ordinary.State.Players[0];
        ordinaryPlayer.Field[0][0] = Card("S02-0304", "margaret-ordinary-damage");
        ordinary.State.ActivePlayer = 0;
        ordinary.State.Phase = L12Phase.Main;
        InvokePrivate(ordinary, "DamageMaster", 0, 1, "普通战斗伤害", 1, false, true);

        Assert.Equal(1, ordinaryPlayer.MasterDamageTakenOutsideDisasterThisTurn);
        Assert.True(ordinary.State.PendingTriggerStackCandidates.Count > 0
            || ordinary.State.PendingTriggerBatches.Count > 0
            || ordinary.State.PendingActivations.Count > 0);

        var disasterOnly = Create(63133);
        var disasterPlayer = disasterOnly.State.Players[0];
        disasterPlayer.Field[0][0] = Card("S02-0304", "margaret-disaster-only");
        disasterOnly.State.ActivePlayer = 0;
        disasterOnly.State.Phase = L12Phase.Main;
        InvokePrivate(disasterOnly, "DamageMasterWithDeclaredDisasterBonus",
            0, 1, "仅天灾加成", 1, false, true, 1);

        Assert.Equal(0, disasterPlayer.MasterDamageTakenOutsideDisasterThisTurn);
        Assert.Empty(disasterOnly.State.PendingTriggerStackCandidates);
        Assert.Empty(disasterOnly.State.PendingTriggerBatches);
        Assert.Empty(disasterOnly.State.PendingActivations);
    }

    [Fact]
    public void OlympusMoraleConsumesOneMoraleThenLetsThePlayerFlipOneMorale()
    {
        var game = CreateWithFirstMaster("S02-05M2", 6314);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        player.Morale.Clear();
        player.MoraleDeck.Clear();
        player.Morale.Add(new L12MoraleCard
        {
            InstanceId = "olympus-morale-active", CardId = "S02-05C1A", Tapped = false,
        });
        player.Morale.Add(new L12MoraleCard
        {
            InstanceId = "olympus-morale-kept-active", CardId = "S02-05C1A", Tapped = false,
        });
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(playerIndex, new L12Command("activateAbility", $"faction-{playerIndex}",
            Ability: "olympusMoraleFlip"));
        Assert.True(activation.Accepted, activation.Error);
        var payment = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("active-morale-choice", payment.Continuation);
        Assert.Contains("olympus-morale-active", payment.ValidChoices);
        Assert.Contains("olympus-morale-kept-active", payment.ValidChoices);
        Assert.False(player.Morale.Single(card => card.InstanceId == "olympus-morale-active").Tapped);
        var paymentResult = game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: payment.PromptId,
            CardInstanceIds: ["olympus-morale-active"]));
        Assert.True(paymentResult.Accepted, paymentResult.Error);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("target-morale", prompt.Kind);
        Assert.Equal("active-ability", prompt.Continuation);
        Assert.Empty(game.State.EffectStack);
        Assert.Contains("olympus-morale-kept-active", prompt.ValidChoices);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: "olympus-morale-kept-active")).Accepted);
        PassResponses(game);

        var flipped = player.Morale.Single(card => card.InstanceId == "olympus-morale-kept-active");
        Assert.False(flipped.Tapped);
        Assert.True(flipped.IsGodPower);
        Assert.True(player.Morale.Single(card => card.InstanceId == "olympus-morale-active").Tapped);
        Assert.Contains($"active:faction-{playerIndex}:olympusMoraleFlip", player.UsedAbilities);
    }

    [Fact]
    public void AttackEffectOrdinaryCostCanBePaidWithAChosenGodPower()
    {
        var game = Create(6319);
        var player = game.State.Players[0];
        var bors = Card("S02-0605", "bors-god-power-payment");
        bors.SummonRound = 0;
        player.Field[0][0] = bors;
        player.Morale.Clear();
        var ordinary = new L12MoraleCard
        {
            InstanceId = "bors-ordinary-morale", CardId = "S02-05C1A", Tapped = false,
        };
        var godPower = new L12MoraleCard
        {
            InstanceId = "bors-god-power", CardId = "S02-05C1", Tapped = false, IsGodPower = true,
        };
        player.Morale.AddRange([ordinary, godPower]);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", bors.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        var activate = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", activate.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: activate.PromptId,
            Choice: "mode:use")).Accepted);

        var payment = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", payment.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: payment.PromptId,
            CardInstanceIds: [godPower.InstanceId])).Accepted);
        PassResponses(game);

        Assert.True(bors.HasStrongAttack);
        Assert.False(ordinary.Tapped);
        Assert.True(godPower.Tapped);
        Assert.True(godPower.IsGodPower);
    }

    [Fact]
    public void PrometheusTakesOneOlympusCardThenReturnsAllRemainingCardsTogether()
    {
        var game = Create(6315);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var prometheus = Card("S02-05M2", "prometheus-master-source");
        player.Field[0][0] = prometheus;
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Add(new L12MoraleCard
        {
            InstanceId = "prometheus-power", CardId = "S02-05C1", Tapped = false, IsGodPower = true,
        });
        var olympus = Card("S02-0502", "prometheus-olympus");
        var first = Card("S02-0003", "prometheus-first");
        var second = Card("S02-0402", "prometheus-second");
        player.Library.AddRange([olympus, first, second]);
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(playerIndex, new L12Command("activateAbility", prometheus.InstanceId,
            Ability: "prometheusTopThree"));
        Assert.True(activation.Accepted, activation.Error);
        PassResponses(game);

        var pick = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-prometheus-pick", pick.Data["action"]);
        Assert.Equal("required-add", pick.Data["choiceMode"]);
        Assert.Contains(olympus.InstanceId, pick.ValidChoices);
        Assert.DoesNotContain("skip", pick.ValidChoices);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: pick.PromptId,
            Choice: olympus.InstanceId)).Accepted);

        var reveal = Assert.Single(game.State.Events, entry => entry.Type == "reveal"
            && entry.Text.Contains("普罗米修斯", StringComparison.Ordinal));
        var revealedCard = Assert.Single(reveal.Cards);
        Assert.Equal(olympus.InstanceId, revealedCard.InstanceId);
        var opponentSnapshot = JsonSerializer.Serialize(game.SnapshotFor(1 - playerIndex));
        Assert.Contains(olympus.InstanceId, opponentSnapshot, StringComparison.Ordinal);
        Assert.DoesNotContain(first.InstanceId, opponentSnapshot, StringComparison.Ordinal);
        Assert.DoesNotContain(second.InstanceId, opponentSnapshot, StringComparison.Ordinal);

        var order = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("all-top-bottom", order.Data["placementMode"]);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: order.PromptId,
            BottomCardInstanceIds: [second.InstanceId, first.InstanceId])).Accepted);

        Assert.Contains(olympus, player.Hand);
        Assert.Equal([second.InstanceId, first.InstanceId], player.Library.Select(card => card.InstanceId));
        Assert.True(player.Morale.Single(card => card.InstanceId == "prometheus-power").Tapped);
        Assert.True(player.Morale.Single(card => card.InstanceId == "prometheus-power").IsGodPower);
        var resultEvent = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == prometheus.InstanceId));
        Assert.Equal("resolved", resultEvent.EffectResultStatus);
        Assert.Equal((1, 1), (resultEvent.EffectSegmentIndex, resultEvent.EffectSegmentCount));
    }

    [Fact]
    public void PrometheusMasterSnapshotAndRealMasterActivationConsumeButDoNotFlipGodPower()
    {
        var game = CreateWithFirstMaster("S02-05M2", 63150);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        player.Morale.Clear();
        var godPower = new L12MoraleCard
        {
            InstanceId = "prometheus-real-power", CardId = "S02-05C1", Tapped = false, IsGodPower = true,
        };
        player.Morale.Add(godPower);
        player.Library.AddRange([
            Card("S02-0502", "prometheus-real-olympus"),
            Card("S02-0003", "prometheus-real-second"),
            Card("S02-0402", "prometheus-real-third"),
        ]);
        game.State.Phase = L12Phase.Main;

        var snapshot = JsonSerializer.Serialize(game.SnapshotFor(0));
        Assert.Contains("prometheusTopThree", snapshot);
        var activation = game.Handle(0, new L12Command("activateAbility", player.MasterId,
            Ability: "prometheusTopThree"));
        Assert.True(activation.Accepted, activation.Error);
        Assert.True(godPower.Tapped);
        Assert.True(godPower.IsGodPower);
        PassResponses(game);
        Assert.Contains(game.State.PendingPrompts, prompt => prompt.Data.GetValueOrDefault("action") == "s2-prometheus-pick");
    }

    [Fact]
    public void HannibalConsumesGodPowerWithoutFlippingItBackToMorale()
    {
        var game = Create(63151);
        var player = game.State.Players[0];
        var enemyPlayer = game.State.Players[1];
        var hannibal = Card("S02-0516", "hannibal-attacker");
        var ownTarget = Card("S02-0004", "hannibal-own-target");
        var enemyTarget = Card("S02-0004", "hannibal-enemy-target");
        hannibal.SummonRound = -1;
        ownTarget.SummonRound = -1;
        enemyTarget.SummonRound = -1;
        player.Field[0][0] = hannibal;
        player.Field[0][1] = ownTarget;
        enemyPlayer.Field[0][0] = enemyTarget;
        player.Morale.Add(new L12MoraleCard
        {
            InstanceId = "hannibal-power", CardId = "S02-05C1", Tapped = false, IsGodPower = true,
        });
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", hannibal.InstanceId,
            Target: new L12AttackTarget("legion", enemyTarget.InstanceId))).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:use")).Accepted);
        var pay = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: pay.PromptId,
            Choice: "hannibal-power")).Accepted);

        var own = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: own.PromptId,
            Choice: ownTarget.InstanceId)).Accepted);

        var enemy = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: enemy.PromptId,
            Choice: enemyTarget.InstanceId)).Accepted);
        PassResponses(game);

        var power = Assert.Single(player.Morale, card => card.InstanceId == "hannibal-power");
        Assert.True(power.Tapped);
        Assert.True(power.IsGodPower);
        Assert.True(ownTarget.Troops < ownTarget.BaseTroops);
        Assert.True(enemyTarget.Troops < enemyTarget.BaseTroops);
    }

    [Fact]
    public void KusanagiPlacedAsALegionKeepsFiveThousandTroopsAfterAttackingAMaster()
    {
        var game = CreateWithFirstMaster("S01-04M2", 63152);
        var player = game.State.Players[0];
        var defender = game.State.Players[1];
        var sword = Card("S01-0417", "kusanagi-legion");
        sword.SummonRound = 0;
        player.Relic = sword;
        defender.Field[0] = new L12CardInstance?[3];
        defender.Field[1] = new L12CardInstance?[3];
        AddMorale(player, 2);
        game.State.Round = 2;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "S01-04M2",
            Ability: "kusanagi")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: "0:0")).Accepted);
        PassResponses(game);

        Assert.Same(sword, player.Field[0][0]);
        Assert.Null(player.Relic);
        Assert.Equal(5000, sword.Troops);
        Assert.Equal(5000, sword.SetTroopsValue);
        Assert.Equal(int.MaxValue, sword.SetTroopsUntilTurn);

        Assert.True(game.Handle(0, new L12Command("attack", sword.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);
        Assert.True(game.Handle(1, new L12Command("resolveDefense")).Accepted);

        Assert.Same(sword, player.Field[0][0]);
        Assert.DoesNotContain(sword, player.Graveyard);
        Assert.Equal(5000, sword.Troops);
    }

    [Fact]
    public void KusanagiKeepsItsOriginalArtifactEntryTurnWhenPlacedAsALegion()
    {
        var game = CreateWithFirstMaster("S01-04M2", 63155);
        var player = game.State.Players[0];
        var sword = Card("S01-0417", "kusanagi-same-turn-legion");
        sword.SummonRound = game.State.Round;
        player.Relic = sword;
        AddMorale(player, 2);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "S01-04M2",
            Ability: "kusanagi")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: "0:0")).Accepted);
        PassResponses(game);

        Assert.Same(sword, player.Field[0][0]);
        Assert.Equal(game.State.Round, sword.SummonRound);
        Assert.DoesNotContain(sword.InstanceId, game.SnapshotFor(0).LegalAttackTargets.Keys);

        game.State.Round++;
        Assert.Contains("master", game.SnapshotFor(0).LegalAttackTargets[sword.InstanceId]);
    }

    [Fact]
    public void KusanagiRealHandPlayKeepsSummonSicknessOnlyForItsArtifactEntryRound()
    {
        var game = CreateWithFirstMaster("S01-04M2", 631551);
        var player = game.State.Players[0];
        var sword = Card("S01-0417", "kusanagi-real-play");
        player.Hand.Clear();
        player.Hand.Add(sword);
        AddMorale(player, 6);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", sword.InstanceId)).Accepted);
        PassResponses(game);
        Assert.Same(sword, player.Relic);
        Assert.Equal(game.State.Round, sword.SummonRound);

        foreach (var morale in player.Morale) morale.Tapped = false;
        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "kusanagi")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "0:0")).Accepted);
        PassResponses(game);
        Assert.DoesNotContain(sword.InstanceId, game.SnapshotFor(0).LegalAttackTargets.Keys);

        sword.HasCharge = true;
        Assert.Contains("master", game.SnapshotFor(0).LegalAttackTargets[sword.InstanceId]);
        sword.HasCharge = false;

        game.State.Round++;
        Assert.Contains("master", game.SnapshotFor(0).LegalAttackTargets[sword.InstanceId]);
    }

    [Fact]
    public void KusanagiPlayedAsArtifactOnAPriorRoundCanAttackImmediatelyAfterLaterTransformation()
    {
        var game = CreateWithFirstMaster("S01-04M2", 631552);
        var player = game.State.Players[0];
        var sword = Card("S01-0417", "kusanagi-prior-round-play");
        player.Hand.Clear();
        player.Hand.Add(sword);
        AddMorale(player, 6);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", sword.InstanceId)).Accepted);
        PassResponses(game);
        var artifactEntryRound = sword.SummonRound;
        game.State.Round = artifactEntryRound + 1;
        foreach (var morale in player.Morale) morale.Tapped = false;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "kusanagi")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "0:0")).Accepted);
        PassResponses(game);

        Assert.Equal(artifactEntryRound, sword.SummonRound);
        Assert.Contains("master", game.SnapshotFor(0).LegalAttackTargets[sword.InstanceId]);
    }

    [Fact]
    public void PlayingANewArtifactDoesNotReplaceBattlefieldKusanagiLegion()
    {
        var game = CreateWithFirstMaster("S01-04M2", 63153);
        var player = game.State.Players[0];
        var sword = Card("S01-0417", "kusanagi-replaced");
        L12DerivedStats.SetUntilTurnEnd(sword, 5000, int.MaxValue);
        player.Field[0][0] = sword;
        var newArtifact = Card("S01-0215", "replacement-artifact");
        player.Hand.Clear();
        player.Hand.Add(newArtifact);
        AddMorale(player, newArtifact.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", newArtifact.InstanceId)).Accepted);

        Assert.Same(sword, player.Field[0][0]);
        Assert.Contains(newArtifact, player.ExtraRelics.Prepend(player.Relic).Where(card => card is not null));
        Assert.DoesNotContain(sword, player.Graveyard);
        Assert.DoesNotContain(game.State.EffectStack, item => item.SourceInstanceId == sword.InstanceId);
    }

    [Fact]
    public void SusanooFrontBuffAppliesToKusanagiLegionAttack()
    {
        var game = CreateWithFirstMaster("S01-04M2", 631531);
        var player = game.State.Players[0];
        var sword = Card("S01-0417", "kusanagi-susano-buff");
        L12DerivedStats.SetUntilTurnEnd(sword, 5000, int.MaxValue);
        sword.SummonRound = 0;
        player.Field[0][0] = sword;
        AddMorale(player, 1);
        game.State.Round = 2;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "frontBuff")).Accepted);
        var target = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(sword.InstanceId, target.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: target.PromptId,
            Choice: sword.InstanceId)).Accepted);
        PassResponses(game);

        Assert.True(game.Handle(0, new L12Command("attack", sword.InstanceId,
            Target: new L12AttackTarget("master", "master-1"))).Accepted);
        Assert.Equal(7000, sword.Troops);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("须佐之男", StringComparison.Ordinal)
            && entry.Text.Contains("+2000", StringComparison.Ordinal));
    }

    [Fact]
    public void SusanooMayReturnKusanagiFromTheArtifactZoneToTheLibraryTopWhenItLeaves()
    {
        var game = CreateWithFirstMaster("S01-04M2", 63154);
        var player = game.State.Players[0];
        var sword = Card("S01-0417", "kusanagi-relic-leaves");
        player.Relic = sword;

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: sword.InstanceId)).Accepted);
        PassResponses(game);
        var declaration = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", declaration.Continuation);
        Assert.Contains("mode:use", declaration.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);

        Assert.Same(sword, player.Library[0]);
        Assert.DoesNotContain(sword, player.Graveyard);
        Assert.Equal(sword.BaseTroops, sword.Troops);
        Assert.Null(sword.SetTroopsValue);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.PendingActivations);
        Assert.Empty(game.State.EffectStack);
        Assert.DoesNotContain(game.State.PendingTriggerStackCandidates,
            candidate => candidate.SourceInstanceId == sword.InstanceId);
        Assert.Single(game.State.Events, entry => entry.Type == "effect-trigger"
            && entry.Cards.Any(card => card.CardId == "S01-04M2")
            && entry.Text.Contains("离场", StringComparison.Ordinal)
            && entry.Text.Contains("草薙剑", StringComparison.Ordinal)
            && entry.Text.Contains("牌库顶部", StringComparison.Ordinal));
    }

    [Fact]
    public void TransformedKusanagiDeathCreatesOnlyItsLeaveReturnAndClosesTheChain()
    {
        var game = CreateWithFirstMaster("S01-04M2", 631541);
        var player = game.State.Players[0];
        var sword = Card("S01-0417", "kusanagi-transformed-leaves");
        player.Relic = sword;
        AddMorale(player, 2);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "kusanagi")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: "0:0")).Accepted);
        PassResponses(game);
        Assert.Same(sword, player.Field[0][0]);

        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: sword.InstanceId)).Accepted);
        PassResponses(game);
        var declaration = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", declaration.Continuation);
        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "trigger-order");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: declaration.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);

        Assert.Same(sword, player.Library[0]);
        Assert.DoesNotContain(sword, player.Graveyard);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.PendingActivations);
        Assert.Empty(game.State.EffectStack);
        Assert.DoesNotContain(game.State.PendingTriggerStackCandidates,
            candidate => candidate.SourceInstanceId == sword.InstanceId);
        Assert.Single(game.State.Events, entry => entry.Type == "effect-trigger"
            && entry.Cards.Any(card => card.CardId == "S01-04M2")
            && entry.Text.Contains("离场", StringComparison.Ordinal)
            && entry.Text.Contains("草薙剑", StringComparison.Ordinal)
            && entry.Text.Contains("牌库顶部", StringComparison.Ordinal));
    }

    [Fact]
    [L12AbilityEvidence("S02-0406:ability:granted:4f1f5a1d4791b5ef", "normal")]
    public void TenkaFubuFrontAttackBonusExistsOnlyDuringThatAttack()
    {
        var game = Create(6316);
        var playerIndex = game.State.ActivePlayer;
        var defenderIndex = 1 - playerIndex;
        var player = game.State.Players[playerIndex];
        player.Hand.Clear();
        var tactic = Card("S02-0406", "tenka-front-source");
        var attacker = Card("S02-0402", "tenka-front-attacker");
        attacker.SummonRound = 0;
        player.Hand.Add(tactic);
        player.Field[0][0] = attacker;
        AddMorale(player, tactic.Cost);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(playerIndex, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:front-attack")).Accepted);
        PassResponses(game);

        var printedTroops = attacker.Troops;
        Assert.True(game.Handle(playerIndex, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        Assert.Equal(printedTroops + 1000, attacker.Troops);
        PassResponses(game);
        Assert.True(game.Handle(defenderIndex, new L12Command("resolveDefense")).Accepted);
        Assert.Equal(printedTroops, attacker.Troops);
    }

    [Fact]
    [L12AbilityEvidence("S02-0406:ability:granted:6aa04cbf27f6b4b7", "normal")]
    [L12AbilityEvidence("S02-0406:ability:granted:4f26e688b66affd4", "normal")]
    public void TenkaFubuCanDebuffOneRowOrGrantEachCurrentActiveLegionOneFreeMove()
    {
        var rowGame = Create(6317);
        var rowPlayerIndex = rowGame.State.ActivePlayer;
        var rowPlayer = rowGame.State.Players[rowPlayerIndex];
        var enemy = rowGame.State.Players[1 - rowPlayerIndex];
        rowPlayer.Hand.Clear();
        var rowTactic = Card("S02-0406", "tenka-row-source");
        var frontEnemy = Card("S02-0004", "tenka-row-front");
        var backEnemy = Card("S02-0007", "tenka-row-back");
        rowPlayer.Hand.Add(rowTactic);
        enemy.Field[0][0] = frontEnemy;
        enemy.Field[1][0] = backEnemy;
        AddMorale(rowPlayer, rowTactic.Cost);
        rowGame.State.Phase = L12Phase.Main;

        Assert.True(rowGame.Handle(rowPlayerIndex, new L12Command("playCard", rowTactic.InstanceId)).Accepted);
        var rowMode = Assert.Single(rowGame.State.PendingPrompts);
        Assert.True(rowGame.Handle(rowPlayerIndex, new L12Command("resolvePrompt", PromptId: rowMode.PromptId,
            Choice: "mode:row-cost")).Accepted);
        var rowChoice = Assert.Single(rowGame.State.PendingPrompts);
        Assert.True(rowGame.Handle(rowPlayerIndex, new L12Command("resolvePrompt", PromptId: rowChoice.PromptId,
            Choice: "row:0")).Accepted);
        PassResponses(rowGame);
        Assert.Equal(-2, frontEnemy.CostModifier);
        Assert.Equal(0, backEnemy.CostModifier);

        var moveGame = Create(6318);
        var movePlayerIndex = moveGame.State.ActivePlayer;
        var movePlayer = moveGame.State.Players[movePlayerIndex];
        movePlayer.Hand.Clear();
        var moveTactic = Card("S02-0406", "tenka-move-source");
        var mover = Card("S02-0402", "tenka-mover");
        var ordinaryMover = Card("S02-0004", "tenka-non-target");
        movePlayer.Hand.Add(moveTactic);
        movePlayer.Field[0][0] = mover;
        movePlayer.Field[1][2] = ordinaryMover;
        AddMorale(movePlayer, moveTactic.Cost);
        moveGame.State.Phase = L12Phase.Main;

        Assert.True(moveGame.Handle(movePlayerIndex, new L12Command("playCard", moveTactic.InstanceId)).Accepted);
        var moveMode = Assert.Single(moveGame.State.PendingPrompts);
        Assert.True(moveGame.Handle(movePlayerIndex, new L12Command("resolvePrompt", PromptId: moveMode.PromptId,
            Choice: "mode:free-move")).Accepted);
        PassResponses(moveGame);

        Assert.Equal(0, movePlayer.Morale.Count(morale => !morale.Tapped));
        var freeMove = Assert.Single(FieldCardView(moveGame, movePlayerIndex, movePlayerIndex, 0, 0)
            .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        Assert.Equal(["0:1", "1:0"], freeMove.GetProperty("targetKeys").EnumerateArray()
            .Select(target => target.GetString()!).ToArray());
        Assert.DoesNotContain(FieldCardView(moveGame, movePlayerIndex, movePlayerIndex, 1, 2)
                .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        Assert.False(moveGame.Handle(movePlayerIndex,
            new L12Command("move", ordinaryMover.InstanceId, Row: 1, Slot: 1)).Accepted);

        moveGame.State.ActiveDisaster = Card("S01-DS03", "tenka-corrupt-earth");
        freeMove = Assert.Single(FieldCardView(moveGame, movePlayerIndex, movePlayerIndex, 0, 0)
            .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        Assert.Equal(["0:1"], freeMove.GetProperty("targetKeys").EnumerateArray()
            .Select(target => target.GetString()!).ToArray());
        Assert.False(moveGame.Handle(movePlayerIndex,
            new L12Command("move", mover.InstanceId, Row: 1, Slot: 0)).Accepted);
        moveGame.State.ActiveDisaster = null;

        var checkpoint = moveGame.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        moveGame = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            moveGame.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), moveGame.CardFactSignalSequence);
        movePlayer = moveGame.State.Players[movePlayerIndex];
        mover = movePlayer.Field[0][0]!;
        Assert.Contains(FieldCardView(moveGame, movePlayerIndex, movePlayerIndex, 0, 0)
                .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        Assert.True(moveGame.Handle(movePlayerIndex, new L12Command("move", mover.InstanceId, Row: 0, Slot: 1)).Accepted);
        Assert.DoesNotContain(FieldCardView(moveGame, movePlayerIndex, movePlayerIndex, 0, 1)
                .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        var secondMove = moveGame.Handle(movePlayerIndex, new L12Command("move", mover.InstanceId, Row: 0, Slot: 2));
        Assert.False(secondMove.Accepted);
    }

    [Fact]
    public void FreeMoveProjectionPreservesHippolytaDirectionAndTenkaTurnExpiry()
    {
        var game = Create(63182);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        player.Morale.Clear();
        var mover = Card("S02-0004", "hippolyta-mover");
        var hippolyta = Card("S02-0510", "hippolyta-rested");
        hippolyta.Tapped = true;
        player.Field[0][0] = mover;
        player.Field[0][2] = hippolyta;
        game.State.Phase = L12Phase.Main;

        var freeMove = Assert.Single(FieldCardView(game, playerIndex, playerIndex, 0, 0)
            .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        Assert.Equal(["1:0"], freeMove.GetProperty("targetKeys").EnumerateArray()
            .Select(target => target.GetString()!).ToArray());
        Assert.DoesNotContain(FieldCardView(game, playerIndex, playerIndex, 0, 2)
                .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        Assert.False(game.Handle(playerIndex,
            new L12Command("move", mover.InstanceId, Row: 0, Slot: 1)).Accepted);
        Assert.True(game.Handle(playerIndex,
            new L12Command("move", mover.InstanceId, Row: 1, Slot: 0)).Accepted);

        hippolyta.Tapped = false;
        var tenkaMover = Card("S02-0402", "expired-tenka-mover");
        player.Field[0][1] = tenkaMover;
        player.UsedAbilities.Add($"s2-tenka-free-move:{tenkaMover.InstanceId}:{game.State.TurnSerial}");
        Assert.Contains(FieldCardView(game, playerIndex, playerIndex, 0, 1)
                .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        game.State.TurnSerial++;
        Assert.DoesNotContain(FieldCardView(game, playerIndex, playerIndex, 0, 1)
                .GetProperty("ruleActions").EnumerateArray(),
            action => action.GetProperty("id").GetString() == "freeMove");
        Assert.False(game.Handle(playerIndex,
            new L12Command("move", tenkaMover.InstanceId, Row: 0, Slot: 0)).Accepted);
    }

    [Theory]
    [InlineData("S02-0406", "mode:row-cost")]
    [InlineData("S02-0406", "mode:front-attack")]
    [InlineData("S02-0406", "mode:free-move")]
    [L12AbilityEvidence("S02-0406:ability:granted:6aa04cbf27f6b4b7", "no-target")]
    [L12AbilityEvidence("S02-0406:ability:granted:4f1f5a1d4791b5ef", "no-target")]
    [L12AbilityEvidence("S02-0406:ability:granted:4f26e688b66affd4", "no-target")]
    public void TenkaFubuBranchesResolveWithoutStallingWhenNoCurrentLegionCanBeAffected(string cardId, string mode)
    {
        var game = Create(63181 + mode.Length);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var opponent = game.State.Players[1 - playerIndex];
        player.Hand.Clear();
        player.Field[0] = new L12CardInstance?[3];
        player.Field[1] = new L12CardInstance?[3];
        opponent.Field[0] = new L12CardInstance?[3];
        opponent.Field[1] = new L12CardInstance?[3];
        var tactic = Card(cardId, $"tenka-empty-{mode}");
        player.Hand.Add(tactic);
        AddMorale(player, tactic.Cost);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(playerIndex, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var modePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: modePrompt.PromptId,
            Choice: mode)).Accepted);
        if (mode == "mode:row-cost")
        {
            var rowPrompt = Assert.Single(game.State.PendingPrompts);
            Assert.Contains("row:0", rowPrompt.ValidChoices);
            Assert.Contains("row:1", rowPrompt.ValidChoices);
            Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: rowPrompt.PromptId,
                Choice: "row:0")).Accepted);
        }
        PassResponses(game);

        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect"
            && entry.Text.Contains("天下布武", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("S02-0406", "mode:row-cost")]
    [InlineData("S02-0406", "mode:front-attack")]
    [InlineData("S02-0406", "mode:free-move")]
    [L12AbilityEvidence("S02-0406:ability:granted:6aa04cbf27f6b4b7", "negated")]
    [L12AbilityEvidence("S02-0406:ability:granted:4f1f5a1d4791b5ef", "negated")]
    [L12AbilityEvidence("S02-0406:ability:granted:4f26e688b66affd4", "negated")]
    public void TenkaFubuNegationStopsEverySelectedBranch(string cardId, string mode)
    {
        var game = Create(63191 + mode.Length, autoPassEmptyResponses: false);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        var enemy = game.State.Players[1 - playerIndex];
        player.Hand.Clear();
        var tactic = Card(cardId, $"tenka-negated-{mode}");
        var mover = Card("S02-0402", $"tenka-negated-mover-{mode}");
        var rowTarget = Card("S02-0004", $"tenka-negated-row-{mode}");
        player.Hand.Add(tactic);
        player.Field[0][0] = mover;
        enemy.Field[0][0] = rowTarget;
        AddMorale(player, tactic.Cost);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(playerIndex, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var modePrompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: modePrompt.PromptId,
            Choice: mode)).Accepted);
        if (mode == "mode:row-cost")
        {
            var rowPrompt = Assert.Single(game.State.PendingPrompts);
            Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: rowPrompt.PromptId,
                Choice: "row:0")).Accepted);
        }
        Assert.Single(game.State.EffectStack).Negated = true;
        PassResponses(game);

        Assert.Equal(0, rowTarget.CostModifier);
        Assert.DoesNotContain(player.UsedAbilities, key => key.StartsWith("s2-tenka-front-attack:", StringComparison.Ordinal));
        Assert.DoesNotContain(player.UsedAbilities, key => key.StartsWith("s2-tenka-free-move:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("S02-0406", "mode:row-cost")]
    [InlineData("S02-0406", "mode:front-attack")]
    [InlineData("S02-0406", "mode:free-move")]
    [L12AbilityEvidence("S02-0406:ability:granted:6aa04cbf27f6b4b7", "reconnect", "duplicate-submit")]
    [L12AbilityEvidence("S02-0406:ability:granted:4f1f5a1d4791b5ef", "reconnect", "duplicate-submit")]
    [L12AbilityEvidence("S02-0406:ability:granted:4f26e688b66affd4", "reconnect", "duplicate-submit")]
    public void TenkaFubuBranchDeclarationSurvivesRestoreAndRejectsConsumedPrompts(string cardId, string mode)
    {
        var game = Create(63201 + mode.Length);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        player.Hand.Clear();
        var tactic = Card(cardId, $"tenka-restore-{mode}");
        player.Hand.Add(tactic);
        AddMorale(player, tactic.Cost);
        game.State.Phase = L12Phase.Main;
        Assert.True(game.Handle(playerIndex, new L12Command("playCard", tactic.InstanceId)).Accepted);

        var modePrompt = Assert.Single(game.State.PendingPrompts);
        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: modePrompt.PromptId,
            Choice: mode)).Accepted);
        Assert.False(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: modePrompt.PromptId,
            Choice: mode)).Accepted);
        if (mode == "mode:row-cost")
        {
            var rowPrompt = Assert.Single(game.State.PendingPrompts);
            var rowCheckpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
            game = L12GameEngine.RestoreCheckpoint(Catalog, rowCheckpoint,
                game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence);
            Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: rowPrompt.PromptId,
                Choice: "row:0")).Accepted);
            Assert.False(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: rowPrompt.PromptId,
                Choice: "row:0")).Accepted);
        }
        PassResponses(game);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
    }

    [Fact]
    public void TakedaSearchesThenSummonsSanadaAndReadiesOneMorale()
    {
        var game = Create(6319);
        var playerIndex = game.State.ActivePlayer;
        var player = game.State.Players[playerIndex];
        player.Hand.Clear();
        player.Library.Clear();
        var takeda = Card("S02-0401", "takeda-source");
        var sanada = Card("S01-0404", "takeda-sanada");
        var searched = Card("S02-0402", "takeda-searched");
        var ineligible = Card("S02-0401", "takeda-ineligible");
        player.Hand.AddRange([takeda, sanada]);
        player.Library.AddRange([searched, ineligible]);
        AddMorale(player, takeda.Cost);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(playerIndex,
            new L12Command("playCard", takeda.InstanceId, Row: 0, Slot: 0)).Accepted);
        PassResponses(game);
        var searchMode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: searchMode.PromptId,
            Choice: "mode:use")).Accepted);
        var takedaStackId = Assert.Single(game.State.EffectStack).StackItemId;
        PassResponses(game);
        var search = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-takeda-search", search.Data["action"]);
        Assert.Equal(takedaStackId, search.StackItemId);
        Assert.Contains(searched.InstanceId, search.ValidChoices);
        Assert.DoesNotContain(ineligible.InstanceId, search.ValidChoices);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: search.PromptId,
            Choice: searched.InstanceId)).Accepted);

        var sanadaChoice = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-takeda-sanada", sanadaChoice.Data["action"]);
        Assert.Equal(takedaStackId, sanadaChoice.StackItemId);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: sanadaChoice.PromptId,
            Choice: sanada.InstanceId)).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-takeda-sanada-slot", slot.Data["action"]);
        Assert.Equal(takedaStackId, slot.StackItemId);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: "1:1")).Accepted);

        var morale = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(takedaStackId, morale.StackItemId);
        var moraleId = morale.ValidChoices[0];
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: morale.PromptId,
            Choice: moraleId)).Accepted);
        PassResponses(game);

        Assert.Contains(searched, player.Hand);
        Assert.Same(sanada, player.Field[1][1]);
        Assert.False(sanada.Tapped);
        Assert.False(player.Morale.Single(card => card.InstanceId == moraleId).Tapped);
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "effect-trigger"
            && entry.Text.Contains("随后选择", StringComparison.Ordinal));
    }

    public static IEnumerable<object[]> TakedaIndependentMoraleScenarios()
    {
        foreach (var controller in new[] { 0, 1 })
        foreach (var restore in new[] { false, true })
        foreach (var scenario in new[] { "no-sanada", "skip", "full", "success", "stale-slot", "stale-card", "late-full" })
            yield return [controller, restore, scenario];
    }

    [Theory]
    [MemberData(nameof(TakedaIndependentMoraleScenarios))]
    [Trait("L12Evidence", "repro:BUG-20261021-9bf48f83-independent-morale")]
    public void TakedaReadiesExactlyOneMoraleRegardlessOfOptionalSummonOutcome(
        int controller, bool restore, string scenario)
    {
        var now = DateTimeOffset.Parse("2026-10-22T01:00:00Z");
        var game = new L12GameEngine(Catalog, "takeda-independent-morale", "LOCAL", 632019,
            ["Synthetic A", "Synthetic B"], [0, 0], skipPreparation: true,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false,
            stateFormatVersion: 2, utcNow: () => now);
        game.State.ActivePlayer = controller;
        game.State.Round = 2; game.State.TurnSerial = 3; game.State.Phase = L12Phase.Main;
        game.State.PendingPrompts.Clear();
        game.State.ActiveDisaster = null; game.State.DisasterDeck.Clear();
        foreach (var p in game.State.Players)
        {
            p.Field[0] = new L12CardInstance?[3]; p.Field[1] = new L12CardInstance?[3];
            p.Hand.Clear(); p.Library.Clear(); p.Graveyard.Clear(); p.Resolving.Clear();
            p.Morale.Clear(); p.TemporaryMorale = 0;
        }
        var player = game.State.Players[controller];
        var takeda = Card("S02-0401", "independent-takeda"); takeda.OwnerIndex = controller;
        var sanada = Card("S01-0404", "independent-sanada"); sanada.OwnerIndex = controller;
        player.Hand.Add(takeda);
        if (scenario != "no-sanada") player.Hand.Add(sanada);
        player.Library.Add(Card("S02-0402", "independent-search-card"));
        for (var i = 0; i < takeda.Cost; i++)
            player.Morale.Add(new() { InstanceId = "independent-morale-" + i, CardId = "S01-04C1" });
        if (scenario == "full") FillSlots();

        Send(controller, new("playCard", takeda.InstanceId, Row: 0, Slot: 0));
        Pass(); Choose("mode:use");
        var stackId = Assert.Single(game.State.EffectStack).StackItemId;
        Pass();
        Assert.Equal("s2-takeda-search", Prompt().Data["action"]);
        Choose("skip");
        Assert.Contains(game.State.Events, entry => entry.Type == "shuffle" && entry.PlayerIndex == controller);
        if (scenario is not "no-sanada" and not "full")
        {
            Assert.Equal("s2-takeda-sanada", Prompt().Data["action"]);
            if (scenario == "late-full") FillSlots();
            Choose(scenario == "skip" ? "skip" : sanada.InstanceId);
            if (scenario is not "skip" and not "late-full")
            {
                Assert.Equal("s2-takeda-sanada-slot", Prompt().Data["action"]);
                if (scenario == "stale-slot")
                    game.State.Players[controller].Field[0][1] = Card("S01-0001", "independent-blocker");
                if (scenario == "stale-card")
                {
                    var stale = game.State.Players[controller].Hand.Single(card => card.InstanceId == sanada.InstanceId);
                    game.State.Players[controller].Hand.Remove(stale);
                    game.State.Players[controller].Removed.Add(stale);
                }
                Choose("0:1");
            }
        }
        var morale = Prompt();
        Assert.Equal("s2-takeda-ready-morale", morale.Data["action"]);
        Assert.Equal(stackId, morale.StackItemId);
        Assert.DoesNotContain("skip", morale.ValidChoices);
        var beforeReject = game.SerializeFullState();
        Assert.False(game.Handle(controller, Typed(morale, "skip")).Accepted);
        Assert.Equal(beforeReject, game.SerializeFullState());
        var moraleId = morale.ValidChoices[0];
        var commit = Typed(morale, moraleId);
        Send(controller, commit);
        var afterCommit = game.SerializeFullState();
        Assert.False(game.Handle(controller, commit).Accepted);
        Assert.Equal(afterCommit, game.SerializeFullState());
        Pass();
        player = game.State.Players[controller];
        Assert.Single(player.Morale, card => !card.Tapped && card.InstanceId == moraleId);
        Assert.Equal(1, player.Morale.Count(card => !card.Tapped));
        Assert.Equal(scenario == "success" ? 1 : 0,
            player.Field.SelectMany(row => row).Count(card => card?.InstanceId == sanada.InstanceId));
        if (scenario == "stale-slot") Assert.Equal("independent-blocker", player.Field[0][1]!.InstanceId);
        Assert.Empty(game.State.PendingPrompts); Assert.Empty(game.State.EffectStack);
        Assert.Empty(game.State.DeferredEffectStack); Assert.Empty(game.State.PendingActivations);

        L12Prompt Prompt() => Assert.Single(game.State.PendingPrompts);
        static L12Command Typed(L12Prompt p, string choice) => new("resolvePrompt", PromptId: p.PromptId,
            Choice: choice, ActivationId: p.ActivationId, SourceInstanceId: p.SourceInstanceId,
            SourceCardId: p.SourceCardId, Step: p.Step, CreatedRevision: p.CreatedRevision, Controller: p.Controller);
        void Choose(string choice) => Send(Prompt().PlayerIndex, Typed(Prompt(), choice));
        void Send(int actor, L12Command command)
        {
            var result = game.Handle(actor, command);
            Assert.True(result.Accepted, scenario + ": " + result.Error);
            if (!restore) return;
            var state = game.SerializeFullState(); var random = game.RandomState!.Value;
            var fact = game.CardFactSignalSequence;
            game = L12GameEngine.RestoreCheckpoint(Catalog, state, random, fact,
                autoPassEmptyResponses: false, concealHiddenResponseAvailability: false, utcNow: () => now);
            Assert.Equal(state, game.SerializeFullState()); Assert.Equal(random, game.RandomState);
            Assert.Equal(fact, game.CardFactSignalSequence);
        }
        void Pass()
        {
            for (var i = 0; i < 16 && game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; i++) Choose("pass");
            Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "response");
        }
        void FillSlots()
        {
            for (var row = 0; row < 2; row++)
            for (var slot = 0; slot < 3; slot++)
                if (row != 0 || slot != 0)
                    game.State.Players[controller].Field[row][slot] ??= Card("S01-0001", $"independent-filler-{row}-{slot}");
        }
    }

    [Fact]
    public void TakedaPreventsMoraleFromBeingReadiedByAMasterEffect()
    {
        var game = CreateWithFirstMaster("S01-04M1", 6320);
        var playerIndex = 0;
        var player = game.State.Players[playerIndex];
        player.Hand.Clear();
        player.Hand.Add(Card("S02-0003", "amaterasu-discard"));
        player.Field[0][0] = Card("S02-0401", "takeda-static");
        AddMorale(player, 2);
        foreach (var morale in player.Morale) morale.Tapped = true;
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(playerIndex, new L12Command("activateAbility", $"master-{playerIndex}",
            Ability: "amaterasuReady"));
        Assert.True(activation.Accepted, activation.Error);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: discard.PromptId,
            Choice: "amaterasu-discard")).Accepted);
        var moraleTargets = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(playerIndex, new L12Command("resolvePrompt", PromptId: moraleTargets.PromptId,
            CardInstanceIds: [.. player.Morale.Select(morale => morale.InstanceId)])).Accepted);
        PassResponses(game);

        Assert.All(player.Morale, morale => Assert.True(morale.Tapped));
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-prevented");
    }

    [Fact]
    public void AmaterasusTwoAbilitiesPayTheirOwnIndependentCosts()
    {
        var game = CreateWithFirstMaster("S01-04M1", 632001);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        player.Hand.Clear();
        player.Hand.Add(Card("S02-0003", "amaterasu-independent-discard"));
        AddMorale(player, 2);
        player.Morale[0].Tapped = false;
        player.Morale[1].Tapped = true;
        enemy.Field[0][0] = Card("S02-0005", "amaterasu-independent-target");
        game.State.Phase = L12Phase.Main;

        var ready = game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "amaterasuReady"));
        Assert.True(ready.Accepted, ready.Error);
        Assert.False(player.Morale[0].Tapped);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discard.PromptId,
            Choice: "amaterasu-independent-discard")).Accepted);
        var moraleTarget = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: moraleTarget.PromptId,
            Choice: player.Morale[1].InstanceId)).Accepted);
        PassResponses(game);
        Assert.All(player.Morale, morale => Assert.False(morale.Tapped));

        var kill = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "amaterasuKill"));
        Assert.True(kill.Accepted, kill.Error);
        var target = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: target.PromptId,
            Choice: "amaterasu-independent-target")).Accepted);
        var killTarget = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: killTarget.PromptId,
            Choice: killTarget.ValidChoices.Contains("amaterasu-independent-target")
                ? "amaterasu-independent-target" : "mode:none")).Accepted);
        Assert.Equal(1, player.Morale.Count(morale => morale.Tapped));
    }

    [Fact]
    public void AmaterasuCanDebuffAndKillTheSameAlreadyZeroCostLegion()
    {
        var game = CreateWithFirstMaster("S01-04M1", 632002);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var target = Card("S02-0005", "amaterasu-zero-cost-target");
        target.CostModifier = -target.CurrentCost;
        enemy.Field[0][0] = target;
        AddMorale(player, 1);
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "amaterasuKill"));
        Assert.True(activation.Accepted, activation.Error);
        var debuff = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: debuff.PromptId,
            Choice: target.InstanceId)).Accepted);
        var kill = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(target.InstanceId, kill.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: kill.PromptId,
            Choice: target.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Null(enemy.Field[0][0]);
        Assert.Contains(target, enemy.Graveyard);
    }

    [Fact]
    public void PoisonNegatesEveryMoraleReadyEventFromOneAmaterasuEffect()
    {
        var game = CreateWithFirstMaster("S01-04M1", 63201);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        player.Hand.Clear();
        player.Hand.Add(Card("S02-0003", "amaterasu-poison-discard"));
        player.Hand.Add(Card("S02-0007", "poison-forced-discard"));
        var front = Card("S01-0404", "amaterasu-poison-front");
        player.Field[0][0] = front;
        AddMorale(player, 2);
        foreach (var morale in player.Morale) morale.Tapped = true;
        var poison = Card("S02-0018", "amaterasu-poison-counter");
        poison.Hidden = true;
        poison.SetRound = 0;
        opponent.Field[1][0] = poison;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "amaterasuReady"));
        Assert.True(activation.Accepted, activation.Error);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: discard.PromptId,
            Choice: "amaterasu-poison-discard")).Accepted);
        var moraleTargets = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: moraleTargets.PromptId,
            CardInstanceIds: [.. player.Morale.Select(morale => morale.InstanceId)])).Accepted);

        var poisonResponse = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(1, poisonResponse.PlayerIndex);
        Assert.Contains(poison.InstanceId, poisonResponse.ValidChoices);
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: poisonResponse.PromptId,
            Choice: poison.InstanceId)).Accepted);
        PassResponses(game);
        var forcedDiscard = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-poison-discard", forcedDiscard.Data["action"]);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: forcedDiscard.PromptId,
            Choice: forcedDiscard.ValidChoices[0])).Accepted);
        PassResponses(game);

        Assert.All(player.Morale, morale => Assert.True(morale.Tapped));
        Assert.Equal(front.BaseTroops, front.Troops);
        Assert.DoesNotContain(game.State.EffectStack.Concat(game.State.DeferredEffectStack), item =>
            item.Data.GetValueOrDefault("atomicFlow") == "amaterasu-front-buff");
    }

    [Fact]
    public void MorriganGainsOneRuneOnEnemyDeathAndCanMarkAnOtherworldLegionToReadyAfterItsNextKill()
    {
        var game = CreateWithFirstMaster("S02-06M1", 6321);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var attacker = Card("S02-0615", "morrigan-attacker");
        attacker.SummonRound = 0;
        var firstTarget = Card("S02-0005", "morrigan-first-target");
        player.Field[0][0] = attacker;
        enemy.Field[0][0] = firstTarget;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", firstTarget.InstanceId))).Accepted);
        var gainRune = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", gainRune.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: gainRune.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        Assert.Equal(1, player.SpecialZones.Runes);

        player.SpecialZones.Runes = 2;
        var activation = game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "morriganReadyOnKill"));
        Assert.True(activation.Accepted, activation.Error);
        var choose = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", choose.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: choose.PromptId,
            Choice: attacker.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Equal(game.State.TurnSerial, attacker.ReadyAfterNextKillUntilTurn);
        Assert.Equal("莫瑞甘", attacker.ReadyAfterNextKillSourceName);

        attacker.Tapped = false;
        var secondTarget = Card("S02-0005", "morrigan-second-target");
        enemy.Field[0][0] = secondTarget;
        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", secondTarget.InstanceId))).Accepted);
        PassResponses(game);

        Assert.False(attacker.Tapped);
        Assert.Equal(-1, attacker.ReadyAfterNextKillUntilTurn);
        Assert.Null(attacker.ReadyAfterNextKillSourceName);
        Assert.Equal(0, player.SpecialZones.Runes);
    }

    [Fact]
    public void AvalonAdvancesTrialAndGainsRuneAtTurnStart()
    {
        var game = CreateWithFirstMaster("S02-06D1", 6322);
        var player = game.State.Players[0];
        player.SpecialZones.Trials.Clear();
        var trial = Card("S02-06S4", "avalon-trial");
        player.SpecialZones.Trials.Add(trial);

        Assert.True(game.Handle(0, new L12Command("mulligan", CardInstanceIds: [])).Accepted);
        Assert.True(game.Handle(1, new L12Command("mulligan", CardInstanceIds: [])).Accepted);

        Assert.Equal(1, trial.TrialProgress);
        Assert.Equal(1, player.SpecialZones.Runes);
    }

    [Fact]
    public void AvalonRecoversLegionAndTacticThenGrantsTheNextTacticFree()
    {
        var game = CreateWithFirstMaster("S02-06D1", 6323);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Graveyard.Clear();
        var legion = Card("S02-0602", "avalon-legion");
        var tactic = Card("S02-0620", "avalon-tactic");
        player.Graveyard.AddRange([legion, tactic]);
        player.SpecialZones.Runes = 2;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "avalonRecover"));
        Assert.True(result.Accepted, result.Error);
        var chooseLegion = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: chooseLegion.PromptId, Choice: legion.InstanceId)).Accepted);
        var chooseTactic = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: chooseTactic.PromptId, Choice: tactic.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Contains(legion, player.Hand);
        Assert.Contains(tactic, player.Hand);
        Assert.Equal(1, player.FreeTacticCount);
    }

    [Fact]
    public void AvalonRestsPersistentlyAndDebuffsOnlyTheDeclaredEnemyLegion()
    {
        var game = CreateWithFirstMaster("S02-06D1", 6324);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var target = Card("S02-0005", "avalon-target");
        var other = Card("S02-0005", "avalon-other");
        enemy.Field[0][0] = target;
        enemy.Field[0][1] = other;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "avalonDebuff"));
        Assert.True(result.Accepted, result.Error);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: target.InstanceId)).Accepted);
        PassResponses(game);

        Assert.True(player.MasterTapped);
        Assert.Null(enemy.Field[0][0]);
        Assert.Contains(target, enemy.Graveyard);
        Assert.Equal(target.BaseTroops, target.Troops);
        Assert.Equal(other.BaseTroops, other.Troops);
        var second = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "avalonDebuff"));
        Assert.False(second.Accepted);
    }

    [Fact]
    public void NephthysPreventsOwnTombGuardFromAttackingAMaster()
    {
        var game = CreateWithFirstMaster("S02-02M1", 6325);
        var guard = Card("S01-0212", "nephthys-tomb-guard");
        guard.SummonRound = -1;
        game.State.Players[0].Field[0][0] = guard;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("attack", guard.InstanceId,
            Target: new L12AttackTarget("master")));

        Assert.False(result.Accepted);
        Assert.Contains("奈芙蒂斯", result.Error);
        Assert.False(guard.Tapped);
    }

    [Fact]
    public void NephthysSacrificesAnyNumberOfLegionsAndDiscountsOnlyTheNextSunDisasterLegion()
    {
        var game = CreateWithFirstMaster("S02-02M1", 6326);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Graveyard.Clear();
        var first = Card("S02-0005", "nephthys-sacrifice-first");
        var second = Card("S02-0007", "nephthys-sacrifice-second");
        player.Field[0][0] = first;
        player.Field[1][1] = second;
        game.State.Phase = L12Phase.Main;

        var activation = game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "nephthysSacrifice"));
        Assert.True(activation.Accepted, activation.Error);
        var choose = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: choose.PromptId,
            CardInstanceIds: [first.InstanceId, second.InstanceId])).Accepted);
        PassResponses(game);

        Assert.Contains(first, player.Graveyard);
        Assert.Contains(second, player.Graveyard);
        Assert.Equal(2, player.NextS2SunDisasterLegionDiscount);

        var discounted = Card("S01-0203", "nephthys-discounted-legion");
        player.Hand.Add(discounted);
        AddMorale(player, discounted.Cost - 2);
        Assert.True(game.Handle(0, new L12Command("playCard", discounted.InstanceId, Row: 0, Slot: 0)).Accepted);
        Assert.Equal(0, player.NextS2SunDisasterLegionDiscount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("L12Evidence", "ability:imhotepDiscount")]
    public void NephthysAndImhotepDiscountsAccumulateInEitherOrder(bool imhotepFirst)
    {
        var game = CreateWithFirstMaster("S02-02M1", imhotepFirst ? 63261 : 63262);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Graveyard.Clear();
        var first = Card("S02-0005", "stacked-discount-first");
        var second = Card("S02-0007", "stacked-discount-second");
        var imhotep = Card("S02-0204", "stacked-discount-imhotep");
        player.Field[0][0] = first;
        player.Field[1][1] = second;
        player.Field[1][2] = imhotep;
        game.State.Phase = L12Phase.Main;

        void ResolveImhotep()
        {
            var result = game.Handle(0, new L12Command("activateAbility", imhotep.InstanceId,
                Ability: "imhotepDiscount"));
            Assert.True(result.Accepted, result.Error);
            PassResponses(game);
        }

        void ResolveNephthys()
        {
            var result = game.Handle(0, new L12Command("activateAbility", "master-0",
                Ability: "nephthysSacrifice"));
            Assert.True(result.Accepted, result.Error);
            var choose = Assert.Single(game.State.PendingPrompts);
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: choose.PromptId,
                CardInstanceIds: [first.InstanceId, second.InstanceId])).Accepted);
            PassResponses(game);
        }

        if (imhotepFirst)
        {
            ResolveImhotep();
            ResolveNephthys();
        }
        else
        {
            ResolveNephthys();
            ResolveImhotep();
        }

        Assert.Equal(3, player.NextS2SunDisasterLegionDiscount);
        var discounted = Card("S01-0203", "stacked-discount-target");
        player.Hand.Add(discounted);
        AddMorale(player, discounted.Cost - 3);
        var play = game.Handle(0, new L12Command("playCard", discounted.InstanceId, Row: 0, Slot: 1));
        Assert.True(play.Accepted, play.Error);
        Assert.Equal(0, player.NextS2SunDisasterLegionDiscount);
    }

    [Fact]
    public void NephthysSummonsAScarabIntoAChosenSlotAfterOwnSunLegionDiesOnOpponentTurn()
    {
        var game = CreateWithFirstMaster("S02-02M1", 6327);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        player.Graveyard.Clear();
        var scarab = Card("S02-0201", "nephthys-grave-scarab");
        player.Graveyard.Add(scarab);
        var victim = Card("S01-0206", "nephthys-sun-victim");
        player.Field[0][0] = victim;
        var attacker = Card("S01-0101", "nephthys-enemy-attacker");
        attacker.SummonRound = -1;
        enemy.Field[0][0] = attacker;
        game.State.ActivePlayer = 1;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(1, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", victim.InstanceId))).Accepted);
        PassResponses(game);

        var trigger = Assert.Single(game.State.PendingPrompts);
        if (trigger.Kind == "trigger-order")
        {
            var ordered = trigger.ValidChoices
                .OrderByDescending(id => trigger.Data.GetValueOrDefault(id)?.Contains("奈芙蒂斯") == true)
                .ToList();
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: trigger.PromptId,
                CardInstanceIds: ordered)).Accepted);
            PassResponses(game);
            trigger = Assert.Single(game.State.PendingPrompts);
        }
        Assert.Equal("pending-activation", trigger.Continuation);
        Assert.Contains(scarab.InstanceId, trigger.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: trigger.PromptId,
            Choice: scarab.InstanceId)).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", slot.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "1:2")).Accepted);
        Assert.Contains($"s2-nephthys-scarab:{game.State.TurnSerial}", player.UsedAbilities);
        PassResponses(game);

        Assert.Same(scarab, player.Field[1][2]);
        Assert.False(scarab.Tapped);
        Assert.Contains($"s2-nephthys-scarab:{game.State.TurnSerial}", player.UsedAbilities);
    }

    [Fact]
    public void LiMuMayPlayAnEligibleTopActiveTacticForFreeBeforeChoosingWhetherToDraw()
    {
        var game = Create(6328);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        var liMu = Card("S02-0102", "limu-enter");
        var runePower = Card("S02-0620", "limu-free-tactic");
        var filler = Card("S02-0609", "limu-filler");
        player.Hand.Add(liMu);
        player.Library.AddRange([runePower, filler]);
        AddMorale(player, liMu.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", liMu.InstanceId, Row: 0, Slot: 0)).Accepted);
        var revealMode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: revealMode.PromptId,
            Choice: "mode:use")).Accepted);
        var drawMode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: drawMode.PromptId,
            Choice: "mode:none")).Accepted);
        PassResponses(game);

        var revealEvent = Assert.Single(game.State.Events,
            entry => entry.Type == "reveal" && entry.Text.StartsWith("李牧登场时", StringComparison.Ordinal));
        Assert.Equal("李牧登场时，展示牌库顶的1张牌。", revealEvent.Text);
        Assert.Collection(revealEvent.Cards, card => Assert.Equal(runePower.CardId, card.CardId));

        var tactic = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-limu-tactic", tactic.Data["action"]);
        Assert.Equal(runePower.InstanceId, tactic.Data["previewCardId"]);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: tactic.PromptId, Choice: "play")).Accepted);
        PassResponses(game);
        Assert.Equal(1, player.SpecialZones.Runes);
        Assert.Empty(game.State.PendingPrompts);

        Assert.Equal(1, player.SpecialZones.Runes);
        Assert.Contains(runePower, player.Graveyard);
        Assert.DoesNotContain(runePower, player.Library);
    }

    [Fact]
    public void LiMuReturnsAnIneligibleRevealedCardToBottomThenMayDraw()
    {
        var game = Create(6329);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        var liMu = Card("S02-0102", "limu-ineligible-enter");
        var ineligible = Card("S02-0609", "limu-ineligible-top");
        var drawn = Card("S02-0604", "limu-drawn-card");
        player.Hand.Add(liMu);
        player.Library.AddRange([ineligible, drawn]);
        AddMorale(player, liMu.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", liMu.InstanceId, Row: 0, Slot: 0)).Accepted);
        var revealMode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: revealMode.PromptId,
            Choice: "mode:use")).Accepted);
        var drawMode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: drawMode.PromptId,
            Choice: "mode:use")).Accepted);

        Assert.Contains(drawn, player.Hand);
        Assert.Equal(ineligible, Assert.Single(player.Library));
    }

    [Fact]
    public void LiMuTriggersOnlyWhenFourMoraleAreReturnedByAMasterEffect()
    {
        var game = CreateWithFirstMaster("S01-01M1", 6330);
        var player = game.State.Players[0];
        player.Field[0][0] = Card("S02-0102", "limu-morale-trigger");
        player.Field[0][1] = Card("S02-0609", "limu-front-fill-one");
        player.Field[0][2] = Card("S02-0609", "limu-front-fill-two");
        AddMorale(player, 4);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "nonLethal")).Accepted);
        PassResponses(game);

        var declaredLiMu = false;
        while (!declaredLiMu)
        {
            if (game.State.PendingPrompts.SingleOrDefault() is { Kind: "trigger-order" } order)
            {
                Assert.Equal(2, order.ValidChoices.Count);
                var liMuId = Assert.Single(order.ValidChoices,
                    id => order.Data[$"sourceInstance:{id}"] == "limu-morale-trigger");
                var dogId = Assert.Single(order.ValidChoices, id => id != liMuId);
                // The full front row prevents placement only when the dog reaches declaration.
                Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: order.PromptId,
                    CardInstanceIds: [liMuId, dogId])).Accepted);
                continue;
            }
            var prompt = Assert.Single(game.State.PendingPrompts,
                candidate => candidate.Continuation == "pending-activation");
            var activationId = prompt.Data["activationId"];
            var activation = Assert.Single(game.State.PendingActivations,
                candidate => candidate.ActivationId == activationId);
            declaredLiMu = activation.SourceCardId == "S02-0102";
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                Choice: declaredLiMu ? "mode:use" : "mode:none")).Accepted);
        }
        while (game.State.PendingPrompts.SingleOrDefault()?.Continuation == "pending-activation")
        {
            var remaining = game.State.PendingPrompts[0];
            Assert.True(game.Handle(remaining.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: remaining.PromptId, Choice: "mode:none")).Accepted);
        }
        PassResponses(game);

        var morale = Assert.Single(player.Morale);
        Assert.True(morale.Tapped);
        Assert.Contains(player.UsedAbilities, key => key.StartsWith("trigger:limu-morale:", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("L12Evidence", "bug:BUG-20261109-81cd4dec")]
    public void LiMuTriggersForFourMoraleReturnedByWukongTransform()
    {
        var game = CreateWithFirstMaster("S02-01M1", 6332);
        var player = game.State.Players[0];
        player.Field[1][0] = Card("S02-0102", "limu-wukong-return");
        AddMorale(player, 4);
        player.MoraleDeck.Add(new L12MoraleCard
        {
            CardId = "S01-01C1",
            InstanceId = "limu-wukong-return-deck",
        });
        game.State.Phase = L12Phase.Main;
        var returned = player.Morale.Select(card => card.InstanceId).ToArray();

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "wukongTransform")).Accepted);
        var payment = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Data.GetValueOrDefault("choiceMode") == "resource-selection");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: payment.PromptId,
            CardInstanceIds: [.. returned])).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts, prompt => prompt.Kind == "slot");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: slot.ValidChoices[0])).Accepted);
        PassResponses(game);

        var declaredLiMu = false;
        while (game.State.PendingPrompts.SingleOrDefault()?.Continuation == "pending-activation")
        {
            var prompt = game.State.PendingPrompts[0];
            var activation = Assert.Single(game.State.PendingActivations,
                candidate => candidate.ActivationId == prompt.Data["activationId"]);
            var use = activation.SourceCardId == "S02-0102";
            declaredLiMu |= use;
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                Choice: use ? "mode:use" : "mode:none")).Accepted);
        }
        Assert.True(declaredLiMu);
        PassResponses(game);
        Assert.Contains(player.Morale, morale => morale.Tapped);
    }

    [Fact]
    [Trait("L12Evidence", "bug:BUG-20261109-81cd4dec")]
    public void LiMuDoesNotTriggerForThreeMoraleReturnedByWukongTransform()
    {
        var game = CreateWithFirstMaster("S02-01M1", 6333);
        var player = game.State.Players[0];
        player.Field[1][0] = Card("S02-0102", "limu-wukong-three");
        AddMorale(player, 3);
        game.State.Phase = L12Phase.Main;
        var returned = player.Morale.Select(card => card.InstanceId).ToArray();

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0",
            Ability: "wukongTransform")).Accepted);
        var payment = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Data.GetValueOrDefault("choiceMode") == "resource-selection");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: payment.PromptId,
            CardInstanceIds: [.. returned])).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts, prompt => prompt.Kind == "slot");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: slot.ValidChoices[0])).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(player.UsedAbilities,
            key => key.StartsWith("trigger:limu-morale:", StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.PendingPrompts,
            prompt => prompt.Text.Contains("李牧", StringComparison.Ordinal));
    }

    [Fact]
    public void YangJianMaySummonXiaotianAfterReturningFourMorale()
    {
        var game = CreateWithFirstMaster("S01-01M1", 6331);
        var player = game.State.Players[0];
        AddMorale(player, 4);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "nonLethal")).Accepted);
        PassResponses(game);

        L12Prompt prompt;
        while (true)
        {
            prompt = Assert.Single(game.State.PendingPrompts,
                candidate => candidate.Continuation == "pending-activation");
            var activation = Assert.Single(game.State.PendingActivations,
                candidate => candidate.ActivationId == prompt.Data["activationId"]);
            if (activation.SourceCardId == "S02-01S1") break;
            Assert.True(game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                PromptId: prompt.PromptId, Choice: "mode:none")).Accepted);
        }
        Assert.Contains("mode:use", prompt.ValidChoices);
        Assert.Equal("effect-decision", prompt.Data["uiPattern"]);
        Assert.False(prompt.Data.ContainsKey("previewCardId"));
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "mode:use")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts,
            candidate => candidate.Continuation == "pending-activation");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "0:1")).Accepted);
        Assert.Contains($"trigger:xiaotian-morale:{game.State.TurnSerial}", player.UsedAbilities);
        PassResponses(game);

        var xiaotian = Assert.IsType<L12CardInstance>(player.Field[0][1]);
        Assert.Equal("S02-01S1", xiaotian.CardId);
        Assert.False(xiaotian.HasPrintedCost);
        Assert.False(xiaotian.Tapped);
        Assert.Equal(2000, xiaotian.Troops);
        Assert.Contains(game.State.AuthorityEvents, authorityEvent => authorityEvent.Type == "non-hand-entry"
            && authorityEvent.SourceInstanceId == xiaotian.InstanceId && authorityEvent.Resolved);
    }

    [Fact]
    public void DerivedCardsVanishOnEveryFieldExitInsteadOfEnteringOrdinaryZones()
    {
        var game = Create(6332);
        var player = game.State.Players[0];

        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-01S1", Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var returned = Assert.IsType<L12CardInstance>(player.Field[0][0]);
        Assert.False(returned.HasPrintedCost);
        Assert.True(game.HandleGm(new L12GmCommand("returnCardToHand", 0,
            CardInstanceId: returned.InstanceId)).Accepted);
        AssertDerivedCardIsInNoOrdinaryZone(player, returned.InstanceId);

        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-01S1", Row: 0, Slot: 0,
            TriggerEffects: false)).Accepted);
        var defeated = Assert.IsType<L12CardInstance>(player.Field[0][0]);
        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: defeated.InstanceId)).Accepted);
        AssertDerivedCardIsInNoOrdinaryZone(player, defeated.InstanceId);
        Assert.Contains(game.State.Events, entry => entry.Type == "derived-vanished"
            && entry.Text.Contains("离场时消灭", StringComparison.Ordinal));

        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-0504", Row: 0, Slot: 1,
            TriggerEffects: false)).Accepted);
        Assert.True(game.HandleGm(new L12GmCommand("placeCard", 0, "S02-01S1", Row: 0, Slot: 2,
            TriggerEffects: false)).Accepted);
        var host = Assert.IsType<L12CardInstance>(player.Field[0][1]);
        var attached = Assert.IsType<L12CardInstance>(player.Field[0][2]);
        player.Field[0][2] = null;
        host.AttachedCards.Add(attached);
        Assert.True(game.HandleGm(new L12GmCommand("destroyCard", 0,
            CardInstanceId: host.InstanceId)).Accepted);
        AssertDerivedCardIsInNoOrdinaryZone(player, attached.InstanceId);
    }

    private static void AssertDerivedCardIsInNoOrdinaryZone(L12PlayerState player, string instanceId)
    {
        Assert.DoesNotContain(player.Hand, card => card.InstanceId == instanceId);
        Assert.DoesNotContain(player.Library, card => card.InstanceId == instanceId);
        Assert.DoesNotContain(player.Graveyard, card => card.InstanceId == instanceId);
        Assert.DoesNotContain(player.Removed, card => card.InstanceId == instanceId);
        Assert.DoesNotContain(player.Field.SelectMany(row => row), card => card?.InstanceId == instanceId);
    }

    [Fact]
    public void CatalogLoadsTraitsAndProfessionFromSupplementalMetadata()
    {
        var arthur = Catalog.Cards["S02-0601"];
        Assert.Equal(["彼界", "圆桌骑士"], arthur.Traits);
        Assert.Equal("领军", arthur.Profession);

        var promoted = Catalog.Cards["S02-0501"];
        Assert.Equal(["奥林匹斯", "晋升者"], promoted.Traits);
        Assert.Equal("斗士", promoted.Profession);

        Assert.Contains("杨戬专属", Catalog.Cards["S02-01S1"].Traits);
    }

    [Fact]
    public void RoundTableDomainSearchAndBuffUseRoundTableTrait()
    {
        var game = Create(6332);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        var tactic = Card("S02-0621", "round-table-domain");
        var searchedKnight = Card("S02-0601", "round-table-searched");
        var nonKnight = Card("S02-0612", "round-table-non-knight");
        var fieldKnight = Card("S02-0605", "round-table-field");
        player.Hand.Add(tactic);
        player.Library.AddRange([searchedKnight, nonKnight]);
        player.Field[0][0] = fieldKnight;
        AddMorale(player, 3);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var search = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-round-table-search", search.Data["action"]);
        Assert.Equal([searchedKnight.InstanceId], search.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: search.PromptId, Choice: searchedKnight.InstanceId)).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:buff")).Accepted);
        var buffTarget = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(fieldKnight.InstanceId, buffTarget.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: buffTarget.PromptId,
            Choice: fieldKnight.InstanceId)).Accepted);
        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "resource-payment");

        PassResponses(game);

        Assert.Contains(searchedKnight, player.Hand);
        Assert.Equal(nonKnight, Assert.Single(player.Library));
        Assert.Equal(fieldKnight.BaseTroops + 2000, fieldKnight.Troops);
        Assert.Equal(3, player.Morale.Count(card => card.Tapped));
    }

    [Fact]
    public void RoundTableDomainKeepsItsSearchWhenTheLaterMoraleCostCannotBePaid()
    {
        var game = Create(63321);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        var tactic = Card("S02-0621", "round-table-staged-cost");
        var searchedKnight = Card("S02-0601", "round-table-staged-hit");
        var fieldKnight = Card("S02-0605", "round-table-staged-field");
        player.Hand.Add(tactic);
        player.Library.Add(searchedKnight);
        player.Field[0][0] = fieldKnight;
        player.Morale.Clear();
        AddMorale(player, tactic.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", tactic.InstanceId)).Accepted);
        var search = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-round-table-search", search.Data["action"]);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: search.PromptId,
            Choice: searchedKnight.InstanceId)).Accepted);

        Assert.Empty(game.State.PendingPrompts);
        Assert.Contains(searchedKnight, player.Hand);
        Assert.Equal(fieldKnight.BaseTroops, fieldKnight.Troops);
        Assert.Contains(tactic, player.Graveyard);
        Assert.Equal(tactic.Cost, player.Morale.Count(card => card.Tapped));
    }

    [Fact]
    public void MagatamaSearchesOnlyHighHeavenCavalryUsingProfessionMetadata()
    {
        var game = Create(6333);
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Library.Clear();
        var magatama = Card("S02-0404", "magatama-search-source");
        var cavalry = Card("S01-0409", "magatama-cavalry");
        var wrongProfession = Card("S02-0401", "magatama-wrong-profession");
        var wrongFaction = Card("S02-0505", "magatama-wrong-faction");
        player.Hand.Add(magatama);
        player.Library.AddRange([cavalry, wrongProfession, wrongFaction]);
        AddMorale(player, magatama.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", magatama.InstanceId)).Accepted);
        PassResponses(game);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);
        var search = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-magatama-search", search.Data["action"]);
        Assert.Contains(cavalry.InstanceId, search.ValidChoices);
        Assert.DoesNotContain(wrongProfession.InstanceId, search.ValidChoices);
        Assert.DoesNotContain(wrongFaction.InstanceId, search.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: search.PromptId,
            Choice: cavalry.InstanceId)).Accepted);

        Assert.Contains(cavalry, player.Hand);
        Assert.DoesNotContain(cavalry, player.Library);
    }

    [Fact]
    public void MagatamaMoveTargetsOnlyOwnActiveLegionAndIgnoresItsNativeCavalryUsage()
    {
        var game = Create(6334);
        var player = game.State.Players[0];
        var magatama = Card("S02-0404", "magatama-move-source");
        var legion = Card("S01-0409", "magatama-moving-legion");
        var rested = Card("S02-0401", "magatama-rested-legion");
        var opponent = Card("S02-0402", "magatama-opponent-legion");
        rested.Tapped = true;
        legion.LastCavalryMoveTurn = game.State.TurnSerial;
        player.Relic = magatama;
        player.Field[0][0] = legion;
        player.Field[0][1] = rested;
        game.State.Players[1].Field[0][1] = opponent;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var activationResult = game.Handle(0, new L12Command("activateAbility", magatama.InstanceId,
            Ability: "magatamaMove"));
        Assert.True(activationResult.Accepted, activationResult.Error);
        var target = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", target.Continuation);
        Assert.Contains(legion.InstanceId, target.ValidChoices);
        Assert.DoesNotContain(rested.InstanceId, target.ValidChoices);
        Assert.DoesNotContain(opponent.InstanceId, target.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: target.PromptId,
            Choice: legion.InstanceId)).Accepted);

        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("slot", slot.Kind);
        Assert.Equal("0", slot.Data["targetPlayerIndex"]);
        Assert.Contains("1:2", slot.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: "1:2")).Accepted);
        Assert.True(magatama.Tapped);
        PassResponses(game);

        Assert.Null(player.Field[0][0]);
        Assert.Same(legion, player.Field[1][2]);
        Assert.False(legion.Tapped);
        Assert.Equal(game.State.TurnSerial, legion.LastMovedTurn);
        Assert.Equal(game.State.TurnSerial, legion.LastCavalryMoveTurn);
    }

    [Fact]
    public void MagatamaBackToFrontMoveEnablesTsukuyomiAttackBonus()
    {
        var game = CreateWithFirstMaster("S02-04M1", 63341);
        var player = game.State.Players[0];
        var magatama = Card("S02-0404", "magatama-tsukuyomi-source");
        var legion = Card("S02-0401", "magatama-tsukuyomi-legion");
        legion.SummonRound = 0;
        player.Relic = magatama;
        player.Field[1][0] = legion;
        game.State.Round = 2;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var activationResult = game.Handle(0, new L12Command("activateAbility", magatama.InstanceId,
            Ability: "magatamaMove"));
        Assert.True(activationResult.Accepted, activationResult.Error);
        var target = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: target.PromptId,
            Choice: legion.InstanceId)).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: "0:2")).Accepted);
        PassResponses(game);

        var order = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("trigger-order", order.Kind);
        var bonus = Assert.Single(order.ValidChoices,
            id => order.Data[$"trigger:{id}"] == "friendly-back-to-front");
        var follow = Assert.Single(order.ValidChoices,
            id => order.Data[$"trigger:{id}"] == "friendly-legion-moves");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: order.PromptId,
            CardInstanceIds: [follow, bonus])).Accepted);
        PassResponses(game);
        var baseTroops = legion.Troops;
        Assert.True(game.Handle(0, new L12Command("attack", legion.InstanceId,
            Target: new L12AttackTarget("master", "master-1"))).Accepted);
        Assert.Equal(baseTroops + 1000, legion.Troops);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("月读", StringComparison.Ordinal)
            && entry.Text.Contains("+1000", StringComparison.Ordinal));
    }

    [Fact]
    public void MagatamaMoveDoesNotConsumeTheLegionsNativeCavalryMove()
    {
        var game = Create(63342);
        var player = game.State.Players[0];
        var magatama = Card("S02-0404", "magatama-repeat-source");
        var legion = Card("S01-0409", "magatama-independent-cavalry-legion");
        player.Relic = magatama;
        player.Field[0][0] = legion;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", magatama.InstanceId,
            Ability: "magatamaMove")).Accepted);
        var target = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: target.PromptId,
            Choice: legion.InstanceId)).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: "1:2")).Accepted);
        PassResponses(game);

        Assert.Equal(-1, legion.LastCavalryMoveTurn);
        Assert.True(game.Handle(0, new L12Command("cavalryMove", legion.InstanceId, Row: 0, Slot: 2)).Accepted);
        Assert.Same(legion, player.Field[0][2]);
        Assert.Equal(game.State.TurnSerial, legion.LastCavalryMoveTurn);
    }

    [Fact]
    public void MagatamaImmortalTargetsOnlyALegionMovedThisTurn()
    {
        var game = Create(6335);
        var player = game.State.Players[0];
        var magatama = Card("S02-0404", "magatama-immortal-source");
        var moved = Card("S02-0401", "magatama-moved-legion");
        var unmoved = Card("S02-0402", "magatama-unmoved-legion");
        moved.LastMovedTurn = game.State.TurnSerial;
        player.Relic = magatama;
        player.Field[0][0] = moved;
        player.Field[0][1] = unmoved;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", magatama.InstanceId,
            Ability: "magatamaImmortal")).Accepted);
        var target = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(moved.InstanceId, target.ValidChoices);
        Assert.DoesNotContain(unmoved.InstanceId, target.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: target.PromptId,
            Choice: moved.InstanceId)).Accepted);
        PassResponses(game);

        Assert.True(magatama.Tapped);
        Assert.Equal(1, moved.ImmortalUses);
        Assert.True(moved.ImmortalUntilTurn >= game.State.TurnSerial);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArtemisMayFlipAnActiveOrRestedMoraleWhenAnOwnRangedLegionIsDefeated(bool tapped)
    {
        var game = CreateWithFirstMaster("S02-05M1", 6336);
        var defender = game.State.Players[0];
        var attackerPlayer = game.State.Players[1];
        defender.Hand.Clear();
        attackerPlayer.Hand.Clear();
        var ranged = Card("S02-0513", "artemis-ranged-defeated");
        var attacker = Card("S02-0004", "artemis-enemy-attacker");
        ranged.SummonRound = attacker.SummonRound = 0;
        defender.Field[0][0] = ranged;
        attackerPlayer.Field[0][0] = attacker;
        defender.Morale.Clear();
        defender.Morale.Add(new L12MoraleCard
        {
            CardId = "S02-05C1", InstanceId = "artemis-morale", Tapped = tapped,
        });
        game.State.ActivePlayer = 1;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(1, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", ranged.InstanceId))).Accepted);
        PassResponses(game);

        var flip = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", flip.Continuation);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: flip.PromptId,
            Choice: "mode:use")).Accepted);
        var moraleTarget = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", moraleTarget.Continuation);
        Assert.Contains(defender.Morale[0].InstanceId, moraleTarget.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: moraleTarget.PromptId,
            Choice: defender.Morale[0].InstanceId)).Accepted);
        PassResponses(game);
        Assert.True(defender.Morale[0].IsGodPower);
        Assert.Equal(tapped, defender.Morale[0].Tapped);
    }

    [Fact]
    public void ArtemisDoesNotTreatAFrontOnlyRangeBonusAsRangedLegionIdentity()
    {
        var game = CreateWithFirstMaster("S02-05M1", 63361);
        var defender = game.State.Players[0];
        var attackerPlayer = game.State.Players[1];
        defender.Hand.Clear();
        attackerPlayer.Hand.Clear();
        var frontOnlyAssassin = Card("S02-0517", "artemis-front-only-assassin");
        var attacker = Card("S02-0004", "artemis-front-only-attacker");
        frontOnlyAssassin.SummonRound = attacker.SummonRound = 0;
        defender.Field[0][0] = frontOnlyAssassin;
        attackerPlayer.Field[0][0] = attacker;
        defender.Morale.Clear();
        defender.Morale.Add(new L12MoraleCard
        {
            CardId = "S02-05C1", InstanceId = "artemis-front-only-rested", Tapped = true,
        });
        game.State.ActivePlayer = 1;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(1, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", frontOnlyAssassin.InstanceId))).Accepted);
        PassResponses(game);

        Assert.False(frontOnlyAssassin.LastKnownWasRanged);
        Assert.Empty(game.State.PendingPrompts);
        Assert.False(defender.Morale[0].IsGodPower);
    }

    [Fact]
    public void TrojanHorseMayEnterEnemyFieldThenLeavesAndDrawsAtOwnersNextEnd()
    {
        var game = Create(6337);
        var attackerPlayer = game.State.Players[0];
        var owner = game.State.Players[1];
        attackerPlayer.Hand.Clear();
        owner.Hand.Clear();
        var attacker = Card("S02-0004", "trojan-attacker");
        var horse = Card("S02-0523", "trojan-horse");
        attacker.SummonRound = 0;
        attackerPlayer.Field[0][0] = attacker;
        horse.Hidden = true;
        horse.OwnerIndex = 1;
        horse.SetRound = 1;
        owner.Field[1][0] = horse;
        var libraryBefore = owner.Library.Count;
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [])).Accepted);
        PassResponses(game);
        var confirm = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: confirm.PromptId,
            Choice: "mode:use")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "1:1")).Accepted);
        PassResponses(game);
        Assert.Same(horse, attackerPlayer.Field[1][1]);
        Assert.False(horse.Hidden);
        var placementResult = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == horse.InstanceId)
            && entry.EffectSegmentCount == 1);
        Assert.Equal("resolved", placementResult.EffectResultStatus);
        Assert.Equal(1, placementResult.EffectSegmentIndex);

        game.State.ActivePlayer = 1;
        game.State.Phase = L12Phase.Main;
        game.State.TurnSerial = horse.DiscardAtEndOfTurnUntilTurn;
        Assert.True(game.Handle(1, new L12Command("endTurn")).Accepted);

        Assert.Null(attackerPlayer.Field[1][1]);
        Assert.Contains(horse, owner.Graveyard);
        Assert.Equal(libraryBefore - 1, owner.Library.Count);
        var expiryResults = game.State.Events.Where(entry => entry.Type == "effect-result"
                && entry.Cards.Any(card => card.InstanceId == horse.InstanceId)
                && entry.EffectSegmentCount == 2)
            .OrderBy(entry => entry.EffectSegmentIndex).ToArray();
        Assert.Equal(2, expiryResults.Length);
        Assert.Equal([1, 2], expiryResults.Select(entry => entry.EffectSegmentIndex));
        Assert.Equal(["resolved", "resolved"], expiryResults.Select(entry => entry.EffectResultStatus));
        var graveSequence = Assert.Single(game.State.Events, entry => entry.Type == "grave"
            && entry.Cards.Any(card => card.InstanceId == horse.InstanceId)).Sequence;
        var drawSequence = game.State.Events.Where(entry => entry.Type == "draw"
                && entry.Cards.Any(card => card.InstanceId == horse.InstanceId))
            .Min(entry => entry.Sequence);
        Assert.True(graveSequence < drawSequence);
    }

    [Theory]
    [InlineData("S02-0004")]
    [InlineData("S01-0018")]
    public void FaceUpTrojanHorseOccupiesEnemyBackRowAndCannotBeReplaced(string replacementCardId)
    {
        var game = Create(633700);
        var host = game.State.Players[0];
        var owner = game.State.Players[1];
        host.Hand.Clear();
        var horse = Card("S02-0523", "trojan-occupied-slot");
        horse.OwnerIndex = owner.PlayerIndex;
        horse.Hidden = false;
        host.Field[1][1] = horse;
        var replacement = Card(replacementCardId, $"trojan-replacement-{replacementCardId}");
        replacement.OwnerIndex = host.PlayerIndex;
        host.Hand.Add(replacement);
        AddMorale(host, 2);
        var activeMoraleBefore = host.Morale.Count(card => !card.Tapped);
        game.State.ActivePlayer = host.PlayerIndex;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(host.PlayerIndex,
            new L12Command("playCard", replacement.InstanceId, Row: 1, Slot: 1));

        Assert.False(result.Accepted);
        Assert.Equal("阵地已被占用", result.Error);
        Assert.Same(horse, host.Field[1][1]);
        Assert.Contains(replacement, host.Hand);
        Assert.Equal(activeMoraleBefore, host.Morale.Count(card => !card.Tapped));
        Assert.DoesNotContain(horse, host.Graveyard);
        Assert.DoesNotContain(horse, owner.Graveyard);
    }

    [Fact]
    [L12AbilityEvidence("S02-0523:ability:after-opponent-attack:5bff9b891b7b1cba",
        "target-invalidated", "duplicate-submit", "reconnect")]
    public void TrojanHorsePlacementRevalidatesItsDeclaredSlotAfterCheckpointAndRejectsDuplicateSubmission()
    {
        var game = Create(633701);
        var attackerPlayer = game.State.Players[0];
        var owner = game.State.Players[1];
        attackerPlayer.Hand.Clear();
        owner.Hand.Clear();
        var attacker = Card("S02-0004", "trojan-revalidate-attacker");
        var horse = Card("S02-0523", "trojan-revalidate-horse");
        attacker.SummonRound = 0;
        attackerPlayer.Field[0][0] = attacker;
        horse.Hidden = true;
        horse.OwnerIndex = 1;
        horse.SetRound = 1;
        owner.Field[1][0] = horse;
        var response = Card("S01-0016", "trojan-revalidate-response");
        response.Hidden = true;
        response.SetRound = 1;
        attackerPlayer.Field[1][0] = response;
        attackerPlayer.Hand.Add(Card("S02-0014", "trojan-revalidate-response-cost"));
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [])).Accepted);
        PassResponses(game);
        var confirm = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: confirm.PromptId,
            Choice: "mode:use")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: "1:1")).Accepted);
        var responsePrompt = Assert.Single(game.State.PendingPrompts, prompt => prompt.Kind == "response");

        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        game = L12GameEngine.RestoreCheckpoint(Catalog, checkpoint,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
        var restoredAttacker = game.State.Players[0];
        var restoredOwner = game.State.Players[1];
        var occupant = Card("S02-0004", "trojan-revalidate-occupant");
        restoredAttacker.Field[1][1] = occupant;
        PassResponses(game);

        Assert.Same(occupant, restoredAttacker.Field[1][1]);
        Assert.DoesNotContain(restoredOwner.Field.SelectMany(row => row),
            card => card?.InstanceId == horse.InstanceId);
        Assert.DoesNotContain(restoredOwner.Resolving, card => card.InstanceId == horse.InstanceId);
        Assert.Single(restoredOwner.Graveyard, card => card.InstanceId == horse.InstanceId);
        var result = Assert.Single(game.State.Events, entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.InstanceId == horse.InstanceId));
        Assert.Equal("failed", result.EffectResultStatus);
        Assert.Equal(1, result.EffectSegmentIndex);
        var ownerHandCount = restoredOwner.Hand.Count;
        var ownerLibraryCount = restoredOwner.Library.Count;
        var attackerHandCount = restoredAttacker.Hand.Count;
        var attackerMorale = restoredAttacker.Morale.Select(card => (card.InstanceId, card.Tapped)).ToArray();
        var duplicate = game.Handle(responsePrompt.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: responsePrompt.PromptId, Choice: "pass"));
        Assert.False(duplicate.Accepted);
        Assert.Single(restoredOwner.Graveyard, card => card.InstanceId == horse.InstanceId);
        Assert.Equal(ownerHandCount, restoredOwner.Hand.Count);
        Assert.Equal(ownerLibraryCount, restoredOwner.Library.Count);
        Assert.Equal(attackerHandCount, restoredAttacker.Hand.Count);
        Assert.Equal(attackerMorale, restoredAttacker.Morale.Select(card => (card.InstanceId, card.Tapped)));
    }

    [Fact]
    public void TrojanHorseExpirySkipsDrawWhenItsReservedDiscardCannotSettle()
    {
        var game = Create(633702);
        var owner = game.State.Players[1];
        var horse = Card("S02-0523", "trojan-expiry-missing-horse");
        horse.OwnerIndex = 1;
        owner.Field[1][0] = horse;
        var libraryBefore = owner.Library.Count;
        var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["compositePlan"] = "trigger:S02-0523:trojan-expiry",
            ["compositeSegment"] = "0",
            ["atomicFlow"] = "trojan-expiry-discard",
            ["atomicContinuation"] = "true",
            ["compositeResponseScope"] = "unrespondable-effect",
            ["unrespondable"] = "true",
            ["preserveSourceSnapshot"] = "true",
            ["trojanHost"] = "0",
            ["trojanSlot"] = "1:1",
        };

        PushEffect(game, 1, horse, "trojan-expiry",
            "期限结束后弃置此战术。随后抽取1张牌。", data);

        Assert.Same(horse, owner.Field[1][0]);
        Assert.Equal(libraryBefore, owner.Library.Count);
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "draw"
            && entry.Cards.Any(card => card.InstanceId == horse.InstanceId));
        var results = game.State.Events.Where(entry => entry.Type == "effect-result"
                && entry.Cards.Any(card => card.InstanceId == horse.InstanceId))
            .OrderBy(entry => entry.EffectSegmentIndex).ToArray();
        Assert.Equal(2, results.Length);
        Assert.Equal(["failed", "skipped"], results.Select(entry => entry.EffectResultStatus));
        Assert.Equal([1, 2], results.Select(entry => entry.EffectSegmentIndex));
    }

    [Fact]
    public void TrojanHorseExpiryQueuesEachDueInstanceExactlyOnce()
    {
        var game = Create(633703);
        var host = game.State.Players[0];
        var owner = game.State.Players[1];
        owner.Hand.Clear();
        var first = Card("S02-0523", "trojan-expiry-first");
        var second = Card("S02-0523", "trojan-expiry-second");
        first.OwnerIndex = second.OwnerIndex = 1;
        first.DiscardAtEndOfTurnUntilTurn = second.DiscardAtEndOfTurnUntilTurn = 5;
        host.Field[1][0] = first;
        host.Field[1][1] = second;
        var libraryBefore = owner.Library.Count;
        game.State.ActivePlayer = 1;
        game.State.Round = 3;
        game.State.TurnSerial = 5;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(1, new L12Command("endTurn")).Accepted);

        Assert.Null(host.Field[1][0]);
        Assert.Null(host.Field[1][1]);
        Assert.Contains(owner.Graveyard, card => card.InstanceId == first.InstanceId);
        Assert.Contains(owner.Graveyard, card => card.InstanceId == second.InstanceId);
        Assert.Equal(libraryBefore - 2, owner.Library.Count);
        foreach (var instanceId in new[] { first.InstanceId, second.InstanceId })
        {
            var results = game.State.Events.Where(entry => entry.Type == "effect-result"
                    && entry.Cards.Any(card => card.InstanceId == instanceId))
                .OrderBy(entry => entry.EffectSegmentIndex).ToArray();
            Assert.Equal(2, results.Length);
            Assert.Equal(["resolved", "resolved"], results.Select(entry => entry.EffectResultStatus));
        }
    }

    [Fact]
    public void TrojanHorseMustBeSetForTwoMoraleBeforeItsPostAttackReaction()
    {
        var game = Create(63371);
        var attackerPlayer = game.State.Players[0];
        var defender = game.State.Players[1];
        var attacker = Card("S02-0004", "trojan-set-attacker");
        var horse = Card("S02-0523", "trojan-set-horse");
        attacker.SummonRound = 0;
        attackerPlayer.Field[0][0] = attacker;
        defender.Hand.Clear();
        defender.Hand.Add(horse);
        AddMorale(defender, 2);
        game.State.ActivePlayer = 1;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        var set = game.Handle(1, new L12Command("playCard", horse.InstanceId, Row: 1, Slot: 1));
        Assert.True(set.Accepted, set.Error);
        Assert.Same(horse, defender.Field[1][1]);
        Assert.True(horse.Hidden);
        Assert.DoesNotContain(defender.Morale, card => !card.Tapped);

        game.State.ActivePlayer = 0;
        game.State.Round = 3;
        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [])).Accepted);
        PassResponses(game);

        var confirm = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: confirm.PromptId,
            Choice: "mode:use")).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(1, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "1:1")).Accepted);
        PassResponses(game);

        Assert.Null(defender.Field[1][1]);
        Assert.Same(horse, attackerPlayer.Field[1][1]);
        Assert.False(horse.Hidden);
        Assert.DoesNotContain(horse, defender.Graveyard);
    }

    [Fact]
    public void TrojanHorseInHandCannotReactToAnOpponentAttack()
    {
        var game = Create(63372);
        var attackerPlayer = game.State.Players[0];
        var defender = game.State.Players[1];
        var attacker = Card("S02-0004", "trojan-hand-attacker");
        var horse = Card("S02-0523", "trojan-hand-horse");
        attacker.SummonRound = 0;
        attackerPlayer.Field[0][0] = attacker;
        defender.Hand.Clear();
        defender.Hand.Add(horse);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [])).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(game.State.PendingPrompts,
            prompt => prompt.Data.GetValueOrDefault("action") == "s2-trojan-confirm");
        Assert.Contains(horse, defender.Hand);
    }

    [Fact]
    public void TsukuyomiFrontToBackRecoveryCanTriggerRepeatedlyInOneTurn()
    {
        var game = CreateWithFirstMaster("S02-04M1", 63373);
        var player = game.State.Players[0];
        // 不用〈武田信玄〉做被位移军团：它在场会合法阻止主宰效果把士气转为活跃。
        var moved = Card("S02-0403", "tsukuyomi-repeat-moved");
        var movedAgain = Card("S02-0402", "tsukuyomi-repeat-moved-again");
        moved.SummonRound = 0;
        movedAgain.SummonRound = 0;
        player.Field[0][0] = moved;
        player.Field[0][2] = movedAgain;
        player.Morale.Clear();
        player.Morale.Add(new L12MoraleCard
        {
            CardId = "S02-04C1", InstanceId = "tsukuyomi-repeat-morale", Tapped = false,
        });
        player.UsedAbilities.Add("active:master-0:tsukuyomiFollowMove");
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        foreach (var (legion, slot) in new[] { (moved, 0), (movedAgain, 2) })
        {
            var movement = game.Handle(0, new L12Command("move", legion.InstanceId, Row: 1, Slot: slot));
            Assert.True(movement.Accepted, movement.Error);
            PassResponses(game);
            var ready = Assert.Single(game.State.PendingPrompts,
                prompt => prompt.Continuation == "pending-activation");
            Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: ready.PromptId,
                Choice: player.Morale[0].InstanceId)).Accepted);
            PassResponses(game);
            Assert.False(player.Morale[0].Tapped);
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [Trait("L12Evidence", "card:S02-04M1:faction-restricted-movement-trigger")]
    public void TsukuyomiFactionRestrictedMovementTriggersIgnoreNonHighHeavenLegions(
        int sourceRow, int targetRow)
    {
        var game = CreateWithFirstMaster("S02-04M1", 63376 + sourceRow);
        var player = game.State.Players[0];
        var moved = Card("S01-0101", $"tsukuyomi-non-high-heaven-{sourceRow}");
        var hippolyta = Card("S02-0510", $"tsukuyomi-free-move-{sourceRow}");
        moved.SummonRound = 0;
        hippolyta.Tapped = true;
        player.Field[sourceRow][0] = moved;
        player.Field[0][2] = hippolyta;
        player.Morale.Clear();
        var restedMorale = new L12MoraleCard
        {
            CardId = "S02-04C1", InstanceId = $"tsukuyomi-rested-morale-{sourceRow}", Tapped = true,
        };
        player.Morale.Add(restedMorale);
        player.UsedAbilities.Add(L12MasterTriggeredUsageRules.Key(
            "tsukuyomiFollowMove", player.PlayerIndex, game.State.TurnSerial));
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("move", moved.InstanceId, Row: targetRow, Slot: 0));

        Assert.True(result.Accepted, result.Error);
        Assert.Empty(game.State.PendingTriggerStackCandidates);
        Assert.Empty(game.State.PendingPrompts);
        Assert.DoesNotContain(game.State.EffectStack,
            item => item.SourceCardId == "S02-04M1"
                && item.Trigger is "friendly-back-to-front" or "friendly-front-to-back");
        Assert.Equal(0, moved.TsukuyomiFrontMoveBonusCount);
        Assert.True(restedMorale.Tapped);
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-04M1:effective-faction-movement-trigger")]
    public void TsukuyomiMovementTriggerUsesEffectiveFactionFromRing()
    {
        var game = CreateWithFirstMaster("S02-04M1", 63378);
        var player = game.State.Players[0];
        var moved = Card("S01-0001", "tsukuyomi-ring-converted-mover");
        var hippolyta = Card("S02-0510", "tsukuyomi-ring-free-move");
        moved.SummonRound = 0;
        hippolyta.Tapped = true;
        player.Field[1][0] = moved;
        player.Field[0][2] = hippolyta;
        player.Relic = Card("S02-0008", "tsukuyomi-ring");
        player.UsedAbilities.Add(L12MasterTriggeredUsageRules.Key(
            "tsukuyomiFollowMove", player.PlayerIndex, game.State.TurnSerial));
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("move", moved.InstanceId, Row: 0, Slot: 0));

        Assert.True(result.Accepted, result.Error);
        Assert.Equal(1, moved.TsukuyomiFrontMoveBonusCount);
    }

    [Fact]
    public void EmptyCanopicBoxSearchStillShufflesAndWritesAnAuthoritativeLog()
    {
        var game = Create(63374);
        var player = game.State.Players[0];
        var box = Card("S01-0216", "empty-canopic-box");
        player.Hand.Clear();
        player.Hand.Add(box);
        player.Library.RemoveAll(card => card.Name.Contains("卡诺匹斯罐", StringComparison.Ordinal));
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", box.InstanceId)).Accepted);
        PassResponses(game);

        Assert.Contains(game.State.Events, entry => entry.Type == "shuffle"
            && entry.PlayerIndex == 0 && entry.Text.Contains("卡诺匹斯箱", StringComparison.Ordinal));
    }

    [Fact]
    public void YingzhengZeroMoraleRecoveryAddsExactlyTwoOnlyOnce()
    {
        var game = Create(63375);
        var player = game.State.Players[0];
        var yingzheng = Card("S02-0101", "yingzheng-enter");
        var discard = Card("S02-0101", "yingzheng-cost");
        var other = Card("S02-0401", "yingzheng-other-legion");
        player.Hand.Clear();
        player.Hand.Add(yingzheng);
        player.Hand.Add(discard);
        player.Field[0][1] = other;
        AddMorale(player, 8);
        game.State.ActivePlayer = 0;
        game.State.Round = 2;
        game.State.Phase = L12Phase.Main;

        var play = game.Handle(0, new L12Command("playCard", yingzheng.InstanceId, Row: 0, Slot: 2));
        Assert.True(play.Accepted, play.Error);
        var cost = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "s2-yingzheng-enter-cost");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: cost.PromptId,
            Choice: discard.InstanceId)).Accepted);
        PassResponses(game);
        var recovery = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: recovery.PromptId,
            Choice: "mode:use")).Accepted);
        PassResponses(game);

        Assert.Equal(2, player.Morale.Count);
        Assert.Equal(1, game.State.Events.Count(entry => entry.Type == "faction-effect"
            && entry.Text.Contains("追加 2 张休整士气", StringComparison.Ordinal)));
        Assert.DoesNotContain(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
    }

    [Fact]
    public void DivinityRecoveryFirstReturnsAnyOlympusCardThenMaySummonFromHandOrGrave()
    {
        var game = CreateWithFirstMaster("S02-05D1", 6338);
        var player = game.State.Players[0];
        player.Graveyard.Clear();
        var recoveredTactic = Card("S02-0522", "divinity-recovered-tactic");
        var summonedLegion = Card("S02-0502", "divinity-summoned-legion");
        player.Graveyard.AddRange([recoveredTactic, summonedLegion]);
        player.Morale.Clear();
        player.Morale.AddRange([
            new L12MoraleCard { CardId = "S02-05C1", InstanceId = "divinity-power-a", IsGodPower = true },
            new L12MoraleCard { CardId = "S02-05C1", InstanceId = "divinity-power-b", IsGodPower = true },
        ]);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "divinityPower")).Accepted);
        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: mode.PromptId, Choice: "mode:recover")).Accepted);
        var recover = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", recover.Continuation);
        Assert.Contains(recoveredTactic.InstanceId, recover.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: recover.PromptId,
            Choice: recoveredTactic.InstanceId)).Accepted);
        var summon = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", summon.Continuation);
        Assert.Contains(summonedLegion.InstanceId, summon.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: summon.PromptId,
            Choice: summonedLegion.InstanceId)).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", slot.Continuation);
        Assert.All(player.Morale, morale => Assert.False(morale.Tapped));
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId, Choice: "0:0")).Accepted);
        PassResponses(game);

        Assert.Contains(recoveredTactic, player.Hand);
        Assert.Same(summonedLegion, player.Field[0][0]);
    }

    [Fact]
    public void TsukuyomiMovementBuildsOneOwnerOrderedBatchForSameTimingTriggers()
    {
        var game = CreateWithFirstMaster("S02-04M1", 6339);
        var player = game.State.Players[0];
        var moved = Card("S02-0401", "tsukuyomi-moved");
        var other = Card("S02-0402", "tsukuyomi-other");
        player.Field[0][0] = moved;
        player.Field[0][2] = other;
        player.Morale.Clear();
        player.Morale.AddRange([
            new L12MoraleCard { CardId = "S02-04C1", InstanceId = "tsukuyomi-active-a" },
            new L12MoraleCard { CardId = "S02-04C1", InstanceId = "tsukuyomi-active-b" },
        ]);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("move", moved.InstanceId, Row: 1, Slot: 0)).Accepted);

        var order = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("trigger-order", order.Kind);
        Assert.Equal(2, order.ValidChoices.Count);
        Assert.Equal(["friendly-front-to-back", "friendly-legion-moves"], order.ValidChoices
            .Select(id => order.Data[$"trigger:{id}"]).OrderBy(trigger => trigger, StringComparer.Ordinal));
        Assert.All(order.ValidChoices, id => Assert.Equal("master-0", order.Data[$"sourceInstance:{id}"]));
    }

    [Fact]
    public void RestedHippolytaMakesFrontBackMovementFree()
    {
        var game = Create(6340);
        var player = game.State.Players[0];
        var hippolyta = Card("S02-0510", "hippolyta-rested");
        var mover = Card("S02-0502", "hippolyta-mover");
        hippolyta.Tapped = true;
        player.Field[0][0] = mover;
        player.Field[0][2] = hippolyta;
        player.Morale.Clear();
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("move", mover.InstanceId, Row: 1, Slot: 0)).Accepted);
        Assert.Same(mover, player.Field[1][0]);
        Assert.Empty(player.Morale);
    }

    [Fact]
    public void WukongReturnsChosenMoraleAndEntersAsMasterLegionWithMatchingTroops()
    {
        var game = CreateWithFirstMaster("S02-01M1", 6341);
        var player = game.State.Players[0];
        AddMorale(player, 3);
        game.State.Phase = L12Phase.Main;
        var returned = player.Morale.Take(3).Select(card => card.InstanceId).ToArray();

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "wukongTransform")).Accepted);
        var choice = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("resource-selection", choice.Data.GetValueOrDefault("choiceMode"));
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: choice.PromptId,
            CardInstanceIds: [.. returned])).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("slot", slot.Kind);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: slot.ValidChoices[0])).Accepted);
        Assert.DoesNotContain(game.State.PendingActivations,
            activation => activation.Ability == "wukongTransform");
        PassResponses(game);

        var wukong = Assert.Single(player.Field[0], card => card?.IsMasterLegion == true)!;
        Assert.Equal("S02-01M1", wukong.CardId);
        Assert.Equal(3000, wukong.Troops);
        Assert.True(wukong.HasCharge);
        Assert.DoesNotContain(player.Morale, morale => returned.Contains(morale.InstanceId));
        Assert.Contains(game.State.AuthorityEvents, authorityEvent => authorityEvent.Type == "non-hand-entry"
            && authorityEvent.SourceInstanceId == wukong.InstanceId && authorityEvent.Resolved);

        using var snapshot = JsonDocument.Parse(JsonSerializer.Serialize(game.SnapshotFor(0)));
        var master = snapshot.RootElement.GetProperty("Players")[0].GetProperty("master");
        Assert.True(master.GetProperty("deployedAsLegion").GetBoolean());
        Assert.Equal(JsonValueKind.Null, master.GetProperty("masterImageUrl").ValueKind);
        Assert.Equal("孙悟空", master.GetProperty("MasterName").GetString());
        Assert.Equal(8, master.GetProperty("Hp").GetInt32());
    }

    [Theory]
    [InlineData("S02-0511")]
    [InlineData("S02-0517")]
    public void EnterTurnAttackLegionPermissionUsesVerifiedAtomicRuntime(string cardId)
    {
        var game = Create(63001 + cardId[^1]);
        var player = game.State.Players[0];
        var card = Card(cardId, $"atomic-enter-{cardId}");
        var enemy = Card("S02-0604", $"atomic-enter-target-{cardId}");
        player.Hand.Clear();
        player.Hand.Add(card);
        game.State.Players[1].Field[0][0] = enemy;
        AddMorale(player, card.Cost);
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        var result = game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0));
        PassResponses(game);

        Assert.True(result.Accepted, result.Error);
        Assert.Equal(game.State.TurnSerial, card.CanAttackLegionsOnSummonUntilTurn);
        Assert.Contains(enemy.InstanceId, game.SnapshotFor(0).LegalAttackTargets[card.InstanceId]);
    }

    [Fact]
    public void WukongUsesTwoCardTextAlignedHumanAssistedStructuredAbilities()
    {
        Assert.True(L12StructuredCardRules.TryGetStructuredAbilities("S02-01M1", out var abilities));
        Assert.Equal(2, abilities.Count);
        Assert.All(abilities, ability => Assert.Equal("human-assisted", ability.ReviewStatus));
        Assert.Contains(abilities, ability => ability.ExecutionModel == "active"
            && ability.Atoms.Any(atom => atom.Kind == L12AtomKinds.ReturnMorale));
        Assert.Contains(abilities, ability => ability.Trigger == "leave"
            && ability.Atoms.Any(atom => atom.Parameters.GetValueOrDefault("operation") == "replace-leave-with-return-master-zone")
            && ability.Atoms.Any(atom => atom.Kind == L12AtomKinds.AddMorale));
    }

    [Fact]
    public void WukongReturnAtEndAsksBeforeAddingRestedMorale()
    {
        var game = CreateWithFirstMaster("S02-01M1", 6342);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        AddMorale(player, 2);
        AddMorale(opponent, 3);
        game.State.Phase = L12Phase.Main;
        var returned = player.Morale.Take(2).Select(card => card.InstanceId).ToArray();

        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "wukongTransform")).Accepted);
        var payment = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: payment.PromptId,
            CardInstanceIds: [.. returned])).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("slot", slot.Kind);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: slot.ValidChoices[0])).Accepted);
        Assert.DoesNotContain(game.State.PendingActivations,
            activation => activation.Ability == "wukongTransform");
        PassResponses(game);
        var zeroMoraleTrigger = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: zeroMoraleTrigger.PromptId,
            Choice: "mode:none")).Accepted);

        Assert.True(game.Handle(0, new L12Command("endTurn")).Accepted);
        Assert.DoesNotContain(player.Field.SelectMany(row => row), card => card?.IsMasterLegion == true);
        var optional = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: optional.PromptId, Choice: "mode:use")).Accepted);
        PassResponses(game);
        Assert.Single(player.Morale);
        Assert.True(player.Morale[0].Tapped);
        Assert.Equal(1, game.State.ActivePlayer);
    }

    [Fact]
    public void RealPreparationAsksOptionalRingAndThorEffectsBeforeDrawingStartingHand()
    {
        var baseDeck = Catalog.DeckAt(0);
        var setupDeck = new L12PresetDeckDefinition
        {
            Name = "开局可选效果测试牌库",
            MasterId = "S02-03M1",
            CardIds = ["S02-0305", "S02-0301", .. baseDeck.CardIds],
            MoraleIds = [.. baseDeck.MoraleIds],
            SpecialIds = [.. baseDeck.SpecialIds],
        };
        var game = new L12GameEngine(Catalog, "s2-setup", "S2SETUP", 6343,
            ["甲", "乙"], [setupDeck, baseDeck], skipPreparation: false, disasterMode: "none");
        var initiative = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(initiative.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: initiative.PromptId, Choice: "first")).Accepted);

        var owner = game.State.Players[0];
        var setupPrompts = game.State.PendingPrompts.Where(prompt => prompt.PlayerIndex == 0
            && prompt.Continuation.StartsWith("setup-s2-", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, setupPrompts.Length);
        Assert.Empty(owner.Hand);

        var ring = setupPrompts.Single(prompt => prompt.Continuation == "setup-s2-ring");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: ring.PromptId, Choice: "no")).Accepted);
        var hammer = game.State.PendingPrompts.Single(prompt => prompt.Continuation == "setup-s2-thor-hammer");
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: hammer.PromptId, Choice: "yes")).Accepted);

        Assert.Null(owner.Relic);
        Assert.Equal(6, owner.Hand.Count);
        Assert.Contains(owner.Hand, card => card.CardId == "S02-0301");
        Assert.Contains(game.State.Events, entry => entry.Type == "reveal"
            && entry.Cards.Any(card => card.CardId == "S02-0301"));
        Assert.Equal(L12Phase.Mulligan, game.State.Phase);
    }

    [Fact]
    public void MargaretEntryMillIsOptionalInsteadOfSilentlyDiscardingTheTopCard()
    {
        var declineGame = Create(6344);
        var declinePlayer = declineGame.State.Players[0];
        var declineMargaret = Card("S02-0304", "margaret-decline");
        declinePlayer.Hand.Clear();
        declinePlayer.Hand.Add(declineMargaret);
        AddMorale(declinePlayer, declineMargaret.Cost);
        declineGame.State.Phase = L12Phase.Main;
        var declineLibrary = declinePlayer.Library.Count;

        Assert.True(declineGame.Handle(0,
            new L12Command("playCard", declineMargaret.InstanceId, Row: 0, Slot: 0)).Accepted);
        var decline = Assert.Single(declineGame.State.PendingPrompts);
        Assert.Equal("pending-activation", decline.Continuation);
        Assert.Equal(declineLibrary, declinePlayer.Library.Count);
        Assert.True(declineGame.Handle(0,
            new L12Command("resolvePrompt", PromptId: decline.PromptId, Choice: "mode:none")).Accepted);
        Assert.Equal(declineLibrary, declinePlayer.Library.Count);

        var acceptGame = Create(6345);
        var acceptPlayer = acceptGame.State.Players[0];
        var acceptMargaret = Card("S02-0304", "margaret-accept");
        acceptPlayer.Hand.Clear();
        acceptPlayer.Hand.Add(acceptMargaret);
        AddMorale(acceptPlayer, acceptMargaret.Cost);
        acceptGame.State.Phase = L12Phase.Main;
        var acceptLibrary = acceptPlayer.Library.Count;

        Assert.True(acceptGame.Handle(0,
            new L12Command("playCard", acceptMargaret.InstanceId, Row: 0, Slot: 0)).Accepted);
        var accept = Assert.Single(acceptGame.State.PendingPrompts);
        Assert.Equal("pending-activation", accept.Continuation);
        Assert.True(acceptGame.Handle(0,
            new L12Command("resolvePrompt", PromptId: accept.PromptId, Choice: "mode:use")).Accepted);
        PassResponses(acceptGame);
        Assert.Equal(acceptLibrary - 1, acceptPlayer.Library.Count);
        Assert.Contains(acceptPlayer.Graveyard, card => card.Name != acceptMargaret.Name);
    }

    [Fact]
    public void MargaretReactsOnlyToEffectDamageAndThenPreventsFurtherLegionHealingThisTurn()
    {
        var game = Create(6346);
        var player = game.State.Players[0];
        var margaret = Card("S02-0304", "margaret-field");
        var oddr = Card("S01-0313", "margaret-damage-source");
        var harald = Card("S02-0302", "margaret-heal-source");
        player.Field[0][0] = margaret;
        player.Hand.Clear();
        player.Hand.AddRange([oddr, harald]);
        AddMorale(player, 8);
        player.Hp = player.MaxHp - 2;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", oddr.InstanceId, Row: 0, Slot: 1)).Accepted);
        var oddrDamage = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(0,
            new L12Command("resolvePrompt", PromptId: oddrDamage.PromptId, Choice: "mode:use")).Accepted);
        PassResponses(game);

        var reaction = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", reaction.Continuation);
        Assert.Contains("玛格丽特", reaction.Text, StringComparison.Ordinal);
        Assert.True(game.Handle(0,
            new L12Command("resolvePrompt", PromptId: reaction.PromptId, Choice: "mode:use")).Accepted);
        PassResponses(game);
        Assert.True(margaret.Tapped);
        Assert.Equal(player.MaxHp - 2, player.Hp);
        Assert.Equal(game.State.TurnSerial, player.LegionEffectHealForbiddenUntilTurn);

        player.Hp = player.MaxHp - 3;
        foreach (var morale in player.Morale) morale.Tapped = false;
        Assert.True(game.Handle(0, new L12Command("playCard", harald.InstanceId, Row: 0, Slot: 2)).Accepted);
        PassResponses(game);

        Assert.Equal(player.MaxHp - 3, player.Hp);
        Assert.Contains(game.State.Events, entry => entry.Type == "heal-prevented"
            && entry.Text.Contains("无法因军团效果", StringComparison.Ordinal));
    }

    [Fact]
    public void MargaretAndAnderstorpRingShareOneOwnerOrderedDamageTriggerBatch()
    {
        var game = Create(6347);
        var player = game.State.Players[0];
        var margaret = Card("S02-0304", "margaret-batch");
        var ring = Card("S02-0305", "ring-batch");
        var oddr = Card("S01-0313", "batch-damage-source");
        player.Field[0][0] = margaret;
        player.Relic = ring;
        player.Hand.Clear();
        player.Hand.Add(oddr);
        AddMorale(player, oddr.Cost);
        player.Hp = player.MaxHp - 2;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("playCard", oddr.InstanceId, Row: 0, Slot: 1)).Accepted);
        var damage = Assert.Single(game.State.PendingPrompts,
            prompt => prompt.Continuation == "pending-activation");
        Assert.True(game.Handle(0,
            new L12Command("resolvePrompt", PromptId: damage.PromptId, Choice: "mode:use")).Accepted);

        var order = Assert.Single(game.State.PendingPrompts);
        Assert.True(order.Kind == "trigger-order",
            $"kind={order.Kind}; continuation={order.Continuation}; text={order.Text}; source={order.Data.GetValueOrDefault("previewCardId")}");
        Assert.Equal(2, order.ValidChoices.Count);
        Assert.Contains(order.ValidChoices,
            id => order.Data[$"sourceInstance:{id}"] == margaret.InstanceId);
        Assert.Contains(order.ValidChoices,
            id => order.Data[$"sourceInstance:{id}"] == ring.InstanceId);
    }

    [Fact]
    public void PingyangMakesOnlyTheNextMasterDamageToTheOpponentBecomeTwoThisTurn()
    {
        var game = CreateWithFirstMaster("S01-01M1", 6352);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var pingyang = Card("S02-0103", "pingyang-entry");
        player.Hand.Clear();
        player.Hand.Add(pingyang);
        AddMorale(player, 8);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0,
            new L12Command("playCard", pingyang.InstanceId, Row: 0, Slot: 0)).Accepted);
        PassResponses(game);
        Assert.Equal(game.State.TurnSerial, player.NextMasterDamageToOpponentBecomesTwoUntilTurn);

        var mercenary = Card("S01-0002", "pingyang-non-master-damage");
        player.Field[0][1] = mercenary;
        opponent.Hp = Math.Max(3, opponent.Hp);
        var beforeLegionDamage = opponent.Hp;
        // 同一玩家的军团进攻不会错误消耗“主宰造成的下一次伤害”。
        Assert.True(game.Handle(0,
            new L12Command("attack", mercenary.InstanceId, Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);
        if (game.State.PendingDefense is not null)
            Assert.True(game.Handle(1, new L12Command("resolveDefense")).Accepted);
        Assert.Equal(beforeLegionDamage - 1, opponent.Hp);
        Assert.Equal(game.State.TurnSerial, player.NextMasterDamageToOpponentBecomesTwoUntilTurn);

        foreach (var morale in player.Morale) morale.Tapped = false;
        var beforeMasterDamage = opponent.Hp;
        Assert.True(game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "nonLethal")).Accepted);
        PassResponses(game);
        while (game.State.PendingPrompts.Count > 0)
        {
            var prompt = game.State.PendingPrompts[0];
            var choice = prompt.ValidChoices.Contains("no", StringComparer.OrdinalIgnoreCase) ? "no"
                : prompt.ValidChoices.Contains("mode:none", StringComparer.OrdinalIgnoreCase) ? "mode:none"
                : prompt.ValidChoices.Contains("skip", StringComparer.OrdinalIgnoreCase) ? "skip"
                : prompt.ValidChoices[0];
            Assert.True(game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice)).Accepted);
            PassResponses(game);
        }

        Assert.Equal(beforeMasterDamage - 2, opponent.Hp);
        Assert.Equal(-1, player.NextMasterDamageToOpponentBecomesTwoUntilTurn);
        var playerLog = Assert.Single(game.State.Events, entry => entry.PlayerLogSemantic?.SourceName == "平阳昭公主");
        Assert.Equal("触发 主宰效果", playerLog.PlayerLogSemantic?.ActionLabel);
        Assert.Equal($"〈{opponent.MasterName}〉受到的本次伤害变为2", playerLog.PlayerLogSemantic?.OutcomeLabel);
        Assert.Equal(opponent.MasterName, playerLog.PlayerLogSemantic?.TargetName);
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0103,S02-01M1")]
    public void PingyangAlsoModifiesMasterDamageAfterWukongBecomesAMasterLegion()
    {
        var game = CreateWithFirstMaster("S02-01M1", 63520);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var pingyang = Card("S02-0103", "pingyang-master-legion-entry");
        player.Hand.Clear();
        player.Hand.Add(pingyang);
        AddMorale(player, 8);
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0,
            new L12Command("playCard", pingyang.InstanceId, Row: 0, Slot: 0)).Accepted);
        PassResponses(game);

        var returned = player.Morale.Take(4).Select(card => card.InstanceId).ToArray();
        Assert.True(game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "wukongTransform")).Accepted);
        var payment = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: payment.PromptId,
            CardInstanceIds: returned.ToList())).Accepted);
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slot.PromptId,
            Choice: slot.ValidChoices[0])).Accepted);
        PassResponses(game);

        var wukong = Assert.Single(player.Field[0], card => card?.IsMasterLegion == true)!;
        var before = opponent.Hp;
        Assert.True(game.Handle(0,
            new L12Command("attack", wukong.InstanceId, Target: new L12AttackTarget("master"))).Accepted);
        PassResponses(game);
        Assert.NotNull(game.State.PendingDefense);
        Assert.True(game.Handle(1, new L12Command("resolveDefense")).Accepted);

        Assert.Equal(before - 2, opponent.Hp);
        Assert.Equal(-1, player.NextMasterDamageToOpponentBecomesTwoUntilTurn);
    }

    [Fact]
    public void PromotedAtalantaUsesThreeThousandTroopsAndRangeOnlyInTheBackRow()
    {
        var game = Create(6353);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var atalanta = Card("S02-0507", "atalanta-back-row");
        var target = Card("S01-0002", "atalanta-front-target");
        target.Troops = 3500;
        player.Field[1][0] = atalanta;
        opponent.Field[0][0] = target;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0,
            new L12Command("attack", atalanta.InstanceId,
                Target: new L12AttackTarget("legion", target.InstanceId))).Accepted);
        PassResponses(game);

        Assert.Equal(500, target.Troops);
        Assert.Equal(4000, atalanta.Troops);
        Assert.Equal("弓手", atalanta.EffectiveProfession);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect"
            && entry.Text.Contains("兵力视为3000", StringComparison.Ordinal));

        var frontGame = Create(6354);
        var frontPlayer = frontGame.State.Players[0];
        var frontOpponent = frontGame.State.Players[1];
        var frontAtalanta = Card("S02-0507", "atalanta-front-row");
        var backTarget = Card("S01-0002", "atalanta-back-target");
        frontPlayer.Field[0][0] = frontAtalanta;
        frontOpponent.Field[1][0] = backTarget;
        frontGame.State.ActivePlayer = 0;
        frontGame.State.Phase = L12Phase.Main;

        var invalid = frontGame.Handle(0,
            new L12Command("attack", frontAtalanta.InstanceId,
                Target: new L12AttackTarget("legion", backTarget.InstanceId)));
        Assert.False(invalid.Accepted);
        Assert.Contains("近战军团无法进攻对方后排", invalid.Error);
        Assert.Equal(frontAtalanta.Profession, L12StructuredCardRules.EffectiveProfession(frontAtalanta, 0));
    }

    [Fact]
    public void YoshitsuneUsesSharedBackRowRangeAndAttackTroopsWithoutPersistingTheSetValue()
    {
        var game = Create(6355);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var yoshitsune = Card("S01-0409", "yoshitsune-back-row");
        var target = Card("S01-0002", "yoshitsune-front-target");
        target.Troops = 2500;
        player.Field[1][0] = yoshitsune;
        opponent.Field[0][0] = target;
        game.State.ActivePlayer = 0;
        game.State.Phase = L12Phase.Main;

        Assert.True(game.Handle(0, new L12Command("attack", yoshitsune.InstanceId,
            Target: new L12AttackTarget("legion", target.InstanceId))).Accepted);
        PassResponses(game);

        Assert.Equal(500, target.Troops);
        Assert.Equal(yoshitsune.BaseTroops, yoshitsune.Troops);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("兵力视为2000", StringComparison.Ordinal));
    }
}
