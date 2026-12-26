namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private static readonly HashSet<string> S1ExtendedEnterCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0001", "S01-0004",
        "S01-0110", "S01-0111", "S01-0112", "S01-0114", "S01-0115",
        "S01-0402", "S01-0403", "S01-0406", "S01-0407", "S01-0408", "S01-0411", "S01-0412",
    };

    private static readonly HashSet<string> S1ExtendedTacticCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0005", "S01-0006", "S01-0007", "S01-0008", "S01-0009", "S01-0010", "S01-0011",
        "S01-0013", "S01-0014",
    };

    private static readonly HashSet<string> S1ExtendedAttackCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0111", "S01-0402", "S01-0406", "S01-0408",
    };

    internal static readonly HashSet<string> S1ExtendedDeathCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0001", "S01-0004", "S01-0110", "S01-0111", "S01-0112", "S01-0115",
        "S01-0403", "S01-0407", "S01-0412",
    };

    internal static readonly HashSet<string> S1ExtendedAfterAttackCards = new(StringComparer.OrdinalIgnoreCase);

    private static bool HasS1ExtendedImmediateEffect(string cardId, string trigger)
        => trigger == "enter" ? S1ExtendedEnterCards.Contains(cardId) || HasS1FactionImmediateEffect(cardId, trigger)
            : S1ExtendedTacticCards.Contains(cardId) || HasS1FactionImmediateEffect(cardId, trigger);

    private List<L12AbilityView> GetAbilities(string cardId)
    {
        cardId = _catalog.MoraleIdentities.CanonicalEffectCardId(cardId);
        if (L12StructuredCardSemantics.ExtendedRangeRule(cardId) is { } rangeRule)
            return [new("extendedRange", $"{rangeRule.CostText}：进攻后排{(rangeRule.AllowsMaster ? "和主宰" : "")}")];
        return cardId switch
        {
        Nezha => [new("nezhaReveal", "返还3士气，翻开叠放的衍生卡")],
        Spear => [new("nezhaSpear", "火尖枪：以4000兵力进攻对方主宰")],
        Sash => [new("nezhaSash", "混天绫：回库并限制下次重置")],
        Ring => [new("nezhaRing", "乾坤圈：弃置军团并分配伤害")],
        "S01-0004" => [new("destroyInfiltrator", "消耗2士气：击杀此军团")],
        "S01-0105" => [new("searchBrothers", "检索关羽/张飞")],
        "S01-0109" => [new("addMorale", "追加士气")],
        "S01-0116" => [new("xishiExchange", "弃置自身并返还1士气：替换登场")],
        "S01-0117" => [new("artifactDraw", "返还1活跃士气：抽取1张牌。"), new("artifactSearch", "弃置1张手牌：查看牌库顶部3张牌，选择其中1张【天廷】卡牌，展示并加入手牌，其余卡牌自选顺序返回牌库顶部或底部。")],
        "S01-0415" => [new("revealHidden", "主动：翻回正面，作为军团恢复公开状态。")],
        "S01-0417" => [new("kusanagiDebuff", "选择对方1张军团，本回合费用-1。"), new("kusanagiStrong", "选择我方1张【高天原】军团，本回合获得强攻。")],
        "S01-01C1" => [new("factionAddActive", "我方 回合1次 可消耗2士气：从士气牌库追加1张活跃的士气。"), new("factionZeroRecovery", "我方 回合1次 我方士气为0张时，可从士气牌库追加2张休整的士气。")],
        "S01-04C1" => [new("factionDrawMove", "我方 回合1次 可消耗2士气：抽取1张牌。随后可选择我方1张活跃的军团进行1格位移。")],
        "S01-01M1" => [new("drawCycle", "消耗1张活跃士气：抽取1张牌，再将1张手牌放回牌库顶部或底部。"), new("nonLethal", "返还4张士气：对方主宰失去1点血量，此效果不能令其血量低于1。")],
        "S01-04M2" =>
        [
            new("frontBuff", "我方 回合1次 可消耗1士气：选择我方1张【高天原】军团，本回合位于前排进攻时兵力+2000。"),
            new("kusanagi", "消耗2士气：将我方〈草薙剑〉置入前排，视为1张兵力5000的【武者】军团。（草薙剑仍可发动其效果）〈草薙剑〉离场时：可选择将其放回牌库顶部。"),
        ],
        "S02-0003" => [new("disableCounters", "主动休整：直到我方下个回合开始前，战场上所有反击战术无法发动。")],
        "S02-0104" => [new("shennongReset", "主动休整 返还1士气：重置我方主宰其中1个效果的使用次数。")],
        "S02-05C1" =>
        [
            new("olympusMoraleFlip", "我方 回合1次 可消耗1士气：翻转1张士气。"),
            new("godPowerDraw", "我方 回合1次 可消耗并翻转1神力：抽取1张牌。"),
        ],
        "S02-05M2" => [new("prometheusTopThree", "我方 回合1次 消耗1神力：查看牌库顶部3张牌，选择其中1张【奥林匹斯】卡牌，展示并加入手牌，其余卡牌自选顺序返回牌库顶部或底部。")],
        "S02-01M1" => [new("wukongTransform", "我方 回合1次 可返还2至8士气：将此主宰作为【斗士】军团在我方前排活跃登场，兵力=本次返还的士气数量×1000，在登场回合即可进攻，且在我方回合结束时/进攻后返回主宰区。")],
        "S02-03M1" => [new("thorCharge", "我方回合 当我方主宰血量不高于3时，可消耗2士气：本回合我方所有【阿斯加德】军团在登场时获得冲锋。以上效果发动后，我方主宰本局游戏无法因任何效果增加血量。")],
        "S02-0301" => [new("thorHammerRevive", "我方 回合1次 当此军团在墓地时，可将墓地3张其他卡牌自选顺序返回我方牌库底部：将此军团活跃登场。")],
        "S02-05D1" =>
        [
            new("divinityFlipMorale", "我方 回合1次 可翻转1张士气。"),
            new("divinityPower", "我方 回合1次 可消耗并翻转2神力：选择回收并登场，或对对方所有军团造成合计6000兵力的伤害。"),
            new("divinityFreePromotion", "主动休整：本回合我方下1张【奥林匹斯】军团「晋升登场」无需消耗并翻转神力。"),
        ],
        "S02-05M1" => [new("artemisBuff", "我方 回合1次 可消耗1神力或弃置1张手牌：选择我方1张【奥林匹斯】军团，本回合获得强攻或震击。")],
        "S02-0510" => [new("hippolytaRevive", "主动休整 消耗3士气并弃置1张手牌：选择墓地1张费用不高于4的【奥林匹斯】军团活跃登场。")],
        "S02-06D1" =>
        [
            new("avalonRecover", "我方 回合1次 可消耗2符文：选择墓地中1张军团和1张战术加入手牌。随后，本回合从手牌中打出的下1张战术卡无需消耗费用。"),
            new("avalonDebuff", "主动休整 选择对方1张军团，本回合兵力-4000。"),
        ],
        "S02-06M1" => [new("morriganReadyOnKill", "我方 回合1次 可消耗2符文：选择我方1张【彼界】军团，在本回合其下一次击杀对方军团后转为活跃。")],
        "S02-0520" =>
        [
            new("forgePromotionDiscount", "主动休整 消耗1士气：本回合我方下1张军团「晋升登场」消耗并翻转的神力-1。"),
            new("forgeReadyOnKill", "主动休整 消耗1士气：选择我方1张【晋升者】以外的【奥林匹斯】军团，在本回合其下一次击杀对方军团后转为活跃。"),
        ],
        "S02-06C1" =>
        [
            new("factionGainRune", "我方 回合1次 可消耗2士气：获得1符文。"),
            new("runeUse", "我方 回合1次 可消耗1符文：选择试炼+1，或抽取1张牌。"),
        ],
        "S02-06S3" => [new("completeTrial", "试炼达到8：完成《湖中仙女的馈赠》。")],
        "S02-06S4" => [new("completeTrial", "试炼达到8：完成《寻找圣杯之旅》。")],
        "S02-06S5" =>
        [
            new("completeTrial", "试炼达到8：完成《芬尼亚传奇》。"),
            new("fenianReady", "我方 回合1次 可消耗1符文：将我方1张〈芬恩〉或原本兵力不高于4000的【彼界】军团转为活跃。"),
        ],
        "S02-06S6" =>
        [
            new("completeTrial", "试炼达到8：完成《十字军东征》。"),
            new("crusadeTrialNoLoss", "消耗1符文：选择我方1张【试炼军团】，本回合下一次进攻无损。"),
            new("crusadeRichardPiercing", "消耗2符文：本回合我方1张〈狮心王理查一世〉击杀时获得贯穿。"),
            new("crusadeRecover", "消耗2符文：弃置1张手牌，并将墓地1张只有【彼界】特征的卡牌加入手牌。"),
        ],
            _ => GetStarterRemainingAbilityViews(cardId) is { Count: > 0 } starterAbilities
                ? starterAbilities
                : GetS1FactionAbilities(cardId) is { Count: > 0 } s1Abilities ? s1Abilities : GetS2FactionAbilities(cardId),
        };
    }

    private bool TryResolveS1ExtendedEnter(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "黑胡子蒂奇":
            case "teach-enter-discard":
                BeginBlackbeardSimultaneousDiscard(item);
                return true;
            case "teach-enter-draw":
                DrawForBothInOrder(item, item.Controller, firstCount: 2, secondCount: 1);
                FinishStackItem(item);
                return true;
            case "无名的渗透者":
                var infiltratorWasTapped = card.Tapped;
                card.Tapped = true;
                RegisterPresentationFact(item, AddPlayerCardStateTransitionEvent(
                    item.Controller, card, fromTapped: infiltratorWasTapped, toTapped: true,
                    "无名的渗透者因登场效果转为休整"));
                card.CannotAttack = true;
                card.CannotSupport = true;
                AddEvent("effect", item.Controller, "无名的渗透者休整登场，且不可进攻或支援", card);
                FinishStackItem(item);
                return true;
            case "墨子":
            {
                var choices = PublicLegions(player).Where(target => L12StructuredCardRules.HasFaction(player, target, "tianting")).Select(target => target.InstanceId).ToList();
                if (!CanReturnMorale(player, 1) || choices.Count == 0) { FinishStackItem(item); return true; }
                choices.Add("skip");
                CreatePrompt(item.Controller, "optional-targets", "可返还1士气：选择我方最多2张【天廷】军团获得免死", choices,
                    1, Math.Min(2, choices.Count - 1), "card-effect", item.StackItemId,
                    data: new Dictionary<string, string> { ["action"] = "mozi-immortal" });
                return true;
            }
            case "诸葛亮":
            {
                var next = State.DisasterDeck.FirstOrDefault();
                AddEvent("private-disaster-reveal", item.Controller, next is null ? "诸葛亮查看天灾牌库：没有下一张天灾" : $"诸葛亮查看下一张天灾：{next.Name}", next is null ? [] : [next]);
                CreatePrompt(item.Controller, "option", "诸葛亮：可将天灾值增加或减少1点", ["-1", "0", "1"], 1, 1,
                    "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "zhuge-disaster" });
                return true;
            }
            case "孙武":
                if (!CanReturnMorale(player, 1)) { FinishStackItem(item); return true; }
                CreatePrompt(item.Controller, "optional", "是否返还1士气，使本回合从手牌打出的下1张战术卡无需费用？", ["yes", "no"], 1, 1,
                    "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "sunwu-free-tactic" });
                return true;
            case "秦良玉":
                AddMorale(player, 1, tapped: true);
                AddEvent("effect", item.Controller, "秦良玉从士气牌库追加1张休整士气", card);
                FinishStackItem(item);
                return true;
            case "织田信长":
                PromptEnemyLegion(item, "nobunaga-kill", "织田信长：击杀对方1张费用不高于4的军团", target => L12StructuredCardRules.CurrentCostAtMost(target, 4), false);
                return true;
            case "上杉谦信":
            {
                var x = State.Players.SelectMany(owner => owner.Field[1]).Count(target => target is { CardType: "tactic" });
                PromptEnemyLegion(item, "kenshin-kill", $"上杉谦信：击杀对方1张费用不高于{x}的军团", target => L12StructuredCardRules.CurrentCostAtMost(target, x), false);
                return true;
            }
            case "土方岁三":
                item.Data["hijikata-step"] = "2";
                PromptEnemyLegion(item, "hijikata-enter-kill", "土方岁三：击杀对方1张费用不高于2的军团", target => L12StructuredCardRules.CurrentCostAtMost(target, 2), true);
                return true;
            case "坂本龙马":
            {
                var declaredTargets = PublicTriggerDeclared(item, "moveTargets")
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                if (declaredTargets.Length > 0)
                {
                    var destinations = new[] { PublicTriggerDeclared(item, "moveSlot1"), PublicTriggerDeclared(item, "moveSlot2") };
                    if (declaredTargets.Length == 2
                        && TryGetDeclaredPublicLegion(item.Controller, declaredTargets[0], card => card.Tapped,
                            out _, out var first, out var firstRow, out var firstSlot)
                        && TryGetDeclaredPublicLegion(item.Controller, declaredTargets[1], card => card.Tapped,
                            out _, out var second, out var secondRow, out var secondSlot)
                        && destinations[0] == $"{secondRow}:{secondSlot}" && destinations[1] == $"{firstRow}:{firstSlot}")
                    {
                        player.Field[firstRow][firstSlot] = second;
                        player.Field[secondRow][secondSlot] = first;
                        first.LastMovedTurn = State.TurnSerial;
                        second.LastMovedTurn = State.TurnSerial;
                        RecordLegionMovement(item.Controller, first, firstRow, secondRow);
                        RecordLegionMovement(item.Controller, second, secondRow, firstRow);
                        AddPlayerBattlefieldMovementEvent("move", item.Controller,
                            $"坂本龙马使{first.Name}与{second.Name}互换阵地",
                            new([
                                BattlefieldMovementFact(first, item.Controller,
                                    firstRow, firstSlot, secondRow, secondSlot),
                                BattlefieldMovementFact(second, item.Controller,
                                    secondRow, secondSlot, firstRow, firstSlot),
                            ]), first, second);
                        FinishStackItem(item); return true;
                    }
                    var moved = 0;
                    for (var index = 0; index < declaredTargets.Length; index++)
                        if (TryMoveDeclaredPublicLegion(item, item.Controller, declaredTargets[index],
                                destinations.ElementAtOrDefault(index), null, requireAdjacent: false,
                                "所选对象已离场、不再是公开军团或声明位置已失效",
                                target => $"坂本龙马使〈{target.Name}〉位移", recordFailure: false))
                            moved++;
                    if (moved == 0)
                        RecordTargetSettlementFailure(item, string.Join('|', declaredTargets),
                            "全部已声明军团或位移位置在逆结算后失效");
                    else if (moved < declaredTargets.Length)
                        AddEvent("effect", item.Controller,
                            $"〈坂本龙马〉有{declaredTargets.Length - moved}个已声明对象在逆结算后失效；其余对象继续结算",
                            FindSource(item) is { } currentSource ? [currentSource] : []);
                    FinishStackItem(item); return true;
                }
                FinishStackItem(item); return true;
            }
            case "高杉晋作":
                if (!Draw(player, 1)) { SetWinner(OpposingLeader(item.Controller), "高杉晋作效果抽牌时牌库为空"); FinishStackItem(item); return true; }
                PromptEnemyLegion(item, "takasugi-debuff", "高杉晋作：选择对方1张军团，本回合费用-2", _ => true, false);
                return true;
            case "安倍晴明":
            {
                var choices = PublicLegions(player).Select(target => target.InstanceId).ToArray();
                if (choices.Length == 0) { FinishStackItem(item); return true; }
                CreatePrompt(item.Controller, "target", "安倍晴明：选择我方1张军团，获得免死直到下个我方回合开始前", choices, 1, 1,
                    "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "abe-immortal" });
                return true;
            }
            case "立花誾千代":
                PromptEnemyLegion(item, "tachibana-debuff", "立花誾千代：选择对方1张军团，本回合费用-3", _ => true, false);
                return true;
            default:
                return TryResolveS1FactionEnter(item, card);
        }
    }

    private bool TryResolveS1ExtendedTactic(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        var enemy = State.Players[OpposingLeader(item.Controller)];
        switch (AtomicFlowKey(item, card))
        {
            case "volley-effect":
            {
                var mode = CompositeDeclared(item, "volleyMode").SingleOrDefault();
                if (mode is "mode:front" or "mode:back")
                {
                    var row = mode == "mode:front" ? 0 : 1;
                    var targets = enemy.Field[row].Where(target => target is not null)
                        .Cast<L12CardInstance>().ToArray();
                    if (targets.Length == 0)
                    {
                        item.Data["effectResultStatus"] = "skipped";
                        RecordPlayerSafeEffectReason(item, row == 0
                            ? "对方前排没有可处理的军团"
                            : "对方后排没有可处理的军团");
                    }
                    foreach (var target in targets)
                        AddTimedModifier(target, -2000, 0, State.TurnSerial, card.Name);
                }
                else
                {
                    var targetId = CompositeDeclared(item, "singleTarget").SingleOrDefault();
                    var target = DeclaredEnemyTarget(item.Controller, targetId);
                    if (target is not null) AddTimedModifier(target, VolleySingleTroopsDelta, 0, State.TurnSerial, card.Name);
                    else RecordTargetSettlementFailure(item, targetId, "所选对方军团已离场或不再是军团");
                }
                FinishStackItem(item);
                return true;
            }
            case "evil-ritual-effect":
                DamageMasterNonLethal(OpposingLeader(item.Controller), 1, card.Name);
                FinishStackItem(item);
                return true;
            case "strategic-transfer-effect":
            {
                // 只有旧检查点仍携带未支付的回手对象。新的费用已在入栈前结清。
                if (item.Data.GetValueOrDefault("repeatedEffectOnly") != "true"
                    && CompositeDeclared(item, "returnTarget").SingleOrDefault() is { } returnTargetId)
                {
                    var target = DeclaredOwnLegionTarget(item.Controller, returnTargetId);
                    if (target is not null) MoveFieldCardToZone(player, target, "hand", "因战略转移返回手牌");
                    else RecordTargetSettlementFailure(item, returnTargetId, "所选我方军团已离场或不再是军团");
                }
                var buffTargetId = CompositeDeclared(item, "buffTarget").SingleOrDefault();
                var buffTarget = DeclaredOwnLegionTarget(item.Controller, buffTargetId);
                if (buffTarget is not null) AddTimedModifier(buffTarget, 2000, 0, State.TurnSerial, card.Name);
                else RecordTargetSettlementFailure(item, buffTargetId, "所选我方军团已离场或不再是军团");
                FinishStackItem(item);
                return true;
            }
            case "forged-orders-effect":
            {
                var targets = CompositeDeclared(item, "moveTargets");
                for (var index = 0; index < targets.Length; index++)
                {
                    var target = DeclaredEnemyTarget(item.Controller, targets[index]);
                    var row = -1;
                    var slot = -1;
                    if (target is not null)
                        _ = FindOnField(enemy, target.InstanceId, out row, out slot);
                    var destination = CompositeDeclared(item, $"moveSlot{index + 1}").SingleOrDefault();
                    if (target is null || destination?.Split(':') is not [var rowText, var slotText]
                        || !int.TryParse(rowText, out var nextRow) || !int.TryParse(slotText, out var nextSlot)
                        || nextRow != 1 - row || nextSlot != slot || enemy.Field[nextRow][nextSlot] is not null
                        || L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId) && nextRow == 1) continue;
                    enemy.Field[row][slot] = null;
                    enemy.Field[nextRow][nextSlot] = target;
                    AddPlayerBattlefieldMovementEvent("move", item.Controller,
                        $"〈伪造密令〉使〈{target.Name}〉位移",
                        new([BattlefieldMovementFact(target, enemy.PlayerIndex,
                            row, slot, nextRow, nextSlot)]), target);
                    RecordLegionMovement(OpposingLeader(item.Controller), target, row, nextRow);
                }
                FinishStackItem(item);
                return true;
            }
            case "plague-effect":
            {
                var targetId = CompositeDeclared(item, "lockTarget").SingleOrDefault();
                var legion = FindOnField(enemy, targetId, out _, out _);
                if (legion is not null) LockUntilNextResetByEffect(item, legion);
                var morale = enemy.Morale.FirstOrDefault(candidate => candidate.InstanceId == targetId);
                if (morale is not null) LockUntilNextResetByEffect(item, morale);
                FinishStackItem(item);
                return true;
            }
            case "野外扎营":
            case "camp-search":
            {
                var top = player.Library.Take(3).ToArray();
                item.Data["camp-top"] = string.Join('|', top.Select(candidate => candidate.InstanceId));
                var choices = top.Where(candidate => IsCampSearchCandidate(player, candidate))
                    .Select(candidate => candidate.InstanceId).ToList();
                if (top.Length == 0)
                {
                    item.Data["effectResultStatus"] = "skipped";
                    AddEvent("effect-noop", item.Controller, "野外扎营结算时牌库为空，跳过查看与选择");
                    FinishStackItem(item);
                    return true;
                }
                if (choices.Count == 0)
                {
                    CompleteCampPick(item, "skip");
                    return true;
                }
                var data = new Dictionary<string, string>
                {
                    ["action"] = "camp-pick",
                    ["choiceMode"] = "required-add",
                    ["displayCardIds"] = string.Join('|', top.Select(card => card.InstanceId))
                };
                foreach (var candidate in top) AddPromptCardData(data, candidate);
                AddUnavailableCardChoiceReasons(data, top.Select(card => card.InstanceId), choices,
                    "只能选择与主宰阵营相同的军团");
                CreatePrompt(item.Controller, "search", "野外扎营：选择其中1张与主宰阵营相同的军团加入手牌", choices, 1, 1,
                    "card-effect", item.StackItemId, data: data);
                return true;
            }
            case "兵临城下":
                foreach (var target in State.Players[OpposingLeader(item.Controller)].Field[0].Where(target => target is not null).Cast<L12CardInstance>())
                    AddTimedModifier(target, -1000, 0, State.TurnSerial, "兵临城下");
                State.Players[OpposingLeader(item.Controller)].BackRowCannotSupport = true;
                AddEvent("effect", item.Controller, "兵临城下：对方前排军团本回合兵力-1000，后排军团无法支援", card);
                FinishStackItem(item);
                return true;
            case "前线侦查":
            case "scout-reveal":
            {
                enemy = State.Players[PrivateOpponent(item.Controller)];
                AddPresentationEvent("effect", item.Controller,
                    $"前线侦查查看对方全部{enemy.Hand.Count}张手牌", "S01-0013", "opponent-hand",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["count"] = enemy.Hand.Count.ToString(),
                    }, card);
                ConfirmPrivateCardView(item, $"前线侦查：查看对方全部{enemy.Hand.Count}张手牌",
                    enemy.Hand, "scout-view-confirm");
                return true;
            }
            case "scout-shuffle-effect":
            {
                enemy = State.Players[PrivateOpponent(item.Controller)];
                if (enemy.Hand.Count == 0) { FinishStackItem(item); return true; }
                CreatePrompt(enemy.PlayerIndex, "card", "前线侦查：选择1张手牌洗回牌库",
                    enemy.Hand.Select(card => card.InstanceId), 1, 1, "card-effect", item.StackItemId,
                    data: new Dictionary<string, string> { ["action"] = "scout-shuffle" });
                return true;
            }
            case "camp-heal":
                HealMaster(item.Controller, 1, "野外扎营");
                FinishStackItem(item);
                return true;
            case "camp-draw":
                if (!Draw(player, 1)) SetWinner(OpposingLeader(item.Controller), "野外扎营抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            case "ritual-draw":
                if (!Draw(player, 1)) SetWinner(OpposingLeader(item.Controller), "祭天仪式抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            case "ritual-disaster":
                if (int.TryParse(CompositeDeclared(item, "disasterValue").SingleOrDefault(), out var delta))
                    AdjustDisasterValue(delta);
                FinishStackItem(item);
                return true;
            default:
                return TryResolveS1FactionTactic(item, card);
        }
    }

    private bool TryResolveS1ExtendedAttack(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "诸葛亮":
                BeginZhugePeek(item);
                return true;
            default:
                return TryResolveS1FactionAttack(item, card);
        }
    }

    private bool TryResolveS1ExtendedDeath(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        if (TryResolveDrawDiscardSegment(item, card)) return true;
        if (TryResolveGraveToHandTrigger(item, card)) return true;
        if (TryResolveHandLegionSummonTrigger(item, card)) return true;
        switch (AtomicFlowKey(item, card))
        {
            case "黑胡子蒂奇":
                if (PublicTriggerDeclared(item, "mode") != "mode:use") { FinishStackItem(item); return true; }
                Draw(player, 2);
                PromptDiscard(item, item.Controller, 1, "黑胡子蒂奇：抽牌后弃置1张手牌", "teach-death-discard");
                return true;
            case "无名的渗透者":
            {
                var ownerIndex = card.OwnerIndex is >= 0 and <= 1 ? card.OwnerIndex.Value : item.Controller;
                if (!Draw(State.Players[ownerIndex], 1)) SetWinner(1 - ownerIndex, "无名的渗透者所有者因阵亡效果抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            }
            case "墨子":
                if (!Draw(player, 1)) SetWinner(OpposingLeader(item.Controller), "墨子阵亡效果抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            case "诸葛亮":
                BeginZhugePeek(item);
                return true;
            case "孙武":
            {
                var target = PublicTriggerDeclared(item, "recoverTarget");
                if (State.DisasterValue <= 4 && player.Graveyard.Any(candidate => candidate.InstanceId == target
                        && candidate.CardType == "tactic" && L12StructuredCardRules.CurrentCostAtMost(candidate, 4)))
                    MoveGraveToHand(player, target, item);
                FinishStackItem(item); return true;
            }
            case "荆轲":
            {
                var target = PublicTriggerDeclared(item, "killTarget");
                if (!string.IsNullOrWhiteSpace(target)
                    && DeclaredEnemyTarget(item.Controller, target, legion => legion.Troops <= 2000) is not null)
                    KillTarget(item, target, "被荆轲阵亡效果击杀");
                else RecordTargetSettlementFailure(item, target,
                    "所选军团已离场、不再是军团或当前兵力已高于2000");
                FinishStackItem(item); return true;
            }
            case "上杉谦信":
            {
                var selected = PublicTriggerDeclared(item, "entryCards")
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var destinations = new[] { PublicTriggerDeclared(item, "entrySlot1"), PublicTriggerDeclared(item, "entrySlot2") };
                SetDeclaredCounterTactics(item, selected, destinations);
                FinishStackItem(item); return true;
            }
            case "坂本龙马":
            {
                var entry = PublicTriggerDeclared(item, "entryCard");
                var slot = PublicTriggerDeclared(item, "entrySlot");
                if (player.Hand.Any(candidate => candidate.InstanceId == entry && candidate.CardType == "legion"
                        && L12StructuredCardRules.HasFaction(player, candidate, "gaotianyuan")
                        && L12StructuredCardRules.CurrentCostAtMost(candidate, 3))
                    && EmptySlots(player).Contains(slot, StringComparer.OrdinalIgnoreCase))
                    SummonFromHand(player, entry, slot, tapped: true);
                else AddEvent("effect-cancelled", item.Controller,
                    "坂本龙马已声明的手牌军团或登场位置失效；效果取消", card);
                FinishStackItem(item); return true;
            }
            case "立花誾千代":
                if (State.TachibanaDeathFieldCostProtocolEnabled)
                    (player.TachibanaDeathFieldCostGrantedTurns ??= []).Add(State.TurnSerial);
                else
                    foreach (var target in PublicLegions(State.Players[OpposingLeader(item.Controller)]))
                        AddTimedModifierUntilNextOwnEnd(target, 0, -1, item.Controller, "立花誾千代");
                AddEvent("effect", item.Controller, "立花誾千代阵亡：直到下个我方回合结束前，对方所有军团费用-1", card);
                FinishStackItem(item);
                return true;
            default:
                return TryResolveS1FactionDeath(item, card);
        }
    }

    private bool TryResolveS1ExtendedAfterAttack(L12StackItem item, L12CardInstance card) => TryResolveS1FactionAfterAttack(item, card);

    private bool TryContinueS1Extended(L12StackItem item, L12Prompt prompt, List<string> chosen, L12Command command)
    {
        var action = prompt.Data.GetValueOrDefault("action") ?? string.Empty;
        var player = State.Players[item.Controller];
        var enemy = State.Players[OpposingLeader(item.Controller)];
        var source = FindSource(item);
        switch (action)
        {
            case "teach-discard":
            {
                if (!CommitSimultaneousPrivateSelection(item, prompt, "teach-discard",
                        "teach-discard", chosen)) return true;
                for (var chooserIndex = 0; chooserIndex < State.Players.Length; chooserIndex++)
                {
                    var chooser = State.Players[chooserIndex];
                    var selected = item.Data.GetValueOrDefault($"teach-discard:{chooserIndex}")?
                        .Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
                    foreach (var id in selected) MoveHandToGrave(chooser, id, causedByEffect: true);
                }
                FinishStackItem(item);
                return true;
            }
            case "teach-death-discard":
                MoveHandToGrave(player, chosen[0], causedByEffect: true); FinishStackItem(item); return true;
            case "mozi-immortal":
                if (chosen.Contains("skip")) { FinishStackItem(item); return true; }
                BeginEffectMoraleReturn(item, 1, "mozi-immortal", new() { ["targets"] = string.Join('|', chosen) }); return true;
            case "zhuge-disaster":
                AdjustDisasterValue(int.Parse(chosen[0])); FinishStackItem(item); return true;
            case "zhuge-peek-pay":
                if (chosen[0] == "no") { FinishStackItem(item); return true; }
                BeginEffectMoraleReturn(item, 1, "zhuge-peek");
                return true;
            case "zhuge-artifact":
            {
                var artifact = player.Resolving.First(candidate => candidate.InstanceId == item.Data["zhuge-card"]);
                player.Resolving.Remove(artifact);
                if (chosen[0] == "play")
                {
                    artifact.OwnerIndex ??= item.Controller;
                    artifact.SummonRound = State.Round;
                    artifact.Tapped = false;
                    PlaceArtifactInRelicZone(item.Controller, artifact);
                    ApplyDisasterLevelOnEntry(item.Controller, artifact, deferTriggerUntilStackSettles: true);
                    AddEvent("play", item.Controller,
                        $"诸葛亮使〈{artifact.Name}〉无需消耗费用活跃登场", artifact);
                    ResolveOnPlayContinuousEffects(item.Controller, artifact, fromHand: false);
                    RecalculateContinuousTroops();
                    if (HasImmediateEffect(artifact, "enter"))
                        QueueOrPushTriggeredEffect(item.Controller, artifact, "enter", "【登场时】效果");
                }
                else AddPreviouslyRevealedCardToHandByEffect(player, artifact, "library",
                    $"诸葛亮将{artifact.Name}加入手牌");
                FinishStackItem(item); return true;
            }
            case "sunwu-free-tactic":
                if (chosen[0] == "yes") BeginEffectMoraleReturn(item, 1, "free-tactic");
                else FinishStackItem(item); return true;
            case "nobunaga-kill":
            case "kenshin-kill":
                if (chosen[0] != "skip") KillTarget(item, chosen[0], $"被{source?.Name}击杀");
                FinishStackItem(item); return true;
            case "hijikata-enter-kill":
                if (chosen[0] != "skip" && !KillTarget(item, chosen[0], "被土方岁三击杀"))
                {
                    OverrideEffectKillContinuation(item, "legacy-hijikata-next");
                    return true;
                }
                ContinueLegacyHijikataAfterKill(item);
                return true;
            case "takasugi-debuff":
            case "tachibana-debuff":
            {
                var target = DeclaredEnemyTarget(item.Controller, chosen[0]);
                if (target is not null) target.CostModifier += action == "tachibana-debuff" ? -3 : -2;
                FinishStackItem(item); return true;
            }
            case "abe-immortal":
            {
                var target = DeclaredOwnLegionTarget(item.Controller, chosen[0]);
                if (target is not null) GrantImmortalUntilNextTurnStart(target, item.Controller);
                FinishStackItem(item); return true;
            }
            case "camp-pick":
                CompleteCampPick(item, chosen[0]); return true;
            case "camp-order":
                CompleteCampOrder(item, chosen); return true;
            case "scout-view-confirm":
                FinishStackItem(item); return true;
            case "scout-shuffle":
            {
                if (State.Variant is not null && !SameSide(prompt.PlayerIndex, item.Controller))
                    enemy = State.Players[prompt.PlayerIndex];
                var target = enemy.Hand.FirstOrDefault(candidate => candidate.InstanceId == chosen[0]);
                if (target is null)
                {
                    RecordTargetSettlementFailure(item, chosen[0], "所选手牌已离开对方手牌区");
                    FinishStackItem(item);
                    return true;
                }
                enemy.Hand.Remove(target); ResetCardForPrivateZone(target); enemy.Library.Add(target); ShuffleLibrary(enemy, "前线侦查结算");
                PublishLibraryReturn(item.Controller, enemy.PlayerIndex, "shuffled", [target], false);
                FinishStackItem(item); return true;
            }
            case "ambush-buff":
            {
                var target = DeclaredOwnLegionTarget(item.Controller, chosen[0]);
                if (target is not null && CounterTacticCanAffect(item, target))
                    ApplyPlayerThisTurnTroopsModifier(target, 2000, item.Controller, "伏击");
                FinishStackItem(item); return true;
            }
            case "empty-city-block":
                if (chosen[0] == "yes") BeginEffectMoraleReturn(item, 1, "empty-city-block");
                else FinishStackItem(item); return true;
            case "last-stand-mode":
            {
                var rested = PublicLegions(enemy).Where(card => card.Tapped).ToArray();
                if (chosen[0] == "all")
                {
                    foreach (var target in rested) ApplyCounterModifier(item, target, -1000, 0, "拼死反抗", targeted: false);
                    FinishStackItem(item);
                }
                else if (rested.Length == 0) FinishStackItem(item);
                else CreatePrompt(item.Controller, "target", "拼死反抗：选择对方1张休整军团，直到下个我方回合结束前兵力-2000",
                    rested.Select(card => card.InstanceId), 1, 1, "card-effect", item.StackItemId,
                    data: new Dictionary<string, string> { ["action"] = "last-stand-single" });
                return true;
            }
            case "last-stand-single":
            {
                var target = DeclaredEnemyTarget(item.Controller, chosen[0]);
                if (target is not null) ApplyCounterModifier(item, target, -2000, 0, "拼死反抗");
                FinishStackItem(item); return true;
            }
            case "seppuku-cost":
            {
                var target = DeclaredEnemyTarget(item.Controller, chosen[0]);
                if (target is not null) ApplyCounterModifier(item, target, 0, -2, "切腹仪式");
                FinishStackItem(item); return true;
            }
            case "wisdom-discard":
            {
                var targetStack = State.EffectStack.FirstOrDefault(stack => stack.StackItemId == item.Targets.FirstOrDefault());
                if (chosen[0] == "abandon")
                {
                    if (targetStack is not null) targetStack.Negated = true;
                    AddEvent("effect-abandoned", prompt.PlayerIndex, "智慧法典使发动者不弃牌并放弃当前效果");
                }
                else
                {
                    MoveHandToGrave(State.Players[prompt.PlayerIndex], chosen[0], causedByEffect: false);
                    if (targetStack is not null)
                    {
                        var marker = $"{item.Controller}|{item.SourceInstanceId}";
                        var rewards = targetStack.Data.GetValueOrDefault("wisdomRewards") ?? string.Empty;
                        targetStack.Data["wisdomRewards"] = string.IsNullOrEmpty(rewards) ? marker : $"{rewards};{marker}";
                    }
                }
                FinishStackItem(item);
                return true;
            }
            default:
                return TryContinueS1Faction(item, prompt, chosen, command);
        }
    }

    private CommandResult? TryBeginS1ExtendedActiveAbility(int playerIndex, L12CardInstance source, string ability)
    {
        if (ability == "xishiExchange" && source.CardId == "S01-0116")
        {
            var player = State.Players[playerIndex];
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep
                {
                    Kind = "card", Text = "西施：选择手牌中最多 1 张兵力不高于 2000 的其他军团",
                    ValidChoices = player.Hand.Where(card => card.CardType == "legion" && card.CardId != "S01-0116" && card.Troops <= 2000
                        && CanSummonLegionFromHand(player, card)
                        && (EffectEntryBattlefieldChoices(playerIndex, card).Any()
                            || SourceSlotAfterCost(playerIndex, source.InstanceId) is not null)).Select(card => card.InstanceId).ToList(),
                    DeclarationKey = "entryCard",
                    MinChoose = 0,
                    MaxChoose = 1,
                },
                new L12ActivationSelectionStep
                {
                    Kind = "effect-entry-battlefield", Text = "西施：选择该军团活跃登场的战场", ValidChoices = ["dynamic"],
                    DeclarationKey = "entryBattlefield", ReferenceDeclarationKey = "entryCard", IncludeSourceSlotAfterCost = true,
                    SkipWhenPreviousStepEmpty = true,
                },
                new L12ActivationSelectionStep
                {
                    Kind = "prospective-entry-slot", Text = "西施：预先选择该军团活跃登场的位置", ValidChoices = ["dynamic"],
                    DeclarationKey = "entrySlot", ReferenceDeclarationKey = "entryCard", IncludeSourceSlotAfterCost = true,
                    SkipWhenPreviousStepEmpty = true,
                },
            ]);
        }
        if (ability is "extendedRange" or "destroyInfiltrator" or "revealHidden")
            return CommitActiveAbility(playerIndex, source, ability, null);
        return TryBeginS1FactionActiveAbility(playerIndex, source, ability);
    }

    private CommandResult? TryCommitS1ExtendedActiveAbility(int playerIndex, L12CardInstance source, string ability, string? target, string onceKey, bool? useTombGuards,
        bool returnMoralePrepaid = false)
    {
        var player = State.Players[playerIndex];
        bool ConsumeMorale(int cost) => useTombGuards switch
        {
            true => TryConsumeMorale(player, cost, preferTombGuards: true, allowTombGuards: true),
            false => TryConsumeMorale(player, cost, preferTombGuards: false, allowTombGuards: false),
            _ => TryConsumeMorale(player, cost),
        };
        switch (ability)
        {
            case "extendedRange" when L12StructuredCardSemantics.ExtendedRangeRule(source.CardId) is { } rangeRule:
            {
                if (ExtendedRangeSourceUnavailableReason(player, source) is { } rangeError) return CommandResult.Reject(rangeError);
                var paid = rangeRule.ConsumeMorale > 0 ? ConsumeMorale(rangeRule.ConsumeMorale)
                    : returnMoralePrepaid || ReturnMorale(player, rangeRule.ReturnMorale);
                if (!paid) return CommandResult.Reject(rangeRule.ConsumeMorale > 0
                    ? $"需要消耗{rangeRule.ConsumeMorale}张活跃士气" : $"需要返还{rangeRule.ReturnMorale}张士气");
                break;
            }
            case "xishiExchange" when source.CardId == "S01-0116":
            {
                if (!IsValidXishiDeclaration(player, source, target))
                    return CommandResult.Reject("声明的手牌目标、战场或位置不再合法");
                if (!returnMoralePrepaid && !CanReturnMorale(player, 1)) return CommandResult.Reject("需要返还1张士气");
                if (!returnMoralePrepaid) ReturnMorale(player, 1);
                RemoveFromField(player, source, true, "被西施效果弃置", leaveKind: L12FieldLeaveKind.Discard);
                break;
            }
            case "destroyInfiltrator" when source.CardId == "S01-0004":
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要消耗2张活跃士气");
                break;
            case "revealHidden" when source.CardId == "S01-0415":
                if (!source.Hidden) return CommandResult.Reject("服部半藏当前已经为正面");
                break;
            default:
                return TryCommitS1FactionActiveAbility(playerIndex, source, ability, target, onceKey, useTombGuards, returnMoralePrepaid);
        }
        var data = new Dictionary<string, string> { ["ability"] = ability };
        if (!string.IsNullOrWhiteSpace(target)) data["target"] = target;
        if (ability == "xishiExchange")
        {
            var values = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var declared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["summonMode"] = [values.Length == 3 ? "mode:summon" : "mode:none"],
            };
            if (values.Length == 3)
            {
                declared["entryCard"] = [values[0]];
                declared["entryBattlefield"] = [values[1]];
                declared["entrySlot"] = [values[2]];
            }
            foreach (var pair in CompositeFirstSegmentData("active:S01-0116:xishiExchange", declared))
                data[pair.Key] = pair.Value;
        }
        PushEffect(playerIndex, source, "active", "主动效果", data: data);
        return CommandResult.Ok();
    }

    private void ContinueLegacyHijikataAfterKill(L12StackItem item)
    {
        if (item.Data.GetValueOrDefault("hijikata-step") == "2")
        {
            item.Data["hijikata-step"] = "1";
            PromptEnemyLegion(item, "hijikata-enter-kill",
                "土方岁三：击杀对方1张费用不高于1的军团",
                target => L12StructuredCardRules.CurrentCostAtMost(target, 1), true);
            return;
        }
        FinishStackItem(item);
    }

    private bool TryResolveS1ExtendedActive(L12StackItem item, L12CardInstance? source, string ability)
    {
        var player = State.Players[item.Controller];
        switch (ability)
        {
            case "extendedRange" when L12StructuredCardSemantics.ExtendedRangeRule(item.SourceCardId) is { } rangeRule:
                var current = FindOnField(player, item.SourceInstanceId, out _, out _);
                if (current is null || !IsFieldLegion(current))
                {
                    RecordResolutionFailure(item, "来源已不在我方战场或已不是军团");
                    FinishStackItem(item); return true;
                }
                current.CanAttackBackUntilTurn = State.TurnSerial;
                if (rangeRule.AllowsMaster) current.CanAttackBackAndMasterUntilTurn = State.TurnSerial;
                FinishStackItem(item); return true;
            case "xishiExchange":
            {
                switch (AtomicFlowKey(item))
                {
                    case "xishi-summon":
                    {
                        var declared = item.Data.GetValueOrDefault("target", string.Empty)
                            .Split('|', StringSplitOptions.RemoveEmptyEntries);
                        if (declared.Length != 3 || ParseEffectEntryBattlefieldChoice(declared[1]) is not { } battlefield)
                            RecordResolutionFailure(item, "已声明的手牌军团或登场战场格式不完整");
                        else if (!TrySummonFromHand(player, declared[0], declared[2], tapped: false, battlefield,
                                     candidate => candidate.CardType == "legion"
                                         && candidate.CardId != "S01-0116" && candidate.Troops <= 2000))
                            RecordTargetSettlementFailure(item, declared[0],
                                "已声明的手牌军团、登场战场或位置在响应逆结算后失效；不改选其他对象");
                        FinishStackItem(item); return true;
                    }
                    case "xishi-draw":
                        Draw(player, 1); FinishStackItem(item); return true;
                    default:
                        FinishStackItem(item); return true;
                }
            }
            case "destroyInfiltrator" when source is not null:
                if (FindPublicCard(source.InstanceId, out var battlefieldController) is not null)
                    KillTarget(item, source.InstanceId, "被主动效果击杀");
                FinishStackItem(item); return true;
            default:
                return TryResolveS1FactionActive(item, source, ability);
        }
    }

    private void BeginZhugePeek(L12StackItem item)
    {
        if (!CanReturnMorale(State.Players[item.Controller], 1)) { FinishStackItem(item); return; }
        CreatePrompt(item.Controller, "optional", "诸葛亮：是否返还1士气，展示牌库顶部1张牌并加入手牌？", ["yes", "no"], 1, 1,
            "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "zhuge-peek-pay" });
    }

    private static IEnumerable<L12CardInstance> PublicLegions(L12PlayerState player)
        => player.Field.SelectMany(row => row).Where(card => card is not null && !card.Hidden && IsFieldLegion(card)).Cast<L12CardInstance>();

    private static IEnumerable<L12CardInstance> PublicFactionLegions(L12PlayerState player, string faction)
        => PublicLegions(player).Where(card => L12StructuredCardRules.HasFaction(player, card, faction));

    private void BeginBlackbeardSimultaneousDiscard(L12StackItem item)
    {
        var prompted = 0;
        for (var playerIndex = 0; playerIndex < State.Players.Length; playerIndex++)
        {
            var hand = State.Players[playerIndex].Hand;
            var actual = Math.Min(2, hand.Count);
            item.Data[$"teach-discard:{playerIndex}"] = string.Empty;
            if (actual == 0) continue;
            CreatePrompt(playerIndex, "discard", "黑胡子蒂奇：弃置合计2张手牌",
                hand.Select(card => card.InstanceId), actual, actual, "card-effect", item.StackItemId, isPrivate: true,
                data: new Dictionary<string, string>
                {
                    ["action"] = "teach-discard", ["sourceZone"] = "hand", ["layout"] = "single-row",
                    ["simultaneous"] = "true",
                });
            prompted++;
        }
        if (prompted > 0) return;
        FinishStackItem(item);
    }

    private void PromptDiscard(L12StackItem item, int playerIndex, int count, string text, string action)
    {
        var hand = State.Players[playerIndex].Hand;
        var actual = Math.Min(count, hand.Count);
        if (actual == 0)
        {
            FinishStackItem(item);
            return;
        }
        CreatePrompt(playerIndex, "discard", text, hand.Select(card => card.InstanceId), actual, actual, "card-effect", item.StackItemId,
            data: new Dictionary<string, string> { ["action"] = action, ["sourceZone"] = "hand", ["layout"] = "single-row" });
    }

    private bool MoveHandToGrave(L12PlayerState player, string instanceId, bool causedByEffect,
        L12CardInstance? source = null)
        => MoveHandToGraveWithPresentationSequence(player, instanceId, causedByEffect, source, out _);

    private bool MoveHandToGraveWithPresentationSequence(L12PlayerState player, string instanceId, bool causedByEffect,
        L12CardInstance? source, out long discardPresentationSequence)
    {
        discardPresentationSequence = 0;
        var card = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == instanceId);
        if (card is null) return false;
        player.Hand.Remove(card);
        ResetCardForPrivateZone(card);
        player.Graveyard.Add(card);
        var authoritativeSource = source;
        if (authoritativeSource is null && State.IsResolvingStack && State.EffectStack.LastOrDefault() is { } origin)
            authoritativeSource = FindAuthoritativeCard(origin.SourceInstanceId) ?? origin.SourceSnapshot;
        if (authoritativeSource is not null
            && (authoritativeSource.CardType == "master" || authoritativeSource.CardId == player.MasterId))
            player.HandDiscardedByMasterThisTurn = true;
        AddEvent("discard", player.PlayerIndex, $"{player.Name}弃置{card.Name}", card);
        AttachPublicHandDiscardOriginToLastEvent(player.PlayerIndex, card);
        discardPresentationSequence = State.EventSequence;
        NotifyCardDiscarded(player, card, "hand", causedByEffect);
        return true;
    }

    private void MoveGraveToHand(L12PlayerState player, string instanceId, L12StackItem item)
    {
        var card = player.Graveyard.FirstOrDefault(candidate => candidate.InstanceId == instanceId);
        if (card is null) return;
        if (!CanEnterHandOrLibrary(card)) { AddEvent("replacement", player.PlayerIndex, $"{card.Name}不能进入手牌，仍置于墓地", card); return; }
        player.Graveyard.Remove(card);
        ResetCardForPrivateZone(card);
        PubliclyRevealThenAddCardToHandByEffect(player, card, "graveyard",
            $"〈{card.Name}〉从墓地公开加入手牌", $"{card.Name}从墓地回到手牌", item);
        AddEvent("return", player.PlayerIndex, $"{card.Name}从墓地回到手牌", card);
    }

    private int ExpiryAtNextOwnEnd(int controller) => State.TurnSerial + (State.ActivePlayer == controller ? 0 : 1);
    private int ExpiryAtNextOwnStart(int controller) => State.TurnSerial + (State.ActivePlayer == controller ? 1 : 0);

    private void ApplyCounterModifier(L12StackItem item, L12CardInstance target, int troops, int cost,
        string source, bool targeted = true)
    {
        if (CounterTacticCanAffect(item, target, targeted))
            AddTimedModifierUntilNextOwnEnd(target, troops, cost, item.Controller, source);
    }

    private bool CounterTacticCanAffect(L12StackItem item, L12CardInstance target, bool targeted = true)
    {
        if (!L12StructuredCardRules.HasSummonTurnCounterTacticProtection(target, State.Round)) return true;
        if (targeted) RecordTargetSettlementFailure(item, target.InstanceId, "该军团登场回合不受反击战术效果影响");
        return false;
    }

    private const int VolleySingleTroopsDelta = -4000;

    private void AddTimedModifierUntilNextOwnEnd(L12CardInstance card, int troops, int cost, int controller, string source)
        => AddTimedModifier(card, troops, cost, ExpiryAtNextOwnEnd(controller), source,
            State.OwnerTurnEndModifierProtocolEnabled
                ? new L12OwnerTurnEndExpiry { Controller = controller, GrantedTurnSerial = State.TurnSerial }
                : null);

    private void AddTimedModifier(L12CardInstance card, int troops, int cost, int expiry, string source,
        L12OwnerTurnEndExpiry? ownerTurnEndExpiry = null)
    {
        var troopsBeforeModifier = card.Troops;
        // A pre-fix consumed lethal event may legally remain at raw zero.  Only an
        // exact current protection fingerprint makes a later negative layer a new
        // cancellable cause; an arbitrary already-lethal card must not gain one.
        var extendsProtectedLethalState = troops < 0 && troopsBeforeModifier <= 0
            && State.Players.Any(player =>
                FindOnField(player, card.InstanceId, out _, out _) is not null
                && HasCurrentLethalEventProtection(player, card));
        var modifierIndex = card.TimedModifiers.Count;
        var modifier = new L12TimedModifier { TroopsDelta = troops, CostDelta = cost,
            ExpiresAfterTurn = expiry, Source = source, OwnerTurnEndExpiry = ownerTurnEndExpiry,
            TroopsLayerId = State.TimedTroopsReductionAbsorptionProtocolEnabled && troops != 0
                ? L12DerivedStats.NextTroopsLayerId(card) : null };
        card.TimedModifiers.Add(modifier);
        card.Troops += troops; card.CostModifier += cost;
        AbsorbTimedTroopsReduction(card, modifier);
        if (troops < 0 && (troopsBeforeModifier > 0 && card.Troops <= 0
                || extendsProtectedLethalState))
            RecordPendingLethalTroopsEffectContribution(card, modifierIndex);
    }

    private void CompleteCampPick(L12StackItem item, string choice)
    {
        var player = State.Players[item.Controller];
        var topIds = item.Data["camp-top"].Split('|', StringSplitOptions.RemoveEmptyEntries);
        if (choice != "skip")
        {
            var selected = player.Library.FirstOrDefault(card => card.InstanceId == choice
                && IsStillInInspectedLibrarySet(item, "camp-top", card)
                && IsCampSearchCandidate(player, card));
            if (selected is null)
            {
                item.Data["effectResultStatus"] = "failed";
                AddEvent("effect-failed", item.Controller, "野外扎营已选择的牌库卡牌在结算步骤中失效");
            }
            else
            {
                player.Library.Remove(selected);
                PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                    $"野外扎营展示〈{selected.Name}〉并加入手牌", $"{selected.Name}因效果加入手牌",
                    "S01-0007", "reveal-add");
            }
        }
        else if (topIds.Any(id => player.Library.Any(card => card.InstanceId == id
                     && IsCampSearchCandidate(player, card))))
        {
            item.Data["effectResultStatus"] = "failed";
            AddEvent("effect-failed", item.Controller,
                "野外扎营升级前选择不加入手牌，但当前存在必须选择的合法军团");
        }
        var remaining = topIds.Where(id => id != choice && player.Library.Any(card => card.InstanceId == id)).ToArray();
        if (remaining.Length <= 1)
        {
            CompleteCampOrder(item, remaining.ToList());
            return;
        }
        CreateLibraryPlacementPrompt(item, remaining, "camp-order", "all-bottom",
            "野外扎营：调整其余卡牌的顺序，然后全部放回牌库底部。");
    }

    private void CompleteCampOrder(L12StackItem item, List<string> order)
    {
        var player = State.Players[item.Controller];
        var returned = new List<L12CardInstance>();
        foreach (var id in order)
        {
            var card = player.Library.FirstOrDefault(candidate => candidate.InstanceId == id); if (card is null) continue;
            player.Library.Remove(card); player.Library.Add(card);
            returned.Add(card);
        }
        PublishLibraryPlacementReturn(item, returned);
        FinishStackItem(item);
    }

    private IEnumerable<int> EffectEntryBattlefieldChoices(int ownerIndex, L12CardInstance card,
        L12TriggerCandidate? vacatingSetCounterSource = null)
    {
        var candidates = card.CardId == "S01-0004" ? Enumerable.Range(0, State.Players.Length) : [ownerIndex];
        return candidates.Where(index => vacatingSetCounterSource is null
            ? EmptySlots(State.Players[index]).Any()
            : FreshSetCounterEntrySlotsAfterSourceVacates(vacatingSetCounterSource, index).Count > 0);
    }

    private static string EffectEntryBattlefieldChoice(int playerIndex) => $"battlefield:{playerIndex}";

    private static int? ParseEffectEntryBattlefieldChoice(string? choice)
        => choice is not null && choice.StartsWith("battlefield:", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(choice.AsSpan("battlefield:".Length), out var playerIndex)
            && playerIndex is >= 0 and <= 1
                ? playerIndex
                : null;

    /// <summary>
    /// 严格结算已声明的手牌登场：只能移动同一张仍在手牌区的实例，不能把它在响应
    /// 期间移入墓地/牌库后的同实例当作替代对象，也不能覆盖或改选位置。调用方据返回值
    /// 决定本效果段是否失败及是否可继续“随后”段。
    /// </summary>
    private bool TrySummonFromHand(L12PlayerState player, string cardId, string slotChoice, bool tapped,
        int? targetPlayerIndex = null, Func<L12CardInstance, bool>? candidateRule = null)
    {
        var card = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == cardId
            && candidate.CardType == "legion" && (candidateRule?.Invoke(candidate) ?? true));
        if (card is null) return false;
        if (HandLegionBlockReasonForCurrentDisaster(player, card) is { } handBlockReason)
        {
            AddEvent("effect-cancelled", player.PlayerIndex, handBlockReason, card);
            return false;
        }
        var battlefield = targetPlayerIndex ?? player.PlayerIndex;
        if (battlefield < 0 || battlefield >= State.Players.Length
            || battlefield != player.PlayerIndex && card.CardId != "S01-0004"
            || !EmptySlots(State.Players[battlefield]).Contains(slotChoice, StringComparer.OrdinalIgnoreCase)) return false;
        var (row, slot) = ParseSlot(slotChoice);
        player.Hand.Remove(card);
        ResetCardForFieldEntry(card);
        card.OwnerIndex ??= player.PlayerIndex; card.Tapped = tapped; card.SummonRound = State.Round;
        State.Players[battlefield].Field[row][slot] = card;
        if (battlefield != player.PlayerIndex)
            AddPlayerPublicPlacementEvent(battlefield, $"{card.Name}{(tapped ? "休整" : "活跃")}登场",
                card, player.PlayerIndex, battlefield, row, slot);
        else
            AddEvent("put", battlefield, $"{card.Name}{(tapped ? "休整" : "活跃")}登场", card);
        CompleteEffectLegionEntry(battlefield, card, "hand");
        return true;
    }

    private void SummonFromHand(L12PlayerState player, string cardId, string slotChoice, bool tapped,
        int? targetPlayerIndex = null)
        => _ = TrySummonFromHand(player, cardId, slotChoice, tapped, targetPlayerIndex);

    /// <summary>
    /// Shared candidate/settlement predicate for effects that move a legion from
    /// the controller's hand onto a battlefield. The direct play path has the
    /// same rule, but effect-generated hand entries must not bypass it.
    /// </summary>
    private string? HandLegionBlockReasonForCurrentDisaster(L12PlayerState owner, L12CardInstance card)
        => L12ActiveDisasterRules.HandLegionBlockReason(
            State.ActiveDisaster?.CardId, card, owner.Library.FirstOrDefault());

    private bool CanSummonLegionFromHand(L12PlayerState owner, L12CardInstance card)
        => HandLegionBlockReasonForCurrentDisaster(owner, card) is null;

    private bool IsCounterTactic(string cardId)
        => _catalog.Cards.TryGetValue(cardId, out var definition)
            && L12CounterTacticRules.IsCounterTactic(definition);

    private bool CanUseS1ReactionAtStack(string cardId, int playerIndex, L12StackItem top)
    {
        if (top.Controller == playerIndex) return false;
        var timing = ResponseTimingContext(top);
        var defendingPlayer = State.PendingDefense is null ? -1 : DefendingSeat(State.PendingDefense);
        if (RequiresMoraleResponseCost(cardId) && !CanReturnMorale(State.Players[playerIndex], 1)) return false;
        if (L12StructuredCardRules.RequiresOwnLegionResponseTarget(cardId))
            return PublicLegions(State.Players[playerIndex]).Any()
                && (top.Trigger == "opponent-attack"
                    ? playerIndex == defendingPlayer
                    : IsRespondableCardEffectActivation(top));
        return cardId switch
        {
            "S01-0020" or "S01-0120" => timing.Trigger == "opponent-attack" && playerIndex == defendingPlayer,
            "S01-0224" => IsRespondableCardEffectActivation(top)
                && FindSource(top)?.CardType is "tactic" or "artifact",
            _ => false,
        };
    }

    private void CommitS1ReactionResponse(int playerIndex, L12CardInstance response, string targetStackId,
        string? declaredTarget = null, IReadOnlyDictionary<string, string>? data = null)
    {
        var player = State.Players[playerIndex];
        if (FindOnField(player, response.InstanceId, out var row, out var slot) is not null) player.Field[row][slot] = null;
        response.Hidden = false;
        player.Resolving.Add(response);
        var item = new L12StackItem
        {
            StackItemId = $"stack-{++State.StackSequence}", Controller = playerIndex,
            SourceInstanceId = response.InstanceId, SourceCardId = response.CardId, SourceName = response.Name,
            Trigger = "reaction", Text = "反击战术效果",
        };
        item.Targets.Add(targetStackId);
        if (!string.IsNullOrWhiteSpace(declaredTarget)) item.Data["target"] = declaredTarget;
        if (data is not null)
            foreach (var pair in data) item.Data[pair.Key] = pair.Value;
        State.EffectStack.Add(item);
        AddEvent("response", playerIndex, $"{player.Name}发动〈{response.Name}〉", response);
        PublishEffectPresentation("effect-response", playerIndex, response, item.Trigger, item.Text, item.Data);
        ObserveDeclaredTacticEffect(item, response);
        State.ResponseWindow = CreateResponseWindow(playerIndex);
        OfferResponse();
    }

    private void ResolveS1ReactionEffect(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var source = FindOnField(player, item.SourceInstanceId, out var sourceRow, out var sourceSlot);
        if (source is not null)
        {
            player.Field[sourceRow][sourceSlot] = null;
            source.Hidden = false;
            player.Resolving.Add(source);
        }
        switch (AtomicFlowKey(item))
        {
            case "hidden-pass-summon":
            {
                var entryId = PublicTriggerDeclared(item, "entryCard");
                var slot = PublicTriggerDeclared(item, "entrySlot");
                var battlefield = DeclaredEntryBattlefield(item.Controller, StarterDeclaredOne(item, "entryBattlefield"));
                if (battlefield is null || !TrySummonFromHand(player, entryId, slot, tapped: false, battlefield,
                        card => L12StructuredCardRules.CurrentCostAtMost(card, 4)
                            && L12StructuredCardRules.HasFaction(player, card, "tianting")))
                    AddEvent("effect-failed", item.Controller,
                        "暗度陈仓已发动，但选择的军团或登场位置在结算前失效；已返还的士气不返还");
                FinishStackItem(item);
                return;
            }
            case "伏击":
            {
                var target = PublicLegions(player).FirstOrDefault(card => card.InstanceId == item.Data.GetValueOrDefault("target"));
                if (target is null) RecordTargetSettlementFailure(item, item.Data.GetValueOrDefault("target"),
                    "所选我方军团已离场");
                else if (CounterTacticCanAffect(item, target))
                    ApplyPlayerThisTurnTroopsModifier(target, 2000, item.Controller, "伏击");
                FinishStackItem(item);
                return;
            }
            case "战斗至黎明":
            case "battle-until-dawn-buff":
            {
                var targets = PublicLegions(player).ToArray();
                if (targets.Length == 0) RecordTargetSettlementFailure(item, null, "我方当前没有军团可以增加兵力");
                foreach (var target in targets)
                    if (CounterTacticCanAffect(item, target, targeted: false))
                        AddTimedModifier(target, 1000, 0, State.TurnSerial, "战斗至黎明");
                FinishStackItem(item); return;
            }
            case "battle-until-dawn-draw":
                ResolveConditionalResponseDraw(item, player.Graveyard.Count >= 5, "墓地卡牌数量已少于5张");
                return;
            case "空城计":
            case "empty-city-block":
            {
                var targetStack = DeclaredResponseTimingTarget(item);
                if (targetStack?.Trigger == "opponent-attack") DeclareEffectBlock(item, targetStack);
                else RecordTargetSettlementFailure(item, item.Targets.FirstOrDefault(), "原进攻已离开堆叠或不再是进攻事件");
                FinishStackItem(item);
                return;
            }
            case "empty-city-draw":
                ResolveConditionalResponseDraw(item,
                    !player.Field[0].Any(card => card is not null && IsFieldLegion(card)), "我方前排已有军团");
                return;
            case "拼死反抗":
            {
                var declared = item.Data.GetValueOrDefault("declaredTargets");
                if (declared == "mode:all")
                {
                    var targets = PublicLegions(State.Players[OpposingLeader(item.Controller)])
                        .Where(card => card.Tapped).ToArray();
                    if (targets.Length == 0) item.Data["effectResultStatus"] = "skipped";
                    foreach (var target in targets)
                        ApplyCounterModifier(item, target, -1000, 0, "拼死反抗", targeted: false);
                }
                else
                {
                    var target = PublicLegions(State.Players[OpposingLeader(item.Controller)])
                        .FirstOrDefault(card => card.InstanceId == declared && card.Tapped);
                    if (target is not null) ApplyCounterModifier(item, target, -2000, 0, "拼死反抗");
                    else RecordTargetSettlementFailure(item, declared,
                        "所选军团已离场或不再处于休整状态");
                }
                FinishStackItem(item);
                return;
            }
            case "切腹仪式":
                Draw(player, 1);
                var seppukuTarget = DeclaredEnemyTarget(item.Controller, item.Data.GetValueOrDefault("declaredTargets"));
                if (seppukuTarget is not null)
                    ApplyCounterModifier(item, seppukuTarget, 0, -2, "切腹仪式");
                FinishStackItem(item);
                return;
            case "seppuku-draw":
                if (!Draw(player, 1))
                {
                    item.Data["effectResultStatus"] = "failed";
                    item.Data.Remove("compositePlan");
                }
                FinishStackItem(item);
                return;
            case "seppuku-cost":
            {
                var declaredTarget = PublicTriggerDeclared(item, "costTarget");
                var target = DeclaredEnemyTarget(item.Controller, declaredTarget);
                if (target is not null)
                    ApplyCounterModifier(item, target, 0, -2, "切腹仪式");
                else
                    RecordTargetSettlementFailure(item, declaredTarget,
                        "所选对方军团已离场；若发动时原本无对象则仅跳过本段");
                FinishStackItem(item);
                return;
            }
            case "摄政皇权":
            case "regency-entry":
            {
                var declaredCard = PublicTriggerDeclared(item, "entryCard");
                var battlefield = ParseEffectEntryBattlefieldChoice(PublicTriggerDeclared(item, "entryBattlefield"))
                    ?? item.Controller;
                var slot = PublicTriggerDeclared(item, "entrySlot");
                var valid = !string.IsNullOrWhiteSpace(declaredCard)
                    && player.Hand.Any(card => card.InstanceId == declaredCard && card.CardType == "legion"
                        && L12StructuredCardRules.CurrentCostAtMost(card, 3)
                        && EffectEntryBattlefieldChoices(item.Controller, card).Contains(battlefield))
                    && EmptySlots(State.Players[battlefield]).Contains(slot, StringComparer.OrdinalIgnoreCase);
                if (valid)
                {
                    SummonFromHand(player, declaredCard, slot, tapped: false, battlefield);
                }
                else
                {
                    AddEvent("effect-failed", item.Controller,
                        "摄政皇权已发动，但声明的手牌军团或登场位置在结算前失效");
                }
                FinishStackItem(item);
                return;
            }
            case "复仇血鹰":
            case "blood-eagle-debuff":
                foreach (var target in PublicLegions(State.Players[OpposingLeader(item.Controller)]))
                    ApplyCounterModifier(item, target, -1000, 0, "复仇血鹰", targeted: false);
                FinishStackItem(item);
                return;
            case "blood-eagle-recover":
            {
                var order = CompositeDeclared(item, "graveOrder");
                if (order is not [var handId, var bottomId])
                {
                    RecordResolutionFailure(item, "墓地对象的去向声明不完整");
                    FinishStackItem(item); return;
                }
                ResolveDeclaredGraveDestinations(item, handId, bottomId,
                    card => card.InstanceId != item.SourceInstanceId
                        && L12StructuredCardRules.HasFaction(player, card, "asgard"));
                FinishStackItem(item);
                return;
            }
            case "锡瓦的卡巴":
                if (!string.IsNullOrWhiteSpace(PublicTriggerDeclared(item, "entrySlot")))
                {
                    if (TrySummonFromHand(player, item.SourceInstanceId,
                            PublicTriggerDeclared(item, "entrySlot"), false, candidateRule:
                            candidate => candidate.CardId == "S01-0213"))
                    {
                        var lockedMorale = player.Morale.FirstOrDefault(card => card.Tapped);
                        if (lockedMorale is not null) LockUntilNextResetByEffect(item, lockedMorale);
                    }
                    else
                    {
                        var failedKaba = player.Hand.FirstOrDefault(card => card.InstanceId == item.SourceInstanceId
                            && card.CardId == "S01-0213");
                        if (failedKaba is not null)
                        {
                            player.Hand.Remove(failedKaba);
                            ResetCardForPrivateZone(failedKaba);
                            player.Graveyard.Add(failedKaba);
                            AddEvent("move", item.Controller,
                                "〈锡瓦的卡巴〉声明的登场位置在逆结算后被占用，按单卡裁定置入墓地", failedKaba);
                        }
                        RecordResolutionFailure(item,
                            "来源已不在手牌区或预先选择的登场位置在响应逆结算后失效；不执行下个重置阶段的士气锁定");
                    }
                    FinishStackItem(item); return;
                }
                FinishStackItem(item); return;
            case "不朽之礼":
                if (!Draw(player, 1)) { FinishStackItem(item); return; }
                var declaredGuard = PublicTriggerDeclared(item, "entryCard");
                if (!string.IsNullOrWhiteSpace(declaredGuard) && declaredGuard != "mode:none")
                {
                    ResolveDeclaredGraveLegionSummons(item, [(declaredGuard, PublicTriggerDeclared(item, "entrySlot"))],
                        candidate => candidate.CardId == PublicTriggerTombGuardCard);
                    FinishStackItem(item); return;
                }
                if (item.Data.ContainsKey("declared:entryCard")) { FinishStackItem(item); return; }
                FinishStackItem(item); return;
            case "immortal-gift-draw":
                if (!Draw(player, 1))
                {
                    item.Data["effectResultStatus"] = "failed";
                    item.Data.Remove("compositePlan");
                }
                FinishStackItem(item);
                return;
            case "immortal-gift-summon":
            {
                if (PublicTriggerDeclared(item, "entryMode") != "mode:summon")
                {
                    item.Data["effectResultStatus"] = "declined";
                    FinishStackItem(item);
                    return;
                }
                var plannedGuard = PublicTriggerDeclared(item, "entryCard");
                var battlefield = ParseEffectEntryBattlefieldChoice(
                    PublicTriggerDeclared(item, "entryBattlefield")) ?? item.Controller;
                var slot = PublicTriggerDeclared(item, "entrySlot");
                var valid = !string.IsNullOrWhiteSpace(plannedGuard)
                    && player.Graveyard.Any(card => card.InstanceId == plannedGuard
                        && card.CardId == "S01-0212"
                        && EffectEntryBattlefieldChoices(item.Controller, card).Contains(battlefield))
                    && EmptySlots(State.Players[battlefield]).Contains(slot, StringComparer.OrdinalIgnoreCase);
                if (valid)
                    _ = TrySummonFromAnyPrivateZone(player, battlefield, plannedGuard, slot,
                        tapped: false, presentationOwner: item);
                else
                    RecordTargetSettlementFailure(item, plannedGuard,
                        "所选陵墓守卫、战场或登场位置不再合法");
                FinishStackItem(item);
                return;
            }
            case "智慧法典 卷一":
            {
                var opponent = State.Players[State.EffectStack.FirstOrDefault(t => t.StackItemId == item.Targets.FirstOrDefault())?.Controller ?? OpposingLeader(item.Controller)];
                var choices = opponent.Hand.Select(card => card.InstanceId).Append("abandon").ToArray();
                CreatePrompt(opponent.PlayerIndex, "optional-card", "智慧法典：弃置1张手牌以继续发动本次效果，或放弃当前效果",
                    choices, 1, 1, "card-effect", item.StackItemId, data: new Dictionary<string, string>
                    {
                        ["action"] = "wisdom-discard",
                        ["choiceMode"] = "instant",
                        ["abandon"] = "不弃牌，放弃当前效果",
                    });
                return;
            }
            default:
                FinishStackItem(item); return;
        }
    }

    private void ResolveWisdomCodexReward(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item))
        {
            case "wisdom-draw":
                Draw(player, 1);
                FinishStackItem(item);
                return;
            case "wisdom-recover":
                var target = CompositeDeclared(item, "recoverTarget").SingleOrDefault();
                _ = TryMoveDeclaredGraveCardToHand(item, target,
                    (owner, candidate) => IsWisdomCodexRecoveryCandidate(candidate),
                    "智慧法典将所选墓地卡牌加入手牌",
                    "智慧法典已选择的墓地回收对象已离开墓地或不再符合费用与类型条件");
                FinishStackItem(item);
                return;
            default:
                Draw(player, 1);
                FinishStackItem(item);
                return;
        }
    }

    private bool IsWisdomCodexRecoveryCandidate(L12CardInstance candidate)
        => candidate.CardId != "S01-0224"
            && L12StructuredCardRules.CurrentCostAtMost(candidate, 3)
            && candidate.CardType is "tactic" or "artifact"
            && CanEnterHandOrLibrary(candidate);

    private void QueueS1PostAttackReactions(int attackerPlayer)
    {
        var defenderIndex = 1 - attackerPlayer;
        var defender = State.Players[defenderIndex];
        var candidates = defender.Field[1].Where(card => card is not null
                && L12StructuredCardRules.CanOfferPostAttackReaction(card.CardId)).Cast<L12CardInstance>()
            .Select(counter => IsTrojanHorse(counter)
                ? CreateTriggerCandidate(defenderIndex, counter, "trojan-after-attack", "【对方进攻后】反击战术",
                    new Dictionary<string, string> { ["attacker"] = attackerPlayer.ToString() })
                : CreateTriggerCandidate(defenderIndex, counter, "reaction", "【对方进攻后】反击战术"))
            .Concat(defender.Hand.Where(card => card.CardId == "S01-0213")
                .Select(kaba => CreateTriggerCandidate(defenderIndex, kaba, "reaction", "【对方进攻后】手牌效果")))
            .ToArray();
        QueueTriggerCandidates(candidates);
    }

    private void QueueS1MasterDamageReaction(int damagedPlayer, int? sourcePlayer,
        bool hasNonDisasterDamage)
        => QueueS1MasterDamageReactionCore(damagedPlayer, sourcePlayer,
            allowDamageTriggeredRelicEffects: true, hasNonDisasterDamage: hasNonDisasterDamage);

    private void QueueS1MasterDamageReactionCore(int damagedPlayer, int? sourcePlayer,
        bool allowDamageTriggeredRelicEffects, bool hasNonDisasterDamage)
    {
        var player = State.Players[damagedPlayer];
        var candidates = new List<L12TriggerCandidate>();
        // 卡面："我方主宰因**对方**进攻或效果受到伤害时"。我方自己效果造成的伤害不满足条件，
        // 天灾等中立来源同样不算"对方"，因此只在对家是伤害来源时挂候选。
        if (sourcePlayer == 1 - damagedPlayer)
            candidates.AddRange(player.Field[1]
                .Where(card => card is { CardId: "S01-0021" })
                .Cast<L12CardInstance>()
                .Select(counter => CreateTriggerCandidate(damagedPlayer, counter, "reaction", "【主宰受到伤害时】反击战术")));
        if (player.MasterId == "S01-02M3" && State.ActivePlayer == 1 - damagedPlayer
            && sourcePlayer == 1 - damagedPlayer
            && !player.UsedAbilities.Contains(L12MasterTriggeredUsageRules.Key("medjedDamageResponse", player.PlayerIndex, State.TurnSerial))
            && player.UsedAbilities.Add("pending:medjedDamageResponse"))
        {
            var master = CreateCard(player.MasterId, $"master-{damagedPlayer}");
            candidates.Add(CreateTriggerCandidate(damagedPlayer, master, "medjed-master-damage", "【主宰受到伤害时】效果"));
        }
        if (hasNonDisasterDamage && State.ActivePlayer == damagedPlayer)
        {
            candidates.AddRange(PublicLegions(player)
                .Where(card => card.CardId == "S02-0304" && !card.Tapped)
                .Select(card => CreateTriggerCandidate(damagedPlayer, card, "master-damaged-by-effect", "【我方主宰受到伤害时】效果",
                    new Dictionary<string, string> { ["ability"] = "margaretMasterDamage" })));
        }
        if (allowDamageTriggeredRelicEffects && BuildAnderstorpRingDrawCandidate(damagedPlayer) is { } ringDraw)
            candidates.Add(ringDraw);
        QueueTriggerCandidates(candidates);
    }

    private IEnumerable<L12TriggerCandidate> BuildS1LeaveReactionCandidates(int owner, L12CardInstance left,
        bool includeTombConstruct, bool wasDefeated)
    {
        var player = State.Players[owner];
        var candidates = new List<L12TriggerCandidate>();
        if (left.CardId == "S01-0417" && player.MasterId == "S01-04M2")
        {
            const string effectText = "〈草薙剑〉离场时：可选择将其放回牌库顶部。";
            var master = CreateCard(player.MasterId, $"master-{owner}");
            candidates.Add(CreateTriggerCandidate(owner, master, "leave", effectText,
                new Dictionary<string, string>
                {
                    [SusanooDepartedSwordTarget] = left.InstanceId,
                    ["triggerEffectText"] = effectText,
                }));
        }
        if (includeTombConstruct && left.CardId == "S01-0204" && left.LastKnownAttachedCardIds.Count > 0)
            candidates.Add(CreateTriggerCandidate(owner, left, "leave", "【离场时】效果"));
        if (!IsFieldLegion(left)) return candidates;
        // 入墓和离场都不等于阵亡；这里只消费调用方已有的权威阵亡事实。
        // 独立离场效果仍走下面的原有条件，不随阵亡资格一并过滤。
        if (wasDefeated)
            candidates.AddRange(player.Field[1]
                .Where(card => card is { CardId: "S01-0320" })
                .Cast<L12CardInstance>()
                .Select(bloodEagle => CreateTriggerCandidate(owner, bloodEagle, "reaction", "【我方军团阵亡时】反击战术")));
        if (left.CurrentCost > 2 && State.ActivePlayer != owner)
        {
            candidates.AddRange(player.Field[1]
                .Where(card => card is { CardId: "S01-0223" })
                .Cast<L12CardInstance>()
                .Select(gift => CreateTriggerCandidate(owner, gift, "reaction", "【我方高费用军团离场时】反击战术")));
        }
        return candidates;
    }
}
