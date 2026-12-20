namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    // IDs include the objective version. Only a named, fixed recipe may open a scored room.
    internal static string? SoloLesson(string? id) => id switch
    {
        "A1.v1" => "deploy", "A2.v1" => "move", "A3.v1" => "breach",
        "B1.v1" => "ambush", "B2.v1" or "B3.v1" => "response", _ => null,
    };

    private sealed class SoloAttempt(string id, string account)
    {
        public string Goal { get; } = id[..2];
        public string Account { get; } = account;
        public string? Activation, Resource, Unit, Position;
        public string Status = "pending";
        public string? Step;
        public int? Completed;
        public bool Done => Status != "pending";
        public object View => new { goal = Goal, version = 1, status = Status, step = Step, completed = Completed };
    }

    private sealed record SoloStep(string Step, L12Command Command, string? Activation, string? Source,
        string[] Active, int Hp, bool FromCenter);

    // Capture only preconditions here. The room gate spans Handle, journal commit, opponent and verdict.
    private static SoloStep CaptureSoloStep(Room room, L12Command command)
    {
        var lesson = room.Tutorial!;
        var state = room.Game!.State;
        var p = state.Players[0];
        var prompt = state.PendingPrompts.FirstOrDefault(x => x.PlayerIndex == 0 && x.PromptId == command.PromptId);
        var activation = prompt is null ? null : TutorialPromptActivation(state, prompt);
        return new(lesson.StepId, command, prompt?.ActivationId, activation?.SourceInstanceId,
            p.Morale.Where(c => !c.Tapped).Select(c => c.InstanceId).ToArray(), p.Hp,
            p.Field[1][1]?.InstanceId == lesson.PracticeInstanceId);
    }

    private async Task ConfirmSoloStepAsync(Room room, SoloStep before)
    {
        var lesson = room.Tutorial!;
        var attempt = lesson.Solo!;
        if (attempt.Done) return;
        var state = room.Game!.State;
        var verdict = SoloVerdict(lesson, attempt, before, state);
        if (verdict == "pending") return;
        attempt.Step = before.Command.Type == "surrender" ? "surrender" : before.Step;
        attempt.Status = verdict;
        if (verdict == "unknown") return;
        try
        {
            attempt.Completed = await _recorder.RecordSoloResultAsync(state.MatchId, attempt.Account,
                attempt.Goal, 1, verdict == "achieved", attempt.Step, room.CommandSequence);
        }
        catch (Exception error)
        {
            // The command was already committed. Do not replay it or announce a saved result.
            attempt.Status = "unsaved";
            L12Log.Error("solo-result", $"match={state.MatchId} exception={error.GetType().Name}");
        }
    }

    internal static bool SameSoloActivation(string? expected, string? current, string source, string? currentSource)
        => !string.IsNullOrEmpty(expected) && current == expected && !string.IsNullOrEmpty(source) && currentSource == source;

    private static string SoloVerdict(TutorialContext lesson, SoloAttempt attempt, SoloStep before, L12GameState state)
    {
        var cmd = before.Command;
        var own = state.Players[0];
        if (cmd.Type == "surrender") return "missed";
        var spent = before.Active.Count(id => own.Morale.Any(c => c.InstanceId == id && c.Tapped));
        switch (attempt.Goal)
        {
            case "A1":
                return cmd.Type == "playCard" && cmd.CardInstanceId == lesson.PracticeInstanceId
                    && cmd.Row is int row && cmd.Slot is int slot && spent == 3
                    && own.Field[row][slot]?.InstanceId == cmd.CardInstanceId ? "achieved" : "unknown";
            case "A2":
                if (cmd.Type != "move" || !before.FromCenter || cmd.CardInstanceId != lesson.PracticeInstanceId
                    || spent != 1) return "unknown";
                return cmd.Row == 0 && cmd.Slot == 1 && own.Field[0][1]?.InstanceId == cmd.CardInstanceId
                    ? "achieved" : "missed";
            case "A3":
                return cmd.Type == "attack" && cmd.Target?.Type == "master"
                    && lesson.FinaleAttackerInstanceIds.Contains(cmd.CardInstanceId!) ? "achieved" : "unknown";
            case "B1":
                if (cmd.Type != "resolveDefense" || before.Step != "response-defend") return "unknown";
                if (cmd.CardInstanceIds is { Count: > 0 }) return "missed";
                return own.Hp == before.Hp - 1 && lesson.StepId == "response-choose" ? "achieved" : "unknown";
        }

        if (lesson.StepId == "response-retry" || state.Phase == L12Phase.GameOver) return "missed";
        var choice = cmd.CardInstanceIds is [var selected] ? selected : cmd.Choice;
        if (before.Step == "response-defend" && cmd.CardInstanceIds is { Count: > 0 }) return "missed";
        if (before.Step == "response-choose")
        {
            if (choice != "mode:use") return "missed";
            if (string.IsNullOrEmpty(before.Activation) || before.Source != lesson.CounterInstanceId) return "unknown";
            attempt.Activation = before.Activation;
        }
        if (before.Step is "response-return" or "response-summon" or "response-position")
        {
            if (choice is null || !SameSoloActivation(attempt.Activation, before.Activation,
                lesson.CounterInstanceId, before.Source)) return "unknown";
            if (before.Step == "response-return") attempt.Resource = choice;
            if (before.Step == "response-summon") attempt.Unit = choice;
            if (before.Step == "response-position") attempt.Position = choice;
        }
        if (attempt.Position is null) return lesson.StepId == "completed" ? "unknown" : "pending";
        if (attempt.Resource is null || attempt.Unit is null) return "unknown";
        var returned = own.MoraleDeck.Any(c => c.InstanceId == attempt.Resource)
            && !own.Morale.Any(c => c.InstanceId == attempt.Resource);
        if (!returned) return lesson.StepId == "completed" ? "unknown" : "pending";
        if (attempt.Goal == "B2") return "achieved";
        if (attempt.Position.Split(':') is not [var r, var s] || !int.TryParse(r, out var y)
            || !int.TryParse(s, out var x) || (uint)y >= own.Field.Length || (uint)x >= own.Field[y].Length)
            return "unknown";
        return own.Hp == lesson.ResponseInitialHp - 1 && attempt.Unit == lesson.LegionInstanceId
            && own.Field[y][x] is { Tapped: false } unit && unit.InstanceId == attempt.Unit ? "achieved" : "missed";
    }
}
