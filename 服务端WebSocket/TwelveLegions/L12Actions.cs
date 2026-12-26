namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private static L12SelfDamageEntryDiscountRule? SelfDamageEntryDiscount(L12CardInstance card)
        => L12StructuredCardRules.SelfDamageEntryDiscount(card.CardId);

    private void PlaceArtifactInRelicZone(int playerIndex, L12CardInstance card)
    {
        var player = State.Players[playerIndex];
        ResetCardForFieldEntry(card);
        card.OwnerIndex ??= playerIndex;
        // 圣物的实际打出回合也是其入场回合；若同回合随后被规则视为军团，
        // 公共进攻合法性仍应据此施加召唤失调。
        card.SummonRound = State.Round;
        if (L12StructuredCardSemantics.IgnoresRelicZoneLimit(card.CardId))
        {
            player.ExtraRelics.Add(card);
            return;
        }
        // A checkpoint from an older build may keep an exempt relic in the primary slot.
        // Preserve that real object only as part of this actual placement transaction.
        if (player.Relic is { } existing && L12StructuredCardSemantics.IgnoresRelicZoneLimit(existing.CardId))
        {
            player.Relic = null;
            player.ExtraRelics.Add(existing);
        }
        if (player.Relic is not null)
        {
            DiscardRelic(player, player.Relic);
            AddEvent("leave", playerIndex, "原圣物离开圣物区");
        }
        player.Relic = card;
    }

    private void CreateOptionalGraveEntryCostPrompt(int playerIndex, string kind, string text,
        IReadOnlyCollection<L12CardInstance> cards, int minimum, int maximum, string continuation,
        Dictionary<string, string> data)
    {
        foreach (var candidate in cards) AddPromptCardData(data, candidate);
        data["allowCancel"] = "true";
        data["cancel"] = "取消打出";
        CreateMappedChoicePrompt(playerIndex, kind, text,
            cards.Select(candidate => candidate.InstanceId).Append("cancel"),
            minimum, maximum, continuation, data, isPrivate: true);
    }

    private void CreateMappedChoicePrompt(int playerIndex, string kind, string text,
        IEnumerable<string> choices, int minimum, int maximum, string continuation,
        Dictionary<string, string> data, bool isPrivate = false)
        => CreatePrompt(playerIndex, kind, text, choices, minimum, maximum, continuation,
            isPrivate: isPrivate, data: data);

    private bool TryCreateGraveRepresentationPrompt(int playerIndex,
        IReadOnlyList<L12CardInstance> selectedCards, string faction, int minimum, int maximum,
        bool legionOnly, string continuation, Dictionary<string, string> data,
        out string? representation, out bool complete)
    {
        var progress = data.GetValueOrDefault("graveRepresentationProgress", string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!L12StructuredCardRules.TryBuildNextGraveRepresentationPrompt(State.Players[playerIndex], selectedCards,
                progress, faction, minimum, maximum, legionOnly, out var currentCard, out var choices,
                out representation, out var currentOrdinal, out var variableCount))
        {
            complete = false;
            return false;
        }
        complete = currentCard is null;
        if (complete) return true;
        foreach (var key in data.Keys.Where(key => key.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase))
            .ToArray()) data.Remove(key);
        foreach (var pair in choices) data[pair.Key] = pair.Value;
        data["graveRepresentationEntityId"] = currentCard!.InstanceId;
        data["graveRepresentationOrdinal"] = currentOrdinal.ToString();
        data["graveRepresentationCount"] = variableCount.ToString();
        data["previewCardId"] = currentCard.InstanceId;
        data["previewPresentation"] = "information-card";
        data["allowCancel"] = "true";
        data["cancel"] = "取消打出";
        AddPromptCardData(data, currentCard);
        CreateMappedChoicePrompt(playerIndex, "option",
            $"墓地费用：第{currentOrdinal}/{variableCount}张〈{currentCard.Name}〉" +
            $"本次视为几张{(legionOnly ? "军团" : "卡牌")}",
            choices.Keys.Append("cancel"), 1, 1, continuation, data, isPrivate: true);
        return true;
    }

    private int MinimumRolloReturnCountToAfford(int playerIndex, L12CardInstance card)
    {
        var available = ActiveResourceCount(State.Players[playerIndex]);
        for (var representedCount = 0; representedCount <= 8; representedCount++)
        {
            if (GetPlayCostWithSigurdDiscount(playerIndex, card, useSelfDamageDiscount: false,
                    spentRunes: 0, rolloReturnCount: representedCount, useSigurdDiscount: false) <= available)
                return representedCount;
        }
        return 9;
    }

    private CommandResult PlayCard(int playerIndex, L12Command command)
    {
        if (!CanAct(playerIndex)) return CommandResult.Reject("只能在自己的主要阶段行动");
        var player = State.Players[playerIndex];
        var card = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == command.CardInstanceId);
        if (card is null) return CommandResult.Reject("卡牌不在手牌中");
        var targetPlayerIndex = card.CardId == "S01-0004" ? command.TargetPlayerIndex ?? playerIndex : playerIndex;
        if ((uint)targetPlayerIndex >= (uint)State.Players.Length) return CommandResult.Reject("目标战场无效");
        if (card.CardId != "S01-0004" && command.TargetPlayerIndex is not null && command.TargetPlayerIndex != playerIndex)
            return CommandResult.Reject("该卡牌不能置入对方战场");
        var targetBattlefield = State.Players[targetPlayerIndex];
        if (L12StructuredCardRules.HandPlayBlockReason(player, card) is { } playBlockReason)
            return CommandResult.Reject(playBlockReason);
        if (L12ActiveDisasterRules.HandLegionBlockReason(State.ActiveDisaster?.CardId,
                card, player.Library.FirstOrDefault()) is { } disasterBlockReason)
            return CommandResult.Reject(disasterBlockReason);
        if (card.CardId == "S02-0306" && player.MasterDamageTakenOutsideDisasterThisTurn < 2)
            return CommandResult.Reject("本回合我方主宰受到的累计伤害不足2点");
        if (card.CardId == "S02-0306" && L12CardNameUsageRules.HasUsed(player, card.CardId))
            return CommandResult.Reject("〈密米尔之泉〉每回合只可使用1次");
        if (IsCounterTactic(card.CardId)) return SetCounterTactic(playerIndex, card, command);
        var christinaReplacementKey = $"starter-christina-free-tactic:{State.TurnSerial}";
        var usesChristinaReplacement = card.CardType == "tactic" && !IsCounterTactic(card.CardId)
            && L12StructuredCardRules.CurrentCostAtMost(card, 3) && player.UsedAbilities.Contains(christinaReplacementKey);
        Dictionary<string, List<string>>? compositeDeclaration = null;
        if (L12CompositeEffectPlans.HasHandPlayPlan(card.CardId))
        {
            if (L12CompositeEffectPlans.RequiresHandPlayDeclaration(card.CardId))
            {
                if (!TryDecodeCompositeDeclaration(command.Choice, out var decoded))
                    return BeginCompositeHandPlayDeclaration(playerIndex, card);
                if (!ValidateCompositeHandPlayDeclaration(playerIndex, card, decoded, out var declarationError))
                    return CommandResult.Reject(declarationError);
                compositeDeclaration = decoded;
            }
            else compositeDeclaration = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        }
        if (L12StructuredCardRules.RequiresPreStackHandPlayTarget(card.CardId)
            && command.Target?.Type != "legion")
        {
            var targets = PublicLegions(State.Players[OpposingLeader(playerIndex)]).Select(target => target.InstanceId).ToArray();
            return BeginPendingHandPlay(playerIndex, card, targets, "槲寄生符咒：选择对方1张军团");
        }
        if (L12StructuredCardRules.RequiresPreStackHandPlayTarget(card.CardId)
            && DeclaredEnemyTarget(playerIndex, command.Target!.InstanceId) is null)
            return CommandResult.Reject("槲寄生符咒的目标已不合法");
        if (IsS2PromotionCard(card)
            && command.Choice?.StartsWith("normal-entry", StringComparison.Ordinal) != true)
            return BeginS2PromotionEntry(playerIndex, card, command);
        if (card.CardType == "legion"
            && HandLegionSlotBlockReason(playerIndex, targetBattlefield, command) is { } blocked)
            return CommandResult.Reject(blocked);

        if (card.CardId == "ST03-01" && command.Choice?.StartsWith("sigurd:", StringComparison.Ordinal) != true)
        {
            var choices = player.Graveyard.Where(CanEnterHandOrLibrary).ToArray();
            if (choices.Length == 0)
                command = command with { Choice = "sigurd:" };
            else
            {
                var data = new Dictionary<string, string>
                {
                    ["cardInstanceId"] = card.InstanceId,
                    ["row"] = command.Row!.Value.ToString(),
                    ["slot"] = command.Slot!.Value.ToString(),
                    ["targetPlayerIndex"] = targetPlayerIndex.ToString(),
                };
                CreateOptionalGraveEntryCostPrompt(playerIndex, "card-select",
                    "蛇眼西格德：可选择墓地1张牌返回牌库底部，使此军团登场费用-1",
                    choices, 0, 1, "starter-sigurd-grave-cost", data);
                return CommandResult.Ok();
            }
        }

        if (card.CardId == "S02-0302" && command.Choice?.StartsWith("rollo:", StringComparison.Ordinal) != true)
        {
            var choices = player.Graveyard.Where(candidate => L12StructuredCardRules.HasFaction(player, candidate, "asgard")
                    && CanEnterHandOrLibrary(candidate))
                .ToArray();
            if (choices.Length == 0)
                command = command with { Choice = "rollo:" };
            else
            {
                var minimumRepresentedCount = MinimumRolloReturnCountToAfford(playerIndex, card);
                if (minimumRepresentedCount > 8)
                    return CommandResult.Reject("即使返还8张【阿斯加德】卡牌，活跃士气仍不足");
                var minimumPhysicalCards = minimumRepresentedCount == 0 ? 0
                    : L12StructuredCardRules.MinimumPhysicalGraveCardsForCount(player, choices, "asgard",
                        minimumRepresentedCount, legionOnly: false);
                if (minimumPhysicalCards > Math.Min(8, choices.Length))
                    return CommandResult.Reject("墓地中没有足以支付本次登场费用的【阿斯加德】卡牌组合");
                CreateOptionalGraveEntryCostPrompt(playerIndex, "order", "〈步行者罗洛〉：依选择顺序将墓地最多8张【阿斯加德】卡牌返回牌库底部",
                    choices, minimumPhysicalCards, Math.Min(8, choices.Length), "s2-rollo-grave-cost",
                    new Dictionary<string, string>
                    {
                        ["cardInstanceId"] = card.InstanceId,
                        ["row"] = command.Row!.Value.ToString(),
                        ["slot"] = command.Slot!.Value.ToString(),
                        ["targetPlayerIndex"] = targetPlayerIndex.ToString(),
                    });
                return CommandResult.Ok();
            }
        }

        if (card.CardId == "S02-0622" && command.Choice?.Contains("runes:", StringComparison.Ordinal) != true)
        {
            var maximum = Math.Min(L12S2ZoneOps.SpendableRunes(player), (card.Cost + 1) / 2);
            if (maximum == 0)
            {
                command = command with { Choice = "runes:0" };
            }
            else
            {
                var choices = Enumerable.Range(1, maximum).Select(index => $"rune:{index}").Append("cancel").ToArray();
                var runeConsequences = choices.ToDictionary(
                    choice => choice,
                    choice => choice == "cancel"
                        ? "取消本次打出，不消耗符文。"
                        : "将这枚符文计入本次费用支付；确认后消耗全部已选符文。",
                    StringComparer.OrdinalIgnoreCase);
                CreatePrompt(playerIndex, "resource-payment", "〈槲寄生符咒〉：请直接点击要消耗的符文", choices, 0, maximum,
                    "s2-mistletoe-rune-cost", data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["cardInstanceId"] = card.InstanceId,
                            ["targetInstanceId"] = command.Target?.InstanceId ?? string.Empty,
                            ["choiceMode"] = "resource-payment",
                            ["resourceKind"] = "rune",
                            ["allowCancel"] = "true",
                            ["cancel"] = "取消打出",
                        },
                        new("槲寄生符咒", $"你正在打出〈槲寄生符咒〉，本次最多可以消耗{maximum}枚符文支付费用。",
                            "请选择要消耗的符文并确认；也可以取消整次打出。",
                            L12PromptWaitingAction.CostPayment, runeConsequences)));
                return CommandResult.Ok();
            }
        }

        var selfDamageRule = card.CardType == "legion" ? SelfDamageEntryDiscount(card) : null;
        var mayUseSelfDamageDiscount = selfDamageRule is not null && CanPayMasterDamageCost(player, selfDamageRule.DamageAmount);
        if (mayUseSelfDamageDiscount && command.Choice?.StartsWith("self-damage-cost", StringComparison.Ordinal) != true
            && command.Choice?.StartsWith("normal-cost", StringComparison.Ordinal) != true)
        {
            var normalCost = GetPlayCost(playerIndex, card, useSelfDamageDiscount: false);
            var discountedCost = GetPlayCost(playerIndex, card, useSelfDamageDiscount: true);
            if (ActiveResourceCount(player) < discountedCost) return CommandResult.Reject("活跃士气不足");
            CreatePrompt(playerIndex, "optional", $"{card.Name}：是否发动「{selfDamageRule!.CostText}：{selfDamageRule.ResolutionText}」？", ["yes", "no", "cancel"], 1, 1,
                "play-cost-choice", data: WithPromptNarrative(
                    new Dictionary<string, string>
                    {
                        ["cardInstanceId"] = card.InstanceId,
                        ["row"] = command.Row!.Value.ToString(),
                        ["slot"] = command.Slot!.Value.ToString(),
                        ["targetPlayerIndex"] = targetPlayerIndex.ToString(),
                        ["normalCost"] = normalCost.ToString(),
                        ["discountedCost"] = discountedCost.ToString(),
                        ["choiceMode"] = "instant",
                        ["allowCancel"] = "true",
                        ["yes"] = "发动",
                        ["no"] = "按通常费用打出",
                        ["cancel"] = "取消打出",
                    },
                    new(card.Name, $"你正在打出〈{card.Name}〉，可以选择“{selfDamageRule.CostText}”来降低本次费用。",
                        "请选择是否发动减费效果；确认后将按所选方式支付费用。",
                        L12PromptWaitingAction.EffectDecision,
                        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["yes"] = $"{selfDamageRule.CostText}，随后支付{discountedCost}士气并继续打出。",
                            ["no"] = $"不发动减费效果，支付{normalCost}士气并继续打出。",
                            ["cancel"] = "取消本次打出，不支付主宰伤害或士气。",
                        })));
            return CommandResult.Ok();
        }

        var usedAsgardSelfDamageDiscount = command.Choice?.StartsWith("self-damage-cost", StringComparison.Ordinal) == true && mayUseSelfDamageDiscount;
        var mistletoeRunes = 0;
        if (card.CardId == "S02-0622" && !TryParseDeclaredRuneCount(command.Choice, out mistletoeRunes))
            return CommandResult.Reject("符文支付数量无效");
        var rolloReturns = card.CardId == "S02-0302" ? ParseRolloGraveOrder(command.Choice) : [];
        var rolloRepresentation = card.CardId == "S02-0302" ? ParseRolloGraveRepresentation(command.Choice) : null;
        var sigurdReturnId = card.CardId == "ST03-01" && command.Choice?.StartsWith("sigurd:", StringComparison.Ordinal) == true
            ? command.Choice["sigurd:".Length..]
            : string.Empty;
        var sigurdReturn = string.IsNullOrWhiteSpace(sigurdReturnId)
            ? null
            : player.Graveyard.FirstOrDefault(candidate => candidate.InstanceId == sigurdReturnId && CanEnterHandOrLibrary(candidate));
        if (!string.IsNullOrWhiteSpace(sigurdReturnId) && sigurdReturn is null)
            return CommandResult.Reject("〈蛇眼西格德〉选择的墓地卡牌已失效");
        var rolloCards = rolloReturns.Select(id => player.Graveyard.FirstOrDefault(candidate => candidate.InstanceId == id
                && L12StructuredCardRules.HasFaction(player, candidate, "asgard") && CanEnterHandOrLibrary(candidate)))
            .ToArray();
        var representedRolloCount = 0;
        if (rolloReturns.Length > 8 || rolloReturns.Distinct(StringComparer.OrdinalIgnoreCase).Count() != rolloReturns.Length
            || rolloReturns.Any(id => !player.Graveyard.Any(candidate => candidate.InstanceId == id
                && L12StructuredCardRules.HasFaction(player, candidate, "asgard") && CanEnterHandOrLibrary(candidate)))
            || rolloReturns.Length > 0 && (!L12StructuredCardRules.TryGetGraveRepresentationCount(player,
                    rolloCards.OfType<L12CardInstance>().ToArray(), rolloRepresentation, "asgard", legionOnly: false,
                    out representedRolloCount) || representedRolloCount > 8))
            return CommandResult.Reject("〈步行者罗洛〉选择的墓地卡牌已失效或数量不合法");
        var rolloReturnCount = rolloReturns.Length == 0 ? 0 : representedRolloCount;
        var cost = GetPlayCostWithSigurdDiscount(playerIndex, card, usedAsgardSelfDamageDiscount, mistletoeRunes, rolloReturnCount,
            useSigurdDiscount: sigurdReturn is not null);
        var compositeReservation = CompositeReservedBasePayment(compositeDeclaration);
        if (ActiveResourceCountExcluding(player, compositeReservation.ResourceIds,
                compositeReservation.TemporaryMorale) < cost)
            return CommandResult.Reject("预留复合效果费用后，活跃士气不足");
        if (mistletoeRunes > L12S2ZoneOps.SpendableRunes(player))
            return CommandResult.Reject("可用符文数量不足");
        var paymentChoice = EnsurePlayResourcePaymentChoice(playerIndex, card, command, cost,
            compositeReservation.ResourceIds, compositeReservation.TemporaryMorale);
        if (paymentChoice is not null) return paymentChoice;
        var paid = command.CardInstanceIds is not null
            ? TryConsumeSelectedResources(player, cost, command.CardInstanceIds,
                compositeReservation.ResourceIds, compositeReservation.TemporaryMorale)
            : TryConsumeSelectedResources(player, cost,
                SelectAutomaticOrdinaryResourcePaymentIds(player, cost, compositeReservation.ResourceIds,
                    compositeReservation.TemporaryMorale),
                compositeReservation.ResourceIds, compositeReservation.TemporaryMorale);
        if (!paid) return CommandResult.Reject("选择的支付资源已失效或数量不正确");
        if (usedAsgardSelfDamageDiscount
            && !PayMasterDamageCostAndCanContinue(playerIndex, selfDamageRule!.DamageAmount,
                $"{card.Name}发动「{selfDamageRule.CostText}：{selfDamageRule.ResolutionText}」"))
            return CommandResult.Ok();
        if (usesChristinaReplacement)
        {
            player.UsedAbilities.Remove(christinaReplacementKey);
            if (!PayMasterDamageCostAndCanContinue(playerIndex, 1, "克里斯蒂娜主动效果")) return CommandResult.Ok();
            AddEvent("cost", playerIndex, "克里斯蒂娜使本次主动战术无需消耗费用，改为我方主宰受到1点伤害", card);
        }
        if (rolloReturns.Length > 0)
            MoveGraveToLibraryBottom(player, rolloReturns.Select(id => player.Graveyard.First(card => card.InstanceId == id)).ToArray());
        if (sigurdReturn is not null)
            MoveGraveToLibraryBottom(player, [sigurdReturn]);
        if (card.CardType == "legion")
        {
            if (HandLegionSlotBlockReason(playerIndex, targetBattlefield, command) is { } slotError)
                return CommandResult.Reject(slotError);
            var row = command.Row.GetValueOrDefault();
            var slot = command.Slot.GetValueOrDefault();
            player.Hand.Remove(card);
            if (targetBattlefield.Field[row][slot] is { } occupyingCard)
            {
                occupyingCard.Hidden = false;
                ResetCardForPrivateZone(occupyingCard);
                CardOwner(occupyingCard, player).Graveyard.Add(occupyingCard);
                AddEvent("counter-displaced", playerIndex,
                    $"{player.Name} 打出军团并将自己覆盖的反击战术〈{occupyingCard.Name}〉置入墓地", occupyingCard);
            }
            ResetCardForFieldEntry(card);
            card.OwnerIndex ??= playerIndex;
            card.SummonRound = State.Round;
            targetBattlefield.Field[row][slot] = card;
        }
        else if (card.CardType == "artifact")
        {
            player.Hand.Remove(card);
            PlaceArtifactInRelicZone(playerIndex, card);
        }
        else
        {
            if (mistletoeRunes > 0) L12S2ZoneOps.SpendRunes(player, mistletoeRunes);
            player.Hand.Remove(card);
            player.Resolving.Add(card);
            if (!TryCommitCompositePreStackCosts(playerIndex, card, compositeDeclaration))
                return CommandResult.Reject("复合战术的发动费用已失效；未发生部分支付");
        }

        ApplyDisasterLevelOnEntry(playerIndex, card, deferTriggerUntilStackSettles: true);
        var trigger = card.CardType is "legion" or "artifact" ? "enter" : "play";
        var playerLogGroupId = $"play:{State.EventSequence + 1}";
        AddPlayerLogEvent("play", playerIndex, $"{player.Name} 打出 {card.Name}",
            playerLogGroupId, trigger, cards: card);
        if (card.CardId == "S01-0004" && targetPlayerIndex != playerIndex)
            AddPlayerPublicPlacementEvent(targetPlayerIndex, $"{card.Name}置入{targetBattlefield.Name}的战场，由{targetBattlefield.Name}控制，所有者仍为{player.Name}",
                card, playerIndex, targetPlayerIndex,
                command.Row.GetValueOrDefault(), command.Slot.GetValueOrDefault());
        if (card.CardType == "tactic" && !IsCounterTactic(card.CardId))
        {
            player.LastActiveTacticCardId = card.CardId;
            player.LastActiveTacticTurnSerial = State.TurnSerial;
        }
        ResolveOnPlayContinuousEffects(playerIndex, card, fromHand: true);
        RecalculateContinuousTroops();
        if (card.CardId == "S01-0403" && ConsumeAllGrants(player, "s2-fortune-next-uesugi"))
        {
            card.HasCharge = true;
            AddEvent("effect", playerIndex, "〈武运在天 铠甲在前〉使〈上杉谦信〉获得冲锋", card);
        }
        if (MatchesEffectiveFactionLegion(player, card, player.Faction)
            && player.NextFactionLegionDiscount > 0)
            player.NextFactionLegionDiscount = 0;
        if (MatchesEffectiveFactionLegion(player, card, "taiyangcheng") && card.DisasterLevel > 0)
            player.NextS2SunDisasterLegionDiscount = 0;
        if (card.CardType == "legion" && L12StructuredCardRules.HasFaction(player, card, "olympus")
            && player.NextS2OlympusLegionDiscount > 0)
            player.NextS2OlympusLegionDiscount = 0;
        if (card.CardType == "legion" && L12StructuredCardRules.HasFaction(player, card, "otherworld")
            && player.NextOtherworldLegionEntryDiscount > 0)
            player.NextOtherworldLegionEntryDiscount = 0;
        if (card.CardType == "legion" && player.NextLegionEntryDiscount > 0)
            player.NextLegionEntryDiscount = 0;
        if (card.CardType == "tactic" && player.FreeTacticCount > 0)
            player.FreeTacticCount--;
        // 黯陨晨星的免费分支持续整个回合，由回合切换统一清除。

        // 出牌与费用归出牌人，落位后的登场效果归目标战场控制者。
        var entryController = targetBattlefield.PlayerIndex;
        var grailEntryCandidate = card.CardType == "legion"
            ? BuildS2GrailRoundTableEntryCandidate(entryController, card)
            : null;
        var thorEntryCandidate = card.CardType == "legion"
            ? BuildThorGrantedEntryChargeCandidate(entryController, card)
            : null;
        if (HasImmediateEffect(card, trigger))
        {
            State.CheckDisasterAfterStack |= card.CardType == "legion" && State.DisasterValue > 8;
            Dictionary<string, string>? declaredData = compositeDeclaration is not null
                ? CompositeFirstSegmentData(card.CardId, compositeDeclaration)
                : L12StructuredCardRules.RequiresPreStackHandPlayTarget(card.CardId)
                    && command.Target is { Type: "legion" }
                    ? new Dictionary<string, string> { ["target"] = command.Target.InstanceId ?? string.Empty }
                    : null;
            declaredData ??= new Dictionary<string, string>();
            declaredData["playerLogGroupId"] = playerLogGroupId;
            declaredData["playerLogTiming"] = trigger;
            if (compositeDeclaration is not null && declaredData is not null)
                RecordCompositePreResponseCosts(card.CardId, compositeDeclaration, declaredData);
            var declaredTargets = compositeDeclaration is null
                ? null
                : CompositeFirstSegmentTargets(card.CardId, compositeDeclaration);
            if (card.CardType == "legion" && (thorEntryCandidate is not null || grailEntryCandidate is not null))
            {
                var entryCandidate = CreateTriggerCandidate(entryController, card, trigger, "【登场时】效果", declaredData);
                if (declaredTargets is not null)
                    entryCandidate.Data["declaredTargets"] = string.Join('|', declaredTargets);
                var candidates = new List<L12TriggerCandidate> { entryCandidate };
                if (thorEntryCandidate is not null) candidates.Add(thorEntryCandidate);
                if (grailEntryCandidate is not null) candidates.Add(grailEntryCandidate);
                QueueTriggerCandidates(candidates);
            }
            else
                QueueOrPushTriggeredEffect(entryController, card, trigger,
                    trigger == "enter" ? "【登场时】效果" : "战术效果",
                    targets: declaredTargets, data: declaredData);
        }
        else
        {
            if (player.Resolving.Remove(card))
            {
                ResetCardForPrivateZone(card);
                player.Graveyard.Add(card);
            }
            var candidates = new[] { thorEntryCandidate, grailEntryCandidate }
                .OfType<L12TriggerCandidate>().ToArray();
            if (candidates.Length > 0) QueueTriggerCandidates(candidates);
            else TrySettleScheduledDisasterIfIdle();
        }
        return CommandResult.Ok();
    }

    private static bool IsS2PromotionCard(L12CardInstance card)
        => card.Faction == "olympus" && card.CardType == "legion"
            && card.HasTrait("晋升者");

    private static readonly IReadOnlyDictionary<string, string> S2PromotionFoundationCardIds
        = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["S02-0501"] = "S02-0502",
        ["S02-0503"] = "S02-0504",
        ["S02-0505"] = "S02-0506",
        ["S02-0507"] = "S02-0508",
        ["ST05-01"] = "S02-0512",
    };

    private static string? S2PromotionFoundationCardId(string promotionCardId)
        => S2PromotionFoundationCardIds.GetValueOrDefault(promotionCardId);

    private static string S2PromotionFoundationName(L12CardInstance promoted)
        => promoted.Name.EndsWith("·晋升", StringComparison.Ordinal)
            ? promoted.Name[..^"·晋升".Length]
            : promoted.Name;

    private static L12CardInstance[] S2PromotionFoundations(L12PlayerState player, L12CardInstance promoted)
    {
        var foundationCardId = S2PromotionFoundationCardId(promoted.CardId);
        var foundationName = S2PromotionFoundationName(promoted);
        return PublicLegions(player)
            .Where(card => card.Faction == "olympus"
                && (card.CardId == foundationCardId || card.Name == foundationName)
                && !card.HasTrait("晋升者"))
            .ToArray();
    }

    private const int FreePromotionDiscount = 99;

    private static L12PromotionCost PromotionPrice(L12PlayerState player, L12CardInstance card)
    {
        var printed = S2PromotionGodPowerCost(card);
        var discount = player.NextS2PromotionGodPowerDiscount;
        var paid = Math.Max(0, printed - discount);
        var source = paid == printed ? null : discount >= FreePromotionDiscount ? "奥林匹斯 诸神巅" : "匠神锻造炉";
        return new(printed, paid, source);
    }

    private static Dictionary<string, string[]> BuildS2PromotionOptions(L12PlayerState player, L12CardInstance[] hand)
    {
        var options = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var activeGodPower = player.Morale.Count(card => card.IsGodPower && !card.Tapped);
        foreach (var promoted in hand.Where(IsS2PromotionCard))
        {
            var cost = PromotionPrice(player, promoted);
            if (cost.Paid > activeGodPower) continue;
            var foundations = S2PromotionFoundations(player, promoted);
            if (foundations.Length == 0) continue;
            promoted.PromotionCost = cost;
            options.Add(promoted.InstanceId, foundations.Select(card => card.InstanceId).ToArray());
        }
        return options;
    }

    private static int S2PromotionGodPowerCost(L12CardInstance card)
    {
        const string marker = "消耗并翻转";
        var start = card.EffectText?.IndexOf(marker, StringComparison.Ordinal) ?? -1;
        if (start < 0) return 0;
        start += marker.Length;
        var end = card.EffectText!.IndexOf("神力", start, StringComparison.Ordinal);
        return end > start && int.TryParse(card.EffectText.AsSpan(start, end - start), out var parsed)
            ? parsed
            : 0;
    }

    private CommandResult BeginS2PromotionEntry(int playerIndex, L12CardInstance promoted, L12Command command)
    {
        if (command.Choice?.StartsWith("promotion:", StringComparison.Ordinal) == true
            || command.Choice == "promotion-mode")
            return PlayS2Promotion(playerIndex, promoted, command);

        var player = State.Players[playerIndex];
        var hasFoundation = S2PromotionFoundations(player, promoted).Length > 0;
        var promotionCost = PromotionPrice(player, promoted);
        var canPromote = hasFoundation && player.Morale.Count(card => card.IsGodPower && !card.Tapped) >= promotionCost.Paid;
        var normalCost = GetPlayCost(playerIndex, promoted, useSelfDamageDiscount: false);
        var hasNormalSlot = HandLegionSlotBlockReason(playerIndex, player, command) is null;
        var canEnterNormally = hasNormalSlot && ActiveResourceCount(player) >= normalCost;

        if (!canPromote && !canEnterNormally)
            return CommandResult.Reject(hasFoundation ? "活跃士气或活跃神力不足" : "没有合法阵地或可供晋升的同名军团");
        if (canPromote && !canEnterNormally)
            return PlayS2Promotion(playerIndex, promoted, command with { Choice = "promotion-mode" });
        if (!canPromote)
            return PlayCard(playerIndex, command with { Choice = "normal-entry" });

        var data = new Dictionary<string, string>
        {
            ["cardInstanceId"] = promoted.InstanceId,
            ["row"] = command.Row!.Value.ToString(),
            ["slot"] = command.Slot!.Value.ToString(),
            ["normal"] = "普通登场",
            ["promotion"] = "晋升登场",
            ["cancel"] = "取消打出",
            ["choiceMode"] = "instant",
        };
        CreatePrompt(playerIndex, "option", $"{promoted.Name}：选择登场方式", ["cancel", "normal", "promotion"], 1, 1,
            "s2-promotion-mode", isPrivate: true,
            data: WithPromptNarrative(data,
                new(promoted.Name, $"〈{promoted.Name}〉晋升费用 · {promotionCost.Description()}",
                    "请选择登场方式。取消不扣费。",
                    L12PromptWaitingAction.EffectDecision,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["normal"] = $"支付{normalCost}士气。",
                        ["promotion"] = "选择同名军团叠放。",
                    })));
        return CommandResult.Ok();
    }

    private CommandResult PlayS2Promotion(int playerIndex, L12CardInstance promoted, L12Command command)
    {
        var player = State.Players[playerIndex];
        var foundations = S2PromotionFoundations(player, promoted);
        if (foundations.Length == 0) return CommandResult.Reject("战场上没有可供晋升的同名非【晋升者】军团");

        var foundationId = command.Choice?.StartsWith("promotion:", StringComparison.Ordinal) == true
            ? command.Choice["promotion:".Length..]
            : null;
        var cost = PromotionPrice(player, promoted);
        if (foundationId is null)
        {
            if (player.Morale.Count(card => card.IsGodPower && !card.Tapped) < cost.Paid)
                return CommandResult.Reject($"需要{cost.Paid}张活跃的神力完成晋升");
            var data = new Dictionary<string, string>
            {
                ["cardInstanceId"] = promoted.InstanceId,
                ["choiceMode"] = "instant",
                ["cancel"] = "取消晋升登场",
            };
            foreach (var candidate in foundations) AddPromptCardData(data, candidate);
            var foundationConsequences = foundations.ToDictionary(
                candidate => candidate.InstanceId,
                candidate => $"将〈{promoted.Name}〉叠放到〈{candidate.Name}〉上方，完成晋升登场。",
                StringComparer.OrdinalIgnoreCase);
            CreatePrompt(playerIndex, "friendly-target", $"{promoted.Name}：选择要叠放的同名非【晋升者】军团",
                foundations.Select(card => card.InstanceId).Append("cancel"), 1, 1,
                "s2-promotion-foundation", isPrivate: true,
                data: WithPromptNarrative(data,
                    new(promoted.Name, $"〈{promoted.Name}〉 · {cost.Description()}",
                        "选同名非【晋升者】军团叠放。取消不扣费。",
                        L12PromptWaitingAction.TargetSelection, foundationConsequences)));
            return CommandResult.Ok();
        }

        var foundation = foundations.FirstOrDefault(card => card.InstanceId == foundationId);
        if (foundation is null) return CommandResult.Reject("选择的晋升基础已不合法");
        if (!L12S2ZoneOps.Promote(player, foundation, promoted, cost.Paid, ResetCardForFieldEntry))
            return CommandResult.Reject($"需要{cost.Paid}张活跃的神力完成晋升");

        if (player.NextS2PromotionGodPowerDiscount > 0) player.NextS2PromotionGodPowerDiscount = 0;
        ApplyDisasterLevelOnEntry(playerIndex, promoted, deferTriggerUntilStackSettles: true);
        AddEvent("promotion", playerIndex, $"{player.Name}将〈{promoted.Name}〉叠放至〈{foundation.Name}〉晋升登场 {cost.Receipt()}", promoted, foundation);
        ResolveOnPlayContinuousEffects(playerIndex, promoted, fromHand: true);
        RecalculateContinuousTroops();

        var candidates = new List<L12TriggerCandidate>();
        if (HasImmediateEffect(promoted, "promotion-enter"))
            candidates.Add(CreateTriggerCandidate(playerIndex, promoted, "promotion-enter", "【晋升登场】效果"));
        if (HasImmediateEffect(promoted, "enter"))
            candidates.Add(CreateTriggerCandidate(playerIndex, promoted, "enter", "【登场时】效果"));
        if (BuildThorGrantedEntryChargeCandidate(playerIndex, promoted) is { } thorCandidate)
            candidates.Add(thorCandidate);
        if (BuildS2GrailRoundTableEntryCandidate(playerIndex, promoted) is { } grailCandidate)
            candidates.Add(grailCandidate);
        if (candidates.Count > 0)
        {
            State.CheckDisasterAfterStack |= State.DisasterValue > 8;
            QueueTriggerCandidates(candidates);
        }
        else
            TrySettleScheduledDisasterIfIdle();
        return CommandResult.Ok();
    }

    private void ApplyDisasterLevelOnEntry(int playerIndex, L12CardInstance card, bool deferTriggerUntilStackSettles)
    {
        if (!DisastersEnabled || card.CardType != "legion" || card.DisasterLevel <= 0) return;
        if (L12ActiveDisasterRules.DisasterValueLocked(State.ActiveDisaster?.CardId))
        {
            SetDisasterValue(0);
            return;
        }
        AdjustDisasterValue(card.DisasterLevel, playerIndex, "天灾值增加至 {value}");
    }

    private static bool TryParseDeclaredRuneCount(string? choice, out int count)
    {
        const string prefix = "runes:";
        count = 0;
        return choice is not null && choice.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(choice.AsSpan(prefix.Length), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out count);
    }

    private static string[] ParseRolloGraveOrder(string? choice)
    {
        if (choice?.StartsWith("rollo:", StringComparison.Ordinal) != true) return [];
        return choice["rollo:".Length..].Split('|', 2)[0]
            .Split(',', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string? ParseRolloGraveRepresentation(string? choice)
        => choice?.StartsWith("rollo:", StringComparison.Ordinal) == true
            ? choice["rollo:".Length..].Split('|', 2).Skip(1).FirstOrDefault()
            : null;

    private static bool MatchesEffectiveFactionLegion(L12PlayerState player, L12CardInstance card,
        string faction)
        => card.CardType == "legion" && L12StructuredCardRules.HasFaction(player, card, faction);

    private int GetPlayCost(int playerIndex, L12CardInstance card, bool useSelfDamageDiscount = false, int spentRunes = 0,
        int rolloReturnCount = 0)
        => GetPlayCostWithSigurdDiscount(playerIndex, card, useSelfDamageDiscount, spentRunes, rolloReturnCount,
            useSigurdDiscount: false);

    private int GetPlayCostWithSigurdDiscount(int playerIndex, L12CardInstance card, bool useSelfDamageDiscount, int spentRunes,
        int rolloReturnCount, bool useSigurdDiscount)
    {
        var player = State.Players[playerIndex];
        var counterTactic = card.CardType == "tactic" && IsCounterTactic(card.CardId);
        if (card.CardType == "tactic" && !counterTactic && L12StructuredCardRules.CurrentCostAtMost(card, 3)
            && player.UsedAbilities.Contains($"starter-christina-free-tactic:{State.TurnSerial}")) return 0;
        if (card.CardType == "tactic" && (player.FreeTacticCount > 0
            || (!counterTactic && player.UsedAbilities.Contains("ds01-free-tactic")))) return 0;
        if (counterTactic) return card.CurrentCost;
        var modifier = card.CostModifier;
        if (card.CardType == "tactic" && !IsCounterTactic(card.CardId)) modifier += player.NextActiveTacticSurcharge;
        modifier += PrintedEntryCostModifier(playerIndex, card);
        modifier += L12StructuredCardRules.HandPlayCostModifier(player, card);
        if (card.CardId == "S02-0601" && player.S2ArthurDiscountUntilTurn >= State.TurnSerial) modifier -= 3;
        if (card.CardId == "S01-0403") modifier -= 2 * GrantCount(player, "s2-fortune-next-uesugi");
        if (MatchesEffectiveFactionLegion(player, card, "asgard"))
            modifier -= GrantCount(player, "valhalla-hand-discount");
        var selfDamageRule = SelfDamageEntryDiscount(card);
        if (useSelfDamageDiscount && selfDamageRule is not null && CanPayMasterDamageCost(player, selfDamageRule.DamageAmount))
            modifier += selfDamageRule.CostAdjustment;
        if (MatchesEffectiveFactionLegion(player, card, player.Faction)
            && player.NextFactionLegionDiscount > 0)
            modifier -= player.NextFactionLegionDiscount;
        if (card.CardType == "legion") modifier -= player.NextLegionEntryDiscount;
        if (MatchesEffectiveFactionLegion(player, card, "taiyangcheng") && card.DisasterLevel > 0)
            modifier -= player.NextS2SunDisasterLegionDiscount;
        if (card.CardType == "legion" && L12StructuredCardRules.HasFaction(player, card, "olympus"))
            modifier -= player.NextS2OlympusLegionDiscount;
        if (card.CardType == "legion" && L12StructuredCardRules.HasFaction(player, card, "otherworld"))
            modifier -= player.NextOtherworldLegionEntryDiscount;
        if (card.CardType == "legion" && L12ActiveDisasterRules.HandLegionEntryCostsExtra(State.ActiveDisaster?.CardId))
            modifier++;
        if (card.CardId == "S02-0622") modifier -= Math.Max(0, spentRunes) * 2;
        if (card.CardId == "S02-0302") modifier -= Math.Clamp(rolloReturnCount, 0, 8) / 2;
        if (card.CardId == "ST03-01" && useSigurdDiscount) modifier--;
        return Math.Max(0, card.Cost + modifier);
    }

    private int PrintedEntryCostModifier(int playerIndex, L12CardInstance card)
    {
        var rule = L12StructuredCardSemantics.PrintedEntryCostRule(card.CardId);
        if (rule is null) return 0;
        var player = State.Players[playerIndex];
        return rule.Condition switch
        {
            "controller-morale-less-than-opponent" => player.Morale.Count < State.Players[OpposingLeader(playerIndex)].Morale.Count
                ? rule.Adjustment : 0,
            "grave-faction-legions-per-threshold" when rule.Threshold > 0 && rule.Faction is not null
                => CountGraveFactionLegions(player, rule.Faction) / rule.Threshold * rule.Adjustment,
            "friendly-field-legion-count" => PublicLegions(player).Count() * rule.Adjustment,
            "controller-hp-at-most" => player.Hp <= rule.Threshold ? rule.Adjustment : 0,
            "controller-field-card-absent" when rule.ReferenceCardId is not null
                => PublicLegions(player).Any(target => target.CardId == rule.ReferenceCardId) ? 0 : rule.Adjustment,
            "named-legions-left-this-turn" => player.TombNamedLegionsLeftThisTurn * rule.Adjustment,
            _ => 0,
        };
    }

    private CommandResult SetCounterTactic(int playerIndex, L12CardInstance card, L12Command command)
    {
        if (command.Row != 1 || command.Slot is null or < 0 || command.Slot >= BoardColumns) return CommandResult.Reject("反击战术必须覆盖在后排阵地");
        var player = State.Players[playerIndex];
        var slot = command.Slot.Value;
        var occupant = player.Field[1][slot];
        if (!CanUseEntrySlot(playerIndex, player, 1, slot))
            return CommandResult.Reject("阵地已被占用");
        var freeFromDisaster = L12ActiveDisasterRules.CounterTacticsAreFree(State.ActiveDisaster?.CardId);
        var freeFromEffect = !freeFromDisaster && player.FreeTacticCount > 0;
        var cost = CounterTacticPlacementCost(player);
        if (ActiveResourceCount(player) < cost) return CommandResult.Reject("覆盖反击战术需要消耗 2 张活跃士气");
        var paymentChoice = EnsurePlayResourcePaymentChoice(playerIndex, card, command, cost);
        if (paymentChoice is not null) return paymentChoice;
        var paid = command.CardInstanceIds is not null
            ? TryConsumeSelectedResources(player, cost, command.CardInstanceIds)
            : TryConsumeMorale(player, cost);
        if (!paid) return CommandResult.Reject("选择的支付资源已失效或数量不正确");
        player.Hand.Remove(card);
        if (occupant is not null)
        {
            var old = occupant;
            old.Hidden = false;
            ResetCardForPrivateZone(old);
            CardOwner(old, player).Graveyard.Add(old);
            AddEvent("counter-replaced", playerIndex, $"{old.Name} 被新的反击战术顶替并置入墓地", old);
        }
        ResetCardForFieldEntry(card);
        card.Hidden = true;
        card.OwnerIndex ??= playerIndex;
        card.SetRound = State.Round;
        card.SummonRound = State.Round;
        player.Field[1][slot] = card;
        if (freeFromEffect) player.FreeTacticCount--;
        AddEvent("counter-set", playerIndex, $"{player.Name} 在后排覆盖 1 张反击战术");
        return CommandResult.Ok();
    }

    private string? HandLegionSlotBlockReason(int actor, L12PlayerState battlefield, L12Command command)
    {
        if (command.Row is null or < 0 or > 1 || command.Slot is null or < 0 || command.Slot >= BoardColumns)
            return "请选择合法阵地";
        if (command.Row == 1 && L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId))
            return "《腐秽大地》持续期间后排无法放置军团";
        return CanUseEntrySlot(actor, battlefield, command.Row.Value, command.Slot.Value) ? null : "阵地已被占用";
    }

    private bool CanUseEntrySlot(int actor, L12PlayerState battlefield, int row, int slot)
        => battlefield.Field[row][slot] is not { } occupant
           || CanReplaceOwnCoveredCounter(actor, battlefield, row, occupant);

    private IEnumerable<int> AvailableCounterSlots(L12PlayerState player)
        => Enumerable.Range(0, player.Field[1].Length).Where(slot => CanUseEntrySlot(player.PlayerIndex, player, 1, slot));

    private bool CanReplaceOwnCoveredCounter(int actingPlayerIndex, L12PlayerState battlefield,
        int row, L12CardInstance? occupant)
        => battlefield.PlayerIndex == actingPlayerIndex
           && row == 1
           && occupant is { Hidden: true }
           && IsCounterTactic(occupant.CardId)
           && CardOwner(occupant, battlefield).PlayerIndex == actingPlayerIndex;

    private CommandResult? EnsurePlayResourcePaymentChoice(int playerIndex, L12CardInstance card, L12Command command, int cost,
        IReadOnlyCollection<string>? excludedResourceIds = null, int temporaryMoraleReserve = 0)
    {
        if (cost <= 0 || command.CardInstanceIds is not null) return null;
        var player = State.Players[playerIndex];
        if (!NeedsManualOrdinaryResourcePayment(player, cost, excludedResourceIds, temporaryMoraleReserve)) return null;
        CreateResourcePaymentPrompt(playerIndex, cost, "play-morale-choice", null, new Dictionary<string, string>
        {
            ["cardInstanceId"] = card.InstanceId,
            ["row"] = command.Row?.ToString() ?? string.Empty,
            ["slot"] = command.Slot?.ToString() ?? string.Empty,
            ["baseChoice"] = command.Choice ?? "normal-cost",
            ["targetPlayerIndex"] = (command.TargetPlayerIndex ?? playerIndex).ToString(),
            ["targetInstanceId"] = command.Target?.InstanceId ?? string.Empty,
        }, excludedResourceIds, temporaryMoraleReserve, allowCancel: true);
        return CommandResult.Ok();
    }

    private void AddAttackBuffPlayerLog(int playerIndex, L12CardInstance attacker, string auditText,
        string sourceName, string outcomeLabel, L12CardInstance? source = null,
        string actionLabel = "触发 进攻加兵力")
    {
        if (!State.AttackBuffLogProtocolEnabled)
        {
            AddEvent("effect", playerIndex, auditText, attacker);
            return;
        }

        var semantic = new L12PlayerLogSemantic(actionLabel, outcomeLabel,
            source?.InstanceId, sourceName, attacker.InstanceId, attacker.Name);
        if (source is null || source.InstanceId == attacker.InstanceId)
            AddSemanticPlayerLogEvent("effect", playerIndex, auditText, semantic, attacker);
        else
            AddSemanticPlayerLogEvent("effect", playerIndex, auditText, semantic, source, attacker);
    }

    private CommandResult Attack(int playerIndex, L12Command command)
    {
        if (!CanAct(playerIndex)) return CommandResult.Reject("只能在自己的主要阶段进攻");
        if (command.Target is null) return CommandResult.Reject("缺少进攻目标");
        var attacker = FindOnField(State.Players[playerIndex], command.CardInstanceId, out var row, out _);
        if (attacker is null || !ControlsFieldCard(playerIndex, attacker)) return CommandResult.Reject("请选择自己控制的进攻军团");
        if (L12StructuredCardRules.CannotAttack(attacker, row)) return CommandResult.Reject("该军团不能进攻");
        if (!CanAttackFromRow(attacker, row)) return CommandResult.Reject("该军团在当前位置无法进攻");
        if (attacker.Tapped) return CommandResult.Reject("休整军团不能进攻");
        if (attacker.Hidden) return CommandResult.Reject("隐匿军团需先翻回正面");
        if (!TryValidateAttackTarget(playerIndex, attacker, row, command.Target,
                out var attackTarget, out var isRanged, out var attackError))
            return CommandResult.Reject(attackError);
        var defender = State.Players[OpposingLeader(playerIndex)];

        if (L12StructuredCardRules.RequiresStarterDisasterAttackDiscard(State.ActiveDisaster?.CardId, attacker))
        {
            var selected = command.CardInstanceIds?.ToArray();
            if (selected is null)
            {
                if (State.Players[playerIndex].Hand.Count == 0)
                    return CommandResult.Reject("当前天灾持续期间，手牌为空时不能发动进攻");
                return BeginStarterDisasterAttackDiscard(playerIndex, attacker, command.Target);
            }
            if (selected.Length != 1 || State.Players[playerIndex].Hand.All(card => card.InstanceId != selected[0]))
                return CommandResult.Reject("选择的进攻弃牌费用已失效");
            var discarded = State.Players[playerIndex].Hand.First(card => card.InstanceId == selected[0]);
            MoveHandToGrave(State.Players[playerIndex], discarded.InstanceId, causedByEffect: false);
            AddEvent("cost", playerIndex, "色欲之罪使进攻方弃置1张手牌", attacker, discarded);
        }

        // Crossing this point commits the attack. Rest the legion and consume
        // its attack count once before publishing any attack-time event so
        // every event snapshot in this authority transaction observes the
        // same rested attacker. Prompts and validation above this boundary
        // remain cancellable without paying either cost.
        attacker.Tapped = true;
        attacker.AttacksThisTurn++;
        var combatId = $"combat-{State.EventSequence + 1}";
        var committedAttackerTroops = attacker.CurrentTroops;
        var committedDefenderTroops = attackTarget?.CurrentTroops;

        if (L12ActiveDisasterRules.HighTroopsAttackRollsDice(State.ActiveDisaster?.CardId) && attacker.Troops > 2000)
        {
            var thunderRoll = _random.Next(1, 7);
            AddEvent("dice", playerIndex, $"〈雷霆天怒〉：{attacker.Name}进攻时掷骰结果为 {thunderRoll}", attacker);
            if (thunderRoll <= 2)
            {
                AddPlayerCombatEvent("attack-ended", playerIndex,
                    $"〈雷霆天怒〉使{attacker.Name}转为休整，进攻结束",
                    new(combatId, "attack-aborted", "aborted", "thunder-roll-failed",
                        attacker.InstanceId, attackTarget?.InstanceId,
                        committedAttackerTroops, committedDefenderTroops),
                    attackTarget is null ? [attacker] : [attacker, attackTarget]);
                AttachPlayerCardStateTransitionToLastEvent("attack-ended", attacker,
                    fromTapped: false, toTapped: true);
                return CommandResult.Ok();
            }
        }

        var combatProfile = L12StructuredCardRules.CombatProfile(attacker, row);
        var attackNoLoss = combatProfile.HasAttackNoLoss
            || attacker.AttackNoLossUntilTurn >= State.TurnSerial
            || attacker.NextAttackNoLossUses > 0;
        if (attacker.NextAttackNoLossUses > 0) attacker.NextAttackNoLossUses--;
        var temporaryAttackerTroopsBonus = 0;
        var actualAttackerTroopsBonus = 0;
        if (combatProfile.AttackTroopsSetValue is { } setAttackTroops)
        {
            // Set the attack base, retaining only the already materialized, unconsumed
            // signed continuous layers. Their source and damage ledgers stay intact.
            var continuousModifier = attacker.ContinuousTroopsModifier;
            var setCurrentTroops = setAttackTroops + continuousModifier;
            temporaryAttackerTroopsBonus = setCurrentTroops - attacker.Troops;
            attacker.Troops = setCurrentTroops;
            var auditText = $"{attacker.Name}位于后排，本次进攻兵力视为{setAttackTroops}";
            var outcomeLabel = $"本次进攻兵力变为{attacker.CurrentTroops}";
            if (continuousModifier != 0)
            {
                var signedModifier = continuousModifier > 0
                    ? $"+{continuousModifier}"
                    : continuousModifier.ToString(System.Globalization.CultureInfo.InvariantCulture);
                auditText += $"，计入持续修正{signedModifier}后为{attacker.CurrentTroops}";
                outcomeLabel += $"（基值{setAttackTroops}，持续修正{signedModifier}）";
            }
            AddSemanticPlayerLogEvent("effect", playerIndex,
                auditText,
                new("触发 进攻时效果", outcomeLabel,
                    attacker.InstanceId, attacker.Name, attacker.InstanceId, attacker.Name), attacker);
        }
        var factionAttackBonus = ApplyS1FactionAttackPassives(playerIndex, attacker, row);
        temporaryAttackerTroopsBonus += factionAttackBonus;
        actualAttackerTroopsBonus += Math.Max(0, factionAttackBonus);
        int tenkaBonus = TenkaAttackBonus(State.Players[playerIndex], attacker, row);
        if (tenkaBonus > 0)
        {
            temporaryAttackerTroopsBonus += tenkaBonus;
            actualAttackerTroopsBonus += tenkaBonus;
            attacker.Troops += tenkaBonus;
            AddAttackBuffPlayerLog(playerIndex, attacker,
                $"天下布武使{attacker.Name}本次前排进攻兵力+{tenkaBonus}", "天下布武",
                $"〈{attacker.Name}〉本次前排进攻兵力+{tenkaBonus}");
        }
        int susanoBonus = SusanoAttackBonus(State.Players[playerIndex], attacker, row);
        if (susanoBonus > 0)
        {
            temporaryAttackerTroopsBonus += susanoBonus;
            actualAttackerTroopsBonus += susanoBonus;
            attacker.Troops += susanoBonus;
            var susanoo = State.AttackBuffLogProtocolEnabled
                ? CreateActiveMasterSource(State.Players[playerIndex], $"master-{playerIndex}")
                : null;
            AddAttackBuffPlayerLog(playerIndex, attacker,
                $"须佐之男使 {attacker.Name} 本次前排进攻兵力 +{susanoBonus}", "须佐之男",
                $"〈{attacker.Name}〉本次前排进攻兵力+{susanoBonus}", susanoo);
        }
        if (attacker.TsukuyomiFrontMoveBonusTurn == State.TurnSerial
            && attacker.TsukuyomiFrontMoveBonusCount > 0)
        {
            var tsukuyomiBonus = attacker.TsukuyomiFrontMoveBonusCount * 1000;
            temporaryAttackerTroopsBonus += tsukuyomiBonus;
            actualAttackerTroopsBonus += tsukuyomiBonus;
            attacker.Troops += tsukuyomiBonus;
            var tsukuyomi = State.AttackBuffLogProtocolEnabled
                ? CreateActiveMasterSource(State.Players[playerIndex], $"master-{playerIndex}")
                : null;
            AddAttackBuffPlayerLog(playerIndex, attacker,
                $"月读使{attacker.Name}本次进攻兵力+{tsukuyomiBonus}", "月读",
                $"〈{attacker.Name}〉本次进攻兵力+{tsukuyomiBonus}", tsukuyomi);
        }
        if (attacker.AttackOnlyTroopsBonusUntilTurn == State.TurnSerial && attacker.AttackOnlyTroopsBonus != 0)
        {
            temporaryAttackerTroopsBonus += attacker.AttackOnlyTroopsBonus;
            actualAttackerTroopsBonus += Math.Max(0, attacker.AttackOnlyTroopsBonus);
            attacker.Troops += attacker.AttackOnlyTroopsBonus;
            var signedBonus = attacker.AttackOnlyTroopsBonus > 0
                ? $"+{attacker.AttackOnlyTroopsBonus}"
                : attacker.AttackOnlyTroopsBonus.ToString(System.Globalization.CultureInfo.InvariantCulture);
            AddAttackBuffPlayerLog(playerIndex, attacker,
                $"〈{attacker.Name}〉本次进攻兵力+{attacker.AttackOnlyTroopsBonus}", attacker.Name,
                $"〈{attacker.Name}〉本次进攻兵力{signedBonus}", attacker,
                attacker.AttackOnlyTroopsBonus > 0 ? "触发 进攻加兵力" : "触发 进攻兵力修正");
        }
        var masterDamage = CalculateMasterAttackDamage(attacker);
        var kagutsuchiCandidate = BuildStarterKagutsuchiCandidate(playerIndex, attacker);
        var hasPrintedAttackerAttackTiming = HasImmediateEffect(attacker, "attack");
        var hasAttackerAttackTiming = hasPrintedAttackerAttackTiming || kagutsuchiCandidate is not null;
        State.PendingDefense = new L12PendingDefense
        {
            CombatId = combatId,
            AttackerPlayer = playerIndex,
            AttackerInstanceId = attacker.InstanceId,
            Target = command.Target,
            Stage = hasAttackerAttackTiming
                ? L12CombatStage.AttackerAttackTiming
                : L12CombatStage.DefenderAttackTiming,
            IsRanged = isRanged,
            RangedNoLoss = combatProfile.HasRangedNoLoss,
            AttackNoLoss = attackNoLoss,
            SureHit = attacker.HasSureHit
                || (attackTarget is not null && HasActiveSureHitKeyword(attacker)),
            MasterDamage = masterDamage.Total,
            DeclaredDisasterMasterDamageBonus = masterDamage.DisasterBonus,
            TemporaryAttackerTroopsBonus = temporaryAttackerTroopsBonus,
            ActualAttackerTroopsBonus = State.TimedTroopsReductionAbsorptionProtocolEnabled ? actualAttackerTroopsBonus : null,
            GrantedAttackerTroopsBonus = State.TimedTroopsReductionAbsorptionProtocolEnabled ? actualAttackerTroopsBonus : null,
        };
        State.Phase = L12Phase.Defense;
        if (attackTarget is null)
            AddPlayerCombatEvent("attack", playerIndex,
                $"{State.Players[playerIndex].Name}【{attacker.Name}】{attacker.CurrentTroops} vs {defender.Name}【{defender.MasterName}】血量{Math.Max(0, defender.Hp)}",
                new(State.PendingDefense.CombatId, "attack", "declared", null,
                    attacker.InstanceId, null, attacker.CurrentTroops), attacker);
        else
            AddPlayerCombatEvent("attack", playerIndex,
                $"{State.Players[playerIndex].Name}【{attacker.Name}】{attacker.CurrentTroops} vs {defender.Name}【{attackTarget.Name}】{attackTarget.CurrentTroops}",
                new(State.PendingDefense.CombatId, "attack", "declared", null,
                    attacker.InstanceId, attackTarget.InstanceId, attacker.CurrentTroops, attackTarget.CurrentTroops),
                attacker, attackTarget);
        AttachPlayerCardStateTransitionToLastEvent("attack", attacker,
            fromTapped: false, toTapped: true);
        if (hasAttackerAttackTiming)
        {
            if (kagutsuchiCandidate is not null)
            {
                var candidates = new List<L12TriggerCandidate>();
                if (hasPrintedAttackerAttackTiming)
                {
                    var attackCandidates = BuildAttackPublicTriggerCandidates(playerIndex, attacker, "attack",
                        "进攻方【进攻时】效果", targets: null, data: null);
                    if (attackCandidates is null)
                        candidates.Add(CreateTriggerCandidate(playerIndex, attacker, "attack",
                            "进攻方【进攻时】效果"));
                    else
                        candidates.AddRange(attackCandidates);
                }
                candidates.Add(kagutsuchiCandidate);
                QueueTriggerCandidates(candidates);
            }
            else if (L12CompositeEffectPlans.RequiresTriggerDeclaration(attacker.CardId, "attack"))
                QueueTriggerCandidates([
                    CreateTriggerCandidate(playerIndex, attacker, "attack", "进攻方【进攻时】效果")
                ]);
            else
                QueueOrPushTriggeredEffect(playerIndex, attacker, "attack", "进攻方【进攻时】效果");
        }
        else
            AdvanceCombatTimelineIfIdle();
        return CommandResult.Ok();
    }

    private bool TryValidateAttackTarget(int playerIndex, L12CardInstance attacker, int row,
        L12AttackTarget target, out L12CardInstance? attackTarget, out bool isRanged, out string error)
    {
        attackTarget = null;
        isRanged = false;
        error = string.Empty;
        // User ruling 2026-12-04: a paid ranged ability (攻城投石车/养由基) waives the
        // summon-turn restriction for the back-row legion it may now reach.  The master and
        // front-row branches keep their existing semantics untouched.
        if (attacker.SummonRound >= State.Round && !attacker.HasCharge
            && !(target.Type == "master" && (attacker.CanAttackMasterOnSummonUntilTurn == State.TurnSerial
                || attacker.CanAttackBackAndMasterUntilTurn == State.TurnSerial))
            && !(target.Type == "legion" && attacker.CanAttackLegionsOnSummonUntilTurn == State.TurnSerial)
            && !(CanAttackBackFromBackRow(attacker) && IsBackRowLegionTarget(playerIndex, target)))
        {
            error = "刚登场的军团不能进攻";
            return false;
        }

        return TryValidateAttackTargetEligibility(playerIndex, attacker, row, target,
            out attackTarget, out isRanged, out error);
    }

    // Target eligibility is independent of the attacker's summon-turn permission.
    // Actual attack commands must still pass TryValidateAttackTarget first.
    private bool TryValidateAttackTargetEligibility(int playerIndex, L12CardInstance attacker, int row,
        L12AttackTarget target, out L12CardInstance? attackTarget, out bool isRanged, out string error)
    {
        attackTarget = null;
        isRanged = false;
        error = string.Empty;

        var defender = State.Players[OpposingLeader(playerIndex)];
        if (target.Type == "master")
            return CanAttackMasterTarget(playerIndex, attacker, row, defender, out error);
        if (target.Type != "legion")
        {
            error = "无效进攻目标";
            return false;
        }

        var card = FindOnField(defender, target.InstanceId, out var targetRow, out _);
        if (card is null || card.Hidden || !IsFieldLegion(card)) error = "目标不是可进攻军团";
        else if (L12StructuredCardRules.CannotBeAttacked(card, targetRow)) error = $"活跃的〈{card.Name}〉无法被进攻";
        else if (L12ActiveDisasterRules.ActiveFrontRowUnattackable(State.ActiveDisaster?.CardId) && targetRow == 0 && !card.Tapped)
            error = "〈迷雾绝境〉生效时不可进攻处于活跃状态的前排军团";
        else if (IsProtectedByRestedAmakine(defender, card)) error = "休整的阿麦金使活跃的试炼军团不可被进攻";
        else if (row == 1 && targetRow != 0 && !CanAttackBackFromBackRow(attacker))
            error = "后排远程军团只能进攻对方前排";
        else if (row == 0 && targetRow == 1 && !HasRangeInPosition(attacker, row))
            error = "近战军团无法进攻对方后排";
        else
        {
            isRanged = row == 1 || targetRow == 1;
            // 〈风暴乱象〉的正确持续效果只限制远程军团：非远程身份的军团经临时/前排限定射程
            // 发起的远程进攻不受阻断（2026-09-22 用户裁定，印刷卡文带远程图标）。
            if (isRanged && L12ActiveDisasterRules.RangedLegionsCannotRangedAttack(State.ActiveDisaster?.CardId)
                && L12StructuredCardRules.IsRangedLegion(attacker, row))
                error = "〈风暴乱象〉生效时远程军团无法发动远程进攻";
            else if (isRanged && L12StructuredCardRules.CombatProfile(card, targetRow).CannotBeRanged)
                error = "目标无法被远程进攻";
            else if (HasEffectiveFrontTaunt(defender) && !HasS1Taunt(card, targetRow))
                error = "对方前排存在带有挑衅的军团";
        }
        if (!string.IsNullOrEmpty(error)) return false;
        attackTarget = card;
        return true;
    }

    private static bool HasRangeInPosition(L12CardInstance card, int row)
        => L12StructuredCardRules.CombatProfile(card, row).HasRangeBonus;

    private bool CanAttackBackFromBackRow(L12CardInstance card)
        => card.CanAttackBackAndMasterUntilTurn == State.TurnSerial || card.CanAttackBackUntilTurn == State.TurnSerial;

    private bool IsBackRowLegionTarget(int playerIndex, L12AttackTarget target)
    {
        if (target.Type != "legion") return false;
        var defender = State.Players[OpposingLeader(playerIndex)];
        return FindOnField(defender, target.InstanceId, out var targetRow, out _) is not null && targetRow == 1;
    }

    private static bool HasFrontRowLowTroopMasterProtection(L12PlayerState defender, int attackerTroops)
        => defender.Field[0].Any(card => card is not null && !card.Hidden && IsFieldLegion(card)
            && L12StructuredCardRules.ProtectsMasterFromTroops(card, 0, attackerTroops));

    private bool HasMandatoryDisasterLegionTarget(int playerIndex, L12CardInstance attacker, int row, L12PlayerState defender)
    {
        for (var targetRow = 0; targetRow < 2; targetRow++)
        for (var slot = 0; slot < defender.Field[targetRow].Length; slot++)
        {
            var target = defender.Field[targetRow][slot];
            if (target is null) continue;
            // Summon sickness does not erase a mandatory target, but target
            // protection, range and taunt remain the same as a real attack.
            // The literal legion branch cannot recurse into master validation.
            if (TryValidateAttackTargetEligibility(playerIndex, attacker, row,
                    new L12AttackTarget("legion", target.InstanceId), out _, out _, out _))
                return true;
        }
        return false;
    }

    private static bool CanAttackFromRow(L12CardInstance card, int row)
        => row == 0 || (row == 1 && HasRangeInPosition(card, row));

    private int CalculateMasterAttackDamageBeforeDisasterBonus(L12CardInstance attacker)
    {
        var damage = 1 + (L12StructuredCardSemantics.HasEffectiveStrongAttack(attacker) ? 1 : 0);
        if (attacker.CardId == "S02-0607" && attacker.GawainMasterDamageBonusUntilTurn == State.TurnSerial)
            damage += attacker.GawainMasterDamageBonus;
        if (attacker.MasterAttackDamageBonusUntilTurn == State.TurnSerial)
            damage += attacker.MasterAttackDamageBonus;
        return damage;
    }

    private int CalculateMasterAttackDisasterBonus(L12CardInstance attacker)
        => L12ActiveDisasterRules.DisasterLegionMasterDamageBonus(State.ActiveDisaster?.CardId)
           && attacker.DisasterLevel > 0
            ? 1
            : 0;

    private (int Total, int DisasterBonus) CalculateMasterAttackDamage(L12CardInstance attacker)
    {
        var disasterBonus = CalculateMasterAttackDisasterBonus(attacker);
        return (CalculateMasterAttackDamageBeforeDisasterBonus(attacker) + disasterBonus,
            disasterBonus);
    }

    private static int ResolveDeclaredMasterAttackDisasterBonus(L12PendingDefense pending)
        // 旧 V2 的 null 表示既有规则已经声明的整值；不得用当前天灾状态重算历史事实。
        => pending.DeclaredDisasterMasterDamageBonus is { } declaredBonus
            ? Math.Clamp(declaredBonus, 0, 1)
            : 0;

    private bool HasEffectiveFrontTaunt(L12PlayerState defender)
        => !L12ActiveDisasterRules.TauntSuppressed(State.ActiveDisaster?.CardId)
            && !defender.UsedAbilities.Contains($"starter-taunt-disabled:{State.TurnSerial}")
            && defender.Field[0].Any(card => card is { Hidden: false } && HasS1Taunt(card, 0));

    private bool CanAttackMasterTarget(int playerIndex, L12CardInstance attacker, int row,
        L12PlayerState defender, out string error)
    {
        error = string.Empty;
        if (defender.MasterCannotBeAttackedUntilTurn >= State.TurnSerial)
            error = "对方主宰当前不能被进攻";
        else if (L12StructuredCardRules.CombatProfile(attacker, row).CannotAttackMaster)
            error = "此军团无法进攻主宰";
        else if (attacker.CardId == "S01-0212" && State.Players[playerIndex].MasterId == "S02-02M1")
            error = "奈芙蒂斯使我方陵墓守卫无法进攻主宰";
        else if (HasFrontRowLowTroopMasterProtection(defender, attacker.Troops))
            error = "对方前排军团使主宰无法被兵力不高于2000的军团进攻";
        else if (L12ActiveDisasterRules.MasterUnattackableByTroopsAtMost2000(State.ActiveDisaster?.CardId) && attacker.Troops <= 2000)
            error = "〈迷雾绝境〉生效时兵力不高于2000的军团无法进攻主宰";
        else if (L12ActiveDisasterRules.MustAttackLegionBeforeMaster(State.ActiveDisaster?.CardId)
                 && HasMandatoryDisasterLegionTarget(playerIndex, attacker, row, defender))
            error = "〈暴怒之罪〉生效时必须优先进攻范围内的对方军团";
        // 〈风暴乱象〉同样阻断远程军团经效果许可（扩展射程/天灾许可）从后排对主宰的远程进攻。
        else if (row != 0 && L12ActiveDisasterRules.RangedLegionsCannotRangedAttack(State.ActiveDisaster?.CardId)
                 && L12StructuredCardRules.IsRangedLegion(attacker, row))
            error = "〈风暴乱象〉生效时远程军团无法发动远程进攻";
        else
        {
            var disasterAllowsBackMaster = State.Players[playerIndex].UsedAbilities.Contains("ds01-back-master")
                && HasRangeInPosition(attacker, row);
            if (row != 0 && !disasterAllowsBackMaster
                && attacker.CanAttackMasterOnSummonUntilTurn != State.TurnSerial
                && attacker.CanAttackBackAndMasterUntilTurn != State.TurnSerial)
                error = "后排远程军团不能进攻主宰";
            else if (HasEffectiveFrontTaunt(defender))
                error = "对方前排存在带有挑衅的军团";
        }
        return error.Length == 0;
    }

    private CommandResult ResolveDefense(int playerIndex, L12Command command)
    {
        var pending = State.PendingDefense;
        if (State.Phase != L12Phase.Defense || pending is null || pending.Stage != L12CombatStage.DefenseChoice)
            return CommandResult.Reject("当前没有待选择的抵挡或支援");
        if (State.EffectStack.Count > 0 || State.PendingPrompts.Count > 0) return CommandResult.Reject("进攻响应仍在结算");
        if (SameSide(playerIndex, pending.AttackerPlayer)) return CommandResult.Reject("进攻方不能代替防守方结算");
        if (TryAbortCombatAtSafeBoundary(pending, playerIndex)) return CommandResult.Ok();
        var attackerPlayer = State.Players[pending.AttackerPlayer];
        var defender = State.Players[playerIndex];
        var attacker = CombatAttacker(attackerPlayer, pending.AttackerInstanceId);
        if (attacker is null) return CommandResult.Ok();

        var blockIds = pending.Target.Type == "master" ? command.CardInstanceIds ?? [] : [];
        var supportIds = pending.Target.Type == "legion"
            ? (command.CardInstanceIds?.Count > 0 ? command.CardInstanceIds
                : string.IsNullOrWhiteSpace(command.SupportInstanceId) ? [] : [command.SupportInstanceId])
            : [];
        var validation = ValidateDefenseChoice(playerIndex, pending, attacker, blockIds, supportIds);
        if (!validation.Accepted) return validation;

        if (State.Variant is not null)
        {
            if (pending.DefendingSeat is not null) return CommandResult.Reject("防御已声明");
            pending.DefendingSeat = playerIndex;
        }
        var declaredDefense = pending.Target.Type == "master" ? blockIds.Count > 0 : supportIds.Count > 0;
        if (declaredDefense)
        {
            QueueAuthorityEvent("defense", playerIndex, attacker,
                pending.Target.Type == "master" ? $"{defender.Name}声明抵挡" : $"{defender.Name}声明支援",
                subjectPlayer: playerIndex, targetInstanceId: pending.Target.InstanceId, causedByEffect: false,
                data: new Dictionary<string, string>
                {
                    ["action"] = pending.Target.Type == "master" ? "block" : "support",
                    ["blockIds"] = string.Join('|', blockIds),
                    ["supportIds"] = string.Join('|', supportIds),
                });
            return CommandResult.Ok();
        }

        return ResolveDefenseCore(playerIndex, blockIds, supportIds, forceInvalid: false);
    }

    private CommandResult ValidateDefenseChoice(int playerIndex, L12PendingDefense pending, L12CardInstance attacker,
        IReadOnlyList<string> blockIds, IReadOnlyList<string> supportIds)
    {
        var defender = State.Players[playerIndex];
        if (pending.Target.Type == "master")
        {
            if (pending.SureHit && blockIds.Count > 0) return CommandResult.Reject("必中进攻无法被抵挡");
            if (blockIds.Count != blockIds.Distinct().Count()) return CommandResult.Reject("抵挡卡牌重复");
            var cards = defender.Hand.Where(card => blockIds.Contains(card.InstanceId) && card.CardType == "legion").ToList();
            if (cards.Count != blockIds.Count) return CommandResult.Reject("只能弃置手牌中的军团");
            if (cards.Count > 0 && cards.Sum(card => card.Troops) < EffectiveAttackValue(pending, attacker))
                return CommandResult.Reject("弃置军团总兵力不足");
            return CommandResult.Ok();
        }

        if (supportIds.Count == 0) return CommandResult.Ok();
        if (pending.SureHit) return CommandResult.Reject("必中进攻无法被支援");
        if (supportIds.Count != supportIds.Distinct(StringComparer.OrdinalIgnoreCase).Count())
            return CommandResult.Reject("支援军团不能重复选择");
        var target = FindOnField(defender, pending.Target.InstanceId, out var targetRow, out var targetSlot);
        if (target is null) return CommandResult.Reject("进攻目标已经离场");
        if (targetRow != 0 || defender.BackRowCannotSupport
            || L12StructuredCardRules.CannotReceiveBackRowSupport(target, targetRow))
            return CommandResult.Reject("该军团不能获得后排支援");
        var supporters = new List<L12CardInstance>();
        foreach (var supportId in supportIds)
        {
            var support = FindOnField(defender, supportId, out var supportRow, out var supportSlot);
            if (support is null || !ControlsFieldCard(playerIndex, support) || !IsFieldLegion(support) || supportRow != 1)
                return CommandResult.Reject("只能选择我方后排军团进行支援");
            if (supportSlot != targetSlot && !L12StructuredCardRules.HasCooperativeSupport(support, supportRow))
                return CommandResult.Reject("非同列后排军团必须具有协防");
            if (L12StructuredCardRules.CannotSupport(support, supportRow))
                return CommandResult.Reject($"〈{support.Name}〉当前无法支援");
            supporters.Add(support);
        }
        if (target.Troops + supporters.Sum(card => card.Troops) < EffectiveAttackValue(pending, attacker))
            return CommandResult.Reject("支援后合计兵力仍不足");
        return CommandResult.Ok();
    }

    private bool HasLegalLegionSupport(L12PendingDefense pending)
    {
        if (pending.Target.Type != "legion" || pending.SureHit) return false;
        var defender = State.Players[DefendingSeat(pending)];
        var attacker = CombatAttacker(State.Players[pending.AttackerPlayer], pending.AttackerInstanceId);
        var target = FindOnField(defender, pending.Target.InstanceId, out var targetRow, out var targetSlot);
        if (attacker is null || target is null || targetRow != 0 || defender.BackRowCannotSupport
            || L12StructuredCardRules.CannotReceiveBackRowSupport(target, targetRow)) return false;
        var supporters = defender.Field[1]
            .Where(card => card is not null && IsFieldLegion(card)
                && !L12StructuredCardRules.CannotSupport(card, 1))
            .Cast<L12CardInstance>()
            .Where(card => FindOnField(defender, card.InstanceId, out var row, out var slot) is not null
                && (slot == targetSlot || L12StructuredCardRules.HasCooperativeSupport(card, row)))
            .ToArray();
        return supporters.Length > 0
            && target.Troops + supporters.Sum(card => card.Troops) >= EffectiveAttackValue(pending, attacker);
    }

    private bool AutoResolveLegionDefenseWithoutSupport()
    {
        var pending = State.PendingDefense;
        if (pending is null || pending.Stage != L12CombatStage.DefenseChoice
            || pending.Target.Type != "legion" || HasLegalLegionSupport(pending)) return false;
        AddEvent("support-skipped", DefendingSeat(pending), "没有可进行支援的军团，跳过支援选择");
        ResolveDefenseCore(DefendingSeat(pending), [], [], forceInvalid: false);
        return true;
    }

    private CommandResult ResolveDefenseCore(int playerIndex, IReadOnlyList<string> declaredBlockIds,
        IReadOnlyList<string> declaredSupportIds, bool forceInvalid)
    {
        var pending = State.PendingDefense;
        if (State.Phase != L12Phase.Defense || pending is null
            || pending.Stage is not (L12CombatStage.DefenseChoice or L12CombatStage.CombatDamage))
            return CommandResult.Reject("当前没有待结算进攻");
        if (TryAbortCombatAtSafeBoundary(pending, playerIndex)) return CommandResult.Ok();
        var attackerPlayer = State.Players[pending.AttackerPlayer];
        var defender = State.Players[playerIndex];
        var attacker = CombatAttacker(attackerPlayer, pending.AttackerInstanceId);
        if (attacker is null) return CommandResult.Ok();

        pending.DeclaredBlockIds.Clear();
        pending.DeclaredBlockIds.AddRange(declaredBlockIds);
        pending.DeclaredSupportIds.Clear();
        pending.DeclaredSupportIds.AddRange(declaredSupportIds);
        pending.DeclaredSupportId = declaredSupportIds.FirstOrDefault();
        if (!forceInvalid)
        {
            var revalidation = ValidateDefenseChoice(playerIndex, pending, attacker, declaredBlockIds, declaredSupportIds);
            if (!revalidation.Accepted)
            {
                forceInvalid = true;
                AddPlayerCombatEvent("defense-invalid", playerIndex,
                    "本次抵挡或支援已无法继续，未支付额外费用",
                    new(pending.CombatId, "defense-invalid",
                        declaredSupportIds.Count > 0 ? "invalid-support" : "invalid-block", "choice-unavailable"));
            }
        }
        pending.ForceInvalidDefense = forceInvalid;
        pending.Stage = L12CombatStage.CombatDamage;
        if (pending.Target.Type == "master")
        {
            var ids = forceInvalid ? [] : declaredBlockIds;
            var cards = defender.Hand.Where(card => ids.Contains(card.InstanceId) && card.CardType == "legion").ToList();
            pending.Stage = L12CombatStage.AttackerAfterAttack;
            var masterHpBefore = DamageCapacity(defender);
            if (cards.Count == 0)
            {
                var disasterBonus = ResolveDeclaredMasterAttackDisasterBonus(pending);
                DamageMasterWithDeclaredDisasterBonusFromCard(playerIndex, pending.MasterDamage, $"{attacker.Name}的进攻",
                    pending.AttackerPlayer, neutralSource: false, combatDamage: true,
                    declaredDisasterMasterDamageBonus: disasterBonus, declaredSourceCard: attacker);
                if (L12VerifiedAtomicPrograms.Find(attacker.CardId, "after-damage") is not null
                    && State.Phase != L12Phase.GameOver)
                    QueueTriggerCandidates([
                        CreateTriggerCandidate(pending.AttackerPlayer, attacker, "after-damage",
                            "【对主宰造成伤害时】效果")
                    ]);
            }
            foreach (var card in cards)
            {
                defender.Hand.Remove(card);
                ResetCardForPrivateZone(card);
                defender.Graveyard.Add(card);
            }
            var actualMasterDamage = Math.Max(0, masterHpBefore - DamageCapacity(defender));
            AddPlayerCombatEvent("defense", playerIndex, cards.Count == 0
                ? $"{defender.Name} 的主宰受到 {actualMasterDamage} 点伤害"
                : $"{defender.Name} 弃置 {cards.Count} 张军团抵挡",
                new(pending.CombatId, "defense", cards.Count == 0 ? "unblocked" : "blocked",
                    null, pending.AttackerInstanceId, pending.Target.InstanceId,
                    MasterDamage: cards.Count == 0 ? actualMasterDamage : null), cards.ToArray());
            AdvanceCombatTimelineIfIdle();
            return CommandResult.Ok();
        }

        var target = FindOnField(defender, pending.Target.InstanceId, out var targetRow, out _);
        if (target is null)
        {
            TryAbortCombatAtSafeBoundary(pending, playerIndex);
            return CommandResult.Ok();
        }

        var supportIds = forceInvalid ? [] : declaredSupportIds;
        if (supportIds.Count > 0)
        {
            var supporters = supportIds.Select(id => FindOnField(defender, id, out _, out _))
                .Where(card => card is not null).Cast<L12CardInstance>().ToArray();
            if (supporters.Length > 0)
            {
                pending.Stage = L12CombatStage.AttackerAfterAttack;
                // 支援者自身以阵亡离场，故会建立其【阵亡时】；但不写入本次交战的
                // Defeated*InstanceId，也不产生战斗击杀来源，进攻军团不得触发【击杀时】。
                foreach (var support in supporters) RemoveFromFieldWithCause(defender, support, true, "作为支援军团阵亡",
                    leaveKind: L12FieldLeaveKind.Defeat, defeatCause: L12DefeatCause.Combat);
                AddPlayerCombatEvent("support", playerIndex, $"{string.Join('、', supporters.Select(card => card.Name))}联合支援{target.Name}，支援者阵亡；交战双方不损兵且不产生击杀",
                    new(pending.CombatId, "support", "supported", null,
                        attacker.InstanceId, target.InstanceId),
                    supporters.Append(target).Append(attacker).ToArray());
                AdvanceCombatTimelineIfIdle();
                return CommandResult.Ok();
            }
        }

        var targetTroops = target.Troops;
        var attackValue = EffectiveAttackValue(pending, attacker);
        var targetProfile = L12StructuredCardRules.CombatProfile(target, targetRow);
        var rangedDamageAdjustment = pending.IsRanged
            ? targetProfile.IncomingRangedCombatDamageAdjustment
            : 0;
        var defenderDamage = Math.Max(0, attackValue + rangedDamageAdjustment);
        if (defenderDamage < attackValue)
            AddSemanticPlayerLogEvent("effect", defender.PlayerIndex,
                $"{target.Name}受到远程进攻，使最终战斗伤害由 {attackValue} 降为 {defenderDamage}",
                new("触发 远程伤害修正", $"受到的本次战斗伤害 {attackValue}→{defenderDamage}",
                    target.InstanceId, target.Name, target.InstanceId, target.Name), target, attacker);
        else if (defenderDamage > attackValue)
            AddSemanticPlayerLogEvent("effect", defender.PlayerIndex,
                $"{target.Name}受到远程进攻，使最终战斗伤害由 {attackValue} 增为 {defenderDamage}",
                new("触发 远程伤害修正", $"受到的本次战斗伤害 {attackValue}→{defenderDamage}",
                    target.InstanceId, target.Name, target.InstanceId, target.Name), target, attacker);
        var attackerTakesDamage = !pending.AttackNoLoss && !(pending.IsRanged && pending.RangedNoLoss);
        if (targetTroops - defenderDamage <= 0
            && TryOfferCombatLethalReplacement(defender, target, pending)) return CommandResult.Ok();
        if (attackerTakesDamage && attacker.Troops - targetTroops <= 0
            && TryOfferCombatLethalReplacement(attackerPlayer, attacker, pending)) return CommandResult.Ok();

        var targetReplaced = pending.LethalReplacementDecisions.GetValueOrDefault(target.InstanceId);
        var attackerReplaced = pending.LethalReplacementDecisions.GetValueOrDefault(attacker.InstanceId);
        string? substituteDefenderDeath = null;
        string? substituteAttackerDeath = null;
        if (targetReplaced && pending.LethalReplacementSubstitutes.GetValueOrDefault(target.InstanceId) is { } targetSubstitute)
        {
            var kind = CardLethalSubstitutionKind(defender, target);
            if (!TryApplyCardLethalSubstitution(defender, target, kind, targetSubstitute,
                    "本次致命进攻", deferFieldDeath: true, out substituteDefenderDeath,
                    defeatCause: L12DefeatCause.Combat))
            {
                targetReplaced = false;
                pending.LethalReplacementDecisions[target.InstanceId] = false;
            }
        }
        if (attackerReplaced && pending.LethalReplacementSubstitutes.GetValueOrDefault(attacker.InstanceId) is { } attackerSubstitute)
        {
            var kind = CardLethalSubstitutionKind(attackerPlayer, attacker);
            if (!TryApplyCardLethalSubstitution(attackerPlayer, attacker, kind, attackerSubstitute,
                    "本次致命进攻", deferFieldDeath: true, out substituteAttackerDeath,
                    defeatCause: L12DefeatCause.Combat))
            {
                attackerReplaced = false;
                pending.LethalReplacementDecisions[attacker.InstanceId] = false;
            }
        }
        if (!targetReplaced)
        {
            RecordReportValue(pending.AttackerPlayer, legion: Math.Min(Math.Max(0, targetTroops), defenderDamage));
            L12DerivedStats.ApplyTroopsDamage(target, defenderDamage);
        }
        if (attackerTakesDamage && !attackerReplaced)
        {
            RecordReportValue(defender.PlayerIndex, legion: Math.Min(Math.Max(0, attacker.Troops), Math.Max(0, targetTroops)));
            if (pending.ActualAttackerTroopsBonus is { } actualBonus)
            {
                var remaining = L12DerivedStats.ApplyTroopsDamage(attacker, targetTroops, actualBonus);
                pending.TemporaryAttackerTroopsBonus -= actualBonus - remaining;
                pending.ActualAttackerTroopsBonus = remaining;
            }
            else pending.TemporaryAttackerTroopsBonus = L12DerivedStats.ApplyTroopsDamage(attacker, targetTroops,
                pending.TemporaryAttackerTroopsBonus);
        }

        var defenderDefeated = target.Troops <= 0 && RemoveFromFieldWithCause(defender, target, true, "阵亡（等待触发完成后进入墓地）",
            queueDeathTrigger: false, bypassLethalReplacement: true, deferGraveyard: true,
            defeatCause: L12DefeatCause.Combat);
        var attackerDefeated = attacker.Troops <= 0 && RemoveFromFieldWithCause(attackerPlayer, attacker, true,
            "阵亡（等待触发完成后进入墓地）", queueDeathTrigger: false,
            bypassLethalReplacement: true, deferGraveyard: true, defeatCause: L12DefeatCause.Combat);
        if (defenderDefeated) pending.DefeatedDefenderInstanceId = target.InstanceId;
        else if (substituteDefenderDeath is not null) pending.DefeatedDefenderInstanceId = substituteDefenderDeath;
        var targetDefeated = defenderDefeated;
        if (attackerDefeated) pending.DefeatedAttackerInstanceId = attacker.InstanceId;
        else if (substituteAttackerDeath is not null) pending.DefeatedAttackerInstanceId = substituteAttackerDeath;
        defenderDefeated |= substituteDefenderDeath is not null;
        attackerDefeated |= substituteAttackerDeath is not null;
        pending.Stage = defenderDefeated
            ? L12CombatStage.KillTriggers
            : attackerDefeated
                ? L12CombatStage.DefenderKillTriggers
                : L12CombatStage.AttackerAfterAttack;
        AddPlayerCombatEvent("combat", playerIndex, pending.AttackNoLoss || pending.IsRanged && pending.RangedNoLoss
            ? $"进攻无损：防守军团承受 {defenderDamage} 点战斗伤害，进攻军团不减损"
            : $"进攻者以 {attackValue} 点进攻值造成 {defenderDamage} 点战斗伤害；防守军团以当前兵力 {targetTroops} 反击",
            new(pending.CombatId, "combat", targetDefeated ? "defeated" : "not-defeated", null,
                attacker.InstanceId, target.InstanceId, attackValue, targetTroops),
            attacker, target);
        AdvanceCombatTimelineIfIdle();
        return CommandResult.Ok();
    }

    private bool TryOfferCombatLethalReplacement(L12PlayerState controller, L12CardInstance card, L12PendingDefense pending)
    {
        // The bool value records the outcome; false is still a final decision for this combat lethal event.
        if (pending.LethalReplacementDecisions.ContainsKey(card.InstanceId)) return false;
        if (TryOfferImmortalOrPayment(controller, card, "combat-lethal-replacement", "本次致命进攻"))
            return true;
        if (TryApplyLakeLadySwordReplacement(controller, card, "致命进攻"))
        {
            pending.LethalReplacementDecisions[card.InstanceId] = true;
            return false;
        }
        if (TryOfferCardLethalSubstitution(controller, card, "combat-lethal-replacement", "本次致命进攻"))
            return true;
        if (!CanUseAchillesLethalReplacement(controller, card)) return false;
        CreatePrompt(controller.PlayerIndex, "optional",
            $"〈{card.Name}〉即将阵亡，是否消耗并翻转1神力，代替承受本次致命进攻？",
            ["yes", "no"], 1, 1, "combat-lethal-replacement", isPrivate: false,
            data: WithPromptNarrative(
                new Dictionary<string, string>
                {
                    ["cardInstanceId"] = card.InstanceId,
                    ["preservedTroops"] = card.Troops.ToString(),
                    ["preservedTapped"] = card.Tapped ? "true" : "false",
                    ["yes"] = "发动致命代替",
                    ["no"] = "不发动",
                },
                new(card.Name, $"〈{card.Name}〉即将因本次进攻阵亡，你可以消耗并翻转1神力代替承受这个致命结果。",
                    "请选择是否发动；不发动将继续结算原致命进攻。",
                    L12PromptWaitingAction.LethalReplacement,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["yes"] = "消耗并翻转1神力，保留当前兵力与活跃/休整状态，代替本次阵亡。",
                        ["no"] = "不发动致命代替，继续结算原致命进攻。",
                    })));
        return true;
    }

    private void ResolveCombatLethalReplacement(int playerIndex, L12Prompt prompt, string choice)
    {
        var pending = State.PendingDefense;
        if (pending is null) return;
        var player = State.Players[playerIndex];
        var cardId = prompt.Data.GetValueOrDefault("cardInstanceId");
        var card = FindOnField(player, cardId, out _, out _);
        if (card is null) return;
        if (pending.LethalReplacementDecisions.ContainsKey(card.InstanceId))
        {
            // A recovered duplicate prompt cannot reverse an already persisted yes/no decision.
            player.UsedAbilities.Remove(PendingCardLethalSubstitutionKey(card));
            ResolveDefenseCore(DefendingSeat(pending), pending.DeclaredBlockIds,
                pending.DeclaredSupportIds, pending.ForceInvalidDefense);
            return;
        }
        if (prompt.Data.ContainsKey("replacementKind"))
        {
            var appliedSubstitution = ResolveCombatCardLethalSubstitution(player, card, pending, prompt, choice);
            pending.LethalReplacementDecisions[card.InstanceId] = appliedSubstitution;
            ResolveDefenseCore(DefendingSeat(pending), pending.DeclaredBlockIds,
                pending.DeclaredSupportIds, pending.ForceInvalidDefense);
            return;
        }
        if (choice == SwordChoice)
        {
            pending.LethalReplacementDecisions[card.InstanceId] =
                TryApplyLakeLadySwordReplacement(player, card, "致命进攻");
            ResolveDefenseCore(DefendingSeat(pending), pending.DeclaredBlockIds,
                pending.DeclaredSupportIds, pending.ForceInvalidDefense);
            return;
        }
        var applied = choice == "yes" && CanUseAchillesLethalReplacement(player, card)
            && L12S2ZoneOps.ConsumeAndFlipGodPower(player, 1);
        pending.LethalReplacementDecisions[card.InstanceId] = applied;
        if (applied)
        {
            player.UsedAbilities.Add(AchillesReplacementKey(card));
            card.Troops = int.Parse(prompt.Data["preservedTroops"]);
            card.Tapped = prompt.Data["preservedTapped"] == "true";
            AddSemanticPlayerLogEvent("replacement", playerIndex,
                $"{card.Name}消耗并翻转1神力，代替承受致命进攻并保持当时状态",
                new("触发 致命代替", "消耗并翻转1神力，未阵亡且保持原状态",
                    card.InstanceId, card.Name, card.InstanceId, card.Name), card);
        }
        ResolveDefenseCore(DefendingSeat(pending), pending.DeclaredBlockIds,
            pending.DeclaredSupportIds, pending.ForceInvalidDefense);
    }

    private void BeginPiercingAttack(int playerIndex, L12CardInstance attacker)
    {
        var player = State.Players[playerIndex];
        if (State.Phase == L12Phase.GameOver
            || FindOnField(player, attacker.InstanceId, out var row, out _) is null) return;
        var opponent = State.Players[OpposingLeader(playerIndex)];
        if (!CanAttackMasterTarget(playerIndex, attacker, row, opponent, out var error))
        {
            AddEvent("effect-failed", playerIndex, $"{attacker.Name}的贯穿进攻失败：{error}", attacker);
            return;
        }
        if (State.PendingDefense is { } parentCombat)
            State.SuspendedCombatContexts.Add(parentCombat);
        var masterDamage = CalculateMasterAttackDamage(attacker);
        State.PendingDefense = new L12PendingDefense
        {
            CombatId = $"combat-{State.EventSequence + 1}",
            AttackerPlayer = playerIndex,
            AttackerInstanceId = attacker.InstanceId,
            Target = new L12AttackTarget("master"),
            Stage = L12CombatStage.DefenderAttackTiming,
            SureHit = attacker.HasSureHit,
            MasterDamage = masterDamage.Total,
            DeclaredDisasterMasterDamageBonus = masterDamage.DisasterBonus,
            ActualAttackerTroopsBonus = State.TimedTroopsReductionAbsorptionProtocolEnabled ? 0 : null,
            GrantedAttackerTroopsBonus = State.TimedTroopsReductionAbsorptionProtocolEnabled ? 0 : null,
            // 贯穿卡文只排除本次【进攻时】效果；防守方响应、抵挡、伤害和【进攻后】时间线仍照常推进。
            SuppressAttackTriggers = true,
        };
        State.Phase = L12Phase.Defense;
        AddPlayerCombatEvent("piercing", playerIndex,
            $"贯穿：{attacker.Name}以剩余兵力{attacker.CurrentTroops}对{opponent.Name}的主宰发动1次进攻；此次进攻不触发【进攻时】效果",
            new(State.PendingDefense.CombatId, "attack", "declared", null,
                attacker.InstanceId, null, attacker.CurrentTroops),
            attacker);
        AdvanceCombatTimelineIfIdle();
    }

    private CommandResult Move(int playerIndex, L12Command command)
    {
        if (!CanAct(playerIndex)) return CommandResult.Reject("只能在自己的主要阶段位移");
        if (command.Row is null or < 0 or > 1 || command.Slot is null or < 0 || command.Slot >= BoardColumns) return CommandResult.Reject("目标阵地无效");
        var player = State.Players[playerIndex];
        var card = FindOnField(player, command.CardInstanceId, out var sourceRow, out var sourceSlot);
        if (!ControlsFieldCard(playerIndex, card)) return CommandResult.Reject("不能移动队友控制的牌");
        if (card is null || !IsFieldLegion(card) || card.Tapped || card.Hidden) return CommandResult.Reject("只能移动活跃且未覆盖的军团");
        var targetRow = command.Row.GetValueOrDefault();
        var targetSlot = command.Slot.GetValueOrDefault();
        if (OrdinaryMoveDestinationUnavailableReason(player, sourceRow, sourceSlot, targetRow, targetSlot) is { } destinationError)
            return CommandResult.Reject(destinationError);
        var hasFreeMove = HasFreeOrdinaryMove(player, card, sourceRow, targetRow, out var freeMoveKey);
        // Paying must not rest the legion whose ordinary movement requires it to stay active.
        string[] excludedResources = [card.InstanceId];
        if (!hasFreeMove && command.CardInstanceIds is null && NeedsManualOrdinaryResourcePayment(player, 1, excludedResources))
        {
            CreateResourcePaymentPrompt(playerIndex, 1, "move-morale-choice", null, new Dictionary<string, string>
            {
                ["cardInstanceId"] = card.InstanceId,
                ["row"] = targetRow.ToString(),
                ["slot"] = targetSlot.ToString(),
            }, excludedResourceIds: excludedResources);
            return CommandResult.Ok();
        }
        if (!hasFreeMove && !(command.CardInstanceIds is not null
            ? TryConsumeSelectedResources(player, 1, command.CardInstanceIds, excludedResources)
            : player.MasterMoraleWaiverCredit > 0
                ? TryConsumeMorale(player, 1, allowTombGuards: false)
                : TryConsumeSelectedResources(player, 1,
                    SelectAutomaticOrdinaryResourcePaymentIds(player, 1, excludedResources), excludedResources)))
            return CommandResult.Reject("移动需要消耗 1 张活跃士气");
        player.Field[sourceRow][sourceSlot] = null;
        player.Field[targetRow][targetSlot] = card;
        card.LastMovedTurn = State.TurnSerial;
        if (freeMoveKey is not null) player.UsedAbilities.Remove(freeMoveKey);
        AddPlayerBattlefieldMovementEvent("move", playerIndex, $"{card.Name} 移动至相邻阵地",
            new([BattlefieldMovementFact(card, playerIndex, sourceRow, sourceSlot, targetRow, targetSlot)]), card);
        RecordLegionMovement(playerIndex, card, sourceRow, targetRow);
        return CommandResult.Ok();
    }

    private CommandResult CavalryMove(int playerIndex, L12Command command)
    {
        if (CavalryMoveTimingUnavailableReason(playerIndex) is { } timingReason)
            return CommandResult.Reject(timingReason);
        if (command.Row is null or < 0 or > 1 || command.Slot is null or < 0 || command.Slot >= BoardColumns) return CommandResult.Reject("目标阵地无效");
        var player = State.Players[playerIndex];
        var card = FindOnField(player, command.CardInstanceId, out var sourceRow, out var sourceSlot);
        if (!ControlsFieldCard(playerIndex, card)) return CommandResult.Reject("不能移动队友控制的牌");
        if (card is null) return CommandResult.Reject("只能令我方战场军团进行骑兵位移");
        if (CavalryMoveSourceUnavailableReason(player, card, sourceRow) is { } unavailable)
            return CommandResult.Reject(unavailable);
        var targetRow = command.Row.Value;
        var targetSlot = command.Slot.Value;
        if (!IsLegalCavalryMoveDestination(player, targetRow, targetSlot))
            return CommandResult.Reject(L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId) && targetRow == 1
                ? "〈腐秽大地〉持续期间无法位移至后排"
                : "目标阵地已占用");
        player.Field[sourceRow][sourceSlot] = null;
        player.Field[targetRow][targetSlot] = card;
        card.LastMovedTurn = State.TurnSerial;
        card.LastCavalryMoveTurn = State.TurnSerial;
        AddPresentationBattlefieldMovementEventById("move", playerIndex, $"{card.Name} 发动骑兵位移",
            NativeCavalryMovePresentation(card.CardId)?.SceneId,
            new([BattlefieldMovementFact(card, playerIndex, sourceRow, sourceSlot, targetRow, targetSlot)]), card);
        RecordLegionMovement(playerIndex, card, sourceRow, targetRow);
        return CommandResult.Ok();
    }

    private void RevertPendingCombatTroopsModifiers(L12PendingDefense pending, L12CardInstance? attacker)
    {
        RetireCombatTroopsAbsorptions(pending, attacker);
        if (attacker is not null && pending.TemporaryAttackerTroopsBonus != 0)
            attacker.Troops -= pending.TemporaryAttackerTroopsBonus;
        pending.TemporaryAttackerTroopsBonus = 0;
        if (pending.ActualAttackerTroopsBonus is not null) pending.ActualAttackerTroopsBonus = 0;
    }

    private CommandResult FlipHidden(int playerIndex, string? instanceId)
    {
        return CommandResult.Reject("隐匿后的覆盖卡不能作为军团主动翻回");
    }

    private CommandResult ActivateAbility(int playerIndex, L12Command command)
    {
        if (!CanAct(playerIndex)) return CommandResult.Reject("只能在自己的主要阶段发动主动效果");
        return BeginActiveAbility(playerIndex, command);
    }
}
