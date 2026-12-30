namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private const string DeferredTriggerQualification = "defer-qualification-until-turn";
    private const string TriggerTimingGroup = "trigger-timing-group";
    private const string TriggerControllerOrder = "trigger-controller-order";
    private const string TriggerOrderResolved = "trigger-order-resolved";

    private static L12ActivationSelectionStep GraveCostSelectionStep(L12PlayerState owner,
        string text, string declarationKey, IReadOnlyCollection<L12CardInstance> candidates,
        int required, string faction = "", bool legionOnly = false,
        string? requiredDeclaredChoice = null)
        => GraveExactCountSelectionStep(owner, text, declarationKey, candidates, required, faction,
            legionOnly, requiredDeclaredChoice, isCostSelection: true);

    private static L12ActivationSelectionStep GraveEffectSelectionStep(L12PlayerState owner,
        string text, string declarationKey, IReadOnlyCollection<L12CardInstance> candidates,
        int required, string faction = "", bool legionOnly = false,
        string? requiredDeclaredChoice = null)
        => GraveExactCountSelectionStep(owner, text, declarationKey, candidates, required, faction,
            legionOnly, requiredDeclaredChoice, isCostSelection: false);

    private static L12ActivationSelectionStep GraveExactCountSelectionStep(L12PlayerState owner,
        string text, string declarationKey, IReadOnlyCollection<L12CardInstance> candidates,
        int required, string faction, bool legionOnly, string? requiredDeclaredChoice,
        bool isCostSelection)
        => new()
        {
            Kind = "order",
            DeclarationKey = declarationKey,
            Text = text,
            ValidChoices = candidates.Select(card => card.InstanceId).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            MinChoose = L12StructuredCardRules.MinimumPhysicalGraveCardsForCount(owner, candidates, faction,
                required, legionOnly),
            MaxChoose = required,
            RequiredDeclaredChoice = requiredDeclaredChoice,
            IsCostSelection = isCostSelection,
            SelectionConstraint = "grave-faction-exact",
            FactionConstraint = faction,
            RepresentedCount = required,
            LegionCardsOnly = legionOnly,
        };

    // Fixed-count effects may still be activated without a complete set, but never
    // return a partial set. Costs use their separate, mandatory payment protocol.
    private static bool ValidateFixedGraveEffectDeclaration(L12PlayerState owner,
        IEnumerable<string> declared, int required)
    {
        var values = declared.ToArray();
        var available = owner.Graveyard.Where(CanEnterHandOrLibrary)
            .Sum(L12StructuredCardRules.StarterGraveCardCopies);
        return available < required ? values.Length == 0
            : TryResolveFixedGraveEffectDeclaration(owner, values, required, out _);
    }

    private static bool TryResolveFixedGraveEffectDeclaration(L12PlayerState owner,
        IEnumerable<string> declared, int required, out L12CardInstance[] cards)
    {
        var values = declared.ToArray();
        var representations = values.Where(value => value.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase)).ToArray();
        var ids = values.Where(value => !value.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase)).ToArray();
        cards = ids.Select(id => owner.Graveyard.FirstOrDefault(card => card.InstanceId == id
                && CanEnterHandOrLibrary(card))).OfType<L12CardInstance>().ToArray();
        return representations.Length <= 1 && ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() == ids.Length
            && cards.Length == ids.Length
            && L12StructuredCardRules.IsExactGraveCardRepresentation(owner, cards, representations.SingleOrDefault(), required);
    }

    private const string FixedGraveReturnResolutionAbility = "fixed-grave-return-resolution";

    private bool BeginFixedGraveReturnResolution(L12StackItem item, int playerIndex, int required)
    {
        var player = State.Players[playerIndex];
        var grave = player.Graveyard.Where(CanEnterHandOrLibrary).ToArray();
        if (grave.Sum(L12StructuredCardRules.StarterGraveCardCopies) < required) return false;
        var source = FindSource(item);
        if (source is null) return false;
        var step = GraveEffectSelectionStep(player,
            $"〈{item.SourceName}〉：选择合计视为{required}张墓地卡牌，依选择顺序返回牌库底部",
            "graveEffect", grave, required);
        step.CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed;
        var result = BeginPendingActivationSequence(playerIndex, source, FixedGraveReturnResolutionAbility, [step]);
        if (!result.Accepted) return false;
        var activation = State.PendingActivations.Last(candidate => candidate.Controller == playerIndex
            && candidate.Ability == FixedGraveReturnResolutionAbility);
        activation.CommittedCompletion = item.StackItemId;
        foreach (var prompt in State.PendingPrompts.Where(prompt => prompt.Data.GetValueOrDefault("activationId") == activation.ActivationId))
        {
            prompt.Data["simultaneous"] = "true";
            prompt.Data["action"] = "disaster-grave-bottom";
        }
        return true;
    }

    private void CompleteFixedGraveReturnResolution(L12PendingActivation activation, bool cancelled = false)
    {
        var item = State.EffectStack.FirstOrDefault(item => item.StackItemId == activation.CommittedCompletion);
        if (item is null) return;
        var player = State.Players[activation.Controller];
        if (!cancelled && !item.Negated
            && activation.SelectionSteps.FirstOrDefault()?.RepresentedCount is > 0 and var required
            && TryResolveFixedGraveEffectDeclaration(player, activation.DeclaredTargets, required, out var cards))
        {
            MoveGraveToLibraryBottom(player, cards);
            AddEvent("effect", activation.Controller,
                $"〈{item.SourceName}〉将墓地{cards.Length}张实体卡牌依选择顺序返回牌库底部", cards);
        }
        if (!State.PendingActivations.Any(candidate => candidate.Ability == FixedGraveReturnResolutionAbility
                && candidate.CommittedCompletion == item.StackItemId))
            FinishStackItem(item);
    }

    private static bool IsGraveEffectDeclaration(string? declarationKey)
        => declarationKey?.StartsWith("graveEffect", StringComparison.OrdinalIgnoreCase) == true;

    private static string GraveSelectionHeading(string? declarationKey)
        => IsGraveEffectDeclaration(declarationKey) ? "墓地效果" : "墓地费用";

    private CommandResult BeginPendingActivation(int playerIndex, L12CardInstance source, string ability,
        IEnumerable<string> choices, string text, int min = 1, int max = 1,
        bool isCostSelection = false, bool isResponsePresentationTarget = true)
        => BeginPendingActivationSequence(playerIndex, source, ability,
        [new L12ActivationSelectionStep
        {
            Kind = "active-target", Text = text,
            ValidChoices = choices.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            MinChoose = min, MaxChoose = max,
            IsCostSelection = isCostSelection,
            IsResponsePresentationTarget = !isCostSelection && isResponsePresentationTarget,
        }]);

    private CommandResult BeginPendingActivationSequence(int playerIndex, L12CardInstance source, string ability,
        IEnumerable<L12ActivationSelectionStep> selectionSteps)
        => BeginPendingActivationSequence(playerIndex, source, ability, selectionSteps, null);

    private CommandResult BeginPendingActivationSequence(int playerIndex, L12CardInstance source, string ability,
        IEnumerable<L12ActivationSelectionStep> selectionSteps, string? triggerCandidateId)
        => BeginPendingActivationSequence(playerIndex, source, ability, selectionSteps, triggerCandidateId, null, null);

    private CommandResult BeginPendingHandPlay(int playerIndex, L12CardInstance source,
        IEnumerable<string> choices, string text)
        => BeginPendingActivationSequence(playerIndex, source, "play-card",
        [new L12ActivationSelectionStep { Kind = "active-target", Text = text, ValidChoices = choices.ToList(), IsResponsePresentationTarget = true }],
        null, source.InstanceId, null);

    private CommandResult BeginPendingResponseActivation(int playerIndex, L12CardInstance source,
        string targetStackItemId, IEnumerable<string> choices, string text)
        => BeginPendingActivationSequence(playerIndex, source, "response",
        [new L12ActivationSelectionStep { Kind = "active-target", Text = text, ValidChoices = choices.ToList(), IsResponsePresentationTarget = true }],
        null, null, targetStackItemId);

    private CommandResult BeginPendingActivationSequence(int playerIndex, L12CardInstance source, string ability,
        IEnumerable<L12ActivationSelectionStep> selectionSteps, string? triggerCandidateId, string? playCardInstanceId,
        string? responseTargetStackItemId)
        => BeginPendingActivationSequence(playerIndex, source, ability, selectionSteps, triggerCandidateId,
            playCardInstanceId, responseTargetStackItemId, initialize: null);

    private CommandResult BeginPendingActivationSequence(int playerIndex, L12CardInstance source, string ability,
        IEnumerable<L12ActivationSelectionStep> selectionSteps, string? triggerCandidateId, string? playCardInstanceId,
        string? responseTargetStackItemId, Action<L12PendingActivation>? initialize)
    {
        var steps = selectionSteps.Select(step => new L12ActivationSelectionStep
        {
            Kind = step.Kind,
            Text = step.Text,
            ValidChoices = step.ValidChoices.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            DisplayChoices = step.DisplayChoices.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            DisabledChoiceReasons = new Dictionary<string, string>(step.DisabledChoiceReasons, StringComparer.OrdinalIgnoreCase),
            UiPattern = step.UiPattern,
            EffectText = step.EffectText,
            RequireExplicitDecline = step.RequireExplicitDecline,
            MinChoose = step.MinChoose,
            MaxChoose = step.Kind is "prospective-grave-card" or "grave-faction-count"
                ? step.MaxChoose
                : Math.Min(step.MaxChoose, step.ValidChoices.Count),
            CancellationPolicy = step.CancellationPolicy,
            AutoSelectWhenExact = step.AutoSelectWhenExact,
            IsCostSelection = step.IsCostSelection,
            IsResponsePresentationTarget = step.IsResponsePresentationTarget,
            AutoSelectEquivalentOrdinaryMorale = step.AutoSelectEquivalentOrdinaryMorale,
            ChoiceLabels = new Dictionary<string, string>(step.ChoiceLabels, StringComparer.OrdinalIgnoreCase),
            SkipWhenPreviousStepEmpty = step.SkipWhenPreviousStepEmpty,
            RequiredDeclaredChoice = step.RequiredDeclaredChoice,
            DeclarationKey = step.DeclarationKey,
            ReferenceDeclarationKey = step.ReferenceDeclarationKey,
            IncludeSourceSlotAfterCost = step.IncludeSourceSlotAfterCost,
            PreviewPresentation = step.PreviewPresentation,
            MinimumReferenceCount = step.MinimumReferenceCount,
            MinimumReferenceNumericValue = step.MinimumReferenceNumericValue,
            ReferenceNumericChoicePrefix = step.ReferenceNumericChoicePrefix,
            ReferenceChoiceIndex = step.ReferenceChoiceIndex,
            SkipWhenReferenceIsNone = step.SkipWhenReferenceIsNone,
            TargetPlayerIndex = step.TargetPlayerIndex,
            CostThreshold = step.CostThreshold,
            SelectionConstraint = step.SelectionConstraint,
            FactionConstraint = step.FactionConstraint,
            RepresentedCount = step.RepresentedCount,
            LegionCardsOnly = step.LegionCardsOnly,
        }).ToList();
        for (var index = steps.Count - 1; index >= 0; index--)
        {
            var graveSelection = steps[index];
            if (graveSelection.SelectionConstraint?.Equals("grave-faction-exact", StringComparison.OrdinalIgnoreCase) != true
                || graveSelection.RepresentedCount is null
                || string.IsNullOrWhiteSpace(graveSelection.DeclarationKey)) continue;
            steps.Insert(index + 1, new L12ActivationSelectionStep
            {
                Kind = "grave-faction-count",
                DeclarationKey = $"{graveSelection.DeclarationKey}Copies",
                ReferenceDeclarationKey = graveSelection.DeclarationKey,
                Text = $"{GraveSelectionHeading(graveSelection.DeclarationKey)}：选择〈渴求死亡的勇士〉本次视为几张{(graveSelection.LegionCardsOnly ? "军团" : "卡牌")}",
                ValidChoices = [],
                MinChoose = 1,
                MaxChoose = 1,
                CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed,
                RequiredDeclaredChoice = graveSelection.RequiredDeclaredChoice,
                FactionConstraint = graveSelection.FactionConstraint,
                RepresentedCount = graveSelection.RepresentedCount,
                LegionCardsOnly = graveSelection.LegionCardsOnly,
            });
        }
        if (triggerCandidateId is not null && RequiresPrideMasterSurcharge(playerIndex, source))
        {
            var modeStep = steps.FirstOrDefault(step => step.DeclarationKey == "mode");
            var paymentChoices = CompositeOrdinaryPaymentChoices(State.Players[playerIndex]).ToList();
            if (paymentChoices.Count == 0 && modeStep is not null
                && modeStep.ValidChoices.Contains("mode:none", StringComparer.OrdinalIgnoreCase))
            {
                modeStep.ValidChoices.RemoveAll(choice => !choice.Equals("mode:none", StringComparison.OrdinalIgnoreCase));
            }
            steps.Add(new L12ActivationSelectionStep
            {
                Kind = "composite-ordinary-payment",
                Text = "〈傲慢之罪〉：主宰发动效果需额外支付1士气",
                ValidChoices = paymentChoices,
                MinChoose = 1,
                MaxChoose = 1,
                AutoSelectEquivalentOrdinaryMorale = true,
                CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed,
                IsCostSelection = true,
                DeclarationKey = "prideMasterSurcharge",
                ReferenceDeclarationKey = modeStep is null ? null : "mode",
                SkipWhenReferenceIsNone = modeStep is not null,
            });
        }
        if (steps.Count == 0 || steps.Any(step => step.ValidChoices.Count < step.MinChoose
                && step.RequiredDeclaredChoice is null
                && step.Kind is not ("prospective-grave-card" or "grave-faction-count")))
            return CommandResult.Reject("没有足够的合法目标");
        var first = steps[0];
        var activation = new L12PendingActivation
        {
            ActivationId = $"activation-{++State.ActivationSequence}",
            Controller = playerIndex,
            SourceInstanceId = source.InstanceId,
            SourceCardId = source.CardId,
            Ability = ability,
            Text = first.Text,
            ValidChoices = first.ValidChoices,
            CreatedRevision = State.Revision,
            MinChoose = first.MinChoose,
            MaxChoose = first.MaxChoose,
            SelectionSteps = steps,
            TriggerCandidateId = triggerCandidateId,
            PlayCardInstanceId = playCardInstanceId,
            ResponseTargetStackItemId = responseTargetStackItemId,
        };
        initialize?.Invoke(activation);
        State.PendingActivations.Add(activation);
        var privateDeclaration = IsPrivateTriggerActivation(activation);
        CreateActivationStepPrompt(activation);
        if (responseTargetStackItemId is null)
            AddEvent(privateDeclaration ? "private-trigger-activation-declare" : "activation-declare",
                playerIndex, $"{State.Players[playerIndex].Name} 正在声明〈{source.Name}〉的目标", source);
        else
            AddEvent("activation-declare", playerIndex, $"{State.Players[playerIndex].Name} 正在声明反击战术目标");
        return CommandResult.Ok();
    }

    private void CreateActivationStepPrompt(L12PendingActivation activation)
    {
        while (activation.CurrentStep < activation.SelectionSteps.Count)
        {
            var pendingStep = activation.SelectionSteps[activation.CurrentStep];
            if (pendingStep.MinChoose == 0 && pendingStep.MaxChoose == 0
                && pendingStep.Kind is "resource-payment" or "composite-ordinary-payment")
            {
                if (!string.IsNullOrWhiteSpace(pendingStep.DeclarationKey))
                    activation.DeclaredValues[pendingStep.DeclarationKey] = [];
                activation.CurrentStep++;
                continue;
            }
            if (pendingStep.RequiredDeclaredChoice is { } requiredChoice
                && !activation.DeclaredTargets.Contains(requiredChoice, StringComparer.OrdinalIgnoreCase))
            {
                activation.CurrentStep++;
                continue;
            }
            if (SkipUnaffordableShownLegionTargets(activation, pendingStep))
            {
                activation.CurrentStep++;
                continue;
            }
            if (pendingStep.SkipWhenReferenceIsNone
                && pendingStep.ReferenceDeclarationKey is { } referenceKey
                && activation.DeclaredValues.GetValueOrDefault(referenceKey, [])
                    .SingleOrDefault()?.Equals("mode:none", StringComparison.OrdinalIgnoreCase) == true)
            {
                activation.CurrentStep++;
                continue;
            }
            if (pendingStep.MinimumReferenceCount > 0
                && pendingStep.ReferenceDeclarationKey is { } countedReference
                && activation.DeclaredValues.GetValueOrDefault(countedReference, []).Count < pendingStep.MinimumReferenceCount)
            {
                activation.CurrentStep++;
                continue;
            }
            if (pendingStep.MinimumReferenceNumericValue > 0
                && pendingStep.ReferenceDeclarationKey is { } numericReference
                && !DeclaredNumericValueAtLeast(activation, numericReference,
                    pendingStep.ReferenceNumericChoicePrefix, pendingStep.MinimumReferenceNumericValue))
            {
                activation.CurrentStep++;
                continue;
            }
            if (HasPrideMasterSurchargeStep(activation) && IsOrdinaryPaymentSelectionStep(pendingStep))
            {
                RefreshReservedOrdinaryPaymentChoices(activation, pendingStep);
                if (pendingStep.ValidChoices.Count < pendingStep.MinChoose)
                {
                    RejectPendingActivation(activation,
                        "跨步骤预留后没有足够的合法支付资源；全部费用未提交且效果未入栈");
                    return;
                }
            }
            // 可选后续段在条件、目标或支付能力不足时，构造器只会留下“不发动”。
            // 该结果没有玩家决策空间：自动记录拒绝并继续后续强制段，避免无意义弹框。
            if (IsOnlyNegativeOptionalChoice(pendingStep) && !pendingStep.RequireExplicitDecline)
            {
                activation.DeclaredTargets.Add(pendingStep.ValidChoices[0]);
                if (!string.IsNullOrWhiteSpace(pendingStep.DeclarationKey))
                    activation.DeclaredValues[pendingStep.DeclarationKey] = [pendingStep.ValidChoices[0]];
                activation.CurrentStep++;
                continue;
            }
            var deterministicCostChoices = DeterministicCostSelection(activation, pendingStep);
            if (pendingStep.MinChoose == pendingStep.MaxChoose
                && ((pendingStep.AutoSelectWhenExact && MayAutoSelectDeclaration(pendingStep)
                        && pendingStep.ValidChoices.Count == pendingStep.MinChoose)
                    || deterministicCostChoices is not null))
            {
                var selected = deterministicCostChoices ?? pendingStep.ValidChoices;
                activation.DeclaredTargets.AddRange(selected);
                CaptureResponsePresentationTargets(activation, pendingStep, selected);
                if (!string.IsNullOrWhiteSpace(pendingStep.DeclarationKey))
                    activation.DeclaredValues[pendingStep.DeclarationKey] = selected.ToList();
                activation.CurrentStep++;
                continue;
            }
            break;
        }
        if (activation.CurrentStep >= activation.SelectionSteps.Count)
        {
            CompleteResolvedPendingActivation(activation);
            return;
        }
        var step = activation.SelectionSteps[activation.CurrentStep];
        var promptKind = step.Kind;
        var promptText = step.Text;
        string? promptDataChoiceMode = null;
        string? promptLockedChoices = null;
        int? targetPlayerIndex = null;
        L12CardInstance? graveRepresentationCard = null;
        var graveRepresentationOrdinal = 0;
        var graveRepresentationCount = 0;
        if (step.Kind == "adjacent-slot")
        {
            var row = -1;
            var slot = -1;
            var movingId = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, []).SingleOrDefault()
                : activation.DeclaredTargets.FirstOrDefault();
            var movingController = -1;
            var moving = movingId is null ? null : FindPublicCard(movingId, out movingController);
            var battlefield = moving is not null && movingController is >= 0 and <= 1
                ? State.Players[movingController]
                : null;
            if (battlefield is not null)
                moving = FindOnField(battlefield, movingId, out row, out slot);
            List<string> choices = moving is null || battlefield is null
                ? []
                : AdjacentEmptySlots(battlefield, row, slot).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (step.ValidChoices.Count == 0 && step.MinChoose == 0)
            {
                if (!string.IsNullOrWhiteSpace(step.DeclarationKey))
                    activation.DeclaredValues[step.DeclarationKey] = [];
                activation.CurrentStep++;
                CreateActivationStepPrompt(activation);
                return;
            }
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "所选军团没有可位移的相邻空位，效果未支付费用也未入栈");
                return;
            }
            promptKind = "slot";
            targetPlayerIndex = moving is null ? null : movingController;
        }
        else if (step.Kind == "cavalry-slot")
        {
            if (activation.DeclaredTargets.Count > 0
                && FindOnField(State.Players[activation.Controller], activation.DeclaredTargets[0], out _, out _) is not null)
                targetPlayerIndex = activation.Controller;
            var choices = targetPlayerIndex is null ? [] : EffectCavalryDestinations(State.Players[targetPlayerIndex.Value]).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "所选军团所在战场没有可进行骑兵位移的空位，效果未支付费用也未入栈");
                return;
            }
            promptKind = "slot";
        }
        else if (step.Kind == "unused-slot")
        {
            var player = State.Players[activation.Controller];
            var choices = (step.IncludeSourceSlotAfterCost
                    ? ProspectiveEntrySlots(activation, step, activation.Controller)
                    : EmptySlots(player).ToHashSet(StringComparer.OrdinalIgnoreCase))
                .Except(activation.DeclaredTargets, StringComparer.OrdinalIgnoreCase).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "可用战场位置不足，效果未支付费用也未入栈");
                return;
            }
            promptKind = "slot";
        }
        else if (step.Kind == "owner-unused-slot")
        {
            targetPlayerIndex = step.TargetPlayerIndex ?? activation.Controller;
            var used = activation.SelectionSteps
                .Where(candidate => candidate.Kind == "owner-unused-slot"
                    && candidate.TargetPlayerIndex == targetPlayerIndex
                    && !string.IsNullOrWhiteSpace(candidate.DeclarationKey))
                .SelectMany(candidate => activation.DeclaredValues.GetValueOrDefault(candidate.DeclarationKey!, []))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var choices = EmptySlots(State.Players[targetPlayerIndex.Value])
                .Where(choice => !used.Contains(choice)).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "所有者战场没有足够的合法位置，效果未入栈");
                return;
            }
            promptKind = "slot";
        }
        else if (step.Kind == "composite-defense-slot")
        {
            var player = State.Players[activation.Controller];
            var selectedCards = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, []) : [];
            var selectedCardId = selectedCards.ElementAtOrDefault(step.ReferenceChoiceIndex);
            var selectedCard = selectedCardId is null ? null
                : player.Hand.FirstOrDefault(card => card.InstanceId.Equals(selectedCardId,
                    StringComparison.OrdinalIgnoreCase));
            if (selectedCard is null)
            {
                RejectPendingActivation(activation, "防御部署所选反击战术已不在手牌；效果未入栈");
                return;
            }
            var choices = Enumerable.Range(0, player.Field[0].Length).Where(slot => player.Field[1][slot] is null)
                .Select(slot => $"1:{slot}")
                .Except(activation.DeclaredValues.Values.SelectMany(values => values), StringComparer.OrdinalIgnoreCase)
                .ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (choices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "防御部署没有足够的合法后排位置；效果未入栈");
                return;
            }
            promptKind = "slot";
            promptText = $"防御部署：请选择〈{selectedCard.Name}〉的后排位置";
            targetPlayerIndex = activation.Controller;
        }
        else if (step.Kind == "composite-opposite-slot")
        {
            var opponent = State.Players[OpposingLeader(activation.Controller)];
            var movingIds = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, []) : [];
            var movingId = movingIds.ElementAtOrDefault(step.ReferenceChoiceIndex);
            var row = -1;
            var slot = -1;
            var moving = movingId is null ? null : FindOnField(opponent, movingId, out row, out slot);
            var destination = moving is null || opponent.Field[1 - row][slot] is not null
                || L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId) && 1 - row == 1
                ? null : $"{1 - row}:{slot}";
            step.ValidChoices.Clear();
            if (destination is not null) step.ValidChoices.Add(destination);
            if (destination is null)
            {
                RejectPendingActivation(activation, "伪造密令的公开位移位置已失效；效果未入栈");
                return;
            }
            activation.DeclaredTargets.Add(destination);
            if (!string.IsNullOrWhiteSpace(step.DeclarationKey))
                activation.DeclaredValues[step.DeclarationKey] = [destination];
            activation.CurrentStep++;
            CreateActivationStepPrompt(activation);
            return;
        }
        else if (step.Kind == "public-move-slot")
        {
            var player = State.Players[activation.Controller];
            var movingIds = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, []) : [];
            var choices = EmptySlots(player).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (step.ReferenceChoiceIndex == 0 && movingIds.Count == 2
                && FindOnField(player, movingIds[0], out _, out _) is { Tapped: true }
                && FindOnField(player, movingIds[1], out var swapRow, out var swapSlot) is { Tapped: true })
                choices.Add($"{swapRow}:{swapSlot}");
            if (step.ReferenceChoiceIndex == 1 && movingIds.Count == 2
                && FindOnField(player, movingIds[0], out var firstRow, out var firstSlot) is { Tapped: true }
                && FindOnField(player, movingIds[1], out var secondRow, out var secondSlot) is { Tapped: true }
                && activation.DeclaredValues.GetValueOrDefault("moveSlot1", []).SingleOrDefault() == $"{secondRow}:{secondSlot}")
            {
                choices.Clear();
                choices.Add($"{firstRow}:{firstSlot}");
            }
            for (var index = 0; index < step.ReferenceChoiceIndex && index < movingIds.Count; index++)
            {
                if (FindOnField(player, movingIds[index], out var originRow, out var originSlot) is not null)
                    choices.Add($"{originRow}:{originSlot}");
                var priorDestination = activation.DeclaredValues.GetValueOrDefault($"moveSlot{index + 1}", [])
                    .SingleOrDefault();
                if (priorDestination is not null
                    && !(step.ReferenceChoiceIndex == 1 && choices.Count == 1)) choices.Remove(priorDestination);
            }
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "公开位移没有足够的合法位置；效果未入栈");
                return;
            }
            promptKind = "slot";
        }
        else if (step.Kind == "effect-entry-battlefield")
        {
            var reference = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, []).SingleOrDefault()
                : activation.DeclaredTargets.FirstOrDefault();
            var card = reference is null ? null : FindPromptCard(activation.Controller, reference);
            var triggerCandidate = step.IncludeSourceSlotAfterCost
                ? PendingTriggerCandidate(activation)
                : null;
            var choices = card is null
                ? []
                : EffectEntryBattlefieldChoices(activation.Controller, card, triggerCandidate)
                    .Select(EffectEntryBattlefieldChoice).ToList();
            if (card is not null && step.IncludeSourceSlotAfterCost
                && ProspectiveEntrySlots(activation, step, activation.Controller).Count > 0)
                choices.Add(EffectEntryBattlefieldChoice(activation.Controller));
            choices = choices.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            foreach (var choice in choices)
            {
                var battlefield = ParseEffectEntryBattlefieldChoice(choice);
                if (battlefield is not null)
                    step.ChoiceLabels[choice] = $"{State.Players[battlefield.Value].Name}的战场";
            }
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "所选军团当前没有可合法登场的战场，效果未支付费用也未入栈");
                return;
            }
            if (choices.Count == 1)
            {
                activation.DeclaredTargets.Add(choices[0]);
                if (!string.IsNullOrWhiteSpace(step.DeclarationKey))
                    activation.DeclaredValues[step.DeclarationKey] = [choices[0]];
                activation.CurrentStep++;
                CreateActivationStepPrompt(activation);
                return;
            }
            promptKind = "option";
        }
        else if (step.Kind == "effect-entry-slot")
        {
            var battlefieldChoice = activation.DeclaredTargets.LastOrDefault(choice =>
                choice.StartsWith("battlefield:", StringComparison.OrdinalIgnoreCase));
            targetPlayerIndex = ParseEffectEntryBattlefieldChoice(battlefieldChoice);
            var choices = targetPlayerIndex is null
                ? []
                : step.IncludeSourceSlotAfterCost
                    ? ProspectiveEntrySlots(activation, step, targetPlayerIndex.Value).ToList()
                    : EmptySlots(State.Players[targetPlayerIndex.Value]).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "所选战场当前没有可合法登场的位置，效果未支付费用也未入栈");
                return;
            }
            promptKind = "slot";
        }
        else if (step.Kind == "prospective-entry-slot")
        {
            var battlefieldChoice = activation.DeclaredTargets.LastOrDefault(choice =>
                choice.StartsWith("battlefield:", StringComparison.OrdinalIgnoreCase));
            targetPlayerIndex = ParseEffectEntryBattlefieldChoice(battlefieldChoice)
                ?? step.TargetPlayerIndex
                ?? activation.Controller;
            var choices = ProspectiveEntrySlots(activation, step, targetPlayerIndex.Value);
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "费用结算后仍没有合法登场位置；费用未支付且效果未入栈");
                return;
            }
            promptKind = "slot";
        }
        else if (step.Kind == "declared-card")
        {
            var choices = activation.DeclaredTargets
                .Where(id => !id.StartsWith("mode:", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (step.ValidChoices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "此前声明的卡牌已失效，效果未支付费用也未入栈");
                return;
            }
            promptKind = "card";
        }
        else if (step.Kind == "enemy-unselected-required")
        {
            var choices = step.ValidChoices
                .Where(id => !id.StartsWith("mode:", StringComparison.OrdinalIgnoreCase)
                    && !activation.DeclaredTargets.Contains(id, StringComparer.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            step.ValidChoices.Clear();
            if (choices.Count == 0)
            {
                step.ValidChoices.Add("mode:none");
                step.ChoiceLabels["mode:none"] = "没有其他合法目标，继续结算";
                promptKind = "option";
            }
            else
            {
                step.ValidChoices.AddRange(choices);
                promptKind = "active-target";
            }
        }
        else if (step.Kind == "target-morale")
        {
            targetPlayerIndex = Enumerable.Range(0, State.Players.Length)
                .FirstOrDefault(index => step.ValidChoices.Any(choice =>
                    State.Players[index].Morale.Any(morale => morale.InstanceId == choice)), -1);
            if (targetPlayerIndex < 0) targetPlayerIndex = null;
        }
        else if (step.Kind == "composite-ordinary-payment")
        {
            var choices = HasPrideMasterSurchargeStep(activation)
                ? step.ValidChoices.ToList()
                : CompositeOrdinaryPaymentChoices(State.Players[activation.Controller]).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (choices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "没有可预声明的支付资源，效果未支付费用也未入栈");
                return;
            }
            promptKind = "resource-payment";
            targetPlayerIndex = activation.Controller;
        }
        else if (step.Kind == "mixed-board-payment")
        {
            // 费用阶段可同时选择场面资源与场上卡牌。此处只锁定选择，不改变权威状态；
            // 后续结算对象/位置全部确认后，CommitActiveAbility 才会一次性提交费用。
            // 因此任意后续步骤取消都天然完整返还，不会产生需要逆向补偿的离场/费用事件。
            promptKind = "active-target";
            promptDataChoiceMode = "mixed-board-payment";
            targetPlayerIndex = activation.Controller;
            var player = State.Players[activation.Controller];
            var resourceChoices = step.ValidChoices.Where(id =>
                player.Morale.Any(card => card.InstanceId == id && !card.Tapped)
                || SpendableFieldMoraleResources(player).Any(card => card.InstanceId == id)
                || TemporaryMoralePaymentChoices(player).Contains(id, StringComparer.OrdinalIgnoreCase)).ToArray();
            if (resourceChoices.Length == 1) promptLockedChoices = resourceChoices[0];
        }
        else if (step.Kind == "field-legion-cost")
        {
            var excluded = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, [])
                : [];
            var choices = step.ValidChoices.Where(id => !excluded.Contains(id,
                StringComparer.OrdinalIgnoreCase)).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (choices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "支付士气后可弃置的军团不足；全部费用未提交");
                return;
            }
            promptKind = "active-target";
            promptDataChoiceMode = "board-target";
            targetPlayerIndex = activation.Controller;
        }
        else if (step.Kind == "prospective-grave-card")
        {
            var player = State.Players[activation.Controller];
            var prospectiveIds = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, [])
                : [];
            var choices = player.Graveyard
                .Concat(prospectiveIds.Select(id => FindOnField(player, id, out _, out _)).OfType<L12CardInstance>())
                .Where(card => card.CardType == "legion" && card.CurrentTroops <= (step.CostThreshold ?? int.MaxValue)
                    && (step.SelectionConstraint is null
                        || L12StructuredCardRules.HasFaction(player, card, step.SelectionConstraint)))
                .Select(card => card.InstanceId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (choices.Count < step.MinChoose)
            {
                RejectPendingActivation(activation, "费用确认后没有合法的结算对象；本次发动取消且全部费用未提交");
                return;
            }
            promptKind = "grave-card";
        }
        else if (step.Kind == "grave-faction-count")
        {
            var selectedIds = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, []) : [];
            var player = State.Players[activation.Controller];
            var selectedCards = selectedIds.Select(id => player.Graveyard.FirstOrDefault(card => card.InstanceId == id))
                .OfType<L12CardInstance>().ToArray();
            var progressKey = $"{step.DeclarationKey}:grave-count-progress";
            var progress = activation.DeclaredValues.GetValueOrDefault(progressKey, []);
            if (selectedCards.Length != selectedIds.Count
                || !L12StructuredCardRules.TryBuildNextGraveRepresentationPrompt(player, selectedCards, progress,
                    step.FactionConstraint ?? string.Empty, step.RepresentedCount ?? 0,
                    step.RepresentedCount ?? 0, step.LegionCardsOnly,
                    out graveRepresentationCard, out var choices, out var representation,
                    out graveRepresentationOrdinal, out graveRepresentationCount))
            {
                RejectPendingActivation(activation, IsGraveEffectDeclaration(step.DeclarationKey)
                    ? "所选墓地卡牌无法按玩家指定张数满足返回效果；卡牌未支付费用也未入栈"
                    : "所选墓地卡牌无法按玩家指定张数满足发动费用；费用未支付也未入栈");
                return;
            }
            if (graveRepresentationCard is null)
            {
                if (!string.IsNullOrWhiteSpace(step.DeclarationKey))
                    activation.DeclaredValues[step.DeclarationKey] = representation is null ? [] : [representation];
                if (representation is not null
                    && !activation.DeclaredTargets.Contains(representation, StringComparer.OrdinalIgnoreCase))
                    activation.DeclaredTargets.Add(representation);
                activation.DeclaredValues.Remove(progressKey);
                activation.CurrentStep++;
                CreateActivationStepPrompt(activation);
                return;
            }
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices.Keys);
            step.ChoiceLabels.Clear();
            foreach (var pair in choices) step.ChoiceLabels[pair.Key] = pair.Value;
            promptText = $"{GraveSelectionHeading(step.DeclarationKey)}：第{graveRepresentationOrdinal}/{graveRepresentationCount}张" +
                $"〈{graveRepresentationCard.Name}〉本次视为几张{(step.LegionCardsOnly ? "军团" : "卡牌")}";
            promptKind = "option";
        }
        else if (step.Kind == "composite-desert-hand")
        {
            var player = State.Players[activation.Controller];
            var repeatCountText = activation.DeclaredValues.GetValueOrDefault("desertRepeatCount", [])
                .SingleOrDefault();
            var discardCount = repeatCountText?.Split(':') is ["count", var countValue]
                && int.TryParse(countValue, out var parsedCount)
                    ? parsedCount
                    : activation.DeclaredValues.GetValueOrDefault("discardTargets", [])
                        .Count(id => !id.StartsWith("mode:", StringComparison.OrdinalIgnoreCase));
            var choices = player.Hand.Where(card => IsDesertHandSummonCandidate(player, card, discardCount,
                    activation.SourceInstanceId) && CanSummonLegionFromHand(player, card))
                .Select(card => card.InstanceId).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (choices.Count == 0)
            {
                RejectPendingActivation(activation, "手牌中没有天灾等级等于弃置数量的【太阳城】军团，效果未支付费用也未入栈");
                return;
            }
            promptKind = "hand-card";
        }
        else if (step.Kind == "public-palace-enemy")
        {
            var player = State.Players[activation.Controller];
            var referenceId = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, []).SingleOrDefault()
                : null;
            var minimumCost = referenceId == "mode:none" ? 0
                : player.Graveyard.FirstOrDefault(card => card.InstanceId == referenceId)?.CurrentCost ?? int.MaxValue;
            var choices = PublicLegions(State.Players[OpposingLeader(activation.Controller)])
                .Where(card => card.HasPrintedCost && card.CurrentCost >= minimumCost && player.Morale.Count >= card.CurrentCost)
                .Select(card => card.InstanceId).ToList();
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            if (choices.Count == 0)
            {
                RejectPendingActivation(activation, "没有可覆盖已声明登场军团费用的合法敌方目标，效果未支付费用也未入栈");
                return;
            }
            promptKind = "active-target";
        }
        else if (step.Kind == "public-enemy-after-cost-debuff")
        {
            var threshold = step.CostThreshold ?? 0;
            var choices = PublicLegions(State.Players[OpposingLeader(activation.Controller)])
                .Where(card => L12StructuredCardRules.ProjectedCurrentCostAtMost(card, -1, threshold)
                    && !activation.DeclaredTargets.Contains(card.InstanceId, StringComparer.OrdinalIgnoreCase))
                .Select(card => card.InstanceId).ToList();
            choices.Insert(0, "mode:none");
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            step.ChoiceLabels["mode:none"] = "不选择击杀目标";
            promptKind = "active-target";
        }
        else if (step.Kind == "public-enemy-after-declared-cost-debuff")
        {
            var debuffTarget = step.ReferenceDeclarationKey is { } referenceKey
                ? activation.DeclaredValues.GetValueOrDefault(referenceKey, []).SingleOrDefault()
                : null;
            var choices = PublicLegions(State.Players[OpposingLeader(activation.Controller)])
                .Where(card => L12StructuredCardRules.ProjectedCurrentCostAtMost(card,
                    card.InstanceId == debuffTarget ? -1 : 0, 0))
                .Select(card => card.InstanceId).ToList();
            if (choices.Count == 0) choices.Add("mode:none");
            step.ValidChoices.Clear();
            step.ValidChoices.AddRange(choices);
            step.ChoiceLabels["mode:none"] = "没有费用为0的合法军团，继续结算";
            promptKind = "active-target";
        }
        // Dynamic declarations can lose candidates after the initial sequence validation.
        // Never emit a required selection whose maximum is below its minimum.
        if (step.ValidChoices.Distinct(StringComparer.OrdinalIgnoreCase).Count() < step.MinChoose)
        {
            RejectPendingActivation(activation, "当前效果没有足够的合法对象，跳过无法执行的声明");
            return;
        }
        var promptData = new Dictionary<string, string>(step.ChoiceLabels, StringComparer.OrdinalIgnoreCase)
        {
            ["activationId"] = activation.ActivationId,
            ["activationStep"] = activation.CurrentStep.ToString(),
        };
        if (activation.Ability == "divinityPower" && step.DeclarationKey?.StartsWith("damageTarget", StringComparison.Ordinal) == true
            && !step.ValidChoices.Contains("mode:none"))
        {
            var portions = activation.SelectionSteps.Select(s => s.DeclarationKey).OfType<string>()
                .Where(key => key.StartsWith("damageTarget", StringComparison.Ordinal)).ToArray();
            promptData["damagePerPortion"] = DistributedDamageUnit.ToString();
            promptData["portions"] = portions.Length.ToString();
            promptData["allocations"] = string.Join('|', portions.TakeWhile(key => key != step.DeclarationKey)
                .SelectMany(key => activation.DeclaredValues.GetValueOrDefault(key, [])));
        }
        if (step.DisplayChoices.Count > 0)
            promptData["displayChoiceIds"] = string.Join('|', step.DisplayChoices);
        foreach (var pair in step.DisabledChoiceReasons)
            promptData[$"disabledChoice:{pair.Key}"] = pair.Value;
        if (!string.IsNullOrWhiteSpace(step.UiPattern)) promptData["uiPattern"] = step.UiPattern;
        if (!string.IsNullOrWhiteSpace(step.EffectText)) promptData["effectText"] = step.EffectText;
        if (!string.IsNullOrWhiteSpace(promptDataChoiceMode))
            promptData["choiceMode"] = promptDataChoiceMode;
        if (!string.IsNullOrWhiteSpace(promptLockedChoices))
            promptData["lockedChoices"] = promptLockedChoices;
        if (step.Kind == "controller-private-card")
        {
            promptKind = "card";
            var controller = State.Players[activation.Controller];
            foreach (var card in controller.Hand.Concat(controller.Library)
                .Where(card => step.ValidChoices.Contains(card.InstanceId, StringComparer.OrdinalIgnoreCase)))
                AddPromptCardData(promptData, card);
        }
        var addCancellationChoice = ShouldAddActivationCancellationChoice(step);
        if (step.CancellationPolicy == L12ActivationCancellationPolicy.SeparateChoice)
            promptData["skip"] = "取消整次发动";
        if (!string.IsNullOrWhiteSpace(step.SelectionConstraint))
            promptData["selectionConstraint"] = step.SelectionConstraint;
        if (!string.IsNullOrWhiteSpace(step.FactionConstraint))
            promptData["factionConstraint"] = step.FactionConstraint;
        if (step.RepresentedCount is { } representedCount)
            promptData["representedCount"] = representedCount.ToString();
        if (step.LegionCardsOnly) promptData["legionCardsOnly"] = "true";
        if (graveRepresentationCard is not null)
        {
            promptData["graveRepresentationEntityId"] = graveRepresentationCard.InstanceId;
            promptData["graveRepresentationOrdinal"] = graveRepresentationOrdinal.ToString();
            promptData["graveRepresentationCount"] = graveRepresentationCount.ToString();
            promptData["previewCardId"] = graveRepresentationCard.InstanceId;
            promptData["previewPresentation"] = "information-card";
            AddPromptCardData(promptData, graveRepresentationCard);
        }
        if (activation.Ability == "public-trigger-declaration")
        {
            var triggerSource = FindPromptCard(activation.Controller, activation.SourceInstanceId)
                ?? CreatePlayerCard(activation.SourceCardId, activation.SourceInstanceId, activation.Controller);
            var triggerCandidate = activation.TriggerCandidateId is null ? null
                : State.PendingTriggerStackCandidates.FirstOrDefault(candidate => candidate.CandidateId == activation.TriggerCandidateId);
            if (step.Kind == "option")
            {
                promptData["uiPattern"] = "effect-decision";
                promptData["sourceName"] = triggerCandidate?.SourceName ?? triggerSource.Name;
                var triggerEffectText = triggerCandidate?.Data.GetValueOrDefault("triggerEffectText");
                promptData["effectText"] = string.IsNullOrWhiteSpace(triggerEffectText)
                    ? triggerCandidate?.Text ?? step.Text
                    : triggerEffectText;
                if (triggerCandidate is not null && step.ValidChoices.Contains("mode:use")
                    && StarterTargetedPlan(triggerCandidate.SourceCardId, triggerCandidate.Trigger) == "zhaoyun-kill-piercing"
                    && HasEffectiveFrontTaunt(State.Players[OpposingLeader(activation.Controller)]))
                    promptData["effectText"] += "\n对方前排有挑衅。若结算时仍有挑衅，贯穿无法进攻主宰，已返还的1张士气不会退回。";
                promptData["mode:use"] = "发动";
                promptData["mode:none"] = "不发动";
            }
            var referencedCardId = step.PreviewPresentation == "handled-card"
                && step.ReferenceDeclarationKey is { } previewReferenceKey
                    ? activation.DeclaredValues.GetValueOrDefault(previewReferenceKey, []).FirstOrDefault()
                    : null;
            var previewCard = referencedCardId is null
                || referencedCardId.StartsWith("mode:", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : FindPromptCard(activation.Controller, referencedCardId);
            if (previewCard is not null)
            {
                promptData["previewCardId"] = previewCard.InstanceId;
                promptData["previewPresentation"] = step.PreviewPresentation!;
                AddPromptCardData(promptData, previewCard);
            }
        }
        if (activation.Ability == CompositeSegmentDeclarationAbility)
        {
            var segmentSource = FindPromptCard(activation.Controller, activation.SourceInstanceId)
                ?? CreatePlayerCard(activation.SourceCardId, activation.SourceInstanceId, activation.Controller);
            promptData["sourceInstanceId"] = segmentSource.InstanceId;
            promptData["sourceCardId"] = segmentSource.CardId;
            promptData["sourceName"] = segmentSource.Name;
            promptData["effectText"] = step.Text;
            AddPromptCardData(promptData, segmentSource);
            if (step.Kind == "option") promptData["uiPattern"] = "effect-decision";
        }
        if (targetPlayerIndex is not null) promptData["targetPlayerIndex"] = targetPlayerIndex.Value.ToString();
        if (step.Kind == "opponent-hand-anonymous")
        {
            var hiddenCards = State.Players.Where(p => !SameSide(p.PlayerIndex, activation.Controller)).SelectMany(p => p.Hand)
                .Where(card => step.ValidChoices.Contains(card.InstanceId, StringComparer.OrdinalIgnoreCase))
                .ToArray();
            if (hiddenCards.Length < step.MinChoose)
            {
                RejectPendingActivation(activation, "对方手牌已失效，响应未揭示且未进入堆叠");
                return;
            }
            var anonymousPrompt = CreateAnonymousHandChoicePrompt(activation.Controller, hiddenCards,
                "opponent-hand-card", step.Text, step.MinChoose, step.MaxChoose,
                "pending-activation", data: promptData);
            if (addCancellationChoice)
            {
                anonymousPrompt.ValidChoices.Add("skip");
                var cancellationLabel = step.CancellationPolicy == L12ActivationCancellationPolicy.SeparateChoice
                    ? "取消整次发动" : "不发动";
                anonymousPrompt.Data["skip"] = cancellationLabel;
                anonymousPrompt.ChoiceLabels["skip"] = cancellationLabel;
            }
            return;
        }
        var promptChoices = (addCancellationChoice ? step.ValidChoices.Append("skip") : step.ValidChoices)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        AddActivationStepPlayerInformation(activation, step, promptData, promptChoices,
            addCancellationChoice);
        CreatePrompt(activation.Controller, promptKind, promptText, promptChoices, step.MinChoose,
            Math.Min(step.MaxChoose, step.ValidChoices.Count),
            "pending-activation", isPrivate: true,
            data: promptData);
    }

    private void AddActivationStepPlayerInformation(L12PendingActivation activation,
        L12ActivationSelectionStep step, Dictionary<string, string> promptData,
        IReadOnlyCollection<string> validChoices, bool hasCancellationChoice)
    {
        // A response or card play has its own presentation contract. This shared
        // narrative only describes the still-pending active/trigger declaration.
        if (activation.ResponseTargetStackItemId is not null
            || activation.PlayCardInstanceId is not null
            || activation.CommittedParentStackItemId is not null
            || activation.Ability == CompositeSegmentDeclarationAbility
            || activation.Ability == FixedGraveReturnResolutionAbility
            || activation.Ability is "composite-repeated-effect" or "repeated-tactic-effect"
                or "composite-committed-play")
            return;

        var sourceName = promptData.GetValueOrDefault("sourceName");
        if (string.IsNullOrWhiteSpace(sourceName))
            sourceName = (FindPromptCard(activation.Controller, activation.SourceInstanceId)
                ?? CreatePlayerCard(activation.SourceCardId, activation.SourceInstanceId, activation.Controller)).Name;
        var currentCost = step.IsCostSelection
            || step.Kind is "resource-payment" or "composite-ordinary-payment";
        var earlierCost = Enumerable.Range(0, activation.CurrentStep).Reverse()
            .Where(index => activation.SelectionSteps[index].IsCostSelection
                || activation.SelectionSteps[index].Kind is "resource-payment" or "composite-ordinary-payment")
            .Where(index => WasPriorActivationStepSelected(activation, index))
            .Select(index => activation.SelectionSteps[index])
            .FirstOrDefault();
        var pendingCost = currentCost ? step : earlierCost;
        var range = step.MinChoose == step.MaxChoose
            ? $"{step.MinChoose}项"
            : $"{step.MinChoose}至{step.MaxChoose}项";
        var candidateKind = currentCost ? "费用选项"
            : step.IsResponsePresentationTarget ? "合法对象" : "当前合法候选";
        var instruction = step.Kind == "option"
            ? "请选择一种处理方式。"
            : $"请从{candidateKind}中选择{range}并确认。";
        var consequences = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (hasCancellationChoice)
            consequences["skip"] = "不发动当前效果。";
        WithPromptNarrative(promptData, new(sourceName,
            promptData.GetValueOrDefault("effectText") ?? step.Text,
            instruction,
            currentCost ? L12PromptWaitingAction.CostPayment
                : step.Kind == "option" ? L12PromptWaitingAction.EffectDecision
                : L12PromptWaitingAction.TargetSelection,
            consequences,
            pendingCost is null ? null : "pending",
            pendingCost is null ? null : pendingCost.Text));
    }

    // Presentation only: CurrentStep also advances past skipped steps. Do not describe
    // a skipped cost as pending just because its index precedes the current prompt.
    private static bool WasPriorActivationStepSelected(L12PendingActivation activation, int index)
    {
        if (index >= activation.CurrentStep) return false;
        var step = activation.SelectionSteps[index];
        if (step.RequiredDeclaredChoice is { } required
            && !activation.DeclaredTargets.Contains(required, StringComparer.OrdinalIgnoreCase))
            return false;
        if (step.SkipWhenReferenceIsNone
            && step.ReferenceDeclarationKey is { } referenceKey
            && activation.DeclaredValues.GetValueOrDefault(referenceKey, [])
                .SingleOrDefault()?.Equals("mode:none", StringComparison.OrdinalIgnoreCase) == true)
            return false;
        if (step.MinimumReferenceCount > 0
            && step.ReferenceDeclarationKey is { } countedReference
            && activation.DeclaredValues.GetValueOrDefault(countedReference, []).Count < step.MinimumReferenceCount)
            return false;
        if (step.MinimumReferenceNumericValue > 0
            && step.ReferenceDeclarationKey is { } numericReference
            && !DeclaredNumericValueAtLeast(activation, numericReference,
                step.ReferenceNumericChoicePrefix, step.MinimumReferenceNumericValue))
            return false;
        if (step.SkipWhenPreviousStepEmpty)
        {
            if (index == 0) return false;
            var previous = activation.SelectionSteps[index - 1];
            if (previous.DeclarationKey is not { } previousKey
                || !activation.DeclaredValues.TryGetValue(previousKey, out var previousChoices)
                || previousChoices.Count == 0
                || !WasPriorActivationStepSelected(activation, index - 1))
                return false;
        }
        if (step.DeclarationKey is { } key)
            return activation.DeclaredValues.TryGetValue(key, out var selected) && selected.Count > 0;
        // A keyless conditional step has no per-step receipt in the existing state.
        // Suppress its payment claim rather than infer execution from a card or label.
        return step.MinChoose > 0 && step.RequiredDeclaredChoice is null
            && !step.SkipWhenReferenceIsNone && step.MinimumReferenceCount == 0
            && step.MinimumReferenceNumericValue == 0 && !step.SkipWhenPreviousStepEmpty;
    }

    private static bool? ModeNoneContinuation(L12PendingActivation activation,
        L12ActivationSelectionStep current)
    {
        var uncertain = false;
        foreach (var next in activation.SelectionSteps.Skip(activation.CurrentStep + 1))
        {
            if (next.RequiredDeclaredChoice is { } required
                && !required.Equals("mode:none", StringComparison.OrdinalIgnoreCase)
                && !activation.DeclaredTargets.Contains(required, StringComparer.OrdinalIgnoreCase))
                continue;
            if (next.SkipWhenReferenceIsNone
                && next.ReferenceDeclarationKey == current.DeclarationKey)
                continue;
            if (next.MinimumReferenceCount > 0 || next.MinimumReferenceNumericValue > 0
                || next.SkipWhenPreviousStepEmpty || next.SkipWhenReferenceIsNone)
            {
                uncertain = true;
                continue;
            }
            return true;
        }
        return uncertain ? null : false;
    }

    private static bool ShouldAddActivationCancellationChoice(L12ActivationSelectionStep step)
        => step.CancellationPolicy switch
        {
            L12ActivationCancellationPolicy.NotAllowed => false,
            L12ActivationCancellationPolicy.SeparateChoice => true,
            _ => !step.ValidChoices.Any(choice => choice.Equals("mode:none", StringComparison.OrdinalIgnoreCase)
                || choice.Equals("no", StringComparison.OrdinalIgnoreCase)
                || choice.Equals("skip", StringComparison.OrdinalIgnoreCase)),
        };

    private static bool MayAutoSelectDeclaration(L12ActivationSelectionStep step)
        => step.ValidChoices.Count == 0 // No object to select: preserve the empty-effect skip.
            || step.IsCostSelection
            || step.Kind is "resource-payment" or "composite-ordinary-payment" or "cost-marker"
            || step.Kind == "option" && step.ValidChoices.All(choice => choice.StartsWith("mode:", StringComparison.Ordinal));

    private IReadOnlyList<string>? DeterministicCostSelection(
        L12PendingActivation activation, L12ActivationSelectionStep step)
    {
        if (step.ValidChoices.Count == 0 || step.MinChoose <= 0
            || step.MinChoose != step.MaxChoose) return null;
        // Auto-pay only the shared resource-payment controls. Other colon costs may be
        // the player's last opportunity to cancel an active effect, or may carry ordering
        // semantics even when only one card is currently legal. Those flows opt in with
        // AutoSelectWhenExact after their own activation confirmation instead.
        if (step.Kind is not ("resource-payment" or "composite-ordinary-payment")) return null;
        if (step.ValidChoices.Count == step.MinChoose) return step.ValidChoices;
        if (!step.AutoSelectEquivalentOrdinaryMorale) return null;
        // When two steps reserve from the same resource pool (for example a master
        // effect plus Pride), the earlier choice determines what remains legal for
        // the later payment. Preserve that cross-step decision for the player.
        if (HasPrideMasterSurchargeStep(activation)
            && activation.SelectionSteps.Count(IsOrdinaryPaymentSelectionStep) > 1)
            return null;

        var player = State.Players[activation.Controller];
        var semantics = step.ValidChoices.Select(choice => OrdinaryPaymentSemanticKey(player, choice)).ToArray();
        if (semantics.Any(string.IsNullOrWhiteSpace)
            || semantics.Distinct(StringComparer.Ordinal).Take(2).Count() != 1) return null;
        return step.ValidChoices.Take(step.MinChoose).ToArray();
    }

    private static bool IsOnlyNegativeOptionalChoice(L12ActivationSelectionStep step)
        => step.MinChoose == 1
            && step.MaxChoose == 1
            && step.ValidChoices.Count == 1
            && step.ValidChoices[0] is var choice
            && (choice.Equals("mode:none", StringComparison.OrdinalIgnoreCase)
                || choice.Equals("no", StringComparison.OrdinalIgnoreCase)
                || choice.Equals("skip", StringComparison.OrdinalIgnoreCase));

    private IEnumerable<string> AdjacentEmptySlots(L12PlayerState player, int row, int slot)
        => new[] { (row - 1, slot), (row + 1, slot), (row, slot - 1), (row, slot + 1) }
            .Where(position => position.Item1 is >= 0 and < 2 && position.Item2 is >= 0 and < 3
                && !(L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId) && position.Item1 == 1)
                && player.Field[position.Item1][position.Item2] is null)
            .Select(position => $"{position.Item1}:{position.Item2}");

    private static bool DeclaredNumericValueAtLeast(L12PendingActivation activation, string referenceKey,
        string? prefix, int minimum)
    {
        var choice = activation.DeclaredValues.GetValueOrDefault(referenceKey, []).SingleOrDefault();
        if (choice is null || prefix is null || !choice.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;
        return int.TryParse(choice[prefix.Length..], out var value) && value >= minimum;
    }

    private void ResolvePendingActivation(L12Prompt prompt, List<string> chosen, L12PendingActivation activation)
    {
        if (chosen.Count == 1 && chosen[0] == "skip")
        {
            State.PendingActivations.Remove(activation);
            var cancelledFreeMasterActivation = ClearFreeMasterActivation(activation);
            if (activation.Ability == EffectGeneratedFreePlayAbility)
            {
                AbortEffectGeneratedFreePlay(activation, "已取消效果生成的打出声明；卡牌保留在原区域");
                return;
            }
            if (activation.Ability == CompositeSegmentDeclarationAbility)
            {
                AbortCompositeSegmentDeclaration(activation, "由玩家在目标步骤拒绝", "declined");
                return;
            }
            var hadReservedCost = activation.SelectionSteps.Take(activation.CurrentStep)
                .Any(step => step.Kind is "mixed-board-payment" or "resource-payment" or "composite-ordinary-payment"
                    || step.DeclarationKey?.Contains("cost", StringComparison.OrdinalIgnoreCase) == true);
            var declinedMoraleEnter = State.PendingTriggerStackCandidates.FirstOrDefault(candidate =>
                candidate.CandidateId == activation.TriggerCandidateId
                && candidate.Trigger == "enter" && (candidate.SourceCardId is
                    "S02-0513" or "S02-0518" or "S02-0520"));
            if (declinedMoraleEnter is not null)
                AddEvent("effect-declined", prompt.PlayerIndex,
                    $"〈{declinedMoraleEnter.SourceName}〉选择不发动翻转士气效果");
            else
                AddEvent(IsPrivateTriggerActivation(activation) ? "private-trigger-ability-cancelled" : "ability-cancelled", prompt.PlayerIndex, hadReservedCost
                    ? "已取消结算选择，锁定的费用已全部释放，未产生费用、离场、次数或触发事件"
                    : "已取消发动，未支付费用且未进入堆叠");
            if (cancelledFreeMasterActivation)
            {
                ResumeAfterPostResolutionGeneratedInteraction();
                return;
            }
            if (activation.Ability == "composite-committed-play")
            {
                AbortCommittedCompositeEffectDeclaration(activation, "已打出的复合战术取消声明，卡牌结算至墓地");
                return;
            }
            if (activation.Ability is "composite-repeated-effect" or "repeated-tactic-effect")
            {
                ResumeAfterPostResolutionGeneratedInteraction();
                return;
            }
            if (activation.TriggerCandidateId is not null)
            {
                var candidate = State.PendingTriggerStackCandidates.FirstOrDefault(item =>
                    item.CandidateId == activation.TriggerCandidateId);
                if (candidate is not null) CleanupPublicTriggerReservation(candidate);
                State.PendingTriggerStackCandidates.RemoveAll(candidate => candidate.CandidateId == activation.TriggerCandidateId);
                AdvanceTriggerBatches();
            }
            if (activation.ResponseTargetStackItemId is not null) ResumeResponseAfterCancelledDeclaration(activation);
            return;
        }
        var step = activation.SelectionSteps[activation.CurrentStep];
        if (step.Kind == "opponent-hand-anonymous")
            chosen = chosen.Select(choice => ResolveHiddenPromptChoice(prompt, choice)).ToList();
        if (chosen.Count < step.MinChoose || chosen.Count > step.MaxChoose
            || chosen.Any(id => !step.ValidChoices.Contains(id, StringComparer.OrdinalIgnoreCase)))
        {
            RejectPendingActivation(activation, "目标声明已失效，效果未支付费用也未入栈");
            return;
        }
        if (step.Kind == "grave-faction-count")
        {
            var progressKey = $"{step.DeclarationKey}:grave-count-progress";
            var progress = activation.DeclaredValues.GetValueOrDefault(progressKey, []).ToList();
            progress.Add(chosen.Single());
            activation.DeclaredValues[progressKey] = progress;
            CreateActivationStepPrompt(activation);
            return;
        }
        activation.DeclaredTargets.AddRange(chosen);
        CaptureResponsePresentationTargets(activation, step, chosen);
        if (!string.IsNullOrWhiteSpace(step.DeclarationKey))
            activation.DeclaredValues[step.DeclarationKey] = chosen.ToList();
        activation.CurrentStep++;
        while (activation.CurrentStep < activation.SelectionSteps.Count
            && activation.SelectionSteps[activation.CurrentStep].SkipWhenPreviousStepEmpty
            && chosen.Count == 0)
        {
            activation.CurrentStep++;
        }
        if (activation.CurrentStep < activation.SelectionSteps.Count)
        {
            CreateActivationStepPrompt(activation);
            return;
        }
        CompleteResolvedPendingActivation(activation);
    }

    private void CompleteResolvedPendingActivation(L12PendingActivation activation)
    {
        State.PendingActivations.Remove(activation);

        if (activation.Ability == FixedGraveReturnResolutionAbility)
        {
            CompleteFixedGraveReturnResolution(activation);
            return;
        }

        if (activation.TriggerCandidateId is not null)
        {
            CompleteTriggerDeclaration(activation);
            return;
        }

        if (activation.Ability == CompositeSegmentDeclarationAbility)
        {
            CompleteCompositeSegmentDeclaration(activation);
            return;
        }

        if (activation.PlayCardInstanceId is not null)
        {
            if (activation.Ability == EffectGeneratedFreePlayAbility)
            {
                CompleteEffectGeneratedFreePlay(activation);
                return;
            }
            if (activation.Ability == "composite-committed-play")
            {
                CompleteCommittedCompositeEffectDeclaration(activation);
                return;
            }
            if (activation.Ability == "composite-repeated-effect")
            {
                CompleteRepeatedCompositeEffectDeclaration(activation);
                return;
            }
            if (activation.Ability == "repeated-tactic-effect")
            {
                CompleteRepeatedSimpleTacticEffect(activation);
                return;
            }
            if (activation.Ability == "composite-play")
            {
                CompleteCompositeHandPlayDeclaration(activation);
                return;
            }
            var declaredTarget = activation.DeclaredTargets.SingleOrDefault();
            var card = State.Players[activation.Controller].Hand.FirstOrDefault(candidate =>
                candidate.InstanceId == activation.PlayCardInstanceId);
            if (card is null || DeclaredEnemyTarget(activation.Controller, declaredTarget) is null)
            {
                AddEvent("ability-rejected", activation.Controller, "手牌来源或目标已不合法，未支付费用也未入栈");
                return;
            }
            var handPlayResult = CommitWithResponsePresentation(activation,
                () => PlayCard(activation.Controller, new L12Command("playCard", card.InstanceId,
                    Target: new L12AttackTarget("legion", declaredTarget))));
            if (!handPlayResult.Accepted) AddEvent("ability-rejected", activation.Controller, handPlayResult.Error ?? "手牌打出失败");
            return;
        }

        if (activation.ResponseTargetStackItemId is not null)
        {
            if (activation.Ability == "public-response-declaration")
            {
                CompletePublicResponseDeclaration(activation);
                return;
            }
            var responsePlayer = State.Players[activation.Controller];
            var response = FindOnField(responsePlayer, activation.SourceInstanceId, out _, out _);
            var declaredTarget = activation.DeclaredTargets.SingleOrDefault();
            var responseTarget = State.EffectStack.FirstOrDefault(item => item.StackItemId == activation.ResponseTargetStackItemId);
            if (response is null || !L12StructuredCardRules.RequiresOwnLegionResponseTarget(response.CardId)
                || responseTarget is null || !LegalResponseSources(activation.Controller, responseTarget).Contains(response.InstanceId)
                || !PublicLegions(responsePlayer).Any(card => card.InstanceId == declaredTarget))
            {
                AddEvent("ability-rejected", activation.Controller, "响应来源或目标已不合法，未支付费用也未入栈");
                ResumeResponseAfterCancelledDeclaration(activation);
                return;
            }
            var responseData = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            SetResponsePresentationTargets(responseData, activation.ResponsePresentationTargetIds);
            CommitS1ReactionResponse(activation.Controller, response, activation.ResponseTargetStackItemId,
                declaredTarget, responseData);
            return;
        }

        if (activation.Ability == "starter-disaster-attack")
        {
            CompleteStarterDisasterAttackDiscard(activation);
            return;
        }

        var player = State.Players[activation.Controller];
        var source = City(player.PlayerIndex, activation.SourceInstanceId)
            ?? FindOnField(player, activation.SourceInstanceId, out _, out _)
            ?? (player.Relic?.InstanceId == activation.SourceInstanceId ? player.Relic : null)
            ?? player.ExtraRelics.FirstOrDefault(card => card.InstanceId == activation.SourceInstanceId)
            ?? player.SpecialZones.Trials.FirstOrDefault(card => card.InstanceId == activation.SourceInstanceId)
            ?? player.Graveyard.FirstOrDefault(card => card.InstanceId == activation.SourceInstanceId
                && IsLegalGraveyardActiveAbilitySource(player, card, activation.Ability))
            ?? (activation.SourceCardId == player.MasterId ? CreateActiveMasterSource(player, activation.SourceInstanceId) : null)
            ?? (activation.SourceInstanceId == $"faction-{activation.Controller}" ? CreateCard(activation.SourceCardId, activation.SourceInstanceId) : null);
        if (source is null || activation.DeclaredTargets.Any(id => !IsDeclaredChoiceStillLegal(activation.Controller, id, activation)))
        {
            var cancelledFreeMasterActivation = ClearFreeMasterActivation(activation);
            AddEvent("ability-rejected", activation.Controller, "来源或目标已不合法，效果未支付费用也未入栈");
            if (cancelledFreeMasterActivation) ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        IReadOnlyCollection<string>? selectedResourceIds = null;
        if (activation.Ability == "horusRevive")
        {
            selectedResourceIds = activation.DeclaredValues.GetValueOrDefault("moraleCost", [])
                .Where(id => TemporaryMoralePaymentChoices(player).Contains(id, StringComparer.OrdinalIgnoreCase)
                    || player.Morale.Any(card => card.InstanceId == id)
                    || SpendableFieldMoraleResources(player).Any(card => card.InstanceId == id))
                .ToArray();
        }
        var committingFreeMasterActivation = MatchesPendingFreeMasterActivation(
            activation.Controller, source, activation.Ability);
        var result = CommitWithResponsePresentation(activation,
            () => CommitActiveAbility(activation.Controller, source, activation.Ability,
                activation.DeclaredTargets.Count == 0 ? null : string.Join('|', activation.DeclaredTargets),
                selectedResourceIds: selectedResourceIds));
        if (!result.Accepted)
        {
            AddEvent("ability-rejected", activation.Controller, result.Error ?? "主动效果发动失败");
            if (committingFreeMasterActivation) ResumeAfterPostResolutionGeneratedInteraction();
        }
    }

    private void RejectPendingActivation(L12PendingActivation activation, string reason, bool emitEvent = true)
    {
        State.PendingActivations.Remove(activation);
        if (activation.Ability == FixedGraveReturnResolutionAbility)
        {
            if (emitEvent) AddEvent("effect-cancelled", activation.Controller, reason);
            CompleteFixedGraveReturnResolution(activation, cancelled: true);
            return;
        }
        var cancelledFreeMasterActivation = ClearFreeMasterActivation(activation);
        if (activation.Ability == EffectGeneratedFreePlayAbility)
        {
            AbortEffectGeneratedFreePlay(activation, reason);
            return;
        }
        if (activation.Ability == CompositeSegmentDeclarationAbility)
        {
            AbortCompositeSegmentDeclaration(activation, $"因声明失效而取消：{reason}");
            return;
        }
        if (activation.Ability == "composite-committed-play")
        {
            AbortCommittedCompositeEffectDeclaration(activation, reason);
            return;
        }
        if (activation.Ability is "composite-repeated-effect" or "repeated-tactic-effect")
        {
            if (emitEvent) AddEvent("effect-cancelled", activation.Controller, reason);
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        if (emitEvent) AddEvent(IsPrivateTriggerActivation(activation)
            ? "private-trigger-ability-rejected" : "ability-rejected", activation.Controller, reason);
        if (cancelledFreeMasterActivation)
        {
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        if (activation.ResponseTargetStackItemId is not null)
        {
            ResumeResponseAfterCancelledDeclaration(activation);
            return;
        }
        if (activation.TriggerCandidateId is null) return;
        var triggerCandidate = State.PendingTriggerStackCandidates.FirstOrDefault(candidate =>
            candidate.CandidateId == activation.TriggerCandidateId);
        if (triggerCandidate is not null) CleanupPublicTriggerReservation(triggerCandidate);
        State.PendingTriggerStackCandidates.RemoveAll(candidate => candidate.CandidateId == activation.TriggerCandidateId);
        AdvanceTriggerBatches();
    }

    private void ResumeResponseAfterCancelledDeclaration(L12PendingActivation activation)
    {
        if (State.EffectStack.All(item => item.StackItemId != activation.ResponseTargetStackItemId))
        {
            State.ResponseWindow = null;
            if (State.EffectStack.Count == 0)
                AdvanceCombatTimelineIfIdle();
            else if (!State.IsResolvingStack)
                BeginResponseWindow(State.EffectStack[^1]);
            return;
        }
        State.ResponseWindow = ReopenResponseWindow(activation.Controller);
        OfferResponse();
    }

    private L12CardInstance CreateActiveMasterSource(L12PlayerState player, string instanceId)
    {
        var source = CreateCard(player.MasterId, instanceId);
        source.Tapped = player.MasterTapped;
        return source;
    }

    private bool ClearFreeMasterActivation(L12PendingActivation activation)
    {
        if (State.FreeMasterActivation is { } free
            && free.Controller == activation.Controller
            && free.Ability.Equals(activation.Ability, StringComparison.OrdinalIgnoreCase))
        {
            State.FreeMasterActivation = null;
            return true;
        }
        return false;
    }

    private bool IsDeclaredChoiceStillLegal(int controller, string choice, L12PendingActivation? activation = null)
    {
        if (choice is "yes" or "no" or "skip" or "top" or "bottom") return true;
        if (choice.StartsWith("mode:", StringComparison.OrdinalIgnoreCase)) return true;
        // 选项协议值属于产生它的声明步骤，不应依赖固定前缀白名单。否则新增的
        // pay:/buff: 等稳定值虽然已由权威 Prompt 选中，最终提交仍会被当成卡牌实例查找并误拒绝。
        if (activation?.SelectionSteps.Any(step => step.Kind == "option"
                && step.ValidChoices.Contains(choice, StringComparer.OrdinalIgnoreCase)
                && (string.IsNullOrWhiteSpace(step.DeclarationKey)
                    || activation.DeclaredValues.GetValueOrDefault(step.DeclarationKey, [])
                        .Contains(choice, StringComparer.OrdinalIgnoreCase))) == true)
            return true;
        if (choice.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase)) return true;
        if (choice.StartsWith("rune:", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(choice.AsSpan("rune:".Length), out var runeIndex))
            return runeIndex >= 1 && runeIndex <= State.Players[controller].SpecialZones.Runes;
        if (choice.StartsWith("battlefield:", StringComparison.OrdinalIgnoreCase))
        {
            var entryStep = activation?.SelectionSteps.FirstOrDefault(step => step.Kind == "effect-entry-battlefield"
                && step.DeclarationKey is not null
                && activation.DeclaredValues.GetValueOrDefault(step.DeclarationKey, [])
                    .Contains(choice, StringComparer.OrdinalIgnoreCase));
            var reference = entryStep?.ReferenceDeclarationKey is { } referenceKey
                ? activation!.DeclaredValues.GetValueOrDefault(referenceKey, []).SingleOrDefault()
                : activation?.DeclaredTargets.FirstOrDefault();
            var card = reference is null ? null : FindPromptCard(controller, reference);
            var battlefield = ParseEffectEntryBattlefieldChoice(choice);
            var triggerCandidate = entryStep?.IncludeSourceSlotAfterCost == true && activation is not null
                ? PendingTriggerCandidate(activation)
                : null;
            return card is not null && battlefield is not null
                && (EffectEntryBattlefieldChoices(controller, card, triggerCandidate).Contains(battlefield.Value)
                    || entryStep?.IncludeSourceSlotAfterCost == true && battlefield.Value == controller
                    && ProspectiveEntrySlots(activation!, entryStep, controller).Count > 0);
        }
        // PendingActivation 也用于士气/神力等真实资源的预声明。士气不是
        // L12CardInstance，不能仅依赖 FindPromptCard 校验，否则合法选择会在支付前被误判失效。
        if (TryParseTemporaryMoralePaymentChoice(choice, out var temporaryMoraleIndex))
            return temporaryMoraleIndex <= State.Players[controller].TemporaryMorale;
        if (State.Players[controller].Morale.Any(card => card.InstanceId == choice)) return true;
        if (GetAbilities(State.Players[controller].MasterId).Any(view => view.Id.Equals(choice, StringComparison.OrdinalIgnoreCase)))
            return true;
        if (choice.Split(':') is [var rowText, var slotText]
            && int.TryParse(rowText, out var row) && int.TryParse(slotText, out var slot)
            && row is >= 0 and < 2 && slot is >= 0 and < 4)
        {
            var currentStep = activation is not null && activation.CurrentStep < activation.SelectionSteps.Count
                ? activation.SelectionSteps[activation.CurrentStep] : null;
            if (currentStep?.Kind == "owner-unused-slot")
            {
                var target = currentStep.TargetPlayerIndex ?? controller;
                var used = activation!.SelectionSteps
                    .Where(step => step.Kind == "owner-unused-slot" && step.TargetPlayerIndex == target
                        && !string.IsNullOrWhiteSpace(step.DeclarationKey))
                    .SelectMany(step => activation.DeclaredValues.GetValueOrDefault(step.DeclarationKey!, []));
                return State.Players[target].Field[row][slot] is null
                    && !used.Contains(choice, StringComparer.OrdinalIgnoreCase);
            }
            if (currentStep?.Kind == "adjacent-slot")
            {
                var movingId = currentStep.ReferenceDeclarationKey is { } referenceKey
                    ? activation!.DeclaredValues.GetValueOrDefault(referenceKey, []).SingleOrDefault()
                    : activation?.DeclaredTargets.FirstOrDefault();
                var movingController = -1;
                var moving = movingId is null ? null : FindPublicCard(movingId, out movingController);
                if (moving is null || movingController is < 0 or > 1) return false;
                var battlefield = State.Players[movingController];
                moving = FindOnField(battlefield, movingId, out var movingRow, out var movingSlot);
                return moving is not null
                    && AdjacentEmptySlots(battlefield, movingRow, movingSlot)
                        .Contains(choice, StringComparer.OrdinalIgnoreCase);
            }
            var prospectiveStep = activation?.SelectionSteps.FirstOrDefault(step =>
                step.Kind == "prospective-entry-slot" && step.DeclarationKey is not null
                && activation.DeclaredValues.GetValueOrDefault(step.DeclarationKey, [])
                    .Contains(choice, StringComparer.OrdinalIgnoreCase));
            if (prospectiveStep is not null)
            {
                var prospectiveBattlefield = activation!.DeclaredTargets
                    .Select(ParseEffectEntryBattlefieldChoice)
                    .LastOrDefault(index => index is not null)
                    ?? prospectiveStep.TargetPlayerIndex
                    ?? controller;
                return ProspectiveEntrySlots(activation, prospectiveStep, prospectiveBattlefield)
                    .Contains(choice);
            }
            var effectEntryBattlefield = activation?.DeclaredTargets
                .Select(ParseEffectEntryBattlefieldChoice)
                .FirstOrDefault(index => index is not null);
            if (effectEntryBattlefield is not null)
                return State.Players[effectEntryBattlefield.Value].Field[row][slot] is null;
            if (activation?.Ability == "magatamaMove" && activation.DeclaredTargets.Count > 0)
            {
                var battlefield = State.Players[controller];
                return FindOnField(battlefield, activation.DeclaredTargets[0], out _, out _) is not null
                    && battlefield.Field[row][slot] is null
                    && EffectCavalryDestinations(battlefield).Contains(choice);
            }
            return State.Players[controller].Field[row][slot] is null;
        }
        return FindPromptCard(controller, choice) is not null;
    }

    private HashSet<string> ProspectiveEntrySlots(L12PendingActivation activation,
        L12ActivationSelectionStep step, int targetPlayerIndex)
    {
        var battlefield = State.Players[targetPlayerIndex];
        var choices = EmptySlots(battlefield).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // 战场声明引用登场军团。能腾出的格位则由后续位置声明所引用的费用决定。
        var slotStep = step.Kind == "effect-entry-battlefield"
            ? activation.SelectionSteps.FirstOrDefault(candidate => candidate.Kind == "prospective-entry-slot")
            : null;
        if ((slotStep ?? step).ReferenceDeclarationKey is { } referenceKey)
        {
            foreach (var id in activation.DeclaredValues.GetValueOrDefault(referenceKey, []))
                if (FindOnField(battlefield, id, out var row, out var slot) is not null)
                    choices.Add($"{row}:{slot}");
        }
        if (step.IncludeSourceSlotAfterCost && targetPlayerIndex == activation.Controller)
        {
            var triggerCandidate = PendingTriggerCandidate(activation);
            var sourceSlot = activation.TriggerCandidateId is null
                ? SourceSlotAfterCost(activation.Controller, activation.SourceInstanceId)
                : triggerCandidate is null
                    ? null
                    : FreshSetCounterSourceVacatedEntrySlot(triggerCandidate, targetPlayerIndex);
            if (sourceSlot is not null) choices.Add(sourceSlot);
        }
        if (L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId))
            choices.RemoveWhere(choice => choice.StartsWith("1:", StringComparison.Ordinal));
        return choices;
    }

    private L12TriggerCandidate? PendingTriggerCandidate(L12PendingActivation activation)
        => activation.TriggerCandidateId is null
            ? null
            : State.PendingTriggerStackCandidates.FirstOrDefault(candidate =>
                candidate.CandidateId == activation.TriggerCandidateId);

    private string? SourceSlotAfterCost(int controller, string sourceInstanceId)
        => FindOnField(State.Players[controller], sourceInstanceId, out var row, out var slot) is not null
            && (!L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId) || row == 0) ? $"{row}:{slot}" : null;

    private L12CardInstance? DeclaredEnemyTarget(int controller, string? instanceId,
        Func<L12CardInstance, bool>? predicate = null)
    {
        var card = FindOnField(State.Players[OpposingLeader(controller)], instanceId, out _, out _);
        return card is not null && IsFieldLegion(card) && !card.Hidden && (predicate?.Invoke(card) ?? true) ? card : null;
    }

    private L12CardInstance? DeclaredOwnLegionTarget(int controller, string? instanceId,
        Func<L12CardInstance, bool>? predicate = null)
    {
        var card = FindOnField(State.Players[controller], instanceId, out _, out _);
        return card is not null && IsFieldLegion(card) && !card.Hidden
            && (predicate?.Invoke(card) ?? true) ? card : null;
    }

    /// <summary>
    /// 公开声明的“对方军团”在结算时必须仍为同一张位于对方战场的公开军团，
    /// 并继续满足该能力的当前状态门槛。失效对象不补选，且统一记录为结算失败。
    /// </summary>
    private L12CardInstance? ResolveDeclaredEnemyLegionTarget(L12StackItem item, string? targetId,
        Func<L12CardInstance, bool>? predicate, string requirement)
    {
        var target = DeclaredEnemyTarget(item.Controller, targetId, predicate);
        if (target is null)
            RecordTargetSettlementFailure(item, targetId,
                $"所选对方军团已离场、被覆盖、转为隐藏、不再是军团，或不再满足{requirement}");
        return target;
    }

    /// <summary>
    /// 公开声明的“我方军团”在结算时必须仍为同一张位于我方战场的军团，
    /// 并继续满足该能力的当前状态门槛。失效对象不补选，且统一记录为结算失败。
    /// </summary>
    private L12CardInstance? ResolveDeclaredOwnLegionTarget(L12StackItem item, string? targetId,
        Func<L12CardInstance, bool>? predicate, string requirement)
    {
        var target = DeclaredOwnLegionTarget(item.Controller, targetId, predicate);
        if (target is null)
            RecordTargetSettlementFailure(item, targetId,
                $"所选我方军团已离场、被覆盖、不再是军团，或不再满足{requirement}");
        return target;
    }

    private L12CardInstance[] ResolveDeclaredOwnLegionTargets(L12StackItem item,
        IEnumerable<string> targetIds, Func<L12CardInstance, bool>? predicate,
        string noTargetReason, string invalidTargetReason)
    {
        var declared = targetIds
            .Where(id => !string.IsNullOrWhiteSpace(id) && !id.StartsWith("mode:", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var resolved = declared.Select(id => DeclaredOwnLegionTarget(item.Controller, id, predicate))
            .Where(card => card is not null).Cast<L12CardInstance>().ToArray();
        if (resolved.Length == 0)
            RecordTargetSettlementFailure(item, string.Join('|', declared),
                declared.Length == 0 ? noTargetReason : invalidTargetReason);
        else if (resolved.Length < declared.Length)
            AddEvent("effect", item.Controller,
                $"〈{item.SourceName}〉有{declared.Length - resolved.Length}个已声明对象在逆结算后失效；其余对象继续结算",
                FindSource(item) is { } source ? [source] : []);
        return resolved;
    }

    private bool TryGetDeclaredPublicLegion(int targetController, string? targetId,
        Func<L12CardInstance, bool>? predicate, out L12PlayerState player,
        out L12CardInstance target, out int row, out int slot)
    {
        player = targetController is >= 0 and <= 1 ? State.Players[targetController] : State.Players[0];
        target = null!;
        row = -1;
        slot = -1;
        if (targetController is < 0 or > 1 || string.IsNullOrWhiteSpace(targetId)) return false;
        var current = FindOnField(player, targetId, out row, out slot);
        if (current is null || !IsFieldLegion(current) || current.Hidden
            || !(predicate?.Invoke(current) ?? true)) return false;
        target = current;
        return true;
    }

    /// <summary>
    /// 结算预先公开声明的军团位移。目标、控制方、当前军团身份和目的地均重新读取；
    /// 失败时不覆盖、不补选，已支付费用不返还。调用方可在移动提交后、派生位移触发前追加同段结果。
    /// </summary>
    private bool TryMoveDeclaredPublicLegion(L12StackItem item, int targetController,
        string? targetId, string? destination, Func<L12CardInstance, bool>? predicate,
        bool requireAdjacent, string failureReason, Func<L12CardInstance, string> successText,
        Action<L12CardInstance>? afterMove = null, bool recordFailure = true)
    {
        if (!TryGetDeclaredPublicLegion(targetController, targetId, predicate,
                out var player, out var target, out var fromRow, out var fromSlot))
        {
            if (recordFailure) RecordTargetSettlementFailure(item, targetId, failureReason);
            return false;
        }

        var (toRow, toSlot) = ParseSlot(destination ?? string.Empty);
        var validDestination = toRow is >= 0 and <= 1 && toSlot is >= 0 and <= 2
            && (toRow != fromRow || toSlot != fromSlot)
            && player.Field[toRow][toSlot] is null
            && (!requireAdjacent || AdjacentEmptySlots(player, fromRow, fromSlot)
                .Contains(destination!, StringComparer.OrdinalIgnoreCase));
        if (!validDestination)
        {
            if (recordFailure) RecordTargetSettlementFailure(item, targetId, failureReason);
            return false;
        }

        player.Field[fromRow][fromSlot] = null;
        player.Field[toRow][toSlot] = target;
        target.LastMovedTurn = State.TurnSerial;
        afterMove?.Invoke(target);
        AddPlayerBattlefieldMovementEvent("move", item.Controller, successText(target),
            new([BattlefieldMovementFact(target, targetController, fromRow, fromSlot, toRow, toSlot)]), target);
        RecordLegionMovement(targetController, target, fromRow, toRow);
        return true;
    }

    private bool IsEnemyTargetLegal(int controller, string? instanceId, Func<L12CardInstance, bool> predicate)
        => DeclaredEnemyTarget(controller, instanceId, predicate) is not null;

    private bool ApplyDeclaredTroopsDelta(L12StackItem item, int delta)
    {
        var target = DeclaredEnemyTarget(item.Controller, item.Data.GetValueOrDefault("target"));
        if (target is null) return false;
        AddTimedModifier(target, delta, 0, State.TurnSerial, item.SourceName);
        return true;
    }

    private void ResolveDeclaredPalaceExchangeKill(L12StackItem item)
    {
        var target = ResolveDeclaredEnemyLegionTarget(item, item.Data.GetValueOrDefault("target"),
            predicate: null, "仍为对方公开军团");
        if (!item.Data.ContainsKey("compositePalaceReturn"))
        {
            if (target is null || KillTarget(item, target.InstanceId, "被凌霄宝殿击杀")) FinishStackItem(item);
            return;
        }
        if (target is null) { FinishStackItem(item); return; }
        var cost = target.CurrentCost;
        if (!target.HasPrintedCost || cost < 0 || !CanReturnMorale(State.Players[item.Controller], cost))
        {
            RecordTargetSettlementFailure(item, target.InstanceId, "击杀前士气不足，凌霄宝殿不执行击杀、返还或登场");
            FinishStackItem(item);
            return;
        }
        item.Data["compositePalaceCost"] = cost.ToString();
        if (!TryFinishEffectKill(item, target.InstanceId, "被凌霄宝殿击杀", out var defeated))
        {
            OverrideEffectKillContinuation(item, "palace-after-kill");
            return;
        }
        ContinuePalaceExchange(item, defeated);
    }

    private void ContinuePalaceExchange(L12StackItem item, bool defeated)
    {
        if (!defeated || State.Phase == L12Phase.GameOver)
        {
            FinishStackItem(item);
            return;
        }
        var cost = int.Parse(item.Data["compositePalaceCost"]);
        if (cost == 0) CompletePalaceReturn(item);
        else if (!BeginEffectMoraleReturn(item, cost, "palace-choose-entry")) FinishStackItem(item);
    }

    private void CompletePalaceReturn(L12StackItem item)
    {
        item.Data["compositePalaceReturn"] = item.Data["compositePalaceCost"];
        item.Data["declared:reviveMode"] = "mode:revive";
        FinishStackItem(item);
    }

    private static int PalaceReturnedMorale(L12StackItem item)
        => int.TryParse(item.Data.GetValueOrDefault("compositePalaceReturn")
            ?? item.Data.GetValueOrDefault("paid"), out var count) ? count : -1;

    private IEnumerable<L12CardInstance> PalaceEntryCandidates(int controller, int returned)
    {
        var player = State.Players[controller];
        return player.Graveyard.Where(card => card.CardType == "legion"
            && L12StructuredCardRules.HasFaction(player, card, "tianting")
            && L12StructuredCardRules.CurrentCostAtMost(card, returned)
            && EffectEntryBattlefieldChoices(controller, card).Any());
    }

    private void ResolveDeclaredPalaceExchangeRevive(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        string? Entry(string key) => CompositeDeclared(item, key).SingleOrDefault() ?? item.Data.GetValueOrDefault(key);
        var reviveId = Entry("entryCard");
        var entryField = Entry("entryBattlefield");
        var battlefield = DeclaredEntryBattlefield(item.Controller, entryField);
        var slotChoice = Entry("entrySlot");
        var revive = PalaceEntryCandidates(item.Controller, PalaceReturnedMorale(item))
            .FirstOrDefault(card => card.InstanceId == reviveId);
        if (revive is null)
            RecordTargetSettlementFailure(item, reviveId,
                "所选【天廷】军团已离开墓地、当前费用超过已返还士气数或失去有效【天廷】特征；主动休整与已返还士气不恢复");
        else if (battlefield is null || string.IsNullOrWhiteSpace(slotChoice)
                 || !IsDeclaredEntrySlotLegal(player, revive, entryField, slotChoice))
            RecordTargetSettlementFailure(item, slotChoice,
                "已声明的活跃登场位置失效；主动休整与已返还士气不恢复");
        else if (!TrySummonFromAnyPrivateZone(player, battlefield.Value, revive.InstanceId,
                     slotChoice, tapped: false, presentationOwner: item))
            RecordTargetSettlementFailure(item, reviveId,
                "所选【天廷】军团或登场位置在最终区域事务中失效；主动休整与已返还士气不恢复");
        FinishStackItem(item);
    }

    private void QueueSimultaneousDeathTriggers(
        IEnumerable<(int Controller, L12CardInstance Card, L12CardInstance SourceSnapshot)> deaths)
    {
        var materializedDeaths = deaths.ToArray();
        var candidates = materializedDeaths.SelectMany(entry =>
        {
            var sameTime = BuildS1LeaveReactionCandidates(entry.Controller, entry.SourceSnapshot,
                includeTombConstruct: IsDeathTriggerSuppressedForCurrentTurn(entry.SourceSnapshot),
                wasDefeated: true).ToList();
            if (HasDeathTrigger(entry.SourceSnapshot))
                sameTime.Add(CreateDeathTriggerCandidate(entry.Controller, entry.SourceSnapshot,
                    new Dictionary<string, string> { ["cause"] = DefeatTriggerCause(L12DefeatCause.CardEffect) }));
            return sameTime;
        }).ToList();
        foreach (var defeatedController in materializedDeaths.Select(entry => entry.Controller).Distinct())
        {
            var morrigan = BuildMorriganEnemyDeathCandidate(defeatedController);
            if (morrigan is not null) candidates.Add(morrigan);
        }
        foreach (var entry in materializedDeaths)
        {
            var nephthys = BuildNephthysOwnDeathCandidate(entry.Controller, entry.SourceSnapshot);
            if (nephthys is not null) candidates.Add(nephthys);
            var artemis = BuildArtemisRangedDeathCandidate(entry.Controller, entry.SourceSnapshot);
            if (artemis is not null) candidates.Add(artemis);
        }
        QueueTriggerCandidates(candidates);
    }

    private void QueueTriggerCandidates(IEnumerable<L12TriggerCandidate> candidates)
    {
        var supplied = candidates.ToArray();
        // 收集器只判断触发事实；可变资格、费用与目标一律等真正轮到声明时再准备。
        // 即使本次只收集到一项，它也可能排在已有结算之后，不能用此刻资源冻结资格。
        // 立即轮到的单候选仍会在 AdvancePendingTriggerStackCandidates 中即时准备。
        foreach (var candidate in supplied)
            candidate.Data[DeferredTriggerQualification] = "true";
        var materialized = supplied
            .Where(candidate => !CounterTacticsAreDisabled() || !IsCounterTactic(candidate.SourceCardId)).ToArray();
        if (materialized.Length == 0)
        {
            if (supplied.Length > 0) TrySettleScheduledDisasterIfIdle();
            AdvanceCombatTimelineIfIdle();
            return;
        }

        var plannedBatches = L12TriggerBatchPlanner.Plan(materialized, State.ActivePlayer).ToArray();
        var timingGroup = supplied.Length > 1 ? $"timing-{++State.TriggerBatchSequence}" : null;
        if (timingGroup is not null)
        {
            for (var controllerOrder = 0; controllerOrder < plannedBatches.Length; controllerOrder++)
            foreach (var candidate in plannedBatches[controllerOrder])
            {
                candidate.Data[TriggerTimingGroup] = timingGroup;
                candidate.Data[TriggerControllerOrder] = controllerOrder.ToString();
            }
        }

        // 各方先按行动玩家顺序完成本方发动顺序；真正结算时按控制者顺序整体逆序。
        // 单候选控制者没有排序弹框，但也必须等其他控制者完成排序后再进入结算队列。
        var orderedPlans = timingGroup is null
            ? plannedBatches
            : plannedBatches.Where(batch => batch.Count > 1)
                .Concat(plannedBatches.Where(batch => batch.Count == 1).Reverse()).ToArray();
        var batches = new List<L12TriggerBatch>();
        foreach (var planned in orderedPlans)
        {
            if (timingGroup is not null && planned.Count == 1)
                planned[0].Data[TriggerOrderResolved] = "true";
            batches.Add(new L12TriggerBatch
            {
                BatchId = $"batch-{++State.TriggerBatchSequence}",
                Controller = planned[0].Controller,
                Candidates = planned.ToList(),
            });
        }
        if (!InsertPlannedBatchesBeforeRamsesContinuation(batches))
            State.PendingTriggerBatches.AddRange(batches);
        if (!State.IsResolvingStack && State.EffectStack.Count == 0 && State.ResponseWindow is null)
            AdvanceTriggerBatches();
    }

    private L12TriggerCandidate CreateTriggerCandidate(int controller, L12CardInstance card, string trigger, string text,
        IReadOnlyDictionary<string, string>? data = null, L12CardInstance? sourceSnapshot = null)
    {
        var candidate = new L12TriggerCandidate
        {
            CandidateId = $"trigger-{++State.TriggerBatchSequence}", Controller = controller,
            SourceInstanceId = card.InstanceId, SourceCardId = card.CardId, SourceName = card.Name,
            Trigger = trigger, Text = text, SourceSnapshot = CaptureLastKnownSourceSnapshot(sourceSnapshot ?? card),
        };
        if (data is not null)
            foreach (var pair in data) candidate.Data[pair.Key] = pair.Value;
        AttachDefaultTriggerCompositePlan(candidate);
        var triggerEffectText = ResolveTriggeredEffectDisplayText(card, trigger, text, candidate.Data);
        candidate.Data.TryAdd("triggerEffectText", triggerEffectText);
        var presentationSceneId = ResolveEffectPresentationSceneId(card, trigger, candidate.Data, triggerEffectText);
        if (!string.IsNullOrWhiteSpace(presentationSceneId))
            candidate.Data.TryAdd("presentationSceneId", presentationSceneId);
        return candidate;
    }

    private L12TriggerCandidate CreateDeathTriggerCandidate(int controller, L12CardInstance sourceSnapshot,
        IReadOnlyDictionary<string, string> data)
    {
        var deathData = new Dictionary<string, string>(data, StringComparer.OrdinalIgnoreCase);
        // 以离场瞬间的登场回合判断。入墓后的同一实例已重置，不能用于判定本次阵亡效果。
        if (L12StructuredCardRules.HasSummonTurnCounterTacticProtection(sourceSnapshot, State.Round))
            deathData["inheritedCounterTacticProtection"] = "true";
        if (sourceSnapshot.CardId == "S01-0204" && sourceSnapshot.LastKnownAttachedCardIds.Count > 0)
            deathData["tombConstructLeaveFallback"] = "true";
        return CreateTriggerCandidate(controller, sourceSnapshot, "death", "【阵亡时】效果",
            deathData, sourceSnapshot);
    }

    private void QueueTombConstructLeaveFallback(L12StackItem item)
    {
        if (!item.Negated || item.SourceCardId != "S01-0204" || item.Trigger != "death"
            || item.Data.GetValueOrDefault("tombConstructLeaveFallback") != "true") return;
        var source = item.SourceSnapshot ?? FindSource(item);
        if (source is null || TombConstructGuardPlans(source).Count == 0) return;
        var fallback = CreateTriggerCandidate(item.Controller, source, "leave", "【离场时】效果",
            new Dictionary<string, string> { ["tombConstructFallback"] = "true" }, source);
        QueueTriggerCandidates([fallback]);
        AddPresentationEvent("effect-trigger", item.Controller,
            "陵墓构造体的【阵亡时】效果被无效，改由【离场时】效果直接发动",
            "S01-0204", "tomb-fallback-transition", source);
    }

    /// <summary>
    /// 无公开声明、无费用且每段均强制的触发式复合计划，可在候选建立时直接绑定首段。
    /// 需要 PendingActivation 的计划仍由各声明计划在提交后写入不可变数据，避免提前
    /// 跳过公开选择或读取隐藏信息。
    /// </summary>
    private void AttachDefaultTriggerCompositePlan(L12TriggerCandidate candidate)
    {
        if (candidate.Data.ContainsKey("compositePlan")) return;
        // 条件未成立的替代展示不是原付费效果，不能自动补回其击杀/返还后段。
        if (candidate.Data.GetValueOrDefault("entryCostUnavailable") == "true") return;
        var data = DefaultTriggerCompositePlanData(candidate.SourceCardId, candidate.Trigger);
        if (data is null) return;
        foreach (var pair in data) candidate.Data[pair.Key] = pair.Value;
    }

    private Dictionary<string, string>? DefaultTriggerCompositePlanData(string cardId, string trigger)
    {
        var planId = $"trigger:{cardId}:{trigger}";
        var segments = L12CompositeEffectPlans.Segments(planId);
        if (segments.Count == 0 || segments.Any(segment => segment.RequiredMode is not null
                || segment.Cost != 0 || segment.PublicTargetKeys is { Length: > 0 })) return null;
        return CompositeFirstSegmentData(planId,
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase));
    }

    internal static string ResolveTriggeredEffectDisplayText(L12CardInstance card, string trigger, string fallback,
        IReadOnlyDictionary<string, string>? data = null)
    {
        // Audited simple-draw triggers own their runtime copy in the same definition that
        // supplies eligibility and settlement.  Do not send these cards back through the
        // legacy substring parser, where reminder text can contain the same timing words.
        if (L12SimpleDrawTriggerEffects.Find(card.CardId, trigger) is { } simpleDraw)
            return simpleDraw.SettlementText;
        if (L12SimpleMasterHealTriggerEffects.Find(card.CardId, trigger) is { } simpleHeal)
            return simpleHeal.SettlementText;
        if (L12SimpleTrialAdvanceTriggerEffects.Find(card.CardId, trigger) is { } simpleTrial)
            return simpleTrial.SettlementText;
        if (L12SimpleCardStateTriggerEffects.Find(card.CardId, trigger) is { } simpleCardState)
            return simpleCardState.SettlementText;
        if (L12SimpleSelfTroopBuffTriggerEffects.Find(card.CardId, trigger) is { } simpleSelfBuff)
            return simpleSelfBuff.SettlementText;
        if (L12SimpleResourceTriggerEffects.Find(card.CardId, trigger, data) is { } simpleResource)
            return simpleResource.SettlementText;
        if (L12OpponentHandDiscardTriggerEffects.Find(card.CardId, trigger) is { } discardOne)
            return discardOne.SettlementText;
        if (string.IsNullOrWhiteSpace(card.EffectText)) return fallback;
        var lines = card.EffectText.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0) return fallback;

        var ability = data?.GetValueOrDefault("ability");
        string[] markers = ability switch
        {
            "angusTacticTrial" => ["发动战术效果时"],
            "grailRoundTableRune" => ["圆桌骑士", "登场时"],
            "artemisDeathFlip" => ["远程军团", "阵亡时"],
            "anderstorpRingDraw" => ["主宰受到伤害时"],
            "tsukuyomiFrontAttackBuff" => ["后排位移至前排时"],
            "tsukuyomiReadyMorale" => ["前排位移至后排时"],
            "tsukuyomiFollowMove" => ["军团位移时"],
            "margaretMasterDamage" => ["主宰受到伤害时"],
            _ => trigger switch
            {
                "promotion-enter" => ["晋升登场"],
                "enter" => ["登场时"],
                "attack" => ["进攻时"],
                "legion-attack-timing" => ["我方军团", "被进攻时"],
                "after-damage" => ["对主宰造成伤害时", "主宰受到伤害时"],
                "disaster" => ["触发"],
                "death" => ["阵亡时"],
                "leave" or "play" => ["离场时"],
                "after-attack" or "trojan-after-attack" => ["进攻后"],
                "forge-ready-after-kill" => [],
                "master-morale-return" => ["主宰效果返还", "返还4张及以上"],
                "medjed-master-damage" => ["主宰受到伤害时"],
                "discard-trigger" => ["弃置时", "从牌库弃置", "从手牌弃置"],
                "s2-after-opponent-tactic" => ["战术效果结算后", "战术卡效果结算后"],
                "morrigan-enemy-death" => ["对方军团阵亡时"],
                "nephthys-own-death" => ["我方军团阵亡时"],
                "trial-complete" => ["触发"],
                "reaction" when fallback.Contains("进攻后", StringComparison.Ordinal) => ["进攻后"],
                "reaction" when fallback.Contains("主宰受到伤害", StringComparison.Ordinal) => ["主宰受到伤害时"],
                "reaction" when fallback.Contains("军团阵亡", StringComparison.Ordinal) => ["军团阵亡时"],
                "reaction" when fallback.Contains("军团离场", StringComparison.Ordinal) => ["军团", "离场时"],
                _ => [],
            },
        };
        if (trigger == "legion-attack-timing")
        {
            var sharedCombatTiming = lines.FirstOrDefault(line => markers.All(marker =>
                NormalizeTriggeredEffectText(line).Contains(
                    NormalizeTriggeredEffectText(marker), StringComparison.Ordinal)));
            if (!string.IsNullOrWhiteSpace(sharedCombatTiming))
                return TrimTrailingEffectReminder(sharedCombatTiming);
        }
        var sharedTimingLine = lines.FirstOrDefault(line => SharedTimingContainsTrigger(line, trigger));
        if (sharedTimingLine is not null)
            return TrimTrailingEffectReminder(SpecializeSharedTriggerTiming(sharedTimingLine, trigger));
        var abilitySegments = lines.SelectMany(SplitEffectAbilitySegments).ToArray();
        var markerMatch = abilitySegments.FirstOrDefault(segment => markers.Length > 0
            && (ability is null ? markers.Any(marker => NormalizeTriggeredEffectText(segment).Contains(
                    NormalizeTriggeredEffectText(marker), StringComparison.Ordinal))
                : markers.All(marker => NormalizeTriggeredEffectText(segment).Contains(
                    NormalizeTriggeredEffectText(marker), StringComparison.Ordinal))));
        if (!string.IsNullOrWhiteSpace(markerMatch))
            return TrimTrailingEffectReminder(SpecializeSharedTriggerTiming(markerMatch.Trim(), trigger));

        var normalizedFallback = NormalizeTriggeredEffectText(fallback);
        var fallbackMatch = abilitySegments.FirstOrDefault(segment => normalizedFallback.Length >= 2
            && NormalizeTriggeredEffectText(segment).Contains(normalizedFallback, StringComparison.Ordinal));
        return fallbackMatch is null ? fallback : TrimTrailingEffectReminder(fallbackMatch);
    }

    private static string TrimTrailingEffectReminder(string text)
    {
        const string chargeKeywordReminder = "（可在登场回合进攻）";
        var trimmed = text.Trim();
        var reminderEnd = trimmed.EndsWith('。') ? trimmed.Length - 1 : trimmed.Length;
        return reminderEnd >= chargeKeywordReminder.Length
            && trimmed.AsSpan(0, reminderEnd).EndsWith(chargeKeywordReminder, StringComparison.Ordinal)
                ? trimmed[..(reminderEnd - chargeKeywordReminder.Length)].TrimEnd()
                : trimmed;
    }

    private static string SpecializeSharedTriggerTiming(string text, string trigger)
    {
        // A printed line may deliberately share one body between multiple trigger
        // timings. The action banner must still name only the timing that fired.
        var timing = trigger switch
        {
            "enter" or "promotion-enter" => "登场时",
            "attack" => "进攻时",
            "death" => "阵亡时",
            "leave" => "离场时",
            _ => null,
        };
        if (timing is null) return text;
        foreach (var shared in new[] { "登场时/进攻时", "进攻时/阵亡时", "阵亡时/离场时" })
            if (text.StartsWith(shared, StringComparison.Ordinal) && shared.Contains(timing, StringComparison.Ordinal))
                return $"{timing}{text[shared.Length..]}";
        return text;
    }

    private static bool SharedTimingContainsTrigger(string text, string trigger)
    {
        var timing = trigger switch
        {
            "enter" or "promotion-enter" => "登场时",
            "attack" => "进攻时",
            "death" => "阵亡时",
            "leave" => "离场时",
            _ => null,
        };
        return timing is not null && new[] { "登场时/进攻时", "进攻时/阵亡时", "阵亡时/离场时" }
            .Any(shared => text.StartsWith(shared, StringComparison.Ordinal)
                && shared.Contains(timing, StringComparison.Ordinal));
    }

    private static IEnumerable<string> SplitEffectAbilitySegments(string text)
    {
        const string boundary = @"(?=(?:(?:我方|对方)\s*回合(?:1次)?\s*)?(?:晋升登场|登场时|进攻时|阵亡时|离场时|击杀时|进攻后|主动休整|主动\s|触发\s))";
        var pieces = System.Text.RegularExpressions.Regex.Split(text, boundary)
            .Select(piece => piece.Trim().TrimStart('。').Trim())
            .Where(piece => piece.Length > 0)
            .ToArray();
        return pieces.Length == 0 ? [text] : pieces;
    }

    private static string NormalizeTriggeredEffectText(string value)
    {
        var normalized = value;
        string[] noise = ["【", "】", "〈", "〉", "《", "》", " ", "　", "：", ":", "，", ",", "。", "·", "•"];
        foreach (var token in noise) normalized = normalized.Replace(token, string.Empty, StringComparison.Ordinal);
        return normalized.Replace("反击战术", string.Empty, StringComparison.Ordinal)
            .Replace("手牌效果", string.Empty, StringComparison.Ordinal)
            .Replace("触发式效果", string.Empty, StringComparison.Ordinal)
            .Replace("效果", string.Empty, StringComparison.Ordinal);
    }

    private bool IsDirectTriggeredEffect(string trigger, L12CardInstance source, string text)
        => trigger switch
        {
            "enter" or "promotion-enter" or "after-damage" => true,
            "attack" => !text.Contains("不触发", StringComparison.Ordinal)
                && HasImmediateEffect(source, trigger),
            "play" or "active" or "disaster" => false,
            "response-negate" or "response-block" or "response-retarget-master" or "reaction" or "s2-reaction" => false,
            _ when !string.IsNullOrWhiteSpace(source.EffectText) => true,
            _ => false,
        };

    private string ResolveEffectPresentationText(L12CardInstance source, string trigger, string fallback,
        IReadOnlyDictionary<string, string>? data = null)
    {
        var abilityId = data?.GetValueOrDefault("ability");
        if (!string.IsNullOrWhiteSpace(abilityId))
        {
            var ability = GetAbilities(source.CardId)
                .FirstOrDefault(candidate => candidate.Id.Equals(abilityId, StringComparison.OrdinalIgnoreCase));
            if (ability is not null && !string.IsNullOrWhiteSpace(ability.Label))
            {
                var label = TrimTrailingEffectReminder(ability.Label);
                if (source.CardType == "rune" && source.Name.StartsWith("士气·", StringComparison.Ordinal))
                {
                    var delimiter = label.IndexOf('：');
                    var body = delimiter < 0 ? label : label[(delimiter + 1)..].Trim();
                    return $"{source.Name["士气·".Length..]}阵营效果：{body}";
                }
                return label;
            }
        }

        if (trigger is "response-block" or "response-retarget-master" or "response-negate" or "reaction" or "s2-reaction")
            return ResolveResponseEffectDisplayText(source, fallback);

        var lines = (source.EffectText ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (trigger == "play")
            return lines.Length == 0 ? fallback : string.Join(' ', lines);
        return ResolveTriggeredEffectDisplayText(source, trigger, fallback, data);
    }

    internal static string ResolveResponseEffectDisplayText(L12CardInstance source, string fallback)
    {
        if (string.IsNullOrWhiteSpace(source.EffectText)) return fallback;
        string[] markers =
        [
            "进攻我方军团时", "进攻我方主宰时", "进攻或发动效果时", "军团登场时",
            "进攻时", "发动战术效果或圣物效果时", "进行抵挡/支援时", "以手牌以外的方式登场时",
            "因效果将1张卡牌加入手牌时", "休整的卡牌因效果转为活跃时",
        ];
        var lines = source.EffectText.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var index = Array.FindIndex(lines, line => markers.Any(marker => NormalizeTriggeredEffectText(line)
            .Contains(NormalizeTriggeredEffectText(marker), StringComparison.Ordinal)));
        if (index < 0) return fallback;

        var abilityLines = new List<string> { lines[index] };
        for (var next = index + 1; next < lines.Length && lines[next].StartsWith('•'); next++)
            abilityLines.Add(lines[next]);
        var selected = string.Join(' ', abilityLines);
        var sentences = selected.Split('。', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var firstResponseSentence = Array.FindIndex(sentences, sentence => markers.Any(marker =>
            NormalizeTriggeredEffectText(sentence).Contains(NormalizeTriggeredEffectText(marker), StringComparison.Ordinal)));
        return firstResponseSentence <= 0 ? selected : string.Join('。', sentences.Skip(firstResponseSentence));
    }

    private void PublishEffectPresentation(string eventType, int? controller, L12CardInstance source,
        string trigger, string fallback, Dictionary<string, string>? data = null)
    {
        var text = ResolveEffectPresentationText(source, trigger, fallback, data);
        var sceneId = ResolveEffectPresentationSceneId(source, trigger, data, text);
        if (!string.IsNullOrWhiteSpace(sceneId) && data is not null)
            data["presentationSceneId"] = sceneId;
        AddPresentationEventByIdWithPlayerLog(eventType, controller, text, sceneId, data, source);
    }

    // A suppressed death does not suppress an independent leave trigger. Use this only
    // at actual-departure producers; borrowed death effects are not leave events.
    private bool IsDeathTriggerSuppressedForCurrentTurn(L12CardInstance card)
        => card.SuppressDeathUntilTurn >= State.TurnSerial;

    private bool HasDeathTrigger(L12CardInstance card)
        => card.SuppressDeathUntilTurn < State.TurnSerial && (card.CardId is "S01-0102" or "S01-0108"
            || S1ExtendedDeathCards.Contains(card.CardId) || IsS1FactionDeathCard(card.CardId)
            || IsS2FactionDeathCard(card.CardId)
            || L12VerifiedAtomicPrograms.Find(card.CardId, "death") is not null);

    private void AdvanceTriggerBatches()
    {
        // 已承诺的后段正在选择目标，返还士气等触发须等这一段提交，不能同时询问两次。
        if (State.PendingActivations.Any(a => a.Ability == CompositeSegmentDeclarationAbility)) return;
        if (State.PendingPrompts.Any(prompt => prompt.Continuation == "trigger-batch-order")) return;
        var continuation = FindActiveRamsesContinuationEnd();
        var held = continuation is { } end ? HeldRamsesIds(end.Marker, RamsesHeldPendingCandidateIds) : null;
        AdvancePendingTriggerStackCandidates(held);
        if (State.PendingTriggerStackCandidates.Any(candidate => held is null || !held.Contains(candidate.CandidateId))
            || State.PendingActivations.Any(activation => activation.TriggerCandidateId is not null)) return;
        if (!State.IsResolvingStack && State.EffectStack.Count > 0)
        {
            if (State.ResponseWindow is null) BeginResponseWindow(State.EffectStack[^1]);
            return;
        }
        PruneInvalidFreshSetCounterTriggerBatches();
        while (State.PendingTriggerBatches.Count > 0)
        {
            var batch = State.PendingTriggerBatches[0];
            if (continuation is { } terminal && ReferenceEquals(batch, terminal.Batch))
            {
                TryReleaseRamsesContinuationEnd(batch, terminal.Marker);
                return;
            }
            State.PendingTriggerBatches.RemoveAt(0);
            if (batch.Candidates.Count == 1)
            {
                var heldIndex = held is null ? -1
                    : State.PendingTriggerStackCandidates.FindIndex(candidate => held.Contains(candidate.CandidateId));
                if (heldIndex < 0) State.PendingTriggerStackCandidates.Add(batch.Candidates[0]);
                else State.PendingTriggerStackCandidates.Insert(heldIndex, batch.Candidates[0]);
                AdvancePendingTriggerStackCandidates(held);
                if (State.PendingTriggerStackCandidates.Any(candidate => held is null || !held.Contains(candidate.CandidateId))
                    || State.PendingActivations.Any(activation => activation.TriggerCandidateId is not null)) return;
                if (!State.IsResolvingStack && State.EffectStack.Count > 0)
                {
                    if (State.ResponseWindow is null) BeginResponseWindow(State.EffectStack[^1]);
                    return;
                }
                continue;
            }
            var data = new Dictionary<string, string> { ["batchId"] = batch.BatchId, ["choiceMode"] = "ordered" };
            foreach (var candidate in batch.Candidates)
            {
                data[candidate.CandidateId] = $"〈{candidate.SourceName}〉{candidate.Text}";
                data[$"sourceInstance:{candidate.CandidateId}"] = candidate.SourceInstanceId;
                data[$"trigger:{candidate.CandidateId}"] = candidate.Trigger;
            }
            State.PendingTriggerBatches.Insert(0, batch);
            var privateOrder = batch.Candidates.Any(IsPrivateTriggerCandidate);
            if (privateOrder) data[PrivateTriggerDeclaration] = "true";
            CreatePrompt(batch.Controller, "trigger-order", "同一时点有多个效果触发，请按发动先后排列（后发动的先结算）",
                batch.Candidates.Select(candidate => candidate.CandidateId), batch.Candidates.Count, batch.Candidates.Count,
                "trigger-batch-order", isPrivate: privateOrder, data: data);
            return;
        }
        if (State.EffectStack.Count == 0)
        {
            TrySettleScheduledDisasterIfIdle();
            // A declaration can disappear without ever creating a stack item (for example an
            // optional attack trigger whose cost/target is unavailable).  In that path there is
            // no FinishStackItem callback to resume the persisted combat state machine, so the
            // attack used to remain stranded at AttackerAttackTiming.  Resuming here is safe:
            // AdvanceCombatTimelineIfIdle rechecks every prompt/activation/trigger/stack guard.
            AdvanceCombatTimelineIfIdle();
        }
    }

    private void ResolveTriggerBatchOrder(L12Prompt prompt, List<string> chosen)
    {
        var batch = State.PendingTriggerBatches.FirstOrDefault(item => item.BatchId == prompt.Data.GetValueOrDefault("batchId"));
        if (batch is null) return;
        var originalIndex = State.PendingTriggerBatches.IndexOf(batch);
        State.PendingTriggerBatches.Remove(batch);
        var byId = batch.Candidates.ToDictionary(candidate => candidate.CandidateId, StringComparer.OrdinalIgnoreCase);
        // 玩家选择的是发动顺序；后发动者先结算。不要在此冻结全部声明，而是拆成
        // 逆序的单候选检查点：每项完成响应与结算后，下一项才取得最新资格并声明。
        var orderedResolution = chosen.AsEnumerable().Reverse()
            .Select(id =>
            {
                var candidate = byId[id];
                candidate.Data[TriggerOrderResolved] = "true";
                return new L12TriggerBatch
                {
                    BatchId = $"{batch.BatchId}:ordered:{candidate.CandidateId}",
                    Controller = batch.Controller,
                    Candidates = [candidate],
                };
            }).ToList();
        var timingGroup = batch.Candidates[0].Data.GetValueOrDefault(TriggerTimingGroup);
        if (string.IsNullOrWhiteSpace(timingGroup))
            State.PendingTriggerBatches.InsertRange(Math.Max(0, originalIndex), orderedResolution);
        else
        {
            var controllerOrder = int.Parse(batch.Candidates[0].Data[TriggerControllerOrder]);
            var insertionIndex = State.PendingTriggerBatches.FindIndex(item =>
                item.Candidates[0].Data.GetValueOrDefault(TriggerTimingGroup) == timingGroup);
            if (insertionIndex < 0) insertionIndex = Math.Max(0, originalIndex);
            while (insertionIndex < State.PendingTriggerBatches.Count)
            {
                var existing = State.PendingTriggerBatches[insertionIndex];
                if (existing.Candidates[0].Data.GetValueOrDefault(TriggerTimingGroup) != timingGroup) break;
                var resolved = existing.Candidates.All(candidate =>
                    candidate.Data.GetValueOrDefault(TriggerOrderResolved) == "true");
                if (!resolved)
                {
                    insertionIndex++;
                    continue;
                }
                var existingOrder = int.Parse(existing.Candidates[0].Data[TriggerControllerOrder]);
                if (existingOrder > controllerOrder)
                {
                    insertionIndex++;
                    continue;
                }
                break;
            }
            State.PendingTriggerBatches.InsertRange(insertionIndex, orderedResolution);
        }
        AddEvent(prompt.Data.ContainsKey(PrivateTriggerDeclaration) ? "private-trigger-trigger-order" : "trigger-order",
            batch.Controller, $"{State.Players[batch.Controller].Name} 已排列同一时点的 {chosen.Count} 个触发效果");
        AdvanceTriggerBatches();
    }

    private void AdvancePendingTriggerStackCandidates(IReadOnlySet<string>? stopBeforeCandidateIds = null)
    {
        while (State.PendingTriggerStackCandidates.Count > 0)
        {
            var candidate = State.PendingTriggerStackCandidates[0];
            if (stopBeforeCandidateIds?.Contains(candidate.CandidateId) == true) return;
            if (CounterTacticsAreDisabled() && IsCounterTactic(candidate.SourceCardId))
            {
                CleanupPublicTriggerReservation(candidate);
                State.PendingTriggerStackCandidates.RemoveAt(0);
                continue;
            }
            if (!CanDeclareFreshSetCounterTacticTrigger(candidate))
            {
                MarkFreshSetCounterCandidateConsumed(candidate);
                CleanupPublicTriggerReservation(candidate);
                State.PendingTriggerStackCandidates.RemoveAt(0);
                AddFreshSetCounterLifecycleEvent("effect-skipped", candidate,
                    $"〈{candidate.SourceName}〉已不再是可发动的盖伏来源，跳过该响应时机");
                continue;
            }
            if (ConsumeDeferredTriggerQualification(candidate)
                && !PrepareTriggerCandidateForDeclaration(candidate))
            {
                CleanupPublicTriggerReservation(candidate);
                State.PendingTriggerStackCandidates.RemoveAt(0);
                AddTriggerDeclarationEvent("effect-skipped", candidate,
                    $"〈{candidate.SourceName}〉在轮到声明时已无合法发动条件，跳过该同一时点效果");
                continue;
            }
            if (candidate.Data.ContainsKey("declaration-committing")
                || candidate.Data.ContainsKey(PrideMasterSurchargeCommitBarrier)) return;
            if (State.PendingActivations.Any(activation => activation.TriggerCandidateId == candidate.CandidateId)) return;
            if (!candidate.Data.ContainsKey("declaration-complete"))
            {
                if (TryBeginTriggerDeclaration(candidate, out var unavailable)) return;
                if (unavailable)
                {
                    CleanupPublicTriggerReservation(candidate);
                    State.PendingTriggerStackCandidates.RemoveAt(0);
                    AddTriggerDeclarationEvent("effect-skipped", candidate,
                        $"〈{candidate.SourceName}〉没有足够的费用或合法目标，跳过本次发动");
                    continue;
                }
            }
            State.PendingTriggerStackCandidates.RemoveAt(0);
            AddTriggerCandidateToStack(candidate);
            // 同一时点排序后的兄弟效果逐项声明、响应并结算；当前项入栈后必须立刻
            // 交还响应窗口，不能继续冻结下一项的候选、费用或目标。
            return;
        }
    }

    private bool ConsumeDeferredTriggerQualification(L12TriggerCandidate candidate)
    {
        if (!candidate.Data.Remove(DeferredTriggerQualification)) return false;
        // A restored dictionary appends new keys. Repack in the same order so the live
        // declaration cannot reuse the marker's slot ahead of the trigger timing keys.
        if (State.StateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion
            && candidate.Data.ContainsKey(TriggerTimingGroup))
        {
            var ordered = candidate.Data.ToArray();
            candidate.Data.Clear();
            foreach (var pair in ordered) candidate.Data.Add(pair.Key, pair.Value);
        }
        return true;
    }

    private bool PrepareTriggerCandidateForDeclaration(L12TriggerCandidate candidate)
        => candidate.Data.GetValueOrDefault(ThorGrantedEntryCharge) == "true"
            || PrepareOpponentHandDiscardTriggerCandidate(candidate)
            && PrepareAttackPublicTriggerCandidate(candidate)
            && PrepareBatch6JAEnterCandidate(candidate)
            && PrepareSimpleCardStateTriggerCandidate(candidate)
            && PrepareSimpleResourceTriggerCandidate(candidate)
            && PrepareBatch6JBPublicTriggerCandidate(candidate)
            && PrepareBatch6IBPublicTriggerCandidate(candidate)
            && PrepareVerifiedAtomicOptionalCandidate(candidate);

    private void AddTriggerCandidateToStack(L12TriggerCandidate candidate)
    {
        AddTriggeredPaidCostPresentation(candidate);
        var triggerEffectText = candidate.Data.GetValueOrDefault("triggerEffectText");
        if (string.IsNullOrWhiteSpace(triggerEffectText)) triggerEffectText = candidate.Text;
        var stackText = candidate.Data.GetValueOrDefault("stackText");
        if (string.IsNullOrWhiteSpace(stackText))
            stackText = UsesGenericStackEffectText(candidate.Trigger, candidate.Text)
                ? triggerEffectText
                : candidate.Text;
        var item = new L12StackItem
        {
            StackItemId = $"stack-{++State.StackSequence}",
            Controller = candidate.Controller,
            SourceInstanceId = candidate.SourceInstanceId,
            SourceCardId = candidate.SourceCardId,
            SourceName = candidate.SourceName,
            Trigger = candidate.Trigger,
            Text = stackText,
            SourceSnapshot = candidate.SourceSnapshot,
        };
        foreach (var pair in candidate.Data) item.Data[pair.Key] = pair.Value;
        ImportPaidCardStatePresentationFacts(item, candidate.Data);
        if (State.IsResolvingStack) State.DeferredEffectStack.Add(item);
        else State.EffectStack.Add(item);
        RevealSetReactionSourceWhenStacked(candidate);
        var source = FindSource(item) ?? candidate.SourceSnapshot ?? CreatePlayerCard(candidate.SourceCardId, candidate.SourceInstanceId, candidate.Controller);
        ApplyFictitiousChaliceRelicEffectDamage(candidate.Controller, source, candidate.Trigger);
        AddPresentationEventById("effect-trigger", candidate.Controller, triggerEffectText,
            candidate.Data.GetValueOrDefault("presentationSceneId"), source);
        AddEvent("stack-push", candidate.Controller, $"〈{candidate.SourceName}〉的{stackText}进入同一时点触发批次",
            source);
        ObserveDeclaredTacticEffect(item, source);
    }

    private void RevealSetReactionSourceWhenStacked(L12TriggerCandidate candidate)
    {
        if (!IsFreshSetCounterTacticTrigger(candidate)) return;
        var player = State.Players[candidate.Controller];
        var source = FindOnField(player, candidate.SourceInstanceId, out var row, out var slot);
        if (source is null || !source.Hidden) return;
        player.Field[row][slot] = null;
        source.Hidden = false;
        if (!player.Resolving.Any(card => card.InstanceId == source.InstanceId)) player.Resolving.Add(source);
        AddEvent("reveal", candidate.Controller, $"〈{source.Name}〉在触发效果入栈时翻开", source);
        ConsumeFreshSetCounterResponseLifecycle(candidate);
    }

    private bool TryBeginTriggerDeclaration(L12TriggerCandidate candidate, out bool unavailable)
    {
        unavailable = false;
        if (candidate.Data.GetValueOrDefault(ThorGrantedEntryCharge) == "true")
        {
            candidate.Data["declaration-complete"] = "true";
            return false;
        }
        var player = State.Players[candidate.Controller];
        var opponent = State.Players[OpposingLeader(candidate.Controller)];
        var source = FindAuthoritativeCard(candidate.SourceInstanceId)
            ?? candidate.SourceSnapshot ?? CreatePlayerCard(candidate.SourceCardId, candidate.SourceInstanceId, candidate.Controller);
        if (TryBeginPublicTriggerDeclaration(candidate, source)) return true;
        var steps = new List<L12ActivationSelectionStep>();
        if (candidate.SourceCardId == "S02-0516" && candidate.Trigger == "attack")
        {
            var canUse = player.Morale.Any(card => card.IsGodPower && !card.Tapped)
                && PublicLegions(player).Any() && PublicLegions(opponent).Any();
            steps.Add(CompositeStep("option", "mode", "汉尼拔：预先声明是否消耗1神力并选择双方各1张军团",
                canUse ? ["mode:none", "mode:use"] : ["mode:none"], 1, 1,
                new()
                {
                    ["mode:none"] = "不消耗神力且不降低双方军团兵力",
                    ["mode:use"] = "消耗1神力：我方与对方各1张军团本回合兵力-2000",
                }));
            steps.Add(CompositeStep("target-morale", "hannibalCost", "汉尼拔：预先选择消耗的1神力",
                player.Morale.Where(card => card.IsGodPower && !card.Tapped).Select(card => card.InstanceId), 1,
                requiredChoice: "mode:use"));
            steps.Add(CompositeStep("field-legion", "hannibalOwn", "汉尼拔：预先选择我方1张军团",
                PublicLegions(player).Select(card => card.InstanceId), 1, requiredChoice: "mode:use"));
            steps.Add(CompositeStep("enemy-legion", "hannibalEnemy", "汉尼拔：预先选择对方1张军团",
                PublicLegions(opponent).Select(card => card.InstanceId), 1, requiredChoice: "mode:use"));
        }
        var postAttackDeclaration = L12StructuredCardRules.PostAttackDeclarationKind(
            candidate.SourceCardId, candidate.Trigger);
        if (steps.Count > 0)
        {
            // 已由公共复合声明计划建立。
        }
        else if (postAttackDeclaration == "last-stand")
        {
            var rested = PublicLegions(opponent).Where(card => card.Tapped).ToList();
            var choices = rested.Select(card => card.InstanceId).Prepend("mode:all").ToList();
            var labels = rested.ToDictionary(card => card.InstanceId, card => $"单体：{card.Name}兵力-2000");
            labels["mode:all"] = "全部休整军团兵力-1000";
            steps.Add(new L12ActivationSelectionStep
            {
                Kind = "option", Text = "拼死反抗：预先声明结算方式与合法目标",
                ValidChoices = choices, MinChoose = 1, MaxChoose = 1, ChoiceLabels = labels,
            });
        }
        else if (postAttackDeclaration == "seppuku")
        {
            var targets = PublicLegions(opponent).Select(card => card.InstanceId).ToArray();
            if (targets.Length == 0)
            {
                var noTarget = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["costTarget"] = ["mode:none"],
                };
                candidate.Data["declaredTargets"] = "mode:none";
                foreach (var pair in CompositeFirstSegmentData("trigger:S01-0420:reaction", noTarget))
                    candidate.Data[pair.Key] = pair.Value;
                RefreshDeclaredPresentationSceneId(candidate, source);
            }
            else
                steps.Add(TriggerStep("field-legion", "切腹仪式：预先选择对方1张军团，直到下个我方回合结束前费用-2",
                    targets, 1));
        }
        else if (candidate.Trigger != "death") return false;
        else if (candidate.SourceCardId == "S01-0108" && State.ActivePlayer != candidate.Controller)
        {
            steps.Add(TriggerStep("target-morale", "花木兰：选择对方1张休整士气，使其下个重置阶段无法转为活跃",
                opponent.Morale.Where(card => card.Tapped).Select(card => card.InstanceId), 1));
        }
        else if (candidate.SourceCardId == "S01-0206")
        {
            steps.Add(TriggerStep("field-legion", "萨拉丁：可选择我方1张〈陵墓守卫〉进行位移",
                PublicLegions(player).Where(card => card.CardId == "S01-0212").Select(card => card.InstanceId), 0));
            steps.Add(new L12ActivationSelectionStep
            {
                Kind = "unused-slot", Text = "选择〈陵墓守卫〉位移后的位置", ValidChoices = EmptySlots(player).ToList(),
                MinChoose = 1, MaxChoose = 1, SkipWhenPreviousStepEmpty = true,
            });
        }
        else if (candidate.SourceCardId == "S01-0305")
        {
            var graveCards = player.Graveyard.Where(card => card.InstanceId != candidate.SourceInstanceId
                    && CanEnterHandOrLibrary(card)).ToArray();
            if (graveCards.Sum(L12StructuredCardRules.StarterGraveCardCopies) < 4 || !EmptySlots(player).Any())
            {
                unavailable = true;
                return false;
            }
            steps.Add(GraveCostSelectionStep(player,
                "勇士比约恩：选择合计视为4张的墓地卡牌并决定返回牌库底部的顺序；完成声明后主宰受到1点伤害",
                "graveCost", graveCards, required: 4));
            steps.Add(new L12ActivationSelectionStep
            {
                Kind = "unused-slot", DeclarationKey = "entrySlot",
                Text = "选择〈勇士比约恩〉休整登场的位置", ValidChoices = EmptySlots(player).ToList(),
                MinChoose = 1, MaxChoose = 1,
            });
        }
        else if (candidate.SourceCardId == "S01-0307")
        {
            steps.Add(TriggerStep("grave-card", "阿尔维达：可选择墓地1张费用不高于3的【阿斯加德】卡牌加入手牌",
                player.Graveyard.Where(card => L12StructuredCardRules.HasFaction(player, card, "asgard")
                    && L12StructuredCardRules.CurrentCostAtMost(card, 3)).Select(card => card.InstanceId), 0));
        }
        else if (candidate.SourceCardId == "S01-0308")
        {
            steps.Add(TriggerStep("grave-card", "血斧艾瑞克：可选择墓地1张费用不高于3的【阿斯加德】军团活跃登场",
                player.Graveyard.Where(card => L12StructuredCardRules.HasFaction(player, card, "asgard")
                    && card.CardType == "legion" && L12StructuredCardRules.CurrentCostAtMost(card, 3)).Select(card => card.InstanceId), 0));
            steps.Add(new L12ActivationSelectionStep
            {
                Kind = "unused-slot", Text = "选择该军团活跃登场的位置", ValidChoices = EmptySlots(player).ToList(),
                MinChoose = 1, MaxChoose = 1, SkipWhenPreviousStepEmpty = true,
            });
        }
        else return false;
        if (steps.Count == 0 || steps[0].ValidChoices.Count == 0) return false;
        var result = BeginPendingActivationSequence(candidate.Controller, source, "trigger-declaration", steps, candidate.CandidateId);
        unavailable = !result.Accepted;
        return result.Accepted;
    }

    private static L12ActivationSelectionStep TriggerStep(string kind, string text, IEnumerable<string> choices,
        int min, int max = 1) => new()
    {
        Kind = kind, Text = text, ValidChoices = choices.ToList(), MinChoose = min, MaxChoose = max,
        IsResponsePresentationTarget = kind is "field-legion" or "enemy-legion" or "covered-counter",
    };

    private void CompleteTriggerDeclaration(L12PendingActivation activation)
    {
        var candidate = State.PendingTriggerStackCandidates.FirstOrDefault(item => item.CandidateId == activation.TriggerCandidateId);
        if (candidate is null) { AdvanceTriggerBatches(); return; }
        if (!CanDeclareFreshSetCounterTacticTrigger(candidate))
        {
            MarkFreshSetCounterCandidateConsumed(candidate);
            CleanupPublicTriggerReservation(candidate);
            State.PendingTriggerStackCandidates.Remove(candidate);
            AddFreshSetCounterLifecycleEvent("ability-rejected", candidate,
                $"〈{candidate.SourceName}〉已不再是可发动的盖伏来源；未支付费用且效果未入栈");
            AdvanceTriggerBatches();
            return;
        }
        var source = FindAuthoritativeCard(candidate.SourceInstanceId)
            ?? candidate.SourceSnapshot ?? CreatePlayerCard(candidate.SourceCardId, candidate.SourceInstanceId, candidate.Controller);
        // A completed public declaration may use a short internal stack label for routing.
        // Response presentation must use the card's resolved trigger segment instead.
        candidate.Data["responseUsesTriggerEffectText"] = "true";
        SetResponsePresentationTargets(candidate.Data, activation.ResponsePresentationTargetIds);
        if (candidate.Trigger == "enter" && (candidate.SourceCardId is
            "S01-0408" or "S02-0513" or "S02-0518" or "S02-0520"))
            CaptureResponsePublicTargetSnapshot(candidate.Data, activation.ResponsePresentationTargetIds);
        BeginTriggeredPaidCostCapture(candidate, source);
        try
        {
            CompleteTriggerDeclarationCore(candidate, activation);
        }
        finally
        {
            if (candidate.Data.GetValueOrDefault("declaration-complete") == "true")
                AddTriggeredPaidCostPresentation(candidate);
            EndTriggeredPaidCostCapture(candidate);
        }
    }

    private bool CounterTacticsAreDisabled()
        => State.TurnSerial < State.CounterTacticsDisabledUntilTurnSerial;

    private void CompleteTriggerDeclarationCore(L12TriggerCandidate candidate, L12PendingActivation activation)
    {
        if (!TryPreparePrideMasterSurchargeCommit(candidate, activation)) return;
        if (TryCompletePublicTriggerDeclaration(candidate, activation))
        {
            if (!candidate.Data.ContainsKey(PrideMasterSurchargeCommitBarrier)) return;
            if (!State.PendingTriggerStackCandidates.Contains(candidate)
                || candidate.Data.GetValueOrDefault("declaration-complete") != "true")
            {
                candidate.Data.Remove(PrideMasterSurchargeCommitBarrier);
                return;
            }
            if (!TryCommitPreparedPrideMasterSurcharge(candidate, activation)) return;
            AdvanceTriggerBatches();
            return;
        }
        var declared = activation.DeclaredTargets.ToList();
        if (candidate.SourceCardId == "S02-0516" && candidate.Trigger == "attack")
        {
            var mode = activation.DeclaredValues.GetValueOrDefault("mode", []).SingleOrDefault();
            candidate.Data["declaredMode"] = mode ?? "mode:none";
            if (mode == "mode:use")
            {
                var player = State.Players[candidate.Controller];
                var source = FindOnField(player, candidate.SourceInstanceId, out _, out _);
                var costId = activation.DeclaredValues.GetValueOrDefault("hannibalCost", []).SingleOrDefault();
                var ownId = activation.DeclaredValues.GetValueOrDefault("hannibalOwn", []).SingleOrDefault();
                var enemyId = activation.DeclaredValues.GetValueOrDefault("hannibalEnemy", []).SingleOrDefault();
                var power = player.Morale.FirstOrDefault(card => card.InstanceId == costId && card.IsGodPower && !card.Tapped);
                var own = FindOnField(player, ownId, out _, out _);
                var enemy = DeclaredEnemyTarget(candidate.Controller, enemyId);
                if (source is null || power is null || own is null || enemy is null)
                {
                    State.PendingTriggerStackCandidates.Remove(candidate);
                    AddEvent("ability-rejected", candidate.Controller,
                        "汉尼拔的来源、费用对象或目标已失效；未消耗神力且效果未进入堆叠");
                    AdvanceTriggerBatches();
                    return;
                }
                power.Tapped = true;
                candidate.Data["hannibalOwn"] = own.InstanceId;
                candidate.Data["hannibalEnemy"] = enemy.InstanceId;
                AddEvent("cost", candidate.Controller, "汉尼拔消耗1神力", source);
            }
            declared.Clear();
        }
        else if (candidate.SourceCardId == "S01-0305")
        {
            var player = State.Players[candidate.Controller];
            var costValues = activation.DeclaredValues.GetValueOrDefault("graveCost", [])
                .Concat(activation.DeclaredValues.GetValueOrDefault("graveCostCopies", [])).ToArray();
            var slot = activation.DeclaredValues.GetValueOrDefault("entrySlot", []).SingleOrDefault();
            if (!L12StructuredCardRules.TryResolveGraveCostDeclaration(player, costValues, 4,
                    string.Empty, legionOnly: false, out var costs, out _)
                || costs.Any(card => card.InstanceId == candidate.SourceInstanceId)
                || slot is null
                || !EmptySlots(player).Contains(slot, StringComparer.OrdinalIgnoreCase))
            {
                State.PendingTriggerStackCandidates.Remove(candidate);
                AddEvent("ability-rejected", candidate.Controller,
                    "勇士比约恩声明的墓地费用或登场位置已失效；未支付费用且效果未进入堆叠");
                AdvanceTriggerBatches();
                return;
            }
            if (!PayMasterDamageCostAndCanContinue(candidate.Controller, 1, "勇士比约恩阵亡效果")) return;
            MoveGraveToLibraryBottom(player, costs);
            candidate.Data["declaredGraveOrder"] = string.Join('|', costs.Select(card => card.InstanceId));
            candidate.Data["declaredSlot"] = slot;
            candidate.Data["bjornCostsPrepaid"] = "true";
            AddEvent("cost", candidate.Controller,
                $"勇士比约恩对主宰造成1点伤害，并将墓地{costs.Length}张实体卡牌依声明顺序置于牌库底部，合计视为4张作为阵亡效果费用");
            declared.Clear();
        }
        if (!TryCommitPreparedPrideMasterSurcharge(candidate, activation)) return;
        candidate.Data["declaredTargets"] = string.Join('|', declared);
        if (candidate.SourceCardId == "S01-0420"
            && candidate.Trigger == "reaction"
            && declared.Count == 1)
        {
            var compositeDeclaration = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["costTarget"] = [declared[0]],
            };
            var composite = CompositeFirstSegmentData("trigger:S01-0420:reaction", compositeDeclaration);
            foreach (var pair in composite) candidate.Data[pair.Key] = pair.Value;
            var declaredSource = FindAuthoritativeCard(candidate.SourceInstanceId)
                ?? candidate.SourceSnapshot;
            if (declaredSource is not null)
                RefreshDeclaredPresentationSceneId(candidate, declaredSource);
        }
        if (candidate.SourceCardId == "S01-0017"
            && candidate.Trigger == "reaction"
            && declared.Count == 1)
        {
            DeclarePresentationBranch(candidate.Data, "last-stand-response", "mode",
                declared[0] == "mode:all" ? "mode:all" : "mode:single");
            var declaredSource = FindAuthoritativeCard(candidate.SourceInstanceId)
                ?? candidate.SourceSnapshot;
            if (declaredSource is not null)
                RefreshDeclaredPresentationSceneId(candidate, declaredSource);
        }
        candidate.Data["declaration-complete"] = "true";
        AdvanceTriggerBatches();
    }

    private bool RequiresPrideMasterSurcharge(int controller, L12CardInstance source)
        => L12ActiveDisasterRules.MasterEffectCostsExtraMorale(State.ActiveDisaster?.CardId)
           && source.CardType == "master"
           && !source.IsMasterLegion
           && source.CardId == State.Players[controller].MasterId;

    private L12CardInstance[] CurrentGlobalTroopsPenaltySources(L12PlayerState player)
        => player.Field.SelectMany(row => row).Where(card =>
                card is { CardId: "S02-0523", Hidden: false, OwnerIndex: int owner }
                && (uint)owner < (uint)State.Players.Length && !SameSide(owner, player.PlayerIndex))
            .Cast<L12CardInstance>().ToArray();

    private void RecalculateContinuousTroops()
    {
        foreach (var player in State.Players)
        {
            var trojanHorses = CurrentGlobalTroopsPenaltySources(player).Length;
            var globalModifier = -1000 * trojanHorses;
            var tachibanaDeaths = State.Variant is null
                ? State.Players[OpposingLeader(player.PlayerIndex)].TachibanaDeathFieldCostGrantedTurns?.Count ?? 0
                : State.Players.Where(p => !SameSide(p.PlayerIndex, player.PlayerIndex))
                    .Sum(p => p.TachibanaDeathFieldCostGrantedTurns?.Count ?? 0);
            for (var row = 0; row < player.Field.Length; row++)
            for (var slot = 0; slot < player.Field[row].Length; slot++)
            {
                var card = player.Field[row][slot];
                if (card is null || !IsFieldLegion(card) || !ControlsFieldCard(player.PlayerIndex, card)) continue;
                card.EffectiveProfession = L12StructuredCardRules.EffectiveProfession(card, row);
                card.ContinuousCostModifier = !SameSide(State.ActivePlayer, player.PlayerIndex)
                    ? L12StructuredCardRules.OpponentTurnCostModifier(card.CardId)
                    : 0;
                var masterAura = L12StructuredCardSemantics.MasterFieldAuraRule(player.MasterId);
                if (masterAura?.TargetCardId == card.CardId)
                    card.ContinuousCostModifier += masterAura.CostAdjustment;
                var cityAura = L12StructuredCardSemantics.MasterFieldAuraRule(State.Variant?.CityCards[player.PlayerIndex]?.CardId);
                if (cityAura?.TargetCardId == card.CardId) card.ContinuousCostModifier += cityAura.CostAdjustment;
                if (!card.Hidden) card.ContinuousCostModifier -= tachibanaDeaths;
                var bonus = GetTurnAndPositionContinuousTroops(player, card, row, slot);
                // The only global penalty source here is a face-up opposing Trojan Horse.
                var penalty = globalModifier != 0 && L12StructuredCardRules.HasSummonTurnCounterTacticProtection(card, State.Round)
                    ? 0 : globalModifier;
                L12DerivedStats.ApplyContinuousModifiers(card, bonus, penalty, State.TurnSerial,
                    State.TimedTroopsReductionAbsorptionProtocolEnabled);
            }
        }
    }

    /// <summary>
    /// 统一计算只依赖当前回合、位置与公开场面状态的持续兵力修正。
    /// 这些效果不是“被进攻时”或“进攻时”触发，任何快照、目标校验和效果结算前都必须保持生效。
    /// </summary>
    private IReadOnlyDictionary<string, int> GetTurnAndPositionContinuousTroops(
        L12PlayerState owner, L12CardInstance card, int row, int slot)
    {
        var bonuses = new Dictionary<string, int>(StringComparer.Ordinal);
        void Add(string key, int amount) => bonuses[key] = bonuses.GetValueOrDefault(key) + amount;
        foreach (var sword in card.AttachedCards.Where(attached => attached.CardId == "S02-06S2"))
            Add($"attached:{sword.InstanceId}:king-sword", 1000);
        var starterDisasterBonus = L12StructuredCardRules.StarterDisasterTroopsBonus(
            State.ActiveDisaster?.CardId, card);
        if (starterDisasterBonus != 0)
            Add($"disaster:{State.ActiveDisaster!.InstanceId}:disaster-legion", starterDisasterBonus);
        var isOpponentTurn = State.ActivePlayer != owner.PlayerIndex;
        if (card.CardId == "S01-0204")
            foreach (var guard in card.AttachedCards.Where(attached => attached.CardId == "S01-0212"))
                Add($"attached:{guard.InstanceId}:tomb-guard", 1000);

        if (isOpponentTurn)
        {
            var opponentTurnFrontBonus = row == 0
                ? L12StructuredCardRules.OpponentTurnFrontTroopsBonus(card.CardId)
                : 0;
            if (opponentTurnFrontBonus != 0)
                Add($"self:{card.InstanceId}:opponent-turn-front", opponentTurnFrontBonus);
            if (card.CardId == "S02-0519") Add($"self:{card.InstanceId}:opponent-turn", 2000);
            if (card.CardId == "S01-0203"
                && !owner.Field.SelectMany(fieldRow => fieldRow).Any(fieldCard => fieldCard?.CardId == "S01-0212"))
                Add($"self:{card.InstanceId}:no-tomb-guard", 1000);
        }

        if (State.Variant?.CityCards[owner.PlayerIndex] is { } city
            && L12StructuredCardSemantics.MasterFieldAuraRule(city.CardId) is { } aura && aura.TargetCardId == card.CardId)
            Add($"city:{city.CardId}:{card.CardId}", aura.TroopsAdjustment);
        var masterAura = L12StructuredCardSemantics.MasterFieldAuraRule(owner.MasterId);
        if (masterAura?.TargetCardId == card.CardId)
            Add($"master:{owner.MasterId}:{card.CardId}", masterAura.TroopsAdjustment);

        // 汉尼拔给予同排左右相邻军团的静态兵力修正；多个来源可以叠加。
        foreach (var adjacentSlot in new[] { slot - 1, slot + 1 })
            if ((uint)adjacentSlot < (uint)owner.Field[row].Length && owner.Field[row][adjacentSlot] is { CardId: "S02-0516" } hannibal)
                Add($"adjacent:{hannibal.InstanceId}:hannibal", 1000);

        return bonuses;
    }
}
