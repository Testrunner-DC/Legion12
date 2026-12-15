namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    // Both trials replay the same deal, payments and final block. Only prior
    // attacks change. Never edit HP, the deck, or a pending choice directly.
    private static void BootstrapAmbush(L12GameEngine game, TutorialContext lesson)
    {
        var own = game.State.Players[0];
        var opponent = game.State.Players[1];
        BootstrapCommand(game, 0, new("mulligan", CardInstanceIds: own.Hand
            .Where(card => card.CardId is not ("ST01-10" or "ST01-08")).Select(card => card.InstanceId).ToList()));
        BootstrapCommand(game, 1, new("mulligan", CardInstanceIds: opponent.Hand
            .Where(card => card.CardId != "ST04-09").Select(card => card.InstanceId).ToList()));
        var boars = opponent.Hand.Where(card => card.CardId == "ST04-09").Take(2).ToArray();
        if (boars.Length != 2) throw new InvalidOperationException("夜袭教学缺少进攻军团");
        var critical = lesson.LessonId == "last-stand";
        for (var turn = 1; turn <= 5; turn++)
        {
            BootstrapCommand(game, 0, new("endTurn"));
            if (turn == 1)
                for (var slot = 0; slot < boars.Length; slot++)
                    BootstrapPlay(game, 1, boars[slot].InstanceId, 0, slot);
            if (critical)
            {
                BootstrapFinaleAttack(game, 1, boars[0], []);
                if (turn < 5) BootstrapFinaleAttack(game, 1, boars[1], []);
            }
            BootstrapCommand(game, 1, new("endTurn"));
        }

        var counter = TutorialSingleCard(own.Hand, "ST01-10", "夜袭盖伏");
        var legion = own.Hand.FirstOrDefault(card => card.CardId == "ST01-08")
            ?? throw new InvalidOperationException("夜袭教学缺少聂隐娘");
        BootstrapPlay(game, 0, counter.InstanceId, 1, 1);
        BootstrapCommand(game, 0, new("endTurn"));
        BootstrapFinaleAttack(game, 1, boars[0], own.Hand.Where(card => card != legion)
            .Select(card => card.InstanceId).ToList());
        BootstrapResponseAttack(game, boars[1]);
        if (own.Hp != (critical ? 1 : 10) || own.Hand.Count != 1 || own.Hand[0] != legion
            || own.Field[1][1]?.InstanceId != counter.InstanceId || !counter.Hidden
            || !own.Morale.Any() || TutorialFieldLegions(own).Count != 0)
            throw new InvalidOperationException("夜袭教学决策点不兼容");
        lesson.ResponseInitialHp = own.Hp;
        lesson.AttackerInstanceId = boars[1].InstanceId;
        lesson.CounterInstanceId = counter.InstanceId;
        lesson.LegionInstanceId = legion.InstanceId;
        lesson.StepId = "response-defend";
    }

    private static void UpdateAmbush(TutorialContext lesson, L12GameState state)
    {
        if (state.Phase == L12Phase.GameOver)
        {
            lesson.StepId = "ambush-lost";
            return;
        }
        if (state.PendingPrompts.FirstOrDefault(p => p.PlayerIndex == 0) is { } prompt)
        {
            if (!IsResponseAftermathDecline(state, lesson, prompt))
                lesson.StepId = TutorialResponsePromptStep(lesson, state, prompt) ?? "ambush-retry";
            return;
        }
        if (state.PendingPrompts.Count != 0 || state.EffectStack.Count != 0
            || state.DeferredEffectStack.Count != 0 || state.PendingActivations.Count != 0
            || state.PendingTriggerStackCandidates.Count != 0 || state.PendingTriggerBatches.Count != 0
            || state.SuspendedCombatContexts.Count != 0 || state.ResponseWindow is not null || state.IsResolvingStack)
            return;
        if (state.PendingDefense is not null) return;
        var own = state.Players[0];
        var blocked = own.Hp == lesson.ResponseInitialHp
            && own.Graveyard.Any(card => card.InstanceId == lesson.LegionInstanceId);
        var retained = own.Hand.Any(card => card.InstanceId == lesson.LegionInstanceId);
        var summoned = TutorialFieldLegions(own).Any(card => card.InstanceId == lesson.LegionInstanceId && !card.Tapped)
            && own.Graveyard.Any(card => card.InstanceId == lesson.CounterInstanceId);
        lesson.StepId = blocked || (own.Hp == lesson.ResponseInitialHp - 1 && (retained || summoned))
            ? "completed" : "ambush-retry";
    }
}
