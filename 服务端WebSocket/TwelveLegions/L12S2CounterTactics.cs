namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private bool CanUseS2CounterAtStack(string cardId, int playerIndex, L12StackItem top)
    {
        // 权威事件（如「休整卡牌因效果转为活跃」）的响应资格由事件类型决定，
        // 与「是否是卡牌效果激活」无关。以前这里先走特殊响应计划分支，导致
        // 带特殊计划的战术（如〈毒药发作〉S02-0018）根本响应不到 effect-ready —— 玩家报的缺口就是它。
        if (top.Trigger == "authority-event")
        {
            var authorityTiming = ResponseTimingContext(top);
            if (authorityTiming.Trigger != "authority-event" || authorityTiming.Controller == playerIndex)
                return false;
            return AuthorityCounterEventMatches(cardId, authorityTiming.Data.GetValueOrDefault("eventType"),
                authorityTiming.Data);
        }
        if (L12StructuredCardSemantics.UsesSpecialResponsePlan(cardId, "s2-counter"))
            return top.Controller != playerIndex
                && (top.Trigger == "opponent-attack"
                    ? State.PendingDefense?.AttackerPlayer == OpposingLeader(playerIndex)
                    : IsRespondableCardEffectActivation(top));
        var timing = ResponseTimingContext(top);
        if (timing.Trigger != "authority-event" || timing.Controller == playerIndex) return false;
        return AuthorityCounterEventMatches(cardId, timing.Data.GetValueOrDefault("eventType"), timing.Data);
    }

    private static bool AuthorityCounterEventMatches(string cardId, string? eventType,
        IReadOnlyDictionary<string, string> data)
        => cardId switch
        {
            "S02-0015" => eventType == "defense" && data.GetValueOrDefault("action") is "block" or "support",
            "S02-0016" => eventType == "non-hand-entry",
            "S02-0017" => eventType == "effect-hand-add",
            "S02-0018" => eventType == "effect-ready",
            _ => false,
        };

    private void CommitS2CounterResponse(int playerIndex, L12CardInstance response, string targetStackId,
        IReadOnlyDictionary<string, string>? data = null)
    {
        var player = State.Players[playerIndex];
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
            Trigger = "s2-reaction",
            Text = "反击战术效果",
        };
        item.Targets.Add(targetStackId);
        if (data is not null)
            foreach (var pair in data) item.Data[pair.Key] = pair.Value;
        var planId = $"response:{response.CardId}";
        if (L12CompositeEffectPlans.InitialResponseDeclaration(planId) is { } declaration)
        {
            foreach (var pair in CompositeFirstSegmentData(planId, declaration))
                item.Data[pair.Key] = pair.Value;
        }
        State.EffectStack.Add(item);
        AddEvent("response", playerIndex, $"{player.Name}发动〈{response.Name}〉", response);
        PublishEffectPresentation("effect-response", playerIndex, response, item.Trigger, item.Text, item.Data);
        ObserveDeclaredTacticEffect(item, response);
        State.ResponseWindow = CreateResponseWindow(playerIndex);
        OfferResponse();
    }

    private void ResolveS2CounterEffect(L12StackItem item)
    {
        if (AtomicFlowKey(item) is "cosmos-yin-reveal" or "cosmos-yin-buff")
        {
            if (AtomicFlowKey(item) == "cosmos-yin-reveal") ResolveS2CosmosYin(item);
            else ResolveS2CosmosYinBuff(item);
            return;
        }
        if (L12StructuredCardSemantics.UsesSpecialResponsePlan(item.SourceCardId, "s2-counter"))
        {
            // Compatibility for a checkpoint created before the segmented response plan.
            ResolveS2CosmosYin(item);
            return;
        }
        var target = TargetAuthorityStackItem(item);
        var affectedPlayer = int.TryParse(item.Data.GetValueOrDefault("affectedPlayer"), out var declaredAffected)
            && declaredAffected is >= 0 and <= 1 ? declaredAffected : target?.Controller ?? -1;
        if (affectedPlayer < 0) { FinishStackItem(item); return; }
        var affected = State.Players[affectedPlayer];

        switch (AtomicFlowKey(item))
        {
            case "地主的胁迫":
            case "landlord-coercion":
            {
                // 理查作用于整次进攻，地主只作用于本次防守声明。等该声明重新验明有效后
                // 再统一收费，避免跳过其余响应或在费用不足时重新收一次单费。
                // 同目标的在栈反击仅决定是否延后，计数只在本张实际结算时增加。
                if (target is not null && State.PendingDefense is { } defense
                    && target.Data.GetValueOrDefault("richardExtraResolved") != "true"
                    && (defense.RichardDefenseTaxActive || LandlordExtraDiscards(target) > 0
                        || State.EffectStack.Any(other => other != item && !other.Negated
                            && other.SourceCardId == item.SourceCardId && other.Trigger == item.Trigger
                            && TargetAuthorityStackItem(other) == target)))
                {
                    target.Data["landlordExtraDiscards"] = (LandlordExtraDiscards(target) + 1).ToString();
                    FinishStackItem(item);
                    return;
                }
                if (target is null)
                {
                    RecordTargetSettlementFailure(item, item.Targets.FirstOrDefault(),
                        "原抵挡/支援权威事件已经离开堆叠");
                    FinishStackItem(item);
                    return;
                }
                var excluded = target.Data.GetValueOrDefault("blockIds", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var handChoices = affected.Hand.Where(card => !excluded.Contains(card.InstanceId)).ToList();
                var choices = handChoices.Select(card => card.InstanceId).ToList();
                choices.Add("decline");
                var actionLabel = target.Data.GetValueOrDefault("action") == "support" ? "支援" : "抵挡";
                var consequences = handChoices.ToDictionary(card => card.InstanceId,
                    card => $"弃置〈{card.Name}〉，本次{actionLabel}继续有效。",
                    StringComparer.OrdinalIgnoreCase);
                consequences["decline"] = $"不弃置手牌，本次{actionLabel}无效。";
                CreatePrompt(affectedPlayer, "discard-or-decline", "地主的胁迫：额外弃置1张手牌，否则本次抵挡/支援无效",
                    choices, 1, 1, "card-effect", item.StackItemId, isPrivate: true,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-landlord-extra-discard", ["targetStackId"] = target.StackItemId,
                            ["choiceMode"] = "instant", ["decline"] = "放弃抵挡/支援",
                        },
                        new("地主的胁迫",
                            $"对方发动〈地主的胁迫〉，要求你为本次{actionLabel}额外弃置1张未用于{actionLabel}的手牌，否则本次{actionLabel}无效。",
                            "请选择一张其余手牌弃置，或选择“放弃抵挡/支援”。",
                            L12PromptWaitingAction.CardSelection, consequences)));
                return;
            }
            case "破败仪式":
            case "ruined-ritual":
            {
                var mode = CompositeDeclared(item, "mode").SingleOrDefault();
                if (mode == "mode:discard")
                {
                    var selected = CompositeDeclared(item, "handTarget").SingleOrDefault();
                    if (selected is not null && affected.Hand.Any(card => card.InstanceId == selected))
                        MoveHandToGrave(affected, selected, causedByEffect: true);
                    else RecordTargetSettlementFailure(item, selected, "已选择的匿名对象不再位于对方手牌中");
                    FinishStackItem(item);
                    return;
                }
                var entered = target is null ? null : FindOnField(affected, target.SourceInstanceId, out _, out _);
                if (mode == "mode:suppress" && target is not null
                    && target.Data.GetValueOrDefault("eventType") == "non-hand-entry"
                    && entered is not null && IsAuthoritativeFieldLegion(entered)
                    && !IsProtectedFromCounterTactics(target))
                {
                    target.Data["suppressEnter"] = "true";
                    AddTimedModifier(entered, -3000, 0, State.TurnSerial, "破败仪式");
                }
                else RecordResolutionFailure(item, IsProtectedFromCounterTactics(target ?? item)
                    ? "登场军团不受反击战术效果影响"
                    : "原登场事件或对应的场上军团已失效，无法无效登场效果或减少兵力");
                FinishStackItem(item);
                return;
            }
            case "粮草掠夺":
            case "supply-plunder-return":
            {
                var selectedId = CompositeDeclared(item, "handTarget").SingleOrDefault();
                var selected = affected.Hand.FirstOrDefault(card => card.InstanceId == selectedId);
                if (selected is not null)
                {
                    ResetCardForPrivateZone(selected);
                    L12LibraryOps.PutOnTop(affected, CardOwner(selected, affected), [selected]);
                    AddEvent("return", item.Controller, "〈粮草掠夺〉将盲选的1张对方手牌返回所有者牌库顶部");
                    AttachLastLibraryReturnFact(CardOwner(selected, affected).PlayerIndex, "top", 1, false);
                }
                else RecordTargetSettlementFailure(item, selectedId, "已选择的匿名对象不再位于对方手牌中");
                FinishStackItem(item);
                return;
            }
            case "supply-plunder-draw":
                if (!Draw(State.Players[item.Controller], 1)) SetWinner(OpposingLeader(item.Controller), "〈粮草掠夺〉抽牌时牌库为空");
                FinishStackItem(item);
                return;
            case "毒药发作":
            case "poison-negate":
                if (target is not null) NegateEffectReadyBatch(target);
                else RecordTargetSettlementFailure(item, item.Targets.FirstOrDefault(), "原转活跃权威事件已经离开堆叠");
                FinishStackItem(item);
                return;
            case "poison-discard":
                if (affected.Hand.Count == 0) { FinishStackItem(item); return; }
                var poisonChoices = affected.Hand.ToArray();
                CreatePrompt(affectedPlayer, "hand-card", "毒药发作：弃置1张手牌",
                    poisonChoices.Select(card => card.InstanceId), 1, 1, "card-effect", item.StackItemId,
                    isPrivate: true,
                    data: WithPromptNarrative(
                        new Dictionary<string, string> { ["action"] = "s2-poison-discard" },
                        new("毒药发作",
                            "〈毒药发作〉的强制弃牌效果正在结算，受影响的玩家必须弃置1张手牌。",
                            "请选择1张手牌弃置；本次没有拒绝选项。",
                            L12PromptWaitingAction.CardSelection,
                            poisonChoices.ToDictionary(card => card.InstanceId,
                                card => $"弃置〈{card.Name}〉，并完成〈毒药发作〉的强制弃牌。",
                                StringComparer.OrdinalIgnoreCase))));
                return;
            default:
                FinishStackItem(item);
                return;
        }
    }

    private void ResolveS2CosmosYin(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        if (player.Library.Count == 0)
        {
            SetWinner(OpposingLeader(item.Controller), "〈乾坤·阴〉展示牌库顶部时牌库为空");
            RecordResolutionFailure(item, "展示牌库顶部时牌库为空",
                "牌库为空，无法展示牌库顶部卡牌");
            FinishStackItem(item);
            return;
        }

        var revealed = player.Library[0];
        AddPresentationEvent("reveal", item.Controller,
            $"〈乾坤·阴〉展示牌库顶部的〈{revealed.Name}〉", "S02-0106", "top-card", revealed);
        if (revealed.CardType != "legion" || !L12StructuredCardRules.HasFaction(player, revealed, "tianting") || !L12StructuredCardRules.CurrentCostAtMost(revealed, 3))
        {
            player.Library.RemoveAt(0);
            player.Library.Add(revealed);
            DeclarePresentationBranch(item.Data, "cosmos-yin-reveal", "revealMode", "mode:return");
            item.Data.Remove("presentationSceneId");
            AddEvent("return", item.Controller, $"〈{revealed.Name}〉置于牌库底部", revealed);
            AttachLastLibraryReturnFact(item.Controller, "bottom", 1, true);
            FinishStackItem(item);
            return;
        }

        player.Library.RemoveAt(0);
        ResetCardForPrivateZone(revealed);
        player.Graveyard.Add(revealed);
        DeclarePresentationBranch(item.Data, "cosmos-yin-reveal", "revealMode", "mode:hit");
        item.Data.Remove("presentationSceneId");
        item.Data["bonusTroops"] = revealed.Troops.ToString();
        item.Data["bonusCost"] = revealed.CurrentCost.ToString();
        AddEvent("discard", item.Controller, $"〈乾坤·阴〉从牌库弃置〈{revealed.Name}〉", revealed);
        FinishStackItem(item);
    }

    private void ResolveS2CosmosYinBuff(L12StackItem item)
    {
        var targetId = CompositeDeclared(item, "buffTarget").SingleOrDefault();
        var target = FindOnField(State.Players[item.Controller], targetId, out _, out _);
        if (target is not null && IsFieldLegion(target))
        {
            _ = int.TryParse(item.Data.GetValueOrDefault("bonusTroops"), out var troops);
            _ = int.TryParse(item.Data.GetValueOrDefault("bonusCost"), out var cost);
            if (CounterTacticCanAffect(item, target))
                AddTimedModifier(target, troops, cost, State.TurnSerial, "乾坤·阴");
        }
        else RecordTargetSettlementFailure(item, targetId, "所选我方军团已离场或不再是军团");
        FinishStackItem(item);
    }

    private L12StackItem? TargetAuthorityStackItem(L12StackItem response)
    {
        var timing = DeclaredResponseTimingTarget(response);
        return timing?.Trigger == "authority-event" ? timing : null;
    }

    private void NegateEffectReadyBatch(L12StackItem target)
    {
        target.Negated = true;
        var originStackId = target.Data.GetValueOrDefault("originStackId");
        if (string.IsNullOrWhiteSpace(originStackId)) return;
        foreach (var sibling in State.EffectStack.Concat(State.DeferredEffectStack))
        {
            if (sibling.Trigger == "authority-event"
                && sibling.Data.GetValueOrDefault("eventType") == "effect-ready"
                && sibling.Data.GetValueOrDefault("originStackId") == originStackId)
                sibling.Negated = true;
        }
    }

    private bool ContinueS2CounterEffect(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        var action = prompt.Data.GetValueOrDefault("action");
        if (action is null || !action.StartsWith("s2-", StringComparison.Ordinal)) return false;
        var target = State.EffectStack.FirstOrDefault(candidate => candidate.StackItemId == prompt.Data.GetValueOrDefault("targetStackId"));

        switch (action)
        {
            case "s2-cosmos-yin-target":
            {
                var targetLegion = FindOnField(State.Players[prompt.PlayerIndex], chosen[0], out _, out _);
                if (targetLegion is not null)
                {
                    _ = int.TryParse(prompt.Data.GetValueOrDefault("bonusTroops"), out var troops);
                    _ = int.TryParse(prompt.Data.GetValueOrDefault("bonusCost"), out var cost);
                    if (CounterTacticCanAffect(item, targetLegion))
                        AddTimedModifier(targetLegion, troops, cost, State.TurnSerial, "乾坤·阴");
                }
                FinishStackItem(item);
                return true;
            }
            case "s2-landlord-extra-discard":
                if (chosen[0] == "decline")
                {
                    DeclarePresentationBranch(item.Data, "landlord-coercion", "mode", "mode:invalidate");
                    item.Data.Remove("presentationSceneId");
                    if (target is not null) target.Data["invalid"] = "true";
                    else RecordTargetSettlementFailure(item, item.Targets.FirstOrDefault(),
                        "原抵挡/支援权威事件已经离开堆叠");
                }
                else
                {
                    if (MoveHandToGrave(State.Players[prompt.PlayerIndex], chosen[0], causedByEffect: true))
                    {
                        DeclarePresentationBranch(item.Data, "landlord-coercion", "mode", "mode:discard");
                        item.Data.Remove("presentationSceneId");
                    }
                    else
                    {
                        DeclarePresentationBranch(item.Data, "landlord-coercion", "mode", "mode:invalidate");
                        item.Data.Remove("presentationSceneId");
                        if (target is not null) target.Data["invalid"] = "true";
                        RecordTargetSettlementFailure(item, chosen[0],
                            "所选额外弃置手牌已离开手牌区，本次抵挡/支援无效");
                    }
                }
                FinishStackItem(item);
                return true;
            case "s2-poison-discard":
                if (!MoveHandToGrave(State.Players[prompt.PlayerIndex], chosen[0], causedByEffect: true))
                    RecordTargetSettlementFailure(item, chosen[0], "所选手牌已离开手牌区，无法执行强制弃置");
                FinishStackItem(item);
                return true;
            default:
                return false;
        }
    }
}
