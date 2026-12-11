using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 用户裁定 2026-12-11：发动效果选定对象后，对手在决定是否响应时必须能看到这些对象。
/// 本用例验证服务端确实把已声明目标写进快照的 effectStack[].publicTargetIds（前端高亮依赖它）。
/// 卡：S02-0622〈槲寄生符咒〉——出牌声明选择对方 1 张军团。
/// </summary>
public sealed class DeclaredTargetVisibilityTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "declared-target", "DCL", seed, ["甲", "乙"],
            [0, 0], skipPreparation: true, disasterMode: "none",
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false,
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

    [Fact]
    public void PlayingMistletoePublishesTheDeclaredTargetInTheOpponentSnapshot()
    {
        var game = Create(76001);
        var owner = game.State.Players[0];
        var opponent = game.State.Players[1];
        var tactic = Card("S02-0622", "mistletoe-1", 0);
        owner.Hand.Add(tactic);
        for (var i = 0; i < 8; i++)
            owner.Morale.Add(new L12MoraleCard { InstanceId = $"m-{i}", CardId = "S01-01C1", Tapped = false });
        var target = Card("S01-0003", "enemy-target-1", 1);
        target.Troops = 3000;
        opponent.Field[0][0] = target;

        var played = game.Handle(0, new L12Command("playCard", tactic.InstanceId));
        Assert.True(played.Accepted, played.Error);

        // 推进声明：选择目标（prompt 未完成前堆叠项尚未建立，属正常）。
        for (var guard = 0; guard < 10 && game.State.PendingPrompts.Count > 0; guard++)
        {
            var prompt = game.State.PendingPrompts[0];
            if (prompt.Continuation == "play-morale-choice")
            {
                var need = prompt.MaxChoose > 0 ? prompt.MaxChoose : prompt.MinChoose;
                var picks = game.State.Players[prompt.PlayerIndex].Morale
                    .Where(card => !card.Tapped && prompt.ValidChoices.Contains(card.InstanceId))
                    .Take(Math.Max(1, need)).Select(card => card.InstanceId).ToList();
                if (!game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                    PromptId: prompt.PromptId, CardInstanceIds: picks)).Accepted) break;
                continue;
            }
            var targetChoices = prompt.ValidChoices.Where(id => id == target.InstanceId).ToList();
            if (targetChoices.Count > 0)
            {
                if (!game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                    PromptId: prompt.PromptId, CardInstanceIds: targetChoices)).Accepted) break;
                continue;
            }
            break;
        }

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(game.SnapshotFor(1)));
        var root = document.RootElement;
        var stack = root.EnumerateObject().FirstOrDefault(property =>
            string.Equals(property.Name, "EffectStack", StringComparison.OrdinalIgnoreCase)).Value;
        Assert.Equal(JsonValueKind.Array, stack.ValueKind);
        var declared = new List<string>();
        foreach (var item in stack.EnumerateArray())
        {
            var ids = item.EnumerateObject().FirstOrDefault(property =>
                string.Equals(property.Name, "publicTargetIds", StringComparison.OrdinalIgnoreCase)).Value;
            if (ids.ValueKind == JsonValueKind.Array)
                declared.AddRange(ids.EnumerateArray().Select(id => id.GetString() ?? string.Empty));
        }
        Assert.Contains(target.InstanceId, declared);
    }
}
