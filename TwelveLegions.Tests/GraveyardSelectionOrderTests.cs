using System;
using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// BUG-20261209-b45213ed：墓地在服务端按追加顺序排列，刚进墓的卡永远在末尾，
/// 从墓地选卡的效果（例如伊西丝的卡诺匹斯罐）每次都要横向拉到最右才点得到。
/// 约束：完整墓地仍然全部展示，但合法候选必须排在前、不可选卡排在后。
/// </summary>
public sealed class GraveyardSelectionOrderTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "grave-order", "GVO", seed, ["甲", "乙"],
            [0, 0], skipPreparation: true, disasterMode: "none",
            autoPassEmptyResponses: true, concealHiddenResponseAvailability: false,
            stateFormatVersion: 2);
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        game.State.Round = 3;
        game.State.TurnSerial = 4;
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

    [Fact]
    public void LegalGraveyardCandidatesAreListedBeforeUnselectableCards()
    {
        var game = Create(75001);
        var player = game.State.Players[0];
        var source = Card("S02-0205", "order-scarab-source");
        var legal = Card("S02-0201", "order-legal");
        var illegalA = Card("S02-0001", "order-illegal-a");
        var illegalB = Card("S02-0001", "order-illegal-b");
        player.Relic = source;
        // 合法卡排在墓地中间，两侧是不可选卡。
        player.Graveyard.AddRange([illegalA, legal, illegalB]);

        var begin = game.Handle(0, new L12Command("activateAbility", source.InstanceId, Ability: "scarabSummon"));
        Assert.True(begin.Accepted, begin.Error);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("grave-card", prompt.Kind);

        var displayed = prompt.Data["displayCardIds"].Split('|', StringSplitOptions.RemoveEmptyEntries);
        // 完整墓地仍全部展示。
        Assert.Contains(illegalA.InstanceId, displayed);
        Assert.Contains(legal.InstanceId, displayed);
        Assert.Contains(illegalB.InstanceId, displayed);
        // 但合法候选必须排在最前。
        Assert.Equal(legal.InstanceId, displayed[0]);
    }
}
