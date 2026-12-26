namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private const string Nezha = "S03-01M1";
    private const string Spear = "S03-01S1";
    private const string Sash = "S03-01S2";
    private const string Ring = "S03-01S3";

    private static L12CardInstance? OpenNezhaToken(L12PlayerState player, string? id)
        => player.MasterId == Nezha && player.SpecialZones.NezhaToken is { Hidden: false } token
            && token.InstanceId == id ? token : null;

    private object? NezhaProjection(L12PlayerState player, bool owner)
    {
        if (player.MasterId != Nezha) return null;
        var token = player.SpecialZones.NezhaToken;
        var visible = owner || token is { Hidden: false };
        return new
        {
            attached = token != null, revealed = token is { Hidden: false },
            cardId = visible ? token?.CardId : null,
            instanceId = visible ? token?.InstanceId : null,
            attackWarning = owner && token is { Hidden: false, CardId: Spear }
                && HasEffectiveFrontTaunt(State.Players[OpposingLeader(player.PlayerIndex)])
                ? "对方前排有挑衅。若结算时仍有挑衅，火尖枪无法进攻主宰，仍会消耗本回合的发动次数。" : null,
            ability = owner && token is { Hidden: false }
                ? BuildAbilityViews(player, token.CardId, token.InstanceId).SingleOrDefault() : null
        };
    }

    private bool OfferNezhaAttachment(L12PlayerState player)
    {
        var zones = player.SpecialZones;
        if (player.MasterId != Nezha || zones.NezhaEndTurn == State.TurnSerial) return false;
        zones.NezhaEndTurn = State.TurnSerial;
        if (zones.NezhaToken is not null)
        {
            zones.NezhaToken = null;
            AddEvent("effect", player.PlayerIndex, "哪吒移除原有的衍生卡");
        }
        var master = CreateCard(Nezha, $"master-{player.PlayerIndex}");
        PushEffect(player.PlayerIndex, master, "turn-end", "哪吒：回合结束时可叠放专属衍生卡");
        return true;
    }

    private void ChooseNezhaToken(L12StackItem item)
    {
        var data = new Dictionary<string, string> { ["action"] = "nezha-attach", ["skip"] = "不叠放" };
        string[] candidates = [Spear, Sash, Ring];
        foreach (var id in candidates) AddPromptCardData(data, CreateCard(id, id));
        CreatePrompt(item.Controller, "choice", "哪吒：可背面朝上叠放一张专属衍生卡",
            [.. candidates, "skip"], 1, 1, "card-effect", item.StackItemId, data: data);
    }

    private void AttachNezhaToken(int index, string choice)
    {
        if (choice is Spear or Sash or Ring)
        {
            // The instance id may appear in combat and reconnect data. Never encode the secret choice.
            var token = CreateCard(choice, $"nezha-{index}-{State.TurnSerial}");
            token.Hidden = true;
            State.Players[index].SpecialZones.NezhaToken = token;
            AddEvent("effect", index, "哪吒背面朝上叠放了1张衍生卡");
        }
        else AddEvent("effect", index, "哪吒未叠放衍生卡");

    }

    private static bool NezhaTokenAbility(string ability) => ability is "nezhaSpear" or "nezhaSash" or "nezhaRing";

    private IEnumerable<L12CardInstance> SashCosts(L12PlayerState player)
        => player.Graveyard.Where(c => c.CardType is "legion" or "tactic" && CanEnterHandOrLibrary(c)
            && L12StructuredCardRules.HasFaction(player, c, "tianting"));

    private bool RingCost(L12CardInstance card)
        => card.CardType == "legion" && _catalog.Cards[card.CardId].DisasterLevel.HasValue;

    private string? NezhaUnavailable(L12PlayerState player, L12CardInstance source, string ability)
    {
        if (ability == "nezhaReveal")
            return source.CardId == Nezha && player.MasterId == Nezha && player.SpecialZones.NezhaToken is { Hidden: true }
                ? CanReturnMorale(player, 3) ? null : "需要返还3张士气" : "没有背面朝上的专属衍生卡";
        if (!NezhaTokenAbility(ability)) return null;
        if (OpenNezhaToken(player, source.InstanceId) != source ||
            (source.CardId, ability) is not ((Spear, "nezhaSpear") or (Sash, "nezhaSash") or (Ring, "nezhaRing")))
            return "需要对应的正面衍生卡";
        var enemies = PublicLegions(State.Players[OpposingLeader(player.PlayerIndex)]);
        if (ability == "nezhaSash")
        {
            if (!enemies.Any(c => c.Tapped)) return "对方没有休整军团";
            var costs = SashCosts(player).ToArray();
            if (!costs.Any(c => c.CardType == "legion") || costs.Count(c => c.CardType == "tactic") < 2)
                return "需要墓地1张天廷军团和2张天廷战术";
        }
        if (ability == "nezhaRing" && !player.Hand.Any(RingCost)) return "需要手牌中带天灾等级的军团";
        return null;
    }

    private void OfferSashCost(int index)
        => CreatePrompt(index, "grave-card", "混天绫：按回库顺序选齐1张天廷军团和2张天廷战术，第3张在最底",
            SashCosts(State.Players[index]).Select(c => c.InstanceId).Append("skip"),
            3, 3, "nezha-sash-cost", data: new() { ["selectionConstraint"] = "one-legion-two-tactics" });

    private bool ValidSashCost(int index, IReadOnlyList<string> ids)
    {
        if (ids.Count != 3 || ids.Distinct().Count() != 3) return false;
        var cards = SashCosts(State.Players[index]).Where(c => ids.Contains(c.InstanceId)).ToArray();
        return cards.Count(c => c.CardType == "legion") == 1 && cards.Count(c => c.CardType == "tactic") == 2;
    }

    private CommandResult ContinueSash(L12Prompt prompt, IReadOnlyList<string> chosen)
    {
        var player = State.Players[prompt.PlayerIndex];
        if (prompt.Continuation == "nezha-sash-cost")
        {
            if (chosen is ["skip"]) return CommandResult.Ok();
            CreatePrompt(prompt.PlayerIndex, "card", "混天绫：选择对方1张休整军团",
                PublicLegions(State.Players[1-prompt.PlayerIndex]).Where(c => c.Tapped).Select(c => c.InstanceId),
                1, 1, "nezha-sash-target", data: new() { ["ordered"] = string.Join('|', chosen) });
            return CommandResult.Ok();
        }
        var choice = chosen.Single();
        var ids = prompt.Data["ordered"].Split('|', StringSplitOptions.RemoveEmptyEntries);
        if (player.SpecialZones.NezhaToken is not { CardId: Sash, Hidden: false } sash)
            return CommandResult.Reject("混天绫已失效");
        if (!ValidSashCost(prompt.PlayerIndex, ids) || DeclaredEnemyTarget(prompt.PlayerIndex, choice) is not { Tapped: true })
            return CommandResult.Reject("混天绫的费用或目标已失效");
        // Keep click order, even when two tactics have the same card number.
        var costs = ids.Select(id => player.Graveyard.Single(c => c.InstanceId == id)).ToArray();
        MoveGraveToLibraryBottom(player, costs);
        RecordLimitedActiveAbilityUse(player, sash, "nezhaSash");
        var data = CompositeFirstSegmentData("active:S03-01S2:nezhaSash", new Dictionary<string, List<string>>());
        data["ability"] = "nezhaSash";
        data["target"] = choice;
        PushEffect(prompt.PlayerIndex, sash, "active", "混天绫", targets: [choice], data: data);
        return CommandResult.Ok();
    }

    private bool ResolveNezha(L12StackItem item, string ability)
    {
        var index = item.Controller;
        var player = State.Players[index];
        switch (item.SourceCardId, ability)
        {
            case (Nezha, "nezhaReveal"):
                if (player.SpecialZones.NezhaToken is { Hidden: true } token && token.InstanceId == item.Data["target"])
                {
                    token.Hidden = false;
                    AddEvent("effect", index, $"哪吒翻开〈{token.Name}〉", token);
                }
                else RecordTargetSettlementFailure(item, item.Data["target"], "原叠放卡已失效");
                break;
            case (Sash, "nezhaSash"):
                if (DeclaredEnemyTarget(index, item.Data["target"]) is { Tapped: true } target)
                    LockUntilNextResetByEffect(item, target);
                else RecordTargetSettlementFailure(item, item.Data["target"], "混天绫的目标已失效");
                break;
            case (Spear, "nezhaSpear"):
                if (OpenNezhaToken(player, item.SourceInstanceId) is not { CardId: Spear } spear) break;
                // The activation has already been spent. Only a legal attack opens the second response window.
                if (HasEffectiveFrontTaunt(State.Players[OpposingLeader(index)]))
                {
                    AddEvent("effect-failed", index, "对方前排有挑衅，火尖枪无法进攻主宰。本回合的发动次数已消耗。", spear);
                    break;
                }
                spear.Troops = 4000;
                var combatId = $"combat-{State.EventSequence + 1}";
                State.PendingDefense = new L12PendingDefense
                {
                    CombatId = combatId, AttackerPlayer = index, AttackerInstanceId = spear.InstanceId,
                    Target = new("master"), Stage = L12CombatStage.DefenderAttackTiming
                };
                State.Phase = L12Phase.Defense;
                AddPlayerCombatEvent("attack", index, $"火尖枪以4000兵力进攻〈{State.Players[1-index].MasterName}〉",
                    new(combatId, "attack", "declared", null, spear.InstanceId, null, 4000), spear);
                break;
            case (Ring, "nezhaRing"):
                var cards = player.Hand.Where(RingCost).Select(c => c.InstanceId).ToArray();
                if (cards.Length > 0)
                {
                    CreatePrompt(index, "card", "乾坤圈：可弃置1张带天灾等级的军团",
                        cards.Append("skip"), 1, 1, "card-effect", item.StackItemId,
                        data: new() { ["action"] = "nezha-discard" });
                    return true;
                }
                break;
            default: return false;
        }
        FinishStackItem(item);
        return true;
    }

    private void ContinueRing(L12StackItem item, L12Prompt prompt, string choice)
    {
        var index = item.Controller;
        var player = State.Players[index];
        var allocations = new List<string>();
        int count;
        if (prompt.Data["action"] == "nezha-discard")
        {
            var card = player.Hand.FirstOrDefault(c => c.InstanceId == choice && RingCost(c));
            if (card == null || !MoveHandToGrave(player, choice, causedByEffect: true))
            {
                FinishStackItem(item);
                return;
            }
            count = _catalog.Cards[card.CardId].DisasterLevel!.Value * 2;
            AddEvent("effect", index, $"乾坤圈弃置〈{card.Name}〉，合计分配{count*1000}兵力伤害", card);
        }
        else
        {
            count = int.Parse(prompt.Data["portions"]);
            allocations.AddRange(prompt.Data["allocations"].Split('|', StringSplitOptions.RemoveEmptyEntries));
            allocations.Add(choice);
        }
        var enemies = PublicLegions(State.Players[1-index]).Select(c => c.InstanceId).ToArray();
        if (allocations.Count < count && enemies.Length > 0)
        {
            CreatePrompt(index, "card", $"乾坤圈：分配第{allocations.Count+1}/{count}份1000兵力伤害，可重复选择",
                enemies, 1, 1, "card-effect", item.StackItemId, data: new()
                {
                    ["action"] = "nezha-allocate", ["portions"] = count.ToString(),
                    ["damagePerPortion"] = DistributedDamageUnit.ToString(),
                    ["allocations"] = string.Join('|', allocations)
                });
            return;
        }
        ResolveDistributedDamage(item, allocations.ToArray(), "乾坤圈");
        FinishStackItem(item);
    }

    private const int DistributedDamageUnit = 1000;

    private int ResolveDistributedDamage(L12StackItem item, string[] ids, string name)
    {
        var hits = 0;
        // Selection and invalid-target reporting count portions. A lethal replacement
        // cancels the full contribution of this resolution to one legion.
        foreach (var group in ids.GroupBy(id => id, StringComparer.Ordinal))
        {
            if (DeclaredEnemyTarget(item.Controller, group.Key) is not { } target) continue;
            var portions = group.Count();
            AddTimedModifier(target, -DistributedDamageUnit * portions, 0, ExpiryAtNextOwnEnd(item.Controller), name);
            hits += portions;
        }
        return hits;
    }

    private static L12CardInstance? CombatAttacker(L12PlayerState player, string id)
        => FindOnField(player, id, out _, out _) ?? (OpenNezhaToken(player, id) is { CardId: Spear } spear ? spear : null);
}
