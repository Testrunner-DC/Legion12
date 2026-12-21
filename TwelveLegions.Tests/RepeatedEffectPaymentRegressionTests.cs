using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class RepeatedEffectPaymentRegressionTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T01:00:00Z");

    private static L12GameEngine Create(int actor, string? master = null)
    {
        var basis = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            Name = "费用及重复结算", MasterId = master ?? basis.MasterId,
            CardIds = [.. basis.CardIds], MoraleIds = [.. basis.MoraleIds], SpecialIds = [],
        };
        var game = new L12GameEngine(Catalog, "repeat-payment", "LOCAL", 172166,
            ["甲", "乙"], [deck, deck], skipPreparation: true, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: 2, disasterMode: "none", utcNow: () => Now);
        game.State.PendingPrompts.Clear();
        game.State.ActivePlayer = actor;
        game.State.FirstPlayer = actor;
        game.State.Round = 3;
        game.State.TurnSerial = 5;
        game.State.Phase = L12Phase.Main;
        foreach (var p in game.State.Players)
        {
            foreach (var row in p.Field) Array.Clear(row);
            p.Hand.Clear();
            p.Graveyard.Clear();
            p.Library.Clear();
            p.Morale.Clear();
            p.MoraleDeck.Clear();
            for (int i = 0; i < 14; i++)
                p.Library.Add(Card("S01-0003", $"library-{p.PlayerIndex}-{i}", p.PlayerIndex));
        }
        return game;
    }

    private static void Fund(L12PlayerState player, int n)
    {
        for (int i = 0; i < n; i++)
            player.Morale.Add(new() { InstanceId = $"pay-{player.PlayerIndex}-{i}", CardId = "S01-01C1" });
    }

    private static void Drain(ref L12GameEngine game, params string[] prefer)
    {
        for (int i = 0; !Idle(game); i++)
        {
            Assert.True(i < 60);
            var q = Assert.Single(game.State.PendingPrompts);
            var pick = prefer.FirstOrDefault(s => q.ValidChoices.Contains(s))
                ?? (q.Kind == "response" ? "pass" : q.ValidChoices.FirstOrDefault());
            var ids = q.ValidChoices.Where(s => s is not ("skip" or "cancel")).Take(q.MinChoose).ToList();
            var cmd = Resolve(q, pick ?? string.Empty);
            if (q.Data.GetValueOrDefault("placementMode") == "all-bottom")
                cmd = cmd with { Choice = null, TopCardInstanceIds = [], BottomCardInstanceIds = ids };
            else if (q.MinChoose > 1 || q.Kind == "order")
                cmd = cmd with { Choice = null, CardInstanceIds = ids };
            RejectWithoutMutation(game, 1 - q.PlayerIndex, cmd);
            Send(ref game, q.PlayerIndex, cmd, true);
            RejectWithoutMutation(game, q.PlayerIndex, cmd);
        }
    }

    [Theory]
    [InlineData(0, false, true)]
    [InlineData(1, false, true)]
    [InlineData(0, true, true)]
    [InlineData(1, true, true)]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    public void ValkyrieChecksEffectiveFactionAndKeepsInfiltratorBattlefield(int actor, bool full, bool ring)
    {
        int other = 1 - actor;
        var g = Create(actor, "S01-03D1");
        var p = g.State.Players[actor];
        if (ring) p.Relic = Card("S02-0008", "ring", actor);
        if (full)
            for (int i = 0; i < 6; i++)
                p.Field[i / 3][i % 3] = Card("S01-0312", $"filler-{i}", actor);
        var spell = Card("S01-0318", "summon", actor);
        p.Hand.Add(spell);
        p.Graveyard.Add(Card("S01-0004", "spy", actor));
        p.Graveyard.Add(Card("S01-0312", "native", actor));
        Fund(p, spell.Cost);
        Send(ref g, actor, new("playCard", "summon"), true);
        var targets = Assert.Single(g.State.PendingPrompts);
        Assert.Equal(ring, targets.ValidChoices.Contains("spy"));
        if (!ring) RejectWithoutMutation(g, actor, Resolve(targets, "spy"));
        var target = ring ? "spy" : "native";
        Send(ref g, actor, Resolve(targets, target), true);
        if (ring && !full)
        {
            var selection = Assert.Single(g.State.PendingPrompts);
            Assert.Contains($"battlefield:{actor}", selection.ValidChoices);
            Assert.Contains($"battlefield:{other}", selection.ValidChoices);
        }
        Drain(ref g, $"battlefield:{other}", "0:0");
        var entered = g.State.Players[ring ? other : actor].Field[0][0];
        Assert.Equal(target, entered?.InstanceId);
        Assert.Equal(actor, entered!.OwnerIndex);
        Assert.DoesNotContain(g.State.Players[actor].Graveyard, c => c.InstanceId == target);
    }

    [Theory]
    [InlineData(0, "S01-0004", true, 0)]
    [InlineData(1, "S01-0004", false, 0)]
    [InlineData(0, "S01-0002", false, 1)]
    [InlineData(1, "S01-0002", true, 1)]
    [InlineData(0, "S01-0002", true, 2)]
    [InlineData(1, "S01-0002", false, 2)]
    [InlineData(0, "S01-0116", true, 0)]
    [InlineData(1, "S01-0116", false, 0)]
    [InlineData(0, "S02-0504", true, 0)]
    [InlineData(1, "S02-0504", false, 0)]
    public void DivinityRestrictsOnlyRecoveryToOlympusAndKeepsTheDeclaredBattlefield(
        int actor, string id, bool fromHand, int negateSegment)
    {
        var g = Create(actor, "S02-05D1");
        var p = g.State.Players[actor];
        int other = 1 - actor;
        int destination = id == "S01-0004" ? other : actor;
        for (int i = 0; i < 2; i++)
            p.Morale.Add(new() { CardId = "S02-05C1", InstanceId = $"god-{i}", IsGodPower = true });
        p.Graveyard.Add(Card("S02-0522", "recover", actor));
        p.Graveyard.Add(Card("S01-0003", "foreign", actor));
        p.Hand.Add(Card("S02-0501", "expensive", actor));
        (fromHand ? p.Hand : p.Graveyard).Add(Card(id, "unit", actor));
        if (negateSegment != 0)
        {
            var trap = Card("S01-0016", "defense", other);
            trap.Hidden = true;
            trap.SetRound = 1;
            g.State.Players[other].Field[1][1] = trap;
            g.State.Players[other].Hand.Add(Card("S01-0002", "discard", other));
        }
        Send(ref g, actor, new("activateAbility", $"master-{actor}", Ability: "divinityPower"), true);
        for (int i = 0; !Idle(g); i++)
        {
            Assert.True(i < 24);
            var q = Assert.Single(g.State.PendingPrompts);
            string choice;
            if (q.Kind == "response")
            {
                var flow = g.State.EffectStack.Single(s => s.StackItemId == q.StackItemId).Data.GetValueOrDefault("atomicFlow");
                choice = q.ValidChoices.Contains("defense") && (negateSegment == 1 && flow == "divinity-recover"
                    || negateSegment == 2 && flow == "divinity-entry") ? "defense" : "pass";
            }
            else if (q.ValidChoices.Contains("recover"))
            {
                Assert.DoesNotContain("foreign", q.ValidChoices);
                choice = "recover";
            }
            else if (q.ValidChoices.Contains("foreign"))
            {
                Assert.DoesNotContain("expensive", q.ValidChoices);
                Assert.Contains("unit", q.ValidChoices);
                choice = "unit";
            }
            else choice = new[] { "mode:recover", "unit", $"battlefield:{destination}", "0:0", "discard" }
                .FirstOrDefault(q.ValidChoices.Contains) ?? throw new Xunit.Sdk.XunitException(string.Join(",", q.ValidChoices));
            var command = Resolve(q, choice);
            RejectWithoutMutation(g, 1 - q.PlayerIndex, command);
            Send(ref g, q.PlayerIndex, command, true);
            RejectWithoutMutation(g, q.PlayerIndex, command);
        }
        p = g.State.Players[actor];
        Assert.Equal(negateSegment != 1, p.Hand.Any(c => c.InstanceId == "recover"));
        Assert.Equal(negateSegment != 0, g.State.Players[other].Graveyard.Any(c => c.InstanceId == "discard"));
        Assert.All(p.Morale, m => Assert.True(m.Tapped && !m.IsGodPower));
        if (negateSegment == 2)
        {
            Assert.Null(g.State.Players[destination].Field[0][0]);
            Assert.Contains(fromHand ? p.Hand : p.Graveyard, c => c.InstanceId == "unit");
        }
        else
        {
            var unit = g.State.Players[destination].Field[0][0];
            Assert.Equal("unit", unit?.InstanceId);
            Assert.Equal(actor, unit!.OwnerIndex);
            Assert.DoesNotContain(p.Hand.Concat(p.Graveyard), c => c.InstanceId == "unit");
        }
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    [InlineData(0, false, true)]
    [InlineData(1, false, true)]
    [InlineData(0, true, false)]
    [InlineData(1, true, false)]
    [InlineData(0, true, true)]
    [InlineData(1, true, true)]
    public void InfiltratorEntryBelongsToBattlefieldControllerButOwnerPaysAndDraws(
        int owner, bool across, bool counter)
    {
        int controller = across ? 1 - owner : owner;
        int responder = 1 - controller;
        var g = Create(owner);
        var spy = Card("S01-0004", "spy", owner);
        g.State.Players[owner].Hand.Add(spy);
        Fund(g.State.Players[owner], spy.Cost + 2);
        foreach (var p in g.State.Players)
        {
            var pit = Card("S01-0018", $"pit-{p.PlayerIndex}", p.PlayerIndex);
            pit.Hidden = true;
            pit.SetRound = 1;
            p.Field[1][0] = pit;
        }

        Send(ref g, owner, new("playCard", "spy", Row: 0, Slot: 0, TargetPlayerIndex: controller), true);
        var entry = Assert.Single(g.State.EffectStack);
        Assert.Equal("enter", entry.Trigger);
        Assert.Equal(controller, entry.Controller);
        bool offered = false;
        for (int i = 0; !Idle(g); i++)
        {
            Assert.True(i < 12);
            var q = Assert.Single(g.State.PendingPrompts);
            Assert.DoesNotContain($"pit-{controller}", q.ValidChoices);
            bool mayRespond = q.ValidChoices.Contains($"pit-{responder}");
            if (mayRespond)
            {
                Assert.Equal(responder, q.PlayerIndex);
                Assert.False(offered);
                offered = true;
            }
            var command = Resolve(q, mayRespond && counter ? $"pit-{responder}" : "pass");
            RejectWithoutMutation(g, 1 - q.PlayerIndex, command);
            Send(ref g, q.PlayerIndex, command, true);
            RejectWithoutMutation(g, q.PlayerIndex, command);
        }
        Assert.True(offered);
        Assert.Equal(2, g.State.Players[owner].Morale.Count(c => !c.Tapped));
        Assert.Equal(owner, g.State.Players[controller].Field[0][0]!.OwnerIndex);
        Assert.Equal(!counter, g.State.Players[controller].Field[0][0]!.Tapped);
        Assert.Equal(counter, g.State.Players[responder].Graveyard.Any(c => c.InstanceId == $"pit-{responder}"));
        Assert.True(g.State.Players[controller].Field[1][0]!.Hidden);

        Send(ref g, owner, new("activateAbility", "spy", Ability: "destroyInfiltrator"), true);
        Drain(ref g);
        Assert.Null(g.State.Players[controller].Field[0][0]);
        Assert.Single(g.State.Players[owner].Graveyard, c => c.InstanceId == "spy");
        Assert.Single(g.State.Players[owner].Hand);
        Assert.Empty(g.State.Players[1 - owner].Hand);
        Assert.DoesNotContain(g.State.Players[owner].Morale, m => !m.Tapped);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void StrategicTransferPaysBeforeNegationAndPtolemyOnlyRepeatsBuff(int actor, bool negate)
    {
        var g = Create(actor);
        int foe = 1 - actor;
        var p = g.State.Players[actor];
        Fund(p, 4);
        p.Field[0][0] = Card("S01-0004", "return", foe);
        p.Field[0][1] = Card("S01-0001", "buff", actor);
        p.Hand.Add(Card("S01-0009", "transfer", actor));
        p.Hand.Add(Card("S01-0211", "ptolemy", actor));
        g.State.Players[foe].Hand.Add(Card("S01-0003", "payment", foe));
        SetCounter(g, foe, "S01-0016", "defense");
        int baseTroops = p.Field[0][1]!.BaseTroops;
        Send(ref g, actor, new("playCard", "transfer"), true);
        foreach (var id in new[] { "return", "buff" })
            Send(ref g, actor, Resolve(Assert.Single(g.State.PendingPrompts), id), true);
        Assert.Null(g.State.Players[actor].Field[0][0]);
        Assert.Single(g.State.Players[foe].Hand, c => c.InstanceId == "return");
        var stack = Assert.Single(g.State.EffectStack);
        Assert.Equal(new[] { "buff" }, stack.Targets);
        Drain(ref g, negate ? "defense" : "pass", "payment");
        p = g.State.Players[actor];
        int after = baseTroops + (negate ? 0 : 2000);
        Assert.Equal(after, p.Field[0][1]!.CurrentTroops);
        Assert.Single(g.State.Players[foe].Hand, c => c.InstanceId == "return");
        Assert.Equal(negate, g.State.Players[foe].Graveyard.Any(c => c.InstanceId == "defense"));
        Send(ref g, actor, new("playCard", "ptolemy", Row: 0, Slot: 0), true);
        Drain(ref g, "buff");
        p = g.State.Players[actor];
        Assert.Equal("ptolemy", p.Field[0][0]?.InstanceId);
        Assert.Equal(after + 2000, p.Field[0][1]?.CurrentTroops);
        Assert.Single(p.Graveyard, c => c.CardId == "S01-0009");
        Assert.Single(g.State.Players[foe].Hand, c => c.InstanceId == "return");
    }

    [Theory]
    [InlineData(0, "S01-0013")]
    [InlineData(1, "S01-0013")]
    [InlineData(0, "S02-0405")]
    [InlineData(1, "S02-0405")]
    public void PtolemyRepeatsRevealBeforeAnyDependentChoice(int actor, string id)
    {
        var g = Create(actor);
        var p = g.State.Players[actor];
        Fund(p, 4);
        p.Hand.Add(Card(id, "origin", actor));
        p.Hand.Add(Card("S01-0211", "ptolemy", actor));
        g.State.Players[1 - actor].Hand.Add(Card("S01-0003", "shuffle", 1 - actor));
        p.Library[0] = Card("S01-0403", "first", actor);
        p.Library[5] = Card("S01-0403", "second", actor);
        Send(ref g, actor, new("playCard", "origin"), true);
        Drain(ref g, "mode:none");
        if (id == "S02-0405") Assert.Contains(g.State.Players[actor].Hand, c => c.InstanceId == "first");
        Send(ref g, actor, new("playCard", "ptolemy", Row: 0, Slot: 0), true);
        Drain(ref g, "mode:use", "shuffle");
        p = g.State.Players[actor];
        Assert.All(p.Morale, c => Assert.True(c.Tapped));
        Assert.Single(p.Graveyard, c => c.CardId == id);
        if (id == "S02-0405")
            Assert.Contains(p.Hand, c => c.InstanceId == "second");
        else
        {
            Assert.Equal(2, g.State.Events.Count(e => e.Text.Contains("前线侦查查看对方全部")));
            Assert.Empty(g.State.Players[1 - actor].Hand);
            Assert.Contains(g.State.Players[1 - actor].Library, c => c.InstanceId == "shuffle");
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(1, false)]
    public void OpposingPlayerCanPayToDestroyInfiltratorOnItsOwnersField(int actor, bool manual)
    {
        int owner = 1 - actor;
        var g = Create(owner);
        var p = g.State.Players[owner];
        var spy = Card("S01-0004", "spy", owner);
        p.Hand.Add(spy);
        Fund(p, spy.Cost);
        Fund(g.State.Players[actor], 2);
        Send(ref g, owner, new("playCard", "spy", Row: 0, Slot: 0), true);
        Drain(ref g);
        Send(ref g, owner, new("endTurn"), true);
        Drain(ref g);
        if (manual) g.State.Players[actor].TemporaryMorale = 1;
        int before = g.State.Players[owner].Hand.Count;
        Send(ref g, actor, new("activateAbility", "spy", Ability: "destroyInfiltrator"), true);
        if (manual) Assert.Contains(g.State.PendingPrompts, q => q.Kind == "resource-payment");
        Drain(ref g);
        Assert.Single(g.State.Players[owner].Graveyard, c => c.InstanceId == "spy");
        Assert.Equal(before + 1, g.State.Players[owner].Hand.Count);
        Assert.DoesNotContain(g.State.Players[actor].Graveyard, c => c.InstanceId == "spy");
        Assert.Equal(manual ? 1 : 0, g.State.Players[actor].TemporaryMorale + g.State.Players[actor].Morale.Count(c => !c.Tapped));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PalacePaysZeroWithoutReturningOrTriggeringMorale(int actor)
    {
        var g = Create(actor, "S01-01D1");
        g.State.Players[1 - actor].Field[0][0] = Card("S02-0201", "beetle", 1 - actor);
        Send(ref g, actor, new("activateAbility", $"master-{actor}", Ability: "palaceExchange"), true);
        Drain(ref g, "mode:none", "beetle");
        Assert.Null(g.State.Players[1 - actor].Field[0][0]);
        Assert.True(g.State.Players[actor].MasterTapped);
        Assert.Equal(0, g.State.Players[actor].ReturnedMoraleThisTurn);
    }

    [Theory]
    [InlineData(0, true, 4)]
    [InlineData(1, true, 4)]
    [InlineData(0, false, 3)]
    [InlineData(1, false, 3)]
    public void CanuteCannotQueueUnpayableBjornOrStrandHisDeclaration(int actor, bool full, int count)
    {
        var g = Create(actor);
        var p = g.State.Players[actor];
        Fund(p, 7);
        p.Hand.Add(Card("S02-0303", "canute", actor));
        p.Graveyard.Add(Card("S01-0305", "bjorn", actor));
        for (int i = 0; i < count; i++) p.Graveyard.Add(Card("S01-0003", $"cost-{i}", actor));
        if (full)
            for (int i = 1; i < 6; i++) p.Field[i / 3][i % 3] = Card("S01-0001", $"ally-{i}", actor);
        int hp = p.Hp;
        Send(ref g, actor, new("playCard", "canute", Row: 0, Slot: 0), true);
        Drain(ref g, "no", "mode:use", "bjorn");
        Assert.Equal(hp, g.State.Players[actor].Hp);
        Assert.Equal(count + 1, g.State.Players[actor].Graveyard.Count);
        Assert.DoesNotContain(g.State.Events, e => e.Type == "stack-push" && e.Cards.Any(c => c.InstanceId == "bjorn"));
        Assert.True(g.Handle(actor, new L12Command("endTurn")).Accepted);
    }


    private static void SetCounter(L12GameEngine game, int owner, string cardId, string instanceId)
    {
        var card = Card(cardId, instanceId, owner); card.Hidden = true; card.SetRound = 0;
        game.State.Players[owner].Field[1][0] = card;
    }

    private static L12CardInstance Card(string id, string instance, int owner, int? troops = null)
    {
        var d = Catalog.Cards[id];
        return new() { CardId = id, InstanceId = instance, OwnerIndex = owner, Name = d.NameZh, CardType = d.CardType,
            IsCounterTactic = d.IsCounterTactic, Faction = d.Faction, ImageUrl = d.ImageUrl,
            Cost = d.Cost ?? 0, HasPrintedCost = d.Cost.HasValue, EffectText = d.Effect, Traits = [.. d.Traits],
            Profession = d.Profession, EffectiveProfession = d.Profession, BaseTroops = troops ?? d.Troops ?? 0,
            Troops = troops ?? d.Troops ?? 0, DisasterLevel = d.DisasterLevel ?? 0, TrialValue = d.TrialValue ?? 0, SummonRound = -1 };
    }

    private static L12Command Resolve(L12Prompt p, string choice) => new("resolvePrompt", PromptId: p.PromptId,
        Choice: choice, ActivationId: p.ActivationId, SourceInstanceId: p.SourceInstanceId, SourceCardId: p.SourceCardId,
        Step: p.Step, CreatedRevision: p.CreatedRevision, Controller: p.Controller);

    private static void Send(ref L12GameEngine game, int player, L12Command command, bool restore)
    {
        var result = game.Handle(player, command); Assert.True(result.Accepted, result.Error);
        if (!restore) return;
        var raw = game.SerializeFullState(); var hash = game.ComputeStateHash(); var revision = game.State.Revision;
        game = L12GameEngine.RestoreCheckpoint(Catalog, raw, game.RandomState!.Value, game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false, utcNow: () => Now);
        Assert.Equal(raw, game.SerializeFullState()); Assert.Equal(hash, game.ComputeStateHash()); Assert.Equal(revision, game.State.Revision);
    }

    private static void RejectWithoutMutation(L12GameEngine game, int actor, L12Command command)
    {
        var raw = game.SerializeFullState(); var hash = game.ComputeStateHash();
        var random = game.RandomState; var sequence = game.CardFactSignalSequence;
        Assert.False(game.Handle(actor, command).Accepted);
        Assert.Equal(raw, game.SerializeFullState()); Assert.Equal(hash, game.ComputeStateHash());
        Assert.Equal(random, game.RandomState); Assert.Equal(sequence, game.CardFactSignalSequence);
    }

    private static bool Idle(L12GameEngine game) => game.State.PendingPrompts.Count == 0 && game.State.PendingDefense is null
        && game.State.EffectStack.Count == 0 && game.State.DeferredEffectStack.Count == 0 && game.State.PendingActivations.Count == 0
        && game.State.PendingTriggerBatches.Count == 0 && game.State.PendingTriggerStackCandidates.Count == 0
        && game.State.ResponseWindow is null && !game.State.IsResolvingStack;
}
