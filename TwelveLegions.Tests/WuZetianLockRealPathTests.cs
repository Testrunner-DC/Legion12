using System.Collections.Generic;
using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 武则天（S01-0102）真实链路：登场时返还 1 士气，锁定对方至多 2 张休整军团，
/// 使其在下个对方重置阶段无法转为活跃。用于核验 BUG-20261211-51804f79 / 69cf5f0b /
/// d9f04980 / 2e327aab 这类"锁定无效、下回合直接回正"的反馈。
/// </summary>
public sealed class WuZetianLockRealPathTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Create(int seed)
    {
        var game = new L12GameEngine(Catalog, "wuzetian-lock", "WZL", seed, ["甲", "乙"],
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

    private static void Drain(L12GameEngine game, List<string> targets)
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
            var targetPicks = prompt.ValidChoices.Where(targets.Contains).ToList();
            if (targetPicks.Count > 0)
            {
                if (!game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
                    PromptId: prompt.PromptId, CardInstanceIds: targetPicks)).Accepted) return;
                continue;
            }
            // pending-activation：发动该效果（mode:use），不能选 mode:none，否则等于放弃。
            var choice = prompt.ValidChoices.Contains("mode:use") ? "mode:use"
                : prompt.ValidChoices.Contains("pass") ? "pass"
                : prompt.ValidChoices.Contains("no") ? "no" : prompt.ValidChoices.FirstOrDefault();
            if (choice is null) return;
            if (!game.Handle(prompt.PlayerIndex,
                new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: choice)).Accepted) return;
        }
    }

    [Fact]
    public void LockedLegionsStayRestedThroughTheNextOpponentReset()
    {
        var game = Create(71001);
        var owner = game.State.Players[0];
        var opponent = game.State.Players[1];
        var zetian = Card("S01-0102", "zetian-1");
        owner.Hand.Add(zetian);
        for (var i = 0; i < 8; i++)
            owner.Morale.Add(new L12MoraleCard { InstanceId = $"m-{i}", CardId = "S01-01C1", Tapped = false });
        var lockedA = Card("S01-0003", "locked-a", 1);
        var lockedB = Card("S01-0003", "locked-b", 1);
        lockedA.Tapped = true;
        lockedB.Tapped = true;
        opponent.Field[0][0] = lockedA;
        opponent.Field[0][1] = lockedB;
        var targets = new List<string> { lockedA.InstanceId, lockedB.InstanceId };

        var played = game.Handle(0, new L12Command("playCard", zetian.InstanceId, Row: 0, Slot: 2));
        var trace = new List<string> { "play accepted=" + played.Accepted + " err=" + played.Error } ;
        trace.Add("prompts0=" + string.Join(" | ", game.State.PendingPrompts.Select(pr =>
            pr.Continuation + "[" + string.Join(",", pr.ValidChoices.Take(5)) + "]")));
        Drain(game, targets);
        trace.Add("afterDrain prompts=" + game.State.PendingPrompts.Count
            + " lockA=" + lockedA.CannotUntapAtNextReset + " lockB=" + lockedB.CannotUntapAtNextReset
            + " morale=" + owner.Morale.Count + " tappedMorale=" + owner.Morale.Count(m => m.Tapped));
        Assert.True(played.Accepted, string.Join(" ; ", trace));
        Assert.True(lockedA.CannotUntapAtNextReset, string.Join(" ; ", trace));
        Assert.True(lockedB.CannotUntapAtNextReset, string.Join(" ; ", trace));

        // 结束我方回合，让对方进入其回合的重置阶段。
        var ended = game.Handle(0, new L12Command("endTurn"));
        Assert.True(ended.Accepted, ended.Error);
        Drain(game, targets);

        var opponentView = game.State.Players[1];
        var stillLockedA = opponentView.Field.SelectMany(row => row).FirstOrDefault(card => card?.InstanceId == lockedA.InstanceId);
        var stillLockedB = opponentView.Field.SelectMany(row => row).FirstOrDefault(card => card?.InstanceId == lockedB.InstanceId);
        Assert.True(stillLockedA is null || stillLockedA.Tapped, "被锁定的军团在对方重置阶段后仍应保持休整");
        Assert.True(stillLockedB is null || stillLockedB.Tapped, "被锁定的军团在对方重置阶段后仍应保持休整");
    }
}
