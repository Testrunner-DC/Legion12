namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private void BeginDisasterTrigger(string triggerSource, bool atTurnStart = false)
    {
        triggerSource = triggerSource == DisasterTriggerSourceTurnPhase
            ? DisasterTriggerSourceTurnPhase
            : triggerSource == DisasterTriggerSourceGm ? DisasterTriggerSourceGm : DisasterTriggerSourceCardEffect;
        if (!DisastersEnabled) { SetDisasterValue(0); return; }
        if (State.ActiveDisaster is { } lockedDisaster
            && L12ActiveDisasterRules.DisasterValueLocked(lockedDisaster.CardId) && State.DisasterDeck.Count == 0)
        {
            State.DisasterValue = 0;
            AddEvent("disaster", State.ActivePlayer, "最终天灾〈湮灭〉持续生效，天灾值保持为 0", lockedDisaster);
            return;
        }
        if (State.DisasterDeck.Count == 0)
        {
            State.DisasterValue = 0;
            return;
        }
        if (State.ActiveDisaster is not null)
        {
            if (L12StructuredCardSemantics.IsHeavenEarthChange(State.ActiveDisaster.CardId))
                SetLibrariesReversedByDisaster(false);
            State.RemovedDisasters.Add(State.ActiveDisaster);
            AddEvent("disaster-removed", null, $"旧天灾〈{State.ActiveDisaster.Name}〉移出游戏", State.ActiveDisaster);
        }
        var disaster = State.DisasterDeck[0];
        State.DisasterDeck.RemoveAt(0);
        State.ActiveDisaster = disaster;
        State.DisasterValue = 0;
        // 天灾触发不可响应，可能在同一条命令内立即结算，不能等命令末尾或快照再刷新。
        // 先移除旧天灾的持续层，再让新天灾读取当前兵力；已结算的本回合效果不在此清除。
        RecalculateContinuousTroops();
        AddEvent("disaster", State.ActivePlayer, $"翻开天灾〈{disaster.Name}〉", disaster);
        var triggerSourceText = triggerSource == DisasterTriggerSourceTurnPhase
            ? "因回合阶段天灾值增长开场触发"
            : triggerSource == DisasterTriggerSourceGm ? "由 GM 调试主动触发"
            : "因军团登场或卡牌效果主动触发";
        var triggerEffectText = triggerSource == DisasterTriggerSourceTurnPhase
            ? "天灾开场触发效果"
            : "天灾主动触发效果";
        AddEvent("disaster-trigger-source", State.ActivePlayer,
            $"〈{disaster.Name}〉{triggerSourceText}", disaster);
        if (atTurnStart) ResolveTurnStartDisasterEffectIfNeeded();
        if (L12StructuredCardRules.HasTriggeredDisasterEffect(disaster.CardId))
            PublishEffectPresentation("effect-trigger", null, disaster, "disaster", triggerEffectText);
        else
            AddEvent("disaster-reveal", null, $"天灾〈{disaster.Name}〉公开", disaster);
        PushEffect(State.ActivePlayer, disaster, "disaster", triggerEffectText,
            data: new Dictionary<string, string>
            {
                ["opening"] = triggerSource == DisasterTriggerSourceTurnPhase ? "true" : "false",
                ["triggerSource"] = triggerSource,
            });
    }

    private void ResolveTurnStartDisasterEffectIfNeeded()
    {
        if (!DisastersEnabled || State.ActiveDisaster is not { } disaster
            || !L12ActiveDisasterRules.DisasterValueLocked(disaster.CardId)) return;
        if (State.LastTurnStartDisasterEffectTurn == State.TurnSerial
            && State.LastTurnStartDisasterEffectInstanceId == disaster.InstanceId)
            return;

        State.LastTurnStartDisasterEffectTurn = State.TurnSerial;
        State.LastTurnStartDisasterEffectInstanceId = disaster.InstanceId;
        foreach (var player in State.Players)
            DamageMasterNonLethalFromDisaster(player.PlayerIndex, 1, "〈湮灭〉");
    }

    private void ResolveDisasterEffect(L12StackItem item)
    {
        var disaster = FindSource(item);
        if (disaster is null) { FinishStackItem(item); return; }
        var subkind = item.Data.GetValueOrDefault("subkind");
        if (subkind == "main")
        {
            ResolveDarkMorningStarMain(item);
            return;
        }
        switch (AtomicFlowKey(item, disaster))
        {
            case "黯陨晨星":
            case "虚构的圣杯":
            case "湮灭":
                AddEvent("disaster-active", null, $"〈{disaster.Name}〉的持续效果开始生效", disaster);
                FinishStackItem(item); return;
            case "腐秽大地":
                foreach (var owner in BoardLeaders())
                    for (var slot = 0; slot < BoardColumns; slot++)
                    {
                        var card = State.Players[owner].Field[1][slot];
                        if (card is not null && IsDisasterFieldCard(card)) RemoveFromField(State.Players[owner], card, true, "因腐秽大地置入墓地",
                            queueDeathTrigger: false, leaveKind: L12FieldLeaveKind.PutIntoGraveyard);
                    }
                FinishStackItem(item); return;
            case "雷霆天怒": BeginThunderWrath(item); return;
            case "魔龙降世": BeginDragonDescent(item); return;
            case "神之天平": BeginDivineBalance(item); return;
            case "天启默示录": BeginApocalypse(item); return;
            case "诸神黄昏": ResolveRagnarok(item); return;
            case "天地异变":
                SetLibrariesReversedByDisaster(true);
                AddEvent("disaster-active", null, "〈天地异变〉的持续效果开始生效", disaster);
                FinishStackItem(item); return;
            case "迷雾绝境": BeginS2FogDeadEnd(item); return;
            case "无眠之夜":
                foreach (var owner in BoardLeaders())
                    foreach (var card in State.Players[owner].Field.SelectMany(row => row)
                        .Where(card => card is not null && IsDisasterFieldCard(card) && card.OriginalTroops <= 2000).Cast<L12CardInstance>().ToArray())
                        RemoveFromField(State.Players[owner], card, true, "因〈无眠之夜〉弃置",
                            queueDeathTrigger: false, leaveKind: L12FieldLeaveKind.Discard);
                FinishStackItem(item); return;
            case "风暴乱象": ResolveS2StormChaos(item); return;
            case "傲慢之罪": BeginS2Pride(item); return;
            case "怒触不周山":
                foreach (var owner in BoardLeaders())
                    foreach (var card in State.Players[owner].Field[0]
                        .Where(card => card is not null && IsDisasterFieldCard(card) && card.Troops <= 4000)
                        .Cast<L12CardInstance>().ToArray())
                        RemoveFromField(State.Players[owner], card, true, "因〈怒触不周山〉置入所有者墓地",
                            queueDeathTrigger: false, leaveKind: L12FieldLeaveKind.PutIntoGraveyard);
                FinishStackItem(item); return;
            case "邪眼末日": BeginStarterEvilEyeDiscard(item); return;
            default:
                FinishStackItem(item); return;
        }
    }

    private static bool IsDisasterFieldCard(L12CardInstance card)
        => IsFieldLegion(card) || card.CardId == "S01-0415";

    private static IEnumerable<L12CardInstance> DisasterLegions(L12PlayerState player)
        => player.Field.SelectMany(row => row).Where(card => card is not null && IsDisasterFieldCard(card))
            .Cast<L12CardInstance>();

    private void SetLibrariesReversedByDisaster(bool reversed)
    {
        if (State.LibrariesReversedByDisaster == reversed) return;
        foreach (var player in State.Players) player.Library.Reverse();
        State.LibrariesReversedByDisaster = reversed;
        AddEvent("library-orientation", null, reversed
            ? "〈天地异变〉使双方牌库翻转；原牌库底成为牌库顶"
            : "〈天地异变〉离场，双方牌库恢复原方向");
    }

    private void BeginStarterEvilEyeDiscard(L12StackItem item)
    {
        var prompted = 0;
        foreach (var playerIndex in BoardLeaders())
        {
            var choices = DisasterLegions(State.Players[playerIndex]).Select(card => card.InstanceId).ToArray();
            if (choices.Length == 0) continue;
            CreateDelayedPublicResolutionPrompt(item, "field-legion",
                "〈邪眼末日〉：选择弃置我方战场上1张军团", choices,
                "disaster-st-evil-eye-discard", new Dictionary<string, string>
                {
                    ["player"] = playerIndex.ToString(), ["simultaneous"] = "true",
                }, isPrivate: true, chooser: playerIndex);
            prompted++;
        }
        if (prompted == 0) FinishStackItem(item);
    }

    private void CompleteStarterEvilEyeDiscard(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        if (!CommitSimultaneousPrivateSelection(item, prompt, "disaster-st-evil-eye-discard",
                "evil-eye-discard", chosen)) return;
        foreach (var owner in BoardLeaders())
        {
            var id = item.Data.GetValueOrDefault($"evil-eye-discard:{owner}");
            var card = FindOnField(State.Players[owner], id, out _, out _);
            if (card is not null && IsDisasterFieldCard(card))
                RemoveFromField(State.Players[owner], card, true, "因〈邪眼末日〉弃置",
                    queueDeathTrigger: false, leaveKind: L12FieldLeaveKind.Discard);
        }
        FinishStackItem(item);
    }

    private void BeginS2FogDeadEnd(L12StackItem item)
    {
        var prompted = 0;
        for (var playerIndex = 0; playerIndex < State.Players.Length; playerIndex++)
        {
            var player = State.Players[playerIndex];
            var excess = Math.Max(0, player.Hand.Count - 5);
            if (excess == 0) continue;
            CreatePrompt(playerIndex, "discard", $"〈迷雾绝境〉：选择{excess}张手牌弃置", player.Hand.Select(card => card.InstanceId), excess, excess,
                "disaster-effect", item.StackItemId, isPrivate: true,
                data: new Dictionary<string, string> { ["action"] = "disaster-s2-fog-discard", ["player"] = playerIndex.ToString(), ["simultaneous"] = "true" });
            prompted++;
        }
        if (prompted == 0) FinishStackItem(item);
    }

    private void CompleteS2FogDiscard(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        if (!CommitSimultaneousPrivateSelection(item, prompt, "disaster-s2-fog-discard",
                "fog-discard", chosen)) return;
        for (var owner = 0; owner < State.Players.Length; owner++)
        {
            var player = State.Players[owner];
            var ids = item.Data.GetValueOrDefault($"fog-discard:{owner}")?
                .Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
            foreach (var id in ids) MoveHandToGrave(player, id, causedByEffect: true);
        }
        FinishStackItem(item);
    }

    private void ResolveS2StormChaos(L12StackItem item)
    {
        foreach (var owner in BoardLeaders())
        {
            var player = State.Players[owner];
            for (var slot = 0; slot < BoardColumns; slot++)
            {
                var back = player.Field[1][slot];
                if (back is not null) MoveFieldCardToZone(player, back, "hand", "因〈风暴乱象〉返回手牌", queueLeaveTrigger: false);
            }
            for (var slot = 0; slot < BoardColumns; slot++)
            {
                var front = player.Field[0][slot];
                if (front is null || !IsDisasterFieldCard(front)) continue;
                player.Field[0][slot] = null;
                player.Field[1][slot] = front;
                RecordLegionMovement(owner, front, 0, 1);
                AddPlayerBattlefieldMovementEvent("move", owner,
                    $"〈风暴乱象〉使〈{front.Name}〉从前排位移至后排",
                    new([BattlefieldMovementFact(front, owner, 0, slot, 1, slot)]), front);
            }
        }
        FinishStackItem(item);
    }

    private void BeginS2Pride(L12StackItem item)
    {
        var counts = BoardLeaders().Select(i => DisasterLegions(State.Players[i]).Count()).ToArray();
        if (counts[0] == counts[1]) { FinishStackItem(item); return; }
        var owner = ChooseTeamMember(counts[0] > counts[1] ? 0 : OpposingLeader(0), "傲慢之罪");
        var difference = Math.Abs(counts[0] - counts[1]);
        var choices = new List<string> { "field" };
        if (State.Players[owner].Hand.Count >= difference) choices.Add("hand");
        CreatePrompt(owner, "option", $"〈傲慢之罪〉：选择弃置{difference}张战场军团，或弃置{difference}张手牌", choices, 1, 1,
            "disaster-effect", item.StackItemId, data: new Dictionary<string, string>
            {
                ["action"] = "disaster-s2-pride-mode", ["player"] = owner.ToString(), ["count"] = difference.ToString(),
                ["field"] = $"弃置{difference}张战场军团", ["hand"] = $"弃置{difference}张手牌",
            });
    }

    private void ContinueS2PrideMode(L12StackItem item, L12Prompt prompt, string choice)
    {
        var owner = int.Parse(prompt.Data["player"]);
        var count = int.Parse(prompt.Data["count"]);
        var player = State.Players[owner];
        var candidates = choice == "field"
            ? DisasterLegions(player).Select(card => card.InstanceId)
            : player.Hand.Select(card => card.InstanceId);
        CreatePrompt(owner, choice == "field" ? "targets" : "discard", $"〈傲慢之罪〉：选择弃置{count}张{(choice == "field" ? "军团" : "手牌")}",
            candidates, count, count, "disaster-effect", item.StackItemId, isPrivate: choice != "field",
            data: new Dictionary<string, string> { ["action"] = "disaster-s2-pride-discard", ["player"] = owner.ToString(), ["zone"] = choice });
    }

    private void CompleteS2PrideDiscard(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        var owner = int.Parse(prompt.Data["player"]);
        var player = State.Players[owner];
        if (prompt.Data["zone"] == "field")
        {
            foreach (var id in chosen)
            {
                var card = FindOnField(player, id, out _, out _);
                if (card is not null) RemoveFromField(player, card, true, "因〈傲慢之罪〉弃置",
                    queueDeathTrigger: false, leaveKind: L12FieldLeaveKind.Discard);
            }
        }
        else
        {
            foreach (var id in chosen)
            {
                var card = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == id);
                if (card is null) continue;
                player.Hand.Remove(card); ResetCardForPrivateZone(card); player.Graveyard.Add(card);
                NotifyCardDiscarded(player, card, "hand", causedByEffect: true);
            }
        }
        FinishStackItem(item);
    }

    private void BeginMainPhaseDisasterEffect()
    {
        if (State.ActiveDisaster?.CardId != L12ActiveDisasterRules.DarkMorningStarCardId) return;
        PushEffect(State.ActivePlayer, State.ActiveDisaster, "disaster", "主要阶段开始时效果",
            data: new Dictionary<string, string> { ["subkind"] = "main" });
    }

    private void ResolveDarkMorningStarMain(L12StackItem item)
    {
        var roll = _random.Next(1, 7);
        AddEvent("dice", State.ActivePlayer, $"〈黯陨晨星〉掷骰结果为 {roll}");
        var player = State.Players[State.ActivePlayer];
        if (roll % 2 == 0)
        {
            var morale = player.Morale.FirstOrDefault(card => !card.Tapped);
            if (morale is not null) morale.Tapped = true;
            FinishStackItem(item);
            return;
        }
        CreatePrompt(State.ActivePlayer, "option", "选择〈黯陨晨星〉本回合持续效果", ["free-tactic", "back-master"], 1, 1,
            "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "disaster-main-choice" });
    }

    private void BeginThunderWrath(L12StackItem item)
    {
        var first = _random.Next(1, 7);
        var second = _random.Next(1, 7);
        ResolveThunderWrathRolls(item, first, second);
    }

    private void ResolveThunderWrathRolls(L12StackItem item, int first, int second)
    {
        if (State.Players.Length > 2)
        {
            var otherSide = OpposingLeader(0);
            int[] losing = first == second ? [State.ActivePlayer, OpposingLeader(State.ActivePlayer)]
                : [first < second ? 0 : otherSide];
            item.Data["thunderLosers"] = string.Join('|', losing);
            AddEvent("dice", null, $"〈雷霆天怒〉掷骰：第一队 {first}，第二队 {second}，最低队伍依次选择执行者");
        }
        else if (first == second)
        {
            var other = OpposingLeader(State.ActivePlayer);
            item.Data["thunderLosers"] = $"{State.ActivePlayer}|{other}";
            AddEvent("dice", null,
                $"〈雷霆天怒〉掷骰：{State.Players[0].Name} {first}，{State.Players[1].Name} {second}；平点，双方均为最低玩家，当前回合玩家{State.Players[State.ActivePlayer].Name}先处理，再由{State.Players[other].Name}处理");
        }
        else
        {
            var loser = first < second ? 0 : 1;
            item.Data["thunderLosers"] = loser.ToString();
            AddEvent("dice", null,
                $"〈雷霆天怒〉掷骰：{State.Players[0].Name} {first}，{State.Players[1].Name} {second}；最低玩家为{State.Players[loser].Name}");
        }
        ContinueThunderWrathReturnSequence(item);
    }

    private void ContinueThunderWrathReturnSequence(L12StackItem item)
    {
        var remaining = item.Data.GetValueOrDefault("thunderLosers", string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (remaining.Count > 0)
        {
            var currentText = remaining[0];
            remaining.RemoveAt(0);
            item.Data["thunderLosers"] = string.Join('|', remaining);
            if (!int.TryParse(currentText, out var current) || (uint)current >= (uint)State.Players.Length) continue;
            var choices = PublicLegions(State.Players[current]).Select(card => card.InstanceId).ToArray();
            if (choices.Length == 0)
            {
                AddEvent("effect-skip", current,
                    $"〈雷霆天怒〉处理{State.Players[current].Name}时没有军团可返回，跳过该玩家");
                continue;
            }
            current = ChooseTeamMember(current, "雷霆天怒");
            AddEvent("effect-order", current,
                $"〈雷霆天怒〉轮到{State.Players[current].Name}选择自己的军团返回手牌");
            CreatePrompt(current, "target", "雷霆天怒：选择我方1张军团返回手牌", choices, 1, 1,
                "disaster-effect", item.StackItemId,
                data: new Dictionary<string, string>
                {
                    ["action"] = "disaster-return-field",
                    ["thunderPlayer"] = current.ToString(),
                });
            return;
        }
        FinishStackItem(item);
    }

    private void CompleteDisasterReturnField(L12StackItem item, L12Prompt prompt, string cardId)
    {
        var playerIndex = int.TryParse(prompt.Data.GetValueOrDefault("thunderPlayer"), out var parsed)
            ? parsed : prompt.PlayerIndex;
        if (playerIndex != prompt.PlayerIndex)
        {
            AddEvent("effect-cancelled", prompt.PlayerIndex,
                "〈雷霆天怒〉选择者与当前处理玩家不一致；本次对象取消");
            ContinueThunderWrathReturnSequence(item);
            return;
        }
        var player = State.Players[playerIndex];
        var card = FindOnField(player, cardId, out _, out _);
        if (card is not null && IsFieldLegion(card))
            MoveFieldCardToZone(player, card, "hand", "因雷霆天怒返回手牌", queueLeaveTrigger: false);
        else
            AddEvent("effect-cancelled", playerIndex,
                "〈雷霆天怒〉已选择的我方军团失效；不改选其他军团");
        ContinueThunderWrathReturnSequence(item);
    }

    internal static int[] DragonColumns(int roll, int width)
        => roll <= 2 ? [0] : roll <= 4 ? [width - 1] : width == 4 ? [1, 2] : [1];

    private void BeginDragonDescent(L12StackItem item)
    {
        var roll = _random.Next(1, 7);
        var columns = DragonColumns(roll, BoardColumns);
        AddEvent("dice", State.ActivePlayer, $"〈魔龙降世〉掷骰结果为 {roll}，清除第 {string.Join("、", columns.Select(c => c + 1))} 列");
        foreach (var column in columns)
        foreach (var owner in BoardLeaders())
            for (var row = 0; row < 2; row++)
            {
                var card = State.Players[owner].Field[row][column];
                if (card is not null) RemoveFromField(State.Players[owner], card, true, "因魔龙降世置入墓地",
                    queueDeathTrigger: false, leaveKind: L12FieldLeaveKind.PutIntoGraveyard);
            }
        // 2026-09-18 玩家裁定：魔龙降世的回库不依赖该列实际移入墓地的张数。
        // 即使掷中空列也继续；这是本卡特例，不改变其他卡的“随后”依赖规则。
        BeginDisasterGraveBottom(item);
    }

    private void BeginDisasterGraveBottom(L12StackItem item)
    {
        var prompted = 0;
        for (var playerIndex = 0; playerIndex < State.Players.Length; playerIndex++)
        {
            if (BeginFixedGraveReturnResolution(item, playerIndex, 4)) prompted++;
        }
        if (prompted == 0) FinishStackItem(item);
    }

    private void ContinueDisasterGraveBottom(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        var playerIndex = int.Parse(prompt.Data["player"]);
        var player = State.Players[playerIndex];
        // Compatibility with checkpoints containing the former direct order prompt.
        if (TryResolveFixedGraveEffectDeclaration(player, chosen, 4, out var cards))
            MoveGraveToLibraryBottom(player, cards);
        if (!State.PendingPrompts.Any(candidate => candidate.StackItemId == item.StackItemId
            && candidate.Data.GetValueOrDefault("action") == "disaster-grave-bottom"))
            FinishStackItem(item);
    }

    private void BeginDivineBalance(L12StackItem item)
    {
        var lowest = State.Players.Min(player => player.Hp);
        var changed = new List<int>();
        for (var index = 0; index < State.Players.Length; index++)
            if (State.Players[index].Hp > lowest)
            {
                State.Players[index].Hp = lowest;
                changed.Add(index);
            }
        var completed = changed.Count == 0 ? DrawForBoth(item, 1)
            : State.Players.Where(p => SameSide(p.PlayerIndex, changed[0])).All(p => Draw(p, 2));
        if (!completed)
        {
            FinishStackItem(item);
            return;
        }
        var prompted = 0;
        for (var playerIndex = 0; playerIndex < State.Players.Length; playerIndex++)
        {
            var hand = State.Players[playerIndex].Hand;
            if (hand.Count == 0) continue;
            CreatePrompt(playerIndex, "discard", "弃置 1 张手牌，随后抽取 1 张牌", hand.Select(card => card.InstanceId), 1, 1,
                "disaster-effect", item.StackItemId, isPrivate: true,
                data: new Dictionary<string, string> { ["action"] = "disaster-discard", ["player"] = playerIndex.ToString(), ["simultaneous"] = "true" });
            prompted++;
        }
        if (prompted == 0) FinishStackItem(item);
    }

    private void CompleteDisasterDiscard(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        if (!CommitSimultaneousPrivateSelection(item, prompt, "disaster-discard",
                "balance-discard", chosen)) return;
        var discards = new Dictionary<int, L12CardInstance>();
        for (var owner = 0; owner < State.Players.Length; owner++)
        {
            var player = State.Players[owner];
            var cardId = item.Data.GetValueOrDefault($"balance-discard:{owner}");
            var card = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == cardId);
            if (card is null) continue;
            MoveHandToGrave(player, card.InstanceId, causedByEffect: true);
            discards.Add(owner, card);
        }
        void LogDraw(int owner) => AddEvent("effect", owner,
            $"{State.Players[owner].Name} 因〈神之天平〉抽取 1 张牌", discards[owner]);
        if (discards.Count == 2) DrawForBoth(item, 1, LogDraw);
        else if (discards.Count == 1)
        {
            var owner = discards.Keys.Single();
            if (Draw(State.Players[owner], 1, logEffectDraw: false)) LogDraw(owner);
        }
        FinishStackItem(item);
    }

    private void BeginApocalypse(L12StackItem item)
    {
        item.Data["apocalypse-player"] = "0";
        PromptApocalypseField(item, 0);
    }

    private void PromptApocalypseField(L12StackItem item, int playerIndex)
    {
        var cards = DisasterLegions(State.Players[playerIndex]).Select(card => card.InstanceId).ToArray();
        var excess = Math.Max(0, cards.Length - 2);
        if (excess == 0)
        {
            if (playerIndex == 0) PromptApocalypseField(item, 1); else BeginApocalypseHandOrder(item);
            return;
        }
        CreatePrompt(playerIndex, "targets", $"选择 {excess} 张我方军团置入墓地，使战场军团不高于 2 张", cards, excess, excess,
            "disaster-effect", item.StackItemId,
            data: new Dictionary<string, string> { ["action"] = "disaster-keep-field", ["player"] = playerIndex.ToString() });
    }

    private void CompleteDisasterKeepField(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        var playerIndex = int.Parse(prompt.Data["player"]);
        foreach (var id in chosen)
            foreach (var owner in BoardLeaders())
            {
                var target = FindOnField(State.Players[owner], id, out _, out _);
                if (target is not null) RemoveFromField(State.Players[owner], target, true, "因天启默示录置入墓地",
                    queueDeathTrigger: false, leaveKind: L12FieldLeaveKind.PutIntoGraveyard);
            }
        if (playerIndex == 0) PromptApocalypseField(item, 1); else BeginApocalypseHandOrder(item);
    }

    private void BeginApocalypseHandOrder(L12StackItem item)
    {
        var prompted = 0;
        for (var playerIndex = 0; playerIndex < State.Players.Length; playerIndex++)
        {
            var hand = State.Players[playerIndex].Hand.ToArray();
            if (hand.Length == 0)
            {
                item.Data[$"apocalypse-hand-order:{playerIndex}"] = string.Empty;
                continue;
            }
            var data = new Dictionary<string, string>
            {
                ["action"] = "disaster-apocalypse-hand-order",
                ["player"] = playerIndex.ToString(),
                ["simultaneous"] = "true",
                ["placementMode"] = "all-bottom",
                ["layout"] = "single-row",
                ["displayCardIds"] = string.Join('|', hand.Select(card => card.InstanceId)),
            };
            foreach (var card in hand) AddPromptCardData(data, card);
            CreatePrompt(playerIndex, "order", "〈天启默示录〉：调整全部手牌的顺序，然后放回牌库底部。",
                hand.Select(card => card.InstanceId), hand.Length, hand.Length,
                "disaster-effect", item.StackItemId, isPrivate: true, data: data);
            prompted++;
        }
        if (prompted == 0) CompleteApocalypseHands(item);
    }

    private void ContinueApocalypseHandOrder(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        if (!CommitSimultaneousPrivateSelection(item, prompt, "disaster-apocalypse-hand-order",
                "apocalypse-hand-order", chosen, '|')) return;
        CompleteApocalypseHands(item);
    }

    private void CompleteApocalypseHands(L12StackItem item)
    {
        var orders = new string[State.Players.Length][];
        for (var index = 0; index < State.Players.Length; index++)
        {
            var player = State.Players[index];
            var order = item.Data.GetValueOrDefault($"apocalypse-hand-order:{index}")?
                .Split('|', StringSplitOptions.RemoveEmptyEntries) ?? [];
            if (order.Length != player.Hand.Count || order.Distinct().Count() != order.Length
                || order.Any(id => player.Hand.All(card => card.InstanceId != id)))
            {
                AddEvent("effect-rejected", index, "〈天启默示录〉手牌排序结果不完整");
                FinishStackItem(item);
                return;
            }
            orders[index] = order;
        }
        for (var index = 0; index < State.Players.Length; index++)
        {
            var player = State.Players[index];
            var order = orders[index];
            var cards = order.ToDictionary(id => id, id => player.Hand.First(card => card.InstanceId == id));
            foreach (var id in order)
            {
                var card = cards[id];
                player.Hand.Remove(card);
                ResetCardForPrivateZone(card);
                player.Library.Add(card);
            }
            PublishLibraryReturn(index, index, "bottom", cards.Values, false);
        }
        DrawForBoth(item, 4);
        FinishStackItem(item);
    }

    private void ResolveRagnarok(L12StackItem item)
    {
        foreach (var owner in BoardLeaders())
            foreach (var card in DisasterLegions(State.Players[owner]).ToArray())
                RemoveFromField(State.Players[owner], card, true, "因诸神黄昏置入墓地",
                    queueDeathTrigger: false, leaveKind: L12FieldLeaveKind.PutIntoGraveyard);
        // 旧检查点只有 opening；新检查点以不可歧义的权威来源决定分支。
        var turnPhase = item.Data.GetValueOrDefault("triggerSource") == DisasterTriggerSourceTurnPhase
            || (!item.Data.ContainsKey("triggerSource") && item.Data.GetValueOrDefault("opening") == "true");
        if (turnPhase)
        {
            DrawForBoth(item, 2);
        }
        else if (Draw(State.Players[OpposingLeader(State.ActivePlayer)], 2))
        {
            State.ExtraTurnsForPlayer = State.ActivePlayer;
            State.Phase = L12Phase.End;
            AddEvent("extra-turn", State.ActivePlayer, $"{State.Players[State.ActivePlayer].Name} 将在本回合后追加 1 个回合");
            // 立即结束仍须先执行回合结束弃牌。续接进入结束阶段，不恢复被打断的回合。
            if (TryPromptRingEndDiscard(State.ActivePlayer)) State.ResumeTurnStartAfterStack = false;
        }
        FinishStackItem(item);
    }

    private void ResolveEndPhaseDisasterEffect(int playerIndex)
    {
        if (State.ActiveDisaster?.CardId != "S01-DS02") return;
        var player = State.Players[playerIndex];
        var excess = Math.Max(0, player.Hand.Count - 5);
        if (excess == 0) return;
        CreatePrompt(playerIndex, "order", $"〈百鬼夜行〉：选择 {excess} 张手牌依次返回牌库底部", player.Hand.Select(card => card.InstanceId),
            excess, excess, "end-disaster-hand", isPrivate: true);
    }

    private void ContinueEndDisasterHand(L12Prompt prompt, List<string> chosen)
    {
        var player = State.Players[prompt.PlayerIndex];
        var returned = new List<L12CardInstance>();
        foreach (var id in chosen)
        {
            var card = player.Hand.First(candidate => candidate.InstanceId == id);
            player.Hand.Remove(card); ResetCardForPrivateZone(card); player.Library.Add(card);
            returned.Add(card);
        }
        PublishLibraryReturn(prompt.PlayerIndex, prompt.PlayerIndex, "bottom", returned, false);
        CompleteEndTurn(prompt.PlayerIndex);
    }
}
