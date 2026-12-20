using System.Reflection;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class StarterBatch3BRegressionTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed, bool autoPassEmptyResponses = true, int version = 0)
    {
        var game = new L12GameEngine(Catalog, "starter-3b", "STARTER3B", seed, ["甲", "乙"], [0, 1],
            skipPreparation: true, autoPassEmptyResponses: autoPassEmptyResponses, stateFormatVersion: version);
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        game.State.Round = 2;
        game.State.TurnSerial = 7;
        game.State.Phase = L12Phase.Main;
        foreach (var player in game.State.Players)
        {
            player.Field[0] = new L12CardInstance?[3];
            player.Field[1] = new L12CardInstance?[3];
            player.Hand.Clear();
            player.Library.Clear();
            player.Graveyard.Clear();
            player.Morale.Clear();
            player.MoraleDeck.Clear();
            player.SpecialZones.Trials.Clear();
            player.SpecialZones.Runes = 0;
            player.UsedAbilities.Clear();
        }
        return game;
    }

    private static L12CardInstance Card(string cardId, string instanceId, string? cardType = null)
    {
        var definition = Catalog.Cards[cardId];
        return new L12CardInstance
        {
            InstanceId = instanceId,
            CardId = definition.Id,
            Name = definition.NameZh,
            CardType = cardType ?? definition.CardType,
            Faction = definition.Faction,
            ImageUrl = definition.ImageUrl,
            Cost = definition.Cost ?? 0,
            EffectText = definition.Effect,
            Traits = [.. definition.Traits],
            Profession = definition.Profession,
            EffectiveProfession = definition.Profession,
            BaseTroops = definition.Troops ?? 0,
            Troops = definition.Troops ?? 0,
            DisasterLevel = definition.DisasterLevel ?? 0,
            TrialValue = definition.TrialValue ?? 0,
            SummonRound = -1,
        };
    }

    private static object? Invoke(object target, string name, params object?[] args)
    {
        var method = target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(candidate => candidate.Name == name && candidate.GetParameters().Length == args.Length);
        return method.Invoke(target, args);
    }

    private static void SetMaster(L12PlayerState player, string cardId)
    {
        typeof(L12PlayerState).GetProperty(nameof(L12PlayerState.MasterId))!.SetValue(player, cardId);
        typeof(L12PlayerState).GetProperty(nameof(L12PlayerState.MasterName))!
            .SetValue(player, Catalog.Cards[cardId].NameZh);
    }

    private static L12Prompt Prompt(L12GameEngine game) => Assert.Single(game.State.PendingPrompts);

    private static void Choose(L12GameEngine game, string choice)
    {
        var prompt = Prompt(game);
        var result = game.Handle(prompt.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
        Assert.True(result.Accepted, result.Error);
    }

    private static void ChooseMany(L12GameEngine game, params string[] choices)
    {
        var prompt = Prompt(game);
        var result = game.Handle(prompt.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, CardInstanceIds: choices.ToList()));
        Assert.True(result.Accepted, result.Error);
    }

    private static void PassResponses(L12GameEngine game, int maximum = 24)
    {
        var count = 0;
        while (game.State.PendingPrompts.FirstOrDefault() is { Kind: "response" } prompt && count++ < maximum)
        {
            var result = game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "pass"));
            Assert.True(result.Accepted, result.Error);
        }
        Assert.True(count < maximum, "响应窗口未在限定次数内结束");
    }

    private static void OrderPendingTriggers(L12GameEngine game)
    {
        if (game.State.PendingPrompts.FirstOrDefault() is not { Kind: "trigger-order" } prompt) return;
        var result = game.Handle(prompt.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                CardInstanceIds: prompt.ValidChoices.ToList()));
        Assert.True(result.Accepted, result.Error);
    }

    private static void DeclinePendingOptionalTriggers(L12GameEngine game, int maximum = 24)
    {
        var count = 0;
        while (game.State.PendingPrompts.FirstOrDefault() is { } prompt && count++ < maximum)
        {
            if (prompt.Kind == "response")
            {
                var pass = game.Handle(prompt.PlayerIndex,
                    new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "pass"));
                Assert.True(pass.Accepted, pass.Error);
            }
            else if (prompt.Kind == "trigger-order")
            {
                var order = game.Handle(prompt.PlayerIndex,
                    new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                        CardInstanceIds: prompt.ValidChoices.ToList()));
                Assert.True(order.Accepted, order.Error);
            }
            else if (prompt.ValidChoices.Contains("mode:none"))
            {
                var decline = game.Handle(prompt.PlayerIndex,
                    new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "mode:none"));
                Assert.True(decline.Accepted, decline.Error);
            }
            else break;
        }
        Assert.True(count < maximum, "可选触发未在限定次数内结束");
    }

    private static void Queue(L12GameEngine game, int controller, L12CardInstance source, string trigger)
        => Invoke(game, "QueueOrPushTriggeredEffect", controller, source, trigger, $"【{trigger}】效果", null,
            new Dictionary<string, string>());

    private static void GiveMorale(L12PlayerState player, int count, string prefix = "morale")
    {
        for (var index = 0; index < count; index++)
            player.Morale.Add(new L12MoraleCard { CardId = "S01-01C1", InstanceId = $"{prefix}-{index}" });
    }

    private static L12StackItem RemainingItem(L12CardInstance source, string flow,
        params (string Key, string Value)[] declarations)
    {
        var item = new L12StackItem
        {
            StackItemId = $"starter-remaining-{flow}-{source.InstanceId}",
            Controller = 0,
            SourceInstanceId = source.InstanceId,
            SourceCardId = source.CardId,
            SourceName = source.Name,
            Trigger = "test",
            Text = flow,
            SourceSnapshot = source,
        };
        item.Data["atomicFlow"] = flow;
        foreach (var (key, value) in declarations) item.Data[$"declared:{key}"] = value;
        return item;
    }

    private static void ResolveRemaining(L12GameEngine game, L12StackItem item)
    {
        game.State.EffectStack.Add(item);
        Assert.True((bool)Invoke(game, "TryResolveStarterRemainingEffect", item)!);
    }

    private static void AssertSettlementFailed(L12GameEngine game, L12StackItem item)
    {
        Assert.Equal("failed", item.Data["effectResultStatus"]);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-failed");
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "effect-cancelled");
    }

    [Theory]
    [InlineData("ST01-C1", "S01-01C1")]
    [InlineData("ST02-C1", "S01-02C1")]
    [InlineData("ST03-C1", "S01-03C1")]
    [InlineData("ST04-C1", "S01-04C1")]
    [InlineData("ST05-C1", "S02-05C1A")]
    [InlineData("ST06-C1", "S02-06C1")]
    public void StarterMoraleCardsReuseTheCanonicalFactionAbilitySet(string starterId, string canonicalId)
    {
        var game = Create(20390);
        var method = typeof(L12GameEngine).GetMethod("GetAbilities",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var starter = Assert.IsAssignableFrom<IEnumerable<L12AbilityView>>(method.Invoke(game, [starterId]));
        var canonical = Assert.IsAssignableFrom<IEnumerable<L12AbilityView>>(method.Invoke(game, [canonicalId]));

        Assert.Equal(canonical.Select(ability => ability.Id), starter.Select(ability => ability.Id));
        Assert.NotEmpty(starter);
    }

    [Fact]
    public void RemainingStarterCardsShareStructuredAndVerifiedRuntimeBoundaries()
    {
        var expected = new (string CardId, string Trigger)[]
        {
            ("ST-DS02", "continuous"), ("ST01-M1", "morale-return"),
            ("ST02-07", "opponent-back-to-front"), ("ST02-10", "play"), ("ST02-M1", "active"),
            ("ST03-08", "continuous"), ("ST03-10", "play"), ("ST03-M1", "active"),
            ("ST04-02", "attack"), ("ST04-02", "death"), ("ST04-04", "enter"),
            ("ST04-05", "opponent-turn-lethal"), ("ST04-10", "continuous"), ("ST04-10", "play"),
            ("ST04-M1", "legion-attack-timing"), ("ST05-01", "promotion-enter"),
            ("ST05-10", "play"), ("ST05-M1", "active"),
            ("ST06-03", "after-attack"),
            ("ST06-M1", "rune-spent"), ("ST06-M1", "active"),
            ("ST06-S1", "trial-complete"), ("ST06-S1", "active"),
        };

        foreach (var (cardId, trigger) in expected)
        {
            Assert.NotNull(L12VerifiedAtomicPrograms.Find(cardId, trigger));
            Assert.Contains(Catalog.AtomicEffects.Find(cardId)!.Abilities,
                ability => ability.Trigger == trigger && ability.MigrationStatus == "verified"
                    && !ability.HasLegacyFallback);
        }

        var nuada = Catalog.Cards["ST06-M1"];
        Assert.Equal(
            "我方消耗符文时，每消耗1符文，可选择我方1张【彼界】军团，本回合兵力+1000。\n" +
            "我方 回合1次 可消耗2符文：将我方最多2张士气转为活跃，试炼+2。",
            nuada.Effect);
        Assert.True(L12StructuredCardRules.TryGetStructuredAbilities("ST06-M1", out var nuadaAbilities));
        var nuadaActive = Assert.Single(nuadaAbilities, ability => ability.Trigger == "active");
        Assert.Contains(nuadaActive.Atoms, atom => atom.Kind == L12AtomKinds.AdvanceTrial
            && atom.Parameters.GetValueOrDefault("amount") == "2");
    }

    [Fact]
    public void HorusUpdatedTextIsIdenticalAcrossCatalogsAndStructuredViews()
    {
        const string expected =
            "我方 回合1次 可弃置我方战场2张<陵墓守卫> 或 消耗1士气并弃置我方战场2张军团：选择墓地1张兵力不高于2000的【太阳城】军团休整登场。";
        var serverCard = Catalog.Cards["ST02-M1"];

        Assert.Equal(expected, serverCard.Effect);
        Assert.Equal($"Ability 1\n{expected}", serverCard.AtomicReference);

        var frontendCatalogPath = FindRepositoryFile(["opcgpro-vue", "public", "data", "l12", "cards.st.json"]);
        using var frontendCatalog = JsonDocument.Parse(File.ReadAllText(frontendCatalogPath));
        var frontendCard = frontendCatalog.RootElement.EnumerateArray()
            .Single(card => card.GetProperty("id").GetString() == "ST02-M1");
        Assert.Equal(expected, frontendCard.GetProperty("effect").GetString());
        Assert.Equal($"Ability 1\n{expected}", frontendCard.GetProperty("atomicReference").GetString());

        var game = Create(203901);
        var abilities = Assert.IsAssignableFrom<IEnumerable<L12AbilityView>>(
            Invoke(game, "GetAbilities", "ST02-M1"));
        Assert.Equal(expected, Assert.Single(abilities, ability => ability.Id == "horusRevive").Label);

        Assert.True(L12StructuredCardRules.TryGetStructuredAbilities("ST02-M1", out var structured));
        Assert.Equal(expected, Assert.Single(structured, ability => ability.Trigger == "active").Text);
    }

    private static string FindRepositoryFile(string[] pathParts,
        [System.Runtime.CompilerServices.CallerFilePath] string sourcePath = "")
    {
        for (var directory = new FileInfo(sourcePath).Directory; directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine([directory.FullName, .. pathParts]);
            if (File.Exists(candidate)) return candidate;
        }

        throw new FileNotFoundException($"无法从测试源码定位仓库文件：{Path.Combine(pathParts)}");
    }

    [Fact]
    public void LustDisasterAddsTroopsAndPrepaysAttackDiscard()
    {
        var game = Create(20401);
        var player = game.State.Players[0];
        var attacker = Card("ST01-01", "lust-attacker");
        player.Field[0][0] = attacker;
        game.State.ActiveDisaster = Card("ST-DS02", "lust-disaster");
        var cost = Card("ST01-03", "lust-cost");
        player.Hand.Add(cost);

        Invoke(game, "RecalculateContinuousTroops");
        Assert.Equal(attacker.BaseTroops + 1000, attacker.Troops);

        var start = game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master")));
        Assert.True(start.Accepted, start.Error);
        Assert.False(attacker.Tapped);
        Assert.Null(game.State.PendingDefense);
        Assert.Equal("hand-card", Prompt(game).Kind);

        Choose(game, cost.InstanceId);
        Assert.Contains(cost, player.Graveyard);
        Assert.True(attacker.Tapped);
        Assert.NotNull(game.State.PendingDefense);
        Assert.True(game.State.Events.FindIndex(entry => entry.Type == "cost" && entry.Text.Contains("色欲之罪"))
            < game.State.Events.FindIndex(entry => entry.Type == "attack"));
    }

    [Fact]
    public void LustDisasterDoesNotChargeAttackersWithoutDisasterLevel()
    {
        var game = Create(204011);
        var player = game.State.Players[0];
        var attacker = Card("ST01-08", "lust-level-zero-attacker");
        player.Field[0][0] = attacker;
        game.State.ActiveDisaster = Card("ST-DS02", "lust-level-zero-disaster");

        var result = game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master")));

        Assert.True(result.Accepted, result.Error);
        Assert.Empty(game.State.PendingPrompts);
        Assert.True(attacker.Tapped);
        Assert.NotNull(game.State.PendingDefense);
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "cost" && entry.Text.Contains("色欲之罪"));
    }

    [Fact]
    public void ChangeAndTombDefenderUseAuthoritativeResourceAndMovementEvents()
    {
        var changeGame = Create(20402);
        var changePlayer = changeGame.State.Players[0];
        SetMaster(changePlayer, "ST01-M1");
        changePlayer.MoraleDeck.Add(new L12MoraleCard { CardId = "S01-01C1", InstanceId = "change-added" });
        Invoke(changeGame, "RegisterReturnedMorale", changePlayer, 1);
        Invoke(changeGame, "FlushStarterResourceTriggerBatches");
        var ordering = Prompt(changeGame);
        Assert.Equal("trigger-batch-order", ordering.Continuation);
        Assert.True(changeGame.Handle(ordering.PlayerIndex, new L12Command("resolvePrompt",
            PromptId: ordering.PromptId, CardInstanceIds: ordering.ValidChoices.ToList())).Accepted);
        while (changeGame.State.PendingActivations.Count > 0)
        {
            var declaration = changeGame.State.PendingActivations.Single();
            Choose(changeGame, declaration.SourceCardId == "ST01-M1" ? "mode:use" : "mode:none");
        }
        PassResponses(changeGame);
        var added = Assert.Single(changePlayer.Morale);
        Assert.True(added.Tapped);

        var moveGame = Create(20403);
        var movedPlayer = moveGame.State.Players[0];
        var watcher = moveGame.State.Players[1];
        var moved = Card("ST01-01", "moved-front");
        var defender = Card("ST02-07", "tomb-defender");
        movedPlayer.Field[0][0] = moved;
        watcher.Field[0][0] = defender;
        Invoke(moveGame, "RecordLegionMovement", 0, moved, 1, 0);
        Assert.Equal(1, Prompt(moveGame).PlayerIndex);
        Choose(moveGame, "mode:use");
        PassResponses(moveGame);
        Assert.Equal(moved.BaseTroops - 3000, moved.Troops);
    }

    [Fact]
    public void RemainingTacticsUseDeclaredTargetsAndPersistentStatuses()
    {
        var reviveGame = Create(20404);
        var revivePlayer = reviveGame.State.Players[0];
        revivePlayer.TemporaryMorale = 20;
        var revive = Card("ST02-10", "desert-burial");
        var guard = Card("S01-0212", "revived-guard");
        revivePlayer.Hand.Add(revive);
        revivePlayer.Graveyard.Add(guard);
        Assert.True(reviveGame.Handle(0, new L12Command("playCard", revive.InstanceId)).Accepted);
        Choose(reviveGame, guard.InstanceId);
        Choose(reviveGame, "0:0");
        PassResponses(reviveGame);
        Assert.Same(guard, revivePlayer.Field[0][0]);
        Assert.False(guard.Tapped);
        Assert.Equal(reviveGame.State.TurnSerial, guard.DiscardAtEndOfTurnUntilTurn);
        Invoke(reviveGame, "ResolveS2DelayedEndTurnCards", 0);
        Assert.Contains(guard, revivePlayer.Graveyard);

        var bloodGame = Create(20405);
        var bloodPlayer = bloodGame.State.Players[0];
        bloodPlayer.TemporaryMorale = 20;
        var bloodline = Card("ST03-10", "bloodline");
        var asgard = Card("ST03-01", "blood-target");
        bloodPlayer.Hand.Add(bloodline);
        bloodPlayer.Field[0][0] = asgard;
        bloodPlayer.Graveyard.Add(Card("ST03-08", "triple-asgard"));
        Assert.True(bloodGame.Handle(0, new L12Command("playCard", bloodline.InstanceId)).Accepted);
        Choose(bloodGame, asgard.InstanceId);
        PassResponses(bloodGame);
        Assert.Equal(asgard.BaseTroops + 3000, asgard.Troops);
        Assert.Equal(2, bloodGame.State.Events.Count(entry =>
            (entry.Type is "stack-push" or "stack-deferred")
            && entry.Cards.Any(card => card.InstanceId == bloodline.InstanceId)));

        var fireGame = Create(20406);
        var firePlayer = fireGame.State.Players[0];
        firePlayer.TemporaryMorale = 20;
        var fire = Card("ST04-10", "invasion-fire");
        var uesugi = Card("S01-0403", "uesugi");
        var takeda = Card("S02-0401", "takeda");
        var host = Card("ST04-03", "fire-host");
        Assert.Equal("上杉谦信", uesugi.Name);
        Assert.Equal("武田信玄", takeda.Name);
        firePlayer.Hand.Add(fire);
        firePlayer.Field[0][0] = uesugi;
        firePlayer.Field[0][1] = host;
        Assert.Equal(0, L12StructuredCardRules.HandPlayCostModifier(firePlayer, fire));
        firePlayer.Field[0][0] = takeda;
        Assert.Equal(-1, L12StructuredCardRules.HandPlayCostModifier(firePlayer, fire));
        firePlayer.Field[0][0] = null;
        Assert.Equal(0, L12StructuredCardRules.HandPlayCostModifier(firePlayer, fire));
        firePlayer.Field[0][0] = takeda;
        Assert.True(fireGame.Handle(0, new L12Command("playCard", fire.InstanceId)).Accepted);
        Choose(fireGame, host.InstanceId);
        PassResponses(fireGame);
        Assert.Contains(fire, host.AttachedCards);

        var snapshot = JsonSerializer.SerializeToElement(fireGame.SnapshotFor(0),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var hostView = snapshot.GetProperty("players")[0].GetProperty("field")[0]
            .EnumerateArray().Single(card => card.ValueKind != JsonValueKind.Null
                && card.GetProperty("instanceId").GetString() == host.InstanceId);
        Assert.Equal("强攻", Assert.Single(hostView.GetProperty("activeKeywords").EnumerateArray())
            .GetString());
        Assert.Contains(hostView.GetProperty("attachedCards").EnumerateArray(),
            card => card.GetProperty("cardId").GetString() == "ST04-10");

        var giftGame = Create(20407);
        var giftPlayer = giftGame.State.Players[0];
        giftPlayer.TemporaryMorale = 20;
        var gift = Card("ST05-10", "hunter-gift");
        var olympus = Card("ST05-01", "gift-target");
        giftPlayer.Hand.Add(gift);
        giftPlayer.Field[0][0] = olympus;
        Assert.True(giftGame.Handle(0, new L12Command("playCard", gift.InstanceId)).Accepted);
        Choose(giftGame, "mode:shock");
        Choose(giftGame, olympus.InstanceId);
        PassResponses(giftGame);
        Assert.Equal(2000, olympus.ShockDamageBonus);
        Assert.Equal(giftGame.State.TurnSerial, olympus.ShockDamageBonusUntilTurn);
    }

    [Fact]
    public void KaiWaivesPrintedMasterMoraleButHorusStillPrepaysFieldCosts()
    {
        var game = Create(20408);
        var player = game.State.Players[0];
        SetMaster(player, "ST02-M1");
        var kai = Card("ST04-04", "kai");
        player.Field[0][0] = kai;
        Queue(game, 0, kai, "enter");
        PassResponses(game);
        Assert.Equal(game.State.TurnSerial, player.MasterMoraleWaiverUntilTurn);

        var firstCost = Card("ST01-01", "horus-cost-1");
        var secondCost = Card("ST01-02", "horus-cost-2");
        var revive = Card("ST02-07", "horus-revive");
        player.Field[0][1] = firstCost;
        player.Field[0][2] = secondCost;
        player.Graveyard.Add(revive);

        var start = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "horusRevive"));
        Assert.True(start.Accepted, start.Error);
        Choose(game, "mode:morale-legions");
        ChooseMany(game, firstCost.InstanceId, secondCost.InstanceId);
        Choose(game, revive.InstanceId);
        Choose(game, "0:1");
        PassResponses(game);

        Assert.Empty(player.Morale);
        Assert.True(player.Graveyard.Contains(firstCost),
            $"grave={string.Join(',', player.Graveyard.Select(card => card.InstanceId))}; resolving={string.Join(',', player.Resolving.Select(card => card.InstanceId))}");
        Assert.True(player.Graveyard.Contains(secondCost),
            $"grave={string.Join(',', player.Graveyard.Select(card => card.InstanceId))}; resolving={string.Join(',', player.Resolving.Select(card => card.InstanceId))}");
        Assert.True(ReferenceEquals(revive, player.Field[0][1]),
            string.Join(" | ", game.State.Events.Select(entry => $"{entry.Type}:{entry.Text}"))
            + $"; prompts={string.Join(',', game.State.PendingPrompts.Select(prompt => $"{prompt.Kind}:{prompt.Text}"))}");
        Assert.True(revive.Tapped, string.Join(" | ", game.State.Events.Select(entry => $"{entry.Type}:{entry.Text}")));

        var triggerGame = Create(20423);
        var triggerPlayer = triggerGame.State.Players[0];
        SetMaster(triggerPlayer, "ST04-M1");
        var triggerKai = Card("ST04-04", "trigger-kai");
        var triggerAttacker = Card("ST04-03", "waived-kagutsuchi-attacker");
        triggerPlayer.Field[0][0] = triggerKai;
        triggerPlayer.Field[0][1] = triggerAttacker;
        Queue(triggerGame, 0, triggerKai, "enter");
        PassResponses(triggerGame);
        Assert.True(triggerGame.Handle(0, new L12Command("attack", triggerAttacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        Choose(triggerGame, "mode:morale");
        PassResponses(triggerGame);
        Assert.Empty(triggerPlayer.Morale);
        Assert.Equal(triggerAttacker.BaseTroops + 2000, triggerAttacker.Troops);
    }

    [Fact]
    public void HorusResolutionCancellationReleasesEveryReservedCostAndCanTargetPaidLegion()
    {
        var game = Create(20424);
        var player = game.State.Players[0];
        SetMaster(player, "ST02-M1");
        var morale = new L12MoraleCard { CardId = "S01-01C1", InstanceId = "horus-morale" };
        var prospectiveRevive = Card("ST02-07", "horus-prospective-revive");
        var secondCost = Card("ST01-02", "horus-cancel-cost-2");
        player.Morale.Add(morale);
        player.Field[0][0] = prospectiveRevive;
        player.Field[0][1] = secondCost;

        var start = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "horusRevive"));
        Assert.True(start.Accepted, start.Error);
        Choose(game, "mode:morale-legions");
        var payment = Prompt(game);
        Assert.Equal("board-target", payment.Data.GetValueOrDefault("choiceMode"));
        Assert.False(morale.Tapped);
        ChooseMany(game, prospectiveRevive.InstanceId, secondCost.InstanceId);

        var resolution = Prompt(game);
        Assert.Contains(prospectiveRevive.InstanceId, resolution.ValidChoices);
        Assert.Contains("skip", resolution.ValidChoices);
        Choose(game, "skip");

        Assert.False(morale.Tapped);
        Assert.Same(prospectiveRevive, player.Field[0][0]);
        Assert.Same(secondCost, player.Field[0][1]);
        Assert.Empty(player.Graveyard);
        Assert.Empty(player.UsedAbilities);
        Assert.Empty(game.State.PendingActivations);
        Assert.Contains(game.State.Events, entry => entry.Type == "ability-cancelled"
            && entry.Text.Contains("费用已全部释放", StringComparison.Ordinal));
    }

    [Fact]
    public void HorusEquivalentOrdinaryMoralePaymentIsDeterministicWithoutAResourcePrompt()
    {
        var game = Create(20425);
        var player = game.State.Players[0];
        SetMaster(player, "ST02-M1");
        var untouched = new L12MoraleCard { CardId = "S01-01C1", InstanceId = "horus-morale-untouched" };
        var chosen = new L12MoraleCard { CardId = "S01-01C1", InstanceId = "horus-morale-chosen" };
        var revive = Card("ST02-07", "horus-paid-and-revived");
        var secondCost = Card("ST01-02", "horus-multi-cost-2");
        player.Morale.AddRange([untouched, chosen]);
        player.Field[0][0] = revive;
        player.Field[0][1] = secondCost;

        var start = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "horusRevive"));
        Assert.True(start.Accepted, start.Error);
        Choose(game, "mode:morale-legions");
        var fieldCost = Prompt(game);
        Assert.Equal("board-target", fieldCost.Data.GetValueOrDefault("choiceMode"));
        ChooseMany(game, revive.InstanceId, secondCost.InstanceId);
        Choose(game, revive.InstanceId);
        Choose(game, "0:0");

        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "resource-payment");
        PassResponses(game);
        Assert.True(untouched.Tapped);
        Assert.False(chosen.Tapped, string.Join(" | ", game.State.Events.Select(entry => $"{entry.Type}:{entry.Text}"))
            + $"; prompts={string.Join(',', game.State.PendingPrompts.Select(prompt => $"{prompt.Kind}:{prompt.Text}"))}");
        Assert.Same(revive, player.Field[0][0]);
        Assert.True(revive.Tapped, string.Join(" | ", game.State.Events.Select(entry => $"{entry.Type}:{entry.Text}")));
        Assert.Contains(secondCost, player.Graveyard);
    }

    [Fact]
    public void HorusCanExplicitlyChooseTemporaryMoraleAndPreserveOrdinaryMorale()
    {
        var game = Create(204252);
        var player = game.State.Players[0];
        SetMaster(player, "ST02-M1");
        var ordinary = new L12MoraleCard { CardId = "S01-01C1", InstanceId = "horus-ordinary-preserved" };
        var revive = Card("ST02-07", "horus-temporary-paid-and-revived");
        var secondCost = Card("ST01-02", "horus-temporary-cost-2");
        player.Morale.Add(ordinary);
        player.TemporaryMorale = 1;
        player.Field[0][0] = revive;
        player.Field[0][1] = secondCost;

        var start = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "horusRevive"));

        Assert.True(start.Accepted, start.Error);
        Choose(game, "mode:morale-legions");
        var payment = Prompt(game);
        Assert.Contains("temporary-morale:1", payment.ValidChoices);
        Assert.Contains(ordinary.InstanceId, payment.ValidChoices);
        Choose(game, "temporary-morale:1");
        ChooseMany(game, revive.InstanceId, secondCost.InstanceId);
        Choose(game, revive.InstanceId);
        Choose(game, "0:0");
        PassResponses(game);

        Assert.Equal(0, player.TemporaryMorale);
        Assert.False(ordinary.Tapped);
        Assert.Same(revive, player.Field[0][0]);
        Assert.True(revive.Tapped);
        Assert.Contains(secondCost, player.Graveyard);
    }

    [Fact]
    public void HorusCanDiscardTwoRestedTombGuardsWithoutMoraleAndUseTheSharedOnceLimit()
    {
        var game = Create(204253);
        var player = game.State.Players[0];
        SetMaster(player, "ST02-M1");
        var firstGuard = Card("S01-0212", "horus-tomb-cost-1");
        var secondGuard = Card("S01-0212", "horus-tomb-cost-2");
        firstGuard.Tapped = true;
        secondGuard.Tapped = true;
        player.Field[0][0] = firstGuard;
        player.Field[0][1] = secondGuard;

        var abilities = Assert.IsType<List<L12AbilityView>>(
            Invoke(game, "BuildAbilityViews", player, "ST02-M1", "master-0"));
        Assert.True(Assert.Single(abilities, ability => ability.Id == "horusRevive").Enabled);

        var start = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "horusRevive"));
        Assert.True(start.Accepted, start.Error);
        var mode = Prompt(game);
        Assert.Contains("mode:tomb-guards", mode.ValidChoices);
        Assert.DoesNotContain("mode:morale-legions", mode.ValidChoices);
        Choose(game, "mode:tomb-guards");
        ChooseMany(game, firstGuard.InstanceId, secondGuard.InstanceId);
        Assert.Equal("pending", Prompt(game).Presentation!.PaymentStatus);
        Assert.Contains("〈陵墓守卫〉", Prompt(game).Presentation!.PaymentSummary);
        Assert.DoesNotContain("弃置我方战场2张军团", Prompt(game).Presentation!.PaymentSummary);
        Choose(game, firstGuard.InstanceId);
        Choose(game, "0:0");
        PassResponses(game);

        Assert.Empty(player.Morale);
        Assert.Same(firstGuard, player.Field[0][0]);
        Assert.True(firstGuard.Tapped);
        Assert.Contains(secondGuard, player.Graveyard);
        Assert.Contains("active:master-0:horusRevive", player.UsedAbilities);

        var repeated = game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "horusRevive"));
        Assert.False(repeated.Accepted);
        Assert.Contains("已经发动", repeated.Error);
    }

    [Fact]
    public void HorusTombGuardCostCancellationAndDuplicateModeSubmissionDoNotPayCosts()
    {
        var game = Create(204254);
        var player = game.State.Players[0];
        SetMaster(player, "ST02-M1");
        var firstGuard = Card("S01-0212", "horus-tomb-cancel-1");
        var secondGuard = Card("S01-0212", "horus-tomb-cancel-2");
        firstGuard.Tapped = true;
        secondGuard.Tapped = true;
        player.Field[0][0] = firstGuard;
        player.Field[0][1] = secondGuard;

        var start = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "horusRevive"));
        Assert.True(start.Accepted, start.Error);
        var mode = Prompt(game);
        var selectMode = game.Handle(0,
            new L12Command("resolvePrompt", PromptId: mode.PromptId, Choice: "mode:tomb-guards"));
        Assert.True(selectMode.Accepted, selectMode.Error);
        var costPrompt = Prompt(game);

        var duplicate = game.Handle(0,
            new L12Command("resolvePrompt", PromptId: mode.PromptId, Choice: "mode:tomb-guards"));
        Assert.False(duplicate.Accepted);
        Assert.Same(costPrompt, Prompt(game));

        ChooseMany(game, firstGuard.InstanceId, secondGuard.InstanceId);
        var target = Prompt(game);
        Assert.Contains(firstGuard.InstanceId, target.ValidChoices);
        Assert.Contains(secondGuard.InstanceId, target.ValidChoices);
        Assert.Contains("skip", target.ValidChoices);
        Choose(game, "skip");

        Assert.Same(firstGuard, player.Field[0][0]);
        Assert.Same(secondGuard, player.Field[0][1]);
        Assert.Empty(player.Graveyard);
        Assert.Empty(player.UsedAbilities);
        Assert.Empty(game.State.PendingActivations);
    }

    [Fact]
    public void HorusMoraleModeCanRestAndThenDiscardTheSameTombGuardResource()
    {
        var game = Create(204255);
        var player = game.State.Players[0];
        SetMaster(player, "ST02-M1");
        var guard = Card("S01-0212", "horus-shared-tomb-resource");
        var secondCost = Card("ST01-02", "horus-shared-tomb-second-cost");
        player.Field[0][0] = guard;
        player.Field[0][1] = secondCost;

        var start = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "horusRevive"));
        Assert.True(start.Accepted, start.Error);
        var mode = Prompt(game);
        Assert.DoesNotContain("mode:tomb-guards", mode.ValidChoices);
        Assert.Contains("mode:morale-legions", mode.ValidChoices);
        Choose(game, "mode:morale-legions");

        var fieldCost = Prompt(game);
        Assert.Equal("board-target", fieldCost.Data.GetValueOrDefault("choiceMode"));
        Assert.Contains(guard.InstanceId, fieldCost.ValidChoices);
        ChooseMany(game, guard.InstanceId, secondCost.InstanceId);
        Assert.Equal("pending", Prompt(game).Presentation!.PaymentStatus);
        Assert.Contains("弃置我方战场2张军团", Prompt(game).Presentation!.PaymentSummary);
        Choose(game, guard.InstanceId);
        Choose(game, "0:0");
        PassResponses(game);

        Assert.Same(guard, player.Field[0][0]);
        Assert.True(guard.Tapped);
        Assert.Contains(secondCost, player.Graveyard);
        Assert.Contains(game.State.Events, entry => entry.Type == "cost"
            && entry.Text.Contains("消耗1士气并弃置2张我方军团", StringComparison.Ordinal));
    }

    [Fact]
    public void FaithZealotCopiesHorusWithoutMoraleFieldCostsOrNormalOnceUsage()
    {
        var game = Create(204251);
        var player = game.State.Players[0];
        SetMaster(player, "ST02-M1");
        var revive = Card("ST02-07", "faith-horus-revive");
        player.Graveyard.Add(revive);
        game.State.FreeMasterActivation = new L12FreeMasterActivation
        {
            Controller = 0,
            Ability = "horusRevive",
            SourceInstanceId = "faith-source",
        };

        var start = game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "horusRevive"));
        Assert.True(start.Accepted, start.Error);
        var target = Prompt(game);
        Assert.Equal("grave-card", target.Kind);
        Assert.Contains(revive.InstanceId, target.ValidChoices);
        Choose(game, revive.InstanceId);
        Choose(game, "0:0");
        PassResponses(game);

        Assert.Same(revive, player.Field[0][0]);
        Assert.True(revive.Tapped);
        Assert.Empty(player.Morale);
        Assert.DoesNotContain(player.UsedAbilities, key => key.Contains("horusRevive", StringComparison.Ordinal));
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("无视全部消耗", StringComparison.Ordinal));
    }

    [Fact]
    public void KojiroDelaysOpponentHandIdentityAndKondoReplacesLethalEffect()
    {
        var game = Create(20409);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var kojiro = Card("ST04-02", "kojiro");
        var secret = Card("ST01-03", "kojiro-secret");
        player.Field[0][0] = kojiro;
        opponent.Hand.Add(secret);

        var attack = game.Handle(0, new L12Command("attack", kojiro.InstanceId,
            Target: new L12AttackTarget("master")));
        Assert.True(attack.Accepted, attack.Error);
        PassResponses(game);
        var discardPrompt = Prompt(game);
        Assert.Equal(1, discardPrompt.PlayerIndex);
        Assert.True(discardPrompt.IsPrivate);
        Assert.DoesNotContain(secret.InstanceId, JsonSerializer.Serialize(game.SnapshotFor(0)),
            StringComparison.Ordinal);
        Choose(game, secret.InstanceId);
        Assert.Contains(secret, opponent.Graveyard);

        var replacement = Create(20410);
        replacement.State.ActivePlayer = 1;
        var owner = replacement.State.Players[0];
        var protectedCard = Card("ST04-03", "protected-gaotianyuan");
        var kondo = Card("ST04-05", "kondo");
        owner.Field[0][0] = protectedCard;
        owner.Field[0][1] = kondo;
        var removed = (bool)Invoke(replacement, "RemoveFromField", owner, protectedCard, true,
            "被效果击杀", true, L12FieldLeaveKind.Defeat, false, false)!;
        Assert.False(removed);
        protectedCard.Troops = 0; // 复现同一命令末尾的状态检查再次看到致死状态
        Choose(replacement, kondo.InstanceId);
        Assert.Same(protectedCard, owner.Field[0][0]);
        Assert.Null(owner.Field[0][1]);
        Assert.Contains(kondo, owner.Graveyard);
    }

    [Fact]
    public void KojiroDeathUsesPrintedTroopsAndMayKillTwoTargets()
    {
        var game = Create(20415);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var kojiro = Card("ST04-02", "kojiro-death");
        var first = Card("ST02-07", "kojiro-low-1");
        var second = Card("ST02-07", "kojiro-low-2");
        first.Troops = 5000;
        second.Troops = 4000;
        player.Graveyard.Add(kojiro);
        opponent.Field[0][0] = first;
        opponent.Field[0][1] = second;

        Queue(game, 0, kojiro, "death");
        ChooseMany(game, first.InstanceId, second.InstanceId);
        PassResponses(game);

        Assert.Null(opponent.Field[0][0]);
        Assert.Null(opponent.Field[0][1]);
        Assert.Contains(first, opponent.Graveyard);
        Assert.Contains(second, opponent.Graveyard);
    }

    [Fact]
    public void KagutsuchiPaysBeforeStackAndBuffsTheAttackingLegion()
    {
        var game = Create(20411);
        var player = game.State.Players[0];
        SetMaster(player, "ST04-M1");
        var attacker = Card("ST04-03", "kagutsuchi-attacker");
        player.Field[0][0] = attacker;
        GiveMorale(player, 2, "kagutsuchi");
        player.Hand.Add(Card("ST01-02", "kagutsuchi-discard"));

        var attack = game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master")));
        Assert.True(attack.Accepted, attack.Error);
        var choicePrompt = Prompt(game);
        Assert.Equal(["mode:morale", "mode:discard", "mode:none"], choicePrompt.ValidChoices);
        Assert.Equal("消耗1士气", choicePrompt.ChoiceLabels["mode:morale"]);
        Assert.Equal("弃置1张手牌", choicePrompt.ChoiceLabels["mode:discard"]);
        Assert.Equal("不发动", choicePrompt.ChoiceLabels["mode:none"]);
        Choose(game, "mode:morale");
        PassResponses(game);

        Assert.True(player.Morale[0].Tapped);
        Assert.False(player.Morale[1].Tapped);
        Assert.Equal(attacker.BaseTroops + 2000, attacker.Troops);
        Assert.True(game.State.Events.FindIndex(entry => entry.Type == "cost" && entry.Text.Contains("火之迦具土"))
            < game.State.Events.FindIndex(entry => entry.Type == "stack-push"
                && entry.Cards.Any(card => card.CardId == "ST04-M1")));

        var defenseGame = Create(20416);
        var defender = defenseGame.State.Players[1];
        SetMaster(defender, "ST04-M1");
        var attackingLegion = Card("ST01-01", "defense-timing-attacker");
        attackingLegion.Troops = 7000;
        var defendedLegion = Card("ST04-03", "defense-timing-target");
        var cooperativeSupport = Card("ST04-07", "defense-timing-cooperative-support");
        defenseGame.State.Players[0].Field[0][0] = attackingLegion;
        defender.Field[0][0] = defendedLegion;
        defender.Field[1][2] = cooperativeSupport;
        GiveMorale(defender, 2, "defense-kagutsuchi");
        var defenseAttack = defenseGame.Handle(0, new L12Command("attack", attackingLegion.InstanceId,
            Target: new L12AttackTarget("legion", defendedLegion.InstanceId)));
        Assert.True(defenseAttack.Accepted, defenseAttack.Error);
        Assert.Equal(1, Prompt(defenseGame).PlayerIndex);
        Choose(defenseGame, "mode:morale");
        PassResponses(defenseGame);
        Assert.True(defender.Morale[0].Tapped);
        Assert.False(defender.Morale[1].Tapped);
        Assert.Equal(L12CombatStage.DefenseChoice, defenseGame.State.PendingDefense?.Stage);
        var supportResult = defenseGame.Handle(1, new L12Command("resolveDefense",
            CardInstanceIds: [cooperativeSupport.InstanceId]));
        Assert.True(supportResult.Accepted, supportResult.Error);
        PassResponses(defenseGame);
        Assert.Equal(defendedLegion.BaseTroops + 2000, defendedLegion.Troops);
        Assert.Contains(cooperativeSupport, defender.Graveyard);
    }

    [Fact]
    public void KagutsuchiOnlyAutoPaysSemanticallyEquivalentOrdinaryResources()
    {
        var game = Create(204111);
        var player = game.State.Players[0];
        SetMaster(player, "ST04-M1");
        var attacker = Card("ST04-03", "kagutsuchi-semantic-attacker");
        player.Field[0][0] = attacker;
        player.Morale.Add(new L12MoraleCard
        {
            CardId = "S01-04C1", InstanceId = "kagutsuchi-semantic-first",
        });
        player.Morale.Add(new L12MoraleCard
        {
            CardId = "S01-04C1", InstanceId = "kagutsuchi-semantic-different-card",
            CannotUntapUntilRound = game.State.Round + 2,
        });

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        Choose(game, "mode:morale");

        var payment = Prompt(game);
        Assert.Equal("resource-payment", payment.Kind);
        Assert.Contains("kagutsuchi-semantic-first", payment.ValidChoices);
        Assert.Contains("kagutsuchi-semantic-different-card", payment.ValidChoices);
        Choose(game, "kagutsuchi-semantic-first");
        PassResponses(game);

        Assert.True(player.Morale[0].Tapped);
        Assert.False(player.Morale[1].Tapped);
        Assert.Equal(attacker.BaseTroops + 2000, attacker.Troops);
    }

    [Fact]
    public void KagutsuchiCrossStepPrideReservationKeepsBothPaymentsManual()
    {
        var game = Create(204112);
        var player = game.State.Players[0];
        SetMaster(player, "ST04-M1");
        var attacker = Card("ST04-03", "kagutsuchi-reserved-attacker");
        player.Field[0][0] = attacker;
        player.Morale.AddRange(Enumerable.Range(0, 3).Select(index => new L12MoraleCard
        {
            CardId = "S01-04C1", InstanceId = $"kagutsuchi-reserved-{index}",
        }));
        game.State.ActiveDisaster = Card("S02-DS06", "kagutsuchi-reserved-pride");

        Assert.True(game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master"))).Accepted);
        Choose(game, "mode:morale");
        var basePayment = Prompt(game);
        Assert.Equal("resource-payment", basePayment.Kind);
        Assert.Contains("kagutsuchi-reserved-0", basePayment.ValidChoices);
        Choose(game, "kagutsuchi-reserved-0");
        var surcharge = Prompt(game);
        Assert.Equal("resource-payment", surcharge.Kind);
        Assert.DoesNotContain("kagutsuchi-reserved-0", surcharge.ValidChoices);
        Assert.Contains("kagutsuchi-reserved-1", surcharge.ValidChoices);
        Assert.Contains("kagutsuchi-reserved-2", surcharge.ValidChoices);
        Choose(game, "kagutsuchi-reserved-1");
        PassResponses(game);

        Assert.True(player.Morale[0].Tapped);
        Assert.True(player.Morale[1].Tapped);
        Assert.False(player.Morale[2].Tapped);
        Assert.Equal(attacker.BaseTroops + 2000, attacker.Troops);
        Assert.Empty(game.State.PendingActivations);
    }

    [Fact]
    public void PrideSurchargeAlsoAppliesToTriggeredMasterEffectsBeforeTheyEnterTheStack()
    {
        var game = Create(204161);
        var player = game.State.Players[0];
        SetMaster(player, "ST04-M1");
        var attacker = Card("ST04-03", "pride-kagutsuchi-attacker");
        var discard = Card("ST01-02", "pride-kagutsuchi-discard");
        player.Field[0][0] = attacker;
        player.Hand.Add(discard);
        GiveMorale(player, 1, "pride-kagutsuchi");
        game.State.ActiveDisaster = Card("S02-DS06", "pride-trigger-disaster");

        var attack = game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master")));
        Assert.True(attack.Accepted, attack.Error);
        Choose(game, "mode:discard");
        Choose(game, discard.InstanceId);
        // 唯一合法士气沿用公共确定性费用规则自动支付，不额外制造一次选择。
        Assert.True(player.Morale[0].Tapped);
        Assert.Contains(game.State.Events, entry => entry.Type == "cost"
            && entry.Text.Contains("傲慢之罪", StringComparison.Ordinal));
        PassResponses(game);

        Assert.True(player.Morale[0].Tapped);
        Assert.Contains(discard, player.Graveyard);
        Assert.True(player.HandDiscardedByMasterThisTurn);
        Assert.Equal(attacker.BaseTroops + 2000, attacker.Troops);
        Assert.Contains(game.State.Events, entry => entry.Type == "cost"
            && entry.Text.Contains("傲慢之罪", StringComparison.Ordinal));
    }

    [Fact]
    public void GarethOnlyReadiesAfterAConfirmedKill()
    {
        var game = Create(204162);
        var player = game.State.Players[0];
        var gareth = Card("ST06-03", "gareth-confirmed-kill");
        gareth.Tapped = true;
        player.Field[0][0] = gareth;

        Invoke(game, "QueueOrPushTriggeredEffect", 0, gareth, "after-attack", "加雷斯击杀时效果", null,
            new Dictionary<string, string>
            {
                ["killed"] = "true",
                ["combatKillConfirmed"] = "true",
            });
        Choose(game, "mode:use");
        PassResponses(game);

        Assert.False(gareth.Tapped, string.Join(" | ", game.State.Events.Select(entry => $"{entry.Type}:{entry.Text}"))
            + $"; stack={string.Join(',', game.State.EffectStack.Select(item => $"{item.SourceName}:{item.Trigger}"))}"
            + $"; prompts={string.Join(',', game.State.PendingPrompts.Select(prompt => $"{prompt.Kind}:{prompt.Text}"))}");
        Assert.Equal(gareth.BaseTroops + 2000, gareth.Troops);

        var missedGame = Create(204163);
        var missed = Card("ST06-03", "gareth-without-kill");
        missed.Tapped = true;
        missedGame.State.Players[0].Field[0][0] = missed;
        Invoke(missedGame, "QueueOrPushTriggeredEffect", 0, missed, "after-attack", "加雷斯未击杀", null,
            new Dictionary<string, string> { ["killed"] = "false" });
        Assert.Empty(missedGame.State.PendingPrompts);
        Assert.True(missed.Tapped);
    }

    [Fact]
    public void StarterRemainingDeclaredObjectsAndRequiredSourcesFailAtSettlement()
    {
        var garethGame = Create(204164);
        var gareth = Card("ST06-03", "gareth-left-before-resolution");
        var garethItem = RemainingItem(gareth, "gareth-kill-ready");
        ResolveRemaining(garethGame, garethItem);
        AssertSettlementFailed(garethGame, garethItem);

        var nuadaGame = Create(204165);
        var nuada = Card("ST06-M1", "nuada-rune-source");
        var nuadaItem = RemainingItem(nuada, "nuada-rune-buff", ("buffTarget", "left-otherworld"));
        ResolveRemaining(nuadaGame, nuadaItem);
        AssertSettlementFailed(nuadaGame, nuadaItem);

        var bloodlineGame = Create(204166);
        var bloodline = Card("ST03-10", "bloodline-source");
        var baseItem = RemainingItem(bloodline, "legendary-bloodline-base", ("buffTarget", "left-asgard"));
        ResolveRemaining(bloodlineGame, baseItem);
        AssertSettlementFailed(bloodlineGame, baseItem);
        var graveItem = RemainingItem(bloodline, "legendary-bloodline-grave", ("buffTarget", "left-asgard"));
        ResolveRemaining(bloodlineGame, graveItem);
        AssertSettlementFailed(bloodlineGame, graveItem);

        var fireGame = Create(204167);
        var fire = Card("ST04-10", "invasion-fire-source");
        fireGame.State.Players[0].Resolving.Add(fire);
        var fireTargetItem = RemainingItem(fire, "invasion-fire", ("attachTarget", "left-gaotianyuan"));
        ResolveRemaining(fireGame, fireTargetItem);
        AssertSettlementFailed(fireGame, fireTargetItem);

        var sourceLostGame = Create(204168);
        var sourceLostFire = Card("ST04-10", "invasion-fire-left-resolution");
        var host = Card("ST04-03", "still-valid-fire-host");
        sourceLostGame.State.Players[0].Field[0][0] = host;
        var sourceLostItem = RemainingItem(sourceLostFire, "invasion-fire", ("attachTarget", host.InstanceId));
        ResolveRemaining(sourceLostGame, sourceLostItem);
        AssertSettlementFailed(sourceLostGame, sourceLostItem);

        var giftGame = Create(204169);
        var gift = Card("ST05-10", "hunter-gift-source");
        var giftItem = RemainingItem(gift, "hunter-gift", ("mode", "mode:shock"), ("shockTarget", "left-olympus"));
        ResolveRemaining(giftGame, giftItem);
        AssertSettlementFailed(giftGame, giftItem);

        var athenaGame = Create(204170);
        var athena = Card("ST05-M1", "athena-source");
        var moraleItem = RemainingItem(athena, "athena-morale-flip", ("flipTarget", "left-morale"));
        ResolveRemaining(athenaGame, moraleItem);
        AssertSettlementFailed(athenaGame, moraleItem);

        var athenaTargetGame = Create(204171);
        var athenaTarget = Card("ST05-01", "athena-no-longer-legion", cardType: "relic");
        athenaTargetGame.State.Players[0].Field[0][0] = athenaTarget;
        var buffItem = RemainingItem(athena, "athena-front-buff", ("buffTargets", athenaTarget.InstanceId));
        ResolveRemaining(athenaTargetGame, buffItem);
        AssertSettlementFailed(athenaTargetGame, buffItem);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AthenaDeclaredTargetsResolveActualSurvivorsAfterResponseAndRecovery(int surviving)
    {
        var game = Create(204172, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        SetMaster(player, "ST05-M1");
        var cost = Card("ST01-01", "athena-recovery-cost");
        var first = Card("ST05-02", "athena-recovery-first");
        var second = Card("ST05-02", "athena-recovery-second");
        var morale = new L12MoraleCard { CardId = "ST05-C1", InstanceId = "athena-recovery-morale" };
        player.Hand.Add(cost);
        player.Morale.Add(morale);
        player.Field[0][0] = first;
        player.Field[0][1] = second;
        Assert.True(game.Handle(0, new L12Command("activateAbility", "master-0", Ability: "athenaFrontBuff")).Accepted);
        Choose(game, cost.InstanceId);
        Choose(game, morale.InstanceId);
        ChooseMany(game, first.InstanceId, second.InstanceId);
        var response = Prompt(game);
        Assert.Equal("response", response.Kind);
        Assert.Contains(cost, player.Graveyard);
        if (surviving < 2) { player.Field[0][1] = null; player.Graveyard.Add(second); }
        if (surviving < 1) { player.Field[0][0] = null; player.Graveyard.Add(first); }
        game = L12GameEngine.RestoreCheckpoint(Catalog,
            game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,"),
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false);
        PassResponses(game);
        player = game.State.Players[0];
        Assert.Contains(player.Graveyard, c => c.InstanceId == cost.InstanceId);
        Assert.True(player.Morale.Single().IsGodPower);
        var results = game.State.Events.Where(e => e.Type == "effect-result"
            && e.Cards.Any(card => card.CardId == "ST05-M1")).ToArray();
        Assert.Equal(2, results.Length);
        Assert.Equal(2, results.Select(result => result.EffectSceneId)
            .Distinct(StringComparer.Ordinal).Count());
        Assert.All(results, result => Assert.False(string.IsNullOrWhiteSpace(result.EffectText)));
        var buffResult = Assert.Single(results, e =>
            e.EffectText?.Contains("对对方主宰造成的伤害+1", StringComparison.Ordinal) == true);
        Assert.Equal(surviving == 0 ? "failed" : "resolved", buffResult.EffectResultStatus);
        foreach (var target in player.Field[0].Where(c => c is not null))
        {
            Assert.Equal(target!.BaseTroops + 1000, target.Troops);
            Assert.Equal(1, target.MasterAttackDamageBonus);
        }
        if (surviving == 1) Assert.Contains(game.State.Events, e => e.Text.Contains("其余军团继续结算", StringComparison.Ordinal));
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.False(game.Handle(response.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: response.PromptId, Choice: "pass")).Accepted);
    }

    [Fact]
    [L12AbilityEvidence("ST05-M1:ability:active:b1f11ab05f68dda0",
        "normal", "target-invalidated", "duplicate-submit", "reconnect",
        "multi-target-applicability", "presentation-consumers")]
    public void AthenaLifecycleEvidenceCoversAllTargetSurvivalOutcomes()
    {
        AthenaDeclaredTargetsResolveActualSurvivorsAfterResponseAndRecovery(0);
        AthenaDeclaredTargetsResolveActualSurvivorsAfterResponseAndRecovery(1);
        AthenaDeclaredTargetsResolveActualSurvivorsAfterResponseAndRecovery(2);
    }

    [Fact]
    [L12AbilityEvidence("ST05-M1:ability:active:b1f11ab05f68dda0", "payment-cancel")]
    public void AthenaDiscardCostCanBeCancelledWithoutPayingOrUsingTheOncePerTurnAbility()
    {
        var game = Create(204176);
        var player = game.State.Players[0];
        SetMaster(player, "ST05-M1");
        var discard = Card("ST01-01", "athena-cancel-cost");
        player.Hand.Add(discard);
        player.Morale.Add(new L12MoraleCard
        {
            CardId = "ST05-C1", InstanceId = "athena-cancel-morale",
        });

        Assert.True(game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "athenaFrontBuff")).Accepted);
        var prompt = Prompt(game);
        Assert.Contains("skip", prompt.ValidChoices);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
            Choice: "skip")).Accepted);

        Assert.Contains(discard, player.Hand);
        Assert.DoesNotContain(discard, player.Graveyard);
        Assert.DoesNotContain(player.UsedAbilities,
            key => key.Contains("athenaFrontBuff", StringComparison.Ordinal));
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
    }

    [Fact]
    [L12AbilityEvidence("ST05-M1:ability:active:b1f11ab05f68dda0", "negated")]
    public void NegatingAthenaMoraleSegmentKeepsItsPaidCostButDoesNotBlockTheLaterBuffSegment()
    {
        var game = Create(204177, autoPassEmptyResponses: false);
        var player = game.State.Players[0];
        SetMaster(player, "ST05-M1");
        var discard = Card("ST01-01", "athena-negated-cost");
        var legion = Card("ST05-02", "athena-negated-buff-target");
        var morale = new L12MoraleCard
        {
            CardId = "ST05-C1", InstanceId = "athena-negated-morale",
        };
        player.Hand.Add(discard);
        player.Morale.Add(morale);
        player.Field[0][0] = legion;

        Assert.True(game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "athenaFrontBuff")).Accepted);
        Choose(game, discard.InstanceId);
        Choose(game, morale.InstanceId);
        ChooseMany(game, legion.InstanceId);
        Assert.Equal("response", Prompt(game).Kind);
        Assert.Single(game.State.EffectStack).Negated = true;
        PassResponses(game);

        Assert.Contains(discard, player.Graveyard);
        Assert.False(morale.IsGodPower);
        Assert.Equal(legion.BaseTroops + 1000, legion.Troops);
        Assert.Equal(1, legion.MasterAttackDamageBonus);
        var results = game.State.Events.Where(entry => entry.Type == "effect-result"
            && entry.Cards.Any(card => card.CardId == "ST05-M1")).ToArray();
        Assert.Contains(results, result => result.EffectResultStatus == "negated"
            && result.EffectText?.Contains("翻转", StringComparison.Ordinal) == true);
        Assert.Contains(results, result => result.EffectResultStatus == "resolved"
            && result.EffectText?.Contains("兵力+1000", StringComparison.Ordinal) == true);
    }

    [Fact]
    [L12AbilityEvidence("ST05-M1:ability:active:b1f11ab05f68dda0",
        "candidate-generation", "black-lotus-excluded", "single-candidate-choice")]
    public void AthenaFlipTargetUsesTheGodPowerIdentityInsteadOfEveryMoraleZoneResource()
    {
        var game = Create(204174);
        var player = game.State.Players[0];
        SetMaster(player, "ST05-M1");
        var discard = Card("ST01-01", "athena-identity-cost");
        var target = new L12MoraleCard { CardId = "ST05-C1", InstanceId = "athena-identity-target" };
        var lotus = new L12MoraleCard { CardId = "S02-0010", InstanceId = "athena-identity-black-lotus" };
        player.Hand.Add(discard);
        player.Morale.AddRange([lotus, target]);

        Assert.True(game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "athenaFrontBuff")).Accepted);
        Choose(game, discard.InstanceId);
        var prompt = Prompt(game);

        Assert.Equal([target.InstanceId], prompt.ValidChoices.Where(id => id != "skip"));
        Assert.DoesNotContain(lotus.InstanceId, prompt.ValidChoices);
    }

    [Fact]
    [L12AbilityEvidence("ST05-M1:ability:active:b1f11ab05f68dda0",
        "no-target", "no-payment-before-choice", "black-lotus-excluded")]
    public void AthenaCannotStartWithOnlyBlackLotusAndDoesNotPayTheDiscardCost()
    {
        var game = Create(204175);
        var player = game.State.Players[0];
        SetMaster(player, "ST05-M1");
        var discard = Card("ST01-01", "athena-no-target-cost");
        var lotus = new L12MoraleCard { CardId = "S02-0010", InstanceId = "athena-only-black-lotus" };
        player.Hand.Add(discard);
        player.Morale.Add(lotus);

        var result = game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "athenaFrontBuff"));

        Assert.False(result.Accepted);
        Assert.Contains(discard, player.Hand);
        Assert.DoesNotContain(discard, player.Graveyard);
        Assert.Empty(game.State.PendingPrompts);
        Assert.DoesNotContain(player.UsedAbilities,
            key => key.Contains("athenaFrontBuff", StringComparison.Ordinal));
    }

    [Fact]
    public void AthenaWithoutDeclaredTargetsSkipsInsteadOfFailing()
    {
        var game = Create(204173);
        var item = RemainingItem(Card("ST05-M1", "athena-empty"), "athena-front-buff");
        ResolveRemaining(game, item);
        Assert.Equal("skipped", item.Data["effectResultStatus"]);
        Assert.Contains(game.State.Events, e => e.Type == "effect-noop");
        Assert.DoesNotContain(game.State.Events, e => e.Type == "effect-failed");
        Assert.Empty(game.State.PendingPrompts);
    }

    [Fact]
    public void StrongAttackFromSelfTemporaryAndEveryAttachmentSourceAddsOnlyOneMasterDamage()
    {
        var game = Create(204061);
        var player = game.State.Players[0];
        var attacker = Card("ST01-01", "multi-source-strong-attacker");
        attacker.AttachedCards.Add(Card("ST04-10", "attached-invasion-fire"));
        attacker.AttachedCards.Add(Card("S02-06S2", "attached-kings-sword"));
        player.Field[0][0] = attacker;

        var attack = game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master")));
        Assert.True(attack.Accepted, attack.Error);
        Assert.Equal(2, game.State.PendingDefense?.MasterDamage);

        Invoke(game, "GrantStrongAttack", attacker);
        Assert.True(attacker.HasStrongAttack);
        Assert.Equal(2, game.State.PendingDefense?.MasterDamage);
    }

    [Fact]
    public void RemainingMasterActivesPayCostsAndApplyTheirDeclaredResults()
    {
        var sifGame = Create(20417);
        var sifPlayer = sifGame.State.Players[0];
        SetMaster(sifPlayer, "ST03-M1");
        var oldTop = Card("ST01-01", "sif-old-top");
        var first = Card("ST03-01", "sif-first");
        var second = Card("ST03-02", "sif-second");
        var third = Card("ST03-03", "sif-third");
        sifPlayer.Library.Add(oldTop);
        sifPlayer.Graveyard.AddRange([first, second, third]);
        Assert.True(sifGame.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "sifCycle")).Accepted);
        ChooseMany(sifGame, third.InstanceId, first.InstanceId, second.InstanceId);
        PassResponses(sifGame);
        Assert.Contains(oldTop, sifPlayer.Hand);
        Assert.Equal([third.InstanceId, first.InstanceId, second.InstanceId],
            sifPlayer.Library.Select(card => card.InstanceId));

        var athenaGame = Create(20418);
        var athenaPlayer = athenaGame.State.Players[0];
        SetMaster(athenaPlayer, "ST05-M1");
        var discard = Card("ST01-01", "athena-discard");
        var olympusOne = Card("ST05-02", "athena-one");
        var olympusTwo = Card("ST05-03", "athena-two");
        var morale = new L12MoraleCard { CardId = "ST05-C1", InstanceId = "athena-morale" };
        athenaPlayer.Hand.Add(discard);
        athenaPlayer.Morale.Add(morale);
        athenaPlayer.Field[0][0] = olympusOne;
        athenaPlayer.Field[0][1] = olympusTwo;
        Assert.True(athenaGame.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "athenaFrontBuff")).Accepted);
        Choose(athenaGame, discard.InstanceId);
        Choose(athenaGame, morale.InstanceId);
        ChooseMany(athenaGame, olympusOne.InstanceId, olympusTwo.InstanceId);
        PassResponses(athenaGame);
        Assert.Contains(discard, athenaPlayer.Graveyard);
        Assert.True(morale.IsGodPower);
        Assert.Equal(olympusOne.BaseTroops + 1000, olympusOne.Troops);
        Assert.Equal(1, olympusOne.MasterAttackDamageBonus);
        Assert.Equal(olympusTwo.BaseTroops + 1000, olympusTwo.Troops);
        Assert.Equal(2, athenaGame.State.Events.Count(entry =>
            (entry.Type is "stack-push" or "stack-deferred")
            && entry.Cards.Any(card => card.CardId == "ST05-M1")));

        var nuadaGame = Create(20419);
        var nuadaPlayer = nuadaGame.State.Players[0];
        SetMaster(nuadaPlayer, "ST06-M1");
        nuadaPlayer.SpecialZones.Runes = 2;
        var nuadaTrial = Card("ST06-S1", "nuada-trial");
        nuadaPlayer.SpecialZones.Trials.Add(nuadaTrial);
        var restedOne = new L12MoraleCard { CardId = "ST06-C1", InstanceId = "nuada-rested-1", Tapped = true };
        var restedTwo = new L12MoraleCard { CardId = "ST06-C1", InstanceId = "nuada-rested-2", Tapped = true };
        nuadaPlayer.Morale.AddRange([restedOne, restedTwo]);
        Assert.True(nuadaGame.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "nuadaReadyMorale")).Accepted);
        ChooseMany(nuadaGame, restedOne.InstanceId, restedTwo.InstanceId);
        PassResponses(nuadaGame);
        DeclinePendingOptionalTriggers(nuadaGame);
        Assert.Equal(0, nuadaPlayer.SpecialZones.Runes);
        Assert.False(restedOne.Tapped);
        Assert.False(restedTwo.Tapped);
        Assert.Equal(2, nuadaTrial.TrialProgress);

        var skyGame = Create(20420);
        var skyPlayer = skyGame.State.Players[0];
        var sky = Card("ST06-S1", "sky-active");
        sky.TrialCompleted = true;
        skyPlayer.SpecialZones.Trials.Add(sky);
        Assert.True(skyGame.Handle(0,
            new L12Command("activateAbility", sky.InstanceId, Ability: "skyCityDiscount")).Accepted);
        PassResponses(skyGame);
        Assert.Equal(1, skyPlayer.NextOtherworldLegionEntryDiscount);
        var otherworld = Card("ST06-02", "sky-discounted-legion");
        skyPlayer.Hand.Add(otherworld);
        Assert.Equal(Math.Max(0, otherworld.Cost - 1),
            (int)Invoke(skyGame, "GetPlayCost", 0, otherworld, false, 0, 0)!);
    }

    [Fact]
    public void AeneasSearchRejectsMoreLegionsThanRemainingSlots()
    {
        var game = Create(20413, version: 2);
        var player = game.State.Players[0];
        player.Field[0][0] = Card("S02-0512", "foundation");
        for (var i = 1; i < 5; i++)
            player.Field[i / 3][i % 3] = Card("ST01-01", $"field-{i}");
        player.Hand.Add(Card("ST05-01", "promotion"));
        for (var i = 0; i < 2; i++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"power-{i}", CardId = "S02-05C1A", IsGodPower = true, Tapped = false,
            });
        player.Library.AddRange([Card("ST05-03", "r1"), Card("ST05-03", "r2"), Card("ST01-01", "other")]);
        var play = game.Handle(0, new L12Command("playCard", "promotion"));
        Assert.True(play.Accepted, play.Error);
        Choose(game, "foundation");
        Choose(game, "mode:use");
        PassResponses(game);
        var search = Prompt(game);
        var hash = game.ComputeStateHash();
        var excess = game.Handle(0, new L12Command("resolvePrompt", PromptId: search.PromptId,
            CardInstanceIds: ["r1", "r2"]));
        Assert.False(excess.Accepted);
        Assert.Equal(1, search.MaxChoose);
        Assert.Equal(hash, game.ComputeStateHash());
        ChooseMany(game, "r2");
        Choose(game, "1:2");
        Assert.Equal("r2", player.Field[1][2]?.InstanceId);
        Assert.Contains(player.Library, card => card.InstanceId == "r1");
        Assert.Contains(game.State.Events, e => e.Text.Contains("埃涅阿斯晋升登场检索结算"));
    }

    [Fact]
    public void AeneasKeepsLibraryIdentityPrivateUntilResolutionAndThenShuffles()
    {
        var game = Create(20412);
        var player = game.State.Players[0];
        var aeneas = Card("ST05-01", "aeneas");
        var ranged = Card("ST05-03", "secret-ranged");
        var ordinary = Card("ST01-01", "secret-ordinary");
        var frontOnlyMelee = Card("S02-0517", "secret-front-only-melee");
        var conditionalArcher = Card("S02-0507", "secret-conditional-archer");
        player.Field[0][0] = aeneas;
        player.Library.AddRange([ranged, ordinary, frontOnlyMelee, conditionalArcher]);

        Queue(game, 0, aeneas, "promotion-enter");
        var declaration = Prompt(game);
        Assert.DoesNotContain(ranged.InstanceId, declaration.ValidChoices);
        Choose(game, "mode:use");
        PassResponses(game);
        var search = Prompt(game);
        Assert.True(search.IsPrivate);
        Assert.Contains(ranged.InstanceId, search.ValidChoices);
        Assert.DoesNotContain(frontOnlyMelee.InstanceId, search.ValidChoices);
        Assert.DoesNotContain(conditionalArcher.InstanceId, search.ValidChoices);
        Assert.DoesNotContain(ranged.InstanceId, JsonSerializer.Serialize(game.SnapshotFor(1)),
            StringComparison.Ordinal);
        ChooseMany(game, ranged.InstanceId);
        Choose(game, "0:1");

        Assert.Same(ranged, player.Field[0][1]);
        Assert.DoesNotContain(ranged, player.Library);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("埃涅阿斯晋升登场检索结算"));
        Assert.Equal(2, game.State.Events.Count(entry =>
            (entry.Type is "stack-push" or "stack-deferred")
            && entry.Cards.Any(card => card.InstanceId == aeneas.InstanceId)));
    }

    [Fact]
    public void NuadaMayPayForZeroTargetsBecauseThePrintedMaximumIncludesZero()
    {
        var game = Create(20421);
        var player = game.State.Players[0];
        SetMaster(player, "ST06-M1");
        player.SpecialZones.Runes = 2;
        var trial = Card("ST06-S1", "nuada-zero-target-trial");
        player.SpecialZones.Trials.Add(trial);

        var result = game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "nuadaReadyMorale"));
        Assert.True(result.Accepted, result.Error);
        PassResponses(game);
        DeclinePendingOptionalTriggers(game);

        Assert.Equal(0, player.SpecialZones.Runes);
        Assert.Equal(2, trial.TrialProgress);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-noop"
            && entry.Text.Contains("未声明需要转为活跃的士气"));
    }

    [Fact]
    public void GraveWarriorMayRepresentThreeAsgardLegionsForExistingCardPoolCosts()
    {
        var game = Create(20422);
        var player = game.State.Players[0];
        var gram = Card("S01-0317", "gram");
        var warrior = Card("ST03-08", "grave-warrior");
        var companion = Card("ST03-01", "grave-companion");
        Assert.True(L12StructuredCardRules.CanRepresentGraveFactionLegionCount(player, [warrior], "asgard", 1));
        Assert.True(L12StructuredCardRules.CanRepresentGraveFactionLegionCount(player, [warrior], "asgard", 2));
        Assert.True(L12StructuredCardRules.CanRepresentGraveFactionLegionCount(player, [warrior], "asgard", 3));
        Assert.False(L12StructuredCardRules.CanRepresentGraveFactionLegionCount(player, [warrior], "asgard", 4));
        player.Relic = gram;
        player.Graveyard.AddRange([warrior, companion]);
        var opponentHp = game.State.Players[1].Hp;

        var result = game.Handle(0,
            new L12Command("activateAbility", gram.InstanceId, Ability: "gramDamage"));
        Assert.True(result.Accepted, result.Error);
        ChooseMany(game, warrior.InstanceId, companion.InstanceId);
        var representation = Prompt(game);
        var representationChoice = Assert.Single(representation.ValidChoices, choice =>
            choice.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("视为3张", representation.ChoiceLabels[representationChoice]);
        Choose(game, representationChoice);
        PassResponses(game);

        Assert.True(gram.Tapped);
        Assert.Equal([warrior.InstanceId, companion.InstanceId],
            player.Library.Select(card => card.InstanceId));
        Assert.Equal(opponentHp - 1, game.State.Players[1].Hp);
    }

    [Fact]
    public void OneGraveWarriorAloneMayPaySifsThreeAsgardCardCost()
    {
        var game = Create(204221);
        var player = game.State.Players[0];
        SetMaster(player, "ST03-M1");
        var draw = Card("ST01-01", "sif-warrior-draw");
        var warrior = Card("ST03-08", "sif-warrior-only");
        player.Library.Add(draw);
        player.Graveyard.Add(warrior);

        var result = game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "sifCycle"));
        Assert.True(result.Accepted, result.Error);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(1, prompt.MinChoose);
        Assert.Equal(1, prompt.MaxChoose);
        Choose(game, warrior.InstanceId);
        var representation = Assert.Single(game.State.PendingPrompts);
        var representationChoice = Assert.Single(representation.ValidChoices, choice =>
            choice.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("视为3张", representation.ChoiceLabels[representationChoice]);
        Choose(game, representationChoice);
        PassResponses(game);

        Assert.Contains(draw, player.Hand);
        Assert.Equal(warrior.InstanceId, Assert.Single(player.Library).InstanceId);
        Assert.DoesNotContain(warrior, player.Graveyard);
    }

    [Fact]
    public void SifOnlyAsksForGraveWarriorCountWhenThePlayerActuallySelectedIt()
    {
        var game = Create(204222);
        var player = game.State.Players[0];
        SetMaster(player, "ST03-M1");
        var normalOne = Card("ST03-01", "sif-normal-one");
        var normalTwo = Card("ST03-02", "sif-normal-two");
        var normalThree = Card("ST03-03", "sif-normal-three");
        var warrior = Card("ST03-08", "sif-unselected-warrior");
        player.Graveyard.AddRange([normalOne, normalTwo, normalThree, warrior]);
        player.Library.Add(Card("ST01-01", "sif-normal-draw"));

        Assert.True(game.Handle(0,
            new L12Command("activateAbility", "master-0", Ability: "sifCycle")).Accepted);
        ChooseMany(game, normalTwo.InstanceId, normalOne.InstanceId, normalThree.InstanceId);

        Assert.DoesNotContain(game.State.PendingPrompts, prompt =>
            prompt.Text.Contains("渴求死亡的勇士", StringComparison.Ordinal));
        PassResponses(game);
        Assert.Contains(warrior, player.Graveyard);
        Assert.Equal([normalTwo.InstanceId, normalOne.InstanceId, normalThree.InstanceId],
            player.Library.Select(card => card.InstanceId));
    }

    [Fact]
    public void NuadaRuneSpendAndSkyCityCompletionUseIndependentDeclaredEffects()
    {
        var nuadaGame = Create(20413);
        var nuadaPlayer = nuadaGame.State.Players[1];
        SetMaster(nuadaPlayer, "ST06-M1");
        var target = Card("ST06-02", "nuada-target");
        nuadaPlayer.Field[0][0] = target;
        nuadaPlayer.SpecialZones.Runes = 2;
        Assert.Equal(0, nuadaGame.State.ActivePlayer);
        Assert.True(L12S2ZoneOps.SpendRunes(nuadaPlayer, 2));
        Invoke(nuadaGame, "FlushStarterResourceTriggerBatches");
        OrderPendingTriggers(nuadaGame);
        for (var index = 0; index < 2; index++)
        {
            Choose(nuadaGame, target.InstanceId);
            PassResponses(nuadaGame);
        }
        // 两次符文消费触发各 +1000；目标同时位于对方回合的前排，持续获得 +1000。
        Assert.Equal(target.BaseTroops + 3000, target.Troops);

        var skyGame = Create(20414);
        var skyPlayer = skyGame.State.Players[0];
        var sky = Card("ST06-S1", "sky-city");
        sky.TrialCompleted = true;
        skyPlayer.SpecialZones.Trials.Add(sky);
        skyPlayer.Hp = Math.Max(1, skyPlayer.MaxHp - 2);
        skyPlayer.Library.Add(Card("ST01-01", "sky-draw"));
        Invoke(skyGame, "QueueCompletedTrialTriggerBatch", 0, sky);
        Choose(skyGame, "mode:use");
        Choose(skyGame, "mode:use");
        Choose(skyGame, "mode:use");
        PassResponses(skyGame);

        Assert.Equal(2, skyPlayer.SpecialZones.Runes);
        Assert.Equal(skyPlayer.MaxHp, skyPlayer.Hp);
        Assert.Single(skyPlayer.Hand);
        Assert.Equal(3, skyGame.State.Events.Count(entry => entry.Type is "stack-push" or "stack-deferred"
            && entry.Cards.Any(card => card.InstanceId == sky.InstanceId)));
    }

    [Theory]
    [InlineData(0, "符文 +2")]
    [InlineData(1, "符文 +2")]
    [InlineData(2, "符文 +1，已达上限")]
    [InlineData(3, "符文已满，未增加")]
    public void SkyCityRuneGainUsesActualDelta(int before, string expected)
    {
        var game = Create(20414, version: L12PersistenceContract.CurrentStateFormatVersion);
        var player = game.State.Players[0];
        player.SpecialZones.Runes = before;
        var sky = Card("ST06-S1", "sky-city");
        sky.TrialCompleted = true;
        player.SpecialZones.Trials.Add(sky);
        player.Hp = player.MaxHp - 2;
        player.Library.Add(Card("ST01-01", "sky-draw"));
        Invoke(game, "QueueCompletedTrialTriggerBatch", 0, sky);
        for (var i = 0; i < 3; i++) Choose(game, "mode:use");
        PassResponses(game);
        Assert.Equal(Math.Min(3, before + 2), player.SpecialZones.Runes);
        Assert.Equal(player.MaxHp, player.Hp);
        Assert.Single(player.Hand);
        var view = game.SnapshotForSpectator();
        Assert.Equal(before < 2 ? "探寻天空之城使我方获得2符文" : "探寻天空之城：" + expected, Assert.Single(view.RecentEvents, e => e.Type == "runes").Text);
        var results = view.RecentEvents.Where(e => e.Type == "effect-result").ToArray();
        Assert.Equal(3, results.Length);
        Assert.All(results, e => Assert.Equal("resolved", e.EffectResultStatus));
        Assert.Equal(expected + "；后续已选：回复2点血量、抽1张牌", results[0].EffectText);
    }

    [Fact]
    public void SkyCityOnlyExposesTheAbilityForItsCurrentTrialState()
    {
        var game = Create(20415);
        var player = game.State.Players[0];
        var sky = Card("ST06-S1", "sky-city-stateful-actions");
        player.SpecialZones.Trials.Add(sky);

        var beforeCompletion = Assert.IsType<List<L12AbilityView>>(
            Invoke(game, "BuildAbilityViews", player, sky.CardId, sky.InstanceId));
        Assert.Equal(["completeTrial"], beforeCompletion.Select(ability => ability.Id));

        sky.TrialCompleted = true;
        var afterCompletion = Assert.IsType<List<L12AbilityView>>(
            Invoke(game, "BuildAbilityViews", player, sky.CardId, sky.InstanceId));
        Assert.Equal(["skyCityDiscount"], afterCompletion.Select(ability => ability.Id));
    }

}
