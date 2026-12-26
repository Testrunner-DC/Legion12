namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private const string SusanooDepartedSwordTarget = "susanooDepartedSwordTarget";
    private static readonly HashSet<string> ImmediateEnterCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0101", "S01-0102", "S01-0103", "S01-0105", "S01-0108", "S01-0109", "S01-0117",
        "S01-0401", "S01-0404", "S01-0405", "S01-0410", "S01-0413", "S01-0415", "S01-0416", "S01-0417",
    };

    private static readonly HashSet<string> ImmediateTactics = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0012", "S01-0015", "S01-0118", "S01-0119", "S01-0418", "S01-0419",
    };

    private static bool HasImmediateEffect(L12CardInstance card, string trigger)
        => trigger == "attack" && card.HasShock
            || L12VerifiedAtomicPrograms.Find(card.CardId, trigger) is not null
            || (trigger == "enter" ? ImmediateEnterCards.Contains(card.CardId) || HasS1ExtendedImmediateEffect(card.CardId, trigger)
                || HasS2UniversalImmediateEffect(card.CardId, trigger)
                || HasS2FactionImmediateEffect(card.CardId, trigger)
            : ImmediateTactics.Contains(card.CardId) || HasS1ExtendedImmediateEffect(card.CardId, trigger)
                || HasS2UniversalImmediateEffect(card.CardId, trigger)
                || HasS2FactionImmediateEffect(card.CardId, trigger));

    private void ResolveOnPlayContinuousEffects(int playerIndex, L12CardInstance card, bool fromHand)
    {
        var player = State.Players[playerIndex];
        if (!fromHand || card.CardType != "legion" || player.NextLegionChargeMaxCost is not int maxCost
            || !L12StructuredCardRules.CurrentCostAtMost(card, maxCost)) return;
        player.NextLegionChargeMaxCost = null;
        card.HasCharge = true;
        AddEvent("effect", playerIndex, $"{card.Name} 获得〈全军出击〉赋予的冲锋", card);
    }

    private const string ThorGrantedEntryCharge = "thorGrantedEntryCharge";

    private L12TriggerCandidate? BuildThorGrantedEntryChargeCandidate(int playerIndex, L12CardInstance card)
    {
        var player = State.Players[playerIndex];
        if (card.CardType != "legion" || !L12StructuredCardRules.HasFaction(player, card, "asgard")
            || !player.UsedAbilities.Contains($"s2-thor-charge:{State.TurnSerial}")) return null;
        const string effectText = "登场时 获得冲锋。";
        return new L12TriggerCandidate
        {
            CandidateId = $"trigger-{++State.TriggerBatchSequence}",
            Controller = playerIndex,
            SourceInstanceId = card.InstanceId,
            SourceCardId = card.CardId,
            SourceName = card.Name,
            Trigger = "enter",
            Text = "雷神索尔赋予的【登场时】冲锋效果",
            SourceSnapshot = CaptureLastKnownSourceSnapshot(card),
            Data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [ThorGrantedEntryCharge] = "true",
                ["grantedByCardId"] = "S02-03M1",
                ["triggerEffectText"] = effectText,
                ["stackText"] = effectText,
            },
        };
    }

    private bool TryResolveThorGrantedEntryCharge(L12StackItem item)
    {
        if (item.Data.GetValueOrDefault(ThorGrantedEntryCharge) != "true") return false;
        var card = FindOnField(State.Players[item.Controller], item.SourceInstanceId, out _, out _);
        if (card is null)
            AddEvent("effect-noop", item.Controller,
                $"〈{item.SourceName}〉已离开战场，雷神索尔赋予的冲锋未生效");
        else
        {
            card.HasCharge = true;
            AddEvent("effect", item.Controller, $"{card.Name}获得雷神索尔赋予的冲锋", card);
        }
        FinishStackItem(item);
        return true;
    }

    private void ResolveCardEffect(L12StackItem item)
    {
        if (TryResolveThorGrantedEntryCharge(item)) return;
        if (item.Data.GetValueOrDefault("skipCompositeSettlement") == "true")
        {
            var status = item.Data.GetValueOrDefault("effectResultStatus");
            AddEvent(status switch
                {
                    "skipped" => "effect-noop",
                    "declined" => "effect-declined",
                    _ => "effect-failed",
                }, item.Controller,
                item.Data.GetValueOrDefault("effectFailureReason")
                    ?? (status == "skipped"
                        ? $"〈{item.SourceName}〉发动时没有合法处理对象"
                        : $"〈{item.SourceName}〉已声明的对象或费用条件在结算前失效"));
            FinishStackItem(item);
            return;
        }
        if (TryResolveTrialAdvanceEffect(item)) return;
        if (item.Trigger == "attack"
            && item.Data.GetValueOrDefault("shockApplied") != "true"
            && FindSource(item) is { HasShock: true } shockSource)
        {
            ApplyS2Shock(item, shockSource);
            item.Data["shockApplied"] = "true";
        }
        // 复合能力拆出的后续独立段已经由前一段指定 atomicFlow；若再次从卡牌根程序
        // 开始执行，会把该 flow 覆盖回第一段并重复提示。后续段直接进入结构化复合路由。
        if (item.Data.GetValueOrDefault("atomicContinuation") != "true"
            && TryResolveVerifiedAtomicProgram(item)) return;
        ResolveStructuredCompositeFlow(item);
    }

    private void ResolveStructuredCompositeFlow(L12StackItem item)
    {
        if (TryResolveOpponentHandDiscardTrigger(item)) return;
        if (TryResolveStarterRemainingEffect(item)) return;
        if (TryResolveStarterTargetedEffect(item)) return;
        switch (item.Trigger)
        {
            case "turn-end" when item.SourceCardId == Nezha:
                ChooseNezhaToken(item); break;
            case "enter":
                ResolveEnterEffect(item); break;
            case "promotion-enter": ResolveS2PromotionEnter(item); break;
            case "play": ResolveTacticEffect(item); break;
            case "attack": ResolveAttackEffect(item); break;
            case "death": ResolveDeathEffect(item); break;
            case "leave": ResolveLeaveEffect(item); break;
            case "after-attack": ResolveAfterAttackEffect(item); break;
            case "after-kill": ResolveAfterAttackEffect(item); break;
            case "after-damage": ResolveS1FactionAfterDamage(item); break;
            case "active": ResolveActiveEffect(item); break;
            case "master-damaged": ResolveActiveEffect(item); break;
            case "master-damaged-by-effect": ResolveActiveEffect(item); break;
            case "friendly-ranged-death": ResolveActiveEffect(item); break;
            case "friendly-round-table-enter": ResolveActiveEffect(item); break;
            case "friendly-legion-moves": ResolveActiveEffect(item); break;
            case "friendly-back-to-front": ResolveActiveEffect(item); break;
            case "friendly-front-to-back": ResolveActiveEffect(item); break;
            case "master-legion-returned": ResolveActiveEffect(item); break;
            case "morale-returned-to-zero": ResolveActiveEffect(item); break;
            case "reaction": ResolveS1ReactionEffect(item); break;
            case "wisdom-reward": ResolveWisdomCodexReward(item); break;
            case "s2-reaction": ResolveS2CounterEffect(item); break;
            case "authority-event": ResolveAuthorityEvent(item); break;
            case "disaster": ResolveDisasterEffect(item); break;
            case "s2-after-opponent-tactic": ResolveS2ExorcistReturn(item); break;
            case "prayer-private": ResolvePrayerPrivatePreview(item); break;
            case "discard-trigger": ResolveS2DiscardTrigger(item); break;
            case "forge-ready-after-kill": ResolveForgeReadyAfterKill(item); break;
            case "nephthys-own-death": ResolveS2NephthysOwnDeath(item); break;
            case "master-morale-return": ResolveS2MasterMoraleReturn(item); break;
            case "medjed-master-damage": ResolveMedjedMasterDamageReaction(item); break;
            case "trojan-after-attack": ResolveS2TrojanHorseAfterAttack(item); break;
            case "trojan-expiry": ResolveS2TrojanHorseExpiry(item); break;
            case "trial-complete": ResolveTrialCompletionTriggerEffect(item); break;
            case "return-library-top": ResolveReturnToLibraryTopEffect(item); break;
            default:
                if (!IsPipelineCompletionTrigger(item.Trigger))
                    RecordResolutionFailure(item, "没有匹配的结算流程");
                FinishStackItem(item);
                break;
        }
    }

    /// <summary>
    /// 响应、堆叠延续类触发器由各自的响应管线结算，落到结构化复合路由的 default 属于正常结束；
    /// 其余触发器（含通用 effect）落到这里说明该卡效没有权威结算流程，必须留下可见失败。
    /// </summary>
    private static bool IsPipelineCompletionTrigger(string trigger) => trigger is
        "opponent-attack" or "composite-continuation" or "response-block" or "response-negate" or "response-retarget-master";

    private static string NormalizeAtomicFlowKey(string value)
        => value == "\u5819\u706D" ? "湮灭" : value;

    private static string AtomicFlowKey(L12StackItem item, L12CardInstance card)
        => NormalizeAtomicFlowKey(item.Data.GetValueOrDefault("atomicFlow") ?? card.Name);

    private static string AtomicFlowKey(L12StackItem item)
        => NormalizeAtomicFlowKey(item.Data.GetValueOrDefault("atomicFlow") ?? item.SourceName);

    private L12CardInstance? FindSource(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        // 孙悟空等主宰可能临时以独立实例处于战场。先取权威区域实例，再回退到
        // 主宰区的虚拟来源，避免“印刷为主宰”覆盖其当前军团状态。
        if (OpenNezhaToken(player, item.SourceInstanceId) is { } token && token.CardId == item.SourceCardId)
            return token;
        if (FindAuthoritativeCard(item.SourceInstanceId) is { } authoritative)
            return authoritative;
        if (item.SourceCardId == player.MasterId)
            return CreateCard(player.MasterId, item.SourceInstanceId);
        if (item.SourceInstanceId == $"faction-{item.Controller}" && !string.IsNullOrWhiteSpace(item.SourceCardId))
            return CreateCard(item.SourceCardId, item.SourceInstanceId);
        foreach (var candidate in State.Players)
            if (candidate.Morale.FirstOrDefault(card => card.InstanceId == item.SourceInstanceId) is { } morale)
                return CreateCard(morale.IsGodPower ? "S02-05C1" : morale.CardId, morale.InstanceId);
        return item.SourceSnapshot;
    }

    private void ResolveEnterEffect(L12StackItem item)
    {
        var card = FindSource(item);
        if (card is null) { FinishStackItem(item); return; }
        if (TryResolveBatch6JAEnterEffect(item, card)) return;
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "吕布": PromptOptionalEnemyLegion(item, "lubu-kill", "可返还 2 张士气：击杀对方 1 张天灾等级 1 或 2 的军团",
                target => target.DisasterLevel is 1 or 2, CanReturnMorale(player, 2)); return;
            case "武则天":
            {
                var targets = State.Players[OpposingLeader(item.Controller)].Field.SelectMany(row => row)
                    .Where(target => target is { Tapped: true }).Cast<L12CardInstance>().ToList();
                var choices = targets.Select(target => target.InstanceId).ToList();
                if (!CanReturnMorale(player, 1) || choices.Count == 0) { FinishStackItem(item); return; }
                CreatePrompt(item.Controller, "optional-targets", "可返还 1 张士气：选择对方最多 2 张休整军团，下个对方重置阶段不能转为活跃",
                    choices, 0, Math.Min(2, choices.Count), "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string> { ["action"] = "wuzetian-lock" },
                        new(card.Name,
                            $"〈{card.Name}〉的登场时效果可以返还1张士气，令对方至多2张休整军团在下个对方重置阶段不能转为活跃。",
                            "请选择0至2个合法目标并确认；不选择任何目标即表示不发动，本次不会返还士气。",
                            L12PromptWaitingAction.TargetSelection,
                            targets.ToDictionary(target => target.InstanceId,
                                target => $"选择〈{target.Name}〉作为效果目标；确认后返还1张士气，并锁定所选全部目标的下个重置阶段。",
                                StringComparer.OrdinalIgnoreCase))));
                return;
            }
            case "李靖": BeginLiJingEffect(item); return;
            case "刘备": BeginLiuBeiEnter(item); return;
            case "花木兰":
                if (CanReturnMorale(player, 1))
                    CreatePrompt(item.Controller, "optional", "是否返还 1 张士气，使花木兰获得冲锋？", ["yes", "no"], 1, 1,
                        "card-effect", item.StackItemId,
                        data: WithPromptNarrative(
                            new Dictionary<string, string>
                            {
                                ["action"] = "mulan-charge",
                                ["yes"] = "发动",
                                ["no"] = "不发动",
                            },
                            new(card.Name,
                                $"〈{card.Name}〉登场后，你可以返还1张士气，使她获得冲锋并能在登场回合进攻。",
                                "请选择是否发动；选择发动后还需完成士气返还，选择不发动则直接结束这次登场时效果。",
                                L12PromptWaitingAction.EffectDecision,
                                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                                {
                                    ["yes"] = "发动效果并继续返还1张士气；返还完成后，〈花木兰〉获得冲锋。",
                                    ["no"] = "不返还士气，〈花木兰〉不会因这次登场时效果获得冲锋。",
                                })));
                else FinishStackItem(item);
                return;
            case "服部半藏":
                AddPresentationEvent("hidden-reveal", item.Controller,
                    $"{card.Name}展示后发动隐匿", "S01-0415", "enter-hide", card);
                card.Hidden = true;
                FinishStackItem(item); return;
            case "稻姬本多小松":
            {
                var targets = PublicFactionLegions(player, "gaotianyuan").Where(target =>
                        target.InstanceId != card.InstanceId
                        && FindOnField(player, target.InstanceId, out var row, out _) is not null && row == 0
                        && target.Troops <= 5000).ToArray();
                var choices = targets.Select(target => target.InstanceId).ToArray();
                if (choices.Length == 0) { FinishStackItem(item); return; }
                CreatePrompt(item.Controller, "target", "选择我方前排 1 张其他兵力不高于 5000 的【高天原】军团，本回合兵力 +1000",
                    choices, 1, 1, "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string> { ["action"] = "inaihime-buff" },
                        new(card.Name,
                            $"〈{card.Name}〉的登场时效果可以强化我方前排另一张兵力不高于5000的【高天原】军团。",
                            "请选择1个合法目标；确认后，该军团本回合兵力增加1000。",
                            L12PromptWaitingAction.TargetSelection,
                            targets.ToDictionary(target => target.InstanceId,
                                target => $"选择〈{target.Name}〉；确认后，该军团本回合兵力增加1000。",
                                StringComparer.OrdinalIgnoreCase))));
                return;
            }
            case "草薙剑":
                PromptEnemyLegion(item, "kusanagi-enter-kill", "选择对方 1 张费用不高于 2 的军团并击杀",
                    target => L12StructuredCardRules.CurrentCostAtMost(target, 2), optional: false); return;
            default:
                if (!TryResolveS1ExtendedEnter(item, card) && !TryResolveS2UniversalEnter(item, card)
                    && !TryResolveS2FactionEnter(item, card)) FinishStackItem(item);
                return;
        }
    }

    private void ResolveTacticEffect(L12StackItem item)
    {
        var card = FindSource(item);
        if (card is null) { FinishStackItem(item); return; }
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "march-buff-effect":
            {
                var targetId = CompositeDeclared(item, "buffTarget").SingleOrDefault();
                var target = DeclaredOwnLegionTarget(item.Controller, targetId);
                if (target is not null) AddTimedModifier(target, 2000, 0, State.TurnSerial, card.Name);
                else RecordTargetSettlementFailure(item, targetId, "所选我方军团已离场或不再是军团");
                var canContinue = CanReturnMorale(player, 2)
                    && PublicLegions(State.Players[OpposingLeader(item.Controller)]).Any(candidate => candidate.Troops <= 6000);
                if (!canContinue)
                {
                    FinishStackItem(item);
                    return;
                }
                CreateResolutionChoicePrompt(item, "option",
                    "神妙行军：是否返还2士气，击杀对方1张兵力不高于6000的军团？",
                    ["mode:use", "mode:none"], "march-followup-decision", new Dictionary<string, string>
                    {
                        ["sourceName"] = card.Name,
                        ["effectText"] = "返还2士气：击杀对方1张兵力不高于6000的军团。",
                        ["uiPattern"] = "effect-decision",
                        ["mode:use"] = "发动",
                        ["mode:none"] = "不发动",
                    });
                return;
            }
            case "march-kill-effect":
            {
                var targetId = CompositeDeclared(item, "killTarget").SingleOrDefault();
                if (DeclaredEnemyTarget(item.Controller, targetId, target => target.Troops <= 6000) is not null)
                    KillTarget(item, targetId!, "被神妙行军击杀");
                else RecordTargetSettlementFailure(item, targetId,
                    "所选军团已离场或当前兵力已高于6000");
                FinishStackItem(item);
                return;
            }
            case "peace-draw":
                if (!Draw(player, 1)) SetWinner(OpposingLeader(item.Controller), "议和谈判抽牌时牌库为空");
                FinishStackItem(item);
                return;
            case "peace-negotiation":
                CreatePrompt(OpposingLeader(item.Controller), "opponent-confirm", "是否同意〈议和谈判〉？", ["agree", "refuse"], 1, 1,
                    "card-effect", item.StackItemId, isPrivate: false,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "peace-talk",
                            ["agree"] = "同意议和",
                            ["refuse"] = "拒绝议和",
                        },
                        new(card.Name,
                            $"对方打出〈{card.Name}〉并已先抽取1张牌，现在请求你决定是否同意议和。",
                            "请选择同意或拒绝；同意后，对方再抽1张牌、你抽1张牌；拒绝后，双方不再抽牌。",
                            L12PromptWaitingAction.EffectDecision,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["agree"] = "同意议和：对方再抽取1张牌，你抽取1张牌；因此对方本次共抽取2张，你抽取1张。",
                                ["refuse"] = "拒绝议和：双方不再抽牌；因此对方本次只抽取此前的1张牌，你不抽牌。",
                            })));
                return;
            case "草薙剑":
                // Already-persisted legacy play items still move their real source instance.
                ResolveSusanooDepartedSwordReturn(item);
                return;
            case "observing-stars-reorder": BeginTopDeckReorder(item, 5, "observing-stars"); return;
            case "observing-stars-morale":
                AddMorale(player, 1, tapped: false);
                AddEvent("morale", item.Controller, "观星从士气牌库追加1张活跃士气", card);
                FinishStackItem(item);
                return;
            case "divine-punishment-effect":
            {
                var targetId = CompositeDeclared(item, "killTarget").SingleOrDefault();
                if (DeclaredEnemyTarget(item.Controller, targetId, target => L12StructuredCardRules.CurrentCostAtMost(target, 7)) is not null)
                    KillTarget(item, targetId!, "被天诛击杀");
                else RecordTargetSettlementFailure(item, targetId,
                    "所选军团已离场或当前费用已高于7");
                FinishStackItem(item);
                return;
            }
            case "oiran-search": BeginOiranGift(item); return;
            case "oiran-ready-morale":
            {
                var targetId = CompositeDeclared(item, "moraleTarget").SingleOrDefault();
                var morale = player.Morale.FirstOrDefault(candidate => candidate.InstanceId == targetId && candidate.Tapped);
                if (morale is not null) ReadyMoraleByEffect(item.Controller, card, morale, "士气因〈花魁的馈赠〉转为活跃");
                else RecordTargetSettlementFailure(item, targetId,
                    "所选士气已离开士气区或不再休整");
                FinishStackItem(item);
                return;
            }
            default:
                if (!TryResolveS1ExtendedTactic(item, card) && !TryResolveS2UniversalTactic(item, card)
                    && !TryResolveS2FactionTactic(item, card)) FinishStackItem(item);
                return;
        }
    }

    private void ResolveAttackEffect(L12StackItem item)
    {
        var card = FindSource(item);
        if (card is null || State.PendingDefense is null) { FinishStackItem(item); return; }
        if (State.PendingDefense.SuppressAttackTriggers)
        {
            AddEvent("effect", item.Controller, "贯穿进攻不触发【进攻时】效果", card);
            FinishStackItem(item);
            return;
        }
        if (TryResolveAttackPublicTriggerEffect(item, card)) return;
        switch (AtomicFlowKey(item, card))
        {
            default:
                if (!TryResolveS1ExtendedAttack(item, card) && !TryResolveS2FactionAttack(item, card)) FinishStackItem(item);
                return;
        }
    }

    private void ResolveDeathEffect(L12StackItem item)
    {
        var card = FindSource(item);
        if (card is null) { FinishStackItem(item); return; }
        switch (AtomicFlowKey(item, card))
        {
            case "花木兰":
            {
                if (State.ActivePlayer == item.Controller) { FinishStackItem(item); return; }
                var targetId = PublicTriggerDeclared(item, "moraleTarget");
                var morale = State.Players[OpposingLeader(item.Controller)].Morale.FirstOrDefault(card => card.InstanceId == targetId);
                if (morale is not null) LockUntilNextResetByEffect(item, morale);
                else AddEvent("effect-cancelled", item.Controller,
                    "花木兰已声明的对方士气目标在结算时失效；仅取消该段", card);
                FinishStackItem(item); return;
            }
            default:
                if (!TryResolveS1ExtendedDeath(item, card) && !TryResolveS2FactionDeath(item, card)) FinishStackItem(item);
                return;
        }
    }

    private void ResolveLeaveEffect(L12StackItem item)
    {
        var card = FindSource(item);
        if (card?.CardId == "S01-04M2" && item.Data.ContainsKey(SusanooDepartedSwordTarget))
        {
            ResolveSusanooDepartedSwordReturn(item);
            return;
        }
        if (card?.CardId == "S01-0204" && TryResolveS1FactionDeath(item, card)) return;
        FinishStackItem(item);
    }

    private void ResolveSusanooDepartedSwordReturn(L12StackItem item)
    {
        // The triggering/affected card is not the effect's source. Only the explicit
        // real departed instance may move; a source snapshot is never a zone card.
        var targetId = item.Data.GetValueOrDefault(SusanooDepartedSwordTarget) ?? item.SourceInstanceId;
        if (PublicTriggerDeclared(item, "mode") == "mode:use")
        {
            var source = FindSource(item);
            L12CardInstance[] sourceCards = source is null ? [] : [source];
            if (FindAuthoritativeCard(targetId) is { CardId: not "S01-0417" })
                AddEvent("effect-cancelled", item.Controller, "须佐之男声明的回库对象已不是〈草薙剑〉，效果取消", sourceCards);
            else if (!TryMoveAuthoritativeCardToOwnerLibraryTop(item.Controller, targetId,
                "因须佐之男的离场效果返回牌库顶部", out _, out var error))
                AddEvent("effect-cancelled", item.Controller,
                    $"须佐之男声明的草薙剑返回牌库顶部效果取消：{error}", sourceCards);
        }
        FinishStackItem(item);
    }

    private void ResolveAfterAttackEffect(L12StackItem item)
    {
        var card = FindSource(item);
        if (card is null) { FinishStackItem(item); return; }
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "吕布":
                if (PublicTriggerDeclared(item, "mode") == "mode:use")
                {
                    var lubu = FindOnField(player, item.SourceInstanceId, out _, out _);
                    if (lubu is null)
                    {
                        AddEvent("effect-cancelled", item.Controller,
                            "吕布已离开战场，不能因本次效果转为活跃", card);
                    }
                    else
                    {
                        ReadyCardByEffect(item.Controller, lubu, lubu, "吕布因进攻后效果转为活跃", item);
                    }
                }
                FinishStackItem(item);
                return;
            case "桂小五郎":
                if (PublicTriggerDeclared(item, "mode") == "mode:use"
                    && !TryMoveAuthoritativeCardToOwnerLibraryTop(item.Controller, item.SourceInstanceId,
                        "因进攻后效果返回牌库顶部", out _, out var katsuraError))
                {
                    AddEvent("effect-cancelled", item.Controller,
                        $"桂小五郎声明的返回牌库顶部效果取消：{katsuraError}", item.SourceSnapshot ?? card);
                }
                FinishStackItem(item);
                return;
            default:
                if (!TryResolveS1ExtendedAfterAttack(item, card)
                    && !TryResolveS2FactionAfterAttack(item, card)) FinishStackItem(item);
                return;
        }
    }

    private void ResolveReturnToLibraryTopEffect(L12StackItem item)
    {
        var source = FindSource(item) ?? item.SourceSnapshot;
        var player = State.Players[item.Controller];
        foreach (var targetId in PublicTriggerDeclared(item, "moraleTargets")
                     .Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var morale = player.Morale.FirstOrDefault(candidate =>
                candidate.InstanceId == targetId && candidate.Tapped);
            if (morale is null)
            {
                if (source is null)
                    AddEvent("effect-cancelled", item.Controller,
                        "桂小五郎已声明的休整士气目标失效；仅取消该目标");
                else
                    AddEvent("effect-cancelled", item.Controller,
                        "桂小五郎已声明的休整士气目标失效；仅取消该目标", source);
                continue;
            }
            if (source is not null)
                ReadyMoraleByEffect(item.Controller, source, morale, "士气因桂小五郎返回牌库顶部而转为活跃");
        }
        FinishStackItem(item);
    }

    private void ResolveForgeReadyAfterKill(L12StackItem item)
    {
        var card = FindSource(item);
        var sourceName = item.Data.GetValueOrDefault("source-name") ?? "效果";
        if (card is not null) ReadyCardByEffect(item.Controller, card, card, $"{card.Name}因{sourceName}转为活跃", item);
        FinishStackItem(item);
    }

    private void PromptOptionalEnemyLegion(L12StackItem item, string action, string text,
        Func<L12CardInstance, bool> predicate, bool canPay)
    {
        if (!canPay) { FinishStackItem(item); return; }
        PromptEnemyLegion(item, action, text, predicate, optional: true);
    }

    private void PromptEnemyLegion(L12StackItem item, string action, string text,
        Func<L12CardInstance, bool> predicate, bool optional)
    {
        var targets = State.Players[OpposingLeader(item.Controller)].Field.SelectMany(row => row)
            .Where(target => target is not null && !target.Hidden && predicate(target))
            .Cast<L12CardInstance>().ToList();
        var choices = targets.Select(target => target.InstanceId).ToList();
        if (choices.Count == 0) { FinishStackItem(item); return; }
        if (optional) choices.Add("skip");
        Dictionary<string, string> data = new() { ["action"] = action };
        if (action is "lubu-kill" or "kusanagi-enter-kill")
        {
            var consequences = targets.ToDictionary(target => target.InstanceId,
                target => action == "lubu-kill"
                    ? $"选择〈{target.Name}〉；确认后继续返还2张士气，返还完成后击杀该军团。"
                    : $"选择〈{target.Name}〉；确认后击杀该军团。",
                StringComparer.OrdinalIgnoreCase);
            if (optional)
            {
                data["skip"] = "不发动";
                consequences["skip"] = "不返还士气，也不发动这次登场时效果。";
            }
            var sourceName = string.IsNullOrWhiteSpace(item.SourceName) ? "卡牌效果" : item.SourceName;
            data = WithPromptNarrative(data,
                action == "lubu-kill"
                    ? new(sourceName,
                        $"〈{sourceName}〉的登场时效果可以返还2张士气，击杀对方1张天灾等级为1或2的军团。",
                        "请选择1个合法目标，或选择“不发动”；选择目标后还需完成士气返还。",
                        L12PromptWaitingAction.TargetSelection, consequences)
                    : new(sourceName,
                        $"〈{sourceName}〉的登场时效果必须选择并击杀对方1张费用不高于2的军团。",
                        "请选择1个合法目标；这个效果不能跳过，确认后将击杀所选军团。",
                        L12PromptWaitingAction.TargetSelection, consequences));
        }
        CreatePrompt(item.Controller, "target", text, choices, 1, 1, "card-effect", item.StackItemId,
            data: data);
    }
}
