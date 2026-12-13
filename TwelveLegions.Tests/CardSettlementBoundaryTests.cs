using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

// 仅预置牌区、资源与场面，出牌、支付、结束回合、进攻和选项均经 Handle。
public sealed class CardSettlementBoundaryTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int actor = 0, int deck = 0, bool autoPass = true,
        string disasterMode = "none")
    {
        var game = new L12GameEngine(Catalog, "settlement-boundary", "COST", 50218, ["甲", "乙"],
            [deck, deck], skipPreparation: true, disasterMode: disasterMode,
            autoPassEmptyResponses: autoPass, concealHiddenResponseAvailability: false,
            stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);
        game.State.FirstPlayer = game.State.ActivePlayer = actor;
        game.State.Round = 11;
        game.State.TurnSerial = 10;
        game.State.Phase = L12Phase.Main;
        foreach (var player in game.State.Players)
        {
            player.Hand.Clear();
            player.Library.Clear();
            player.Graveyard.Clear();
            player.Morale.Clear();
            player.MoraleDeck.Clear();
            for (var i = 0; i < 4; i++)
                player.Library.Add(Card("S02-0511", $"draw-{player.PlayerIndex}-{i}", player.PlayerIndex));
        }
        return game;
    }

    private static L12CardInstance Card(string id, string instance, int owner = 0)
    {
        var card = Catalog.Cards[id];
        return new L12CardInstance
        {
            InstanceId = instance, CardId = id, Name = card.NameZh, Faction = card.Faction,
            CardType = card.CardType, ImageUrl = card.ImageUrl, Cost = card.Cost ?? 0,
            IsCounterTactic = card.IsCounterTactic, HasPrintedCost = card.Cost.HasValue,
            EffectText = card.Effect, Traits = [.. card.Traits], Profession = card.Profession,
            EffectiveProfession = card.Profession, BaseTroops = card.Troops ?? 0, Troops = card.Troops ?? 0,
            DisasterLevel = card.DisasterLevel ?? 0, OwnerIndex = owner, SummonRound = -1,
        };
    }

    private static int Active(L12PlayerState player) => player.Morale.Count(m => !m.Tapped);

    private static void GiveMorale(L12PlayerState player, int ordinary, int power = 0)
    {
        for (var i = 0; i < ordinary + power; i++)
            player.Morale.Add(new L12MoraleCard
            {
                InstanceId = $"m-{player.PlayerIndex}-{i}", CardId = "S02-05C1", IsGodPower = i >= ordinary,
            });
    }

    private static void Send(L12GameEngine game, int actor, L12Command command)
    {
        var result = game.Handle(actor, command);
        Assert.True(result.Accepted, $"{command.Type}/{command.Choice} {result.Error}");
    }

    private static void Resolve(L12GameEngine game, string choice)
    {
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(choice, prompt.ValidChoices);
        Send(game, prompt.PlayerIndex, new("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
    }

    private static void PassResponses(L12GameEngine game)
    {
        for (var i = 0; i < 30 && game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; i++)
            Resolve(game, "pass");
        Assert.DoesNotContain(game.State.PendingPrompts, p => p.Kind == "response");
    }

    private static void Drain(L12GameEngine game)
    {
        for (var i = 0; i < 30 && game.State.PendingPrompts.FirstOrDefault() is { } prompt; i++)
        {
            if (prompt.Continuation == "play-morale-choice")
            {
                var ids = game.State.Players[prompt.PlayerIndex].Morale
                    .Where(m => !m.Tapped && prompt.ValidChoices.Contains(m.InstanceId))
                    .Take(prompt.MaxChoose).Select(m => m.InstanceId).ToList();
                Send(game, prompt.PlayerIndex, new("resolvePrompt", PromptId: prompt.PromptId, CardInstanceIds: ids));
                continue;
            }
            var choice = new[] { "pass", "mode:none", "skip", "no" }.FirstOrDefault(c => prompt.ValidChoices.Contains(c));
            Resolve(game, choice ?? prompt.ValidChoices.First());
        }
        Assert.Empty(game.State.PendingPrompts);
    }

    private static L12CardInstance SetCounter(L12GameEngine game)
    {
        var old = Card("S01-0016", "covered");
        var player = game.State.Players[0];
        player.Hand.Add(old);
        Send(game, 0, new("playCard", old.InstanceId, Row: 1, Slot: 1));
        Drain(game);
        Assert.Same(old, player.Field[1][1]);
        Assert.True(old.Hidden);
        return old;
    }

    private static void CycleTurns(L12GameEngine game)
    {
        var first = game.State.ActivePlayer;
        foreach (var actor in new[] { first, 1 - first })
        {
            Send(game, actor, new("endTurn"));
            Drain(game);
        }
        Assert.Equal(first, game.State.ActivePlayer);
        Assert.Equal(L12Phase.Main, game.State.Phase);
    }

    public static IEnumerable<object[]> EntryCases()
    {
        foreach (var id in new[] { "S02-0501", "S02-0503", "S02-0505", "S02-0507", "ST05-01" })
        foreach (var placement in new[] { "empty", "covered", "explicit", "occupied" })
            yield return [id, placement];
    }

    [Theory]
    [MemberData(nameof(EntryCases))]
    public void PromotionCardsUseNormalEntryRulesWithoutAFoundation(string id, string placement)
    {
        var game = Create();
        var player = game.State.Players[0];
        GiveMorale(player, 8);
        var old = placement is "covered" or "explicit" ? SetCounter(game) : null;
        if (placement == "occupied") player.Field[1][1] = Card("S02-0511", "blocker");
        CycleTurns(game);
        var legion = Card(id, "promoted");
        player.Hand.Add(legion);
        var before = game.SerializeFullState();
        var result = game.Handle(0, new("playCard", legion.InstanceId, Row: 1, Slot: 1,
            Choice: placement == "explicit" ? "normal-entry" : null));
        if (placement == "occupied")
        {
            Assert.False(result.Accepted);
            Assert.Equal(before, game.SerializeFullState());
            return;
        }
        Assert.True(result.Accepted, result.Error);
        Drain(game);
        Assert.Same(legion, player.Field[1][1]);
        Assert.Equal(8 - legion.Cost, Active(player));
        Assert.DoesNotContain(legion, player.Hand);
        Assert.DoesNotContain(game.State.Events, e => e.Type == "promotion");
        if (old is null) return;
        Assert.Single(player.Graveyard, c => c.InstanceId == old.InstanceId);
        Assert.False(old.Hidden);
        Assert.Single(game.State.Events, e => e.Type == "counter-displaced");
    }

    [Theory]
    [InlineData("normal")]
    [InlineData("promotion")]
    [InlineData("cancel")]
    public void CoveredSlotDoesNotForcePromotion(string choice)
    {
        var game = Create();
        var player = game.State.Players[0];
        GiveMorale(player, 6, 2);
        var old = SetCounter(game);
        CycleTurns(game);
        var foundation = Card("S02-0504", "foundation");
        player.Field[0][1] = foundation;
        var promoted = Card("S02-0503", "promoted");
        player.Hand.Add(promoted);
        Send(game, 0, new("playCard", promoted.InstanceId, Row: 1, Slot: 1));
        Assert.Equal("s2-promotion-mode", Assert.Single(game.State.PendingPrompts).Continuation);
        Resolve(game, choice);
        if (choice == "promotion") Resolve(game, foundation.InstanceId);
        Drain(game);
        if (choice == "normal")
        {
            Assert.Same(promoted, player.Field[1][1]);
            Assert.Same(foundation, player.Field[0][1]);
            Assert.Contains(old, player.Graveyard);
            Assert.Equal(0, Active(player));
            return;
        }
        Assert.Same(old, player.Field[1][1]);
        Assert.True(old.Hidden);
        Assert.DoesNotContain(old, player.Graveyard);
        Assert.Same(choice == "promotion" ? promoted : foundation, player.Field[0][1]);
        Assert.Equal(choice == "promotion" ? 6 : 8, Active(player));
        Assert.Equal(choice == "cancel", player.Hand.Contains(promoted));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForeignCoveredCardOrForbiddenBackRowNeverAllowsNormalEntry(bool disaster)
    {
        var game = Create();
        var player = game.State.Players[0];
        GiveMorale(player, 6, 2);
        player.Field[0][1] = Card("S02-0504", "foundation");
        var counter = Card("S01-0016", "covered", disaster ? 0 : 1);
        counter.Hidden = true;
        player.Field[1][1] = counter;
        if (disaster) game.State.ActiveDisaster = Card("S01-DS03", "disaster");
        player.Hand.Add(Card("S02-0503", "promoted"));
        var before = game.SerializeFullState();
        var normal = new L12Command("playCard", "promoted", Row: 1, Slot: 1, Choice: "normal-entry");
        Assert.False(game.Handle(0, normal).Accepted);
        Assert.Equal(before, game.SerializeFullState());
        Send(game, 0, normal with { Choice = null });
        Assert.Equal("s2-promotion-foundation", Assert.Single(game.State.PendingPrompts).Continuation);
        Assert.Same(counter, player.Field[1][1]);
        Assert.Equal(8, Active(player));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(0, 6)]
    [InlineData(0, 7)]
    [InlineData(1, 4)]
    [InlineData(1, 6)]
    [InlineData(1, 7)]
    public void Faq34RepeatOnlyAdjustsDisasterEvenWithSpareMorale(int actor, int morale)
    {
        var game = Create(actor, deck: 2, autoPass: false, disasterMode: "all");
        game.State.DisasterValue = 4;
        var player = game.State.Players[actor];
        GiveMorale(player, morale);
        var lotus = Card("S02-0010", "lotus", actor);
        var ptolemy = Card("S01-0211", "ptolemy", actor);
        player.Hand.AddRange([lotus, ptolemy]);
        Send(game, actor, new("playCard", lotus.InstanceId));
        Resolve(game, "1");
        PassResponses(game);
        Resolve(game, "mode:none");
        Assert.Equal(5, game.State.DisasterValue);
        Assert.Contains(lotus, player.Graveyard);
        var baseline = game.State.Events.Last().Sequence;
        Send(game, actor, new("playCard", ptolemy.InstanceId, Row: 1, Slot: 0));
        PassResponses(game);
        Assert.Equal(morale - 4, Active(player));
        Resolve(game, "1");
        Assert.Equal("black-lotus-disaster", Assert.Single(game.State.EffectStack).Data["atomicFlow"]);
        PassResponses(game);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.PendingActivations);
        Assert.Empty(game.State.EffectStack);
        Assert.Equal(6, game.State.DisasterValue);
        Assert.Single(player.Graveyard, card => card.InstanceId == lotus.InstanceId);
        Assert.Equal(morale, player.Morale.Count);
        Assert.Equal(morale - 4, Active(player));
        var repeated = game.State.Events.Where(e => e.Sequence > baseline && e.Cards.Any(c => c.CardId == lotus.CardId));
        Assert.Single(repeated, e => e.Type == "effect-result" && e.EffectResultStatus == "resolved");
        Assert.Single(repeated, e => e.Type == "stack-push");
        Assert.DoesNotContain(repeated, e => e.Type is "effect-failed" or "effect-noop" or "morale");
    }

    [Fact]
    public void OriginalLotusStillOffersThePaidSecondSegment()
    {
        var game = Create(deck: 2, autoPass: false);
        var player = game.State.Players[0];
        GiveMorale(player, 4);
        player.Hand.Add(Card("S02-0010", "lotus"));
        Send(game, 0, new("playCard", "lotus"));
        Resolve(game, "1");
        PassResponses(game);
        Resolve(game, "mode:morale");
        Assert.Equal("black-lotus-morale", Assert.Single(game.State.EffectStack).Data["atomicFlow"]);
        PassResponses(game);
        Assert.Empty(game.State.PendingPrompts);
        Assert.DoesNotContain(player.Graveyard, c => c.InstanceId == "lotus");
        Assert.Equal(5, player.Morale.Count);
        Assert.Single(player.Morale, m => m.InstanceId == "lotus" && m.Tapped);
        Assert.Equal(0, Active(player));
    }

    public static IEnumerable<object[]> PaidCounterCases()
    {
        foreach (var card in Catalog.Cards.Values.Where(c => c.IsCounterTactic))
        foreach (var placement in new[] { "open", "replace", "occupied", "front", "short" })
            yield return [card.Id, placement];
    }

    [Theory]
    [MemberData(nameof(PaidCounterCases))]
    public void PaidCounterPlacementRequiresABackRowSlotAndPayment(string cardId, string placement)
    {
        var game = Create();
        var player = game.State.Players[0];
        GiveMorale(player, placement switch { "replace" => 4, "short" => 1, _ => 2 });
        var old = placement == "replace" ? SetCounter(game) : null;
        if (placement == "occupied") player.Field[1][1] = Card("ST04-08", "blocker");
        var card = Card(cardId, "counter");
        player.Hand.Add(card);
        var before = game.SerializeFullState();
        var active = Active(player);
        var result = game.Handle(0, new("playCard", card.InstanceId, Row: placement == "front" ? 0 : 1, Slot: 1));
        if (placement is "open" or "replace")
        {
            Assert.True(result.Accepted, result.Error);
            Drain(game);
            Assert.Same(card, player.Field[1][1]);
            Assert.True(card.Hidden);
            Assert.Equal(active - 2, Active(player));
            if (old is not null) Assert.Contains(old, player.Graveyard);
            return;
        }
        Assert.False(result.Accepted);
        Assert.Equal(before, game.SerializeFullState());
    }

    private static L12GameEngine BeginOkita(string placement)
    {
        var game = Create(deck: 1, autoPass: false);
        var player = game.State.Players[0];
        player.Library.Insert(0, Card("S01-0420", "top"));
        player.Field[0][0] = Card("S02-0403", "okita");
        for (var i = 0; i < 3; i++)
            player.Field[1][i] = Card("ST04-08", $"occupied-{i}");
        if (placement is "open" or "stale") player.Field[1][1] = null;
        if (placement == "stale") player.Field[1][2] = null;
        if (placement is "replace" or "foreign")
        {
            var old = Card("S01-0016", "old", placement == "replace" ? 0 : 1);
            old.Hidden = true;
            player.Field[1][1] = old;
        }
        Send(game, 0, new("attack", "okita", Target: new("master")));
        PassResponses(game);
        return game;
    }

    [Theory]
    [InlineData("occupied", "hand")]
    [InlineData("foreign", "hand")]
    [InlineData("open", "play")]
    [InlineData("open", "hand")]
    [InlineData("replace", "play")]
    [InlineData("replace", "hand")]
    public void OkitaOnlyOffersFreePlacementForALegalCounterSlot(string placement, string choice)
    {
        var game = BeginOkita(placement);
        var player = game.State.Players[0];
        if (placement is "open" or "replace")
        {
            var decision = Assert.Single(game.State.PendingPrompts);
            Assert.Equal("s2-okita-top", decision.Data["action"]);
            Resolve(game, choice);
            if (choice == "play")
            {
                var slot = Assert.Single(game.State.PendingPrompts);
                Assert.Equal("1:1", Assert.Single(slot.ValidChoices));
                Resolve(game, "1:1");
            }
            PassResponses(game);
        }
        else
        {
            Assert.DoesNotContain(game.State.PendingPrompts, p => p.Data.GetValueOrDefault("action") == "s2-okita-top");
            Assert.DoesNotContain(game.State.Events, e => e.Type == "prompt" && e.Text.Contains("冲田总司展示了"));
        }
        Assert.DoesNotContain(game.State.Events, e => e.Type == "effect-failed");
        Assert.Single(game.State.Events, e => e.Type == "reveal" && e.Cards.Any(c => c.InstanceId == "top"));
        Assert.DoesNotContain(player.Library, card => card.InstanceId == "top");
        Assert.Equal(4, player.Library.Count);
        Assert.Empty(player.Morale);
        if (choice == "hand")
        {
            Assert.Single(player.Hand, card => card.InstanceId == "top");
            Assert.DoesNotContain(game.State.Events, e => e.Type is "counter-set" or "counter-replaced");
            Assert.DoesNotContain(player.Field[1], c => c?.InstanceId == "top");
        }
        else
        {
            Assert.DoesNotContain(player.Hand, c => c.InstanceId == "top");
            Assert.Equal("top", player.Field[1][1]?.InstanceId);
            Assert.True(player.Field[1][1]?.Hidden);
            Assert.Single(game.State.Events, e => e.Type == "counter-set");
            Assert.Equal(placement == "replace", player.Graveyard.Any(c => c.InstanceId == "old"));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OkitaStaleCounterSlotPreservesTopCardWithoutRedirection(bool restore)
    {
        var game = BeginOkita("stale");
        Resolve(game, "play");
        if (restore)
            game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
                game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
                autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
        var player = game.State.Players[0];
        var slot = Assert.Single(game.State.PendingPrompts);
        Assert.Contains("1:1", slot.ValidChoices);
        Assert.Contains("1:2", slot.ValidChoices);
        var original = player.Library[0];
        var round = original.SummonRound;
        var order = player.Library.Select(c => c.InstanceId).ToArray();
        // 在合法候选已交付、选择指令尚未提交之间注入晚到的占位，另有可用格。
        var blocker = Card("ST04-08", "late");
        player.Field[1][1] = blocker;
        Resolve(game, "1:1");
        Assert.Same(blocker, player.Field[1][1]);
        Assert.Null(player.Field[1][2]);
        Assert.Same(original, player.Library[0]);
        Assert.Equal(order, player.Library.Select(c => c.InstanceId));
        Assert.Equal(round, original.SummonRound);
        Assert.False(original.Hidden);
        Assert.DoesNotContain(player.Hand.Concat(player.Graveyard).Concat(player.Resolving),
            c => c.InstanceId == original.InstanceId);
        Assert.Empty(player.Morale);
        Assert.Single(game.State.Events, e => e.Type == "effect-failed" && e.Text.Contains("覆盖位置已失效"));
        Assert.DoesNotContain(game.State.Events, e => e.Type is "counter-set" or "counter-replaced");
    }

    public static IEnumerable<object[]> PlainAttacks()
    {
        foreach (var id in EffectLifecycleInventoryTests.Build(Catalog).CardsWithoutAbilities)
        foreach (var actor in new[] { 0, 1 })
            yield return [id, actor];
    }

    [Theory]
    [MemberData(nameof(PlainAttacks))]
    public void UnblockedOrdinaryAttackNeverFailsCardResolution(string id, int actor)
    {
        var game = Create(actor);
        var player = game.State.Players[actor];
        var defender = game.State.Players[1 - actor];
        var attacker = Card(id, "attacker", actor);
        GiveMorale(player, attacker.Cost);
        player.Hand.Add(attacker);
        Send(game, actor, new("playCard", attacker.InstanceId, Row: 0, Slot: 1));
        Drain(game);
        CycleTurns(game);
        var hp = defender.Hp;
        var sequence = game.State.Events.Last().Sequence;
        Send(game, actor, new("attack", attacker.InstanceId, Target: new("master")));
        Drain(game);
        Assert.Equal(1, game.State.PendingDefense?.MasterDamage);
        Send(game, 1 - actor, new("resolveDefense", CardInstanceIds: []));
        Drain(game);
        Assert.Equal(hp - 1, defender.Hp);
        Assert.Null(game.State.PendingDefense);
        Assert.Empty(game.State.EffectStack);
        var events = game.State.Events.Where(e => e.Sequence > sequence).ToArray();
        Assert.Single(events, e => e.Type == "damage");
        Assert.Single(events, e => e.Type == "attack-ended");
        Assert.DoesNotContain(events, e => e.Type == "effect-failed" || e.EffectResultStatus == "failed"
            || e.PlayerLogSemantic?.OutcomeLabel.Contains("没有匹配的结算流程") == true);
    }
}
