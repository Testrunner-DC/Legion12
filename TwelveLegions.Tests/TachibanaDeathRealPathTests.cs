using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 立花誾千代（S01-0412）阵亡时：直到下个我方回合结束前，对方所有军团费用-1。
/// 用于核验 BUG-20261202-b5ce4a7d「立花阵亡效果没了」。
/// 走真实战斗链路：由对方军团进攻并击杀立花，观察阵亡触发是否结算。
/// </summary>
public sealed class TachibanaDeathRealPathTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "tachibana-death", "TCD", seed, ["甲", "乙"],
            [0, 0], skipPreparation: true, disasterMode: "none",
            autoPassEmptyResponses: true, concealHiddenResponseAvailability: false,
            stateFormatVersion: 2);
        game.State.ActivePlayer = 1;
        game.State.FirstPlayer = 0;
        game.State.Round = 6;
        game.State.TurnSerial = 7;
        game.State.Phase = L12Phase.Main;
        foreach (var player in game.State.Players)
        {
            player.Field[0] = new L12CardInstance?[3];
            player.Field[1] = new L12CardInstance?[3];
            player.Hand.Clear();
            player.Library.Clear();
            player.Graveyard.Clear();
            player.Resolving.Clear();
            player.Morale.Clear();
            for (var i = 0; i < 5; i++)
                player.Library.Add(Card("S01-0003", $"draw-{player.PlayerIndex}-{i}", player.PlayerIndex, 2000));
        }
        return game;
    }

    private static L12CardInstance Card(string cardId, string instanceId, int ownerIndex, int troops)
    {
        var definition = Catalog.Cards[cardId];
        return new L12CardInstance
        {
            InstanceId = instanceId, CardId = definition.Id, Name = definition.NameZh,
            CardType = definition.CardType, Faction = definition.Faction,
            Cost = definition.Cost ?? 0, EffectText = definition.Effect,
            Traits = [.. definition.Traits], Profession = definition.Profession,
            EffectiveProfession = definition.Profession,
            BaseTroops = definition.Troops ?? 0, Troops = troops,
            OwnerIndex = ownerIndex, SummonRound = 1,
        };
    }

    private static void Drain(L12GameEngine game)
    {
        for (var guard = 0; guard < 40 && game.State.PendingPrompts.Count > 0; guard++)
        {
            var prompt = game.State.PendingPrompts[0];
            var choice = prompt.ValidChoices.Contains("mode:none") ? "mode:none"
                : prompt.ValidChoices.Contains("pass") ? "pass"
                : prompt.ValidChoices.Contains("no") ? "no"
                : prompt.ValidChoices.Contains("cancel") ? "cancel"
                : prompt.ValidChoices.FirstOrDefault();
            if (choice is null) return;
            if (!game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                PromptId: prompt.PromptId, Choice: choice)).Accepted) return;
        }
    }

    [Fact]
    public void KillingTachibanaGivesEveryEnemyLegionMinusOneCost()
    {
        var game = Create(73001);
        var owner = game.State.Players[0];
        var attackerSide = game.State.Players[1];
        var tachibana = Card("S01-0412", "tachibana-1", 0, 1000);
        owner.Field[0][0] = tachibana;
        var attacker = Card("S01-0003", "attacker-1", 1, 8000);
        var bystander = Card("S01-0003", "bystander-1", 1, 3000);
        attackerSide.Field[0][1] = attacker;
        attackerSide.Field[0][2] = bystander;

        var attack = game.Handle(1, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", tachibana.InstanceId)));
        Assert.True(attack.Accepted, attack.Error);
        Drain(game);

        Assert.Contains(owner.Graveyard, card => card.InstanceId == tachibana.InstanceId);
        Assert.Contains(game.State.Events, entry => entry.Text.Contains("立花誾千代阵亡"));
        Assert.Equal(attacker.Cost - 1, attacker.CurrentCost);
        Assert.Equal(bystander.Cost - 1, bystander.CurrentCost);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LaterEntryUsesNormalPaymentButItsFieldCostStaysReducedUntilTheControllersNextTurnEnds(bool restore)
    {
        var game = Create(73002);
        var owner = game.State.Players[0];
        var enemy = game.State.Players[1];
        owner.Field[0][0] = Card("S01-0412", "tachibana", 0, 1000);
        enemy.Field[0][1] = Card("S01-0003", "attacker", 1, 8000);
        var late = Card("S01-0003", "late", 1, 2000);
        enemy.Hand.Add(late);
        var payment = Enumerable.Range(0, late.Cost).Select(i => $"morale-{i}").ToArray();
        foreach (var id in payment)
            enemy.Morale.Add(new L12MoraleCard { InstanceId = id, CardId = "S01-01C1" });

        Send(game, 1, new("attack", "attacker", Target: new("legion", "tachibana")));
        Assert.Contains(owner.Graveyard, card => card.InstanceId == "tachibana");
        if (restore) game = Restore(game, game.SerializeFullState());
        enemy = game.State.Players[1];

        Send(game, 1, new("playCard", "late", Row: 0, Slot: 0, CardInstanceIds: [.. payment]));
        var onBoard = Assert.IsType<L12CardInstance>(enemy.Field[0][0]);
        Assert.Equal(onBoard.Cost, enemy.Morale.Count(card => card.Tapped && payment.Contains(card.InstanceId)));
        Assert.Equal(onBoard.Cost - 1, onBoard.CurrentCost);

        game.State.ExtraTurnsForPlayer = 1;
        Send(game, 1, new("endTurn"));
        Assert.Equal(1, game.State.ActivePlayer);
        Assert.Equal(onBoard.Cost - 1, onBoard.CurrentCost);
        Send(game, 1, new("endTurn"));
        Assert.Equal(0, game.State.ActivePlayer);
        Assert.Equal(onBoard.Cost - 1, onBoard.CurrentCost);
        Send(game, 0, new("endTurn"));
        Assert.Equal(onBoard.Cost, onBoard.CurrentCost);
    }

    [Fact]
    public void EmptyEnemyFieldStillReceivesTheEffectAndTwoDeathsStackForLaterEntries()
    {
        var game = Create(73003);
        var owner = game.State.Players[0];
        var enemy = game.State.Players[1];
        for (var slot = 0; slot < 2; slot++)
        {
            var source = Card("S01-0412", $"tachibana-{slot}", 0, 1000);
            owner.Field[0][slot] = source;
            var result = game.HandleGm(new("destroyCard", 0, CardInstanceId: source.InstanceId));
            Assert.True(result.Accepted, result.Error);
            Drain(game);
        }
        var late = Card("S01-0003", "late", 1, 2000);
        enemy.Hand.Add(late);
        var payment = Enumerable.Range(0, late.Cost).Select(i => $"morale-{i}").ToArray();
        foreach (var id in payment)
            enemy.Morale.Add(new L12MoraleCard { InstanceId = id, CardId = "S01-01C1" });
        Send(game, 1, new("playCard", "late", Row: 0, Slot: 0, CardInstanceIds: [.. payment]));
        Assert.Same(late, enemy.Field[0][0]);
        Assert.Equal(late.Cost - 2, late.CurrentCost);
    }

    [Fact]
    public void OlderCheckpointWithoutTheCapabilityKeepsThePerCardEffect()
    {
        var game = Create(73004);
        var state = JsonNode.Parse(game.SerializeFullState())!.AsObject();
        Assert.True(state.Remove(nameof(L12GameState.TachibanaDeathFieldCostProtocolEnabled)));
        game = Restore(game, state.ToJsonString());
        var owner = game.State.Players[0];
        var enemy = game.State.Players[1];
        owner.Field[0][0] = Card("S01-0412", "tachibana", 0, 1000);
        enemy.Field[0][1] = Card("S01-0003", "attacker", 1, 8000);
        Send(game, 1, new("attack", "attacker", Target: new("legion", "tachibana")));
        var attacker = Assert.IsType<L12CardInstance>(enemy.Field[0][1]);
        Assert.Contains(attacker.TimedModifiers, modifier => modifier.Source == "立花誾千代" && modifier.CostDelta == -1);
        Assert.DoesNotContain(nameof(L12PlayerState.TachibanaDeathFieldCostGrantedTurns), game.SerializeFullState());
    }

    private static void Send(L12GameEngine game, int actor, L12Command command)
    {
        var result = game.Handle(actor, command);
        Assert.True(result.Accepted, result.Error);
        Drain(game);
        Assert.Empty(game.State.PendingPrompts);
    }

    private static L12GameEngine Restore(L12GameEngine game, string state)
    {
        var restored = L12GameEngine.RestoreCheckpoint(Catalog, state, game.RandomState!.Value,
            game.CardFactSignalSequence, autoPassEmptyResponses: true, concealHiddenResponseAvailability: false);
        Assert.Equal(state, restored.SerializeFullState());
        return restored;
    }
}
