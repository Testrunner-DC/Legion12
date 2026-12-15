namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    // Same legal setup as preparation. Nothing outside the game journal is
    // needed to distinguish the student's first main phase from the next.
    private static void UpdateCommandLesson(TutorialContext lesson, L12GameState state)
    {
        if (lesson.StepId == "completed") return;
        if (state.Phase == L12Phase.GameOver)
        {
            lesson.StepId = "command-retry";
            return;
        }
        var prompt = state.PendingPrompts.FirstOrDefault(p => p.PlayerIndex == 0);
        if (prompt != null)
        {
            lesson.StepId = TutorialPreparationPromptStep(prompt) ?? "command-resolve";
            return;
        }
        if (!state.Players[0].MulliganDone)
        {
            lesson.StepId = "preparation-mulligan";
            return;
        }
        if (state.ActivePlayer != 0 || state.Phase != L12Phase.Main || state.PendingDefense != null
            || state.PendingPrompts.Count != 0 || state.EffectStack.Count != 0 || state.IsResolvingStack
            || state.DeferredEffectStack.Count != 0 || state.PendingActivations.Count != 0
            || state.PendingTriggerStackCandidates.Count != 0 || state.PendingTriggerBatches.Count != 0
            || state.SuspendedCombatContexts.Count != 0 || state.ResponseWindow != null)
        {
            lesson.StepId = "command-resolve";
            return;
        }
        if (state.TurnSerial < 2)
        {
            lesson.StepId = "command-open";
            return;
        }
        lesson.StepId = TutorialFieldLegions(state.Players[0]).Any(c =>
            c.SummonRound == state.Round || c.LastMovedTurn == state.TurnSerial || c.AttacksThisTurn > 0)
            ? "completed" : "command-decide";
    }

    private static string? CommandLessonError(TutorialContext lesson, L12GameState state, L12Command command)
    {
        if (lesson.StepId == "completed") return "本幕已完成。";
        if (command.Type == "resolvePrompt" && state.PendingPrompts.Any(p =>
            p.PlayerIndex == 0 && p.PromptId == command.PromptId)) return null;
        if (state.Phase == L12Phase.Mulligan && command.Type == "mulligan") return null;
        if (state.ActivePlayer == 0 && state.Phase == L12Phase.Main)
        {
            if (command.Type is "move" or "attack" or "endTurn") return null;
            if (command.Type == "playCard" && state.Players[0].Hand.Any(c =>
                c.InstanceId == command.CardInstanceId && c.CardType == "legion")) return null;
        }
        return "这一幕练习军团登场、移动和进攻。也可以结束回合。";
    }

    // No direct board edits. The same append/restore path handles every bot action.
    private static L12Command? CommandLessonOpponent(L12GameState state)
    {
        if (state.ActivePlayer != 1 || state.Phase != L12Phase.Main || state.PendingDefense != null
            || state.PendingPrompts.Count != 0 || state.EffectStack.Count != 0 || state.IsResolvingStack
            || state.DeferredEffectStack.Count != 0) return null;
        var foe = state.Players[1];
        var unit = state.TurnSerial < 2 ? "ST04-09" : "ST04-08";
        if (TutorialFieldLegions(foe).Any(c => c.SummonRound == state.Round))
            return new("endTurn");
        var card = foe.Hand.FirstOrDefault(c => c.CardId == unit);
        var slot = Array.FindIndex(foe.Field[0], c => c == null);
        if (card == null || slot < 0) return new("endTurn");
        var cost = foe.Morale.Where(m => !m.Tapped).Take(card.CurrentCost).Select(m => m.InstanceId).ToList();
        return cost.Count == card.CurrentCost
            ? new("playCard", card.InstanceId, 0, slot, CardInstanceIds: cost)
            : new("endTurn");
    }
}
