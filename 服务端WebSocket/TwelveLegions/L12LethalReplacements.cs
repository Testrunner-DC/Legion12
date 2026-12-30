namespace TwelveLegions.Server;

/// <summary>
/// “即将阵亡”替代的公共声明与代替牌事务。受保护军团从不先离场再复活；
/// 场上代替牌承接原致命阵亡动作，手牌代替牌则执行卡面写明的手牌弃置动作。
/// </summary>
public sealed partial class L12GameEngine
{
    private const string DeclineLethalSubstitution = "decline";
    private const string ImmortalChoice = "immortal";
    private const string SwordChoice = "sword";
    private const string ImmortalLabel = "发动免死，清除本次伤害，本回合兵力变为1000";

    private bool CanReplaceWithImmortal(L12PlayerState controller, L12CardInstance card)
        => FindOnField(controller, card.InstanceId, out var row, out _) is not null
            && HasActiveImmortal(card, row);

    // 只有免死时照常自动结算。与其他替代并存时只能选一项，不能全部放弃。
    // 选择免死仍沿原致死路径结算，战斗双方先锁定决定，再按原兵力计算反击。
    private bool TryOfferImmortalOrPayment(L12PlayerState controller, L12CardInstance card,
        string continuation, string reason, L12DefeatCause? cause = null)
    {
        if (card.CardId is not ("S02-0504" or "S02-0601") || !CanReplaceWithImmortal(controller, card))
            return false;
        if (EffectLethalReplacementPrompt(card.InstanceId) is not null) return true;
        var sword = CanUseLakeLadySword(controller, card);
        if (!sword && !CanUseAchillesLethalReplacement(controller, card)) return false;

        var alternative = sword ? SwordChoice : "yes";
        var payment = sword ? "移除王者之剑代替承受" : "消耗并翻转1神力代替承受";
        var data = new Dictionary<string, string>
        {
            ["cardInstanceId"] = card.InstanceId, ["reason"] = reason,
            ["preservedTroops"] = card.Troops.ToString(), ["preservedTapped"] = card.Tapped ? "true" : "false",
            [alternative] = payment, [ImmortalChoice] = ImmortalLabel,
        };
        if (cause.HasValue) data["defeatCause"] = cause.Value.ToString();
        var prompt = CreatePrompt(controller.PlayerIndex, "option",
            $"〈{card.Name}〉即将阵亡，请选择免死或{payment}。", [ImmortalChoice, alternative],
            1, 1, continuation, isPrivate: false, data: WithPromptNarrative(data,
                new(card.Name, $"〈{card.Name}〉即将因{reason}阵亡。", "必须选择一项替代，另一项保留。",
                    L12PromptWaitingAction.LethalReplacement, new Dictionary<string, string>
                    {
                        [ImmortalChoice] = ImmortalLabel, [alternative] = payment,
                    })));
        AttachPendingLethalTroopsEffectCancellation(card, prompt, reason);
        return true;
    }

    // 同一批次先锁定全部致死对象。逐个处理或从断点继续时，不能按格子顺序
    // 将尚未移入墓地的同批近藤勇列作可弃置的替代牌。
    private IReadOnlyCollection<string>? _lethalBatch;

    private bool WithinLethalBatch(IReadOnlyCollection<string> targets, Func<bool> resolve)
    {
        var previous = _lethalBatch;
        _lethalBatch = targets;
        try { return resolve(); }
        finally { _lethalBatch = previous; }
    }

    // 同批询问各自保留原致死原因、减兵层和击杀来源。其他询问已支付的资源
    // 不能再次选择，也不能让玩家在仍有替代牌时因选中旧选项而直接阵亡。
    private void RefreshSharedLethalChoices()
    {
        if (!State.PendingPrompts.Any(p => p.Continuation == "effect-lethal-replacement")) return;
        foreach (var prompt in State.PendingPrompts.Where(p => p.Continuation == "effect-lethal-replacement").ToArray())
        {
            var index = State.PendingPrompts.IndexOf(prompt);
            if (index < 0) continue;
            var controller = State.Players[prompt.PlayerIndex];
            var card = FindOnField(controller, prompt.Data.GetValueOrDefault("cardInstanceId"), out _, out _);
            if (card is null) continue;
            var kind = prompt.Data.GetValueOrDefault("replacementKind");
            if (kind is null)
            {
                if (card.CardId != "S02-0504" || controller.Morale.Any(m => m.IsGodPower && !m.Tapped))
                    continue;
            }
            else
            {
                var available = CardLethalSubstitutionCandidates(controller, card, kind);
                var spent = prompt.ValidChoices.Where(id => id is not (DeclineLethalSubstitution or ImmortalChoice)
                    && !available.Any(candidate => candidate.InstanceId == id)).ToArray();
                if (spent.Length == 0) continue;
                if (prompt.ValidChoices.Count > spent.Length + 1)
                {
                    State.PendingPrompts[index] = WithoutSpentSubstitutes(prompt, spent);
                    continue;
                }
            }

            // 资源耗尽，若只剩免死就自动结算。先验证配方，不能吞掉损坏的检查点。
            _ = EffectLethalDefeatCause(prompt);
            ValidateEffectLethalTroopsCancellationRecipe(prompt);
            State.PendingPrompts.RemoveAt(index);
            ResolveEffectLethalReplacement(prompt.PlayerIndex, prompt,
                prompt.ValidChoices.Contains(ImmortalChoice) ? ImmortalChoice : kind is null ? "no" : DeclineLethalSubstitution);
        }
    }

    // 已发送的玩家快照引用原选择与文案。替换整个询问，避免回写旧快照。
    private static L12Prompt WithoutSpentSubstitutes(L12Prompt prompt, string[] spent)
    {
        var data = prompt.Data.Where(pair => !spent.Any(id => pair.Key == id
            || pair.Key.StartsWith(id + ":", StringComparison.Ordinal))).ToDictionary();
        if (data.TryGetValue("displayCardIds", out var displayed))
            data["displayCardIds"] = string.Join('|', displayed.Split('|').Except(spent));
        var presentation = prompt.Presentation;
        return new L12Prompt
        {
            PromptId = prompt.PromptId, PlayerIndex = prompt.PlayerIndex, Kind = prompt.Kind, Text = prompt.Text,
            MinChoose = prompt.MinChoose, MaxChoose = prompt.MaxChoose, IsPrivate = prompt.IsPrivate,
            Continuation = prompt.Continuation, StackItemId = prompt.StackItemId,
            ActivationId = prompt.ActivationId, SourceInstanceId = prompt.SourceInstanceId,
            SourceCardId = prompt.SourceCardId, Step = prompt.Step, CreatedRevision = prompt.CreatedRevision,
            Controller = prompt.Controller, Data = data,
            ValidChoices = prompt.ValidChoices.Except(spent).ToList(),
            ChoiceLabels = prompt.ChoiceLabels.Where(pair => !spent.Contains(pair.Key)).ToDictionary(),
            HiddenChoiceMap = prompt.HiddenChoiceMap.Where(pair => !spent.Contains(pair.Key)).ToDictionary(),
            Presentation = presentation is null ? null : new L12PromptPresentation
            {
                Title = presentation.Title, Situation = presentation.Situation, Instruction = presentation.Instruction,
                WaitingSummary = presentation.WaitingSummary, PaymentStatus = presentation.PaymentStatus,
                PaymentSummary = presentation.PaymentSummary, SubmissionConsequence = presentation.SubmissionConsequence,
                ChoiceConsequences = presentation.ChoiceConsequences.Where(pair => !spent.Contains(pair.Key)).ToDictionary(),
            },
        };
    }

    private const string LethalEventProtectionPrefix = "lethal-event-protected:";

    private string CardLethalSubstitutionKey(L12CardInstance protectedCard)
        => $"lethal-substitution:{protectedCard.CardId}:{protectedCard.InstanceId}:{State.TurnSerial}";

    private string PendingCardLethalSubstitutionKey(L12CardInstance protectedCard)
        => $"pending:{CardLethalSubstitutionKey(protectedCard)}";

    private static string CardLethalEventProtectionPrefix(L12CardInstance protectedCard)
        => $"{LethalEventProtectionPrefix}{protectedCard.InstanceId}:";

    private string LethalStateFingerprint(L12CardInstance protectedCard)
    {
        var raw = new System.Text.StringBuilder();
        static void Append(System.Text.StringBuilder builder, string name, string? value)
        {
            builder.Append(name).Append('=').Append(value?.Length ?? -1).Append(':')
                .Append(value).Append(';');
        }

        Append(raw, "cardId", protectedCard.CardId);
        Append(raw, "baseTroops", protectedCard.BaseTroops.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Append(raw, "troops", protectedCard.Troops.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Append(raw, "setTroops", protectedCard.SetTroopsValue?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Append(raw, "setUntil", protectedCard.SetTroopsUntilTurn.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Append(raw, "continuous", protectedCard.ContinuousTroopsModifier.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Append(raw, "continuousGranted", protectedCard.ContinuousTroopsBonusGranted.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Append(raw, "continuousConsumed", protectedCard.ContinuousTroopsBonusConsumed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Append(raw, "continuousPenalty", protectedCard.ContinuousTroopsPenalty.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var modifier in protectedCard.TimedModifiers
                     .Where(entry => entry.TroopsDelta != 0 || entry.ConsumedTroopsBonus != 0)
                     .OrderBy(entry => entry.Source, StringComparer.Ordinal)
                     .ThenBy(entry => entry.ExpiresAfterTurn)
                     .ThenBy(entry => entry.TroopsDelta)
                     .ThenBy(entry => entry.ConsumedTroopsBonus)
                     .ThenBy(entry => entry.OwnerTurnEndExpiry?.Controller)
                     .ThenBy(entry => entry.OwnerTurnEndExpiry?.GrantedTurnSerial)
                     .ThenBy(entry => entry.TroopsLayerId))
        {
            Append(raw, "timedSource", modifier.Source);
            Append(raw, "timedUntil", modifier.ExpiresAfterTurn.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Append(raw, "timedTroops", modifier.TroopsDelta.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Append(raw, "timedConsumed", modifier.ConsumedTroopsBonus.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (modifier.TroopsReduction is not null)
                Append(raw, "timedReduction", TroopsReductionFingerprintData(modifier));
            if (modifier.ReductionConsumedTroopsBonus != 0)
                Append(raw, "timedReductionConsumed", modifier.ReductionConsumedTroopsBonus.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (modifier.OwnerTurnEndExpiry is { } expiry)
            {
                Append(raw, "timedOwner", expiry.Controller.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Append(raw, "timedGranted", expiry.GrantedTurnSerial.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }
        foreach (var layer in protectedCard.ContinuousTroopsBonusLayers.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            Append(raw, "layerSource", layer.Key);
            Append(raw, "layerGranted", layer.Value.Granted.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Append(raw, "layerConsumed", layer.Value.Consumed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (layer.Value.ReductionConsumed != 0)
                Append(raw, "layerReductionConsumed", layer.Value.ReductionConsumed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        // Negative continuous layers keep an aggregate amount in the existing
        // card model. Reuse the authoritative source query as well, so replacing
        // a source with an equal penalty cannot inherit a consumed lethal event.
        if (!L12StructuredCardRules.HasSummonTurnCounterTacticProtection(protectedCard, State.Round))
        {
            foreach (var host in State.Players.Where(player => player.Field.SelectMany(row => row)
                         .Any(card => card?.InstanceId == protectedCard.InstanceId)))
            foreach (var source in CurrentGlobalTroopsPenaltySources(host)
                         .OrderBy(card => card.InstanceId, StringComparer.Ordinal))
                Append(raw, "continuousPenaltySource", source.InstanceId);
        }

        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(raw.ToString())));
    }

    private string CurrentLethalEventProtectionKey(L12CardInstance protectedCard)
        => $"{CardLethalEventProtectionPrefix(protectedCard)}{LethalStateFingerprint(protectedCard)}";

    private bool HasCurrentLethalEventProtection(
        L12PlayerState controller, L12CardInstance protectedCard)
        => controller.UsedAbilities.Contains(CurrentLethalEventProtectionKey(protectedCard));

    private void ReplaceCurrentLethalEventProtection(
        L12PlayerState controller, L12CardInstance protectedCard)
    {
        var prefix = CardLethalEventProtectionPrefix(protectedCard);
        controller.UsedAbilities.RemoveWhere(key => key.StartsWith(prefix, StringComparison.Ordinal));
        controller.UsedAbilities.Add(CurrentLethalEventProtectionKey(protectedCard));
    }

    private string? CardLethalSubstitutionKind(L12PlayerState controller, L12CardInstance protectedCard)
    {
        if (protectedCard.CardId == "S01-0205") return "horemheb-field";
        if (protectedCard.CardId == "S02-0515"
            && FindOnField(controller, protectedCard.InstanceId, out var row, out _) is not null
            && row == 0) return "helen-hand";
        if (State.ActivePlayer != controller.PlayerIndex
            && L12StructuredCardRules.HasFaction(controller, protectedCard, "gaotianyuan")
            && !L12StructuredCardRules.IsStarterKondoReplacementSource(protectedCard.CardId)
            && PublicLegions(controller).Any(card => card.InstanceId != protectedCard.InstanceId
                && L12StructuredCardRules.IsStarterKondoReplacementSource(card.CardId)))
            return "kondo-field-discard";
        return null;
    }

    private L12CardInstance[] CardLethalSubstitutionCandidates(
        L12PlayerState controller, L12CardInstance protectedCard, string kind)
        => kind switch
        {
            "horemheb-field" => PublicLegions(controller)
                .Where(card => card.CardId == "S01-0212" && card.InstanceId != protectedCard.InstanceId)
                .ToArray(),
            "helen-hand" => controller.Hand
                .Where(card => card.CardType == "legion" && card.CardId != "S02-0515")
                .ToArray(),
            "kondo-field-discard" => PublicLegions(controller)
                .Where(card => card.InstanceId != protectedCard.InstanceId
                    && L12StructuredCardRules.IsStarterKondoReplacementSource(card.CardId)
                    && _lethalBatch?.Contains(card.InstanceId) != true)
                .ToArray(),
            _ => [],
        };

    private bool TryOfferCardLethalSubstitution(L12PlayerState controller, L12CardInstance protectedCard,
        string continuation, string reason)
    {
        var kind = CardLethalSubstitutionKind(controller, protectedCard);
        // 近藤勇每次弃置一个独立来源。同一军团本回合再次遭受致命效果或进攻时仍可替代。
        if (kind is null || (kind != "kondo-field-discard"
            && controller.UsedAbilities.Contains(CardLethalSubstitutionKey(protectedCard))))
            return false;
        if (controller.UsedAbilities.Contains(PendingCardLethalSubstitutionKey(protectedCard)))
            return true;
        var candidates = CardLethalSubstitutionCandidates(controller, protectedCard, kind);
        if (candidates.Length == 0) return false;

        controller.UsedAbilities.Add(PendingCardLethalSubstitutionKey(protectedCard));
        var immortal = CanReplaceWithImmortal(controller, protectedCard);
        var fallback = immortal ? ImmortalChoice : DeclineLethalSubstitution;
        var choices = candidates.Select(card => card.InstanceId).Append(fallback).ToArray();
        var data = new Dictionary<string, string>
        {
            ["replacementKind"] = kind,
            ["cardInstanceId"] = protectedCard.InstanceId,
            ["reason"] = reason,
            [fallback] = immortal ? ImmortalLabel : "不发动",
        };
        foreach (var candidate in candidates) data[candidate.InstanceId] = candidate.Name;
        var promptText = kind switch
        {
            "horemheb-field" => $"〈{protectedCard.Name}〉即将阵亡，选择我方1张〈陵墓守卫〉代替承受，或不发动",
            "kondo-field-discard" => $"〈{protectedCard.Name}〉即将阵亡，是否弃置我方〈近藤勇〉代替承受？",
            _ => $"〈{protectedCard.Name}〉即将阵亡，弃置手牌中1张其他军团代替承受，或不发动",
        };
        var consequences = candidates.ToDictionary(
            candidate => candidate.InstanceId,
            candidate => kind switch
            {
                "helen-hand" => $"弃置手牌中的〈{candidate.Name}〉，代替〈{protectedCard.Name}〉承受本次致命结果。",
                _ => $"让〈{candidate.Name}〉代替〈{protectedCard.Name}〉承受本次致命结果。",
            },
            StringComparer.OrdinalIgnoreCase);
        if (immortal)
            promptText = $"〈{protectedCard.Name}〉即将阵亡，请选择免死或{kind switch
            {
                "helen-hand" => "弃置手牌中的其他军团",
                "kondo-field-discard" => "弃置我方〈近藤勇〉",
                _ => "让〈陵墓守卫〉代替阵亡",
            }}。";
        consequences[fallback] = immortal ? ImmortalLabel : $"不发动致命代替，继续结算〈{protectedCard.Name}〉的原致命结果。";
        var prompt = CreatePrompt(controller.PlayerIndex, "option", promptText,
            choices, 1, 1, continuation, isPrivate: kind == "helen-hand",
            data: WithPromptNarrative(data,
                new(protectedCard.Name, $"〈{protectedCard.Name}〉即将因{reason}阵亡，你可以选择1张符合条件的军团代替承受。",
                    immortal ? "必须选择免死或一张代替牌，只结算所选项。" : "请选择代替承受的军团，或选择“不发动”继续结算原致命结果。",
                    L12PromptWaitingAction.LethalReplacement, consequences)));
        prompt.Data["lethalEventId"] = $"lethal-event:{prompt.PromptId}:{protectedCard.InstanceId}";
        AttachPendingLethalTroopsEffectCancellation(protectedCard, prompt, reason);
        return true;
    }

    private bool ResolveEffectCardLethalSubstitution(
        L12PlayerState controller, L12CardInstance protectedCard, L12Prompt prompt, string choice,
        L12DefeatCause defeatCause)
    {
        controller.UsedAbilities.Remove(PendingCardLethalSubstitutionKey(protectedCard));
        if (choice is DeclineLethalSubstitution or ImmortalChoice) return false;
        var kind = prompt.Data.GetValueOrDefault("replacementKind");
        var cancellation = HasAnyLethalTroopsCancellationRecipeData(prompt)
            ? ReadValidatedLethalTroopsEffectCancellation(prompt, protectedCard) : null;
        if (!TryApplyCardLethalSubstitution(controller, protectedCard, kind, choice,
                prompt.Data.GetValueOrDefault("reason", "阵亡"), deferFieldDeath: false, out var defeatedInstanceId,
                defeatCause: defeatCause))
            return false;
        if (defeatedInstanceId is not null)
            ResolveAttachedCardLethalKillSources(prompt, defeatedInstanceId);
        if (cancellation is not null) ApplyLethalTroopsEffectCancellation(protectedCard, cancellation);
        controller.UsedAbilities.Add(CardLethalSubstitutionKey(protectedCard));
        // TryApplyCardLethalSubstitution has already removed the substitute and
        // recalculated continuous layers.  Bind protection to that authoritative
        // post-transaction lethal state, not to the pre-substitution battlefield.
        ReplaceCurrentLethalEventProtection(controller, protectedCard);
        AddEvent("replacement-transaction", controller.PlayerIndex,
            $"致死事件 {prompt.Data.GetValueOrDefault("lethalEventId", "legacy")} 已由替代效果消费；同一事件不会再次结算〈{protectedCard.Name}〉",
            protectedCard);
        return true;
    }

    private void AttachPendingStateBasedKillSourcesToCardLethalSubstitution(L12CardInstance protectedCard)
    {
        foreach (var pending in _pendingKillSourceEvents
                     .Where(entry => entry.Event.TargetInstanceIds.Contains(protectedCard.InstanceId,
                         StringComparer.OrdinalIgnoreCase)))
            AttachCardLethalKillSource(protectedCard, pending.Event);
    }

    private L12Prompt? EffectLethalReplacementPrompt(string protectedInstanceId)
        => State.PendingPrompts.LastOrDefault(candidate =>
            candidate.Continuation == "effect-lethal-replacement"
            && candidate.Data.GetValueOrDefault("cardInstanceId") == protectedInstanceId);

    private bool AttachCardLethalKillSource(L12CardInstance protectedCard, L12KillSourceEvent killEvent)
    {
        var prompt = EffectLethalReplacementPrompt(protectedCard.InstanceId);
        if (prompt is null) return false;
        var count = int.TryParse(prompt.Data.GetValueOrDefault("lethalKillSourceCount"), out var parsed)
            ? parsed : 0;
        for (var index = 0; index < count; index++)
            if (prompt.Data.GetValueOrDefault($"lethalKillSource:{index}:eventId") == killEvent.EventId) return true;
        var prefix = $"lethalKillSource:{count}:";
        prompt.Data[$"{prefix}eventId"] = killEvent.EventId;
        prompt.Data[$"{prefix}kind"] = killEvent.Kind.ToString();
        prompt.Data[$"{prefix}sourceController"] = killEvent.SourceController.ToString();
        prompt.Data[$"{prefix}sourceInstanceId"] = killEvent.SourceInstanceId;
        prompt.Data[$"{prefix}sourceCardId"] = killEvent.SourceCardId;
        prompt.Data[$"{prefix}printed"] = killEvent.TriggersPrintedKillTiming.ToString();
        prompt.Data[$"{prefix}caused"] = killEvent.CausedBySourceCard.ToString();
        prompt.Data["lethalKillSourceCount"] = (count + 1).ToString();
        return true;
    }

    private void AttachEffectKillContinuation(L12CardInstance protectedCard, L12StackItem sourceItem,
        string continuation)
    {
        var prompt = EffectLethalReplacementPrompt(protectedCard.InstanceId);
        if (prompt is null) return;
        prompt.Data["effectKillContinuation"] = continuation;
        prompt.Data["effectKillStackItemId"] = sourceItem.StackItemId;
        sourceItem.Data["pendingEffectKillPromptId"] = prompt.PromptId;
    }

    private void OverrideEffectKillContinuation(L12StackItem sourceItem, string continuation)
    {
        var promptId = sourceItem.Data.GetValueOrDefault("pendingEffectKillPromptId");
        var prompt = State.PendingPrompts.FirstOrDefault(candidate => candidate.PromptId == promptId);
        if (prompt is not null) prompt.Data["effectKillContinuation"] = continuation;
    }

    private void ResolveAttachedCardLethalKillSources(L12Prompt prompt, string defeatedInstanceId)
    {
        if (prompt.Data.GetValueOrDefault("effectKillContinuation") == "palace-after-kill")
            prompt.Data["defeatedEffectTarget"] = defeatedInstanceId;
        var count = int.TryParse(prompt.Data.GetValueOrDefault("lethalKillSourceCount"), out var parsed)
            ? parsed : 0;
        for (var index = 0; index < count; index++)
        {
            var prefix = $"lethalKillSource:{index}:";
            if (!Enum.TryParse<L12KillSourceKind>(prompt.Data.GetValueOrDefault($"{prefix}kind"), out var kind)
                || !int.TryParse(prompt.Data.GetValueOrDefault($"{prefix}sourceController"), out var sourceController)
                || prompt.Data.GetValueOrDefault($"{prefix}eventId") is not { Length: > 0 } eventId
                || prompt.Data.GetValueOrDefault($"{prefix}sourceInstanceId") is not { Length: > 0 } sourceInstanceId
                || prompt.Data.GetValueOrDefault($"{prefix}sourceCardId") is not { Length: > 0 } sourceCardId)
                continue;
            _ = bool.TryParse(prompt.Data.GetValueOrDefault($"{prefix}printed"), out var printed);
            _ = bool.TryParse(prompt.Data.GetValueOrDefault($"{prefix}caused"), out var caused);
            ResolveTypedKillSourceEvent(new L12KillSourceEvent(eventId, kind, sourceController,
                sourceInstanceId, sourceCardId, printed, caused, [defeatedInstanceId]));
        }
    }

    private bool ResolveCombatCardLethalSubstitution(L12PlayerState controller,
        L12CardInstance protectedCard, L12PendingDefense pending, L12Prompt prompt, string choice)
    {
        controller.UsedAbilities.Remove(PendingCardLethalSubstitutionKey(protectedCard));
        if (choice is DeclineLethalSubstitution or ImmortalChoice) return false;
        var kind = prompt.Data.GetValueOrDefault("replacementKind");
        if (kind is null || !CardLethalSubstitutionCandidates(controller, protectedCard, kind)
                .Any(card => card.InstanceId == choice)) return false;
        pending.LethalReplacementSubstitutes[protectedCard.InstanceId] = choice;
        controller.UsedAbilities.Add(CardLethalSubstitutionKey(protectedCard));
        return true;
    }

    private bool TryApplyCardLethalSubstitution(L12PlayerState controller, L12CardInstance protectedCard,
        string? kind, string substituteId, string reason, bool deferFieldDeath, out string? defeatedInstanceId,
        L12DefeatCause defeatCause)
    {
        defeatedInstanceId = null;
        if (kind == "horemheb-field")
        {
            var substitute = FindOnField(controller, substituteId, out _, out _);
            if (substitute is null || substitute.CardId != "S01-0212") return false;
            var removed = RemoveFromFieldWithCause(controller, substitute, true,
                $"代替〈{protectedCard.Name}〉承受{reason}", queueDeathTrigger: !deferFieldDeath,
                leaveKind: L12FieldLeaveKind.Defeat, bypassLethalReplacement: true,
                deferGraveyard: deferFieldDeath, defeatCause: defeatCause);
            if (removed) defeatedInstanceId = substitute.InstanceId;
            AddSemanticPlayerLogEvent("replacement", controller.PlayerIndex,
                $"〈{substitute.Name}〉代替〈{protectedCard.Name}〉承受原致命结果，并沿原阵亡动作进入所有者目的区",
                new("触发 致命代替", $"〈{substitute.Name}〉代替阵亡，〈{protectedCard.Name}〉未阵亡",
                    protectedCard.InstanceId, protectedCard.Name, protectedCard.InstanceId, protectedCard.Name),
                protectedCard, substitute);
            return true;
        }

        if (kind == "helen-hand")
        {
            var substitute = controller.Hand.FirstOrDefault(card => card.InstanceId == substituteId
                && card.CardType == "legion" && card.CardId != "S02-0515");
            if (substitute is null) return false;
            controller.Hand.Remove(substitute);
            ResetCardForPrivateZone(substitute);
            var owner = CardOwner(substitute, controller);
            owner.Graveyard.Add(substitute);
            AddEvent("discard", controller.PlayerIndex,
                $"〈{protectedCard.Name}〉弃置手牌中的〈{substitute.Name}〉代替承受致命结果", substitute);
            NotifyCardDiscarded(controller, substitute, "hand", causedByEffect: true);
            AddSemanticPlayerLogEvent("replacement", controller.PlayerIndex,
                $"〈{substitute.Name}〉按卡面从手牌弃置并进入所有者墓地，代替〈{protectedCard.Name}〉承受致命结果",
                new("触发 致命代替", $"弃置〈{substitute.Name}〉，〈{protectedCard.Name}〉未阵亡",
                    protectedCard.InstanceId, protectedCard.Name, protectedCard.InstanceId, protectedCard.Name),
                protectedCard, substitute);
            return true;
        }

        if (kind == "kondo-field-discard")
        {
            var substitute = FindOnField(controller, substituteId, out _, out _);
            if (substitute is null || substitute.InstanceId == protectedCard.InstanceId
                || !L12StructuredCardRules.IsStarterKondoReplacementSource(substitute.CardId)) return false;
            if (!RemoveFromField(controller, substitute, true,
                    $"作为费用弃置，代替〈{protectedCard.Name}〉承受{reason}",
                    queueDeathTrigger: !deferFieldDeath, leaveKind: L12FieldLeaveKind.Discard,
                    bypassLethalReplacement: true)) return false;
            AddSemanticPlayerLogEvent("replacement", controller.PlayerIndex,
                $"〈{substitute.Name}〉作为费用弃置，代替〈{protectedCard.Name}〉承受原致命结果",
                new("触发 致命代替", $"自身弃置，〈{protectedCard.Name}〉未阵亡",
                    substitute.InstanceId, substitute.Name, protectedCard.InstanceId, protectedCard.Name),
                substitute, protectedCard);
            return true;
        }

        return false;
    }
}
