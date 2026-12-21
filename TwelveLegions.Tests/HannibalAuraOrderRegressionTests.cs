using System.Reflection;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Tests;

public sealed class HannibalAuraOrderRegressionTests(ITestOutputHelper output)
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T01:00:00Z");

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, false, true)]
    [InlineData(0, true, true)]
    [InlineData(1, true, false)]
    public void DeckCopyNumberCannotDecideSurvivalAfterOneHannibalMoves(int actor, bool combat, bool restore)
    {
        foreach (int side in new[] { 0, 2 })
        {
            var first = Play(actor, combat, restore, side, leftNumber: 2, rightNumber: 10);
            var swapped = Play(actor, combat, restore, side, leftNumber: 10, rightNumber: 2);
            Assert.Equal(first, swapped);
            Assert.Equal(3000, first.AfterMove);
            Assert.Equal(1000, first.AfterAttack);
        }
    }

    private (int AfterMove, int? AfterAttack) Play(int actor, bool combat, bool restore, int side, int leftNumber, int rightNumber)
    {
        int owner = 1 - actor;
        var left = $"p{owner}-c{leftNumber}";
        var right = $"p{owner}-c{rightNumber}";
        var game = Create(owner);
        var defender = game.State.Players[owner];
        defender.Field[0][1] = Card("S01-0003", "center", owner);
        defender.Hand.Add(Card("S02-0516", left, owner));
        defender.Hand.Add(Card("S02-0516", right, owner));
        var attacker = game.State.Players[actor];
        attacker.Hand.Add(Card("S01-0010", "orders", actor));
        attacker.Field[1][1] = Card("S01-0003", "finisher", actor);
        if (combat)
            attacker.Field[1][0] = Card("S02-0514", "plato", actor);
        else
        {
            attacker.Relic = Card("S02-0205", "scarab", actor);
            attacker.Hand.Add(Card("S01-0002", "discard", actor));
        }
        game.State.Revision++;

        L12CardInstance? Center() => game.State.Players[owner].Field[0][1];
        void Send(int player, L12Command command)
        {
            var result = game.Handle(player, command);
            output.WriteLine($"左={left} 右={right} P{player} {command.Type} {command.CardInstanceId} " +
                $"{command.Choice ?? string.Join(",", command.CardInstanceIds ?? [])} 中央兵力={Center()?.Troops.ToString() ?? "离场"}");
            Assert.True(result.Accepted, $"{command.Type}: {result.Error}");
            if (restore) game = Restore(game);
        }

        void Resolve(string? choice, List<string>? ids = null)
        {
            var p = Assert.Single(game.State.PendingPrompts);
            Send(p.PlayerIndex, new("resolvePrompt", PromptId: p.PromptId, Choice: choice, CardInstanceIds: ids,
                ActivationId: p.ActivationId, SourceInstanceId: p.SourceInstanceId, SourceCardId: p.SourceCardId,
                Step: p.Step, CreatedRevision: p.CreatedRevision, Controller: p.Controller));
        }

        void Pass()
        {
            for (int i = 0; game.State.PendingPrompts.Count > 0; i++)
            {
                Assert.True(i < 12);
                Assert.Equal("response", Assert.Single(game.State.PendingPrompts).Kind);
                Resolve("pass");
            }
        }

        void Attack(string id)
        {
            Send(actor, new("attack", id, Target: new("legion", "center")));
            Pass();
            if (game.State.Phase == L12Phase.Defense)
                Send(owner, new("resolveDefense"));
            Pass();
            Assert.Null(game.State.PendingDefense);
        }

        Send(owner, new("playCard", left, Row: 0, Slot: 0));
        Pass();
        Assert.Equal(3000, Center()!.Troops);
        Send(owner, new("playCard", right, Row: 0, Slot: 2));
        Pass();
        Send(owner, new("endTurn"));
        Pass();
        Assert.Equal(4000, Center()!.Troops);
        if (combat) Attack("plato");
        else
        {
            Send(actor, new("activateAbility", "scarab", Ability: "scarabDebuff"));
            Resolve("discard");
            Resolve(null, ["center"]);
            Pass();
            Assert.Contains(game.State.Players[actor].Graveyard, c => c.InstanceId == "discard");
        }
        Assert.Equal(3000, Center()!.Troops);
        Send(actor, new("playCard", "orders"));
        Resolve(null, [side == 0 ? left : right]);
        Pass();
        Assert.Equal(side == 0 ? left : right, game.State.Players[owner].Field[1][side]?.InstanceId);
        Assert.Equal(side == 0 ? right : left, game.State.Players[owner].Field[0][2 - side]?.InstanceId);
        int afterMove = Center()!.Troops;
        Attack("finisher");
        int? afterAttack = Center()?.Troops;
        if (afterAttack is null)
            Assert.Contains(game.State.Players[owner].Graveyard, c => c.InstanceId == "center");
        else Assert.Equal(afterMove - 2000, afterAttack.Value);
        output.WriteLine($"左={left} 右={right} 位移后={afterMove} 再受2000后={afterAttack?.ToString() ?? "阵亡"}");
        return (afterMove, afterAttack);
    }

    [Theory]
    [InlineData(0, 0, 3000)]
    [InlineData(250, 0, 3000)]
    [InlineData(750, 750, 2500)]
    [InlineData(750, 1500, 1750)]
    public void LosingOneAuraRemovesOnlyItsUnspentShare(int reduction, int damage, int expected)
    {
        var game = Create(1);
        var field = game.State.Players[1].Field;
        field[0][0] = Card("S02-0516", "left", 1);
        field[0][2] = Card("S02-0516", "right", 1);
        var center = field[0][1] = Card("S01-0003", "center", 1);
        game.State.Revision++;
        _ = game.SnapshotFor(1);
        Assert.Equal(4000, center.Troops);
        if (reduction > 0) Reduce(game, center, reduction, "debuff");
        L12DerivedStats.ApplyTroopsDamage(center, damage);
        MoveAura(game, 2, 0, 1);
        Assert.Equal(expected, center.Troops);
        game = Restore(game);
        Assert.Equal(expected, game.State.Players[1].Field[0][1]!.Troops);
        MoveAura(game, 2, 1, 0);
        Assert.Equal(expected + 1000, game.State.Players[1].Field[0][1]!.Troops);
    }

    [Theory]
    [InlineData("p1-c10", "p1-c2")]
    [InlineData("p1-c2", "p1-c10")]
    public void APartialLossRetiresDamageThenNewestReductionAndDoesNotRefundTheLostShare(string left, string right)
    {
        var game = Create(0);
        var field = game.State.Players[1].Field;
        field[0][0] = Card("S02-0516", left, 1);
        field[0][2] = Card("S02-0516", right, 1);
        var center = field[0][1] = Card("S02-0519", "sparta", 1);
        game.State.Revision++;
        _ = game.SnapshotFor(0);
        Assert.Equal(7000, center.Troops);
        Reduce(game, center, 500, "older");
        Reduce(game, center, 1000, "newer");
        L12DerivedStats.ApplyTroopsDamage(center, 250);
        MoveAura(game, 0, 0, 1);
        game = Restore(game);
        center = game.State.Players[1].Field[0][1]!;
        Assert.Equal(5250, center.Troops);
        Assert.Equal(750, center.ContinuousTroopsBonusConsumed);
        var older = center.TimedModifiers.Single(m => m.Source == "older");
        var newer = center.TimedModifiers.Single(m => m.Source == "newer");
        var share = Assert.Single(newer.TroopsReduction!.Absorptions);
        Assert.Equal(1000, share.Amount);
        Assert.Equal(250, share.RestorableAmount);
        Assert.Equal(500, Assert.Single(older.TroopsReduction!.Absorptions).RestorableAmount);
        MoveAura(game, 0, 1, 0);
        Assert.Equal(6250, center.Troops);
        Cancel(game, center, newer);
        Assert.Equal(6500, center.Troops);
        Cancel(game, center, older);
        Assert.Equal(7000, center.Troops);
        Assert.Equal(0, Restore(game).State.Players[1].Field[0][1]!.ContinuousTroopsBonusConsumed);
    }

    private static void MoveAura(L12GameEngine game, int slot, int from, int to)
    {
        var field = game.State.Players[1].Field;
        field[to][slot] = field[from][slot];
        field[from][slot] = null;
        game.State.Revision++;
        _ = game.SnapshotFor(0);
    }

    // 仅构造卡面无法单独提供的部分额度，走与正式负层相同的登记和撤销入口。
    private static void Reduce(L12GameEngine game, L12CardInstance card, int amount, string source)
        => typeof(L12GameEngine).GetMethod("AddTimedModifier", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(game, [card, -amount, 0, game.State.TurnSerial, source, null]);

    private static void Cancel(L12GameEngine game, L12CardInstance card, L12TimedModifier modifier)
    {
        typeof(L12GameEngine).GetMethod("CancelTroopsReduction", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(game, [card, modifier]);
        card.TimedModifiers.Remove(modifier);
        game.State.Revision++;
    }

    private static L12GameEngine Restore(L12GameEngine game)
    {
        var raw = game.SerializeFullState();
        var hash = game.ComputeStateHash();
        var restored = L12GameEngine.RestoreCheckpoint(Catalog, raw, game.RandomState!.Value, game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false, utcNow: () => Now);
        Assert.Equal(raw, restored.SerializeFullState());
        Assert.Equal(hash, restored.ComputeStateHash());
        return restored;
    }

    private static L12GameEngine Create(int owner)
    {
        var game = new L12GameEngine(Catalog, "hannibal-order", "LOCAL", 12731,
            ["甲", "乙"], [0, 0], skipPreparation: true, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: 2, disasterMode: "none", utcNow: () => Now);
        game.State.ActivePlayer = game.State.FirstPlayer = owner;
        game.State.Round = game.State.TurnSerial = 5;
        game.State.Phase = L12Phase.Main;
        game.State.PendingPrompts.Clear();
        foreach (var player in game.State.Players)
        {
            foreach (var row in player.Field) Array.Clear(row);
            player.Hand.Clear();
            player.Library.Clear();
            player.Library.Add(Card("S01-0002", $"draw-{player.PlayerIndex}", player.PlayerIndex));
            player.Graveyard.Clear();
            player.Morale.Clear();
            player.MoraleDeck.Clear();
            for (int i = 0; i < (player.PlayerIndex == owner ? 6 : 1); i++)
                player.Morale.Add(new() { CardId = "S01-01C1", InstanceId = $"pay-{player.PlayerIndex}-{i}" });
        }
        return game;
    }

    private static L12CardInstance Card(string id, string instance, int owner)
    {
        var d = Catalog.Cards[id];
        return new()
        {
            CardId = id, InstanceId = instance, OwnerIndex = owner, Name = d.NameZh, CardType = d.CardType,
            IsCounterTactic = d.IsCounterTactic, Faction = d.Faction, ImageUrl = d.ImageUrl,
            Cost = d.Cost ?? 0, HasPrintedCost = d.Cost.HasValue, EffectText = d.Effect, Traits = [.. d.Traits],
            Profession = d.Profession, EffectiveProfession = d.Profession, BaseTroops = d.Troops ?? 0,
            Troops = d.Troops ?? 0, DisasterLevel = d.DisasterLevel ?? 0, TrialValue = d.TrialValue ?? 0, SummonRound = -1,
        };
    }
}