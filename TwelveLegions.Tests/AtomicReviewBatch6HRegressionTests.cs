using System.Reflection;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class AtomicReviewBatch6HRegressionTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static readonly string[] ReviewedAttackCards =
    [
        "S01-0104", "S01-0106", "S01-0203", "S01-0208", "S01-0301", "S01-0306", "S01-0311",
        "S01-0402", "S01-0406", "S01-0408", "S02-0509", "S02-0511", "S02-0517", "S02-0519",
        "S02-0605", "S02-0606", "S02-0607", "S02-0608", "S02-0612", "S01-0405", "S01-0413",
        "S01-0416", "S02-0103", "S02-0617",
    ];

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "atomic-review-batch6h", "ATOMIC6H", seed,
            ["甲", "乙"], [0, 0], skipPreparation: true,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        game.State.Round = 2;
        game.State.TurnSerial = 3;
        game.State.Phase = L12Phase.Main;
        foreach (var player in game.State.Players)
        {
            player.Field[0] = new L12CardInstance?[3];
            player.Field[1] = new L12CardInstance?[3];
            player.Hand.Clear();
            player.Graveyard.Clear();
            player.Morale.Clear();
            player.Resolving.Clear();
        }
        return game;
    }

    private static L12CardInstance Card(string cardId, string instanceId, int troops = 0, string? cardType = null,
        int? cost = null)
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
            Cost = cost ?? definition.Cost ?? 0,
            EffectText = definition.Effect,
            Traits = [.. definition.Traits],
            Profession = definition.Profession,
            BaseTroops = troops > 0 ? troops : definition.Troops ?? 0,
            Troops = troops > 0 ? troops : definition.Troops ?? 0,
            SummonRound = -1,
        };
    }

    private static L12MoraleCard Morale(string id, bool godPower = false)
        => new() { CardId = godPower ? "S02-05C1" : "S01-01C1", InstanceId = id, IsGodPower = godPower };

    private static L12Prompt Resolve(L12GameEngine game, string choice)
    {
        var prompt = Assert.Single(game.State.PendingPrompts);
        var result = game.Handle(prompt.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
        Assert.True(result.Accepted, result.Error);
        return prompt;
    }

    private static L12Prompt ResolveMany(L12GameEngine game, params string[] choices)
    {
        var prompt = Assert.Single(game.State.PendingPrompts);
        var result = game.Handle(prompt.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, CardInstanceIds: choices.ToList()));
        Assert.True(result.Accepted, result.Error);
        return prompt;
    }

    private static void PassResponses(L12GameEngine game)
    {
        for (var safety = 0; safety < 80 && game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; safety++)
        {
            var prompt = game.State.PendingPrompts[0];
            var result = game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "pass"));
            Assert.True(result.Accepted, result.Error);
        }
    }

    private static L12GameEngine RestoreAsV2(L12GameEngine game)
    {
        var random = game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0);
        var checkpoint = game.SerializeFullState().Insert(1, "\"StateFormatVersion\":2,");
        return L12GameEngine.RestoreCheckpoint(Catalog, checkpoint, random,
            game.CardFactSignalSequence, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false);
    }

    private static void AttackMaster(L12GameEngine game, L12CardInstance attacker)
    {
        game.State.Players[0].Field[0][0] = attacker;
        var result = game.Handle(0, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("master")));
        Assert.True(result.Accepted, result.Error);
    }

    public static IEnumerable<object[]> ReviewedCards()
        => ReviewedAttackCards.Select(cardId => new object[] { cardId });

    [Theory]
    [MemberData(nameof(ReviewedCards))]
    [Trait("L12Evidence", "entry:attack-public-trigger-plan")]
    public void EveryReviewedAttackCardIsRegisteredInThePublicTriggerPlanner(string cardId)
    {
        var method = typeof(L12GameEngine).GetMethod("HasPublicTriggerDeclarationPlan",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        var result = method.Invoke(null, [cardId, "attack", null]);
        Assert.True(Assert.IsType<bool>(result));
    }

    [Theory]
    [MemberData(nameof(ReviewedCards))]
    [Trait("L12Evidence", "entry:attack-runtime-public-declaration")]
    public void EveryReviewedAttackCardUsesTheRuntimeDeclarationRoute(string cardId)
    {
        var game = Create(7650 + Array.IndexOf(ReviewedAttackCards, cardId));
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var attacker = Card(cardId, $"batch6h-runtime-{cardId}");
        var helper = Card("S01-0401", $"batch6h-helper-{cardId}", 1000);
        var enemy = Card("S02-0609", $"batch6h-enemy-{cardId}", 1000);
        var counter = Card("S01-0019", $"batch6h-counter-{cardId}");
        counter.Hidden = true;
        player.Field[0][1] = helper;
        opponent.Field[0][0] = enemy;
        opponent.Field[1][1] = counter;
        player.Morale.Add(Morale($"batch6h-morale-{cardId}"));
        player.Morale.Add(Morale($"batch6h-power-{cardId}", godPower: true));
        player.SpecialZones.Runes = 3;
        player.Hand.Add(Card("S01-0001", $"batch6h-hand-{cardId}"));
        player.Hand.Add(Card("S01-0005", $"batch6h-tactic-{cardId}"));
        opponent.Hand.Add(Card("S01-0001", $"batch6h-opponent-hand-a-{cardId}"));
        opponent.Hand.Add(Card("S01-0002", $"batch6h-opponent-hand-b-{cardId}"));
        player.Graveyard.Add(Card("S01-0001", $"batch6h-grave-a-{cardId}"));
        player.Graveyard.Add(Card("S01-0002", $"batch6h-grave-b-{cardId}"));
        player.Library.Clear();
        player.Library.Add(Card("S01-0101", $"batch6h-library-{cardId}"));
        if (cardId == "S02-0608")
            attacker.AttachedCards.Add(Card("S02-0609", $"batch6h-squire-{cardId}"));
        if (cardId == "S02-0617")
            player.Field[1][0] = Card("S02-0608", $"batch6h-richard-{cardId}");

        if (cardId == "S02-0511")
        {
            player.Field[0][0] = attacker;
            var result = game.Handle(0, new L12Command("attack", attacker.InstanceId,
                Target: new L12AttackTarget("legion", enemy.InstanceId)));
            Assert.True(result.Accepted, result.Error);
        }
        else
        {
            AttackMaster(game, attacker);
        }

        var prompt = Assert.Single(game.State.PendingPrompts);
        if (cardId is "S02-0608" or "S02-0617")
            Assert.Equal("trigger-order", prompt.Kind);
        else
            Assert.Equal("pending-activation", prompt.Continuation);
        Assert.DoesNotContain(game.State.PendingPrompts, pending => pending.Continuation == "card-effect");
    }

    [Fact]
    [Trait("L12Evidence", "card:S01-0104")]
    [Trait("L12Evidence", "entry:attack-colon-cost-pre-stack")]
    public void HanXinDeclaresAndReturnsSpecificMoraleBeforeItsAttackEffectEntersTheStack()
    {
        var game = Create(7601);
        var player = game.State.Players[0];
        var hanXin = Card("S01-0104", "batch6h-hanxin");
        var morale = Morale("batch6h-hanxin-morale");
        player.Morale.Add(morale);

        AttackMaster(game, hanXin);

        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", mode.Continuation);
        Assert.Equal(["mode:none", "mode:use"], mode.ValidChoices);
        Assert.DoesNotContain("skip", mode.ValidChoices);
        Assert.Equal(mode.ValidChoices.Count,
            mode.ValidChoices.Select(choice => mode.ChoiceLabels[choice]).Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(game.State.EffectStack);
        Resolve(game, "mode:use");
        var cost = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(morale.InstanceId, cost.ValidChoices);
        Assert.Equal("pending", cost.Presentation!.PaymentStatus);
        Assert.Contains("士气", cost.Presentation.PaymentSummary);
        Assert.Contains("正在支付费用", cost.Presentation.WaitingSummary);
        Resolve(game, morale.InstanceId);

        Assert.DoesNotContain(morale, player.Morale);
        Assert.Single(game.State.EffectStack);
    }

    [Fact]
    [Trait("L12Evidence", "card:S01-0104")]
    [Trait("L12Evidence", "entry:attack-later-cost-cancel-no-payment-no-stack")]
    public void HanXinCancellingTheLaterCostChoicePaysNothingAndCreatesNoStackItem()
    {
        var game = Create(76011);
        var player = game.State.Players[0];
        var hanXin = Card("S01-0104", "batch6h-hanxin-cancel-cost");
        var morale = Morale("batch6h-hanxin-cancel-cost-morale");
        player.Morale.Add(morale);

        AttackMaster(game, hanXin);
        Resolve(game, "mode:use");
        var cost = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("skip", cost.ValidChoices);
        Resolve(game, "skip");

        Assert.Contains(morale, player.Morale);
        Assert.DoesNotContain(game.State.EffectStack,
            item => item.Data.GetValueOrDefault("attackPlan") == "hanxin");
        Assert.Empty(game.State.PendingActivations);
    }

    [Fact]
    [Trait("L12Evidence", "card:S01-0203")]
    [Trait("L12Evidence", "entry:attack-self-discard-colon-cost")]
    public void MenesMayDiscardItselfAsItsPrepaidCostWithoutDeathOrSourceBoundBuff()
    {
        var game = Create(7610);
        var player = game.State.Players[0];
        var menes = Card("S01-0203", "batch6h-menes-self-cost");

        AttackMaster(game, menes);

        var mode = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("mode:use", mode.ValidChoices);
        Resolve(game, "mode:use");
        var cost = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(menes.InstanceId, cost.ValidChoices);
        Resolve(game, menes.InstanceId);

        Assert.DoesNotContain(menes, player.Field.SelectMany(row => row).OfType<L12CardInstance>());
        Assert.Contains(menes, player.Graveyard);
        Assert.Single(game.State.EffectStack);
        Assert.DoesNotContain(game.State.Events, entry => entry.Text.Contains("【阵亡时】", StringComparison.Ordinal));

        PassResponses(game);

        Assert.Null(game.State.PendingDefense);
        Assert.Equal(L12Phase.Main, game.State.Phase);
        Assert.Contains(menes, player.Graveyard);
        Assert.DoesNotContain(menes, player.Field.SelectMany(row => row).OfType<L12CardInstance>());
        Assert.Equal(menes.BaseTroops, menes.Troops);
        Assert.Empty(menes.TimedModifiers);
        Assert.False(menes.HasStrongAttack);
        Assert.Contains(game.State.Events, entry => entry.Type == "leave"
            && entry.Text.Contains("作为进攻效果费用弃置", StringComparison.Ordinal));
        Assert.Contains(game.State.Events, entry => entry.Type == "attack-aborted"
            && entry.Text.Contains("进攻军团已离场", StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.Events, entry => entry.Text.Contains("【阵亡时】", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("L12Evidence", "card:S01-0408")]
    [Trait("L12Evidence", "entry:attack-target-invalid-no-refund")]
    public void TakasugiKeepsItsPrepaidCostWhenTheDeclaredTargetLeavesBeforeResolution()
    {
        var game = Create(7602);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var takasugi = Card("S01-0408", "batch6h-takasugi");
        var target = Card("S01-0201", "batch6h-takasugi-target");
        var morale = Morale("batch6h-takasugi-morale");
        player.Morale.Add(morale);
        enemy.Field[0][0] = target;

        AttackMaster(game, takasugi);
        Resolve(game, "mode:use");
        Resolve(game, target.InstanceId);
        Assert.True(morale.Tapped);

        enemy.Field[0][0] = null;
        enemy.Graveyard.Add(target);
        PassResponses(game);

        Assert.True(morale.Tapped);
        Assert.Equal(0, target.CostModifier);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-failed"
            && entry.Text.Contains("高杉晋作", StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "effect-cancelled"
            && entry.Text.Contains("高杉晋作", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("S01-0406", 76021)] // 土方岁三：当前费用不高于1
    [InlineData("S01-0408", 76022)] // 高杉晋作：对方军团
    [Trait("L12Evidence", "entry:attack-enemy-legion-current-state")]
    public void DeclaredEnemyAttackTargetThatBecomesAnArtifactDuringResponsesIsNotResolved(string sourceId, int seed)
    {
        var game = Create(seed);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var source = Card(sourceId, $"batch6h-state-{sourceId}");
        var target = Card("S01-0001", $"batch6h-state-target-{sourceId}", cost: 1);
        var morale = Morale($"batch6h-state-morale-{sourceId}");
        player.Morale.Add(morale);
        enemy.Field[0][0] = target;

        AttackMaster(game, source);
        Resolve(game, "mode:use");
        Resolve(game, target.InstanceId);
        Assert.True(morale.Tapped);

        var transformed = Card("S01-0001", target.InstanceId, cardType: "artifact", cost: 1);
        enemy.Field[0][0] = transformed;
        PassResponses(game);

        Assert.Same(transformed, enemy.Field[0][0]);
        Assert.Equal(0, transformed.CostModifier);
        Assert.True(morale.Tapped);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-failed"
            && entry.Text.Contains(source.Name, StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "effect-cancelled"
            && entry.Text.Contains(source.Name, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("L12Evidence", "entry:attack-enemy-legion-v2-recovery")]
    public void RestoredAttackResponseWindowRevalidatesEnemyLegionAndRejectsItsOldResponsePrompt()
    {
        var game = Create(76023);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var source = Card("S01-0408", "batch6h-restore-takasugi");
        var target = Card("S01-0001", "batch6h-restore-target");
        var morale = Morale("batch6h-restore-morale");
        player.Morale.Add(morale);
        enemy.Field[0][0] = target;

        AttackMaster(game, source);
        Resolve(game, "mode:use");
        Resolve(game, target.InstanceId);
        var responseId = Assert.Single(game.State.PendingPrompts).PromptId;
        game = RestoreAsV2(game);
        var transformed = Card("S01-0001", target.InstanceId, cardType: "artifact");
        game.State.Players[1].Field[0][0] = transformed;
        PassResponses(game);

        Assert.True(game.State.Players[0].Morale.Single(card => card.InstanceId == morale.InstanceId).Tapped);
        Assert.Equal(0, transformed.CostModifier);
        Assert.False(game.Handle(0, new L12Command("resolvePrompt", PromptId: responseId, Choice: "pass")).Accepted);
        Assert.Contains(game.State.Events, entry => entry.Type == "effect-failed"
            && entry.Text.Contains(source.Name, StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "effect-cancelled"
            && entry.Text.Contains(source.Name, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("L12Evidence", "card:S01-0402")]
    [Trait("L12Evidence", "entry:attack-source-snapshot")]
    public void NobunagaGlobalEffectStillResolvesAfterItsSourceLeavesTheField()
    {
        var game = Create(7603);
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var nobunaga = Card("S01-0402", "batch6h-nobunaga");
        var target = Card("S01-0201", "batch6h-nobunaga-target");
        var morale = Morale("batch6h-nobunaga-morale");
        player.Morale.Add(morale);
        enemy.Field[0][0] = target;

        AttackMaster(game, nobunaga);
        Resolve(game, "mode:use");
        player.Field[0][0] = null;
        player.Graveyard.Add(nobunaga);
        PassResponses(game);

        Assert.True(morale.Tapped);
        Assert.Equal(-1, target.CostModifier);
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0103")]
    [Trait("L12Evidence", "entry:post-stack-hidden-reveal")]
    public void PingyangOptInIsDeclaredBeforeStackWithoutLeakingTheLibraryTop()
    {
        var game = Create(7604);
        var player = game.State.Players[0];
        var pingyang = Card("S02-0103", "batch6h-pingyang");
        var hiddenTop = Card("S01-0104", "batch6h-pingyang-top");
        player.Library.Clear();
        player.Library.Add(hiddenTop);

        AttackMaster(game, pingyang);

        var declaration = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", declaration.Continuation);
        Assert.Empty(game.State.EffectStack);
        Assert.DoesNotContain(hiddenTop.InstanceId, declaration.ValidChoices);
        Assert.DoesNotContain(hiddenTop.InstanceId, declaration.Data.Values);
        Assert.DoesNotContain(game.State.Events, entry => entry.Cards.Any(card => card.InstanceId == hiddenTop.InstanceId));
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0607")]
    [Trait("L12Evidence", "entry:independent-attack-segments")]
    public void GawainSpendsAtLeastOneRuneThenQueuesASeparateRespondableBuffSegment()
    {
        var game = Create(7605);
        var player = game.State.Players[0];
        var gawain = Card("S02-0607", "batch6h-gawain");
        player.SpecialZones.Runes = 3;

        AttackMaster(game, gawain);
        var declaration = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("pending-activation", declaration.Continuation);
        Assert.DoesNotContain("rune-count:0", declaration.ValidChoices);
        Resolve(game, "rune-count:2");
        var spend = Assert.Single(game.State.EffectStack);
        Assert.Equal(3, player.SpecialZones.Runes);
        PassResponses(game);

        Assert.Equal(1, player.SpecialZones.Runes);
        Assert.Equal(gawain.BaseTroops + 2000, gawain.Troops);
        Assert.Equal(3, game.State.PendingDefense?.MasterDamage);
        Assert.True(game.State.Events.Count(entry => entry.Type == "stack-push"
            && entry.Cards.Any(card => card.InstanceId == gawain.InstanceId)) >= 2);
        Assert.DoesNotContain(spend, game.State.EffectStack);
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0608")]
    [Trait("L12Evidence", "entry:same-time-independent-attack-candidates")]
    public void RichardCreatesSortableDefenseAndSquireCandidatesAndNegatingDefenseDisablesTheTax()
    {
        var game = Create(7606);
        var player = game.State.Players[0];
        var defender = game.State.Players[1];
        var richard = Card("S02-0608", "batch6h-richard");
        richard.AttachedCards.Add(Card("S02-0609", "batch6h-richard-squire"));
        var blocker = Card("S01-0104", "batch6h-richard-blocker", 9000);
        var extra = Card("S01-0001", "batch6h-richard-extra");
        defender.Hand.AddRange([blocker, extra]);

        AttackMaster(game, richard);
        var order = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("trigger-order", order.Kind);
        Assert.Equal(2, order.ValidChoices.Count);
        var defenseId = order.ValidChoices.Single(id => order.Data[id].Contains("抵挡", StringComparison.Ordinal));
        var squireId = order.ValidChoices.Single(id => id != defenseId);
        ResolveMany(game, defenseId, squireId);
        Resolve(game, "mode:none");

        var defenseStack = Assert.Single(game.State.EffectStack);
        defenseStack.Negated = true;
        PassResponses(game);
        Assert.True(game.Handle(1, new L12Command("resolveDefense", CardInstanceIds: [blocker.InstanceId])).Accepted);
        PassResponses(game);

        Assert.DoesNotContain(game.State.PendingPrompts,
            prompt => prompt.Data.GetValueOrDefault("action") == "s2-richard-defense-extra-discard");
        Assert.Contains(extra, defender.Hand);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(3, false)]
    [InlineData(0, true)]
    public void RobinRuneAttackPublishesOnlyItsOwnResult(int before, bool negated)
    {
        var game = Create(7608);
        var player = game.State.Players[0];
        player.SpecialZones.Runes = before;
        var robin = Card("S02-0617", "robin-attack-rune");
        AttackMaster(game, robin);
        Assert.Single(game.State.EffectStack).Negated = negated;
        PassResponses(game);
        Assert.Equal(negated ? before : Math.Min(3, before + 1), player.SpecialZones.Runes);
        Assert.DoesNotContain(game.State.Events, e => e.Type == "runes");
        var raw = game.SerializeFullState();
        Assert.DoesNotContain("runeGainReceipt", raw);
        foreach (var view in new[] { game.SnapshotFor(0), game.SnapshotFor(1), game.SnapshotForSpectator() })
        {
            var result = Assert.Single(view.RecentEvents, e => e.Type == "effect-result" && e.EffectSceneId is not null
                && e.Cards.Any(c => c.InstanceId == robin.InstanceId));
            Assert.Equal(negated ? "negated" : "resolved", result.EffectResultStatus);
            if (!negated) Assert.Equal(before == 3 ? "符文已满，未增加" : "符文 +1", result.EffectText);
        }
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0617")]
    [Trait("L12Evidence", "entry:robin-independent-attack-segments")]
    public void RobinCreatesARequiredRuneCandidateAndASeparateOptionalDrawCandidate()
    {
        var game = Create(7607);
        var player = game.State.Players[0];
        var robin = Card("S02-0617", "batch6h-robin");
        player.Field[0][1] = Card("S02-0608", "batch6h-robin-richard");
        player.Library.Clear();
        player.Library.Add(Card("S01-0001", "batch6h-robin-draw"));

        AttackMaster(game, robin);

        var order = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("trigger-order", order.Kind);
        Assert.Equal(2, order.ValidChoices.Count);
        Assert.Contains(order.ValidChoices, id => order.Data[id].Contains("符文", StringComparison.Ordinal));
        Assert.Contains(order.ValidChoices, id => order.Data[id].Contains("抽牌", StringComparison.Ordinal));
        var drawId = order.ValidChoices.Single(id => order.Data[id].Contains("抽牌", StringComparison.Ordinal));
        ResolveMany(game, order.ValidChoices.Single(id => id != drawId), drawId);
        Resolve(game, "mode:use");
        PassResponses(game);
        Assert.Single(player.Hand);
        Assert.Equal(1, player.SpecialZones.Runes);
        Assert.Single(game.State.Events, e => e.Type == "effect-result" && e.EffectText == "符文 +1");
        Assert.DoesNotContain(game.State.Events, e => e.Type == "runes");
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0403")]
    [Trait("L12Evidence", "entry:attack-hidden-control")]
    public void OkitaRemainsAResolutionTimeHiddenRevealControl()
    {
        var game = Create(7608);
        var player = game.State.Players[0];
        var okita = Card("S02-0403", "batch6h-okita-control");
        var hiddenTop = Card("S01-0401", "batch6h-okita-top");
        player.Library.Clear();
        player.Library.Add(hiddenTop);

        AttackMaster(game, okita);

        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Continuation == "pending-activation");
        Assert.DoesNotContain(game.State.Events, entry => entry.Cards.Any(card => card.InstanceId == hiddenTop.InstanceId));
        Assert.Single(game.State.EffectStack);
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0403")]
    [Trait("L12Evidence", "entry:attack-counter-tactic-free-set")]
    public void OkitaFreeSetsARevealedCounterTacticIntoTheChosenBackRowSlot()
    {
        var game = Create(76082);
        var player = game.State.Players[0];
        var okita = Card("S02-0403", "batch6h-okita-counter-set");
        var seppuku = Card("S01-0420", "batch6h-okita-counter-set-top");
        player.Library.Clear();
        player.Library.Add(seppuku);
        var moraleBefore = player.Morale.Count(card => !card.Tapped);

        AttackMaster(game, okita);
        PassResponses(game);
        var choice = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-okita-top", choice.Data.GetValueOrDefault("action"));
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: choice.PromptId,
            Choice: "play")).Accepted);

        var slotPrompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("盖放的位置", slotPrompt.Text);
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: slotPrompt.PromptId,
            Choice: "1:0")).Accepted);
        PassResponses(game);

        var failureReasons = string.Join(" | ", game.State.Events
            .Where(entry => entry.Type is "effect-failed" or "counter-set")
            .Select(entry => entry.Type + ":" + entry.Text));
        Assert.True(game.State.Events.Any(entry => entry.Type == "counter-set"),
            "未发生盖放；相关事件：" + failureReasons);
        Assert.Same(seppuku, player.Field[1][0]);
        Assert.True(seppuku.Hidden);
        Assert.DoesNotContain(seppuku, player.Library);
        Assert.DoesNotContain(seppuku, player.Graveyard);
        Assert.Equal(moraleBefore, player.Morale.Count(card => !card.Tapped));
        Assert.Contains(game.State.Events, entry => entry.Type == "counter-set");
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0403")]
    [Trait("L12Evidence", "entry:attack-counter-tactic-ineligible")]
    public void OkitaAddsARevealedCounterTacticToHandInsteadOfTryingToPlayIt()
    {
        var game = Create(76081);
        var player = game.State.Players[0];
        var okita = Card("S02-0403", "batch6h-okita-counter-control");
        var seppuku = Card("S01-0420", "batch6h-okita-counter-top");
        player.Library.Clear();
        player.Library.Add(seppuku);

        AttackMaster(game, okita);
        PassResponses(game);
        var revealChoice = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-okita-top", revealChoice.Data.GetValueOrDefault("action"));
        Assert.True(game.Handle(0, new L12Command("resolvePrompt", PromptId: revealChoice.PromptId,
            Choice: "hand")).Accepted);

        Assert.Contains(seppuku, player.Hand);
        Assert.DoesNotContain(seppuku, player.Library);
        Assert.DoesNotContain(game.State.PendingPrompts,
            prompt => prompt.Data.GetValueOrDefault("action") == "s2-okita-top");
        Assert.DoesNotContain(game.State.PendingActivations,
            activation => activation.PlayCardInstanceId == seppuku.InstanceId);
        Assert.Contains(game.State.AuthorityEvents, entry => entry.Type == "effect-hand-add"
            && entry.TargetInstanceId == seppuku.InstanceId);
    }

    [Fact]
    [Trait("L12Evidence", "card:S02-0519")]
    public void SpartanWarriorUsesItsOwnModifierLabel()
    {
        var game = Create(7609);
        var player = game.State.Players[0];
        var spartan = Card("S02-0519", "batch6h-spartan");
        var power = Morale("batch6h-spartan-power", godPower: true);
        player.Morale.Add(power);

        AttackMaster(game, spartan);
        Resolve(game, "mode:use");
        Resolve(game, power.InstanceId);
        PassResponses(game);

        Assert.Contains(spartan.TimedModifiers, modifier => modifier.Source == "斯巴达勇士");
        Assert.DoesNotContain(spartan.TimedModifiers, modifier => modifier.Source == "阿喀琉斯");
    }
}
