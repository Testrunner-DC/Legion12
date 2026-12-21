namespace TwelveLegions.Server;

/// <summary>
/// 由一个已完成效果生成的新互动。父效果必须先从堆叠移除，之后才可声明并建立
/// 新效果；这样不会把生成效果的目标选择误当成父效果的结算期 Prompt。
/// </summary>
public sealed partial class L12GameEngine
{
    private bool TryBeginPostResolutionGeneratedInteraction(L12StackItem completed)
    {
        if (completed.Data.GetValueOrDefault("postResolutionGenerated") == "ptolemy-repeat"
            && completed.Data.GetValueOrDefault("repeatCardId") is { Length: > 0 } repeatedCardId)
        {
            BeginPtolemyRepeatedTacticEffect(completed.Controller, repeatedCardId);
            return true;
        }
        if (completed.Data.GetValueOrDefault("postResolutionGenerated") == "faith-zealot-master")
        {
            BeginFaithZealotMasterChoice(completed);
            return true;
        }
        return false;
    }

    private void BeginPtolemyRepeatedTacticEffect(int controller, string repeatedCardId)
    {
        if (!_catalog.Cards.TryGetValue(repeatedCardId, out var definition)
            || definition.CardType != "tactic" || IsCounterTactic(repeatedCardId))
        {
            RecordPostResolutionGeneratedFailure(controller,
                "托勒密十三世没有可再次发动的主动战术效果");
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        var source = CreateCard(repeatedCardId, $"repeat-effect-{++State.StackSequence}");
        // 通用规则：效果前提是"已实际支付的费用"（弃置/献祭等）的战术，复读不支付费用，
        // 因此不产生任何效果。〈沙漠君临〉是典型：弃置数为 0 时拉不出任何军团。
        if (L12CompositeEffectPlans.EffectQuantityDependsOnPaidCost(repeatedCardId))
        {
            AddEvent("effect-noop", controller,
                $"〈{source.Name}〉的效果数量取决于已支付的费用（复读未支付），效果不产生", source);
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        if (L12CompositeEffectPlans.HasHandPlayPlan(repeatedCardId))
        {
            var result = BeginRepeatedCompositeEffectDeclaration(controller, source);
            if (!result.Accepted)
            {
                AddEvent("effect-noop", controller,
                    $"〈{source.Name}〉的重复效果没有足够的合法选项或目标；未建立效果", source);
                ResumeAfterPostResolutionGeneratedInteraction();
            }
            return;
        }
        if (L12StructuredCardRules.RequiresPreStackHandPlayTarget(repeatedCardId))
        {
            var targets = PublicLegions(State.Players[1 - controller]).Select(card => card.InstanceId).ToArray();
            if (targets.Length == 0)
            {
                AddEvent("effect-noop", controller, $"〈{source.Name}〉的重复效果没有合法目标", source);
                ResumeAfterPostResolutionGeneratedInteraction();
                return;
            }
            _ = BeginPendingActivationSequence(controller, source, "repeated-tactic-effect",
            [
                new L12ActivationSelectionStep
                {
                    Kind = "enemy-legion",
                    Text = $"托勒密十三世：为再次发动的〈{source.Name}〉效果声明目标",
                    ValidChoices = targets.ToList(),
                    DeclarationKey = "target",
                    CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed,
                    IsResponsePresentationTarget = true,
                }
            ], triggerCandidateId: null, playCardInstanceId: source.InstanceId,
                responseTargetStackItemId: null);
            return;
        }
        PushRepeatedTacticEffect(controller, source, null);
    }

    private void CompleteRepeatedSimpleTacticEffect(L12PendingActivation activation)
    {
        var source = CreateCard(activation.SourceCardId, activation.SourceInstanceId);
        var target = activation.DeclaredValues.GetValueOrDefault("target", []).SingleOrDefault();
        if (L12StructuredCardRules.RequiresPreStackHandPlayTarget(source.CardId)
            && DeclaredEnemyTarget(activation.Controller, target) is null)
        {
            RecordPostResolutionGeneratedFailure(activation.Controller,
                $"〈{source.Name}〉的重复效果目标失效；未建立效果", source);
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        PushRepeatedTacticEffect(activation.Controller, source, target);
    }

    private void PushRepeatedTacticEffect(int controller, L12CardInstance source, string? target)
    {
        var data = new Dictionary<string, string>
        {
            ["repeatedEffectOnly"] = "true",
        };
        if (target is not null) data["target"] = target;
        PushEffect(controller, source, "play", $"托勒密十三世再次发动的〈{source.Name}〉效果",
            target is null ? null : [target], data);
    }

    private void BeginFaithZealotMasterChoice(L12StackItem completed)
    {
        var player = State.Players[completed.Controller];
        // 只按卡面身份生成固定选项；不得依据当下手牌、墓地或隐藏候选裁剪公开 Prompt。
        // 公开可判定的发动条件可以通过 disabledChoice 呈现，避免玩家点击后才得知失败。
        var abilities = GetFaithZealotEligibleAbilities(player.MasterId);
        if (abilities.Length == 0)
        {
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        var choices = abilities.Select(view => view.Id).Append("skip").ToArray();
        var data = new Dictionary<string, string>
        {
            ["action"] = "s2-faith-zealot",
            ["sourceInstanceId"] = completed.SourceInstanceId,
            ["skip"] = "不发动",
        };
        foreach (var ability in abilities)
        {
            data[ability.Id] = ability.Label;
            if (FaithZealotUnavailableReason(player, ability.Id) is { } reason)
                data[$"disabledChoice:{ability.Id}"] = reason;
        }
        CreatePrompt(completed.Controller, "option",
            "信仰狂热者已结算：选择1个需要消耗士气的主宰效果，无视全部消耗发动且不计入使用次数",
            choices, 1, 1, "faith-zealot-post-resolution", isPrivate: false, data: data);
    }

    private string? FaithZealotUnavailableReason(L12PlayerState player, string ability)
    {
        var source = CreateCard(player.MasterId, $"master-{player.PlayerIndex}");
        if (EvaluateSingleActiveSelection(player, source, ability) is { } selection
            && selection.UnavailableReason is { } selectionReason)
            return selectionReason;

        var enemy = State.Players[1 - player.PlayerIndex];
        return (player.MasterId, ability) switch
        {
            ("S01-02M3", "medjedDebuff") when !PublicLegions(enemy).Any()
                => "对方战场没有可选择的军团",
            ("S01-03M1", "valkyrieRecover")
                when player.Graveyard.Where(CanEnterHandOrLibrary).Count() < 2
                => "墓地需要至少2张可处理的卡牌",
            ("S01-03M2", "lokiHeal")
                when player.Graveyard.Where(CanEnterHandOrLibrary)
                    .Sum(L12StructuredCardRules.StarterGraveCardCopies) < 2
                => "墓地需要合计可视为2张的卡牌",
            ("S01-04M1", "amaterasuKill") when !PublicLegions(enemy).Any()
                => "对方战场没有可选择的军团",
            ("S02-03M1", "thorCharge") when player.Hp > 3
                => "我方主宰血量需要不高于3",
            ("ST02-M1", "horusRevive")
                when !player.Graveyard.Any(card => card.CardType == "legion"
                    && card.CurrentTroops <= 2000
                    && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")
                    && EffectEntryBattlefieldChoices(player.PlayerIndex, card).Any())
                => "墓地没有合法的【太阳城】军团或战场没有空位",
            _ => null,
        };
    }

    private void ResolveFaithZealotPostResolutionChoice(L12Prompt prompt, string ability)
    {
        if (ability == "skip")
        {
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        var player = State.Players[prompt.PlayerIndex];
        var master = CreateCard(player.MasterId, $"master-{prompt.PlayerIndex}");
        if (!IsFaithZealotEligibleAbility(player.MasterId, ability))
        {
            RecordPostResolutionGeneratedFailure(prompt.PlayerIndex,
                "〈信仰狂热者〉在结算后无法建立所选主宰效果");
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        State.FreeMasterActivation = new L12FreeMasterActivation
        {
            Controller = prompt.PlayerIndex,
            Ability = ability,
            SourceInstanceId = prompt.Data.GetValueOrDefault("sourceInstanceId") ?? string.Empty,
        };
        var result = BeginActiveAbility(prompt.PlayerIndex,
            new L12Command("activateAbility", CardInstanceId: master.InstanceId, Ability: ability));
        if (result.Accepted) return;
        State.FreeMasterActivation = null;
        RecordPostResolutionGeneratedFailure(prompt.PlayerIndex,
            $"〈信仰狂热者〉无法发动所选主宰效果：{result.Error}");
        ResumeAfterPostResolutionGeneratedInteraction();
    }

    private void RecordPostResolutionGeneratedFailure(int controller, string reason,
        L12CardInstance? card = null)
        => AddEvent("effect-failed", controller, reason, card is null ? [] : [card]);

    private void ResumeAfterPostResolutionGeneratedInteraction()
    {
        if (State.PendingPrompts.Count > 0 || State.PendingActivations.Count > 0
            || State.ResponseWindow is not null) return;
        if (State.EffectStack.Count > 0)
        {
            BeginStackItem(State.EffectStack[^1]);
            return;
        }
        State.IsResolvingStack = false;
        // 结算后生成的互动（例如信仰狂热者选择主宰效果）仍属于当前触发项的完整
        // 生命周期。它结束以后必须先恢复同一时点中尚未轮到声明的兄弟项；直接进入
        // AfterStackSettled 会把已持久化的单候选批次留在无人推进的状态。
        if (State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0)
        {
            AdvanceTriggerBatches();
            if (State.PendingPrompts.Count > 0 || State.PendingActivations.Count > 0
                || State.ResponseWindow is not null || State.EffectStack.Count > 0
                || State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0)
                return;
        }
        AfterStackSettled();
    }
}
