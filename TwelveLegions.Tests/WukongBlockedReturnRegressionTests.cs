using System.Collections.Generic;
using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 孙悟空作为【斗士】军团进攻时，即使进攻被〈佣兵部队〉抵挡，进攻流程仍然走完，
/// 因此"进攻后返回主宰区"必须发生（用户裁定：抵挡不中断进攻流程）。
/// </summary>
public sealed class WukongBlockedReturnRegressionTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "wukong-blocked", "WK", seed, ["甲", "乙"],
            [Catalog.DeckAt(0), Catalog.DeckAt(0)], skipPreparation: true, autoPassEmptyResponses: true);
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        game.State.Round = 2;
        game.State.TurnSerial = 3;
        game.State.Phase = L12Phase.Main;
        foreach (var side in game.State.Players)
        {
            side.Field[0] = new L12CardInstance?[3];
            side.Field[1] = new L12CardInstance?[3];
            side.Hand.Clear();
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
            Cost = definition.Cost ?? 0, BaseTroops = definition.Troops ?? 0,
            Troops = definition.Troops ?? 0, OwnerIndex = 0, SummonRound = -1,
        };
    }

    [Fact]
    public void BlockedWukongAttackStillReturnsToMasterZone()
    {
        var game = Create(29951);
        var owner = game.State.Players[0];
        var opponent = game.State.Players[1];
        var wukong = Card("S02-01M1", "wukong-blocked-legion");
        wukong.IsMasterLegion = true;
        wukong.Troops = 4000;
        var target = Card("S01-0003", "wukong-blocked-target");
        target.Troops = 1000;
        owner.Field[0][0] = wukong;
        opponent.Field[0][0] = target;

        // 对方手牌持有〈佣兵部队〉：进攻时可弃置它抵挡本次进攻。
        var mercenary = Card("S01-0002", "wukong-blocked-mercenary");
        mercenary.OwnerIndex = 1;
        opponent.Hand.Add(mercenary);

        var attack = game.Handle(0, new L12Command("attack", wukong.InstanceId,
            Target: new L12AttackTarget("legion", target.InstanceId)));
        Assert.True(attack.Accepted, attack.Error);

        for (var i = 0; i < 20 && game.State.PendingPrompts.Count > 0; i++)
        {
            var prompt = game.State.PendingPrompts[0];
            var choice = prompt.ValidChoices.Contains(mercenary.InstanceId)
                ? mercenary.InstanceId
                : prompt.ValidChoices.Contains("pass") ? "pass"
                : prompt.ValidChoices.FirstOrDefault();
            if (choice is null) break;
            game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt", PromptId: prompt.PromptId,
                Choice: choice));
        }
        // 抵挡已结算（佣兵进墓）；同时"进攻后"必须把孙悟空送回主宰区。
        Assert.Contains(mercenary, opponent.Graveyard);
        Assert.DoesNotContain(owner.Field.SelectMany(row => row),
            card => card is { IsMasterLegion: true });
        Assert.NotNull(owner.MasterLegionState);
        Assert.Equal("S02-01M1", owner.MasterLegionState!.CardId);

        // 客户端看到的是快照：返回主宰区后，战场快照里不能再出现这张斗士军团，
        // 否则界面上会残留一个"仍留在场上"的猴子。
        // 直接在快照 JSON 的"战场"区域里找：主宰区里出现该实例是正常的（它已回到主宰区）。
        using var document = System.Text.Json.JsonDocument.Parse(
            System.Text.Json.JsonSerializer.Serialize(game.SnapshotFor(0)));
        var players = document.RootElement.GetProperty("Players");
        var fieldIds = new List<string>();
        foreach (var playerElement in players.EnumerateArray())
        {
            if (!playerElement.TryGetProperty("Field", out var field)) continue;
            foreach (var row in field.EnumerateArray())
                foreach (var slot in row.EnumerateArray())
                    if (slot.ValueKind == System.Text.Json.JsonValueKind.Object
                        && slot.TryGetProperty("InstanceId", out var id))
                        fieldIds.Add(id.GetString() ?? string.Empty);
        }
        Assert.DoesNotContain(wukong.InstanceId, fieldIds);

        Assert.DoesNotContain(owner.Field.SelectMany(row => row),
            card => card is { IsMasterLegion: true });
    }
}
