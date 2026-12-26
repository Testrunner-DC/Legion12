namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private const string SharedMoraleResourceId = "variant:shared";
    private const string SharedMoraleResourceType = "shared-morale";
    private const string SharedMoraleDisplayName = "共用士气";

    private bool CanSpendSharedMorale(L12PlayerState player)
        => State.Variant?.CanSpendShared(player.PlayerIndex) == true;

    private static bool IsSharedMoraleChoice(string? choiceId)
        => string.Equals(choiceId, SharedMoraleResourceId, StringComparison.OrdinalIgnoreCase);

    private void BeginEffectMoralePayment(L12StackItem item, int cost, string afterPayment, Dictionary<string, string>? extra = null)
    {
        var player = State.Players[item.Controller];
        if (ActiveResourceCount(player) < cost) { FinishStackItem(item); return; }
        if (!NeedsManualOrdinaryResourcePayment(player, cost))
        {
            if (TryConsumeMorale(player, cost)) CompleteEffectMoralePayment(item, afterPayment, extra ?? []);
            else FinishStackItem(item);
            return;
        }
        var data = new Dictionary<string, string>
        {
            ["action"] = "effect-morale-payment", ["afterPayment"] = afterPayment, ["cost"] = cost.ToString(),
            ["choiceMode"] = "resource-payment",
        };
        if (extra is not null) foreach (var pair in extra) data[$"payment:{pair.Key}"] = pair.Value;
        CreateResourcePaymentPrompt(item.Controller, cost, "card-effect", item.StackItemId, data,
            allowCancel: true);
    }

    private void ContinueEffectMoralePayment(L12StackItem item, L12Prompt prompt, IReadOnlyCollection<string> selectedIds)
    {
        if (selectedIds.Count == 1 && selectedIds.Single().Equals("cancel", StringComparison.OrdinalIgnoreCase))
        {
            FinishStackItem(item);
            return;
        }
        var cost = int.TryParse(prompt.Data.GetValueOrDefault("cost"), out var parsedCost) ? parsedCost : 0;
        var player = State.Players[item.Controller];
        if (!TryConsumeSelectedResources(player, cost, selectedIds))
        {
            if (ActiveResourceCount(player) < cost)
            {
                FinishStackItem(item);
                return;
            }
            var retryData = new Dictionary<string, string>(prompt.Data)
            {
                ["retryReason"] = "上次选择的支付资源已失效，请重新选择或取消后续效果",
            };
            CreateResourcePaymentPrompt(item.Controller, cost, "card-effect", item.StackItemId,
                retryData, allowCancel: true);
            return;
        }
        var extra = prompt.Data.Where(pair => pair.Key.StartsWith("payment:", StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key[8..], pair => pair.Value);
        CompleteEffectMoralePayment(item, prompt.Data.GetValueOrDefault("afterPayment") ?? string.Empty, extra);
    }

    private bool CanUseFieldMoraleResource(L12PlayerState player, L12CardInstance card)
    {
        var rule = L12StructuredCardSemantics.FieldMoraleResourceRule(card.CardId);
        if (rule is null) return false;
        // 公开战场、当前军团与当前控制者均由 PublicLegions(player) 的调用方保证；
        // 这里仅解释该资源能力自身的回合与活跃条件，不再按卡号追加旁路。
        return (!rule.ControllerTurnOnly || State.ActivePlayer == player.PlayerIndex)
            && (!rule.RequiresActive || !card.Tapped);
    }

    private IEnumerable<L12CardInstance> SpendableFieldMoraleResources(L12PlayerState player)
        => PublicLegions(player).Where(card => CanUseFieldMoraleResource(player, card));

    private static IEnumerable<string> TemporaryMoralePaymentChoices(L12PlayerState player,
        int temporaryMoraleReserve = 0)
    {
        var usable = Math.Max(0, player.TemporaryMorale - temporaryMoraleReserve);
        for (var index = 1; index <= usable; index++) yield return $"temporary-morale:{index}";
    }

    private static bool TryParseTemporaryMoralePaymentChoice(string? choiceId, out int index)
    {
        index = 0;
        const string prefix = "temporary-morale:";
        return choiceId?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true
            && int.TryParse(choiceId[prefix.Length..], out index) && index > 0;
    }

    private static int SelectedTemporaryMoraleCount(IReadOnlyCollection<string> selectedIds)
        => selectedIds.Count(id => TryParseTemporaryMoralePaymentChoice(id, out _));

    private string? OrdinaryPaymentSemanticKey(L12PlayerState player, string choiceId)
    {
        if (IsSharedMoraleChoice(choiceId)) return SharedMoraleResourceType;
        if (TryParseTemporaryMoralePaymentChoice(choiceId, out _)) return "temporary-morale";
        var morale = player.Morale.FirstOrDefault(card => card.InstanceId.Equals(
            choiceId, StringComparison.OrdinalIgnoreCase) && !card.Tapped);
        if (morale is not null)
        {
            var resourceType = L12StructuredCardSemantics.MoraleZoneResourceRule(morale.CardId)?.ResourceType
                ?? (morale.IsGodPower ? "god-power" : "morale");
            var canonicalCardId = _catalog.MoraleIdentities.CanonicalDeckCardId(morale.CardId);
            return $"morale:{resourceType}:{canonicalCardId}:{morale.CannotUntapAtNextReset}:{morale.CannotUntapUntilRound}";
        }
        // 场上陵墓守卫的位置、兵力及附加状态都可能影响后续效果；即使同名也不能
        // 自动替玩家选定其中一张。
        var guard = SpendableFieldMoraleResources(player).FirstOrDefault(card => card.InstanceId.Equals(
            choiceId, StringComparison.OrdinalIgnoreCase));
        if (guard is null) return null;
        var rule = L12StructuredCardSemantics.FieldMoraleResourceRule(guard.CardId);
        return rule is null ? null : $"field-morale:{rule.ResourceType}:{guard.InstanceId}";
    }

    private bool NeedsManualOrdinaryResourcePayment(L12PlayerState player, int totalCost,
        IReadOnlyCollection<string>? excludedResourceIds = null, int temporaryMoraleReserve = 0)
    {
        var excluded = excludedResourceIds?.ToHashSet(StringComparer.Ordinal) ?? [];
        var temporary = TemporaryMoralePaymentChoices(player, temporaryMoraleReserve).ToArray();
        var morale = player.Morale.Where(card => !card.Tapped && !excluded.Contains(card.InstanceId)).ToArray();
        var guards = SpendableFieldMoraleResources(player).Where(card => !excluded.Contains(card.InstanceId)).ToArray();
        var sharedAvailable = CanSpendSharedMorale(player) && !excluded.Contains(SharedMoraleResourceId);
        var candidateCount = temporary.Length + morale.Length + guards.Length + (sharedAvailable ? 1 : 0);
        // 所有公开资源都必须支付时没有选择空间；直接支付可避免只有一个合法答案的空弹框。
        if (candidateCount <= totalCost) return false;

        var resourceKinds = temporary
            .Concat(morale.Select(card => card.InstanceId))
            .Concat(guards.Select(card => card.InstanceId))
            .Concat(sharedAvailable ? new[] { SharedMoraleResourceId } : Array.Empty<string>())
            .Select(choice => OrdinaryPaymentSemanticKey(player, choice))
            .Distinct(StringComparer.Ordinal)
            .Take(2)
            .Count();
        return resourceKinds > 1;
    }

    private void CreateResourcePaymentPrompt(int playerIndex, int totalCost, string continuation, string? stackItemId,
        Dictionary<string, string> data, IReadOnlyCollection<string>? excludedResourceIds = null,
        int temporaryMoraleReserve = 0, bool allowCancel = false)
    {
        var player = State.Players[playerIndex];
        var excluded = excludedResourceIds?.ToHashSet(StringComparer.Ordinal) ?? [];
        var availableTemporaryMorale = TemporaryMoralePaymentChoices(player, temporaryMoraleReserve).ToArray();
        var availableMorale = player.Morale.Where(card => !card.Tapped && !excluded.Contains(card.InstanceId)).ToArray();
        var availableGuards = SpendableFieldMoraleResources(player).Where(card => !excluded.Contains(card.InstanceId)).ToArray();
        var availableShared = CanSpendSharedMorale(player) && !excluded.Any(IsSharedMoraleChoice);
        IEnumerable<string> choices = availableTemporaryMorale
            .Concat(availableMorale.Select(card => card.InstanceId))
            .Concat(availableGuards.Select(card => card.InstanceId));
        if (availableShared) choices = choices.Append(SharedMoraleResourceId);
        if (allowCancel)
        {
            choices = choices.Append("cancel");
            data["allowCancel"] = "true";
            data["cancel"] = continuation switch
            {
                "active-morale-choice" => "不发动",
                "card-effect" => "不发动后续效果",
                _ => "取消打出",
            };
        }
        data["cost"] = totalCost.ToString();
        data["visibleCost"] = totalCost.ToString();
        data["choiceMode"] = "resource-payment";
        foreach (var choiceId in availableTemporaryMorale)
        {
            data[$"{choiceId}:resourceType"] = "temporary-morale";
            data[$"{choiceId}:activityState"] = "active";
        }
        foreach (var morale in availableMorale)
        {
            data[$"{morale.InstanceId}:resourceType"] = L12StructuredCardSemantics
                .MoraleZoneResourceRule(morale.CardId)?.ResourceType
                ?? (morale.IsGodPower ? "god-power" : "morale");
            data[$"{morale.InstanceId}:activityState"] = "active";
        }
        foreach (var guard in availableGuards)
        {
            data[$"{guard.InstanceId}:resourceType"] = L12StructuredCardSemantics
                .FieldMoraleResourceRule(guard.CardId)!.ResourceType;
            data[$"{guard.InstanceId}:activityState"] = guard.Tapped ? "rested" : "active";
        }
        if (availableShared)
        {
            data[SharedMoraleResourceId] = SharedMoraleDisplayName;
            data[$"{SharedMoraleResourceId}:resourceType"] = SharedMoraleResourceType;
            data[$"{SharedMoraleResourceId}:activityState"] = "active";
        }
        var resourceNames = new List<string>();
        if (availableTemporaryMorale.Length > 0) resourceNames.Add("临时士气");
        if (availableMorale.Any(card => !card.IsGodPower
                && L12StructuredCardSemantics.MoraleZoneResourceRule(card.CardId) is null))
            resourceNames.Add("士气");
        if (availableMorale.Any(card => card.IsGodPower)) resourceNames.Add("神力");
        resourceNames.AddRange(availableMorale
            .Select(card => L12StructuredCardSemantics.MoraleZoneResourceRule(card.CardId)?.DisplayName)
            .OfType<string>().Distinct(StringComparer.Ordinal));
        resourceNames.AddRange(availableGuards
            .Select(guard => L12StructuredCardSemantics.FieldMoraleResourceRule(guard.CardId)!.DisplayName)
            .Distinct(StringComparer.Ordinal));
        if (availableShared) resourceNames.Add(SharedMoraleDisplayName);
        var promptText = $"请选择支付费用的{string.Join("、", resourceNames)}";
        var sourceName = stackItemId is null
            ? data.GetValueOrDefault("cardInstanceId") is { Length: > 0 } sourceInstanceId
                ? FindPromptCard(playerIndex, sourceInstanceId)?.Name
                : null
            : State.EffectStack.Concat(State.DeferredEffectStack)
                .FirstOrDefault(item => item.StackItemId == stackItemId)?.SourceName;
        sourceName = string.IsNullOrWhiteSpace(sourceName) ? "当前操作" : sourceName;
        var consequences = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (allowCancel)
            consequences["cancel"] = continuation switch
            {
                "active-morale-choice" => "不发动当前主动效果，不支付任何资源。",
                "card-effect" => "不发动当前后续效果，不支付任何资源。",
                _ => "取消整次打出，不支付任何资源。",
            };
        CreatePrompt(playerIndex, "resource-payment", promptText, choices,
            totalCost, totalCost, continuation, stackItemId, isPrivate: true,
            data: WithPromptNarrative(data,
                new(sourceName, $"〈{sourceName}〉需要支付{totalCost}份资源才能继续。可用资源为{string.Join("、", resourceNames)}。",
                    allowCancel
                        ? $"请选择恰好{totalCost}份可用资源并确认；也可以取消当前操作。"
                        : $"请选择恰好{totalCost}份可用资源并确认。",
                    L12PromptWaitingAction.CostPayment, consequences,
                    "pending", $"{totalCost}份资源（{string.Join("、", resourceNames)}）",
                    $"支付所选的{totalCost}份资源。")));
    }

    private bool TryConsumeSelectedResources(L12PlayerState player, int totalCost, IReadOnlyCollection<string> selectedIds,
        IReadOnlyCollection<string>? excludedResourceIds = null, int temporaryMoraleReserve = 0)
    {
        if (!CanConsumeSelectedResources(player, totalCost, selectedIds, excludedResourceIds, temporaryMoraleReserve)) return false;
        if (selectedIds.Any(IsSharedMoraleChoice)
            && State.Variant?.TrySpendShared(player.PlayerIndex) != true) return false;
        var excluded = excludedResourceIds?.ToHashSet(StringComparer.Ordinal) ?? [];
        var temporary = SelectedTemporaryMoraleCount(selectedIds);
        var selected = selectedIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var morale = player.Morale.Where(card => selected.Contains(card.InstanceId) && !card.Tapped
            && !excluded.Contains(card.InstanceId)).ToArray();
        var guards = SpendableFieldMoraleResources(player)
            .Where(card => selected.Contains(card.InstanceId) && !excluded.Contains(card.InstanceId)).ToArray();
        player.TemporaryMorale -= temporary;
        foreach (var card in morale) card.Tapped = true;
        foreach (var card in guards) card.Tapped = true;
        return true;
    }

    private bool CanConsumeSelectedResources(L12PlayerState player, int totalCost,
        IReadOnlyCollection<string> selectedIds, IReadOnlyCollection<string>? excludedResourceIds = null,
        int temporaryMoraleReserve = 0)
    {
        if (totalCost < 0) return false;
        var excluded = excludedResourceIds?.ToHashSet(StringComparer.Ordinal) ?? [];
        if (selectedIds.Count != totalCost || selectedIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != totalCost)
            return false;
        var validTemporaryChoices = TemporaryMoralePaymentChoices(player, temporaryMoraleReserve)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var selectedTemporary = selectedIds.Where(id => TryParseTemporaryMoralePaymentChoice(id, out _)).ToArray();
        if (selectedTemporary.Any(id => !validTemporaryChoices.Contains(id))) return false;
        var selectedSharedIds = selectedIds.Where(IsSharedMoraleChoice).ToArray();
        if (selectedSharedIds.Length > 1) return false;
        var selectedShared = selectedSharedIds.Length == 1;
        if (selectedShared && excluded.Any(IsSharedMoraleChoice)) return false;
        if (selectedShared && !CanSpendSharedMorale(player)) return false;
        var selected = selectedIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var morale = player.Morale.Where(card => selected.Contains(card.InstanceId)
            && !card.Tapped && !excluded.Contains(card.InstanceId)).ToArray();
        var guards = SpendableFieldMoraleResources(player).Where(card => selected.Contains(card.InstanceId)
            && !excluded.Contains(card.InstanceId)).ToArray();
        return selectedTemporary.Length + morale.Length + guards.Length + (selectedShared ? 1 : 0) == totalCost;
    }

    private string[] SelectAutomaticOrdinaryResourcePaymentIds(L12PlayerState player, int totalCost,
        IReadOnlyCollection<string>? excludedResourceIds = null, int temporaryMoraleReserve = 0)
    {
        var excluded = excludedResourceIds?.ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
        var selected = TemporaryMoralePaymentChoices(player, temporaryMoraleReserve)
            .Concat(player.Morale.Where(card => !card.Tapped && !excluded.Contains(card.InstanceId))
            .Select(card => card.InstanceId)
            .Concat(SpendableFieldMoraleResources(player)
                .Where(card => !excluded.Contains(card.InstanceId))
                .Select(card => card.InstanceId)))
            .Take(totalCost).ToList();
        if (selected.Count < totalCost && CanSpendSharedMorale(player)
            && !excluded.Contains(SharedMoraleResourceId))
            selected.Add(SharedMoraleResourceId);
        return selected.ToArray();
    }

    private int ActiveResourceCountExcluding(L12PlayerState player, IReadOnlyCollection<string>? excludedResourceIds,
        int temporaryMoraleReserve = 0)
    {
        var excluded = excludedResourceIds?.ToHashSet(StringComparer.Ordinal) ?? [];
        return Math.Max(0, player.TemporaryMorale - temporaryMoraleReserve)
            + player.Morale.Count(card => !card.Tapped && !excluded.Contains(card.InstanceId))
            + SpendableFieldMoraleResources(player).Count(card => !excluded.Contains(card.InstanceId))
            + (CanSpendSharedMorale(player) && !excluded.Contains(SharedMoraleResourceId) ? 1 : 0);
    }

    private void CompleteEffectMoralePayment(L12StackItem item, string afterPayment, IReadOnlyDictionary<string, string> data)
    {
        switch (afterPayment)
        {
            case "optional-paid-effect-operation":
                CompleteOptionalPaidEffectOperation(item, data);
                break;
            default: FinishStackItem(item); break;
        }
    }

    private void CompleteOptionalPaidEffectOperation(L12StackItem item, IReadOnlyDictionary<string, string> data)
    {
        switch (data.GetValueOrDefault("operation"))
        {
            case "heal-master":
            {
                var amount = int.TryParse(data.GetValueOrDefault("amount"), out var parsedAmount)
                    ? Math.Max(0, parsedAmount)
                    : 0;
                if (amount > 0)
                    HealMaster(item.Controller, amount, data.GetValueOrDefault("reason") ?? item.SourceName);
                break;
            }
        }
        FinishStackItem(item);
    }
}
