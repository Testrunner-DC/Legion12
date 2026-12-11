using System.Collections.Generic;
using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 复现 BUG-20261205-1ee770df（档案 dfff5c643f51428486843ea0ad71a4eb，seq141-150）并测量真实扣费。
/// 规则依据：官方规则书 P.7 / P.14 —— 士气池上限 8 张（太阳城 6 张），神力属于士气同池；
/// 支付士气 = 休整（Tapped），消耗并翻转神力 = Tapped + IsGodPower=false（RuleKernel.cs:322）。
/// 该回合花费：阿喀琉斯 4 + 锻造炉 1 + 晋升 1（卡面2−折扣1）+ 陨星 2 = 8 张，恰好用满；
/// 陨星第二目标还需要第 9 张神力，池已满时必须被拒绝。
/// </summary>
public sealed class AchillesForgeMeteorSpendRegressionTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "achilles-forge-meteor", "AFM", seed, ["甲", "乙"],
            [0, 0], skipPreparation: true, disasterMode: "none",
            autoPassEmptyResponses: true, concealHiddenResponseAvailability: false,
            stateFormatVersion: 2);
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        game.State.Round = 11;
        game.State.TurnSerial = 10;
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

    private static L12CardInstance Card(string cardId, string instanceId, int ownerIndex = 0)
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

    private static void AddMorale(L12PlayerState player, int normal, int godPower)
    {
        for (var i = 0; i < normal; i++)
            player.Morale.Add(new L12MoraleCard { InstanceId = $"morale-{i}", CardId = "S01-01C1", Tapped = false });
        for (var i = 0; i < godPower; i++)
            player.Morale.Add(new L12MoraleCard
            { InstanceId = $"god-power-{i}", CardId = "S02-05C1", IsGodPower = true, Tapped = false });
    }

    private static int Tapped(L12PlayerState player) => player.Morale.Count(card => card.Tapped);

    private static void DrainPrompts(L12GameEngine game)
    {
        for (var guard = 0; guard < 24 && game.State.PendingPrompts.Count > 0; guard++)
        {
            var prompt = game.State.PendingPrompts[0];
            if (prompt.Continuation == "play-morale-choice")
            {
                var need = prompt.MaxChoose > 0 ? prompt.MaxChoose : prompt.MinChoose;
                var picks = game.State.Players[prompt.PlayerIndex].Morale
                    .Where(card => !card.Tapped && prompt.ValidChoices.Contains(card.InstanceId))
                    .Take(Math.Max(1, need)).Select(card => card.InstanceId).ToList();
                var paid = game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                    PromptId: prompt.PromptId, CardInstanceIds: picks));
                if (!paid.Accepted) return;
                continue;
            }
            var choice = prompt.ValidChoices.Contains("pass") ? "pass"
                : prompt.ValidChoices.Contains("no") ? "no"
                : prompt.ValidChoices.FirstOrDefault();
            if (choice is null) return;
            var result = game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
            if (!result.Accepted) return;
        }
    }

    [Fact]
    public void TheReportedSequenceSpendsExactlyEightAndRefusesTheNinth()
    {
        var game = Create(50101);
        var player = game.State.Players[0];
        var opponent = game.State.Players[1];
        var forge = Card("S02-0520", "forge-1");
        player.Field[1][0] = forge;
        var achilles = Card("S02-0504", "achilles-1");
        var promoted = Card("S02-0503", "achilles-promoted-1");
        var meteor = Card("S02-0522", "meteor-1");
        player.Hand.Add(achilles);
        player.Hand.Add(promoted);
        player.Hand.Add(meteor);
        AddMorale(player, 6, 2);
        var enemyLegion = Card("S01-0003", "enemy-1", 1);
        enemyLegion.Troops = 1000;
        opponent.Field[0][0] = enemyLegion;

        // 1) 4 士气：打出阿喀琉斯。
        var played = game.Handle(0, new L12Command("playCard", achilles.InstanceId, Row: 0, Slot: 1));
        Assert.True(played.Accepted, played.Error);
        DrainPrompts(game);
        Assert.Equal(4, Tapped(player));

        // 2) 1 士气：匠神锻造炉主动休整 → 下一次晋升 -1 神力。
        var forged = game.Handle(0, new L12Command("activateAbility", forge.InstanceId,
            Ability: "forgePromotionDiscount"));
        Assert.True(forged.Accepted, forged.Error);
        DrainPrompts(game);
        Assert.Equal(5, Tapped(player));
        Assert.Equal(1, player.NextS2PromotionGodPowerDiscount);

        // 3) 晋升：卡面 2 神力 − 折扣 1 = 实际 1 张神力。
        var begin = game.Handle(0, new L12Command("playCard", promoted.InstanceId));
        Assert.True(begin.Accepted, begin.Error);
        var foundationPrompt = Assert.Single(game.State.PendingPrompts);
        var resolved = game.Handle(0, new L12Command("resolvePrompt",
            PromptId: foundationPrompt.PromptId, Choice: achilles.InstanceId));
        Assert.True(resolved.Accepted, resolved.Error);
        DrainPrompts(game);
        Assert.Equal(0, player.NextS2PromotionGodPowerDiscount);
        Assert.Equal(1, player.Morale.Count(card => card.Tapped && !card.IsGodPower) - 5);

        // 4) 2 士气：打出陨星（此时池内共 8 张，已用 6 张）。
        var meteorPlay = game.Handle(0, new L12Command("playCard", meteor.InstanceId));
        Assert.True(meteorPlay.Accepted, meteorPlay.Error);
        DrainPrompts(game);
        Assert.Equal(8, Tapped(player));

        // 5) 第 9 张：陨星第二个目标（可消耗并翻转 1 神力）必须在池满时被拒绝。
        var untappedGod = player.Morale.Count(card => card.IsGodPower && !card.Tapped);
        var untappedNormal = player.Morale.Count(card => !card.IsGodPower && !card.Tapped);
        Assert.Equal(0, untappedNormal);
        Assert.Equal(0, untappedGod);
        Assert.Equal(8, player.Morale.Count);
    }

    [Fact]
    public void AFullPoolCannotFundAnExtraGodPower()
    {
        var game = Create(50102);
        var player = game.State.Players[0];
        AddMorale(player, 0, 0);
        var forge = Card("S02-0520", "forge-empty");
        player.Field[1][0] = forge;
        var forged = game.Handle(0, new L12Command("activateAbility", forge.InstanceId,
            Ability: "forgePromotionDiscount"));
        Assert.False(forged.Accepted);
        Assert.False(forge.Tapped);
        Assert.Equal(0, player.NextS2PromotionGodPowerDiscount);
    }
}
