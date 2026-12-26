namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private static readonly HashSet<string> S1FactionEnterCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0201", "S01-0202", "S01-0204", "S01-0205", "S01-0207", "S01-0208", "S01-0209", "S01-0210", "S01-0211",
        "S01-0215", "S01-0216", "S01-0217", "S01-0218", "S01-0219", "S01-0220",
        "S01-0301", "S01-0303", "S01-0304", "S01-0309", "S01-0313", "S01-0315", "S01-0316", "S01-0317",
    };

    private static readonly HashSet<string> S1FactionTacticCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0221", "S01-0222", "S01-0318", "S01-0319",
    };

    private static readonly HashSet<string> S1FactionDeathCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0201", "S01-0204", "S01-0206", "S01-0207", "S01-0209", "S01-0210",
        "S01-0301", "S01-0302", "S01-0303", "S01-0304", "S01-0305", "S01-0306", "S01-0307", "S01-0308", "S01-0309", "S01-0313",
    };

    private static readonly HashSet<string> S1FactionAttackCards = new(StringComparer.OrdinalIgnoreCase)
    {
        "S01-0201", "S01-0203", "S01-0206", "S01-0208",
        "S01-0301", "S01-0302", "S01-0306", "S01-0310", "S01-0311",
    };

    private static bool HasS1FactionImmediateEffect(string cardId, string trigger)
        => trigger == "enter" ? S1FactionEnterCards.Contains(cardId) : S1FactionTacticCards.Contains(cardId);
    private static bool IsS1FactionDeathCard(string cardId) => S1FactionDeathCards.Contains(cardId);
    private static bool IsS1FactionAfterAttackCard(string cardId) => cardId == "S01-0311";

    private static List<L12AbilityView> GetS1FactionAbilities(string cardId) => cardId switch
    {
        "S01-0214" => [new("cleopatraGuard", "主动休整 可消耗1士气：将墓地1张<陵墓守卫>活跃登场。")],
        "S01-0215" => GetAnkhSteleAbilityViews(),
        "S01-02C1" => [new("sunGuard", "我方 回合1次 可消耗2士气：将1张<陵墓守卫>从我方墓地活跃登场。"), new("sunDraw", "我方 回合1次 若我方手牌不高于3张，可消耗1士气：抽取1张牌。")],
        "S01-03C1" => [new("asgardDraw", "我方 回合1次 可消耗2士气：抽取1张牌。若我方主宰血量不高于5，可额外消耗1士气：我方主宰增加1点血量。")],
        "S01-0307" => [new("alvidaSummon", "我方回合 可弃置此军团：对我方主宰造成1点伤害，将手牌中1张天灾等级2的军团活跃登场。")],
        "S01-0314" => GetStructuredRuntimeAbilityViews("S01-0314"),
        "S01-0317" => [new("gramDamage", "主动休整 将墓地4张【阿斯加德】军团自选顺序返回我方牌库底部：对对方主宰造成1点非致命伤害。"), new("gramReady", "可消耗2士气：将此圣物转为活跃。")],
        "S01-01D1" => [new("palaceReward", "我方 回合1次 若本回合返还的士气高于1张，可从士气牌库追加2张休整的士气，随后抽取1张牌。"), new("palaceExchange", "主动休整 击杀对方1张军团，我方需返还此军团相应费用的士气。随后选择墓地1张费用不高于本次返还士气数量的【天廷】军团，将其活跃登场。")],
        "S01-01M2" => [new("mengpoSilence", "返还1士气：选择对方1张军团，本回合失去「阵亡时」效果。若我方手牌不高于5张，可抽取1张牌。"), new("mengpoMorale", "若我方士气少于对方，弃置1张手牌：从士气牌库追加1张休整的士气。")],
        "S01-02D1" => [new("sunTopThree", "我方 回合1次 可消耗2士气：公开牌库顶部3张牌，选择其中1张加入手牌，其余卡牌自选顺序返回牌库底部。随后可选择墓地1张【太阳城】卡牌加入手牌。"), new("sunBottomEnemy", "我方 回合1次 可消耗2士气：选择对方1张兵力不高于4000的军团，将其返回所有者牌库底部。")],
        "S01-02M1" =>
        [
            new("isisCanopic", "我方回合 可弃置我方战场3张<陵墓守卫>：将墓地1张名字包含<卡诺匹斯>的圣物置入圣物区。以上操作完成后，可选择抽取1张牌，或主宰增加1点血量。"),
            new("isisVictory", "若圣物区存在5张名字包含<卡诺匹斯>的圣物，可使墓地的<复苏的奥西里斯>替换<伊西斯>登场，并获得游戏胜利。"),
        ],
        "S01-02M2" => [new("isisVictory", "我方 若圣物区存在5张名字包含<卡诺匹斯>的圣物，可将此主宰替换<伊西斯>登场。")],
        "S01-02M3" =>
        [
            new("medjedDebuff", "我方 回合1次 可消耗1士气：选择对方1张军团本回合兵力-1000。若额外休整我方1张<陵墓守卫>，则选择的军团本回合兵力-3000作为代替。"),
            new("medjedDamageResponse", "对方 回合1次 我方主宰因对方进攻或效果受到伤害时：可将我方墓地1张<陵墓守卫>活跃登场。", false, "仅在触发时点发动", true),
        ],
        "S01-03D1" => [new("valhallaDiscount", "我方 回合1次 可对我方主宰造成1点伤害：手牌所有【阿斯加德】军团本回合费用-1。"), new("valhallaRecover", "我方 回合1次 可消耗2士气：弃置牌库顶部2张牌，随后可选择墓地1张【阿斯加德】卡牌加入手牌。"), new("valhallaKill", "主动休整 将墓地2张卡牌返回我方牌库底部：击杀对方1张兵力不高于5000的军团和1张兵力不高于1000的军团。")],
        "S01-03M1" => [new("valkyrieRecover", "我方 回合1次 可消耗1士气并对我方主宰造成1点伤害：选择墓地2张牌，其中1张返回牌库底部，另1张加入手牌。")],
        "S01-03M2" => [new("lokiCycle", "消耗1士气：抽取1张牌，并弃置1张手牌。"), new("lokiHeal", "消耗1士气：将墓地2张卡牌返回牌库底部，我方主宰增加1点血量。")],
        "S01-04D1" => [new("yomiDiscount", "我方 回合1次 本回合从手牌打出的下1张【高天原】军团登场费用-2。"), new("yomiSweep", "我方 回合1次 可消耗2士气：抽取1张牌。对方所有军团在本回合费用-1。随后可击杀对方1张费用不高于3的军团和1张费用不高于1的军团。"), new("yomiRecover", "主动休整 选择墓地1张【高天原】卡牌加入手牌。")],
        "S01-04M1" => [new("amaterasuKill", "我方 回合1次 可消耗1士气：选择对方1张军团，本回合费用-1。随后击杀对方1张费用为0的军团。"), new("amaterasuReady", "我方 回合1次 可弃置1张手牌：将我方最多2张士气转为活跃。我方前排所有【高天原】军团本回合兵力+1000。")],
        _ => [],
    };

    private static List<L12AbilityView> GetStructuredRuntimeAbilityViews(string cardId)
    {
        if (!L12StructuredCardRules.TryGetStructuredAbilities(cardId, out var abilities)) return [];
        return abilities.Where(ability => !string.IsNullOrWhiteSpace(ability.RuntimeAbilityId))
            .Select(ability => new L12AbilityView(ability.RuntimeAbilityId, ability.Text))
            .ToList();
    }

    private static List<L12AbilityView> GetAnkhSteleAbilityViews()
    {
        if (!L12StructuredCardRules.TryGetStructuredAbilities("S01-0215", out var abilities)) return [];
        return abilities.Where(ability => ability.ExecutionModel == "granted-effect")
            .Select(ability => new
            {
                Ability = ability,
                RuntimeId = ability.Atoms.Select(atom => atom.Parameters.GetValueOrDefault("runtimeAbility"))
                    .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)),
            })
            .Where(entry => entry.RuntimeId is not null)
            .Select(entry => new L12AbilityView(entry.RuntimeId!, $"主动休整 选择此效果：{entry.Ability.Text}"))
            .ToList();
    }

    private bool TryResolveS1FactionEnter(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "图特摩斯三世":
                PromptEnemyByTroops(item, "thutmose-kill", "图特摩斯三世：击杀对方1张兵力不高于5000的军团", 5000, false,
                    new("图特摩斯三世",
                        "〈图特摩斯三世〉的登场时效果正在结算。必须从对方战场选择1张当前兵力不高于5000的军团；所选对象在结算时仍需位于对方战场、仍是军团且满足兵力条件。",
                        "请选择1张当前兵力不高于5000的对方军团并击杀。",
                        L12PromptWaitingAction.TargetSelection),
                    "结算时若所选对象仍位于对方战场、仍是军团且当前兵力不高于5000，将其击杀；否则本次目标效果失败。");
                return true;
            case "拉美西斯二世":
            {
                var choices = PublicLegions(player).Where(target => L12StructuredCardRules.HasFaction(player, target, "taiyangcheng")
                        && !target.Name.Equals(card.Name, StringComparison.Ordinal))
                    .Select(target => target.InstanceId).ToList();
                if (choices.Count == 0) { FinishStackItem(item); return true; }
                choices.Add("skip");
                CreatePrompt(item.Controller, "optional-targets", "拉美西斯二世：选择最多3张其他【太阳城】军团，依次发动其登场时效果", choices,
                    1, Math.Min(3, choices.Count - 1), "card-effect", item.StackItemId,
                    data: new Dictionary<string, string> { ["action"] = "ramses-repeat" });
                return true;
            }
            case "陵墓构造体":
            {
                if (!PublicLegions(player).Any(host => ReferenceEquals(host, card)))
                {
                    RecordTargetSettlementFailure(item, item.SourceInstanceId, "陵墓构造体已离场，无法叠放陵墓守卫");
                    FinishStackItem(item);
                    return true;
                }
                var guards = player.Graveyard.Where(candidate => candidate.CardId == "S01-0212").ToArray();
                foreach (var guard in guards)
                {
                    player.Graveyard.Remove(guard);
                    ResetCardForFieldEntry(guard);
                    card.AttachedCards.Add(guard);
                }
                AddEvent("effect", item.Controller, $"陵墓构造体叠放{guards.Length}张陵墓守卫，兵力+{guards.Length * 1000}", card);
                RecalculateContinuousTroops();
                FinishStackItem(item); return true;
            }
            case "霍列姆赫布":
            {
                var guards = PublicLegions(player).Where(target => target.CardId == "S01-0212").Select(target => target.InstanceId).ToList();
                if (guards.Count == 0) { FinishStackItem(item); return true; }
                guards.Add("skip");
                CreatePrompt(item.Controller, "optional-target", "霍列姆赫布：可弃置我方1张陵墓守卫，获得冲锋", guards, 1, 1,
                    "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "horemheb-charge" });
                return true;
            }
            case "图坦卡蒙":
            {
                var declaredGuards = PublicTriggerDeclared(item, "entryCards")
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                if (PublicLegions(player).Count() >= PublicLegions(State.Players[OpposingLeader(item.Controller)]).Count())
                {
                    if (declaredGuards.Length > 0)
                        RecordTargetSettlementFailure(item, string.Join('|', declaredGuards),
                            "声明后军团数量条件失效：我方军团数量不再少于对方；不执行登场，已支付费用不返还");
                    else
                        RecordTargetSettlementFailure(item, declaredTarget: null,
                            "发动时我方军团数量不少于对方，计划阶段即未产生可选陵墓守卫；本次登场不发生",
                            playerReason: "我方军团数量不少于对方，本次没有可登场的陵墓守卫");
                    FinishStackItem(item); return true;
                }
                if (declaredGuards.Length > 0)
                {
                    var slots = new[] { PublicTriggerDeclared(item, "entrySlot1"), PublicTriggerDeclared(item, "entrySlot2") };
                    ResolveDeclaredGraveLegionSummons(item,
                        declaredGuards.Select((id, index) => (id, slots.ElementAtOrDefault(index) ?? string.Empty)),
                        candidate => candidate.CardId == PublicTriggerTombGuardCard);
                    FinishStackItem(item); return true;
                }
                RecordTargetSettlementFailure(item, declaredTarget: null,
                    "发动时墓地没有可登场的陵墓守卫或我方已无空位；本次登场不发生",
                    playerReason: "墓地没有可登场的陵墓守卫，或我方已无空位");
                FinishStackItem(item); return true;
            }
            case "阿伊":
                if (!string.IsNullOrWhiteSpace(PublicTriggerDeclared(item, "entryCard")))
                {
                    _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex,
                        PublicTriggerDeclared(item, "entryCard"), PublicTriggerDeclared(item, "entrySlot"),
                        tapped: true, presentationOwner: item);
                    FinishStackItem(item); return true;
                }
                FinishStackItem(item); return true;
            case "纳芙蒂蒂":
                if (State.Players[OpposingLeader(item.Controller)].Hand.Count >= 6)
                    PromptDiscard(item, OpposingLeader(item.Controller), 1, "纳芙蒂蒂：对方弃置1张手牌", "nefertiti-discard");
                else FinishStackItem(item);
                return true;
            case "托勒密十三世":
            {
                var previousId = player.LastActiveTacticCardId;
                if (string.IsNullOrEmpty(previousId)
                    || player.LastActiveTacticTurnSerial != State.TurnSerial
                    || !_catalog.Cards.ContainsKey(previousId)) { FinishStackItem(item); return true; }
                item.Data["postResolutionGenerated"] = "ptolemy-repeat";
                item.Data["repeatCardId"] = previousId;
                FinishStackItem(item);
                return true;
            }
            case "安卡神碑":
                PromptOwnLegion(item, "ankh-enter", "安卡神碑：选择我方1张陵墓守卫，本回合兵力+2000", target => target.CardId == "S01-0212", false); return true;
            case "canopic-box-search":
            case "卡诺匹斯箱":
            {
                var choices = player.Library.Where(candidate => candidate.Name.Contains("卡诺匹斯罐", StringComparison.Ordinal)).Select(candidate => candidate.InstanceId).ToArray();
                if (choices.Length == 0) { ShuffleLibrary(player, "卡诺匹斯箱检索未命中"); FinishStackItem(item); return true; }
                CreatePrompt(item.Controller, "search", "卡诺匹斯箱：选择牌库中1张卡诺匹斯罐加入手牌", choices, 1, 1,
                    "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "canopic-search" });
                return true;
            }
            case "canopic-box-heal-discard":
                HealMaster(item.Controller, 1, "卡诺匹斯箱");
                if (FindAuthoritativeCard(item.SourceInstanceId) is { } box) DiscardRelic(player, box);
                FinishStackItem(item); return true;
            case "卡诺匹斯罐 一": PromptOwnLegion(item, "canopic-one", "卡诺匹斯罐一：选择我方1张【太阳城】军团，兵力+2000并获得强攻", target => L12StructuredCardRules.HasFaction(player, target, "taiyangcheng"), false); return true;
            case "canopic-two-free": player.FreeTacticCount++; FinishStackItem(item); return true;
            case "canopic-two-discard":
            case "canopic-three-discard":
                if (FindAuthoritativeCard(item.SourceInstanceId) is { } canopic) DiscardRelic(player, canopic);
                FinishStackItem(item); return true;
            case "canopic-three-morale": player.TemporaryMorale += 2; FinishStackItem(item); return true;
            case "卡诺匹斯罐 二": player.FreeTacticCount++; DiscardRelic(player, card); FinishStackItem(item); return true;
            case "卡诺匹斯罐 三": player.TemporaryMorale += 2; DiscardRelic(player, card); FinishStackItem(item); return true;
            case "卡诺匹斯罐 四":
            {
                var choices = PublicLegions(player).Where(target => L12StructuredCardRules.HasFaction(player, target, "taiyangcheng")).Select(target => target.InstanceId).ToList();
                if (choices.Count == 0)
                {
                    DiscardRelic(player, card);
                    FinishStackItem(item);
                    return true;
                }
                choices.Add("skip");
                CreatePrompt(item.Controller, "optional-targets", "卡诺匹斯罐四：选择我方最多2张【太阳城】军团获得免死", choices, 1, Math.Min(2, Math.Max(1, choices.Count - 1)),
                    "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "canopic-four" });
                return true;
            }
            case "贝奥武夫":
                Mill(player, 2, "贝奥武夫"); FinishStackItem(item); return true;
            case "布伦希尔德":
            {
                if (!string.IsNullOrWhiteSpace(PublicTriggerDeclared(item, "entryCard")))
                {
                    _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex,
                        PublicTriggerDeclared(item, "entryCard"), PublicTriggerDeclared(item, "entrySlot"),
                        tapped: false, presentationOwner: item);
                    FinishStackItem(item); return true;
                }
                FinishStackItem(item); return true;
            }
            case "神箭奥德尔":
                CreatePrompt(item.Controller, "optional", "神箭奥德尔：是否令我方主宰受到1点伤害并抽1张牌？", ["yes", "no"], 1, 1,
                    "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "oddr-draw",
                            ["yes"] = "发动",
                            ["no"] = "不发动",
                        },
                        new("神箭奥德尔",
                            "〈神箭奥德尔〉的登场时效果可以选择是否发动。选择发动后，我方主宰先受到1点伤害；只有该伤害处理后对局仍继续，才会抽取1张牌。若抽牌时牌库为空，沿用牌库耗尽的既有胜负规则。",
                            "请选择“发动”并承担1点主宰伤害，或选择“不发动”结束本效果。",
                            L12PromptWaitingAction.EffectDecision,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["yes"] = "发动：我方主宰先受到1点伤害；若对局仍继续，再抽取1张牌。",
                                ["no"] = "不发动：我方主宰不受此伤害，不抽牌，并结束本效果。",
                            })));
                return true;
            case "无骨者伊瓦尔":
                if (PublicTriggerDeclared(item, "mode") == "mode:use")
                    BeginFactionTopSearch(item, 3, "asgard", "S01-0315", "ivar-search");
                else FinishStackItem(item);
                return true;
            case "夺命诗人埃吉尔":
                CreatePrompt(item.Controller, "optional", "夺命诗人埃吉尔：是否令主宰受到1点伤害并弃置牌库顶部2张牌？", ["yes", "no"], 1, 1,
                    "card-effect", item.StackItemId,
                    data: WithPromptNarrative(
                        new Dictionary<string, string>
                        {
                            ["action"] = "egil-pay",
                            ["yes"] = "发动",
                            ["no"] = "不发动",
                        },
                        new("夺命诗人埃吉尔",
                            "〈夺命诗人埃吉尔〉的登场时效果可以选择是否发动。选择发动后，我方主宰先受到1点伤害；若对局仍继续，再弃置我方牌库顶部2张牌，并在存在合法对方军团时继续选择1张使其本回合兵力-2000。若没有合法目标，已经处理的主宰伤害与牌库弃置不会返还。",
                            "请选择“发动”并承担主宰伤害与牌库弃置，或选择“不发动”结束本效果。",
                            L12PromptWaitingAction.EffectDecision,
                            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                            {
                                ["yes"] = "发动：我方主宰先受到1点伤害；若对局仍继续，再弃置牌库顶部2张牌，并按现有流程继续目标选择。",
                                ["no"] = "不发动：我方主宰不受此伤害，不弃置牌库顶部卡牌，也不进入目标选择。",
                            })));
                return true;
            case "神剑格拉墨":
                Mill(player, 2, "神剑格拉墨");
                PromptEnemyByTroops(item, "gram-bottom", "神剑格拉墨：选择对方1张兵力不高于3000的军团返回牌库底部",
                    3000, true,
                    new("神剑格拉墨",
                        "〈神剑格拉墨〉已经弃置我方牌库顶部2张牌。现在可以选择对方1张当前兵力不高于3000、且能够返回牌库的军团，将其返回所有者牌库底部；也可以不选择目标。无论是否选择目标或目标结算是否成功，已经弃置的牌都不会返回。",
                        "请选择1张符合条件的对方军团，或选择“不选择目标”结束后续处理。",
                        L12PromptWaitingAction.TargetSelection,
                        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["skip"] = "不选择目标：结束本效果；已经弃置的牌不会返回。",
                        }),
                    "结算时若所选对象仍位于对方战场、仍是军团、当前兵力不高于3000且能够返回牌库，将其返回所有者牌库底部；否则目标效果失败，已经弃置的牌不会返回。",
                    skipLabel: "不选择目标",
                    predicate: card => !L12SpecialDeckRules.IsDerivedSpecialCard(card));
                return true;
            default: return false;
        }
    }

    private bool TryResolveS1FactionTactic(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "march-buff-segment":
            {
                var targetId = CompositeDeclared(item, "buffTarget").SingleOrDefault();
                if (targetId != "mode:none"
                    && FindOnField(player, targetId, out var row, out _) is { } target
                    && row == 0 && IsFieldLegion(target))
                    AddTimedModifier(target, 2000, 0, State.TurnSerial, card.Name);
                else if (targetId != "mode:none")
                    AddEvent("effect-cancelled", item.Controller,
                        "神妙行军选择的前排军团已失效；仅跳过兵力增加段", card);
                FinishStackItem(item);
                return true;
            }
            case "march-kill-segment":
            {
                var targetId = CompositeDeclared(item, "killTarget").SingleOrDefault();
                if (DeclaredEnemyTarget(item.Controller, targetId, target => target.Troops <= 6000) is not null)
                    KillTarget(item, targetId!, "被神妙行军击杀");
                else
                    RecordTargetSettlementFailure(item, targetId,
                        "所选军团已离场或当前兵力已高于6000；已返还的士气不恢复");
                FinishStackItem(item);
                return true;
            }
            case "duat-effect":
            {
                var mode = CompositeDeclared(item, "duatMode").SingleOrDefault();
                if (mode == "mode:kill")
                {
                    var targetId = CompositeDeclared(item, "killTarget").SingleOrDefault();
                    if (DeclaredEnemyTarget(item.Controller, targetId, target => target.Troops <= 5000) is not null)
                        KillTarget(item, targetId!, "被杜阿特之门击杀");
                    else RecordTargetSettlementFailure(item, targetId,
                        "所选军团已离场、不再是军团或当前兵力已高于5000");
                }
                else
                {
                    var targetId = CompositeDeclared(item, "recoverTarget").SingleOrDefault();
                    _ = TryMoveDeclaredGraveCardToHand(item, targetId,
                        (owner, candidate) => candidate.CardId != card.CardId && CanEnterHandOrLibrary(candidate)
                            && L12StructuredCardRules.HasFaction(owner, candidate, "taiyangcheng"),
                        "杜阿特之门将所选【太阳城】卡牌从墓地加入手牌",
                        "杜阿特之门已选择的墓地回收对象已离开墓地或不再符合【太阳城】条件");
                }
                FinishStackItem(item);
                return true;
            }
            case "valkyrie-summon-effect":
            {
                var targetId = CompositeDeclared(item, "entryCard").SingleOrDefault();
                var slot = CompositeDeclared(item, "entrySlot").SingleOrDefault();
                ResolveDeclaredGraveLegionSummons(item, [(targetId ?? string.Empty, slot ?? string.Empty)],
                    candidate => L12StructuredCardRules.CurrentCostAtMost(candidate, 5)
                        && L12StructuredCardRules.HasFaction(player, candidate, "asgard"),
                    CompositeDeclared(item, "entryBattlefield").SingleOrDefault());
                FinishStackItem(item);
                return true;
            }
            case "hunt-effect":
            {
                var declared = CompositeDeclared(item, "graveEffect")
                    .Concat(CompositeDeclared(item, "graveEffectCopies"));
                // 墓地不足 4 张时按可用张数结算：尽可能返还能返的牌，而不是一张都不返。
                var graveRequired = Math.Min(4, player.Graveyard.Where(CanEnterHandOrLibrary)
                    .Sum(L12StructuredCardRules.StarterGraveCardCopies));
                if (graveRequired > 0 && TryResolveFixedGraveEffectDeclaration(player, declared, graveRequired, out var returned))
                {
                    MoveGraveToLibraryBottom(player, returned);
                    var physicalText = graveRequired == 4
                        ? (returned.Length == 4 ? "4张卡牌" : $"{returned.Length}张实体卡牌（按效果合计视为4张）")
                        : $"{returned.Length}张实体卡牌（墓地不足4张，按可用张数返回）";
                    AddEvent("effect", item.Controller,
                        $"〈{item.SourceName}〉将墓地{physicalText}依声明顺序返回牌库底部", returned);
                }
                else if (graveRequired == 0)
                {
                    // 墓地一张可返回的牌都没有：这一半效果无事可做，但仍要正常击杀。
                    AddEvent("effect", item.Controller,
                        $"〈{item.SourceName}〉墓地没有可返回牌库底部的卡牌");
                }
                else
                {
                    AddEvent("effect", item.Controller,
                        $"〈{item.SourceName}〉结算时没有可合计视为{graveRequired}张的完整墓地声明，不返回墓地卡牌");
                }

                var targetId = CompositeDeclared(item, "killTarget").SingleOrDefault();
                if (DeclaredEnemyTarget(item.Controller, targetId, target => target.Troops <= 6000) is not null)
                    KillTarget(item, targetId!, "被猎杀时刻击杀");
                else
                    RecordTargetSettlementFailure(item, targetId,
                        "击杀目标已离场、不再是军团或当前兵力已高于6000；此前墓地返回效果不撤销");
                FinishStackItem(item);
                return true;
            }
            case "法老王的庆典": BeginPharaohFestival(item); return true;
            default: return false;
        }
    }

    private bool TryResolveS1FactionAttack(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        switch (AtomicFlowKey(item, card))
        {
            case "thutmose-debuff": ApplySunKingDebuff(item); return true;
            case "thutmose-kill": ResolveDeclaredSunKingKill(item); return true;
            case "图特摩斯三世": ApplySunKingAttack(item); return true;
            case "萨拉丁":
                if (!string.IsNullOrWhiteSpace(PublicTriggerDeclared(item, "moveTarget")))
                {
                    _ = TryMoveDeclaredPublicLegion(item, item.Controller,
                        PublicTriggerDeclared(item, "moveTarget"), PublicTriggerDeclared(item, "moveSlot"),
                        target => target.CardId == "S01-0212", requireAdjacent: false,
                        "所选对象已离场、不再是公开军团、不再是〈陵墓守卫〉或声明位置已失效",
                        target => $"萨拉丁使〈{target.Name}〉位移");
                    FinishStackItem(item); return true;
                }
                FinishStackItem(item); return true;
            case "齐格鲁德": if (player.Relic?.CardId == "S01-0317" || player.ExtraRelics.Any(relic => relic.CardId == "S01-0317")) AddTimedModifier(card, 1000, 0, State.TurnSerial, "齐格鲁德"); FinishStackItem(item); return true;
            default: return false;
        }
    }

    private bool TryResolveS1FactionDeath(L12StackItem item, L12CardInstance card)
    {
        var player = State.Players[item.Controller];
        if (TryResolveDrawDiscardSegment(item, card)) return true;
        if (TryResolveGraveToHandTrigger(item, card)) return true;
        if (TryResolveGraveLegionSummonTrigger(item, card)) return true;
        switch (AtomicFlowKey(item, card))
        {
            case "thutmose-debuff": ApplySunKingDebuff(item); return true;
            case "thutmose-kill": ResolveDeclaredSunKingKill(item); return true;
            case "图特摩斯三世": ApplySunKingAttack(item); return true;
            case "陵墓构造体":
                if (item.Data.TryGetValue("declaredCardIds", out var declaredGuards)
                    && item.Data.TryGetValue("declaredTargets", out var declaredGuardSlots))
                {
                    var guardIds = declaredGuards.Split('|', StringSplitOptions.RemoveEmptyEntries);
                    var slots = declaredGuardSlots.Split('|', StringSplitOptions.RemoveEmptyEntries);
                    var ownerTexts = item.Data.GetValueOrDefault("declaredGuardOwners", string.Empty)
                        .Split('|', StringSplitOptions.RemoveEmptyEntries);
                    for (var index = 0; index < Math.Min(guardIds.Length, slots.Length); index++)
                    {
                        var ownerIndex = index < ownerTexts.Length && int.TryParse(ownerTexts[index], out var parsedOwner)
                            && parsedOwner is >= 0 and <= 1 ? parsedOwner : item.Controller;
                        var owner = State.Players[ownerIndex];
                        if (owner.Graveyard.Any(candidate => candidate.InstanceId == guardIds[index]
                                && candidate.CardId == "S01-0212")
                            && EmptySlots(owner).Contains(slots[index], StringComparer.OrdinalIgnoreCase))
                            SummonFromAnyPrivateZone(owner, guardIds[index], slots[index],
                                tapped: true, presentationOwner: item);
                        else
                            AddEvent("effect-cancelled", item.Controller,
                                "陵墓构造体已声明的守卫或所有者位置失效；仅取消该对象", card);
                    }
                    FinishStackItem(item); return true;
                }
                var attachedIds = card.LastKnownAttachedCardIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
                BeginQueuedSummons(item, player.Graveyard.Where(candidate => candidate.CardId == "S01-0212" && attachedIds.Contains(candidate.InstanceId)).Select(candidate => candidate.InstanceId), tapped: true,
                    "陵墓构造体：选择陵墓守卫休整登场的位置"); return true;
            case "萨拉丁":
                if (item.Data.TryGetValue("declaredTargets", out var saladinDeclared))
                {
                    var selected = saladinDeclared.Split('|', StringSplitOptions.RemoveEmptyEntries);
                    if (selected.Length == 2)
                        _ = TryMoveDeclaredPublicLegion(item, item.Controller, selected[0], selected[1],
                            target => target.CardId == "S01-0212", requireAdjacent: false,
                            "所选对象已离场、不再是公开军团、不再是〈陵墓守卫〉或声明位置已失效",
                            target => $"萨拉丁使〈{target.Name}〉位移");
                    FinishStackItem(item); return true;
                }
                FinishStackItem(item); return true;
            case "图坦卡蒙":
            {
                var target = PublicTriggerDeclared(item, "recoverTarget");
                if (player.Graveyard.Any(candidate => candidate.InstanceId == target && CanEnterHandOrLibrary(candidate)
                        && candidate.CardId != "S01-0207" && L12StructuredCardRules.HasFaction(player, candidate, "taiyangcheng") && L12StructuredCardRules.CurrentCostAtMost(candidate, 4)))
                    MoveGraveToLibraryTop(player, target);
                else AddEvent("effect-cancelled", item.Controller, "图坦卡蒙已声明的墓地目标失效；效果取消", card);
                FinishStackItem(item); return true;
            }
            case "纳芙蒂蒂": if (player.Hand.Count < State.Players[OpposingLeader(item.Controller)].Hand.Count) { DamageMaster(OpposingLeader(item.Controller), 1, "纳芙蒂蒂阵亡效果"); HealMaster(item.Controller, 1, "纳芙蒂蒂阵亡效果", legionEffect: true); } FinishStackItem(item); return true;
            case "尼托克丽丝":
            {
                _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex,
                    PublicTriggerDeclared(item, "entryCard"), PublicTriggerDeclared(item, "entrySlot"),
                    tapped: false, presentationOwner: item);
                FinishStackItem(item); return true;
            }
            case "传奇的拉格纳":
                if (PublicTriggerDeclared(item, "mode") != "mode:use") { FinishStackItem(item); return true; }
                Draw(player, 1); PromptDiscard(item, item.Controller, 1, "传奇的拉格纳：抽牌后弃置1张手牌", "death-cycle-discard"); return true;
            case "无情者哈拉尔":
            {
                var target = PublicTriggerDeclared(item, "killTarget");
                if (DeclaredEnemyTarget(item.Controller, target, legion => legion.Troops <= 2000) is not null)
                    KillTarget(item, target, "被无情者哈拉尔阵亡效果击杀");
                else RecordTargetSettlementFailure(item, target,
                    "所选军团已离场、不再是军团或当前兵力已高于2000");
                FinishStackItem(item); return true;
            }
            case "勇士比约恩":
                if (item.Data.TryGetValue("declaredGraveOrder", out var declaredGraveOrder)
                    && item.Data.TryGetValue("declaredSlot", out var declaredBjornSlot))
                {
                    var costsPaid = item.Data.GetValueOrDefault("bjornCostsPrepaid") == "true";
                    if (!costsPaid)
                    {
                        var ordered = declaredGraveOrder.Split('|', StringSplitOptions.RemoveEmptyEntries)
                            .Select(id => player.Graveyard.FirstOrDefault(candidate => candidate.InstanceId == id
                                && CanEnterHandOrLibrary(candidate)))
                            .Where(candidate => candidate is not null).Cast<L12CardInstance>().ToArray();
                        if (ordered.Length == 4)
                        {
                            MoveGraveToLibraryBottom(player, ordered);
                            costsPaid = true;
                        }
                    }
                    if (costsPaid)
                    {
                        if (!EmptySlots(player).Contains(declaredBjornSlot, StringComparer.OrdinalIgnoreCase))
                            RecordTargetSettlementFailure(item, declaredBjornSlot,
                                "勇士比约恩已声明的休整登场位置不再为空；已支付的主宰伤害与墓地费用不返还");
                        else if (!TrySummonFromAnyPrivateZone(player, player.PlayerIndex, card.InstanceId,
                                     declaredBjornSlot, tapped: true, presentationOwner: item,
                                     allowResolvingSource: true))
                            RecordTargetSettlementFailure(item, card.InstanceId,
                                "勇士比约恩已离开可登场区域或位置在最终区域事务中失效；已支付的主宰伤害与墓地费用不返还");
                    }
                    FinishStackItem(item); return true;
                }
                AddEvent("effect-cancelled", item.Controller,
                    "勇士比约恩缺少公共墓地费用声明；效果不进入旧式补选流程", card);
                FinishStackItem(item); return true;
            case "奥拉夫二世":
                if (PublicTriggerDeclared(item, "mode") != "mode:use") { FinishStackItem(item); return true; }
                Draw(player, 2); PromptDiscard(item, item.Controller, 1, "奥拉夫二世：抽牌后弃置1张手牌", "death-cycle-discard"); return true;
            case "阿尔维达":
                if (item.Data.TryGetValue("declaredTargets", out var alvidaDeclared))
                {
                    if (!string.IsNullOrWhiteSpace(alvidaDeclared)) MoveGraveToHand(player, alvidaDeclared, item);
                    FinishStackItem(item); return true;
                }
                RecoverAsgard(item, 3, legionOnly: false); return true;
            case "血斧艾瑞克":
                if (item.Data.TryGetValue("declaredTargets", out var erikDeclared))
                {
                    var selected = erikDeclared.Split('|', StringSplitOptions.RemoveEmptyEntries);
                    if (selected.Length == 2)
                        _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex, selected[0], selected[1],
                            tapped: false, presentationOwner: item);
                    FinishStackItem(item); return true;
                }
                SummonAsgardFromGrave(item, 3); return true;
            default: return false;
        }
    }

    private bool TryResolveS1FactionAfterAttack(L12StackItem item, L12CardInstance card)
    {
        if (card.CardId != "S01-0311") return false;
        if (PublicTriggerDeclared(item, "mode") == "mode:use")
        {
            var player = State.Players[item.Controller];
            var source = FindOnField(player, item.SourceInstanceId, out _, out _);
            if (source is not null)
                ReadyCardByEffect(item.Controller, source, source, "古斯塔夫一世因进攻后效果转为活跃", item);
            else AddEvent("effect-cancelled", item.Controller,
                "古斯塔夫一世在结算时已不在战场；转为活跃段取消，已置底费用不恢复", card);
        }
        FinishStackItem(item); return true;
    }

    private void ResolveS1FactionAfterDamage(L12StackItem item)
    {
        if (item.SourceCardId != "S01-0308") { FinishStackItem(item); return; }
        var opponent = State.Players[OpposingLeader(item.Controller)];
        if (opponent.Hand.Count == 0) { FinishStackItem(item); return; }
        CreatePrompt(OpposingLeader(item.Controller), "discard", "血斧艾瑞克对主宰造成伤害：弃置1张手牌", opponent.Hand.Select(card => card.InstanceId), 1, 1,
            "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = "erik-discard" });
    }

    private bool TryContinueS1Faction(L12StackItem item, L12Prompt prompt, List<string> chosen, L12Command command)
    {
        var action = prompt.Data.GetValueOrDefault("action") ?? string.Empty;
        var player = State.Players[item.Controller]; var enemy = State.Players[OpposingLeader(item.Controller)]; var source = FindSource(item);
        switch (action)
        {
            case "thutmose-kill": if (chosen[0] != "skip") KillTarget(item, chosen[0], $"被{source?.Name}击杀"); FinishStackItem(item); return true;
            case "ramses-repeat":
            {
                var inheritsCounterProtection = source is not null
                    && L12StructuredCardRules.HasSummonTurnCounterTacticProtection(source, State.Round);
                var targets = chosen.Where(id => id != "skip")
                    .Select(id => FindOnField(player, id, out _, out _))
                    .OfType<L12CardInstance>().Where(target => HasImmediateEffect(target, "enter"))
                    .Select(target => (target, "拉美西斯二世再次发动的【登场时】效果")).ToArray();
                RegisterRamsesDelegateContinuation(item, targets, inheritsCounterProtection);
                FinishStackItem(item);
                return true;
            }
            case "horemheb-charge":
                if (chosen[0] != "skip" && source is not null)
                {
                    var target = DeclaredOwnLegionTarget(item.Controller, chosen[0]);
                    if (target is null)
                    {
                        RecordTargetSettlementFailure(item, chosen[0], "所选陵墓守卫已离场或不再是军团");
                        FinishStackItem(item);
                        return true;
                    }
                    RemoveFromField(player, target, true, "被霍列姆赫布弃置", leaveKind: L12FieldLeaveKind.Discard);
                    source.HasCharge = true;
                }
                FinishStackItem(item); return true;
            case "nefertiti-discard": MoveHandToGrave(State.Players[prompt.PlayerIndex], chosen[0], causedByEffect: true); FinishStackItem(item); return true;
            case "ankh-enter":
            {
                var target = DeclaredOwnLegionTarget(item.Controller, chosen[0]);
                if (target is not null) ApplyPlayerThisTurnTroopsModifier(target, 2000, item.Controller, "安卡神碑");
                FinishStackItem(item);
                return true;
            }
            case "ankh-ready-target": { var target = DeclaredOwnLegionTarget(item.Controller, chosen[0]); if (target is not null && target.CardId == "S01-0212" && source is not null) ReadyCardByEffect(item.Controller, source, target, $"{target.Name}因效果转为活跃", item); FinishStackItem(item); return true; }
            case "canopic-search":
            {
                var selected = player.Library.FirstOrDefault(candidate => candidate.InstanceId == chosen[0]
                    && candidate.Name.Contains("卡诺匹斯罐", StringComparison.Ordinal));
                if (selected is null)
                {
                    RecordTargetSettlementFailure(item, chosen[0], "所选卡诺匹斯罐已离开牌库或不再符合检索条件");
                    ShuffleLibrary(player, "卡诺匹斯箱检索对象失效");
                    FinishStackItem(item);
                    return true;
                }
                player.Library.Remove(selected);
                PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                    $"卡诺匹斯箱展示〈{selected.Name}〉并加入手牌", $"{selected.Name}因效果加入手牌",
                    "S01-0216", "search-hit");
                ShuffleLibrary(player, "卡诺匹斯箱检索结算");
                FinishStackItem(item); return true;
            }
            case "canopic-one":
            {
                var target = DeclaredOwnLegionTarget(item.Controller, chosen[0]); if (target is not null) { AddTimedModifier(target, 2000, 0, State.TurnSerial, "卡诺匹斯罐 一"); GrantStrongAttack(target); }
                if (source is not null) DiscardRelic(player, source); FinishStackItem(item); return true;
            }
            case "canopic-four":
                foreach (var id in chosen.Where(id => id != "skip")) { var target = FindOnField(player, id, out _, out _); if (target is not null) GrantImmortalUntilNextTurnStart(target, item.Controller); }
                if (source is not null) DiscardRelic(player, source); FinishStackItem(item); return true;
            case "oddr-draw":
                if (chosen[0] == "yes")
                {
                    if (!PayMasterDamageCostAndCanContinue(item.Controller, 1, "神箭奥德尔登场效果")) return true;
                    Draw(player, 1);
                }
                FinishStackItem(item); return true;
            case "egil-pay":
                if (chosen[0] == "no") { FinishStackItem(item); return true; }
                if (!PayMasterDamageCostAndCanContinue(item.Controller, 1, "夺命诗人埃吉尔效果")) return true;
                Mill(player, 2, "夺命诗人埃吉尔");
                PromptEnemyByTroops(item, "egil-debuff", "选择对方1张军团，本回合兵力-2000", int.MaxValue, false,
                    new("夺命诗人埃吉尔",
                        "〈夺命诗人埃吉尔〉已令我方主宰受到1点伤害，并弃置我方牌库顶部2张牌。现在必须选择对方1张军团，使其本回合兵力-2000；无论目标结算是否成功，已经处理的主宰伤害与牌库弃置都不会返还。",
                        "请选择1张对方军团，使其本回合兵力-2000。",
                        L12PromptWaitingAction.TargetSelection),
                    "结算时若所选对象仍位于对方战场且仍是军团，使其本回合兵力-2000；否则目标效果失败，已经处理的主宰伤害与牌库弃置不会返还。");
                return true;
            case "egil-debuff": { var target = DeclaredEnemyTarget(item.Controller, chosen[0]); if (target is not null) ApplyPlayerThisTurnTroopsModifier(target, -2000, OpposingLeader(item.Controller), "夺命诗人埃吉尔"); else RecordTargetSettlementFailure(item, chosen[0], "所选对方军团已离场或不再是军团"); FinishStackItem(item); return true; }
            case "gram-bottom":
                if (chosen[0] != "skip") ReturnEnemyFieldToLibraryBottom(item.Controller, chosen[0]);
                FinishStackItem(item); return true;
            case "faction-search-pick": CompleteFactionTopSearch(item, chosen); return true;
            case "faction-search-order": CompleteFactionSearchOrder(item, command.BottomCardInstanceIds ?? chosen); return true;
            case "festival-hand": ContinuePharaohFestivalHand(item, chosen[0]); return true;
            case "festival-grave": ContinuePharaohFestivalGrave(item, chosen[0]); return true;
            case "festival-bottom-order": CompletePharaohFestivalOrder(item, command.BottomCardInstanceIds ?? chosen); return true;
            case "faction-summon-slot": SummonFromAnyPrivateZone(player, item.Data["faction-summon"], chosen[0],
                tapped: false, presentationOwner: item); FinishStackItem(item); return true;
            case "death-cycle-discard": MoveHandToGrave(player, chosen[0], causedByEffect: true,
                FindSource(item) ?? item.SourceSnapshot); FinishStackItem(item); return true;
            case "recover-asgard": if (chosen[0] != "skip") MoveGraveToHand(player, chosen[0], item); FinishStackItem(item); return true;
            case "summon-asgard":
            {
                if (chosen[0] == "skip")
                {
                    FinishStackItem(item);
                    return true;
                }
                item.Data["faction-summon"] = chosen[0];
                var selected = player.Graveyard.FirstOrDefault(card => card.InstanceId == chosen[0]);
                var selectedName = selected?.Name ?? "所选军团";
                var sourceName = FindSource(item)?.Name ?? item.SourceName ?? "军团登场效果";
                var slots = EmptySlots(player).ToArray();
                PromptFirstEmptySlot(item, "faction-summon-slot", "选择军团活跃登场的位置",
                    new(sourceName,
                        $"你已经选择墓地中的〈{selectedName}〉作为登场对象。现在需要为其选择我方战场的合法空位；若该军团或所选空位在结算时失效，本次登场失败，不覆盖其他军团，也不会改选。",
                        "请选择1个当前合法的空位，使所选军团活跃登场。",
                        L12PromptWaitingAction.PositionSelection,
                        slots.ToDictionary(slot => slot,
                            _ => $"尝试使〈{selectedName}〉在所选空位活跃登场；若结算时失效，则不覆盖、不改选。",
                            StringComparer.OrdinalIgnoreCase)));
                return true;
            }
            case "erik-discard": MoveHandToGrave(State.Players[prompt.PlayerIndex], chosen[0], causedByEffect: true); FinishStackItem(item); return true;
            case "queued-summon-slot": CompleteQueuedSummon(item, chosen[0]); return true;
            case "mengpo-silence": { var target = DeclaredEnemyTarget(item.Controller, chosen[0]); if (target is not null) target.SuppressDeathUntilTurn = State.TurnSerial; else RecordTargetSettlementFailure(item, chosen[0], "所选对方军团已离场或不再是军团"); if (player.Hand.Count <= 5) Draw(player, 1); FinishStackItem(item); return true; }
            case "sun-bottom": ReturnEnemyFieldToLibraryBottom(item.Controller, chosen[0]); FinishStackItem(item); return true;
            case "medjed-debuff": { var target = DeclaredEnemyTarget(item.Controller, chosen[0]); if (target is not null) AddTimedModifier(target, -1000, 0, State.TurnSerial, "梅杰德"); else RecordTargetSettlementFailure(item, chosen[0], "所选对方军团已离场或不再是军团"); FinishStackItem(item); return true; }
            default: return false;
        }
    }

    private CommandResult? TryBeginS1FactionActiveAbility(int playerIndex, L12CardInstance source, string ability)
    {
        if (!GetS1FactionAbilities(source.CardId).Any(entry => entry.Id == ability)) return null;
        var player = State.Players[playerIndex];
        var enemy = State.Players[OpposingLeader(playerIndex)];
        if (TryBeginPublicActiveDeclaration(playerIndex, source, ability) is { } publicDeclaration)
            return publicDeclaration;
        if (EvaluateSingleActiveSelection(player, source, ability) is { } selection)
            return BeginSingleActiveSelection(playerIndex, source, ability, selection);
        string[] choices;
        switch (ability)
        {
            case "ankhReady" or "ankhDraw" when source.CardId == "S01-0215" && source.Tapped:
                return CommandResult.Reject("安卡神碑已经休整，需先因其他效果转为活跃");
            case "mengpoSilence":
                choices = PublicLegions(enemy).Select(card => card.InstanceId).ToArray();
                return BeginPendingActivation(playerIndex, source, ability, choices,
                    "孟婆：选择对方最多1张军团，本回合失去「阵亡时」效果", min: 0, max: 1);
            case "ankhReady":
                if (player.Hand.Count == 0
                    || !PublicLegions(player).Any(card => card.CardId == "S01-0212" && CanReadyCardByEffect(card)))
                    return CommandResult.Reject("需要我方存在休整的陵墓守卫，且手牌中有1张可弃置卡牌");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep
                    {
                        Kind = "active-target", Text = "安卡神碑：选择我方1张休整的陵墓守卫",
                        ValidChoices = PublicLegions(player).Where(card => card.CardId == "S01-0212" && CanReadyCardByEffect(card)).Select(card => card.InstanceId).ToList(),
                        IsResponsePresentationTarget = true,
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "card", Text = "安卡神碑：选择弃置的1张手牌",
                        ValidChoices = player.Hand.Select(card => card.InstanceId).ToList(),
                        IsCostSelection = true,
                    },
                ]);
            case "gramDamage":
                var gramCandidates = player.Graveyard.Where(card => card.CardType == "legion"
                    && L12StructuredCardRules.HasFaction(player, card, "asgard")
                    && CanEnterHandOrLibrary(card)).ToArray();
                if (gramCandidates.Sum(card =>
                        L12StructuredCardRules.StarterGraveFactionLegionCopies(player, card, "asgard")) < 4)
                    return CommandResult.Reject("墓地没有可合法返回牌库底部、合计视为4张的【阿斯加德】军团");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    GraveCostSelectionStep(player,
                        "神剑格拉墨：依次选择返回牌库底部、合计视为4张的阿斯加德军团",
                        "graveOrder", gramCandidates, required: 4, faction: "asgard", legionOnly: true),
                ]);
            case "valhallaKill":
            {
                var graveChoices = player.Graveyard.Where(CanEnterHandOrLibrary).ToArray();
                if (graveChoices.Sum(L12StructuredCardRules.StarterGraveCardCopies) < 2)
                    return CommandResult.Reject("墓地卡牌合计需能视为2张");
                var lowTargets = PublicLegions(enemy).Where(card => card.Troops <= 1000).Select(card => card.InstanceId).ToList();
                var broadTargets = PublicLegions(enemy).Where(card => card.Troops <= 5000).Select(card => card.InstanceId).ToList();
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    GraveCostSelectionStep(player, "英灵殿：依次选择合计视为2张、返回牌库底部的墓地卡牌",
                        "graveCost", graveChoices, required: 2),
                    new L12ActivationSelectionStep
                    {
                        Kind = "enemy-unselected-required", Text = "英灵殿：选择对方1张兵力不高于1000的军团",
                        ValidChoices = lowTargets.Count == 0 ? ["mode:none"] : lowTargets, MinChoose = 1, MaxChoose = 1,
                        IsResponsePresentationTarget = true,
                        ChoiceLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["mode:none"] = "没有合法目标，继续结算",
                        },
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "enemy-unselected-required", Text = "英灵殿：选择另一张兵力不高于5000的军团",
                        ValidChoices = broadTargets.Count == 0 ? ["mode:none"] : broadTargets, MinChoose = 1, MaxChoose = 1,
                        IsResponsePresentationTarget = true,
                        ChoiceLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["mode:none"] = "没有其他合法目标，继续结算",
                        },
                    },
                ]);
            }
            case "valkyrieRecover":
            {
                var graveChoices = player.Graveyard.Where(CanEnterHandOrLibrary).Select(card => card.InstanceId).ToList();
                if (graveChoices.Count < 2) return CommandResult.Reject("墓地需要至少2张可处理的卡牌");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep
                    {
                        Kind = "card", Text = "瓦尔基里：选择墓地2张牌",
                        ValidChoices = graveChoices, MinChoose = 2, MaxChoose = 2,
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "declared-card", Text = "瓦尔基里：选择其中1张加入手牌，另1张返回牌库底部",
                        ValidChoices = graveChoices, MinChoose = 1, MaxChoose = 1,
                    },
                ]);
            }
            case "medjedDebuff":
            {
                var targets = PublicLegions(enemy).Select(card => card.InstanceId).ToList();
                var strongGuards = PublicLegions(player)
                    .Where(card => card.CardId == "S01-0212" && !card.Tapped
                        && ActiveResourceCountExcluding(player, [card.InstanceId]) >= 1)
                    .Select(card => card.InstanceId).ToList();
                var modes = new List<string>();
                if (ActiveResourceCount(player) >= 1) modes.Add("mode:normal");
                if (strongGuards.Count > 0) modes.Add("mode:strong");
                if (modes.Count == 0) return CommandResult.Reject("需要1份可用资源；若要使目标兵力-3000，还需额外休整1张活跃〈陵墓守卫〉");
                return BeginPendingActivationSequence(playerIndex, source, ability,
                [
                    new L12ActivationSelectionStep
                    {
                        Kind = "option", Text = "梅杰德：消耗1士气，使对方1张军团本回合兵力-1000；若额外休整我方1张〈陵墓守卫〉，则改为兵力-3000",
                        ValidChoices = modes, MinChoose = 1, MaxChoose = 1,
                        ChoiceLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        {
                            ["mode:normal"] = "消耗1士气：对方1张军团本回合兵力-1000",
                            ["mode:strong"] = "消耗1士气并额外休整1张活跃〈陵墓守卫〉：对方1张军团本回合兵力-3000",
                        },
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "active-target", Text = "梅杰德：选择额外休整的1张活跃〈陵墓守卫〉",
                        ValidChoices = strongGuards, MinChoose = 1, MaxChoose = 1,
                        RequiredDeclaredChoice = "mode:strong",
                        IsCostSelection = true,
                        IsResponsePresentationTarget = false,
                    },
                    new L12ActivationSelectionStep
                    {
                        Kind = "active-target", Text = "梅杰德：选择本回合降低兵力的对方军团",
                        ValidChoices = targets, MinChoose = 1, MaxChoose = 1,
                        IsResponsePresentationTarget = true,
                    },
                ]);
            }
            default:
                return CommitActiveAbility(playerIndex, source, ability, null);
        }
    }

    private CommandResult? TryCommitS1FactionActiveAbility(int playerIndex, L12CardInstance source, string ability, string? target, string onceKey, bool? useTombGuards,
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
            case "cleopatraGuard" when source.CardId == "S01-0214":
            {
                var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var guard = declared.Length == 3
                    ? player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[0] && card.CardId == "S01-0212")
                    : null;
                var battlefield = declared.Length == 3 ? ParseEffectEntryBattlefieldChoice(declared[1]) : null;
                var (row, slot) = declared.Length == 3 ? ParseSlot(declared[2]) : (-1, -1);
                if (source.Tapped || guard is null || battlefield != playerIndex
                    || row is < 0 or > 1 || (uint)slot >= (uint)BoardColumns || player.Field[row][slot] is not null)
                    return CommandResult.Reject("需要活跃的克利奥帕特拉七世及完整、合法的陵墓守卫登场声明");
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要1张活跃士气");
                source.Tapped = true;
                break;
            }
            case "sunGuard" when source.CardId == "S01-02C1":
            {
                var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var guard = declared.Length == 3
                    ? player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[0] && card.CardId == "S01-0212")
                    : null;
                var battlefield = declared.Length == 3 ? ParseEffectEntryBattlefieldChoice(declared[1]) : null;
                var (row, slot) = declared.Length == 3 ? ParseSlot(declared[2]) : (-1, -1);
                if (guard is null || battlefield != playerIndex || row is < 0 or > 1 || (uint)slot >= (uint)BoardColumns
                    || player.Field[row][slot] is not null)
                    return CommandResult.Reject("太阳城阵营效果选择的陵墓守卫或登场位置已失效");
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要2张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            }
            case "sunDraw" when source.CardId == "S01-02C1": if (player.Hand.Count > 3 || !ConsumeMorale(1)) return CommandResult.Reject("手牌需不高于3张，且需要1张活跃士气"); RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "asgardDraw" when source.CardId == "S01-03C1":
            {
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要2张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            }
            case "alvidaSummon" when source.CardId == "S01-0307":
            {
                var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var legion = declared.Length == 3
                    ? player.Hand.FirstOrDefault(card => card.InstanceId == declared[0]
                        && card.CardType == "legion" && card.DisasterLevel == 2
                        && CanSummonLegionFromHand(player, card))
                    : null;
                var battlefield = declared.Length == 3 ? ParseEffectEntryBattlefieldChoice(declared[1]) : null;
                var (row, slot) = declared.Length == 3 ? ParseSlot(declared[2]) : (-1, -1);
                var occupant = row is >= 0 and <= 1 && slot is >= 0 and <= 2 ? player.Field[row][slot] : null;
                if (legion is null || battlefield != playerIndex || row is < 0 or > 1 || (uint)slot >= (uint)BoardColumns
                    || occupant is not null && occupant.InstanceId != source.InstanceId)
                    return CommandResult.Reject("阿尔维达声明的军团或登场位置已失效");
                if (!RemoveFromField(player, source, true, "被主动效果弃置", leaveKind: L12FieldLeaveKind.Discard))
                    return CommandResult.Reject("阿尔维达已不在战场，无法支付弃置费用");
                break;
            }
            case "olgaDebuff" when source.CardId == "S01-0314":
                if (string.IsNullOrWhiteSpace(target)
                    ? EvaluateSingleActiveSelection(player, source, ability)!.Choices.Length != 0
                    : !IsEnemyTargetLegal(playerIndex, target, card => FindOnField(State.Players[OpposingLeader(playerIndex)], card.InstanceId, out var row, out _) is not null && row == 0))
                    return CommandResult.Reject("目标不再合法");
                if (!RemoveFromField(player, source, true, "被主动效果弃置", leaveKind: L12FieldLeaveKind.Discard))
                    return CommandResult.Reject("无法弃置来源军团支付费用");
                break;
            case "gramReady" when source.CardId == "S01-0317": if (!source.Tapped || !ConsumeMorale(2)) return CommandResult.Reject("神剑格拉墨需为休整，且需要2张活跃士气"); break;
            case "palaceReward" when source.CardId == "S01-01D1": if (player.ReturnedMoraleThisTurn <= 1) return CommandResult.Reject("本回合返还士气需高于1张"); RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "palaceExchange" when source.CardId == "S01-01D1":
            {
                var values = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var enemyId = PublicDeclaredEnemyId(target);
                var declared = DeclaredEnemyTarget(playerIndex, enemyId);
                var noRevive = values.Length == 2 && values[0] == "mode:none";
                var revive = values.Length == 4
                    ? player.Graveyard.FirstOrDefault(card => card.InstanceId == values[0]
                        && card.CardType == "legion" && L12StructuredCardRules.HasFaction(player, card, "tianting"))
                    : null;
                if (source.Tapped || declared is null || !noRevive && (revive is null
                        || !declared.HasPrintedCost || !L12StructuredCardRules.CurrentCostAtMost(revive, declared.CurrentCost)
                        || !IsDeclaredEntrySlotLegal(player, revive, values[1], values[2])))
                    return CommandResult.Reject("凌霄宝殿的敌方目标或登场声明已失效");
                var paid = declared.CurrentCost;
                if (!declared.HasPrintedCost || paid < 0 || paid > 0 && !returnMoralePrepaid && !ReturnMorale(player, paid))
                    return CommandResult.Reject("士气不足以支付所选目标费用");
                RestMasterOrCity(player, source);
                break;
            }
            case "mengpoSilence" when source.CardId == "S01-01M2":
                if (!string.IsNullOrWhiteSpace(target) && DeclaredEnemyTarget(playerIndex, target) is null)
                    return CommandResult.Reject("目标不再合法");
                if (!returnMoralePrepaid && !ReturnMorale(player, 1)) return CommandResult.Reject("需要返还1张士气"); RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "mengpoMorale" when source.CardId == "S01-01M2":
            {
                var discard = player.Hand.FirstOrDefault(card => card.InstanceId == target);
                if (player.Morale.Count >= State.Players[OpposingLeader(playerIndex)].Morale.Count || discard is null)
                    return CommandResult.Reject("士气需少于对方，且声明的弃牌费用必须保持合法");
                MoveHandToGrave(player, discard.InstanceId, causedByEffect: false, source);
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            }
            case "sunTopThree" or "sunBottomEnemy" when source.CardId == "S01-02D1":
                if (ability == "sunTopThree" && target != "mode:none"
                    && !player.Graveyard.Any(card => card.InstanceId == target
                        && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")
                        && CanEnterHandOrLibrary(card)))
                    return CommandResult.Reject("众神之乡声明的墓地回收目标已失效");
                if (ability == "sunBottomEnemy" && DeclaredEnemyTarget(playerIndex, target,
                        card => card.Troops <= 4000 && !L12SpecialDeckRules.IsDerivedSpecialCard(card)) is null)
                    return CommandResult.Reject("目标不再合法");
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要2张活跃士气"); RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "ankhReady" when source.CardId == "S01-0215":
            {
                var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var guard = declared.Length == 2 ? PublicLegions(player).FirstOrDefault(card => card.InstanceId == declared[0]
                    && card.CardId == "S01-0212" && CanReadyCardByEffect(card)) : null;
                var discard = declared.Length == 2 ? player.Hand.FirstOrDefault(card => card.InstanceId == declared[1]) : null;
                if (source.Tapped || guard is null || discard is null) return CommandResult.Reject("安卡神碑的目标或弃牌费用已不合法");
                source.Tapped = true;
                MoveHandToGrave(player, discard.InstanceId, causedByEffect: false);
                break;
            }
            case "ankhDraw" when source.CardId == "S01-0215":
            {
                var guard = PublicLegions(player).FirstOrDefault(card => card.InstanceId == target && card.CardId == "S01-0212" && !card.Tapped);
                if (source.Tapped || guard is null) return CommandResult.Reject("需要活跃的安卡神碑与陵墓守卫");
                source.Tapped = true;
                RestForActiveCost(guard);
                break;
            }
            case "gramDamage" when source.CardId == "S01-0317":
            {
                var ids = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var representation = ids.SingleOrDefault(id => id.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase));
                var cardIds = ids.Where(id => !id.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase)).ToArray();
                var cards = cardIds.Select(id => player.Graveyard.FirstOrDefault(card => card.InstanceId == id
                    && card.CardType == "legion" && L12StructuredCardRules.HasFaction(player, card, "asgard")
                    && CanEnterHandOrLibrary(card))).ToArray();
                if (source.Tapped || cards.Any(card => card is null)
                    || cardIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != cardIds.Length
                    || !L12StructuredCardRules.IsExactGraveFactionRepresentation(player,
                        cards.Cast<L12CardInstance>().ToArray(), representation, "asgard", 4, legionOnly: true))
                    return CommandResult.Reject("需要活跃的神剑格拉墨与可视为合计4张的墓地阿斯加德军团");
                source.Tapped = true;
                MoveGraveToLibraryBottom(player, cards.Cast<L12CardInstance>());
                break;
            }
            case "isisCanopic" when source.CardId == "S01-02M1":
            {
                var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var guards = declared.Take(3).Select(id => PublicLegions(player)
                    .FirstOrDefault(card => card.InstanceId == id && card.CardId == "S01-0212")).ToArray();
                var canopic = declared.Length == 5 ? player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[3]
                    && card.Name.Contains("卡诺匹斯", StringComparison.Ordinal) && card.CardType == "artifact"
                    && !CanopicRelicIsPresent(player, card.CardId)) : null;
                if (declared.Length != 5 || guards.Length != 3 || guards.Any(card => card is null)
                    || declared.Take(3).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 3 || canopic is null
                    || declared[4] is not ("mode:draw" or "mode:heal"))
                    return CommandResult.Reject("伊西斯选择的陵墓守卫、卡诺匹斯圣物或奖励选项已失效");
                foreach (var guard in guards)
                    RemoveFromField(player, guard!, true, "作为伊西斯主宰效果的发动费用弃置",
                        leaveKind: L12FieldLeaveKind.Discard);
                break;
            }
            case "medjedDebuff" when source.CardId == "S01-02M3":
            {
                var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var strong = declared.FirstOrDefault() == "mode:strong";
                var targetId = declared.LastOrDefault();
                var enemyTarget = DeclaredEnemyTarget(playerIndex, targetId);
                var guard = strong && declared.Length == 3
                    ? PublicLegions(player).FirstOrDefault(card => card.InstanceId == declared[1]
                        && card.CardId == "S01-0212" && !card.Tapped)
                    : null;
                if (declared.FirstOrDefault() is not ("mode:normal" or "mode:strong") || enemyTarget is null
                    || strong && guard is null)
                    return CommandResult.Reject("梅杰德选择的效果、陵墓守卫或目标不再合法");
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要1张可用资源");
                if (guard is not null) RestForActiveCost(guard);
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            }
            case "valhallaDiscount" when source.CardId == "S01-03D1":
                if (!CanPayMasterDamageCost(player, 1)) return CommandResult.Reject("主宰血量不足");
                if (!PayMasterDamageCostAndCanContinue(playerIndex, 1, "英灵殿费用减免")) return CommandResult.Ok();
                RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "valhallaRecover" when source.CardId == "S01-03D1":
                if (target != "mode:none" && !player.Graveyard.Any(card => card.InstanceId == target
                        && L12StructuredCardRules.HasFaction(player, card, "asgard")
                        && CanEnterHandOrLibrary(card)))
                    return CommandResult.Reject("英灵殿声明的墓地回收目标已失效");
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要2张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "valhallaKill" when source.CardId == "S01-03D1":
            {
                var ids = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                if (source.Tapped || !L12StructuredCardRules.TryResolveGraveCostDeclaration(player, ids,
                        2, string.Empty, legionOnly: false, out var graveCards, out var representation))
                    return CommandResult.Reject("英灵殿需为活跃并完成合计2张墓地费用声明");
                var targetIds = ids.Where(id => !graveCards.Any(card => card.InstanceId == id)
                    && !id.Equals(representation, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (targetIds.Length != 2) return CommandResult.Reject("英灵殿需完成两个击杀目标声明");
                var lowTarget = targetIds[0] == "mode:none" ? null : DeclaredEnemyTarget(playerIndex, targetIds[0], card => card.Troops <= 1000);
                var broadTarget = targetIds[1] == "mode:none" ? null : DeclaredEnemyTarget(playerIndex, targetIds[1], card => card.Troops <= 5000);
                if (targetIds[0] != "mode:none" && lowTarget is null || targetIds[1] != "mode:none" && broadTarget is null
                    || lowTarget is not null && broadTarget?.InstanceId == lowTarget.InstanceId)
                    return CommandResult.Reject("英灵殿声明的击杀目标不再合法");
                if (lowTarget is null && PublicLegions(State.Players[OpposingLeader(playerIndex)]).Any(card => card.Troops <= 1000)
                    || broadTarget is null && PublicLegions(State.Players[OpposingLeader(playerIndex)]).Any(card => card.Troops <= 5000 && card.InstanceId != lowTarget?.InstanceId))
                    return CommandResult.Reject("仍存在必须选择的合法击杀目标");
                RestMasterOrCity(player, source);
                MoveGraveToLibraryBottom(player, graveCards);
                break;
            }
            case "valkyrieRecover" when source.CardId == "S01-03M1":
            {
                var ids = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                if (ids.Length != 3 || !CanPayMasterDamageCost(player, 1) || ActiveResourceCount(player) < 1)
                    return CommandResult.Reject("需要完成墓地选择、1张活跃士气且主宰血量至少为1");
                var pair = ids.Take(2).Select(id => player.Graveyard.FirstOrDefault(card => card.InstanceId == id && CanEnterHandOrLibrary(card))).ToArray();
                if (pair.Any(card => card is null) || pair.Select(card => card!.InstanceId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 2
                    || !ids.Take(2).Contains(ids[2], StringComparer.OrdinalIgnoreCase))
                    return CommandResult.Reject("瓦尔基里声明的墓地卡牌不再合法");
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要1张活跃士气");
                if (!PayMasterDamageCostAndCanContinue(playerIndex, 1, "瓦尔基里主宰效果")) return CommandResult.Ok();
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            }
            case "lokiCycle" when source.CardId == "S01-03M2":
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要1张活跃士气"); RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "lokiHeal" when source.CardId == "S01-03M2":
            {
                var ids = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                if (!ValidateFixedGraveEffectDeclaration(player, ids, 2))
                    return CommandResult.Reject("洛基声明的墓地回库对象已失效");
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要1张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            }
            case "yomiDiscount" when source.CardId == "S01-04D1": RecordLimitedActiveAbilityUse(player, source, ability); break;
            case "yomiSweep" when source.CardId == "S01-04D1":
            {
                var ids = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                bool ValidTarget(string id, int maximum) => id == "mode:none"
                    || DeclaredEnemyTarget(playerIndex, id, card => L12StructuredCardRules.ProjectedCurrentCostAtMost(card, -1, maximum)) is not null;
                if (ids.Length != 2 || !ValidTarget(ids[0], 3) || !ValidTarget(ids[1], 1)
                    || ids[0] != "mode:none" && ids[0].Equals(ids[1], StringComparison.OrdinalIgnoreCase))
                    return CommandResult.Reject("黄泉之门的公开击杀目标声明已失效");
                if (!ConsumeMorale(2)) return CommandResult.Reject("需要2张活跃士气");
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            }
            case "yomiRecover" when source.CardId == "S01-04D1":
                if (source.Tapped || string.IsNullOrWhiteSpace(target)
                    || !player.Graveyard.Any(card => card.InstanceId == target
                        && L12StructuredCardRules.HasFaction(player, card, "gaotianyuan")
                        && CanEnterHandOrLibrary(card)))
                    return CommandResult.Reject("黄泉之门必须为活跃状态且墓地目标需保持合法");
                RestMasterOrCity(player, source);
                break;
            case "amaterasuKill" when source.CardId == "S01-04M1":
            {
                var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var debuff = declared.Length == 2 ? DeclaredEnemyTarget(playerIndex, declared[0]) : null;
                var kill = declared.Length == 2 && declared[1] != "mode:none"
                    ? DeclaredEnemyTarget(playerIndex, declared[1], card => L12StructuredCardRules.ProjectedCurrentCostAtMost(card,
                        card.InstanceId == debuff?.InstanceId ? -1 : 0, 0))
                    : null;
                var hasRequiredKill = debuff is not null && PublicLegions(State.Players[OpposingLeader(playerIndex)])
                    .Any(card => L12StructuredCardRules.ProjectedCurrentCostAtMost(card,
                        card.InstanceId == debuff.InstanceId ? -1 : 0, 0));
                if (debuff is null || kill is null
                    && (declared[1] != "mode:none" || hasRequiredKill))
                    return CommandResult.Reject("天照大神声明的费用降低或击杀目标已失效");
                if (!ConsumeMorale(1)) return CommandResult.Reject("需要1张活跃士气"); RecordLimitedActiveAbilityUse(player, source, ability); break;
            }
            case "amaterasuReady" when source.CardId == "S01-04M1":
            {
                var declared = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
                var discard = declared.Length > 0
                    ? player.Hand.FirstOrDefault(card => card.InstanceId == declared[0])
                    : null;
                if (discard is null) return CommandResult.Reject("声明的弃牌费用已失效");
                MoveHandToGrave(player, discard.InstanceId, causedByEffect: false, source);
                RecordLimitedActiveAbilityUse(player, source, ability);
                break;
            }
            default: return null;
        }
        var data = new Dictionary<string, string> { ["ability"] = ability };
        if (!string.IsNullOrWhiteSpace(target)) data["target"] = target;
        if (ability == "palaceExchange" && DeclaredEnemyTarget(playerIndex, PublicDeclaredEnemyId(target)) is { } palaceTarget)
        {
            var values = target!.Split('|', StringSplitOptions.RemoveEmptyEntries);
            data["target"] = palaceTarget.InstanceId;
            data["paid"] = palaceTarget.CurrentCost.ToString();
            if (values.Length == 4)
            {
                data["entryCard"] = values[0];
                data["entryBattlefield"] = values[1];
                data["entrySlot"] = values[2];
            }
        }
        if (ability == "palaceReward")
        {
            foreach (var pair in CompositeFirstSegmentData("active:S01-01D1:palaceReward",
                         new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                data[pair.Key] = pair.Value;
        }
        if (ability == "palaceExchange")
        {
            var values = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var declared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["enemyTarget"] = [data.GetValueOrDefault("target", string.Empty)],
                ["reviveMode"] = [values.Length == 4 ? "mode:revive" : "mode:none"],
            };
            if (values.Length == 4)
            {
                declared["entryCard"] = [values[0]];
                declared["entryBattlefield"] = [values[1]];
                declared["entrySlot"] = [values[2]];
            }
            foreach (var pair in CompositeFirstSegmentData("active:S01-01D1:palaceExchange", declared))
                data[pair.Key] = pair.Value;
        }
        if (ability is "sunTopThree" or "valhallaRecover")
        {
            var recover = target ?? "mode:none";
            var declared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["recoverMode"] = [recover == "mode:none" ? "mode:none" : "mode:recover"],
                ["graveCard"] = [recover],
            };
            var plan = ability == "sunTopThree"
                ? "active:S01-02D1:sunTopThree"
                : "active:S01-03D1:valhallaRecover";
            foreach (var pair in CompositeFirstSegmentData(plan, declared)) data[pair.Key] = pair.Value;
        }
        if (ability == "yomiSweep" && target is not null)
        {
            var values = target.Split('|', StringSplitOptions.RemoveEmptyEntries);
            data["compositePlan"] = "active:S01-04D1:yomiSweep";
            data["compositeSegment"] = "0";
            data["atomicFlow"] = "yomi-draw";
            data["atomicContinuation"] = "true";
            data["declared:kill3Target"] = values[0];
            data["declared:kill1Target"] = values[1];
        }
        if (ability is "amaterasuKill" or "amaterasuReady")
        {
            var values = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var declared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var plan = $"active:S01-04M1:{ability}";
            if (ability == "amaterasuKill")
            {
                declared["debuffTarget"] = [values[0]];
                declared["killTarget"] = [values[1]];
            }
            else
            {
                declared["discardCost"] = [values[0]];
                declared["moraleTargets"] = [.. values.Skip(1)];
            }
            foreach (var pair in CompositeFirstSegmentData(plan, declared)) data[pair.Key] = pair.Value;
        }
        if (ability == "lokiCycle")
        {
            foreach (var pair in CompositeFirstSegmentData("active:S01-03M2:lokiCycle",
                         new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                data[pair.Key] = pair.Value;
        }
        if (ability == "valhallaKill")
        {
            var values = (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var movedCostIds = values.Where(id => player.Library.Any(card => card.InstanceId == id))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var targets = values.Where(id => !movedCostIds.Contains(id)
                    && !id.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase)).ToArray();
            var declared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["lowTarget"] = [targets[0]],
                ["broadTarget"] = [targets[1]],
            };
            foreach (var pair in CompositeFirstSegmentData("active:S01-03D1:valhallaKill", declared))
                data[pair.Key] = pair.Value;
        }
        if (ability is "ankhReady" or "ankhDraw")
        {
            var plan = $"active:S01-0215:{ability}";
            foreach (var pair in CompositeFirstSegmentData(plan,
                         new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                data[pair.Key] = pair.Value;
        }
        if (ability == "gramDamage")
        {
            foreach (var pair in CompositeFirstSegmentData("active:S01-0317:gramDamage",
                         new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)))
                data[pair.Key] = pair.Value;
        }
        if (ability == "yomiRecover")
        {
            var declared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["graveCard"] = string.IsNullOrWhiteSpace(target) ? [] : [target],
            };
            foreach (var pair in CompositeFirstSegmentData("active:S01-04D1:yomiRecover", declared))
                data[pair.Key] = pair.Value;
        }
        if (ability == "isisCanopic")
            DeclarePresentationBranch(data, "isis-reward-choice", "rewardMode",
                (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(4));
        else if (ability == "medjedDebuff")
            DeclarePresentationBranch(data, "medjed-debuff", "mode",
                (target ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault());
        PushEffect(playerIndex, source, "active", "主动效果", data: data); return CommandResult.Ok();
    }

    private bool TryResolveS1FactionActive(L12StackItem item, L12CardInstance? source, string ability)
    {
        var player = State.Players[item.Controller];
        var settlementSource = source ?? item.SourceSnapshot
            ?? CreatePlayerCard(item.SourceCardId, item.SourceInstanceId, item.Controller);
        if (TryResolveDrawDiscardSegment(item, settlementSource)) return true;
        switch (ability)
        {
            case "cleopatraGuard":
            {
                var declared = item.Data.GetValueOrDefault("target", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var guardId = declared.ElementAtOrDefault(0);
                var slot = declared.ElementAtOrDefault(2);
                var guard = player.Graveyard.FirstOrDefault(card => card.InstanceId == guardId
                    && card.CardId == "S01-0212");
                if (declared.Length != 3 || ParseEffectEntryBattlefieldChoice(declared[1]) != item.Controller
                    || guard is null)
                    RecordTargetSettlementFailure(item, guardId,
                        "所选〈陵墓守卫〉已离开墓地或登场战场声明失效；主动休整与士气费用不返还");
                else if (string.IsNullOrWhiteSpace(slot)
                         || !EmptySlots(player).Contains(slot, StringComparer.OrdinalIgnoreCase))
                    RecordTargetSettlementFailure(item, slot,
                        "已声明的活跃登场位置不再为空；主动休整与士气费用不返还");
                else if (!TrySummonFromAnyPrivateZone(player, item.Controller, guard.InstanceId, slot,
                             tapped: false, presentationOwner: item))
                    RecordTargetSettlementFailure(item, guardId,
                        "所选〈陵墓守卫〉或登场位置在最终区域事务中失效；主动休整与士气费用不返还");
                FinishStackItem(item);
                return true;
            }
            case "sunGuard":
            {
                var declared = item.Data.GetValueOrDefault("target", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var guardId = declared.ElementAtOrDefault(0) ?? string.Empty;
                var slot = declared.ElementAtOrDefault(2) ?? string.Empty;
                var guard = player.Graveyard.FirstOrDefault(card => card.InstanceId == guardId
                    && L12StructuredCardSemantics.IsTombGuard(card.CardId));
                if (declared.Length != 3 || ParseEffectEntryBattlefieldChoice(declared[1]) != item.Controller
                    || guard is null)
                    RecordTargetSettlementFailure(item, guardId,
                        "太阳城阵营效果所选〈陵墓守卫〉已离开墓地或登场战场声明失效；已支付士气不返还");
                else if (!EmptySlots(player).Contains(slot, StringComparer.OrdinalIgnoreCase))
                    RecordTargetSettlementFailure(item, slot,
                        "太阳城阵营效果已声明的登场位置不再为空；已支付士气不返还");
                else if (!TrySummonFromAnyPrivateZone(player, item.Controller, guard.InstanceId, slot,
                             tapped: false, presentationOwner: item))
                    RecordTargetSettlementFailure(item, guardId,
                        "太阳城阵营效果所选〈陵墓守卫〉或位置在最终区域事务中失效；已支付士气不返还");
                FinishStackItem(item);
                return true;
            }
            case "sunDraw": Draw(player, 1); FinishStackItem(item); return true;
            case "asgardDraw":
                var drawn = player.Library.FirstOrDefault();
                Draw(player, 1);
                BeginOptionalPaidEffectFollowup(item,
                    player.Hp <= 5,
                    1,
                    "若我方主宰血量不高于5，可额外消耗1士气：我方主宰增加1点血量。",
                    "heal-master",
                    new Dictionary<string, string> { ["amount"] = "1", ["reason"] = "阿斯加德阵营效果" },
                    drawn);
                return true;
            case "alvidaSummon":
            {
                var declared = item.Data.GetValueOrDefault("target", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                DamageMaster(item.Controller, 1, "阿尔维达主动效果");
                if (State.Phase == L12Phase.GameOver) return true;
                if (declared.Length == 3 && ParseEffectEntryBattlefieldChoice(declared[1]) == item.Controller)
                    ResolveDeclaredLegionEntry(item, declared[0], declared[2], item.Controller,
                        player.Hand.Where(card => card.CardType == "legion" && card.DisasterLevel == 2));
                FinishStackItem(item);
                return true;
            }
            case "olgaDebuff":
                if (!ApplyDeclaredTroopsDelta(item, -2000))
                    RecordTargetSettlementFailure(item, item.Data.GetValueOrDefault("target"),
                        "所选对方前排军团已离场；若发动时原本无对象则仅跳过本段");
                FinishStackItem(item);
                return true;
            case "gramReady": if (source is not null) ReadyCardByEffect(item.Controller, source, source, $"{source.Name}因效果转为活跃", item); FinishStackItem(item); return true;
            case "palaceReward":
                if (AtomicFlowKey(item) == "palace-reward-morale") AddMorale(player, 2, true);
                else if (AtomicFlowKey(item) == "palace-reward-draw") Draw(player, 1);
                FinishStackItem(item); return true;
            case "palaceExchange":
                if (AtomicFlowKey(item) == "palace-exchange-kill") ResolveDeclaredPalaceExchangeKill(item);
                else if (AtomicFlowKey(item) == "palace-exchange-revive") ResolveDeclaredPalaceExchangeRevive(item);
                else FinishStackItem(item);
                return true;
            case "mengpoSilence":
            {
                var target = DeclaredEnemyTarget(item.Controller, item.Data.GetValueOrDefault("target"));
                if (target is not null) target.SuppressDeathUntilTurn = State.TurnSerial;
                if (player.Hand.Count <= 5) Draw(player, 1); FinishStackItem(item); return true;
            }
            case "mengpoMorale": AddMorale(player, 1, true); FinishStackItem(item); return true;
            case "sunTopThree":
                if (AtomicFlowKey(item) == "sun-top-three-recover")
                {
                    var targetId = CompositeDeclared(item, "graveCard").SingleOrDefault();
                    _ = TryMoveDeclaredGraveCardToHand(item, targetId,
                        (owner, candidate) => L12StructuredCardRules.HasFaction(owner, candidate, "taiyangcheng")
                            && CanEnterHandOrLibrary(candidate),
                        "众神之乡回收太阳城卡牌",
                        "众神之乡已选择的墓地回收对象已离开墓地或不再符合【太阳城】条件");
                    FinishStackItem(item); return true;
                }
                BeginFactionTopSearch(item, 3, "taiyangcheng", string.Empty, "sun-divinity"); return true;
            case "sunBottomEnemy": ReturnEnemyFieldToLibraryBottom(item.Controller, item.Data.GetValueOrDefault("target") ?? string.Empty); FinishStackItem(item); return true;
            case "ankhReady":
            {
                var guardId = item.Data.GetValueOrDefault("target", string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                var guard = PublicLegions(player).FirstOrDefault(card => card.InstanceId == guardId && card.CardId == "S01-0212" && CanReadyCardByEffect(card));
                if (guard is not null) ReadyCardByEffect(item.Controller, source ?? guard, guard, $"{guard.Name}因安卡神碑转为活跃", item);
                else RecordTargetSettlementFailure(item, guardId,
                    "所选〈陵墓守卫〉已离场或不再为休整状态");
                FinishStackItem(item);
                return true;
            }
            case "ankhDraw":
                if (!Draw(player, 1))
                {
                    item.Data["effectResultStatus"] = "failed";
                    AddEvent("effect-failed", item.Controller, "安卡神碑效果抽牌时牌库为空",
                        source is null ? [] : [source]);
                    SetWinner(OpposingLeader(item.Controller), "安卡神碑效果抽牌时牌库为空");
                }
                FinishStackItem(item);
                return true;
            case "gramDamage": DamageMasterNonLethal(OpposingLeader(item.Controller), 1, "神剑格拉墨"); FinishStackItem(item); return true;
            case "isisCanopic":
            {
                var declared = item.Data.GetValueOrDefault("target", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var canopic = declared.Length == 5 ? player.Graveyard.FirstOrDefault(card => card.InstanceId == declared[3]
                    && card.Name.Contains("卡诺匹斯", StringComparison.Ordinal) && card.CardType == "artifact"
                    && !CanopicRelicIsPresent(player, card.CardId)) : null;
                if (canopic is null)
                {
                    AddEvent("effect-cancelled", item.Controller, "伊西斯声明的卡诺匹斯圣物已失效");
                    FinishStackItem(item);
                    return true;
                }
                player.Graveyard.Remove(canopic);
                ResetCardForPrivateZone(canopic);
                player.SpecialZones.CanopicProgress.Add(canopic);
                if (declared[4] == "mode:draw") Draw(player, 1);
                else HealMaster(item.Controller, 1, "伊西斯");
                FinishStackItem(item);
                return true;
            }
            case "medjedDebuff":
            {
                var declared = item.Data.GetValueOrDefault("target", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                var target = DeclaredEnemyTarget(item.Controller, declared.LastOrDefault());
                if (target is not null)
                    AddTimedModifier(target, declared.FirstOrDefault() == "mode:strong" ? -3000 : -1000,
                        0, State.TurnSerial, "梅杰德");
                FinishStackItem(item);
                return true;
            }
            case "valhallaDiscount": AddGrant(player, "valhalla-hand-discount"); FinishStackItem(item); return true;
            case "valhallaRecover":
                if (AtomicFlowKey(item) == "valhalla-recover")
                {
                    var targetId = CompositeDeclared(item, "graveCard").SingleOrDefault();
                    _ = TryMoveDeclaredGraveCardToHand(item, targetId,
                        (owner, candidate) => L12StructuredCardRules.HasFaction(owner, candidate, "asgard")
                            && CanEnterHandOrLibrary(candidate),
                        "英灵殿回收阿斯加德卡牌",
                        "英灵殿已选择的墓地回收对象已离开墓地或不再符合【阿斯加德】条件；已支付士气不返还");
                    FinishStackItem(item); return true;
                }
                Mill(player, 2, "英灵殿"); FinishStackItem(item); return true;
            case "valhallaKill":
            {
                var flow = AtomicFlowKey(item);
                if (flow is "valhalla-kill-low" or "valhalla-kill-broad")
                {
                    var low = flow == "valhalla-kill-low";
                    var key = low ? "lowTarget" : "broadTarget";
                    var maximum = low ? 1000 : 5000;
                    var targetId = CompositeDeclared(item, key).SingleOrDefault();
                    if (targetId == "mode:none")
                        RecordTargetSettlementFailure(item, null,
                            $"发动时没有另一张兵力不高于{maximum}的合法军团");
                    else if (DeclaredEnemyTarget(item.Controller, targetId,
                                 card => card.Troops <= maximum) is not null)
                        KillTarget(item, targetId!, "被英灵殿击杀");
                    else
                        RecordTargetSettlementFailure(item, targetId,
                            $"所选军团已离场、不再是军团或当前兵力已高于{maximum}");
                    FinishStackItem(item);
                    return true;
                }
                var ids = item.Data.GetValueOrDefault("target")?.Split('|', StringSplitOptions.RemoveEmptyEntries) ?? [];
                var graveIds = ids.Where(id => player.Library.Any(card => card.InstanceId == id)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var targets = ids.Where(id => !graveIds.Contains(id)
                    && !id.StartsWith("grave-copies:", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (targets.Length == 2 && !ResolveSequentialEffectKills(item,
                        targets.Where(target => target != "mode:none"), "被英灵殿击杀")) return true;
                FinishStackItem(item); return true;
            }
            case "valkyrieRecover":
            {
                var ids = item.Data.GetValueOrDefault("target")?.Split('|', StringSplitOptions.RemoveEmptyEntries) ?? [];
                if (ids.Length != 3 || string.Equals(ids[0], ids[1], StringComparison.OrdinalIgnoreCase)
                    || !ids.Take(2).Contains(ids[2], StringComparer.OrdinalIgnoreCase))
                {
                    RecordResolutionFailure(item, "墓地对象的去向声明不完整或重复");
                    FinishStackItem(item); return true;
                }
                ResolveDeclaredGraveDestinations(item, ids[2],
                    ids.Take(2).Single(id => !string.Equals(id, ids[2], StringComparison.OrdinalIgnoreCase)));
                FinishStackItem(item); return true;
            }
            case "lokiCycle": Draw(player, 1); PromptDiscard(item, item.Controller, 1, "洛基：弃置1张手牌", "death-cycle-discard"); return true;
            case "lokiHeal":
            {
                var ids = item.Data.GetValueOrDefault("target", string.Empty)
                    .Split('|', StringSplitOptions.RemoveEmptyEntries);
                if (TryResolveFixedGraveEffectDeclaration(player, ids, 2, out var cards))
                {
                    MoveGraveToLibraryBottom(player, cards);
                    AddEvent("effect", item.Controller,
                        $"〈{item.SourceName}〉将墓地{cards.Length}张实体卡牌返回牌库底部", cards);
                }
                HealMaster(item.Controller, 1, "洛基主宰效果");
                FinishStackItem(item);
                return true;
            }
            case "yomiDiscount": player.NextFactionLegionDiscount += 2; FinishStackItem(item); return true;
            case "yomiSweep":
            {
                switch (item.Data.GetValueOrDefault("atomicFlow"))
                {
                    case "yomi-draw":
                        Draw(player, 1);
                        break;
                    case "yomi-cost-debuff":
                        foreach (var enemyTarget in PublicLegions(State.Players[OpposingLeader(item.Controller)]))
                            enemyTarget.CostModifier--;
                        break;
                    case "yomi-kill3":
                    {
                        var targetId = CompositeDeclared(item, "kill3Target").SingleOrDefault();
                        if (targetId == "mode:none")
                            item.Data["effectResultStatus"] = "declined";
                        else if (targetId is not null
                            && DeclaredEnemyTarget(item.Controller, targetId, card => L12StructuredCardRules.CurrentCostAtMost(card, 3)) is not null)
                            KillTarget(item, targetId!, "被黄泉之门击杀");
                        else
                            RecordTargetSettlementFailure(item, targetId,
                                "所选军团已离场或当前费用已高于3");
                        break;
                    }
                    case "yomi-kill1":
                    {
                        var targetId = CompositeDeclared(item, "kill1Target").SingleOrDefault();
                        if (targetId == "mode:none")
                            item.Data["effectResultStatus"] = "declined";
                        else if (targetId is not null
                            && DeclaredEnemyTarget(item.Controller, targetId, card => L12StructuredCardRules.CurrentCostAtMost(card, 1)) is not null)
                            KillTarget(item, targetId!, "被黄泉之门击杀");
                        else
                            RecordTargetSettlementFailure(item, targetId,
                                "所选军团已离场或当前费用已高于1");
                        break;
                    }
                }
                FinishStackItem(item);
                return true;
            }
            case "yomiRecover":
            {
                var targetId = item.Data.GetValueOrDefault("target");
                var recover = player.Graveyard.FirstOrDefault(card => card.InstanceId == targetId
                    && L12StructuredCardRules.HasFaction(player, card, "gaotianyuan")
                    && CanEnterHandOrLibrary(card));
                if (recover is not null)
                {
                    player.Graveyard.Remove(recover);
                    PubliclyRevealThenAddCardToHandByEffect(player, recover, "graveyard",
                        $"黄泉之门公开墓地的〈{recover.Name}〉", "黄泉之门回收高天原卡牌", item);
                }
                else RecordTargetSettlementFailure(item, targetId,
                    "所选墓地【高天原】卡牌已离开墓地、失去有效特征或不能进入手牌");
                FinishStackItem(item);
                return true;
            }
            case "amaterasuKill":
            {
                if (AtomicFlowKey(item) == "amaterasu-debuff")
                {
                    var targetId = CompositeDeclared(item, "debuffTarget").SingleOrDefault();
                    if (DeclaredEnemyTarget(item.Controller, targetId) is { } debuff) debuff.CostModifier--;
                    else RecordTargetSettlementFailure(item, targetId,
                        "所选费用降低目标已离场");
                }
                else if (AtomicFlowKey(item) == "amaterasu-kill")
                {
                    var targetId = CompositeDeclared(item, "killTarget").SingleOrDefault();
                    if (targetId == "mode:none")
                        RecordTargetSettlementFailure(item, null,
                            "费用降低结算后没有费用为0的合法军团");
                    else if (targetId is not null
                        && DeclaredEnemyTarget(item.Controller, targetId, card => L12StructuredCardRules.CurrentCostEquals(card, 0)) is not null)
                        KillTarget(item, targetId!, "被天照大神击杀");
                    else
                        RecordTargetSettlementFailure(item, targetId,
                            "所选军团已离场或当前费用不再为0");
                }
                FinishStackItem(item);
                return true;
            }
            case "amaterasuReady":
                if (AtomicFlowKey(item) == "amaterasu-ready")
                {
                    foreach (var targetId in CompositeDeclared(item, "moraleTargets"))
                    {
                        var morale = player.Morale.FirstOrDefault(card => card.InstanceId == targetId && card.Tapped);
                        if (source is not null && morale is not null)
                            ReadyMoraleByEffect(item.Controller, source, morale, "士气因天照大神效果转为活跃");
                        else AddEvent("effect-cancelled", item.Controller,
                            "天照大神已声明的休整士气目标失效；仅取消该对象", source is null ? [] : [source]);
                    }
                }
                else if (AtomicFlowKey(item) == "amaterasu-front-buff")
                {
                    var affected = player.Field[0]
                        .Where(card => card is not null && !card.Hidden && IsFieldLegion(card)
                            && L12StructuredCardRules.HasFaction(player, card, "gaotianyuan"))
                        .Cast<L12CardInstance>()
                        .ToArray();
                    foreach (var legion in affected)
                        AddTimedModifier(legion, 1000, 0, State.TurnSerial, "天照大神");
                    AddEvent("effect", item.Controller,
                        $"天照大神结算时为我方前排的{affected.Length}张【高天原】军团各生成本回合兵力+1000修正",
                        source is null ? [] : [source]);
                }
                FinishStackItem(item);
                return true;
            default: return false;
        }
    }

    private static bool HasS1Taunt(L12CardInstance card, int row)
        => L12StructuredCardRules.HasTaunt(card, row);

    private int ApplyS1FactionAttackPassives(int playerIndex, L12CardInstance attacker, int row)
    {
        var temporaryBonus = 0;
        var player = State.Players[playerIndex];
        if (row == 0 && L12StructuredCardRules.HasFaction(player, attacker, "taiyangcheng"))
        {
            var slot = Array.FindIndex(player.Field[0], card => card?.InstanceId == attacker.InstanceId);
            var saladin = slot < 0 ? null : player.Field[0]
                .Where((card, index) => Math.Abs(index - slot) == 1 && card?.CardId == "S01-0206")
                .FirstOrDefault();
            if (saladin is not null)
            {
                attacker.Troops += 1000;
                temporaryBonus += 1000;
                AddAttackBuffPlayerLog(playerIndex, attacker,
                    "萨拉丁使相邻太阳城军团本次进攻兵力+1000", saladin.Name,
                    $"〈{attacker.Name}〉本次进攻兵力+1000", saladin);
            }
        }
        return temporaryBonus;
    }

    private void ApplySunKingAttack(L12StackItem item)
    {
        foreach (var target in PublicLegions(State.Players[OpposingLeader(item.Controller)]))
            AddTimedModifier(target, -1000, 0, State.TurnSerial, "图特摩斯三世");
        PromptEnemyByTroops(item, "thutmose-kill", "选择对方1张兵力不高于1000的军团并击杀", 1000, true,
            new("图特摩斯三世",
                "〈图特摩斯三世〉本次触发的全体减兵已经处理：对方所有军团本回合兵力-1000。现在可以选择对方1张当前兵力不高于1000的军团并击杀，也可以不执行后续击杀。无论是否击杀或目标结算是否成功，已经处理的全体减兵都不会撤销。",
                "请选择1张当前兵力不高于1000的对方军团并击杀，或选择“不击杀”。",
                L12PromptWaitingAction.TargetSelection,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["skip"] = "不击杀：结束后续击杀处理；已经处理的全体兵力-1000不会撤销。",
                }),
            "结算时若所选对象仍位于对方战场、仍是军团且当前兵力不高于1000，将其击杀；否则目标效果失败，已经处理的全体减兵不会撤销。",
            skipLabel: "不击杀");
    }

    private void ApplySunKingDebuff(L12StackItem item)
    {
        foreach (var target in PublicLegions(State.Players[OpposingLeader(item.Controller)]))
            AddTimedModifier(target, -1000, 0, State.TurnSerial, "图特摩斯三世");
        // 后续击杀段必须在兵力归零的军团完成状态检查与阵亡入队之后，
        // 再按真实战场枚举目标，不能把已阵亡对象留在延后声明中。
        ResolveStateBasedLegionDeaths();
        FinishStackItem(item);
    }

    private void ResolveDeclaredSunKingKill(L12StackItem item)
    {
        var targetId = CompositeDeclared(item, "killTarget").SingleOrDefault();
        if (DeclaredEnemyTarget(item.Controller, targetId, target => target.Troops <= 1000) is not null)
            KillTarget(item, targetId!, "被图特摩斯三世击杀");
        else RecordTargetSettlementFailure(item, targetId,
            "所选军团已离场、不再是军团或当前兵力已高于1000");
        FinishStackItem(item);
    }

    private void PromptEnemyByTroops(L12StackItem item, string action, string text, int maxTroops, bool optional,
        L12PromptNarrativeInput narrative, string targetConsequence, string? skipLabel = null,
        int? row = null, Func<L12CardInstance, bool>? predicate = null)
    {
        if (State.Phase == L12Phase.GameOver)
        {
            FinishStackItem(item);
            return;
        }
        var enemy = State.Players[OpposingLeader(item.Controller)];
        var choices = PublicLegions(enemy).Where(target => target.Troops <= maxTroops
                && (predicate?.Invoke(target) ?? true)
                && (row is null || FindOnField(enemy, target.InstanceId, out var targetRow, out _) is not null && targetRow == row))
            .Select(target => target.InstanceId).ToList();
        if (choices.Count == 0) { FinishStackItem(item); return; }
        var consequences = narrative.ChoiceConsequences is null
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(narrative.ChoiceConsequences, StringComparer.OrdinalIgnoreCase);
        foreach (var choice in choices) consequences[choice] = targetConsequence;
        var data = new Dictionary<string, string> { ["action"] = action };
        if (optional)
        {
            choices.Add("skip");
            if (!string.IsNullOrWhiteSpace(skipLabel)) data["skip"] = skipLabel;
        }
        CreatePrompt(item.Controller, "target", text, choices, 1, 1, "card-effect", item.StackItemId,
            data: WithPromptNarrative(data, narrative with { ChoiceConsequences = consequences }));
    }

    private void PromptOwnLegion(L12StackItem item, string action, string text, Func<L12CardInstance, bool> predicate, bool optional)
    {
        var choices = PublicLegions(State.Players[item.Controller]).Where(predicate).Select(target => target.InstanceId).ToList();
        if (choices.Count == 0) { FinishStackItem(item); return; }
        if (optional) choices.Add("skip");
        CreatePrompt(item.Controller, "target", text, choices, 1, 1, "card-effect", item.StackItemId, data: new Dictionary<string, string> { ["action"] = action });
    }

    private void BeginQueuedSummons(L12StackItem item, IEnumerable<string> ids, bool tapped, string text)
    {
        var player = State.Players[item.Controller];
        var queue = ids.Distinct().Where(id => player.Graveyard.Any(card => card.InstanceId == id)
                || player.Hand.Any(card => card.InstanceId == id) || player.Library.Any(card => card.InstanceId == id))
            .Take(EmptySlots(player).Count()).ToArray();
        if (queue.Length == 0) { FinishStackItem(item); return; }
        item.Data["summon-queue"] = string.Join('|', queue);
        item.Data["summon-tapped"] = tapped ? "true" : "false";
        item.Data["summon-text"] = text;
        PromptNextQueuedSummon(item);
    }

    private void ResolveMedjedMasterDamageReaction(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        player.UsedAbilities.Remove("pending:medjedDamageResponse");
        var guardId = PublicTriggerDeclared(item, "entryCard");
        var destination = PublicTriggerDeclared(item, "entrySlot");
        if (player.MasterId != "S01-02M3"
            || !player.UsedAbilities.Contains(L12MasterTriggeredUsageRules.Key("medjedDamageResponse", player.PlayerIndex, State.TurnSerial))
            || !player.Graveyard.Any(card => card.InstanceId == guardId && card.CardId == "S01-0212")
            || !EmptySlots(player).Contains(destination, StringComparer.OrdinalIgnoreCase))
        {
            AddEvent("effect-cancelled", item.Controller, "梅杰德选择的陵墓守卫或登场位置已失效；该军团不登场");
            FinishStackItem(item);
            return;
        }
        SummonFromAnyPrivateZone(player, guardId, destination,
            tapped: false, presentationOwner: item);
        FinishStackItem(item);
    }

    private void PromptNextQueuedSummon(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var queue = item.Data.GetValueOrDefault("summon-queue", string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
        queue.RemoveAll(id => player.Graveyard.All(card => card.InstanceId != id)
            && player.Hand.All(card => card.InstanceId != id) && player.Library.All(card => card.InstanceId != id));
        if (queue.Count == 0 || !EmptySlots(player).Any())
        {
            FinishStackItem(item);
            return;
        }
        item.Data["summon-queue"] = string.Join('|', queue);
        var current = player.Graveyard.Concat(player.Hand).Concat(player.Library).First(card => card.InstanceId == queue[0]);
        var data = new Dictionary<string, string>
        {
            ["action"] = "queued-summon-slot", ["previewCardId"] = current.InstanceId,
            ["previewPresentation"] = "handled-card",
        };
        AddPromptCardData(data, current);
        CreatePrompt(item.Controller, "slot", item.Data.GetValueOrDefault("summon-text", "选择军团登场的位置"), EmptySlots(player), 1, 1,
            "card-effect", item.StackItemId, data: data);
    }

    private void CompleteQueuedSummon(L12StackItem item, string slotChoice)
    {
        var queue = item.Data.GetValueOrDefault("summon-queue", string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (queue.Count == 0) { FinishStackItem(item); return; }
        SummonFromAnyPrivateZone(State.Players[item.Controller], queue[0], slotChoice,
            item.Data.GetValueOrDefault("summon-tapped") == "true", item);
        queue.RemoveAt(0);
        item.Data["summon-queue"] = string.Join('|', queue);
        PromptNextQueuedSummon(item);
    }

    private void DiscardRelic(L12PlayerState player, L12CardInstance relic)
    {
        // “弃置此圣物”只作用于仍在圣物区的真实实例。已移往手牌／牌库等区域
        // 的来源可以继续承载 LKI 效果，但不能再被加入墓地或重置第二次。
        var actual = player.Relic?.InstanceId == relic.InstanceId ? player.Relic
            : player.ExtraRelics.FirstOrDefault(card => card.InstanceId == relic.InstanceId);
        if (actual is null) return;
        relic = actual;
        var sourceSnapshot = CaptureLastKnownSourceSnapshot(relic);
        if (player.Relic?.InstanceId == relic.InstanceId) player.Relic = null; else player.ExtraRelics.Remove(relic);
        DiscardAttachedCards(relic, "被叠放的圣物离开圣物区");
        var owner = CardOwner(relic, player);
        ResetCardForPrivateZone(relic);
        if (L12SpecialDeckRules.VanishesWhenLeavingField(relic))
            AddEvent("derived-vanished", owner.PlayerIndex,
                $"衍生卡〈{relic.Name}〉离开圣物区时消灭，不进入其他区域", relic);
        else if (!owner.Graveyard.Contains(relic))
            owner.Graveyard.Add(relic);
        QueueTriggerCandidates(BuildS1LeaveReactionCandidates(player.PlayerIndex, sourceSnapshot,
            includeTombConstruct: true, wasDefeated: false));
    }

    private void Mill(L12PlayerState player, int count, string source)
        => MillWithPlayerLog(player, count, source);

    private void MillWithPlayerLog(L12PlayerState player, int count, string source,
        string? playerLogGroupId = null, string? playerLogTiming = null)
    {
        if (State.Phase == L12Phase.GameOver) return;
        var origin = State.IsResolvingStack ? State.EffectStack.LastOrDefault() : null;
        // Each real move/reset is retained, but its trigger cannot interrupt
        // this one requested operation or rescue a failed remaining move.
        var result = L12LibraryOps.Mill(player, count, ResetCardForPrivateZone);
        if (result.Cards.Count > 0)
            AddPlayerLogEvent("mill", player.PlayerIndex,
                $"{source}弃置牌库顶部{result.Cards.Count}张牌",
                playerLogGroupId ?? origin?.Data.GetValueOrDefault("playerLogGroupId"),
                playerLogTiming ?? origin?.Data.GetValueOrDefault("playerLogTiming") ?? origin?.Trigger,
                cards: result.Cards.ToArray());
        if (!CompleteLibrarySequence(player, result, count, origin, source)) return;
        NotifyCardsDiscarded(player, result.Cards, "library", causedByEffect: true);
    }

    private void MoveGraveToLibraryBottom(L12PlayerState player, IEnumerable<L12CardInstance> cards)
    {
        var requested = cards.Distinct().Where(card => !State.LibraryReturnFactsProtocolEnabled
            || player.Graveyard.Contains(card)).ToArray();
        var legal = requested.Where(CanEnterHandOrLibrary).ToArray();
        foreach (var guard in requested.Where(card => !CanEnterHandOrLibrary(card)))
            AddEvent("replacement", player.PlayerIndex, $"{guard.Name}不能进入牌库，仍置于墓地", guard);
        foreach (var card in legal) ResetCardForPrivateZone(card);
        if (!L12LibraryOps.PutOnBottom(player, legal)) return;
        var operationId = LibraryReturnOperationId(player.PlayerIndex);
        foreach (var card in legal)
        {
            AddEvent("return", player.PlayerIndex, $"〈{card.Name}〉从墓地返回牌库底部", card);
            AttachLastLibraryReturnFact(player.PlayerIndex, "bottom", 1, true, operationId);
        }
    }

    private void MoveGraveToLibraryTop(L12PlayerState player, string instanceId)
    {
        var card = player.Graveyard.FirstOrDefault(candidate => candidate.InstanceId == instanceId);
        if (card is null) return;
        if (!CanEnterHandOrLibrary(card)) { AddEvent("replacement", player.PlayerIndex, $"{card.Name}不能进入牌库，仍置于墓地", card); return; }
        ResetCardForPrivateZone(card);
        if (L12LibraryOps.PutOnTop(player, [card]))
        {
            AddEvent("return", player.PlayerIndex, $"〈{card.Name}〉从墓地返回牌库顶部", card);
            AttachLastLibraryReturnFact(player.PlayerIndex, "top", 1, true);
        }
    }

    private void RecoverAsgard(L12StackItem item, int maxCost, bool legionOnly)
    {
        var player = State.Players[item.Controller];
        var candidates = player.Graveyard.Where(card => L12StructuredCardRules.HasFaction(player, card, "asgard")
            && L12StructuredCardRules.CurrentCostAtMost(card, maxCost)
            && (!legionOnly || card.CardType == "legion")).ToArray();
        if (candidates.Length == 0) { FinishStackItem(item); return; }
        var choices = candidates.Select(card => card.InstanceId).ToList();
        choices.Add("skip");
        var data = new Dictionary<string, string>
        {
            ["action"] = "recover-asgard",
            ["skip"] = "不发动",
        };
        foreach (var candidate in candidates) AddPromptCardData(data, candidate);
        var sourceName = FindSource(item)?.Name ?? item.SourceName ?? "墓地回收效果";
        CreatePrompt(item.Controller, "optional-card", "选择墓地1张【阿斯加德】卡牌加入手牌",
            choices, 1, 1, "card-effect", item.StackItemId,
            data: WithPromptNarrative(data,
                new(sourceName,
                    $"〈{sourceName}〉的阵亡时效果正在选择墓地回收对象。你可以选择墓地中1张当前费用不高于{maxCost}的【阿斯加德】{(legionOnly ? "军团" : "卡牌")}，并尝试将其公开加入手牌。若所选牌在结算时已离开墓地，本次回收无事结束；若既有规则不允许其进入手牌，则该牌仍留在墓地；两种情况都不会改选其他卡牌。",
                    "请选择1张当前符合条件的墓地卡牌，或选择“不发动”结束本效果。",
                    L12PromptWaitingAction.CardSelection,
                    candidates.ToDictionary(card => card.InstanceId,
                            card => $"尝试将〈{card.Name}〉从墓地公开加入手牌；结算失败时不改选。",
                            StringComparer.OrdinalIgnoreCase)
                        .Append(new KeyValuePair<string, string>("skip",
                            "结束本效果，不移动任何墓地卡牌。"))
                        .ToDictionary(pair => pair.Key, pair => pair.Value,
                            StringComparer.OrdinalIgnoreCase))));
    }

    private void SummonAsgardFromGrave(L12StackItem item, int maxCost)
    {
        var player = State.Players[item.Controller];
        var candidates = player.Graveyard.Where(card => L12StructuredCardRules.HasFaction(player, card, "asgard")
            && card.CardType == "legion" && L12StructuredCardRules.CurrentCostAtMost(card, maxCost)).ToArray();
        if (candidates.Length == 0) { FinishStackItem(item); return; }
        var choices = candidates.Select(card => card.InstanceId).ToList();
        choices.Add("skip");
        var data = new Dictionary<string, string>
        {
            ["action"] = "summon-asgard",
            ["skip"] = "不发动",
        };
        foreach (var candidate in candidates) AddPromptCardData(data, candidate);
        var sourceName = FindSource(item)?.Name ?? item.SourceName ?? "墓地登场效果";
        CreatePrompt(item.Controller, "optional-card", "选择墓地1张【阿斯加德】军团活跃登场",
            choices, 1, 1, "card-effect", item.StackItemId,
            data: WithPromptNarrative(data,
                new(sourceName,
                    $"〈{sourceName}〉的阵亡时效果正在选择登场对象。你可以选择墓地中1张当前费用不高于{maxCost}的【阿斯加德】军团；选择后还需要为其选择我方战场的合法空位。此时只确定登场对象，该军团尚未离开墓地，也尚未登场。",
                    "请选择1张当前符合条件的墓地军团进入位置选择，或选择“不发动”结束本效果。",
                    L12PromptWaitingAction.CardSelection,
                    candidates.ToDictionary(card => card.InstanceId,
                            card => $"选择〈{card.Name}〉作为登场对象，然后进入合法空位选择；此时尚未登场。",
                            StringComparer.OrdinalIgnoreCase)
                        .Append(new KeyValuePair<string, string>("skip",
                            "结束本效果，不选择登场对象，也不进入位置选择。"))
                        .ToDictionary(pair => pair.Key, pair => pair.Value,
                            StringComparer.OrdinalIgnoreCase))));
    }

    private static bool IsPharaohFestivalCandidate(L12PlayerState player, L12CardInstance card)
        => card.CardId != "S01-0222" && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng");

    private void BeginPharaohFestival(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var top = player.Library.Take(5).ToArray();
        item.Data["festival-cards"] = string.Join('|', top.Select(card => card.InstanceId));
        var eligible = top.Where(card => IsPharaohFestivalCandidate(player, card)).ToArray();
        if (eligible.Length == 0) { PromptPharaohFestivalOrder(item); return; }
        CreateFestivalCardPrompt(item, "festival-hand", "法老王的庆典：选择1张【太阳城】卡牌加入手牌", eligible);
    }

    private void ContinuePharaohFestivalHand(L12StackItem item, string choice)
    {
        var player = State.Players[item.Controller];
        var selected = player.Library.FirstOrDefault(card => card.InstanceId == choice);
        if (selected is not null)
        {
            player.Library.Remove(selected);
            PubliclyRevealThenAddCardToHandByEffect(player, selected, "library",
                $"法老王的庆典展示〈{selected.Name}〉并加入手牌",
                $"法老王的庆典将{selected.Name}加入手牌", "S01-0222", "search-hit");
        }
        var eligible = FestivalCardsStillInLibrary(item, player)
            .Where(card => IsPharaohFestivalCandidate(player, card)).ToArray();
        if (eligible.Length == 0) { PromptPharaohFestivalOrder(item); return; }
        CreateFestivalCardPrompt(item, "festival-grave", "法老王的庆典：选择另1张【太阳城】卡牌置入墓地", eligible);
    }

    private void ContinuePharaohFestivalGrave(L12StackItem item, string choice)
    {
        var player = State.Players[item.Controller];
        var selected = player.Library.FirstOrDefault(card => card.InstanceId == choice);
        if (selected is not null && player.Library.Remove(selected))
        {
            ResetCardForPrivateZone(selected);
            player.Graveyard.Add(selected);
            AddEvent("discard", item.Controller, $"法老王的庆典将 {selected.Name} 置入墓地", selected);
            AttachPublicDiscardOriginToLastEvent(item.Controller, selected, "library");
        }
        PromptPharaohFestivalOrder(item);
    }

    private void CreateFestivalCardPrompt(L12StackItem item, string action, string text, IReadOnlyCollection<L12CardInstance> choices)
    {
        var displayed = FestivalCardsStillInLibrary(item, State.Players[item.Controller]);
        var data = new Dictionary<string, string> { ["action"] = action, ["displayCardIds"] = string.Join('|', displayed.Select(card => card.InstanceId)) };
        foreach (var card in displayed) AddPromptCardData(data, card);
        AddUnavailableCardChoiceReasons(data, displayed.Select(card => card.InstanceId),
            choices.Select(card => card.InstanceId), "只能选择【太阳城】卡牌，且不能选择〈法老王的庆典〉本身");
        CreatePrompt(item.Controller, "card", text, choices.Select(card => card.InstanceId), 1, 1, "card-effect", item.StackItemId, data: data);
    }

    private List<L12CardInstance> FestivalCardsStillInLibrary(L12StackItem item, L12PlayerState player)
        => item.Data["festival-cards"].Split('|').Select(id => player.Library.FirstOrDefault(card => card.InstanceId == id)).Where(card => card is not null).Cast<L12CardInstance>().ToList();

    private void PromptPharaohFestivalOrder(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var remaining = FestivalCardsStillInLibrary(item, player);
        if (remaining.Count <= 1) { CompletePharaohFestivalOrder(item, remaining.Select(card => card.InstanceId).ToList()); return; }
        CreateLibraryPlacementPrompt(item, remaining.Select(card => card.InstanceId), "festival-bottom-order", "all-bottom",
            "调整其余卡牌的顺序，然后全部放回牌库底部。");
    }

    private void CompletePharaohFestivalOrder(L12StackItem item, List<string> order)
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

    private void BeginFactionTopSearch(L12StackItem item, int count, string faction, string excluded, string context)
    {
        var player = State.Players[item.Controller]; var top = player.Library.Take(count).ToArray(); item.Data["faction-search-top"] = string.Join('|', top.Select(card => card.InstanceId)); item.Data["faction-search-context"] = context;
        item.Data["faction-search-faction"] = faction;
        item.Data["faction-search-excluded"] = excluded;
        if (State.LibraryReturnFactsProtocolEnabled && context == "sun-divinity")
            item.Data["library-return-identities-public"] = "true";
        if (context == "sun-divinity" && top.Length > 0)
            AddPresentationEvent("reveal", item.Controller, "众神之乡公开牌库顶部3张牌",
                "S01-02D1", "top-three", top);
        const int max = 1;
        var constraints = FactionTopSearchConstraints(item);
        var choices = top.Where(card => IsFactionTopSearchCandidate(player, card,
                constraints.Faction, constraints.ExcludedCardId))
            .Select(card => card.InstanceId).ToArray();
        if (choices.Length == 0)
        {
            PromptFactionSearchOrder(item, top.Select(card => card.InstanceId).ToList());
            return;
        }
        var data = new Dictionary<string, string>
        {
            ["action"] = "faction-search-pick",
            ["displayCardIds"] = string.Join('|', top.Select(card => card.InstanceId))
        };
        foreach (var card in top) AddPromptCardData(data, card);
        var factionLabel = faction switch
        {
            "asgard" => "阿斯加德", "taiyangcheng" => "太阳城", "olympus" => "奥林匹斯",
            _ => "指定阵营",
        };
        AddUnavailableCardChoiceReasons(data, top.Select(card => card.InstanceId), choices,
            $"只能选择【{factionLabel}】卡牌" + (string.IsNullOrWhiteSpace(excluded) ? "" : "，且不能选择效果来源本身"));
        CreatePrompt(item.Controller, "search", $"选择{max}张符合条件的卡牌", choices, max, max, "card-effect", item.StackItemId, data: data);
    }

    private void CompleteFactionTopSearch(L12StackItem item, List<string> chosen)
    {
        var player = State.Players[item.Controller];
        var (faction, excluded) = FactionTopSearchConstraints(item);
        foreach (var id in chosen)
        {
            var card = player.Library.FirstOrDefault(candidate => candidate.InstanceId == id
                && IsStillInInspectedLibrarySet(item, "faction-search-top", candidate)
                && IsFactionTopSearchCandidate(player, candidate, faction, excluded));
            if (card is null)
            {
                RecordTargetSettlementFailure(item, id, "所选牌库卡牌已离开查看范围或不再符合检索条件");
                FinishStackItem(item);
                return;
            }
            player.Library.Remove(card);
            PubliclyRevealThenAddCardToHandByEffect(player, card, "library",
                $"〈{item.SourceName}〉展示〈{card.Name}〉并加入手牌", $"{card.Name}因效果加入手牌",
                item.SourceCardId, "search-hit");
        }
        var remaining = item.Data["faction-search-top"].Split('|').Where(id => player.Library.Any(card => card.InstanceId == id)).ToList();
        PromptFactionSearchOrder(item, remaining);
    }

    private void PromptFactionSearchOrder(L12StackItem item, List<string> remaining)
    {
        if (remaining.Count <= 1) { CompleteFactionSearchOrder(item, remaining); return; }
        CreateLibraryPlacementPrompt(item, remaining, "faction-search-order", "all-bottom",
            "调整其余卡牌的顺序，然后全部放回牌库底部。");
    }

    private void CompleteFactionSearchOrder(L12StackItem item, List<string> order)
    {
        var player = State.Players[item.Controller];
        var returned = new List<L12CardInstance>();
        foreach (var id in order)
        {
            var card = player.Library.FirstOrDefault(candidate => candidate.InstanceId == id);
            if (card is null) continue;
            player.Library.Remove(card);
            player.Library.Add(card);
            returned.Add(card);
        }
        PublishLibraryPlacementReturn(item, returned);
        FinishStackItem(item);
    }

    private void ReturnEnemyFieldToLibraryBottom(int controller, string instanceId)
    {
        var enemy = State.Players[OpposingLeader(controller)];
        var card = FindOnField(enemy, instanceId, out _, out _);
        if (card is not null && !L12SpecialDeckRules.IsDerivedSpecialCard(card))
            MoveFieldCardToZone(enemy, card, "library-bottom", "返回牌库底部");
    }

    private void PromptFirstEmptySlot(L12StackItem item, string action, string text,
        L12PromptNarrativeInput narrative)
        => CreatePrompt(item.Controller, "slot", text, EmptySlots(State.Players[item.Controller]), 1, 1,
            "card-effect", item.StackItemId,
            data: WithPromptNarrative(
                new Dictionary<string, string> { ["action"] = action }, narrative));

    // 没有战场声明的旧检查点及固定己方登场流程沿用己方。无效声明不能回退到己方。
    private static int? DeclaredEntryBattlefield(int controller, string? choice)
        => choice is null ? controller : ParseEffectEntryBattlefieldChoice(choice);

    private bool IsDeclaredEntrySlotLegal(L12PlayerState player, L12CardInstance entry, string? choice, string? slot)
        => DeclaredEntryBattlefield(player.PlayerIndex, choice) is int destination
            && EffectEntryBattlefieldChoices(player.PlayerIndex, entry).Contains(destination)
            && slot is not null && EmptySlots(State.Players[destination]).Contains(slot, StringComparer.OrdinalIgnoreCase);

    private void ResolveDeclaredGraveLegionSummons(L12StackItem item,
        IEnumerable<(string InstanceId, string Slot)> declarations, Func<L12CardInstance, bool> candidateRule,
        string? battlefieldChoice = null)
    {
        var player = State.Players[item.Controller];
        var destination = DeclaredEntryBattlefield(item.Controller, battlefieldChoice);
        var declared = declarations.ToArray();
        var previousStatus = item.Data.GetValueOrDefault("effectResultStatus");
        var previouslyFizzled = _fizzledAnalyticsStackItems.Contains(item.StackItemId);
        var resolved = 0;
        foreach (var (instanceId, slot) in declared)
        {
            // Preserve the declared source zone and card rule; the shared transaction owns slot revalidation.
            if (player.Graveyard.Any(card => card.InstanceId == instanceId && IsFieldLegion(card) && candidateRule(card))
                && destination is not null && TrySummonFromAnyPrivateZone(player, destination.Value, instanceId, slot,
                    tapped: false, presentationOwner: item))
                resolved++;
        }
        if (resolved == 0)
            RecordTargetSettlementFailure(item, string.Join('|', declared.Select(entry => entry.InstanceId)),
                "所选墓地军团或登场位置在逆结算后失效；不覆盖、不改选，已支付费用不返还");
        else if (resolved < declared.Length)
        {
            // A per-object cancellation must not turn a partially completed multi-object effect into total failure.
            if (previousStatus is null) item.Data.Remove("effectResultStatus");
            else item.Data["effectResultStatus"] = previousStatus;
            if (!previouslyFizzled) _fizzledAnalyticsStackItems.Remove(item.StackItemId);
            AddEvent("effect", item.Controller,
                $"〈{item.SourceName}〉有{declared.Length - resolved}个已声明登场对象或位置失效；其余对象继续结算",
                FindSource(item) is { } source ? [source] : []);
        }
    }

    // 响应费用可能将已声明的军团从手牌送入墓地。先按本效果允许的区域和条件复核，
    // 再交给公共登场事务复验格位、实例唯一性及天灾限制，不改选同名副本。
    private void ResolveDeclaredLegionEntry(L12StackItem item, string? instanceId, string? slot,
        int? battlefield, IEnumerable<L12CardInstance> eligible)
    {
        if (battlefield is null || slot is null || instanceId is null
            || !eligible.Any(card => card.InstanceId == instanceId))
        {
            RecordTargetSettlementFailure(item, instanceId,
                "已声明的军团不在允许的区域、不再符合登场条件或登场位置已失效，本次登场未发生");
            return;
        }

        _ = TrySummonFromAnyPrivateZone(State.Players[item.Controller], battlefield.Value, instanceId, slot,
            tapped: false, presentationOwner: item);
    }

    private bool TrySummonFromAnyPrivateZone(L12PlayerState sourceOwner, int destinationPlayerIndex,
        string instanceId, string slotChoice, bool tapped, L12StackItem presentationOwner,
        bool allowResolvingSource = false)
    {
        if (!TrySummonFromAnyPrivateZone(sourceOwner, destinationPlayerIndex,
                instanceId, slotChoice, tapped, out var presentationFactSequence, allowResolvingSource))
        {
            // 11 处召唤丢弃返回值最终都汇聚到这个 wrapper：原因写在这里一次，而不是在
            // 每个调用点各写一遍，也不是从事件文本反推（见 RecordPlayerSafeEffectReason 注释）。
            RecordPlayerSafeEffectReason(presentationOwner,
                "声明的登场对象或位置已失效，或该军团当前不能登场；本次登场未发生，已支付费用不返还");
            return false;
        }
        if (presentationFactSequence is { } sequence)
            RegisterPresentationFact(presentationOwner, sequence);
        return true;
    }

    // Preserve the six-parameter private entry point used by legacy reflection
    // probes and older effect continuations; the resolving-source capability is
    // opt-in through the overload above.
    private bool TrySummonFromAnyPrivateZone(L12PlayerState sourceOwner, int destinationPlayerIndex,
        string instanceId, string slotChoice, bool tapped, L12StackItem presentationOwner)
        => TrySummonFromAnyPrivateZone(sourceOwner, destinationPlayerIndex, instanceId, slotChoice,
            tapped, presentationOwner, allowResolvingSource: false);

    private bool TrySummonFromAnyPrivateZone(L12PlayerState sourceOwner, int destinationPlayerIndex,
        string instanceId, string slotChoice, bool tapped, out long? presentationFactSequence,
        bool allowResolvingSource = false)
    {
        presentationFactSequence = null;
        if (destinationPlayerIndex < 0 || destinationPlayerIndex >= State.Players.Length)
        {
            AddEvent("effect-cancelled", sourceOwner.PlayerIndex, "声明的登场战场已失效；仅取消本次登场");
            return false;
        }

        var destination = State.Players[destinationPlayerIndex];
        if (!EmptySlots(destination).Contains(slotChoice, StringComparer.OrdinalIgnoreCase))
        {
            AddEvent("effect-cancelled", sourceOwner.PlayerIndex, "声明的登场位置已失效；不覆盖、不改选，仅取消本次登场");
            return false;
        }

        var matches = sourceOwner.Hand.Concat(sourceOwner.Graveyard).Concat(sourceOwner.Library)
            .Concat(allowResolvingSource ? sourceOwner.Resolving : Enumerable.Empty<L12CardInstance>())
            .Where(candidate => candidate.InstanceId == instanceId).ToArray();
        if (matches.Length != 1 || !IsFieldLegion(matches[0]))
        {
            // 没有声明对象（计划阶段就没有可选对象）是必发效果的空处理，不是一次结算失败。
            if (string.IsNullOrWhiteSpace(instanceId))
                AddEvent("effect-noop", sourceOwner.PlayerIndex, "发动时没有可登场的卡牌；本次登场不发生");
            else
                AddEvent("effect-cancelled", sourceOwner.PlayerIndex, "声明的登场卡牌真实实例已失效；仅取消本次登场");
            return false;
        }

        var card = matches[0];
        var fromHand = sourceOwner.Hand.Contains(card);
        if (fromHand && HandLegionBlockReasonForCurrentDisaster(sourceOwner, card) is { } handBlockReason)
        {
            AddEvent("effect-cancelled", sourceOwner.PlayerIndex, handBlockReason, card);
            return false;
        }
        if (!EffectEntryBattlefieldChoices(sourceOwner.PlayerIndex, card).Contains(destinationPlayerIndex))
        {
            AddEvent("effect-cancelled", sourceOwner.PlayerIndex,
                "该军团不能在其他玩家战场登场；仅取消本次登场");
            return false;
        }
        var fromLibrary = sourceOwner.Library.Contains(card);
        var (row, slot) = ParseSlot(slotChoice);
        if (destination.Field[row][slot] is not null)
        {
            AddEvent("effect-cancelled", sourceOwner.PlayerIndex, "声明的登场位置已失效；不覆盖、不改选，仅取消本次登场");
            return false;
        }

        sourceOwner.Hand.Remove(card);
        sourceOwner.Graveyard.Remove(card);
        sourceOwner.Library.Remove(card);
        if (allowResolvingSource) sourceOwner.Resolving.Remove(card);
        ResetCardForFieldEntry(card);
        card.OwnerIndex ??= sourceOwner.PlayerIndex;
        card.Tapped = tapped;
        card.SummonRound = State.Round;
        destination.Field[row][slot] = card;
        if (destinationPlayerIndex != sourceOwner.PlayerIndex)
            AddPlayerPublicPlacementEvent(destinationPlayerIndex, $"{card.Name}{(tapped ? "休整" : "活跃")}登场",
                card, sourceOwner.PlayerIndex, destinationPlayerIndex, row, slot);
        else
            AddEvent("put", destinationPlayerIndex, $"{card.Name}{(tapped ? "休整" : "活跃")}登场", card);
        presentationFactSequence = State.EventSequence;
        CompleteEffectLegionEntry(destinationPlayerIndex, card,
            fromHand ? "hand" : fromLibrary ? "library" : "graveyard");
        return true;
    }

    private void SummonFromAnyPrivateZone(L12PlayerState player, string instanceId, string slotChoice,
        bool tapped, L12StackItem presentationOwner)
        => _ = TrySummonFromAnyPrivateZone(player, player.PlayerIndex, instanceId, slotChoice,
            tapped, presentationOwner);

}
