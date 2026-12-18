using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 基本规则：【击杀时】要求本次战斗击杀的是进攻目标本身（被进攻军团 / 进攻军团）。
/// 替死牌（如〈陵墓守卫〉代替目标承受致命结果）阵亡不是击杀攻击目标，不触发【击杀时】/贯穿。
/// </summary>
public sealed class CombatKillTargetTimingTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, $"combat-kill-target-{seed}", "KILLTARGET", seed,
            ["甲", "乙"], [0, 0], skipPreparation: true,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false,
            stateFormatVersion: 2);
        game.State.Round = 2;
        game.State.TurnSerial = 3;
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
            player.UsedAbilities.Clear();
        }
        return game;
    }

    private static L12CardInstance Card(string cardId, string instanceId, int owner, int? troops = null)
    {
        var definition = Catalog.Cards[cardId];
        return new L12CardInstance
        {
            InstanceId = instanceId,
            CardId = definition.Id,
            Name = definition.NameZh,
            CardType = definition.CardType,
            Faction = definition.Faction,
            ImageUrl = definition.ImageUrl,
            Cost = definition.Cost ?? 0,
            EffectText = definition.Effect,
            Traits = [.. definition.Traits],
            Profession = definition.Profession,
            EffectiveProfession = definition.Profession,
            BaseTroops = troops ?? definition.Troops ?? 0,
            Troops = troops ?? definition.Troops ?? 0,
            DisasterLevel = definition.DisasterLevel ?? 0,
            TrialValue = definition.TrialValue ?? 0,
            SummonRound = -1,
        };
    }

    private static L12MoraleCard Morale(string instanceId)
        => new() { InstanceId = instanceId, CardId = "S01-01C1", Tapped = false };

    private static void PassResponses(L12GameEngine game)
    {
        for (var safety = 0; safety < 40; safety++)
        {
            var prompt = game.State.PendingPrompts.FirstOrDefault();
            if (prompt?.Kind != "response") return;
            var result = game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "pass"));
            Assert.True(result.Accepted, result.Error);
        }
        Assert.Fail("响应窗口未在安全上限内完成");
    }

    private static L12Prompt AttackUntilReplacement(L12GameEngine game, int attackerIndex,
        L12CardInstance attacker, L12CardInstance target)
    {
        var attack = game.Handle(attackerIndex,
            new L12Command("attack", attacker.InstanceId,
                Target: new L12AttackTarget("legion", target.InstanceId)));
        Assert.True(attack.Accepted, attack.Error);
        PassResponses(game);
        if (game.State.PendingDefense?.Stage == L12CombatStage.DefenseChoice
            && game.State.PendingPrompts.Count == 0)
        {
            var defense = game.Handle(1 - attackerIndex,
                new L12Command("resolveDefense", CardInstanceIds: []));
            Assert.True(defense.Accepted, defense.Error);
            PassResponses(game);
        }
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("combat-lethal-replacement", prompt.Continuation);
        return prompt;
    }

    private static void ResolvePrompt(L12GameEngine game, L12Prompt prompt, string choice)
    {
        var result = game.Handle(prompt.PlayerIndex,
            new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
        Assert.True(result.Accepted, result.Error);
    }

    [Fact]
    public void AttackerKillTimingRequiresTheAttackedLegionNotItsSubstitute()
    {
        var game = Create(69001);
        var attackerPlayer = game.State.Players[0];
        var defender = game.State.Players[1];
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        var zhaoyun = Card("ST01-01", "kill-target-zhaoyun", 0, troops: 6000);
        var horemheb = Card("S01-0205", "kill-target-horemheb", 1, troops: 4000);
        var guard = Card("S01-0212", "kill-target-defender-guard", 1);
        attackerPlayer.Field[0][0] = zhaoyun;
        defender.Field[0][0] = horemheb;
        defender.Field[0][1] = guard;
        attackerPlayer.Morale.Add(Morale("kill-target-attacker-morale"));

        var prompt = AttackUntilReplacement(game, 0, zhaoyun, horemheb);
        Assert.Equal(1, prompt.PlayerIndex);
        Assert.Equal(horemheb.InstanceId, prompt.Data.GetValueOrDefault("cardInstanceId"));
        ResolvePrompt(game, prompt, guard.InstanceId);
        PassResponses(game);

        Assert.Null(game.State.PendingDefense);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Same(horemheb, defender.Field[0][0]);
        Assert.Contains(guard, defender.Graveyard);
        Assert.DoesNotContain(game.State.Events, entry => entry.Text.Contains("【击杀时】效果", StringComparison.Ordinal));
        Assert.Empty(game.State.PendingTriggerBatches);
        Assert.Empty(game.State.PendingTriggerStackCandidates);
        Assert.Contains(game.State.Events, entry => entry.Type == "kill-source"
            && entry.Text.Contains("不是进攻目标", StringComparison.Ordinal));
    }

    [Fact]
    public void DefenderKillTimingRequiresTheAttackingLegionNotItsSubstitute()
    {
        var game = Create(69002);
        var attackerPlayer = game.State.Players[0];
        var defender = game.State.Players[1];
        game.State.ActivePlayer = 0;
        game.State.FirstPlayer = 0;
        var horemheb = Card("S01-0205", "kill-target-attacking-horemheb", 0, troops: 4000);
        var attackerGuard = Card("S01-0212", "kill-target-attacker-guard", 0);
        var minamoto = Card("S01-0409", "kill-target-minamoto", 1, troops: 6000);
        attackerPlayer.Field[0][0] = horemheb;
        attackerPlayer.Field[0][1] = attackerGuard;
        defender.Field[0][0] = minamoto;
        defender.Library.Add(Card("S01-0001", "kill-target-defender-draw", 1));

        var prompt = AttackUntilReplacement(game, 0, horemheb, minamoto);
        Assert.Equal(0, prompt.PlayerIndex);
        Assert.Equal(horemheb.InstanceId, prompt.Data.GetValueOrDefault("cardInstanceId"));
        ResolvePrompt(game, prompt, attackerGuard.InstanceId);
        PassResponses(game);

        Assert.Null(game.State.PendingDefense);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Same(horemheb, attackerPlayer.Field[0][0]);
        Assert.Contains(attackerGuard, attackerPlayer.Graveyard);
        Assert.DoesNotContain(game.State.Events, entry => entry.Text.Contains("【击杀时】效果", StringComparison.Ordinal));
        Assert.Empty(game.State.PendingTriggerBatches);
        Assert.Empty(game.State.PendingTriggerStackCandidates);
        Assert.Contains(game.State.Events, entry => entry.Type == "kill-source"
            && entry.Text.Contains("不是进攻目标", StringComparison.Ordinal));
    }
}
