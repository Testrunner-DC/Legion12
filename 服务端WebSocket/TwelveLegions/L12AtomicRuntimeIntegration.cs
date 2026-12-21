namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private bool TryResolveVerifiedAtomicProgram(L12StackItem item)
    {
        var program = L12VerifiedAtomicPrograms.Find(item.SourceCardId, item.Trigger);
        if (program is null) return false;
        var simpleSelfBuff = L12SimpleSelfTroopBuffTriggerEffects.Find(item.SourceCardId, item.Trigger);
        var source = simpleSelfBuff is null
            ? FindSource(item)
            : FindOnField(State.Players[item.Controller], item.SourceInstanceId, out _, out _);
        if (source is null)
        {
            if (simpleSelfBuff is not null)
            {
                item.Data["effectResultStatus"] = "failed";
                AddEvent("effect-failed", item.Controller,
                    $"〈{simpleSelfBuff.Name}〉已离开战场；兵力增加未生效",
                    item.SourceSnapshot ?? CreatePlayerCard(item.SourceCardId, item.SourceInstanceId, item.Controller));
            }
            FinishStackItem(item);
            return true;
        }

        var controller = State.Players[item.Controller];
        var opponent = State.Players[1 - item.Controller];
        for (var atomIndex = item.Step; atomIndex < program.Atoms.Count; atomIndex++)
        {
            var atom = program.Atoms[atomIndex];
            item.Step = atomIndex + 1;
            // 细原子程序保留真实 Cost 供卡文、响应弹框、审计和回放读取；
            // prepaid 标记表示费用已由入栈前的权威声明事务支付，结算不得重复执行。
            if (atom.Stage == "cost" && atom.Parameters.GetValueOrDefault("prepaid") == "true")
                continue;
            switch (atom.Kind)
            {
                case L12AtomKinds.Trigger:
                    break;
                case L12AtomKinds.Condition:
                    if (item.Data.GetValueOrDefault("verifiedAtomicConditionLocked") != "true"
                        && !CheckVerifiedAtomicCondition(atom.Parameters.GetValueOrDefault("expression"), item.Data,
                            source, controller, opponent))
                    {
                        if (atom.Parameters.GetValueOrDefault("failureResult") == "failed")
                            RecordTargetSettlementFailure(item, source.InstanceId,
                                atom.Parameters.GetValueOrDefault("failureReason")
                                ?? $"〈{source.Name}〉的结算条件已失效");
                        FinishStackItem(item);
                        return true;
                    }
                    break;
                case L12AtomKinds.Optional:
                    if (PublicTriggerDeclared(item, "mode") != "mode:use")
                    {
                        FinishStackItem(item);
                        return true;
                    }
                    break;
                case L12AtomKinds.SetState:
                    if (atom.Parameters.GetValueOrDefault("key") == "controller.nextLegionChargeMaxCost")
                        controller.NextLegionChargeMaxCost = AtomicInt(atom, "value");
                    else if (atom.Parameters.GetValueOrDefault("key") == "controller.next-legion-entry-discount"
                        && atom.Parameters.GetValueOrDefault("operation") == "increment")
                        controller.NextLegionEntryDiscount += AtomicInt(atom, "value");
                    else if (atom.Parameters.GetValueOrDefault("key") == "opponent.nextActiveTacticSurcharge"
                        && atom.Parameters.GetValueOrDefault("operation") == "increment")
                    {
                        var amount = AtomicInt(atom, "value");
                        if (State.ActivePlayer == opponent.PlayerIndex)
                            opponent.DeferredActiveTacticSurcharge += amount;
                        else
                            opponent.NextActiveTacticSurcharge += amount;
                    }
                    else if (atom.Parameters.GetValueOrDefault("key") == "controller.freeTacticCount"
                        && atom.Parameters.GetValueOrDefault("operation") == "increment")
                        controller.FreeTacticCount += AtomicInt(atom, "value");
                    else if (atom.Parameters.GetValueOrDefault("key") == "source.hidden")
                        source.Hidden = bool.Parse(atom.Parameters.GetValueOrDefault("value") ?? "false");
                    else if (atom.Parameters.GetValueOrDefault("key") == "source.canAttackLegionsOnSummonUntilTurn"
                        && atom.Parameters.GetValueOrDefault("value") == "current-turn")
                        source.CanAttackLegionsOnSummonUntilTurn = State.TurnSerial;
                    else if (atom.Parameters.GetValueOrDefault("key") == "source.canAttackMasterOnSummonUntilTurn"
                        && atom.Parameters.GetValueOrDefault("value") == "current-turn")
                        source.CanAttackMasterOnSummonUntilTurn = State.TurnSerial;
                    else if (atom.Parameters.GetValueOrDefault("key") == "opponent.taunt-disabled-this-turn"
                        && atom.Parameters.GetValueOrDefault("value") == "current-turn")
                        opponent.UsedAbilities.Add($"starter-taunt-disabled:{State.TurnSerial}");
                    else
                        throw new InvalidOperationException($"Unsupported verified atomic state key: {atom.Parameters.GetValueOrDefault("key")}");
                    EmitVerifiedAtomicEvent(atom, item.Controller, source);
                    break;
                case L12AtomKinds.Keyword:
                    if (atom.Parameters.GetValueOrDefault("keyword") == "charge") source.HasCharge = true;
                    else if (atom.Parameters.GetValueOrDefault("keyword") == "strong-attack") GrantStrongAttack(source);
                    else if (atom.Parameters.GetValueOrDefault("keyword") == "shock")
                    {
                        source.HasShock = true;
                        if (item.Trigger == "attack" && State.PendingDefense is { } pending
                            && pending.AttackerPlayer == item.Controller
                            && pending.AttackerInstanceId == source.InstanceId)
                        {
                            pending.AttackerShockGrantedForThisAttack = true;
                            ApplyS2Shock(item, source);
                        }
                    }
                    else throw new InvalidOperationException($"Unsupported verified atomic keyword: {atom.Parameters.GetValueOrDefault("keyword")}");
                    EmitVerifiedAtomicEvent(atom, item.Controller, source);
                    break;
                case L12AtomKinds.AddMorale:
                {
                    var added = AddMorale(controller, AtomicInt(atom, "amount"),
                        tapped: atom.Parameters.GetValueOrDefault("tapped") == "true");
                    EmitVerifiedAtomicEvent(atom, item.Controller, source, added);
                    break;
                }
                case L12AtomKinds.GainRune:
                {
                    var before = controller.SpecialZones.Runes;
                    var requested = AtomicInt(atom, "amount");
                    var receipt = GrantRunesForEffect(item, controller, requested);
                    var gained = controller.SpecialZones.Runes - before;
                    EmitVerifiedAtomicEvent(atom, item.Controller, source, gained, gained == requested ? null : receipt);
                    break;
                }
                case L12AtomKinds.FlipMorale:
                {
                    var targetId = PublicTriggerDeclared(item, "moraleTarget");
                    var target = controller.Morale.FirstOrDefault(card =>
                        card.InstanceId == targetId && CanFlipMoraleToGodPower(card));
                    if (target is null)
                    {
                        RecordTargetSettlementFailure(item, source.InstanceId,
                            $"〈{source.Name}〉声明的士气目标在结算时已失效");
                        FinishStackItem(item);
                        return true;
                    }
                    L12S2ZoneOps.FlipMoraleFace(controller, _catalog.MoraleIdentities,
                        target.InstanceId, toGodPower: true);
                    EmitVerifiedAtomicEvent(atom, item.Controller, source, 1);
                    break;
                }
                case L12AtomKinds.AdvanceTrial:
                    AdvanceTrial(item.Controller, AtomicInt(atom, "amount"), source);
                    break;
                case L12AtomKinds.Draw:
                {
                    var amount = AtomicInt(atom, "amount");
                    var drawPlayer = atom.Parameters.GetValueOrDefault("target") switch
                    {
                        "opponent" => opponent,
                        "source-owner" when source.OwnerIndex is >= 0 and <= 1 => State.Players[source.OwnerIndex.Value],
                        _ => controller,
                    };
                    var succeeded = Draw(drawPlayer, amount);
                    if (!succeeded)
                    {
                        SetWinner(1 - drawPlayer.PlayerIndex, atom.Parameters.GetValueOrDefault("emptyLossReason") ?? $"{source.Name}效果抽牌时牌库为空");
                    }
                    if (succeeded) EmitVerifiedAtomicEvent(atom, drawPlayer.PlayerIndex, source, amount);
                    break;
                }
                case L12AtomKinds.HealMaster:
                    var healTargets = atom.Parameters.GetValueOrDefault("target") == "both"
                        ? new[] { 0, 1 }
                        : new[] { item.Controller };
                    foreach (var target in healTargets)
                        HealMaster(target, AtomicInt(atom, "amount"), atom.Parameters.GetValueOrDefault("reason") ?? source.Name,
                            legionEffect: source.CardType == "legion");
                    break;
                case L12AtomKinds.DamageMaster when atom.Parameters.GetValueOrDefault("target") == "both"
                    && atom.Parameters.GetValueOrDefault("lethal") == "false":
                    DamageMasterNonLethal(0, AtomicInt(atom, "amount"), atom.Parameters.GetValueOrDefault("reason") ?? source.Name,
                        neutralSource: atom.Parameters.GetValueOrDefault("neutralSource") == "true");
                    DamageMasterNonLethal(1, AtomicInt(atom, "amount"), atom.Parameters.GetValueOrDefault("reason") ?? source.Name,
                        neutralSource: atom.Parameters.GetValueOrDefault("neutralSource") == "true");
                    break;
                case L12AtomKinds.DamageMaster when atom.Parameters.GetValueOrDefault("target") == "opponent":
                    DamageMaster(1 - item.Controller, AtomicInt(atom, "amount"), atom.Parameters.GetValueOrDefault("reason") ?? source.Name,
                        sourcePlayer: item.Controller);
                    break;
                case L12AtomKinds.ModifyTroops when atom.Parameters.GetValueOrDefault("operation") == "set":
                    source.Troops = AtomicInt(atom, "value");
                    EmitVerifiedAtomicEvent(atom, item.Controller, source);
                    break;
                case L12AtomKinds.ModifyTroops when atom.Parameters.GetValueOrDefault("operation") == "add":
                    AddTimedModifier(source, AtomicInt(atom, "value"), cost: 0,
                        ExpiryAtNextOwnEnd(item.Controller), source.Name);
                    EmitVerifiedAtomicEvent(atom, item.Controller, source);
                    break;
                case L12AtomKinds.Duration:
                    break;
                case L12AtomKinds.CompositeFlow:
                    item.Data["atomicFlow"] = atom.Parameters.GetValueOrDefault("flow") ?? source.Name;
                    ResolveStructuredCompositeFlow(item);
                    return true;
                default:
                    throw new InvalidOperationException($"Verified atomic program {program.CardId}/{program.Trigger} contains unsupported atom {atom.Kind}.");
            }
        }
        FinishStackItem(item);
        return true;
    }

    private bool CheckVerifiedAtomicCondition(string? expression, IReadOnlyDictionary<string, string> data,
        L12CardInstance source,
        L12PlayerState controller, L12PlayerState opponent)
        => expression switch
        {
            "controller.hand<=5" => controller.Hand.Count <= 5,
            "controller.hand<=4" => controller.Hand.Count <= 4,
            "controller.hand<=opponent.hand" => controller.Hand.Count <= opponent.Hand.Count,
            "opponent.hand>=6" => opponent.Hand.Count >= 6,
            "controller.god-power>=1" => controller.Morale.Any(card => card.IsGodPower),
            "controller.morale<=7" => controller.Morale.Count <= 7,
            "controller.hp<=opponent.hp" => controller.Hp <= opponent.Hp,
            "controller.hp<=7" => controller.Hp <= 7,
            "controller.hp<=6" => controller.Hp <= 6,
            "opponent.hp>controller.hp" => opponent.Hp > controller.Hp,
            "controller.front.other-legions=0" => controller.Field[0].All(candidate => candidate is null
                || candidate.InstanceId == source.InstanceId || !IsFieldLegion(candidate)),
            "source.row=back" => FindOnField(controller, source.InstanceId, out var row, out _) is not null && row == 1,
            "source.hidden=true" => source.Hidden,
            "source.field-hidden=true" => FindOnField(controller, source.InstanceId, out _, out _) is { Hidden: true },
            "item.killed=true" => data.GetValueOrDefault("killed") == "true",
            "controller.field-troops<opponent.field-troops" =>
                controller.Field.SelectMany(row => row).Where(card => card is not null && IsFieldLegion(card)).Sum(card => card!.Troops)
                < opponent.Field.SelectMany(row => row).Where(card => card is not null && IsFieldLegion(card)).Sum(card => card!.Troops),
            _ => throw new InvalidOperationException($"Unsupported verified atomic condition: {expression}"),
        };

    private static int AtomicInt(L12EffectAtom atom, string key)
        => int.TryParse(atom.Parameters.GetValueOrDefault(key), out var value)
            ? value
            : throw new InvalidOperationException($"Atomic parameter {key} is not an integer for {atom.Kind}.");

    private void EmitVerifiedAtomicEvent(L12EffectAtom atom, int playerIndex, L12CardInstance source, int value = 0, string? receipt = null)
    {
        if (!atom.Parameters.TryGetValue("event", out var message) || string.IsNullOrWhiteSpace(message)) return;
        AddEvent(atom.Parameters.GetValueOrDefault("eventType") ?? "effect", playerIndex,
            receipt ?? message.Replace("{source}", source.Name).Replace("{value}", value.ToString()), source);
    }
}
