namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    // 只有回收段要求【奥林匹斯】。登场段在声明和结算时都只查手牌、墓地。
    private static IEnumerable<L12CardInstance> DivinityEntryCandidates(L12PlayerState player)
        => player.Hand.Concat(player.Graveyard).Where(card => card.CardType == "legion"
            && L12StructuredCardRules.CurrentCostAtMost(card, 4));

    private CommandResult? TryBeginS2RemainingAbility(int playerIndex, L12CardInstance source, string ability)
    {
        var player = State.Players[playerIndex];
        switch (ability)
        {
            case "thorHammerRevive" when source.CardId == "S02-0301":
            {
                if (L12StructuredCardSemantics.MasterAbilityGateFailureReason(
                        player, source.CardId, ability) is { } masterGateReason)
                    return CommandResult.Reject(masterGateReason);
                if (!player.Graveyard.Contains(source))
                    return CommandResult.Reject("〈雷神之锤〉必须位于我方墓地");
                var otherGraveCards = player.Graveyard.Where(card => card.InstanceId != source.InstanceId && CanEnterHandOrLibrary(card))
                    .ToArray();
                var slots = EmptySlots(player).ToList();
                if (otherGraveCards.Sum(L12StructuredCardRules.StarterGraveCardCopies) < 3 || slots.Count == 0)
                    return CommandResult.Reject("需要墓地中其他卡牌合计能视为3张，且战场存在空位");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    GraveCostSelectionStep(player, "雷神之锤：依次选择合计视为3张、返回牌库底部的其他墓地卡牌",
                        "graveCost", otherGraveCards, required: 3),
                    new L12ActivationSelectionStep { Kind = "slot", Text = "雷神之锤：预先选择活跃登场的位置", ValidChoices = slots },
                ]);
            }
            case "wukongTransform" when source.CardId == "S02-01M1":
            {
                if (!CanDeployStoredWukong(player, out var deploymentError))
                    return CommandResult.Reject(deploymentError);
                if (!EmptySlots(player).Any(slot => slot.StartsWith("0:", StringComparison.Ordinal)))
                    return CommandResult.Reject("我方前排没有空位");
                if (player.Morale.Count < 2) return CommandResult.Reject("至少需要返还2张士气");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep
                    {
                        Kind = "active-target",
                        DeclarationKey = "returnCost",
                        Text = "孙悟空：选择返还2至8张士气",
                        ValidChoices = player.Morale.Select(card => card.InstanceId).ToList(),
                        MinChoose = 2,
                        MaxChoose = Math.Min(8, player.Morale.Count),
                        IsCostSelection = true,
                        IsResponsePresentationTarget = false,
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "slot",
                        DeclarationKey = "entrySlot",
                        Text = "孙悟空：预先选择前排活跃登场位置",
                        ValidChoices = EmptySlots(player)
                            .Where(slot => slot.StartsWith("0:", StringComparison.Ordinal)).ToList(),
                        MinChoose = 1,
                        MaxChoose = 1,
                    },
                ]);
            }
            case "thorCharge" when source.CardId == "S02-03M1":
                if (player.Hp > 3) return CommandResult.Reject("我方主宰血量需要不高于3");
                return CommitActiveAbility(playerIndex, source, ability, null);
            case "divinityFlipMorale" when source.CardId == "S02-05D1":
                if (!player.Morale.Any(card => CanFlipMoraleToGodPower(card)))
                    return CommandResult.Reject("没有可翻转的士气");
                return CommitActiveAbility(playerIndex, source, ability, null);
            case "divinityPower" when source.CardId == "S02-05D1":
                return TryBeginPublicActiveDeclaration(playerIndex, source, ability);
            case "divinityFreePromotion" when source.CardId == "S02-05D1":
                if (player.MasterTapped) return CommandResult.Reject("诸神巅必须为活跃状态");
                return CommitActiveAbility(playerIndex, source, ability, null);
            case "artemisBuff" when source.CardId == "S02-05M1":
            {
                var targets = PublicLegions(player).Where(card => L12StructuredCardRules.HasFaction(player, card, "olympus"))
                    .Select(card => card.InstanceId).ToList();
                if (targets.Count == 0) return CommandResult.Reject("没有【奥林匹斯】军团");
                var payment = new List<string>();
                var unavailable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (player.Morale.Any(card => card.IsGodPower && !card.Tapped)) payment.Add("pay:god-power");
                else unavailable["pay:god-power"] = "没有活跃神力";
                if (player.Hand.Count > 0) payment.Add("pay:discard");
                else unavailable["pay:discard"] = "没有可弃置的手牌";
                if (payment.Count == 0) return CommandResult.Reject("没有可支付的神力或手牌");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep
                    {
                        Kind = "option", DeclarationKey = "paymentMode", Text = "阿尔忒弥斯：选择支付方式",
                        ValidChoices = payment, DisplayChoices = ["pay:god-power", "pay:discard", "skip"],
                        DisabledChoiceReasons = unavailable, UiPattern = "effect-decision",
                        ChoiceLabels = new()
                        {
                            ["pay:god-power"] = "消耗1神力",
                            ["pay:discard"] = "弃置1张手牌",
                            ["skip"] = "取消发动",
                        },
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "hand-card", DeclarationKey = "discardCost", Text = "阿尔忒弥斯：选择弃置的1张手牌",
                        ValidChoices = player.Hand.Select(card => card.InstanceId).ToList(), RequiredDeclaredChoice = "pay:discard",
                        IsCostSelection = true,
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "field-legion", DeclarationKey = "buffTarget", Text = "阿尔忒弥斯：选择我方1张【奥林匹斯】军团",
                        ValidChoices = targets,
                        IsResponsePresentationTarget = true,
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "option", DeclarationKey = "buffMode", Text = "阿尔忒弥斯：选择获得强攻或震击",
                        ValidChoices = ["buff:strong", "buff:shock"],
                        ChoiceLabels = new() { ["buff:strong"] = "本回合获得强攻", ["buff:shock"] = "本回合获得震击" },
                    },
                ]);
            }
            case "hippolytaRevive" when source.CardId == "S02-0510":
            {
                if (source.Tapped) return CommandResult.Reject("希波吕忒必须为活跃状态");
                var grave = HippolytaReviveCandidates(player).Select(card => card.InstanceId).ToList();
                if (player.Hand.Count == 0 || grave.Count == 0)
                    return CommandResult.Reject("需要手牌、墓地中费用不高于4的【奥林匹斯】军团和空战场位置");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep { Kind = "hand-card", Text = "希波吕忒：选择弃置1张手牌", ValidChoices = player.Hand.Select(card => card.InstanceId).ToList(), IsCostSelection = true },
                    PublicActiveStep("grave-card", "entryCard", "选择墓地1张费用不高于4的【奥林匹斯】军团", grave),
                    PublicActiveStep("effect-entry-battlefield", "entryBattlefield", "选择该军团登场的战场",
                        ["dynamic"], referenceKey: "entryCard"),
                    PublicActiveStep("effect-entry-slot", "entrySlot", "选择该军团活跃登场的位置",
                        ["dynamic"], referenceKey: "entryCard"),
                ]);
            }
            default:
                return null;
        }
    }

    private CommandResult? TryCommitS2RemainingAbility(int playerIndex, L12CardInstance source, string ability,
        string? target, string onceKey)
    {
        var player = State.Players[playerIndex];
        switch (ability)
        {
            case "thorHammerRevive" when source.CardId == "S02-0301":
            {
                var declared = SplitDeclared(target);
                var slot = declared.SingleOrDefault(value => EmptySlots(player).Contains(value));
                if (L12StructuredCardSemantics.MasterAbilityGateFailureReason(
                        player, source.CardId, ability) is not null
                    || !player.Graveyard.Contains(source) || slot is null
                    || !L12StructuredCardRules.TryResolveGraveCostDeclaration(player,
                        declared.Where(value => value != slot), 3, string.Empty, legionOnly: false,
                        out var costs, out _)
                    || costs.Any(card => card.InstanceId == source.InstanceId))
                    return CommandResult.Reject("墓地卡牌或可用战场位置已失效");
                MoveGraveToLibraryBottom(player, costs);
                RecordLimitedActiveAbilityUse(player, source, ability);
                PushEffect(playerIndex, source, "active", "主动效果",
                    data: new Dictionary<string, string> { ["ability"] = ability, ["slot"] = slot });
                return CommandResult.Ok();
            }
            case "wukongTransform" when source.CardId == "S02-01M1":
            {
                var declared = SplitDeclared(target);
                if (declared.Length is < 3 or > 9) return CommandResult.Reject("需要选择2至8张士气和1个前排位置");
                var slot = declared[^1];
                var ids = declared[..^1];
                if (ids.Length is < 2 or > 8 || ids.Distinct().Count() != ids.Length)
                    return CommandResult.Reject("需要选择2至8张士气");
                var cards = ids.Select(id => player.Morale.FirstOrDefault(card => card.InstanceId == id)).ToArray();
                if (cards.Any(card => card is null)) return CommandResult.Reject("选择的士气已失效");
                if (!EmptySlots(player).Contains(slot, StringComparer.OrdinalIgnoreCase)
                    || !slot.StartsWith("0:", StringComparison.Ordinal))
                    return CommandResult.Reject("声明的前排位置已失效");
                if (!ReturnSelectedMorale(player, cards.Cast<L12MoraleCard>().ToArray()))
                    return CommandResult.Reject("选择的士气已失效");
                // The returned payment is still the master's declared transform effect;
                // Li Mu observes the same four-or-more return fact as other masters.
                RegisterMasterEffectMoraleReturn(playerIndex, source, cards.Length);
                RecordLimitedActiveAbilityUse(player, source, ability);
                var compositeDeclared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["returnCost"] = [.. ids], ["entrySlot"] = [slot],
                };
                var data = CompositeFirstSegmentData("active:S02-01M1:wukongTransform", compositeDeclared);
                data["ability"] = ability;
                data["count"] = ids.Length.ToString();
                data["slot"] = slot;
                PushEffect(playerIndex, source, "active", "主宰效果", data: data);
                AddEvent("cost", playerIndex, $"孙悟空返还{ids.Length}张士气作为变身效果的发动费用", source);
                return CommandResult.Ok();
            }
            case "thorCharge" when source.CardId == "S02-03M1":
                if (player.Hp > 3 || !TryConsumeMorale(player, 2)) return CommandResult.Reject("需要主宰血量不高于3且消耗2士气");
                RecordLimitedActiveAbilityUse(player, source, ability);
                PushEffect(playerIndex, source, "active", "主宰效果", data: new Dictionary<string, string> { ["ability"] = ability });
                return CommandResult.Ok();
            case "divinityFlipMorale" when source.CardId == "S02-05D1":
                RecordLimitedActiveAbilityUse(player, source, ability);
                BeginPreResponseMoraleFlipTargetChoice(playerIndex, source, ability);
                return CommandResult.Ok();
            case "divinityPower" when source.CardId == "S02-05D1":
            {
                var declared = SplitDeclared(target);
                if (declared.Length == 0 || declared[0] is not ("mode:recover" or "mode:damage"))
                    return CommandResult.Reject("诸神巅的效果声明不完整");
                var data = new Dictionary<string, string> { ["ability"] = ability, ["mode"] = declared[0] };
                if (declared[0] == "mode:damage")
                {
                    if (declared.Length != 7 || declared.Skip(1).Any(id => id != "mode:none"
                            && DeclaredEnemyTarget(playerIndex, id) is null)
                        || PublicLegions(State.Players[1 - playerIndex]).Any() && declared.Skip(1).Any(id => id == "mode:none"))
                        return CommandResult.Reject("诸神巅的伤害目标声明已失效");
                    data["targets"] = string.Join('|', declared.Skip(1));
                }
                else
                {
                    var recover = declared.Length >= 3
                        ? player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[1]
                            && L12StructuredCardRules.HasFaction(player, card, "olympus")
                            && CanEnterHandOrLibrary(card))
                        : null;
                    var noEntry = declared.Length == 3 && declared[2] == "mode:none";
                    var entry = declared.Length == 5
                        ? DivinityEntryCandidates(player).FirstOrDefault(card => card.InstanceId == declared[2])
                        : null;
                    if (recover is null || !noEntry && (entry is null
                            || !IsDeclaredEntrySlotLegal(player, entry, declared[3], declared[4])))
                        return CommandResult.Reject("诸神巅的回收卡牌或登场声明已失效");
                    data["recover"] = recover.InstanceId;
                    if (entry is not null)
                    {
                        data["entry"] = entry.InstanceId;
                        data["slot"] = declared[4];
                    }
                    var compositeDeclaration = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["recoverCard"] = [recover.InstanceId],
                        ["entryMode"] = [entry is null ? "mode:none" : "mode:entry"],
                    };
                    if (entry is not null)
                    {
                        compositeDeclaration["entryCard"] = [entry.InstanceId];
                        compositeDeclaration["entryBattlefield"] = [declared[3]];
                        compositeDeclaration["entrySlot"] = [declared[4]];
                    }
                    data = CompositeFirstSegmentData("active:S02-05D1:divinityRecover", compositeDeclaration);
                    data["ability"] = ability;
                    data["mode"] = declared[0];
                }
                if (declared[0] == "mode:damage")
                    DeclarePresentationBranch(data, "divinity-power", "mode", declared[0]);
                if (!L12S2ZoneOps.ConsumeAndFlipGodPower(player, 2))
                    return CommandResult.Reject("需要2张活跃的神力");
                RecordLimitedActiveAbilityUse(player, source, ability);
                PushEffect(playerIndex, source, "active", "主神效果", data: data);
                return CommandResult.Ok();
            }
            case "divinityFreePromotion" when source.CardId == "S02-05D1":
                if (player.MasterTapped) return CommandResult.Reject("诸神巅必须为活跃状态");
                player.MasterTapped = true;
                PushEffect(playerIndex, source, "active", "主神效果", data: new Dictionary<string, string> { ["ability"] = ability });
                return CommandResult.Ok();
            case "artemisBuff" when source.CardId == "S02-05M1":
            {
                var declared = SplitDeclared(target);
                if (declared.Length < 3) return CommandResult.Reject("阿尔忒弥斯的支付、目标和效果选择不完整");
                var index = 0;
                var paymentMode = declared[index++];
                var discardId = paymentMode == "pay:discard" && index < declared.Length ? declared[index++] : null;
                if (index + 2 != declared.Length) return CommandResult.Reject("阿尔忒弥斯的支付、目标和效果选择不完整");
                var targetId = declared[index++];
                var buffMode = declared[index];
                if (buffMode is not ("buff:strong" or "buff:shock")) return CommandResult.Reject("赋予能力选择不合法");
                var legion = FindOnField(player, targetId, out _, out _);
                if (legion is null || legion.Hidden || !IsFieldLegion(legion)
                    || !L12StructuredCardRules.HasFaction(player, legion, "olympus")) return CommandResult.Reject("目标已不合法");
                L12CardInstance? discarded = null;
                if (paymentMode == "pay:god-power")
                {
                    if (!L12S2ZoneOps.ConsumeGodPower(player, 1)) return CommandResult.Reject("需要1张活跃神力");
                }
                else if (paymentMode == "pay:discard")
                {
                    discarded = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == discardId);
                    if (discarded is null) return CommandResult.Reject("弃置的手牌已失效");
                    if (!MoveHandToGrave(player, discarded.InstanceId, causedByEffect: false, source))
                        return CommandResult.Reject("弃置的手牌已失效");
                }
                else return CommandResult.Reject("支付方式不合法");
                RecordLimitedActiveAbilityUse(player, source, ability);
                var compositeDeclared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["buffTarget"] = [legion.InstanceId], ["buffMode"] = [buffMode],
                };
                var data = CompositeFirstSegmentData("active:S02-05M1:artemisBuff", compositeDeclared);
                data["ability"] = ability;
                data["target"] = legion.InstanceId;
                data["buff"] = buffMode;
                data["paymentMode"] = paymentMode;
                DeclarePresentationBranch(data, "artemis-grant", "buffMode", buffMode);
                PushEffect(playerIndex, source, "active", "主宰效果", data: data);
                AddEvent("cost", playerIndex,
                    paymentMode == "pay:god-power" ? "阿尔忒弥斯消耗1神力"
                        : $"阿尔忒弥斯弃置〈{discarded!.Name}〉支付费用",
                    discarded ?? source);
                return CommandResult.Ok();
            }
            case "hippolytaRevive" when source.CardId == "S02-0510":
            {
                var declared = SplitDeclared(target);
                if (declared.Length is not (3 or 4) || source.Tapped)
                    return CommandResult.Reject("希波吕忒必须为活跃状态且声明完整");
                var field = declared.Length == 4 ? declared[2] : EffectEntryBattlefieldChoice(playerIndex);
                var discard = player.Hand.FirstOrDefault(card => card.InstanceId == declared[0]);
                var revive = player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[1]
                    && L12StructuredCardRules.HasFaction(player, card, "olympus")
                    && card.CardType == "legion" && L12StructuredCardRules.CurrentCostAtMost(card, 4));
                if (discard is null || revive is null || !IsDeclaredEntrySlotLegal(player, revive, field, declared[^1]))
                    return CommandResult.Reject("选择的卡牌或位置已失效；费用未支付");
                if (!TryConsumeMorale(player, 3)) return CommandResult.Reject("需要3张活跃士气");
                source.Tapped = true; player.Hand.Remove(discard); ResetCardForPrivateZone(discard); player.Graveyard.Add(discard);
                PushEffect(playerIndex, source, "active", "主动休整效果", data: new Dictionary<string, string>
                {
                    ["ability"] = ability, ["revive"] = revive.InstanceId, ["slot"] = declared[^1],
                    ["entryBattlefield"] = field,
                });
                return CommandResult.Ok();
            }
            default:
                return null;
        }
    }

    private IEnumerable<L12CardInstance> HippolytaReviveCandidates(L12PlayerState player)
        => player.Graveyard.Where(card => card.CardType == "legion" && L12StructuredCardRules.CurrentCostAtMost(card, 4)
            && L12StructuredCardRules.HasFaction(player, card, "olympus")
            && EffectEntryBattlefieldChoices(player.PlayerIndex, card).Any());

    private bool TryResolveS2RemainingAbility(L12StackItem item, L12CardInstance? source, string ability)
    {
        var player = State.Players[item.Controller];
        switch (ability)
        {
            case "thorHammerRevive" when item.SourceCardId == "S02-0301":
            {
                ResolveDeclaredGraveLegionSummons(item,
                    [(item.SourceInstanceId, item.Data.GetValueOrDefault("slot", string.Empty))],
                    candidate => candidate.CardId == item.SourceCardId);
                FinishStackItem(item);
                return true;
            }
            case "wukongTransform" when source?.CardId == "S02-01M1":
            {
                var (row, slot) = ParseSlot(item.Data["slot"]);
                if (row != 0 || slot is < 0 or > 2 || player.Field[row][slot] is not null)
                {
                    RecordTargetSettlementFailure(item, item.Data.GetValueOrDefault("slot"),
                        "所选位置不再是我方前排空位；已返还士气及回合次数不恢复");
                    FinishStackItem(item);
                    return true;
                }
                if (!CanDeployStoredWukong(player, out var deploymentError))
                {
                    RecordTargetSettlementFailure(item, player.MasterLegionState?.InstanceId,
                        deploymentError);
                    FinishStackItem(item);
                    return true;
                }
                var masterLegion = player.MasterLegionState
                    ?? CreatePlayerCard(source.CardId, $"master-legion-{item.Controller}-{State.TurnSerial}", item.Controller);
                // 旧检查点的主宰区可能仍保留上次军团化的修正。
                if (player.MasterLegionState is not null) ResetCardForFieldEntry(masterLegion);
                player.MasterLegionState = null;
                masterLegion.OwnerIndex = item.Controller;
                masterLegion.IsMasterLegion = true;
                masterLegion.Tapped = false;
                masterLegion.HasCharge = true;
                masterLegion.SummonRound = State.Round;
                masterLegion.SetTroopsValue = int.Parse(item.Data["count"]) * 1000;
                masterLegion.Troops = masterLegion.SetTroopsValue.Value;
                player.Field[row][slot] = masterLegion;
                AddEvent("put", item.Controller, $"孙悟空从主宰区作为兵力{masterLegion.CurrentTroops}的【斗士】军团在前排活跃登场", masterLegion);
                CompleteEffectLegionEntry(item.Controller, masterLegion, "master");
                FinishStackItem(item); return true;
            }
            case "thorCharge" when source?.CardId == "S02-03M1":
                player.MasterCannotHeal = true;
                player.UsedAbilities.Add($"s2-thor-charge:{State.TurnSerial}");
                AddEvent("effect", item.Controller, "本回合我方【阿斯加德】军团登场时获得冲锋；主宰本局无法因效果增加血量", source);
                FinishStackItem(item); return true;
            case "divinityFlipMorale" when source?.CardId == "S02-05D1":
                return item.Data.TryGetValue("target", out var divinityFlipTarget)
                    ? ResolveDeclaredS2FlipMorale(item, source, divinityFlipTarget, onlyTapped: false)
                    : PromptS2FlipMorale(item, source); // Old V2 checkpoints retain their resolution prompt.
            case "divinityFreePromotion" when source?.CardId == "S02-05D1":
                player.NextS2PromotionGodPowerDiscount = Math.Max(player.NextS2PromotionGodPowerDiscount, FreePromotionDiscount);
                AddEvent("effect", item.Controller, "本回合我方下一张【奥林匹斯】军团晋升登场无需消耗并翻转神力", source);
                FinishStackItem(item); return true;
            case "divinityPower" when source?.CardId == "S02-05D1":
            {
                if (item.Data["mode"] == "mode:damage")
                {
                    var declaredAllocations = item.Data.GetValueOrDefault("targets", string.Empty)
                        .Split('|', StringSplitOptions.RemoveEmptyEntries);
                    var declaredTargets = declaredAllocations.Where(id => id != "mode:none").ToArray();
                    var resolvedAllocations = 0;
                    foreach (var id in declaredTargets)
                    {
                        var target = DeclaredEnemyTarget(item.Controller, id);
                        if (target is not null)
                        {
                            AddTimedModifier(target, -1000, 0, ExpiryAtNextOwnEnd(item.Controller), "诸神巅");
                            resolvedAllocations++;
                        }
                    }
                    if (resolvedAllocations == 0)
                        RecordTargetSettlementFailure(item, string.Join('|', declaredTargets),
                            declaredTargets.Length == 0
                                ? "发动时对方战场没有军团，6000兵力伤害空处理"
                                : "全部已声明伤害对象在逆结算后均已离场或不再是公开军团");
                    else if (resolvedAllocations < declaredTargets.Length)
                        AddEvent("effect", item.Controller,
                            $"诸神巅的{declaredTargets.Length - resolvedAllocations}份已声明伤害在逆结算后失效，其余伤害继续结算",
                            source);
                    ResolveStateBasedLegionDeaths();
                    FinishStackItem(item);
                    return true;
                }
                if (AtomicFlowKey(item, source) == "divinity-recover")
                {
                    var recoveredId = CompositeDeclared(item, "recoverCard").SingleOrDefault();
                    _ = TryMoveDeclaredGraveCardToHand(item, recoveredId,
                        (owner, candidate) => L12StructuredCardRules.HasFaction(owner, candidate, "olympus")
                            && CanEnterHandOrLibrary(candidate),
                        "诸神巅将所选【奥林匹斯】卡牌从墓地加入手牌",
                        "诸神巅已选择的墓地回收对象已离开墓地或不再符合【奥林匹斯】条件；后续登场段仍独立继续");
                    FinishStackItem(item);
                    return true;
                }
                if (AtomicFlowKey(item, source) == "divinity-entry")
                {
                    if (CompositeDeclared(item, "entryMode").SingleOrDefault() != "mode:entry")
                    {
                        item.Data["effectResultStatus"] = "declined";
                        FinishStackItem(item);
                        return true;
                    }
                    var entry = CompositeDeclared(item, "entryCard").SingleOrDefault();
                    var slot = CompositeDeclared(item, "entrySlot").SingleOrDefault();
                    var field = CompositeDeclared(item, "entryBattlefield").SingleOrDefault();
                    ResolveDeclaredLegionEntry(item, entry, slot, DeclaredEntryBattlefield(item.Controller, field),
                        DivinityEntryCandidates(player));
                    FinishStackItem(item);
                    return true;
                }
                FinishStackItem(item);
                return true;
            }
            case "artemisBuff" when source?.CardId == "S02-05M1":
            {
                var legion = FindOnField(player, item.Data["target"], out _, out _);
                if (legion is not null && !legion.Hidden && IsFieldLegion(legion)
                    && L12StructuredCardRules.HasFaction(player, legion, "olympus"))
                {
                    if (item.Data["buff"] == "buff:strong") GrantStrongAttack(legion);
                    else legion.HasShock = true;
                    player.UsedAbilities.Add($"s2-artemis-buff:{legion.InstanceId}:{State.TurnSerial}");
                    AddEvent("effect", item.Controller,
                        $"阿尔忒弥斯使〈{legion.Name}〉本回合获得{(item.Data["buff"] == "buff:strong" ? "强攻" : "震击")}",
                        source, legion);
                }
                else RecordTargetSettlementFailure(item, item.Data.GetValueOrDefault("target"),
                    "所选军团已离场、不再是公开军团或失去有效【奥林匹斯】特征");
                FinishStackItem(item); return true;
            }
            case "hippolytaRevive" when source?.CardId == "S02-0510":
            {
                var reviveId = item.Data.GetValueOrDefault("revive");
                var slot = item.Data.GetValueOrDefault("slot");
                var field = DeclaredEntryBattlefield(item.Controller, item.Data.GetValueOrDefault("entryBattlefield"));
                var revive = player.Graveyard.FirstOrDefault(card => card.InstanceId == reviveId
                    && card.CardType == "legion"
                    && L12StructuredCardRules.CurrentCostAtMost(card, 4)
                    && L12StructuredCardRules.HasFaction(player, card, "olympus"));
                if (revive is null)
                    RecordTargetSettlementFailure(item, reviveId,
                        "所选军团已离开墓地、当前费用高于4或失去有效【奥林匹斯】特征；主动休整、士气与弃牌费用不返还");
                else if (field is null || string.IsNullOrWhiteSpace(slot)
                         || !IsDeclaredEntrySlotLegal(player, revive, item.Data.GetValueOrDefault("entryBattlefield"), slot))
                    RecordTargetSettlementFailure(item, slot,
                        "已声明的活跃登场位置不再为空；主动休整、士气与弃牌费用不返还");
                else if (!TrySummonFromAnyPrivateZone(player, field.Value, revive.InstanceId, slot,
                             tapped: false, presentationOwner: item))
                    RecordTargetSettlementFailure(item, reviveId,
                        "所选军团或登场位置在最终区域事务中失效；主动休整、士气与弃牌费用不返还");
                FinishStackItem(item);
                return true;
            }
            case "angusTacticTrial" when item.SourceCardId == "S02-06M2":
                FinishStackItem(item);
                return true;
            case "anderstorpRingDraw" when item.SourceCardId == "S02-0305":
                if (!Draw(player, 1))
                    SetWinner(1 - item.Controller, "〈安德华拉诺特〉效果抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            case "tsukuyomiFrontAttackBuff" when item.SourceCardId == "S02-04M1":
            {
                var legion = DeclaredOwnLegionTarget(item.Controller, item.Data.GetValueOrDefault("target"));
                if (legion is not null)
                {
                    if (legion.TsukuyomiFrontMoveBonusTurn != State.TurnSerial)
                    {
                        legion.TsukuyomiFrontMoveBonusTurn = State.TurnSerial;
                        legion.TsukuyomiFrontMoveBonusCount = 0;
                    }
                    legion.TsukuyomiFrontMoveBonusCount++;
                    AddEvent("effect", item.Controller,
                        $"月读使〈{legion.Name}〉本回合每次进攻兵力+1000", legion);
                }
                else
                    AddEvent("effect-cancelled", item.Controller,
                        "月读后排位移至前排的军团已离场或不再是军团；本次进攻兵力效果取消");
                FinishStackItem(item);
                return true;
            }
            case "tsukuyomiFollowMove" when item.SourceCardId == "S02-04M1":
            {
                var targetId = PublicTriggerDeclared(item, "target");
                var destination = PublicTriggerDeclared(item, "slot");
                var targetController = int.TryParse(item.Data.GetValueOrDefault("targetPlayerIndex"), out var parsedController)
                    && parsedController is >= 0 and <= 1 ? parsedController : -1;
                if (!TryGetDeclaredPublicLegion(targetController, targetId,
                        target => target.InstanceId != item.Data.GetValueOrDefault("moved"),
                        out _, out var target, out _, out _))
                    RecordTargetSettlementFailure(item, targetId,
                        "所选对象已离场、不再是公开军团或与触发位移对象相同；已支付费用不返还");
                else
                {
                    if (!string.IsNullOrWhiteSpace(destination))
                    {
                        // 位移跳过但“本回合费用-1”照常生效：这一段不能整段记成 failed，
                        // 否则玩家会看到“效果未能完成结算”，而实际上效果生效了。
                        if (!TryMoveDeclaredPublicLegion(item, targetController, targetId, destination,
                                current => current.InstanceId != item.Data.GetValueOrDefault("moved"), requireAdjacent: true,
                                "声明的相邻位置已失效；跳过位移，但费用降低继续结算",
                                current => $"月读使〈{current.Name}〉位移1格", recordFailure: false))
                            AddEvent("effect-noop", item.Controller,
                                $"〈{target.Name}〉的声明相邻位已失效，月读跳过位移；其余效果继续结算", target);
                    }
                    else
                        AddEvent("effect-noop", item.Controller,
                            $"〈{target.Name}〉没有相邻空位，月读跳过位移", target);
                    AddTimedModifier(target, 0, -1, ExpiryAtNextOwnEnd(item.Controller), "月读");
                    AddEvent("effect", item.Controller,
                        $"月读使〈{target.Name}〉本回合费用-1", target);
                }
                FinishStackItem(item);
                return true;
            }
            case "tsukuyomiReadyMorale" when item.SourceCardId == "S02-04M1":
            {
                var morale = player.Morale.FirstOrDefault(card => card.InstanceId == PublicTriggerDeclared(item, "morale") && card.Tapped);
                if (morale is null)
                {
                    AddEvent("effect-cancelled", item.Controller, "月读选择的休整士气已失效；该士气无法转为活跃");
                    FinishStackItem(item);
                    return true;
                }
                // 裁定（用户 2026-11-27）：士气本质也是卡牌，「由效果把休整士气转为活跃」走
                // effect-ready 权威事件管线，对手可康这一次转活跃（如〈毒药发作〉）；该权威项按顺序
                // 选项 A 排在付费位移段声明之前结算。规则重置（GameEngine.Untap）不触发；〈武田信玄〉
                // 对主宰效果的限制由该管线统一处理。康掉只取消本次转活跃，付费位移段照常可发动。
                var readinessSource = FindSource(item) ?? item.SourceSnapshot;
                if (readinessSource is not null)
                    ReadyMoraleByEffectAheadOfDeclarations(item.Controller, readinessSource, morale,
                        "月读使选择的休整士气转为活跃");
                else
                {
                    morale.Tapped = false;
                    AddEvent("morale", item.Controller, "月读使选择的休整士气转为活跃");
                }
                FinishStackItem(item);
                return true;
            }
            default:
                return false;
        }
    }

    private void ResolveS2TrojanHorseAfterAttack(L12StackItem item)
    {
        var owner = State.Players[item.Controller];
        var horse = owner.Resolving.FirstOrDefault(card =>
            card.InstanceId.Equals(item.SourceInstanceId, StringComparison.OrdinalIgnoreCase)
            && card.CardId.Equals(item.SourceCardId, StringComparison.OrdinalIgnoreCase)
            && card.OwnerIndex == item.Controller);
        var host = int.TryParse(item.Data.GetValueOrDefault("attacker"), out var attacker) && attacker is >= 0 and <= 1
            ? State.Players[attacker]
            : State.Players[1 - item.Controller];
        var destination = PublicTriggerDeclared(item, "slot");
        if (!IsTrojanHorse(horse) || !AllEmptyBattlefieldSlots(host).Contains(destination, StringComparer.OrdinalIgnoreCase))
        {
            RecordTargetSettlementFailure(item, destination,
                "特洛伊木马选择的来源或置入位置已失效；该卡不置入战场");
            FinishStackItem(item);
            return;
        }
        var resolvedHorse = horse!;
        var (row, slot) = ParseSlot(destination);
        owner.Resolving.Remove(resolvedHorse);
        resolvedHorse.OwnerIndex = item.Controller;
        resolvedHorse.Hidden = false;
        resolvedHorse.SetRound = State.Round;
        resolvedHorse.DiscardAtEndOfTurnUntilTurn = ExpiryAtNextOwnEnd(item.Controller);
        host.Field[row][slot] = resolvedHorse;
        AddPlayerPublicPlacementEvent(item.Controller,
            $"{resolvedHorse.Name}置入{host.Name}战场，直到下个我方回合结束",
            resolvedHorse, item.Controller, host.PlayerIndex, row, slot,
            "until-owner-next-turn-end");
        RecalculateContinuousTroops();
        FinishStackItem(item);
    }

    private void ResolveS2TrojanHorseExpiry(L12StackItem item)
    {
        var owner = State.Players[item.Controller];
        switch (AtomicFlowKey(item))
        {
            case "trojan-expiry-discard":
            {
                var hostIndexValid = int.TryParse(item.Data.GetValueOrDefault("trojanHost"), out var hostIndex)
                    && hostIndex is >= 0 and <= 1;
                var slotParts = item.Data.GetValueOrDefault("trojanSlot")?.Split(':');
                var row = -1;
                var slot = -1;
                var slotValid = slotParts is { Length: 2 }
                    && int.TryParse(slotParts[0], out row) && row is >= 0 and <= 1
                    && int.TryParse(slotParts[1], out slot) && slot is >= 0 and <= 2;
                var horse = hostIndexValid && slotValid
                    ? State.Players[hostIndex].Field[row][slot]
                    : null;
                if (!IsTrojanHorse(horse) || horse!.InstanceId != item.SourceInstanceId
                    || horse.OwnerIndex != item.Controller)
                {
                    RecordTargetSettlementFailure(item, item.Data.GetValueOrDefault("trojanSlot"),
                        "特洛伊木马到期时已不在登记位置；无法弃置，随后抽牌不执行");
                    FinishStackItem(item);
                    return;
                }

                State.Players[hostIndex].Field[row][slot] = null;
                ResetCardForPrivateZone(horse);
                owner.Graveyard.Add(horse);
                AddEvent("grave", item.Controller, $"{horse.Name}在我方回合结束时置入墓地", horse);
                RecalculateContinuousTroops();
                FinishStackItem(item);
                return;
            }
            case "trojan-expiry-draw":
            {
                var horse = owner.Graveyard.LastOrDefault(card => IsTrojanHorse(card)
                    && card.InstanceId == item.SourceInstanceId);
                if (horse is null)
                {
                    RecordTargetSettlementFailure(item, item.SourceInstanceId,
                        "特洛伊木马的弃置结果已失效；随后抽牌不执行");
                    FinishStackItem(item);
                    return;
                }
                if (!Draw(owner, 1))
                {
                    AddEvent("effect-failed", item.Controller, "〈特洛伊木马〉效果抽牌时牌库为空", horse);
                    SetWinner(1 - item.Controller, "〈特洛伊木马〉效果抽牌时牌库为空");
                    FinishStackItem(item);
                    return;
                }
                FinishStackItem(item);
                return;
            }
            default:
                FinishStackItem(item);
                return;
        }
    }

    private bool TryContinueS2RemainingEffect(L12StackItem item, L12Prompt prompt, List<string> chosen)
    {
        switch (prompt.Data.GetValueOrDefault("action"))
        {
            default:
                return false;
        }
    }

    private static bool IsTrojanHorse(L12CardInstance? card) => card is { CardId: "S02-0523" };

    private static bool IsSetTrojanHorse(L12CardInstance? card) => IsTrojanHorse(card) && card!.Hidden;

    private static string[] SplitDeclared(string? target)
        => (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);

    private const string CompositeTacticActivationSource = "compositeTacticActivationSource";

    // 发动和结算共用战术入口。后续奖励与木马到期均不属于新的战术发动。
    private static bool IsTacticActivation(L12StackItem item, L12CardInstance source)
        => source.CardType == "tactic"
            && item.Trigger is "play" or "reaction" or "s2-reaction" or "response-negate" or "trojan-after-attack";

    private void ObserveDeclaredTacticEffect(L12StackItem item, L12CardInstance source)
    {
        if (!IsTacticActivation(item, source)) return;
        // Composite continuations carry this receipt through their existing data
        // copy. Bind it to the real source, not a boolean: a generated child tactic
        // may inherit its parent's data but is still a separate card activation.
        var sourceIdentity = $"{item.Controller}:{source.InstanceId}";
        if (item.Data.GetValueOrDefault(CompositeTacticActivationSource) == sourceIdentity) return;
        item.Data[CompositeTacticActivationSource] = sourceIdentity;
        QueueS2AngusTacticTrial(item.Controller, source);
    }

    private void QueueS2AngusTacticTrial(int playerIndex, L12CardInstance tactic)
    {
        var player = State.Players[playerIndex];
        var key = L12MasterTriggeredUsageRules.Key("angusTacticTrial", player.PlayerIndex, State.TurnSerial);
        if (player.MasterId != "S02-06M2" || !player.UsedAbilities.Add(key)) return;
        var master = CreateCard("S02-06M2", $"master-{playerIndex}");
        QueueTriggerCandidates([
            // Keep the existing ability/plan route identity. Its notification is
            // now registered at actual declaration, never successful settlement.
            CreateTriggerCandidate(playerIndex, master, "tactic-effect-resolved", "战术效果发动时效果",
                new Dictionary<string, string> { ["ability"] = "angusTacticTrial", ["tactic"] = tactic.CardId })
        ]);
    }

    private void QueueS2AngusTrialAdvanceRune(int playerIndex, L12CardInstance advanceSource)
    {
        var candidate = BuildS2AngusTrialAdvanceRuneCandidate(playerIndex, advanceSource);
        if (candidate is not null) QueueTriggerCandidates([candidate]);
    }

    private L12TriggerCandidate? BuildS2AngusTrialAdvanceRuneCandidate(int playerIndex,
        L12CardInstance advanceSource)
    {
        var player = State.Players[playerIndex];
        var onceKey = L12MasterTriggeredUsageRules.Key("angusTrialAdvanceRune", player.PlayerIndex, State.TurnSerial);
        var pendingKey = $"{onceKey}:pending";
        if (State.ActivePlayer != playerIndex || player.MasterId != "S02-06M2"
            || player.UsedAbilities.Contains(onceKey) || !player.UsedAbilities.Add(pendingKey)) return null;
        var master = CreateCard("S02-06M2", $"master-{playerIndex}");
        return CreateTriggerCandidate(playerIndex, master, "trial-advance",
            "推进试炼进度时可获得1符文",
            new Dictionary<string, string>
            {
                ["ability"] = "angusTrialAdvanceRune",
                ["advancedBy"] = advanceSource.CardId,
                ["onceKey"] = onceKey,
                ["cleanupReservation"] = pendingKey,
                ["triggerEffectText"] = "我方 回合1次 推进试炼进度时，可获得1符文。",
            }, master);
    }

    private L12TriggerCandidate? BuildS2GrailRoundTableEntryCandidate(int playerIndex, L12CardInstance legion)
    {
        var player = State.Players[playerIndex];
        var key = $"trigger:grail-round-table:{State.TurnSerial}";
        var pendingKey = $"{key}:pending";
        var trial = player.SpecialZones.Trials.FirstOrDefault(card => card.CardId == "S02-06S4" && card.TrialCompleted);
        if (State.ActivePlayer != playerIndex || legion.CardType != "legion" || !legion.HasTrait("圆桌骑士")
            || trial is null || player.UsedAbilities.Contains(key) || !player.UsedAbilities.Add(pendingKey)) return null;
        return CreateTriggerCandidate(playerIndex, trial, "friendly-round-table-enter", "我方【圆桌骑士】登场时效果",
            new Dictionary<string, string>
            {
                ["ability"] = "grailRoundTableRune", ["entered"] = legion.InstanceId,
                ["onceKey"] = key, ["cleanupReservation"] = pendingKey,
            });
    }

    private void QueueS2GrailRoundTableEntry(int playerIndex, L12CardInstance legion)
    {
        var candidate = BuildS2GrailRoundTableEntryCandidate(playerIndex, legion);
        if (candidate is not null) QueueTriggerCandidates([candidate]);
    }

    private L12TriggerCandidate? BuildArtemisRangedDeathCandidate(int owner, L12CardInstance defeated)
    {
        var player = State.Players[owner];
        var key = L12MasterTriggeredUsageRules.Key("artemisDeathFlip", player.PlayerIndex, State.TurnSerial);
        var pendingKey = $"{key}:pending";
        if (player.MasterId != "S02-05M1" || !defeated.LastKnownWasRanged
            || player.UsedAbilities.Contains(key) || !player.UsedAbilities.Add(pendingKey)) return null;
        var master = CreateCard("S02-05M1", $"master-{owner}");
        return CreateTriggerCandidate(owner, master, "friendly-ranged-death", "我方远程军团阵亡时效果",
            new Dictionary<string, string>
            {
                ["ability"] = "artemisDeathFlip", ["defeated"] = defeated.CardId,
                ["onceKey"] = key, ["cleanupReservation"] = pendingKey,
            });
    }

    private bool ResolveS2DelayedEndTurnCards(int endingPlayer)
    {
        for (var hostIndex = 0; hostIndex < State.Players.Length; hostIndex++)
        {
            var host = State.Players[hostIndex];
            for (var row = 0; row < host.Field.Length; row++)
            for (var slot = 0; slot < host.Field[row].Length; slot++)
            {
                var horse = host.Field[row][slot];
                if (horse?.CardId != "S02-0523" || horse.Hidden
                    || horse.OwnerIndex != endingPlayer || hostIndex == endingPlayer
                    || horse.DiscardAtEndOfTurnUntilTurn < 0
                    || horse.DiscardAtEndOfTurnUntilTurn > State.TurnSerial) continue;
                var data = CompositeFirstSegmentData("trigger:S02-0523:trojan-expiry",
                    new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase));
                data["compositeResponseScope"] = "unrespondable-effect";
                data["unrespondable"] = "true";
                data["preserveSourceSnapshot"] = "true";
                data["trojanHost"] = hostIndex.ToString();
                data["trojanSlot"] = $"{row}:{slot}";
                // Reserve this exact delayed instance before the synchronous push. If a checkpoint
                // or end-phase continuation is entered while its segments settle, it cannot be queued twice.
                horse.DiscardAtEndOfTurnUntilTurn = -1;
                PushEffect(endingPlayer, horse, "trojan-expiry",
                    "期限结束后弃置此战术。随后抽取1张牌。", data: data);
                return true;
            }
        }
        for (var hostIndex = 0; hostIndex < State.Players.Length; hostIndex++)
        {
            var host = State.Players[hostIndex];
            for (var row = 0; row < host.Field.Length; row++)
            for (var slot = 0; slot < host.Field[row].Length; slot++)
            {
                var delayed = host.Field[row][slot];
                if (delayed is null || L12StructuredCardRules.HasDedicatedEndTurnDiscardRoute(delayed.CardId)
                    || delayed.OwnerIndex != endingPlayer
                    || delayed.DiscardAtEndOfTurnUntilTurn < 0
                    || delayed.DiscardAtEndOfTurnUntilTurn > State.TurnSerial) continue;
                _ = RemoveFromField(host, delayed, true, "在所有者回合结束时弃置",
                    leaveKind: L12FieldLeaveKind.Discard);
            }
        }
        RecalculateContinuousTroops();
        return false;
    }

    private int AdjustAnderstorpRingDamage(L12PlayerState player, int amount,
        int declaredDisasterMasterDamageBonus = 0)
    {
        if (State.ActivePlayer == player.PlayerIndex || !L12StructuredCardRules.HasRelicInRelicZone(player, "S02-0305")
            || player.MasterDamageTakenOutsideDisasterThisTurn != 0)
            return amount;

        const int replacementDamage = 2;
        // 百鬼夜行来自天灾效果、优先级高于〈安德华拉诺特〉：确认伤害里含天灾加成时，
        // 血戒不能借此把这笔伤害减小（高于 2 的部分保留）。
        return declaredDisasterMasterDamageBonus > 0 && replacementDamage < amount
            ? amount
            : replacementDamage;
    }

    private L12TriggerCandidate? BuildAnderstorpRingDrawCandidate(int playerIndex)
    {
        var player = State.Players[playerIndex];
        var key = $"trigger:anderstorp-draw:{State.TurnSerial}";
        var pendingKey = $"{key}:pending";
        if (State.ActivePlayer != playerIndex || player.UsedAbilities.Contains(key)) return null;
        var ring = L12StructuredCardRules.RelicZoneCards(player).FirstOrDefault(card => card.CardId == "S02-0305");
        if (ring is null || !player.UsedAbilities.Add(pendingKey)) return null;
        return CreateTriggerCandidate(playerIndex, ring, "master-damaged", "主宰受到伤害时效果",
            new Dictionary<string, string>
            {
                ["ability"] = "anderstorpRingDraw",
                ["onceKey"] = key, ["cleanupReservation"] = pendingKey,
            });
    }

    private void RecordLegionMovement(int playerIndex, L12CardInstance moved, int fromRow, int toRow)
    {
        moved.LastMovedTurn = State.TurnSerial;
        // 裁定（2026-09-23）：天灾导致的位移不触发任何效果；只保留位移事实簿记。
        if (IsDisasterAuthorityActive()) return;
        var player = State.Players[playerIndex];
        if (fromRow == 1 && toRow == 0)
        {
            var watcher = State.Players[1 - playerIndex];
            foreach (var source in PublicLegions(watcher).Where(card =>
                         L12StructuredCardRules.StarterRemainingPlan(card.CardId, "opponent-back-to-front")
                         == "tomb-defender-debuff"))
            {
                var onceKey = $"trigger:starter-tomb-defender:{source.InstanceId}:{State.TurnSerial}";
                var pendingKey = $"{onceKey}:pending";
                if (watcher.UsedAbilities.Contains(onceKey) || !watcher.UsedAbilities.Add(pendingKey)) continue;
                QueueTriggerCandidates([
                    CreateTriggerCandidate(watcher.PlayerIndex, source, "opponent-back-to-front",
                        "对方军团从后排位移至前排时效果", new Dictionary<string, string>
                        {
                            ["target"] = moved.InstanceId,
                            ["onceKey"] = onceKey,
                            ["cleanupReservation"] = pendingKey,
                        })
                ]);
            }
        }
        if (player.MasterId != "S02-04M1" || State.ActivePlayer != playerIndex) return;
        var master = CreateCard("S02-04M1", $"master-{playerIndex}");
        var candidates = new List<L12TriggerCandidate>();
        var movedIsHighHeaven = L12StructuredCardRules.HasFaction(player, moved, "gaotianyuan");
        if (fromRow == 1 && toRow == 0 && movedIsHighHeaven)
            candidates.Add(CreateTriggerCandidate(playerIndex, master, "friendly-back-to-front",
                "军团从后排位移至前排时效果", new Dictionary<string, string>
                {
                    ["ability"] = "tsukuyomiFrontAttackBuff", ["target"] = moved.InstanceId,
                }));
        if (fromRow == 0 && toRow == 1 && movedIsHighHeaven)
            candidates.Add(CreateTriggerCandidate(playerIndex, master, "friendly-front-to-back", "军团从前排位移至后排时效果",
                new Dictionary<string, string> { ["ability"] = "tsukuyomiReadyMorale", ["moved"] = moved.InstanceId }));
        var key = L12MasterTriggeredUsageRules.Key("tsukuyomiFollowMove", player.PlayerIndex, State.TurnSerial);
        if (!player.UsedAbilities.Contains(key))
            candidates.Add(CreateTriggerCandidate(playerIndex, master, "friendly-legion-moves", "军团位移时效果",
                new Dictionary<string, string> { ["ability"] = "tsukuyomiFollowMove", ["moved"] = moved.InstanceId }));
        QueueTriggerCandidates(candidates);
    }

    private void ReturnWukongMasterLegionAfterAttack(int playerIndex, L12CardInstance attacker)
    {
        if (!ReturnsToMasterZoneOnDeparture(attacker)) return;
        ReturnWukongMasterLegions(State.Players[playerIndex], "进攻结算后", resumeEndTurn: false);
    }

    private bool ReturnWukongMasterLegions(L12PlayerState player, string timing, bool resumeEndTurn)
    {
        var returnedAny = false;
        foreach (var masterLegion in PublicLegions(player).Where(ReturnsToMasterZoneOnDeparture).ToArray())
        {
            if (FindOnField(player, masterLegion.InstanceId, out var row, out var slot) is null) continue;
            if (!CanStoreMasterLegion(player, masterLegion, timing)) continue;
            player.Field[row][slot] = null;
            CompleteMasterLegionDeparture(player, masterLegion, timing, resumeEndTurn);
            returnedAny = true;
        }
        RecalculateContinuousTroops();
        return returnedAny;
    }

    private static bool ReturnsToMasterZoneOnDeparture(L12CardInstance card)
        => card.IsMasterLegion && card.CardId == "S02-01M1";

    private bool CanDeployStoredWukong(L12PlayerState player, out string error)
    {
        if (PublicLegions(player).Any(card => card.IsMasterLegion))
        {
            error = "孙悟空已经作为军团登场";
            return false;
        }
        if (player.MasterLegionState is not { } stored)
        {
            error = string.Empty;
            return true;
        }
        var locations = AuthoritativeCardLocations(stored.InstanceId);
        if (stored.CardId != "S02-01M1" || locations.Count != 1
            || locations[0].Zone != "master" || !ReferenceEquals(locations[0].Card, stored))
        {
            error = "孙悟空保存实例的权威区域不唯一，变身已取消";
            return false;
        }
        error = string.Empty;
        return true;
    }

    private bool CanStoreMasterLegion(L12PlayerState owner, L12CardInstance card, string timing)
    {
        if (owner.MasterLegionState is null) return true;
        AddEvent("invalid-state", owner.PlayerIndex,
            $"孙悟空在{timing}返回主宰区失败：主宰区已存在另一权威实例", card, owner.MasterLegionState);
        return false;
    }

    private bool CompleteMasterLegionDeparture(L12PlayerState owner, L12CardInstance card,
        string timing = "离场", bool resumeEndTurn = false)
    {
        if (!CanStoreMasterLegion(owner, card, timing)) return false;
        var returnedSnapshot = CaptureLastKnownSourceSnapshot(card);
        // 主宰保留实例和休整面，离场前的军团状态只留在触发快照。
        bool tapped = card.Tapped;
        ResetCardForPrivateZone(card);
        card.Tapped = tapped;
        owner.MasterLegionState = card;
        AddEvent("return", owner.PlayerIndex, $"孙悟空在{timing}返回主宰区", card);
        // 上位规则：主宰变为军团后任何情况下离场都返回主宰区（不因天灾改变）；
        // 天灾只抑制其离场时效果（追加士气）的触发排队。
        if (IsDisasterAuthorityActive()) return true;
        if (owner.Morale.Count >= State.Players[1 - owner.PlayerIndex].Morale.Count
            || owner.MoraleDeck.Count == 0) return true;
        QueueTriggerCandidates([
            CreateTriggerCandidate(owner.PlayerIndex, returnedSnapshot, "master-legion-returned",
                "孙悟空返回主宰区后的可选士气效果",
                new Dictionary<string, string>
                {
                    ["ability"] = "wukongReturnMorale",
                    ["resumeEndTurn"] = resumeEndTurn ? "true" : "false",
                }, returnedSnapshot)
        ]);
        return true;
    }
}
