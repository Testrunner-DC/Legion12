using System.Text.Json;

namespace TwelveLegions.Server;

public sealed record L12VariantChoice(
    int PlayerIndex,
    string PromptId,
    string Kind,
    string Text,
    string[] ValidChoices,
    Dictionary<string, string> Labels);

public sealed record L12VariantDecision(
    int PlayerIndex,
    L12Command Command,
    long StartRevision,
    DateTimeOffset OccurredUtc,
    List<string> Answers,
    L12VariantChoice Prompt);

public sealed partial class L12GameEngine
{
    private const int VariantChoiceStepLimit = 128;
    private List<string>? _variantAnswerCue;
    private int _variantAnswerIndex;
    private int _variantChoiceSteps;

    private CommandResult HandleVariantCommand(int playerIndex, L12Command command)
    {
        var variant = State.Variant!;
        var pending = variant.PendingChoice;
        if (pending is not null && command.Type == "surrender")
        {
            variant.PendingChoice = null;
            var surrenderResult = HandleCore(playerIndex, command);
            if (!surrenderResult.Accepted) variant.PendingChoice = pending;
            return surrenderResult;
        }

        if (pending is null)
        {
            if (State.Phase == L12Phase.GameOver || (uint)playerIndex >= (uint)State.Players.Length
                || command.Type == "surrender" || (State.Players.Length == 2 && !variant.CityArmors.Any(a => a.Count != 0)))
                return HandleCore(playerIndex, command);
            var startRevision = State.Revision;
            var occurredUtc = _activeRecordedCommandUtc ?? _utcNow();
            return ExecuteVariant(playerIndex, command, startRevision, occurredUtc,
                new List<string>(), null);
        }

        if (command.Type != "resolvePrompt" ||
            playerIndex != pending.Prompt.PlayerIndex ||
            !string.Equals(command.PromptId, pending.Prompt.PromptId, StringComparison.Ordinal))
            return CommandResult.Reject("变体决策请求无效");

        string? raw;
        if (command.Choice is not null && command.CardInstanceIds is { Count: > 0 })
            return CommandResult.Reject("变体决策答案形式冲突");
        if (command.Choice is not null)
            raw = command.Choice;
        else if (command.CardInstanceIds is { Count: 1 })
            raw = command.CardInstanceIds[0];
        else
            return CommandResult.Reject("变体决策缺少唯一答案");
        if (raw is null || !pending.Prompt.ValidChoices.Contains(raw, StringComparer.Ordinal))
            return CommandResult.Reject("变体决策答案无效");

        var answers = new List<string>(pending.Answers) { raw };
        return ExecuteVariant(pending.PlayerIndex, pending.Command, pending.StartRevision,
            pending.OccurredUtc, answers, pending);
    }

    private CommandResult ExecuteVariant(int playerIndex, L12Command command, long startRevision,
        DateTimeOffset occurredUtc, List<string> answers, L12VariantDecision? pending)
    {
        if (RandomState is not { } randomState)
            return CommandResult.Reject("变体分步决策缺少可用的 V2 RandomState");

        var savedActiveUtc = _activeRecordedCommandUtc;
        var currentRevision = State.Revision;
        _activeRecordedCommandUtc = occurredUtc;
        try
        {
            var preview = PreviewVariant(playerIndex, command, startRevision, occurredUtc,
                answers, randomState);
            if (preview.Reject is not null)
                return CommandResult.Reject(preview.Reject);
            if (preview.Missing is not null)
            {
                State.Revision = currentRevision + 1;
                var prompt = preview.Missing with { PromptId = $"variant-{State.Revision}" };
                State.Variant!.PendingChoice = new L12VariantDecision(
                    pending?.PlayerIndex ?? playerIndex,
                    pending?.Command ?? command,
                    startRevision,
                    occurredUtc,
                    new List<string>(answers),
                    prompt);
                return CommandResult.Ok();
            }

            var newRevision = currentRevision + 1;
            State.Revision = startRevision;
            State.Variant!.PendingChoice = null;
            var savedCue = _variantAnswerCue;
            var savedCueIndex = _variantAnswerIndex;
            var savedSteps = _variantChoiceSteps;
            _variantAnswerCue = answers;
            _variantAnswerIndex = 0;
            _variantChoiceSteps = 0;
            try
            {
                var result = HandleCore(playerIndex, command);
                State.Revision = result.Accepted
                    ? Math.Max(State.Revision, newRevision)
                    : Math.Max(State.Revision, currentRevision);
                State.Variant!.PendingChoice = null;
                return result;
            }
            catch (VariantCommandRejectedException ex)
            {
                State.Revision = Math.Max(State.Revision, currentRevision);
                State.Variant!.PendingChoice = null;
                return CommandResult.Reject(ex.Message);
            }
            finally
            {
                _variantAnswerCue = savedCue;
                _variantAnswerIndex = savedCueIndex;
                _variantChoiceSteps = savedSteps;
            }
        }
        finally
        {
            _activeRecordedCommandUtc = savedActiveUtc;
        }
    }

    private string VariantChoose(int player, string kind, string text, Dictionary<string, string> labels)
    {
        if (labels is null || labels.Count == 0)
            throw new VariantCommandRejectedException("变体决策没有可选项");
        if (labels.Count == 1)
        {
            foreach (var only in labels.Keys) return only;
        }
        if (_variantChoiceSteps >= VariantChoiceStepLimit)
            throw new VariantCommandRejectedException("变体决策步骤超过上限");
        _variantChoiceSteps++;

        var cue = _variantAnswerCue;
        var index = _variantAnswerIndex;
        if (cue is null || index >= cue.Count)
            throw new VariantChoiceRequiredException(new L12VariantChoice(
                player, string.Empty, kind, text, labels.Keys.ToArray(),
                new Dictionary<string, string>(labels)));
        var answer = cue[index];
        _variantAnswerIndex = index + 1;
        if (answer is null || !labels.ContainsKey(answer))
            throw new VariantCommandRejectedException("变体决策答案无效");
        return answer;
    }

    private VariantPreview PreviewVariant(int playerIndex, L12Command command, long startRevision,
        DateTimeOffset occurredUtc, List<string> answers, L12RandomState randomState)
    {
        var temp = RestoreCheckpointWithAlternateArt(
            _catalog, JsonSerializer.Serialize(State), randomState, _cardFactSignalSequence,
            _autoPassEmptyResponses, _concealHiddenResponseAvailability,
            () => occurredUtc, _alternateArtUrls);
        temp.State.Variant!.PendingChoice = null;
        temp.State.Revision = startRevision;
        temp._activeRecordedCommandUtc = occurredUtc;
        temp._variantAnswerCue = answers;
        temp._variantAnswerIndex = 0;
        temp._variantChoiceSteps = 0;
        try
        {
            var result = temp.HandleCore(playerIndex, command);
            if (answers.Count > 0 && (!result.Accepted || temp._variantAnswerIndex != answers.Count))
                return new VariantPreview(null, result.Error ?? "选择时点已经改变");
            return new VariantPreview(null, null);
        }
        catch (VariantChoiceRequiredException ex)
        {
            return new VariantPreview(ex.Choice, null);
        }
        catch (VariantCommandRejectedException ex)
        {
            return new VariantPreview(null, ex.Message);
        }
    }

    private int DamageCapacity(L12PlayerState player)
        => Math.Max(0, player.Hp) + (State.Variant?.CityArmors[player.PlayerIndex].Count ?? 0);

    private void ApplyMasterDamage(int seat, int actual, string source)
    {
        var player = State.Players[seat];
        var armor = State.Variant?.CityArmors[seat];
        for (var point = 1; point <= actual; point++)
        {
            if (armor is not { Count: > 0 })
            {
                player.Hp = Math.Max(0, player.Hp - (actual - point + 1));
                return;
            }
            Dictionary<string, string> options = [];
            if (player.Hp > 0) options.Add("hp", $"扣除本体血量（剩余 {player.Hp}）");
            foreach (var card in armor)
                options.Add(card.InstanceId, $"拿取城甲〈{card.Name}〉");
            var choice = VariantChoose(seat, "armor", $"{source} · 第 {point}/{actual} 点伤害，选择承受方式", options);
            if (choice == "hp") player.Hp--;
            else if (!TakeVariantArmor(seat, choice))
                throw new VariantCommandRejectedException("城甲已不可用");
        }
    }

    private int PrivateOpponent(int controller, string[]? eligible = null)
    {
        if (State.Players.Length == 2) return 1 - controller;
        var choices = State.Players.Where(p => !SameSide(p.PlayerIndex, controller)
            && (eligible is null || eligible.Contains(p.PlayerIndex.ToString())))
            .ToDictionary(p => p.PlayerIndex.ToString(), p => $"第 {p.PlayerIndex + 1} 席 · {p.Name}");
        return int.Parse(VariantChoose(controller, "opponent", "指定一名对手执行此效果", choices));
    }

    private sealed record VariantPreview(L12VariantChoice? Missing, string? Reject);

    private sealed class VariantChoiceRequiredException(L12VariantChoice choice)
        : Exception("需要变体选择")
    {
        internal L12VariantChoice Choice { get; } = choice;
    }

    private sealed class VariantCommandRejectedException(string message) : Exception(message);
}
