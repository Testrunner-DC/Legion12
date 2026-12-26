namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private const string PromptNarrativePrefix = "__promptNarrative:";
    private const string PromptNarrativeTitleKey = PromptNarrativePrefix + "title";
    private const string PromptNarrativeSituationKey = PromptNarrativePrefix + "situation";
    private const string PromptNarrativeInstructionKey = PromptNarrativePrefix + "instruction";
    private const string PromptNarrativeWaitingActionKey = PromptNarrativePrefix + "waitingAction";
    private const string PromptNarrativeConsequencePrefix = PromptNarrativePrefix + "consequence:";
    private const string PromptNarrativePaymentStatusKey = PromptNarrativePrefix + "paymentStatus";
    private const string PromptNarrativePaymentSummaryKey = PromptNarrativePrefix + "paymentSummary";
    private const string PromptNarrativeSubmissionConsequenceKey = PromptNarrativePrefix + "submissionConsequence";

    private enum L12PromptWaitingAction
    {
        SetupDecision,
        DisasterBan,
        DisasterPick,
        DisasterReveal,
        TrialOrder,
        InitiativeDecision,
        EffectDecision,
        ResponseDecision,
        CostPayment,
        ResourceReturn,
        CardSelection,
        TargetSelection,
        PositionSelection,
        LibraryArrangement,
        LethalReplacement,
    }

    private sealed record L12PromptNarrativeInput(
        string Title,
        string Situation,
        string Instruction,
        L12PromptWaitingAction WaitingAction,
        IReadOnlyDictionary<string, string>? ChoiceConsequences = null,
        string? PaymentStatus = null,
        string? PaymentSummary = null,
        string? SubmissionConsequence = null);

    private static Dictionary<string, string> WithPromptNarrative(
        Dictionary<string, string>? data,
        L12PromptNarrativeInput narrative)
    {
        data ??= [];
        data[PromptNarrativeTitleKey] = narrative.Title;
        data[PromptNarrativeSituationKey] = narrative.Situation;
        data[PromptNarrativeInstructionKey] = narrative.Instruction;
        data[PromptNarrativeWaitingActionKey] = narrative.WaitingAction.ToString();
        if (narrative.PaymentStatus is { } paymentStatus) data[PromptNarrativePaymentStatusKey] = paymentStatus;
        if (narrative.PaymentSummary is { } paymentSummary) data[PromptNarrativePaymentSummaryKey] = paymentSummary;
        if (narrative.SubmissionConsequence is { } submissionConsequence)
            data[PromptNarrativeSubmissionConsequenceKey] = submissionConsequence;
        foreach (var pair in narrative.ChoiceConsequences ?? new Dictionary<string, string>())
            data[PromptNarrativeConsequencePrefix + pair.Key] = pair.Value;
        return data;
    }

    private static L12PromptNarrativeInput? TakePromptNarrative(Dictionary<string, string> data)
    {
        if (!data.TryGetValue(PromptNarrativeTitleKey, out var title)) return null;
        if (!data.TryGetValue(PromptNarrativeSituationKey, out var situation)
            || !data.TryGetValue(PromptNarrativeInstructionKey, out var instruction)
            || !data.TryGetValue(PromptNarrativeWaitingActionKey, out var waitingAction)
            || !Enum.TryParse<L12PromptWaitingAction>(waitingAction, out var parsedWaitingAction))
            throw new InvalidOperationException("Prompt 叙事输入不完整");
        var consequences = data
            .Where(pair => pair.Key.StartsWith(PromptNarrativeConsequencePrefix, StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key[PromptNarrativeConsequencePrefix.Length..], pair => pair.Value,
                StringComparer.OrdinalIgnoreCase);
        data.TryGetValue(PromptNarrativePaymentStatusKey, out var paymentStatus);
        data.TryGetValue(PromptNarrativePaymentSummaryKey, out var paymentSummary);
        data.TryGetValue(PromptNarrativeSubmissionConsequenceKey, out var submissionConsequence);
        foreach (var key in data.Keys.Where(key => key.StartsWith(PromptNarrativePrefix, StringComparison.Ordinal)).ToArray())
            data.Remove(key);
        return new(title, situation, instruction, parsedWaitingAction, consequences,
            paymentStatus, paymentSummary, submissionConsequence);
    }

    private void RollInitiative()
    {
        int first;
        int second;
        do
        {
            first = _random.Next(1, 7);
            second = _random.Next(1, 7);
        } while (first == second);
        State.InitiativeRolls = [first, second];
        State.DiceWinner = first > second ? 0 : 1;
    }

    private void BuildDisasterPool()
    {
        if (State.DisasterMode == "season"
            || string.Equals(State.OperationsPolicy.DefaultRoomConfig.MatchModeId, "tournament",
                StringComparison.OrdinalIgnoreCase))
        {
            var index = 0;
            foreach (var id in State.OperationsPolicy.DisasterCardIds.Where(id =>
                         !string.Equals(id, L12ActiveDisasterRules.AnnihilationCardId,
                             StringComparison.OrdinalIgnoreCase)))
            {
                if (_catalog.Cards.TryGetValue(id, out var card)
                    && string.Equals(card.CardType, "destruction", StringComparison.OrdinalIgnoreCase))
                    State.DisasterPool.Add(CreateCard(id, $"disaster-season-{++index:00}"));
            }
            return;
        }

        for (var number = 1; number <= 9; number++)
        {
            var id = $"S01-DS{number:00}";
            if (_catalog.Cards.ContainsKey(id))
                State.DisasterPool.Add(CreateCard(id, $"disaster-{number:00}"));
        }
        for (var number = 1; number <= 6; number++)
        {
            var id = $"S02-DS{number:00}";
            if (_catalog.Cards.ContainsKey(id))
                State.DisasterPool.Add(CreateCard(id, $"disaster-s2-{number:00}"));
        }
    }

    private void PrepareLibrariesAndHands(bool applyOptionalSetupDefaults = false)
    {
        foreach (var player in State.Players)
        {
            var startingHandSize = 6;
            // skipPreparation 是服务端测试捷径，无人回答开局 Prompt，所以可显式请求默认使用。
            // 真实对局在 BeginOptionalS2Setup 中由玩家回答“可”效果，这里只根据已建立的区域状态计算起始手牌。
            if (applyOptionalSetupDefaults && player.Library.FirstOrDefault(card => card.CardId == "S02-0305") is { } ring)
            {
                player.Library.Remove(ring);
                PlaceArtifactInRelicZone(player.PlayerIndex, ring);
                AddEvent("setup", player.PlayerIndex, "将〈安德华拉诺特〉从牌库置入圣物区，起始手牌改为4张", ring);
            }
            if (applyOptionalSetupDefaults && player.MasterId == "S02-03M1"
                && player.Library.FirstOrDefault(card => card.CardId == "S02-0301") is { } hammer)
            {
                player.Library.Remove(hammer);
                ResetCardForPrivateZone(hammer);
                AddTrackedHandCard(player, hammer, "library");
                AddEvent("setup", player.PlayerIndex, "〈雷神索尔〉将1张〈雷神之锤〉加入起始手牌", hammer);
            }
            if (player.Relic?.CardId == "S02-0305") startingHandSize = 4;
            if (player.MasterId == "S02-03M1" && player.Hand.Any(card => card.CardId == "S02-0301")) startingHandSize--;
            ShuffleLibrary(player, "对局准备");
            Draw(player, startingHandSize);
            if (_catalog.Cards.GetValueOrDefault(player.MasterId)?.CardType == "divinity") AddMorale(player, 2);
        }
    }

    private void BeginOptionalS2Setup()
    {
        foreach (var player in State.Players)
        {
            if (player.Library.Any(card => card.CardId == "S02-0305"))
                CreatePrompt(player.PlayerIndex, "optional", "游戏开始时，是否将〈安德华拉诺特〉从牌库置入圣物区？",
                    ["yes", "no"], 1, 1, "setup-s2-ring", isPrivate: true,
                    data: WithPromptNarrative(
                        new Dictionary<string, string> { ["yes"] = "置入圣物区", ["no"] = "不发动" },
                        new("安德华拉诺特", "游戏开始时，你可以将牌库中的〈安德华拉诺特〉置入圣物区。",
                            "请选择是否执行；置入后你的起始手牌数量改为4张。",
                            L12PromptWaitingAction.SetupDecision,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["yes"] = "将〈安德华拉诺特〉从牌库置入圣物区，并以4张牌作为起始手牌。",
                                ["no"] = "不执行这个开局效果，按通常数量抽取起始手牌。",
                            })));
            if (player.MasterId == "S02-03M1" && player.Library.Any(card => card.CardId == "S02-0301"))
                CreatePrompt(player.PlayerIndex, "optional", "游戏开始时，是否将牌库1张〈雷神之锤〉加入起始手牌？",
                    ["yes", "no"], 1, 1, "setup-s2-thor-hammer", isPrivate: true,
                    data: WithPromptNarrative(
                        new Dictionary<string, string> { ["yes"] = "加入起始手牌", ["no"] = "不发动" },
                        new("雷神索尔", "游戏开始时，你可以将牌库中的1张〈雷神之锤〉加入起始手牌。",
                            "请选择是否执行；加入的〈雷神之锤〉会占用1张起始手牌名额。",
                            L12PromptWaitingAction.SetupDecision,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["yes"] = "将牌库中的1张〈雷神之锤〉加入起始手牌，再补足其余起始手牌。",
                                ["no"] = "不执行这个开局效果，按通常流程抽取起始手牌。",
                            })));
        }
        if (!State.PendingPrompts.Any(prompt => prompt.Continuation.StartsWith("setup-s2-", StringComparison.Ordinal)))
            FinishOptionalS2Setup();
    }

    private void FinishOptionalS2Setup()
    {
        PrepareLibrariesAndHands();
        BeginTrialOrderingOrMulligan();
    }

    private void BeginTrialOrderingOrMulligan()
    {
        foreach (var player in State.Players.Where(candidate => candidate.SpecialZones.Trials.Count > 1 && !candidate.TrialOrderDone))
        {
            var data = new Dictionary<string, string> { ["layout"] = "single-row", ["sourceZone"] = "trial" };
            foreach (var trial in player.SpecialZones.Trials) AddPromptCardData(data, trial);
            CreatePrompt(player.PlayerIndex, "trial-order", "按本局进行顺序依次选择全部试炼",
                player.SpecialZones.Trials.Select(card => card.InstanceId), player.SpecialZones.Trials.Count,
                player.SpecialZones.Trials.Count, "setup-trial-order", isPrivate: true,
                data: WithPromptNarrative(data,
                    new("安排我方试炼", $"你需要为我方的{player.SpecialZones.Trials.Count}张试炼确定本局完成顺序。",
                        "请按计划完成的先后顺序依次选择全部试炼；确认后将以该顺序进行。",
                        L12PromptWaitingAction.TrialOrder)));
        }
        if (!State.PendingPrompts.Any(item => item.Continuation == "setup-trial-order")) StartMulliganAfterPreparation();
    }

    private L12Prompt CreatePrompt(
        int playerIndex,
        string kind,
        string text,
        IEnumerable<string> choices,
        int min,
        int max,
        string continuation,
        string? stackItemId = null,
        bool isPrivate = true,
        Dictionary<string, string>? data = null)
    {
        var playerText = L12PlayerFacingText.Naturalize(text);
        var validChoices = choices.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        data ??= [];
        var explicitNarrative = TakePromptNarrative(data) ?? DefaultSystemPromptNarrative(kind);
        ValidatePromptNarrative(explicitNarrative, validChoices);
        ExpandGraveyardSelectionDisplay(playerIndex, kind, validChoices, data);
        var explicitlyDisplayedIds = data.GetValueOrDefault("displayCardIds")?
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        var publicLibraryCards = PubliclyExposeHeavenEarthLibraryCards(playerIndex, explicitlyDisplayedIds);
        if (publicLibraryCards.Length > 0) isPrivate = false;
        string[] previewCardIds = string.IsNullOrWhiteSpace(data.GetValueOrDefault("previewCardId"))
            ? []
            : [data["previewCardId"]];
        EnrichPromptCardData(playerIndex, validChoices.Concat(explicitlyDisplayedIds).Concat(previewCardIds), data);
        ApplySharedPromptPresentation(playerIndex, kind, playerText, validChoices, stackItemId, data);
        ApplyDirectBoardChoiceMode(validChoices, data);
        var choiceLabels = BuildPlayerChoiceLabels(playerIndex, kind, playerText, validChoices, data);
        var activation = continuation.Equals("pending-activation", StringComparison.OrdinalIgnoreCase)
            && data.TryGetValue("activationId", out var activationId)
            ? State.PendingActivations.SingleOrDefault(candidate => candidate.ActivationId == activationId)
            : null;
        if (activation is not null && IsPrivateTriggerActivation(activation))
            data[PrivateTriggerDeclaration] = "true";
        var boundResponseId = activation?.ResponseTargetStackItemId
            ?? (continuation.StartsWith("stack-response-", StringComparison.Ordinal) ? stackItemId : null);
        if (boundResponseId is not null && State.EffectStack.FirstOrDefault(item => item.StackItemId == boundResponseId) is { } responseTarget)
        {
            AddBoundResponsePresentation(playerIndex, responseTarget, data);
            playerText += "\n\n" + data["responseContext"];
        }
        var presentation = BuildPromptPresentation(playerIndex, kind, playerText, min, max, data,
            explicitNarrative);
        var prompt = new L12Prompt
        {
            PromptId = $"prompt-{++State.PromptSequence}",
            PlayerIndex = playerIndex,
            Kind = kind,
            Text = playerText,
            ValidChoices = validChoices,
            MinChoose = min,
            MaxChoose = max,
            Continuation = continuation,
            StackItemId = stackItemId,
            ActivationId = activation?.ActivationId,
            SourceInstanceId = activation?.SourceInstanceId,
            SourceCardId = activation?.SourceCardId,
            Step = activation?.CurrentStep,
            CreatedRevision = activation?.CreatedRevision,
            Controller = activation?.Controller,
            IsPrivate = isPrivate,
            Data = data,
            ChoiceLabels = choiceLabels,
            Presentation = presentation,
        };
        State.PendingPrompts.Add(prompt);
        if (continuation == "setup-initiative") ObserveDisasterCaptureStart();
        AddEvent(data.ContainsKey(PrivateTriggerDeclaration) ? "private-trigger-prompt" : "prompt",
            playerIndex, $"等待 {State.Players[playerIndex].Name}：{playerText}");
        return prompt;
    }

    private L12CardInstance[] PubliclyExposeHeavenEarthLibraryCards(int controller,
        IEnumerable<string> instanceIds)
    {
        if (!L12ActiveDisasterRules.LibraryInformationPublic(State.ActiveDisaster?.CardId)) return [];
        var ids = instanceIds.Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (ids.Count == 0) return [];
        var cards = State.Players.SelectMany(player => player.Library)
            .Where(card => ids.Contains(card.InstanceId))
            .DistinctBy(card => card.InstanceId, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        foreach (var card in cards)
            AddEvent("reveal", controller,
                $"〈天地异变〉公开查看牌库顶的〈{card.Name}〉", card);
        return cards;
    }

    private L12PromptPresentation BuildPromptPresentation(int playerIndex, string kind, string playerText,
        int minChoose, int maxChoose, IReadOnlyDictionary<string, string> data,
        L12PromptNarrativeInput? narrative)
    {
        var sourceName = data.GetValueOrDefault("sourceName")?.Trim();
        var separator = playerText.IndexOf('：');
        var inferredTitle = separator > 0 ? playerText[..separator].Trim() : string.Empty;
        var title = !string.IsNullOrWhiteSpace(narrative?.Title)
            ? narrative.Title.Trim()
            : !string.IsNullOrWhiteSpace(sourceName)
            ? sourceName
            : !string.IsNullOrWhiteSpace(inferredTitle)
                ? inferredTitle
                : PromptKindTitle(kind);
        var situation = narrative?.Situation.Trim() ?? data.GetValueOrDefault("effectText")?.Trim();
        if (string.IsNullOrWhiteSpace(situation))
            situation = separator > 0 ? playerText[(separator + 1)..].Trim() : playerText.Trim();
        var instruction = narrative?.Instruction.Trim() ?? PromptInstruction(kind, title, minChoose, maxChoose,
            string.Equals(data.GetValueOrDefault("uiPattern"), "effect-decision", StringComparison.OrdinalIgnoreCase));
        return new L12PromptPresentation
        {
            Title = L12PlayerFacingText.Naturalize(title),
            Situation = L12PlayerFacingText.Naturalize(situation),
            Instruction = L12PlayerFacingText.Naturalize(instruction),
            WaitingSummary = narrative is null
                ? PromptWaitingSummary(kind)
                : PromptWaitingSummary(narrative.WaitingAction),
            // 后果是独立值语义，不与短按钮标签共用实例；没有权威后果时保持为空。
            ChoiceConsequences = narrative?.ChoiceConsequences?.ToDictionary(
                pair => pair.Key,
                pair => L12PlayerFacingText.Naturalize(pair.Value),
                StringComparer.OrdinalIgnoreCase) ?? [],
            PaymentStatus = narrative?.PaymentStatus,
            PaymentSummary = narrative?.PaymentSummary is { } paymentSummary
                ? L12PlayerFacingText.Naturalize(paymentSummary) : null,
            SubmissionConsequence = narrative?.SubmissionConsequence is { } submissionConsequence
                ? L12PlayerFacingText.Naturalize(submissionConsequence) : null,
        };
    }

    private static void ValidatePromptNarrative(L12PromptNarrativeInput? narrative,
        IReadOnlyCollection<string> validChoices)
    {
        if (narrative is null) return;
        if (string.IsNullOrWhiteSpace(narrative.Title)
            || string.IsNullOrWhiteSpace(narrative.Situation)
            || string.IsNullOrWhiteSpace(narrative.Instruction))
            throw new InvalidOperationException("Prompt 叙事标题、情况与指令均不能为空");
        var invalidConsequence = narrative.ChoiceConsequences?.Keys.FirstOrDefault(choice =>
            !validChoices.Contains(choice, StringComparer.OrdinalIgnoreCase));
        if (invalidConsequence is not null)
            throw new InvalidOperationException($"Prompt 选择后果包含无效选项：{invalidConsequence}");
        if (narrative.PaymentStatus is not null
            && (narrative.PaymentStatus is not ("pending" or "paid")
                || string.IsNullOrWhiteSpace(narrative.PaymentSummary)))
            throw new InvalidOperationException("Prompt 费用状态必须是待支付或已支付，且附带费用事实");
    }

    private static L12PromptNarrativeInput? DefaultSystemPromptNarrative(string kind)
        => kind == "initiative"
            ? new("决定先后攻", "掷骰已经结束，点数较高的一方取得先后攻决定权。",
                "请选择由哪一方先攻；确认后将继续进行对局准备。",
                L12PromptWaitingAction.InitiativeDecision,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["first"] = "你将成为先攻玩家，对方成为后攻玩家。",
                    ["second"] = "你将成为后攻玩家，对方成为先攻玩家。",
                })
            : null;

    private static string PromptKindTitle(string kind)
    {
        if (kind.Contains("disaster", StringComparison.OrdinalIgnoreCase)) return "天灾准备";
        if (kind.Contains("trial", StringComparison.OrdinalIgnoreCase)) return "试炼安排";
        if (kind.Contains("slot", StringComparison.OrdinalIgnoreCase)) return "选择战场位置";
        if (kind.Contains("morale", StringComparison.OrdinalIgnoreCase)
            || kind.Contains("resource", StringComparison.OrdinalIgnoreCase)
            || kind.Contains("cost", StringComparison.OrdinalIgnoreCase)) return "选择支付方式";
        if (kind.Contains("target", StringComparison.OrdinalIgnoreCase)) return "选择效果对象";
        if (kind.Contains("card", StringComparison.OrdinalIgnoreCase)
            || kind is "discard" or "search" or "order") return "选择卡牌";
        return kind switch
        {
            "initiative" => "决定先后攻",
            "response" => "响应确认",
            "optional" or "option" => "效果确认",
            _ => "操作确认",
        };
    }

    private static string PromptInstruction(string kind, string title, int minChoose, int maxChoose,
        bool effectDecision)
    {
        if (effectDecision || kind is "optional" or "option") return $"请决定是否执行〈{title}〉的效果。";
        if (kind == "response") return "请决定是否响应当前效果。";
        if (kind.Contains("slot", StringComparison.OrdinalIgnoreCase)) return "请选择一个合法的战场位置。";
        if (kind.Contains("target", StringComparison.OrdinalIgnoreCase)) return "请选择本次效果的合法对象。";
        if (kind.Contains("resource", StringComparison.OrdinalIgnoreCase)
            || kind.Contains("cost", StringComparison.OrdinalIgnoreCase)) return "请选择本次操作要支付或返还的资源。";
        if (kind.Contains("card", StringComparison.OrdinalIgnoreCase)
            || kind is "discard" or "search" or "order")
            return minChoose == maxChoose
                ? $"请选择 {minChoose} 项并确认。"
                : $"请选择 {minChoose} 至 {maxChoose} 项并确认。";
        return "请根据当前情况完成选择并确认。";
    }

    private static string PromptWaitingSummary(string kind)
    {
        var action = kind switch
        {
            "initiative" => "正在选择先攻或后攻",
            "disaster-ban" => "正在禁用天灾",
            "disaster-pick" => "正在选择天灾",
            "disaster-reveal" => "正在确认随机公开天灾",
            "disaster-trigger" => "正在确认天灾信息",
            "response" => "正在决定是否响应",
            "optional" or "option" => "正在决定是否发动效果",
            "slot" => "正在选择战场位置",
            "trial-order" => "正在安排试炼顺序",
            _ when kind.Contains("target", StringComparison.OrdinalIgnoreCase) => "正在选择效果对象",
            _ when kind.Contains("resource", StringComparison.OrdinalIgnoreCase)
                || kind.Contains("cost", StringComparison.OrdinalIgnoreCase) => "正在选择如何支付费用",
            _ when kind.Contains("card", StringComparison.OrdinalIgnoreCase)
                || kind is "discard" or "search" or "order" => "正在完成卡牌选择",
            _ => "正在完成当前操作",
        };
        return $"对手{action}";
    }

    private static string PromptWaitingSummary(L12PromptWaitingAction action)
    {
        var text = action switch
        {
            L12PromptWaitingAction.SetupDecision => "正在决定是否执行开局效果",
            L12PromptWaitingAction.DisasterBan => "正在禁用天灾",
            L12PromptWaitingAction.DisasterPick => "正在选择天灾",
            L12PromptWaitingAction.DisasterReveal => "正在确认随机公开天灾",
            L12PromptWaitingAction.TrialOrder => "正在安排试炼顺序",
            L12PromptWaitingAction.InitiativeDecision => "正在选择先攻或后攻",
            L12PromptWaitingAction.EffectDecision => "正在决定是否发动效果",
            L12PromptWaitingAction.ResponseDecision => "正在决定是否响应",
            L12PromptWaitingAction.CostPayment => "正在支付费用",
            L12PromptWaitingAction.ResourceReturn => "正在返还资源",
            L12PromptWaitingAction.CardSelection => "正在完成卡牌选择",
            L12PromptWaitingAction.TargetSelection => "正在选择效果对象",
            L12PromptWaitingAction.PositionSelection => "正在选择战场位置",
            L12PromptWaitingAction.LibraryArrangement => "正在整理牌库",
            L12PromptWaitingAction.LethalReplacement => "正在决定是否发动致命代替",
            _ => "正在完成当前操作",
        };
        return $"对手{text}";
    }

    /// <summary>
    /// 墓地是公开区域。任何从墓地选择卡牌的效果都展示对应墓地的完整内容，
    /// 但 ValidChoices 仍只包含当前效果的合法对象，前端据此灰置不可选卡牌。
    /// 该规则位于公共 Prompt 入口，避免各卡效只把候选子集塞进弹框。
    /// </summary>
    // 展示集合里"可选对象"排在前面，"不可选但可见"的对象排在后面，顺序稳定。
    private static string[] OrderLegalCandidatesFirst(IReadOnlyList<string> ids, IReadOnlyCollection<string> validChoices)
    {
        if (ids.Count == 0) return [];
        var legal = validChoices.Where(id => id is not ("skip" or "cancel"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return ids.Where(legal.Contains).Concat(ids.Where(id => !legal.Contains(id)))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private void ExpandGraveyardSelectionDisplay(int playerIndex, string kind,
        IReadOnlyCollection<string> validChoices, Dictionary<string, string> data)
    {
        // 合法候选前置适用于所有"展示完整集合、只允许其中一部分"的选择型提示，
        // 不只是墓地选择（用户 2026-12-11：相关效果也可以这样调整）。
        var existingIds = data.GetValueOrDefault("displayCardIds")?
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        existingIds = OrderLegalCandidatesFirst(existingIds, validChoices);
        if (existingIds.Length > 0) data["displayCardIds"] = string.Join('|', existingIds);
        if (!kind.Equals("grave-card", StringComparison.OrdinalIgnoreCase)) return;
        var legalIds = validChoices.Where(id => id is not ("skip" or "cancel"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var matchingOwners = State.Players
            .Where(player => player.Graveyard.Any(card => legalIds.Contains(card.InstanceId)))
            .ToArray();
        if (matchingOwners.Length == 0) matchingOwners = [State.Players[playerIndex]];
        var existing = data.GetValueOrDefault("displayCardIds")?
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        // 合法候选必须排在前面：墓地按追加顺序排列，刚进墓的罐子/卡在末尾，
        // 玩家每次都要横向拉到最右才点得到（BUG-20261209-b45213ed）。
        var all = existing.Concat(matchingOwners.SelectMany(player => player.Graveyard)
                .Select(card => card.InstanceId))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var displayed = all.Where(legalIds.Contains).Concat(all.Where(id => !legalIds.Contains(id))).ToArray();
        if (displayed.Length > 0) data["displayCardIds"] = string.Join('|', displayed);
        AddUnavailableCardChoiceReasons(data, displayed, validChoices,
            "该卡不符合本次效果的选择条件");
        data.TryAdd("sourceZone", "graveyard");
    }

    private static void AddUnavailableCardChoiceReasons(Dictionary<string, string> data,
        IEnumerable<string> displayedIds, IEnumerable<string> legalChoiceIds, string reason)
    {
        var legal = legalChoiceIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in displayedIds.Distinct(StringComparer.OrdinalIgnoreCase))
            if (!legal.Contains(id)) data.TryAdd($"disabledChoice:{id}", reason);
    }

    /// <summary>
    /// 所有卡效选择只从这里取得界面语义。卡牌实现只声明“可见对象/合法对象/费用”，
    /// 不再各自决定卡图排列、发动按钮或把内部协议文本交给前端猜测。
    /// </summary>
    private void ApplySharedPromptPresentation(int playerIndex, string kind, string playerText,
        IReadOnlyList<string> validChoices, string? stackItemId, Dictionary<string, string> data)
    {
        var stackItem = stackItemId is null ? null : State.EffectStack.Concat(State.DeferredEffectStack)
            .FirstOrDefault(item => item.StackItemId == stackItemId);
        if (stackItem is not null && stackItem.Data.GetValueOrDefault("eventType") != "effect-hand-add")
        {
            data.TryAdd("sourceInstanceId", stackItem.SourceInstanceId);
            data.TryAdd("sourceCardId", stackItem.SourceCardId);
            data.TryAdd("sourceName", stackItem.SourceName);
            data.TryAdd("effectText", stackItem.Text);
            var source = FindSource(stackItem) ?? stackItem.SourceSnapshot;
            if (source is not null && (!source.Hidden || stackItem.Controller == playerIndex))
                AddPromptCardData(data, source);
        }

        var choiceSet = validChoices.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var hasDecisionPresentation = string.Equals(data.GetValueOrDefault("uiPattern"),
            "effect-decision", StringComparison.OrdinalIgnoreCase);
        var hasBinaryDecision = TryGetBinaryEffectDecisionChoices(validChoices,
            out var affirmativeChoice, out var declineChoice);
        var isMultiModeDecision = kind == "option"
            && validChoices.Count > 2
            && validChoices.All(choice => choice.StartsWith("mode:", StringComparison.OrdinalIgnoreCase))
            && validChoices.Any(choice => choice.Equals("mode:none", StringComparison.OrdinalIgnoreCase));
        var isDecision = kind is "optional" or "option"
            && (isMultiModeDecision
                || hasBinaryDecision
                && (hasDecisionPresentation
                    || choiceSet.SetEquals(["yes", "no"])
                    || choiceSet.SetEquals(["mode:use", "mode:none"])));
        if (isDecision)
        {
            data["uiPattern"] = "effect-decision";
            if (hasBinaryDecision)
            {
                data[affirmativeChoice] = "发动";
                data[declineChoice] = "不发动";
            }

            if (stackItem is null)
            {
                var separator = playerText.IndexOf('：');
                if (separator > 0)
                {
                    data.TryAdd("sourceName", playerText[..separator]);
                    data.TryAdd("effectText", playerText[(separator + 1)..]);
                }
            }
        }

        var cardChoiceKinds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "card", "cards", "hand-card", "hand-cards", "discard", "discard-cost",
            "discard-or-decline", "optional-card", "search", "library-search", "grave-card",
            "opponent-hand-card", "optional-cards", "order", "trial-order", "disaster-ban",
            "disaster-pick",
        };
        var explicitDisplayIds = data.GetValueOrDefault("displayCardIds")?
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        var metadataIds = data.Keys
            .Where(key => key.EndsWith(":cardId", StringComparison.OrdinalIgnoreCase))
            .Select(key => key[..^":cardId".Length])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var choiceCardIds = validChoices
            .Where(choice => metadataIds.Contains(choice, StringComparer.OrdinalIgnoreCase))
            .ToArray();
        var anonymousCardBackIds = validChoices
            .Where(choice => data.ContainsKey($"{choice}:image")
                && !data.ContainsKey($"{choice}:cardId"))
            .ToArray();
        var isCardChoice = explicitDisplayIds.Length > 0
            || choiceCardIds.Length > 0
            || (cardChoiceKinds.Contains(kind) && anonymousCardBackIds.Length > 0);
        if (!isCardChoice) return;

        data.TryAdd("cardSelection", "true");
        data.TryAdd("layout", "single-row");
        if (kind.Contains("hand", StringComparison.OrdinalIgnoreCase) || kind.StartsWith("discard", StringComparison.OrdinalIgnoreCase))
            data.TryAdd("sourceZone", "hand");

        var displayed = explicitDisplayIds.Concat(choiceCardIds)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (displayed.Length == 0) displayed = anonymousCardBackIds;
        if (displayed.Length > 0) data["displayCardIds"] = string.Join('|', displayed);
    }

    private static bool TryGetBinaryEffectDecisionChoices(IReadOnlyCollection<string> choices,
        out string affirmativeChoice, out string declineChoice)
    {
        var distinctChoices = choices.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var decline = distinctChoices.FirstOrDefault(choice =>
            choice.Equals("mode:none", StringComparison.OrdinalIgnoreCase)
            || choice.Equals("no", StringComparison.OrdinalIgnoreCase));
        declineChoice = decline ?? string.Empty;
        affirmativeChoice = decline is null
            ? string.Empty
            : distinctChoices.FirstOrDefault(choice =>
                !choice.Equals(decline, StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        return distinctChoices.Length == 2
            && !string.IsNullOrWhiteSpace(declineChoice)
            && !string.IsNullOrWhiteSpace(affirmativeChoice);
    }

    private static readonly IReadOnlyDictionary<string, string> CommonPlayerChoiceLabels
        = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["first"] = "选择先攻", ["second"] = "选择后攻",
            ["yes"] = "是", ["no"] = "否", ["agree"] = "同意", ["refuse"] = "不同意",
            ["pass"] = "不响应", ["skip"] = "不发动", ["confirm"] = "确认信息", ["cancel"] = "取消",
            ["top"] = "牌库顶部", ["bottom"] = "牌库底部", ["recruit"] = "活跃登场",
            ["discard"] = "弃置", ["suppress"] = "使其失去效果", ["front"] = "前排", ["back"] = "后排",
            ["single"] = "选择1张", ["all"] = "全部", ["field"] = "战场", ["hand"] = "手牌",
            ["draw"] = "抽取1张牌", ["heal"] = "我方主宰增加1点血量",
            ["normal"] = "普通登场", ["extra"] = "支付额外费用", ["promotion"] = "晋升登场",
            ["rune"] = "获得1枚符文", ["trial"] = "试炼进度+1", ["kill"] = "击杀军团",
            ["recover"] = "回收卡牌", ["free-tactic"] = "主动战术无需消耗费用",
            ["back-master"] = "后排远程军团可进攻主宰",
            ["mode:none"] = "不发动", ["mode:draw"] = "抽取1张牌",
            ["mode:heal"] = "我方主宰增加1点血量", ["mode:move"] = "位移军团",
            ["mode:search"] = "检索牌库", ["mode:recover"] = "回收卡牌",
            ["mode:damage"] = "分配兵力伤害", ["mode:debuff"] = "削弱军团",
            ["mode:buff"] = "消耗1士气，使所选【圆桌骑士】军团本回合兵力+2000", ["mode:trial"] = "试炼进度+1",
            ["mode:rune"] = "获得1枚符文", ["mode:charge"] = "获得冲锋",
            ["mode:mandatory"] = "试炼进度+1",
            ["mode:normal"] = "目标本回合兵力-1000", ["mode:strong"] = "额外休整1张活跃〈陵墓守卫〉，目标本回合兵力-3000",
            ["mode:second"] = "消耗并翻转1神力：选择对方1张军团，本回合兵力-2000", ["mode:use"] = "发动",
            ["mode:all"] = "对全部目标生效",
            ["mode:front"] = "选择前排",
            ["mode:back"] = "选择后排",
            ["mode:single"] = "选择1张军团",
            ["mode:kill"] = "击杀目标军团",
            ["mode:morale"] = "追加休整士气",
            ["mode:mill"] = "弃置牌库顶部2张牌",
            ["mode:discard"] = "盲选并弃置对方1张手牌",
            ["mode:suppress"] = "令目标效果无效并削弱目标军团",
            ["mode:row-cost"] = "选择对方1排并降低费用",
            ["mode:front-attack"] = "本回合我方前排所有【高天原】军团进攻时兵力+1000",
            ["mode:free-move"] = "获得免费前后位移",
            ["mode:grave"] = "从墓地选择公开卡牌",
            ["mode:library"] = "结算时查看牌库并选择",
            ["mode:entry"] = "使军团登场",
            ["mode:revive"] = "从墓地使军团登场",
            ["mode:summon"] = "使已声明军团登场",
            ["mode:shock"] = "所选军团本回合震击伤害+2000",
            ["mode:ranged"] = "所选远程军团本回合进攻时兵力+2000",
            ["mode:tomb-guards"] = "弃置我方战场2张〈陵墓守卫〉",
            ["mode:morale-legions"] = "消耗士气并弃置我方战场2张军团",
            ["mode:block"] = "抵挡本次进攻",
            ["mode:negate"] = "无效该效果",
            ["mode:pending"] = "等待后续选择",
            ["mode:hit"] = "符合条件，弃置公开卡牌",
            ["mode:return"] = "不符合条件，置于牌库底部",
            ["mode:invalidate"] = "令本次抵挡或支援无效",
            ["row:0"] = "选择前排", ["row:1"] = "选择后排",
            ["pay:god-power"] = "支付神力", ["buff:strong"] = "获得强攻", ["buff:shock"] = "获得震击",
        };

    private Dictionary<string, string> BuildPlayerChoiceLabels(
        int playerIndex,
        string promptKind,
        string promptText,
        IReadOnlyList<string> choices,
        IReadOnlyDictionary<string, string> data)
    {
        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static bool IsSlot(string choice)
        {
            var parts = choice.Split(':');
            return parts.Length == 2 && int.TryParse(parts[0], out var row) && int.TryParse(parts[1], out var slot)
                && row is >= 0 and < 2 && slot is >= 0 and < 4;
        }
        for (var index = 0; index < choices.Count; index++)
        {
            var choice = choices[index];
            var battlefield = BattlefieldPlayerChoiceLabel(playerIndex, choice, data);
            if (battlefield is not null)
            {
                labels[choice] = L12PlayerFacingText.Naturalize(battlefield);
                continue;
            }
            if (IsSlot(choice))
            {
                labels[choice] = StructuredPlayerChoiceLabel(playerIndex, choice, data)!;
                continue;
            }
            if (data.TryGetValue(choice, out var supplied) && IsNaturalLanguageChoiceLabel(choice, supplied))
            {
                labels[choice] = L12PlayerFacingText.Naturalize(supplied.Trim());
                continue;
            }
            if (CommonPlayerChoiceLabels.TryGetValue(choice, out var common))
            {
                labels[choice] = L12PlayerFacingText.Naturalize(common);
                continue;
            }
            var contextual = ContextualPlayerChoiceLabel(promptKind, promptText, choice);
            if (contextual is not null)
            {
                labels[choice] = L12PlayerFacingText.Naturalize(contextual);
                continue;
            }
            var card = FindPromptCard(playerIndex, choice);
            if (card is not null)
            {
                labels[choice] = L12PlayerFacingText.Naturalize(card.Name);
                continue;
            }
            labels[choice] = L12PlayerFacingText.Naturalize(
                StructuredPlayerChoiceLabel(playerIndex, choice, data) ?? $"效果选项 {index + 1}");
        }
        return labels;
    }

    private string? BattlefieldPlayerChoiceLabel(int viewer, string choice,
        IReadOnlyDictionary<string, string> data)
    {
        foreach (var player in State.Players)
        {
            for (var row = 0; row < player.Field.Length; row++)
            {
                for (var slot = 0; slot < player.Field[row].Length; slot++)
                {
                    var card = player.Field[row][slot];
                    if (card?.InstanceId.Equals(choice, StringComparison.OrdinalIgnoreCase) != true) continue;
                    var location = PlayerBattlefieldSlotLabel(viewer, player.PlayerIndex, row, slot);
                    if (card.Hidden && player.PlayerIndex != viewer) return location;
                    var identity = data.TryGetValue(choice, out var supplied)
                        && IsNaturalLanguageChoiceLabel(choice, supplied)
                        ? supplied.Trim()
                        : card.Name;
                    return $"{identity} · {location}";
                }
            }
        }
        return null;
    }

    private static string PlayerBattlefieldSlotLabel(int viewer, int controller, int row, int slot)
    {
        var column = slot switch { 0 => "左格", 1 => "中格", 2 => "右格", _ => throw new ArgumentOutOfRangeException(nameof(slot)) };
        return $"{(viewer == controller ? "我方" : "对方")}{(row == 0 ? "前排" : "后排")}{column}";
    }

    private static string? ContextualPlayerChoiceLabel(string promptKind, string promptText, string choice)
    {
        if (choice.Equals("play", StringComparison.OrdinalIgnoreCase))
            return promptText.Contains("登场", StringComparison.Ordinal) ? "活跃登场" : "打出";
        if ((promptKind.Equals("option", StringComparison.OrdinalIgnoreCase)
                || promptKind.Equals("disaster-value", StringComparison.OrdinalIgnoreCase))
            && promptText.Contains("天灾值", StringComparison.Ordinal)
            && int.TryParse(choice, out var delta) && delta is >= -2 and <= 2)
            return delta switch
            {
                < 0 => $"天灾值减少{-delta}点",
                > 0 => $"天灾值增加{delta}点",
                _ => "天灾值不变",
            };
        return null;
    }

    private string? StructuredPlayerChoiceLabel(int playerIndex, string choice,
        IReadOnlyDictionary<string, string> data)
    {
        if (choice.StartsWith("rune:", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(choice.AsSpan(5), out var runeIndex))
            return $"第{runeIndex}枚符文";
        if (choice.StartsWith("battlefield:", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(choice.AsSpan("battlefield:".Length), out var battlefield)
            && battlefield >= 0 && battlefield < State.Players.Length)
            return $"{State.Players[battlefield].Name}的战场";
        if (choice.StartsWith("discard:", StringComparison.OrdinalIgnoreCase))
        {
            var card = State.Players[playerIndex].Hand
                .FirstOrDefault(candidate => candidate.InstanceId.Equals(choice["discard:".Length..], StringComparison.OrdinalIgnoreCase));
            return card is null ? "弃置所选手牌" : $"弃置〈{card.Name}〉";
        }
        var slot = choice.Split(':');
        if (slot.Length == 2 && int.TryParse(slot[0], out var row) && int.TryParse(slot[1], out var column)
            && row is >= 0 and < 2 && column is >= 0 and < 3)
        {
            var controller = int.TryParse(data.GetValueOrDefault("targetPlayerIndex"), out var target)
                && target is >= 0 and < 2 ? target : playerIndex;
            return PlayerBattlefieldSlotLabel(playerIndex, controller, row, column);
        }
        return null;
    }

    private static bool IsNaturalLanguageChoiceLabel(string choice, string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals(choice, StringComparison.OrdinalIgnoreCase)) return false;
        var token = value.Trim();
        return token.Any(character => character is >= '\u3400' and <= '\u9fff')
            && !token.StartsWith("mode:", StringComparison.OrdinalIgnoreCase)
            && !token.StartsWith("continuation:", StringComparison.OrdinalIgnoreCase)
            && !token.StartsWith("action:", StringComparison.OrdinalIgnoreCase)
            && !token.StartsWith("prompt-", StringComparison.OrdinalIgnoreCase)
            && !token.StartsWith("activation-", StringComparison.OrdinalIgnoreCase)
            && !token.StartsWith("stack-", StringComparison.OrdinalIgnoreCase);
    }

    private L12Prompt CreateAnonymousHandChoicePrompt(
        int playerIndex,
        IReadOnlyCollection<L12CardInstance> hiddenCards,
        string kind,
        string text,
        int min,
        int max,
        string continuation,
        string? stackItemId = null,
        Dictionary<string, string>? data = null)
    {
        var randomized = hiddenCards.ToList();
        Shuffle(randomized);
        var promptSequence = State.PromptSequence + 1;
        var slots = Enumerable.Range(1, randomized.Count)
            .Select(index => $"hidden-hand-slot-{promptSequence}-{index}")
            .ToArray();
        data ??= [];
        for (var index = 0; index < slots.Length; index++)
        {
            data[slots[index]] = $"对方手牌 {index + 1}";
            data[$"{slots[index]}:image"] = "/assets/l12/card-back-official-v3.webp";
        }
        WithPromptNarrative(data,
            new(data.GetValueOrDefault("sourceName") ?? "选择对方手牌", text,
                min == max
                    ? $"请从这些身份未公开的手牌中选择{min}张并确认。"
                    : $"请从这些身份未公开的手牌中选择{min}至{max}张并确认。",
                L12PromptWaitingAction.CardSelection));
        var prompt = CreatePrompt(playerIndex, kind, text, slots, min, max, continuation,
            stackItemId, isPrivate: true, data: data);
        for (var index = 0; index < slots.Length; index++)
            prompt.HiddenChoiceMap[slots[index]] = randomized[index].InstanceId;
        return prompt;
    }

    private static string ResolveHiddenPromptChoice(L12Prompt prompt, string choice)
        => prompt.HiddenChoiceMap.GetValueOrDefault(choice, choice);

    /// <summary>
    /// 所有公开场面与同质资源的选择都在棋盘上直接完成。此规则放在 Prompt 公共入口，
    /// 避免卡效分支分别设置 choiceMode 后再次出现编号弹框或同类效果交互不一致。
    /// 私有区域（手牌、牌库、墓地）仍使用单行卡图选择器。
    /// </summary>
    private void ApplyDirectBoardChoiceMode(IReadOnlyCollection<string> choices, Dictionary<string, string> data)
    {
        if (data.ContainsKey("choiceMode")) return;
        var materialChoices = choices.Where(choice => choice is not ("skip" or "yes" or "no" or "pass")
            && !choice.StartsWith("mode:", StringComparison.OrdinalIgnoreCase)
            && !choice.StartsWith("discard:", StringComparison.OrdinalIgnoreCase)
            && !choice.StartsWith("pay:", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (materialChoices.Length == 0) return;

        var fieldIds = State.Players.SelectMany(player => player.Field.SelectMany(row => row))
            // 盖伏对象的位置与实例属于公开场面；能点选不等于能查看其身份。
            // 卡名/效果/卡图仍由 FindPromptCard 的查看者权限独立过滤。
            .Where(card => card is not null).Select(card => card!.InstanceId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var moraleIds = State.Players.SelectMany(player => player.Morale).Select(card => card.InstanceId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        static bool IsRune(string choice) => choice.StartsWith("rune:", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(choice.AsSpan(5), out var index) && index is >= 1 and <= 3;
        static bool IsSlot(string choice)
        {
            var parts = choice.Split(':');
            return parts.Length == 2 && int.TryParse(parts[0], out var row) && int.TryParse(parts[1], out var slot)
                && row is >= 0 and < 2 && slot is >= 0 and < 4;
        }

        if (materialChoices.All(fieldIds.Contains)) data["choiceMode"] = "board-target";
        else if (materialChoices.All(choice => moraleIds.Contains(choice) || IsRune(choice)))
            data["choiceMode"] = "resource-selection";
        else if (materialChoices.All(choice => fieldIds.Contains(choice) || moraleIds.Contains(choice) || IsRune(choice)))
            data["choiceMode"] = "board-selection";
        else if (materialChoices.All(IsSlot)) data["choiceMode"] = "board-slot";
    }

    private void EnrichPromptCardData(int viewer, IEnumerable<string> choices, Dictionary<string, string> data)
    {
        foreach (var id in choices.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var card = FindPromptCard(viewer, id);
            if (card is null) continue;
            AddPromptCardData(data, card);
        }
    }

    private void AddPromptCardData(Dictionary<string, string> data, L12CardInstance card)
    {
        var id = card.InstanceId;
        data.TryAdd(id, card.Name);
        data.TryAdd($"{id}:name", card.Name);
        if (!string.IsNullOrWhiteSpace(card.ImageUrl)) data.TryAdd($"{id}:image", card.ImageUrl);
        if (!string.IsNullOrWhiteSpace(card.EffectText)) data.TryAdd($"{id}:effect", card.EffectText);
        data.TryAdd($"{id}:cardId", card.CardId);
        data.TryAdd($"{id}:cardType", card.CardType);
        data.TryAdd($"{id}:isCounterTactic", card.IsCounterTactic ? "true" : "false");
        data.TryAdd($"{id}:faction", card.Faction);
        if (PromptCardZone(card) is { } zone) data.TryAdd($"{id}:zone", zone);
        if (card.Traits.Count > 0) data.TryAdd($"{id}:traits", string.Join('|', card.Traits));
        if (!string.IsNullOrWhiteSpace(card.Profession)) data.TryAdd($"{id}:profession", card.Profession);
        data.TryAdd($"{id}:hasPrintedCost", card.HasPrintedCost ? "true" : "false");
        if (card.HasPrintedCost) data.TryAdd($"{id}:cost", card.CurrentCost.ToString());
        data.TryAdd($"{id}:troops", card.CurrentTroops.ToString());
        data.TryAdd($"{id}:baseTroops", Math.Max(0, card.BaseTroops).ToString());
        data.TryAdd($"{id}:disasterLevel", card.DisasterLevel.ToString());
    }

    private string? PromptCardZone(L12CardInstance card)
    {
        foreach (var player in State.Players)
        {
            if (player.Hand.Contains(card)) return "手牌";
            if (player.Library.Contains(card)) return "牌库";
            if (player.Graveyard.Contains(card)) return "墓地";
            if (player.Removed.Contains(card)) return "移除区";
            if (player.Resolving.Contains(card)) return "结算区";
            if (player.Field.SelectMany(row => row).Any(candidate => ReferenceEquals(candidate, card))) return "战场";
            if (ReferenceEquals(player.Relic, card) || player.ExtraRelics.Contains(card)) return "圣物区";
            if (player.SpecialZones.GodPower.Contains(card)) return "神力区";
            if (player.SpecialZones.Trials.Contains(card)) return "试炼区";
            if (player.SpecialZones.CanopicProgress.Contains(card)) return "卡诺匹斯区";
        }
        if (ReferenceEquals(State.ActiveDisaster, card)
            || State.DisasterPool.Contains(card)
            || State.DisasterDeck.Contains(card)
            || State.BannedDisasters.Contains(card)
            || State.RemovedDisasters.Contains(card)
            || State.SelectedDisasters.Contains(card)
            || State.RevealedDisasters.Contains(card)
            || State.ChosenDisasters.Contains(card))
            return "天灾区";
        return null;
    }

    private L12CardInstance? FindPromptCard(int viewer, string instanceId)
    {
        var mine = State.Players[viewer];
        var card = mine.Hand.Concat(mine.Library).Concat(mine.Graveyard).Concat(mine.Removed)
            .Concat(mine.Resolving).Concat(mine.ExtraRelics).Concat(mine.SpecialZones.GodPower)
            .Concat(mine.SpecialZones.Trials).Concat(mine.SpecialZones.CanopicProgress)
            .FirstOrDefault(item => item.InstanceId == instanceId)
            ?? mine.Field.SelectMany(row => row).FirstOrDefault(item => item?.InstanceId == instanceId)
            ?? (mine.Relic?.InstanceId == instanceId ? mine.Relic : null);
        if (card is not null) return card;

        foreach (var other in State.Players)
        {
            if (other.PlayerIndex == viewer) continue;
            card = other.Field.SelectMany(row => row).FirstOrDefault(item => item?.InstanceId == instanceId)
                ?? other.Graveyard.Concat(other.Removed).Concat(other.Resolving).Concat(other.ExtraRelics)
                    .FirstOrDefault(item => item.InstanceId == instanceId)
                ?? (other.Relic?.InstanceId == instanceId ? other.Relic : null);
            if (card is not null && !card.Hidden) return card;
        }

        return State.DisasterPool.Concat(State.DisasterDeck).Concat(State.BannedDisasters)
            .Concat(State.RemovedDisasters).Concat(State.SelectedDisasters).Concat(State.RevealedDisasters)
            .Concat(State.ChosenDisasters)
            .Append(State.ActiveDisaster).FirstOrDefault(item => item?.InstanceId == instanceId);
    }

    // A synchronous resolver can finish its current item before it registers
    // delegated work. Empty state containers during that call are not an idle
    // boundary. These fields are call-stack bookkeeping, never checkpoint data.
    private int _effectWorkDispatchDepth;
    private bool _stackProgressRequested;
    private bool _stackProgressDraining;
    private bool _stackProgressSuppressStateDeathTriggers;

    private T WithinEffectWorkDispatch<T>(Func<T> continuation)
    {
        _effectWorkDispatchDepth++;
        var returnedNormally = false;
        try
        {
            var result = continuation();
            returnedNormally = true;
            return result;
        }
        finally
        {
            _effectWorkDispatchDepth--;
            if (_effectWorkDispatchDepth == 0)
            {
                if (returnedNormally) DrainRequestedStackProgress();
                else
                {
                    _stackProgressRequested = false;
                    _stackProgressSuppressStateDeathTriggers = false;
                }
            }
        }
    }

    private void RequestStackProgress(bool suppressStateDeathTriggers = false)
    {
        _stackProgressRequested = true;
        _stackProgressSuppressStateDeathTriggers |= suppressStateDeathTriggers
            || State.Phase == L12Phase.Disaster
            || State.EffectStack.Any(item => item.Trigger == "disaster");
        if (_effectWorkDispatchDepth == 0) DrainRequestedStackProgress();
    }

    private void DrainRequestedStackProgress()
    {
        if (_effectWorkDispatchDepth != 0 || _stackProgressDraining) return;
        _stackProgressDraining = true;
        try
        {
            while (_stackProgressRequested)
            {
                _stackProgressRequested = false;
                if (State.Phase == L12Phase.GameOver)
                {
                    _stackProgressSuppressStateDeathTriggers = false;
                    return;
                }
                ContinueFinishedStackProgress();
                ClearStaleLethalEventProtections();
            }
        }
        catch
        {
            _stackProgressRequested = false;
            _stackProgressSuppressStateDeathTriggers = false;
            throw;
        }
        finally
        {
            _stackProgressDraining = false;
        }
    }

    private CommandResult ResolvePromptCore(int playerIndex, L12Command command)
        => WithinEffectWorkDispatch(() =>
        {
            var result = ResolvePromptWithinEffectWork(playerIndex, command);
            // Declining a declaration can end current work without creating or
            // finishing a stack item. Resume its resource/trigger tail as well.
            if (result.Accepted) RequestStackProgress();
            return result;
        });

    private CommandResult ResolvePromptWithinEffectWork(int playerIndex, L12Command command)
    {
        if (string.IsNullOrWhiteSpace(command.PromptId)) return CommandResult.Reject("缺少 promptId");
        var prompt = State.PendingPrompts.FirstOrDefault(item => item.PromptId == command.PromptId);
        if (prompt is null) return CommandResult.Reject("选择请求不存在或已结算");
        if (prompt.PlayerIndex != playerIndex) return CommandResult.Reject("不能替其他玩家作出选择");
        L12PendingActivation? boundActivation = null;
        if (prompt.Continuation.Equals("pending-activation", StringComparison.OrdinalIgnoreCase)
            && !TryGetBoundPendingActivation(prompt, command, out boundActivation, out var bindingError))
            return CommandResult.Reject(bindingError);
        var chosen = new List<string>();
        if (prompt.Data.GetValueOrDefault("placementMode") is "split-top-bottom" or "all-top-bottom" or "all-bottom")
        {
            var mode = prompt.Data["placementMode"];
            if (mode == "all-bottom" && command.TopCardInstanceIds is { Count: > 0 })
                return CommandResult.Reject("这些卡牌必须全部放回牌库底部");
            if (mode == "all-top-bottom" && command.TopCardInstanceIds is { Count: > 0 }
                && command.BottomCardInstanceIds is { Count: > 0 })
                return CommandResult.Reject("这些卡牌必须全部放回顶部或全部放回底部");
            chosen.AddRange(command.TopCardInstanceIds ?? []);
            chosen.AddRange(command.BottomCardInstanceIds ?? []);
            if (chosen.Count != chosen.Distinct().Count()) return CommandResult.Reject("同一张牌不能同时靠顶和靠底");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(command.Choice)) chosen.Add(command.Choice);
            if (command.CardInstanceIds is not null) chosen.AddRange(command.CardInstanceIds);
            if (prompt.Kind == "discard-or-decline")
            {
                if (chosen.Contains("decline") && chosen.Count != 1)
                    return CommandResult.Reject("放弃不能与其他选项同时提交");
                if (chosen.Count != chosen.Distinct().Count())
                    return CommandResult.Reject("额外弃置的手牌不能重复选择");
            }
            if (prompt.Continuation == "nezha-sash-cost" && chosen is not ["skip"] && !ValidSashCost(playerIndex, chosen))
                return CommandResult.Reject("请按顺序选择1张天廷军团和2张不同实例的天廷战术");
            chosen = chosen.Distinct().ToList();
        }
        var isPendingActivationCancellation = boundActivation is not null
            && chosen.Count == 1
            && chosen[0].Equals("skip", StringComparison.OrdinalIgnoreCase)
            && prompt.ValidChoices.Contains("skip", StringComparer.OrdinalIgnoreCase);
        var isExplicitCancellation = chosen.Count == 1
            && chosen[0].Equals("cancel", StringComparison.OrdinalIgnoreCase)
            && prompt.Data.GetValueOrDefault("allowCancel") == "true"
            && prompt.ValidChoices.Contains("cancel", StringComparer.OrdinalIgnoreCase);
        if (!isExplicitCancellation
            && prompt.Data.GetValueOrDefault("allowCancel") == "true"
            && chosen.Contains("cancel", StringComparer.OrdinalIgnoreCase)
            && prompt.ValidChoices.Contains("cancel", StringComparer.OrdinalIgnoreCase))
            return CommandResult.Reject("取消打出不能与其他选项同时提交");
        var declineDiscard = prompt.Kind == "discard-or-decline" && chosen is ["decline"];
        var bypassSelectionValidation = isPendingActivationCancellation || isExplicitCancellation || declineDiscard
            || (prompt.Continuation == "nezha-sash-cost" && chosen is ["skip"]);
        if (!bypassSelectionValidation
            && (chosen.Count < prompt.MinChoose || chosen.Count > prompt.MaxChoose))
            return CommandResult.Reject($"必须选择 {prompt.MinChoose} 至 {prompt.MaxChoose} 项");
        // 声明和结算中的多选都允许单独跳过。混选必须在移除询问前拒绝。
        if (chosen.Count > 1 && chosen.Contains("skip", StringComparer.OrdinalIgnoreCase))
            return CommandResult.Reject("跳过不能与其他选项同时提交");
        if (chosen.Any(item => !prompt.ValidChoices.Contains(item)))
            return CommandResult.Reject("包含无效选项");
        if (!bypassSelectionValidation
            && prompt.Data.GetValueOrDefault("selectionConstraint") == "distinct-card-names")
        {
            var selectedCards = chosen.Select(id => FindPromptCard(playerIndex, id)).ToArray();
            if (selectedCards.Any(card => card is null)
                || selectedCards.Select(card => card!.Name).Distinct(StringComparer.Ordinal).Count() != selectedCards.Length)
                return CommandResult.Reject("选择的卡牌必须为非同名卡牌");
        }
        if (!bypassSelectionValidation
            && prompt.Data.GetValueOrDefault("selectionConstraint") == "grave-faction-exact")
        {
            var player = State.Players[playerIndex];
            var cards = chosen.Select(id => player.Graveyard.FirstOrDefault(card => card.InstanceId == id))
                .OfType<L12CardInstance>().ToArray();
            var representedCount = int.TryParse(prompt.Data.GetValueOrDefault("representedCount"), out var parsed)
                ? parsed : 0;
            var legionOnly = prompt.Data.GetValueOrDefault("legionCardsOnly") == "true";
            if (cards.Length != chosen.Count || !L12StructuredCardRules.CanPotentiallyRepresentGraveFactionCount(
                    player, cards, prompt.Data.GetValueOrDefault("factionConstraint", string.Empty),
                    representedCount, legionOnly))
                return CommandResult.Reject($"所选卡牌必须能按玩家指定张数合计视为{representedCount}张");
        }
        if (!bypassSelectionValidation
            && prompt.Data.GetValueOrDefault("selectionConstraint") == "hijikata-entry-targets"
            && chosen.Count == 2)
        {
            var opponent = State.Players[OpposingLeader(playerIndex)];
            var selectedCards = chosen.Select(id => FindOnField(opponent, id, out _, out _)).ToArray();
            if (selectedCards.Any(card => card is null || !IsFieldLegion(card)
                    || !L12StructuredCardRules.CurrentCostAtMost(card, 2))
                || !selectedCards.Any(card => card is not null
                    && L12StructuredCardRules.CurrentCostAtMost(card, 1)))
                return CommandResult.Reject("选择2张时，其中至少1张军团的费用必须不高于1");
        }
        var mixedConstraint = prompt.Data.GetValueOrDefault("selectionConstraint");
        if (!bypassSelectionValidation
            && (mixedConstraint is "one-resource-two-field-legions" or "zero-resource-two-field-legions"))
        {
            var player = State.Players[playerIndex];
            var resources = chosen.Count(id => player.Morale.Any(card => card.InstanceId == id && !card.Tapped)
                || SpendableFieldMoraleResources(player).Any(card => card.InstanceId == id)
                || TemporaryMoralePaymentChoices(player).Contains(id, StringComparer.OrdinalIgnoreCase));
            var fieldLegions = chosen.Count(id => FindOnField(player, id, out _, out _) is { } card
                && IsFieldLegion(card));
            var requiredResources = mixedConstraint == "one-resource-two-field-legions" ? 1 : 0;
            if (resources != requiredResources || fieldLegions != 2)
                return CommandResult.Reject($"必须选择{requiredResources}份可用士气资源和2张我方战场军团");
        }

        // Old checkpoints may still list the moving legion as a payment choice.
        // Reject it before consuming the prompt so a legal payment can still be chosen.
        if (prompt.Continuation == "move-morale-choice"
            && prompt.Data.GetValueOrDefault("cardInstanceId") is { Length: > 0 } movingCardId
            && chosen.Contains(movingCardId, StringComparer.OrdinalIgnoreCase))
            return CommandResult.Reject("移动军团不能用于支付自身的移动费用");

        // Reject corrupt restored lethal provenance before consuming the real player prompt.
        if (prompt.Continuation == "effect-lethal-replacement")
        {
            _ = EffectLethalDefeatCause(prompt);
            ValidateEffectLethalTroopsCancellationRecipe(prompt);
        }
        if (prompt.Continuation == "stack-response" && State.Variant is not null)
        {
            if (State.ResponseWindow?.TeamPriority?.CanAct(playerIndex) != true)
                return CommandResult.Reject("当前没有响应权");
            if (chosen is not ["pass"])
                State.PendingPrompts.RemoveAll(other => other != prompt && other.Continuation == "stack-response"
                    && other.StackItemId == prompt.StackItemId);
        }
        var promptIndex = State.PendingPrompts.IndexOf(prompt);
        State.PendingPrompts.RemoveAt(promptIndex);
        if (string.Equals(command.Destination, RankedSetupTimeoutDestination, StringComparison.Ordinal))
            AddEvent("setup-timeout", playerIndex,
                prompt.Continuation == "setup-public-confirm"
                    ? $"{State.Players[playerIndex].Name} 的公开天灾确认已超时，由服务器自动确认"
                    : $"{State.Players[playerIndex].Name} 的准备步骤已超时，由服务器从当前合法候选中自动选择");

        switch (prompt.Continuation)
        {
            case "variant-extra":
            case "variant-pick":
                ResolveVariantDisaster(prompt, chosen);
                break;
            case "setup-initiative":
                ResolveInitiativeChoice(playerIndex, chosen[0]);
                break;
            case "setup-ban":
                ResolveDisasterBan(playerIndex, chosen[0]);
                break;
            case "setup-public-confirm":
                if (!State.PendingPrompts.Any(item => item.Continuation == "setup-public-confirm"))
                {
                    State.DisasterPreparationStep++;
                    ContinueDisasterPreparation();
                }
                break;
            case "setup-first-pick":
            case "setup-second-pick":
                ResolveDisasterPick(playerIndex, chosen[0], prompt);
                break;
            case "variant-avalon-trial":
            {
                AddCompletedAvalonTrial(playerIndex, chosen.Single());
                if (!State.PendingPrompts.Any(p => p.Continuation == "variant-avalon-trial"))
                    StartMulliganAfterPreparation();
                break;
            }
            case "setup-trial-order":
            {
                var player = State.Players[playerIndex];
                var ordered = chosen.Select(id => player.SpecialZones.Trials.FirstOrDefault(card => card.InstanceId == id)).ToArray();
                if (ordered.Any(card => card is null) || ordered.Length != player.SpecialZones.Trials.Count)
                    return CommandResult.Reject("必须为全部试炼确定进行顺序");
                player.SpecialZones.Trials.Clear();
                player.SpecialZones.Trials.AddRange(ordered!);
                player.TrialOrderDone = true;
                AddEvent("trial-order", playerIndex, $"{player.Name} 已确定试炼顺序");
                if (!State.PendingPrompts.Any(item => item.Continuation == "setup-trial-order")) StartMulliganAfterPreparation();
                break;
            }
            case "setup-s2-ring":
            {
                var player = State.Players[playerIndex];
                if (chosen[0] == "yes" && player.Library.FirstOrDefault(card => card.CardId == "S02-0305") is { } ring)
                {
                    player.Library.Remove(ring);
                    PlaceArtifactInRelicZone(playerIndex, ring);
                    AddEvent("setup", playerIndex, "将〈安德华拉诺特〉从牌库置入圣物区，起始手牌改为4张", ring);
                }
                if (!State.PendingPrompts.Any(item => item.Continuation.StartsWith("setup-s2-", StringComparison.Ordinal)))
                    FinishOptionalS2Setup();
                break;
            }
            case "setup-s2-thor-hammer":
            {
                var player = State.Players[playerIndex];
                if (chosen[0] == "yes" && player.Library.FirstOrDefault(card => card.CardId == "S02-0301") is { } hammer)
                {
                    player.Library.Remove(hammer);
                    ResetCardForPrivateZone(hammer);
                    AddTrackedHandCard(player, hammer, "library");
                    AddPresentationEvent("reveal", playerIndex, $"{player.Name}展示卡牌〈雷神之锤〉",
                        "S02-03M1", "setup-hammer",
                        new Dictionary<string, string>(StringComparer.Ordinal) { ["playerName"] = player.Name }, hammer);
                    AddEvent("setup", playerIndex, "〈雷神索尔〉将1张〈雷神之锤〉加入起始手牌", hammer);
                }
                if (!State.PendingPrompts.Any(item => item.Continuation.StartsWith("setup-s2-", StringComparison.Ordinal)))
                    FinishOptionalS2Setup();
                break;
            }
            case "nezha-sash-cost":
            case "nezha-sash-target":
                return ContinueSash(prompt, chosen);
            case "s2-ring-end-discard":
            {
                var player = State.Players[playerIndex];
                foreach (var id in chosen) MoveHandToGrave(player, id, causedByEffect: false);
                ContinueTeamRingDiscard(playerIndex);
                break;
            }
            case "disaster-trigger-confirm":
                if (!State.PendingPrompts.Any(item => item.Continuation == "disaster-trigger-confirm"))
                {
                    var disaster = State.ActiveDisaster;
                    if (disaster is not null)
                        PushEffect(State.ActivePlayer, disaster, "disaster", "天灾触发效果",
                            data: new Dictionary<string, string>
                            {
                                ["opening"] = prompt.Data.GetValueOrDefault("opening", "false")
                            });
                }
                break;
            case "s2-prayer-public-confirm":
                if (!State.PendingPrompts.Any(candidate => candidate.Continuation == "s2-prayer-public-confirm"
                    && candidate.StackItemId == prompt.StackItemId))
                {
                    var prayerItem = State.EffectStack.FirstOrDefault(candidate => candidate.StackItemId == prompt.StackItemId);
                    if (prayerItem is not null) FinishStackItem(prayerItem);
                }
                break;
            case "stack-response":
                ResolveStackResponse(playerIndex, prompt, chosen[0]);
                break;
            case "stack-response-target":
                ResolveResponseTargetChoice(prompt, chosen[0]);
                break;
            case "stack-response-discard":
                // 选牌还未支付，沿用原窗口的优先权和已让过次数，不视为不响应。
                if (isExplicitCancellation) OfferResponse();
                else ResolveAbsoluteDefenseDiscard(playerIndex, prompt, chosen[0]);
                break;
            case "stack-response-puppet-slot":
                ResolvePuppetResponseSlot(playerIndex, prompt, chosen[0]);
                break;
            case "combat-lethal-replacement":
                ResolveCombatLethalReplacement(playerIndex, prompt, chosen[0]);
                break;
            case "effect-lethal-replacement":
                ResolveEffectLethalReplacement(playerIndex, prompt, chosen[0]);
                break;
            case "faith-zealot-post-resolution":
                ResolveFaithZealotPostResolutionChoice(prompt, chosen[0]);
                break;
            case "card-effect":
            case "disaster-effect":
            case "active-ability":
                ContinueCardEffect(prompt, chosen, command);
                break;
            case "pending-activation":
                ResolvePendingActivation(prompt, chosen, boundActivation!);
                break;
            case "play-cost-choice":
            {
                if (isExplicitCancellation) break;
                var result = ResolvePlayCostChoice(prompt, chosen[0]);
                if (!result.Accepted)
                {
                    var retry = RetryPrePlayAfterRejectedSelection(prompt, result);
                    // If intervening state invalidated the entire play (for example the
                    // card left hand or its slot became occupied), the old prompt is no
                    // longer actionable. Complete its removal authoritatively instead of
                    // rejecting after already consuming it.
                    if (retry.Accepted) return retry;
                    break;
                }
                break;
            }
            case "play-morale-choice":
            {
                if (isExplicitCancellation) break;
                var result = ResolveFieldResourcePlayPaymentChoice(prompt, chosen);
                if (!result.Accepted) return result;
                break;
            }
            case "active-morale-choice":
            case "active-return-choice":
            {
                if (isExplicitCancellation) break;
                var result = prompt.Continuation == "active-return-choice"
                    ? ResolveActiveReturnMoraleChoice(prompt, chosen)
                    : ResolveFieldResourceActivePaymentChoice(prompt, chosen);
                if (!result.Accepted)
                {
                    // A rejected declaration must leave the original prompt available for retry.
                    State.PendingPrompts.Insert(promptIndex, prompt);
                    return result;
                }
                break;
            }
            case "move-morale-choice":
            {
                var result = ResolveMoveResourcePayment(prompt, chosen);
                if (!result.Accepted) return result;
                break;
            }
            case "s2-mistletoe-rune-cost":
            {
                if (isExplicitCancellation) break;
                var result = PlayCard(prompt.PlayerIndex, new L12Command(
                    "playCard", CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"), Choice: $"runes:{chosen.Count}",
                    Target: new L12AttackTarget("legion", prompt.Data.GetValueOrDefault("targetInstanceId"))));
                if (!result.Accepted) return RetryPrePlayAfterRejectedSelection(prompt, result);
                break;
            }
            case "s2-rollo-grave-cost":
            {
                if (isExplicitCancellation) break;
                int? row = int.TryParse(prompt.Data.GetValueOrDefault("row"), out var parsedRow) ? parsedRow : null;
                int? slot = int.TryParse(prompt.Data.GetValueOrDefault("slot"), out var parsedSlot) ? parsedSlot : null;
                var player = State.Players[prompt.PlayerIndex];
                var selectedCards = chosen.Select(id => player.Graveyard.FirstOrDefault(card => card.InstanceId == id
                        && L12StructuredCardRules.HasFaction(player, card, "asgard") && CanEnterHandOrLibrary(card)))
                    .OfType<L12CardInstance>().ToArray();
                if (selectedCards.Length != chosen.Distinct(StringComparer.OrdinalIgnoreCase).Count())
                    return CommandResult.Reject("〈步行者罗洛〉所选墓地卡牌已失效");
                if (selectedCards.Any(card => L12StructuredCardRules.StarterGraveFactionCardCopies(player, card, "asgard") > 1))
                {
                    var rollo = player.Hand.FirstOrDefault(card =>
                        card.InstanceId == prompt.Data.GetValueOrDefault("cardInstanceId"));
                    if (rollo is null)
                        return CommandResult.Reject("〈步行者罗洛〉已不在手牌；登场费用未支付");
                    var data = new Dictionary<string, string>(prompt.Data, StringComparer.OrdinalIgnoreCase)
                    {
                        ["orderedIds"] = string.Join(',', chosen),
                        ["graveRepresentationProgress"] = string.Empty,
                    };
                    var minimumRepresentedCount = Math.Max(selectedCards.Length,
                        MinimumRolloReturnCountToAfford(prompt.PlayerIndex, rollo));
                    if (!TryCreateGraveRepresentationPrompt(prompt.PlayerIndex, selectedCards, "asgard",
                            minimumRepresentedCount, 8, legionOnly: false, "s2-rollo-grave-count", data,
                            out _, out _))
                        return RetryPrePlayAfterRejectedSelection(prompt,
                            CommandResult.Reject("所选墓地卡牌无法满足本次登场费用"));
                    break;
                }
                var result = PlayCard(prompt.PlayerIndex, new L12Command("playCard",
                    CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"), Row: row, Slot: slot,
                    Choice: $"rollo:{string.Join(',', chosen)}",
                    TargetPlayerIndex: int.TryParse(prompt.Data.GetValueOrDefault("targetPlayerIndex"), out var targetPlayerIndex)
                        ? targetPlayerIndex : null));
                if (!result.Accepted) return RetryPrePlayAfterRejectedSelection(prompt, result);
                break;
            }
            case "starter-sigurd-grave-cost":
            {
                if (isExplicitCancellation) break;
                int? row = int.TryParse(prompt.Data.GetValueOrDefault("row"), out var parsedRow) ? parsedRow : null;
                int? slot = int.TryParse(prompt.Data.GetValueOrDefault("slot"), out var parsedSlot) ? parsedSlot : null;
                var selected = chosen.FirstOrDefault() ?? string.Empty;
                var result = PlayCard(prompt.PlayerIndex, new L12Command("playCard",
                    CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"), Row: row, Slot: slot,
                    Choice: $"sigurd:{selected}",
                    TargetPlayerIndex: int.TryParse(prompt.Data.GetValueOrDefault("targetPlayerIndex"), out var targetPlayerIndex)
                        ? targetPlayerIndex : null));
                if (!result.Accepted) return RetryPrePlayAfterRejectedSelection(prompt, result);
                break;
            }
            case "s2-rollo-grave-count":
            {
                if (isExplicitCancellation) break;
                int? row = int.TryParse(prompt.Data.GetValueOrDefault("row"), out var parsedRow) ? parsedRow : null;
                int? slot = int.TryParse(prompt.Data.GetValueOrDefault("slot"), out var parsedSlot) ? parsedSlot : null;
                var player = State.Players[prompt.PlayerIndex];
                var orderedIds = prompt.Data.GetValueOrDefault("orderedIds", string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var selectedCards = orderedIds.Select(id => player.Graveyard.FirstOrDefault(card =>
                        card.InstanceId == id && L12StructuredCardRules.HasFaction(player, card, "asgard")
                        && CanEnterHandOrLibrary(card)))
                    .OfType<L12CardInstance>().ToArray();
                if (selectedCards.Length != orderedIds.Distinct(StringComparer.OrdinalIgnoreCase).Count())
                    return CommandResult.Reject("〈步行者罗洛〉所选墓地卡牌已失效；登场费用未支付");
                var data = new Dictionary<string, string>(prompt.Data, StringComparer.OrdinalIgnoreCase);
                var previousProgress = data.GetValueOrDefault("graveRepresentationProgress", string.Empty);
                data["graveRepresentationProgress"] = string.IsNullOrWhiteSpace(previousProgress)
                    ? chosen.Single()
                    : $"{previousProgress}|{chosen.Single()}";
                var rollo = player.Hand.FirstOrDefault(card =>
                    card.InstanceId == prompt.Data.GetValueOrDefault("cardInstanceId"));
                if (rollo is null)
                    return CommandResult.Reject("〈步行者罗洛〉已不在手牌；登场费用未支付");
                var minimumRepresentedCount = Math.Max(selectedCards.Length,
                    MinimumRolloReturnCountToAfford(prompt.PlayerIndex, rollo));
                if (!TryCreateGraveRepresentationPrompt(prompt.PlayerIndex, selectedCards, "asgard",
                        minimumRepresentedCount, 8, legionOnly: false, "s2-rollo-grave-count", data,
                        out var representation, out var complete))
                    return RetryPrePlayAfterRejectedSelection(prompt,
                        CommandResult.Reject("所选墓地卡牌无法满足本次登场费用"));
                if (!complete) break;
                if (representation is null)
                    return CommandResult.Reject("〈步行者罗洛〉墓地代表值声明已失效；登场费用未支付");
                var result = PlayCard(prompt.PlayerIndex, new L12Command("playCard",
                    CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"), Row: row, Slot: slot,
                    Choice: $"rollo:{string.Join(',', orderedIds)}|{representation}",
                    TargetPlayerIndex: int.TryParse(prompt.Data.GetValueOrDefault("targetPlayerIndex"), out var targetPlayerIndex)
                        ? targetPlayerIndex : null));
                if (!result.Accepted) return RetryPrePlayAfterRejectedSelection(prompt, result);
                break;
            }
            case "s2-yingzheng-enter-cost":
            {
                var result = ResolveYingzhengEnterCost(prompt, chosen[0]);
                if (!result.Accepted)
                {
                    var sourceId = prompt.Data.GetValueOrDefault("sourceInstanceId");
                    var source = FindOnField(State.Players[prompt.PlayerIndex], sourceId, out _, out _);
                    if (source is not null)
                        BeginYingzhengEnterActivation(prompt.PlayerIndex, source);
                    return result;
                }
                break;
            }
            case "s2-promotion-foundation":
            {
                if (chosen[0] == "cancel") break;
                var result = PlayCard(prompt.PlayerIndex, new L12Command(
                    "playCard", CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"),
                    Choice: $"promotion:{chosen[0]}"));
                if (!result.Accepted) return result;
                break;
            }
            case "s2-promotion-mode":
            {
                if (chosen[0] == "cancel") break;
                int? row = int.TryParse(prompt.Data.GetValueOrDefault("row"), out var parsedRow) ? parsedRow : null;
                int? slot = int.TryParse(prompt.Data.GetValueOrDefault("slot"), out var parsedSlot) ? parsedSlot : null;
                var result = PlayCard(prompt.PlayerIndex, new L12Command(
                    "playCard", CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"), Row: row, Slot: slot,
                    Choice: chosen[0] == "normal" ? "normal-entry" : "promotion-mode"));
                if (!result.Accepted) return result;
                break;
            }
            case "trigger-batch-order":
                ResolveTriggerBatchOrder(prompt, chosen);
                break;
            case "end-disaster-hand":
                ContinueEndDisasterHand(prompt, chosen);
                break;
            default:
                return CommandResult.Reject("未知选择续接点");
        }
        AdvanceCombatTimelineIfIdle();
        return CommandResult.Ok();
    }

    private CommandResult ResolvePlayCostChoice(L12Prompt prompt, string choice)
    {
        if (!int.TryParse(prompt.Data.GetValueOrDefault("row"), out var row)
            || !int.TryParse(prompt.Data.GetValueOrDefault("slot"), out var slot))
            return CommandResult.Reject("登场位置数据无效");
        return PlayCard(prompt.PlayerIndex, new L12Command(
            "playCard",
            CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"),
            Row: row,
            Slot: slot,
            Choice: choice == "yes" ? "self-damage-cost" : "normal-cost",
            TargetPlayerIndex: int.TryParse(prompt.Data.GetValueOrDefault("targetPlayerIndex"), out var targetPlayerIndex) ? targetPlayerIndex : null));
    }

    private CommandResult ResolveFieldResourcePlayPaymentChoice(L12Prompt prompt, List<string> chosen)
    {
        int? row = int.TryParse(prompt.Data.GetValueOrDefault("row"), out var parsedRow) ? parsedRow : null;
        int? slot = int.TryParse(prompt.Data.GetValueOrDefault("slot"), out var parsedSlot) ? parsedSlot : null;
        var baseChoice = prompt.Data.GetValueOrDefault("baseChoice", "normal-cost");
        return PlayCard(prompt.PlayerIndex, new L12Command(
            "playCard",
            CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"),
            Row: row,
            Slot: slot,
            Choice: baseChoice,
            CardInstanceIds: chosen,
            Target: string.IsNullOrWhiteSpace(prompt.Data.GetValueOrDefault("targetInstanceId"))
                ? null : new L12AttackTarget("legion", prompt.Data.GetValueOrDefault("targetInstanceId")),
            TargetPlayerIndex: int.TryParse(prompt.Data.GetValueOrDefault("targetPlayerIndex"), out var targetPlayerIndex) ? targetPlayerIndex : null));
    }

    private CommandResult RetryPrePlayAfterRejectedSelection(L12Prompt prompt, CommandResult failure)
    {
        int? row = int.TryParse(prompt.Data.GetValueOrDefault("row"), out var parsedRow) ? parsedRow : null;
        int? slot = int.TryParse(prompt.Data.GetValueOrDefault("slot"), out var parsedSlot) ? parsedSlot : null;
        var targetInstanceId = prompt.Data.GetValueOrDefault("targetInstanceId");
        var retry = PlayCard(prompt.PlayerIndex, new L12Command(
            "playCard",
            CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"),
            Row: row,
            Slot: slot,
            Target: string.IsNullOrWhiteSpace(targetInstanceId)
                ? null : new L12AttackTarget("legion", targetInstanceId),
            TargetPlayerIndex: int.TryParse(prompt.Data.GetValueOrDefault("targetPlayerIndex"), out var targetPlayerIndex)
                ? targetPlayerIndex : null));
        if (!retry.Accepted) return failure;
        var replacement = State.PendingPrompts.LastOrDefault(candidate =>
            candidate.PlayerIndex == prompt.PlayerIndex
            && candidate.Data.GetValueOrDefault("cardInstanceId") == prompt.Data.GetValueOrDefault("cardInstanceId"));
        if (replacement is not null)
            replacement.Data["retryReason"] = failure.Error ?? "上次选择无法完成支付";
        return CommandResult.Ok();
    }

    private CommandResult ResolveMoveResourcePayment(L12Prompt prompt, List<string> chosen)
    {
        if (!int.TryParse(prompt.Data.GetValueOrDefault("row"), out var row)
            || !int.TryParse(prompt.Data.GetValueOrDefault("slot"), out var slot))
            return CommandResult.Reject("位移位置数据无效");
        return Move(prompt.PlayerIndex, new L12Command("move",
            CardInstanceId: prompt.Data.GetValueOrDefault("cardInstanceId"), Row: row, Slot: slot,
            CardInstanceIds: chosen));
    }

    private CommandResult ResolveFieldResourceActivePaymentChoice(L12Prompt prompt, List<string> chosen)
    {
        var player = State.Players[prompt.PlayerIndex];
        var sourceId = prompt.Data.GetValueOrDefault("sourceId") ?? string.Empty;
        var source = FindOnField(player, sourceId, out _, out _)
            ?? (player.Relic?.InstanceId == sourceId ? player.Relic : null)
            ?? player.ExtraRelics.FirstOrDefault(card => card.InstanceId == sourceId)
            ?? (prompt.Data.GetValueOrDefault("sourceCardId") == player.MasterId ? CreateActiveMasterSource(player, sourceId) : null)
            ?? (sourceId == $"faction-{prompt.PlayerIndex}" ? CreateCard(prompt.Data.GetValueOrDefault("sourceCardId") ?? string.Empty, sourceId) : null);
        if (source is null && prompt.Data.GetValueOrDefault("ability") == "destroyInfiltrator"
            && FindOnField(State.Players[OpposingLeader(prompt.PlayerIndex)], sourceId, out _, out _)
                is { CardId: "S01-0004", Hidden: false } infiltrator)
            source = infiltrator;
        if (source is null) return CommandResult.Reject("主动效果来源已不在合法区域");
        var returnIds = (prompt.Data.GetValueOrDefault("returnIds") ?? string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries);
        var result = CommitActiveAbility(prompt.PlayerIndex, source,
            prompt.Data.GetValueOrDefault("ability") ?? string.Empty,
            prompt.Data.GetValueOrDefault("target"), selectedResourceIds: chosen,
            selectedReturnIds: returnIds.Length == 0 ? null : returnIds);
        return result.Accepted
            ? result
            : RetryActiveMoralePaymentAfterRejectedSelection(prompt, source, returnIds, result);
    }

    private CommandResult ResolveActiveReturnMoraleChoice(L12Prompt prompt, List<string> chosen)
    {
        var player = State.Players[prompt.PlayerIndex];
        var sourceId = prompt.Data.GetValueOrDefault("sourceId") ?? string.Empty;
        var source = FindOnField(player, sourceId, out _, out _)
            ?? (player.Relic?.InstanceId == sourceId ? player.Relic : null)
            ?? player.ExtraRelics.FirstOrDefault(card => card.InstanceId == sourceId)
            ?? (prompt.Data.GetValueOrDefault("sourceCardId") == player.MasterId ? CreateActiveMasterSource(player, sourceId) : null)
            ?? (sourceId == $"faction-{prompt.PlayerIndex}" ? CreateCard(prompt.Data.GetValueOrDefault("sourceCardId") ?? string.Empty, sourceId) : null);
        if (source is null) return CommandResult.Reject("主动效果来源已不在合法区域");
        return CommitActiveAbility(prompt.PlayerIndex, source, prompt.Data.GetValueOrDefault("ability") ?? string.Empty,
            prompt.Data.GetValueOrDefault("target"), selectedReturnIds: chosen);
    }

    private void ResolveInitiativeChoice(int playerIndex, string choice)
    {
        State.FirstPlayer = choice == "first" ? playerIndex : OpposingLeader(playerIndex);
        State.ActivePlayer = State.FirstPlayer;
        AddEvent("initiative-choice", playerIndex,
            $"{State.Players[playerIndex].Name} 选择{(choice == "first" ? "先攻" : "后攻")}；{State.Players[State.FirstPlayer].Name} 为先攻玩家");
        if (State.Variant is not null)
        {
            BeginVariantDisasters();
            return;
        }
        if (State.DisasterMode == "none")
        {
            State.Phase = L12Phase.DisasterPreparation;
            SetDisasterValue(0);
            PrepareAfterDisasterSelection("本局不使用天灾，天灾值始终为 0");
            return;
        }
        if (State.DisasterMode == "random")
        {
            State.Phase = L12Phase.DisasterPreparation;
            BuildRandomDisasterDeck();
            PrepareAfterDisasterSelection("已随机建立本局天灾牌库；〈湮灭〉固定置于最底部");
            return;
        }
        State.Phase = L12Phase.DisasterPreparation;
        State.DisasterPreparationStep = 0;
        ContinueDisasterPreparation();
    }

    private void BuildRandomDisasterDeck()
    {
        var normal = State.DisasterPool.Where(card => card.CardId != "S01-DS10")
            .OrderBy(_ => _random.Next()).Take(3).ToList();
        Shuffle(normal);
        State.DisasterDeck.Clear();
        State.DisasterDeck.AddRange(normal);
        State.DisasterDeck.Add(CreateCard("S01-DS10", "disaster-final"));
        AddEvent("shuffle", null, "随机模式洗切天灾牌库，〈湮灭〉固定置于最底部");
        State.DisasterPool.Clear();
        SetDisasterValue(0);
    }

    private void ContinueDisasterPreparation()
    {
        var first = State.FirstPlayer;
        var second = 1 - first;
        switch (State.DisasterPreparationStep)
        {
            case 0:
                PromptDisasterBan(first, "先攻玩家禁用第 1 张天灾");
                break;
            case 1:
                PromptDisasterBan(second, "后攻玩家禁用 1 张天灾");
                break;
            case 2:
                PromptDisasterBan(first, "先攻玩家禁用第 2 张天灾");
                break;
            case 3:
            {
                var available = State.DisasterPool.Where(card => !State.BannedDisasters.Contains(card)).ToList();
                var publicCard = available[_random.Next(available.Count)];
                State.DisasterPool.Remove(publicCard);
                State.SelectedDisasters.Add(publicCard);
                State.RevealedDisasters.Add(publicCard);
                ObserveDisasterPublic(publicCard);
                AddEvent("disaster-public", null, $"随机公开天灾〈{publicCard.Name}〉", publicCard);
                var data = new Dictionary<string, string>
                {
                    ["previewCardId"] = publicCard.InstanceId,
                    ["previewPresentation"] = "information-card",
                };
                AddPromptCardData(data, publicCard);
                WithPromptNarrative(data,
                    new("公开天灾", $"准备阶段随机公开了天灾〈{publicCard.Name}〉。",
                        "请确认本次公开结果；双方确认后将继续选择本局天灾。",
                        L12PromptWaitingAction.DisasterReveal));
                CreatePrompt(first, "disaster-reveal", $"随机公开天灾〈{publicCard.Name}〉", [], 0, 0,
                    "setup-public-confirm", isPrivate: false, data: new Dictionary<string, string>(data));
                CreatePrompt(second, "disaster-reveal", $"随机公开天灾〈{publicCard.Name}〉", [], 0, 0,
                    "setup-public-confirm", isPrivate: false, data: new Dictionary<string, string>(data));
                break;
            }
            case 4:
                PromptDisasterPick(first, 3, "先攻玩家从 3 张候选天灾中选择 1 张", "setup-first-pick");
                break;
            case 5:
                PromptDisasterPick(second, 2, "后攻玩家从 2 张候选天灾中选择 1 张", "setup-second-pick");
                break;
            default:
                FinishDisasterPreparation();
                break;
        }
    }

    private void PromptDisasterBan(int playerIndex, string text)
    {
        var data = new Dictionary<string, string>();
        foreach (var card in State.DisasterPool)
        {
            data[card.InstanceId] = card.Name;
            if (!string.IsNullOrWhiteSpace(card.ImageUrl)) data[$"{card.InstanceId}:image"] = card.ImageUrl;
        }
        var consequences = State.DisasterPool.ToDictionary(
            card => card.InstanceId,
            card => $"禁用〈{card.Name}〉；这张天灾不会进入本局后续选择。",
            StringComparer.OrdinalIgnoreCase);
        var prompt = CreatePrompt(playerIndex, "disaster-ban", text,
            State.DisasterPool.Select(card => card.InstanceId), 1, 1, "setup-ban", isPrivate: false,
            data: WithPromptNarrative(data,
                new("禁用天灾", $"{text}，本步骤需要从当前天灾池中禁用1张。",
                    "请选择1张天灾并确认；确认后该天灾会移出本局后续选择。",
                    L12PromptWaitingAction.DisasterBan, consequences)));
        ObserveDisasterOffer(prompt);
    }

    private void ResolveDisasterBan(int playerIndex, string instanceId)
    {
        var card = State.DisasterPool.First(card => card.InstanceId == instanceId);
        ObserveDisasterDecision(playerIndex, card);
        State.DisasterPool.Remove(card);
        State.BannedDisasters.Add(card);
        AddEvent("disaster-banned", playerIndex, $"{State.Players[playerIndex].Name} 禁用〈{card.Name}〉", card);
        State.DisasterPreparationStep++;
        ContinueDisasterPreparation();
    }

    private void PromptDisasterPick(int playerIndex, int count, string text, string continuation)
    {
        var candidates = State.DisasterPool.OrderBy(_ => _random.Next()).Take(count).ToArray();
        var data = new Dictionary<string, string>();
        foreach (var card in candidates)
        {
            data[card.InstanceId] = card.Name;
            if (!string.IsNullOrWhiteSpace(card.ImageUrl)) data[$"{card.InstanceId}:image"] = card.ImageUrl;
        }
        var consequences = candidates.ToDictionary(
            card => card.InstanceId,
            card => $"选择〈{card.Name}〉加入本局天灾构成；其余本步骤候选不会进入下一位玩家的候选池。",
            StringComparer.OrdinalIgnoreCase);
        var prompt = CreatePrompt(playerIndex, "disaster-pick", text, candidates.Select(card => card.InstanceId),
            1, 1, continuation, isPrivate: true,
            data: WithPromptNarrative(data,
                new("选择本局天灾", $"{text}；这些候选只向你展示。",
                    "请选择1张天灾并确认；未选择的本步骤候选也会离开后续候选池。",
                    L12PromptWaitingAction.DisasterPick, consequences)));
        ObserveDisasterOffer(prompt);
    }

    private void ResolveDisasterPick(int playerIndex, string instanceId, L12Prompt prompt)
    {
        var card = State.DisasterPool.First(item => item.InstanceId == instanceId);
        ObserveDisasterDecision(playerIndex, card);
        // 本步骤中随机抽到的候选牌全部离开后续候选池；未选择的牌也不能被下一位玩家抽到。
        State.DisasterPool.RemoveAll(item => prompt.ValidChoices.Contains(item.InstanceId));
        State.SelectedDisasters.Add(card);
        State.ChosenDisasters.Add(card);
        State.ChosenDisasterOwners[card.InstanceId] = playerIndex;
        card.OwnerIndex = playerIndex;
        AddEvent("disaster-selected", playerIndex, $"{State.Players[playerIndex].Name} 选择〈{card.Name}〉", card);
        State.DisasterPreparationStep++;
        ContinueDisasterPreparation();
    }

    private void FinishDisasterPreparation()
    {
        Shuffle(State.SelectedDisasters);
        State.DisasterDeck.AddRange(State.SelectedDisasters);
        State.DisasterDeck.Add(CreateCard("S01-DS10", "disaster-final"));
        AddEvent("shuffle", null, "洗切双方选定的天灾，〈湮灭〉固定置于最底部");
        State.DisasterPool.Clear();
        PrepareAfterDisasterSelection("本局 4 张天灾牌库已组成，〈湮灭〉位于牌库底部");
    }

    private void PrepareAfterDisasterSelection(string eventText)
    {
        ObserveDisasterComposition();
        SetDisasterValue(0);
        AddEvent("disaster-deck-ready", null, eventText);
        BeginOptionalS2Setup();
    }

    private void StartMulliganAfterPreparation()
    {
        if (OfferAvalonTrials()) return;
        State.Phase = L12Phase.Mulligan;
        AddEvent("mulligan-start", null, "双方同时进行调度");
    }

    internal const string RankedSetupTimeoutDestination = "ranked-setup-timeout";

    internal bool HasTimedRankedSetupDecision(int playerIndex)
    {
        if ((uint)playerIndex >= (uint)State.Players.Length) return false;
        if (State.Phase == L12Phase.Initiative)
            return State.PendingPrompts.Any(prompt => prompt.PlayerIndex == playerIndex
                && prompt.Continuation == "setup-initiative");
        if (State.Phase == L12Phase.Mulligan)
            return !State.Players[playerIndex].MulliganDone;
        if (State.Phase != L12Phase.DisasterPreparation) return false;
        // User ruling 2026-12-05: every opening decision is timed with the 选择天灾 standard
        // (DisasterDecisionSeconds). Trial ordering and the optional S2 opening effects run in
        // this same phase, so they share that budget instead of waiting forever.
        return State.PendingPrompts.Any(prompt => prompt.PlayerIndex == playerIndex
            && (prompt.Continuation is "setup-ban" or "setup-public-confirm"
                    or "setup-first-pick" or "setup-second-pick" or "setup-trial-order"
                || prompt.Continuation.StartsWith("setup-s2-", StringComparison.Ordinal)));
    }

    internal bool TryCreateRankedSetupTimeoutCommand(int playerIndex, out L12Command command)
    {
        command = default!;
        if (!HasTimedRankedSetupDecision(playerIndex)) return false;
        if (State.Phase == L12Phase.Mulligan)
        {
            // An empty selection means that every original card remains in hand.
            command = new L12Command("mulligan", CardInstanceIds: [],
                Destination: RankedSetupTimeoutDestination);
            return true;
        }

        if (State.Phase == L12Phase.Initiative)
        {
            var initiativePrompt = State.PendingPrompts
                .Where(candidate => candidate.PlayerIndex == playerIndex
                    && candidate.Continuation == "setup-initiative")
                .OrderBy(candidate => candidate.PromptId, StringComparer.Ordinal)
                .FirstOrDefault();
            var initiativeChoice = initiativePrompt?.ValidChoices
                .OrderBy(choice => choice, StringComparer.Ordinal)
                .FirstOrDefault();
            if (initiativePrompt is null || initiativeChoice is null) return false;
            command = new L12Command("resolvePrompt", CardInstanceIds: [initiativeChoice],
                PromptId: initiativePrompt.PromptId, Destination: RankedSetupTimeoutDestination);
            return true;
        }

        var prompt = State.PendingPrompts
            .Where(candidate => candidate.PlayerIndex == playerIndex
                && (candidate.Continuation is "setup-ban" or "setup-public-confirm"
                        or "setup-first-pick" or "setup-second-pick" or "setup-trial-order"
                    || candidate.Continuation.StartsWith("setup-s2-", StringComparison.Ordinal)))
            .OrderBy(candidate => candidate.PromptId, StringComparer.Ordinal)
            .FirstOrDefault();
        if (prompt is null) return false;
        if (prompt.Continuation == "setup-trial-order")
        {
            // Keep exactly the order the player was already shown; every trial is selected once.
            command = new L12Command("resolvePrompt", CardInstanceIds: [.. prompt.ValidChoices],
                PromptId: prompt.PromptId, Destination: RankedSetupTimeoutDestination);
            return true;
        }
        if (prompt.Continuation.StartsWith("setup-s2-", StringComparison.Ordinal))
        {
            // Optional opening effects default to "不发动": the opening state stays as it would
            // be without the effect, which is the least surprising timeout outcome.
            var decline = prompt.ValidChoices.FirstOrDefault(choice =>
                string.Equals(choice, "no", StringComparison.OrdinalIgnoreCase));
            if (decline is null) return false;
            command = new L12Command("resolvePrompt", CardInstanceIds: [decline],
                PromptId: prompt.PromptId, Destination: RankedSetupTimeoutDestination);
            return true;
        }
        if (prompt.Continuation == "setup-public-confirm")
        {
            // A public-information acknowledgement chooses no cards. Keep it on the same
            // authoritative/persisted command path as the other setup defaults.
            command = new L12Command("resolvePrompt", CardInstanceIds: [], PromptId: prompt.PromptId,
                Destination: RankedSetupTimeoutDestination);
            return true;
        }
        var choice = State.DisasterPool
            .Where(card => prompt.ValidChoices.Contains(card.InstanceId, StringComparer.OrdinalIgnoreCase))
            .OrderBy(card => card.CardId, StringComparer.Ordinal)
            .ThenBy(card => card.InstanceId, StringComparer.Ordinal)
            .Select(card => card.InstanceId)
            .FirstOrDefault();
        if (choice is null) return false;
        command = new L12Command("resolvePrompt", CardInstanceIds: [choice], PromptId: prompt.PromptId,
            Destination: RankedSetupTimeoutDestination);
        return true;
    }

    private static bool UsesGenericStackEffectText(string trigger, string text)
        => (trigger, text) switch
        {
            ("enter", "【登场时】效果") => true,
            ("promotion-enter", "【登场时】效果" or "【晋升登场】效果") => true,
            ("attack", "【进攻时】效果" or "进攻方【进攻时】效果") => true,
            ("after-attack", "【进攻后】效果") => true,
            ("death", "【阵亡时】效果") => true,
            ("leave", "【离场时】效果") => true,
            ("play", "战术效果") => true,
            ("active", "主动效果" or "主动休整效果" or "主宰效果" or "主神效果" or "阵营效果" or "符文效果") => true,
            _ => false,
        };

    private void ApplyFictitiousChaliceRelicEffectDamage(int controller, L12CardInstance source, string trigger)
    {
        if (!L12ActiveDisasterRules.RelicEffectUseDamagesMaster(State.ActiveDisaster?.CardId)
            || source.CardType != "artifact" || trigger is "disaster") return;

        var hpBefore = State.Players[controller].Hp;
        DamageMasterNonLethalFromDisaster(controller, 1, "〈虚构的圣杯〉：发动圣物效果");
        var actualDamage = hpBefore - State.Players[controller].Hp;
        if (actualDamage <= 0 || State.ActiveDisaster is not { } chalice) return;

        // The damage fact above is authoritative, but it is not itself a card
        // presentation.  Register the continuous disaster as the producer so
        // every relic entry path gets the same player log and card animation.
        // Do not use the relic as producer: the triggered card is the Chalice.
        var presentationText = $"〈{chalice.Name}〉触发：〈{source.Name}〉发动圣物效果，主宰受到 {actualDamage} 点非致命伤害";
        const string sceneId = "S01-DS08:runtime:presentation:relic-trigger";
        AddResolvedPresentationEventByProducerIdWithPlayerLog(
            "effect-trigger", controller, presentationText,
            chalice.CardId, sceneId, playerLogData: null, chalice);
    }

    private L12StackItem PushEffect(int controller, L12CardInstance source, string trigger, string text,
        IEnumerable<string>? targets = null, Dictionary<string, string>? data = null)
    {
        var committingActivation = _committingResponsePresentationActivation;
        if (committingActivation is not null
            && (!committingActivation.IsCommittingResponsePresentation
                || committingActivation.Controller != controller
                || !committingActivation.SourceInstanceId.Equals(source.InstanceId,
                    StringComparison.OrdinalIgnoreCase)))
            committingActivation = null;
        if (committingActivation is not null)
        {
            data ??= new Dictionary<string, string>();
            SetResponsePresentationTargets(data, committingActivation.ResponsePresentationTargetIds);
        }
        if (trigger == "active")
        {
            data ??= new Dictionary<string, string>();
            CommitStructuredActiveRestCost(controller, source, data.GetValueOrDefault("ability"));
            AddActivePaidCostPresentation(controller, source, data);
        }
        var sourceAbilities = GetAbilities(source.CardId);
        if (trigger == "active" && L12ActiveDisasterRules.ActiveRestUseDamagesMaster(State.ActiveDisaster?.CardId)
            && sourceAbilities.Any(ability => ability.Id == data?.GetValueOrDefault("ability")
                && (ability.Label.Contains("主动休整", StringComparison.Ordinal)
                    || sourceAbilities.Count == 1
                    && L12StructuredCardRules.HasActiveRestAbility(source.CardId))))
        {
            DamageMasterNonLethalFromDisaster(controller, 1, "〈无眠之夜〉的持续效果");
        }
        // 〈虚构的圣杯〉监听“圣物效果发动”这一公共事件，而不是只挂在主动效果按钮上。
        // PushEffect 是直接入栈路径，公开触发候选会在 AddTriggerCandidateToStack 入栈。
        // 两条路径共用同一判定，持续效果不会入栈，因而不会在这里被误计为一次发动。
        ApplyFictitiousChaliceRelicEffectDamage(controller, source, trigger);
        var presentationText = ResolveEffectPresentationText(source, trigger, text, data);
        var stackText = data?.GetValueOrDefault("stackText");
        if (string.IsNullOrWhiteSpace(stackText))
        {
            var triggerEffectText = data?.GetValueOrDefault("triggerEffectText");
            stackText = UsesGenericStackEffectText(trigger, text)
                ? string.IsNullOrWhiteSpace(triggerEffectText) ? presentationText : triggerEffectText
                : text;
        }
        var item = new L12StackItem
        {
            StackItemId = $"stack-{++State.StackSequence}",
            Controller = controller,
            SourceInstanceId = source.InstanceId,
            SourceCardId = source.CardId,
            SourceName = source.Name,
            Trigger = trigger,
            Text = stackText,
            // Repeated effect-only copies deliberately have no authoritative zone card.
            // Preserve their last-known data without exposing the internal zone lookup
            // through this prompt/stack boundary or moving a virtual card into a zone.
            SourceSnapshot = data?.GetValueOrDefault("repeatedEffectOnly") == "true"
                || data?.GetValueOrDefault("preserveSourceSnapshot") == "true"
                ? CaptureLastKnownSourceSnapshot(source)
                : null,
        };
        if (targets is not null) item.Targets.AddRange(targets);
        if (data is not null)
            foreach (var pair in data) item.Data[pair.Key] = pair.Value;
        if (data is not null) ImportPaidCardStatePresentationFacts(item, data);
        item.Data.TryAdd("playerLogGroupId", item.StackItemId);
        item.Data.TryAdd("playerLogTiming", trigger);
        FreezeAndRecordPublicResponseTargets(item, source);
        if (trigger is "active" or "play")
            PublishEffectPresentation("effect-activation", controller, source, trigger, text, item.Data);
        else if (IsDirectTriggeredEffect(trigger, source, text))
            PublishEffectPresentation("effect-trigger", controller, source, trigger, text, item.Data);
        // 同一项已完成响应的复合效果，其内部后续段必须继续压在当前下层效果之上。
        // 若仍按普通“结算中产生的新效果”送入 DeferredEffectStack，响应效果的首段
        // 完成后会先错误结算原效果，再处理响应效果的“随后”子句，破坏逆序结算。
        var beginsImmediately = false;
        if (State.IsResolvingStack && data?.GetValueOrDefault("sameStackContinuation") == "true")
        {
            State.EffectStack.Add(item);
            AddEvent("stack-push", controller, $"〈{source.Name}〉的{stackText}继续在同一效果内结算", source);
        }
        else if (State.IsResolvingStack)
        {
            State.DeferredEffectStack.Add(item);
            AddEvent("stack-deferred", controller, $"〈{source.Name}〉的{stackText}将在当前堆叠关闭后开启新堆叠", source);
        }
        else
        {
            State.EffectStack.Add(item);
            AddEvent("stack-push", controller, $"〈{source.Name}〉的{stackText}进入堆叠", source);
            beginsImmediately = true;
        }
        ObserveDeclaredTacticEffect(item, source);
        if (beginsImmediately) BeginStackItem(item);
        return item;
    }

    private void BeginStackItem(L12StackItem item)
    {
        if (item.Data.GetValueOrDefault("unrespondable") == "true")
        {
            State.ResponseWindow = null;
            State.IsResolvingStack = true;
            ResolveTopStack();
            return;
        }
        BeginResponseWindow(item);
    }

    private void BeginResponseWindow(L12StackItem item)
    {
        State.ResponseWindow = CreateResponseWindow(State.ActivePlayer);
        OfferResponse();
    }

    private L12ResponseWindow CreateResponseWindow(int priorityPlayer)
    {
        var seatSides = State.Variant?.SeatSides;
        if (seatSides is null)
        {
            var modes = new[] { ResponseModeFor(0), ResponseModeFor(1) };
            return new L12ResponseWindow
            {
                PriorityPlayer = priorityPlayer,
                ConsecutivePasses = 0,
                FrozenPlayerResponseModes = modes.All(mode => mode == DefaultResponseMode) ? null : modes,
            };
        }

        var variantModes = Enumerable.Range(0, State.Players.Length).Select(ResponseModeFor).ToArray();
        var top = State.EffectStack.Count > 0 ? State.EffectStack[^1] : null;
        var firstSide = top is not null
                        && top.Controller >= 0
                        && top.Controller < seatSides.Length
                        && top.Controller < State.Players.Length
            ? 1 - seatSides[top.Controller]
            : seatSides[priorityPlayer];
        return new L12ResponseWindow
        {
            PriorityPlayer = Array.IndexOf(seatSides, firstSide),
            ConsecutivePasses = 0,
            FrozenPlayerResponseModes = variantModes.All(mode => mode == DefaultResponseMode) ? null : variantModes,
            TeamPriority = new L12VariantPriority(seatSides, firstSide),
        };
    }

    private L12ResponseWindow ReopenResponseWindow(int priorityPlayer)
    {
        var existing = State.ResponseWindow;
        if (State.Variant?.SeatSides is null)
            return new()
            {
                PriorityPlayer = priorityPlayer,
                // 取消或声明失败没有新效果入栈，沿用同一窗口的让过记录。
                ConsecutivePasses = existing?.ConsecutivePasses ?? 0,
                FrozenPlayerResponseModes = existing?.FrozenPlayerResponseModes is { } modes
                    ? [.. modes] : null,
            };

        return new()
        {
            PriorityPlayer = priorityPlayer,
            ConsecutivePasses = existing?.ConsecutivePasses ?? 0,
            FrozenPlayerResponseModes = existing?.FrozenPlayerResponseModes is { } variantModes
                ? [.. variantModes] : null,
            TeamPriority = existing?.TeamPriority,
        };
    }

    private static string FrozenResponseModeFor(L12ResponseWindow window, int playerIndex)
        => window.FrozenPlayerResponseModes?.ElementAtOrDefault(playerIndex) is { } mode
           && IsValidResponseMode(mode) ? mode : DefaultResponseMode;

    private bool HasPendingResponsePromptFor(int playerIndex, string stackItemId)
        => State.PendingPrompts.Any(prompt =>
            prompt.PlayerIndex == playerIndex && prompt.Continuation == "stack-response"
            && string.Equals(prompt.StackItemId, stackItemId, StringComparison.Ordinal));

    private void OfferResponse()
    {
        if (State.ResponseWindow is null || State.EffectStack.Count == 0) return;
        if (State.ResponseWindow.TeamPriority is { } teamPriority)
        {
            OfferVariantResponse(State.ResponseWindow, teamPriority);
            return;
        }
        ClearResponseAutoClose(State.ResponseWindow);
        var playerIndex = State.ResponseWindow.PriorityPlayer;
        var top = State.EffectStack[^1];
        var player = State.Players[playerIndex];
        var choices = State.EffectStack.SelectMany(item => LegalResponseSources(playerIndex, item))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var disasterAuthorityTiming = IsDisasterAuthorityTiming(top);
        var hasAnonymousPoolResponse = _concealHiddenResponseAvailability
            && State.EffectStack.Any(item => CanMasterCardPoolRespondAtTiming(playerIndex, item,
                item.Controller != playerIndex && IsProtectedFromCounterTactics(item)));
        var responseMode = FrozenResponseModeFor(State.ResponseWindow, playerIndex);
        if (ShouldAutoPassEmptyResponse(responseMode, choices.Count, hasAnonymousPoolResponse,
                _autoPassEmptyResponses, disasterAuthorityTiming))
        {
            PassPriority(playerIndex);
            return;
        }
        var responseData = choices.ToDictionary(id => id, id =>
            (FindOnField(player, id, out _, out _) ?? player.Hand.First(card => card.InstanceId == id)).Name);
        choices.Add("pass");
        responseData["choiceMode"] = "instant";
        responseData["responseTargetIds"] = ResponseTargetIds(State.EffectStack, playerIndex);
        foreach (var item in State.EffectStack)
            AddPaidCostResponseData(item, responseData, item.StackItemId);
        AddPaidCostResponseData(top, responseData);
        var responseText = string.Join("\n\n", State.EffectStack.Select(item => DescribeResponse(item, playerIndex)));
        var responseConsequences = choices.ToDictionary(
            id => id,
            id => id == "pass"
                ? "不打出响应牌。"
                : $"打出〈{responseData[id]}〉响应当前效果。",
            StringComparer.OrdinalIgnoreCase);
        var prompt = CreatePrompt(playerIndex, "response", responseText, choices,
            1, 1, "stack-response", top.StackItemId, isPrivate: true,
            data: WithPromptNarrative(responseData,
                new("是否响应", responseText,
                    "请选择1张可响应的卡牌，或选择“不响应”。",
                    L12PromptWaitingAction.ResponseDecision, responseConsequences)));
        if (responseMode == InvalidFiveSecondsResponseMode && choices.Count == 1)
        {
            State.ResponseWindow.AutoClosePromptId = prompt.PromptId;
            State.ResponseWindow.AutoCloseStackItemId = top.StackItemId;
            State.ResponseWindow.AutoClosePriorityPlayer = playerIndex;
            State.ResponseWindow.AutoCloseDeadlineUtc = RecordedCommandUtcNow().AddSeconds(5);
        }
    }

    private void OfferVariantResponse(L12ResponseWindow window, L12VariantPriority teamPriority)
    {
        ClearResponseAutoClose(window);
        var top = State.EffectStack[^1];
        var side = teamPriority.CurrentSide;
        for (var playerIndex = 0; playerIndex < State.Players.Length; playerIndex++)
        {
            if (!ReferenceEquals(State.ResponseWindow, window) || teamPriority.Complete) return;
            if (!teamPriority.CanAct(playerIndex)) continue;
            if (HasPendingResponsePromptFor(playerIndex, top.StackItemId)) continue;

            var player = State.Players[playerIndex];
            var choices = State.EffectStack.SelectMany(item => LegalResponseSources(playerIndex, item))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var disasterAuthorityTiming = IsDisasterAuthorityTiming(top);
            var hasAnonymousPoolResponse = _concealHiddenResponseAvailability
                && State.EffectStack.Any(item => CanMasterCardPoolRespondAtTiming(playerIndex, item,
                    item.Controller != playerIndex && IsProtectedFromCounterTactics(item)));
            var responseMode = FrozenResponseModeFor(window, playerIndex);
            if (ShouldAutoPassEmptyResponse(responseMode, choices.Count, hasAnonymousPoolResponse,
                    _autoPassEmptyResponses, disasterAuthorityTiming))
            {
                PassPriority(playerIndex);
                if (!ReferenceEquals(State.ResponseWindow, window) || teamPriority.CurrentSide != side) return;
                continue;
            }
            var responseData = choices.ToDictionary(id => id, id =>
                (FindOnField(player, id, out _, out _) ?? player.Hand.First(card => card.InstanceId == id)).Name);
            choices.Add("pass");
            responseData["choiceMode"] = "instant";
            responseData["responseTargetIds"] = ResponseTargetIds(State.EffectStack, playerIndex);
            foreach (var item in State.EffectStack)
                AddPaidCostResponseData(item, responseData, item.StackItemId);
            AddPaidCostResponseData(top, responseData);
            var responseText = string.Join("\n\n", State.EffectStack.Select(item => DescribeResponse(item, playerIndex)));
            var responseConsequences = choices.ToDictionary(
                id => id,
                id => id == "pass"
                    ? "不打出响应牌。"
                    : $"打出〈{responseData[id]}〉响应当前效果。",
                StringComparer.OrdinalIgnoreCase);
            CreatePrompt(playerIndex, "response", responseText, choices,
                1, 1, "stack-response", top.StackItemId, isPrivate: true,
                data: WithPromptNarrative(responseData,
                    new("是否响应", responseText,
                        "请选择1张可响应的卡牌，或选择“不响应”。",
                        L12PromptWaitingAction.ResponseDecision, responseConsequences)));
        }
    }

    private static bool ShouldAutoPassEmptyResponse(string responseMode, int legalChoiceCount,
        bool hasAnonymousPoolResponse, bool autoPassEmptyResponses, bool disasterAuthorityTiming)
        => legalChoiceCount == 0
           && (responseMode == ValidOnlyResponseMode // 用户明确选择的隐私／时点权衡：忽略匿名池提示。
               || ((autoPassEmptyResponses || disasterAuthorityTiming) && !hasAnonymousPoolResponse));

    private static void ClearResponseAutoClose(L12ResponseWindow window)
    {
        window.AutoClosePromptId = null;
        window.AutoCloseStackItemId = null;
        window.AutoClosePriorityPlayer = null;
        window.AutoCloseDeadlineUtc = null;
    }

    internal bool TryExpireResponseAutoClose(string promptId, string stackItemId, int priorityPlayer,
        DateTimeOffset deadlineUtc, DateTimeOffset observedAtUtc)
        => ExecuteRecordedResponseAutoClose(observedAtUtc,
            () => TryExpireResponseAutoCloseCore(promptId, stackItemId, priorityPlayer,
                deadlineUtc, observedAtUtc));

    private bool TryExpireResponseAutoCloseCore(string promptId, string stackItemId, int priorityPlayer,
        DateTimeOffset deadlineUtc, DateTimeOffset observedAtUtc)
    {
        var window = State.ResponseWindow;
        var prompt = State.PendingPrompts.SingleOrDefault(item => item.PromptId == promptId);
        if (window is null || prompt is null || observedAtUtc.ToUniversalTime() < deadlineUtc.ToUniversalTime()
            || window.AutoClosePromptId != promptId || window.AutoCloseStackItemId != stackItemId
            || window.AutoClosePriorityPlayer != priorityPlayer || window.AutoCloseDeadlineUtc != deadlineUtc
            || window.PriorityPlayer != priorityPlayer || prompt.PlayerIndex != priorityPlayer
            || prompt.StackItemId != stackItemId || State.EffectStack.LastOrDefault()?.StackItemId != stackItemId)
            return false;
        var suppressStateDeathTriggers = State.Phase == L12Phase.Disaster
            || State.EffectStack.Any(item => item.Trigger == "disaster");
        WithinEffectWorkDispatch(() =>
        {
            State.PendingPrompts.Remove(prompt);
            PassPriority(priorityPlayer);
            if (State.Phase != L12Phase.GameOver)
            {
                ResolveStateBasedLegionDeaths(suppressStateDeathTriggers);
                FlushStarterResourceTriggerBatches();
            }
            return true;
        });
        State.Revision++;
        return true;
    }

    internal L12ResponseAutoCloseLease? CaptureResponseAutoCloseLease()
    {
        var window = State.ResponseWindow;
        return window?.AutoClosePromptId is { } promptId
               && window.AutoCloseStackItemId is { } stackItemId
               && window.AutoClosePriorityPlayer is { } priorityPlayer
               && window.AutoCloseDeadlineUtc is { } deadline
            ? new(promptId, stackItemId, priorityPlayer, deadline)
            : null;
    }

    // Eligibility is evaluated against the exact selected item, never a different chain ancestor.
    private List<string> LegalResponseSources(int playerIndex, L12StackItem top)
    {
        var player = State.Players[playerIndex];
        var choices = new List<string>();
        var disasterAuthorityTiming = IsDisasterAuthorityTiming(top);
        var protectedFromCounters = top.Controller != playerIndex && IsProtectedFromCounterTactics(top);
        var defenderAttackTimingRoot = top.Trigger == "opponent-attack";
        var defendingPlayer = State.PendingDefense is null ? -1 : OpposingLeader(State.PendingDefense.AttackerPlayer);
        var responseCards = player.Field[1].Where(card => card is { CardType: "tactic" }
            && card.CannotRespondUntilRound < State.Round).Cast<L12CardInstance>().ToArray();
        if (CounterTacticsAreDisabled()) responseCards = [];
        if (disasterAuthorityTiming)
            responseCards = responseCards.Where(card => !IsCounterTactic(card.CardId)).ToArray();
        foreach (var card in responseCards)
        {
            if (protectedFromCounters && CounterTacticAffectsRespondedEffect(card.CardId)) continue;
            if (!ResponseCardMayRespondToSelectedEffect(card.CardId, top)) continue;
            if (L12StructuredCardSemantics.IsAbsoluteDefenseResponse(card.CardId) && CanAbsoluteDefenseRespondTo(playerIndex, top))
                choices.Add(card.InstanceId);
            // “晋升登场”属于军团登场效果家族中的独立时点。落穴只检查它实际将要无效的
            // 当前堆叠项目，不能沿响应链借用更早的登场时点去无效绝对防御等反击效果。
            if (!defenderAttackTimingRoot && L12StructuredCardSemantics.IsPitfallEntryNegationResponse(card.CardId)
                && CanPitfallRespondToCurrentEffect(playerIndex, top))
                choices.Add(card.InstanceId);
            if (CanUseS1ResponseAtCurrentEffect(card.CardId, playerIndex, top)
                && HasAvailablePublicResponseDeclaration(playerIndex, card.CardId, top))
                choices.Add(card.InstanceId);
            if (CanUseS2CounterAtStack(card.CardId, playerIndex, top)
                && HasAvailablePublicResponseDeclaration(playerIndex, card.CardId, top))
                choices.Add(card.InstanceId);
        }
        // Counter-tactic immunity does not prohibit legion effects paid from hand.
        if (top.Trigger == "opponent-attack" && State.PendingDefense?.Target.Type == "legion"
            && playerIndex == defendingPlayer)
            choices.AddRange(player.Hand.Where(card => L12StructuredCardSemantics.IsMercenaryHandBlockResponse(card.CardId)
                && ResponseCardMayRespondToSelectedEffect(card.CardId, top)).Select(card => card.InstanceId));
        if (top.Trigger == "opponent-attack" && State.PendingDefense?.Target.Type == "master"
            && playerIndex == defendingPlayer
            && Enumerable.Range(0, player.Field[0].Length).Any(slot => player.Field[0][slot] is null))
            choices.AddRange(player.Hand.Where(card => L12StructuredCardSemantics.UsesSpecialResponsePlan(
                card.CardId, "rest-enter-front-and-retarget")).Select(card => card.InstanceId));
        // The same physical response instance cannot be committed twice. Hand-entry costs such as
        // the puppet leave hand before their effect enters the stack, while older hand responses
        // are still protected by this identity guard.
        return choices.Where(id => !State.EffectStack.Any(item => item.SourceInstanceId == id
            && IsResponseEffectStackItem(item))).ToList();
    }

    /// <summary>
    /// 响应提示要写出「打的是谁」：声明阶段写进 Data["target"] 的目标实例，在这里补成卡名
    /// （用户 2026-11-27 反馈：梅杰德的主宰效果只显示「使对方1张军团兵力-3000」，看不出目标是谁）。
    /// 只取实例 id 段，跳过 mode:/option:/card: 这类控制段。
    /// </summary>
    private static string AppendDeclaredTargetSummary(L12StackItem item, string text)
    {
        // 声明阶段已把目标写成展示串（responseTargetSummary）；这里只读它，不做权威查询
        // ——客户端提示构建不得暴露内部权威源（scripts/test-l12-public-trigger-declarations.ps1）。
        var summary = item.Data.GetValueOrDefault("responseTargetSummary");
        if (string.IsNullOrWhiteSpace(summary)) return text;
        return text.Contains("目标：", StringComparison.Ordinal) ? text : text + "（目标：" + summary + "）";
    }

    private static bool HasIndependentTrialSegments(L12StackItem item)
        => item.Trigger == "trial-complete"
            && item.Data.GetValueOrDefault("trialCompletionPlan") is "sky-city" or "lake-lady";

    private string BuildResponsePromptText(L12StackItem top)
    {
        var source = FindSource(top) ?? top.SourceSnapshot;
        // 多段试炼的总卡文包含其他响应窗口，只展示当前这一段。
        var declaredEffect = HasIndependentTrialSegments(top)
            ? top.Data.GetValueOrDefault("stackText")
            : top.Data.GetValueOrDefault("responseUsesTriggerEffectText") == "true"
                ? top.Data.GetValueOrDefault("triggerEffectText") : null;
        var effect = string.IsNullOrWhiteSpace(declaredEffect) ? top.Text : declaredEffect;
        if (source is not null && top.Trigger is "reaction" or "s2-reaction" or "response-negate"
                or "response-block" or "response-retarget-master")
            effect = ResolveResponseEffectDisplayText(source, effect);
        effect = ResolveCompositeResponseEffectText(top, effect);
        effect = ResolvePaidResponseEffectText(top, effect);
        effect = AppendDeclaredTargetSummary(top, effect);
        var timing = top.Trigger switch
        {
            "promotion-enter" => "晋升登场",
            "enter" => "登场时",
            "attack" => "进攻时",
            "after-attack" => effect.Contains("击杀时", StringComparison.Ordinal) ? "击杀时" : "进攻后",
            "death" => "阵亡时",
            "leave" => "离场时",
            "trial-advance" => "推进试炼进度时",
            "trial-complete" => "完成试炼时",
            "trial-advance-followup" => "推进试炼进度后",
            "turn-start" => "回合开始时",
            "play" => "战术效果发动时",
            "active" => "主动效果发动时",
            "disaster" => "天地异变效果触发时",
            "opponent-attack" => "对方进攻时",
            "after-damage" => "对主宰造成伤害时",
            "forge-ready-after-kill" => "击杀后",
            "trojan-after-attack" => "对方进攻后",
            "medjed-master-damage" => "我方主宰受到伤害后",
            "morrigan-enemy-death" => "对方军团阵亡时",
            "nephthys-own-death" => "我方军团阵亡时",
            "discard-trigger" => "我方丢弃卡牌时",
            "master-morale-return" or "morale-return" => "士气返回士气区时",
            "opponent-back-to-front" => "对方军团从后排移动至前排时",
            "prayer-private" => "祈祷时",
            "s2-after-opponent-tactic" => "对方战术效果结算后",
            "legion-attack-timing" => "军团进攻时",
            "rune-spent" => "消耗符文时",
            "wisdom-reward" => "对方效果成功完成结算后",
            "return-library-top" => "返回牌库顶部时",
            "authority-event" => top.Data.GetValueOrDefault("eventType") switch
            {
                "non-hand-entry" => "军团以手牌以外的方式登场时",
                "defense" => "抵挡／支援时",
                "effect-hand-add" => "因效果将卡牌加入手牌时",
                "effect-ready" => "休整卡牌因效果转为活跃时",
                _ => "规则事件响应时点",
            },
            "reaction" or "s2-reaction" or "response-negate" or "response-block"
                or "response-retarget-master" => ResponseCardTimingLabel(effect),
            _ => ResponseCardTimingLabel(effect),
        };
        return $"〈{top.SourceName}〉\n时点：{timing}{PaidCostResponseLine(top)}\n效果：{effect}";
    }

    private static string ResponseCardTimingLabel(string effect)
    {
        var delimiter = effect.IndexOfAny(['：', ':']);
        return delimiter > 0 ? effect[..delimiter].Trim() : "响应效果发动时";
    }

    /// <summary>
    /// 只使用主宰构筑可用卡池和公开场面判断“是否存在理论响应”。
    /// 隐藏手牌/盖牌的真实身份只能影响响应窗口中的实际选项，不能影响窗口是否出现。
    /// </summary>
    private bool CanMasterCardPoolRespondAtTiming(int playerIndex, L12StackItem top, bool protectedFromCounters)
    {
        if (top.Controller == playerIndex || IsDisasterAuthorityTiming(top)) return false;
        var player = State.Players[playerIndex];
        var pool = _catalog.Cards.Values.Where(card =>
            card.Faction == "universal" || card.Faction == player.Faction);

        // 盖伏区数量和禁用状态均为公开场面信息；牌的真实身份不是。同回合盖伏可以立即响应。
        var hasEligibleCoveredCard = !CounterTacticsAreDisabled()
            && player.Field[1].Any(card => card is { Hidden: true, CardType: "tactic" }
                && card.CannotRespondUntilRound < State.Round);
        if (hasEligibleCoveredCard && pool.Any(card =>
                (!protectedFromCounters || !L12CounterTacticRules.AffectsRespondedEffect(card))
                && IsPoolCounterResponseAtTiming(card.Id, playerIndex, top)))
            return true;

        var defendingPlayer = State.PendingDefense is null ? -1 : OpposingLeader(State.PendingDefense.AttackerPlayer);
        if (playerIndex != defendingPlayer || player.Hand.Count == 0 || top.Trigger != "opponent-attack") return false;
        if (State.PendingDefense?.Target.Type == "legion"
            && pool.Any(card => L12StructuredCardSemantics.IsMercenaryHandBlockResponse(card.Id)
                && ResponseCardMayRespondToSelectedEffect(card.Id, top)))
            return true;
        return State.PendingDefense?.Target.Type == "master"
            && Enumerable.Range(0, player.Field[0].Length).Any(slot => player.Field[0][slot] is null)
            && pool.Any(card => L12StructuredCardSemantics.UsesSpecialResponsePlan(
                card.Id, "rest-enter-front-and-retarget"));
    }

    private bool IsPoolCounterResponseAtTiming(
        string cardId,
        int playerIndex,
        L12StackItem top)
    {
        if (!IsCounterTactic(cardId)) return false;
        if (!ResponseCardMayRespondToSelectedEffect(cardId, top)) return false;
        if (L12StructuredCardSemantics.IsAbsoluteDefenseResponse(cardId))
            return CanAbsoluteDefenseRespondTo(playerIndex, top);
        if (top.Trigger == "opponent-attack")
        {
            var defendingPlayer = State.PendingDefense is null ? -1 : OpposingLeader(State.PendingDefense.AttackerPlayer);
            return (CanUseS1ResponseAtCurrentEffect(cardId, playerIndex, top)
                    || CanUseS2CounterAtStack(cardId, playerIndex, top))
                && HasAvailablePublicResponseDeclaration(playerIndex, cardId, top);
        }
        if (L12StructuredCardSemantics.IsPitfallEntryNegationResponse(cardId))
            return CanPitfallRespondToCurrentEffect(playerIndex, top);
        return (CanUseS1ResponseAtCurrentEffect(cardId, playerIndex, top)
                || CanUseS2CounterAtStack(cardId, playerIndex, top))
            && HasAvailablePublicResponseDeclaration(playerIndex, cardId, top);
    }

    private bool CanAbsoluteDefenseRespondTo(int playerIndex, L12StackItem target)
    {
        if (target.Controller == playerIndex
            || State.Players[playerIndex].Hand.Count == 0) return false;
        if (target.Trigger != "opponent-attack") return IsRespondableCardEffectActivation(target);
        var defendingPlayer = State.PendingDefense is null ? -1 : OpposingLeader(State.PendingDefense.AttackerPlayer);
        return playerIndex == defendingPlayer;
    }

    private bool CanPitfallRespondToCurrentEffect(int playerIndex, L12StackItem target)
        => target.Controller != playerIndex
            && IsLegionEntryEffectTrigger(target.Trigger)
            && FindSource(target) is { } enteredCard
            && IsAuthoritativeFieldLegion(enteredCard);

    private static bool IsLegionEntryEffectTrigger(string trigger)
        => trigger is "enter" or "promotion-enter";

    private bool CanUseS1ResponseAtCurrentEffect(string cardId, int playerIndex, L12StackItem top)
    {
        // “对方进攻”与“对方发动效果”是两个独立入口。必须检查选中的实际项目，
        // 不能沿响应链退回进攻根项，也不能只枚举部分触发名称。
        if (L12StructuredCardRules.RequiresOwnLegionResponseTarget(cardId)
            && top.Trigger != "opponent-attack")
            return top.Controller != playerIndex && IsRespondableCardEffectActivation(top)
                && PublicLegions(State.Players[playerIndex]).Any();
        return CanUseS1ReactionAtStack(cardId, playerIndex, top);
    }

    // 首类边界按运行时项目的角色判断，不依赖某张卡或真实触发名称白名单。
    // 普通/晋升登场、进攻时、离场、回合触发及反击自身均是卡牌效果；权威事件、
    // 裸进攻和续段屏障只是响应/调度载体，不是一次新的效果发动。结构判断同时
    // 适用于旧检查点，不在读取或匿名卡池投影时补写状态。
    private bool IsRespondableCardEffectActivation(L12StackItem item)
        => item.Trigger is not ("opponent-attack" or "authority-event" or "composite-continuation")
            && item.Data.GetValueOrDefault("unrespondable") != "true"
            && !IsDisasterAuthorityTiming(item);

    private static bool IsResponseEffectStackItem(L12StackItem item)
        => item.Trigger is "reaction" or "s2-reaction" or "response-negate" or "response-block"
            or "response-retarget-master";

    private L12StackItem ResponseTimingContext(L12StackItem top)
    {
        var current = top;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (IsResponseEffectStackItem(current))
        {
            if (!visited.Add(current.StackItemId)) break;
            var targetId = current.Targets.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(targetId)) break;
            var target = State.EffectStack.FirstOrDefault(candidate => candidate.StackItemId == targetId);
            if (target is null) break;
            current = target;
        }
        return current;
    }

    private bool IsProtectedFromCounterTactics(L12StackItem top)
    {
        if (top.Data.GetValueOrDefault("inheritedCounterTacticProtection") == "true") return true;
        var source = FindSource(top);
        return source is not null
            && L12StructuredCardRules.HasSummonTurnCounterTacticProtection(source, State.Round);
    }

    private bool CounterTacticAffectsRespondedEffect(string cardId)
        => _catalog.Cards.TryGetValue(cardId, out var definition)
            && L12CounterTacticRules.AffectsRespondedEffect(definition);

    private bool ResponseCardMayRespondToSelectedEffect(string cardId, L12StackItem target)
    {
        if (State.PendingDefense?.SureHit != true
            || !_catalog.Cards.TryGetValue(cardId, out var definition)
            || !L12CounterTacticRules.BlocksAttack(definition)) return true;

        // 绝对防御一类混合卡直接响应进攻根项时使用“抵挡”分支；响应链上的
        // 独立效果时使用“无效该效果”分支。必中只禁止前者，不能封锁后者。
        return L12CounterTacticRules.AffectsRespondedEffect(definition)
            && target.Trigger != "opponent-attack";
    }

    private bool IsDisasterAuthorityTiming(L12StackItem top)
    {
        var timing = ResponseTimingContext(top);
        return timing.Trigger.Equals("disaster", StringComparison.OrdinalIgnoreCase)
            || timing.Trigger.Equals("authority-disaster", StringComparison.OrdinalIgnoreCase)
            || timing.Trigger.Equals("authority-event", StringComparison.OrdinalIgnoreCase)
                && timing.Data.GetValueOrDefault("eventType") is "disaster" or "authority-disaster";
    }

    private void ResolveStackResponse(int playerIndex, L12Prompt prompt, string choice)
    {
        if (choice == "pass")
        {
            PassPriority(playerIndex);
            return;
        }
        var targets = State.EffectStack.Where(item => LegalResponseSources(playerIndex, item).Contains(choice)).ToArray();
        if (targets.Length == 0) { OfferResponse(); return; }
        if (targets.Length == 1)
        {
            BeginSelectedStackResponse(playerIndex, choice, targets[0].StackItemId);
            return;
        }
        var data = new Dictionary<string, string> { ["responseId"] = choice, ["cancel"] = "取消发动" };
        data["responseTargetIds"] = ResponseTargetIds(targets, playerIndex);
        foreach (var target in targets)
        {
            var id = target.StackItemId;
            data[$"{id}:responseTargetIds"] = ResponseTargetIds([target], playerIndex);
            data[id] = DescribeResponse(target, playerIndex);
            if (target.Data.GetValueOrDefault("eventType") == "effect-hand-add")
            {
                // Match the authoritative stack projection: this event carries a private hand-card identity.
                continue;
            }
            data[$"{id}:cardId"] = target.SourceCardId;
            data[$"{id}:name"] = target.SourceName;
            data[$"{id}:effect"] = target.Text;
            var source = FindSource(target) ?? target.SourceSnapshot;
            if (source?.ImageUrl is { } imageUrl) data[$"{id}:image"] = imageUrl;
        }
        var response = FindOnField(State.Players[playerIndex], choice, out _, out _)
            ?? State.Players[playerIndex].Hand.FirstOrDefault(card => card.InstanceId == choice);
        var responseName = response?.Name ?? "所选响应卡牌";
        var targetConsequences = targets.ToDictionary(
            target => target.StackItemId,
            _ => $"以〈{responseName}〉响应所选效果。",
            StringComparer.OrdinalIgnoreCase);
        targetConsequences["cancel"] = "重新选择响应卡牌。";
        WithPromptNarrative(data,
            new(responseName, $"〈{responseName}〉可以响应多个效果。",
                "请选择要响应的效果；取消则重新选牌。",
                L12PromptWaitingAction.ResponseDecision, targetConsequences));
        CreatePrompt(playerIndex, "response-target", "选择本次响应的效果对象", targets.Select(item => item.StackItemId).Append("cancel"),
            1, 1, "stack-response-target", isPrivate: true, data: data);
    }

    private void ResolveResponseTargetChoice(L12Prompt prompt, string choice)
    {
        if (choice == "cancel") { OfferResponse(); return; }
        BeginSelectedStackResponse(prompt.PlayerIndex, prompt.Data["responseId"], choice);
    }

    private void BeginSelectedStackResponse(int playerIndex, string choice, string targetStackItemId)
    {
        var player = State.Players[playerIndex];
        var response = FindOnField(player, choice, out _, out _)
            ?? player.Hand.FirstOrDefault(card => card.InstanceId == choice);
        var selected = State.EffectStack.FirstOrDefault(item => item.StackItemId == targetStackItemId);
        // A stale choice cannot spend costs, pass priority, or silently bind to another stack item.
        if (response is null || selected is null || !LegalResponseSources(playerIndex, selected).Contains(choice))
        {
            OfferResponse();
            return;
        }
        if (L12StructuredCardSemantics.IsMercenaryHandBlockResponse(response.CardId))
        {
            CommitMercenaryResponse(playerIndex, response, targetStackItemId);
            return;
        }
        if (L12StructuredCardSemantics.UsesSpecialResponsePlan(
                response.CardId, "rest-enter-front-and-retarget"))
        {
            var frontSlots = Enumerable.Range(0, player.Field[0].Length)
                .Where(slot => player.Field[0][slot] is null)
                .Select(slot => $"0:{slot}")
                .ToArray();
            if (frontSlots.Length == 0) { PassPriority(playerIndex); return; }
            var choices = frontSlots.Append("cancel").ToArray();
            CreatePrompt(playerIndex, "slot", $"{response.Name}：选择休整登场的前排位置（登场为费用）", choices,
                1, 1, "stack-response-puppet-slot", targetStackItemId, isPrivate: true,
                data: WithPromptNarrative(
                    new Dictionary<string, string>
                    {
                        ["responseId"] = response.InstanceId,
                        ["choiceMode"] = "board-slot",
                        ["cancel"] = "取消发动",
                    },
                    new(response.Name, $"你已选择以〈{response.Name}〉响应当前进攻；它需要先以休整状态登场作为费用。",
                        "请选择我方前排的1个高亮空位；取消会返回响应选择且不打出此牌。",
                        L12PromptWaitingAction.PositionSelection,
                        choices.ToDictionary(
                            slot => slot,
                            slot => slot == "cancel"
                                ? "返回响应选择，不打出这张响应卡牌。"
                                : $"〈{response.Name}〉将休整登场到{PlayerBattlefieldSlotLabel(playerIndex, playerIndex, 0, int.Parse(slot.Split(':')[1]))}，并继续响应。",
                            StringComparer.OrdinalIgnoreCase),
                        PaymentStatus: "pending",
                        PaymentSummary: "尚未支付登场费用；确认位置后，这张响应卡牌才会休整登场。",
                        SubmissionConsequence: "所选响应卡牌将在指定位置休整登场并继续响应。")));
            return;
        }
        if (L12StructuredCardSemantics.IsAbsoluteDefenseResponse(response.CardId))
        {
            // 只绑定玩家已经选定的对象。进攻时发动的效果不是进攻宣言本身。
            var goal = selected.Trigger == "opponent-attack"
                ? $"抵挡本次进攻（〈{selected.SourceName}〉）"
                : HasIndependentTrialSegments(selected)
                    ? $"仅无效本段效果：{selected.Text}"
                    : $"仅无效〈{selected.SourceName}〉的效果"
                        + (State.PendingDefense is not null ? "，不抵挡进攻" : "");
            var discards = player.Hand.Select(card => card.InstanceId).Append("cancel").ToArray();
            var discardConsequences = player.Hand.ToDictionary(
                card => card.InstanceId,
                card => $"弃置〈{card.Name}〉支付〈绝对防御〉的费用，然后继续响应。",
                StringComparer.OrdinalIgnoreCase);
            discardConsequences["cancel"] = "不弃牌，返回响应选择。";
            CreatePrompt(playerIndex, "discard-cost", $"〈绝对防御〉：{goal}。请弃置1张手牌。", discards,
                1, 1, "stack-response-discard", targetStackItemId, isPrivate: true,
                data: WithPromptNarrative(
                    new Dictionary<string, string>
                    {
                        ["responseId"] = response.InstanceId, ["allowCancel"] = "true", ["cancel"] = "返回重选",
                    },
                    new("绝对防御", "确认弃牌前可以返回重选。",
                        $"{goal}。请选择1张手牌作为费用。",
                        L12PromptWaitingAction.CostPayment, discardConsequences,
                        PaymentStatus: "pending",
                        PaymentSummary: "尚未支付弃牌费用；选择手牌并确认后才会弃置。",
                        SubmissionConsequence: "弃置所选的1张手牌作为响应费用。")));
            return;
        }
        if (L12StructuredCardRules.RequiresOwnLegionResponseTarget(response.CardId))
        {
            var targets = PublicLegions(player).Select(card => card.InstanceId).ToArray();
            if (targets.Length == 0) { PassPriority(playerIndex); return; }
            BeginPendingResponseActivation(playerIndex, response, targetStackItemId, targets,
                "伏击：预先选择我方1张军团，本回合兵力+2000");
            return;
        }
        if (TryBeginPublicResponseDeclaration(playerIndex, response, targetStackItemId))
            return;
        if (response.CardId == "S01-0224")
        {
            CommitS1ReactionResponse(playerIndex, response, targetStackItemId);
            return;
        }
        if (response.CardId is "S02-0015" or "S02-0018"
            || L12StructuredCardSemantics.UsesSpecialResponsePlan(response.CardId, "s2-counter"))
        {
            var target = selected;
            var data = response.CardId == "S02-0018" ? DirectPublicResponseData(response, target) : null;
            CommitS2CounterResponse(playerIndex, response, targetStackItemId, data);
            return;
        }
        CommitNegateResponse(playerIndex, response, targetStackItemId);
    }

    private void ResolveAbsoluteDefenseDiscard(int playerIndex, L12Prompt prompt, string discardId)
    {
        var player = State.Players[playerIndex];
        var responseId = prompt.Data["responseId"];
        var response = FindOnField(player, responseId, out _, out _);
        var discard = player.Hand.FirstOrDefault(card => card.InstanceId == discardId);
        var target = State.EffectStack.FirstOrDefault(item => item.StackItemId == prompt.StackItemId);
        if (response is null || discard is null || target is null
            || !LegalResponseSources(playerIndex, target).Contains(responseId))
        {
            OfferResponse();
            return;
        }
        player.Hand.Remove(discard);
        ResetCardForPrivateZone(discard);
        player.Graveyard.Add(discard);
        AddEvent("cost", playerIndex, $"{player.Name} 弃置 {discard.Name} 支付〈绝对防御〉费用", discard);
        // 冒号前的弃置是支付 Cost，不是“因效果从手牌弃置”。
        // 因此即使弃置的是〈信仰狂热者〉，也不能调用 NotifyCardDiscarded。
        CommitNegateResponse(playerIndex, response, prompt.StackItemId!);
    }

    private void ResolvePuppetResponseSlot(int playerIndex, L12Prompt prompt, string slotChoice)
    {
        if (slotChoice == "cancel")
        {
            State.ResponseWindow = ReopenResponseWindow(playerIndex);
            OfferResponse();
            return;
        }
        var player = State.Players[playerIndex];
        var response = player.Hand.FirstOrDefault(card => card.InstanceId == prompt.Data.GetValueOrDefault("responseId")
            && L12StructuredCardSemantics.UsesSpecialResponsePlan(
                card.CardId, "rest-enter-front-and-retarget"));
        var target = State.EffectStack.FirstOrDefault(item => item.StackItemId == prompt.StackItemId);
        if (response is null || target is null || !LegalResponseSources(playerIndex, target).Contains(response.InstanceId)
            || !Enumerable.Range(0, player.Field[0].Length).Any(slot => slotChoice == $"0:{slot}" && player.Field[0][slot] is null))
        {
            OfferResponse();
            return;
        }
        var slot = int.Parse(slotChoice.AsSpan(2));
        player.Hand.Remove(response);
        ResetCardForFieldEntry(response);
        response.Tapped = true;
        response.SummonRound = State.Round;
        player.Field[0][slot] = response;
        AddEvent("cost", playerIndex, $"{response.Name} 从手牌休整登场于前排，支付响应费用", response);
        AddEvent("enter", playerIndex, $"{response.Name} 从手牌休整登场于前排，完成冒号前费用", response);
        var entryPresentationSequence = State.EventSequence;
        CompleteEffectLegionEntry(playerIndex, response, "hand");
        CommitPuppetResponse(playerIndex, response, target.StackItemId, slotChoice, entryPresentationSequence);
    }

    private void CommitPuppetResponse(int playerIndex, L12CardInstance response, string targetStackId, string slotChoice,
        long entryPresentationSequence)
    {
        var item = new L12StackItem
        {
            StackItemId = $"stack-{++State.StackSequence}",
            Controller = playerIndex,
            SourceInstanceId = response.InstanceId,
            SourceCardId = response.CardId,
            SourceName = response.Name,
            Trigger = "response-retarget-master",
            Text = "将本次进攻目标改为此军团",
        };
        RegisterPresentationFact(item, entryPresentationSequence);
        item.Targets.Add(targetStackId);
        item.Data["slot"] = slotChoice;
        State.EffectStack.Add(item);
        AddEvent("response", playerIndex, $"{State.Players[playerIndex].Name} 发动〈{response.Name}〉响应主宰进攻", response);
        PublishEffectPresentation("effect-response", playerIndex, response, item.Trigger, item.Text, item.Data);
        State.ResponseWindow = CreateResponseWindow(playerIndex);
        OfferResponse();
    }

    private void CommitNegateResponse(int playerIndex, L12CardInstance response, string targetStackId)
    {
        var player = State.Players[playerIndex];
        var target = State.EffectStack.FirstOrDefault(candidate => candidate.StackItemId == targetStackId);
        // 绝对防御响应的是玩家实际选中的当前堆叠项目：直接响应进攻宣言时是“抵挡”，
        // 响应进攻链上的某个效果时则是“无效该效果”。不能沿响应链借用根时点，
        // 否则无效一张反击战术也会被错误展示成抵挡进攻。
        var absoluteDefenseMode = L12StructuredCardSemantics.IsAbsoluteDefenseResponse(response.CardId)
            ? target?.Trigger == "opponent-attack" ? "mode:block" : "mode:negate"
            : null;
        if (FindOnField(player, response.InstanceId, out var row, out var slot) is not null) player.Field[row][slot] = null;
        response.Hidden = false;
        player.Resolving.Add(response);
        var item = new L12StackItem
        {
            StackItemId = $"stack-{++State.StackSequence}",
            Controller = playerIndex,
            SourceInstanceId = response.InstanceId,
            SourceCardId = response.CardId,
            SourceName = response.Name,
            Trigger = "response-negate",
            Text = absoluteDefenseMode == "mode:block" ? "抵挡本次进攻" : "无效堆叠中的效果",
        };
        item.Targets.Add(targetStackId);
        if (absoluteDefenseMode is not null)
            DeclarePresentationBranch(item.Data, "absolute-defense-response", "mode", absoluteDefenseMode);
        State.EffectStack.Add(item);
        AddEvent("response", playerIndex, $"{player.Name} 打出〈{response.Name}〉响应", response);
        PublishEffectPresentation("effect-response", playerIndex, response, item.Trigger, item.Text, item.Data);
        ObserveDeclaredTacticEffect(item, response);
        State.ResponseWindow = CreateResponseWindow(playerIndex);
        OfferResponse();
    }

    private void CommitMercenaryResponse(int playerIndex, L12CardInstance response, string targetStackId)
    {
        var player = State.Players[playerIndex];
        if (!player.Hand.Any(card => card.InstanceId == response.InstanceId)) return;
        if (!MoveHandToGraveWithPresentationSequence(player, response.InstanceId, causedByEffect: false, response,
                out var discardPresentationSequence)) return;
        var item = new L12StackItem
        {
            StackItemId = $"stack-{++State.StackSequence}",
            Controller = playerIndex,
            SourceInstanceId = response.InstanceId,
            SourceCardId = response.CardId,
            SourceName = response.Name,
            Trigger = "response-block",
            Text = "弃置此军团，抵挡本次进攻",
            SourceSnapshot = CaptureLastKnownSourceSnapshot(response),
        };
        RegisterPresentationFact(item, discardPresentationSequence);
        item.Targets.Add(targetStackId);
        State.EffectStack.Add(item);
        AddEvent("response", playerIndex, $"{playerIndex + 1} 号玩家发动〈佣兵部队〉抵挡进攻", response);
        PublishEffectPresentation("effect-response", playerIndex, response, item.Trigger, item.Text, item.Data);
        State.ResponseWindow = CreateResponseWindow(playerIndex);
        OfferResponse();
    }

    private void PassPriority(int playerIndex)
    {
        var window = State.ResponseWindow;
        if (window is null) return;
        if (window.TeamPriority is { } teamPriority)
        {
            if (!teamPriority.Pass(playerIndex, teamPriority.Revision)) return;
            ClearResponseAutoClose(window);
            window.ConsecutivePasses++;
            AddEvent("priority-pass", playerIndex, $"{State.Players[playerIndex].Name} 不响应");
            if (teamPriority.Complete)
            {
                State.ResponseWindow = null;
                State.IsResolvingStack = true;
                ResolveTopStack();
                return;
            }
            for (var i = 0; i < State.Players.Length; i++)
            {
                if (!teamPriority.CanAct(i)) continue;
                window.PriorityPlayer = i;
                break;
            }
            OfferResponse();
            return;
        }
        ClearResponseAutoClose(window);
        window.ConsecutivePasses++;
        AddEvent("priority-pass", playerIndex, $"{State.Players[playerIndex].Name} 不响应");
        if (window.ConsecutivePasses >= 2)
        {
            State.ResponseWindow = null;
            State.IsResolvingStack = true;
            ResolveTopStack();
            return;
        }
        window.PriorityPlayer = OpposingLeader(playerIndex);
        OfferResponse();
    }

    private void ResolveTopStack()
        => WithinEffectWorkDispatch(() =>
        {
            ResolveTopStackWithinEffectWork();
            return true;
        });

    private void ResolveTopStackWithinEffectWork()
    {
        if (State.EffectStack.Count == 0)
        {
            AfterStackSettled();
            return;
        }
        var item = State.EffectStack[^1];
        // 无效状态必须先于响应类型分派处理。否则已被〈绝对防御〉无效的
        // 〈落穴陷阱〉仍会进入 response-negate 分支，继续无效原登场效果。
        if (item.Negated)
        {
            State.PendingPrompts.RemoveAll(prompt => prompt.StackItemId == item.StackItemId);
            ResolveNegatedSourceSpecialCase(item);
            AddSemanticPlayerLogEvent("stack-resolve", item.Controller,
                $"〈{item.SourceName}〉的{item.Text}未产生效果",
                new L12PlayerLogSemantic("效果", "被无效，未产生效果", item.SourceInstanceId, item.SourceName),
                FindSource(item) is { } negatedSource ? [negatedSource] : []);
            if (item.Trigger == "attack")
            {
                AddEvent("combat-stage", item.Controller,
                    "进攻方【进攻时】效果被无效；进攻宣言仍然成立，继续后续时序");
            }
            else if (item.Trigger == "opponent-attack" && State.PendingDefense is not null)
            {
                State.PendingDefense.BlockedByResponse = true;
                AddSemanticPlayerLogEvent("combat-stage", OpposingLeader(State.PendingDefense.AttackerPlayer),
                    "〈绝对防御〉抵挡本次进攻；已结算的进攻时效果不回退",
                    new L12PlayerLogSemantic("抵挡", "本次进攻被抵挡；已结算的进攻时效果不回退",
                        item.SourceInstanceId, item.SourceName,
                        State.PendingDefense.AttackerInstanceId),
                    item.SourceSnapshot is { } blockedSource ? [blockedSource] : []);
            }
            FinishStackItem(item);
            return;
        }
        if (item.Trigger == "response-negate")
        {
            var target = State.EffectStack.FirstOrDefault(candidate => candidate.StackItemId == item.Targets.FirstOrDefault());
            var declaresAttackBlock = item.Data.GetValueOrDefault("declared:mode") == "mode:block";
            if (target is null)
            {
                RecordTargetSettlementFailure(item, item.Targets.FirstOrDefault(), "响应目标已经离开堆叠");
                AddEvent("effect-negated", item.Controller, "响应目标已经离开堆叠");
            }
            else if (declaresAttackBlock && target.Trigger == "opponent-attack")
            {
                if (DeclareEffectBlock(item, target))
                {
                    AddEvent("effect", item.Controller, $"〈{item.SourceName}〉声明抵挡本次进攻");
                    // 保留历史消费者使用的响应结算事件类型；规则状态不再把根进攻项标为 Negated。
                    AddSemanticPlayerLogEvent("effect-negated", item.Controller,
                        $"〈{item.SourceName}〉将抵挡原进攻；已发动的进攻时效果不回退",
                        new L12PlayerLogSemantic("抵挡", "将抵挡原进攻；已发动的进攻时效果不回退",
                            item.SourceInstanceId, item.SourceName, target.SourceInstanceId),
                        item.SourceSnapshot is { } blockDeclaredSource ? [blockDeclaredSource] : []);
                }
                else
                    RecordTargetSettlementFailure(item, target.StackItemId, "原抵挡/支援窗口已经结束");
            }
            else
            {
                target.Negated = true;
                // 互相绝防时"无效"这一侧原先只有隐藏事件类型，玩家战报里只剩抵挡那一方
                // （BUG-20261124-8548fff3）。给无效侧一条玩家侧语义，双方各留一条。
                AddSemanticPlayerLogEvent("effect-negated", item.Controller,
                    $"〈{target.SourceName}〉的{target.Text}被无效",
                    new L12PlayerLogSemantic("无效", $"〈{item.SourceName}〉无效了〈{target.SourceName}〉的{target.Text}",
                        item.SourceInstanceId, item.SourceName, target.SourceInstanceId, target.SourceName),
                    item.SourceSnapshot is { } negateSource ? [negateSource] : []);
            }
            FinishStackItem(item);
            return;
        }
        if (item.Trigger == "response-block")
        {
            var target = State.EffectStack.FirstOrDefault(candidate => candidate.StackItemId == item.Targets.FirstOrDefault());
            // 抵挡只终止交战，不无效已经发动的【进攻时】效果。
            if (target is null || State.PendingDefense is null)
                RecordTargetSettlementFailure(item, item.Targets.FirstOrDefault(),
                    target is null ? "响应目标已经离开堆叠" : "原抵挡/支援窗口已经结束");
            else
                DeclareEffectBlock(item, target);
            FinishStackItem(item);
            return;
        }
        if (item.Trigger == "response-retarget-master")
        {
            ResolvePuppetResponse(item);
            return;
        }
        if (TryResolveSimpleCardStateTrigger(item)) return;
        if (TryResolveSimpleResourceTrigger(item)) return;
        ResolveCardEffect(item);
    }

    private void ResolvePuppetResponse(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var card = FindOnField(player, item.SourceInstanceId, out var cardRow, out var cardSlot);
        var attackItem = State.EffectStack.FirstOrDefault(candidate => candidate.StackItemId == item.Targets.FirstOrDefault()
            && candidate.Trigger == "opponent-attack" && !candidate.Negated);
        var slotParts = item.Data.GetValueOrDefault("slot")?.Split(':');
        var slot = -1;
        var validSlot = slotParts is { Length: 2 }
            && int.TryParse(slotParts[0], out var row) && row == 0
            && int.TryParse(slotParts[1], out slot) && slot is >= 0 and <= 2;
        var costStillPresent = card is { Tapped: true }
            && L12StructuredCardSemantics.UsesSpecialResponsePlan(
                card.CardId, "rest-enter-front-and-retarget")
            && cardRow == 0 && cardSlot == slot && player.Field[0][slot] == card;
        if (!costStillPresent || attackItem is null || State.PendingDefense?.Target.Type != "master" || !validSlot)
        {
            AddEvent("effect-failed", item.Controller, $"〈{item.SourceName}〉的已支付登场状态或原进攻对象失效，进攻目标不变");
            FinishStackItem(item);
            return;
        }

        var pendingDefense = State.PendingDefense!;
        pendingDefense.Target = new L12AttackTarget("legion", card!.InstanceId);
        // The attack remains the same, but the new target can make previously illegal
        // defender responses legal. After the current stack settles, let the existing
        // combat timeline offer that timing again before support/damage. Keep all
        // attacker and per-effect usage flags so already completed effects do not repeat.
        pendingDefense.DefenderAttackTimingOpened = false;
        AddEvent("effect", item.Controller, $"{card.Name} 成为本次进攻目标", card);
        QueueStarterDefenderMasterTiming(pendingDefense, reopenOrdinaryDefenderTiming: false);
        FinishStackItem(item);
    }

    private void ResolveNegatedSourceSpecialCase(L12StackItem item)
    {
        if (item.SourceCardId != "S01-0213" || item.Trigger != "reaction") return;
        var player = State.Players[item.Controller];
        var kaba = player.Hand.FirstOrDefault(card => card.InstanceId == item.SourceInstanceId
            && card.CardId == "S01-0213");
        if (kaba is null) return;
        player.Hand.Remove(kaba);
        ResetCardForPrivateZone(kaba);
        player.Graveyard.Add(kaba);
        AddEvent("move", item.Controller, "〈锡瓦的卡巴〉的手牌登场效果被无效，按单卡裁定置入墓地", kaba);
    }

    private void FinishStackItem(L12StackItem item)
    {
        if (State.Phase == L12Phase.GameOver)
        {
            // Close only this operation's committed result/fact once. Victory
            // must not run successors, move its source, or reopen interaction.
            if (item.Data.TryAdd("terminalCompletionRecorded", "true"))
            {
                AddEffectResultEvent(item, TrackStackCompletion(item));
                CloseRemainingCompositeSegmentsAtGameOver(item, FindSource(item) ?? item.SourceSnapshot);
            }
            return;
        }
        if (item.Data.GetValueOrDefault("pendingEffectKillPromptId") is { Length: > 0 } promptId
            && State.PendingPrompts.Any(prompt => prompt.PromptId == promptId))
            return;
        item.Data.Remove("pendingEffectKillPromptId");
        var suppressStateDeathTriggers = State.Phase == L12Phase.Disaster
            || item.Trigger == "disaster";
        var resultStatus = TrackStackCompletion(item);
        AddEffectResultEvent(item, resultStatus);
        QueueNextTrialCompletionSegment(item);
        if (!item.Negated && item.Data.GetValueOrDefault("wisdomRewards") is { Length: > 0 } rewards)
        {
            foreach (var marker in rewards.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = marker.Split('|', 2);
                if (parts.Length != 2 || !int.TryParse(parts[0], out var controller) || (uint)controller >= (uint)State.Players.Length) continue;
                var wisdom = State.Players[controller].Graveyard.LastOrDefault(card => card.InstanceId == parts[1])
                    ?? State.Players[controller].Resolving.LastOrDefault(card => card.InstanceId == parts[1]);
                if (wisdom is not null)
                    QueueTriggerCandidates([CreateTriggerCandidate(controller, wisdom,
                        "wisdom-reward", "对方效果成功完成结算后的效果")]);
            }
        }
        if (item.Trigger == "authority-event" && FindAuthorityEvent(item) is { } authorityEvent)
            authorityEvent.Resolved = true;
        var completedSource = FindSource(item);
        QueueTombConstructLeaveFallback(item);
        var queuedCompositeContinuation = QueueNextCompositeSegment(item, completedSource);
        QueueEffectBlockAuthorityEvent(item, completedSource ?? item.SourceSnapshot);
        var queueExorcistReturn = !queuedCompositeContinuation && !item.Negated
            && completedSource is not null && IsTacticActivation(item, completedSource);
        State.EffectStack.Remove(item);
        var owner = State.Players[item.Controller];
        var resolving = owner.Resolving.FirstOrDefault(card => card.InstanceId == item.SourceInstanceId);
        if (resolving is not null && !queuedCompositeContinuation && !IsPendingCombatDeath(resolving.InstanceId)
            && State.EffectStack.All(other => other.SourceInstanceId != resolving.InstanceId))
        {
            owner.Resolving.Remove(resolving);
            ResetCardForPrivateZone(resolving);
            owner.Graveyard.Add(resolving);
        }
        if (!queuedCompositeContinuation && item.Data.ContainsKey("postResolutionGenerated"))
        {
            State.IsResolvingStack = false;
            if (TryBeginPostResolutionGeneratedInteraction(item)) return;
        }
        if (queueExorcistReturn) QueueS2ExorcistReturns(item.Controller, completedSource!);
        // 延后到本段结算后才声明目标的“随后”子句，必须在玩家完成声明前冻结
        // 已经通过响应窗口的下层堆叠。声明完成后，新段会压回下层效果之上；声明
        // 失败时则由 AbortCompositeSegmentDeclaration 直接恢复下层逆序结算。
        if (queuedCompositeContinuation && State.PendingActivations.Any(activation =>
                activation.Ability == CompositeSegmentDeclarationAbility
                && TryReadCompositeSegmentDeclarationContext(activation, out _)))
        {
            State.IsResolvingStack = false;
            return;
        }
        RequestStackProgress(suppressStateDeathTriggers);
    }

    private void ContinueFinishedStackProgress()
    {
        // A generated interaction or a delegated declaration remains part of
        // the current work, even when its original stack item was removed.
        if (State.PendingPrompts.Count > 0 || State.PendingActivations.Count > 0
            || State.ResponseWindow is not null)
        {
            if (State.EffectStack.Count == 0) State.IsResolvingStack = false;
            return;
        }
        // The pump can resolve a lower/unrespondable continuation after the
        // command's own state check. Its deaths and resource triggers are still
        // current work, not a reason to publish the next disaster early.
        var suppressStateDeathTriggers = _stackProgressSuppressStateDeathTriggers;
        _stackProgressSuppressStateDeathTriggers = false;
        WithinEffectWorkDispatch(() =>
        {
            ResolveStateBasedLegionDeaths(suppressStateDeathTriggers);
            FlushStarterResourceTriggerBatches();
            return true;
        });
        if (State.Phase == L12Phase.GameOver) return;
        if (State.PendingPrompts.Count > 0 || State.PendingActivations.Count > 0
            || State.ResponseWindow is not null)
        {
            if (State.EffectStack.Count == 0) State.IsResolvingStack = false;
            return;
        }
        if (State.EffectStack.Count > 0)
        {
            if (State.IsResolvingStack) ResolveTopStack();
            else BeginStackItem(State.EffectStack[^1]);
            return;
        }
        State.IsResolvingStack = false;
        if (TryAdvanceRamsesAheadOfHeldDeferred()) return;
        if ((State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0)
            && State.DeferredEffectStack.LastOrDefault()?.Data.GetValueOrDefault("atomicFlow")
                == "composite-state-check-barrier")
        {
            // 状态检查屏障的唯一职责就是等待首段产生的阵亡等真实触发完整结算。
            // 普通“随后”段仍优先于同一时点兄弟候选，但屏障本身绝不能先启动并与
            // 触发效果的响应窗口同时暴露后段目标声明。
            AdvanceTriggerBatches();
            if (State.PendingPrompts.Count > 0 || State.PendingActivations.Count > 0
                || State.ResponseWindow is not null || State.EffectStack.Count > 0
                || State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0)
                return;
        }
        if (State.DeferredEffectStack.Count > 0)
        {
            // Deferred siblings were created while another item was resolving. Each is a distinct
            // StackItem and therefore needs its own response window; bulk-merging them would let only
            // the last item receive responses and auto-resolve every remaining sibling underneath it.
            var next = State.DeferredEffectStack[^1];
            State.DeferredEffectStack.RemoveAt(State.DeferredEffectStack.Count - 1);
            State.EffectStack.Add(next);
            AddEvent("stack-open", null, "当前堆叠关闭，处理下一项结算中产生的额外触发式效果");
            BeginStackItem(next);
            return;
        }
        if (State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0)
        {
            // 当前卡牌同一效果链的延后段已经全部完成，才轮到同一时点排序中的下一项。
            // 否则“抽牌，随后弃牌”会在弃牌前让后续墓地效果取得资格，重新冻结旧状态。
            AdvanceTriggerBatches();
            if (State.PendingPrompts.Any(prompt => prompt.Continuation == "trigger-batch-order")
                || State.PendingActivations.Any(activation => activation.TriggerCandidateId is not null)
                || State.EffectStack.Count > 0) return;
        }
        AfterStackSettledWithinProgress();
    }

    private void TrySettleScheduledDisasterIfIdle()
    {
        if (!State.CheckDisasterAfterStack
            || State.IsResolvingStack
            || State.EffectStack.Count > 0
            || State.DeferredEffectStack.Count > 0
            || State.PendingTriggerBatches.Count > 0
            || State.PendingTriggerStackCandidates.Count > 0
            || State.PendingActivations.Count > 0
            || State.PendingPrompts.Count > 0
            || State.ResponseWindow is not null)
            return;

        AfterStackSettled();
    }

    private void AfterStackSettled()
    {
        // This entry has always been an idle-boundary check. It must not open
        // or restart a still-held stack; Finish owns that progress request.
        if (State.EffectStack.Count > 0 || State.DeferredEffectStack.Count > 0
            || State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0
            || State.PendingActivations.Count > 0 || State.PendingPrompts.Count > 0
            || State.ResponseWindow is not null)
            return;
        RequestStackProgress();
    }

    private void AfterStackSettledWithinProgress()
    {
        if (State.EffectStack.Count > 0
            || State.DeferredEffectStack.Count > 0
            || State.PendingTriggerBatches.Count > 0
            || State.PendingTriggerStackCandidates.Count > 0
            || State.PendingActivations.Count > 0
            || State.PendingPrompts.Count > 0
            || State.ResponseWindow is not null)
            return;
        State.ResponseWindow = null;
        if (State.Players.Any(player => player.PendingStarterMoraleReturnEvents > 0
                || player.PendingStarterRuneSpendEvents > 0))
        {
            FlushStarterResourceTriggerBatches();
            if (State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0
                || State.PendingActivations.Count > 0 || State.PendingPrompts.Count > 0
                || State.EffectStack.Count > 0 || State.ResponseWindow is not null) return;
        }
        var pendingFactionPlayer = State.Players.FirstOrDefault(player => player.UsedAbilities.Contains("pending:factionZeroRecovery"));
        if (pendingFactionPlayer is not null)
        {
            const string queuedFactionKey = "queued:factionZeroRecovery";
            if (pendingFactionPlayer.UsedAbilities.Contains(queuedFactionKey)) return;
            var alreadyQueued = State.PendingActivations.Any(activation =>
                    activation.Controller == pendingFactionPlayer.PlayerIndex
                    && activation.SourceCardId == "S01-01C1")
                || State.PendingTriggerStackCandidates.Any(candidate =>
                    candidate.Controller == pendingFactionPlayer.PlayerIndex
                    && candidate.SourceCardId == "S01-01C1"
                    && candidate.Data.GetValueOrDefault("ability") == "factionZeroRecovery");
            if (alreadyQueued) return;
            pendingFactionPlayer.UsedAbilities.Remove("pending:factionZeroRecovery");
            pendingFactionPlayer.UsedAbilities.Add(queuedFactionKey);
            var faction = CreateCard("S01-01C1", $"faction-{pendingFactionPlayer.PlayerIndex}");
            QueueTriggerCandidates([
                CreateTriggerCandidate(pendingFactionPlayer.PlayerIndex, faction, "morale-returned-to-zero",
                    "我方士气为0张时的天廷阵营效果",
                    new Dictionary<string, string> { ["ability"] = "factionZeroRecovery" }, faction)
            ]);
            return;
        }
        if (State.PendingDefense is not null)
        {
            AdvanceCombatTimelineIfIdle();
            if (State.PendingDefense is not null || !CombatTimelineIsIdle()) return;
        }
        if (State.CheckDisasterAfterStack)
        {
            var triggerSource = State.PendingDisasterTriggerSource ?? DisasterTriggerSourceCardEffect;
            State.CheckDisasterAfterStack = false;
            State.PendingDisasterTriggerSource = null;
            if (State.DisasterValue > 8)
            {
                BeginDisasterTrigger(triggerSource);
                if (State.EffectStack.Count > 0 || State.PendingPrompts.Count > 0) return;
            }
        }
        if (State.ResumeTurnStartAfterStack)
        {
            State.ResumeTurnStartAfterStack = false;
            // A turn-start disaster such as Ragnarok can end the just-started
            // turn.  Do not resume Reset/Draw/Morale from that interrupted turn;
            // close it first so the granted extra turn starts as a fresh turn.
            if (State.Phase == L12Phase.End)
            {
                CompleteEndTurn(State.ActivePlayer);
                return;
            }
            ContinueAutomaticTurnStart();
            return;
        }
        if (State.ResumeGmResetAfterStack)
        {
            State.ResumeGmResetAfterStack = false;
            CompleteGmResetPhase(State.ActivePlayer);
            AddEvent("gm", State.ActivePlayer, $"[GM] 推进至{GmPhaseLabel(State.Phase)}");
            return;
        }
        if (State.Phase == L12Phase.End && State.PendingPrompts.Count == 0)
        {
            CompleteEndTurn(State.ActivePlayer);
            return;
        }
    }
}
