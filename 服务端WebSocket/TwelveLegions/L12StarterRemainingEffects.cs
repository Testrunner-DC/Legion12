namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private static List<L12AbilityView> GetStarterRemainingAbilityViews(string cardId)
        => L12StructuredCardRules.StarterRemainingAbilityViews(cardId).ToList();

    private CommandResult? TryBeginStarterRemainingActiveAbility(int controller, L12CardInstance source,
        string ability)
    {
        var player = State.Players[controller];
        switch (ability)
        {
            case "oasisDancerBuff":
            case "christinaFreeTactic":
            case "kaneMillOne":
                if (source.Tapped) return CommandResult.Reject($"{source.Name}必须为活跃状态");
                return CommitActiveAbility(controller, source, ability, null);
            case "oiranTransfer":
            {
                if (source.Tapped) return CommandResult.Reject("吉原的花魁必须为活跃状态");
                var own = PublicLegions(player).Select(card => card.InstanceId).ToList();
                var enemy = PublicLegions(State.Players[OpposingLeader(controller)]).Select(card => card.InstanceId).ToList();
                if (own.Count == 0 || enemy.Count == 0) return CommandResult.Reject("双方战场各需要至少1张军团");
                return BeginPendingActivationSequence(controller, source, ability,
                [
                    new L12ActivationSelectionStep { Kind = "enemy-legion", DeclarationKey = "enemyTarget", Text = "吉原的花魁：选择本回合兵力-1000的对方军团", ValidChoices = enemy, MinChoose = 1, MaxChoose = 1, TargetPlayerIndex = OpposingLeader(controller), IsResponsePresentationTarget = true },
                    new L12ActivationSelectionStep { Kind = "field-legion", DeclarationKey = "ownTarget", Text = "吉原的花魁：选择本回合兵力+1000的我方军团", ValidChoices = own, MinChoose = 1, MaxChoose = 1, IsResponsePresentationTarget = true },
                ]);
            }
            case "lightSwordActive":
            {
                if (source.Tapped) return CommandResult.Reject("光之剑必须为活跃状态");
                if (player.Hand.Count == 0) return CommandResult.Reject("需要弃置1张手牌");
                var targets = player.Field[0].Where(card => card is not null && IsFieldLegion(card)
                        && L12StructuredCardRules.HasFaction(player, card, "otherworld"))
                    .Select(card => card!.InstanceId).ToList();
                return BeginPendingActivationSequence(controller, source, ability,
                [
                    new L12ActivationSelectionStep { Kind = "option", DeclarationKey = "mode", Text = "光之剑：选择1项效果", ValidChoices = targets.Count > 0 ? ["mode:buff", "mode:rune"] : ["mode:rune"], MinChoose = 1, MaxChoose = 1, ChoiceLabels = new() { ["mode:buff"] = "主动休整 弃置1张手牌：选择我方前排1张【彼界】军团，本回合兵力+2000。", ["mode:rune"] = "主动休整 弃置1张手牌：获得1符文。" } },
                    new L12ActivationSelectionStep { Kind = "hand-card", DeclarationKey = "discardCost", Text = "光之剑：选择弃置的1张手牌", ValidChoices = player.Hand.Select(card => card.InstanceId).ToList(), MinChoose = 1, MaxChoose = 1, IsCostSelection = true },
                    new L12ActivationSelectionStep { Kind = "field-legion", DeclarationKey = "buffTarget", Text = "光之剑：选择本回合兵力+2000的我方前排【彼界】军团", ValidChoices = targets, MinChoose = 1, MaxChoose = 1, RequiredDeclaredChoice = "mode:buff", IsResponsePresentationTarget = true },
                ]);
            }
            case "horusRevive":
            {
                var fieldCards = PublicLegions(player).ToList();
                var field = fieldCards.Select(card => card.InstanceId).ToList();
                var tombGuards = fieldCards.Where(card => L12StructuredCardSemantics.IsTombGuard(card.CardId))
                    .Select(card => card.InstanceId).ToList();
                var free = MatchesPendingFreeMasterActivation(controller, source, ability);
                var grave = player.Graveyard.Where(card => card.CardType == "legion" && card.CurrentTroops <= 2000
                        && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")
                        && (!free || EffectEntryBattlefieldChoices(controller, card).Any()))
                    .Select(card => card.InstanceId).ToList();
                if (free)
                {
                    if (grave.Count == 0) return CommandResult.Reject("墓地没有兵力不高于2000的【太阳城】军团");
                    return BeginPendingActivationSequence(controller, source, ability,
                    [
                        new L12ActivationSelectionStep
                        {
                            Kind = "grave-card", DeclarationKey = "entryCard",
                            Text = "荷鲁斯（信仰狂热者）：选择墓地1张兵力不高于2000的【太阳城】军团休整登场（X/1）",
                            ValidChoices = grave, MinChoose = 1, MaxChoose = 1,
                            CostThreshold = 2000, SelectionConstraint = "taiyangcheng",
                        },
                        PublicActiveStep("effect-entry-battlefield", "entryBattlefield", "荷鲁斯：选择登场战场",
                            ["dynamic"], referenceKey: "entryCard"),
                        PublicActiveStep("effect-entry-slot", "entrySlot", "荷鲁斯：选择休整登场位置",
                            ["dynamic"], referenceKey: "entryCard"),
                    ]);
                }
                var resources = CompositeOrdinaryPaymentChoices(player).ToList();
                var guardCost = QuoteActiveMorale(player, source, ability, "mode:tomb-guards").Total;
                var legionQuote = QuoteActiveMorale(player, source, ability, "mode:morale-legions");
                var paymentCost = legionQuote.Total;
                L12ActivationSelectionStep Payment(string mode, int amount) => new()
                {
                    Kind = "composite-ordinary-payment", DeclarationKey = "moraleCost",
                    Text = $"荷鲁斯：支付费用——消耗{amount}士气",
                    ValidChoices = resources, MinChoose = amount, MaxChoose = amount,
                    RequiredDeclaredChoice = mode, AutoSelectEquivalentOrdinaryMorale = true,
                    IsCostSelection = true,
                };
                var prospectiveReviveExists = grave.Count > 0 || field.Any(id =>
                    FindOnField(player, id, out _, out _) is { } card && card.CurrentTroops <= 2000
                    && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng"));
                var modes = new List<string>();
                if (tombGuards.Count >= 2 && resources.Count >= guardCost && prospectiveReviveExists) modes.Add("mode:tomb-guards");
                if (field.Count >= 2 && resources.Count >= paymentCost && prospectiveReviveExists)
                    modes.Add("mode:morale-legions");
                if (modes.Count == 0)
                    return CommandResult.Reject("需要2张〈陵墓守卫〉，或可用士气资源与战场2张军团；支付后还需有兵力不高于2000的【太阳城】军团可从墓地登场");
                return BeginPendingActivationSequence(controller, source, ability,
                [
                    new L12ActivationSelectionStep
                    {
                        Kind = "option", DeclarationKey = "mode",
                        Text = "荷鲁斯：选择费用支付方式",
                        ValidChoices = modes, MinChoose = 1, MaxChoose = 1,
                        ChoiceLabels = new(StringComparer.OrdinalIgnoreCase)
                        {
                            ["mode:tomb-guards"] = guardCost == 0 ? "弃置我方战场2张〈陵墓守卫〉"
                                : $"消耗{guardCost}士气并弃置我方战场2张〈陵墓守卫〉",
                            ["mode:morale-legions"] = (paymentCost == 0 ? "" : $"消耗{paymentCost}士气并")
                                + "弃置我方战场2张军团" + (legionQuote.Waived ? "（本次免除1士气）" : ""),
                        },
                    },
                    Payment("mode:tomb-guards", guardCost),
                    new L12ActivationSelectionStep
                    {
                        Kind = "field-legion-cost", DeclarationKey = "fieldCosts",
                        Text = "荷鲁斯：选择弃置的2张〈陵墓守卫〉（X/2）",
                        ValidChoices = tombGuards, MinChoose = 2, MaxChoose = 2,
                        RequiredDeclaredChoice = "mode:tomb-guards",
                        IsCostSelection = true,
                    },
                    Payment("mode:morale-legions", paymentCost),
                    new L12ActivationSelectionStep
                    {
                        Kind = "field-legion-cost", DeclarationKey = "fieldCosts",
                        Text = "荷鲁斯：支付费用——弃置我方战场2张军团（X/2）",
                        ValidChoices = field, MinChoose = 2, MaxChoose = 2,
                        RequiredDeclaredChoice = "mode:morale-legions",
                        IsCostSelection = true,
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "prospective-grave-card", DeclarationKey = "entryCard",
                        ReferenceDeclarationKey = "fieldCosts",
                        Text = "荷鲁斯：选择墓地1张兵力不高于2000的【太阳城】军团休整登场（X/1）",
                        ValidChoices = grave, MinChoose = 1, MaxChoose = 1,
                        CostThreshold = 2000, SelectionConstraint = "taiyangcheng",
                    },
                    PublicActiveStep("effect-entry-battlefield", "entryBattlefield", "荷鲁斯：选择登场战场",
                        ["dynamic"], referenceKey: "entryCard", includeSourceSlotAfterCost: true),
                    new L12ActivationSelectionStep
                    {
                        Kind = "prospective-entry-slot", DeclarationKey = "entrySlot",
                        ReferenceDeclarationKey = "fieldCosts",
                        Text = "荷鲁斯：选择休整登场位置", ValidChoices = ["dynamic"], MinChoose = 1, MaxChoose = 1,
                    },
                ]);
            }
            case "sifCycle":
            {
                var eligible = player.Graveyard.Where(card => L12StructuredCardRules.HasFaction(player, card, "asgard")
                        && CanEnterHandOrLibrary(card)).ToArray();
                if (eligible.Sum(card => L12StructuredCardRules.StarterGraveFactionCardCopies(player, card, "asgard")) < 3)
                    return CommandResult.Reject("墓地需要至少3张阿斯加德卡牌");
                return BeginPendingActivationSequence(controller, source, ability,
                [
                    GraveCostSelectionStep(player,
                        "西芙：依序选择返回牌库底部、合计视为3张的阿斯加德卡牌",
                        "graveOrder", eligible, required: 3, faction: "asgard"),
                ]);
            }
            case "athenaFrontBuff":
                if (player.Hand.Count == 0 || !player.Morale.Any(CanToggleMoraleFace))
                    return CommandResult.Reject("需要1张手牌和1张士气");
                return BeginPendingActivationSequence(controller, source, ability,
                [
                    new L12ActivationSelectionStep { Kind = "hand-card", DeclarationKey = "discardCost", Text = "雅典娜：选择弃置的1张手牌", ValidChoices = player.Hand.Select(card => card.InstanceId).ToList(), MinChoose = 1, MaxChoose = 1, IsCostSelection = true },
                    new L12ActivationSelectionStep { Kind = "target-morale", DeclarationKey = "flipTarget", Text = "雅典娜：选择翻转的1张士气", ValidChoices = player.Morale.Where(CanToggleMoraleFace).Select(card => card.InstanceId).ToList(), MinChoose = 1, MaxChoose = 1 },
                    new L12ActivationSelectionStep { Kind = "field-legion", DeclarationKey = "buffTargets", Text = "雅典娜：选择我方前排最多2张奥林匹斯军团", ValidChoices = player.Field[0].Where(card => card is not null && IsFieldLegion(card) && L12StructuredCardRules.HasFaction(player, card, "olympus")).Select(card => card!.InstanceId).ToList(), MinChoose = 0, MaxChoose = 2, IsResponsePresentationTarget = true },
                ]);
            case "telemachusTopThree":
                if (source.Tapped) return CommandResult.Reject("特勒马科斯必须为活跃状态");
                return BeginPendingActivationSequence(controller, source, ability,
                [
                    new L12ActivationSelectionStep
                    {
                        Kind = "option", DeclarationKey = "mode",
                        Text = "特勒马科斯：主动休整，查看牌库顶部3张牌，可选择其中1张【远程】军团或【奥林匹斯】战术卡，展示并加入手牌，其余卡牌自选顺序全部返回牌库顶部或全部返回牌库底部。",
                        ValidChoices = ["mode:use"], MinChoose = 1, MaxChoose = 1,
                        CancellationPolicy = L12ActivationCancellationPolicy.SeparateChoice,
                        ChoiceLabels = new() { ["mode:use"] = "发动" },
                    },
                ]);
            case "nuadaReadyMorale":
            {
                var rested = player.Morale.Where(card => card.Tapped).Select(card => card.InstanceId).ToList();
                if (player.SpecialZones.Runes < 2)
                    return CommandResult.Reject("需要2符文");
                return BeginPendingActivationSequence(controller, source, ability,
                [new L12ActivationSelectionStep { Kind = "target-morale", DeclarationKey = "readyTargets", Text = "银臂努阿达：选择转为活跃的最多2张士气", ValidChoices = rested, MinChoose = 0, MaxChoose = 2, AutoSelectWhenExact = true, CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed }]);
            }
            case "skyCityDiscount":
                return CommitActiveAbility(controller, source, ability, null);
            default:
                return null;
        }
    }

    private string? ValidateStarterRemainingActiveDeclaration(int controller, L12CardInstance source,
        string ability, string? target)
    {
        var player = State.Players[controller];
        var values = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
        switch (ability)
        {
            case "oasisDancerBuff":
            case "christinaFreeTactic":
            case "kaneMillOne":
                return values.Length == 0 && !source.Tapped ? null : $"{source.Name}必须为活跃状态且无需选择目标";
            case "oiranTransfer":
                return values.Length == 2 && !source.Tapped
                    && DeclaredEnemyTarget(controller, values[0]) is not null
                    && FindOnField(player, values[1], out _, out _) is { } own && IsFieldLegion(own)
                    ? null : "吉原的花魁选择的军团已失效";
            case "lightSwordActive":
            {
                if (source.Tapped || values.Length is < 2 or > 3) return "光之剑必须活跃并完成费用与效果选择";
                if (values[0] is not ("mode:buff" or "mode:rune")) return "光之剑选择的效果无效";
                if (!player.Hand.Any(card => card.InstanceId == values[1])) return "光之剑选择的弃牌已失效";
                if (values[0] == "mode:buff" && (values.Length != 3
                    || FindOnField(player, values[2], out var row, out _) is not { } lightTarget || row != 0
                    || !IsFieldLegion(lightTarget) || !L12StructuredCardRules.HasFaction(player, lightTarget, "otherworld")))
                    return "光之剑选择的前排彼界军团已失效";
                return null;
            }
            case "horusRevive":
            {
                var mode = values.FirstOrDefault();
                if (mode is not ("mode:tomb-guards" or "mode:morale-legions"))
                    return "荷鲁斯的费用支付方式无效";
                var paymentCost = QuoteActiveMorale(player, source, ability, mode).Total;
                var costStart = 1 + paymentCost;
                var entryIndex = costStart + 2;
                var resourceIds = values.Skip(1).Take(paymentCost).ToArray();
                var costIds = values.Skip(costStart).Take(2).ToArray();
                if ((values.Length != entryIndex + 2 && values.Length != entryIndex + 3)
                    || resourceIds.Length != paymentCost || costIds.Length != 2
                    || costIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 2)
                    return "荷鲁斯的费用、墓地军团或位置选择不完整";
                // CommitActiveAbility 在真正提交前会把玩家点选的资源预付，并放入等量
                // 临时士气作为只供下层 ConsumeMorale 使用的一次性凭证。
                if (player.TemporaryMorale < paymentCost
                    && !CanConsumeSelectedResources(player, paymentCost, resourceIds))
                    return "荷鲁斯选择的士气资源已失效";
                var costs = costIds.Select(id => FindOnField(player, id, out _, out _)).ToArray();
                if (costs.Any(card => card is null || !IsFieldLegion(card))) return "荷鲁斯选择的弃置军团已失效";
                if (mode == "mode:tomb-guards"
                    && costs.Any(card => !L12StructuredCardSemantics.IsTombGuard(card!.CardId)))
                    return "荷鲁斯选择的〈陵墓守卫〉费用已失效";
                var entryId = values[entryIndex];
                var entry = player.Graveyard.FirstOrDefault(card => card.InstanceId == entryId)
                    ?? costs.OfType<L12CardInstance>().FirstOrDefault(card => card.InstanceId == entryId);
                if (entry is null || entry.CardType != "legion" || entry.CurrentTroops > 2000
                    || !L12StructuredCardRules.HasFaction(player, entry, "taiyangcheng"))
                    return "荷鲁斯选择的墓地军团已失效";
                var choice = values.Length == entryIndex + 3 ? values[^2] : null;
                if (!IsDeclaredEntrySlotLegal(player, entry, choice, values[^1]))
                {
                    var (row, slot) = ParseSlot(values[^1]);
                    if (DeclaredEntryBattlefield(controller, choice) != controller
                        || row is < 0 or > 1 || (uint)slot >= (uint)BoardColumns
                        || row == 1 && L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId))
                        return "荷鲁斯选择的登场位置无效";
                    if (player.Field[row][slot] is not { } occupant
                        || !costIds.Contains(occupant.InstanceId, StringComparer.OrdinalIgnoreCase))
                        return "荷鲁斯选择的登场位置已被其他军团占用";
                }
                return null;
            }
            case "sifCycle":
            {
                var representation = values.SingleOrDefault(value => value.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase));
                var cardIds = values.Where(value => !value.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase)).ToArray();
                var selected = cardIds.Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(id => player.Graveyard.FirstOrDefault(card => card.InstanceId == id
                        && L12StructuredCardRules.HasFaction(player, card, "asgard") && CanEnterHandOrLibrary(card)))
                    .ToArray();
                var selectedCards = selected.OfType<L12CardInstance>().ToArray();
                return selectedCards.Length == cardIds.Length
                    && L12StructuredCardRules.IsExactGraveFactionRepresentation(player, selectedCards, representation,
                        "asgard", 3, legionOnly: false)
                    ? null : "西芙选择的墓地卡牌无法合计视为3张阿斯加德卡牌";
            }
            case "athenaFrontBuff":
                if (values.Length is < 2 or > 4 || !player.Hand.Any(card => card.InstanceId == values[0])
                    || !player.Morale.Any(card => card.InstanceId == values[1] && CanToggleMoraleFace(card)))
                    return "雅典娜选择的弃牌费用或士气已失效";
                if (values.Skip(2).Distinct(StringComparer.OrdinalIgnoreCase).Count() != values.Length - 2
                    || values.Skip(2).Any(id => player.Field[0].All(card => card?.InstanceId != id
                        || !IsFieldLegion(card) || !L12StructuredCardRules.HasFaction(player, card, "olympus"))))
                    return "雅典娜选择的前排奥林匹斯军团已失效";
                return null;
            case "nuadaReadyMorale":
                return player.SpecialZones.Runes >= 2 && values.Length <= 2
                    && values.Distinct(StringComparer.OrdinalIgnoreCase).Count() == values.Length
                    && values.All(id => player.Morale.Any(card => card.InstanceId == id && card.Tapped))
                    ? null : "银臂努阿达选择的符文费用或休整士气已失效";
            case "skyCityDiscount":
                return values.Length == 0 ? null : "探寻天空之城无需选择目标";
            case "telemachusTopThree":
                return values is ["mode:use"] && !source.Tapped
                    ? null : "特勒马科斯必须为活跃状态并确认发动";
            default:
                return null;
        }
    }

    private CommandResult? TryCommitStarterRemainingActiveAbility(int controller, L12CardInstance source,
        string ability, string? target, string onceKey)
    {
        if (ability is not ("oasisDancerBuff" or "christinaFreeTactic" or "kaneMillOne" or "oiranTransfer" or "lightSwordActive" or "horusRevive" or "sifCycle" or "athenaFrontBuff" or "nuadaReadyMorale" or "skyCityDiscount" or "telemachusTopThree"))
            return null;
        var player = State.Players[controller];
        var values = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
        if (ValidateStarterRemainingActiveDeclaration(controller, source, ability, target) is { } error)
            return CommandResult.Reject(error);
        switch (ability)
        {
            case "oasisDancerBuff":
            case "christinaFreeTactic":
            case "kaneMillOne":
            case "oiranTransfer":
            case "lightSwordActive":
                source.Tapped = true;
                AddEvent("cost", controller, $"{source.Name}主动休整", source);
                if (ability == "lightSwordActive")
                {
                    MoveHandToGrave(player, values[1], causedByEffect: false);
                    AddEvent("cost", controller, "光之剑弃置1张手牌", source);
                }
                break;
            case "horusRevive":
                var horusMode = values[0];
                var usesMoraleLegionCost = horusMode == "mode:morale-legions";
                var waived = usesMoraleLegionCost ? Math.Min(1, player.MasterMoraleWaiverCredit) : 0;
                var paymentCost = usesMoraleLegionCost ? 1 - waived : 0;
                var selectedResourceIds = values.Skip(1).Take(paymentCost).ToArray();
                if (usesMoraleLegionCost)
                {
                    var resourcesToConsume = player.TemporaryMorale >= paymentCost
                        ? TemporaryMoralePaymentChoices(player).Take(paymentCost).ToArray()
                        : selectedResourceIds;
                    if (!TryConsumeSelectedResources(player, paymentCost, resourcesToConsume))
                        return CommandResult.Reject("需要消耗1士气");
                    player.MasterMoraleWaiverCredit -= waived;
                }
                // The shared commit consumes the surcharge. Its selected resources still
                // precede the two field costs, even when the printed cost is waived.
                var totalSelected = QuoteActiveMorale(player, source, ability, horusMode).Total;
                var selectedCostIds = values.Skip(1 + totalSelected).Take(2).ToArray();
                var costs = selectedCostIds.Select(id => FindOnField(player, id, out _, out _)!).ToArray();
                foreach (var cost in costs)
                    if (!RemoveFromField(player, cost, true, "作为荷鲁斯效果的费用弃置", leaveKind: L12FieldLeaveKind.Discard))
                        return CommandResult.Reject("荷鲁斯选择的弃置军团已失效");
                var paid = totalSelected == 0 ? "" : $"消耗{totalSelected}士气并";
                var discarded = usesMoraleLegionCost ? "军团" : "〈陵墓守卫〉";
                AddEvent("cost", controller, $"荷鲁斯{paid}弃置2张我方{discarded}", [source, .. costs]);
                break;
            case "sifCycle":
                var sifCardIds = values.Where(value => !value.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase)).ToArray();
                MoveGraveToLibraryBottom(player, sifCardIds.Select(id => player.Graveyard.First(card => card.InstanceId == id)));
                var sifRepresentation = values.SingleOrDefault(value => value.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase));
                var sifRepresentationText = sifRepresentation is null ? string.Empty : "；〈渴求死亡的勇士〉折算张数由玩家选择";
                AddEvent("cost", controller, $"西芙将墓地{sifCardIds.Length}张实体阿斯加德卡牌依序返回牌库底部，合计视为3张{sifRepresentationText}", source);
                break;
            case "athenaFrontBuff":
                var discard = player.Hand.First(card => card.InstanceId == values[0]);
                MoveHandToGrave(player, discard.InstanceId, causedByEffect: false, source);
                AddEvent("cost", controller, "雅典娜弃置1张手牌", source, discard);
                break;
            case "nuadaReadyMorale":
                if (!L12S2ZoneOps.SpendRunes(player, 2)) return CommandResult.Reject("需要消耗2符文");
                AddEvent("cost", controller, "银臂努阿达消耗2符文", source);
                break;
            case "telemachusTopThree":
                if (source.Tapped) return CommandResult.Reject("特勒马科斯必须为活跃状态");
                source.Tapped = true;
                AddEvent("cost", controller, "特勒马科斯主动休整", source);
                break;
        }
        RecordLimitedActiveAbilityUse(player, source, ability);
        var data = new Dictionary<string, string> { ["ability"] = ability };
        if (values.Length > 0) data["target"] = string.Join('|', values);
        if (ability == "lightSwordActive")
            DeclarePresentationBranch(data, "light-sword-active", "mode", values[0]);
        IEnumerable<string>? publicTargets = null;
        if (ability == "oiranTransfer")
        {
            data["compositePlan"] = "starter-oiran-active";
            data["compositeSegment"] = "0";
            data["compositeResponseScope"] = "single-effect";
            data["atomicFlow"] = "oiran-enemy-debuff";
            data["atomicContinuation"] = "true";
            data["declared:enemyTarget"] = values[0];
            data["declared:ownTarget"] = values[1];
            publicTargets = [values[0]];
        }
        else if (ability == "athenaFrontBuff")
        {
            data["compositePlan"] = "starter-athena-active";
            data["compositeSegment"] = "0";
            data["atomicFlow"] = "athena-morale-flip";
            data["atomicContinuation"] = "true";
            data["declared:flipTarget"] = values[1];
            data["declared:buffTargets"] = string.Join('|', values.Skip(2));
            publicTargets = values.Skip(1);
        }
        else if (ability == "horusRevive")
        {
            data["compositePlan"] = "starter-horus-active";
            data["compositeSegment"] = "0";
            data["atomicFlow"] = "horus-revive";
            data["atomicContinuation"] = "true";
            var hasBattlefield = ParseEffectEntryBattlefieldChoice(values[^2]) is not null;
            var entry = hasBattlefield ? values[^3] : values[^2];
            data["declared:entryCard"] = entry;
            if (hasBattlefield) data["declared:entryBattlefield"] = values[^2];
            data["declared:entrySlot"] = values[^1];
            publicTargets = [entry];
        }
        else if (ability == "telemachusTopThree")
        {
            foreach (var pair in CompositeFirstSegmentData("active:ST05-06:telemachusTopThree",
                         new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                data[pair.Key] = pair.Value;
        }
        else if (ability == "nuadaReadyMorale")
        {
            data["compositePlan"] = "starter-nuada-active";
            data["compositeSegment"] = "0";
            data["atomicFlow"] = "nuada-ready-morale";
            data["atomicContinuation"] = "true";
            data["declared:readyTargets"] = string.Join('|', values);
            publicTargets = values;
        }
        PushEffect(controller, source, "active", "主动效果", publicTargets, data);
        return CommandResult.Ok();
    }

    private bool TryResolveStarterRemainingActiveEffect(L12StackItem item, L12CardInstance? source,
        string ability)
    {
        if (ability is not ("oasisDancerBuff" or "christinaFreeTactic" or "kaneMillOne" or "oiranTransfer" or "lightSwordActive" or "horusRevive" or "sifCycle" or "athenaFrontBuff" or "nuadaReadyMorale" or "skyCityDiscount" or "telemachusTopThree"))
            return false;
        var player = State.Players[item.Controller];
        var values = item.Data.GetValueOrDefault("target", string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries);
        switch (ability)
        {
            case "oasisDancerBuff":
                foreach (var legion in PublicLegions(player).Where(card => L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")))
                    AddTimedModifier(legion, 1000, 0, State.TurnSerial, source?.Name ?? "绿洲的舞女");
                AddEvent("effect", item.Controller, "绿洲的舞女使我方所有【太阳城】军团本回合兵力+1000", source is null ? [] : [source]);
                break;
            case "christinaFreeTactic":
                player.UsedAbilities.Add($"starter-christina-free-tactic:{State.TurnSerial}");
                AddEvent("effect", item.Controller, "本回合从手牌打出的下1张费用不高于3的主动战术无需消耗费用，改为对我方主宰造成1点伤害", source is null ? [] : [source]);
                break;
            case "kaneMillOne":
            {
                var hadCard = player.Library.Count > 0;
                Mill(player, 1, "送葬者凯恩主动效果");
                if (hadCard)
                    AddEvent("effect", item.Controller, "送葬者凯恩弃置我方牌库顶部1张牌", source is null ? [] : [source]);
                break;
            }
            case "oiranTransfer":
            {
                var flow = item.Data.GetValueOrDefault("atomicFlow");
                if (flow == "oiran-enemy-debuff")
                {
                    var targetId = CompositeDeclared(item, "enemyTarget").SingleOrDefault();
                    var enemy = ResolveDeclaredEnemyLegionTarget(item, targetId,
                        predicate: null, "仍为对方公开军团");
                    if (enemy is not null)
                    {
                        AddTimedModifier(enemy, -1000, 0, State.TurnSerial, source?.Name ?? "吉原的花魁");
                        AddEvent("effect", item.Controller,
                            $"吉原的花魁使〈{enemy.Name}〉本回合兵力-1000", enemy);
                    }
                }
                else if (flow == "oiran-own-buff")
                {
                    var targetId = CompositeDeclared(item, "ownTarget").SingleOrDefault();
                    var own = ResolveDeclaredOwnLegionTarget(item, targetId,
                        predicate: null, "仍为我方军团");
                    if (own is not null)
                    {
                        AddTimedModifier(own, 1000, 0, State.TurnSerial, source?.Name ?? "吉原的花魁");
                        AddEvent("effect", item.Controller,
                            $"吉原的花魁使〈{own.Name}〉本回合兵力+1000", own);
                    }
                }
                else
                {
                    // 兼容升级前已持久化、尚未带组合段身份的在途堆叠。旧项目仍按
                    // 原声明顺序结算，但日志只记录实际仍合法的对象，避免伪记全成功。
                    var enemy = DeclaredEnemyTarget(item.Controller, values.ElementAtOrDefault(0));
                    var own = FindOnField(player, values.ElementAtOrDefault(1), out _, out _);
                    if (enemy is not null)
                    {
                        AddTimedModifier(enemy, -1000, 0, State.TurnSerial, source?.Name ?? "吉原的花魁");
                        AddEvent("effect", item.Controller,
                            $"吉原的花魁使〈{enemy.Name}〉本回合兵力-1000", enemy);
                    }
                    if (own is not null && IsFieldLegion(own))
                    {
                        AddTimedModifier(own, 1000, 0, State.TurnSerial, source?.Name ?? "吉原的花魁");
                        AddEvent("effect", item.Controller,
                            $"吉原的花魁使〈{own.Name}〉本回合兵力+1000", own);
                    }
                    if (enemy is null || own is null || !IsFieldLegion(own))
                        AddEvent("effect-failed", item.Controller,
                            "吉原的花魁升级前在途效果的部分对象已失效，仅结算仍合法对象",
                            source is null ? [] : [source]);
                }
                FinishStackItem(item);
                return true;
            }
            case "lightSwordActive":
                if (values.ElementAtOrDefault(0) == "mode:rune")
                {
                    GrantRunesForEffect(item, player, 1, "光之剑使我方获得1符文", source);
                }
                else if (ResolveDeclaredOwnLegionTarget(item, values.ElementAtOrDefault(2),
                             card => FindOnField(player, card.InstanceId, out var row, out _) is not null
                                 && row == 0
                                 && L12StructuredCardRules.HasFaction(player, card, "otherworld"),
                             "位于前排且具有有效【彼界】特征") is { } target)
                {
                    ApplyPlayerThisTurnTroopsModifier(target, 2000, item.Controller, source?.Name ?? "光之剑");
                }
                break;
            case "horusRevive":
                _ = TrySummonFromAnyPrivateZone(player, item.Controller,
                    values.ElementAtOrDefault(values.Length - 2) ?? string.Empty,
                    values.ElementAtOrDefault(values.Length - 1) ?? string.Empty,
                    tapped: true, presentationOwner: item);
                break;
            case "sifCycle":
                if (!Draw(player, 1))
                {
                    AddEvent("effect-failed", item.Controller,
                        "西芙效果抽牌时牌库为空", source is null ? [] : [source]);
                    SetWinner(OpposingLeader(item.Controller), "西芙效果抽牌时牌库为空");
                }
                break;
            case "athenaFrontBuff":
                // New declarations are split by TryResolveStarterRemainingEffect. Keep this
                // fallback for serialized games created before the structured plan existed.
                if (item.Data.ContainsKey("compositePlan")) return false;
                ResolveStarterAthenaMoraleFlip(item, source, values.ElementAtOrDefault(1));
                ResolveStarterAthenaFrontBuff(item, source, values.Skip(2));
                break;
            case "nuadaReadyMorale":
                // 裁定（用户 2026-11-27）：效果把休整士气转为活跃走 effect-ready 管线，对手可响应。
                foreach (var id in values)
                    if (player.Morale.FirstOrDefault(card => card.InstanceId == id) is { Tapped: true } target)
                    {
                        var nuadaSource = source ?? FindSource(item) ?? item.SourceSnapshot;
                        if (nuadaSource is not null)
                            ReadyMoraleByEffect(item.Controller, nuadaSource, target, "银臂努阿达使士气转为活跃");
                        else
                            target.Tapped = false;
                    }
                AddEvent("effect", item.Controller, $"银臂努阿达将{values.Length}张士气转为活跃", source is null ? [] : [source]);
                _ = AdvanceTrial(item.Controller, 2, source);
                break;
            case "skyCityDiscount":
                player.NextOtherworldLegionEntryDiscount++;
                AddEvent("effect", item.Controller, "本回合下一张彼界军团登场费用-1", source is null ? [] : [source]);
                break;
            case "telemachusTopThree":
            {
                var top = player.Library.Take(3).ToArray();
                if (top.Length == 0)
                {
                    item.Data["effectResultStatus"] = "skipped";
                    AddEvent("effect-noop", item.Controller, "特勒马科斯结算时牌库为空，跳过查看与选择", source is null ? [] : [source]);
                    FinishStackItem(item);
                    return true;
                }
                item.Data["telemachusTop"] = string.Join('|', top.Select(card => card.InstanceId));
                var choices = top.Where(card => card.CardType == "legion"
                            && L12StructuredCardRules.IsRangedLegion(card)
                        || card.CardType == "tactic"
                            && L12StructuredCardRules.HasFaction(player, card, "olympus"))
                    .Select(card => card.InstanceId).ToArray();
                if (choices.Length == 0)
                {
                    BeginAllTopBottomReorder(item, "telemachus", top.Select(card => card.InstanceId),
                        "特勒马科斯：调整其余卡牌的顺序，然后将其全部返回牌库顶部或全部返回牌库底部");
                    return true;
                }
                var data = new Dictionary<string, string>
                {
                    ["displayCardIds"] = string.Join('|', top.Select(card => card.InstanceId)),
                };
                foreach (var card in top) AddPromptCardData(data, card);
                AddUnavailableCardChoiceReasons(data, top.Select(card => card.InstanceId), choices,
                    "只能选择【远程】军团或【奥林匹斯】战术卡");
                CreateDelayedPublicResolutionPrompt(item, "card",
                    "特勒马科斯：选择1张【远程】军团或【奥林匹斯】战术卡，展示并加入手牌",
                    choices, "starter-telemachus-pick", data, isPrivate: true, min: 1, max: 1);
                return true;
            }
        }
        FinishStackItem(item);
        return true;
    }

    private bool TryBeginStarterRemainingTriggerDeclaration(L12TriggerCandidate candidate,
        L12CardInstance source, string plan)
    {
        var player = State.Players[candidate.Controller];
        var opponent = State.Players[OpposingLeader(candidate.Controller)];
        var steps = new List<L12ActivationSelectionStep>();
        List<string> OptionalModes(bool canUse) => canUse ? ["mode:none", "mode:use"] : ["mode:none"];

        switch (plan)
        {
            case "zhaoyun-enter-charge":
            case "zhaoyun-kill-piercing":
            case "crossbow-ready":
            case "wangzhaojun-draw":
            {
                if (plan == "zhaoyun-kill-piercing"
                    && !HasEligiblePiercingTriggerFacts(candidate.Data))
                {
                    RemoveUnstackedTriggerCandidate(candidate, "赵云不是完成本次击杀的进攻军团");
                    return true;
                }
                var onceKey = plan == "crossbow-ready" ? $"trigger:starter-crossbow-ready:{source.InstanceId}:{State.TurnSerial}" : null;
                var canUse = player.Morale.Count > 0 && (onceKey is null || !player.UsedAbilities.Contains(onceKey));
                var effectText = plan switch
                {
                    "zhaoyun-enter-charge" => "赵云：是否返还1张士气并获得冲锋？",
                    "zhaoyun-kill-piercing" => "赵云：是否返还1张士气，以剩余兵力对对方主宰发动1次贯穿进攻？",
                    "crossbow-ready" => "诸葛连弩兵：是否返还1张士气，将此军团转为活跃？",
                    _ => "王昭君：是否返还1张士气并抽取1张牌？",
                };
                steps.Add(StarterStep("option", "mode", effectText, OptionalModes(canUse)));
                steps.Add(StarterStep("target-morale", "returnCost", $"{source.Name}：选择返还的1张士气",
                    player.Morale.Select(card => card.InstanceId), requiredChoice: "mode:use", isCostSelection: true));
                if (onceKey is not null) candidate.Data["onceKey"] = onceKey;
                break;
            }
            case "kane-enter-mill":
                steps.Add(StarterStep("option", "mode", "送葬者凯恩：是否弃置我方牌库顶部2张牌？",
                    OptionalModes(player.Library.Count > 0)));
                break;
            case "hidden-pass-summon":
            {
                var entries = player.Hand.Where(card => card.CardType == "legion" && L12StructuredCardRules.CurrentCostAtMost(card, 4)
                        && CanSummonLegionFromHand(player, card)
                        && L12StructuredCardRules.HasFaction(player, card, "tianting")
                        && EffectEntryBattlefieldChoices(candidate.Controller, card, candidate).Any())
                    .Select(card => card.InstanceId).ToList();
                var sourceSlot = FreshSetCounterSourceVacatedEntrySlot(candidate, candidate.Controller);
                var canUse = player.Morale.Count > 0 && entries.Count > 0;
                steps.Add(StarterStep("option", "mode",
                    "暗度陈仓：是否返还1张士气，从我方手牌中将1张费用不高于4的【天廷】军团活跃登场？",
                    OptionalModes(canUse)));
                steps.Add(StarterStep("target-morale", "returnCost", "暗度陈仓：选择返还的1张士气",
                    player.Morale.Select(card => card.InstanceId), requiredChoice: "mode:use", isCostSelection: true));
                steps.Add(StarterStep("hand-card", "entryCard",
                    "暗度陈仓：选择手牌中1张费用不高于4的【天廷】军团",
                    entries, requiredChoice: "mode:use"));
                steps.Add(PublicTriggerStep("effect-entry-battlefield", "entryBattlefield",
                    "暗度陈仓：选择登场战场", ["dynamic"], referenceKey: "entryCard",
                    requiredChoice: "mode:use", includeSourceSlotAfterCost: sourceSlot is not null));
                steps.Add(PublicTriggerStep(sourceSlot is null ? "effect-entry-slot" : "prospective-entry-slot",
                    "entrySlot", "暗度陈仓：选择该军团活跃登场的位置", ["dynamic"], referenceKey: "entryCard",
                    requiredChoice: "mode:use", includeSourceSlotAfterCost: sourceSlot is not null));
                break;
            }
            case "change-rested-morale":
                steps.Add(StarterStep("option", "mode",
                    "嫦娥：是否从士气牌库追加1张休整的士气？",
                    OptionalModes(player.MoraleDeck.Count > 0)));
                break;
            case "tomb-defender-debuff":
            {
                var target = DeclaredEnemyTarget(candidate.Controller,
                    candidate.Data.GetValueOrDefault("target"));
                steps.Add(StarterStep("option", "mode",
                    target is null
                        ? "陵墓的守卫者：触发目标已经离场"
                        : $"陵墓的守卫者：是否使〈{target.Name}〉本回合兵力-3000？",
                    OptionalModes(target is not null)));
                break;
            }
            case "kojiro-discard":
                if (player.Hand.Count > opponent.Hand.Count || opponent.Hand.Count == 0)
                {
                    RemoveUnstackedTriggerCandidate(candidate,
                        "佐佐木小次郎进攻时双方手牌数量不符合条件，未生成空堆叠项");
                    return true;
                }
                candidate.Data["starterConditionLocked"] = "true";
                candidate.Data["declaration-complete"] = "true";
                return false;
            case "kojiro-death-kill":
            {
                var targets = PublicLegions(opponent).Where(card => card.OriginalTroops <= 2000)
                    .Select(card => card.InstanceId).ToList();
                steps.Add(StarterSelectionStep("field-legion", "enemyTargets",
                    "佐佐木小次郎：可选择对方最多2张原本兵力不高于2000的军团击杀",
                    targets, 0, 2, opponent.PlayerIndex, autoSelectWhenExact: targets.Count == 0));
                break;
            }
            case "kai-master-waiver":
                candidate.Data["declaration-complete"] = "true";
                return false;
            case "kagutsuchi-buff":
            {
                var target = FindOnField(player, candidate.Data.GetValueOrDefault("target"), out _, out _);
                var moraleCost = player.MasterMoraleWaiverUntilTurn >= State.TurnSerial ? 0 : 1;
                var modes = new List<string>();
                if (target is not null && ActiveResourceCount(player) >= moraleCost) modes.Add("mode:morale");
                if (target is not null && player.Hand.Count > 0) modes.Add("mode:discard");
                modes.Add("mode:none");
                var resources = CompositeOrdinaryPaymentChoices(player).ToList();
                steps.Add(StarterSelectionStep("option", "mode",
                    target is null ? "迦具土：触发目标已经离场" : $"迦具土：是否使〈{target.Name}〉本回合兵力+2000？",
                    modes, 1, 1, labels: new()
                    {
                        ["mode:none"] = "不发动",
                        ["mode:morale"] = moraleCost == 0 ? "无需消耗士气" : "消耗1士气",
                        ["mode:discard"] = "弃置1张手牌",
                    }));
                steps.Add(new L12ActivationSelectionStep
                {
                    Kind = "resource-payment", DeclarationKey = "moraleCost",
                    Text = "迦具土：选择用于支付1士气的资源", ValidChoices = resources,
                    MinChoose = moraleCost, MaxChoose = moraleCost, RequiredDeclaredChoice = "mode:morale",
                    AutoSelectWhenExact = resources.Count == moraleCost,
                    AutoSelectEquivalentOrdinaryMorale = true,
                    CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed,
                    IsCostSelection = true,
                });
                steps.Add(StarterStep("hand-card", "discardCost", "迦具土：选择弃置的1张手牌",
                    player.Hand.Select(card => card.InstanceId), requiredChoice: "mode:discard", isCostSelection: true));
                break;
            }
            case "gareth-kill-ready":
                if (candidate.Data.GetValueOrDefault("killed") != "true")
                {
                    RemoveUnstackedTriggerCandidate(candidate, "加雷斯本次进攻没有完成击杀");
                    return true;
                }
                steps.Add(StarterStep("option", "mode",
                    "加雷斯：是否将此军团转为活跃，并使其本回合兵力+2000？",
                    OptionalModes(FindOnField(player, source.InstanceId, out _, out _) is not null)));
                break;
            case "aeneas-promotion-search":
                // 牌库中的具体远程军团是隐藏信息；此时只声明是否发动，身份延迟到结算。
                steps.Add(StarterStep("option", "mode",
                    "埃涅阿斯：是否在结算时查看牌库，选择最多2张远程军团活跃登场？",
                    OptionalModes(player.Library.Count > 0 && EmptySlots(player).Any())));
                break;
            case "nuada-rune-buff":
            {
                var targets = PublicLegions(player)
                    .Where(card => L12StructuredCardRules.HasFaction(player, card, "otherworld"))
                    .Select(card => card.InstanceId).ToList();
                if (targets.Count == 0)
                {
                    CleanupPublicTriggerReservation(candidate);
                    State.PendingTriggerStackCandidates.Remove(candidate);
                    AddEvent("ability-cancelled", candidate.Controller,
                        "银臂努阿达：已消耗符文，当前没有可选择的【彼界】军团");
                    AdvanceTriggerBatches();
                    return true;
                }
                steps.Add(StarterStep("field-legion", "buffTarget",
                    "已消耗符文，可选择我方1张【彼界】军团，本回合兵力+1000。",
                    targets));
                break;
            }
            case "akhenaten-death-heal":
            {
                steps.Add(StarterStep("option", "mode",
                    "阿肯那顿：是否弃置1张手牌，使我方主宰增加1点血量？",
                    OptionalModes(player.Hand.Count > 0)));
                steps.Add(StarterStep("hand-card", "discardCost", "阿肯那顿：选择弃置的1张手牌",
                    player.Hand.Select(card => card.InstanceId), requiredChoice: "mode:use", isCostSelection: true));
                break;
            }
            case "light-sword-enter-kill":
            {
                var targets = PublicLegions(opponent).Where(card => card.OriginalTroops <= 2000)
                    .Select(card => card.InstanceId).ToList();
                steps.Add(StarterStep("option", "mode",
                    "光之剑：是否击杀对方最多2张原本兵力不高于2000的军团？",
                    OptionalModes(targets.Count > 0)));
                steps.Add(StarterSelectionStep("field-legion", "enemyTargets",
                    "光之剑：选择对方最多2张原本兵力不高于2000的军团",
                    targets, 0, 2, opponent.PlayerIndex, requiredChoice: "mode:use"));
                break;
            }
            case "sky-city-completion":
                steps.Add(StarterSelectionStep("option", "runeMode",
                    "探寻天空之城：是否获得2符文？", ["mode:none", "mode:use"], 1, 1,
                    labels: new() { ["mode:none"] = "不获得符文", ["mode:use"] = "获得2符文" }));
                steps.Add(StarterSelectionStep("option", "healMode",
                    "探寻天空之城：是否使我方主宰增加2点血量？", ["mode:none", "mode:use"], 1, 1,
                    labels: new() { ["mode:none"] = "不增加血量", ["mode:use"] = "增加2点血量" }));
                steps.Add(StarterSelectionStep("option", "drawMode",
                    "探寻天空之城：是否抽取1张牌？", ["mode:none", "mode:use"], 1, 1,
                    labels: new() { ["mode:none"] = "不抽牌", ["mode:use"] = "抽取1张牌" }));
                break;
            default:
                return false;
        }

        var result = BeginPendingActivationSequence(candidate.Controller, source,
            "public-trigger-declaration", steps, candidate.CandidateId);
        if (!result.Accepted)
            RemoveUnstackedTriggerCandidate(candidate, result.Error ?? $"〈{source.Name}〉当前无法发动");
        return true;
    }

    private bool TryCompleteStarterRemainingTriggerDeclaration(L12TriggerCandidate candidate,
        L12PendingActivation activation, string plan)
    {
        var player = State.Players[candidate.Controller];
        var source = FindAuthoritativeCard(candidate.SourceInstanceId) ?? candidate.SourceSnapshot
            ?? CreatePlayerCard(candidate.SourceCardId, candidate.SourceInstanceId, candidate.Controller);
        var mode = activation.DeclaredValues.GetValueOrDefault("mode", []).SingleOrDefault();
        var optionalDeclined = plan is "zhaoyun-enter-charge" or "zhaoyun-kill-piercing" or "crossbow-ready"
                or "wangzhaojun-draw" or "kane-enter-mill" or "hidden-pass-summon"
                or "change-rested-morale" or "tomb-defender-debuff"
                or "kagutsuchi-buff" or "gareth-kill-ready" or "aeneas-promotion-search" or "nuada-rune-buff"
                or "akhenaten-death-heal" or "light-sword-enter-kill"
            && mode == "mode:none";
        if (plan == "sky-city-completion")
        {
            var selectedSegments = new[]
                {
                    ("runeMode", "runes"), ("healMode", "heal"), ("drawMode", "draw"),
                }
                .Where(pair => activation.DeclaredValues.GetValueOrDefault(pair.Item1, []).SingleOrDefault() == "mode:use")
                .Select(pair => pair.Item2).ToArray();
            if (selectedSegments.Length == 0)
                optionalDeclined = true;
            else
            {
                candidate.Data["trialCompletionPlan"] = "sky-city";
                candidate.Data["skySegments"] = string.Join('|', selectedSegments);
                candidate.Data["trialSegment"] = "0";
                candidate.Data["stackText"] = StarterSkySegmentText(selectedSegments[0]);
            }
        }
        if (optionalDeclined)
        {
            CleanupPublicTriggerReservation(candidate);
            State.PendingTriggerStackCandidates.Remove(candidate);
            AddTriggerDeclarationEvent("ability-cancelled", candidate,
                $"〈{candidate.SourceName}〉的可选效果未发动，未进入堆叠");
            AdvanceTriggerBatches();
            AdvanceCombatTimelineIfIdle();
            return true;
        }

        string? error = null;
        switch (plan)
        {
            case "zhaoyun-enter-charge":
            case "zhaoyun-kill-piercing":
            case "crossbow-ready":
            case "wangzhaojun-draw":
            {
                var ids = activation.DeclaredValues.GetValueOrDefault("returnCost", []);
                if (ids.Count != 1 || !CanReturnSelectedMoraleById(player, ids, 1))
                    error = $"{source.Name}选择的返还士气已失效；未支付费用且效果未入栈";
                break;
            }
            case "tomb-defender-debuff":
                if (DeclaredEnemyTarget(candidate.Controller, candidate.Data.GetValueOrDefault("target")) is null)
                    error = "陵墓的守卫者对应的位移军团已离场；效果未入栈";
                break;
            case "kojiro-death-kill":
            {
                var targets = activation.DeclaredValues.GetValueOrDefault("enemyTargets", []);
                if (targets.Count > 2 || targets.Distinct(StringComparer.OrdinalIgnoreCase).Count() != targets.Count
                    || targets.Any(id => DeclaredEnemyTarget(candidate.Controller, id,
                        card => card.OriginalTroops <= 2000) is null))
                    error = "佐佐木小次郎选择的军团已失效；效果未入栈";
                break;
            }
            case "kagutsuchi-buff":
            {
                var target = FindOnField(player, candidate.Data.GetValueOrDefault("target"), out _, out _);
                var moraleCost = player.MasterMoraleWaiverUntilTurn >= State.TurnSerial ? 0 : 1;
                if (target is null) error = "迦具土对应的军团已离场；未支付费用且效果未入栈";
                else if (mode == "mode:morale" && !CanConsumeSelectedResources(player, moraleCost,
                             activation.DeclaredValues.GetValueOrDefault("moraleCost", [])))
                    error = "迦具土选择的支付资源已失效；未支付费用且效果未入栈";
                else if (mode == "mode:discard" && !player.Hand.Any(card => card.InstanceId ==
                             activation.DeclaredValues.GetValueOrDefault("discardCost", []).SingleOrDefault()))
                    error = "迦具土选择的弃牌已失效；未支付费用且效果未入栈";
                else if (mode is not ("mode:morale" or "mode:discard"))
                    error = "迦具土的费用方式无效；效果未入栈";
                break;
            }
            case "nuada-rune-buff":
                if (FindOnField(player,
                        activation.DeclaredValues.GetValueOrDefault("buffTarget", []).SingleOrDefault(), out _, out _)
                    is not { } nuadaTarget || !L12StructuredCardRules.HasFaction(player, nuadaTarget, "otherworld"))
                    error = "银臂努阿达选择的彼界军团已失效；效果未入栈";
                break;
            case "akhenaten-death-heal":
                if (!player.Hand.Any(card => card.InstanceId ==
                        activation.DeclaredValues.GetValueOrDefault("discardCost", []).SingleOrDefault()))
                    error = "阿肯那顿选择的弃牌已失效；未支付费用且效果未入栈";
                break;
            case "light-sword-enter-kill":
            {
                var targets = activation.DeclaredValues.GetValueOrDefault("enemyTargets", []);
                if (targets.Count > 2 || targets.Distinct(StringComparer.OrdinalIgnoreCase).Count() != targets.Count
                    || targets.Any(id => DeclaredEnemyTarget(candidate.Controller, id,
                        card => card.OriginalTroops <= 2000) is null))
                    error = "光之剑选择的军团已失效；效果未入栈";
                break;
            }
            case "hidden-pass-summon":
            {
                var returnCost = activation.DeclaredValues.GetValueOrDefault("returnCost", []);
                var entryId = activation.DeclaredValues.GetValueOrDefault("entryCard", []).SingleOrDefault();
                var slot = activation.DeclaredValues.GetValueOrDefault("entrySlot", []).SingleOrDefault();
                var choice = activation.DeclaredValues.GetValueOrDefault("entryBattlefield", []).SingleOrDefault();
                if (!IsFreshSetCounterTacticTrigger(candidate) || !CanDeclareFreshSetCounterTacticTrigger(candidate)
                    || returnCost.Count != 1 || !CanReturnSelectedMoraleById(player, returnCost, 1)
                    || DeclaredEntryBattlefield(candidate.Controller, choice) is not int battlefield
                    || !player.Hand.Any(card => card.InstanceId == entryId && card.CardType == "legion"
                        && CanSummonLegionFromHand(player, card)
                        && EffectEntryBattlefieldChoices(candidate.Controller, card, candidate).Contains(battlefield)
                        && L12StructuredCardRules.CurrentCostAtMost(card, 4) && L12StructuredCardRules.HasFaction(player, card, "tianting"))
                    || string.IsNullOrWhiteSpace(slot)
                    || !FreshSetCounterEntrySlotsAfterSourceVacates(candidate, battlefield)
                        .Contains(slot, StringComparer.OrdinalIgnoreCase))
                    error = "暗度陈仓选择的士气、手牌军团或登场位置已失效；未返还士气且效果未入栈";
                break;
            }
        }
        if (error is not null)
        {
            RemoveUnstackedTriggerCandidate(candidate, error);
            AdvanceCombatTimelineIfIdle();
            return true;
        }

        candidate.Data["declaration-committing"] = "true";
        if (plan is "zhaoyun-enter-charge" or "zhaoyun-kill-piercing" or "crossbow-ready" or "wangzhaojun-draw")
        {
            var ids = activation.DeclaredValues.GetValueOrDefault("returnCost", []);
            _ = ReturnSelectedMoraleById(player, ids, 1);
            AddEvent("cost", candidate.Controller, $"{source.Name}返还1张士气", source);
        }
        if (plan == "kagutsuchi-buff")
        {
            var moraleCost = player.MasterMoraleWaiverUntilTurn >= State.TurnSerial ? 0 : 1;
            if (mode == "mode:morale")
                _ = TryConsumeSelectedResources(player, moraleCost,
                    activation.DeclaredValues.GetValueOrDefault("moraleCost", []));
            else
            {
                var discard = player.Hand.First(card => card.InstanceId ==
                    activation.DeclaredValues.GetValueOrDefault("discardCost", []).Single());
                MoveHandToGrave(player, discard.InstanceId, causedByEffect: false, source);
            }
            AddEvent("cost", candidate.Controller,
                mode == "mode:morale"
                    ? moraleCost == 0 ? "迦具土本次无需消耗士气" : "迦具土消耗1士气"
                    : "迦具土弃置1张手牌", source);
        }
        else if (plan == "akhenaten-death-heal")
        {
            var discard = activation.DeclaredValues.GetValueOrDefault("discardCost", []).Single();
            MoveHandToGrave(player, discard, causedByEffect: false, source);
            AddEvent("cost", candidate.Controller, "阿肯那顿弃置1张手牌", source);
        }
        else if (plan == "hidden-pass-summon")
        {
            var returnCost = activation.DeclaredValues.GetValueOrDefault("returnCost", []);
            _ = ReturnSelectedMoraleById(player, returnCost, 1);
            AddEvent("cost", candidate.Controller, "暗度陈仓返还1张士气", source);
        }

        foreach (var pair in activation.DeclaredValues)
            candidate.Data[$"declared:{pair.Key}"] = string.Join('|', pair.Value);
        if (plan is "kagutsuchi-buff" or "sky-city-completion")
        {
            candidate.Data["presentationFlow"] = plan;
            RefreshDeclaredPresentationSceneId(candidate, source);
        }
        if (plan == "aeneas-promotion-search")
        {
            candidate.Data["compositePlan"] = "starter-aeneas-promotion";
            candidate.Data["compositeSegment"] = "0";
            candidate.Data["atomicFlow"] = "aeneas-promotion-search";
            candidate.Data["atomicContinuation"] = "true";
        }
        else if (plan == "hidden-pass-summon")
        {
            var composite = CompositeFirstSegmentData("trigger:ST01-10:reaction",
                activation.DeclaredValues);
            foreach (var pair in composite) candidate.Data[pair.Key] = pair.Value;
            RefreshDeclaredPresentationSceneId(candidate, source);
        }
        if (candidate.Data.GetValueOrDefault("target") is { Length: > 0 } fixedTarget)
            candidate.Data["declared:fixedTarget"] = fixedTarget;
        if (candidate.Data.GetValueOrDefault("onceKey") is { Length: > 0 } onceKey)
            player.UsedAbilities.Add(onceKey);
        candidate.Data.Remove("declaration-committing");
        candidate.Data["declaration-complete"] = "true";
        CleanupPublicTriggerReservation(candidate);
        AdvanceTriggerBatches();
        return true;
    }

    private L12TriggerCandidate? BuildStarterKagutsuchiCandidate(int controller, L12CardInstance target)
    {
        var player = State.Players[controller];
        if (L12StructuredCardRules.StarterRemainingPlan(player.MasterId, "legion-attack-timing")
            != "kagutsuchi-buff")
            return null;
        var onceKey = L12MasterTriggeredUsageRules.Key("kagutsuchiBuff", player.PlayerIndex, State.TurnSerial);
        var pendingKey = $"{onceKey}:pending";
        if (player.UsedAbilities.Contains(onceKey) || !player.UsedAbilities.Add(pendingKey)) return null;
        var master = CreateCard(player.MasterId, $"master-{controller}");
        return CreateTriggerCandidate(controller, master, "legion-attack-timing",
            "我方军团进攻或被进攻时效果", new Dictionary<string, string>
            {
                ["target"] = target.InstanceId,
                ["onceKey"] = onceKey,
                ["cleanupReservation"] = pendingKey,
            }, master);
    }

    private void FlushStarterResourceTriggerBatches()
    {
        var candidates = new List<L12TriggerCandidate>();
        foreach (var player in State.Players)
        {
            var returnedEvents = player.PendingStarterMoraleReturnEvents;
            var runeEvents = player.PendingStarterRuneSpendEvents;
            player.PendingStarterMoraleReturnEvents = 0;
            player.PendingStarterRuneSpendEvents = 0;

            if (returnedEvents > 0
                && player.PlayerIndex == State.ActivePlayer
                && player.Faction == "tianting"
                && player.MoraleDeck.Count > 0
                && player.UsedAbilities.Contains("pending:factionZeroRecovery")
                && !player.UsedAbilities.Contains("trigger:factionZeroRecovery")
                && !player.UsedAbilities.Contains("queued:factionZeroRecovery"))
            {
                player.UsedAbilities.Remove("pending:factionZeroRecovery");
                player.UsedAbilities.Add("queued:factionZeroRecovery");
                var faction = CreateCard("S01-01C1", $"faction-{player.PlayerIndex}");
                candidates.Add(CreateTriggerCandidate(player.PlayerIndex, faction, "morale-returned-to-zero",
                    "返还士气后士气为0张时的天廷阵营效果",
                    new Dictionary<string, string>
                    {
                        ["ability"] = "factionZeroRecovery",
                        ["factionZeroEligibleAtReturn"] = "true",
                    }, faction));
            }

            if (returnedEvents > 0 && L12StructuredCardRules.StarterRemainingPlan(player.MasterId,
                    "morale-return") == "change-rested-morale")
            {
                var onceKey = L12MasterTriggeredUsageRules.Key("changeRestedMorale", player.PlayerIndex, State.TurnSerial);
                var pendingKey = $"{onceKey}:pending";
                if (!player.UsedAbilities.Contains(onceKey) && player.UsedAbilities.Add(pendingKey))
                {
                    var master = CreateCard(player.MasterId, $"master-{player.PlayerIndex}");
                    candidates.Add(CreateTriggerCandidate(player.PlayerIndex, master, "morale-return",
                        "我方返还士气时效果", new Dictionary<string, string>
                        {
                            ["onceKey"] = onceKey, ["cleanupReservation"] = pendingKey,
                        }, master));
                }
            }

            if (runeEvents <= 0
                || L12StructuredCardRules.StarterRemainingPlan(player.MasterId, "rune-spent")
                    != "nuada-rune-buff") continue;
            var nuada = CreateCard(player.MasterId, $"master-{player.PlayerIndex}");
            for (var index = 0; index < runeEvents; index++)
                candidates.Add(CreateTriggerCandidate(player.PlayerIndex, nuada, "rune-spent",
                    "我方消耗符文时效果", sourceSnapshot: nuada));
        }
        QueueTriggerCandidates(candidates);
    }

    private static string StarterSkySegmentText(string segment) => segment switch
    {
        "runes" => "探寻天空之城：获得2符文",
        "heal" => "探寻天空之城：我方主宰增加2点血量",
        "draw" => "探寻天空之城：抽取1张牌",
        _ => "探寻天空之城完成效果",
    };

    private CommandResult BeginStarterDisasterAttackDiscard(int controller, L12CardInstance attacker,
        L12AttackTarget target)
        => BeginPendingActivationSequence(controller, attacker, "starter-disaster-attack",
        [
            new L12ActivationSelectionStep
            {
                Kind = "hand-card",
                DeclarationKey = "discardCost",
                Text = "色欲之罪：选择弃置1张手牌以发动进攻",
                ValidChoices = State.Players[controller].Hand.Select(card => card.InstanceId).ToList(),
                MinChoose = 1,
                MaxChoose = 1,
                IsCostSelection = true,
                ChoiceLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["attack-target-type"] = target.Type,
                    ["attack-target-id"] = target.InstanceId ?? string.Empty,
                },
            },
        ]);

    private void CompleteStarterDisasterAttackDiscard(L12PendingActivation activation)
    {
        var targetType = activation.SelectionSteps[0].ChoiceLabels.GetValueOrDefault("attack-target-type", "master");
        var targetId = activation.SelectionSteps[0].ChoiceLabels.GetValueOrDefault("attack-target-id");
        var result = Attack(activation.Controller, new L12Command("attack",
            CardInstanceId: activation.SourceInstanceId,
            CardInstanceIds: activation.DeclaredValues.GetValueOrDefault("discardCost", []),
            Target: new L12AttackTarget(targetType, string.IsNullOrWhiteSpace(targetId) ? null : targetId)));
        if (!result.Accepted)
            AddEvent("ability-rejected", activation.Controller, result.Error ?? "进攻弃牌费用已失效");
    }

    private static string? StarterDeclaredOne(L12StackItem item, string key)
        => item.Data.GetValueOrDefault($"declared:{key}")
            ?.Split('|', StringSplitOptions.RemoveEmptyEntries).SingleOrDefault();

    private static string[] StarterDeclaredMany(L12StackItem item, string key)
        => item.Data.GetValueOrDefault($"declared:{key}")
            ?.Split('|', StringSplitOptions.RemoveEmptyEntries) ?? [];

    private int CountGraveFactionLegions(L12PlayerState player, string faction)
        => player.Graveyard.Sum(card => L12StructuredCardRules.StarterGraveFactionLegionCopies(player, card, faction));

    private bool TryResolveStarterRemainingEffect(L12StackItem item)
    {
        var flow = item.Data.GetValueOrDefault("atomicFlow");
        if (flow is null) return false;
        var player = State.Players[item.Controller];
        switch (flow)
        {
            case "zhaoyun-enter-charge":
                if (FindOnField(player, item.SourceInstanceId, out _, out _) is { } zhaoyun)
                {
                    zhaoyun.HasCharge = true;
                    AddEvent("effect", item.Controller, "赵云获得冲锋", zhaoyun);
                }
                FinishStackItem(item);
                return true;
            case "zhaoyun-kill-piercing":
                if (HasEligiblePiercingTriggerFacts(item.Data)
                    && FindOnField(player, item.SourceInstanceId, out _, out _) is { } piercingZhaoyun)
                {
                    player.UsedAbilities.Add($"starter-piercing:{piercingZhaoyun.InstanceId}:{State.TurnSerial}");
                    BeginPiercingAttack(item.Controller, piercingZhaoyun);
                }
                FinishStackItem(item);
                return true;
            case "crossbow-ready":
                if (FindOnField(player, item.SourceInstanceId, out _, out _) is { } crossbow)
                    ReadyCardByEffect(item.Controller, crossbow, crossbow, "诸葛连弩兵因进攻后效果转为活跃", item);
                FinishStackItem(item);
                return true;
            case "wangzhaojun-draw":
                if (!Draw(player, 1)) SetWinner(OpposingLeader(item.Controller), "王昭君效果抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            case "kane-enter-mill":
                Mill(player, 2, "送葬者凯恩登场时效果");
                FinishStackItem(item);
                return true;
            case "starter-lust-disaster":
            case "starter-grave-asgard-copies":
            case "kondo-lethal-substitution":
                FinishStackItem(item);
                return true;
            case "change-rested-morale":
            {
                var added = AddMorale(player, 1, tapped: true);
                AddEvent("morale", item.Controller,
                    added > 0 ? "嫦娥使我方追加1张休整的士气" : "士气牌库为空，嫦娥未能追加士气",
                    FindSource(item) is { } change ? [change] : []);
                FinishStackItem(item);
                return true;
            }
            case "tomb-defender-debuff":
            {
                var target = DeclaredEnemyTarget(item.Controller, StarterDeclaredOne(item, "fixedTarget"));
                if (target is not null)
                {
                    AddTimedModifier(target, -3000, 0, State.TurnSerial, item.SourceName);
                    AddEvent("effect", item.Controller, $"〈{target.Name}〉本回合兵力-3000", target);
                }
                else RecordTargetSettlementFailure(item, StarterDeclaredOne(item, "fixedTarget"),
                    "对应的位移军团已离场或不再是军团");
                FinishStackItem(item);
                return true;
            }
            case "kojiro-discard":
            {
                var opponent = State.Players[OpposingLeader(item.Controller)];
                if (item.Data.GetValueOrDefault("starterConditionLocked") != "true" || opponent.Hand.Count == 0)
                {
                    FinishStackItem(item);
                    return true;
                }
                CreateDelayedPublicResolutionPrompt(item, "hand-card",
                    "佐佐木小次郎：选择弃置1张手牌", opponent.Hand.Select(card => card.InstanceId),
                    "starter-kojiro-discard", new(), isPrivate: true, chooser: opponent.PlayerIndex);
                return true;
            }
            case "kojiro-death-kill":
                if (!ResolveDeclaredEnemyKillTargets(item, StarterDeclaredMany(item, "enemyTargets"),
                    card => card.OriginalTroops <= 2000,
                    "被佐佐木小次郎的阵亡时效果击杀",
                    "发动时没有选择原本兵力不高于2000的军团",
                    "所选军团已离场、不再是军团或原本兵力已高于2000")) return true;
                FinishStackItem(item);
                return true;
            case "kai-master-waiver":
                player.MasterMoraleWaiverUntilTurn = Math.Max(player.MasterMoraleWaiverUntilTurn, State.TurnSerial);
                AddEvent("effect", item.Controller, "本回合我方主宰效果无需消耗士气",
                    FindSource(item) is { } kai ? [kai] : []);
                FinishStackItem(item);
                return true;
            case "kagutsuchi-buff":
            {
                var target = DeclaredOwnLegionTarget(item.Controller, StarterDeclaredOne(item, "fixedTarget"));
                if (target is not null)
                {
                    AddTimedModifier(target, 2000, 0, State.TurnSerial, item.SourceName);
                    AddEvent("effect", item.Controller, $"〈{target.Name}〉本回合兵力+2000", target);
                }
                else RecordTargetSettlementFailure(item, StarterDeclaredOne(item, "fixedTarget"),
                    "对应的我方军团已离场或不再是军团");
                FinishStackItem(item);
                return true;
            }
            case "gareth-kill-ready":
            {
                var gareth = FindOnField(player, item.SourceInstanceId, out _, out _);
                if (gareth is not null && IsFieldLegion(gareth))
                {
                    ReadyCardByEffect(item.Controller, gareth, gareth, "加雷斯因击杀时效果转为活跃", item);
                    AddTimedModifier(gareth, 2000, 0, State.TurnSerial, item.SourceName);
                    AddEvent("effect", item.Controller, "加雷斯本回合兵力+2000", gareth);
                }
                else RecordResolutionFailure(item,
                    "来源军团已离场或不再是军团，无法转为活跃或获得兵力");
                FinishStackItem(item);
                return true;
            }
            case "aeneas-promotion-search":
            {
                var choices = player.Library.Where(card => card.CardType == "legion"
                        && L12StructuredCardRules.IsRangedLegion(card))
                    .Select(card => card.InstanceId).ToArray();
                var maximum = Math.Min(2, Math.Min(choices.Length, EmptySlots(player).Count()));
                if (maximum == 0)
                {
                    FinishStackItem(item);
                    return true;
                }
                CreateDelayedPublicResolutionPrompt(item, "card",
                    $"埃涅阿斯：查看牌库并选择最多{maximum}张远程军团活跃登场",
                    choices, "starter-aeneas-search", new(), isPrivate: true,
                    min: 0, max: maximum);
                return true;
            }
            case "aeneas-promotion-shuffle":
                ShuffleLibrary(player, "埃涅阿斯晋升登场检索结算");
                FinishStackItem(item);
                return true;
            case "athena-morale-flip":
                ResolveStarterAthenaMoraleFlip(item, FindSource(item),
                    StarterDeclaredOne(item, "flipTarget"));
                FinishStackItem(item);
                return true;
            case "athena-front-buff":
                ResolveStarterAthenaFrontBuff(item, FindSource(item),
                    StarterDeclaredMany(item, "buffTargets"));
                FinishStackItem(item);
                return true;
            case "nuada-ready-morale":
            {
                var declared = StarterDeclaredMany(item, "readyTargets");
                if (declared.Length == 0)
                {
                    item.Data["effectResultStatus"] = "skipped";
                    AddEvent("effect-noop", item.Controller,
                        "银臂努阿达未声明需要转为活跃的士气，跳过本段", FindSource(item) is { } noTargetSource ? [noTargetSource] : []);
                }
                else
                {
                    var readied = new List<L12MoraleCard>();
                    foreach (var id in declared.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        var target = player.Morale.FirstOrDefault(card => card.InstanceId == id && card.Tapped);
                        if (target is null) continue;
                        var readinessSource = FindSource(item) ?? item.SourceSnapshot;
                        if (readinessSource is not null)
                            ReadyMoraleByEffect(item.Controller, readinessSource, target, "银臂努阿达使士气转为活跃");
                        else
                            target.Tapped = false;
                        readied.Add(target);
                    }
                    if (readied.Count == 0)
                        RecordTargetSettlementFailure(item, string.Join('|', declared),
                            "已声明的士气在逆序结算时均已不再休整或已离开士气区");
                    else
                    {
                        AddEvent("effect", item.Controller,
                            $"银臂努阿达将{readied.Count}张士气转为活跃", FindSource(item) is { } source ? [source] : []);
                        if (readied.Count < declared.Length)
                            AddEvent("effect", item.Controller,
                                $"银臂努阿达有{declared.Length - readied.Count}张已声明士气在逆序结算后失效；其余士气继续结算");
                    }
                }
                FinishStackItem(item);
                return true;
            }
            case "nuada-trial-advance":
                if (!AdvanceTrial(item.Controller, 2, FindSource(item)))
                {
                    item.Data["effectResultStatus"] = "skipped";
                    AddEvent("effect-noop", item.Controller,
                        "银臂努阿达结算时没有可推进的试炼，跳过试炼+2", FindSource(item) is { } trialSource ? [trialSource] : []);
                }
                FinishStackItem(item);
                return true;
            case "horus-revive":
            {
                var entryId = StarterDeclaredOne(item, "entryCard");
                var slotChoice = StarterDeclaredOne(item, "entrySlot");
                var entry = player.Graveyard.FirstOrDefault(card => card.InstanceId == entryId
                    && IsFieldLegion(card) && card.CurrentTroops <= 2000
                    && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng"));
                var choice = StarterDeclaredOne(item, "entryBattlefield");
                if (entry is null)
                    RecordTargetSettlementFailure(item, entryId,
                        "所选军团已离开墓地、不再是兵力不高于2000的军团或失去【太阳城】特征");
                else if (DeclaredEntryBattlefield(item.Controller, choice) is not int battlefield
                    || !IsDeclaredEntrySlotLegal(player, entry, choice, slotChoice))
                    RecordTargetSettlementFailure(item, slotChoice, "已声明的休整登场位置不再为空");
                else if (!TrySummonFromAnyPrivateZone(player, battlefield, entry.InstanceId,
                             slotChoice!, tapped: true, presentationOwner: item))
                    RecordTargetSettlementFailure(item, entryId,
                        "所选军团或休整登场位置在最终区域事务中失效");
                FinishStackItem(item);
                return true;
            }
            case "nuada-rune-buff":
            {
                var targetId = StarterDeclaredOne(item, "buffTarget");
                var target = FindOnField(player, targetId, out _, out _);
                if (target is not null && IsFieldLegion(target)
                    && L12StructuredCardRules.HasFaction(player, target, "otherworld"))
                {
                    AddTimedModifier(target, 1000, 0, State.TurnSerial, item.SourceName);
                    AddEvent("effect", item.Controller, $"〈{target.Name}〉本回合兵力+1000", target);
                }
                else RecordTargetSettlementFailure(item, targetId,
                    "所选彼界军团已离场、不再是军团或失去【彼界】特征");
                FinishStackItem(item);
                return true;
            }
            case "akhenaten-death-heal":
                HealMaster(item.Controller, 1, "阿肯那顿阵亡时效果", legionEffect: true);
                FinishStackItem(item);
                return true;
            case "light-sword-enter-kill":
                if (!ResolveDeclaredEnemyKillTargets(item, StarterDeclaredMany(item, "enemyTargets"),
                    card => card.OriginalTroops <= 2000,
                    "被光之剑的登场时效果击杀",
                    "发动时没有选择原本兵力不高于2000的军团",
                    "所选军团已离场、不再是军团或原本兵力已高于2000")) return true;
                FinishStackItem(item);
                return true;
            case "sky-city-completion":
            {
                var segments = item.Data.GetValueOrDefault("skySegments", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var index = int.TryParse(item.Data.GetValueOrDefault("trialSegment"), out var parsed) ? parsed : 0;
                var segment = index >= 0 && index < segments.Length ? segments[index] : string.Empty;
                if (segment == "runes")
                {
                    GrantRunesForEffect(item, player, 2, "探寻天空之城使我方获得2符文");
                }
                else if (segment == "heal")
                    HealMaster(item.Controller, 2, "探寻天空之城");
                else if (segment == "draw" && !Draw(player, 1))
                    SetWinner(OpposingLeader(item.Controller), "探寻天空之城效果抽牌时牌库为空");
                FinishStackItem(item);
                return true;
            }
            case "starter-tomb-guard-revive":
            {
                var targetId = StarterDeclaredOne(item, "entryCard");
                if (targetId is not null && TrySummonFromAnyPrivateZone(player, item.Controller, targetId,
                        StarterDeclaredOne(item, "entrySlot") ?? string.Empty,
                        tapped: false, presentationOwner: item))
                {
                    var summoned = FindOnField(player, targetId, out _, out _);
                    if (summoned is not null)
                    {
                        summoned.DiscardAtEndOfTurnUntilTurn = State.TurnSerial;
                        AddEvent("effect", item.Controller, $"〈{summoned.Name}〉将在本回合结束时弃置", summoned);
                    }
                }
                FinishStackItem(item);
                return true;
            }
            case "legendary-bloodline-base":
            {
                var targetId = StarterDeclaredOne(item, "buffTarget");
                var target = FindOnField(player, targetId, out _, out _);
                if (target is not null && IsFieldLegion(target)
                    && L12StructuredCardRules.HasFaction(player, target, "asgard"))
                {
                    AddTimedModifier(target, 2000, 0, State.TurnSerial, item.SourceName);
                    AddEvent("effect", item.Controller, $"〈{target.Name}〉本回合兵力+2000", target);
                }
                else RecordTargetSettlementFailure(item, targetId,
                    "所选阿斯加德军团已离场、不再是军团或失去【阿斯加德】特征");
                FinishStackItem(item);
                return true;
            }
            case "legendary-bloodline-grave":
            {
                var targetId = StarterDeclaredOne(item, "buffTarget");
                var target = FindOnField(player, targetId, out _, out _);
                if (target is not null && IsFieldLegion(target)
                    && L12StructuredCardRules.HasFaction(player, target, "asgard"))
                {
                    var bonus = CountGraveFactionLegions(player, "asgard") / 3 * 1000;
                    if (bonus > 0)
                    {
                        AddTimedModifier(target, bonus, 0, State.TurnSerial, item.SourceName);
                        AddEvent("effect", item.Controller,
                            $"墓地的阿斯加德军团使〈{target.Name}〉本回合额外兵力+{bonus}", target);
                    }
                    else AddEvent("effect", item.Controller, "墓地中不足3张阿斯加德军团，没有获得额外兵力", target);
                }
                else RecordTargetSettlementFailure(item, targetId,
                    "所选阿斯加德军团已离场、不再是军团或失去【阿斯加德】特征");
                FinishStackItem(item);
                return true;
            }
            case "invasion-fire":
            {
                var source = FindSource(item);
                var targetId = StarterDeclaredOne(item, "attachTarget");
                var target = FindOnField(player, targetId, out _, out _);
                if (target is null || !IsFieldLegion(target)
                    || !L12StructuredCardRules.HasFaction(player, target, "gaotianyuan"))
                    RecordTargetSettlementFailure(item, targetId,
                        "所选高天原军团已离场、不再是军团或失去【高天原】特征");
                else if (source is null || !player.Resolving.Remove(source))
                    RecordResolutionFailure(item, "待叠放的〈侵略如火〉已不在结算区");
                else
                {
                    source.OwnerIndex ??= item.Controller;
                    target.AttachedCards.Add(source);
                    AddEvent("attach", item.Controller, $"〈{source.Name}〉叠放至〈{target.Name}〉下方；该军团获得强攻", source, target);
                }
                FinishStackItem(item);
                return true;
            }
            case "hunter-gift":
            {
                var mode = StarterDeclaredOne(item, "mode");
                var targetId = mode == "mode:shock"
                    ? StarterDeclaredOne(item, "shockTarget")
                    : StarterDeclaredOne(item, "rangedTarget");
                var target = FindOnField(player, targetId, out var targetRow, out _);
                if (target is not null && IsFieldLegion(target)
                    && L12StructuredCardRules.HasFaction(player, target, "olympus")
                    && (mode != "mode:ranged" || L12StructuredCardRules.IsRangedLegion(target, targetRow)))
                {
                    if (mode == "mode:shock")
                    {
                        target.ShockDamageBonus = (target.ShockDamageBonusUntilTurn == State.TurnSerial
                            ? target.ShockDamageBonus : 0) + 2000;
                        target.ShockDamageBonusUntilTurn = State.TurnSerial;
                        AddEvent("effect", item.Controller, $"〈{target.Name}〉本回合震击伤害+2000", target);
                    }
                    else
                    {
                        target.AttackOnlyTroopsBonus = (target.AttackOnlyTroopsBonusUntilTurn == State.TurnSerial
                            ? target.AttackOnlyTroopsBonus : 0) + 2000;
                        target.AttackOnlyTroopsBonusUntilTurn = State.TurnSerial;
                        AddEvent("effect", item.Controller, $"〈{target.Name}〉本回合进攻时兵力+2000", target);
                    }
                }
                else RecordTargetSettlementFailure(item, targetId,
                    "所选奥林匹斯军团已离场、不再是军团或不再符合所选分支条件");
                FinishStackItem(item);
                return true;
            }
            case "telemachus-top-three":
            {
                var top = player.Library.Take(3).ToArray();
                if (top.Length == 0)
                {
                    item.Data["effectResultStatus"] = "skipped";
                    AddEvent("effect-noop", item.Controller, "特勒马科斯结算时牌库为空，跳过查看与选择",
                        FindSource(item) is { } source ? [source] : []);
                    FinishStackItem(item);
                    return true;
                }
                item.Data["telemachusTop"] = string.Join('|', top.Select(card => card.InstanceId));
                var choices = top.Where(card => card.CardType == "legion"
                            && L12StructuredCardRules.IsRangedLegion(card)
                        || card.CardType == "tactic"
                            && L12StructuredCardRules.HasFaction(player, card, "olympus"))
                    .Select(card => card.InstanceId).ToArray();
                if (choices.Length == 0)
                {
                    BeginAllTopBottomReorder(item, "telemachus", top.Select(card => card.InstanceId),
                        "特勒马科斯：调整其余卡牌的顺序，然后将其全部返回牌库顶部或全部返回牌库底部");
                    return true;
                }
                var data = new Dictionary<string, string>
                {
                    ["displayCardIds"] = string.Join('|', top.Select(card => card.InstanceId)),
                };
                foreach (var card in top) AddPromptCardData(data, card);
                AddUnavailableCardChoiceReasons(data, top.Select(card => card.InstanceId), choices,
                    "只能选择【远程】军团或【奥林匹斯】战术卡");
                CreateDelayedPublicResolutionPrompt(item, "card",
                    "特勒马科斯：选择1张【远程】军团或【奥林匹斯】战术卡，展示并加入手牌",
                    choices, "starter-telemachus-pick", data, isPrivate: true, min: 1, max: 1);
                return true;
            }
            default:
                return false;
        }
    }

    private bool TryContinueStarterRemainingEffect(L12StackItem item, L12Prompt prompt,
        IReadOnlyCollection<string> chosen)
    {
        switch (prompt.Data.GetValueOrDefault("action"))
        {
            case "starter-kojiro-discard":
            {
                var opponent = State.Players[OpposingLeader(item.Controller)];
                var target = opponent.Hand.FirstOrDefault(card => chosen.Contains(card.InstanceId,
                    StringComparer.OrdinalIgnoreCase));
                if (target is not null)
                {
                    MoveHandToGrave(opponent, target.InstanceId, causedByEffect: true);
                    AddEvent("discard", opponent.PlayerIndex,
                        $"佐佐木小次郎使对方弃置〈{target.Name}〉", target);
                }
                FinishStackItem(item);
                return true;
            }
            case "starter-aeneas-search":
            {
                var player = State.Players[item.Controller];
                var selected = chosen.Distinct(StringComparer.OrdinalIgnoreCase)
                    .Where(id => player.Library.Any(card => card.InstanceId == id && card.CardType == "legion"
                        && L12StructuredCardRules.IsRangedLegion(card)))
                    .Take(Math.Min(2, EmptySlots(player).Count())).ToArray();
                if (selected.Length == 0)
                {
                    FinishStackItem(item);
                    return true;
                }
                BeginQueuedSummons(item, selected, tapped: false,
                    "埃涅阿斯：选择远程军团活跃登场的位置");
                return true;
            }
            case "starter-telemachus-pick":
            {
                var player = State.Players[item.Controller];
                var topIds = item.Data.GetValueOrDefault("telemachusTop", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var chosenId = chosen.SingleOrDefault();
                if (chosenId is not null && topIds.Contains(chosenId, StringComparer.OrdinalIgnoreCase)
                    && player.Library.FirstOrDefault(card => card.InstanceId == chosenId) is { } selected
                    && (selected.CardType == "legion" && L12StructuredCardRules.IsRangedLegion(selected)
                        || selected.CardType == "tactic"
                            && L12StructuredCardRules.HasFaction(player, selected, "olympus")))
                {
                    _ = PubliclyRevealThenMoveLibraryCardToHandByEffect(player, selected.InstanceId,
                        $"特勒马科斯展示〈{selected.Name}〉并将其加入手牌",
                        $"特勒马科斯展示〈{selected.Name}〉并将其加入手牌",
                        "ST05-06", "search-hit");
                }
                else
                {
                    item.Data["effectResultStatus"] = "failed";
                    AddEvent("effect-failed", item.Controller, "特勒马科斯已选择的牌库卡牌在结算步骤中失效");
                }
                var remaining = topIds.Where(id => !string.Equals(id, chosenId,
                    StringComparison.OrdinalIgnoreCase) && player.Library.Any(card => card.InstanceId == id)).ToArray();
                if (remaining.Length == 0)
                {
                    FinishStackItem(item);
                    return true;
                }
                BeginAllTopBottomReorder(item, "telemachus", remaining,
                    "特勒马科斯：调整其余卡牌的顺序，然后将其全部返回牌库顶部或全部返回牌库底部");
                return true;
            }
            default:
                return false;
        }
    }

    private void ResolveStarterAthenaMoraleFlip(L12StackItem item, L12CardInstance? source,
        string? moraleId)
    {
        var player = State.Players[item.Controller];
        if (player.Morale.FirstOrDefault(card => card.InstanceId == moraleId
                && CanToggleMoraleFace(card)) is not { } morale)
        {
            RecordTargetSettlementFailure(item, moraleId, "所选士气已离开士气区");
            return;
        }
        L12S2ZoneOps.FlipMoraleFace(player, _catalog.MoraleIdentities,
            morale.InstanceId, toGodPower: !morale.IsGodPower);
        AddEvent("morale", item.Controller, "雅典娜翻转1张士气", source is null ? [] : [source]);
    }

    private void ResolveStarterAthenaFrontBuff(L12StackItem item, L12CardInstance? source,
        IEnumerable<string> targetIds)
    {
        var player = State.Players[item.Controller];
        var declared = targetIds.Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        var applied = 0;
        foreach (var id in declared)
            if (FindOnField(player, id, out var row, out _) is { } target && row == 0
                && IsFieldLegion(target) && L12StructuredCardRules.HasFaction(player, target, "olympus"))
            {
                AddTimedModifier(target, 1000, 0, State.TurnSerial, "雅典娜");
                target.MasterAttackDamageBonus = (target.MasterAttackDamageBonusUntilTurn == State.TurnSerial
                    ? target.MasterAttackDamageBonus : 0) + 1;
                target.MasterAttackDamageBonusUntilTurn = State.TurnSerial;
                applied++;
            }
        if (applied == 0)
            RecordTargetSettlementFailure(item, string.Join('|', declared),
                declared.Length == 0 ? "本段没有选择需要强化的军团"
                    : "已声明军团均已离场、不再是军团、不再位于前排或失去【奥林匹斯】特征");
        else
        {
            AddEvent("effect", item.Controller,
                $"雅典娜使{applied}张前排奥林匹斯军团本回合兵力+1000，且对主宰造成的伤害+1",
                source is null ? [] : [source]);
            if (applied < declared.Length)
                AddEvent("effect", item.Controller,
                    $"雅典娜有{declared.Length - applied}张已声明军团在逆序结算后失效；其余军团继续结算",
                    source is null ? [] : [source]);
        }
    }

    private static bool HorusUsesTombGuardCostMode(string? target)
        => (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
            == "mode:tomb-guards";
}
