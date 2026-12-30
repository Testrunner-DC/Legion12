namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private const string ActivePaymentSelectionInvalidError = "选择的支付资源已失效或数量不正确";

    // 〈信仰狂热者〉只能触发卡面明确写有“消耗士气”的主宰效果。“返还士气”、
    // 神力、符文、主动休整以及需要既成攻防/位移参照的时点效果都不在此列。
    // 显式列出 22 张可构筑主宰与 6 张主神，避免新增能力因通用费用函数而被默认纳入。
    private static readonly IReadOnlyDictionary<string, string[]> FaithZealotAbilityIdsByMaster =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["S01-01M1"] = ["drawCycle"],
            ["S01-01M2"] = [],
            ["S01-02M1"] = [],
            ["S01-02M3"] = ["medjedDebuff"],
            ["S01-03M1"] = ["valkyrieRecover"],
            ["S01-03M2"] = ["lokiCycle", "lokiHeal"],
            ["S01-04M1"] = ["amaterasuKill"],
            ["S01-04M2"] = ["frontBuff", "kusanagi"],
            ["S02-01M1"] = [],
            ["S03-01M1"] = [],
            ["S02-02M1"] = [],
            ["S02-03M1"] = ["thorCharge"],
            ["S02-04M1"] = [],
            ["S02-05M1"] = [],
            ["S02-05M2"] = [],
            ["S02-06M1"] = [],
            ["S02-06M2"] = [],
            ["ST01-M1"] = [],
            ["ST02-M1"] = ["horusRevive"],
            ["ST03-M1"] = [],
            ["ST04-M1"] = [],
            ["ST05-M1"] = [],
            ["ST06-M1"] = [],
            ["S01-01D1"] = [],
            ["S01-02D1"] = ["sunTopThree", "sunBottomEnemy"],
            ["S01-03D1"] = ["valhallaRecover"],
            ["S01-04D1"] = ["yomiSweep"],
            ["S02-05D1"] = [],
            ["S02-06D1"] = [],
        };

    private L12AbilityView[] GetFaithZealotEligibleAbilities(string masterId)
    {
        if (!FaithZealotAbilityIdsByMaster.TryGetValue(masterId, out var eligibleIds)) return [];
        var views = GetAbilities(masterId).ToDictionary(view => view.Id, StringComparer.OrdinalIgnoreCase);
        return eligibleIds.Where(views.ContainsKey).Select(id => views[id]).ToArray();
    }

    private bool IsFaithZealotEligibleAbility(string masterId, string ability)
        => FaithZealotAbilityIdsByMaster.TryGetValue(masterId, out var eligibleIds)
            && eligibleIds.Contains(ability, StringComparer.OrdinalIgnoreCase)
            && GetAbilities(masterId).Any(view => view.Id.Equals(ability, StringComparison.OrdinalIgnoreCase));

    private bool TryGetIsisVictorySource(L12PlayerState player, out L12CardInstance? osiris, out string error)
    {
        osiris = player.Graveyard.FirstOrDefault(card => card.CardId == "S01-02M2");
        var completed = CanopicRelicIdsInRelicZone(player).Count;
        if (player.MasterId == "S01-02M1" && completed >= 5 && osiris is not null)
        {
            error = string.Empty;
            return true;
        }
        error = "需要伊西斯、墓地的复苏的奥西里斯与5种已完成的卡诺匹斯圣物";
        return false;
    }

    private CommandResult BeginActiveAbility(int playerIndex, L12Command command)
    {
        var player = State.Players[playerIndex];
        var ability = command.Ability ?? string.Empty;
        if (!ControlsFieldCard(playerIndex, FindOnField(player, command.CardInstanceId, out _, out _)))
            return CommandResult.Reject("不能发动队友控制的牌");
        var source = FindOnField(player, command.CardInstanceId, out _, out _)
            ?? (player.Relic?.InstanceId == command.CardInstanceId ? player.Relic : null)
            ?? player.ExtraRelics.FirstOrDefault(card => card.InstanceId == command.CardInstanceId)
            ?? player.SpecialZones.Trials.FirstOrDefault(card => card.InstanceId == command.CardInstanceId)
            ?? player.Graveyard.FirstOrDefault(card => card.InstanceId == command.CardInstanceId
                && IsRegisteredGraveyardActiveAbilitySource(card, ability))
            ?? player.Graveyard.FirstOrDefault(card => card.InstanceId == command.CardInstanceId
                && card.CardId == "S01-02M2" && ability == "isisVictory");
        source ??= City(playerIndex, command.CardInstanceId);
        if (source is not null && City(playerIndex, source.InstanceId) is not null)
        {
            if (source.Tapped) return CommandResult.Reject("主城已休整，无法发动其他效果");
            if (!GetAbilities(source.CardId).Any(view => view.Id == ability && !view.TriggerOnly))
                return CommandResult.Reject("该主城没有此主动效果");
        }
        source ??= OpenNezhaToken(player, command.CardInstanceId);
        if (source is null && ability == "destroyInfiltrator"
            && FindPublicCard(command.CardInstanceId, out _) is { CardId: "S01-0004" } infiltrator)
            source = infiltrator;
        if (source is null && player.Morale.FirstOrDefault(card => card.InstanceId == command.CardInstanceId) is { } morale)
        {
            var identity = _catalog.MoraleIdentities.ForFaction(player.Faction);
            source = CreateCard(morale.IsGodPower && identity.GodPowerCardId is { } powerId
                ? powerId
                : identity.CanonicalCardId, ability == "godPowerDraw" ? morale.InstanceId : $"faction-{playerIndex}");
        }
        if (source is null && command.CardInstanceId is not null
            && (command.CardInstanceId == player.MasterId || command.CardInstanceId == $"master-{playerIndex}"))
        {
            source = CreateCard(player.MasterId, $"master-{playerIndex}");
            source.Tapped = player.MasterTapped;
        }
        if (source is null && command.CardInstanceId == $"faction-{playerIndex}")
        {
            var identity = _catalog.MoraleIdentities.ForFaction(player.Faction);
            var moraleId = ability == "godPowerDraw" && identity.GodPowerCardId is { } powerId
                ? powerId
                : identity.CanonicalCardId;
            if (moraleId is not null)
                source = CreateCard(moraleId, $"faction-{playerIndex}");
        }
        if (source is null) return CommandResult.Reject("主动效果来源不在我方公开区域");
        var previousSnapshot = _activePaidCostSnapshot;
        _activePaidCostSnapshot = CaptureActivePaidCostSnapshot(playerIndex, source);
        try
        {
            return BeginActiveAbilityWithSource(playerIndex, player, source, ability, command);
        }
        finally
        {
            _activePaidCostSnapshot = previousSnapshot;
        }
    }

    private CommandResult BeginActiveAbilityWithSource(int playerIndex, L12PlayerState player,
        L12CardInstance source, string ability, L12Command command)
    {
        if (L12StructuredCardSemantics.MasterAbilityGateFailureReason(
                player, source.CardId, ability) is { } masterGateReason)
            return CommandResult.Reject(masterGateReason);
        if (L12StructuredCardRules.IsActiveRestAbility(source.CardId, ability)
            && IsActiveRestSourceRested(player, source))
            return CommandResult.Reject($"{source.Name}必须为活跃状态");
        if (ability != "discardHolyLock" && source.AttachedCards.Any(card => card.CardId == "S02-0013"))
            return CommandResult.Reject("该圣物被〈神圣伽锁〉叠放，当前无法使用");
        if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)
            && !MatchesPendingFreeMasterActivation(playerIndex, source, ability))
            return CommandResult.Reject("该效果本回合已经发动");
        if (NezhaUnavailable(player, source, ability) is { } nezhaError)
            return CommandResult.Reject(nezhaError);
        if (ability == "nezhaSash")
        {
            OfferSashCost(playerIndex);
            return CommandResult.Ok();
        }
        if (ability == "nezhaReveal" || NezhaTokenAbility(ability))
            return CommitActiveAbility(playerIndex, source, ability, null);
        if (TryBeginFaithZealotFreeMasterDeclaration(playerIndex, source, ability) is { } freeDeclaration)
            return freeDeclaration;

        if (EvaluateSingleActiveSelection(player, source, ability) is { } selection)
            return BeginSingleActiveSelection(playerIndex, source, ability, selection);
        return TryBeginStarterRemainingActiveAbility(playerIndex, source, ability)
                    ?? TryBeginPublicActiveDeclaration(playerIndex, source, ability)
                    ?? TryBeginS2UniversalActiveAbility(playerIndex, source, ability)
                    ?? TryBeginS2FactionActiveAbility(playerIndex, source, ability)
                    ?? TryBeginS1ExtendedActiveAbility(playerIndex, source, ability)
                    ?? CommitActiveAbility(playerIndex, source, ability, command.CardInstanceIds?.FirstOrDefault());
    }

    private static bool IsActiveRestSourceRested(L12PlayerState player, L12CardInstance source)
        => IsBodySource(player, source)
            ? player.MasterTapped
            : source.Tapped;

    private CommandResult PromptActiveTarget(int playerIndex, L12CardInstance source, string ability,
        string[] choices, string text, bool isCostSelection, bool isResponsePresentationTarget)
        => BeginPendingActivation(playerIndex, source, ability, choices, text,
            isCostSelection: isCostSelection,
            isResponsePresentationTarget: isResponsePresentationTarget);

    private CommandResult? TryBeginFaithZealotFreeMasterDeclaration(int playerIndex, L12CardInstance source,
        string ability)
    {
        if (!MatchesPendingFreeMasterActivation(playerIndex, source, ability)) return null;
        switch ((source.CardId, ability))
        {
            case ("S01-02M3", "medjedDebuff"):
            {
                var targets = PublicLegions(State.Players[OpposingLeader(playerIndex)]).Select(card => card.InstanceId).ToList();
                if (targets.Count == 0) return CommandResult.Reject("对方战场没有可选择的军团");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep
                    {
                        Kind = "option", DeclarationKey = "mode",
                        Text = "梅杰德（信仰狂热者）：选择降低兵力的幅度；士气与额外休整陵墓守卫的消耗均被忽视",
                        ValidChoices = ["mode:normal", "mode:strong"], MinChoose = 1, MaxChoose = 1,
                        ChoiceLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["mode:normal"] = "对方1张军团本回合兵力-1000",
                            ["mode:strong"] = "对方1张军团本回合兵力-3000",
                        },
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "active-target", DeclarationKey = "target",
                        Text = "梅杰德：选择本回合降低兵力的对方军团",
                        ValidChoices = targets, MinChoose = 1, MaxChoose = 1,
                        IsResponsePresentationTarget = true,
                    },
                ]);
            }
            default:
                return null;
        }
    }

    private void CommitPromptedActiveAbility(L12Prompt prompt, List<string> chosen)
    {
        var player = State.Players[prompt.PlayerIndex];
        var sourceId = prompt.Data["sourceId"];
        if (prompt.Data.GetValueOrDefault("preResponseMoraleFlip") == "true")
        {
            var sourceCardId = prompt.Data.GetValueOrDefault("sourceCardId") ?? string.Empty;
            var ability = prompt.Data.GetValueOrDefault("ability") ?? string.Empty;
            var isOlympus = ability == "olympusMoraleFlip" && sourceCardId is "S02-05C1" or "S02-05C1A";
            var isDivinity = ability == "divinityFlipMorale" && sourceCardId == "S02-05D1";
            var targetId = chosen.SingleOrDefault();
            if ((!isOlympus && !isDivinity) || targetId is null
                || !prompt.ValidChoices.Contains(targetId, StringComparer.OrdinalIgnoreCase)
                || !player.Morale.Any(card => card.InstanceId == targetId && CanFlipMoraleToGodPower(card)))
            {
                AddEvent("effect-failed", prompt.PlayerIndex,
                    "已支付的翻转士气效果在入栈前失去原目标；费用和使用次数不返还");
                return;
            }
            var flipSource = isDivinity && sourceCardId == player.MasterId
                ? CreateActiveMasterSource(player, sourceId)
                : sourceId == $"faction-{prompt.PlayerIndex}"
                    ? CreateCard(sourceCardId, sourceId)
                    : FindAuthoritativeCard(sourceId);
            if (flipSource is null)
            {
                AddEvent("effect-failed", prompt.PlayerIndex,
                    "已支付的翻转士气效果在入栈前失去来源；费用和使用次数不返还");
                return;
            }
            var data = new Dictionary<string, string>
            {
                ["ability"] = ability,
                ["target"] = targetId,
            };
            if (prompt.Data.TryGetValue(PaidCostSummaryDataKey, out var paidCostSummary))
                data[PaidCostSummaryDataKey] = paidCostSummary;
            foreach (var key in new[] { PaidCardStateFactSequencesDataKey, PaidCardStateFactInstanceIdsDataKey })
                if (prompt.Data.TryGetValue(key, out var paidStateFacts)) data[key] = paidStateFacts;
            SetResponsePresentationTargets(data, [targetId]);
            CaptureResponsePublicTargetSnapshot(data, [targetId]);
            PushEffect(prompt.PlayerIndex, flipSource, "active",
                isDivinity ? "主神效果" : "阵营效果", data: data);
            return;
        }
        var source = City(player.PlayerIndex, sourceId) ?? FindOnField(player, sourceId, out _, out _)
            ?? (player.Relic?.InstanceId == sourceId ? player.Relic : null)
            ?? player.ExtraRelics.FirstOrDefault(card => card.InstanceId == sourceId)
            ?? (prompt.Data["sourceCardId"] == player.MasterId ? CreateCard(player.MasterId, sourceId) : null);
        if (source is null) return;
        var result = CommitActiveAbility(prompt.PlayerIndex, source, prompt.Data["ability"], chosen[0]);
        if (!result.Accepted) AddEvent("ability-rejected", prompt.PlayerIndex, result.Error ?? "主动效果发动失败");
    }

    private void BeginPreResponseMoraleFlipTargetChoice(int playerIndex, L12CardInstance source, string ability)
    {
        var choices = State.Players[playerIndex].Morale
            .Where(card => CanFlipMoraleToGodPower(card))
            .Select(card => card.InstanceId).ToArray();
        if (choices.Length == 0)
        {
            AddEvent("effect-failed", playerIndex,
                "已支付的翻转士气效果在入栈前没有合法士气对象；费用和使用次数不返还");
            return;
        }
        var data = new Dictionary<string, string>
        {
            ["sourceId"] = source.InstanceId,
            ["sourceCardId"] = source.CardId,
            ["ability"] = ability,
            ["preResponseMoraleFlip"] = "true",
        };
        // The original payment snapshot is still in scope here; carry its receipt across
        // the target prompt so the later stack push reports the payment already made.
        AddActivePaidCostPresentation(playerIndex, source, data);
        CreatePrompt(playerIndex, "target-morale", $"{source.Name}：选择要翻转的1张士气，确认后开放响应",
            choices, 1, 1, "active-ability", data: data);
    }

    private static bool IsRegisteredGraveyardActiveAbilitySource(L12CardInstance card, string ability)
        => L12StructuredCardSemantics.MasterAbilityGate(card.CardId, ability) is not null;

    private static bool IsLegalGraveyardActiveAbilitySource(L12PlayerState player, L12CardInstance card,
        string ability)
        => IsRegisteredGraveyardActiveAbilitySource(card, ability)
            && L12StructuredCardSemantics.MasterAbilityGateFailureReason(
                player, card.CardId, ability) is null;

    private static string ActiveAbilityUsageKey(string sourceInstanceId, string sourceCardId, string ability)
        => L12ActiveUsageRules.UsageKey(sourceInstanceId, sourceCardId, ability);

    private string[] ActiveAbilityReservedResourceIds(L12PlayerState player, L12CardInstance source, string ability,
        string? target, bool reserveInternalCosts)
    {
        // 荷鲁斯的混合费用由 PendingActivation 把玩家点选的精确资源通过
        // selectedResourceIds 交给本提交器；这里不能再把任意前两项误当成保留资源。
        if (ability == "horusRevive") return [];
        if (L12StructuredCardSemantics.IsMedjed(source.CardId) && ability == "medjedDebuff")
        {
            var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            return declared.Length == 3 && declared[0] == "mode:strong" ? [declared[1]] : [];
        }
        if (reserveInternalCosts && L12StructuredCardSemantics.IsIsis(source.CardId) && ability == "isisCanopic")
            return (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries).Take(3).ToArray();
        return [];
    }

    private string? ValidatePublicActiveDeclarationBeforePayment(int playerIndex, L12CardInstance source, string ability, string? target)
    {
        if (ability == "extendedRange" && L12StructuredCardSemantics.HasBackRowExtendedRangeActive(source.CardId))
            return ExtendedRangeSourceUnavailableReason(State.Players[playerIndex], source);
        if (ValidateStarterRemainingActiveDeclaration(playerIndex, source, ability, target) is { } starterError)
            return starterError;
        var player = State.Players[playerIndex];
        var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
        switch ((source.CardId, ability))
        {
            case ("S01-02C1", "sunDraw") when player.Hand.Count > 3:
                return "我方手牌需不高于3张";
            case ("S01-0317", "gramReady") when !source.Tapped:
                return "神剑格拉墨需为休整";
            case ("S01-02D1", "sunBottomEnemy")
                when DeclaredEnemyTarget(playerIndex, target,
                    card => card.Troops <= 4000 && !L12SpecialDeckRules.IsDerivedSpecialCard(card)) is null:
                return "目标不再合法";
            case ("S01-01M2", "mengpoMorale"):
                if (player.Morale.Count >= State.Players[OpposingLeader(playerIndex)].Morale.Count
                    || declared.Length != 1 || !player.Hand.Any(card => card.InstanceId == declared[0]))
                    return "孟婆的士气条件或弃牌费用已失效";
                break;
            case ("S01-02D1", "sunTopThree"):
                if (declared.Length != 1 || declared[0] != "mode:none"
                    && !player.Graveyard.Any(card => card.InstanceId == declared[0]
                        && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")
                        && CanEnterHandOrLibrary(card)))
                    return "众神之乡声明的墓地回收目标已失效";
                break;
            case ("S01-02M1", "isisCanopic"):
            {
                if (declared.Length != 5 || declared.Take(3).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 3
                    || declared.Take(3).Any(id => !PublicLegions(player).Any(card => card.InstanceId == id && card.CardId == "S01-0212"))
                    || !player.Graveyard.Any(card => card.InstanceId == declared[3]
                        && card.Name.Contains("卡诺匹斯", StringComparison.Ordinal) && card.CardType == "artifact"
                        && !CanopicRelicIsPresent(player, card.CardId))
                    || declared[4] is not ("mode:draw" or "mode:heal"))
                    return "伊西斯选择的陵墓守卫、卡诺匹斯圣物或奖励选项已失效";
                break;
            }
            case ("S01-04M1", "amaterasuReady"):
                if (declared.Length is < 1 or > 3
                    || !player.Hand.Any(card => card.InstanceId == declared[0])
                    || declared.Skip(1).Distinct(StringComparer.OrdinalIgnoreCase).Count() != declared.Length - 1
                    || declared.Skip(1).Any(id => !player.Morale.Any(card => card.InstanceId == id && card.Tapped)))
                    return "天照大神声明的弃牌费用或士气目标已失效";
                break;
        }
        return null;
    }

    private CommandResult CommitActiveAbility(int playerIndex, L12CardInstance source, string ability, string? target,
        bool? useTombGuards = null, IReadOnlyCollection<string>? selectedResourceIds = null,
        IReadOnlyCollection<string>? selectedReturnIds = null)
    {
        var previousSnapshot = _activePaidCostSnapshot;
        var rollback = CaptureActiveResourceRollback(State.Players[playerIndex]);
        _activePaidCostSnapshot = CaptureActivePaidCostSnapshot(playerIndex, source);
        try
        {
            var result = CommitActiveAbilityCore(playerIndex, source, ability, target, useTombGuards,
                selectedResourceIds, selectedReturnIds);
            if (!result.Accepted) RestoreActiveResourceRollback(State.Players[playerIndex], rollback);
            return result;
        }
        finally
        {
            _activePaidCostSnapshot = previousSnapshot;
        }
    }

    private sealed record ActiveResourceRollback(
        int TemporaryMorale,
        int MasterMoraleWaiverCredit,
        bool MasterTapped,
        IReadOnlyDictionary<L12MoraleCard, bool> MoraleTapped,
        IReadOnlyDictionary<L12CardInstance, bool> PublicCardTapped);

    private ActiveResourceRollback CaptureActiveResourceRollback(L12PlayerState player)
    {
        var publicCards = player.Field.SelectMany(row => row).OfType<L12CardInstance>()
            .Concat(player.Relic is null ? [] : [player.Relic])
            .Concat(player.ExtraRelics)
            .Concat(player.Resolving)
            .Concat(State.Variant?.CityCards[player.PlayerIndex] is { } city ? [city] : Array.Empty<L12CardInstance>())
            .Distinct()
            .ToDictionary(card => card, card => card.Tapped);
        return new ActiveResourceRollback(player.TemporaryMorale, player.MasterMoraleWaiverCredit,
            player.MasterTapped, player.Morale.Distinct().ToDictionary(card => card, card => card.Tapped), publicCards);
    }

    private static void RestoreActiveResourceRollback(L12PlayerState player, ActiveResourceRollback rollback)
    {
        player.TemporaryMorale = rollback.TemporaryMorale;
        player.MasterMoraleWaiverCredit = rollback.MasterMoraleWaiverCredit;
        player.MasterTapped = rollback.MasterTapped;
        foreach (var pair in rollback.MoraleTapped) pair.Key.Tapped = pair.Value;
        foreach (var pair in rollback.PublicCardTapped) pair.Key.Tapped = pair.Value;
    }

    private CommandResult CommitActiveAbilityCore(int playerIndex, L12CardInstance source, string ability, string? target,
        bool? useTombGuards = null, IReadOnlyCollection<string>? selectedResourceIds = null,
        IReadOnlyCollection<string>? selectedReturnIds = null)
    {
        var player = State.Players[playerIndex];
        if (TryCommitTrialAdvanceActivation(playerIndex, source, ability) is { } trialAdvanceResult)
            return trialAdvanceResult;
        var onceKey = ActiveAbilityUsageKey(source.InstanceId, source.CardId, ability);
        if (TryCommitFreeMasterActivation(playerIndex, source, ability, target) is { } freeResult)
            return freeResult;
        if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability))
            return CommandResult.Reject("该效果本回合已经发动");
        if (ValidatePublicActiveDeclarationBeforePayment(playerIndex, source, ability, target) is { } declarationError)
            return CommandResult.Reject(declarationError);
        var moraleQuote = QuoteActiveMorale(player, source, ability, target);
        var disasterMasterSurcharge = moraleQuote.Surcharge;
        var baseMoraleCost = moraleQuote.BaseCost;
        var masterMoraleWaived = moraleQuote.Waived;
        var moraleCost = moraleQuote.Total;
        var returnCost = GetActiveAbilityReturnMoraleCost(player, source, ability, target);
        var requireActiveReturn = ActiveReturnRequiresActiveMorale(source, ability);
        var reservedResourceIds = ActiveAbilityReservedResourceIds(player, source, ability, target,
            reserveInternalCosts: disasterMasterSurcharge > 0);
        if (L12StructuredCardSemantics.IsMedjed(source.CardId) && ability == "medjedDebuff" && reservedResourceIds.Length > 0)
        {
            var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var guard = PublicLegions(player).FirstOrDefault(card => card.InstanceId == reservedResourceIds[0]
                && card.CardId == "S01-0212" && !card.Tapped);
            if (declared.Length != 3 || guard is null || DeclaredEnemyTarget(playerIndex, declared[2]) is null)
                return CommandResult.Reject("梅杰德为兵力-3000效果选择的陵墓守卫或目标已失效");
        }
        if (returnCost > 0 && ValidateActiveReturnPrepayment(playerIndex, source, ability, target) is { } returnError)
            return CommandResult.Reject(returnError);
        var declaredReturnIds = selectedReturnIds?.ToArray();
        if (returnCost > 0 && declaredReturnIds is null
            && NeedsManualReturnMoraleSelection(player, returnCost, requireActiveReturn))
        {
            CreateReturnMoralePrompt(playerIndex, returnCost, "active-return-choice", null,
                new Dictionary<string, string>
                {
                    ["sourceId"] = source.InstanceId, ["sourceCardId"] = source.CardId, ["ability"] = ability,
                    ["target"] = target ?? string.Empty,
                }, requireActiveReturn);
            return CommandResult.Ok();
        }
        if (returnCost > 0 && declaredReturnIds is null)
            declaredReturnIds = player.Morale.Where(card => !requireActiveReturn || !card.Tapped)
                .OrderByDescending(card => card.Tapped).Take(returnCost).Select(card => card.InstanceId).ToArray();
        if (declaredReturnIds is not null
            && !CanReturnSelectedMoraleById(player, declaredReturnIds, returnCost, requireActiveReturn))
            return CommandResult.Reject("选择的返还士气已失效或数量不正确");
        var excludedResourceIds = (declaredReturnIds ?? [])
            .Concat(reservedResourceIds).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        // 记录本次主动效果是否实际返还了足够的士气。触发资格只看来源
        // 是否为主宰以及单次返还数量，不按具体主宰卡名分支。
        var moraleReturnedByMasterEffect = 0;
        // 奥林匹斯阵营效果支付后还要从同一士气区选择翻转目标。只要存在多种
        // 支付结果，支付对象就会影响效果结果，必须让玩家先点击真正要消耗的资源。
        var forceManualResourcePayment = ability == "olympusMoraleFlip"
            && ActiveResourceCountExcluding(player, excludedResourceIds) > moraleCost;
        if (disasterMasterSurcharge > 0 && ActiveResourceCountExcluding(player, excludedResourceIds) < moraleCost)
            return CommandResult.Reject("〈傲慢之罪〉使主宰效果额外需要消耗1士气");
        if (moraleCost > 0 && (reservedResourceIds.Length > 0 || disasterMasterSurcharge > 0)
            && selectedResourceIds is null
            && !NeedsManualOrdinaryResourcePayment(player, moraleCost, excludedResourceIds))
        {
            selectedResourceIds = SelectAutomaticOrdinaryResourcePaymentIds(player, moraleCost, excludedResourceIds);
        }
        if (moraleCost > 0 && useTombGuards is null && selectedResourceIds is null
            && (forceManualResourcePayment
                || NeedsManualOrdinaryResourcePayment(player, moraleCost, excludedResourceIds)))
        {
            var paymentData = new Dictionary<string, string>
            {
                ["sourceId"] = source.InstanceId, ["sourceCardId"] = source.CardId, ["ability"] = ability,
                ["target"] = target ?? string.Empty,
            };
            if (declaredReturnIds is not null) paymentData["returnIds"] = string.Join('|', declaredReturnIds);
            CreateResourcePaymentPrompt(playerIndex, moraleCost, "active-morale-choice", null, paymentData,
                excludedResourceIds, allowCancel: true);
            return CommandResult.Ok();
        }
        if (selectedResourceIds is not null
            && !CanConsumeSelectedResources(player, moraleCost, selectedResourceIds, excludedResourceIds))
            return CommandResult.Reject(ActivePaymentSelectionInvalidError);
        var returnPrepaid = false;
        if (declaredReturnIds is not null)
        {
            if (!ReturnSelectedMoraleById(player, declaredReturnIds, returnCost, requireActiveReturn))
                return CommandResult.Reject("选择的返还士气已失效或数量不正确");
            if (source.CardType == "master" && returnCost >= 4)
                moraleReturnedByMasterEffect = returnCost;
            returnPrepaid = true;
        }
        if (selectedResourceIds is not null)
        {
            if (!TryConsumeSelectedResources(player, moraleCost, selectedResourceIds, excludedResourceIds))
                return CommandResult.Reject(ActivePaymentSelectionInvalidError);
            // 下层各阵营效果仍通过统一 ConsumeMorale 申报费用；以临时士气作为一次性预付凭证，避免重复扣费。
            player.TemporaryMorale += moraleCost;
        }
        player.MasterMoraleWaiverCredit = masterMoraleWaived ? baseMoraleCost : 0;
        bool ConsumeMorale(int cost) => useTombGuards switch
        {
            true => TryConsumeMorale(player, cost, preferTombGuards: true, allowTombGuards: true),
            false => TryConsumeMorale(player, cost, preferTombGuards: false, allowTombGuards: false),
            _ => TryConsumeMorale(player, cost),
        };
        bool ReturnMoraleCost(int cost, bool requireActive = false)
        {
            if (returnPrepaid && cost == returnCost && requireActive == requireActiveReturn)
            {
                returnPrepaid = false;
                return true;
            }
            var returned = requireActive ? ReturnActiveMorale(player, cost) : ReturnMorale(player, cost);
            if (returned && source.CardType == "master" && cost >= 4)
                moraleReturnedByMasterEffect = cost;
            return returned;
        }
        switch (ability)
        {
            case "isisVictory" when source.CardId is "S01-02M1" or "S01-02M2":
            {
                if (!TryGetIsisVictorySource(player, out var osiris, out var error))
                    return CommandResult.Reject(error);
                SetWinner(playerIndex, "复苏的奥西里斯登场，达成伊西斯特殊胜利");
                AddEvent("special-victory", playerIndex, "〈复苏的奥西里斯〉替换〈伊西斯〉登场，达成特殊胜利", osiris!);
                return CommandResult.Ok();
            }
            case "nezhaReveal" when source.CardId == Nezha:
                if (player.SpecialZones.NezhaToken is not { Hidden: true } token || !ReturnMoraleCost(3))
                    return CommandResult.Reject("需要背面叠放的衍生卡与3张士气");
                target = token.InstanceId;
                break;
            case "nezhaRing" when source.CardId == Ring:
            case "nezhaSpear" when source.CardId == Spear:
                if (NezhaUnavailable(player, source, ability) is { } tokenError) return CommandResult.Reject(tokenError);
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            case "drawCycle" when source.CardId == "S01-01M1":
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要消耗 1 张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "nonLethal" when source.CardId == "S01-01M1":
                if (!ReturnMoraleCost(4)) return CommandResult.Reject("需要返还 4 张士气");
                RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "frontBuff" when source.CardId == "S01-04M2":
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要消耗 1 张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "kusanagi" when source.CardId == "S01-04M2":
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要消耗 2 张活跃士气");
                break;
            case "addMorale" when source.CardId == "S01-0109":
                if (source.Tapped) return CommandResult.Reject("白起必须为活跃状态");
                source.Tapped = true; break;
            case "searchBrothers" when source.CardId == "S01-0105":
                if (source.Tapped) return CommandResult.Reject("刘备必须为活跃状态");
                if (!returnPrepaid && !CanReturnMorale(player, 1)) return CommandResult.Reject("需要返还 1 张士气");
                source.Tapped = true; if (!ReturnMoraleCost(1)) return CommandResult.Reject("需要返还 1 张士气"); break;
            case "artifactDraw" when source.CardId == "S01-0117":
                if (source.Tapped) return CommandResult.Reject("山河社稷图必须为活跃状态");
                if (!ReturnMoraleCost(1, requireActive: true)) return CommandResult.Reject("需要返还 1 张活跃士气");
                source.Tapped = true; break;
            case "artifactSearch" when source.CardId == "S01-0117":
            {
                if (source.Tapped) return CommandResult.Reject("山河社稷图必须为活跃状态");
                var discard = player.Hand.FirstOrDefault(card => card.InstanceId == target);
                if (discard is null) return CommandResult.Reject("弃置费用不在手牌中");
                source.Tapped = true; player.Hand.Remove(discard); ResetCardForPrivateZone(discard); player.Graveyard.Add(discard);
                AddEvent("cost", playerIndex, $"弃置 {discard.Name} 支付山河社稷图费用", discard); break;
            }
            case "kusanagiDebuff" or "kusanagiStrong" when source.CardId == "S01-0417":
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要消耗 1 张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "discardHolyLock" when source.AttachedCards.Any(card => card.CardId == "S02-0013"):
                if (!ConsumeMorale(3)) return CommandResult.Reject("需要消耗3张活跃士气");
                break;
            case "factionAddActive" when source.CardId == "S01-01C1":
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要消耗 2 张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "factionDrawMove" when source.CardId == "S01-04C1":
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要消耗 2 张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability); break;
            default:
            {
                var result = TryCommitS2UniversalActiveAbility(playerIndex, source, ability, target, onceKey, returnPrepaid)
                    ?? TryCommitStarterRemainingActiveAbility(playerIndex, source, ability, target, onceKey)
                    ?? TryCommitS2FactionActiveAbility(playerIndex, source, ability, target, onceKey, useTombGuards)
                    ?? TryCommitS1ExtendedActiveAbility(playerIndex, source, ability, target, onceKey, useTombGuards, returnPrepaid)
                    ?? CommandResult.Reject("该卡没有此主动效果");
                if (!result.Accepted || disasterMasterSurcharge == 0) return result;
                if (!ConsumeMorale(disasterMasterSurcharge))
                    return CommandResult.Reject("〈傲慢之罪〉使主宰效果额外需要消耗1士气");
                return result;
            }
        }
        if (disasterMasterSurcharge > 0 && !ConsumeMorale(disasterMasterSurcharge))
            return CommandResult.Reject("〈傲慢之罪〉使主宰效果额外需要消耗1士气");
        var data = new Dictionary<string, string> { ["ability"] = ability };
        if (!string.IsNullOrWhiteSpace(target)) data["target"] = target;
        var activeCompositePlan = (source.CardId, ability) switch
        {
            (Nezha, "nezhaReveal") or (Ring, "nezhaRing") or (Spear, "nezhaSpear")
                => $"active:{source.CardId}:{ability}",
            ("S01-0105", "searchBrothers") => "active:S01-0105:searchBrothers",
            ("S01-0117", "artifactDraw") => "active:S01-0117:artifactDraw",
            ("S01-0117", "artifactSearch") => "active:S01-0117:artifactSearch",
            ("S01-01M1", "drawCycle") => "active:S01-01M1:drawCycle",
            _ => null,
        };
        if (activeCompositePlan is not null)
            foreach (var pair in CompositeFirstSegmentData(activeCompositePlan,
                         new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                data[pair.Key] = pair.Value;
        PushEffect(playerIndex, source, "active", "主动效果", data: data);
        if (moraleReturnedByMasterEffect > 0)
            RegisterMasterEffectMoraleReturn(playerIndex, source, moraleReturnedByMasterEffect);
        return CommandResult.Ok();
    }

    private CommandResult RetryActiveMoralePaymentAfterRejectedSelection(L12Prompt prompt,
        L12CardInstance source, IReadOnlyCollection<string> selectedReturnIds, CommandResult failure)
    {
        if (!string.Equals(failure.Error, ActivePaymentSelectionInvalidError, StringComparison.Ordinal))
            return failure;
        var player = State.Players[prompt.PlayerIndex];
        var ability = prompt.Data.GetValueOrDefault("ability") ?? string.Empty;
        var target = prompt.Data.GetValueOrDefault("target");
        if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)
            || ValidatePublicActiveDeclarationBeforePayment(prompt.PlayerIndex, source, ability, target) is not null)
            return failure;

        var quote = QuoteActiveMorale(player, source, ability, target);
        var reserved = ActiveAbilityReservedResourceIds(player, source, ability, target,
            reserveInternalCosts: quote.Surcharge > 0);
        var excluded = selectedReturnIds.Concat(reserved)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (quote.Total <= 0 || ActiveResourceCountExcluding(player, excluded) < quote.Total)
            return failure;

        var paymentData = new Dictionary<string, string>
        {
            ["sourceId"] = source.InstanceId,
            ["sourceCardId"] = source.CardId,
            ["ability"] = ability,
            ["target"] = target ?? string.Empty,
            ["retryReason"] = "上次选择的支付资源已失效，请重新选择或取消发动",
        };
        if (selectedReturnIds.Count > 0) paymentData["returnIds"] = string.Join('|', selectedReturnIds);
        CreateResourcePaymentPrompt(prompt.PlayerIndex, quote.Total, "active-morale-choice", null,
            paymentData, excluded, allowCancel: true);
        return CommandResult.Ok();
    }

    private CommandResult? TryCommitFreeMasterActivation(int playerIndex, L12CardInstance source, string ability, string? target)
    {
        if (!MatchesPendingFreeMasterActivation(playerIndex, source, ability)) return null;
        var free = State.FreeMasterActivation!;

        var player = State.Players[playerIndex];
        var legalAbility = IsFaithZealotEligibleAbility(player.MasterId, ability);
        State.FreeMasterActivation = null;
        if (!legalAbility) return CommandResult.Reject("信仰狂热者选择的主宰效果已不合法");
        if (ValidateFaithZealotFreeMasterDeclaration(playerIndex, source, ability, target) is { } declarationError)
            return CommandResult.Reject(declarationError);

        var data = new Dictionary<string, string>
        {
            ["ability"] = ability,
            ["freeMasterActivation"] = "true",
            ["freeMasterSource"] = free.SourceInstanceId,
        };
        if (!string.IsNullOrWhiteSpace(target)) data["target"] = target;
        if (L12StructuredCardSemantics.IsMedjed(source.CardId) && ability == "medjedDebuff")
        {
            DeclarePresentationBranch(data, "medjed-debuff", "mode",
                (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault());
            // 用户 2026-11-27：响应提示要写出「扣兵力打的是谁」。声明阶段就在权威侧解析出卡名，
            // 提示侧只读该展示串（提示构建不允许做权威查询）。
            var declaredMedjed = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            if (declaredMedjed.Length >= 2 && DeclaredEnemyTarget(playerIndex, declaredMedjed[1]) is { } medjedTarget)
                data["responseTargetSummary"] = "〈" + medjedTarget.Name + "〉";
        }
        var (compositePlan, declared) = FaithZealotCompositeDeclaration(source.CardId, ability, target);
        string[]? publicTargets = null;
        if (compositePlan is not null)
        {
            foreach (var pair in CompositeFirstSegmentData(compositePlan, declared)) data[pair.Key] = pair.Value;
            publicTargets = CompositeFirstSegmentTargets(compositePlan, declared);
        }
        // 无视消耗不免除宣告本身带来的限制。
        if (source.CardId == "S02-03M1" && ability == "thorCharge") player.MasterCannotHeal = true;
        PushEffect(playerIndex, source, "active", "由〈信仰狂热者〉无视消耗触发的主宰效果",
            publicTargets, data);
        AddEvent("effect", playerIndex, $"〈信仰狂热者〉无视全部消耗触发〈{source.Name}〉的主宰效果，且不计入使用次数", source);
        return CommandResult.Ok();
    }

    private string? ValidateFaithZealotFreeMasterDeclaration(int playerIndex, L12CardInstance source,
        string ability, string? target)
    {
        var player = State.Players[playerIndex];
        var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
        switch ((source.CardId, ability))
        {
            case ("S01-01M1", "drawCycle"):
            case ("S01-03M2", "lokiCycle"):
                return declared.Length == 0 ? null : "所选主宰效果不需要目标";
            case ("S01-03M2", "lokiHeal"):
                return ValidateFixedGraveEffectDeclaration(player, declared, 2)
                    ? null : "洛基声明的墓地回库对象已失效";
            case ("S01-02M3", "medjedDebuff"):
                return declared.Length == 2 && declared[0] is "mode:normal" or "mode:strong"
                    && DeclaredEnemyTarget(playerIndex, declared[1]) is not null
                    ? null : "梅杰德选择的幅度或对方军团已失效";
            case ("S01-03M1", "valkyrieRecover"):
            {
                if (declared.Length != 3 || declared.Take(2).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 2
                    || !declared.Take(2).Contains(declared[2], StringComparer.OrdinalIgnoreCase))
                    return "瓦尔基里的墓地卡牌选择不完整";
                return declared.Take(2).All(id => player.Graveyard.Any(card => card.InstanceId == id
                        && CanEnterHandOrLibrary(card)))
                    ? null : "瓦尔基里声明的墓地卡牌已失效";
            }
            case ("S01-04M1", "amaterasuKill"):
            {
                var debuff = declared.Length == 2 ? DeclaredEnemyTarget(playerIndex, declared[0]) : null;
                var kill = declared.Length == 2 && declared[1] != "mode:none"
                    ? DeclaredEnemyTarget(playerIndex, declared[1], card => L12StructuredCardRules.ProjectedCurrentCostAtMost(card,
                        card.InstanceId == debuff?.InstanceId ? -1 : 0, 0))
                    : null;
                var hasRequiredKill = debuff is not null && PublicLegions(State.Players[OpposingLeader(playerIndex)])
                    .Any(card => L12StructuredCardRules.ProjectedCurrentCostAtMost(card,
                        card.InstanceId == debuff.InstanceId ? -1 : 0, 0));
                return debuff is not null && (kill is not null
                        || declared[1] == "mode:none" && !hasRequiredKill)
                    ? null : "天照大神声明的费用降低或击杀目标已失效";
            }
            case ("S01-04M2", "frontBuff"):
                return declared.Length == 1 && PublicFactionLegions(player, "gaotianyuan")
                    .Any(card => card.InstanceId == declared[0])
                    ? null : "须佐之男选择的高天原军团已失效";
            case ("S01-04M2", "kusanagi"):
            {
                var (row, slot) = declared.Length == 1 ? ParseSlot(declared[0]) : (-1, -1);
                return player.Relic?.CardId == "S01-0417" && row == 0 && slot is >= 0 and <= 2
                    && player.Field[row][slot] is null
                    ? null : "草薙剑或其前排登场位置已失效";
            }
            case ("S02-03M1", "thorCharge"):
                return declared.Length == 0 && player.Hp <= 3
                    ? null : "雷神索尔需要我方主宰血量不高于3且无需选择目标";
            case ("ST02-M1", "horusRevive"):
            {
                var entry = declared.Length is 2 or 3
                    ? player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[0]
                        && card.CardType == "legion" && card.CurrentTroops <= 2000
                        && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng"))
                    : null;
                return entry is not null && IsDeclaredEntrySlotLegal(player, entry,
                    declared.Length == 3 ? declared[1] : null, declared[^1])
                    ? null : "荷鲁斯声明的墓地军团或登场位置已失效";
            }
            case ("S01-02D1", "sunTopThree"):
                return declared.Length == 1 && (declared[0] == "mode:none"
                    || player.Graveyard.Any(card => card.InstanceId == declared[0]
                        && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")
                        && CanEnterHandOrLibrary(card)))
                    ? null : "众神之乡声明的墓地回收目标已失效";
            case ("S01-02D1", "sunBottomEnemy"):
                return declared.Length == 1 && DeclaredEnemyTarget(playerIndex, declared[0],
                        card => card.Troops <= 4000 && !L12SpecialDeckRules.IsDerivedSpecialCard(card)) is not null
                    ? null : "众神之乡选择的对方军团已失效";
            case ("S01-03D1", "valhallaRecover"):
                return declared.Length == 1 && (declared[0] == "mode:none"
                    || player.Graveyard.Any(card => card.InstanceId == declared[0]
                        && L12StructuredCardRules.HasFaction(player, card, "asgard")
                        && CanEnterHandOrLibrary(card)))
                    ? null : "英灵殿声明的墓地回收目标已失效";
            case ("S01-04D1", "yomiSweep"):
            {
                bool ValidTarget(string id, int maximum) => id == "mode:none"
                    || DeclaredEnemyTarget(playerIndex, id, card => L12StructuredCardRules.ProjectedCurrentCostAtMost(card, -1, maximum)) is not null;
                return declared.Length == 2 && ValidTarget(declared[0], 3) && ValidTarget(declared[1], 1)
                    && (declared[0] == "mode:none"
                        || !declared[0].Equals(declared[1], StringComparison.OrdinalIgnoreCase))
                    ? null : "黄泉之门声明的击杀目标已失效";
            }
            default:
                return "信仰狂热者不能触发该主宰效果";
        }
    }

    private static (string? Plan, Dictionary<string, List<string>> Declared) FaithZealotCompositeDeclaration(
        string sourceCardId, string ability, string? target)
    {
        var values = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
        var declared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var plan = (sourceCardId, ability) switch
        {
            ("S01-01M1", "drawCycle") => "active:S01-01M1:drawCycle",
            ("S01-02D1", "sunTopThree") => "active:S01-02D1:sunTopThree",
            ("S01-03D1", "valhallaRecover") => "active:S01-03D1:valhallaRecover",
            ("S01-03M2", "lokiCycle") => "active:S01-03M2:lokiCycle",
            ("S01-04D1", "yomiSweep") => "active:S01-04D1:yomiSweep",
            ("S01-04M1", "amaterasuKill") => "active:S01-04M1:amaterasuKill",
            ("ST02-M1", "horusRevive") => "starter-horus-active",
            _ => null,
        };
        switch ((sourceCardId, ability))
        {
            case ("S01-02D1", "sunTopThree"):
            case ("S01-03D1", "valhallaRecover"):
                declared["recoverMode"] = [values[0] == "mode:none" ? "mode:none" : "mode:recover"];
                declared["graveCard"] = [values[0]];
                break;
            case ("S01-04D1", "yomiSweep"):
                declared["kill3Target"] = [values[0]];
                declared["kill1Target"] = [values[1]];
                break;
            case ("S01-04M1", "amaterasuKill"):
                declared["debuffTarget"] = [values[0]];
                declared["killTarget"] = [values[1]];
                break;
            case ("ST02-M1", "horusRevive"):
                declared["entryCard"] = [values[0]];
                if (values.Length == 3) declared["entryBattlefield"] = [values[1]];
                declared["entrySlot"] = [values[^1]];
                break;
        }
        return (plan, declared);
    }

    private bool MatchesPendingFreeMasterActivation(int playerIndex, L12CardInstance source, string ability)
    {
        var free = State.FreeMasterActivation;
        return free is not null
            && free.Controller == playerIndex
            && source.CardId == State.Players[playerIndex].MasterId
            && free.Ability.Equals(ability, StringComparison.OrdinalIgnoreCase);
    }

    private static int GetActiveAbilityMoraleCost(L12CardInstance source, string ability, string? target = null) => ability switch
    {
        "drawCycle" or "frontBuff" or "kusanagiDebuff" or "kusanagiStrong" or "cleopatraGuard" or "sunDraw"
            or "medjedDebuff" or "valkyrieRecover" or "lokiCycle" or "lokiHeal" or "amaterasuKill" => 1,
        "kusanagi" or "factionAddActive" or "factionDrawMove" or "destroyInfiltrator" or "sunGuard" or "asgardDraw"
            or "gramReady" or "sunTopThree" or "sunBottomEnemy" or "valhallaRecover" or "yomiSweep" => 2,
        "extendedRange" when L12StructuredCardSemantics.ExtendedRangeRule(source.CardId) is { } rangeRule => rangeRule.ConsumeMorale,
        "discardHolyLock" => 3,
        "forgePromotionDiscount" or "forgeReadyOnKill" or "olympusMoraleFlip" => 1,
        "horusRevive" when !HorusUsesTombGuardCostMode(target) => 1,
        "thorCharge" => 2,
        "hippolytaRevive" => 3,
        "factionGainRune" => 2,
        _ => 0,
    };

    private bool ReturnActiveMorale(L12PlayerState player, int count)
    {
        var selected = player.Morale.Where(card => !card.Tapped).Take(count).ToArray();
        if (selected.Length < count) return false;
        return ReturnSelectedMorale(player, selected, requireActive: true);
    }

    private void ResolveActiveEffect(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var source = FindSource(item);
        var ability = item.Data.GetValueOrDefault("ability") ?? string.Empty;
        if (ResolveNezha(item, ability)) return;
        if (TryResolveStarterRemainingActiveEffect(item, source, ability)) return;
        switch (ability)
        {
            case "drawCycle":
                if (AtomicFlowKey(item) == "yangjian-draw")
                {
                    if (!Draw(player, 1)) SetWinner(OpposingLeader(item.Controller), "杨戬效果抽牌时牌库为空");
                    FinishStackItem(item); return;
                }
                if (AtomicFlowKey(item) == "yangjian-return")
                {
                    if (player.Hand.Count == 0) { FinishStackItem(item); return; }
                    CreatePrompt(item.Controller, "card", "选择 1 张手牌放回牌库顶部或底部",
                        player.Hand.Select(card => card.InstanceId), 1, 1, "card-effect", item.StackItemId,
                        data: new Dictionary<string, string>
                        {
                            ["action"] = "yangjian-return-card",
                            ["placementMode"] = "single-top-bottom",
                        });
                    return;
                }
                FinishStackItem(item); return;
            case "nonLethal":
                DamageMasterNonLethalFromEffect(item, OpposingLeader(item.Controller), 1, "杨戬的主宰效果");
                FinishStackItem(item); return;
            case "frontBuff":
                AddGrant(player, $"susano-buff:{item.Data["target"]}"); FinishStackItem(item); return;
            case "kusanagi":
            {
                var sword = player.Relic;
                if (sword?.CardId == "S01-0417")
                {
                    var (row, slot) = ParseSlot(item.Data["target"]);
                    // 保留圣物原本的登场回合；置入前排不是再次召唤，因此不会重新获得召唤失调。
                    DiscardAttachedCards(sword, "被叠放的圣物离开圣物区");
                    player.Relic = null;
                    L12DerivedStats.SetUntilTurnEnd(sword, 5000, int.MaxValue);
                    player.Field[row][slot] = sword;
                    AddEvent("put", item.Controller, "须佐之男将草薙剑置入前排，视为兵力 5000 的【武者】军团", sword);
                }
                FinishStackItem(item); return;
            }
            case "addMorale":
            {
                if (player.FactionMoraleAdditionForbiddenUntilTurn == State.TurnSerial)
                {
                    item.Data["effectResultStatus"] = "failed";
                    AddEvent("effect-failed", item.Controller,
                        "始皇帝 嬴政使本回合无法以阵营效果以外的方式追加士气；白起的主动休整费用不恢复",
                        source is null ? [] : [source]);
                }
                else
                {
                    var added = AddMorale(player, 1, tapped: true);
                    if (added == 0)
                    {
                        item.Data["effectResultStatus"] = "skipped";
                        AddEvent("effect-noop", item.Controller,
                            "士气牌库为空，白起追加休整士气的效果跳过；主动休整费用不恢复",
                            source is null ? [] : [source]);
                    }
                    else AddEvent("effect", item.Controller, "白起从士气牌库追加1张休整的士气",
                        source is null ? [] : [source]);
                }
                FinishStackItem(item); return;
            }
            case "searchBrothers":
            {
                if (AtomicFlowKey(item) == "liubei-shuffle")
                {
                    ShuffleLibrary(player, "刘备检索结算"); FinishStackItem(item); return;
                }
                var choices = player.Library.Where(card => card.CardId is "S01-0106" or "S01-0107").Select(card => card.InstanceId).ToArray();
                if (choices.Length == 0) { AddEvent("reveal", item.Controller, "刘备检索未命中，向对手展示牌库"); FinishStackItem(item); return; }
                CreatePrompt(item.Controller, "search", "选择牌库中 1 张〈关羽〉或〈张飞〉加入手牌", choices, 1, 1,
                    "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "liubei-search" });
                return;
            }
            case "artifactDraw":
                if (!Draw(player, 1))
                {
                    item.Data["effectResultStatus"] = "failed";
                    AddEvent("effect-failed", item.Controller, "山河社稷图效果抽牌时牌库为空",
                        source is null ? [] : [source]);
                    SetWinner(OpposingLeader(item.Controller), "山河社稷图效果抽牌时牌库为空");
                }
                FinishStackItem(item); return;
            case "artifactSearch":
            {
                var top = player.Library.Take(3).ToArray();
                if (top.Length == 0)
                {
                    item.Data["effectResultStatus"] = "skipped";
                    AddEvent("effect-noop", item.Controller, "山河社稷图结算时牌库为空，跳过查看与选择",
                        source is null ? [] : [source]);
                    FinishStackItem(item);
                    return;
                }
                item.Data["shanhe-top"] = string.Join('|', top.Select(card => card.InstanceId));
                var choices = top.Where(card => IsShanheSearchCandidate(player, card)).Select(card => card.InstanceId).ToArray();
                if (choices.Length == 0)
                {
                    AddPresentationEvent("reveal", item.Controller,
                        "山河社稷图检索未命中，向对手展示顶部 3 张牌",
                        "S01-0117", "search-miss", top);
                    BeginAllTopBottomReorder(item, "shanhe", top.Select(card => card.InstanceId),
                        "山河社稷图：排列其余卡牌，并将其全部放回牌库顶部或全部放回牌库底部");
                    return;
                }
                CreatePrompt(item.Controller, "search", "选择其中 1 张【天廷】卡牌加入手牌", choices, 1, 1,
                    "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "shanhe-search-pick" });
                return;
            }
            case "kusanagiDebuff":
            {
                var target = PublicLegions(State.Players[OpposingLeader(item.Controller)])
                    .FirstOrDefault(card => card.InstanceId == item.Data["target"]);
                if (target is not null) target.CostModifier--;
                FinishStackItem(item); return;
            }
            case "kusanagiStrong":
            {
                var target = PublicFactionLegions(player, "gaotianyuan")
                    .FirstOrDefault(card => card.InstanceId == item.Data["target"]);
                if (target is not null) GrantStrongAttack(target);
                FinishStackItem(item); return;
            }
            case "factionAddActive":
                AddMorale(player, 1, tapped: false, fromFactionEffect: true);
                AddEvent("faction-effect", item.Controller, "天廷阵营效果：追加 1 张活跃士气");
                FinishStackItem(item); return;
            case "factionDrawMove":
            {
                if (!Draw(player, 1)) { SetWinner(OpposingLeader(item.Controller), "高天原阵营效果抽牌时牌库为空"); FinishStackItem(item); return; }
                BeginGaotianyuanMoveChoice(item);
                return;
            }
            default:
                if (!TryResolveS2UniversalActive(item, source, ability) && !TryResolveS1ExtendedActive(item, source, ability)
                    && !TryResolveS2FactionActive(item, source, ability)) FinishStackItem(item);
                return;
        }
    }

    private void ContinueYangJianReturn(L12StackItem item, string cardId)
    {
        item.Data["return-card"] = cardId;
        CreatePrompt(item.Controller, "option", "将该手牌放回牌库顶部或底部", ["top", "bottom"], 1, 1,
            "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "yangjian-return-place" });
    }

    private void CompleteYangJianReturn(L12StackItem item, string place)
        => CompleteYangJianReturn(item, item.Data["return-card"], place);

    private void CompleteYangJianReturn(L12StackItem item, string cardId, string place)
    {
        var player = State.Players[item.Controller];
        var card = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == cardId);
        if (card is not null)
        {
            player.Hand.Remove(card);
            ResetCardForPrivateZone(card);
            if (place == "top") player.Library.Insert(0, card); else player.Library.Add(card);
            AddEvent("private-return", item.Controller, $"{card.Name} 返回牌库{(place == "top" ? "顶部" : "底部")}", card);
            AttachLastLibraryReturnFact(item.Controller, place == "top" ? "top" : "bottom", 1, false);
        }
        FinishStackItem(item);
    }

    private void CompleteLiuBeiSearch(L12StackItem item, string cardId)
    {
        var player = State.Players[item.Controller];
        var card = player.Library.FirstOrDefault(candidate => candidate.InstanceId == cardId
            && candidate.CardId is "S01-0106" or "S01-0107");
        if (card is null)
        {
            RecordTargetSettlementFailure(item, cardId, "所选关羽或张飞已离开牌库或不再符合检索条件");
            ShuffleLibrary(player, "刘备检索对象失效");
            FinishStackItem(item);
            return;
        }
        player.Library.Remove(card);
        PubliclyRevealThenAddCardToHandByEffect(player, card, "library",
            $"刘备展示〈{card.Name}〉并加入手牌", $"刘备将{card.Name}加入手牌",
            "S01-0105", "search-hit");
        FinishStackItem(item);
    }

    private void CompleteShanheSearch(L12StackItem item, string cardId)
    {
        var player = State.Players[item.Controller];
        var card = player.Library.FirstOrDefault(candidate => candidate.InstanceId == cardId
            && IsStillInInspectedLibrarySet(item, "shanhe-top", candidate)
            && IsShanheSearchCandidate(player, candidate));
        if (card is null)
        {
            item.Data["effectResultStatus"] = "failed";
            AddEvent("effect-failed", item.Controller, "山河社稷图已选择的牌库卡牌在结算步骤中失效");
        }
        else
        {
            player.Library.Remove(card);
            PubliclyRevealThenAddCardToHandByEffect(player, card, "library",
                $"山河社稷图展示〈{card.Name}〉并加入手牌", $"山河社稷图将{card.Name}加入手牌",
                "S01-0117", "search-hit");
        }
        var remaining = item.Data["shanhe-top"].Split('|').Where(id => id != cardId).ToArray();
        if (remaining.Length == 0) { FinishStackItem(item); return; }
        BeginAllTopBottomReorder(item, "shanhe", remaining,
            "山河社稷图：排列其余卡牌，并将其全部放回牌库顶部或全部放回牌库底部");
    }
}
