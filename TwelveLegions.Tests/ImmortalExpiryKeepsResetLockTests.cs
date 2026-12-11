using System.Collections.Generic;
using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// BUG-20261211-eff6d4b1 主张：被墨子给予免死的休整军团，在对方回合被武则天锁定后，
/// 到墨子方回合因清除免死 buff 而使锁定失效。
/// 这里验证不变量：回合开始时清除免死（ExpireEffectsAtPlayerTurnStart）
/// 不得清除"下个重置不能转为活跃"的锁定标记。
/// </summary>
public sealed class ImmortalExpiryKeepsResetLockTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "immortal-lock", "IML", seed, ["甲", "乙"],
            [0, 0], skipPreparation: true, disasterMode: "none",
            autoPassEmptyResponses: true, concealHiddenResponseAvailability: false,
            stateFormatVersion: 2);
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        game.State.Round = 4;
        game.State.TurnSerial = 5;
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

    private static L12CardInstance Card(string cardId, string instanceId, int ownerIndex)
    {
        var definition = Catalog.Cards[cardId];
        return new L12CardInstance
        {
            InstanceId = instanceId, CardId = definition.Id, Name = definition.NameZh,
            CardType = definition.CardType, Faction = definition.Faction,
            Cost = definition.Cost ?? 0, EffectText = definition.Effect,
            Traits = [.. definition.Traits], Profession = definition.Profession,
            EffectiveProfession = definition.Profession,
            BaseTroops = definition.Troops ?? 0, Troops = definition.Troops ?? 0,
            OwnerIndex = ownerIndex, SummonRound = -1,
        };
    }

    private static void Drain(L12GameEngine game)
    {
        for (var guard = 0; guard < 30 && game.State.PendingPrompts.Count > 0; guard++)
        {
            var prompt = game.State.PendingPrompts[0];
            if (prompt.Continuation == "play-morale-choice")
            {
                var need = prompt.MaxChoose > 0 ? prompt.MaxChoose : prompt.MinChoose;
                var picks = game.State.Players[prompt.PlayerIndex].Morale
                    .Where(card => !card.Tapped && prompt.ValidChoices.Contains(card.InstanceId))
                    .Take(Math.Max(1, need)).Select(card => card.InstanceId).ToList();
                if (!game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                    PromptId: prompt.PromptId, CardInstanceIds: picks)).Accepted) return;
                continue;
            }
            var choice = prompt.ValidChoices.Contains("mode:use") ? "mode:use"
                : prompt.ValidChoices.Contains("pass") ? "pass"
                : prompt.ValidChoices.Contains("no") ? "no" : prompt.ValidChoices.FirstOrDefault();
            if (choice is null) return;
            if (!game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                PromptId: prompt.PromptId, Choice: choice)).Accepted) return;
        }
    }

    [Fact]
    public void ClearingImmortalAtTurnStartKeepsTheCannotUntapLock()
    {
        var game = Create(72001);
        var opponent = game.State.Players[1];
        var legion = Card("S01-0003", "immortal-locked", 1);
        legion.Tapped = true;
        legion.CannotUntapAtNextReset = true;
        legion.ImmortalUses = 1;
        legion.ImmortalUntilTurn = int.MaxValue;
        legion.ImmortalExpiresAtPlayerTurnStart = 1;
        opponent.Field[0][0] = legion;

        // 让我方结束回合，进入对方回合开始：免死到期清除，但锁定必须保留。
        var ended = game.Handle(0, new L12Command("endTurn"));
        Assert.True(ended.Accepted, ended.Error);
        Drain(game);

        var stillOnField = game.State.Players[1].Field.SelectMany(row => row)
            .FirstOrDefault(card => card?.InstanceId == legion.InstanceId);
        Assert.NotNull(stillOnField);
        Assert.Equal(0, stillOnField!.ImmortalUses);
        Assert.True(stillOnField.Tapped, "免死清除不得让被锁定的军团转为活跃");
    }
}
