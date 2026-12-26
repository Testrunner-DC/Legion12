namespace TwelveLegions.Server;

/// <summary>Batch 6J-A: legacy enter/promotion-enter effects declare public decisions before stacking.</summary>
public sealed partial class L12GameEngine
{
    private static readonly IReadOnlyDictionary<string, string> Batch6JAEnterPlans =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["EX02-0001|enter"] = "treasure-hunter",
        ["S01-0101|enter"] = "lubu", ["S01-0102|enter"] = "wuzetian",
        ["S01-0103|enter"] = "lijing", ["S01-0108|enter"] = "mulan",
        ["S01-0110|enter"] = "mozi", ["S01-0111|enter"] = "zhuge",
        ["S01-0112|enter"] = "sunwu", ["S01-0201|enter"] = "thutmose",
        ["S01-0202|enter"] = "ramses", ["S01-0205|enter"] = "horemheb",
        ["S01-0215|enter"] = "ankh",
        ["S01-0217|enter"] = "canopic-one", ["S01-0220|enter"] = "canopic-four",
        ["S01-0313|enter"] = "oddr", ["S01-0316|enter"] = "egil",
        ["S01-0317|enter"] = "gram", ["S01-0402|enter"] = "nobunaga",
        ["S01-0403|enter"] = "uesugi", ["S01-0406|enter"] = "hijikata",
        ["S01-0408|enter"] = "takasugi", ["S01-0411|enter"] = "abe",
        ["S01-0412|enter"] = "tachibana", ["S01-0416|enter"] = "inahime",
        ["S01-0417|enter"] = "kusanagi", ["S02-0003|enter"] = "court-magician",
        ["S02-0008|enter"] = "ring", ["S02-0204|enter"] = "imhotep",
        ["S02-0303|enter"] = "canute", ["S02-0401|enter"] = "takeda-search",
        ["S02-0402|enter"] = "ii-naotora",
        ["S02-0404|enter"] = "magatama-search", ["S02-0501|enter"] = "heracles-promoted-entry",
        ["S02-0501|promotion-enter"] = "heracles-promotion", ["S02-0502|enter"] = "heracles",
        ["S02-0505|promotion-enter"] = "perseus-promotion", ["S02-0506|enter"] = "perseus",
        ["S02-0513|enter"] = "morale-flip", ["S02-0518|enter"] = "theseus-flip",
        ["S02-0520|enter"] = "morale-flip-two", ["S02-0601|enter"] = "arthur",
        ["S02-0608|enter"] = "richard", ["S02-0613|enter"] = "joan",
        ["S02-0617|enter"] = "robin", ["S02-0619|enter"] = "claudia",
    };

    private static string? Batch6JAEnterPlan(string cardId, string trigger)
        => Batch6JAEnterPlans.GetValueOrDefault($"{cardId}|{trigger}");

    // Printed card-name exclusion is not source-instance exclusion. Resolve
    // the canonical catalog identity, not a stored cosmetic display label.
    private bool IsInahimePublicTarget(L12PlayerState player, L12CardInstance card)
        => IsFieldLegion(card) && !card.Hidden
            && _catalog.Cards.TryGetValue(card.CardId, out var definition)
            && !string.Equals(definition.NameZh, "稻姬本多小松", StringComparison.Ordinal)
            && FindOnField(player, card.InstanceId, out var row, out _) is not null && row == 0
            && card.Troops <= 5000 && L12StructuredCardRules.HasFaction(player, card, "gaotianyuan");

    private bool PrepareBatch6JAEnterCandidate(L12TriggerCandidate candidate)
    {
        var plan = Batch6JAEnterPlan(candidate.SourceCardId, candidate.Trigger);
        if (plan is null) return true;
        candidate.Data["batch6JAConditionLocked"] = "true";
        if (plan == "zhuge" && !RequiresPrideMasterSurcharge(candidate.Controller,
                candidate.SourceSnapshot ?? CreatePlayerCard(candidate.SourceCardId, candidate.SourceInstanceId, candidate.Controller)))
        {
            foreach (var pair in CompositeFirstSegmentData("trigger:S01-0111:enter", new Dictionary<string, List<string>>()))
                candidate.Data[pair.Key] = pair.Value;
            RefreshDeclaredPresentationSceneId(candidate,
                candidate.SourceSnapshot ?? CreatePlayerCard(candidate.SourceCardId, candidate.SourceInstanceId, candidate.Controller));
            candidate.Data["declaration-complete"] = "true";
        }
        if (plan is "canopic-one" or "canopic-four"
            && !PublicLegions(State.Players[candidate.Controller]).Any(card =>
                L12StructuredCardRules.HasFaction(State.Players[candidate.Controller], card, "taiyangcheng")))
        {
            PrepareCanopicDiscardOnlyCandidate(candidate, plan);
        }
        return true;
    }

    private static void PrepareCanopicDiscardOnlyCandidate(L12TriggerCandidate candidate, string plan)
    {
        var compositePlan = $"trigger:{candidate.SourceCardId}:enter";
        candidate.Data["compositePlan"] = compositePlan;
        if (L12CompositeEffectPlans.UsesSingleResponseEffect(compositePlan))
            candidate.Data["compositeResponseScope"] = "single-effect";
        candidate.Data["compositeSegment"] = "1";
        candidate.Data["atomicFlow"] = plan == "canopic-one" ? "canopic-one-discard" : "canopic-four-discard";
        candidate.Data["atomicContinuation"] = "true";
        candidate.Data["stackText"] = plan == "canopic-one"
            ? "卡诺匹斯罐一：随后弃置此圣物" : "卡诺匹斯罐四：随后弃置此圣物";
        candidate.Data["declaration-complete"] = "true";
    }

    private bool TryBeginBatch6JAEnterDeclaration(L12TriggerCandidate candidate, L12CardInstance source)
    {
        var plan = Batch6JAEnterPlan(candidate.SourceCardId, candidate.Trigger);
        if (plan is null) return false;
        var steps = Batch6JAEnterSteps(candidate, source, plan);
        if (steps.Count == 0 && plan == "takasugi")
        {
            // Drawing is mandatory even when there is no enemy legion to target.
            candidate.Data["batch6JAPredeclaration"] = "true";
            candidate.Data["declaration-complete"] = "true";
            return false;
        }
        if (steps.Count == 0 && plan != "zhuge" || steps.Any(step => step.RequiredDeclaredChoice is null
                && step.ValidChoices.Count < step.MinChoose))
        {
            State.PendingTriggerStackCandidates.Remove(candidate);
            if (plan is "morale-flip" or "theseus-flip" or "morale-flip-two")
                AddEvent("effect-noop", candidate.Controller,
                    $"〈{candidate.SourceName}〉没有合法处理对象：无可翻转的士气，登场效果未发动");
            AdvanceTriggerBatches();
            return true;
        }
        var result = BeginPendingActivationSequence(candidate.Controller, source, candidate.Text, steps,
            candidate.CandidateId, null, null);
        if (!result.Accepted)
            RemoveUnstackedTriggerCandidate(candidate, result.Error ?? $"〈{candidate.SourceName}〉的公开声明无法建立");
        return true;
    }

    private IEnumerable<(L12PlayerState Player, L12CardInstance Card)> FieldCounterTactics()
    {
        foreach (var player in State.Players)
        // 木马可正面置入前排。宫廷魔术师选择所有仍在战场上的反击战术。
        foreach (var row in player.Field)
        foreach (var card in row)
            if (card is not null && IsCounterTactic(card.CardId))
                yield return (player, card);
    }

    private void ResolveDeclaredCounterRemoval(L12StackItem item, string targetId)
    {
        // 响应中的反击战术也可能仍然公开，但已不在声明时的候选区域。
        var (player, card) = FieldCounterTactics().FirstOrDefault(entry => entry.Card.InstanceId == targetId);
        if (card is null || !RemoveFromField(player, card, true, "被宫廷魔术师置入墓地",
                leaveKind: L12FieldLeaveKind.PutIntoGraveyard))
            RecordTargetSettlementFailure(item, targetId, "所选反击战术已不在战场或无法置入墓地");
    }

    private List<L12ActivationSelectionStep> Batch6JAEnterSteps(L12TriggerCandidate candidate,
        L12CardInstance source, string plan)
    {
        var player = State.Players[candidate.Controller];
        var opponent = State.Players[OpposingLeader(candidate.Controller)];
        var own = PublicLegions(player).ToArray();
        var enemy = PublicLegions(opponent).ToArray();
        var steps = new List<L12ActivationSelectionStep>();
        void Optional(string text) => steps.Add(PublicTriggerStep("option", "mode", text,
            ["mode:none", "mode:use"]));
        void One(string kind, string key, string text, IEnumerable<string> choices, string? required = null,
            bool isCostSelection = false, bool allowCancel = true)
            => steps.Add(PublicTriggerStep(kind, key, text, choices, 1, 1, requiredChoice: required,
                isCostSelection: isCostSelection, allowCancel: allowCancel));
        void OneEffectOrSkip(string kind, string key, string text, IEnumerable<string> choices,
            string? required = null, bool allowCancel = true, bool isResponsePresentationTarget = false)
        {
            var materialized = choices.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (materialized.Length == 0) return;
            steps.Add(PublicTriggerStep(kind, key, text, materialized, 1, 1,
                requiredChoice: required, allowCancel: allowCancel,
                isResponsePresentationTarget: isResponsePresentationTarget));
        }
        void ManyEffectOrSkip(string kind, string key, string text, IEnumerable<string> choices, int min, int max,
            string? required = null, bool allowCancel = true, string? selectionConstraint = null)
        {
            var materialized = choices.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (materialized.Length == 0) return;
            steps.Add(PublicTriggerStep(kind, key, text, materialized, min, max, requiredChoice: required,
                allowCancel: allowCancel, selectionConstraint: selectionConstraint));
        }
        void Many(string kind, string key, string text, IEnumerable<string> choices, int min, int max,
            string? required = null, string? selectionConstraint = null, bool isCostSelection = false)
            => steps.Add(PublicTriggerStep(kind, key, text, choices, min, max, requiredChoice: required,
                selectionConstraint: selectionConstraint, isCostSelection: isCostSelection));
        // 返还士气不要求活跃，也包括已翻至神力面的士气。
        IEnumerable<string> ReturnChoices() => player.Morale.Select(card => card.InstanceId);

        switch (plan)
        {
            case "lubu":
                if (!CanReturnMorale(player, 2)) break;
                Optional("吕布：预先声明是否返还2士气发动登场效果");
                Many("target-morale", "returnCost", "吕布：预先选择返还的2张士气", ReturnChoices(), 2, 2,
                    "mode:use", isCostSelection: true);
                OneEffectOrSkip("enemy-legion", "target", "吕布：预先选择击杀目标",
                    enemy.Where(card => card.DisasterLevel is 1 or 2).Select(card => card.InstanceId), "mode:use"); break;
            case "wuzetian":
                if (!CanReturnMorale(player, 1)) break;
                Optional("武则天：预先声明是否返还1士气发动登场效果");
                One("target-morale", "returnCost", "武则天：预先选择返还的1张士气", ReturnChoices(),
                    "mode:use", isCostSelection: true);
                ManyEffectOrSkip("enemy-legion", "targets", "武则天：预先选择1至2张休整军团",
                    enemy.Where(card => card.Tapped).Select(card => card.InstanceId), 0, 2, "mode:use"); break;
            case "lijing":
                if (player.Library.Count > 0) Optional("李靖：预先声明是否展示牌库顶牌");
                break;
            case "mulan":
                if (!CanReturnMorale(player, 1)) break;
                Optional("花木兰：预先声明是否返还1士气获得冲锋");
                One("target-morale", "returnCost", "花木兰：预先选择返还的1张士气", ReturnChoices(),
                    "mode:use", isCostSelection: true); break;
            case "mozi":
                if (!CanReturnMorale(player, 1)) break;
                Optional("墨子：预先声明是否返还1士气发动登场效果");
                One("target-morale", "returnCost", "墨子：预先选择返还的1张士气", ReturnChoices(),
                    "mode:use", isCostSelection: true);
                ManyEffectOrSkip("field-legion", "targets", "墨子：预先选择1至2张天廷军团",
                    own.Where(card => L12StructuredCardRules.HasFaction(player, card, "tianting"))
                        .Select(card => card.InstanceId), 0, 2, "mode:use"); break;
            case "zhuge":
                // Private information must be seen before declaring the independent adjustment.
                break;
            case "sunwu":
                if (!CanReturnMorale(player, 1)) break;
                Optional("孙武：预先声明是否返还1士气获得下次战术免费");
                One("target-morale", "returnCost", "孙武：预先选择返还的1张士气", ReturnChoices(),
                    "mode:use", isCostSelection: true); break;
            case "thutmose": One("enemy-legion", "target", "图特摩斯三世：预先选择击杀目标",
                enemy.Where(card => card.Troops <= 5000).Select(card => card.InstanceId),
                allowCancel: false); break;
            case "ramses": Many("field-legion", "targets", "拉美西斯二世：预先选择1至3张其他太阳城军团并确定顺序",
                own.Where(card => L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")
                        && card.CardId != source.CardId)
                    .Select(card => card.InstanceId), 1, 3); break;
            case "horemheb":
                var tombGuards = own.Where(card => card.CardId == "S01-0212").ToArray();
                if (tombGuards.Length == 0) break;
                Optional("霍列姆赫布：预先声明是否弃置陵墓守卫获得冲锋");
                One("field-legion", "discardCost", "霍列姆赫布：预先选择弃置的陵墓守卫",
                    tombGuards.Select(card => card.InstanceId), "mode:use", isCostSelection: true); break;
            case "ankh": One("field-legion", "target", "安卡神碑：选择本回合兵力+2000的陵墓守卫",
                own.Where(card => card.CardId == "S01-0212").Select(card => card.InstanceId),
                allowCancel: false); break;
            case "canopic-one": One("field-legion", "targets", "卡诺匹斯罐一：选择本回合兵力+2000并获得强攻的太阳城军团",
                own.Where(card => L12StructuredCardRules.HasFaction(player, card, "taiyangcheng"))
                    .Select(card => card.InstanceId), allowCancel: false); break;
            case "canopic-four": steps.Add(PublicTriggerStep("field-legion", "targets",
                "卡诺匹斯罐四：选择最多2张太阳城军团获得免死",
                own.Where(card => L12StructuredCardRules.HasFaction(player, card, "taiyangcheng"))
                    .Select(card => card.InstanceId), 0, 2, allowCancel: false)); break;
            case "oddr": Optional("神箭奥德尔：预先声明是否承受1点主宰伤害并抽1张牌"); break;
            case "egil":
                if (player.Library.Count < 2) break;
                Optional("夺命诗人埃吉尔：预先声明是否支付主宰伤害与牌库费用");
                OneEffectOrSkip("enemy-legion", "target", "夺命诗人埃吉尔：预先选择兵力-2000目标",
                    enemy.Select(card => card.InstanceId), "mode:use"); break;
            case "gram":
                if (player.Library.Count < 2) break;
                Optional("神剑格拉墨：预先声明是否弃置牌库顶2张发动效果");
                OneEffectOrSkip("enemy-legion", "target", "神剑格拉墨：预先选择返回牌库底目标",
                    enemy.Where(card => card.Troops <= 3000 && !L12SpecialDeckRules.IsDerivedSpecialCard(card))
                        .Select(card => card.InstanceId), "mode:use"); break;
            case "nobunaga": One("enemy-legion", "target", "织田信长：预先选择击杀目标",
                enemy.Where(card => L12StructuredCardRules.CurrentCostAtMost(card, 4)).Select(card => card.InstanceId),
                allowCancel: false); break;
            case "uesugi":
            {
                var x = State.Players.SelectMany(owner => owner.Field[1]).Count(card => card is { CardType: "tactic" });
                One("enemy-legion", "target", $"上杉谦信：预先选择费用不高于{x}的击杀目标",
                    enemy.Where(card => L12StructuredCardRules.CurrentCostAtMost(card, x)).Select(card => card.InstanceId),
                    allowCancel: false); break;
            }
            case "hijikata":
            {
                var costTwoTargets = enemy.Where(card => L12StructuredCardRules.CurrentCostAtMost(card, 2)).ToArray();
                ManyEffectOrSkip("enemy-legion", "targets",
                    "土方岁三：选择最多2张军团；其中1张费用不高于2，另1张费用不高于1",
                    costTwoTargets.Select(card => card.InstanceId), 1, Math.Min(2, costTwoTargets.Length),
                    allowCancel: false, selectionConstraint: "hijikata-entry-targets");
                break;
            }
            case "takasugi":
                // The target is public before response; the draw still happens at resolution.
                if (enemy.Length > 0)
                    One("enemy-legion", "target", "高杉晋作：预先选择抽牌后本回合费用-2的对方军团",
                        enemy.Select(card => card.InstanceId), allowCancel: false);
                break;
            case "abe": One("field-legion", "target", "安倍晴明：预先选择获得免死的我方军团",
                own.Select(card => card.InstanceId), allowCancel: false); break;
            case "tachibana": One("enemy-legion", "target", "立花誾千代：预先选择费用-3目标",
                enemy.Select(card => card.InstanceId), allowCancel: false); break;
            case "inahime": One("field-legion", "target", "稻姬：选择我方前排1张〈稻姬本多小松〉以外兵力不高于5000的高天原军团",
                PublicLegions(player).Where(card => IsInahimePublicTarget(player, card))
                    .Select(card => card.InstanceId), allowCancel: false); break;
            case "kusanagi": One("enemy-legion", "target", "草薙剑：预先选择费用不高于2的击杀目标",
                enemy.Where(card => L12StructuredCardRules.CurrentCostAtMost(card, 2)).Select(card => card.InstanceId),
                allowCancel: false); break;
            case "court-magician":
            {
                var counters = FieldCounterTactics().Select(entry => entry.Card.InstanceId).ToArray();
                if (counters.Length == 0) break;
                Optional("宫廷魔术师：预先声明是否发动登场效果");
                One("field-card", "target", "宫廷魔术师：预先选择场上的反击目标", counters, "mode:use"); break;
            }
            case "ring":
                // 牌库中的命中身份和是否命中都是隐藏信息；声明阶段只能使用公开的牌库数量。
                // 玩家支付弃牌费用后，合法结算才查看并处理未命中/展示加入手牌。
                if (player.Hand.Count == 0 || player.Library.Count == 0) break;
                Optional("万物统御之戒：预先声明是否弃置1张手牌检索");
                One("hand-card", "discardCost", "万物统御之戒：私密选择弃置的手牌",
                    player.Hand.Select(card => card.InstanceId), "mode:use", isCostSelection: true); break;
            case "arthur":
                if (player.SpecialZones.Runes < 1) break;
                Optional(FindKingsSwordOwner(player) is null
                    ? "亚瑟王：预先声明是否消耗1符文发动登场效果"
                    : "场上已存在〈王者之剑〉。若继续发动，仍会消耗1符文，但不会叠放、生成或转移〈王者之剑〉。");
                One("option", "runeCost", "亚瑟王：预先声明1符文费用", ["rune-count:1"],
                    "mode:use", isCostSelection: true); break;
            case "heracles-promoted-entry": Optional("赫拉克勒斯·晋升：预先声明是否对双方主宰造成非致命伤害"); break;
            case "heracles": Optional("赫拉克勒斯：预先声明是否抽2后弃1"); break;
            case "morale-flip" or "theseus-flip" or "morale-flip-two":
                OneEffectOrSkip("target-morale", "target", $"{source.Name}：预先选择翻转的我方士气",
                    player.Morale.Where(card => CanFlipMoraleToGodPower(card, plan == "theseus-flip"))
                        .Select(card => card.InstanceId), isResponsePresentationTarget: true);
                break;
            case "joan":
                if (player.Hand.Count == 0) break;
                Optional("圣女贞德：预先声明是否弃置1张手牌发动效果");
                One("hand-card", "discardCost", "圣女贞德：私密选择弃置的手牌",
                    player.Hand.Select(card => card.InstanceId), "mode:use", isCostSelection: true); break;
            case "robin":
                if (!EmptySlots(player).Any()) break;
                Optional("罗宾汉：预先声明是否从私密区域选择侍从骑士登场");
                One("field-slot", "entrySlot", "罗宾汉：预先选择公开登场位置", EmptySlots(player), "mode:use"); break;
            case "claudia":
                if (player.SpecialZones.Runes < 1) break;
                Optional("克劳迪娅：预先声明是否消耗1符文发动效果");
                One("option", "runeCost", "克劳迪娅：预先声明1符文费用", ["rune-count:1"],
                    "mode:use", isCostSelection: true);
                OneEffectOrSkip("enemy-legion", "target", "克劳迪娅：预先选择兵力-2000目标",
                    enemy.Select(card => card.InstanceId), "mode:use"); break;
            case "richard": Optional("狮心王理查一世：预先声明是否叠放最多3张侍从骑士"); break;
            case "treasure-hunter" or "magatama-search" or "takeda-search": Optional($"〈{source.Name}〉：预先声明是否查看牌库并检索"); break;
            case "canute":
            {
                var targets = own.Concat(player.Graveyard).Where(card => card.CardType == "legion"
                    && L12StructuredCardRules.HasFaction(player, card, "asgard")
                    && card.InstanceId != source.InstanceId && HasDeathTrigger(card))
                    .Select(card => card.InstanceId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if (targets.Length == 0) break;
                Optional("卡纽特大帝：预先声明是否触发阿斯加德军团的阵亡效果");
                Many("cards", "targets", "卡纽特大帝：预先选择1至2张非同名目标", targets, 1, 2,
                    "mode:use", "distinct-card-names"); break;
            }
            case "ii-naotora":
            {
                var targets = own.Where(card => L12StructuredCardRules.HasFaction(player, card, "gaotianyuan")
                        && CanReadyCardByEffect(card))
                    .Select(card => card.InstanceId).ToArray();
                if (player.Hand.Count == 0) break;
                Optional("井伊直虎：预先声明是否弃置1张手牌发动效果");
                One("hand-card", "discardCost", "井伊直虎：私密选择弃置的手牌",
                    player.Hand.Select(card => card.InstanceId), "mode:use", isCostSelection: true);
                OneEffectOrSkip("field-legion", "target", "井伊直虎：预先选择转为活跃的高天原军团", targets, "mode:use"); break;
            }
            case "imhotep":
            {
                if (player.Hand.Count >= opponent.Hand.Count) break;
                var targets = player.Graveyard.Where(card => L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")
                    && card.CardType == "legion" && card.Cost >= 6).Select(card => card.InstanceId).ToArray();
                if (targets.Length == 0) break;
                Optional("伊姆何泰普：预先声明是否回收墓地军团");
                One("grave-card", "target", "伊姆何泰普：预先选择墓地目标", targets, "mode:use"); break;
            }
            case "perseus":
            {
                var targets = player.Graveyard.Where(card => card.CardId == "S02-0505").Select(card => card.InstanceId).ToArray();
                if (player.Hand.Count == 0) break;
                Optional("珀尔修斯：预先声明是否弃牌回收晋升者");
                One("hand-card", "discardCost", "珀尔修斯：私密选择弃置的手牌",
                    player.Hand.Select(card => card.InstanceId), "mode:use", isCostSelection: true);
                OneEffectOrSkip("grave-card", "target", "珀尔修斯：预先选择墓地晋升者", targets, "mode:use"); break;
            }
            case "heracles-promotion":
            {
                var hand = player.Hand.Where(card => card.CardType == "legion").ToArray();
                if (hand.Length == 0) break;
                Optional("赫拉克勒斯·晋升：预先声明是否展示军团并放回牌库顶");
                One("hand-card", "discardCost", "赫拉克勒斯·晋升：私密选择展示并放回牌库顶的军团",
                    hand.Select(card => card.InstanceId), "mode:use", isCostSelection: true);
                if (enemy.Length > 0)
                    steps.Add(PublicTriggerStep("enemy-legion", "target",
                        "赫拉克勒斯·晋升：选择费用不高于所展示军团的击杀目标",
                        enemy.Select(card => card.InstanceId), referenceKey: "discardCost", requiredChoice: "mode:use"));
                break;
            }
            case "perseus-promotion":
                if (!enemy.Any(card => card.Tapped)) break;
                Optional("珀尔修斯·晋升：预先声明是否锁定休整军团");
                One("enemy-legion", "target", "珀尔修斯·晋升：预先选择休整目标",
                    enemy.Where(card => card.Tapped).Select(card => card.InstanceId), "mode:use"); break;
        }
        return steps;
    }

    // 展示牌确定后才知道上限。没有合格对象时只略过击杀选择，仍要支付已决定的费用。
    private bool SkipUnaffordableShownLegionTargets(L12PendingActivation activation, L12ActivationSelectionStep step)
    {
        if (step.Kind != "enemy-legion" || step.ReferenceDeclarationKey != "discardCost") return false;
        var shownId = activation.DeclaredValues.GetValueOrDefault(step.ReferenceDeclarationKey, []).SingleOrDefault();
        var shown = State.Players[activation.Controller].Hand.FirstOrDefault(card => card.InstanceId == shownId);
        if (shown is not { CardType: "legion", HasPrintedCost: true }) return false;
        step.ValidChoices.RemoveAll(id => DeclaredEnemyTarget(activation.Controller, id,
            card => L12StructuredCardRules.CurrentCostAtMost(card, shown.CurrentCost)) is null);
        return step.ValidChoices.Count == 0;
    }

    private bool TryCompleteBatch6JAEnterDeclaration(L12TriggerCandidate candidate, L12PendingActivation activation)
    {
        var plan = Batch6JAEnterPlan(candidate.SourceCardId, candidate.Trigger);
        if (plan is null) return false;
        var player = State.Players[candidate.Controller];
        var source = FindAuthoritativeCard(candidate.SourceInstanceId) ?? candidate.SourceSnapshot
            ?? CreatePlayerCard(candidate.SourceCardId, candidate.SourceInstanceId, candidate.Controller);
        var mode = activation.DeclaredValues.GetValueOrDefault("mode", []).SingleOrDefault();
        var preserve = plan is "zhuge" or "richard";
        if (mode == "mode:none" && !preserve)
        {
            State.PendingTriggerStackCandidates.Remove(candidate);
            AddEvent("ability-cancelled", candidate.Controller, $"〈{candidate.SourceName}〉未发动，未生成空堆叠项");
            AdvanceTriggerBatches();
            return true;
        }
        var currentSteps = Batch6JAEnterSteps(candidate, source, plan);
        string? error = currentSteps.Count == 0 && plan != "zhuge" ? $"〈{candidate.SourceName}〉的声明条件或对象已失效；效果未入栈" : null;
        foreach (var step in currentSteps)
        {
            if (step.RequiredDeclaredChoice is { } required
                && !activation.DeclaredValues.Values.Any(values => values.Contains(required,
                    StringComparer.OrdinalIgnoreCase))) continue;
            var values = activation.DeclaredValues.GetValueOrDefault(step.DeclarationKey ?? string.Empty, []);
            if (SkipUnaffordableShownLegionTargets(activation, step) && values.Count == 0) continue;
            if (values.Count < step.MinChoose || values.Count > step.MaxChoose
                || values.Distinct(StringComparer.OrdinalIgnoreCase).Count() != values.Count
                || values.Any(value => !step.ValidChoices.Contains(value, StringComparer.OrdinalIgnoreCase)))
                error = $"〈{candidate.SourceName}〉的公开声明已失效；未支付费用且效果未入栈";
        }
        if (plan == "hijikata")
        {
            var selected = activation.DeclaredValues.GetValueOrDefault("targets", []);
            if (selected.Count == 2 && !selected.Any(id => DeclaredEnemyTarget(candidate.Controller, id,
                    card => L12StructuredCardRules.CurrentCostAtMost(card, 1)) is not null))
                error = "土方岁三选择2张时，其中至少1张费用必须不高于1；效果未入栈";
        }
        if (plan == "canute")
        {
            var selected = activation.DeclaredValues.GetValueOrDefault("targets", []);
            var names = selected.Select(id => FindAuthoritativeCard(id)?.Name).Where(name => name is not null).ToArray();
            if (names.Distinct(StringComparer.Ordinal).Count() != names.Length)
                error = "卡纽特大帝的公开目标必须非同名；效果未入栈";
        }
        if (plan == "heracles-promotion" && mode == "mode:use")
        {
            var handId = activation.DeclaredValues.GetValueOrDefault("discardCost", []).SingleOrDefault();
            var shown = player.Hand.FirstOrDefault(card => card.InstanceId == handId && card.CardType == "legion");
            var targetId = activation.DeclaredValues.GetValueOrDefault("target", []).SingleOrDefault();
            var target = DeclaredEnemyTarget(candidate.Controller, targetId);
            if (shown is null || !shown.HasPrintedCost || targetId is not null
                && (target is null || !L12StructuredCardRules.CurrentCostAtMost(target, shown.CurrentCost)))
                error = "赫拉克勒斯·晋升声明的手牌军团或击杀目标已失效；效果未入栈";
        }
        if (error is not null)
        {
            RemoveUnstackedTriggerCandidate(candidate, error);
            return true;
        }

        candidate.Data["declaration-committing"] = "true";
        if (mode == "mode:use")
        {
            var morale = activation.DeclaredValues.GetValueOrDefault("returnCost", []);
            if (morale.Count > 0) _ = ReturnSelectedMoraleById(player, morale, morale.Count);
            if (activation.DeclaredValues.GetValueOrDefault("runeCost", []).Count > 0)
                _ = L12S2ZoneOps.SpendRunes(player, 1);
            var discard = activation.DeclaredValues.GetValueOrDefault("discardCost", []).SingleOrDefault();
            if (discard is not null)
            {
                if (plan == "heracles-promotion")
                {
                    var card = player.Hand.First(entry => entry.InstanceId == discard);
                    candidate.Data["heracles-shown-cost"] = card.CurrentCost.ToString();
                    player.Hand.Remove(card); ResetCardForPrivateZone(card); player.Library.Insert(0, card);
                    AddPresentationEvent("reveal", candidate.Controller,
                        $"赫拉克勒斯·晋升展示〈{card.Name}〉并放回牌库顶部",
                        "S02-0501", "promotion-cost-declaration", card);
                    PublishLibraryReturn(candidate.Controller, candidate.Controller, "top", [card], true);
                }
                else if (plan == "horemheb")
                {
                    var guard = FindOnField(player, discard, out _, out _);
                    if (guard is not null)
                        RemoveFromField(player, guard, true, "被霍列姆赫布作为费用弃置",
                            leaveKind: L12FieldLeaveKind.Discard);
                }
                else MoveHandToGrave(player, discard, causedByEffect: false);
            }
            if (plan is "oddr" or "egil"
                && !PayMasterDamageCostAndCanContinue(candidate.Controller, 1, $"{candidate.SourceName}登场效果费用")) return true;
            if (plan is "egil" or "gram")
            {
                Mill(player, 2, $"{candidate.SourceName}登场效果费用");
                if (State.Phase == L12Phase.GameOver) return true;
            }
        }
        foreach (var pair in activation.DeclaredValues)
            candidate.Data[$"declared:{pair.Key}"] = string.Join('|', pair.Value);
        if (plan is "takasugi" or "morale-flip" or "theseus-flip" or "morale-flip-two")
            candidate.Data["batch6JAPredeclaration"] = "true";
        if (plan == "hijikata")
        {
            var selected = activation.DeclaredValues.GetValueOrDefault("targets", []);
            var broad = selected.FirstOrDefault(id => selected.Count == 1
                || selected.Any(other => other != id && DeclaredEnemyTarget(candidate.Controller, other,
                    card => L12StructuredCardRules.CurrentCostAtMost(card, 1)) is not null));
            var low = selected.FirstOrDefault(id => id != broad && DeclaredEnemyTarget(candidate.Controller, id,
                card => L12StructuredCardRules.CurrentCostAtMost(card, 1)) is not null);
            var declared = new Dictionary<string, List<string>>(activation.DeclaredValues,
                StringComparer.OrdinalIgnoreCase)
            {
                ["broadTarget"] = [broad ?? "mode:none"],
                ["lowTarget"] = [low ?? "mode:none"],
            };
            foreach (var pair in CompositeFirstSegmentData("trigger:S01-0406:enter", declared))
                candidate.Data[pair.Key] = pair.Value;
            RefreshDeclaredPresentationSceneId(candidate, source);
        }
        else if (plan == "zhuge")
            foreach (var pair in CompositeFirstSegmentData("trigger:S01-0111:enter", activation.DeclaredValues)) candidate.Data[pair.Key] = pair.Value;
        else if (plan == "canopic-one")
            foreach (var pair in CompositeFirstSegmentData("trigger:S01-0217:enter", activation.DeclaredValues)) candidate.Data[pair.Key] = pair.Value;
        else if (plan == "canopic-four")
        {
            // Zero is a valid target declaration, not cancellation of the whole entry ability.
            // Reuse the no-target path so only the subsequent discard clause enters the
            // canonical single-effect response window; Absolute Defense still negates it.
            if (activation.DeclaredValues.GetValueOrDefault("targets", []).Count == 0)
            {
                PrepareCanopicDiscardOnlyCandidate(candidate, plan);
                RefreshDeclaredPresentationSceneId(candidate, source);
            }
            else
                foreach (var pair in CompositeFirstSegmentData("trigger:S01-0220:enter", activation.DeclaredValues))
                    candidate.Data[pair.Key] = pair.Value;
        }
        else if (plan == "heracles")
        {
            foreach (var pair in CompositeFirstSegmentData("trigger:S02-0502:enter", activation.DeclaredValues))
                candidate.Data[pair.Key] = pair.Value;
            RefreshDeclaredPresentationSceneId(candidate, source);
        }
        candidate.Data.Remove("declaration-committing");
        candidate.Data["declaration-complete"] = "true";
        AdvanceTriggerBatches();
        return true;
    }

    private bool TryResolveBatch6JAEnterEffect(L12StackItem item, L12CardInstance source)
    {
        if (TryResolveDrawDiscardSegment(item, source)) return true;
        var plan = Batch6JAEnterPlan(item.SourceCardId, item.Trigger);
        if (plan is null && !AtomicFlowKey(item, source).StartsWith("batch6ja-", StringComparison.OrdinalIgnoreCase)) return false;
        return ResolveBatch6JAEnterEffect(item, source, plan);
    }

    /// <summary>
    /// 登场公开声明中的“对方军团”始终指结算时仍在对方战场、公开且处于军团状态的
    /// 实例。声明时通过候选筛选不等于结算资格；响应可令已声明对象离场、覆盖或改变
    /// 为非军团，也可改变兵力/费用等附加门槛。
    /// </summary>
    private L12CardInstance? ResolveDeclaredEntryEnemyLegion(L12StackItem item, string? targetId,
        Func<L12CardInstance, bool>? predicate, string requirement)
    {
        var target = DeclaredEnemyTarget(item.Controller, targetId, predicate);
        if (target is null)
            RecordTargetSettlementFailure(item, targetId,
                $"所选军团已离场、被覆盖、不再是军团，或不再满足{requirement}",
                "所选公开军团已离场或不再符合当前条件");
        return target;
    }

    private bool ResolveBatch6JAEnterEffect(L12StackItem item, L12CardInstance source, string? plan)
    {
        var player = State.Players[item.Controller];
        var opponent = State.Players[OpposingLeader(item.Controller)];
        string One(string key) => PublicTriggerDeclared(item, key).Split('|', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        string[] Many(string key) => PublicTriggerDeclared(item, key).Split('|', StringSplitOptions.RemoveEmptyEntries);
        var flow = AtomicFlowKey(item, source);
        if (flow == "zhuge-reveal")
        {
            var next = State.DisasterDeck.FirstOrDefault();
            AddEvent("private-disaster-reveal", item.Controller, next is null ? "诸葛亮查看天灾牌库：没有下一张天灾" : $"诸葛亮查看下一张天灾：{next.Name}", next is null ? [] : [next]);
            ConfirmPrivateCardView(item, next is null ? "诸葛亮：天灾牌库没有下一张天灾" : "诸葛亮：查看下一张天灾", next is null ? [] : [next]);
            return true;
        }
        if (flow == "zhuge-disaster")
        {
            if (int.TryParse(One("disasterValue"), out var delta))
                AdjustDisasterValue(delta, item.Controller, $"诸葛亮将天灾值{(delta > 0 ? "增加" : "减少")}1");
            FinishStackItem(item); return true;
        }
        if (flow is "canopic-one" or "canopic-four")
        {
            var targets = ResolveDeclaredOwnLegionTargets(item, Many("targets"),
                card => L12StructuredCardRules.HasFaction(player, card, "taiyangcheng"),
                "发动时没有选择太阳城军团", "所选对象已离场、不再是军团或不再具有太阳城阵营");
            foreach (var target in targets)
            {
                if (flow.EndsWith("one", StringComparison.OrdinalIgnoreCase))
                { AddTimedModifier(target, 2000, 0, State.TurnSerial, source.Name); GrantStrongAttack(target); }
                else GrantImmortalUntilNextTurnStart(target, item.Controller);
            }
            FinishStackItem(item); return true;
        }
        if (flow is "canopic-one-discard" or "canopic-four-discard")
        {
            if (FindAuthoritativeCard(item.SourceInstanceId) is { } relic) DiscardRelic(player, relic);
            FinishStackItem(item); return true;
        }
        if (flow is "hijikata-kill-broad" or "hijikata-kill-low")
        {
            var broad = flow == "hijikata-kill-broad";
            var key = broad ? "broadTarget" : "lowTarget";
            var maximum = broad ? 2 : 1;
            var targetId = CompositeDeclared(item, key).SingleOrDefault();
            if (targetId == "mode:none")
                RecordTargetSettlementFailure(item, null,
                    $"发动时没有另一张费用不高于{maximum}的合法军团");
            else if (DeclaredEnemyTarget(item.Controller, targetId,
                         card => L12StructuredCardRules.CurrentCostAtMost(card, maximum)) is not null)
                KillTarget(item, targetId!, "被土方岁三击杀");
            else
                RecordTargetSettlementFailure(item, targetId,
                    $"所选军团已离场、不再是军团或当前费用已高于{maximum}");
            FinishStackItem(item);
            return true;
        }

        switch (plan)
        {
            case "lubu":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"),
                    card => card.DisasterLevel is 1 or 2, "天灾等级为1或2") is { } lubuTarget)
                    KillTarget(item, lubuTarget.InstanceId, "被吕布效果击杀");
                break;
            case "wuzetian":
                ResolveDeclaredEnemyTargets(item, Many("targets"), card => card.Tapped,
                    (_, target) => LockUntilNextResetByEffect(item, target),
                    "发动时没有选择休整的对方军团", "所选军团已离场、被覆盖、不再是军团或已转为活跃");
                break;
            case "lijing": BeginLiJingEffect(item); return true;
            case "mulan": if (FindOnField(player, item.SourceInstanceId, out _, out _) is { } mulan) mulan.HasCharge = true; break;
            case "mozi":
                foreach (var target in ResolveDeclaredOwnLegionTargets(item, Many("targets"),
                             card => L12StructuredCardRules.HasFaction(player, card, "tianting"),
                             "发动时没有选择天廷军团", "所选对象已离场、不再是军团或不再具有天廷阵营"))
                    GrantImmortalUntilNextTurnStart(target, item.Controller);
                break;
            case "sunwu": player.FreeTacticCount++; break;
            case "kusanagi":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"),
                    card => L12StructuredCardRules.CurrentCostAtMost(card, 2), "当前费用不高于2") is { } kusanagiTarget)
                    KillTarget(item, kusanagiTarget.InstanceId, $"被{source.Name}击杀");
                break;
            case "thutmose":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"), card => card.Troops <= 5000,
                    "当前兵力不高于5000") is { } thutmoseTarget)
                    KillTarget(item, thutmoseTarget.InstanceId, $"被{source.Name}击杀");
                break;
            case "nobunaga":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"),
                    card => L12StructuredCardRules.CurrentCostAtMost(card, 4), "当前费用不高于4") is { } nobunagaTarget)
                    KillTarget(item, nobunagaTarget.InstanceId, $"被{source.Name}击杀");
                break;
            case "ramses":
            {
                var inherited = L12StructuredCardRules.HasSummonTurnCounterTacticProtection(source, State.Round);
                var targets = ResolveDeclaredOwnLegionTargets(item, Many("targets"),
                        card => L12StructuredCardRules.HasFaction(player, card, "taiyangcheng")
                            && !string.Equals(card.Name, source.Name, StringComparison.Ordinal),
                        "发动时没有选择其他太阳城军团",
                        "所选对象已离场、不再是军团、不再具有太阳城阵营或与来源同名")
                    .Where(target => HasImmediateEffect(target, "enter")).ToArray();
                RegisterRamsesDelegateContinuation(item, targets.Select(target =>
                    (target, $"{source.Name}再次发动{target.Name}的登场时效果")).ToArray(), inherited);
                FinishStackItem(item);
                return true;
            }
            case "horemheb": if (FindOnField(player, item.SourceInstanceId, out _, out _) is { } horemheb) horemheb.HasCharge = true; break;
            case "ankh":
                if (ResolveDeclaredOwnLegionTarget(item, One("target"),
                        card => card.CardId == "S01-0212", "卡名为〈陵墓守卫〉") is { } ankh)
                    ApplyPlayerThisTurnTroopsModifier(ankh, 2000, item.Controller, source.Name);
                break;
            case "oddr": Draw(player, 1); break;
            case "egil":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"), null, "对方军团条件") is { } egilTarget)
                    ApplyPlayerThisTurnTroopsModifier(egilTarget, -2000, OpposingLeader(item.Controller), source.Name);
                break;
            case "gram":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"),
                    card => card.Troops <= 3000 && !L12SpecialDeckRules.IsDerivedSpecialCard(card),
                    "当前兵力不高于3000且不是衍生特殊卡") is { } gramTarget)
                    ReturnEnemyFieldToLibraryBottom(item.Controller, gramTarget.InstanceId);
                break;
            case "uesugi":
            {
                var maximum = State.Players.SelectMany(owner => owner.Field[1])
                    .Count(card => card is { CardType: "tactic" });
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"),
                    card => L12StructuredCardRules.CurrentCostAtMost(card, maximum), $"当前费用不高于{maximum}") is { } uesugiTarget)
                    KillTarget(item, uesugiTarget.InstanceId, "被上杉谦信击杀");
                break;
            }
            // 升级前检查点中的旧整段StackItem继续使用集合匹配；新声明均走上方
            // hijikata-kill-broad / hijikata-kill-low 两段结构流程。
            case "hijikata":
            {
                var declared = Many("targets");
                var current = declared.Select(id => DeclaredEnemyTarget(item.Controller, id,
                        card => L12StructuredCardRules.CurrentCostAtMost(card, 2)))
                    .Where(card => card is not null).Cast<L12CardInstance>().ToArray();
                var resolved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (declared.Length == 1)
                {
                    if (current.FirstOrDefault() is { } only) resolved.Add(only.InstanceId);
                }
                else
                {
                    // 同一弹框不要求玩家为两项击杀手动分配角色。结算时以声明顺序
                    // 保留“不高于2”的对象，再从另一对象中寻找“不高于1”的对象；
                    // 若顺序中的前者已失效，则交换匹配以尽量结算仍合法的部分。
                    var broad = current.FirstOrDefault(card =>
                        current.Any(other => other.InstanceId != card.InstanceId
                            && L12StructuredCardRules.CurrentCostAtMost(other, 1)));
                    var low = broad is null
                        ? current.FirstOrDefault(card => L12StructuredCardRules.CurrentCostAtMost(card, 1))
                        : current.First(card => card.InstanceId != broad.InstanceId
                            && L12StructuredCardRules.CurrentCostAtMost(card, 1));
                    broad ??= current.FirstOrDefault();
                    if (broad is not null) resolved.Add(broad.InstanceId);
                    if (low is not null && low.InstanceId != broad?.InstanceId) resolved.Add(low.InstanceId);
                }
                foreach (var id in declared.Where(id => !resolved.Contains(id)))
                    RecordTargetSettlementFailure(item, id,
                        "所选军团已离场、当前费用高于2，或另一项要求的当前费用已高于1");
                if (resolved.Count > 0 && resolved.Count < declared.Length)
                    item.Data["effectResultStatus"] = "resolved";
                if (!ResolveSequentialEffectKills(item, declared.Where(resolved.Contains), "被土方岁三击杀"))
                    return true;
                break;
            }
            case "takasugi":
                if (!Draw(player, 1))
                {
                    SetWinner(OpposingLeader(item.Controller), "高杉晋作效果抽牌时牌库为空");
                    FinishStackItem(item);
                    return true;
                }
                if (item.Data.GetValueOrDefault("batch6JAPredeclaration") != "true")
                {
                    // Restore of a pre-change V2 checkpoint keeps its original continuation.
                    var legacyTargets = PublicLegions(opponent).Select(card => card.InstanceId).ToArray();
                    if (legacyTargets.Length == 0) break;
                    CreateResolutionChoicePrompt(item, "enemy-legion", "高杉晋作：抽牌后选择对方1张军团，本回合费用-2",
                        legacyTargets, "takasugi-enter-target", []);
                    return true;
                }
                var takasugiTargetId = One("target");
                if (takasugiTargetId.Length == 0) break;
                if (DeclaredEnemyTarget(item.Controller, takasugiTargetId) is { } takasugiTarget)
                    AddTimedModifier(takasugiTarget, 0, -2, State.TurnSerial, source.Name);
                else
                    RecordTargetSettlementFailure(item, takasugiTargetId,
                        $"{DeclaredPublicTargetLabel(item, takasugiTargetId)}已离场、被覆盖或不再是对方军团");
                break;
            case "abe":
                if (ResolveDeclaredOwnLegionTarget(item, One("target"), null, "我方军团条件") is { } abe)
                    GrantImmortalUntilNextTurnStart(abe, item.Controller);
                break;
            case "tachibana":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"), null, "对方军团条件") is { } tachibanaTarget)
                    AddTimedModifier(tachibanaTarget, 0, -3, State.TurnSerial, source.Name);
                break;
            case "inahime":
                if (ResolveDeclaredOwnLegionTarget(item, One("target"), card =>
                        IsInahimePublicTarget(player, card),
                        "卡名非〈稻姬本多小松〉、位于前排、兵力不高于5000且具有高天原阵营") is { } ina)
                    ApplyPlayerThisTurnTroopsModifier(ina, 1000, item.Controller, source.Name);
                break;
            case "court-magician":
                ResolveDeclaredCounterRemoval(item, One("target"));
                break;
            case "ring":
            {
                var candidates = player.Library.Where(card => card.Faction == "universal").ToArray();
                if (candidates.Length == 0) { ShuffleLibrary(player, "万物统御之戒检索未命中"); break; }
                CreatePrompt(item.Controller, "library-search", "万物统御之戒：选择牌库1张【通用】卡牌展示并加入手牌",
                    candidates.Select(card => card.InstanceId), 1, 1, "card-effect", item.StackItemId,
                    data: BuildS2RingSearchPromptData(candidates,
                        new() { ["action"] = "s2-ring-search" })); return true;
            }
            case "arthur":
                if (FindKingsSwordOwner(player) is { } existingSwordOwner)
                    AddEvent("effect-noop", item.Controller,
                        $"〈王者之剑〉为 Limit 1，符文已消耗；剑仍叠放在〈{existingSwordOwner.Name}〉下方，本次效果无事发生",
                        source, existingSwordOwner);
                else if (FindOnField(player, item.SourceInstanceId, out _, out _) is { } arthur)
                {
                    var sword = player.Graveyard.FirstOrDefault(card => card.CardId == "S02-06S2")
                        ?? CreateCard("S02-06S2", $"p{item.Controller}-arthur-sword-{State.TurnSerial}");
                    ApplyAlternateArt(item.Controller, sword);
                    player.Graveyard.Remove(sword);
                    ResetCardForFieldEntry(sword);
                    sword.OwnerIndex = item.Controller;
                    arthur.AttachedCards.Add(sword);
                    RecalculateContinuousTroops();
                    AddEvent("attach", item.Controller, "〈王者之剑〉叠放至〈亚瑟王〉下方", arthur, sword);
                }
                break;
            case "heracles-promoted-entry": foreach (var seat in State.Players) DamageMasterNonLethal(seat.PlayerIndex, 1, "赫拉克勒斯·晋升登场效果"); break;
            case "heracles":
                if (!Draw(player, 2)) { SetWinner(OpposingLeader(item.Controller), "赫拉克勒斯登场效果抽牌时牌库为空"); break; }
                var discardChoices = player.Hand.ToArray();
                CreatePrompt(item.Controller, "hand-card", "赫拉克勒斯：抽取2张牌后弃置1张手牌",
                    discardChoices.Select(card => card.InstanceId), 1, 1, "card-effect", item.StackItemId,
                    data: BuildS2HeraclesDiscardPromptData(discardChoices,
                        new() { ["action"] = "s2-olympus-draw-discard" })); return true;
            case "morale-flip" or "theseus-flip" or "morale-flip-two":
                if (item.Data.GetValueOrDefault("batch6JAPredeclaration") != "true")
                    return PromptS2FlipMorale(item, source, optional: true, onlyTapped: plan == "theseus-flip");
                return ResolveDeclaredS2FlipMorale(item, source, One("target"), plan == "theseus-flip");
            case "joan": ProtectMasterUntilNextTurnStart(player, item.Controller); break;
            case "robin":
            {
                var candidates = player.Hand.Concat(player.Library).Concat(player.Graveyard).Where(card => card.CardId == "S02-0609").ToArray();
                if (candidates.Length == 0) break;
                item.Data["declared:entrySlot"] = One("entrySlot");
                var data = new Dictionary<string, string> { ["action"] = "s2-robin-summon-squire", ["skip"] = "不发动" };
                foreach (var candidate in candidates)
                {
                    AddPromptCardData(data, candidate);
                    data[$"{candidate.InstanceId}:zone"] = player.Hand.Contains(candidate) ? "手牌"
                        : player.Library.Contains(candidate) ? "牌库" : "墓地";
                }
                if (candidates.Length == 0) { FinishStackItem(item); return true; }
                CreatePrompt(item.Controller, "optional-card", "罗宾汉：选择1张侍从骑士活跃登场", candidates.Select(card => card.InstanceId).Append("skip"), 1, 1,
                    "card-effect", item.StackItemId,
                    data: BuildS2RobinSummonSquirePromptData(player, item, candidates, data)); return true;
            }
            case "claudia":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"), null, "对方军团条件") is { } claudiaTarget)
                    AddTimedModifier(claudiaTarget, -2000, 0, ExpiryAtNextOwnEnd(item.Controller), source.Name);
                break;
            case "treasure-hunter":
            {
                var candidates = player.Library.Where(c => c.CardType == "artifact").ToArray();
                var data = BuildPublicSearchPromptData(candidates,
                    new() { ["action"] = "treasure-hunter", ["skip"] = "不加入手牌" }, "宝藏猎人", "【圣物】", "圣物");
                CreatePrompt(item.Controller, "optional-card", "宝藏猎人：选择1张圣物展示并加入手牌",
                    candidates.Select(c => c.InstanceId).Append("skip"), 1, 1, "card-effect", item.StackItemId,
                    data: data);
                return true;
            }
            case "magatama-search":
            {
                var candidates = player.Library.Where(card => L12StructuredCardRules.HasFaction(player, card, "gaotianyuan")
                    && card.CardType == "legion" && card.Profession == "骑兵").ToArray();
                var choices = candidates.Select(card => card.InstanceId).Append("skip").ToArray();
                CreatePrompt(item.Controller, "optional-card", "八尺琼勾玉：选择高天原骑兵展示并加入手牌", choices, 1, 1,
                    "card-effect", item.StackItemId,
                    data: BuildS2MagatamaSearchPromptData(candidates,
                        new() { ["action"] = "s2-magatama-search", ["skip"] = "不加入手牌" })); return true;
            }
            case "takeda-search":
            {
                if (One("mode") != "mode:use")
                {
                    FinishStackItem(item);
                    return true;
                }
                var choices = player.Library.Where(card => L12StructuredCardRules.HasFaction(player, card, "gaotianyuan")
                        && card.CardType == "legion" && card.BaseTroops <= 5000)
                    .Select(card => card.InstanceId).Append("skip").ToArray();
                CreatePrompt(item.Controller, "optional-card", "武田信玄：选择符合条件的高天原军团展示并加入手牌", choices, 1, 1,
                    "card-effect", item.StackItemId,
                    data: BuildS2TakedaSearchPromptData(player, choices,
                        new() { ["action"] = "s2-takeda-search", ["skip"] = "不加入手牌" })); return true;
            }
            case "canute":
            {
                var triggers = Many("targets").Select(id => PublicLegions(player).Concat(player.Graveyard)
                        .FirstOrDefault(card => card.InstanceId == id))
                    .Where(card => card is not null && card.CardType == "legion"
                        && L12StructuredCardRules.HasFaction(player, card, "asgard") && HasDeathTrigger(card))
                    .Cast<L12CardInstance>().DistinctBy(card => card.Name, StringComparer.Ordinal).Take(2)
                    .Select(card => CreateTriggerCandidate(item.Controller, card, "death", "【阵亡时】效果")).ToArray();
                if (triggers.Length > 0)
                {
                    QueueTriggerCandidates(triggers);
                    AddEvent("effect", item.Controller, $"卡纽特大帝触发了{triggers.Length}张军团的阵亡时效果", source);
                }
                break;
            }
            case "ii-naotora":
                if (ResolveDeclaredOwnLegionTarget(item, One("target"),
                        card => L12StructuredCardRules.HasFaction(player, card, "gaotianyuan")
                            && CanReadyCardByEffect(card),
                        "休整、具有高天原阵营且当前允许因效果转为活跃") is { } ii)
                    ReadyCardByEffect(item.Controller, source, ii, $"{ii.Name}因效果转为活跃", item);
                break;
            case "imhotep":
            case "perseus":
            {
                var target = player.Graveyard.FirstOrDefault(card => card.InstanceId == One("target"));
                if (target is not null && (plan != "imhotep"
                    || (target.CardType == "legion" && target.Cost >= 6
                        && L12StructuredCardRules.HasFaction(player, target, "taiyangcheng")
                        && CanEnterHandOrLibrary(target))))
                {
                    player.Graveyard.Remove(target);
                    PubliclyRevealThenAddCardToHandByEffect(player, target, "graveyard",
                        $"{source.Name}公开墓地的〈{target.Name}〉",
                        $"{source.Name}将{target.Name}加入手牌", item);
                }
                else if (plan == "imhotep")
                    RecordTargetSettlementFailure(item, One("target"), "所选墓地军团已离开墓地或不再满足太阳城、费用及入手条件");
                break;
            }
            case "heracles-promotion":
            {
                // 旧检查点仅保存已展示的实例。不能改用当前牌库顶部，响应可能已改变牌序。
                if (!int.TryParse(item.Data.GetValueOrDefault("heracles-shown-cost"), out var maximum))
                    maximum = FindAuthoritativeCard(One("discardCost"))?.Cost ?? -1;
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"),
                        card => L12StructuredCardRules.CurrentCostAtMost(card, maximum),
                        "费用不高于所展示军团的费用") is { } heraclesTarget)
                    KillTarget(item, heraclesTarget.InstanceId, "被赫拉克勒斯·晋升击杀");
                break;
            }
            case "perseus-promotion":
                if (ResolveDeclaredEntryEnemyLegion(item, One("target"), card => card.Tapped, "休整状态") is { } perseusTarget)
                    LockUntilNextResetByEffect(item, perseusTarget);
                break;
            case "richard":
                AdvanceTrial(item.Controller, 2, source);
                if (FindOnField(player, item.SourceInstanceId, out _, out _) is { } richard)
                {
                    GrantImmortalUntilNextTurnStart(richard, item.Controller);
                    if (PublicTriggerDeclared(item, "mode") == "mode:use") return PromptS2RichardEntryAttach(item, richard);
                }
                break;
        }
        FinishStackItem(item);
        return true;
    }

    private bool BeginTakedaFollowupWithinStack(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var sanadas = player.Hand.Where(card => card.CardId == "S01-0404"
            && CanSummonLegionFromHand(player, card)).ToArray();
        if (sanadas.Length == 0 || !EmptySlots(player).Any())
            return BeginTakedaMoraleWithinStack(item);

        var data = new Dictionary<string, string>
        {
            ["action"] = "s2-takeda-sanada",
            ["skip"] = "不使真田幸村登场",
        };
        foreach (var sanada in sanadas) AddPromptCardData(data, sanada);
        CreatePrompt(item.Controller, "optional-card", "武田信玄：可选择手牌1张〈真田幸村〉活跃登场；随后将1张士气转为活跃",
            sanadas.Select(card => card.InstanceId).Append("skip"), 1, 1,
            "card-effect", item.StackItemId,
            data: WithPromptNarrative(data,
                new("武田信玄",
                    "〈武田信玄〉的检索部分已经结束，牌库也已经洗牌。你可以选择手牌中的1张〈真田幸村〉，再为其选择合法空位并尝试使其活跃登场。无论是否登场，随后都会独立结算1张士气转为活跃；没有休整士气时无事结束。",
                    "请选择1张手牌中的〈真田幸村〉继续，或选择“不发动”跳过登场；仍会继续士气步骤。",
                    L12PromptWaitingAction.CardSelection,
                    sanadas.ToDictionary(card => card.InstanceId,
                        card => $"选择手牌中的〈{card.Name}〉，然后进入合法登场空位选择；无论登场是否成功，随后独立结算士气步骤。",
                        StringComparer.OrdinalIgnoreCase)
                        .Append(new KeyValuePair<string, string>("skip",
                            "不移动〈真田幸村〉，仍会继续士气步骤。"))
                        .ToDictionary(pair => pair.Key, pair => pair.Value,
                            StringComparer.OrdinalIgnoreCase))));
        return true;
    }

    private bool BeginTakedaMoraleWithinStack(L12StackItem item)
    {
        var player = State.Players[item.Controller];
        var restedMorale = player.Morale.Where(card => card.Tapped).Select(card => card.InstanceId).ToArray();
        if (restedMorale.Length == 0)
        {
            FinishStackItem(item);
            return true;
        }
        CreatePrompt(item.Controller, "target-morale", "武田信玄：选择1张休整士气转为活跃",
            restedMorale, 1, 1, "card-effect", item.StackItemId,
            data: WithPromptNarrative(
                new Dictionary<string, string> { ["action"] = "s2-takeda-ready-morale" },
                new("武田信玄",
                    "〈真田幸村〉的登场步骤已结束。现在独立结算士气步骤，必须选择1张当前休整的士气转为活跃；若所选士气在结算时已离开士气区或不再休整，本步骤无事结束，不补偿，也不会改选其他士气。",
                    "请选择1张当前休整的士气；本步骤不能跳过。",
                    L12PromptWaitingAction.TargetSelection,
                    restedMorale.ToDictionary(id => id,
                        _ => "使所选休整士气转为活跃；若结算时不再合法，则不改选。",
                        StringComparer.OrdinalIgnoreCase))));
        return true;
    }
}
