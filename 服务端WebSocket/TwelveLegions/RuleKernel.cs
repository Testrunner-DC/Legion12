namespace TwelveLegions.Server;

public sealed record L12LibraryResult(bool Success, IReadOnlyList<L12CardInstance> Cards, string? Error = null);

public static class L12LibraryOps
{
    public static L12LibraryResult Draw(L12PlayerState player, int count, Action<L12CardInstance>? onMoved = null)
        => MoveLibraryCardsOneAtATime(player, player.Hand, count, onMoved);

    public static L12LibraryResult ViewTop(L12PlayerState player, int count)
    {
        if (count < 0) return new(false, [], "查看数量不能为负数");
        if (player.Library.Count < count) return new(false, [], "牌库数量不足");
        return new(true, player.Library.Take(count).ToArray());
    }

    public static L12LibraryResult Mill(L12PlayerState player, int count, Action<L12CardInstance>? onMoved = null)
        => MoveLibraryCardsOneAtATime(player, player.Graveyard, count, onMoved);

    private static L12LibraryResult MoveLibraryCardsOneAtATime(L12PlayerState player,
        List<L12CardInstance> destination, int count, Action<L12CardInstance>? onMoved)
    {
        if (count < 0) return new(false, [], "操作数量不能为负数");
        var cards = new List<L12CardInstance>();
        for (var index = 0; index < count; index++)
        {
            if (player.Library.Count == 0) return new(false, cards, "下一次操作时牌库为空");
            var card = player.Library[0];
            player.Library.RemoveAt(0);
            destination.Add(card);
            cards.Add(card);
            onMoved?.Invoke(card);
        }
        return new(true, cards);
    }

    public static IReadOnlyList<L12CardInstance> Search(L12PlayerState player, Func<L12CardInstance, bool> predicate)
        => player.Library.Where(predicate).ToArray();

    public static bool PutOnTop(L12PlayerState player, IEnumerable<L12CardInstance> cards)
        => MoveKnownCards(player, cards, top: true);

    public static bool PutOnTop(L12PlayerState source, L12PlayerState destination, IEnumerable<L12CardInstance> cards)
        => MoveKnownCards(source, cards, top: true, destination);

    public static bool PutOnBottom(L12PlayerState player, IEnumerable<L12CardInstance> cards)
        => MoveKnownCards(player, cards, top: false);

    public static bool ReorderTop(L12PlayerState player, IReadOnlyList<string> orderedIds)
    {
        if (orderedIds.Count != orderedIds.Distinct(StringComparer.OrdinalIgnoreCase).Count()) return false;
        var top = player.Library.Take(orderedIds.Count).ToArray();
        if (top.Select(card => card.InstanceId).ToHashSet(StringComparer.OrdinalIgnoreCase)
            .SetEquals(orderedIds) is false) return false;
        var byId = top.ToDictionary(card => card.InstanceId, StringComparer.OrdinalIgnoreCase);
        player.Library.RemoveRange(0, orderedIds.Count);
        player.Library.InsertRange(0, orderedIds.Select(id => byId[id]));
        return true;
    }

    public static void Shuffle<T>(IList<T> list, Random random)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static bool MoveKnownCards(L12PlayerState player, IEnumerable<L12CardInstance> cards, bool top,
        L12PlayerState? destination = null)
    {
        var ordered = cards.ToArray();
        if (ordered.Length != ordered.Select(card => card.InstanceId).Distinct(StringComparer.OrdinalIgnoreCase).Count()) return false;
        foreach (var card in ordered)
        {
            player.Hand.Remove(card);
            player.Graveyard.Remove(card);
            player.Removed.Remove(card);
            player.Library.Remove(card);
        }
        destination ??= player;
        if (top) destination.Library.InsertRange(0, ordered);
        else destination.Library.AddRange(ordered);
        return true;
    }
}

public static partial class L12DerivedStats
{
    public static int CurrentTroops(L12CardInstance card, int turnSerial)
    {
        var setValue = card.SetTroopsValue is not null && card.SetTroopsUntilTurn >= turnSerial
            ? card.SetTroopsValue.Value
            : card.Troops - card.ContinuousTroopsModifier;
        return Math.Max(0, setValue + card.ContinuousTroopsModifier);
    }

    public static void SetUntilTurnEnd(L12CardInstance card, int value, int turnSerial)
    {
        if (turnSerial == int.MaxValue)
            card.PersistentTroopsBeforeOverride = null;
        // 草薙剑以永久期限标记形态，孙悟空的返还数量设定没有回合期限。
        else if (card.SetTroopsUntilTurn is -1 or int.MaxValue)
            card.PersistentTroopsBeforeOverride = card.SetTroopsValue;
        card.SetTroopsValue = value;
        card.SetTroopsUntilTurn = turnSerial;
        card.Troops = value + card.ContinuousTroopsModifier;
    }

    /// <summary>
    /// 清除已经结算到当前兵力上的伤害，并把军团的当前兵力固定为指定值。
    /// 设定值会抵消此刻仍然存在的持续修正，保证同一结算事件不会再次套用伤害或修正。
    /// 后续持续修正发生变化时，仍会以这次固定后的当前兵力为基准正常增减。
    /// </summary>
    public static void ClearDamageAndSetCurrentUntilTurnEnd(L12CardInstance card, int value, int turnSerial)
    {
        SetUntilTurnEnd(card, value - card.ContinuousTroopsModifier, turnSerial);
    }

    public static void ApplyContinuousModifier(L12CardInstance card, int modifier, int turnSerial)
        => ApplyContinuousModifiers(card, Math.Max(0, modifier), Math.Min(0, modifier), turnSerial);

    public static void ApplyContinuousModifiers(L12CardInstance card, int bonus, int penalty, int turnSerial)
        => ApplyContinuousModifiers(card,
            bonus > 0 ? new Dictionary<string, int>(StringComparer.Ordinal) { ["aggregate"] = bonus } : null,
            penalty, turnSerial);

    public static void ApplyContinuousModifiers(L12CardInstance card,
        IReadOnlyDictionary<string, int>? bonuses, int penalty, int turnSerial,
        bool reductionProtocol = false)
    {
        bonuses ??= new Dictionary<string, int>(StringComparer.Ordinal);
        if (bonuses.Values.Any(value => value <= 0)) throw new ArgumentOutOfRangeException(nameof(bonuses));
        if (penalty > 0) throw new ArgumentOutOfRangeException(nameof(penalty));
        RestoreLegacyContinuousLayers(card);

        var oldRemaining = card.ContinuousTroopsBonusLayers.Values
            .Sum(RemainingTroopsBonus);
        var oldPenalty = card.ContinuousTroopsPenalty;
        var unabsorbedLoss = 0;
        var removedLayer = false;
        foreach (var key in card.ContinuousTroopsBonusLayers.Keys
                     .Concat(bonuses.Keys).Distinct(StringComparer.Ordinal).ToArray())
        {
            card.ContinuousTroopsBonusLayers.TryGetValue(key, out var oldLayer);
            var oldGranted = oldLayer?.Granted ?? 0;
            var layerRemaining = oldLayer is null ? 0 : RemainingTroopsBonus(oldLayer);
            var newGranted = bonuses.GetValueOrDefault(key);
            // 本来源缩减先扣自己已消耗的部分。只有超出的损失才需要由其他持续层分担。
            unabsorbedLoss += Math.Max(0, layerRemaining - newGranted);
            var newRemaining = newGranted >= oldGranted
                ? layerRemaining + newGranted - oldGranted
                : Math.Min(layerRemaining, newGranted);
            if (newGranted == 0)
            {
                if (oldLayer?.GrantId is not null)
                    RetireTroopsAbsorptions(card, "continuous", oldLayer.GrantId, key);
                removedLayer |= card.ContinuousTroopsBonusLayers.Remove(key);
                continue;
            }
            var reductions = oldLayer?.ReductionConsumed ?? 0;
            var consumed = oldLayer?.Consumed ?? 0;
            var consumptionToRetire = Math.Max(0, consumed + reductions - (newGranted - newRemaining));
            var damageToRetire = Math.Min(consumed, consumptionToRetire);
            consumed -= damageToRetire;
            consumptionToRetire -= damageToRetire;
            if (consumptionToRetire > 0)
            {
                RetireTroopsAbsorptions(card, "continuous", oldLayer!.GrantId, key, consumptionToRetire);
                reductions -= consumptionToRetire;
            }
            card.ContinuousTroopsBonusLayers[key] = new L12TroopsBonusLayer
            {
                Granted = newGranted,
                Consumed = consumed,
                ReductionConsumed = reductions,
                GrantId = oldLayer?.GrantId ?? (reductionProtocol ? NextTroopsLayerId(card) : null),
            };
        }

        // A checkpoint preserves live entries in enumeration order, but not vacant slots.
        // Repack on removal so later grants append identically after a reconnect.
        if (removedLayer)
            card.ContinuousTroopsBonusLayers = new(card.ContinuousTroopsBonusLayers, StringComparer.Ordinal);

        if (unabsorbedLoss > 0)
            RetireSharedContinuousConsumption(card, unabsorbedLoss);

        var totalGranted = card.ContinuousTroopsBonusLayers.Values.Sum(layer => layer.Granted);
        var totalConsumed = card.ContinuousTroopsBonusLayers.Values.Sum(layer => layer.Consumed + layer.ReductionConsumed);
        var totalRemaining = totalGranted - totalConsumed;
        card.Troops += totalRemaining + penalty - oldRemaining - oldPenalty;
        card.ContinuousTroopsBonusGranted = totalGranted;
        card.ContinuousTroopsBonusConsumed = totalConsumed;
        card.ContinuousTroopsPenalty = penalty;
        card.ContinuousTroopsModifier = totalRemaining + penalty;
    }

    private static void RestoreLegacyContinuousLayers(L12CardInstance card)
    {
        // 兼容旧快照：此前只有聚合后的 ContinuousTroopsModifier。
        if (card.ContinuousTroopsBonusLayers.Count == 0 && card.ContinuousTroopsBonusGranted > 0)
            card.ContinuousTroopsBonusLayers["legacy"] = new L12TroopsBonusLayer
            {
                Granted = card.ContinuousTroopsBonusGranted,
                Consumed = card.ContinuousTroopsBonusConsumed,
            };
        else if (card.ContinuousTroopsBonusLayers.Count == 0 && card.ContinuousTroopsBonusGranted == 0
            && card.ContinuousTroopsBonusConsumed == 0 && card.ContinuousTroopsPenalty == 0
            && card.ContinuousTroopsModifier > 0)
            card.ContinuousTroopsBonusLayers["legacy"] = new L12TroopsBonusLayer
            {
                Granted = card.ContinuousTroopsModifier,
            };
        if (card.ContinuousTroopsPenalty == 0 && card.ContinuousTroopsModifier < 0)
        {
            card.ContinuousTroopsPenalty = card.ContinuousTroopsModifier;
        }
    }

    /// <summary>
    /// 兵力伤害的唯一数值入口。伤害依次消耗本次进攻、即将到期的本回合加成和持续加成，
    /// 再减损军团自身兵力；返回本次进攻加成的剩余量，供进攻结束时只撤销未消耗部分。
    /// </summary>
    public static int ApplyTroopsDamage(L12CardInstance card, int amount, int immediateBonus = 0)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        var damageLeft = amount;
        var remainingImmediateBonus = immediateBonus;
        if (remainingImmediateBonus > 0)
        {
            var consumed = Math.Min(remainingImmediateBonus, damageLeft);
            remainingImmediateBonus -= consumed;
            damageLeft -= consumed;
        }

        foreach (var modifier in card.TimedModifiers
                     .Where(modifier => modifier.TroopsDelta > 0 && RemainingTroopsBonus(modifier) > 0)
                     .OrderBy(modifier => modifier.ExpiresAfterTurn))
        {
            if (damageLeft == 0) break;
            var available = RemainingTroopsBonus(modifier);
            var consumed = Math.Min(available, damageLeft);
            modifier.ConsumedTroopsBonus += consumed;
            damageLeft -= consumed;
        }

        if (damageLeft > 0)
        {
            foreach (var layer in ContinuousLayersInGrantOrder(card).Select(entry => entry.Value))
            {
                if (damageLeft == 0) break;
                var available = RemainingTroopsBonus(layer);
                var consumed = Math.Min(available, damageLeft);
                layer.Consumed += consumed;
                damageLeft -= consumed;
                card.ContinuousTroopsBonusConsumed += consumed;
                card.ContinuousTroopsModifier -= consumed;
            }
        }

        card.Troops -= amount;
        return remainingImmediateBonus;
    }

    /// <summary>
    /// 回合边界移除到期状态并清除累计伤害，从仍有效的设定值、限时层和持续层重建无伤派生兵力。
    /// </summary>
    public static void ResetForCompletedTurn(L12CardInstance card, int completedTurn, int completedPlayer = -1)
    {
        if (completedPlayer is < 0 or > 1 && card.TimedModifiers.Any(modifier => modifier.OwnerTurnEndExpiry is not null))
            throw new ArgumentException("所属回合期限清理必须指定实际结束回合的玩家", nameof(completedPlayer));
        card.TimedModifiers.RemoveAll(modifier => modifier.OwnerTurnEndExpiry is { } expiry
            ? completedPlayer == expiry.Controller && completedTurn > expiry.GrantedTurnSerial
            : modifier.ExpiresAfterTurn <= completedTurn);
        if (card.SetTroopsUntilTurn <= completedTurn)
        {
            card.SetTroopsValue = card.PersistentTroopsBeforeOverride;
            card.SetTroopsUntilTurn = card.SetTroopsValue.HasValue ? int.MaxValue : -1;
            card.PersistentTroopsBeforeOverride = null;
        }

        foreach (var modifier in card.TimedModifiers)
        {
            modifier.ConsumedTroopsBonus = 0;
            modifier.ReductionConsumedTroopsBonus = 0;
            modifier.TroopsReduction = null;
        }
        RestoreLegacyContinuousLayers(card);
        foreach (var layer in card.ContinuousTroopsBonusLayers.Values)
        {
            layer.Consumed = 0;
            layer.ReductionConsumed = 0;
        }
        card.ContinuousTroopsBonusGranted = card.ContinuousTroopsBonusLayers.Values.Sum(layer => layer.Granted);
        card.ContinuousTroopsBonusConsumed = 0;
        card.ContinuousTroopsModifier = card.ContinuousTroopsBonusGranted + card.ContinuousTroopsPenalty;
        card.Troops = card.DisplayBaseTroops
            + card.TimedModifiers.Sum(modifier => modifier.TroopsDelta)
            + card.ContinuousTroopsModifier;
        card.CostModifier = card.TimedModifiers.Sum(modifier => modifier.CostDelta);
    }
}

public static class L12TriggerBatchPlanner
{
    public static IReadOnlyList<IReadOnlyList<L12TriggerCandidate>> Plan(
        IEnumerable<L12TriggerCandidate> candidates, int activePlayer)
    {
        var materialized = candidates.ToArray();
        return new[] { activePlayer, 1 - activePlayer }
            .Select(controller => (IReadOnlyList<L12TriggerCandidate>)materialized
                .Where(candidate => candidate.Controller == controller).ToArray())
            .Where(batch => batch.Count > 0)
            .ToArray();
    }
}

public static class L12S2ZoneOps
{
    public const int MaxRunes = 3;

    public static int SpendableRunes(L12PlayerState player)
        => Math.Clamp(player.SpecialZones.Runes, 0, MaxRunes);

    public static void GainRunes(L12PlayerState player, int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        player.SpecialZones.Runes = Math.Min(MaxRunes, SpendableRunes(player) + Math.Min(count, MaxRunes));
    }

    public static bool SpendRunes(L12PlayerState player, int count)
    {
        if (count < 0 || SpendableRunes(player) < count) return false;
        player.SpecialZones.Runes -= count;
        // “每消耗1符文”按实际消耗数量产生独立事件，而不是按一次支付动作只登记一次。
        if (count > 0) player.PendingStarterRuneSpendEvents += count;
        return true;
    }

    public static bool ConsumeAndFlipGodPower(L12PlayerState player, int count)
    {
        if (count < 0) return false;
        var moralePower = player.Morale
            .Where(card => card.IsGodPower && !card.Tapped)
            .Take(count)
            .ToArray();
        if (moralePower.Length < count) return false;
        foreach (var card in moralePower)
        {
            card.Tapped = true;
            card.IsGodPower = false;
        }
        return true;
    }

    public static bool ConsumeGodPower(L12PlayerState player, int count)
    {
        if (count < 0) return false;
        var moralePower = player.Morale
            .Where(card => card.IsGodPower && !card.Tapped)
            .Take(count)
            .ToArray();
        if (moralePower.Length < count) return false;
        foreach (var card in moralePower) card.Tapped = true;
        return true;
    }

    public static bool FlipMoraleFace(L12PlayerState player, L12MoraleIdentityCatalog identities,
        string instanceId, bool? toGodPower = null)
    {
        var morale = player.Morale.FirstOrDefault(card => card.InstanceId == instanceId);
        if (morale is null || !identities.CanUseGodPowerFace(morale.CardId)) return false;
        morale.IsGodPower = toGodPower ?? !morale.IsGodPower;
        return true;
    }

    public static bool Promote(L12PlayerState player, L12CardInstance foundation, L12CardInstance promoted,
        int godPowerCost, Action<L12CardInstance>? preparePromotedForField = null)
    {
        if (!promoted.HasTrait("晋升者") || foundation.HasTrait("晋升者")) return false;
        var normalizedPromotedName = promoted.Name.Replace("·晋升", string.Empty, StringComparison.Ordinal);
        var knownPair = (promoted.CardId, foundation.CardId) is
            ("S02-0501", "S02-0502") or ("S02-0503", "S02-0504")
            or ("S02-0505", "S02-0506") or ("S02-0507", "S02-0508");
        if (!(knownPair || foundation.Name.Equals(normalizedPromotedName, StringComparison.Ordinal))
            || foundation.Faction != "olympus" || promoted.Faction != "olympus") return false;
        var position = (Row: -1, Slot: -1);
        for (var row = 0; row < player.Field.Length; row++)
        for (var slot = 0; slot < player.Field[row].Length; slot++)
            if (player.Field[row][slot]?.InstanceId == foundation.InstanceId) position = (row, slot);
        if (position.Row < 0 || !ConsumeAndFlipGodPower(player, godPowerCost)) return false;

        preparePromotedForField?.Invoke(promoted);
        InheritPromotionState(foundation, promoted);
        promoted.AttachedCards.Add(foundation);
        player.Hand.Remove(promoted);
        player.Field[position.Row][position.Slot] = promoted;
        return true;
    }

    /// <summary>
    /// FAQ 44：晋升者与底座共享场上状态和被赋予词条。底座的印刷文本、基础兵力与
    /// 持续来源本身不叠加；这里只迁移已经落在实例上的限时层、伤害消耗与状态标记。
    /// </summary>
    public static void InheritPromotionState(L12CardInstance foundation, L12CardInstance promoted)
    {
        var expectedFoundationTroops = foundation.DisplayBaseTroops
            + foundation.TimedModifiers.Sum(L12DerivedStats.EffectiveTimedTroopsDelta)
            + foundation.ContinuousTroopsModifier;
        var carriedDamage = Math.Max(0, expectedFoundationTroops - foundation.Troops);

        promoted.Tapped = foundation.Tapped;
        promoted.PersistentTroopsBeforeOverride = foundation.PersistentTroopsBeforeOverride;
        promoted.SetTroopsValue = foundation.SetTroopsValue;
        promoted.SetTroopsUntilTurn = foundation.SetTroopsUntilTurn;
        promoted.HasCharge |= foundation.HasCharge;
        promoted.HasStrongAttack |= foundation.HasStrongAttack;
        promoted.HasSureHit |= foundation.HasSureHit;
        promoted.HasShock |= foundation.HasShock;
        promoted.ShockDamageBonus = foundation.ShockDamageBonus;
        promoted.ShockDamageBonusUntilTurn = foundation.ShockDamageBonusUntilTurn;
        promoted.AttackOnlyTroopsBonus = foundation.AttackOnlyTroopsBonus;
        promoted.AttackOnlyTroopsBonusUntilTurn = foundation.AttackOnlyTroopsBonusUntilTurn;
        promoted.MasterAttackDamageBonus = foundation.MasterAttackDamageBonus;
        promoted.MasterAttackDamageBonusUntilTurn = foundation.MasterAttackDamageBonusUntilTurn;
        promoted.TsukuyomiFrontMoveBonusCount = foundation.TsukuyomiFrontMoveBonusCount;
        promoted.TsukuyomiFrontMoveBonusTurn = foundation.TsukuyomiFrontMoveBonusTurn;
        promoted.AttackNoLossUntilTurn = Math.Max(promoted.AttackNoLossUntilTurn, foundation.AttackNoLossUntilTurn);
        promoted.NextAttackNoLossUses += foundation.NextAttackNoLossUses;
        promoted.ReadyAfterNextKillUntilTurn = Math.Max(promoted.ReadyAfterNextKillUntilTurn,
            foundation.ReadyAfterNextKillUntilTurn);
        promoted.ReadyAfterNextKillSourceName ??= foundation.ReadyAfterNextKillSourceName;
        promoted.SureHitAgainstLegionsUntilTurn = Math.Max(promoted.SureHitAgainstLegionsUntilTurn,
            foundation.SureHitAgainstLegionsUntilTurn);
        promoted.CannotReadyByEffectUntilTurn = Math.Max(promoted.CannotReadyByEffectUntilTurn,
            foundation.CannotReadyByEffectUntilTurn);
        promoted.DiscardAtEndOfTurnUntilTurn = Math.Max(promoted.DiscardAtEndOfTurnUntilTurn,
            foundation.DiscardAtEndOfTurnUntilTurn);
        promoted.SummonRound = foundation.SummonRound;
        promoted.LastMovedTurn = foundation.LastMovedTurn;
        promoted.LastCavalryMoveTurn = foundation.LastCavalryMoveTurn;
        promoted.CannotUntapAtNextReset |= foundation.CannotUntapAtNextReset;
        promoted.CannotUntapUntilRound = Math.Max(promoted.CannotUntapUntilRound, foundation.CannotUntapUntilRound);
        promoted.CannotRespondUntilRound = Math.Max(promoted.CannotRespondUntilRound, foundation.CannotRespondUntilRound);
        promoted.SetRound = foundation.SetRound;
        promoted.AttacksThisTurn = foundation.AttacksThisTurn;
        promoted.CannotAttack |= foundation.CannotAttack;
        promoted.CannotSupport |= foundation.CannotSupport;
        promoted.CanAttackBackAndMasterUntilTurn = Math.Max(promoted.CanAttackBackAndMasterUntilTurn,
            foundation.CanAttackBackAndMasterUntilTurn);
        if (foundation.CanAttackBackUntilTurn is { } backPermission)
            promoted.CanAttackBackUntilTurn = Math.Max(promoted.CanAttackBackUntilTurn ?? -1, backPermission);
        promoted.CanAttackMasterOnSummonUntilTurn = Math.Max(promoted.CanAttackMasterOnSummonUntilTurn,
            foundation.CanAttackMasterOnSummonUntilTurn);
        promoted.CanAttackLegionsOnSummonUntilTurn = Math.Max(promoted.CanAttackLegionsOnSummonUntilTurn,
            foundation.CanAttackLegionsOnSummonUntilTurn);
        promoted.TauntUntilTurn = Math.Max(promoted.TauntUntilTurn, foundation.TauntUntilTurn);
        promoted.TauntRequiresFrontRow |= foundation.TauntRequiresFrontRow;
        promoted.TauntExpiresAtPlayerTurnStart = Math.Max(promoted.TauntExpiresAtPlayerTurnStart,
            foundation.TauntExpiresAtPlayerTurnStart);
        // 免死是关键词，晋升继承剩余使用资格，不能叠加次数。
        promoted.ImmortalUses = promoted.ImmortalUses > 0 || foundation.ImmortalUses > 0 ? 1 : 0;
        promoted.ImmortalAnyRowUntilTurn = foundation.ImmortalAnyRowUntilTurn;
        promoted.ImmortalUntilTurn = Math.Max(promoted.ImmortalUntilTurn, foundation.ImmortalUntilTurn);
        promoted.ImmortalRequiresFrontRow |= foundation.ImmortalRequiresFrontRow;
        promoted.ImmortalExpiresAtPlayerTurnStart = Math.Max(promoted.ImmortalExpiresAtPlayerTurnStart,
            foundation.ImmortalExpiresAtPlayerTurnStart);
        promoted.SuppressDeathUntilTurn = Math.Max(promoted.SuppressDeathUntilTurn, foundation.SuppressDeathUntilTurn);

        foreach (var modifier in foundation.TimedModifiers)
            promoted.TimedModifiers.Add(new L12TimedModifier
            {
                TroopsDelta = modifier.TroopsDelta,
                CostDelta = modifier.CostDelta,
                ExpiresAfterTurn = modifier.ExpiresAfterTurn,
                OwnerTurnEndExpiry = modifier.OwnerTurnEndExpiry,
                Source = modifier.Source,
                ConsumedTroopsBonus = modifier.ConsumedTroopsBonus,
                TroopsLayerId = modifier.TroopsLayerId,
                ReductionConsumedTroopsBonus = modifier.ReductionConsumedTroopsBonus,
                TroopsReduction = modifier.TroopsReduction?.Clone(),
            });
        if (foundation.TroopsLayerSequence > 0)
        {
            promoted.TroopsLayerSequence = foundation.TroopsLayerSequence;
            promoted.ContinuousTroopsBonusLayers = foundation.ContinuousTroopsBonusLayers.ToDictionary(
                pair => pair.Key, pair => pair.Value.Clone(), StringComparer.Ordinal);
            promoted.ContinuousTroopsBonusGranted = foundation.ContinuousTroopsBonusGranted;
            promoted.ContinuousTroopsBonusConsumed = foundation.ContinuousTroopsBonusConsumed;
            promoted.ContinuousTroopsPenalty = foundation.ContinuousTroopsPenalty;
            promoted.ContinuousTroopsModifier = foundation.ContinuousTroopsModifier;
            foreach (var modifier in promoted.TimedModifiers)
                if (modifier.TroopsReduction is { } reduction) reduction.TargetInstanceId = promoted.InstanceId;
        }
        promoted.CostModifier += foundation.TimedModifiers.Sum(modifier => modifier.CostDelta);
        promoted.Troops = promoted.DisplayBaseTroops
            + promoted.TimedModifiers.Sum(L12DerivedStats.EffectiveTimedTroopsDelta)
            + (foundation.TroopsLayerSequence > 0 ? promoted.ContinuousTroopsModifier : 0)
            - carriedDamage;
    }
}
