using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class StackedModifierRegressionTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T01:00:00Z");

    private static L12GameEngine Create(int actor, string? master = null)
    {
        var basis = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            Name = "叠加与重登", MasterId = master ?? basis.MasterId,
            CardIds = [.. basis.CardIds], MoraleIds = [.. basis.MoraleIds], SpecialIds = [],
        };
        var game = new L12GameEngine(Catalog, "stacked-modifiers", "LOCAL", 172166,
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
            if (game.State.PendingPrompts.Count == 0 && game.State.Phase == L12Phase.Defense) return;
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
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void TenkaStacksAttackAndRemovesOnlyTheCombatBonus(int actor, bool repeat)
    {
        var g = Create(actor);
        var p = g.State.Players[actor];
        p.Field[0][0] = Card("S02-0402", "attacker", actor);
        int printed = p.Field[0][0]!.Troops;
        CastTwice(ref g, actor, "S02-0406", "mode:front-attack", repeat);
        var view = System.Text.Json.JsonSerializer.Serialize(g.SnapshotFor(actor).Players[actor],
            new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        Assert.Equal(printed, g.State.Players[actor].Field[0][0]!.Troops);
        Send(ref g, actor, new("attack", "attacker", Target: new("master")), true);
        Assert.Equal(printed + 2000, g.State.Players[actor].Field[0][0]!.Troops);
        Assert.Contains("前排进攻时兵力＋2000", view);
        FinishCombat(ref g, actor);
        Assert.Equal(printed, g.State.Players[actor].Field[0][0]!.Troops);
        Send(ref g, actor, new("endTurn"), true);
        Drain(ref g);
        Assert.DoesNotContain(g.State.Players[actor].UsedAbilities, k => k.StartsWith("s2-tenka-front-attack:"));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void TenkaConsumesOneFreeStepPerSuccessfulMovePerInstance(int actor, bool repeat)
    {
        var g = Create(actor);
        var p = g.State.Players[actor];
        p.Field[0][0] = Card("S02-0402", "unit", actor);
        p.Field[0][2] = Card("S02-0402", "unit2", actor);
        CastTwice(ref g, actor, "S02-0406", "mode:free-move", repeat);
        Assert.DoesNotContain(g.State.Players[actor].Morale, m => !m.Tapped);
        foreach (var (key, slot) in new[] { ("unit", 0), ("unit2", 2) })
        {
            RejectWithoutMutation(g, actor, new("move", key, Row: 1, Slot: 1));
            Send(ref g, actor, new("move", key, Row: 0, Slot: 1), true);
            Send(ref g, actor, new("move", key, Row: 0, Slot: slot), true);
            RejectWithoutMutation(g, actor, new("move", key, Row: 0, Slot: 1));
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void FortuneStacksTheDiscountOnOnlyTheNextUesugi(int actor, bool repeat)
    {
        var g = Create(actor);
        var p = g.State.Players[actor];
        p.Hand.Add(Card("S01-0403", "first", actor));
        p.Hand.Add(Card("S01-0403", "second", actor));
        CastTwice(ref g, actor, "S02-0405", "skip", repeat, 2);
        Send(ref g, actor, new("playCard", "first", Row: 0, Slot: 0), true);
        Drain(ref g);
        Assert.True(g.State.Players[actor].Field[0][0]!.HasCharge);
        Assert.DoesNotContain(g.State.Players[actor].Morale, m => !m.Tapped);
        Assert.DoesNotContain(g.State.Players[actor].UsedAbilities, k => k.StartsWith("s2-fortune-next-uesugi"));
        RejectWithoutMutation(g, actor, new("playCard", "second", Row: 0, Slot: 1));
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    [InlineData(0, true, false)]
    [InlineData(1, true, false)]
    [InlineData(0, false, true)]
    [InlineData(1, true, true)]
    public void HuntersGiftStacksNumbersButShockResolvesOnce(int actor, bool shock, bool repeat)
    {
        var g = Create(actor);
        var p = g.State.Players[actor];
        p.Field[0][0] = Card("ST05-09", "unit", actor);
        p.Field[0][1] = Card("ST05-09", "other", actor);
        var enemy = g.State.Players[1 - actor];
        enemy.Field[0][0] = Card("S01-0001", "victim", 1 - actor);
        enemy.Field[0][1] = Card("S01-0001", "neighbor", 1 - actor, 8000);
        int printed = p.Field[0][0]!.Troops;
        CastTwice(ref g, actor, "ST05-10", shock ? "mode:shock" : "mode:ranged", repeat);
        var other = g.State.Players[actor].Field[0][1]!;
        Assert.Equal(0, other.ShockDamageBonus + other.AttackOnlyTroopsBonus);
        Send(ref g, actor, new("attack", "unit", Target: new("legion", "victim")), true);
        if (!shock) Assert.Equal(printed + 4000, g.State.Players[actor].Field[0][0]!.Troops);
        FinishCombat(ref g, actor);
        var neighbor = g.State.Players[1 - actor].Field[0][1]!;
        Assert.Equal(shock ? 2000 : 6000, neighbor.Troops);
        Assert.Single(neighbor.TimedModifiers);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ValhallaIncludesLaterDrawsAndReturnsButExpiresAtTurnEnd(int actor)
    {
        var g = Create(actor, "S01-03D1");
        var p = g.State.Players[actor];
        Fund(p, 10);
        p.Library[0] = Card("S01-0312", "drawn", actor);
        p.Hand.Add(Card("S02-0014", "draw", actor));
        p.Hand.Add(Card("S01-0009", "transfer", actor));
        p.Hand.Add(Card("S01-0312", "initial", actor));
        p.Hand.Add(Card("S01-0312", "unplayed", actor));
        p.Field[0][0] = Card("S01-0312", "returned", actor);
        p.Field[0][1] = Card("S02-0402", "buff", actor);
        Send(ref g, actor, new("activateAbility", $"master-{actor}", Ability: "valhallaDiscount"), true);
        Drain(ref g);
        Send(ref g, actor, new("playCard", "draw"), true);
        Drain(ref g);
        Send(ref g, actor, new("playCard", "transfer"), true);
        foreach (var id in new[] { "returned", "buff" })
            Send(ref g, actor, Resolve(Assert.Single(g.State.PendingPrompts), id), true);
        Drain(ref g);
        foreach (var (key, slot) in new[] { ("initial", 0), ("drawn", 2), ("returned", 3) })
        {
            Send(ref g, actor, new("playCard", key, Row: slot / 3, Slot: slot % 3), true);
            Drain(ref g);
            Assert.Equal(3, g.State.Players[actor].Field[slot / 3][slot % 3]!.CurrentCost);
        }
        Assert.DoesNotContain(g.State.Players[actor].Morale, m => !m.Tapped);
        Send(ref g, actor, new("endTurn"), true);
        Drain(ref g);
        Send(ref g, 1 - actor, new("endTurn"), true);
        Drain(ref g);
        var hand = System.Text.Json.JsonSerializer.SerializeToElement(g.SnapshotFor(actor).Players[actor],
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)).GetProperty("hand");
        Assert.Equal(3, hand.EnumerateArray().Single(c => c.GetProperty("instanceId").GetString() == "unplayed")
            .GetProperty("playCost").GetInt32());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    public void RemovingOneHannibalAndReplayingItChangesOnlyItsOwnAura(int actor, int side)
    {
        var g = Create(actor);
        var p = g.State.Players[actor];
        Fund(p, 10);
        p.Field[0][1] = Card("S02-0402", "center", actor);
        int printed = p.Field[0][1]!.Troops;
        p.Hand.Add(Card("S01-0009", "shift", actor));
        foreach (int slot in new[] { 0, 2 }) p.Hand.Add(Card("S02-0516", $"aura-{slot}", actor));
        foreach (int slot in new[] { 0, 2 })
        {
            Send(ref g, actor, new("playCard", $"aura-{slot}", Row: 0, Slot: slot), true);
            Drain(ref g);
        }
        Assert.Equal(printed + 2000, g.State.Players[actor].Field[0][1]!.Troops);
        Send(ref g, actor, new("playCard", "shift"), true);
        foreach (var id in new[] { $"aura-{side}", "center" })
            Send(ref g, actor, Resolve(Assert.Single(g.State.PendingPrompts), id), true);
        Assert.Equal(printed + 1000, g.State.Players[actor].Field[0][1]!.Troops);
        Drain(ref g);
        Assert.Equal(printed + 3000, g.State.Players[actor].Field[0][1]!.Troops);
        Send(ref g, actor, new("playCard", $"aura-{side}", Row: 0, Slot: side), true);
        Drain(ref g);
        Assert.Equal(printed + 4000, g.State.Players[actor].Field[0][1]!.Troops);
        Send(ref g, actor, new("endTurn"), true);
        Drain(ref g);
        Assert.Equal(printed + 2000, g.State.Players[actor].Field[0][1]!.Troops);
    }

    private static void FinishCombat(ref L12GameEngine g, int actor)
    {
        Drain(ref g, "mode:none", "no");
        if (g.State.Phase != L12Phase.Defense) return;
        Send(ref g, 1 - actor, new("resolveDefense"), true);
        Drain(ref g, "mode:none", "no");
    }

    private static void CastTwice(ref L12GameEngine g, int actor, string id, string mode, bool repeat, int extra = 0)
    {
        var p = g.State.Players[actor];
        var first = Card(id, "spell1", actor);
        var second = Card(repeat ? "S01-0211" : id, "spell2", actor);
        Fund(p, first.Cost + second.Cost + extra);
        p.Hand.Add(first);
        p.Hand.Add(second);
        foreach (var source in new[] { first, second })
        {
            Send(ref g, actor, new("playCard", source.InstanceId, Row: 1, Slot: 2), true);
            Drain(ref g, mode, "unit");
        }
    }

    [Theory]
    [InlineData(0, "mode:ranged")]
    [InlineData(1, "mode:ranged")]
    [InlineData(0, "mode:shock")]
    [InlineData(1, "mode:shock")]
    [InlineData(0, "athena")]
    [InlineData(1, "athena")]
    public void PromotionRetainsGrantedValuesAndTheirExpiry(int actor, string mode)
    {
        var g = Create(actor, "ST05-M1");
        var p = g.State.Players[actor];
        p.Field[0][0] = Card("S02-0508", "unit", actor);
        p.Hand.Add(Card("S02-0507", "promoted", actor));
        p.Morale.Add(new() { CardId = "ST05-C1", InstanceId = "power", IsGodPower = mode != "athena" });
        if (mode == "athena")
        {
            p.Hand.Add(Card("ST01-01", "cost", actor));
            Send(ref g, actor, new("activateAbility", $"master-{actor}", Ability: "athenaFrontBuff"), true);
            Drain(ref g, "cost", "power", "unit");
            Assert.Equal(1, g.State.Players[actor].Field[0][0]!.MasterAttackDamageBonus);
        }
        else
        {
            p.TemporaryMorale = 1;
            p.Hand.Add(Card("ST05-10", "gift", actor));
            Send(ref g, actor, new("playCard", "gift"), true);
            Drain(ref g, mode, "unit", "temporary:0");
        }
        Send(ref g, actor, new("playCard", "promoted"), true);
        Drain(ref g, "unit", "no", "mode:none");
        var top = g.State.Players[actor].Field[0][0]!;
        Assert.Equal("promoted", top.InstanceId);
        if (mode == "athena")
        {
            int hp = g.State.Players[1 - actor].Hp;
            Send(ref g, actor, new("attack", "promoted", Target: new("master")), true);
            FinishCombat(ref g, actor);
            Assert.Equal(hp - 2, g.State.Players[1 - actor].Hp);
        }
        else if (mode == "mode:shock")
        {
            Assert.Equal(2000, top.ShockDamageBonus);
            Assert.Equal(g.State.TurnSerial, top.ShockDamageBonusUntilTurn);
        }
        else
        {
            int troops = top.Troops;
            Send(ref g, actor, new("attack", "promoted", Target: new("master")), true);
            Assert.Equal(troops + 2000, g.State.Players[actor].Field[0][0]!.Troops);
            FinishCombat(ref g, actor);
        }
        Send(ref g, actor, new("endTurn"), true);
        Drain(ref g);
        top = g.State.Players[actor].Field[0][0]!;
        Assert.Equal(0, top.ShockDamageBonus + top.AttackOnlyTroopsBonus + top.MasterAttackDamageBonus);
    }
    [Theory]
    [InlineData(0, "S01-04M2", "frontBuff")]
    [InlineData(1, "S01-04M2", "frontBuff")]
    [InlineData(0, "S01-04D1", "yomiDiscount")]
    [InlineData(1, "S01-04D1", "yomiDiscount")]
    [InlineData(0, "S01-03D1", "valhallaDiscount")]
    [InlineData(1, "S01-03D1", "valhallaDiscount")]
    public void ResetGrantsAnotherUseWithoutOverwritingTheFirst(int actor, string master, string ability)
    {
        var g = Create(actor, master);
        var p = g.State.Players[actor];
        p.Relic = Card("S02-0104", "reset", actor);
        p.Field[0][0] = Card("S02-0402", "unit", actor);
        var recruit = ability == "valhallaDiscount" ? "S01-0312" : "S01-0403";
        var first = Card(recruit, "first", actor);
        var second = Card(recruit, "second", actor);
        p.Hand.Add(first);
        p.Hand.Add(second);
        Fund(p, ability == "frontBuff" ? 3 : ability == "yomiDiscount" ? 3 : (first.Cost - 2) * 2 + 1);
        for (int i = 0; i < 2; i++)
        {
            if (i == 1)
            {
                Send(ref g, actor, new("activateAbility", "reset", Ability: "shennongReset"), true);
                Drain(ref g, ability);
            }
            Send(ref g, actor, new("activateAbility", $"master-{actor}", Ability: ability), true);
            Drain(ref g, "unit");
        }
        if (ability == "frontBuff")
        {
            int printed = g.State.Players[actor].Field[0][0]!.Troops;
            Send(ref g, actor, new("attack", "unit", Target: new("master")), true);
            Assert.Equal(printed + 4000, g.State.Players[actor].Field[0][0]!.Troops);
            FinishCombat(ref g, actor);
            Assert.Equal(printed, g.State.Players[actor].Field[0][0]!.Troops);
        }
        else
        {
            Send(ref g, actor, new("playCard", "first", Row: 0, Slot: 1), true);
            Drain(ref g);
            if (ability == "valhallaDiscount")
            {
                Send(ref g, actor, new("playCard", "second", Row: 0, Slot: 2), true);
                Drain(ref g);
            }
            Assert.DoesNotContain(g.State.Players[actor].Morale, m => !m.Tapped);
        }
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
