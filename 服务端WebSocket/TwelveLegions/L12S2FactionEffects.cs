namespace TwelveLegions.Server;

// 第二季阵营卡效。只收录已经能由规则文本唯一确定的流程；需要额外裁定的卡留在 OPEN-QUESTIONS 中。
public sealed partial class L12GameEngine
{
    private static readonly HashSet<string> S2FactionEnterCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S02-0101", "S02-0102", "S02-0103", "S02-0203", "S02-0204", "S02-0205",
        "S02-0301", "S02-0302", "S02-0303", "S02-0304", "S02-0401", "S02-0402", "S02-0403", "S02-0404",
        "S02-0501", "S02-0502", "S02-0505", "S02-0506", "S02-0507", "S02-0509", "S02-0511", "S02-0513", "S02-0514", "S02-0515", "S02-0517", "S02-0518", "S02-0520", "S02-0611", "S02-0613",
        "S02-0601", "S02-0602", "S02-0603", "S02-0604", "S02-0606", "S02-0607", "S02-0608", "S02-0610", "S02-0612", "S02-0614", "S02-0616", "S02-0617", "S02-0618", "S02-0619",
    };

    private static readonly HashSet<string> S2FactionTacticCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S02-0206", "S02-0207", "S02-0306", "S02-0307", "S02-0405", "S02-0406", "S02-0521", "S02-0522", "S02-0620", "S02-0621", "S02-0622",
    };

    private static readonly HashSet<string> S2FactionAttackCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S02-0103", "S02-0403", "S02-0501", "S02-0509", "S02-0511", "S02-0516", "S02-0517", "S02-0519", "S02-0605", "S02-0606", "S02-0607", "S02-0608", "S02-0612", "S02-0617",
    };

    private static readonly HashSet<string> S2FactionDeathCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S02-01S1", "S02-0202", "S02-0203", "S02-0301", "S02-0402", "S02-0508", "S02-0512", "S02-0518", "S02-0601", "S02-0609", "S02-0613", "S02-0615",
    };

    private static readonly HashSet<string> S2PromotionEnterCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S02-0501", "S02-0503", "S02-0505", "S02-0507",
    };

    private static readonly HashSet<string> S2FactionAfterAttackCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S02-0503", "S02-0602", "S02-0606", "S02-0611", "S02-0608",
    };

    private static bool IsS2FactionAfterAttackCard(string cardId) => S2FactionAfterAttackCards.Contains(cardId);

    private static bool HasS2FactionImmediateEffect(string cardId, string trigger)
        => trigger switch
        {
            "enter" => S2FactionEnterCards.Contains(cardId),
            "play" => S2FactionTacticCards.Contains(cardId),
            "attack" => S2FactionAttackCards.Contains(cardId),
            "death" => S2FactionDeathCards.Contains(cardId),
            "promotion-enter" => S2PromotionEnterCards.Contains(cardId),
            _ => false,
        };

    private static bool IsS2FactionDeathCard(string cardId) => S2FactionDeathCards.Contains(cardId);

    private L12CardInstance? FindKingsSwordOwner(L12PlayerState player)
        => PublicLegions(player).FirstOrDefault(candidate =>
            candidate.AttachedCards.Any(attached => L12StructuredCardSemantics.IsKingsSword(attached.CardId)));

    private static List<L12AbilityView> GetS2FactionAbilities(string cardId) => cardId switch
    {
        "S02-02M1" =>
        [
            new("nephthysSacrifice", "我方 回合1次 可弃置我方战场上任意数量军团，每弃置1张，本回合我方下1张带有天灾等级的【太阳城】军团登场费用-1。"),
        ],
        "S02-0204" => [new("imhotepDiscount", "主动休整：本回合下1张带有天灾等级的【太阳城】军团登场费用-1")],
        "S02-0513" => [new("aristotleDiscount", "主动休整：本回合下一张【奥林匹斯】军团登场费用-1")],
        "S02-0205" =>
        [
            new("scarabSummon", "主动休整：将墓地1张〈增殖的甲虫〉活跃登场"),
            new("scarabDebuff", "我方回合1次：弃置1张手牌，选择对方最多2张军团，本回合兵力-1000"),
        ],
        "S02-0603" => [new("merlinRune", "主动休整 消耗1符文，可选择以下一项。")],
        "S02-0604" => [new("galahadGrailReward", "《寻找圣杯之旅》完成后 可弃置此军团：抽取1张牌，我方主宰增加1点血量。")],
        "S02-0616" => [new("amakineTop", "主动休整 展示牌库顶部1张牌：若其只拥有【彼界】特征，可加入手牌；否则返回牌库顶部或底部。")],
        "S02-0404" =>
        [
            new("magatamaMove", "主动休整：选择战场上1张军团，进行1次骑兵位移。"),
            new("magatamaImmortal", "主动休整：选择我方1张本回合位移过的军团，本回合获得免死。"),
        ],
        _ => [],
    };

    /// <summary>
    /// 统一处理“从区域弃置”产生的卡牌自身触发。调用者必须明确标记手牌弃置
    /// 是否由效果造成；牌库弃置无论是效果还是支付费用，均符合〈信仰狂热者〉文本。
    /// </summary>
    private void NotifyCardDiscarded(L12PlayerState player, L12CardInstance card, string originZone, bool causedByEffect)
        => NotifyCardsDiscarded(player, [card], originZone, causedByEffect);

    private void NotifyCardsDiscarded(L12PlayerState player, IEnumerable<L12CardInstance> cards,
        string originZone, bool causedByEffect)
    {
        // A completed bulk operation offers its collected triggers together.
        // Defeat has priority over every pending discard-trigger interaction.
        if (State.Phase == L12Phase.GameOver || IsDisasterAuthorityActive()) return;
        if (State.ActivePlayer != player.PlayerIndex) return;
        if (originZone != "library" && !(originZone == "hand" && causedByEffect)) return;

        // 候选不占次数：同一弃牌批次的其他同名卡仍可在前者拒绝后发动。
        var candidates = cards.Where(card => card.CardId == "S02-0006"
                && !L12CardNameUsageRules.HasUsed(player, card.CardId))
            .Select(card => CreateTriggerCandidate(player.PlayerIndex, card, "discard-trigger", "弃置时效果",
                new Dictionary<string, string> { ["originZone"] = originZone })).ToArray();
        if (candidates.Length > 0) QueueTriggerCandidates(candidates);
    }

    private void ResolveS2DiscardTrigger(L12StackItem item)
    {
        if (item.SourceCardId != "S02-0006") { FinishStackItem(item); return; }
        item.Data["postResolutionGenerated"] = "faith-zealot-master";
        FinishStackItem(item);
    }

    private void QueueS2MasterMoraleReturnTriggers(int playerIndex, L12CardInstance master, int returned)
    {
        if (returned < 4 || master.CardType != "master") return;
        var player = State.Players[playerIndex];
        var candidates = new List<L12TriggerCandidate>();
        foreach (var liMu in PublicLegions(player).Where(card => card.CardId == "S02-0102"))
        {
            var onceKey = $"trigger:limu-morale:{liMu.InstanceId}:{State.TurnSerial}";
            var pendingKey = $"{onceKey}:pending";
            if (player.UsedAbilities.Contains(onceKey) || !player.UsedAbilities.Add(pendingKey)) continue;
            candidates.Add(CreateTriggerCandidate(playerIndex, liMu, "master-morale-return", "【主宰效果返还士气时】效果",
                new Dictionary<string, string>
                {
                    ["mode"] = "limu", ["onceKey"] = onceKey, ["returned"] = returned.ToString(),
                    ["cleanupReservation"] = pendingKey,
                }));
        }
        if (master.CardId == "S01-01M1"
            && !player.UsedAbilities.Contains($"trigger:xiaotian-morale:{State.TurnSerial}"))
        {
            var xiaotian = CreateCard("S02-01S1", $"p{playerIndex}-xiaotian");
            ApplyAlternateArt(playerIndex, xiaotian);
            candidates.Add(CreateTriggerCandidate(playerIndex, xiaotian, "master-morale-return", "【主宰效果返还士气时】效果",
                new Dictionary<string, string>
                {
                    ["mode"] = "xiaotian", ["ability"] = "xiaotianEntry",
                    ["onceKey"] = $"trigger:xiaotian-morale:{State.TurnSerial}",
                    ["returned"] = returned.ToString(),
                }));
        }
        QueueTriggerCandidates(candidates);
    }

    // Shared boundary for every master effect that returns morale.  Callers only
    // report the source and the number returned; the Li Mu/Xiaotian threshold and
    // once-per-turn reservation stay centralized above.
    private void RegisterMasterEffectMoraleReturn(int playerIndex, L12CardInstance source, int returned)
        => QueueS2MasterMoraleReturnTriggers(playerIndex, source, returned);

    private static L12CardInstance? ReusableDerivedSpecialCard(L12PlayerState player, string cardId)
        => player.Graveyard.LastOrDefault(card => card.CardId == cardId)
            ?? player.Removed.LastOrDefault(card => card.CardId == cardId);

    // 生成数量和实例占用是可变的落地资格，声明、支付提交及结算必须使用同一守卫。
    // 隐藏状态不允许绕过数量上限；跨战场的同实例也不能被再次放置。
    private bool CanPlaceDerivedSpecialCard(L12PlayerState player, string cardId, string generatedInstanceId)
    {
        var instanceId = ReusableDerivedSpecialCard(player, cardId)?.InstanceId ?? generatedInstanceId;
        return L12SpecialDeckRules.CanGenerateDerivedSpecialCard(cardId,
                player.Field.SelectMany(row => row).Count(card => card?.CardId == cardId))
            && !State.Players.SelectMany(owner => owner.Field).SelectMany(row => row)
                .Any(card => card is not null && string.Equals(card.InstanceId, instanceId,
                    StringComparison.OrdinalIgnoreCase));
    }

    private void ResolveS2MasterMoraleReturn(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var onceKey = item.Data.GetValueOrDefault("onceKey") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(onceKey) || !player.UsedAbilities.Contains(onceKey))
        {
            FinishStackItem(item);
            return;
        }
        if (item.Data.GetValueOrDefault("mode") != "xiaotian" || player.Field[0].All(card => card is not null))
        {
            FinishStackItem(item);
            return;
        }
        var destination = PublicTriggerDeclared(item, "slot");
        if (!player.UsedAbilities.Contains(onceKey)
            || !CanPlaceDerivedSpecialCard(player, item.SourceCardId, item.SourceInstanceId)
            || !Enumerable.Range(0, 3).Where(slot => player.Field[0][slot] is null)
                .Select(slot => $"0:{slot}").Contains(destination, StringComparer.OrdinalIgnoreCase))
        {
            AddEvent("effect-cancelled", item.Controller, "哮天犬·稚的登场数量或前排位置已失效；该军团不登场");
            FinishStackItem(item);
            return;
        }
        var xiaotian = ReusableDerivedSpecialCard(player, item.SourceCardId)
            ?? CreatePlayerCard(item.SourceCardId, item.SourceInstanceId, item.Controller);
        ApplyAlternateArt(item.Controller, xiaotian);
        var originZone = player.Graveyard.Contains(xiaotian) ? "graveyard"
            : player.Removed.Contains(xiaotian) ? "removed" : "generated";
        var (row, slot) = ParseSlot(destination);
        player.Graveyard.Remove(xiaotian);
        player.Removed.Remove(xiaotian);
        ResetCardForFieldEntry(xiaotian);
        xiaotian.Tapped = false;
        xiaotian.SummonRound = State.Round;
        player.Field[row][slot] = xiaotian;
        AddEvent("enter", item.Controller, "〈哮天犬·稚〉在前排活跃登场", xiaotian);
        CompleteEffectLegionEntry(item.Controller, xiaotian, originZone);
        FinishStackItem(item);
    }

    private static bool IsProtectedByRestedAmakine(L12PlayerState owner, L12CardInstance target)
        => !target.Tapped && L12StructuredCardRules.IsTrialLegion(target)
            && PublicLegions(owner).Any(L12StructuredCardRules.ProtectsActiveTrialLegions);

    private IEnumerable<string> EffectCavalryDestinations(L12PlayerState battlefield)
        => EmptySlots(battlefield).Where(choice => State.ActiveDisaster?.CardId != "S01-DS03"
            || !choice.StartsWith("1:", StringComparison.Ordinal));

    private bool AdvanceTrial(int playerIndex, int count, L12CardInstance? source = null)
        => AdvanceTrialCore(playerIndex, count, source, queueAngusTrigger: true);

    private bool AdvanceTrialWithoutAngusTrigger(int playerIndex, int count, L12CardInstance? source = null)
        => AdvanceTrialCore(playerIndex, count, source, queueAngusTrigger: false);

    private bool AdvanceTrialCore(int playerIndex, int count, L12CardInstance? source,
        bool queueAngusTrigger, string? playerLogGroupId = null, string? playerLogTiming = null)
    {
        var player = State.Players[playerIndex];
        if (count <= 0) return false;
        var origin = State.IsResolvingStack ? State.EffectStack.LastOrDefault() : null;
        var publicSource = source is { CardType: not "trial", Hidden: false } ? source : null;
        var advanced = false;
        // trial 指向本次实际推进到的那张（结转时为最后一张），Angus 触发与 TrialLevel 都读它。
        L12CardInstance? trial = null;
        var remaining = count;
        // 试炼进度跨张结转：一次推进把当前试炼推到 8 之后，多出来的点数要继续推到下一张
        // 未完成的试炼，而不是被 Math.Min(8, …) 静默吞掉（BUG-20261124-d5ca2036，用户裁定反馈正确）。
        // 「推进点数为 0 就不推进」仍然成立；已被置为 completed 的试炼由 !TrialCompleted 排除。
        while (remaining > 0)
        {
            var current = player.SpecialZones.Trials.FirstOrDefault(card => !card.TrialCompleted
                && card.TrialProgress < 8);
            if (current is null) break;
            var before = current.TrialProgress;
            var applied = Math.Min(8 - before, remaining);
            current.TrialProgress = before + applied;
            remaining -= applied;
            AddStructuredPlayerLogEvent("trial", playerIndex,
                $"《{current.Name}》试炼进度 {before} → {current.TrialProgress}",
                playerLogGroupId ?? origin?.Data.GetValueOrDefault("playerLogGroupId"),
                playerLogTiming ?? origin?.Data.GetValueOrDefault("playerLogTiming") ?? origin?.Trigger,
                new L12PlayerLogSemantic("推进试炼", $"试炼 {before}→{current.TrialProgress}",
                    publicSource?.InstanceId, publicSource?.Name, current.InstanceId, current.Name),
                publicSource is null ? [] : [publicSource]);
            if (current.TrialProgress > before) { advanced = true; trial = current; }
        }
        // TrialLevel 保持原有口径：推进后指向"本次实际推进到的那张试炼"（结转时为最后一张），
        // 不做成多张试炼的聚合值——那会改变既有 UI 语义，与本次缺陷无关。
        if (trial is not null) player.SpecialZones.TrialLevel = trial.TrialProgress;
        if (advanced && queueAngusTrigger) QueueS2AngusTrialAdvanceRune(playerIndex, source ?? trial!);
        return advanced;
    }

    private bool SourceIsFieldCard(int playerIndex, string? instanceId, out L12CardInstance card)
    {
        var found = FindOnField(State.Players[playerIndex], instanceId, out _, out _);
        card = found!;
        return found is not null;
    }

    private bool TryResolveS2FactionEnter(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "亚瑟王":
                if (player.SpecialZones.Runes < 1) { FinishStackItem(item); return true; }
                var existingSwordOwner = FindKingsSwordOwner(player);
                var promptText = existingSwordOwner is null
                    ? "亚瑟王：是否消耗1符文，将〈王者之剑〉叠放在此军团下方？"
                    : "场上已存在〈王者之剑〉。若继续发动，仍会消耗1符文，但不会叠放、生成或转移〈王者之剑〉。";
                CreatePrompt(item.Controller, "optional", promptText,
                    ["yes", "no"], 1, 1, "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-arthur-sword",
                            ["yes"] = "发动",
                            ["no"] = "不发动",
                        },
                        new("亚瑟王",
                            existingSwordOwner is null
                                ? "〈亚瑟王〉的登场时效果正在结算。你可以消耗1符文，将〈王者之剑〉叠放至本次登场的〈亚瑟王〉下方。"
                                : $"〈王者之剑〉已经叠放在〈{existingSwordOwner.Name}〉下方。场上同时只能存在1张〈王者之剑〉；选择继续仍会消耗1符文，但不会生成、移动或叠放新的剑，也不会产生后续结果。",
                            "请选择“发动”并消耗1符文，或选择“不发动”且不消耗符文。",
                            L12PromptWaitingAction.EffectDecision,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["yes"] = existingSwordOwner is null
                                    ? "消耗1符文，并将〈王者之剑〉叠放至本次登场的〈亚瑟王〉下方。"
                                    : "消耗1符文；〈王者之剑〉保持原位，本次效果不产生其他结果。",
                                ["no"] = "不发动本次登场时效果，也不消耗符文。",
                            })));
                return true;
            case "limu-reveal":
                RevealS2LiMuTop(item);
                return true;
            case "limu-draw":
                if (player.Library.Count > 0)
                {
                    if (!Draw(player, 1)) SetWinner(1 - item.Controller, "〈李牧〉效果抽牌时牌库为空");
                }
                else
                    AddEvent("effect-cancelled", item.Controller, "李牧结算抽牌效果时牌库已空；无法抽牌", card);
                FinishStackItem(item);
                return true;
            case "平阳昭公主":
                player.NextMasterDamageToOpponentBecomesTwoUntilTurn = State.TurnSerial;
                AddEvent("effect", item.Controller,
                    "平阳昭公主使本回合我方主宰或其转化的军团对对方主宰造成的下一次伤害变为2", card);
                FinishStackItem(item);
                return true;
            case "赫拉克勒斯·晋升":
                CreatePrompt(item.Controller, "optional", "是否对双方主宰各造成1点非致命伤害？", ["yes", "no"], 1, 1,
                    "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-heracles-entry-damage", ["yes"] = "发动", ["no"] = "不发动",
                        },
                        new("赫拉克勒斯·晋升",
                            "〈赫拉克勒斯·晋升〉的登场时效果正在结算。你可以令双方主宰各受到1点非致命伤害；非致命伤害不会令主宰的生命降至1以下。",
                            "请选择是否发动；不发动时双方主宰都不会受到本次伤害。",
                            L12PromptWaitingAction.EffectDecision,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["yes"] = "双方主宰各受到1点非致命伤害，生命最低保留为1。",
                                ["no"] = "不发动本次登场时效果，双方主宰的生命不变。",
                            })));
                return true;
            case "赫拉克勒斯":
                CreatePrompt(item.Controller, "optional", "赫拉克勒斯：是否抽取2张牌，并弃置1张手牌？", ["yes", "no"], 1, 1,
                    "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-heracles-draw-discard-choice",
                            ["yes"] = "发动", ["no"] = "不发动",
                        },
                        new("赫拉克勒斯",
                            "〈赫拉克勒斯〉的登场时效果正在结算。选择发动后先抽取2张牌，再必须弃置1张手牌以完成效果；这次弃牌属于效果结算，不是发动费用。",
                            "请选择是否发动；不发动时不会抽牌，也不会弃牌。",
                            L12PromptWaitingAction.EffectDecision,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["yes"] = "抽取2张牌，然后必须弃置1张手牌以完成效果。",
                                ["no"] = "不发动本次登场时效果，不抽牌也不弃牌。",
                            })));
                return true;
            case "海伦":
                if (!player.Morale.Any(morale => morale.IsGodPower))
                {
                    FinishStackItem(item);
                    return true;
                }
                PromptDiscard(item, 1 - item.Controller, 1, "海伦：对方弃置1张手牌", "s2-helen-entry-discard");
                return true;
            case "亚里士多德":
                return PromptS2FlipMorale(item, card, optional: true);
            case "匠神锻造炉":
                return PromptS2FlipMorale(item, card, optional: true);
            case "忒修斯":
                return PromptS2FlipMorale(item, card, optional: true, onlyTapped: true);
            case "圣女贞德":
            {
                var handChoices = player.Hand.ToArray();
                var choices = handChoices.Select(candidate => candidate.InstanceId).ToList();
                if (choices.Count == 0) { FinishStackItem(item); return true; }
                var consequences = handChoices.ToDictionary(candidate => candidate.InstanceId,
                    candidate => $"弃置〈{candidate.Name}〉支付费用，使我方主宰直到下个我方回合开始前无法被进攻。",
                    StringComparer.OrdinalIgnoreCase);
                choices.Add("skip");
                consequences["skip"] = "不支付弃牌费用，不获得本次无法被进攻的保护。";
                CreatePrompt(item.Controller, "optional-card", "圣女贞德：可弃置1张手牌，使我方主宰直到下个我方回合开始前无法被进攻", choices, 1, 1,
                    "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-joan-master-guard", ["skip"] = "不发动",
                        },
                        new("圣女贞德",
                            "〈圣女贞德〉的登场时效果正在结算。你可以弃置1张手牌支付费用，使我方主宰直到下个我方回合开始前无法被进攻。",
                            "请选择1张手牌弃置并支付费用，或选择“不发动”；不发动时不会弃牌，也不会获得保护。",
                            L12PromptWaitingAction.CostPayment, consequences)));
                return true;
            }
            // Batch 6F：四张牌的公开模式与冒号前休整/符文费用均已在触发候选阶段声明。
            // 合法 StackItem 会先由 TryResolveTrialAdvanceEffect 消费；这里仅关闭无声明的旧旁路。
            case "加拉哈德" or "兰斯洛特" or "芬恩" or "康斯坦丝":
                FinishStackItem(item);
                return true;
            case "罗宾汉":
            {
                var candidates = player.Hand.Concat(player.Library).Concat(player.Graveyard)
                    .Where(candidate => candidate.CardId == "S02-0609"
                        && (!player.Hand.Contains(candidate) || CanSummonLegionFromHand(player, candidate)))
                    .ToArray();
                if (candidates.Length == 0) { FinishStackItem(item); return true; }
                var squires = candidates.Select(candidate => candidate.InstanceId).Append("skip").ToArray();
                var data = new Dictionary<string, string>
                {
                    ["action"] = "s2-robin-summon-squire",
                    ["skip"] = "不发动",
                    ["layout"] = "single-row",
                    ["displayCardIds"] = string.Join('|', candidates.Select(candidate => candidate.InstanceId)),
                };
                foreach (var candidate in candidates)
                {
                    AddPromptCardData(data, candidate);
                    data[$"{candidate.InstanceId}:zone"] = player.Hand.Contains(candidate) ? "手牌"
                        : player.Library.Contains(candidate) ? "牌库" : "墓地";
                }
                CreatePrompt(item.Controller, "optional-card", "罗宾汉：可从手牌、牌库或墓地选择1张〈侍从骑士〉活跃登场",
                    squires, 1, 1, "card-effect", item.StackItemId,
                    data: BuildS2RobinSummonSquirePromptData(player, item, candidates, data));
                return true;
            }
            case "克劳迪娅":
            {
                if (player.SpecialZones.Runes < 1) { FinishStackItem(item); return true; }
                var targets = PublicLegions(State.Players[1 - item.Controller]).Select(target => target.InstanceId).ToList();
                if (targets.Count == 0) { FinishStackItem(item); return true; }
                targets.Add("skip");
                CreatePrompt(item.Controller, "optional-target", "克劳迪娅：可消耗1符文，选择对方1张军团本回合兵力-2000",
                    targets, 1, 1, "card-effect", item.StackItemId,
                    data: new Dictionary<string, string> { ["action"] = "s2-claudia-debuff", ["skip"] = "不发动" });
                return true;
            }
            case "狮心王理查一世":
                AdvanceTrial(item.Controller, 2, card);
                GrantImmortalUntilNextTurnStart(card, item.Controller);
                return PromptS2RichardEntryAttach(item, card);
            case "库丘林":
                GrantImmortalUntilNextTurnStart(card, item.Controller, frontOnly: true);
                AddEvent("effect", item.Controller, $"{card.Name}直到下个我方回合开始前，在前排获得免死", card);
                FinishStackItem(item);
                return true;
            case "八尺琼勾玉":
            {
                var candidates = player.Library
                    .Where(candidate => L12StructuredCardRules.HasFaction(player, candidate, "gaotianyuan")
                        && candidate.CardType == "legion"
                        && candidate.Profession == "骑兵")
                    .ToArray();
                var choices = candidates.Select(candidate => candidate.InstanceId).ToList();
                choices.Add("skip");
                CreatePrompt(item.Controller, "optional-card",
                    "八尺琼勾玉：可查看牌库，选择1张【高天原】的【骑兵】军团展示并加入手牌，随后重洗牌库",
                    choices, 1, 1, "card-effect", item.StackItemId,
                    data: BuildS2MagatamaSearchPromptData(candidates,
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-magatama-search",
                            ["choiceMode"] = "optional-add",
                            ["skip"] = "不加入手牌",
                        }));
                return true;
            }
            case "卡纽特大帝":
            {
                var choices = PublicLegions(player).Concat(player.Graveyard)
                    .Where(candidate => candidate.CardType == "legion" && L12StructuredCardRules.HasFaction(player, candidate, "asgard")
                        && candidate.InstanceId != card.InstanceId && HasDeathTrigger(candidate))
                    .Select(candidate => candidate.InstanceId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if (choices.Length == 0) { FinishStackItem(item); return true; }
                var data = new Dictionary<string, string>
                {
                    ["action"] = "s2-canute-trigger-deaths",
                    ["selectionConstraint"] = "distinct-card-names",
                    ["layout"] = "single-row",
                };
                foreach (var candidateId in choices)
                    if (FindPromptCard(item.Controller, candidateId) is { } candidate) AddPromptCardData(data, candidate);
                CreatePrompt(item.Controller, "cards", "卡纽特大帝：可选择我方战场或墓地最多2张非同名的【阿斯加德】军团，触发其阵亡时效果",
                    choices, 0, Math.Min(2, choices.Length), "card-effect", item.StackItemId, data: data);
                return true;
            }
            case "玛格丽特一世":
                if (PublicTriggerDeclared(item, "mode") == "mode:use")
                    Mill(player, 1, "玛格丽特一世登场时效果");
                FinishStackItem(item);
                return true;
            case "珀尔修斯":
            {
                var promotion = player.Graveyard.FirstOrDefault(candidate => candidate.CardId == "S02-0505");
                if (promotion is null || player.Hand.Count == 0) { FinishStackItem(item); return true; }
                var choices = player.Hand.Select(candidate => candidate.InstanceId).Append("skip").ToArray();
                var data = new Dictionary<string, string>
                {
                    ["action"] = "s2-perseus-recover-promotion", ["choiceMode"] = "optional-add", ["skip"] = "不发动",
                };
                foreach (var handCard in player.Hand) AddPromptCardData(data, handCard);
                CreatePrompt(item.Controller, "hand-card", "珀尔修斯：可弃置1张手牌，将墓地1张〈珀尔修斯·晋升〉加入手牌",
                    choices, 1, 1, "card-effect", item.StackItemId,
                    data: WithPromptNarrative(data,
                        new("珀尔修斯",
                            "〈珀尔修斯〉的登场时效果正在结算。你可以弃置1张手牌支付费用；成功支付后，公开墓地的〈珀尔修斯·晋升〉并将其加入手牌。",
                            "请选择1张手牌弃置并支付费用，或选择“不发动”；不发动时手牌和墓地都不会改变。",
                            L12PromptWaitingAction.CostPayment,
                            player.Hand.ToDictionary(candidate => candidate.InstanceId,
                                candidate => $"弃置〈{candidate.Name}〉支付费用，并将墓地的〈珀尔修斯·晋升〉加入手牌。",
                                StringComparer.OrdinalIgnoreCase)
                                .Append(new KeyValuePair<string, string>("skip",
                                    "不支付弃牌费用，不将〈珀尔修斯·晋升〉加入手牌。"))
                                .ToDictionary(pair => pair.Key, pair => pair.Value,
                                    StringComparer.OrdinalIgnoreCase))));
                return true;
            }
            case "柏拉图":
                BeginFactionTopSearch(item, 3, "olympus", "S02-0514", "s2-plato-search");
                return true;
            case "井伊直虎":
            {
                var choices = player.Hand.Select(candidate => candidate.InstanceId).ToList();
                var targets = PublicFactionLegions(player, "gaotianyuan").Where(CanReadyCardByEffect)
                    .Select(candidate => candidate.InstanceId).ToList();
                if (choices.Count == 0 || targets.Count == 0) { FinishStackItem(item); return true; }
                item.Data["s2-gaotianyuan-ready-targets"] = string.Join('|', targets);
                var discardChoices = player.Hand.ToArray();
                CreatePrompt(item.Controller, "hand-card", "弃置1张手牌：选择1张休整的【高天原】军团转为活跃", choices, 1, 1,
                    "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string> { ["action"] = "s2-gaotianyuan-ready-discard" },
                        new("井伊直虎",
                            "〈井伊直虎〉的登场时效果正在结算。你必须先弃置1张手牌支付费用；支付成功后，才能从已经声明的合法对象中选择1张休整的【高天原】军团转为活跃。",
                            "请选择1张手牌弃置并支付费用；本步骤不能取消或跳过。",
                            L12PromptWaitingAction.CostPayment,
                            discardChoices.ToDictionary(candidate => candidate.InstanceId,
                                candidate => $"弃置〈{candidate.Name}〉支付费用，然后进入休整【高天原】军团的对象选择。",
                                StringComparer.OrdinalIgnoreCase),
                            PaymentStatus: "pending",
                            PaymentSummary: "尚未支付费用；确认后弃置所选的1张手牌。",
                            SubmissionConsequence: "弃置所选手牌，再选择仍合法的军团目标。")));
                return true;
            }
            case "冲田总司":
            {
                var grassSwordInFront = player.Field[0].Any(candidate => candidate?.CardId == "S01-0417");
                if (grassSwordInFront)
                {
                    card.HasCharge = true;
                    AddTimedModifier(card, 1000, 0, ExpiryAtNextOwnEnd(item.Controller), "冲田总司");
                    AddEvent("effect", item.Controller, "〈草薙剑〉位于前排，冲田总司获得冲锋且本回合兵力+1000", card);
                }
                FinishStackItem(item);
                return true;
            }
            case "始皇帝 嬴政":
            {
                if (item.Data.GetValueOrDefault("entryCostPaid") == "true")
                {
                    foreach (var pair in CompositeFirstSegmentData("trigger:S02-0101:enter",
                                 new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                        item.Data[pair.Key] = pair.Value;
                    if (ResolveYingzhengKillSegment(item)) FinishStackItem(item);
                    return true;
                }
                // 未支付登场费用 = 本次【登场时】效果没有发动，这只是"展示手牌"的信息动作，
                // 因此必须让对手一眼看出它不可被响应、也不产生击杀/士气效果，避免白交无效。
                AddPresentationEvent("reveal", item.Controller,
                    "始皇帝 嬴政登场时未满足发动条件（未支付【登场时】效果费用），本次效果没有发动；仅展示手牌，不可被响应或无效",
                    "S02-0101", "condition-failed-hand", player.Hand.ToArray());
                AddEvent("effect-result", item.Controller,
                    "〈始皇帝 嬴政〉本次登场时效果未发动（未支付费用）；仅展示手牌，不可被响应或无效");
                FinishStackItem(item);
                return true;
            }
            case "yingzheng-kill":
                if (ResolveYingzhengKillSegment(item)) FinishStackItem(item);
                return true;
            case "yingzheng-return":
                ResolveYingzhengReturnSegment(item);
                FinishStackItem(item);
                return true;
            case "哈特谢普苏特":
            case "黄金圣甲虫":
            {
                var declaredScarab = PublicTriggerDeclared(item, "entryCard");
                if (!string.IsNullOrWhiteSpace(declaredScarab))
                {
                    _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex, declaredScarab,
                        PublicTriggerDeclared(item, "entrySlot"), tapped: false, presentationOwner: item);
                    FinishStackItem(item); return true;
                }
                FinishStackItem(item); return true;
            }
            case "伊姆何泰普":
            {
                if (player.Hand.Count >= State.Players[1 - item.Controller].Hand.Count) { FinishStackItem(item); return true; }
                var recoverChoices = player.Graveyard.Where(candidate => L12StructuredCardRules.HasFaction(player, candidate, "taiyangcheng")
                        && candidate.CardType == "legion" && candidate.Cost >= 6)
                    .ToArray();
                if (recoverChoices.Length == 0) { FinishStackItem(item); return true; }
                var choices = recoverChoices.Select(candidate => candidate.InstanceId).ToList();
                choices.Add("skip");
                CreatePrompt(item.Controller, "optional-card", "伊姆何泰普：可将墓地1张费用为6及以上的【太阳城】军团加入手牌", choices, 1, 1,
                    "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-imhotep-recover", ["skip"] = "不发动",
                        },
                        new("伊姆何泰普",
                            "〈伊姆何泰普〉的登场时效果正在结算。因我方手牌数量少于对方，你可以从墓地选择1张费用为6及以上的【太阳城】军团，公开并加入手牌；若所选军团在结算前离开墓地，本次不会回收其他卡牌。",
                            "请选择1张符合条件的墓地军团，或选择“不发动”；不发动时墓地和手牌都不会改变。",
                            L12PromptWaitingAction.CardSelection,
                            recoverChoices.ToDictionary(candidate => candidate.InstanceId,
                                candidate => $"公开墓地的〈{candidate.Name}〉并将其加入手牌。",
                                StringComparer.OrdinalIgnoreCase)
                                .Append(new KeyValuePair<string, string>("skip",
                                    "不发动本次回收效果，墓地和手牌都不改变。"))
                                .ToDictionary(pair => pair.Key, pair => pair.Value,
                                    StringComparer.OrdinalIgnoreCase))));
                return true;
            }
            case "武田信玄":
            {
                var choices = player.Library.Where(candidate => L12StructuredCardRules.HasFaction(player, candidate, "gaotianyuan")
                        && candidate.CardType == "legion" && candidate.BaseTroops <= 5000)
                    .Select(candidate => candidate.InstanceId).ToList();
                choices.Add("skip");
                CreatePrompt(item.Controller, "optional-card", "武田信玄：可查看牌库并选择1张兵力不高于5000的【高天原】军团展示并加入手牌",
                    choices, 1, 1, "card-effect", item.StackItemId,
                    data: BuildS2TakedaSearchPromptData(player, choices,
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-takeda-search", ["skip"] = "不加入手牌",
                        }));
                return true;
            }
            default:
                return false;
        }
    }

    private void ResolveS2PromotionEnter(L12StackItem item)
    {
        var card = FindSource(item);
        if (card is null) { FinishStackItem(item); return; }
        if (TryResolveBatch6JAEnterEffect(item, card)) return;
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "赫拉克勒斯·晋升":
            {
                var handLegionChoices = player.Hand.Where(candidate => candidate.CardType == "legion").ToArray();
                if (handLegionChoices.Length == 0) { FinishStackItem(item); return; }
                var handLegions = handLegionChoices.Select(candidate => candidate.InstanceId).ToList();
                handLegions.Add("skip");
                CreatePrompt(item.Controller, "optional-card", "可展示手牌中1张军团并放回牌库顶部，随后击杀费用不高于该牌费用的对方军团",
                    handLegions, 1, 1, "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-heracles-promotion-show", ["skip"] = "不发动",
                        },
                        new("赫拉克勒斯·晋升",
                            "〈赫拉克勒斯·晋升〉的晋升登场效果正在结算。你可以展示手牌中1张军团并将其放回牌库顶部，以支付本次效果的费用；随后可击杀对方1张费用不高于所展示军团费用的军团。费用支付后，即使没有合法目标或所选目标随后失效，已展示的军团也不会返回手牌，且不会改选其他目标。",
                            "请选择1张手牌中的军团展示并放回牌库顶部，或选择“不发动”。",
                            L12PromptWaitingAction.CostPayment,
                            handLegionChoices.ToDictionary(candidate => candidate.InstanceId,
                                candidate => $"展示〈{candidate.Name}〉并放回牌库顶部，支付费用；随后可选择费用不高于{candidate.CurrentCost}的对方军团。",
                                StringComparer.OrdinalIgnoreCase)
                                .Append(new KeyValuePair<string, string>("skip",
                                    "不支付展示并回顶的费用，也不选择击杀目标。"))
                                .ToDictionary(pair => pair.Key, pair => pair.Value,
                                    StringComparer.OrdinalIgnoreCase))));
                return;
            }
            case "阿喀琉斯·晋升":
                card.CanAttackLegionsOnSummonUntilTurn = State.TurnSerial;
                AddEvent("effect", item.Controller, $"{card.Name}本回合可以进攻对方军团", card);
                FinishStackItem(item);
                return;
            case "珀尔修斯·晋升":
            {
                var targetChoices = State.Players[1 - item.Controller].Field.SelectMany(row => row)
                    .Where(target => target is { Tapped: true } && IsFieldLegion(target) && !target.Hidden)
                    .Cast<L12CardInstance>()
                    .ToArray();
                if (targetChoices.Length == 0) { FinishStackItem(item); return; }
                var targets = targetChoices.Select(target => target.InstanceId).ToList();
                targets.Add("skip");
                CreatePrompt(item.Controller, "optional-target", "可选择对方1张休整军团，使其在下个对方重置阶段无法转为活跃",
                    targets, 1, 1, "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "s2-perseus-promotion-lock", ["skip"] = "不发动",
                        },
                        new("珀尔修斯·晋升",
                            "〈珀尔修斯·晋升〉的晋升登场效果正在结算。你可以选择对方1张休整军团，使其在下个对方重置阶段无法转为活跃；若所选军团在结算时已离场或不再休整，本次效果不生效，也不会改选其他目标。",
                            "请选择1张对方休整军团，或选择“不发动”；本效果没有额外费用。",
                            L12PromptWaitingAction.TargetSelection,
                            targetChoices.ToDictionary(target => target.InstanceId,
                                target => $"使〈{target.Name}〉在下个对方重置阶段无法转为活跃；若结算时不再合法，则不改选。",
                                StringComparer.OrdinalIgnoreCase)
                                .Append(new KeyValuePair<string, string>("skip",
                                    "不发动本次锁定效果，不影响任何军团。"))
                                .ToDictionary(pair => pair.Key, pair => pair.Value,
                                    StringComparer.OrdinalIgnoreCase))));
                return;
            }
            default:
                FinishStackItem(item);
                return;
        }
    }

    private bool TryResolveS2FactionTactic(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        if (AtomicFlowKey(item, card) == "mimir-recover-draw")
        {
            HealMaster(item.Controller, 1, "〈密米尔之泉〉");
            if (!Draw(player, 1))
            {
                SetWinner(1 - item.Controller, "〈密米尔之泉〉抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            }
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "mimir-mill")
        {
            Mill(player, 2, "〈密米尔之泉〉");
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "fortune-search")
        {
            BeginS2FortuneSearch(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "fortune-next-uesugi")
        {
            AddGrant(player, "s2-fortune-next-uesugi");
            AddEvent("effect", item.Controller,
                "〈武运在天 铠甲在前〉使本回合打出的下一张〈上杉谦信〉费用-2且获得冲锋", card);
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "tenka-effect")
        {
            var mode = CompositeDeclared(item, "mode").SingleOrDefault();
            if (mode == "mode:row-cost")
            {
                var tenkaRow = CompositeDeclared(item, "row").SingleOrDefault() == "row:1" ? 1 : 0;
                foreach (var target in State.Players[1 - item.Controller].Field[tenkaRow]
                             .Where(target => target is not null && IsFieldLegion(target)).Cast<L12CardInstance>())
                    AddTimedModifier(target, 0, -2, ExpiryAtNextOwnEnd(item.Controller), "天下布武");
                AddEvent("effect", item.Controller, $"天下布武：对方{(tenkaRow == 0 ? "前排" : "后排")}所有军团本回合费用-2", card);
            }
            else if (mode == "mode:front-attack")
            {
                AddGrant(player, $"s2-tenka-front-attack:{State.TurnSerial}");
                AddEvent("effect", item.Controller, "天下布武：本回合我方前排【高天原】军团进攻时兵力+1000", card);
            }
            else
            {
                foreach (var legion in PublicFactionLegions(player, "gaotianyuan").Where(target => !target.Tapped))
                    AddGrant(player, $"s2-tenka-free-move:{legion.InstanceId}:{State.TurnSerial}");
                AddEvent("effect", item.Controller, "天下布武：本回合我方当前所有活跃【高天原】军团各可免费进行1格位移", card);
            }
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "hela-curse")
        {
            var targetId = CompositeDeclared(item, "curseTarget").SingleOrDefault();
            var target = DeclaredEnemyTarget(item.Controller, targetId);
            if (target is null)
                RecordTargetSettlementFailure(item, targetId, "所选对方军团已离场");
            else
                AddTimedModifier(target, -3000, 0, ExpiryAtNextOwnEnd(item.Controller), card.Name);
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "fearless-assassination")
        {
            var targetId = CompositeDeclared(item, "buffTarget").SingleOrDefault();
            var target = FindOnField(player, targetId, out var fearlessRow, out _);
            if (target is null || fearlessRow != 0 || !L12StructuredCardRules.HasFaction(player, target, "taiyangcheng"))
                RecordTargetSettlementFailure(item, targetId,
                    "所选军团已离场、离开前排或不再具有【太阳城】特征");
            else
            {
                var expiry = ExpiryAtNextOwnEnd(item.Controller);
                AddTimedModifier(target, 3000, 0, expiry, "无畏的刺杀");
                target.SureHitAgainstLegionsUntilTurn = Math.Max(target.SureHitAgainstLegionsUntilTurn, expiry);
                target.CannotReadyByEffectUntilTurn = Math.Max(target.CannotReadyByEffectUntilTurn, expiry);
                target.DiscardAtEndOfTurnUntilTurn = Math.Max(target.DiscardAtEndOfTurnUntilTurn, expiry);
                AddEvent("effect", item.Controller, $"〈无畏的刺杀〉使{target.Name}本回合兵力+3000、获得必中", target);
            }
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "nyx-primary")
        {
            var targetId = CompositeDeclared(item, "primaryTarget").SingleOrDefault();
            var target = DeclaredEnemyTarget(item.Controller, targetId);
            if (target is not null) AddTimedModifier(target, -3000, 0, ExpiryAtNextOwnEnd(item.Controller), card.Name);
            else RecordTargetSettlementFailure(item, targetId, "所选对方军团已离场");
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "nyx-secondary")
        {
            var targetId = CompositeDeclared(item, "secondaryTarget").SingleOrDefault();
            var target = DeclaredEnemyTarget(item.Controller, targetId);
            if (target is not null) AddTimedModifier(target, -2000, 0, ExpiryAtNextOwnEnd(item.Controller), card.Name);
            else RecordTargetSettlementFailure(item, targetId, "所选对方军团已离场");
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "glory-flip")
        {
            var declared = CompositeDeclared(item, "flipTargets").Take(3)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var flipped = 0;
            foreach (var id in declared)
            {
                var morale = player.Morale.FirstOrDefault(resource =>
                    resource.InstanceId == id && CanFlipMoraleToGodPower(resource));
                if (morale is null) continue;
                L12S2ZoneOps.FlipMoraleFace(player, _catalog.MoraleIdentities,
                    morale.InstanceId, toGodPower: true);
                flipped++;
            }
            if (flipped > 0) AddEvent("morale", item.Controller, $"〈荣耀之路〉翻转{flipped}张士气", card);
            if (flipped == 0)
                RecordTargetSettlementFailure(item, string.Join('|', declared),
                    declared.Length == 0 ? "发动时没有选择可翻转的普通士气" : "所选士气已离开士气区或已被翻转为神力");
            else if (flipped < declared.Length)
                AddEvent("effect", item.Controller,
                    $"〈{card.Name}〉有{declared.Length - flipped}个已声明士气对象在逆结算后失效；其余对象继续结算", card);
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "glory-search")
        {
            PromptS2GlorySearch(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "rune-gain")
        {
            GrantRunesForEffect(item, player, 1, $"{card.Name}使我方获得1符文", card);
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "rune-search-choice")
        {
            BeginRunePowerSearch(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "round-table-search")
        {
            var candidates = player.Library
                .Where(candidate => candidate.CardType == "legion" && candidate.HasTrait("圆桌骑士"))
                .Select(candidate => candidate.InstanceId)
                .ToArray();
            if (candidates.Length == 0)
            {
                ShuffleLibrary(player, "圆桌领域检索未命中");
                FinishStackItem(item);
                return true;
            }
            CreatePrompt(item.Controller, "card", "圆桌领域：选择牌库中1张【圆桌骑士】军团展示并加入手牌",
                candidates, 1, 1, "card-effect", item.StackItemId,
                data: new Dictionary<string, string> { ["action"] = "s2-round-table-search" });
            return true;
        }
        if (card.CardId == "S02-0622")
        {
            var target = DeclaredEnemyTarget(item.Controller, item.Data.GetValueOrDefault("target"));
            if (target is not null) AddTimedModifier(target, -6000, 0, ExpiryAtNextOwnEnd(item.Controller), card.Name);
            else RecordTargetSettlementFailure(item, item.Data.GetValueOrDefault("target"),
                "所选军团已离场或不再是军团");
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) == "round-table-buff")
        {
            var target = FindOnField(player, CompositeDeclared(item, "buffTarget").SingleOrDefault(), out _, out _);
            if (target is not null && IsFieldLegion(target) && !target.Hidden && target.HasTrait("圆桌骑士"))
            {
                AddTimedModifier(target, 2000, 0, ExpiryAtNextOwnEnd(item.Controller), card.Name);
                AddEvent("effect", item.Controller, $"〈圆桌领域〉使{target.Name}本回合兵力+2000", card, target);
            }
            else RecordTargetSettlementFailure(item, CompositeDeclared(item, "buffTarget").SingleOrDefault(),
                "所选军团已离场、不再是军团或失去【圆桌骑士】特征");
            FinishStackItem(item);
            return true;
        }
        if (AtomicFlowKey(item, card) != "desert-transaction") return false;
        var discardIds = CompositeDeclared(item, "discardTargets");
        var repeatCountText = CompositeDeclared(item, "desertRepeatCount").SingleOrDefault();
        var discardCount = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true"
            && repeatCountText?.Split(':') is ["count", var countValue]
            && int.TryParse(countValue, out var parsedCount)
                ? parsedCount
                : discardIds.Length;
        var summonId = CompositeDeclared(item, "summonTarget").SingleOrDefault();
        var slotChoice = CompositeDeclared(item, "summonSlot").SingleOrDefault();
        var summon = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == summonId
            && IsDesertHandSummonCandidate(player, candidate, discardCount, item.SourceInstanceId)
            && CanSummonLegionFromHand(player, candidate));
        if (discardIds.Length > 3 || summon is null || slotChoice is null
            || !TrySummonFromAnyPrivateZone(player, item.Controller, summon.InstanceId, slotChoice,
                tapped: false, presentationOwner: item))
        {
            RecordTargetSettlementFailure(item, summonId,
                "沙漠君临已选择的手牌军团或登场位置已失效；登场失败，已弃置费用不恢复");
            FinishStackItem(item);
            return true;
        }
        FinishStackItem(item);
        return true;
    }

    // Candidate construction and response-time settlement share this exact current-state
    // rule. A continuous faction mapping therefore stays valid, but an object that has
    // left hand cannot be replaced by another candidate after declaration.
    private static bool IsDesertHandSummonCandidate(L12PlayerState player, L12CardInstance candidate,
        int discardCount, string? sourceInstanceId)
        // 未印天灾等级在实例中为 0，不能作为弃置 0 张时的登场目标。
        => discardCount is >= 1 and <= 3 && candidate.InstanceId != sourceInstanceId
            && candidate.CardType == "legion"
            && L12StructuredCardRules.HasFaction(player, candidate, "taiyangcheng")
            && candidate.DisasterLevel == discardCount;

    private bool TryResolveS2FactionAttack(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        if (card.HasShock && item.Data.GetValueOrDefault("shockApplied") != "true")
        {
            ApplyS2Shock(item, card);
            item.Data["shockApplied"] = "true";
        }
        if (AtomicFlowKey(item, card) == "冲田总司")
        {
            BeginS2OkitaAttack(item);
            return true;
        }
        if (card.CardId == "S02-0516")
        {
            if (item.Data.GetValueOrDefault("declaredMode") == "mode:use")
            {
                var own = FindOnField(player, item.Data.GetValueOrDefault("hannibalOwn"), out _, out _);
                var enemy = DeclaredEnemyTarget(item.Controller, item.Data.GetValueOrDefault("hannibalEnemy"));
                var ownValid = own is not null && IsFieldLegion(own) && !own.Hidden;
                var enemyValid = enemy is not null;
                if (ownValid) AddTimedModifier(own!, -2000, 0, ExpiryAtNextOwnEnd(item.Controller), card.Name);
                if (enemyValid) AddTimedModifier(enemy!, -2000, 0, ExpiryAtNextOwnEnd(item.Controller), card.Name);
                if (!ownValid && !enemyValid)
                    RecordTargetSettlementFailure(item,
                        string.Join('|', new[] { item.Data.GetValueOrDefault("hannibalOwn"), item.Data.GetValueOrDefault("hannibalEnemy") }
                            .Where(id => !string.IsNullOrWhiteSpace(id))),
                        "双方已声明军团均已离场或不再是军团");
                else if (!ownValid || !enemyValid)
                    AddEvent("effect", item.Controller,
                        $"〈{card.Name}〉有1个已声明对象在逆结算后失效；其余对象继续结算", card);
            }
            FinishStackItem(item);
            return true;
        }
        return false;
    }

    private bool TryResolveS2FactionAfterAttack(L12StackItem item, L12CardInstance card)
    {
        if (card.CardId == "S02-0503")
        {
            if (item.Data.GetValueOrDefault("killed") == "true"
                && item.Data.GetValueOrDefault("combatKillConfirmed") == "true"
                && !string.IsNullOrWhiteSpace(item.Data.GetValueOrDefault("defeatedInstanceId"))
                && FindOnField(State.Players[item.Controller], card.InstanceId, out _, out _) is not null)
            {
                GrantTauntUntilNextOwnTurnEnd(card, item.Controller, requiresFrontRow: true);
                AddEvent("effect", item.Controller, $"{card.Name}因击杀军团，在我方下个回合结束前于前排获得挑衅", card);
            }
            FinishStackItem(item);
            return true;
        }
        var hasPrintedPiercing = L12StructuredCardRules.HasPrintedKeywordReference(card.CardId, "piercing");
        if (hasPrintedPiercing || card.CardId == "S02-0608")
        {
            var eligible = HasEligiblePiercingTriggerFacts(item.Data);
            var granted = hasPrintedPiercing || eligible
                && State.Players[item.Controller].UsedAbilities.Remove(
                    $"crusade-piercing:{card.InstanceId}:{State.TurnSerial}");
            if (eligible && granted) BeginPiercingAttack(item.Controller, card);
            FinishStackItem(item);
            return true;
        }
        if (card.CardId != "S02-0602" || item.Data.GetValueOrDefault("killed") != "true") return false;
        // Batch 6F：合法击杀候选已携带不可变公开模式并由统一推进事件结算。
        FinishStackItem(item);
        return true;
    }

    private bool TryResolveS2FactionDeath(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        if (TryResolveDrawDiscardSegment(item, card)) return true;
        if (TryResolveGraveToHandTrigger(item, card)) return true;
        if (TryResolveGraveLegionSummonTrigger(item, card)) return true;
        if (TryResolveHandLegionSummonTrigger(item, card)) return true;
        switch (AtomicFlowKey(item, card))
        {
            case "亚瑟王":
            {
                _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex,
                    PublicTriggerDeclared(item, "entryCard"), PublicTriggerDeclared(item, "entrySlot"),
                    tapped: false, presentationOwner: item);
                FinishStackItem(item); return true;
            }
            case "忒修斯":
            {
                var targetId = PublicTriggerDeclared(item, "recoverTarget");
                var target = player.Graveyard.FirstOrDefault(candidate => candidate.InstanceId == targetId
                    && candidate.CardType == "legion" && candidate.HasTrait("晋升者"));
                if (target is not null)
                {
                    player.Graveyard.Remove(target);
                    PubliclyRevealThenAddCardToHandByEffect(player, target, "graveyard",
                        $"忒修斯展示墓地的〈{target.Name}〉并加入手牌",
                        $"忒修斯将〈{target.Name}〉加入手牌", "S02-0518", "grave-hit");
                    AddEvent("return", item.Controller, $"{target.Name}从墓地回到手牌", target);
                }
                else AddEvent("effect-cancelled", item.Controller,
                    "忒修斯已声明的【晋升者】目标失效；效果取消", card);
                FinishStackItem(item); return true;
            }
            case "格温莉安":
                if (item.Data.GetValueOrDefault("cause") != "effect") { FinishStackItem(item); return true; }
                if (PublicTriggerDeclared(item, "mode") == "mode:heal")
                    HealMaster(item.Controller, 1, "格温莉安阵亡时效果", legionEffect: true);
                else if (!Draw(player, 1)) SetWinner(1 - item.Controller, "格温莉安效果抽牌时牌库为空");
                AddEvent("effect", item.Controller, $"格温莉安因效果阵亡，选择{(PublicTriggerDeclared(item, "mode") == "mode:heal" ? "主宰恢复1点血量" : "抽取1张牌")}", card);
                FinishStackItem(item); return true;
            case "雷神之锤":
                if (PublicTriggerDeclared(item, "mode") != "mode:use") { FinishStackItem(item); return true; }
                if (!Draw(player, 1))
                {
                    SetWinner(1 - item.Controller, "雷神之锤阵亡效果抽牌时牌库为空");
                    FinishStackItem(item); return true;
                }
                AddEvent("draw", item.Controller, "雷神之锤阵亡时抽取1张牌", card);
                CreateDelayedPublicResolutionPrompt(item, "hand-card", "雷神之锤：抽牌后弃置1张手牌",
                    player.Hand.Select(candidate => candidate.InstanceId), "s2-asgard-death-discard", []);
                return true;
            case "陵墓圣武士":
            {
                var declaredGuard = PublicTriggerDeclared(item, "entryCard");
                if (!string.IsNullOrWhiteSpace(declaredGuard))
                {
                    _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex, declaredGuard,
                        PublicTriggerDeclared(item, "entrySlot"), tapped: false, presentationOwner: item);
                    FinishStackItem(item); return true;
                }
                FinishStackItem(item); return true;
            }
            default:
                return false;
        }
    }

    private CommandResult? TryBeginS2FactionActiveAbility(int playerIndex, L12CardInstance source, string ability)
    {
        var player = State.Players[playerIndex];
        if (ability == "nephthysSacrifice" && source.CardId == "S02-02M1")
        {
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)) return CommandResult.Reject("该效果本回合已经发动");
            var choices = PublicLegions(player).Select(card => card.InstanceId).ToArray();
            if (choices.Length == 0) return CommandResult.Reject("我方战场没有可弃置的军团");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep
                {
                    Kind = "active-target",
                    Text = "奈芙蒂斯：选择我方战场任意数量的军团弃置",
                    ValidChoices = choices.ToList(),
                    MinChoose = 1,
                    MaxChoose = choices.Length,
                    IsCostSelection = true,
                    IsResponsePresentationTarget = false,
                },
            ]);
        }
        if (ability == "avalonRecover" && source.CardId == "S02-06D1")
        {
            if (player.SpecialZones.Runes < 2) return CommandResult.Reject("需要消耗2符文");
            var legions = player.Graveyard.Where(card => card.CardType == "legion").Select(card => card.InstanceId).ToList();
            var tactics = player.Graveyard.Where(card => card.CardType == "tactic").Select(card => card.InstanceId).ToList();
            if (legions.Count == 0 || tactics.Count == 0) return CommandResult.Reject("墓地中需要同时存在军团和战术");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep { Kind = "grave-card", Text = "彼界 阿瓦隆：选择墓地1张军团加入手牌", ValidChoices = legions },
                new L12ActivationSelectionStep { Kind = "grave-card", Text = "彼界 阿瓦隆：选择墓地1张战术加入手牌", ValidChoices = tactics },
            ]);
        }
        if (ability == "avalonDebuff" && source.CardId == "S02-06D1")
        {
            if (player.MasterTapped) return CommandResult.Reject("彼界 阿瓦隆必须为活跃状态");
            var choices = PublicLegions(State.Players[1 - playerIndex]).Select(card => card.InstanceId).ToArray();
            if (choices.Length == 0) return CommandResult.Reject("对方战场没有可选择的军团");
            return BeginPendingActivation(playerIndex, source, ability, choices,
                "彼界 阿瓦隆：选择对方1张军团，本回合兵力-4000");
        }
        if (ability == "forgeReadyOnKill" && source.CardId == "S02-0520")
        {
            if (source.Tapped) return CommandResult.Reject("匠神锻造炉必须为活跃状态");
            var choices = PublicLegions(player)
                .Where(card => L12StructuredCardRules.HasFaction(player, card, "olympus")
                    && !card.HasTrait("晋升者"))
                .Select(card => card.InstanceId).ToArray();
            if (choices.Length == 0) return CommandResult.Reject("我方战场没有【晋升者】以外的【奥林匹斯】军团");
            return BeginPendingActivation(playerIndex, source, ability, choices,
                "选择我方1张【晋升者】以外的【奥林匹斯】军团");
        }
        if (ability == "trialAdvance" && L12StructuredCardRules.IsTrialLegion(source))
            return BeginTrialAdvanceActivation(playerIndex, source);
        if (ability == "godPowerDraw" && source.CardId == "S02-05C1")
        {
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)) return CommandResult.Reject("该效果本回合已经发动");
            if (!L12S2ZoneOps.ConsumeAndFlipGodPower(player, 1)) return CommandResult.Reject("需要1张活跃的神力");
            RecordLimitedActiveAbilityUse(player, source, ability);
            PushEffect(playerIndex, source, "active", "主动效果", data: new Dictionary<string, string> { ["ability"] = ability });
            return CommandResult.Ok();
        }
        if (ability == "olympusMoraleFlip" && source.CardId is "S02-05C1" or "S02-05C1A")
        {
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)) return CommandResult.Reject("该效果本回合已经发动");
            if (!player.Morale.Any(card => CanFlipMoraleToGodPower(card)))
                return CommandResult.Reject("没有可翻转的士气");
            return CommitActiveAbility(playerIndex, source, ability, null);
        }
        if (ability == "prometheusTopThree" && source.CardId == "S02-05M2")
        {
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)) return CommandResult.Reject("该效果本回合已经发动");
            if (!L12S2ZoneOps.ConsumeGodPower(player, 1)) return CommandResult.Reject("需要1张活跃的神力");
            RecordLimitedActiveAbilityUse(player, source, ability);
            var data = new Dictionary<string, string> { ["ability"] = ability };
            foreach (var pair in CompositeFirstSegmentData("active:S02-05M2:prometheusTopThree",
                         new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                data[pair.Key] = pair.Value;
            PushEffect(playerIndex, source, "active", "主宰效果", data: data);
            return CommandResult.Ok();
        }
        if (ability == "morriganReadyOnKill" && source.CardId == "S02-06M1")
        {
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)) return CommandResult.Reject("该效果本回合已经发动");
            if (player.SpecialZones.Runes < 2) return CommandResult.Reject("需要消耗2符文");
            var choices = PublicLegions(player)
                .Where(card => L12StructuredCardRules.HasFaction(player, card, "otherworld"))
                .Select(card => card.InstanceId).ToArray();
            if (choices.Length == 0) return CommandResult.Reject("我方战场没有可选择的【彼界】军团");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep { Kind = "active-target", Text = "莫瑞甘：选择我方1张【彼界】军团，本回合其下一次击杀对方军团后转为活跃", ValidChoices = choices.ToList(), IsResponsePresentationTarget = true },
            ]);
        }
        if (ability == "runeUse" && source.CardId == "S02-06C1")
        {
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)) return CommandResult.Reject("符文效果本回合已经发动");
            if (player.SpecialZones.Runes < 1) return CommandResult.Reject("需要消耗1符文");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep
                {
                    Kind = "option", Text = "彼界阵营效果：选择效果", ValidChoices = ["mode:trial", "mode:draw"],
                    ChoiceLabels = new Dictionary<string, string>
                    {
                        ["mode:trial"] = "消耗1符文：当前试炼进度+1",
                        ["mode:draw"] = "消耗1符文：抽取1张牌",
                    },
                },
            ]);
        }
        if (ability == "merlinRune" && source.CardId == "S02-0603")
        {
            var enemy = PublicLegions(State.Players[1 - playerIndex]).Select(card => card.InstanceId).ToList();
            var modes = new List<string>();
            var unavailable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (player.SpecialZones.Runes < 1)
            {
                unavailable["mode:debuff"] = "需要消耗1符文";
                unavailable["mode:search"] = "需要消耗1符文";
            }
            else if (enemy.Count > 0) modes.Add("mode:debuff");
            else unavailable["mode:debuff"] = "对方没有可选择的军团";
            // 牌库命中身份与是否命中都在效果合法开始后才可知；声明期只读取公开牌库数量。
            if (player.SpecialZones.Runes >= 1 && player.Library.Count > 0) modes.Add("mode:search");
            else if (player.SpecialZones.Runes >= 1) unavailable["mode:search"] = "我方牌库为空";
            modes.Add("skip");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep
                {
                    Kind = "option", DeclarationKey = "mode", Text = "梅林：选择效果", ValidChoices = modes, MinChoose = 1, MaxChoose = 1,
                    DisplayChoices = ["mode:debuff", "mode:search", "skip"],
                    DisabledChoiceReasons = unavailable,
                    CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed,
                    UiPattern = "effect-decision",
                    EffectText = "主动休整 消耗1符文，可选择以下一项。",
                    RequireExplicitDecline = true,
                    ChoiceLabels = new Dictionary<string, string>
                    {
                        ["mode:debuff"] = "消耗1符文：选择对方1张军团，本回合兵力-3000",
                        ["mode:search"] = "消耗1符文：查看我方牌库，选择1张费用不高于4的<主动战术>展示并加入手牌。随后重洗牌库。",
                        ["skip"] = "不发动",
                    },
                },
                new L12ActivationSelectionStep
                {
                    Kind = "active-target", DeclarationKey = "target", Text = "梅林：预先选择对方1张军团",
                    ValidChoices = enemy, MinChoose = 1, MaxChoose = 1, RequiredDeclaredChoice = "mode:debuff",
                    IsResponsePresentationTarget = true,
                },
            ]);
        }
        if (ability == "amakineTop" && source.CardId == "S02-0616")
        {
            if (source.Tapped) return CommandResult.Reject("阿麦金必须为活跃状态");
            if (player.Library.Count == 0) return CommandResult.Reject("牌库为空，无法展示牌库顶部的牌");
            return CommitActiveAbility(playerIndex, source, ability, target: null);
        }
        if (ability == "galahadGrailReward" && source.CardId == "S02-0604")
        {
            if (!player.SpecialZones.Trials.Any(card => card.CardId == "S02-06S4" && card.TrialCompleted))
                return CommandResult.Reject("试炼《寻找圣杯之旅》尚未完成");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep
                {
                    Kind = "option", DeclarationKey = "healMode",
                    Text = "加拉哈德：预先声明抽牌后是否使我方主宰增加1点血量",
                    ValidChoices = ["mode:none", "mode:heal"],
                    ChoiceLabels = new Dictionary<string, string>
                    {
                        ["mode:none"] = "抽取1张牌",
                        ["mode:heal"] = "抽取1张牌；我方主宰增加1点血量",
                    },
                },
            ]);
        }
        if (ability == "aristotleDiscount" && source.CardId == "S02-0513")
            return CommitActiveAbility(playerIndex, source, ability, target: null);
        if (ability == "scarabSummon" && source.CardId == "S02-0205")
        {
            var scarabs = player.Graveyard.Where(card => card.CardId == "S02-0201")
                .Select(card => card.InstanceId).ToList();
            var slots = EmptySlots(player).ToList();
            if (scarabs.Count == 0 || slots.Count == 0)
                return CommandResult.Reject("墓地没有可登场的〈增殖的甲虫〉或没有空位");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep
                {
                    Kind = "grave-card", DeclarationKey = "graveCard",
                    Text = "黄金圣甲虫：选择墓地1张〈增殖的甲虫〉",
                    ValidChoices = scarabs,
                },
                new L12ActivationSelectionStep
                {
                    Kind = "slot", DeclarationKey = "entrySlot",
                    Text = "黄金圣甲虫：选择该军团活跃登场的位置",
                    ValidChoices = slots,
                },
            ]);
        }
        if (ability == "scarabDebuff" && source.CardId == "S02-0205")
        {
            if (player.Hand.Count == 0) return CommandResult.Reject("需要弃置1张手牌");
            var choices = State.Players[1 - playerIndex].Field.SelectMany(row => row)
                .Where(card => card is not null && IsFieldLegion(card) && !card.Hidden).Select(card => card!.InstanceId).ToArray();
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep
                {
                    Kind = "hand-card", Text = "黄金圣甲虫：选择弃置的1张手牌", ValidChoices = player.Hand.Select(card => card.InstanceId).ToList(), MinChoose = 1, MaxChoose = 1,
                    IsCostSelection = true,
                },
                new L12ActivationSelectionStep
                {
                    Kind = "active-target", Text = "黄金圣甲虫：选择对方最多2张军团，本回合兵力-1000", ValidChoices = choices.ToList(), MinChoose = 0, MaxChoose = Math.Min(2, choices.Length),
                    IsResponsePresentationTarget = true,
                },
            ]);
        }
        if (ability == "magatamaMove" && source.CardId == "S02-0404")
        {
            if (source.Tapped) return CommandResult.Reject("八尺琼勾玉必须为活跃状态");
            var candidates = EffectCavalryDestinations(player).Any()
                ? PublicLegions(player)
                    .Where(card => !card.Tapped)
                    .Select(card => card.InstanceId).ToList()
                : [];
            if (candidates.Count == 0) return CommandResult.Reject("战场上没有可进行骑兵位移的军团");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep
                {
                    Kind = "active-target", Text = "八尺琼勾玉：选择我方1张活跃军团",
                    ValidChoices = candidates,
                    IsResponsePresentationTarget = true,
                },
                new L12ActivationSelectionStep
                {
                    Kind = "cavalry-slot", Text = "八尺琼勾玉：选择该军团进行骑兵位移后的空位",
                    ValidChoices = EffectCavalryDestinations(player).ToList(),
                },
            ]);
        }
        if (ability == "magatamaImmortal" && source.CardId == "S02-0404")
        {
            if (source.Tapped) return CommandResult.Reject("八尺琼勾玉必须为活跃状态");
            var choices = PublicLegions(player).Where(card => card.LastMovedTurn == State.TurnSerial)
                .Select(card => card.InstanceId).ToArray();
            if (choices.Length == 0) return CommandResult.Reject("我方没有本回合位移过的军团");
            return BeginPendingActivation(playerIndex, source, ability, choices,
                "八尺琼勾玉：选择我方1张本回合位移过的军团，本回合获得免死");
        }
        if (ability == "completeTrial" && source.CardType == "trial")
        {
            if (source.TrialCompleted || source.TrialProgress < 8)
                return CommandResult.Reject("试炼进度达到8后才可完成试炼");
            CompleteTrialRuleAction(playerIndex, source);
            return CommandResult.Ok();
        }
        if (source.CardType == "trial" && ability is "fenianReady" or "crusadeTrialNoLoss" or "crusadeRichardPiercing" or "crusadeRecover")
        {
            if (!source.TrialCompleted) return CommandResult.Reject("该试炼尚未完成");
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability))
                return CommandResult.Reject("该效果本回合已经发动");
            if (ability == "fenianReady")
            {
                if (player.SpecialZones.Runes < 1) return CommandResult.Reject("需要消耗1符文");
                var choices = PublicLegions(player).Where(card => CanReadyCardByEffect(card)
                        && L12StructuredCardRules.HasFaction(player, card, "otherworld")
                        && (card.CardId == "S02-0610" || card.OriginalTroops <= 4000))
                    .Select(card => card.InstanceId).ToArray();
                if (choices.Length == 0)
                    return CommitActiveAbility(playerIndex, source, ability, target: null);
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep { Kind = "active-target", Text = "选择我方1张〈芬恩〉或原本兵力不高于4000的【彼界】军团转为活跃", ValidChoices = choices.ToList(), IsResponsePresentationTarget = true },
                ]);
            }
            if (ability == "crusadeTrialNoLoss")
            {
                if (player.SpecialZones.Runes < 1) return CommandResult.Reject("需要消耗1符文");
                var choices = PublicLegions(player).Where(L12StructuredCardRules.IsTrialLegion)
                    .Select(card => card.InstanceId).ToArray();
                if (choices.Length == 0) return CommandResult.Reject("战场上没有【试炼军团】");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep { Kind = "active-target", Text = "选择我方1张【试炼军团】，本回合下一次进攻无损", ValidChoices = choices.ToList(), IsResponsePresentationTarget = true },
                ]);
            }
            if (ability == "crusadeRichardPiercing")
            {
                if (player.SpecialZones.Runes < 2) return CommandResult.Reject("需要消耗2符文");
                var choices = PublicLegions(player).Where(card => card.CardId == "S02-0608").Select(card => card.InstanceId).ToArray();
                if (choices.Length == 0) return CommandResult.Reject("战场上没有〈狮心王理查一世〉");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep { Kind = "active-target", Text = "选择我方1张〈狮心王理查一世〉", ValidChoices = choices.ToList(), IsResponsePresentationTarget = true },
                ]);
            }
            if (player.SpecialZones.Runes < 2 || player.Hand.Count == 0) return CommandResult.Reject("需要消耗2符文并弃置1张手牌");
            var grave = player.Graveyard
                .Where(card => L12StructuredCardRules.HasOnlyEffectiveFactionTrait(player, card, "otherworld"))
                .Select(card => card.InstanceId).ToArray();
            if (grave.Length == 0) return CommandResult.Reject("墓地没有只有【彼界】特征的卡牌");
            return BeginPendingActivationSequence(playerIndex, source, ability,
            [
                new L12ActivationSelectionStep { Kind = "hand-card", Text = "选择弃置的1张手牌", ValidChoices = player.Hand.Select(card => card.InstanceId).ToList(), MinChoose = 1, MaxChoose = 1, IsCostSelection = true },
                new L12ActivationSelectionStep { Kind = "grave-card", Text = "选择墓地1张只有【彼界】特征的卡牌加入手牌", ValidChoices = grave.ToList(), MinChoose = 1, MaxChoose = 1 },
            ]);
        }
        return TryBeginS2RemainingAbility(playerIndex, source, ability);
    }

    private L12TriggerCandidate? BuildMorriganEnemyDeathCandidate(int defeatedController)
    {
        var controller = 1 - defeatedController;
        var player = State.Players[controller];
        var onceKey = L12MasterTriggeredUsageRules.Key("morriganEnemyDeathRune", player.PlayerIndex, State.TurnSerial);
        var pendingKey = $"{onceKey}:pending";
        if (State.ActivePlayer != controller || player.MasterId != "S02-06M1" || player.UsedAbilities.Contains(onceKey))
            return null;
        if (!player.UsedAbilities.Add(pendingKey)) return null;
        var master = CreateCard(player.MasterId, $"master-{controller}");
        return CreateTriggerCandidate(controller, master, "morrigan-enemy-death", "【对方军团阵亡时】效果",
            new Dictionary<string, string>
            {
                ["onceKey"] = onceKey, ["cleanupReservation"] = pendingKey,
            });
    }

    private L12TriggerCandidate? BuildNephthysOwnDeathCandidate(int defeatedController, L12CardInstance defeated)
    {
        var player = State.Players[defeatedController];
        var onceKey = L12MasterTriggeredUsageRules.Key("nephthysScarab", player.PlayerIndex, State.TurnSerial);
        var pendingKey = $"{onceKey}:pending";
        if (State.ActivePlayer == defeatedController || player.MasterId != "S02-02M1"
            || player.UsedAbilities.Contains(onceKey) || !L12StructuredCardRules.HasFaction(player, defeated, "taiyangcheng")
            || defeated.CurrentCost < 2)
            return null;
        if (!player.UsedAbilities.Add(pendingKey)) return null;
        var master = CreateCard(player.MasterId, $"master-{defeatedController}");
        return CreateTriggerCandidate(defeatedController, master, "nephthys-own-death", "【我方军团阵亡时】效果",
            new Dictionary<string, string>
            {
                ["ability"] = "nephthysScarabEntry", ["defeated"] = defeated.InstanceId,
                ["onceKey"] = onceKey, ["cleanupReservation"] = pendingKey,
            });
    }

    private void ResolveS2NephthysOwnDeath(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var onceKey = item.Data.GetValueOrDefault("onceKey") ?? L12MasterTriggeredUsageRules.Key("nephthysScarab", player.PlayerIndex, State.TurnSerial);
        if (State.ActivePlayer == item.Controller || player.MasterId != "S02-02M1"
            || !player.UsedAbilities.Contains(onceKey) || !player.Graveyard.Any(card => card.CardId == "S02-0201")
            || !EmptySlots(player).Any())
        {
            FinishStackItem(item);
            return;
        }
        var scarabId = PublicTriggerDeclared(item, "entryCard");
        var destination = PublicTriggerDeclared(item, "entrySlot");
        if (!player.UsedAbilities.Contains(onceKey)
            || !player.Graveyard.Any(card => card.InstanceId == scarabId && card.CardId == "S02-0201")
            || !EmptySlots(player).Contains(destination, StringComparer.OrdinalIgnoreCase))
        {
            AddEvent("effect-cancelled", item.Controller, "奈芙蒂斯选择的增殖甲虫或登场位置已失效；该军团不登场");
            FinishStackItem(item);
            return;
        }
        SummonFromAnyPrivateZone(player, scarabId, destination,
            tapped: false, presentationOwner: item);
        FinishStackItem(item);
    }

    private CommandResult? TryCommitS2FactionActiveAbility(int playerIndex, L12CardInstance source, string ability, string? target, string onceKey, bool? useTombGuards,
        IEnumerable<string>? returnedMoraleIds = null)
    {
        var player = State.Players[playerIndex];
        if (ability == "factionGainRune" && source.CardId == "S02-06C1")
        {
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)) return CommandResult.Reject("该效果本回合已经发动");
            var paid = useTombGuards switch
            {
                true => TryConsumeMorale(player, 2, preferTombGuards: true, allowTombGuards: true),
                false => TryConsumeMorale(player, 2, preferTombGuards: false, allowTombGuards: false),
                _ => TryConsumeMorale(player, 2),
            };
            if (!paid) return CommandResult.Reject("需要消耗2士气");
            RecordLimitedActiveAbilityUse(player, source, ability);
            PushEffect(playerIndex, source, "active", "主动效果",
                data: new Dictionary<string, string> { ["ability"] = ability });
            return CommandResult.Ok();
        }
        if (ability == "nephthysSacrifice" && source.CardId == "S02-02M1")
        {
            if (HasUsedLimitedActiveAbility(player, source.CardId, source.InstanceId, ability)) return CommandResult.Reject("该效果本回合已经发动");
            var declaredIds = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (declaredIds.Length == 0) return CommandResult.Reject("至少需要选择1张我方军团");
            var declared = declaredIds.Select(id => FindOnField(player, id, out _, out _)).ToArray();
            if (declared.Any(card => card is null || !IsFieldLegion(card))) return CommandResult.Reject("选择的军团已不在我方战场");
            RecordLimitedActiveAbilityUse(player, source, ability);
            var compositeDeclared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["sacrificeTargets"] = [.. declaredIds],
            };
            var data = CompositeFirstSegmentData("active:S02-02M1:nephthysSacrifice", compositeDeclared);
            data["ability"] = ability;
            data["count"] = declaredIds.Length.ToString();
            PushEffect(playerIndex, source, "active", "主宰效果", data: data);
            return CommandResult.Ok();
        }
        if (ability == "avalonRecover" && source.CardId == "S02-06D1")
        {
            var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            if (declared.Length != 2 || declared[0] == declared[1]) return CommandResult.Reject("需要分别选择1张军团和1张战术");
            var legion = player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[0] && card.CardType == "legion");
            var tactic = player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[1] && card.CardType == "tactic");
            if (legion is null || tactic is null) return CommandResult.Reject("选择的墓地卡牌已不合法");
            if (!L12S2ZoneOps.SpendRunes(player, 2)) return CommandResult.Reject("需要消耗2符文");
            RecordLimitedActiveAbilityUse(player, source, ability);
            PushEffect(playerIndex, source, "active", "主神效果", data: new Dictionary<string, string>
            {
                ["ability"] = ability,
                ["legion"] = legion.InstanceId,
                ["tactic"] = tactic.InstanceId,
            });
            return CommandResult.Ok();
        }
        if (ability == "avalonDebuff" && source.CardId == "S02-06D1")
        {
            var declared = DeclaredEnemyTarget(playerIndex, target);
            if (player.MasterTapped || declared is null) return CommandResult.Reject("彼界 阿瓦隆必须为活跃状态且目标合法");
            player.MasterTapped = true;
            PushEffect(playerIndex, source, "active", "主神主动休整效果", data: new Dictionary<string, string>
            {
                ["ability"] = ability,
                ["target"] = declared.InstanceId,
            });
            return CommandResult.Ok();
        }
        if (ability is "forgePromotionDiscount" or "forgeReadyOnKill" && source.CardId == "S02-0520")
        {
            if (source.Tapped) return CommandResult.Reject("匠神锻造炉必须为活跃状态");
            L12CardInstance? declaredTarget = null;
            if (ability == "forgeReadyOnKill")
            {
                declaredTarget = FindOnField(player, target, out _, out _);
                if (declaredTarget is null || declaredTarget.Hidden || !IsFieldLegion(declaredTarget)
                    || !L12StructuredCardRules.HasFaction(player, declaredTarget, "olympus")
                    || declaredTarget.HasTrait("晋升者"))
                    return CommandResult.Reject("选择的军团不符合匠神锻造炉条件");
            }
            var paid = useTombGuards switch
            {
                true => TryConsumeMorale(player, 1, preferTombGuards: true, allowTombGuards: true),
                false => TryConsumeMorale(player, 1, preferTombGuards: false, allowTombGuards: false),
                _ => TryConsumeMorale(player, 1),
            };
            if (!paid) return CommandResult.Reject("需要消耗1张活跃的士气");
            source.Tapped = true;
            var data = new Dictionary<string, string> { ["ability"] = ability };
            if (declaredTarget is not null) data["target"] = declaredTarget.InstanceId;
            var forgeDeclared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (declaredTarget is not null) forgeDeclared["readyTarget"] = [declaredTarget.InstanceId];
            foreach (var pair in CompositeFirstSegmentData($"active:S02-0520:{ability}", forgeDeclared))
                data[pair.Key] = pair.Value;
            PushEffect(playerIndex, source, "active", "主动休整效果", data: data);
            return CommandResult.Ok();
        }
        if (ability == "morriganReadyOnKill" && source.CardId == "S02-06M1")
        {
            var declaredTarget = FindOnField(player, target, out _, out _);
            if (declaredTarget is null || declaredTarget.Hidden || !IsFieldLegion(declaredTarget)
                || !L12StructuredCardRules.HasFaction(player, declaredTarget, "otherworld"))
                return CommandResult.Reject("选择的军团不符合莫瑞甘效果条件");
            if (!L12S2ZoneOps.SpendRunes(player, 2)) return CommandResult.Reject("需要消耗2符文");
            RecordLimitedActiveAbilityUse(player, source, ability);
            var morriganDeclared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["readyTarget"] = [declaredTarget.InstanceId],
            };
            var morriganData = new Dictionary<string, string>
            {
                ["ability"] = ability, ["target"] = declaredTarget.InstanceId,
            };
            foreach (var pair in CompositeFirstSegmentData("active:S02-06M1:morriganReadyOnKill", morriganDeclared))
                morriganData[pair.Key] = pair.Value;
            PushEffect(playerIndex, source, "active", "主宰效果", data: morriganData);
            return CommandResult.Ok();
        }
        if (ability == "merlinRune" && source.CardId == "S02-0603")
        {
            if (source.Tapped || player.SpecialZones.Runes < 1) return CommandResult.Reject("梅林需要为活跃状态且消耗1符文");
            var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            if (declared.Length == 0) return CommandResult.Reject("需要选择效果");
            var valid = declared[0] switch
            {
                "mode:debuff" => declared.Length == 2 && DeclaredEnemyTarget(playerIndex, declared[1]) is not null,
                "mode:search" => declared.Length == 1 && player.Library.Count > 0,
                _ => false,
            };
            if (!valid) return CommandResult.Reject("梅林选择的效果或目标已不合法");
            if (!L12S2ZoneOps.SpendRunes(player, 1)) return CommandResult.Reject("需要消耗1符文");
            source.Tapped = true;
            var data = new Dictionary<string, string> { ["ability"] = ability, ["mode"] = declared[0] };
            if (declared.Length == 2) data["target"] = declared[1];
            DeclarePresentationBranch(data, "merlin-rune", "mode", declared[0]);
            var publicText = declared[0] == "mode:debuff"
                ? "主动休整：选择对方1张军团，本回合兵力-3000"
                : "主动休整：查看牌库，选择1张费用不高于4的主动战术展示并加入手牌，随后重洗牌库";
            PushEffect(playerIndex, source, "active", publicText, data: data);
            return CommandResult.Ok();
        }
        if (ability == "aristotleDiscount" && source.CardId == "S02-0513")
        {
            if (source.Tapped) return CommandResult.Reject("亚里士多德必须为活跃状态");
            source.Tapped = true;
            PushEffect(playerIndex, source, "active", "主动效果", data: new Dictionary<string, string> { ["ability"] = ability });
            return CommandResult.Ok();
        }
        if (ability == "imhotepDiscount" && source.CardId == "S02-0204")
        {
            if (source.Tapped) return CommandResult.Reject("伊姆何泰普必须为活跃状态");
            source.Tapped = true;
            PushEffect(playerIndex, source, "active", "主动效果", data: new Dictionary<string, string> { ["ability"] = ability });
            return CommandResult.Ok();
        }
        if (ability == "scarabSummon" && source.CardId == "S02-0205")
        {
            var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var scarab = declared.Length == 2
                ? player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[0]
                    && card.CardId == "S02-0201")
                : null;
            if (source.Tapped || scarab is null || !EmptySlots(player).Contains(declared.ElementAtOrDefault(1)))
                return CommandResult.Reject("黄金圣甲虫必须为活跃状态，且所选甲虫与登场位置必须合法");
            source.Tapped = true;
            PushEffect(playerIndex, source, "active", "主动休整效果", data: new Dictionary<string, string>
            {
                ["ability"] = ability,
                ["revive"] = scarab.InstanceId,
                ["slot"] = declared[1],
            });
            return CommandResult.Ok();
        }
        if (ability == "scarabDebuff" && source.CardId == "S02-0205")
        {
            var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var discard = declared.Length == 0 ? null : player.Hand.FirstOrDefault(card => card.InstanceId == declared[0]);
            if (discard is null) return CommandResult.Reject("需要弃置1张手牌");
            if (declared.Skip(1).Distinct().Count() > 2 || declared.Skip(1).Any(id => DeclaredEnemyTarget(playerIndex, id) is null))
                return CommandResult.Reject("减兵目标不合法");
            player.Hand.Remove(discard);
            ResetCardForPrivateZone(discard);
            player.Graveyard.Add(discard);
            RecordLimitedActiveAbilityUse(player, source, ability);
            var data = new Dictionary<string, string> { ["ability"] = ability, ["targets"] = string.Join('|', declared.Skip(1)) };
            PushEffect(playerIndex, source, "active", "主动效果", data: data);
            AddEvent("cost", playerIndex, $"弃置〈{discard.Name}〉支付黄金圣甲虫费用", discard);
            return CommandResult.Ok();
        }
        if (ability == "magatamaMove" && source.CardId == "S02-0404")
        {
            var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            if (source.Tapped || declared.Length != 2) return CommandResult.Reject("八尺琼勾玉必须为活跃状态且位移声明完整");
            var legion = FindOnField(player, declared[0], out _, out _);
            var destination = ParseSlot(declared[1]);
            if (legion is null || legion.Hidden || legion.Tapped || !IsFieldLegion(legion)
                || !EffectCavalryDestinations(player).Contains(declared[1]))
                return CommandResult.Reject("所选军团或位移位置已不合法");
            source.Tapped = true;
            var moveDeclared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["moveTarget"] = [legion.InstanceId],
                ["moveDestination"] = [$"{destination.Row}:{destination.Slot}"],
            };
            var moveData = new Dictionary<string, string>
            {
                ["ability"] = ability,
                ["target"] = legion.InstanceId,
                ["destination"] = $"{destination.Row}:{destination.Slot}",
                ["targetPlayerIndex"] = playerIndex.ToString(),
            };
            foreach (var pair in CompositeFirstSegmentData("active:S02-0404:magatamaMove", moveDeclared))
                moveData[pair.Key] = pair.Value;
            PushEffect(playerIndex, source, "active", "主动休整效果", data: moveData);
            return CommandResult.Ok();
        }
        if (ability == "magatamaImmortal" && source.CardId == "S02-0404")
        {
            var legion = FindOnField(player, target, out _, out _);
            if (source.Tapped || legion is null || !IsFieldLegion(legion) || legion.LastMovedTurn != State.TurnSerial)
                return CommandResult.Reject("八尺琼勾玉必须为活跃状态，且目标必须在本回合位移过");
            source.Tapped = true;
            var immortalDeclared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["immortalTarget"] = [legion.InstanceId],
            };
            var immortalData = new Dictionary<string, string>
            {
                ["ability"] = ability, ["target"] = legion.InstanceId,
            };
            foreach (var pair in CompositeFirstSegmentData("active:S02-0404:magatamaImmortal", immortalDeclared))
                immortalData[pair.Key] = pair.Value;
            PushEffect(playerIndex, source, "active", "主动休整效果", data: immortalData);
            return CommandResult.Ok();
        }
        if (ability == "amakineTop" && source.CardId == "S02-0616")
        {
            if (source.Tapped) return CommandResult.Reject("阿麦金必须为活跃状态");
            if (player.Library.Count == 0) return CommandResult.Reject("牌库为空，无法展示牌库顶部的牌");
            var revealed = player.Library[0];
            source.Tapped = true;
            var data = new Dictionary<string, string>
            {
                ["ability"] = ability,
                ["amakine-top"] = revealed.InstanceId,
            };
            foreach (var pair in CompositeFirstSegmentData("active:S02-0616:amakineTop",
                         new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                data[pair.Key] = pair.Value;
            RecordPaidCostPresentation(data, $"休整〈{source.Name}〉",
                $"展示牌库顶部的〈{revealed.Name}〉");
            AddPresentationEvent("reveal", playerIndex,
                $"阿麦金展示牌库顶部的〈{revealed.Name}〉作为发动费用", "S02-0616", "top-card", revealed);
            DeclarePresentationBranch(data, "amakine-top-card", "place", "mode:pending");
            PushEffect(playerIndex, source, "active", "主动效果", data: data);
            return CommandResult.Ok();
        }
        if (ability == "galahadGrailReward" && source.CardId == "S02-0604")
        {
            if (!player.SpecialZones.Trials.Any(card => card.CardId == "S02-06S4" && card.TrialCompleted))
                return CommandResult.Reject("试炼《寻找圣杯之旅》尚未完成");
            if (target is not ("mode:none" or "mode:heal"))
                return CommandResult.Reject("需要预先声明是否使我方主宰增加血量");
            // 冒号前弃置是发动费用：先完成权威离场，再创建可响应的堆叠项。
            RemoveFromField(player, source, true, "作为加拉哈德主动效果的费用被弃置",
                leaveKind: L12FieldLeaveKind.Discard);
            RecordLimitedActiveAbilityUse(player, source, ability);
            var data = new Dictionary<string, string> { ["ability"] = ability, ["healMode"] = target };
            DeclarePresentationBranch(data, "galahad-grail-reward", "healMode", target);
            PushEffect(playerIndex, source, "active", "完成试炼后的主动效果",
                data: data);
            return CommandResult.Ok();
        }
        if (ability == "runeUse" && source.CardId == "S02-06C1")
        {
            if (player.SpecialZones.Runes < 1) return CommandResult.Reject("需要消耗1符文");
            var mode = target;
            if (mode is not ("mode:trial" or "mode:draw")) return CommandResult.Reject("符文效果选项不合法");
            L12S2ZoneOps.SpendRunes(player, 1);
            RecordLimitedActiveAbilityUse(player, source, ability);
            var data = new Dictionary<string, string> { ["ability"] = ability, ["mode"] = mode };
            DeclarePresentationBranch(data, "otherworld-rune-use", "mode", mode);
            PushEffect(playerIndex, source, "active", "符文效果", data: data);
            return CommandResult.Ok();
        }
        if (source.CardType == "trial" && ability is "fenianReady" or "crusadeTrialNoLoss" or "crusadeRichardPiercing" or "crusadeRecover")
        {
            if (!source.TrialCompleted) return CommandResult.Reject("该试炼尚未完成");
            var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var runeCost = ability == "fenianReady" || ability == "crusadeTrialNoLoss" ? 1 : 2;
            if (player.SpecialZones.Runes < runeCost) return CommandResult.Reject($"需要消耗{runeCost}符文");
            if (ability == "fenianReady")
            {
                var chosen = FindOnField(player, declared.FirstOrDefault(), out _, out _);
                if (declared.Length > 0 && (chosen is null || !CanReadyCardByEffect(chosen)
                    || !L12StructuredCardRules.HasFaction(player, chosen, "otherworld")
                    || (chosen.CardId != "S02-0610" && chosen.OriginalTroops > 4000)))
                    return CommandResult.Reject("目标不符合转为活跃的条件");
            }
            else if (ability == "crusadeTrialNoLoss")
            {
                var chosen = FindOnField(player, declared.FirstOrDefault(), out _, out _);
                if (chosen is null || !L12StructuredCardRules.IsTrialLegion(chosen))
                    return CommandResult.Reject("目标不是【试炼军团】");
            }
            else if (ability == "crusadeRichardPiercing")
            {
                var chosen = FindOnField(player, declared.FirstOrDefault(), out _, out _);
                if (chosen?.CardId != "S02-0608") return CommandResult.Reject("目标不是〈狮心王理查一世〉");
            }
            else
            {
                if (declared.Length != 2) return CommandResult.Reject("需要声明弃置手牌和回收墓地牌");
                var discard = player.Hand.FirstOrDefault(card => card.InstanceId == declared[0]);
                var recover = player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[1]
                    && L12StructuredCardRules.HasOnlyEffectiveFactionTrait(player, card, "otherworld"));
                if (discard is null || recover is null) return CommandResult.Reject("弃置或回收的卡牌已不合法");
            }
            if (!L12S2ZoneOps.SpendRunes(player, runeCost)) return CommandResult.Reject($"需要消耗{runeCost}符文");
            RecordLimitedActiveAbilityUse(player, source, ability);
            // 使用公共主动效果标签，让按钮、动效与响应窗口按 ability 读取同一结构化文案，
            // 避免把“已完成试炼的主动效果”这一泛称写入堆叠。
            PushEffect(playerIndex, source, "active", "主动效果",
                data: new Dictionary<string, string> { ["ability"] = ability, ["target"] = target ?? string.Empty });
            return CommandResult.Ok();
        }
        if (ability == "olympusMoraleFlip" && source.CardId is "S02-05C1" or "S02-05C1A")
        {
            if (!TryConsumeMorale(player, 1)) return CommandResult.Reject("需要1张活跃的士气");
            RecordLimitedActiveAbilityUse(player, source, ability);
            BeginPreResponseMoraleFlipTargetChoice(playerIndex, source, ability);
            return CommandResult.Ok();
        }
        return TryCommitS2RemainingAbility(playerIndex, source, ability, target, onceKey);
    }

    private bool TryResolveS2FactionActive(L12StackItem item, L12CardInstance? source, string ability)
    {
        var player = State.Players[item.Controller];
        if (ability == "margaretMasterDamage" && source?.CardId == "S02-0304")
        {
            switch (item.Data.GetValueOrDefault("atomicFlow"))
            {
                case "margaret-heal":
                    HealMaster(item.Controller, 1, "玛格丽特一世效果", legionEffect: true);
                    AddEvent("effect", item.Controller, "玛格丽特一世使我方主宰增加1点血量", source);
                    break;
                case "margaret-heal-lock":
                    player.LegionEffectHealForbiddenUntilTurn = State.TurnSerial;
                    AddEvent("effect", item.Controller,
                        "玛格丽特一世：本回合我方主宰无法再因军团效果增加血量", source);
                    break;
            }
            FinishStackItem(item);
            return true;
        }
        if (ability == "nephthysSacrifice" && source?.CardId == "S02-02M1")
        {
            var declaredIds = CompositeDeclared(item, "sacrificeTargets");
            if (declaredIds.Length == 0 && !item.Data.ContainsKey("compositePlan"))
            {
                // 兼容升级前已经支付弃置并进入堆叠的检查点；旧堆叠只冻结数量。
                var legacyCount = int.TryParse(item.Data.GetValueOrDefault("count"), out var parsed) ? parsed : 0;
                player.NextS2SunDisasterLegionDiscount += Math.Max(0, legacyCount);
                AddEvent("effect", item.Controller,
                    $"奈芙蒂斯弃置{legacyCount}张军团；本回合下一张带有天灾等级的【太阳城】军团登场费用-{legacyCount}", source);
                FinishStackItem(item);
                return true;
            }

            var discarded = new List<L12CardInstance>();
            foreach (var id in declaredIds.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var legion = FindOnField(player, id, out _, out _);
                if (legion is null || legion.Hidden || !IsFieldLegion(legion)) continue;
                if (!MoveFieldCardToZone(player, legion, "graveyard", "被奈芙蒂斯效果弃置")) continue;
                if (AuthoritativeCardLocations(id).Any(location => location.Zone == "graveyard"))
                    discarded.Add(legion);
            }

            if (discarded.Count == 0)
                RecordTargetSettlementFailure(item, string.Join('|', declaredIds),
                    "全部已声明军团均已离场、不再是公开军团或未能实际弃置至墓地");
            else
            {
                player.NextS2SunDisasterLegionDiscount += discarded.Count;
                AddEvent("effect", item.Controller,
                    $"奈芙蒂斯实际弃置{discarded.Count}张军团；本回合下一张带有天灾等级的【太阳城】军团登场费用-{discarded.Count}",
                    discarded.Prepend(source).ToArray());
                if (discarded.Count < declaredIds.Length)
                    AddEvent("effect", item.Controller,
                        $"奈芙蒂斯有{declaredIds.Length - discarded.Count}张已声明军团在逆结算后失效或未能实际弃置；其余军团继续结算",
                        source);
            }
            FinishStackItem(item);
            return true;
        }
        if (ability == "avalonRecover" && source?.CardId == "S02-06D1")
        {
            var recovered = new List<L12CardInstance>();
            foreach (var id in new[] { item.Data.GetValueOrDefault("legion"), item.Data.GetValueOrDefault("tactic") })
            {
                var card = player.Graveyard.FirstOrDefault(candidate => candidate.InstanceId == id);
                if (card is null) continue;
                player.Graveyard.Remove(card);
                PubliclyRevealThenAddCardToHandByEffect(player, card, "graveyard",
                    $"彼界 阿瓦隆公开墓地的〈{card.Name}〉",
                    $"彼界 阿瓦隆将{card.Name}加入手牌", item);
                recovered.Add(card);
            }
            player.FreeTacticCount++;
            AddEvent("effect", item.Controller, "彼界 阿瓦隆回收1张军团和1张战术；本回合下一张从手牌打出的战术无需消耗费用", recovered.Prepend(source).ToArray());
            FinishStackItem(item);
            return true;
        }
        if (ability == "avalonDebuff" && source?.CardId == "S02-06D1")
        {
            var target = ResolveDeclaredEnemyLegionTarget(item, item.Data.GetValueOrDefault("target"),
                predicate: null, "仍为对方公开军团");
            if (target is not null)
            {
                AddTimedModifier(target, -4000, 0, ExpiryAtNextOwnEnd(item.Controller), "彼界 阿瓦隆");
                AddEvent("effect", item.Controller, $"彼界 阿瓦隆使〈{target.Name}〉本回合兵力-4000", source, target);
            }
            FinishStackItem(item);
            return true;
        }
        if (ability == "forgePromotionDiscount" && source?.CardId == "S02-0520")
        {
            player.NextS2PromotionGodPowerDiscount++;
            AddEvent("effect", item.Controller, "本回合下一次晋升登场消耗并翻转的神力-1", source);
            FinishStackItem(item);
            return true;
        }
        if (ability == "forgeReadyOnKill" && source?.CardId == "S02-0520")
        {
            var target = ResolveDeclaredOwnLegionTarget(item, item.Data.GetValueOrDefault("target"),
                card => !card.Hidden && L12StructuredCardRules.HasFaction(player, card, "olympus")
                    && !card.HasTrait("晋升者"),
                "公开、具有有效【奥林匹斯】特征且不具有【晋升者】特征");
            if (target is not null)
            {
                target.ReadyAfterNextKillUntilTurn = State.TurnSerial;
                target.ReadyAfterNextKillSourceName = "匠神锻造炉";
                AddEvent("effect", item.Controller, $"〈{target.Name}〉本回合下一次击杀对方军团后转为活跃", source, target);
            }
            FinishStackItem(item);
            return true;
        }
        if (ability == "morriganReadyOnKill" && source?.CardId == "S02-06M1")
        {
            var target = FindOnField(player, item.Data.GetValueOrDefault("target"), out _, out _);
            if (target is not null && !target.Hidden && IsFieldLegion(target)
                && L12StructuredCardRules.HasFaction(player, target, "otherworld"))
            {
                target.ReadyAfterNextKillUntilTurn = State.TurnSerial;
                target.ReadyAfterNextKillSourceName = "莫瑞甘";
                AddEvent("effect", item.Controller, $"〈{target.Name}〉本回合下一次击杀对方军团后转为活跃", source, target);
            }
            else RecordTargetSettlementFailure(item, item.Data.GetValueOrDefault("target"),
                "所选军团已离场、不再是公开军团或失去有效【彼界】特征");
            FinishStackItem(item);
            return true;
        }
        if (ability == "godPowerDraw" && source?.CardId == "S02-05C1")
        {
            if (!Draw(player, 1))
            {
                AddEvent("effect-failed", item.Controller,
                    "奥林匹斯神力效果抽牌时牌库为空", source);
                SetWinner(1 - item.Controller, "奥林匹斯神力效果抽牌时牌库为空");
            }
            FinishStackItem(item);
            return true;
        }
        if (ability == "factionGainRune" && source?.CardId == "S02-06C1")
        {
            GrantRunesForEffect(item, player, 1, "彼界阵营效果使我方获得1符文", source);
            FinishStackItem(item);
            return true;
        }
        if (ability == "olympusMoraleFlip" && source?.CardId is "S02-05C1" or "S02-05C1A")
            return item.Data.TryGetValue("target", out var olympusFlipTarget)
                ? ResolveDeclaredS2FlipMorale(item, source, olympusFlipTarget, onlyTapped: false)
                : PromptS2FlipMorale(item, source); // Old V2 checkpoints retain their resolution prompt.
        if (ability == "prometheusTopThree" && source?.CardId == "S02-05M2")
        {
            var top = player.Library.Take(3).ToArray();
            if (top.Length == 0)
            {
                item.Data["effectResultStatus"] = "skipped";
                RecordPlayerSafeEffectReason(item, "牌库为空，没有可展示的牌库顶卡牌");
                AddEvent("effect-noop", item.Controller, "普罗米修斯结算时牌库为空，跳过查看与选择", source);
                FinishStackItem(item);
                return true;
            }
            item.Data["prometheus-top"] = string.Join('|', top.Select(card => card.InstanceId));
            var choices = top.Where(card => L12StructuredCardRules.HasFaction(player, card, "olympus"))
                .Select(card => card.InstanceId).ToList();
            if (choices.Count == 0)
            {
                BeginAllTopBottomReorder(item, "prometheus", top.Select(card => card.InstanceId),
                    "普罗米修斯：未发现可加入手牌的【奥林匹斯】卡牌，排列全部展示牌并返回牌库顶部或底部");
                return true;
            }
            var data = new Dictionary<string, string>
            {
                ["action"] = "s2-prometheus-pick",
                ["choiceMode"] = "required-add",
                ["displayCardIds"] = string.Join('|', top.Select(card => card.InstanceId)),
            };
            foreach (var card in top) AddPromptCardData(data, card);
            CreatePrompt(item.Controller, "optional-card", "普罗米修斯：查看牌库顶部3张牌，选择1张【奥林匹斯】卡牌加入手牌",
                choices, 1, 1, "card-effect", item.StackItemId, data: data);
            return true;
        }
        if (ability == "runeUse" && source?.CardId == "S02-06C1")
        {
            if (item.Data.GetValueOrDefault("mode") == "mode:trial")
                AdvanceTrial(item.Controller, 1, CreateCard("S02-06S1", $"rune-effect-{State.TurnSerial}"));
            else if (!Draw(player, 1))
                SetWinner(1 - item.Controller, "符文效果抽牌时牌库为空");
            FinishStackItem(item);
            return true;
        }
        if (ability == "merlinRune" && source?.CardId == "S02-0603")
        {
            if (item.Data.GetValueOrDefault("mode") == "mode:debuff")
            {
                var target = ResolveDeclaredEnemyLegionTarget(item,
                    item.Data.GetValueOrDefault("target"), predicate: null, "仍为对方公开军团");
                if (target is not null)
                {
                    AddTimedModifier(target, -3000, 0, ExpiryAtNextOwnEnd(item.Controller), "梅林");
                    AddEvent("effect", item.Controller, $"梅林使〈{target.Name}〉本回合兵力-3000", source, target);
                }
            }
            else
            {
                var choices = player.Library.Where(IsMerlinSearchCandidate)
                    .Select(card => card.InstanceId).ToList();
                if (choices.Count == 0)
                {
                    AddPresentationEvent("reveal", item.Controller,
                        "梅林查看牌库，但未找到费用不高于4的主动战术",
                        "S02-0603", "search-miss", source);
                    ShuffleLibrary(player, "梅林检索未命中");
                    FinishStackItem(item);
                    return true;
                }
                var data = new Dictionary<string, string> { ["action"] = "s2-merlin-search" };
                foreach (var card in player.Library.Where(card => choices.Contains(card.InstanceId)))
                    AddPromptCardData(data, card);
                CreateDelayedPublicResolutionPrompt(item, "card",
                    "梅林：查看牌库并选择1张费用不高于4的主动战术展示并加入手牌",
                    choices, "s2-merlin-search", data, isPrivate: true);
                return true;
            }
            FinishStackItem(item);
            return true;
        }
        if (ability == "aristotleDiscount" && source?.CardId == "S02-0513")
        {
            player.NextS2OlympusLegionDiscount += 1;
            AddEvent("effect", item.Controller, "亚里士多德使本回合下一张【奥林匹斯】军团登场费用-1", source);
            FinishStackItem(item);
            return true;
        }
        if (ability == "imhotepDiscount" && source?.CardId == "S02-0204")
        {
                    player.NextS2SunDisasterLegionDiscount += 1;
            AddEvent("effect", item.Controller, "伊姆何泰普使本回合下1张带有天灾等级的【太阳城】军团登场费用-1", source);
            FinishStackItem(item);
            return true;
        }
        if (ability == "scarabSummon" && source?.CardId == "S02-0205")
        {
            var reviveId = item.Data.GetValueOrDefault("revive");
            var slot = item.Data.GetValueOrDefault("slot");
            var scarab = player.Graveyard.FirstOrDefault(card => card.InstanceId == reviveId
                && card.CardId == "S02-0201");
            if (scarab is null)
                RecordTargetSettlementFailure(item, reviveId,
                    "所选〈增殖的甲虫〉已离开墓地；不改选其他同名卡，主动休整费用不返还");
            else if (string.IsNullOrWhiteSpace(slot)
                     || !EmptySlots(player).Contains(slot, StringComparer.OrdinalIgnoreCase))
                RecordTargetSettlementFailure(item, slot,
                    "已声明的活跃登场位置不再为空；主动休整费用不返还");
            else if (!TrySummonFromAnyPrivateZone(player, player.PlayerIndex, scarab.InstanceId,
                         slot, tapped: false, presentationOwner: item))
                RecordTargetSettlementFailure(item, reviveId,
                    "所选〈增殖的甲虫〉或登场位置在最终区域事务中失效；主动休整费用不返还");
            FinishStackItem(item);
            return true;
        }
        if (ability == "scarabDebuff" && source?.CardId == "S02-0205")
        {
            var declaredTargets = (item.Data.GetValueOrDefault("targets") ?? string.Empty)
                .Split('|', StringSplitOptions.RemoveEmptyEntries).Take(2).ToArray();
            var resolvedTargets = 0;
            foreach (var id in declaredTargets)
            {
                var target = DeclaredEnemyTarget(item.Controller, id);
                if (target is not null)
                {
                    AddTimedModifier(target, -1000, 0, ExpiryAtNextOwnEnd(item.Controller), "黄金圣甲虫");
                    resolvedTargets++;
                }
            }
            if (resolvedTargets == 0)
                RecordTargetSettlementFailure(item, string.Join('|', declaredTargets),
                    declaredTargets.Length == 0
                        ? "发动时没有选择减兵对象，效果空处理"
                        : "所有已声明军团在逆结算后均已离场或不再是公开军团");
            else if (resolvedTargets < declaredTargets.Length)
                AddEvent("effect", item.Controller,
                    $"黄金圣甲虫的{declaredTargets.Length - resolvedTargets}个已声明对象在逆结算后失效，其余对象继续结算",
                    source);
            ResolveStateBasedLegionDeaths();
            FinishStackItem(item);
            return true;
        }
        if (ability == "magatamaMove" && source?.CardId == "S02-0404")
        {
            var targetPlayer = State.Players[item.Controller];
            var legion = FindOnField(targetPlayer, item.Data.GetValueOrDefault("target"), out var row, out var slot);
            var destinationText = item.Data.GetValueOrDefault("destination") ?? string.Empty;
            if (legion is not null && !legion.Hidden && !legion.Tapped && IsFieldLegion(legion)
                && EffectCavalryDestinations(targetPlayer).Contains(destinationText))
            {
                var (targetRow, targetSlot) = ParseSlot(destinationText);
                targetPlayer.Field[row][slot] = null;
                targetPlayer.Field[targetRow][targetSlot] = legion;
                legion.LastMovedTurn = State.TurnSerial;
                AddPlayerBattlefieldMovementEvent("move", item.Controller,
                    $"八尺琼勾玉使〈{legion.Name}〉位移",
                    new([BattlefieldMovementFact(legion, item.Controller, row, slot, targetRow, targetSlot)]),
                    source, legion);
                RecordLegionMovement(item.Controller, legion, row, targetRow);
            }
            else RecordTargetSettlementFailure(item,
                item.Data.GetValueOrDefault("target") ?? destinationText,
                "所选军团已离场、不再为我方活跃军团，或所选目的地已不再合法");
            FinishStackItem(item);
            return true;
        }
        if (ability == "magatamaImmortal" && source?.CardId == "S02-0404")
        {
            var legion = FindOnField(player, item.Data.GetValueOrDefault("target"), out _, out _);
            if (legion is not null && !legion.Hidden && IsFieldLegion(legion)
                && legion.LastMovedTurn == State.TurnSerial)
            {
                if (legion.ImmortalUses <= 0 || legion.ImmortalUntilTurn < State.TurnSerial) ClearImmortal(legion);
                legion.ImmortalUses = 1;
                if (legion.ImmortalRequiresFrontRow) legion.ImmortalAnyRowUntilTurn = State.TurnSerial;
                legion.ImmortalUntilTurn = Math.Max(legion.ImmortalUntilTurn, State.TurnSerial);
                AddEvent("effect", item.Controller, $"八尺琼勾玉使〈{legion.Name}〉本回合获得免死", source, legion);
            }
            else RecordTargetSettlementFailure(item, item.Data.GetValueOrDefault("target"),
                "所选军团已离场、不再是公开军团或不再满足本回合位移条件");
            FinishStackItem(item);
            return true;
        }
        if (ability == "amakineTop" && item.SourceCardId == "S02-0616")
        {
            var revealedId = item.Data.GetValueOrDefault("amakine-top");
            var top = player.Library.FirstOrDefault(card => card.InstanceId == revealedId);
            if (top is null)
            {
                item.Data["effectResultStatus"] = "failed";
                AddEvent("effect-failed", item.Controller,
                    "阿麦金已作为费用展示的牌在逆结算前离开牌库，效果未能完成结算",
                    source is null ? [] : [source]);
                FinishStackItem(item);
                return true;
            }
            var isOnlyOtherworldTrait = L12StructuredCardRules.HasOnlyEffectiveFactionTrait(
                player, top, "otherworld");
            item.Data["amakine-can-take"] = isOnlyOtherworldTrait ? "true" : "false";
            var choices = isOnlyOtherworldTrait ? new[] { "hand", "top", "bottom" } : new[] { "top", "bottom" };
            var data = new Dictionary<string, string>
            {
                ["action"] = "s2-amakine-top-place", ["previewCardId"] = top.InstanceId,
                ["previewPresentation"] = "handled-card",
                ["hand"] = "加入手牌", ["top"] = "返回牌库顶部", ["bottom"] = "返回牌库底部",
            };
            AddPromptCardData(data, top);
            CreatePrompt(item.Controller, "option", $"阿麦金展示牌库顶部的〈{top.Name}〉", choices, 1, 1,
                "card-effect", item.StackItemId, data: data);
            return true;
        }
        if (ability == "galahadGrailReward" && item.SourceCardId == "S02-0604")
        {
            if (!Draw(player, 1))
            {
                SetWinner(1 - item.Controller, "加拉哈德效果抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            }
            if (item.Data.GetValueOrDefault("healMode") == "mode:heal")
                HealMaster(item.Controller, 1, "加拉哈德完成寻找圣杯之旅后的效果", legionEffect: true);
            FinishStackItem(item);
            return true;
        }
        if (ability == "completeTrial" && source?.CardType == "trial")
        {
            // Compatibility for an already queued legacy completion item.
            CompleteTrialRuleAction(item.Controller, source);
            FinishStackItem(item);
            return true;
        }
        if (source?.CardType == "trial" && ability is "fenianReady" or "crusadeTrialNoLoss" or "crusadeRichardPiercing" or "crusadeRecover")
        {
            var declared = (item.Data.GetValueOrDefault("target") ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            if (ability == "fenianReady")
            {
                if (declared.Length == 0)
                {
                    item.Data["effectResultStatus"] = "skipped";
                    AddEvent("effect-noop", item.Controller,
                        "芬尼亚传说支付符文后没有可因效果转为活跃的合法军团，跳过效果段", source);
                    FinishStackItem(item);
                    return true;
                }
                var target = FindOnField(player, declared.FirstOrDefault(), out _, out _);
                if (target is not null
                    && L12StructuredCardRules.HasFaction(player, target, "otherworld")
                    && (target.CardId == "S02-0610" || target.OriginalTroops <= 4000))
                    ReadyCardByEffect(item.Controller, source, target,
                        $"{target.Name}因芬尼亚传说转为活跃", item);
                else RecordTargetSettlementFailure(item, declared.FirstOrDefault(),
                    "芬尼亚传说所选目标已离场、失去【彼界】特征或不再符合原本兵力条件");
            }
            else if (ability == "crusadeTrialNoLoss")
            {
                var target = FindOnField(player, declared.FirstOrDefault(), out _, out _);
                if (target is null || !L12StructuredCardRules.IsTrialLegion(target))
                {
                    AddEvent("effect-cancelled", item.Controller,
                        "十字军东征选择的目标已离场或不再是【试炼军团】；不获得下一次进攻无损", source);
                    FinishStackItem(item);
                    return true;
                }
                target.NextAttackNoLossUses++;
            }
            else if (ability == "crusadeRichardPiercing")
            {
                var target = FindOnField(player, declared.FirstOrDefault(), out _, out _);
                if (target is not null) player.UsedAbilities.Add($"crusade-piercing:{target.InstanceId}:{State.TurnSerial}");
            }
            else if (declared.Length == 2)
            {
                // “2张符文：”是本分支的全部Cost；弃置手牌与墓地回收都位于冒号后，
                // 必须等响应结束后作为效果结算。效果被无效时不得提前弃置手牌。
                var discard = player.Hand.FirstOrDefault(card => card.InstanceId == declared[0]);
                if (discard is null || !MoveHandToGrave(player, discard.InstanceId, causedByEffect: true, source))
                    RecordTargetSettlementFailure(item, declared[0], "十字军东征所选手牌已不在手牌中，无法弃置");

                var recover = player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[1]
                    && L12StructuredCardRules.HasOnlyEffectiveFactionTrait(player, card, "otherworld"));
                if (recover is not null)
                {
                    player.Graveyard.Remove(recover);
                    PubliclyRevealThenAddCardToHandByEffect(player, recover, "graveyard",
                        $"十字军东征公开墓地的〈{recover.Name}〉", "十字军东征回收彼界卡牌", item);
                }
                else RecordTargetSettlementFailure(item, declared[1],
                    "十字军东征所选墓地卡牌已离开墓地或不再只有【彼界】特征");
            }
            FinishStackItem(item);
            return true;
        }
        return TryResolveS2RemainingAbility(item, source, ability);
    }

    private bool TryContinueS2Faction(L12StackItem item, L12Prompt prompt, List<string> chosen, L12Command command)
    {
        if (TryContinueTrialCompletionEffect(item, prompt, chosen)) return true;
        var player = State.Players[item.Controller];
        switch (prompt.Data.GetValueOrDefault("action"))
        {
            case "s2-merlin-search":
            {
                var selected = player.Library.FirstOrDefault(card => card.InstanceId == chosen[0]
                    && IsMerlinSearchCandidate(card));
                if (selected is not null)
                {
                    player.Library.Remove(selected);
                    PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                        $"梅林展示〈{selected.Name}〉并加入手牌", "梅林检索主动战术",
                        "S02-0603", "search-hit");
                }
                else RecordTargetSettlementFailure(item, chosen[0], "所选主动战术已离开牌库或不再符合检索条件");
                ShuffleLibrary(player, "梅林检索结算");
                FinishStackItem(item);
                return true;
            }
            case "s2-arthur-sword":
            {
                var arthur = FindSource(item);
                if (chosen[0] == "yes" && arthur is not null && L12S2ZoneOps.SpendRunes(player, 1))
                {
                    var existingSwordOwner = FindKingsSwordOwner(player);
                    if (existingSwordOwner is not null)
                    {
                        AddEvent("effect-noop", item.Controller,
                            $"〈王者之剑〉为 Limit 1，符文已消耗；剑仍叠放在〈{existingSwordOwner.Name}〉下方，本次效果无事发生",
                            arthur, existingSwordOwner);
                        FinishStackItem(item);
                        return true;
                    }
                    var sword = player.Graveyard.FirstOrDefault(card => card.CardId == "S02-06S2")
                        ?? CreateCard("S02-06S2", $"p{item.Controller}-arthur-sword-{State.TurnSerial}");
                    ApplyAlternateArt(item.Controller, sword);
                    player.Graveyard.Remove(sword);
                    ResetCardForFieldEntry(sword);
                    sword.OwnerIndex = item.Controller;
                    arthur.AttachedCards.Add(sword);
                    RecalculateContinuousTroops();
                    AddEvent("attach", item.Controller, "〈王者之剑〉叠放至〈亚瑟王〉下方；原本兵力+1000并获得强攻", arthur, sword);
                }
                FinishStackItem(item);
                return true;
            }
            case "s2-limu-tactic":
                if (chosen[0] == "play") PlayS2LiMuRevealedTactic(item);
                else
                {
                    MoveS2LiMuRevealedToBottom(item);
                    FinishStackItem(item);
                }
                return true;
            case "s2-okita-top":
                if (chosen[0] == "play")
                    PlayS2OkitaRevealedCard(item);
                else
                    AddS2OkitaRevealedCardToHand(item);
                return true;
            case "s2-fortune-artifact":
                CompleteS2FortunePick(item, chosen[0], "artifact");
                return true;
            case "s2-fortune-uesugi":
                CompleteS2FortunePick(item, chosen[0], "uesugi");
                return true;
            case "s2-fortune-bottom-order":
                CompleteS2FortuneBottomOrder(item, command.BottomCardInstanceIds ?? chosen);
                return true;
            case "s2-prometheus-pick":
            {
                var topIds = item.Data.GetValueOrDefault("prometheus-top", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var selectedId = chosen[0];
                var selected = player.Library.FirstOrDefault(card => card.InstanceId == selectedId
                    && topIds.Contains(card.InstanceId)
                    && L12StructuredCardRules.HasFaction(player, card, "olympus"));
                if (selected is not null)
                {
                    player.Library.Remove(selected);
                    PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                        $"普罗米修斯展示〈{selected.Name}〉并加入手牌",
                        "普罗米修斯将奥林匹斯卡牌加入手牌", "S02-05M2", "search-hit");
                }
                else
                {
                    var stillHasRequiredChoice = topIds.Any(id => player.Library.Any(card =>
                        card.InstanceId == id && L12StructuredCardRules.HasFaction(player, card, "olympus")));
                    // 兼容升级前已经冻结的“无命中时提交 skip”Prompt；若当前仍存在
                    // 必选对象，则 skip 或失效卡号均不能绕过强制选择语义。
                    if (selectedId != "skip" || stillHasRequiredChoice)
                    {
                        item.Data["effectResultStatus"] = "failed";
                        AddEvent("effect-failed", item.Controller, "普罗米修斯已选择的牌库卡牌在结算步骤中失效");
                    }
                }
                var remaining = topIds.Where(id => player.Library.Any(card => card.InstanceId == id)).ToArray();
                if (remaining.Length == 0)
                {
                    FinishStackItem(item);
                    return true;
                }
                BeginAllTopBottomReorder(item, "prometheus", remaining,
                    "普罗米修斯：排列其余卡牌，并将其全部放回牌库顶部或全部放回牌库底部");
                return true;
            }
            case "s2-takeda-search":
            {
                if (chosen[0] != "skip")
                {
                    var selected = player.Library.FirstOrDefault(card => card.InstanceId == chosen[0]
                        && L12StructuredCardRules.HasFaction(player, card, "gaotianyuan")
                        && card.CardType == "legion" && card.BaseTroops <= 5000);
                    if (selected is not null)
                    {
                        player.Library.Remove(selected);
                        PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                            $"武田信玄展示〈{selected.Name}〉并加入手牌",
                            "武田信玄检索高天原军团", "S02-0401", "search-hit");
                    }
                    else RecordTargetSettlementFailure(item, chosen[0], "所选高天原军团已离开牌库或不再符合检索条件");
                }
                ShuffleLibrary(player, "武田信玄检索结算");
                return BeginTakedaFollowupWithinStack(item);
            }
            case "s2-takeda-sanada":
                if (chosen[0] == "skip")
                    return BeginTakedaMoraleWithinStack(item);
                item.Data["takeda-sanada"] = chosen[0];
                var sanada = player.Hand.FirstOrDefault(card => card.InstanceId == chosen[0]);
                var sanadaName = sanada?.Name ?? "真田幸村";
                var slots = EmptySlots(player).ToArray();
                if (slots.Length == 0) return BeginTakedaMoraleWithinStack(item);
                PromptFirstEmptySlot(item, "s2-takeda-sanada-slot", "武田信玄：选择〈真田幸村〉活跃登场的位置",
                    new("武田信玄",
                        $"你已经选择手牌中的〈{sanadaName}〉。现在需要为其选择我方战场的合法空位。若卡牌或空位在结算时失效，本次登场失败，不覆盖、不改选；无论登场是否成功，随后独立结算士气步骤。",
                        "请选择1个当前合法的空位，使〈真田幸村〉活跃登场。",
                        L12PromptWaitingAction.PositionSelection,
                        slots.ToDictionary(slot => slot,
                            _ => $"尝试使〈{sanadaName}〉在所选空位活跃登场；随后独立结算士气步骤。",
                            StringComparer.OrdinalIgnoreCase)));
                return true;
            case "s2-takeda-sanada-slot":
            {
                var sanadaId = item.Data.GetValueOrDefault("takeda-sanada");
                if (!string.IsNullOrWhiteSpace(sanadaId))
                    TrySummonFromAnyPrivateZone(player, player.PlayerIndex, sanadaId,
                        chosen[0], tapped: false, presentationOwner: item);
                return BeginTakedaMoraleWithinStack(item);
            }
            case "s2-takeda-ready-morale":
            {
                var morale = player.Morale.FirstOrDefault(card => card.InstanceId == chosen[0] && card.Tapped);
                var source = FindSource(item);
                if (morale is not null && source is not null)
                    ReadyMoraleByEffect(item.Controller, source, morale, "武田信玄使1张士气转为活跃");
                FinishStackItem(item);
                return true;
            }
            case "s2-amakine-top-place":
            {
                var top = player.Library.FirstOrDefault(card => card.InstanceId == item.Data.GetValueOrDefault("amakine-top"));
                var place = chosen.SingleOrDefault();
                if (place is not null)
                {
                    DeclarePresentationBranch(item.Data, "amakine-top-card", "place", place);
                    if (FindSource(item) is { } presentationSource)
                        RefreshDeclaredPresentationSceneId(item, presentationSource);
                }
                if (top is null)
                {
                    item.Data["effectResultStatus"] = "failed";
                    AddEvent("effect-failed", item.Controller,
                        "阿麦金已展示的牌库卡牌在选择去向前失效");
                }
                else if (place == "hand")
                {
                    if (L12StructuredCardRules.HasOnlyEffectiveFactionTrait(player, top, "otherworld"))
                    {
                        player.Library.Remove(top);
                        AddPreviouslyRevealedCardToHandByEffect(player, top, "library",
                            "阿麦金将牌库顶部的彼界卡牌加入手牌");
                    }
                    else
                    {
                        item.Data["effectResultStatus"] = "failed";
                        AddEvent("effect-failed", item.Controller,
                            $"阿麦金已展示的〈{top.Name}〉在选择结算时不再只具有【彼界】单一特征", top);
                    }
                }
                else if (place == "bottom")
                {
                    _ = L12LibraryOps.PutOnBottom(player, [top]);
                    AddEvent("return", item.Controller, $"阿麦金将〈{top.Name}〉返回牌库底部", top);
                    AttachLastLibraryReturnFact(item.Controller, "bottom", 1, true);
                }
                else if (place == "top")
                {
                    _ = L12LibraryOps.PutOnTop(player, [top]);
                    AddEvent("return", item.Controller, $"阿麦金将〈{top.Name}〉返回牌库顶部", top);
                    AttachLastLibraryReturnFact(item.Controller, "top", 1, true);
                }
                else
                {
                    item.Data["effectResultStatus"] = "failed";
                    AddEvent("effect-failed", item.Controller, "阿麦金收到无法识别的牌库去向选择");
                }
                FinishStackItem(item);
                return true;
            }
            case "s2-robin-summon-squire":
                if (chosen[0] == "skip") { FinishStackItem(item); return true; }
                _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex, chosen[0],
                    PublicTriggerDeclared(item, "entrySlot"), tapped: false, presentationOwner: item);
                FinishStackItem(item);
                return true;
            case "s2-claudia-debuff":
                if (chosen[0] != "skip" && player.SpecialZones.Runes >= 1)
                {
                    var target = DeclaredEnemyTarget(item.Controller, chosen[0]);
                    if (target is not null && L12S2ZoneOps.SpendRunes(player, 1))
                    {
                        AddTimedModifier(target, -2000, 0, ExpiryAtNextOwnEnd(item.Controller), "克劳迪娅");
                        AddEvent("effect", item.Controller, $"克劳迪娅使{target.Name}本回合兵力-2000", target);
                    }
                }
                FinishStackItem(item);
                return true;
            case "s2-heracles-entry-damage":
                if (chosen[0] == "yes")
                {
                    DamageMasterNonLethal(0, 1, "赫拉克勒斯·晋升的登场时效果");
                    DamageMasterNonLethal(1, 1, "赫拉克勒斯·晋升的登场时效果");
                }
                FinishStackItem(item);
                return true;
            case "s2-perseus-recover-promotion":
            {
                if (chosen[0] == "skip") { FinishStackItem(item); return true; }
                var discarded = player.Hand.FirstOrDefault(card => card.InstanceId == chosen[0]);
                var promotion = player.Graveyard.FirstOrDefault(card => card.CardId == "S02-0505");
                if (discarded is not null && promotion is not null)
                {
                    MoveHandToGrave(player, discarded.InstanceId, causedByEffect: false);
                    player.Graveyard.Remove(promotion);
                    PubliclyRevealThenAddCardToHandByEffect(player, promotion, "graveyard",
                        "珀尔修斯公开墓地的〈珀尔修斯·晋升〉",
                        "珀尔修斯将〈珀尔修斯·晋升〉加入手牌", item);
                    AddEvent("effect", item.Controller, "珀尔修斯弃置1张手牌，将墓地的〈珀尔修斯·晋升〉加入手牌", promotion, discarded);
                }
                else RecordTargetSettlementFailure(item, chosen[0],
                    discarded is null
                        ? "所选手牌已离开手牌区，无法支付弃置费用"
                        : "墓地中的〈珀尔修斯·晋升〉已离开墓地区");
                FinishStackItem(item);
                return true;
            }
            case "s2-heracles-promotion-show":
            {
                if (chosen[0] == "skip") { FinishStackItem(item); return true; }
                var shown = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == chosen[0] && candidate.CardType == "legion");
                if (shown is null)
                {
                    RecordTargetSettlementFailure(item, chosen[0], "所选军团已离开手牌区或不再是军团，无法支付展示并回顶费用");
                    FinishStackItem(item);
                    return true;
                }
                player.Hand.Remove(shown);
                ResetCardForPrivateZone(shown);
                player.Library.Insert(0, shown);
                item.Data["heracles-shown-cost"] = shown.CurrentCost.ToString();
                AddPresentationEvent("reveal", item.Controller,
                    $"赫拉克勒斯·晋升展示手牌中的〈{shown.Name}〉并放回牌库顶部",
                    "S02-0501", "promotion-cost-resolution", shown);
                PublishLibraryReturn(item.Controller, item.Controller, "top", [shown], true);
                ContinueHeraclesPromotionTargetChoice(item);
                return true;
            }
            case "s2-heracles-promotion-kill":
            {
                var target = DeclaredEnemyTarget(item.Controller, chosen[0]);
                var maxCost = int.TryParse(item.Data.GetValueOrDefault("heracles-shown-cost"), out var parsed) ? parsed : -1;
                if (target is not null && L12StructuredCardRules.CurrentCostAtMost(target, maxCost))
                    KillTarget(item, target.InstanceId, "被赫拉克勒斯·晋升击杀");
                else RecordTargetSettlementFailure(item, chosen[0], "所选军团已离场或费用不再符合展示军团的费用上限");
                FinishStackItem(item);
                return true;
            }
            case "s2-perseus-promotion-lock":
            {
                if (chosen[0] != "skip")
                {
                    var target = DeclaredEnemyTarget(item.Controller, chosen[0]);
                    if (target is { Tapped: true }) LockUntilNextResetByEffect(item, target);
                }
                FinishStackItem(item);
                return true;
            }
            case "s2-gaotianyuan-ready-discard":
            {
                var discarded = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == chosen[0]);
                if (discarded is null)
                {
                    RecordTargetSettlementFailure(item, chosen[0], "所选手牌已离开手牌区，无法支付弃置费用");
                    FinishStackItem(item);
                    return true;
                }
                player.Hand.Remove(discarded);
                ResetCardForPrivateZone(discarded);
                player.Graveyard.Add(discarded);
                var targets = (item.Data.GetValueOrDefault("s2-gaotianyuan-ready-targets") ?? string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var currentTargets = targets.Where(id => FindOnField(player, id, out _, out _) is { } target
                        && IsFieldLegion(target) && L12StructuredCardRules.HasFaction(player, target, "gaotianyuan")
                        && CanReadyCardByEffect(target))
                    .ToArray();
                if (currentTargets.Length == 0)
                {
                    RecordTargetSettlementFailure(item, null, "支付弃牌费用后已无可因效果转为活跃的【高天原】军团");
                    FinishStackItem(item);
                    return true;
                }
                CreatePrompt(item.Controller, "target", "选择1张休整的【高天原】军团转为活跃", currentTargets, 1, 1,
                    "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string> { ["action"] = "s2-gaotianyuan-ready-target" },
                        new("井伊直虎",
                            "弃置手牌的费用已经支付。现在请选择原先声明且仍然合法的1张休整【高天原】军团转为活跃；若所选对象随后失效，已支付的费用不会返还，也不会改选其他目标。",
                            "请选择1张仍然合法的休整【高天原】军团。",
                            L12PromptWaitingAction.TargetSelection,
                            currentTargets.ToDictionary(targetId => targetId,
                                targetId => FindOnField(player, targetId, out _, out _) is { } target
                                    ? $"使〈{target.Name}〉转为活跃；若结算时对象失效，费用不返还。"
                                    : "使所选军团转为活跃；若结算时对象失效，费用不返还。",
                                StringComparer.OrdinalIgnoreCase),
                            PaymentStatus: "paid",
                            PaymentSummary: "已弃置1张手牌作为费用；目标失效时不返还。")));
                return true;
            }
            case "s2-heracles-draw-discard-choice":
                if (chosen[0] != "yes")
                {
                    FinishStackItem(item);
                    return true;
                }
                if (!Draw(player, 2))
                {
                    SetWinner(1 - item.Controller, "赫拉克勒斯登场效果抽牌时牌库为空");
                    FinishStackItem(item);
                    return true;
                }
                var discardChoices = player.Hand.ToArray();
                CreatePrompt(item.Controller, "hand-card", "赫拉克勒斯：抽取2张牌后弃置1张手牌",
                    discardChoices.Select(candidate => candidate.InstanceId), 1, 1,
                    "card-effect", item.StackItemId,
                    data: BuildS2HeraclesDiscardPromptData(discardChoices,
                        new Dictionary<string, string> { ["action"] = "s2-olympus-draw-discard" }));
                return true;
            case "s2-olympus-draw-discard":
                if (!MoveHandToGrave(player, chosen[0], causedByEffect: true))
                    RecordTargetSettlementFailure(item, chosen[0], "所选手牌已离开手牌区，无法执行抽牌后的弃置");
                FinishStackItem(item);
                return true;
            case "s2-helen-entry-discard":
                if (!MoveHandToGrave(State.Players[prompt.PlayerIndex], chosen[0], causedByEffect: true))
                    RecordTargetSettlementFailure(item, chosen[0], "所选对方手牌已离开手牌区，无法执行强制弃置");
                FinishStackItem(item);
                return true;
            case "s2-canute-trigger-deaths":
            {
                var triggers = chosen.Select(id => FindPromptCard(item.Controller, id))
                    .Where(candidate => candidate is not null && candidate.CardType == "legion"
                        && L12StructuredCardRules.HasFaction(player, candidate, "asgard") && HasDeathTrigger(candidate))
                    .Cast<L12CardInstance>()
                    .DistinctBy(candidate => candidate.Name, StringComparer.Ordinal)
                    .Take(2)
                    .Select(candidate => CreateTriggerCandidate(item.Controller, candidate, "death", "【阵亡时】效果"))
                    .ToArray();
                if (triggers.Length > 0)
                {
                    QueueTriggerCandidates(triggers);
                    AddEvent("effect", item.Controller, $"卡纽特大帝触发了{triggers.Length}张军团的阵亡时效果", FindSource(item) is { } source ? [source] : []);
                }
                FinishStackItem(item);
                return true;
            }
            case "s2-flip-morale":
            {
                var optional = item.Data.GetValueOrDefault("resolutionFlipMoraleOptional") == "true";
                if (chosen.Count == 0 || chosen[0] == "skip")
                {
                    item.Data["effectResultStatus"] = optional ? "declined" : "failed";
                    AddEvent(optional ? "effect-declined" : "effect-failed", item.Controller,
                        optional ? $"〈{item.SourceName}〉选择不发动翻转士气效果"
                            : $"〈{item.SourceName}〉未提交必须选择的士气对象",
                        FindSource(item) is { } skippedSource ? [skippedSource] : []);
                    FinishStackItem(item);
                    return true;
                }
                var onlyTapped = item.Data.GetValueOrDefault("resolutionFlipMoraleOnlyTapped") == "true";
                var morale = player.Morale.FirstOrDefault(card => card.InstanceId == chosen[0]
                    && CanFlipMoraleToGodPower(card, onlyTapped));
                if (morale is null || !L12S2ZoneOps.FlipMoraleFace(player, _catalog.MoraleIdentities,
                        morale.InstanceId, toGodPower: true))
                    RecordTargetSettlementFailure(item, chosen[0],
                        onlyTapped ? "所选休整士气已离开士气区、转为活跃或不再是士气面"
                            : "所选士气已离开士气区或不再是士气面");
                else
                    AddEvent("morale", item.Controller, "翻转1张士气",
                        FindSource(item) is { } source ? [source] : []);
                FinishStackItem(item);
                return true;
            }
            case "s2-rune-power-pick":
            {
                var ids = item.Data.GetValueOrDefault("rune-power-top", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var selected = chosen[0] == "skip" ? null : player.Library.FirstOrDefault(card => card.InstanceId == chosen[0]
                    && IsStillInInspectedLibrarySet(item, "rune-power-top", card)
                    && IsRunePowerSearchCandidate(player, card));
                if (selected is not null)
                {
                    player.Library.Remove(selected);
                    PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                        $"〈符文之力〉展示〈{selected.Name}〉并加入手牌",
                        "符文之力将【彼界】卡牌加入手牌", "S02-0620", "search-hit");
                }
                else if (chosen[0] != "skip")
                {
                    RecordTargetSettlementFailure(item, chosen[0], "所选彼界卡牌已离开牌库或不再符合检索条件");
                    FinishStackItem(item);
                    return true;
                }
                PromptRunePowerBottomOrder(item, ids);
                return true;
            }
            case "s2-rune-power-mode":
            {
                if (chosen[0] == "mode:none")
                {
                    FinishStackItem(item);
                    return true;
                }
                var paymentChoices = CompositeOrdinaryPaymentChoices(player).ToArray();
                if (paymentChoices.Length == 0)
                {
                    AddEvent("effect-cancelled", item.Controller,
                        "〈符文之力〉的可选牌库查看效果因没有可支付的士气而取消", FindSource(item) is { } source ? [source] : []);
                    FinishStackItem(item);
                    return true;
                }
                if (!NeedsManualOrdinaryResourcePayment(player, 1))
                {
                    if (TryConsumeMorale(player, 1)) BeginRunePowerSearch(item);
                    else FinishStackItem(item);
                    return true;
                }
                CreateResourcePaymentPrompt(item.Controller, 1, "card-effect", item.StackItemId,
                    new Dictionary<string, string>
                    {
                        ["action"] = "s2-rune-power-payment",
                        ["resourceKind"] = "ordinary-morale",
                    });
                return true;
            }
            case "s2-rune-power-payment":
                if (!TryConsumeSelectedResources(player, 1, chosen))
                {
                    AddEvent("effect-cancelled", item.Controller,
                        "〈符文之力〉的可选牌库查看效果因支付对象失效而取消", FindSource(item) is { } source ? [source] : []);
                    FinishStackItem(item);
                    return true;
                }
                BeginRunePowerSearch(item);
                return true;
            case "s2-rune-power-bottom-order":
                CompleteRunePowerBottomOrder(item, chosen);
                return true;
            case "s2-joan-master-guard":
                if (chosen.Count > 0 && chosen[0] != "skip")
                {
                    if (MoveHandToGrave(player, chosen[0], causedByEffect: false))
                        ProtectMasterUntilNextTurnStart(player, item.Controller);
                    else RecordTargetSettlementFailure(item, chosen[0], "所选手牌已离开手牌区，无法支付弃置费用");
                }
                FinishStackItem(item);
                return true;
            case "s2-gaotianyuan-ready-target":
            {
                var target = FindOnField(player, chosen[0], out _, out _);
                if (target is not null && IsFieldLegion(target)
                    && L12StructuredCardRules.HasFaction(player, target, "gaotianyuan"))
                    ReadyCardByEffect(item.Controller, item.SourceSnapshot ?? target, target,
                        $"{target.Name}因井伊直虎转为活跃", item);
                else RecordTargetSettlementFailure(item, chosen[0],
                    "所选休整【高天原】军团已离场、不再是军团或失去特征");
                FinishStackItem(item);
                return true;
            }
            case "s2-asgard-death-discard":
                if (!MoveHandToGrave(player, chosen[0], causedByEffect: true))
                    RecordTargetSettlementFailure(item, chosen[0], "所选手牌已离开手牌区，无法执行抽牌后的弃置");
                FinishStackItem(item);
                return true;
            case "s2-mistletoe-debuff":
                if (chosen[0] != "skip")
                {
                    var target = DeclaredEnemyTarget(item.Controller, chosen[0]);
                    if (target is not null) AddTimedModifier(target, -6000, 0, ExpiryAtNextOwnEnd(item.Controller), "槲寄生符咒");
                }
                FinishStackItem(item);
                return true;
            case "s2-round-table-search":
            {
                var selected = player.Library.FirstOrDefault(candidate => candidate.InstanceId == chosen[0]
                    && candidate.CardType == "legion" && candidate.HasTrait("圆桌骑士"));
                if (selected is not null)
                {
                    player.Library.Remove(selected);
                    PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                        $"圆桌领域展示〈{selected.Name}〉并加入手牌",
                        "圆桌领域将【圆桌骑士】军团加入手牌", "S02-0621", "search-hit");
                }
                else RecordTargetSettlementFailure(item, chosen[0], "所选圆桌骑士军团已离开牌库或不再符合检索条件");
                ShuffleLibrary(player, "圆桌领域检索结算");
                FinishStackItem(item);
                return true;
            }
            case "nezha-discard":
            case "nezha-allocate":
                ContinueRing(item, prompt, chosen.Single());
                return true;
            case "treasure-hunter":
            {
                if (chosen[0] != "skip")
                {
                    var selected = player.Library.FirstOrDefault(c => c.InstanceId == chosen[0] && c.CardType == "artifact");
                    if (selected is not null)
                    {
                        player.Library.Remove(selected);
                        PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                            $"宝藏猎人展示〈{selected.Name}〉并加入手牌", "宝藏猎人将圣物加入手牌", "EX02-0001", "search-hit");
                    }
                    else RecordTargetSettlementFailure(item, chosen[0], "所选圣物已失效");
                }
                ShuffleLibrary(player, "宝藏猎人检索结算");
                FinishStackItem(item);
                return true;
            }
            case "s2-magatama-search":
            {
                if (chosen[0] != "skip")
                {
                    var selected = player.Library.FirstOrDefault(candidate => candidate.InstanceId == chosen[0]
                        && L12StructuredCardRules.HasFaction(player, candidate, "gaotianyuan")
                        && candidate.CardType == "legion"
                        && candidate.Profession == "骑兵");
                    if (selected is not null)
                    {
                        player.Library.Remove(selected);
                        PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                            $"八尺琼勾玉展示〈{selected.Name}〉并加入手牌",
                            "八尺琼勾玉将【高天原】的【骑兵】军团加入手牌", "S02-0404", "search-hit");
                    }
                    else RecordTargetSettlementFailure(item, chosen[0], "所选高天原骑兵军团已离开牌库或不再符合检索条件");
                }
                ShuffleLibrary(player, "八尺琼勾玉检索结算");
                FinishStackItem(item);
                return true;
            }
            case "s2-glory-search":
            {
                var selected = player.Library.FirstOrDefault(card => card.InstanceId == chosen[0]
                    && L12StructuredCardRules.HasFaction(player, card, "olympus"));
                if (selected is not null)
                {
                    player.Library.Remove(selected);
                    PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                        $"〈荣耀之路〉展示〈{selected.Name}〉并加入手牌",
                        "荣耀之路将【奥林匹斯】卡牌加入手牌", "S02-0521", "search-hit");
                }
                else RecordTargetSettlementFailure(item, chosen[0], "所选奥林匹斯卡牌已离开牌库或不再符合检索条件");
                ShuffleLibrary(player, "荣耀之路检索结算");
                FinishStackItem(item);
                return true;
            }
            case "s2-richard-entry-attach":
            {
                var source = FindSource(item);
                if (source is not null)
                {
                    var attached = new List<L12CardInstance>();
                    foreach (var id in chosen.Where(id => id != "skip").Take(3))
                        if (TakeS2RichardSquire(player, id) is { } squire)
                        {
                            source.AttachedCards.Add(squire);
                            attached.Add(squire);
                        }
                    if (attached.Count > 0)
                        AddEvent("attach", item.Controller, $"〈狮心王理查一世〉下方叠放{attached.Count}张〈侍从骑士〉", [source, .. attached]);
                }
                FinishStackItem(item);
                return true;
            }
            case "s2-richard-defense-extra-discard":
            {
                item.Data["richardExtraResolved"] = "true";
                // The same attack may still offer ordinary defense after an effect block fails.
                var extra = LandlordExtraDiscards(item);
                if (extra > 0 && State.PendingDefense is { DefenseExtraDiscardSources: { } sourcesInPlay } defense)
                {
                    defense.DefenseExtraDiscardRequired -= extra;
                    sourcesInPlay.RemoveRange(sourcesInPlay.Count - extra, extra);
                    if (sourcesInPlay.Count == 0) defense.DefenseExtraDiscardSources = null;
                    item.Data.Remove("landlordExtraDiscards");
                }
                if (chosen is ["decline"])
                {
                    item.Data["invalid"] = "true";
                    var sources = prompt.Presentation?.Title ?? "〈狮心王理查一世〉";
                    AddPlayerCombatEvent("defense", prompt.PlayerIndex,
                        $"未支付{sources}要求的额外弃牌费用，本次抵挡/支援无效",
                        new(State.PendingDefense?.CombatId, "defense-invalid",
                            item.Data.GetValueOrDefault("action") == "support" ? "invalid-support" : "invalid-block",
                            "extra-cost-unpaid"));
                }
                else if (chosen.FirstOrDefault(id => !player.Hand.Any(card => card.InstanceId == id)) is { } departed)
                {
                    item.Data["invalid"] = "true";
                    RecordTargetSettlementFailure(item, departed,
                        "所选额外弃置手牌已离开手牌区，本次抵挡/支援无效");
                }
                else
                {
                    // ResolvePrompt 已校验数量、实例唯一性和合法选项。所有牌仍在手中才开始扣费。
                    var landlordOnly = State.PendingDefense?.RichardDefenseTaxActive == false;
                    foreach (var id in chosen) MoveHandToGrave(player, id, causedByEffect: landlordOnly);
                }
                ResolveAuthorityEvent(item);
                return true;
            }
            case "s2-imhotep-recover":
                if (chosen[0] != "skip") MoveGraveToHand(player, chosen[0], item);
                FinishStackItem(item);
                return true;
            default:
                return TryContinueS2RemainingEffect(item, prompt, chosen);
        }
    }


    private void RevealS2LiMuTop(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        if (player.Library.Count == 0)
        {
            FinishStackItem(item);
            return;
        }
        var top = player.Library[0];
        item.Data["s2-limu-top"] = top.InstanceId;
        AddPresentationEvent("reveal", item.Controller, "李牧登场时，展示牌库顶的1张牌。",
            "S02-0102", "top-card", top);
        if (top.CardType != "tactic" || IsCounterTactic(top.CardId) || !L12StructuredCardRules.CurrentCostAtMost(top, 4))
        {
            MoveS2LiMuRevealedToBottom(item);
            FinishStackItem(item);
            return;
        }
        var data = new Dictionary<string, string>
        {
            ["action"] = "s2-limu-tactic", ["previewCardId"] = top.InstanceId,
            ["previewPresentation"] = "handled-card",
            ["play"] = "无需消耗费用打出", ["bottom"] = "不打出，返回牌库底部",
        };
        AddPromptCardData(data, top);
        CreatePrompt(item.Controller, "option", $"李牧展示了费用不高于4的主动战术〈{top.Name}〉",
            ["play", "bottom"], 1, 1, "card-effect", item.StackItemId, data: data);
    }

    private L12CardInstance? FindS2LiMuRevealedCard(L12StackItem item)
    {
        var id = item.Data.GetValueOrDefault("s2-limu-top");
        return string.IsNullOrWhiteSpace(id)
            ? null
            : State.Players[item.Controller].Library.FirstOrDefault(card => card.InstanceId == id);
    }

    private void MoveS2LiMuRevealedToBottom(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var card = FindS2LiMuRevealedCard(item);
        if (card is null) return;
        player.Library.Remove(card);
        player.Library.Add(card);
        AddEvent("library", item.Controller, $"李牧将〈{card.Name}〉返回牌库底部", card);
        AttachLastLibraryReturnFact(item.Controller, "bottom", 1, true);
    }

    private void PlayS2LiMuRevealedTactic(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var card = FindS2LiMuRevealedCard(item);
        if (card is null || card.CardType != "tactic" || IsCounterTactic(card.CardId) || !L12StructuredCardRules.CurrentCostAtMost(card, 4))
        {
            FinishStackItem(item);
            return;
        }
        _ = BeginEffectGeneratedFreePlay(item.Controller, card, item, "library", "〈李牧〉");
    }

    private void BeginS2FortuneSearch(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var top = player.Library.Take(5).ToArray();
        item.Data["s2-fortune-cards"] = string.Join('|', top.Select(card => card.InstanceId));
        if (State.LibraryReturnFactsProtocolEnabled)
            item.Data["library-return-identities-public"] = "true";
        if (top.Length > 0)
            AddPresentationEvent("reveal", item.Controller,
                "〈武运在天 铠甲在前〉展示牌库顶部5张牌", "S02-0405", "top-five", top);
        var artifacts = top.Where(card => card.CardType == "artifact").ToArray();
        if (artifacts.Length == 0)
        {
            PromptS2FortuneUesugi(item);
            return;
        }

        CreateS2FortuneCardPrompt(item, "s2-fortune-artifact", "〈武运在天 铠甲在前〉：选择其中1张【圣物】加入手牌", artifacts);
    }

    private List<L12CardInstance> S2FortuneCardsStillInLibrary(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        return item.Data.GetValueOrDefault("s2-fortune-cards", string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => player.Library.FirstOrDefault(card => card.InstanceId == id))
            .Where(card => card is not null)
            .Cast<L12CardInstance>()
            .ToList();
    }

    private void CreateS2FortuneCardPrompt(L12StackItem item, string action, string text,
        IReadOnlyCollection<L12CardInstance> choices)
    {
        var displayed = S2FortuneCardsStillInLibrary(item);
        var data = new Dictionary<string, string>
        {
            ["action"] = action,
            ["layout"] = "single-row",
            ["displayCardIds"] = string.Join('|', displayed.Select(card => card.InstanceId)),
        };
        foreach (var card in displayed) AddPromptCardData(data, card);
        AddUnavailableCardChoiceReasons(data, displayed.Select(card => card.InstanceId),
            choices.Select(card => card.InstanceId), action == "s2-fortune-artifact"
                ? "只能选择【圣物】卡牌" : "只能选择〈上杉谦信〉");
        CreatePrompt(item.Controller, "card", text, choices.Select(card => card.InstanceId), 1, 1,
            "card-effect", item.StackItemId, data: data);
    }

    private void CompleteS2FortunePick(L12StackItem item, string choice, string stage)
    {
        var player = State.Players[item.Controller];
        var selected = player.Library.FirstOrDefault(card => card.InstanceId == choice);
        var valid = selected is not null && (stage == "artifact"
            ? selected.CardType == "artifact"
            : selected.CardId == "S01-0403");
        if (valid)
        {
            player.Library.Remove(selected!);
            PubliclyRevealThenAddCardToHandByEffect(player, selected!, "library",
                $"〈武运在天 铠甲在前〉确认将〈{selected!.Name}〉加入手牌",
                $"〈武运在天 铠甲在前〉将〈{selected.Name}〉加入手牌", "S02-0405",
                stage == "artifact" ? "artifact-picked" : "uesugi-picked");
        }

        if (stage == "artifact") PromptS2FortuneUesugi(item);
        else PromptS2FortuneBottomOrder(item);
    }

    private void PromptS2FortuneUesugi(L12StackItem item)
    {
        var uesugi = S2FortuneCardsStillInLibrary(item)
            .Where(card => card.CardId == "S01-0403")
            .ToArray();
        if (uesugi.Length == 0)
        {
            PromptS2FortuneBottomOrder(item);
            return;
        }

        CreateS2FortuneCardPrompt(item, "s2-fortune-uesugi", "〈武运在天 铠甲在前〉：选择其中1张〈上杉谦信〉加入手牌", uesugi);
    }

    private void PromptS2FortuneBottomOrder(L12StackItem item)
    {
        var remaining = S2FortuneCardsStillInLibrary(item);
        if (remaining.Count <= 1)
        {
            CompleteS2FortuneBottomOrder(item, remaining.Select(card => card.InstanceId).ToList());
            return;
        }

        CreateLibraryPlacementPrompt(item, remaining.Select(card => card.InstanceId), "s2-fortune-bottom-order", "all-bottom",
            "调整其余卡牌的顺序，然后全部放回牌库底部。");
    }

    private void CompleteS2FortuneBottomOrder(L12StackItem item, List<string> order)
    {
        var player = State.Players[item.Controller];
        var remainingIds = S2FortuneCardsStillInLibrary(item).Select(card => card.InstanceId).ToHashSet(StringComparer.Ordinal);
        if (order.Count != remainingIds.Count || order.Any(id => !remainingIds.Contains(id)) || order.Distinct().Count() != order.Count)
        {
            FinishStackItem(item);
            return;
        }

        var returned = new List<L12CardInstance>();
        foreach (var id in order)
        {
            var card = player.Library.First(candidate => candidate.InstanceId == id);
            player.Library.Remove(card);
            player.Library.Add(card);
            returned.Add(card);
        }
        PublishLibraryPlacementReturn(item, returned);
        FinishStackItem(item);
    }

    private void BeginRunePowerSearch(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var top = player.Library.Take(3).ToArray();
        item.Data["rune-power-top"] = string.Join('|', top.Select(card => card.InstanceId));
        if (top.Length == 0) { FinishStackItem(item); return; }
        var choices = top.Where(card => IsRunePowerSearchCandidate(player, card))
            .Select(card => card.InstanceId).Append("skip").ToArray();
        var data = new Dictionary<string, string>
        {
            ["action"] = "s2-rune-power-pick", ["choiceMode"] = "optional-add",
            ["displayCardIds"] = string.Join('|', top.Select(card => card.InstanceId)),
            ["layout"] = "single-row", ["skip"] = "不将卡牌加入手牌",
        };
        foreach (var card in top) AddPromptCardData(data, card);
        AddUnavailableCardChoiceReasons(data, top.Select(card => card.InstanceId), choices,
            "只能选择【彼界】卡牌，且不能选择〈符文之力〉本身");
        CreatePrompt(item.Controller, "optional-card", "符文之力：选择1张〈符文之力〉以外的【彼界】卡牌展示并加入手牌",
            choices, 1, 1, "card-effect", item.StackItemId, data: data);
    }

    private void PromptRunePowerBottomOrder(L12StackItem item, IEnumerable<string> originalIds)
    {
        var player = State.Players[item.Controller];
        var remaining = originalIds.Select(id => player.Library.FirstOrDefault(card => card.InstanceId == id))
            .Where(card => card is not null).Cast<L12CardInstance>().ToArray();
        if (remaining.Length <= 1)
        {
            CompleteRunePowerBottomOrder(item, remaining.Select(card => card.InstanceId).ToList());
            return;
        }
        CreateLibraryPlacementPrompt(item, remaining.Select(card => card.InstanceId), "s2-rune-power-bottom-order", "all-bottom",
            "调整其余卡牌的顺序，然后全部放回牌库底部。");
    }

    private void CompleteRunePowerBottomOrder(L12StackItem item, IReadOnlyCollection<string> order)
    {
        var player = State.Players[item.Controller];
        var remainingIds = item.Data.GetValueOrDefault("rune-power-top", string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Where(id => player.Library.Any(card => card.InstanceId == id)).ToHashSet(StringComparer.Ordinal);
        if (order.Count != remainingIds.Count || order.Any(id => !remainingIds.Contains(id))
            || order.Distinct(StringComparer.Ordinal).Count() != order.Count)
        {
            FinishStackItem(item);
            return;
        }
        var returned = new List<L12CardInstance>();
        foreach (var id in order)
        {
            var card = player.Library.First(candidate => candidate.InstanceId == id);
            player.Library.Remove(card);
            player.Library.Add(card);
            returned.Add(card);
        }
        PublishLibraryPlacementReturn(item, returned);
        FinishStackItem(item);
    }

    private bool PromptS2FlipMorale(L12StackItem item, L12CardInstance source, bool optional = false, bool onlyTapped = false)
    {
        var player = State.Players[item.Controller];
        var choices = player.Morale.Where(card => CanFlipMoraleToGodPower(card, onlyTapped))
            .Select(card => card.InstanceId).ToList();
        if (choices.Count == 0)
        {
            var hadCommittedCandidate = item.Data.GetValueOrDefault("resolutionTimeMoraleCandidateCommitted") == "true";
            RecordTargetSettlementFailure(item,
                hadCommittedCandidate ? "resolution-time-morale-selection" : null,
                hadCommittedCandidate
                    ? "发动时存在的士气候选在响应逆结算后均已不再符合条件"
                    : "结算时没有合法士气对象");
            FinishStackItem(item);
            return true;
        }
        item.Data["resolutionFlipMoraleOptional"] = optional ? "true" : "false";
        item.Data["resolutionFlipMoraleOnlyTapped"] = onlyTapped ? "true" : "false";
        if (optional) choices.Add("skip");
        CreatePrompt(item.Controller, "target-morale", $"{source.Name}：选择1张士气翻转", choices, optional ? 0 : 1, 1,
            "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "s2-flip-morale" });
        return true;
    }

    private bool ResolveDeclaredS2FlipMorale(L12StackItem item, L12CardInstance source,
        string targetId, bool onlyTapped)
    {
        var player = State.Players[item.Controller];
        var morale = player.Morale.FirstOrDefault(card => card.InstanceId == targetId
            && CanFlipMoraleToGodPower(card, onlyTapped));
        if (morale is null || !L12S2ZoneOps.FlipMoraleFace(player, _catalog.MoraleIdentities,
                morale.InstanceId, toGodPower: true))
            RecordTargetSettlementFailure(item, targetId,
                onlyTapped
                    ? $"{DeclaredPublicTargetLabel(item, targetId)}已离开士气区、转为活跃或不再是士气面"
                    : $"{DeclaredPublicTargetLabel(item, targetId)}已离开士气区或不再是士气面");
        else
            AddEvent("morale", item.Controller, "翻转1张士气", [source]);
        FinishStackItem(item);
        return true;
    }


    private bool PromptS2RichardEntryAttach(L12StackItem item, L12CardInstance source)
    {
        var player = State.Players[item.Controller];
        var candidates = PublicLegions(player).Where(card => card.InstanceId != source.InstanceId && card.CardId == "S02-0609")
            .Concat(player.Hand.Where(card => card.CardId == "S02-0609"))
            .Concat(player.Library.Where(card => card.CardId == "S02-0609"))
            .Concat(player.Graveyard.Where(card => card.CardId == "S02-0609"))
            .ToArray();
        if (candidates.Length == 0) { FinishStackItem(item); return true; }
        var choices = candidates.Select(card => card.InstanceId).Append("skip").ToArray();
        var data = new Dictionary<string, string>
        {
            ["action"] = "s2-richard-entry-attach", ["choiceMode"] = "multi-card", ["skip"] = "不叠放",
            ["layout"] = "single-row", ["displayCardIds"] = string.Join('|', candidates.Select(card => card.InstanceId)),
        };
        foreach (var card in candidates)
        {
            AddPromptCardData(data, card);
            data[$"{card.InstanceId}:zone"] = FindOnField(player, card.InstanceId, out _, out _) is not null ? "战场"
                : player.Hand.Contains(card) ? "手牌" : player.Library.Contains(card) ? "牌库" : "墓地";
        }
        CreatePrompt(item.Controller, "optional-cards", "狮心王理查一世：选择最多3张〈侍从骑士〉叠放至此军团下方",
            choices, 1, Math.Min(3, candidates.Length), "card-effect", item.StackItemId, data: data);
        return true;
    }

    private L12CardInstance? TakeS2RichardSquire(L12PlayerState player, string instanceId)
    {
        var squire = FindOnField(player, instanceId, out var row, out var slot);
        if (squire?.CardId == "S02-0609")
        {
            player.Field[row][slot] = null;
            return squire;
        }
        squire = player.Hand.FirstOrDefault(card => card.InstanceId == instanceId && card.CardId == "S02-0609");
        if (squire is not null) { player.Hand.Remove(squire); ResetCardForFieldEntry(squire); return squire; }
        squire = player.Library.FirstOrDefault(card => card.InstanceId == instanceId && card.CardId == "S02-0609");
        if (squire is not null) { player.Library.Remove(squire); ResetCardForFieldEntry(squire); return squire; }
        squire = player.Graveyard.FirstOrDefault(card => card.InstanceId == instanceId && card.CardId == "S02-0609");
        if (squire is not null) { player.Graveyard.Remove(squire); ResetCardForFieldEntry(squire); }
        return squire;
    }

    private void PromptS2GlorySearch(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var choices = player.Library.Where(card => L12StructuredCardRules.HasFaction(player, card, "olympus"))
            .Select(card => card.InstanceId).ToArray();
        if (choices.Length == 0)
        {
            AddEvent("reveal", item.Controller, "〈荣耀之路〉查看牌库但未找到【奥林匹斯】卡牌");
            ShuffleLibrary(player, "荣耀之路检索未命中");
            FinishStackItem(item);
            return;
        }
        CreatePrompt(item.Controller, "search", "荣耀之路：查看牌库并选择1张【奥林匹斯】卡牌展示加入手牌", choices, 1, 1,
            "card-effect", item.StackItemId, data: new Dictionary<string, string>
            {
                ["action"] = "s2-glory-search", ["layout"] = "single-row", ["previewMode"] = "library-search",
                ["displayCardIds"] = string.Join('|', choices),
            });
    }

    private void ContinueHeraclesPromotionTargetChoice(L12StackItem item)
    {
        var maxCost = int.TryParse(item.Data.GetValueOrDefault("heracles-shown-cost"), out var parsed) ? parsed : -1;
        var opponent = State.Players[1 - item.Controller];
        var targetChoices = opponent.Field.SelectMany(row => row)
            .Where(target => target is not null && IsFieldLegion(target) && !target.Hidden && L12StructuredCardRules.CurrentCostAtMost(target, maxCost))
            .Cast<L12CardInstance>()
            .ToArray();
        if (targetChoices.Length == 0)
        {
            FinishStackItem(item);
            return;
        }
        var targets = targetChoices.Select(target => target.InstanceId).ToArray();
        CreatePrompt(item.Controller, "target", $"选择对方1张费用不高于{maxCost}的军团并击杀", targets, 1, 1,
            "card-effect", item.StackItemId,
            data: WithPromptNarrative(
                new Dictionary<string, string> { ["action"] = "s2-heracles-promotion-kill" },
                new("赫拉克勒斯·晋升",
                    $"展示军团并放回牌库顶部的费用已经支付。现在可击杀对方1张当前费用不高于{maxCost}的军团；若所选目标随后离场或费用升高，已支付的费用不会返还，也不会改选其他目标。",
                    $"请选择1张当前费用不高于{maxCost}的对方军团。",
                    L12PromptWaitingAction.TargetSelection,
                    targetChoices.ToDictionary(target => target.InstanceId,
                        target => $"击杀〈{target.Name}〉；若结算时目标不再合法，费用不返还且不改选。",
                        StringComparer.OrdinalIgnoreCase),
                    PaymentStatus: "paid",
                    PaymentSummary: "已展示军团并将其放回牌库顶部作为费用；目标失效时不返还。")));
    }

    private static Dictionary<string, string> BuildS2TakedaSearchPromptData(
        L12PlayerState player, IEnumerable<string> choices, Dictionary<string, string> data)
    {
        var ids = choices.ToArray();
        var consequences = ids.ToDictionary(id => id,
            id => id == "skip"
                ? "不将牌加入手牌；仍会重洗牌库，并继续结算〈真田幸村〉登场与士气转为活跃的后续部分。"
                : player.Library.FirstOrDefault(card => card.InstanceId == id) is { } card
                    ? $"公开〈{card.Name}〉并将其加入手牌；随后重洗牌库，并继续结算后续部分。"
                    : "公开所选军团并将其加入手牌；随后重洗牌库，并继续结算后续部分。",
            StringComparer.OrdinalIgnoreCase);
        return WithPromptNarrative(
            data,
            new("武田信玄",
                "〈武田信玄〉的登场时效果正在结算。你可以查看我方牌库，选择1张兵力不高于5000的【高天原】军团，公开并加入手牌。无论是否选择，随后都会重洗牌库，并继续结算〈真田幸村〉登场与士气转为活跃的后续部分；若所选卡牌在结算时不再符合条件，本步骤失败，但仍会洗牌并继续后续部分，不会改选其他卡牌。",
                "请选择1张符合条件的军团，或选择“不加入手牌”；这一步不会跳过后续部分。",
                L12PromptWaitingAction.CardSelection,
                consequences));
    }

    private static Dictionary<string, string> BuildS2RingSearchPromptData(
        IEnumerable<L12CardInstance> candidates, Dictionary<string, string> data)
    {
        var cards = candidates.ToArray();
        return WithPromptNarrative(
            data,
            new("万物统御之戒",
                "弃置手牌的费用已经支付。现在必须从牌库选择1张【通用】卡牌，公开并加入手牌，随后洗牌；若所选卡牌在结算时离开牌库或不再符合条件，本次检索失败，不会改选其他卡牌，但仍会洗牌，已支付的费用不会返还。",
                "请选择1张【通用】卡牌；本步骤不能取消。",
                L12PromptWaitingAction.CardSelection,
                cards.ToDictionary(card => card.InstanceId,
                    card => $"展示并公开〈{card.Name}〉，将其加入手牌，然后洗牌；若结算时失效，则不改选且费用不返还。",
                    StringComparer.OrdinalIgnoreCase),
                PaymentStatus: "paid",
                PaymentSummary: "已弃置1张手牌作为费用；检索失效时不返还。"));
    }

    private static Dictionary<string, string> BuildS2HeraclesDiscardPromptData(
        IEnumerable<L12CardInstance> candidates, Dictionary<string, string> data)
    {
        var cards = candidates.ToArray();
        return WithPromptNarrative(
            data,
            new("赫拉克勒斯",
                "〈赫拉克勒斯〉已经抽取2张牌。现在必须弃置1张手牌，以完成本次登场时效果；这次弃牌是效果结算，不是支付费用。",
                "请选择1张手牌弃置；本步骤不能拒绝或跳过。",
                L12PromptWaitingAction.CardSelection,
                cards.ToDictionary(card => card.InstanceId,
                    card => $"弃置〈{card.Name}〉，并完成〈赫拉克勒斯〉的登场时效果。",
                    StringComparer.OrdinalIgnoreCase)));
    }

    private static Dictionary<string, string> BuildS2RobinSummonSquirePromptData(
        L12PlayerState player, L12StackItem item, IEnumerable<L12CardInstance> candidates,
        Dictionary<string, string> data)
    {
        var cards = candidates.ToArray();
        var declaredSlot = PublicTriggerDeclared(item, "entrySlot");
        var hasDeclaredSlot = !string.IsNullOrWhiteSpace(declaredSlot);
        string ZoneOf(L12CardInstance card)
            => player.Hand.Contains(card) ? "手牌"
                : player.Library.Contains(card) ? "牌库"
                : player.Graveyard.Contains(card) ? "墓地" : "原区域";
        var consequences = cards.ToDictionary(card => card.InstanceId,
            card => hasDeclaredSlot
                ? $"选择{ZoneOf(card)}中的〈{card.Name}〉，并尝试使其在已声明位置活跃登场；若结算时卡牌或位置失效，则不改选。"
                : $"选择{ZoneOf(card)}中的〈{card.Name}〉，并尝试使其在合法空位活跃登场；若结算时卡牌或空位失效，则不改选。",
            StringComparer.OrdinalIgnoreCase);
        consequences["skip"] = "不发动本次登场时效果，不移动任何〈侍从骑士〉。";
        return WithPromptNarrative(
            data,
            new("罗宾汉",
                hasDeclaredSlot
                    ? "〈罗宾汉〉的登场时效果正在结算。你可以从手牌、牌库或墓地选择1张〈侍从骑士〉，使其在已声明的合法位置活跃登场；若所选卡牌或位置在结算时失效，本次效果不生效，也不会改选。"
                    : "〈罗宾汉〉的登场时效果正在结算。你可以从手牌、牌库或墓地选择1张〈侍从骑士〉，使其在合法空位活跃登场；若所选卡牌或空位在结算时失效，本次效果不生效，也不会改选。",
                "请选择1张〈侍从骑士〉，或选择“不发动”。",
                L12PromptWaitingAction.CardSelection,
                consequences));
    }

    private static Dictionary<string, string> BuildS2MagatamaSearchPromptData(
        IEnumerable<L12CardInstance> candidates, Dictionary<string, string> data)
    {
        var cards = candidates.ToArray();
        var consequences = cards.ToDictionary(card => card.InstanceId,
            card => $"公开〈{card.Name}〉并加入手牌，然后洗牌；若结算时失效，则不改选。",
            StringComparer.OrdinalIgnoreCase);
        consequences["skip"] = "不将卡牌加入手牌，但仍会洗牌。";
        return WithPromptNarrative(
            data,
            new("八尺琼勾玉",
                "〈八尺琼勾玉〉的登场时效果正在结算。你可以查看牌库，选择1张具有【高天原】阵营的【骑兵】军团，公开并加入手牌。无论选择、不加入手牌，或所选卡牌在结算时失效，随后都会洗牌；失效时不会改选其他卡牌。",
                "请选择1张符合条件的军团，或选择“不加入手牌”。",
                L12PromptWaitingAction.CardSelection,
                consequences));
    }

    private void ApplyS2Shock(L12StackItem item, L12CardInstance source)
    {
        var pending = State.PendingDefense;
        if (pending?.Target.Type != "legion") return;
        var defender = State.Players[1 - item.Controller];
        var target = FindOnField(defender, pending.Target.InstanceId, out var row, out var slot);
        if (target is null) return;
        var adjacent = new[] { slot - 1, slot + 1 }
            .Where(candidate => candidate is >= 0 and < 3)
            .Select(candidate => defender.Field[row][candidate])
            .Where(candidate => candidate is not null && IsFieldLegion(candidate) && !candidate.Hidden)
            .Cast<L12CardInstance>()
            .ToArray();
        var shockDamage = 2000 + (source.ShockDamageBonusUntilTurn == State.TurnSerial
            ? source.ShockDamageBonus : 0);
        foreach (var candidate in adjacent)
            AddTimedModifier(candidate, -shockDamage, 0, ExpiryAtNextOwnEnd(item.Controller), $"{source.Name}的震击");
        RecordPotentialStateBasedSourceKills(item, source, adjacent);
        if (adjacent.Length > 0)
            AddEvent("effect", item.Controller, $"{source.Name}的震击使进攻目标左右相邻军团本回合兵力-{shockDamage}", [source, .. adjacent]);
    }

    private void BeginS2OkitaAttack(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var top = player.Library.FirstOrDefault();
        if (top is null)
        {
            FinishStackItem(item);
            return;
        }

        item.Data["s2-okita-top"] = top.InstanceId;
        AddPresentationEvent("reveal", item.Controller,
            $"冲田总司展示牌库顶部的〈{top.Name}〉", "S02-0403", "top-card", top);
        // 卡面：「若其为费用不高于3的【高天原】卡牌，可无需消耗费用将其打出」——
        // 不排除反击战术。反击战术的「打出」即免费盖放（位置由玩家选择）。
        var eligible = L12StructuredCardRules.HasFaction(player, top, "gaotianyuan")
            && L12StructuredCardRules.CurrentCostAtMost(top, 3);
        if (!eligible
            || top.CardType == "legion" && !EffectGeneratedFreePlaySlots(player).Any()
            || IsCounterTactic(top.CardId) && !AvailableCounterSlots(player).Any())
        {
            AddS2OkitaRevealedCardToHand(item);
            return;
        }

        var data = new Dictionary<string, string>
        {
            ["action"] = "s2-okita-top",
            ["previewCardId"] = top.InstanceId,
            ["previewPresentation"] = "handled-card",
            ["play"] = "无需消耗费用将其打出",
            ["hand"] = "不打出，将其加入手牌",
        };
        AddPromptCardData(data, top);
        CreatePrompt(item.Controller, "option", $"冲田总司展示了费用不高于3的【高天原】卡牌〈{top.Name}〉",
            ["play", "hand"], 1, 1, "card-effect", item.StackItemId, data: data);
    }

    private L12CardInstance? FindS2OkitaRevealedCard(L12StackItem item)
    {
        var id = item.Data.GetValueOrDefault("s2-okita-top");
        return string.IsNullOrWhiteSpace(id)
            ? null
            : State.Players[item.Controller].Library.FirstOrDefault(card => card.InstanceId == id);
    }

    private void AddS2OkitaRevealedCardToHand(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var card = FindS2OkitaRevealedCard(item);
        if (card is not null)
        {
            player.Library.Remove(card);
            AddPreviouslyRevealedCardToHandByEffect(player, card, "library",
                $"冲田总司将〈{card.Name}〉加入手牌");
        }
        FinishStackItem(item);
    }

    private void PlayS2OkitaRevealedCard(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var card = FindS2OkitaRevealedCard(item);
        if (card is null || !L12StructuredCardRules.HasFaction(player, card, "gaotianyuan")
            || !L12StructuredCardRules.CurrentCostAtMost(card, 3))
        {
            FinishStackItem(item);
            return;
        }

        _ = BeginEffectGeneratedFreePlay(item.Controller, card, item, "library", "〈冲田总司〉");
    }

    private void BeginYingzhengEnterActivation(int playerIndex, L12CardInstance source)
    {
        var player = State.Players[playerIndex];
        var choices = YingzhengEnterCostCandidates(player)
            .Select(candidate => candidate.InstanceId).ToArray();
        if (choices.Length == 0)
        {
            QueueOrPushTriggeredEffect(playerIndex, source, "enter", "【登场时】效果",
                data: new Dictionary<string, string> { ["entryCostUnavailable"] = "true" });
            return;
        }

        var data = new Dictionary<string, string>
        {
            ["sourceInstanceId"] = source.InstanceId,
            ["choiceMode"] = "instant",
        };
        foreach (var card in player.Hand.Where(candidate => choices.Contains(candidate.InstanceId)))
            AddPromptCardData(data, card);
        CreatePrompt(playerIndex, "hand-card", "始皇帝 嬴政：请先弃置手牌中1张费用为8的军团作为登场时效果费用",
            choices, 1, 1, "s2-yingzheng-enter-cost", isPrivate: true, data: data);
    }

    private CommandResult ResolveYingzhengEnterCost(L12Prompt prompt, string selectedId)
    {
        var player = State.Players[prompt.PlayerIndex];
        var sourceId = prompt.Data.GetValueOrDefault("sourceInstanceId");
        var source = FindOnField(player, sourceId, out _, out _);
        if (source is null || !L12StructuredCardRules.RequiresPreStackEnterCost(source))
        {
            AddEvent("effect-cancelled", prompt.PlayerIndex,
                "始皇帝 嬴政已不在战场，登场时效果停止且支付流程关闭");
            return CommandResult.Ok();
        }
        var discard = player.Hand.FirstOrDefault(card => card.InstanceId == selectedId
            && IsYingzhengEnterCostCandidate(card));
        if (discard is null)
        {
            if (YingzhengEnterCostCandidates(player).Length > 0)
                return CommandResult.Reject("所选费用为8的军团已失效，请重新选择");
            QueueOrPushTriggeredEffect(prompt.PlayerIndex, source, "enter", "【登场时】效果",
                data: new Dictionary<string, string> { ["entryCostUnavailable"] = "true" });
            return CommandResult.Ok();
        }

        player.Hand.Remove(discard);
        ResetCardForPrivateZone(discard);
        player.Graveyard.Add(discard);
        AddEvent("cost", prompt.PlayerIndex, $"始皇帝 嬴政弃置〈{discard.Name}〉作为登场时效果费用", discard);
        var data = CompositeFirstSegmentData("trigger:S02-0101:enter",
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase));
        data["entryCostPaid"] = "true";
        RecordPaidCostPresentation(data, $"弃置手牌中的〈{discard.Name}〉（当前费用8）");
        QueueOrPushTriggeredEffect(prompt.PlayerIndex, source, "enter", "【登场时】效果", data: data);
        return CommandResult.Ok();
    }

    private static bool IsYingzhengEnterCostCandidate(L12CardInstance card)
        => card.CardType == "legion" && L12StructuredCardRules.CurrentCostEquals(card, 8);

    private static L12CardInstance[] YingzhengEnterCostCandidates(L12PlayerState player)
        => player.Hand.Where(IsYingzhengEnterCostCandidate).ToArray();

    private bool ResolveYingzhengKillSegment(L12StackItem item)
    {
        var initialTargets = State.Players
            .SelectMany(owner => owner.Field.SelectMany(row => row))
            .Where(target => target is not null && target.InstanceId != item.SourceInstanceId
                && IsFieldLegion(target))
            .Cast<L12CardInstance>()
            .Select(target => target.InstanceId)
            .ToArray();
        if (!ResolveSequentialEffectKills(item, initialTargets, "被始皇帝 嬴政击杀"))
        {
            OverrideEffectKillContinuation(item, "yingzheng-mass-kill");
            return false;
        }

        if (item.Data.GetValueOrDefault("yingzhengMassKillCompleted") != "true")
        {
            item.Data["yingzhengMassKillCompleted"] = "true";
            AddEvent("effect", item.Controller, "始皇帝 嬴政击杀除此军团以外的所有军团",
                FindSource(item) is { } source ? [source] : []);
        }
        return true;
    }

    private void ResolveYingzhengReturnSegment(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var returned = player.Morale.Count;
        ReturnMorale(player, returned);
        player.FactionMoraleAdditionForbiddenUntilTurn = Math.Max(player.FactionMoraleAdditionForbiddenUntilTurn, State.TurnSerial);
        AddEvent("effect", item.Controller, $"始皇帝 嬴政返还{returned}张士气，并限制本回合非阵营效果追加士气",
            FindSource(item) is { } source ? [source] : []);
    }
}
