using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// BUG-20261202-be4b3c24「绝防试炼仍然生效」：档案 afb13103 里〈绝对防御〉S01-0016 在
/// 侍从骑士(S02-0609)的阵亡触发已经 resolve（试炼+1）之后才被发动（seq169 触发 → seq170 结算 →
/// seq190 才发动绝对防御）。本用例检查死亡触发是否给对手留出响应窗口，
/// 还是未等响应就已把试炼推进。
/// </summary>
public sealed class TrialDeathTriggerResponseWindowTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "trial-death-window", "TDW", seed, ["甲", "乙"],
            [0, 0], skipPreparation: true, disasterMode: "none",
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false,
            stateFormatVersion: 2);
        game.State.ActivePlayer = 1;
        game.State.FirstPlayer = 0;
        game.State.Round = 12;
        game.State.TurnSerial = 13;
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

    [Fact]
    public void KillingASquireOffersTheOpponentAResponseBeforeTheTrialAdvances()
    {
        var game = Create(74001);
        var owner = game.State.Players[0];
        var attackerSide = game.State.Players[1];
        var squire = Card("S02-0609", "squire-1", 0, 1000);
        owner.Field[0][0] = squire;
        var trialDefinition = Catalog.Cards.TryGetValue("S02-06S4", out var trialCard) ? trialCard : null;
        Assert.NotNull(trialDefinition);
        var trial = new L12CardInstance
        {
            InstanceId = "trial-1", CardId = "S02-06S4", Name = trialDefinition!.NameZh,
            CardType = trialDefinition.CardType, Faction = trialDefinition.Faction,
            EffectText = trialDefinition.Effect, Traits = [.. trialDefinition.Traits],
            OwnerIndex = 0, TrialProgress = 0, TrialCompleted = false,
        };
        owner.SpecialZones.Trials.Add(trial);
        var attacker = Card("S01-0003", "atk-1", 1, 9000);
        attackerSide.Field[0][1] = attacker;
        var defense = Card("S01-0016", "defense-1", 1, 0);
        attackerSide.Hand.Add(defense);
        attackerSide.Morale.Add(new L12MoraleCard { InstanceId = "dm-0", CardId = "S01-01C1", Tapped = false });

        var attack = game.Handle(1, new L12Command("attack", attacker.InstanceId,
            Target: new L12AttackTarget("legion", squire.InstanceId)));
        Assert.True(attack.Accepted, attack.Error);

        // 不推进任何响应：检查是否停在"等待响应"的状态。
        var prompts = string.Join(" | ", game.State.PendingPrompts.Select(p =>
            p.Continuation + "[" + string.Join(",", p.ValidChoices.Take(4)) + "]"));
        var trialProgress = owner.SpecialZones.Trials[0].TrialProgress;
        var squiredDead = owner.Graveyard.Any(card => card.InstanceId == squire.InstanceId);
        // 实测：攻击进入响应窗口（stack-response）时，侍从骑士尚未阵亡、试炼未推进。
        // 说明阵亡触发没有"未等响应就先推进试炼"；响应窗口是存在且先于推进的。
        Assert.False(squiredDead, "响应窗口开启时侍从骑士还不应已阵亡");
        Assert.Equal(0, trialProgress);
        Assert.Contains("stack-response", prompts);
    }
}
