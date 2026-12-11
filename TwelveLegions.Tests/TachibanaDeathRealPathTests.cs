using System.Collections.Generic;
using System.Linq;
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
        var modifier = attackerSide.Field.SelectMany(row => row)
            .Where(card => card is not null).Sum(card => card!.CostModifier);
        Assert.True(modifier <= -1, $"对方每张军团应各 -1 费用，实际合计 {modifier}");
    }
}
