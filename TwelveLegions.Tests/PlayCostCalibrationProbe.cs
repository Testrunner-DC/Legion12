using System.Collections.Generic;
using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>校准用：确认「打出一张军团」是否真实扣除士气，用来判断复现夹具是否搭错。/// </summary>
public sealed class PlayCostCalibrationProbe
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "play-cost-probe", "PCP", seed, ["甲", "乙"],
            [0, 0], skipPreparation: true, disasterMode: "none",
            autoPassEmptyResponses: true, concealHiddenResponseAvailability: false,
            stateFormatVersion: 2);
        game.State.ActivePlayer = 0; game.State.FirstPlayer = 0;
        game.State.Round = 11; game.State.TurnSerial = 10; game.State.Phase = L12Phase.Main;
        foreach (var player in game.State.Players)
        {
            player.Field[0] = new L12CardInstance?[3];
            player.Field[1] = new L12CardInstance?[3];
            player.Hand.Clear(); player.Library.Clear(); player.Graveyard.Clear();
            player.Resolving.Clear(); player.Morale.Clear();
        }
        return game;
    }

    private static L12CardInstance Card(string cardId, string instanceId)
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
            OwnerIndex = 0, SummonRound = -1,
        };
    }

    [Theory]
    [InlineData("S02-0504", "achilles")]
    [InlineData("S02-0506", "perseus")]
    public void PlayingALegionConsumesItsPrintedCost(string cardId, string tag)
    {
        var game = Create(cardId.GetHashCode() & 0x7fff);
        var player = game.State.Players[0];
        for (var i = 0; i < 8; i++)
            player.Morale.Add(new L12MoraleCard { InstanceId = $"m-{i}", CardId = "S01-01C1", Tapped = false });
        var legion = Card(cardId, tag + "-1");
        player.Hand.Add(legion);
        var printed = legion.Cost;
        var before = player.Morale.Count;

        var played = game.Handle(0, new L12Command("playCard", legion.InstanceId, Row: 0, Slot: 0));
        for (var guard = 0; guard < 12 && game.State.PendingPrompts.Count > 0; guard++)
        {
            var prompt = game.State.PendingPrompts[0];
            var choice = prompt.ValidChoices.Contains("pass") ? "pass" : prompt.ValidChoices.FirstOrDefault();
            if (choice is null) break;
            game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
        }
        // 支付士气 = 休整（Tapped），士气卡数量不变。这条口径曾被误当作"数量减少"，
        // 导致复现夹具得出"没有扣费"的错误结论。
        var tapped = game.State.Players[0].Morale.Count(m => m.Tapped);
        Assert.True(played.Accepted, played.Error);
        Assert.Equal(before, game.State.Players[0].Morale.Count);
        Assert.Equal(printed, tapped);
    }
}
