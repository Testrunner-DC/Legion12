using System.Text;
using System.Text.Json;

namespace TwelveLegions.Server;

internal sealed record L12CompositeEffectSegmentSpec(
    string Flow,
    string Text,
    string? RequiredMode = null,
    string? CostKind = null,
    string? CostKey = null,
    int Cost = 0,
    string[]? PublicTargetKeys = null,
    bool PreStackCost = false,
    string? RequiredDeclarationKey = null,
    bool DeclareAtSegmentStart = false,
    string? DeclarationTiming = null,
    bool RequiresPreviousSuccess = false,
    string? DeclinedMode = null,
    string? DeclinedDeclarationKey = null,
    bool WaitForStateCheckTriggers = false,
    bool SkipWhenNoLegalTargets = false);

/// <summary>
/// 多段卡效的权威计划。卡牌差异只存在于这份声明数据；通用运行时负责在计划指定的
/// 段边界收齐公开模式、目标与费用对象，并让每个独立效果段各自进入堆叠和响应窗口。
/// </summary>
internal static partial class L12CompositeEffectPlans
{
    // 同一能力可以包含多个按顺序结算的子句，但只有卡面明确写成独立效果时，
    // 才为每个子句分别开放响应。这里登记“整项能力共用一次响应”的计划，
    // 避免再次用卡号分支散落到结算器中。
    private static readonly HashSet<string> SingleResponseEffectPlans = new(StringComparer.OrdinalIgnoreCase)
    {
        "trigger:S01-0001:enter",
        "trigger:S02-0101:enter",
        "trigger:S02-0102:enter",
        "trigger:S01-0223:reaction",
        "trigger:S01-0420:reaction",
        "response:S02-0106",
        "active:S01-04M1:amaterasuReady",
        "active:S01-03D1:valhallaKill",
        "trigger:S01-0406:enter",
        "trigger:S01-0001:death",
        "trigger:S01-0303:death",
        "trigger:S01-0306:death",
        "trigger:S01-0216:enter",
        "trigger:S01-0217:enter",
        "trigger:S01-0218:enter",
        "trigger:S01-0219:enter",
        "trigger:S01-0220:enter",
        "trigger:S02-0301:death",
        "trigger:S02-0502:enter",
        "active:S01-03M2:lokiCycle",
        "starter-oiran-active",
        "starter-nuada-active",
    };

    internal static bool UsesSingleResponseEffect(string? planId)
        => !string.IsNullOrWhiteSpace(planId) && SingleResponseEffectPlans.Contains(planId);

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>
        ResponseInitialDeclarations =
            new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["response:S02-0015"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["mode"] = "mode:pending",
                },
                ["response:S02-0106"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["revealMode"] = "mode:pending",
                },
            };

    internal static Dictionary<string, List<string>>? InitialResponseDeclaration(string planId)
        => ResponseInitialDeclarations.TryGetValue(planId, out var declaration)
            ? declaration.ToDictionary(pair => pair.Key, pair => new List<string> { pair.Value },
                StringComparer.OrdinalIgnoreCase)
            : null;

    private static readonly IReadOnlyDictionary<string, L12CompositeEffectSegmentSpec[]> HandPlayPlans =
        new Dictionary<string, L12CompositeEffectSegmentSpec[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["S01-0005"] =
            [
                new("volley-effect", "执行已选择的〈万箭齐发〉效果", PublicTargetKeys: ["singleTarget"]),
            ],
            ["S01-0006"] =
            [
                new("evil-ritual-effect", "对对方主宰造成1点非致命伤害",
                    CostKind: "discard-hand", CostKey: "discardCost", Cost: 1, PreStackCost: true),
            ],
            ["S01-0007"] =
            [
                new("camp-search", "查看牌库顶部3张牌，选择军团并排列其余牌"),
                new("camp-heal", "消耗1士气：我方主宰增加1点血量",
                    "mode:heal", "ordinary-payment", "campHealCost", 1,
                    RequiredDeclarationKey: "campMode", DeclareAtSegmentStart: true),
                new("camp-draw", "消耗1士气：抽取1张牌",
                    "mode:draw", "ordinary-payment", "campDrawCost", 1,
                    RequiredDeclarationKey: "campMode"),
            ],
            ["S01-0009"] =
            [
                new("strategic-transfer-effect", "选择我方1张军团，本回合兵力+2000",
                    CostKind: "return-field-legion", CostKey: "returnTarget", Cost: 1,
                    PublicTargetKeys: ["buffTarget"], PreStackCost: true),
            ],
            ["S01-0010"] =
            [
                new("forged-orders-effect", "令已声明的对方军团进行前后1格位移",
                    PublicTargetKeys: ["moveTargets", "moveSlot1", "moveSlot2"]),
            ],
            ["S01-0011"] =
            [
                new("plague-effect", "令已声明的对方军团或士气在下个重置阶段无法转为活跃",
                    PublicTargetKeys: ["lockTarget"]),
            ],
            ["S01-0013"] =
            [
                new("scout-reveal", "查看对方所有手牌"),
                new("scout-shuffle-effect", "消耗1士气：令对方选择1张手牌洗回牌库",
                    "mode:use", "ordinary-payment", "scoutCost", 1,
                    DeclareAtSegmentStart: true),
            ],
            ["S01-0014"] =
            [
                new("ritual-draw", "抽取1张牌"),
                new("ritual-disaster", "将天灾值增加或减少最多2点", DeclareAtSegmentStart: true),
            ],
            ["S01-0015"] =
            [
                new("peace-draw", "我方抽取1张牌"),
                new("peace-negotiation", "询问对方是否议和谈判"),
            ],
            ["S01-0118"] =
            [
                new("march-buff-segment", "选择我方前排1张军团，本回合兵力+2000",
                    PublicTargetKeys: ["buffTarget"]),
                new("march-kill-segment", "返还2士气：击杀对方1张兵力不高于6000的军团",
                    "mode:use", "morale-return", "marchReturnCost", 2,
                    PublicTargetKeys: ["killTarget"],
                    RequiredDeclarationKey: "marchMode", DeclareAtSegmentStart: true),
            ],
            ["S01-0119"] =
            [
                new("observing-stars-reorder", "查看并排列牌库顶部5张牌"),
                new("observing-stars-morale", "从士气牌库追加1张活跃士气", "mode:morale",
                    DeclareAtSegmentStart: true),
            ],
            ["S01-0221"] =
            [
                new("duat-effect", "执行已选择的〈杜阿特之门〉效果",
                    PublicTargetKeys: ["killTarget", "recoverTarget"]),
            ],
            ["S01-0318"] =
            [
                new("valkyrie-summon-effect", "令已声明的【阿斯加德】军团活跃登场",
                    CostKind: "conditional-master-damage", CostKey: "masterDamageCost", Cost: 1,
                    PublicTargetKeys: ["entryCard", "entryBattlefield", "entrySlot"], PreStackCost: true),
            ],
            ["S01-0319"] =
            [
                new("hunt-effect", "依次将已声明的墓地卡牌返回牌库底部并击杀对方军团",
                    PublicTargetKeys: ["graveEffect", "killTarget"]),
            ],
            ["S01-0419"] =
            [
                new("oiran-search", "查看牌库顶部3张牌，将符合条件的1张加入手牌并排列其余牌"),
                new("oiran-ready-morale", "将已声明的1张休整士气转为活跃", "mode:morale",
                    PublicTargetKeys: ["moraleTarget"], DeclareAtSegmentStart: true),
            ],
            ["S01-0418"] =
            [
                new("divine-punishment-effect", "击杀已声明的费用不高于7军团",
                    PublicTargetKeys: ["killTarget"]),
            ],
            ["S02-0009"] =
            [
                new("defense-deployment-set", "将已私密声明的反击战术置入公开声明的后排位置",
                    PublicTargetKeys: ["entrySlot1", "entrySlot2"]),
                new("defense-deployment-draw", "若手牌数量不高于4，抽取1张牌"),
            ],
            ["S02-0010"] =
            [
                new("black-lotus-disaster", "将天灾值增加或减少已声明的数值"),
                new("black-lotus-morale", "消耗3士气：将此战术休整置入士气区",
                    "mode:morale", "ordinary-payment", "lotusCost", 3,
                    DeclareAtSegmentStart: true),
            ],
            ["S02-0011"] =
            [
                new("chaotic-arrows-effect", "击杀已声明的最多3张军团",
                    PublicTargetKeys: ["killTargets"]),
            ],
            ["S02-0013"] =
            [
                new("holy-lock-effect", "叠放至已声明的对方圣物之上",
                    PublicTargetKeys: ["artifactTarget"]),
            ],
            ["S02-0306"] =
            [
                new("mimir-recover-draw", "我方主宰增加1点血量并抽取1张牌"),
                new("mimir-mill", "弃置我方牌库顶部2张牌", "mode:mill",
                    DeclareAtSegmentStart: true),
            ],
            ["S02-0405"] =
            [
                new("fortune-search", "查看牌库顶部5张牌并处理圣物、上杉谦信与牌库底顺序"),
                new("fortune-next-uesugi", "我方本回合打出的下一张〈上杉谦信〉费用-2且获得冲锋"),
            ],
            ["S02-0522"] =
            [
                new("nyx-primary", "选择对方1张军团，本回合兵力-3000",
                    PublicTargetKeys: ["primaryTarget"]),
                new("nyx-secondary", "消耗并翻转1神力：选择对方1张军团，本回合兵力-2000",
                    "mode:second", "god-power-flip", "secondCost", 1,
                    PublicTargetKeys: ["secondaryTarget"], DeclareAtSegmentStart: true),
            ],
            ["S02-0105"] =
            [
                new("qianyang-kill", "击杀对方1张原本兵力不高于3000的军团",
                    PublicTargetKeys: ["killTarget"], SkipWhenNoLegalTargets: true),
                new("qianyang-draw", "返还1士气：抽取1张牌",
                    "mode:draw", "morale-return", "drawCost", 1,
                    DeclareAtSegmentStart: true),
            ],
            ["S02-0521"] =
            [
                new("glory-flip", "翻转最多3张士气", PublicTargetKeys: ["flipTargets"]),
                new("glory-search", "消耗并翻转2神力：检索1张【奥林匹斯】卡牌",
                    "mode:search", "god-power-flip", "searchCost", 2,
                    DeclareAtSegmentStart: true),
            ],
            ["S02-0620"] =
            [
                new("rune-gain", "获得1符文"),
                new("rune-search-choice", "消耗1士气：查看牌库顶部3张牌并处理符合条件的【彼界】卡牌",
                    "mode:search", "ordinary-payment", "runeSearchCost", 1,
                    DeclareAtSegmentStart: true),
            ],
            ["S02-0621"] =
            [
                new("round-table-search", "检索1张【圆桌骑士】军团"),
                new("round-table-buff", "消耗1士气：选择我方1张【圆桌骑士】军团，本回合兵力+2000",
                    "mode:buff", "ordinary-payment", "buffCost", 1,
                    PublicTargetKeys: ["buffTarget"], DeclareAtSegmentStart: true),
            ],
            ["S02-0207"] =
            [
                new("desert-transaction", "弃置最多3张军团并将等量天灾等级的【太阳城】军团活跃登场"),
            ],
            ["S02-0307"] =
            [
                new("hela-curse", "海拉：使已声明的对方军团本回合兵力-3000",
                    PublicTargetKeys: ["curseTarget"]),
            ],
            ["S02-0206"] =
            [
                new("fearless-assassination", "无畏的刺杀：使已选择的我方前排【太阳城】军团本回合兵力+3000并获得必中",
                    PublicTargetKeys: ["buffTarget"]),
            ],
            ["S02-0406"] =
            [
                new("tenka-effect", "天下布武：执行已选择的效果"),
            ],
        };

    private static readonly IReadOnlyDictionary<string, L12CompositeEffectSegmentSpec[]> ActivePlans =
        new Dictionary<string, L12CompositeEffectSegmentSpec[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["active:S01-03M2:lokiCycle"] =
            [
                new("draw-discard-draw-1", "洛基：抽取1张牌"),
                new("draw-discard-discard", "洛基：并弃置1张手牌",
                    DeclareAtSegmentStart: true, DeclarationTiming: "post-draw-private",
                    RequiresPreviousSuccess: true),
            ],
            ["active:S01-02D1:sunTopThree"] =
            [
                new("sun-top-three-search", "众神之乡：公开并处理牌库顶部3张牌"),
                new("sun-top-three-recover", "众神之乡：随后将已声明的墓地太阳城卡牌加入手牌",
                    "mode:recover", PublicTargetKeys: ["graveCard"], RequiredDeclarationKey: "recoverMode"),
            ],
            ["active:S01-03D1:valhallaRecover"] =
            [
                new("valhalla-mill", "英灵殿：弃置牌库顶部2张牌"),
                new("valhalla-recover", "英灵殿：随后将已声明的墓地阿斯加德卡牌加入手牌",
                    "mode:recover", PublicTargetKeys: ["graveCard"], RequiredDeclarationKey: "recoverMode"),
            ],
            ["active:S01-03D1:valhallaKill"] =
            [
                new("valhalla-kill-broad", "英灵殿：击杀已声明的兵力不高于5000军团",
                    PublicTargetKeys: ["broadTarget"]),
                new("valhalla-kill-low", "英灵殿：击杀已声明的另一张兵力不高于1000军团",
                    PublicTargetKeys: ["lowTarget"]),
            ],
            ["active:S01-0105:searchBrothers"] =
            [
                new("liubei-search", "刘备：检索〈关羽〉或〈张飞〉，展示并加入手牌"),
                new("liubei-shuffle", "刘备：随后重洗牌库"),
            ],
            ["active:S01-0117:artifactDraw"] =
            [
                new("shanhe-draw", "山河社稷图：抽取1张牌"),
            ],
            ["active:S01-0117:artifactSearch"] =
            [
                new("shanhe-top-three", "山河社稷图：查看牌库顶部3张牌，选择1张【天廷】卡牌加入手牌，并排列其余牌"),
            ],
            ["active:S01-0116:xishiExchange"] =
            [
                new("xishi-summon", "西施：将已声明的其他军团活跃登场",
                    "mode:summon", PublicTargetKeys: ["entryCard", "entrySlot"],
                    RequiredDeclarationKey: "summonMode"),
                new("xishi-draw", "西施：随后抽取1张牌", RequiresPreviousSuccess: true),
            ],
            ["active:S01-01M1:drawCycle"] =
            [
                new("yangjian-draw", "杨戬：抽取1张牌"),
                new("yangjian-return", "杨戬：随后将1张手牌放回牌库顶部或底部"),
            ],
            ["active:S01-01D1:palaceReward"] =
            [
                new("palace-reward-morale", "凌霄宝殿：从士气牌库追加2张休整士气"),
                new("palace-reward-draw", "凌霄宝殿：随后抽取1张牌"),
            ],
            ["active:S01-01D1:palaceExchange"] =
            [
                new("palace-exchange-kill", "凌霄宝殿：击杀已声明的对方军团",
                    PublicTargetKeys: ["enemyTarget"]),
                new("palace-exchange-revive", "凌霄宝殿：返还后选择【天廷】军团活跃登场",
                    "mode:revive", PublicTargetKeys: ["entryCard", "entrySlot"],
                    RequiredDeclarationKey: "reviveMode", DeclareAtSegmentStart: true, RequiresPreviousSuccess: true),
            ],
            ["active:S01-0215:ankhReady"] =
            [
                new("ankh-ready-guard", "安卡神碑：将已选择的休整〈陵墓守卫〉转为活跃"),
            ],
            ["active:S01-0215:ankhDraw"] =
            [
                new("ankh-draw", "安卡神碑：抽取1张牌"),
            ],
            ["active:S01-0317:gramDamage"] =
            [
                new("gram-nonlethal-damage", "神剑格拉墨：对对方主宰造成1点非致命伤害"),
            ],
            ["active:S01-04D1:yomiSweep"] =
            [
                new("yomi-draw", "黄泉之门：抽取1张牌"),
                new("yomi-cost-debuff", "黄泉之门：对方所有军团本回合费用-1"),
                new("yomi-kill3", "黄泉之门：结算已声明的费用不高于3击杀目标"),
                new("yomi-kill1", "黄泉之门：结算已声明的费用不高于1击杀目标"),
            ],
            ["active:S01-04D1:yomiRecover"] =
            [
                new("yomi-grave-recover", "黄泉之门：将已选择的墓地【高天原】卡牌加入手牌",
                    PublicTargetKeys: ["graveCard"], RequiredDeclarationKey: "graveCard"),
            ],
            ["active:S01-04M1:amaterasuKill"] =
            [
                new("amaterasu-debuff", "天照大神：令已声明的对方军团本回合费用-1",
                    PublicTargetKeys: ["debuffTarget"]),
                new("amaterasu-kill", "天照大神：随后击杀已声明的费用为0军团",
                    PublicTargetKeys: ["killTarget"]),
            ],
            ["active:S01-04M1:amaterasuReady"] =
            [
                new("amaterasu-ready", "天照大神：将已声明的最多2张士气转为活跃",
                    PublicTargetKeys: ["moraleTargets"]),
                new("amaterasu-front-buff", "天照大神：我方前排所有【高天原】军团本回合兵力+1000"),
            ],
            ["active:S03-01M1:nezhaReveal"] = [new("nezhaReveal", "哪吒：将叠放的衍生卡翻至正面")],
            ["active:S03-01S1:nezhaSpear"] = [new("nezhaSpear", "火尖枪：对对方主宰发动一次兵力为4000的进攻")],
            ["active:S03-01S2:nezhaSash"] = [new("nezhaSash", "混天绫：所选休整军团在下个对方重置阶段无法转为活跃")],
            ["active:S03-01S3:nezhaRing"] = [new("nezhaRing", "乾坤圈：可弃置1张带天灾等级的军团，按等级分配伤害")],
            ["active:S02-01M1:wukongTransform"] =
            [
                new("wukong-transform-entry", "孙悟空：将此主宰作为兵力等于已返还士气数量×1000的【斗士】军团在已声明的我方前排位置活跃登场",
                    CostKind: "morale-return", CostKey: "returnCost", PublicTargetKeys: ["entrySlot"],
                    PreStackCost: true, RequiredDeclarationKey: "entrySlot"),
            ],
            ["active:S02-02M1:nephthysSacrifice"] =
            [
                new("nephthys-sacrifice-discount", "奈芙蒂斯：弃置仍合法的已声明我方军团，并按实际弃置数量使本回合我方下一张带有天灾等级的【太阳城】军团登场费用降低",
                    PublicTargetKeys: ["sacrificeTargets"], RequiredDeclarationKey: "sacrificeTargets"),
            ],
            ["active:S02-0404:magatamaMove"] =
            [
                new("magatama-cavalry-move", "八尺琼勾玉：使已选择的我方活跃军团进行1次骑兵位移",
                    PublicTargetKeys: ["moveTarget", "moveDestination"], RequiredDeclarationKey: "moveTarget"),
            ],
            ["active:S02-0404:magatamaImmortal"] =
            [
                new("magatama-immortal", "八尺琼勾玉：使已选择的本回合位移过的军团本回合获得免死",
                    PublicTargetKeys: ["immortalTarget"], RequiredDeclarationKey: "immortalTarget"),
            ],
            ["active:S02-0520:forgePromotionDiscount"] =
            [
                new("forge-promotion-discount", "匠神锻造炉：本回合下一次晋升登场消耗并翻转的神力-1"),
            ],
            ["active:S02-0520:forgeReadyOnKill"] =
            [
                new("forge-ready-after-kill", "匠神锻造炉：使已选择的军团本回合下一次击杀对方军团后转为活跃",
                    PublicTargetKeys: ["readyTarget"], RequiredDeclarationKey: "readyTarget"),
            ],
            ["active:S02-05M1:artemisBuff"] =
            [
                new("artemis-grant", "阿尔忒弥斯：使已选择的【奥林匹斯】军团本回合获得已声明能力",
                    PublicTargetKeys: ["buffTarget"], RequiredDeclarationKey: "buffTarget"),
            ],
            ["active:S02-06M1:morriganReadyOnKill"] =
            [
                new("morrigan-ready-after-kill", "莫瑞甘：使已选择的【彼界】军团本回合下一次击杀对方军团后转为活跃",
                    PublicTargetKeys: ["readyTarget"], RequiredDeclarationKey: "readyTarget"),
            ],
            ["active:S02-05D1:divinityRecover"] =
            [
                new("divinity-recover", "奥林匹斯 诸神巅：将已声明的墓地卡牌加入手牌",
                    PublicTargetKeys: ["recoverCard"]),
                new("divinity-entry", "奥林匹斯 诸神巅：随后可令已声明的军团活跃登场",
                    PublicTargetKeys: ["entryCard", "entryBattlefield", "entrySlot"], DeclinedMode: "mode:none",
                    DeclinedDeclarationKey: "entryMode"),
            ],
            ["active:S02-05M2:prometheusTopThree"] =
            [
                new("prometheus-top-three", "普罗米修斯：查看牌库顶部3张牌，选择1张【奥林匹斯】卡牌加入手牌，并排列其余牌"),
            ],
            ["active:S02-0616:amakineTop"] =
            [
                new("amakine-top-card", "阿麦金：处理已展示的牌；若其只拥有【彼界】特征，可将其加入手牌，否则将其返回牌库顶部或底部"),
            ],
            ["active:ST05-06:telemachusTopThree"] =
            [
                new("telemachus-top-three", "特勒马科斯：查看牌库顶部3张牌，选择1张【远程】军团或【奥林匹斯】战术卡加入手牌，并排列其余牌"),
            ],
        };

    private static readonly IReadOnlyDictionary<string, L12CompositeEffectSegmentSpec[]> ResponseAndTriggerPlans =
        new Dictionary<string, L12CompositeEffectSegmentSpec[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["trigger:S01-0201:attack"] =
            [
                new("thutmose-debuff", "图特摩斯三世：对方所有军团本回合兵力-1000"),
                new("thutmose-kill", "图特摩斯三世：随后击杀1张当前兵力不高于1000的军团",
                    PublicTargetKeys: ["killTarget"], DeclareAtSegmentStart: true,
                    WaitForStateCheckTriggers: true),
            ],
            ["trigger:S01-0201:death"] =
            [
                new("thutmose-debuff", "图特摩斯三世：对方所有军团本回合兵力-1000"),
                new("thutmose-kill", "图特摩斯三世：随后击杀1张当前兵力不高于1000的军团",
                    PublicTargetKeys: ["killTarget"], DeclareAtSegmentStart: true,
                    WaitForStateCheckTriggers: true),
            ],
            ["trigger:S01-0401:attack"] =
            [
                new("honda-debuff", "本多忠胜：对方所有军团本回合费用-1"),
                new("honda-kill", "本多忠胜：随后击杀1张当前费用为0的军团",
                    PublicTargetKeys: ["killTarget"], DeclareAtSegmentStart: true),
            ],
            ["trigger:S01-0216:enter"] =
            [
                new("canopic-box-search", "卡诺匹斯箱：检索、展示并加入1张卡诺匹斯罐，随后重洗牌库"),
                new("canopic-box-heal-discard", "卡诺匹斯箱：随后主宰增加1点血量并弃置此圣物"),
            ],
            ["trigger:S01-0218:enter"] =
            [
                new("canopic-two-free", "卡诺匹斯罐二：本回合从手牌打出的下1张战术无需费用"),
                new("canopic-two-discard", "卡诺匹斯罐二：随后弃置此圣物"),
            ],
            ["trigger:S01-0219:enter"] =
            [
                new("canopic-three-morale", "卡诺匹斯罐三：本回合获得2点临时士气"),
                new("canopic-three-discard", "卡诺匹斯罐三：随后弃置此圣物"),
            ],
            ["trigger:S01-0001:enter"] =
            [
                new("teach-enter-discard", "黑胡子蒂奇：双方各弃置合计2张手牌"),
                new("teach-enter-draw", "黑胡子蒂奇：随后我方抽取2张牌，对方抽取1张牌"),
            ],
            ["trigger:S01-0001:death"] =
            [
                new("draw-discard-draw-2", "黑胡子蒂奇：抽取2张牌"),
                new("draw-discard-discard", "黑胡子蒂奇：并弃置1张手牌",
                    DeclareAtSegmentStart: true, DeclarationTiming: "post-draw-private",
                    RequiresPreviousSuccess: true),
            ],
            ["trigger:S01-0303:death"] =
            [
                new("draw-discard-draw-1", "传奇的拉格纳：抽取1张牌"),
                new("draw-discard-discard", "传奇的拉格纳：并弃置1张手牌",
                    DeclareAtSegmentStart: true, DeclarationTiming: "post-draw-private",
                    RequiresPreviousSuccess: true),
            ],
            ["trigger:S01-0306:death"] =
            [
                new("draw-discard-draw-2", "奥拉夫二世：抽取2张牌"),
                new("draw-discard-discard", "奥拉夫二世：并弃置1张手牌",
                    DeclareAtSegmentStart: true, DeclarationTiming: "post-draw-private",
                    RequiresPreviousSuccess: true),
            ],
            ["trigger:S02-0301:death"] =
            [
                new("draw-discard-draw-1", "雷神之锤：抽取1张牌"),
                new("draw-discard-discard", "雷神之锤：并弃置1张手牌",
                    DeclareAtSegmentStart: true, DeclarationTiming: "post-draw-private",
                    RequiresPreviousSuccess: true),
            ],
            ["trigger:S02-0502:enter"] =
            [
                new("draw-discard-draw-2", "赫拉克勒斯：抽取2张牌"),
                new("draw-discard-discard", "赫拉克勒斯：并弃置1张手牌",
                    DeclareAtSegmentStart: true, DeclarationTiming: "post-draw-private",
                    RequiresPreviousSuccess: true),
            ],
            ["response:S01-0020"] =
            [
                new("battle-until-dawn-buff", "我方所有军团本回合兵力+1000"),
                new("battle-until-dawn-draw", "若墓地卡牌数量不低于5，可抽取1张牌",
                    "mode:draw", RequiredDeclarationKey: "drawMode"),
            ],
            ["trigger:S01-0021:reaction"] =
            [
                // 裁定（用户 2026-11-27）：反击战术可选发动 —— 声明 mode:none 时该段整体不结算。
                new("regency-entry", "从我方手牌中将已声明的1张费用不高于3的军团活跃登场",
                    PublicTargetKeys: ["entryCard", "entryBattlefield", "entrySlot"],
                    DeclinedMode: "mode:none", DeclinedDeclarationKey: "mode"),
            ],
            ["trigger:S01-0223:reaction"] =
            [
                new("immortal-gift-draw", "抽取1张牌"),
                new("immortal-gift-summon", "随后可将墓地1张〈陵墓守卫〉活跃登场",
                    PublicTargetKeys: ["entryCard", "entryBattlefield", "entrySlot"],
                    DeclinedMode: "mode:none", DeclinedDeclarationKey: "entryMode"),
            ],
            ["trigger:S01-0420:reaction"] =
            [
                new("seppuku-draw", "抽取1张牌"),
                new("seppuku-cost", "令已声明的对方军团直到下个我方回合结束前费用-2",
                    PublicTargetKeys: ["costTarget"]),
            ],
            ["trigger:ST01-10:reaction"] =
            [
                new("hidden-pass-summon", "从我方手牌中将已声明的1张费用不高于4的【天廷】军团活跃登场",
                    PublicTargetKeys: ["entryCard", "entrySlot"]),
            ],
            ["response:S01-0120"] =
            [
                new("empty-city-block", "返还1士气：抵挡本次进攻"),
                new("empty-city-draw", "若我方前排没有军团，可抽取1张牌",
                    "mode:draw", RequiredDeclarationKey: "drawMode"),
            ],
            ["response:S02-0015"] =
            [
                new("landlord-coercion", "对方需额外弃置1张手牌，否则本次抵挡/支援无效"),
            ],
            ["response:S02-0106"] =
            [
                new("cosmos-yin-reveal", "展示牌库顶部1张牌并按条件弃置或置于牌库底部"),
                new("cosmos-yin-buff", "选择我方1张军团，本回合增加因此效果弃置军团的费用和兵力",
                    "mode:hit", PublicTargetKeys: ["buffTarget"],
                    RequiredDeclarationKey: "revealMode", DeclareAtSegmentStart: true,
                    DeclarationTiming: "post-hidden-reveal"),
            ],
            ["trigger:S02-0523:trojan-after-attack"] =
            [
                new("trojan-place", "将此战术置入已声明的对方战场空位，直到下个我方回合结束",
                    PublicTargetKeys: ["slot"]),
            ],
            ["trigger:S02-0523:trojan-expiry"] =
            [
                new("trojan-expiry-discard", "期限结束后弃置此战术"),
                new("trojan-expiry-draw", "随后抽取1张牌", RequiresPreviousSuccess: true),
            ],
            ["wisdom-reward:S01-0224"] =
            [
                new("wisdom-draw", "抽取1张牌"),
                new("wisdom-recover", "可令墓地1张费用不高于3的其他战术或圣物回到手牌", "mode:recover"),
            ],
            ["trigger:S01-0320"] =
            [
                new("blood-eagle-debuff", "对方所有军团直到下个我方回合结束前兵力-1000"),
                new("blood-eagle-recover", "墓地2张【阿斯加德】卡牌分别回到手牌与牌库底部", "mode:recover"),
            ],
            ["trigger:S02-0304:margaretMasterDamage"] =
            [
                new("margaret-heal", "玛格丽特一世：我方主宰增加1点血量"),
                new("margaret-heal-lock", "玛格丽特一世：随后本回合我方主宰血量无法因军团效果增加"),
            ],
            ["trigger:S02-0102:enter"] =
            [
                new("limu-reveal", "李牧：展示牌库顶部1张牌并处理其免费打出或返回牌库底部",
                    RequiredMode: "mode:use", RequiredDeclarationKey: "revealMode"),
                new("limu-draw", "李牧：随后可抽取1张牌",
                    RequiredMode: "mode:use", RequiredDeclarationKey: "drawMode"),
            ],
            ["trigger:S02-0101:enter"] =
            [
                new("yingzheng-kill", "始皇帝 嬴政：击杀除此军团以外的所有军团"),
                new("yingzheng-return", "始皇帝 嬴政：随后返还所有士气并限制本回合追加士气"),
            ],
            ["trigger:S01-0111:enter"] =
            [
                new("zhuge-reveal", "诸葛亮：查看下一张天灾"),
                new("zhuge-disaster", "诸葛亮：随后将天灾值增加或减少1",
                    RequiredMode: "mode:use", RequiredDeclarationKey: "disasterMode", DeclareAtSegmentStart: true),
            ],
            ["trigger:S01-0406:enter"] =
            [
                new("hijikata-kill-broad", "土方岁三：击杀已声明的费用不高于2军团",
                    PublicTargetKeys: ["broadTarget"]),
                new("hijikata-kill-low", "土方岁三：击杀已声明的费用不高于1军团",
                    PublicTargetKeys: ["lowTarget"]),
            ],
            ["trigger:S01-0217:enter"] =
            [
                new("canopic-one", "卡诺匹斯罐一：使已选择的太阳城军团本回合兵力+2000并获得强攻"),
                new("canopic-one-discard", "卡诺匹斯罐一：随后弃置此圣物"),
            ],
            ["trigger:S01-0220:enter"] =
            [
                new("canopic-four", "卡诺匹斯罐四：令已声明的太阳城军团获得免死"),
                new("canopic-four-discard", "卡诺匹斯罐四：随后弃置此圣物"),
            ],
            ["response:S02-0016"] =
            [
                new("ruined-ritual", "执行已选择的弃置手牌或登场效果无效效果"),
            ],
            ["response:S02-0017"] =
            [
                new("supply-plunder-return", "将所选的1张对方手牌返回所有者牌库顶部"),
                new("supply-plunder-draw", "随后我方抽取1张牌", RequiresPreviousSuccess: true),
            ],
            ["response:S02-0018"] =
            [
                new("poison-negate", "令本次因效果转为活跃无效"),
                new("poison-discard", "随后受影响玩家弃置1张手牌", RequiresPreviousSuccess: true),
            ],
        };

    private static readonly HashSet<string> HandPlayPlansWithoutControllerDeclaration =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "S01-0007", "S01-0013", "S01-0014", "S01-0015", "S01-0119", "S01-0419",
            "S02-0306", "S02-0405", "S02-0620", "S02-0621",
        };

    public static bool HasHandPlayPlan(string cardId)
        => HandPlayPlans.ContainsKey(cardId)
            || L12StructuredCardRules.StarterHandPlayPlanId(cardId) is { } starter
                && StarterHandPlayPlans.ContainsKey(starter);

    /// <summary>
    /// 效果的数量直接取决于"已实际支付的费用数量"的战术（典型：〈沙漠君临〉要求拉出的军团
    /// 天灾等级等于弃置的军团数）。复读不支付费用，这类卡的效果无从确定，故不产生效果。
    /// 仅是"费用里含弃牌"但与效果数量无关的卡不受影响。
    /// </summary>
    public static bool EffectQuantityDependsOnPaidCost(string cardId)
        => EffectQuantityPaidCostDependentCards.Contains(cardId);

    /// <summary>
    /// 效果数量取决于"已实际支付的费用数量"的战术清单。加入此集合的卡在〈托勒密十三世〉
    /// 复读时不产生效果（复读不支付费用）。费用里含弃牌但效果数量与之无关的卡不要加入。
    /// </summary>
    private static readonly HashSet<string> EffectQuantityPaidCostDependentCards =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // 沙漠君临：拉出的【太阳城】军团天灾等级必须等于弃置的军团数。
            "S02-0207",
        };

    public static bool RequiresHandPlayDeclaration(string cardId)
        => L12StructuredCardRules.StarterHandPlayPlanId(cardId) is not null
            || HasHandPlayPlan(cardId) && !HandPlayPlansWithoutControllerDeclaration.Contains(cardId);

    public static bool RequiresTriggerDeclaration(string cardId, string trigger)
        => cardId.Equals("S02-0516", StringComparison.OrdinalIgnoreCase)
            && trigger.Equals("attack", StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<L12CompositeEffectSegmentSpec> Segments(string cardId)
        => L12StructuredCardRules.StarterHandPlayPlanId(cardId) is { } starterPlan
            && StarterHandPlayPlans.TryGetValue(starterPlan, out var starter) ? starter
            : StarterContinuationPlans.TryGetValue(cardId, out var starterContinuation) ? starterContinuation
            : HandPlayPlans.TryGetValue(cardId, out var handPlay) ? handPlay
            : ActivePlans.TryGetValue(cardId, out var active) ? active
            : ResponseAndTriggerPlans.GetValueOrDefault(cardId, []);
}

public sealed partial class L12GameEngine
{
    // Re-evaluate cost and effective faction at each stage. Slot and zone rules depend on the stage.
    private static bool MeetsValkyrieEntryRequirements(L12PlayerState player, L12CardInstance card)
        => L12StructuredCardRules.CurrentCostAtMost(card, 5)
            && L12StructuredCardRules.HasFaction(player, card, "asgard");

    private const string CompositePlanChoicePrefix = "composite-plan:";
    private const string CompositeSegmentDeclarationAbility = "composite-segment-declaration";

    private sealed record CompositeSegmentDeclarationContext(
        string PlanId,
        int SegmentIndex,
        string OriginTrigger,
        Dictionary<string, string> Data);

    private CommandResult BeginCompositeHandPlayDeclaration(int playerIndex, L12CardInstance source)
        => BeginCompositeDeclaration(playerIndex, source, "composite-play", effectOnlyRepeat: false);

    private CommandResult BeginCommittedCompositeEffectDeclaration(int playerIndex, L12CardInstance source,
        L12StackItem parent, string completion)
    {
        var playerLogGroupId = State.LastAction is { Type: "play" } play
            && play.Cards.Any(card => card.InstanceId == source.InstanceId)
            ? play.PlayerLogGroupId
            : null;
        if (!L12CompositeEffectPlans.RequiresHandPlayDeclaration(source.CardId))
        {
            var direct = new L12PendingActivation
            {
                ActivationId = $"activation-{++State.ActivationSequence}",
                Controller = playerIndex,
                SourceInstanceId = source.InstanceId,
                SourceCardId = source.CardId,
                Ability = "composite-committed-play",
                Text = $"自动提交〈{source.Name}〉无公开声明的复合计划",
                ValidChoices = [],
                PlayCardInstanceId = source.InstanceId,
                CommittedParentStackItemId = parent.StackItemId,
                CommittedCompletion = completion,
                PlayerLogGroupId = playerLogGroupId,
            };
            CompleteCommittedCompositeEffectDeclaration(direct);
            return CommandResult.Ok();
        }
        return BeginCompositeDeclaration(playerIndex, source, "composite-committed-play", effectOnlyRepeat: false,
            activation =>
            {
                activation.CommittedParentStackItemId = parent.StackItemId;
                activation.CommittedCompletion = completion;
                activation.PlayerLogGroupId = playerLogGroupId;
            });
    }

    private CommandResult BeginRepeatedCompositeEffectDeclaration(int playerIndex, L12CardInstance source)
        => BeginCompositeDeclaration(playerIndex, source, "composite-repeated-effect", effectOnlyRepeat: true);

    private CommandResult BeginCompositeDeclaration(int playerIndex, L12CardInstance source, string ability,
        bool effectOnlyRepeat, Action<L12PendingActivation>? initialize = null)
    {
        var player = State.Players[playerIndex];
        var opponent = State.Players[OpposingLeader(playerIndex)];
        var steps = new List<L12ActivationSelectionStep>();

        if (!TryBuildStarterCompositeDeclaration(playerIndex, source, player, opponent, steps))
        switch (source.CardId)
        {
            case "S01-0005":
                steps.Add(CompositeStep("option", "volleyMode", "万箭齐发：选择以下一项",
                    ["mode:front", "mode:back", "mode:single"], 1, 1,
                    new()
                    {
                        ["mode:front"] = "对方前排所有军团本回合兵力-2000",
                        ["mode:back"] = "对方后排所有军团本回合兵力-2000",
                        ["mode:single"] = "对方1张军团本回合兵力-4000",
                    }));
                steps.Add(CompositeStep("enemy-legion", "singleTarget", "万箭齐发：预先选择兵力-4000的目标",
                    PublicLegions(opponent).Select(card => card.InstanceId), 1,
                    requiredChoice: "mode:single"));
                break;

            case "S01-0006":
                steps.Add(CompositeStep("hand-card", "discardCost", "邪恶仪式：预先选择弃置的1张手牌费用",
                    player.Hand.Where(card => card.InstanceId != source.InstanceId).Select(card => card.InstanceId), 1));
                break;

            case "S01-0007":
                break;

            case "S01-0009":
                steps.Add(CompositeStep("field-legion", "returnTarget", "战略转移：选择回到所有者手牌的我方军团作为费用",
                    PublicLegions(player).Select(card => card.InstanceId), 1, isCostSelection: true));
                steps.Add(CompositeStep("field-legion", "buffTarget", "战略转移：预先选择本回合兵力+2000的我方军团",
                    PublicLegions(player).Select(card => card.InstanceId), 1));
                break;

            case "S01-0010":
            {
                var movable = PublicLegions(opponent).Where(card =>
                {
                    if (FindOnField(opponent, card.InstanceId, out var row, out var slot) is null) return false;
                    return opponent.Field[1 - row][slot] is null
                        && !(L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId) && 1 - row == 1);
                }).Select(card => card.InstanceId);
                steps.Add(CompositeStep("enemy-legion", "moveTargets", "伪造密令：预先选择最多2张要位移的对方军团",
                    movable, 1, 2));
                steps.Add(CompositeStep("composite-opposite-slot", "moveSlot1", "伪造密令：声明第1张军团的位移位置",
                    ["dynamic"], 1, referenceKey: "moveTargets", minimumReferenceCount: 1, referenceChoiceIndex: 0));
                steps.Add(CompositeStep("composite-opposite-slot", "moveSlot2", "伪造密令：声明第2张军团的位移位置",
                    ["dynamic"], 1, referenceKey: "moveTargets", minimumReferenceCount: 2, referenceChoiceIndex: 1));
                break;
            }

            case "S01-0011":
                steps.Add(CompositeStep("card", "lockTarget", "瘟疫感染：预先选择下个重置阶段无法转为活跃的目标",
                    PublicLegions(opponent).Select(card => card.InstanceId)
                        .Concat(opponent.Morale.Select(card => card.InstanceId)), 1));
                break;

            case "S01-0013":
            {
                // 后段决策依赖先查看手牌，不能在打出前预选或预付后段费用。
                break;
            }

            case "S01-0014":
                break;

            case "S01-0118":
            {
                var front = player.Field[0].Where(card => card is not null && IsFieldLegion(card))
                    .Select(card => card!.InstanceId).ToArray();
                steps.Add(front.Length == 0
                    ? CompositeStep("option", "buffTarget", "神妙行军：我方没有前排军团，跳过兵力增加段",
                        ["mode:none"], 1, autoSelectWhenExact: true)
                    : CompositeStep("field-legion", "buffTarget", "神妙行军：选择我方前排1张军团，本回合兵力+2000",
                        front, 1));
                break;
            }

            case "S01-0119":
                break;

            case "S01-0221":
            {
                var killTargets = PublicLegions(opponent).Where(card => card.Troops <= 5000)
                    .Select(card => card.InstanceId).ToArray();
                var recoverTargets = player.Graveyard.Where(card => card.CardId != source.CardId
                        && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng") && CanEnterHandOrLibrary(card))
                    .Select(card => card.InstanceId).ToArray();
                var modes = new List<string>();
                if (killTargets.Length > 0) modes.Add("mode:kill");
                modes.Add("mode:recover");
                steps.Add(CompositeStep("option", "duatMode", "杜阿特之门：选择以下一项",
                    modes, 1, 1, new()
                    {
                        ["mode:kill"] = "击杀对方1张兵力不高于5000的军团",
                        ["mode:recover"] = "墓地最多1张其他【太阳城】卡牌加入手牌",
                    }));
                steps.Add(CompositeStep("enemy-legion", "killTarget", "杜阿特之门：预先选择击杀目标",
                    killTargets, 1, requiredChoice: "mode:kill"));
                steps.Add(CompositeStep("optional-card", "recoverTarget", "杜阿特之门：预先选择回收目标，或不选择",
                    recoverTargets.Prepend("mode:none"), 1, requiredChoice: "mode:recover"));
                break;
            }

            case "S01-0318":
                steps.Add(CompositeStep("grave-card", "entryCard", "女武神的召唤：预先选择费用不高于5的【阿斯加德】军团",
                    player.Graveyard.Where(card => card.CardType == "legion" && MeetsValkyrieEntryRequirements(player, card)
                            && EffectEntryBattlefieldChoices(player.PlayerIndex, card).Any())
                        .Select(card => card.InstanceId), 1));
                steps.Add(CompositeStep("effect-entry-battlefield", "entryBattlefield", "女武神的召唤：选择登场战场",
                    ["dynamic"], 1, referenceKey: "entryCard"));
                steps.Add(CompositeStep("effect-entry-slot", "entrySlot", "女武神的召唤：预先选择活跃登场位置",
                    ["dynamic"], 1, referenceKey: "entryCard"));
                steps.Add(CompositeStep("cost-marker", "masterDamageCost", "女武神的召唤：确认主宰伤害费用",
                    ["cost:master-damage"], 1, 1, autoSelectWhenExact: true));
                break;

            case "S01-0319":
            {
                var graveCards = player.Graveyard.Where(CanEnterHandOrLibrary).ToArray();
                // 墓地不足 4 张时"尽可能返回"：按可用张数要求，而不是整段跳过（返回 0 张）。
                var graveRequired = Math.Min(4, graveCards.Sum(L12StructuredCardRules.StarterGraveCardCopies));
                if (graveRequired > 0)
                    steps.Add(GraveEffectSelectionStep(player,
                        $"猎杀时刻：选择并排序可合计视为{graveRequired}张、置于牌库底部的墓地卡牌",
                        "graveEffect", graveCards, required: graveRequired));
                steps.Add(CompositeStep("enemy-legion", "killTarget", "猎杀时刻：预先选择击杀目标",
                    PublicLegions(opponent).Where(card => card.Troops <= 6000).Select(card => card.InstanceId), 1));
                break;
            }

            case "S01-0419":
                // 支付会产生新的休整士气；第二段在真正准备入栈时使用公共延后声明流程枚举。
                break;

            case "S01-0418":
                steps.Add(CompositeStep("enemy-legion", "killTarget", "天诛：预先选择费用不高于7的击杀目标",
                    PublicLegions(opponent).Where(card => L12StructuredCardRules.CurrentCostAtMost(card, 7)).Select(card => card.InstanceId), 1));
                break;

            case "S02-0009":
                steps.Add(CompositeStep("hand-cards", "entryCards", "防御部署：私密选择手牌中最多2张反击战术",
                    player.Hand.Where(card => IsCounterDeploymentCandidate(card, source.InstanceId))
                        .Select(card => card.InstanceId), 0, 2));
                steps.Add(CompositeStep("composite-defense-slot", "entrySlot1", "防御部署：选择反击战术的后排位置",
                    Enumerable.Range(0, player.Field[0].Length).Where(slot => player.Field[1][slot] is null).Select(slot => $"1:{slot}"), 1,
                    referenceKey: "entryCards", minimumReferenceCount: 1, referenceChoiceIndex: 0));
                steps.Add(CompositeStep("composite-defense-slot", "entrySlot2", "防御部署：选择反击战术的后排位置",
                    Enumerable.Range(0, player.Field[0].Length).Where(slot => player.Field[1][slot] is null).Select(slot => $"1:{slot}"), 1,
                    referenceKey: "entryCards", minimumReferenceCount: 2, referenceChoiceIndex: 1));
                break;

            case "S02-0010":
                steps.Add(CompositeStep("option", "disasterMode", "黑色莲花：预先声明天灾值调整",
                    ["-1", "0", "1"], 1, 1));
                break;

            case "S02-0011":
                steps.Add(CompositeStep("enemy-legion", "killTargets", "纷乱箭：预先选择最多3张原本兵力不高于2000的军团",
                    PublicLegions(opponent).Where(card => card.OriginalTroops <= 2000)
                        .Select(card => card.InstanceId), 1, 3));
                break;

            case "S02-0013":
                steps.Add(CompositeStep("artifact-target", "artifactTarget", "神圣伽锁：预先选择叠放的对方圣物",
                    new[] { opponent.Relic }.Concat(opponent.ExtraRelics).Where(card => card is not null)
                        .Select(card => card!.InstanceId), 1));
                break;

            case "S02-0306":
                break;

            case "S02-0522":
            {
                var firstSegment = L12CompositeEffectPlans.Segments(source.CardId)[0];
                steps.Add(CompositeTargetOrSkipStep(firstSegment, "enemy-legion", "primaryTarget",
                    "倪克斯的陨星：选择本回合兵力-3000的目标",
                    PublicLegions(opponent).Select(card => card.InstanceId)));
                break;
            }

            case "S02-0105":
            {
                var firstSegment = L12CompositeEffectPlans.Segments(source.CardId)[0];
                steps.Add(CompositeTargetOrSkipStep(firstSegment, "enemy-legion", "killTarget",
                    "乾坤 阳：预先选择击杀目标",
                    PublicLegions(opponent).Where(card => card.OriginalTroops <= 3000 && !card.Hidden)
                        .Select(card => card.InstanceId)));
                break;
            }

            case "S02-0521":
                steps.Add(CompositeStep("target-morale", "flipTargets", "荣耀之路：预先选择最多3张要翻转的士气",
                    player.Morale.Where(card => CanFlipMoraleToGodPower(card)).Select(card => card.InstanceId), 0, 3));
                break;

            case "S02-0621":
                break;

            case "S02-0207":
                steps.Add(CompositeStep("field-legion", "discardTargets", "沙漠君临：预先选择最多3张要弃置的我方军团",
                    PublicLegions(player).Select(card => card.InstanceId), 0, 3));
                steps.Add(CompositeStep("composite-desert-hand", "summonTarget",
                    "沙漠君临：预先选择天灾等级与弃置数量相同的【太阳城】军团", ["dynamic"], 1));
                steps.Add(CompositeStep("prospective-entry-slot", "summonSlot", "沙漠君临：预先选择活跃登场的位置",
                    ["dynamic"], 1, referenceKey: "discardTargets"));
                break;

            case "S02-0307":
            {
                var targets = PublicLegions(opponent).Where(card => !card.Hidden)
                    .Select(card => card.InstanceId).ToArray();
                if (targets.Length > 0)
                    steps.Add(CompositeStep("enemy-legion", "curseTarget", "海拉：预先选择兵力-3000的对方军团",
                        targets, 1));
                else
                    steps.Add(CompositeStep("effect-skip", "curseTarget", "海拉：当前没有合法目标，效果部分跳过",
                        [], 0, 0, autoSelectWhenExact: true));
                break;
            }

            case "S02-0206":
                steps.Add(CompositeStep("field-legion", "buffTarget", "无畏的刺杀：预先选择我方前排1张【太阳城】军团",
                    player.Field[0].Where(card => card is not null && IsFieldLegion(card)
                            && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng") && !card.Hidden)
                        .Select(card => card!.InstanceId), 1));
                break;

            case "S02-0406":
                steps.Add(CompositeStep("option", "mode", "天下布武：选择以下一项",
                    ["mode:row-cost", "mode:front-attack", "mode:free-move"], 1, 1,
                    new()
                    {
                        ["mode:row-cost"] = "选择对方1排所有军团，本回合费用-2",
                        ["mode:front-attack"] = "本回合我方前排所有【高天原】军团进攻时兵力+1000",
                        ["mode:free-move"] = "本回合我方所有活跃的【高天原】军团可免费进行1格位移",
                    }));
                steps.Add(CompositeStep("option", "row", "天下布武：预先选择对方前排或后排",
                    ["row:0", "row:1"], 1, 1, requiredChoice: "mode:row-cost"));
                break;
        }

        // Composite mode:none means “skip this optional segment and continue the remaining
        // printed effect”. Cancelling the declaration is a different action (for a hand play,
        // it also leaves the card and its printed cost untouched), so expose both only through
        // the explicit separate-choice policy and let the shared prompt layer label them apart.
        foreach (var modeStep in steps.Where(step => step.Kind == "option"
                     && step.ValidChoices.Contains("mode:none", StringComparer.OrdinalIgnoreCase)))
            modeStep.CancellationPolicy = L12ActivationCancellationPolicy.SeparateChoice;

        if (effectOnlyRepeat)
        {
            if (source.CardId == "S02-0207")
            {
                // The discarded legions are the colon cost, so an effect-only
                // repeat declares only the cost-dependent count. No battlefield
                // card is selected or moved as payment a second time.
                steps.RemoveAll(step => step.DeclarationKey == "discardTargets");
                steps.Insert(0, CompositeStep("option", "desertRepeatCount",
                    "沙漠君临：声明不再支付的原费用数量",
                    ["count:0", "count:1", "count:2", "count:3"], 1, 1,
                    new()
                    {
                        ["count:0"] = "不再弃置，按数量0处理",
                        ["count:1"] = "不再弃置，按数量1处理",
                        ["count:2"] = "不再弃置，按数量2处理",
                        ["count:3"] = "不再弃置，按数量3处理",
                    }));
            }
            var costKeys = L12CompositeEffectPlans.Segments(source.CardId)
                .Where(segment => segment.CostKey is not null)
                .Select(segment => segment.CostKey!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            steps.RemoveAll(step => step.DeclarationKey is not null && costKeys.Contains(step.DeclarationKey));
            foreach (var segment in L12CompositeEffectPlans.Segments(source.CardId)
                         .Where(segment => segment.RequiredMode is not null))
            {
                var declarationKey = segment.RequiredDeclarationKey ?? "mode";
                var modeStep = steps.FirstOrDefault(step => declarationKey.Equals(step.DeclarationKey,
                    StringComparison.OrdinalIgnoreCase));
                if (modeStep is null || modeStep.ValidChoices.Contains(segment.RequiredMode!,
                        StringComparer.OrdinalIgnoreCase)) continue;
                modeStep.ValidChoices.Add(segment.RequiredMode!);
                modeStep.ChoiceLabels.TryAdd(segment.RequiredMode!, segment.Text.Replace("消耗并翻转", "无需再次支付：")
                    .Replace("消耗", "无需再次支付：").Replace("返还", "无需再次支付："));
            }
        }

        if (steps.Count == 0)
        {
            if (!effectOnlyRepeat) return CommandResult.Reject("该卡牌没有复合效果声明计划");
            CompleteRepeatedCompositeEffectDeclaration(new L12PendingActivation
            {
                ActivationId = $"activation-{++State.ActivationSequence}",
                Controller = playerIndex,
                SourceInstanceId = source.InstanceId,
                SourceCardId = source.CardId,
                Ability = ability,
                Text = $"自动提交〈{source.Name}〉的重复效果",
                ValidChoices = [],
                PlayCardInstanceId = source.InstanceId,
            });
            return CommandResult.Ok();
        }
        return BeginPendingActivationSequence(playerIndex, source, ability, steps,
            triggerCandidateId: null, playCardInstanceId: source.InstanceId, responseTargetStackItemId: null,
            initialize);
    }

    private static L12ActivationSelectionStep CompositeStep(string kind, string key, string text,
        IEnumerable<string> choices, int min, int max = 1, Dictionary<string, string>? labels = null,
        string? requiredChoice = null, string? referenceKey = null, int minimumReferenceCount = 0,
        int referenceChoiceIndex = 0, bool autoSelectWhenExact = false,
        bool autoSelectEquivalentOrdinaryMorale = false, bool isCostSelection = false)
        => new()
        {
            Kind = kind,
            DeclarationKey = key,
            IsCostSelection = isCostSelection,
            Text = text,
            ValidChoices = choices.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            MinChoose = min,
            MaxChoose = max,
            ChoiceLabels = labels ?? [],
            RequiredDeclaredChoice = requiredChoice,
            ReferenceDeclarationKey = referenceKey,
            MinimumReferenceCount = minimumReferenceCount,
            ReferenceChoiceIndex = referenceChoiceIndex,
            AutoSelectWhenExact = autoSelectWhenExact,
            AutoSelectEquivalentOrdinaryMorale = autoSelectEquivalentOrdinaryMorale,
        };

    private static L12ActivationSelectionStep CompositeTargetOrSkipStep(
        L12CompositeEffectSegmentSpec segment, string kind, string key, string text,
        IEnumerable<string> choices)
    {
        var available = choices.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return available.Length == 0 && segment.SkipWhenNoLegalTargets
            ? CompositeStep("effect-skip", key,
                $"{text}；当前没有合法目标，仅跳过此效果段", [], 0, 0,
                autoSelectWhenExact: true)
            : CompositeStep(kind, key, text, available, 1);
    }

    private IEnumerable<string> CompositeOrdinaryPaymentChoices(L12PlayerState player)
    {
        foreach (var temporary in TemporaryMoralePaymentChoices(player)) yield return temporary;
        foreach (var morale in player.Morale.Where(card => !card.Tapped)) yield return morale.InstanceId;
        foreach (var fieldResource in SpendableFieldMoraleResources(player)) yield return fieldResource.InstanceId;
    }

    private void CompleteCompositeHandPlayDeclaration(L12PendingActivation activation)
    {
        var player = State.Players[activation.Controller];
        var card = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == activation.PlayCardInstanceId
            && candidate.CardId == activation.SourceCardId);
        if (card is null)
        {
            AddEvent("ability-rejected", activation.Controller, "复合效果来源已不在手牌，未支付费用也未入栈");
            return;
        }
        var choice = EncodeCompositeDeclaration(activation.DeclaredValues);
        var result = PlayCard(activation.Controller, new L12Command("playCard", card.InstanceId, Choice: choice));
        if (!result.Accepted)
            AddEvent("ability-rejected", activation.Controller, result.Error ?? "复合效果声明失效，未支付费用也未入栈");
    }

    private void CompleteCommittedCompositeEffectDeclaration(L12PendingActivation activation)
    {
        var player = State.Players[activation.Controller];
        var source = player.Resolving.FirstOrDefault(card => card.InstanceId == activation.PlayCardInstanceId
            && card.CardId == activation.SourceCardId);
        var error = "复合战术来源已离开结算区";
        if (source is null || !ValidateCompositeHandPlayDeclaration(activation.Controller, source,
                activation.DeclaredValues, out error))
        {
            AbortCommittedCompositeEffectDeclaration(activation, error);
            return;
        }
        if (!TryCommitCompositePreStackCosts(activation.Controller, source, activation.DeclaredValues))
        {
            AbortCommittedCompositeEffectDeclaration(activation, "复合战术的发动费用已失效；未发生部分支付");
            return;
        }
        var data = CompositeFirstSegmentData(source.CardId, activation.DeclaredValues)
            ?? new Dictionary<string, string>();
        RecordCompositePreResponseCosts(source.CardId, activation.DeclaredValues, data);
        data["effectGeneratedPlay"] = "free";
        data["originZone"] = "library";
        if (!string.IsNullOrWhiteSpace(activation.PlayerLogGroupId))
        {
            data["playerLogGroupId"] = activation.PlayerLogGroupId;
            data["playerLogTiming"] = "play";
        }
        var child = PushEffect(activation.Controller, source, "play", $"由其他效果免费打出的〈{source.Name}〉战术效果",
            CompositeFirstSegmentTargets(source.CardId, activation.DeclaredValues), data);
        var parent = State.EffectStack.FirstOrDefault(item =>
            item.StackItemId == activation.CommittedParentStackItemId);
        if (parent is not null) parent.Data["compositeGeneratedChildStackId"] = child.StackItemId;
        ResumeCommittedCompositeParent(activation);
    }

    private void CompleteRepeatedCompositeEffectDeclaration(L12PendingActivation activation)
    {
        var source = CreateCard(activation.SourceCardId, activation.SourceInstanceId);
        if (!ValidateCompositeHandPlayDeclaration(activation.Controller, source,
                activation.DeclaredValues, out var error, effectOnlyRepeat: true))
        {
            AddEvent("effect-cancelled", activation.Controller,
                $"〈{source.Name}〉的重复效果声明失效：{error}", source);
            ResumeAfterPostResolutionGeneratedInteraction();
            return;
        }
        var data = CompositeFirstSegmentData(source.CardId, activation.DeclaredValues)
            ?? new Dictionary<string, string>();
        data["repeatedEffectOnly"] = "true";
        PushEffect(activation.Controller, source, "play", $"托勒密十三世再次发动的〈{source.Name}〉效果",
            CompositeFirstSegmentTargets(source.CardId, activation.DeclaredValues), data);
    }

    private void AbortCommittedCompositeEffectDeclaration(L12PendingActivation activation, string reason)
    {
        var player = State.Players[activation.Controller];
        var source = player.Resolving.FirstOrDefault(card => card.InstanceId == activation.PlayCardInstanceId);
        if (source is not null)
        {
            player.Resolving.Remove(source);
            ResetCardForPrivateZone(source);
            player.Graveyard.Add(source);
        }
        AddEvent("ability-rejected", activation.Controller, reason);
        ResumeCommittedCompositeParent(activation);
    }

    private void ResumeCommittedCompositeParent(L12PendingActivation activation)
    {
        var parent = State.EffectStack.FirstOrDefault(item => item.StackItemId == activation.CommittedParentStackItemId);
        if (parent is null) return;
        FinishStackItem(parent);
    }

    private static string EncodeCompositeDeclaration(IReadOnlyDictionary<string, List<string>> declared)
    {
        var json = JsonSerializer.Serialize(declared);
        return CompositePlanChoicePrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    private static bool TryDecodeCompositeDeclaration(string? choice,
        out Dictionary<string, List<string>> declared)
    {
        declared = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (choice?.StartsWith(CompositePlanChoicePrefix, StringComparison.Ordinal) != true) return false;
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(choice[CompositePlanChoicePrefix.Length..]));
            var decoded = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(json);
            if (decoded is null) return false;
            declared = new Dictionary<string, List<string>>(decoded, StringComparer.OrdinalIgnoreCase);
            return true;
        }
        catch (FormatException) { return false; }
        catch (JsonException) { return false; }
    }

    private bool ValidateCompositeHandPlayDeclaration(int controller, L12CardInstance card,
        IReadOnlyDictionary<string, List<string>> declared, out string error, bool effectOnlyRepeat = false)
    {
        error = "复合效果的选项、目标或费用对象已失效";
        // 无前置声明的战术在查看或展示后才选择后段，重复时也不应提前要求后段选项。
        if (effectOnlyRepeat && declared.Count == 0
            && L12CompositeEffectPlans.HasHandPlayPlan(card.CardId)
            && !L12CompositeEffectPlans.RequiresHandPlayDeclaration(card.CardId)) return true;
        var player = State.Players[controller];
        var opponent = State.Players[OpposingLeader(controller)];
        var mode = declared.GetValueOrDefault("mode", []).SingleOrDefault();
        bool Enemy(string key, Func<L12CardInstance, bool>? predicate = null)
        {
            var id = declared.GetValueOrDefault(key, []).SingleOrDefault();
            return PublicLegions(opponent).Any(target => target.InstanceId == id && !target.Hidden
                && (predicate?.Invoke(target) ?? true));
        }
        bool EnemyOrSkippableEmpty(string key, Func<L12CardInstance, bool>? predicate = null)
        {
            if (Enemy(key, predicate)) return true;
            var first = L12CompositeEffectPlans.Segments(card.CardId).FirstOrDefault();
            return first?.SkipWhenNoLegalTargets == true
                && first.PublicTargetKeys?.Contains(key, StringComparer.OrdinalIgnoreCase) == true
                && declared.GetValueOrDefault(key, []).Count == 0
                && !PublicLegions(opponent).Any(target => !target.Hidden
                    && (predicate?.Invoke(target) ?? true));
        }
        bool Own(string key, Func<L12CardInstance, bool>? predicate = null)
        {
            var id = declared.GetValueOrDefault(key, []).SingleOrDefault();
            return PublicLegions(player).Any(target => target.InstanceId == id && (predicate?.Invoke(target) ?? true));
        }
        bool OrdinaryCost(string key)
        {
            var id = declared.GetValueOrDefault(key, []).SingleOrDefault();
            return id is not null && CanConsumeSelectedResources(player, 1, [id]);
        }
        bool EnemyMany(string key, int maximum, Func<L12CardInstance, bool>? predicate = null)
        {
            var ids = declared.GetValueOrDefault(key, []);
            return ids.Count is > 0 && ids.Count <= maximum
                && ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() == ids.Count
                && ids.All(id => PublicLegions(opponent).Any(target => target.InstanceId == id && !target.Hidden
                    && (predicate?.Invoke(target) ?? true)));
        }
        bool Grave(string key, Func<L12CardInstance, bool>? predicate = null)
        {
            var id = declared.GetValueOrDefault(key, []).SingleOrDefault();
            return player.Graveyard.Any(target => target.InstanceId == id && (predicate?.Invoke(target) ?? true));
        }
        var valid = card.CardId switch
        {
            "S01-0005" => declared.GetValueOrDefault("volleyMode", []).SingleOrDefault() is { } volleyMode
                && volleyMode is "mode:front" or "mode:back" or "mode:single"
                && (volleyMode != "mode:single" || Enemy("singleTarget")),
            "S01-0006" => effectOnlyRepeat || declared.GetValueOrDefault("discardCost", []) is [var discardId]
                && discardId != card.InstanceId && player.Hand.Any(candidate => candidate.InstanceId == discardId),
            "S01-0007" => declared.Count == 0,
            "S01-0009" => (effectOnlyRepeat || Own("returnTarget")) && Own("buffTarget"),
            "S01-0010" => ValidateForgedOrdersDeclaration(opponent, declared),
            "S01-0011" => declared.GetValueOrDefault("lockTarget", []).SingleOrDefault() is { } lockTarget
                && (PublicLegions(opponent).Any(target => target.InstanceId == lockTarget && !target.Hidden)
                    || opponent.Morale.Any(target => target.InstanceId == lockTarget)),
            "S01-0013" => mode is "mode:none" or "mode:use"
                && (mode != "mode:use" || opponent.Hand.Count > 0 && (effectOnlyRepeat || OrdinaryCost("scoutCost"))),
            "S01-0014" => declared.Count == 0,
            "S01-0015" => declared.Count == 0,
            "S01-0118" => declared.GetValueOrDefault("buffTarget", []).SingleOrDefault() is { } marchTarget
                && (marchTarget == "mode:none" || Own("buffTarget", target =>
                    FindOnField(player, target.InstanceId, out var row, out _) is not null && row == 0)),
            "S01-0119" => declared.Count == 0,
            "S01-0221" => declared.GetValueOrDefault("duatMode", []).SingleOrDefault() is { } duatMode
                && duatMode is "mode:kill" or "mode:recover"
                && (duatMode != "mode:kill" || Enemy("killTarget", target => target.Troops <= 5000))
                && (duatMode != "mode:recover" || declared.GetValueOrDefault("recoverTarget", []).SingleOrDefault() is { } recover
                    && (recover == "mode:none" || Grave("recoverTarget", target => target.CardId != card.CardId
                        && L12StructuredCardRules.HasFaction(player, target, "taiyangcheng") && CanEnterHandOrLibrary(target)))),
            "S01-0318" => (effectOnlyRepeat || declared.GetValueOrDefault("masterDamageCost", []).SingleOrDefault() == "cost:master-damage")
                && Grave("entryCard", target => target.CardType == "legion" && MeetsValkyrieEntryRequirements(player, target)
                    && IsDeclaredEntrySlotLegal(player, target, declared.GetValueOrDefault("entryBattlefield", []).SingleOrDefault(),
                        declared.GetValueOrDefault("entrySlot", []).SingleOrDefault())),
            "S01-0319" => ValidateHuntingMomentGraveEffect(player, declared)
                && Enemy("killTarget", target => target.Troops <= 6000),
            "S01-0419" => declared.Count == 0 || mode is "mode:none" or "mode:morale"
                && (mode == "mode:none" || declared.GetValueOrDefault("moraleTarget", []).SingleOrDefault() is { } moraleTarget
                    && player.Morale.Any(card => card.InstanceId == moraleTarget && card.Tapped)),
            "S01-0418" => Enemy("killTarget", target => L12StructuredCardRules.CurrentCostAtMost(target, 7)),
            "S02-0009" => ValidateDefenseDeploymentDeclaration(player, card, declared),
            "S02-0010" => declared.GetValueOrDefault("disasterMode", []).SingleOrDefault() is "-1" or "0" or "1",
            "S02-0011" => EnemyMany("killTargets", 3, target => target.OriginalTroops <= 2000),
            "S02-0013" => declared.GetValueOrDefault("artifactTarget", []).SingleOrDefault() is { } artifactId
                && new[] { opponent.Relic }.Concat(opponent.ExtraRelics)
                    .Any(target => target?.InstanceId == artifactId && target.CardType == "artifact"),
            "S02-0306" => (effectOnlyRepeat || player.MasterDamageTakenOutsideDisasterThisTurn >= 2
                && !L12CardNameUsageRules.HasUsed(player, card.CardId))
                && declared.Count == 0,
            "S02-0522" => EnemyOrSkippableEmpty("primaryTarget"),
            "S02-0105" => EnemyOrSkippableEmpty("killTarget", target => target.OriginalTroops <= 3000),
            "S02-0521" => declared.GetValueOrDefault("flipTargets", []).Count <= 3
                && declared.GetValueOrDefault("flipTargets", []).Distinct(StringComparer.OrdinalIgnoreCase).Count()
                    == declared.GetValueOrDefault("flipTargets", []).Count
                && declared.GetValueOrDefault("flipTargets", []).All(id => player.Morale.Any(resource =>
                    resource.InstanceId == id && CanFlipMoraleToGodPower(resource))),
            "S02-0620" => declared.Count == 0,
            "S02-0621" => declared.Count == 0,
            "S02-0207" => ValidateDesertDeclaration(player, card, declared, effectOnlyRepeat),
            "S02-0307" => (effectOnlyRepeat || player.Library.Count >= 1)
                && (declared.GetValueOrDefault("curseTarget", []).Count == 0 || Enemy("curseTarget")),
            "S02-0206" => Own("buffTarget", target => L12StructuredCardRules.HasFaction(player, target, "taiyangcheng")
                && FindOnField(player, target.InstanceId, out var row, out _) is not null && row == 0),
            "S02-0406" => mode is "mode:row-cost" or "mode:front-attack" or "mode:free-move"
                && (mode != "mode:row-cost" || declared.GetValueOrDefault("row", []).SingleOrDefault() is "row:0" or "row:1"),
            _ => ValidateStarterCompositeDeclaration(controller, card, declared),
        };
        return valid;
    }

    private static bool ValidateHuntingMomentGraveEffect(L12PlayerState player,
        IReadOnlyDictionary<string, List<string>> declared)
    {
        // 与计划、结算保持一致：墓地不足 4 张时按可用张数校验，允许"尽可能返回"。
        var available = player.Graveyard.Where(CanEnterHandOrLibrary)
            .Sum(L12StructuredCardRules.StarterGraveCardCopies);
        var required = Math.Min(4, available);
        var values = declared.GetValueOrDefault("graveEffect", [])
            .Concat(declared.GetValueOrDefault("graveEffectCopies", [])).ToArray();
        return required <= 0 ? values.Length == 0
            : TryResolveFixedGraveEffectDeclaration(player, values, required, out _);
    }

    private bool ValidateForgedOrdersDeclaration(L12PlayerState opponent,
        IReadOnlyDictionary<string, List<string>> declared)
    {
        var targets = declared.GetValueOrDefault("moveTargets", []);
        if (targets.Count is < 1 or > 2 || targets.Distinct(StringComparer.OrdinalIgnoreCase).Count() != targets.Count)
            return false;
        for (var index = 0; index < targets.Count; index++)
        {
            var target = FindOnField(opponent, targets[index], out var row, out var slot);
            var declaredSlot = declared.GetValueOrDefault($"moveSlot{index + 1}", []).SingleOrDefault();
            if (target is null || target.Hidden || !IsFieldLegion(target) || declaredSlot != $"{1 - row}:{slot}"
                || opponent.Field[1 - row][slot] is not null
                || L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId) && 1 - row == 1) return false;
        }
        return true;
    }

    private bool ValidateDefenseDeploymentDeclaration(L12PlayerState player, L12CardInstance source,
        IReadOnlyDictionary<string, List<string>> declared)
    {
        var cards = declared.GetValueOrDefault("entryCards", []);
        if (cards.Count > 2 || cards.Distinct(StringComparer.OrdinalIgnoreCase).Count() != cards.Count
            || cards.Any(id => player.Hand.All(candidate => candidate.InstanceId != id
                || candidate.InstanceId == source.InstanceId || !IsCounterTactic(candidate.CardId)))) return false;
        var slots = Enumerable.Range(1, cards.Count)
            .Select(index => declared.GetValueOrDefault($"entrySlot{index}", []).SingleOrDefault()).ToArray();
        return slots.Length == slots.Distinct(StringComparer.OrdinalIgnoreCase).Count()
            && slots.All(slotText => slotText?.Split(':') is ["1", var slotValue]
                && int.TryParse(slotValue, out var slot) && slot is >= 0 and <= 2 && player.Field[1][slot] is null);
    }

    private bool TryCommitCompositePreStackCosts(int controller, L12CardInstance source,
        IReadOnlyDictionary<string, List<string>>? declared)
    {
        var player = State.Players[controller];
        if (source.CardId == "S02-0307")
        {
            var result = L12LibraryOps.Mill(player, 1);
            if (!result.Success) return false;
            var discarded = result.Cards[0];
            ResetCardForPrivateZone(discarded);
            AddEvent("cost", controller, $"〈{source.Name}〉弃置牌库顶部1张牌作为发动费用", source, discarded);
            NotifyCardDiscarded(player, discarded, "library", causedByEffect: false);
        }
        if (source.CardId == "S02-0207")
        {
            var discardIds = (declared ?? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase))
                .GetValueOrDefault("discardTargets", []);
            var discards = discardIds.Select(id => FindOnField(player, id, out _, out _))
                .Where(card => card is not null && IsFieldLegion(card)).Cast<L12CardInstance>().ToArray();
            // 先验证全部费用，再移动任一实例，避免部分支付。
            if (discardIds.Count > 3 || discards.Length != discardIds.Count
                || discards.Select(card => card.InstanceId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != discardIds.Count)
                return false;
            foreach (var discard in discards)
                if (!RemoveFromField(player, discard, true, "作为〈沙漠君临〉的发动费用弃置",
                        leaveKind: L12FieldLeaveKind.Discard)) return false;
            AddEvent("cost", controller, $"〈{source.Name}〉在入栈前弃置{discards.Length}张我方军团作为发动费用",
                new[] { source }.Concat(discards).ToArray());
        }
        var declaration = declared ?? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var segments = L12CompositeEffectPlans.Segments(source.CardId);
        var preStackCosts = segments.Where(segment => segment.PreStackCost
            && CompositeSegmentEnabled(segment, declaration)).ToArray();
        if (preStackCosts.Length > 0
            && !preStackCosts.All(segment => TryPayCompositeDeclaredCost(controller, source, segment, declaration)))
            return false;
        var first = segments.FirstOrDefault(segment => CompositeSegmentEnabled(segment, declaration));
        if (preStackCosts.Length == 0 && first is not null
            && !TryPayCompositeDeclaredCost(controller, source, first, declaration)) return false;
        if (source.CardId == "S02-0306" && !L12CardNameUsageRules.TryUse(player, source.CardId))
            return false;
        return true;
    }

    private bool ValidateDesertDeclaration(L12PlayerState player, L12CardInstance source,
        IReadOnlyDictionary<string, List<string>> declared, bool effectOnlyRepeat)
    {
        var discards = declared.GetValueOrDefault("discardTargets", []);
        var discardCount = discards.Count;
        if (effectOnlyRepeat)
        {
            var countText = declared.GetValueOrDefault("desertRepeatCount", []).SingleOrDefault();
            if (countText?.Split(':') is not ["count", var countValue]
                || !int.TryParse(countValue, out discardCount) || discardCount is < 0 or > 3) return false;
        }
        else if (discards.Count > 3
            || discards.Distinct(StringComparer.OrdinalIgnoreCase).Count() != discards.Count
            || discards.Any(id => FindOnField(player, id, out _, out _) is not { } card || !IsFieldLegion(card)))
        {
            return false;
        }
        var summonId = declared.GetValueOrDefault("summonTarget", []).SingleOrDefault();
        var summon = player.Hand.FirstOrDefault(card => card.InstanceId == summonId
            && IsDesertHandSummonCandidate(player, card, discardCount, source.InstanceId)
            && CanSummonLegionFromHand(player, card));
        var slotText = declared.GetValueOrDefault("summonSlot", []).SingleOrDefault();
        if (summon is null || slotText?.Split(':') is not [var rowText, var slotValue]
            || !int.TryParse(rowText, out var row) || !int.TryParse(slotValue, out var slot)
            || row is < 0 or > 1 || (uint)slot >= (uint)BoardColumns) return false;
        var occupant = player.Field[row][slot];
        return occupant is null || !effectOnlyRepeat
            && discards.Contains(occupant.InstanceId, StringComparer.OrdinalIgnoreCase);
    }

    private Dictionary<string, string> CompositeFirstSegmentData(string cardId,
        IReadOnlyDictionary<string, List<string>> declared)
    {
        var segments = L12CompositeEffectPlans.Segments(cardId);
        var firstIndex = Enumerable.Range(0, segments.Count)
            .First(index => CompositeSegmentEnabled(segments[index], declared));
        var data = new Dictionary<string, string>
        {
            ["compositePlan"] = cardId,
            ["compositeSegment"] = firstIndex.ToString(),
            ["atomicFlow"] = segments[firstIndex].Flow,
            ["atomicContinuation"] = "true",
        };
        if (L12CompositeEffectPlans.UsesSingleResponseEffect(cardId))
            data["compositeResponseScope"] = "single-effect";
        foreach (var pair in declared) data[$"declared:{pair.Key}"] = string.Join('|', pair.Value);
        var first = segments[firstIndex];
        if (first.CostKind == "return-field-legion") data.Remove($"declared:{first.CostKey}");
        if (first.SkipWhenNoLegalTargets && first.PublicTargetKeys is { Length: > 0 } targetKeys
            && targetKeys.All(key => declared.GetValueOrDefault(key, []).Count == 0))
        {
            data["skipCompositeSettlement"] = "true";
            data["effectResultStatus"] = "skipped";
            data["effectFailureReason"] = $"首个效果段“{first.Text}”没有合法目标；仅跳过该段";
            data["effectPlayerReason"] = "开始处理该段时没有合法对象";
            data["unrespondable"] = "true";
            data["preserveSourceSnapshot"] = "true";
        }
        // 沙漠君临的公开效果分支由“冒号前实际支付的弃置数量”决定；托勒密重复
        // 效果则由玩家声明同一数量。两条入口必须投影为同一个公开分支身份，避免
        // 结算器正确执行但按钮、动效、日志和回放无法定位到权威能力段。
        if (cardId.Equals("S02-0207", StringComparison.OrdinalIgnoreCase)
            && !data.ContainsKey("declared:desertRepeatCount"))
        {
            var discardCount = declared.GetValueOrDefault("discardTargets", []).Count;
            data["declared:desertRepeatCount"] = $"count:{discardCount}";
        }
        return data;
    }

    private static string[] CompositeFirstSegmentTargets(string cardId,
        IReadOnlyDictionary<string, List<string>> declared)
    {
        var segments = L12CompositeEffectPlans.Segments(cardId);
        return CompositeSegmentTargets(segments.First(segment => CompositeSegmentEnabled(segment, declared)), declared);
    }

    private static bool CompositeSegmentEnabled(L12CompositeEffectSegmentSpec segment,
        IReadOnlyDictionary<string, List<string>> declared)
        => segment.RequiredMode is null || declared
            .GetValueOrDefault(segment.RequiredDeclarationKey ?? "mode", [])
            .Contains(segment.RequiredMode, StringComparer.OrdinalIgnoreCase);

    private static bool CompositeSegmentEnabled(L12CompositeEffectSegmentSpec segment, L12StackItem item)
        => segment.RequiredMode is null || CompositeDeclared(item, segment.RequiredDeclarationKey ?? "mode")
            .Contains(segment.RequiredMode, StringComparer.OrdinalIgnoreCase);

    private static string[] CompositeSegmentTargets(L12CompositeEffectSegmentSpec segment,
        IReadOnlyDictionary<string, List<string>> declared)
        => (segment.PublicTargetKeys ?? []).SelectMany(key => declared.GetValueOrDefault(key, []))
            .Where(value => !value.StartsWith("mode:", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private static string[] CompositeDeclared(L12StackItem item, string key)
        => item.Data.GetValueOrDefault($"declared:{key}", string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries);

    private static (string[] ResourceIds, int TemporaryMorale) CompositeReservedBasePayment(
        IReadOnlyDictionary<string, List<string>>? declared)
    {
        if (declared is null) return ([], 0);
        var selected = new[]
            { "flipTargets", "secondCost", "drawCost", "searchCost", "buffCost", "lotusCost",
                "campHealCost", "campDrawCost", "scoutCost" }
            .SelectMany(key => declared.GetValueOrDefault(key, []))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return (selected.Where(id => !TryParseTemporaryMoralePaymentChoice(id, out _)).ToArray(),
            SelectedTemporaryMoraleCount(selected));
    }

    private static Dictionary<string, string> CompositeContinuationData(L12StackItem item)
        => item.Data.Where(pair =>
                pair.Key.StartsWith("composite", StringComparison.OrdinalIgnoreCase)
                || pair.Key.StartsWith("declared:", StringComparison.OrdinalIgnoreCase)
                || pair.Key.StartsWith(CompositePaidCostReceiptPrefix, StringComparison.Ordinal)
                || pair.Key is "playerLogGroupId" or "playerLogTiming" or PaidCostSummaryDataKey
                || pair.Key is "bonusTroops" or "bonusCost"
                || pair.Key is "repeatedEffectOnly" or "effectGeneratedPlay" or "originZone" or "attackPlan"
                || pair.Key is "ability" or "freeMasterActivation" or "freeMasterSource")
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

    private static bool CompositeSegmentAlreadyDeclaredAsDisabled(
        L12CompositeEffectSegmentSpec segment, L12StackItem item)
    {
        if (segment.RequiredMode is null) return false;
        var declared = CompositeDeclared(item, segment.RequiredDeclarationKey ?? "mode");
        return declared.Length > 0
            && !declared.Contains(segment.RequiredMode, StringComparer.OrdinalIgnoreCase);
    }

    private static void CopyCompositeContinuationData(L12StackItem source, L12StackItem destination)
    {
        foreach (var pair in CompositeContinuationData(source)) destination.Data[pair.Key] = pair.Value;
        destination.Data["compositeOriginTrigger"] =
            source.Data.GetValueOrDefault("compositeOriginTrigger") ?? source.Trigger;
    }

    private static bool CompositeUsesSingleSettlementWindow(L12StackItem item, string? planId = null)
        => item.Data.GetValueOrDefault("compositeResponseScope") is "single-effect" or "unrespondable-effect"
            || L12CompositeEffectPlans.UsesSingleResponseEffect(planId
                ?? item.Data.GetValueOrDefault("compositePlan"));

    private bool TryBuildCompositeSegmentDeclarationSteps(int controller, L12StackItem item,
        L12CompositeEffectSegmentSpec segment, out List<L12ActivationSelectionStep> steps)
    {
        steps = [];
        var player = State.Players[controller];
        var opponent = State.Players[OpposingLeader(controller)];
        if (segment.Flow == "palace-exchange-revive")
        {
            var choices = PalaceEntryCandidates(controller, PalaceReturnedMorale(item))
                .Select(card => card.InstanceId).ToArray();
            if (choices.Length == 0) return false;
            steps.Add(CompositeStep("grave-card", "entryCard", "凌霄宝殿：选择墓地中符合条件的【天廷】军团",
                choices, 1));
            steps.Add(CompositeStep("effect-entry-battlefield", "entryBattlefield", "凌霄宝殿：选择登场战场",
                ["dynamic"], 1, referenceKey: "entryCard"));
            steps.Add(CompositeStep("effect-entry-slot", "entrySlot", "凌霄宝殿：选择活跃登场位置",
                ["dynamic"], 1, referenceKey: "entryCard"));
            foreach (var step in steps) step.CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed;
            return true;
        }
        var targetKey = segment.PublicTargetKeys?.SingleOrDefault();
        switch (segment.Flow)
        {
            case "ritual-disaster":
                steps.Add(CompositeStep("option", "disasterValue",
                    "祭天仪式：选择将天灾值增加或减少最多2点",
                    ["-2", "-1", "0", "1", "2"], 1, 1));
                return true;
            case "observing-stars-morale":
            {
                if (player.MoraleDeck.Count == 0) return false;
                var requiredMode = segment.RequiredMode ?? "mode:morale";
                steps.Add(CompositeStep("option", "mode",
                    "观星：选择是否从士气牌库追加1张活跃士气",
                    ["mode:none", requiredMode], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续追加士气效果",
                        [requiredMode] = "从士气牌库追加1张活跃士气",
                    }));
                return true;
            }
            case "mimir-mill":
            {
                var requiredMode = segment.RequiredMode ?? "mode:mill";
                steps.Add(CompositeStep("option", "mode",
                    "密米尔之泉：选择是否弃置我方牌库顶部2张牌",
                    ["mode:none", requiredMode], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续弃牌效果",
                        [requiredMode] = "弃置我方牌库顶部2张牌",
                    }));
                return true;
            }
            case "camp-heal":
            {
                var resources = CompositeOrdinaryPaymentChoices(player).ToArray();
                var repeatedEffectOnly = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true";
                if (!repeatedEffectOnly && resources.Length < segment.Cost) return false;
                steps.Add(CompositeStep("option", "campMode",
                    "野外扎营：选择是否消耗1士气，并选择主宰增加血量或抽牌",
                    ["mode:none", "mode:heal", "mode:draw"], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续效果",
                        ["mode:heal"] = "消耗1士气：我方主宰增加1点血量",
                        ["mode:draw"] = "消耗1士气：抽取1张牌",
                    }));
                if (!repeatedEffectOnly)
                {
                    steps.Add(CompositeStep("composite-ordinary-payment", "campHealCost",
                        "野外扎营：选择治疗段消耗的1份资源", resources, 1,
                        requiredChoice: "mode:heal", autoSelectEquivalentOrdinaryMorale: true));
                    steps.Add(CompositeStep("composite-ordinary-payment", "campDrawCost",
                        "野外扎营：选择抽牌段消耗的1份资源", resources, 1,
                        requiredChoice: "mode:draw", autoSelectEquivalentOrdinaryMorale: true));
                }
                return true;
            }
            case "black-lotus-morale":
            {
                var resources = CompositeOrdinaryPaymentChoices(player).ToArray();
                if (resources.Length < segment.Cost) return false;
                var requiredMode = segment.RequiredMode ?? "mode:morale";
                steps.Add(CompositeStep("option", "mode",
                    "黑色莲花：是否消耗3士气，将此战术休整置入士气区？",
                    ["mode:none", requiredMode], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续效果，此战术结算后置入墓地",
                        [requiredMode] = "消耗3士气：将此战术休整置入士气区并视为1张士气",
                    }));
                steps.Add(CompositeStep("composite-ordinary-payment", segment.CostKey ?? "lotusCost",
                    "黑色莲花：选择将此战术置入士气区所消耗的3份资源",
                    resources, segment.Cost, segment.Cost, requiredChoice: requiredMode,
                    autoSelectEquivalentOrdinaryMorale: true));
                return true;
            }
            case "qianyang-draw":
            {
                var repeatedEffectOnly = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true";
                if (!repeatedEffectOnly && !CanReturnMorale(player, segment.Cost)) return false;
                var requiredMode = segment.RequiredMode ?? "mode:draw";
                steps.Add(CompositeStep("option", "mode",
                    "乾坤 阳：是否返还1士气，发动独立的抽牌效果？",
                    ["mode:none", requiredMode], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续抽牌效果",
                        [requiredMode] = "返还1士气：抽取1张牌",
                    }));
                if (!repeatedEffectOnly)
                    steps.Add(CompositeStep("resource-return", segment.CostKey ?? "drawCost",
                        "乾坤 阳：选择返还的1张士气",
                        player.Morale.Select(card => card.InstanceId), segment.Cost, segment.Cost,
                        requiredChoice: requiredMode));
                return true;
            }
            case "round-table-buff":
            {
                var targets = PublicLegions(player).Where(card => card.HasTrait("圆桌骑士"))
                    .Select(card => card.InstanceId).ToArray();
                var resources = CompositeOrdinaryPaymentChoices(player).ToArray();
                var repeatedEffectOnly = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true";
                if (targets.Length == 0 || !repeatedEffectOnly && resources.Length < segment.Cost
                    || string.IsNullOrWhiteSpace(targetKey)) return false;
                var requiredMode = segment.RequiredMode ?? "mode:buff";
                steps.Add(CompositeStep("option", "mode",
                    "圆桌领域：是否消耗1士气，使我方1张【圆桌骑士】军团本回合兵力+2000？",
                    ["mode:none", requiredMode], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续强化效果",
                        [requiredMode] = "消耗1士气：选择我方1张【圆桌骑士】军团，本回合兵力+2000",
                    }));
                steps.Add(CompositeStep("field-legion", targetKey,
                    "圆桌领域：选择本回合兵力+2000的【圆桌骑士】军团",
                    targets, 1, requiredChoice: requiredMode));
                if (!repeatedEffectOnly)
                    steps.Add(CompositeStep("composite-ordinary-payment", segment.CostKey ?? "buffCost",
                        "圆桌领域：选择支付的1份资源", resources, segment.Cost, segment.Cost,
                        requiredChoice: requiredMode, autoSelectEquivalentOrdinaryMorale: true));
                return true;
            }
            case "rune-search-choice":
            {
                var resources = CompositeOrdinaryPaymentChoices(player).ToArray();
                var repeatedEffectOnly = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true";
                if (player.Library.Count == 0 || !repeatedEffectOnly && resources.Length < segment.Cost)
                    return false;
                var requiredMode = segment.RequiredMode ?? "mode:search";
                steps.Add(CompositeStep("option", "mode",
                    "符文之力：是否消耗1士气，发动独立的牌库查看效果？",
                    ["mode:none", requiredMode], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续牌库查看效果",
                        [requiredMode] = "消耗1士气：查看牌库顶部3张牌并处理符合条件的【彼界】卡牌",
                    }));
                if (!repeatedEffectOnly)
                    steps.Add(CompositeStep("composite-ordinary-payment", segment.CostKey ?? "runeSearchCost",
                        "符文之力：选择牌库查看段消耗的1份资源",
                        resources, segment.Cost, segment.Cost, requiredChoice: requiredMode,
                        autoSelectEquivalentOrdinaryMorale: true));
                return true;
            }
            case "zhuge-disaster":
                steps.Add(CompositeStep("option", "disasterMode", "诸葛亮：是否调整天灾值？",
                    ["mode:none", "mode:use"], 1, 1, new() { ["mode:none"] = "不发动", ["mode:use"] = "发动" }));
                steps.Add(CompositeStep("option", "disasterValue", "诸葛亮：选择天灾值增加或减少1",
                    ["-1", "1"], 1, 1, requiredChoice: "mode:use"));
                return true;
            case "scout-shuffle-effect":
            {
                bool repeated = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true";
                if (opponent.Hand.Count == 0 || !repeated && ActiveResourceCount(player) < 1) return false;
                steps.Add(CompositeStep("option", "mode", repeated
                    ? "前线侦查：是否使对方选择1张手牌洗回牌库？无需再次消耗士气"
                    : "前线侦查：是否消耗1士气，使对方选择1张手牌洗回牌库？",
                    ["mode:none", "mode:use"], 1, 1, new()
                    {
                        ["mode:none"] = "不发动",
                        ["mode:use"] = "发动",
                    }));
                if (!repeated)
                    steps.Add(CompositeStep("composite-ordinary-payment", "scoutCost",
                        "前线侦查：选择消耗的1份资源", CompositeOrdinaryPaymentChoices(player), 1,
                        requiredChoice: "mode:use", autoSelectEquivalentOrdinaryMorale: true));
                return true;
            }
            case "oiran-ready-morale":
            {
                var rested = player.Morale.Where(card => card.Tapped)
                    .Select(card => card.InstanceId).ToArray();
                if (rested.Length == 0 || string.IsNullOrWhiteSpace(targetKey)) return false;
                var requiredMode = segment.RequiredMode ?? "mode:morale";
                var modeKey = segment.RequiredDeclarationKey ?? "mode";
                steps.Add(CompositeStep("option", modeKey,
                    "花魁的馈赠：选择是否将我方最多1张当前休整士气转为活跃",
                    ["mode:none", requiredMode], 1, 1,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["mode:none"] = "不发动恢复士气的后续效果",
                        [requiredMode] = "将我方最多1张当前休整士气转为活跃",
                    }));
                steps.Add(CompositeStep("target-morale", targetKey,
                    "花魁的馈赠：选择转为活跃的当前休整士气",
                    rested, 1, requiredChoice: requiredMode));
                return true;
            }
            case "thutmose-kill":
            {
                var targets = PublicLegions(opponent).Where(card => card.Troops <= 1000)
                    .Select(card => card.InstanceId).ToArray();
                if (targets.Length == 0 || string.IsNullOrWhiteSpace(targetKey)) return false;
                steps.Add(CompositeStep("enemy-legion", targetKey,
                    "图特摩斯三世：选择减兵结算后当前兵力不高于1000的军团并击杀",
                    targets, 1));
                return true;
            }
            case "honda-kill":
            {
                var targets = PublicLegions(opponent).Where(card => L12StructuredCardRules.CurrentCostEquals(card, 0))
                    .Select(card => card.InstanceId).ToArray();
                if (targets.Length == 0 || string.IsNullOrWhiteSpace(targetKey)) return false;
                steps.Add(CompositeStep("enemy-legion", targetKey,
                    "本多忠胜：选择减费结算后当前费用为0的军团并击杀",
                    targets, 1));
                return true;
            }
            case "nyx-secondary":
            {
                var targets = PublicLegions(opponent).Select(card => card.InstanceId).ToArray();
                var powers = player.Morale.Where(card => card.IsGodPower && !card.Tapped)
                    .Select(card => card.InstanceId).ToArray();
                var repeatedEffectOnly = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true";
                if (targets.Length == 0 || !repeatedEffectOnly && powers.Length < segment.Cost
                    || string.IsNullOrWhiteSpace(targetKey)) return false;
                var requiredMode = segment.RequiredMode ?? "mode:second";
                steps.Add(CompositeStep("option", "mode",
                    "倪克斯的陨星：是否消耗并翻转1神力，发动独立的兵力-2000效果？",
                    ["mode:none", requiredMode], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续效果",
                        [requiredMode] = "消耗并翻转1神力：选择对方1张军团，本回合兵力-2000",
                    }));
                if (!repeatedEffectOnly)
                    steps.Add(CompositeStep("target-morale", segment.CostKey ?? "secondCost",
                        "倪克斯的陨星：选择消耗并翻转的1张当前活跃神力",
                        powers, segment.Cost, segment.Cost, requiredChoice: requiredMode));
                steps.Add(CompositeStep("enemy-legion", targetKey,
                    "倪克斯的陨星：选择本回合兵力-2000的目标",
                    targets, 1, requiredChoice: requiredMode));
                return true;
            }
            case "glory-search":
            {
                var powers = player.Morale.Where(card => card.IsGodPower && !card.Tapped)
                    .Select(card => card.InstanceId).ToArray();
                var repeatedEffectOnly = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true";
                if (!repeatedEffectOnly && powers.Length < segment.Cost) return false;
                var requiredMode = segment.RequiredMode ?? "mode:search";
                steps.Add(CompositeStep("option", "mode",
                    "荣耀之路：是否消耗并翻转2神力，发动独立的牌库检索效果？",
                    ["mode:none", requiredMode], 1, 1, new()
                    {
                        ["mode:none"] = "不发动后续检索效果",
                        [requiredMode] = "消耗并翻转2神力：查看牌库，选择1张【奥林匹斯】卡牌展示并加入手牌，随后重洗牌库",
                    }));
                if (!repeatedEffectOnly)
                    steps.Add(CompositeStep("target-morale", segment.CostKey ?? "searchCost",
                        "荣耀之路：选择检索段消耗并翻转的2张当前活跃神力",
                        powers, segment.Cost, segment.Cost, requiredChoice: requiredMode));
                return true;
            }
            case "march-kill-segment":
            {
                var targets = PublicLegions(opponent).Where(card => card.Troops <= 6000)
                    .Select(card => card.InstanceId).ToArray();
                var repeatedEffectOnly = item.Data.GetValueOrDefault("repeatedEffectOnly") == "true";
                if ((!repeatedEffectOnly && !CanReturnMorale(player, segment.Cost)) || targets.Length == 0
                    || string.IsNullOrWhiteSpace(targetKey)) return false;
                var requiredMode = segment.RequiredMode ?? "mode:use";
                var modeKey = segment.RequiredDeclarationKey ?? "mode";
                steps.Add(CompositeStep("option", modeKey,
                    "神妙行军：是否返还2士气，发动独立的击杀段？",
                    ["mode:none", requiredMode], 1, 1,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["mode:none"] = "不发动后续击杀效果",
                        [requiredMode] = "返还2士气：击杀对方1张兵力不高于6000的军团",
                    }));
                if (!repeatedEffectOnly)
                    steps.Add(CompositeStep("target-morale", segment.CostKey ?? "marchReturnCost",
                        "神妙行军：选择返还的2张士气",
                        player.Morale.Select(card => card.InstanceId), segment.Cost, segment.Cost,
                        requiredChoice: requiredMode));
                steps.Add(CompositeStep("enemy-legion", targetKey,
                    "神妙行军：选择当前兵力不高于6000的击杀目标",
                    targets, 1, requiredChoice: requiredMode));
                return true;
            }
            case "cosmos-yin-buff":
            {
                var targets = PublicLegions(player).Select(card => card.InstanceId).ToArray();
                if (targets.Length == 0 || string.IsNullOrWhiteSpace(targetKey)) return false;
                steps.Add(CompositeStep("field-legion", targetKey,
                    "乾坤·阴：选择我方1张军团获得被弃置军团的费用与兵力",
                    targets, 1));
                return true;
            }
            case "draw-discard-discard":
            {
                if (player.Hand.Count == 0) return false;
                var discard = CompositeStep("hand-card", "discardTarget",
                    $"{item.SourceName}：抽牌完成后选择必须弃置的1张手牌",
                    player.Hand.Select(card => card.InstanceId), 1);
                discard.CancellationPolicy = L12ActivationCancellationPolicy.NotAllowed;
                steps.Add(discard);
                return true;
            }
            default:
                return false;
        }
    }

    private bool BeginCompositeSegmentDeclaration(L12StackItem item, L12CardInstance source,
        string planId, int segmentIndex, L12CompositeEffectSegmentSpec segment)
    {
        if (!TryBuildCompositeSegmentDeclarationSteps(item.Controller, item, segment, out var steps))
        {
            return QueueSkippedCompositeSettlementSegment(item, source, segmentIndex, segment,
                $"〈{source.Name}〉的“{segment.Text}”在声明时没有合法对象；仅跳过该段",
                "开始处理该段时没有合法对象");
        }

        var continuationData = CompositeContinuationData(item);
        if (L12CompositeEffectPlans.UsesSingleResponseEffect(planId))
        {
            continuationData["sameStackContinuation"] = "true";
            continuationData["unrespondable"] = "true";
        }
        var context = new CompositeSegmentDeclarationContext(planId, segmentIndex,
            item.Data.GetValueOrDefault("compositeOriginTrigger") ?? item.Trigger,
            continuationData);
        var result = BeginPendingActivationSequence(item.Controller, source,
            CompositeSegmentDeclarationAbility, steps, triggerCandidateId: null,
            playCardInstanceId: source.InstanceId, responseTargetStackItemId: null);
        if (!result.Accepted)
        {
            AddEvent("effect-cancelled", item.Controller,
                $"〈{source.Name}〉的“{segment.Text}”无法建立声明；仅跳过该段", source);
            return false;
        }

        var activation = State.PendingActivations.LastOrDefault(candidate =>
            candidate.Controller == item.Controller
            && candidate.SourceInstanceId == source.InstanceId
            && candidate.Ability == CompositeSegmentDeclarationAbility);
        if (activation is null)
        {
            AddEvent("effect-cancelled", item.Controller,
                $"〈{source.Name}〉的“{segment.Text}”声明未能保持；仅跳过该段", source);
            return false;
        }
        activation.CommittedCompletion = JsonSerializer.Serialize(context);
        if (!string.IsNullOrWhiteSpace(segment.DeclarationTiming))
            foreach (var prompt in State.PendingPrompts.Where(prompt =>
                         prompt.Data.GetValueOrDefault("activationId") == activation.ActivationId))
                prompt.Data["declarationTiming"] = segment.DeclarationTiming;
        return true;
    }

    private static bool TryReadCompositeSegmentDeclarationContext(L12PendingActivation activation,
        out CompositeSegmentDeclarationContext context)
    {
        context = null!;
        try
        {
            var decoded = JsonSerializer.Deserialize<CompositeSegmentDeclarationContext>(
                activation.CommittedCompletion ?? string.Empty);
            if (decoded is null || string.IsNullOrWhiteSpace(decoded.PlanId)
                || decoded.SegmentIndex < 0 || string.IsNullOrWhiteSpace(decoded.OriginTrigger)
                || decoded.Data is null) return false;
            context = decoded with
            {
                Data = new Dictionary<string, string>(decoded.Data, StringComparer.OrdinalIgnoreCase),
            };
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private L12CardInstance? CompositeSegmentDeclarationSource(L12PendingActivation activation,
        CompositeSegmentDeclarationContext? context = null)
    {
        if (context?.Data.GetValueOrDefault("repeatedEffectOnly") == "true")
            return CreateCard(activation.SourceCardId, activation.SourceInstanceId);
        if (context?.PlanId.StartsWith("trigger:", StringComparison.OrdinalIgnoreCase) == true)
            return FindAuthoritativeCard(activation.SourceInstanceId)
                ?? CreatePlayerCard(activation.SourceCardId, activation.SourceInstanceId, activation.Controller);
        // 主动效果已经合法发动并完成首段后，后续段不应因为来源不是一张位于
        // Resolving 区的手牌（主宰、场上军团与圣物均如此）而被误判中断。
        // 优先继续使用权威区域实例；若来源已经离区，则使用其印刷身份作为结算快照。
        if (context?.PlanId.StartsWith("active:", StringComparison.OrdinalIgnoreCase) == true)
            return FindAuthoritativeCard(activation.SourceInstanceId)
                ?? CreatePlayerCard(activation.SourceCardId, activation.SourceInstanceId, activation.Controller);
        return State.Players[activation.Controller].Resolving.FirstOrDefault(card =>
            card.InstanceId == activation.SourceInstanceId && card.CardId == activation.SourceCardId);
    }

    private void AbortCompositeSegmentDeclaration(L12PendingActivation activation, string reason,
        string resultStatus = "failed")
    {
        var hasContext = TryReadCompositeSegmentDeclarationContext(activation, out var context);
        var player = State.Players[activation.Controller];
        var source = CompositeSegmentDeclarationSource(activation, hasContext ? context : null)
            ?? CreatePlayerCard(activation.SourceCardId, activation.SourceInstanceId, activation.Controller);
        if (hasContext)
        {
            var segments = L12CompositeEffectPlans.Segments(context.PlanId);
            if (context.SegmentIndex >= 0 && context.SegmentIndex < segments.Count)
            {
                var carrier = new L12StackItem
                {
                    StackItemId = activation.ActivationId,
                    Controller = activation.Controller,
                    SourceInstanceId = activation.SourceInstanceId,
                    SourceCardId = activation.SourceCardId,
                    SourceName = source.Name,
                    SourceSnapshot = CaptureLastKnownSourceSnapshot(source),
                    Trigger = context.OriginTrigger,
                    Text = segments[context.SegmentIndex].Text,
                };
                foreach (var pair in context.Data) carrier.Data[pair.Key] = pair.Value;
                foreach (var step in activation.SelectionSteps)
                    if (!string.IsNullOrWhiteSpace(step.DeclarationKey))
                        carrier.Data.Remove($"declared:{step.DeclarationKey}");
                foreach (var pair in activation.DeclaredValues)
                    carrier.Data[$"declared:{pair.Key}"] = string.Join('|', pair.Value);
                carrier.Data["compositePlan"] = context.PlanId;
                carrier.Data["compositeOriginTrigger"] = context.OriginTrigger;
                QueueCompositeSettlementTerminal(carrier, source, context.SegmentIndex,
                    segments[context.SegmentIndex], resultStatus,
                    $"〈{source.Name}〉的后续效果段{reason}；此前完成的效果段与费用均不回退",
                    "本段无法继续处理；之前完成的效果和已支付费用仍然有效");
                return;
            }
        }
        var resolving = player.Resolving.FirstOrDefault(card =>
            card.InstanceId == activation.SourceInstanceId && card.CardId == activation.SourceCardId);
        if (resolving is not null
            && State.EffectStack.All(item => item.SourceInstanceId != resolving.InstanceId)
            && State.DeferredEffectStack.All(item => item.SourceInstanceId != resolving.InstanceId))
        {
            player.Resolving.Remove(resolving);
            ResetCardForPrivateZone(resolving);
            player.Graveyard.Add(resolving);
        }
        AddEvent("ability-rejected", activation.Controller,
            $"〈{source.Name}〉的后续效果段{reason}；此前完成的效果段与费用均不回退", source);
        ResumeAfterPostResolutionGeneratedInteraction();
    }

    private void CompleteCompositeSegmentDeclaration(L12PendingActivation activation)
    {
        if (!TryReadCompositeSegmentDeclarationContext(activation, out var context))
        {
            AbortCompositeSegmentDeclaration(activation, "缺少有效的结算上下文，已取消");
            return;
        }
        var segments = L12CompositeEffectPlans.Segments(context.PlanId);
        if (context.SegmentIndex >= segments.Count
            || !segments[context.SegmentIndex].DeclareAtSegmentStart)
        {
            AbortCompositeSegmentDeclaration(activation, "结算段身份已失效，已取消");
            return;
        }
        var segment = segments[context.SegmentIndex];
        var data = new Dictionary<string, string>(context.Data, StringComparer.OrdinalIgnoreCase);
        foreach (var step in activation.SelectionSteps)
            if (!string.IsNullOrWhiteSpace(step.DeclarationKey)) data.Remove($"declared:{step.DeclarationKey}");
        foreach (var pair in activation.DeclaredValues)
            data[$"declared:{pair.Key}"] = string.Join('|', pair.Value);
        var declared = data.Where(pair => pair.Key.StartsWith("declared:", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(pair => pair.Key["declared:".Length..], pair => pair.Value
                .Split('|', StringSplitOptions.RemoveEmptyEntries).ToList(), StringComparer.OrdinalIgnoreCase);
        if (!CompositeSegmentEnabled(segment, declared))
        {
            AbortCompositeSegmentDeclaration(activation, "由玩家选择不发动", "declined");
            return;
        }

        var source = CompositeSegmentDeclarationSource(activation, context with { Data = data });
        if (source is null)
        {
            AbortCompositeSegmentDeclaration(activation, "因来源已离开结算区而取消");
            return;
        }
        var validationItem = new L12StackItem
        {
            StackItemId = activation.ActivationId,
            Controller = activation.Controller,
            SourceInstanceId = activation.SourceInstanceId,
            SourceCardId = activation.SourceCardId,
            SourceName = source.Name,
            Trigger = context.OriginTrigger,
            Text = segment.Text,
        };
        foreach (var pair in data) validationItem.Data[pair.Key] = pair.Value;
        if (!ValidateCompositeSegmentTargets(activation.Controller, segment.Flow, validationItem))
        {
            AbortCompositeSegmentDeclaration(activation, "因目标已失效而取消");
            return;
        }
        var hpBeforePayment = State.Players[activation.Controller].Hp;
        if (data.GetValueOrDefault("repeatedEffectOnly") != "true"
            && !TryPayCompositeSegmentCost(activation.Controller, source, segment, validationItem))
        {
            CopyCompositePaidCostReceipts(validationItem, data);
            activation.CommittedCompletion = JsonSerializer.Serialize(context with { Data = data });
            AbortCompositeSegmentDeclaration(activation,
                State.Players[activation.Controller].Hp < hpBeforePayment
                    ? "支付主宰伤害费用后对局结束"
                    : "因费用对象已失效而取消，且未发生部分支付");
            return;
        }
        // The payment was committed on validationItem. PushEffect consumes data, so copy
        // only its public receipt fields across this declaration boundary.
        CopyCompositePaidCostReceipts(validationItem, data);

        data["compositePlan"] = context.PlanId;
        data["compositeSegment"] = context.SegmentIndex.ToString();
        data["atomicFlow"] = segment.Flow;
        data["atomicContinuation"] = "true";
        data.Remove("wisdomRewards");
        PushEffect(activation.Controller, source, context.OriginTrigger, segment.Text,
            CompositeSegmentTargets(segment, declared), data);
    }

    private bool QueueNextCompositeSegment(L12StackItem item, L12CardInstance? source)
    {
        var planId = item.Data.GetValueOrDefault("compositePlan");
        if (source is null && planId?.StartsWith("trigger:", StringComparison.OrdinalIgnoreCase) == true)
            source = item.SourceSnapshot ?? CreatePlayerCard(item.SourceCardId, item.SourceInstanceId, item.Controller);
        if (source is null && item.Data.GetValueOrDefault("skipCompositeSettlement") == "true")
            source = item.SourceSnapshot ?? CreatePlayerCard(item.SourceCardId, item.SourceInstanceId, item.Controller);
        if (source is null || string.IsNullOrWhiteSpace(planId)
            || !int.TryParse(item.Data.GetValueOrDefault("compositeSegment"), out var current)) return false;
        var singleResponseEffect = CompositeUsesSingleSettlementWindow(item, planId);
        // 整项能力只响应一次：首段被无效时，后续只是同一效果内部的结算子句，
        // 必须一并停止，不能再创建一个看似独立的新效果。
        if (singleResponseEffect && item.Negated) return false;
        if (singleResponseEffect && item.Data.Remove("compositeGeneratedChildStackId", out var childId))
        {
            var deferredIndex = State.DeferredEffectStack.FindIndex(candidate => candidate.StackItemId == childId);
            var stackedIndex = State.EffectStack.FindIndex(candidate => candidate.StackItemId == childId);
            if (deferredIndex >= 0 || stackedIndex >= 0)
            {
                // “免费打出”生成的卡牌效果必须完成自身响应及所有子段，才继续父能力的
                // “随后”子句。复用可恢复的状态检查屏障，放在该子效果之下；不能把父
                // 续段直接压回当前栈顶，让它抢在 Deferred 子效果之前结算。
                var barrier = new L12StackItem
                {
                    StackItemId = $"stack-{++State.StackSequence}", Controller = item.Controller,
                    SourceInstanceId = item.SourceInstanceId, SourceCardId = item.SourceCardId,
                    SourceName = item.SourceName, SourceSnapshot = CaptureLastKnownSourceSnapshot(source),
                    Trigger = "composite-continuation", Text = "继续处理已发动效果",
                };
                CopyCompositeContinuationData(item, barrier);
                barrier.Data["atomicFlow"] = "composite-state-check-barrier";
                barrier.Data["atomicContinuation"] = "true";
                barrier.Data["compositeStateCheckBarrier"] = "true";
                barrier.Data["unrespondable"] = "true";
                if (deferredIndex >= 0) State.DeferredEffectStack.Insert(deferredIndex, barrier);
                else State.EffectStack.Insert(stackedIndex, barrier);
                return true;
            }
        }
        if (singleResponseEffect && item.Trigger != "authority-event")
        {
            // 若本段产生“因效果转为活跃”的权威时点，必须先让这些时点全部完成响应，
            // 再继续同一效果的后续子句。延续载体选择延迟队列中最早创建的一项；队列
            // 按 LIFO 处理，因此它会在同批其余时点之后最后结算。毒药发作无效任一项
            // 时会同时标记同源兄弟，载体也随之被无效，后续子句便不会错误先行结算。
            var continuationCarrier = State.DeferredEffectStack.FirstOrDefault(candidate =>
                candidate.Trigger == "authority-event"
                && candidate.Data.GetValueOrDefault("eventType") == "effect-ready"
                && candidate.Data.GetValueOrDefault("originStackId") == item.StackItemId);
            if (continuationCarrier is not null)
            {
                CopyCompositeContinuationData(item, continuationCarrier);
                return true;
            }
        }
        var segments = L12CompositeEffectPlans.Segments(planId);
        for (var nextIndex = current + 1; nextIndex < segments.Count; nextIndex++)
        {
            var next = segments[nextIndex];
            // FAQ 34：再次发动只复制天灾调整。原战术不在结算区，不能另开声明、响应或跳过记录。
            if (next.Flow == "black-lotus-morale" && item.Data.GetValueOrDefault("repeatedEffectOnly") == "true")
                continue;
            // 已支付旧检查点已声明复活段，保持存档当时的结算约定。
            var legacyPalace = next.Flow == "palace-exchange-revive" && !item.Data.ContainsKey("compositePalaceReturn");
            // 未完成返还时没有登场声明，不能为不存在的分支生成第二条结算结果。
            if (next.Flow == "palace-exchange-revive" && !legacyPalace && CompositeSegmentAlreadyDeclaredAsDisabled(next, item))
                continue;
            if (next.RequiresPreviousSuccess && !legacyPalace
                && item.Data.GetValueOrDefault("effectResultStatus") is { Length: > 0 } priorStatus
                && !priorStatus.Equals("resolved", StringComparison.OrdinalIgnoreCase))
            {
                return QueueSkippedCompositeSettlementSegment(item, source, nextIndex, next,
                    $"〈{source.Name}〉的前一效果段未成功结算；不执行“{next.Text}”",
                    "前一段未能完成，因此跳过本段");
            }
            if (next.DeclareAtSegmentStart && !legacyPalace)
            {
                // 有些后续段的分支要在前段揭示/结算后才能确定。若前段已经明确写入
                // 不匹配分支（例如乾坤·阴未命中），不要再建立一个永远不应出现的
                // 目标声明；尚未声明分支的计划仍可进入本段自己的模式选择。
                if (CompositeSegmentAlreadyDeclaredAsDisabled(next, item)) continue;
                // 兵力变化可先产生状态检查与阵亡触发。用一个无响应的延迟载体把声明
                // 排在整批触发之后，保证目标集合来自所有必要状态动作完成后的场面。
                if (next.WaitForStateCheckTriggers
                    && item.Data.GetValueOrDefault("compositeStateCheckBarrier") != "true"
                    && (State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0))
                {
                    var barrier = new L12StackItem
                    {
                        StackItemId = $"stack-{++State.StackSequence}",
                        Controller = item.Controller,
                        SourceInstanceId = item.SourceInstanceId,
                        SourceCardId = item.SourceCardId,
                        SourceName = item.SourceName,
                        SourceSnapshot = CaptureLastKnownSourceSnapshot(source),
                        Trigger = "composite-continuation",
                        Text = "状态检查与同时点触发完成后继续后续效果段",
                    };
                    CopyCompositeContinuationData(item, barrier);
                    barrier.Data["atomicFlow"] = "composite-state-check-barrier";
                    barrier.Data["atomicContinuation"] = "true";
                    barrier.Data["compositeStateCheckBarrier"] = "true";
                    barrier.Data["unrespondable"] = "true";
                    State.DeferredEffectStack.Add(barrier);
                    return true;
                }
                // 第一段可能产生需先处理的权威事件。把延后声明挂在本批最早建立、
                // 因 LIFO 而最后结算的载体上，避免同时出现权威响应与声明 Prompt。
                var declarationCarrier = State.DeferredEffectStack.FirstOrDefault(candidate =>
                    candidate.Trigger == "authority-event"
                    && candidate.Data.GetValueOrDefault("originStackId") == item.StackItemId);
                if (declarationCarrier is not null)
                {
                    CopyCompositeContinuationData(item, declarationCarrier);
                    return true;
                }
                if (BeginCompositeSegmentDeclaration(item, source, planId, nextIndex, next)) return true;
                continue;
            }
            if (!CompositeSegmentEnabled(next, item)) continue;
            if (next.DeclinedMode is { } declinedMode
                && CompositeDeclared(item, next.DeclinedDeclarationKey ?? "mode")
                    .Contains(declinedMode, StringComparer.OrdinalIgnoreCase))
            {
                return QueueDeclinedCompositeSettlementSegment(item, source, nextIndex, next,
                    $"〈{source.Name}〉已明确选择不发动“{next.Text}”",
                    "玩家选择不发动本段");
            }
            if (!ValidateCompositeSegmentTargets(item.Controller, next.Flow, item))
            {
                return QueueFailedCompositeSettlementSegment(item, source, nextIndex, next,
                    $"〈{source.Name}〉的“{next.Text}”已声明对象在前段及响应逆结算后不再符合条件；此前效果不回退",
                    "已选择的对象在处理本段时不再符合条件；之前完成的效果仍然有效");
            }
            if (item.Data.GetValueOrDefault("repeatedEffectOnly") != "true"
                && !next.PreStackCost && !TryPayCompositeSegmentCost(item.Controller, source, next, item))
            {
                return QueueFailedCompositeSettlementSegment(item, source, nextIndex, next,
                    $"〈{source.Name}〉的“{next.Text}”已声明费用对象在结算前失效；未发生部分支付，此前效果不回退",
                    "本段所选费用对象不再可用；本段未支付费用，之前完成的效果仍然有效");
            }
            var data = new Dictionary<string, string>(item.Data, StringComparer.OrdinalIgnoreCase)
            {
                ["compositeSegment"] = nextIndex.ToString(),
                ["atomicFlow"] = next.Flow,
                ["atomicContinuation"] = "true",
            };
            // 结算结果与场景身份属于单个效果段，绝不能沿用上一段。否则下一段虽然
            // 实际完成了结算，却会因 effectResultPublished=true 静默丢失结果日志，
            // 并把首段动效文本误当作后续段的展示来源。
            data.Remove("effectResultPublished");
            data.Remove("effectResultStatus");
            data.Remove("presentationSceneId");
            data.Remove("presentationFlow");
            data.Remove("skipCompositeSettlement");
            data.Remove("effectFailureReason");
            data.Remove("effectPlayerReason");
            data.Remove(EffectProcessedPublicTargetIdDataKey);
            data.Remove(EffectProcessedPublicTargetNameDataKey);
            data.Remove("unrespondable");
            data.Remove("sameStackContinuation");
            // 首段已经完成双方响应；后续子句只继续结算，不再重复询问或允许
            // 对同一项能力中的单个句子另行无效。
            if (singleResponseEffect)
            {
                data["unrespondable"] = "true";
                data["sameStackContinuation"] = "true";
            }
            // The Wisdom Codex reward belongs to the exact stack item whose cost was paid.
            // A semantic follow-up is a new effect and must not inherit that one-shot marker.
            data.Remove("wisdomRewards");
            var continuationTrigger = item.Data.GetValueOrDefault("compositeOriginTrigger") ?? item.Trigger;
            PushEffect(item.Controller, source, continuationTrigger, next.Text,
                CompositeSegmentTargets(next, item.Data.Where(pair => pair.Key.StartsWith("declared:", StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(pair => pair.Key["declared:".Length..], pair => pair.Value
                        .Split('|', StringSplitOptions.RemoveEmptyEntries).ToList(), StringComparer.OrdinalIgnoreCase)), data);
            return true;
        }
        return false;
    }

    private void CloseRemainingCompositeSegmentsAtGameOver(L12StackItem item, L12CardInstance? source)
    {
        if (State.Phase != L12Phase.GameOver || source is null) return;
        var planId = item.Data.GetValueOrDefault("compositePlan");
        if (string.IsNullOrWhiteSpace(planId)
            || !int.TryParse(item.Data.GetValueOrDefault("compositeSegment"), out var current)) return;
        var segments = L12CompositeEffectPlans.Segments(planId);
        if (current < 0 || current >= segments.Count
            || item.Negated && CompositeUsesSingleSettlementWindow(item, planId)) return;
        for (var index = current + 1; index < segments.Count; index++)
        {
            var segment = segments[index];
            // A disabled/undecided optional branch has no established segment
            // to close. Never choose a branch, targets or costs after victory.
            if (segment.RequiredMode is not null && !CompositeSegmentEnabled(segment, item)) continue;
            QueueSkippedCompositeSettlementSegment(item, source, index, segment,
                "对局已经结束，不执行本段", "对局已经结束，本段未执行");
        }
    }

    private bool QueueFailedCompositeSettlementSegment(L12StackItem item, L12CardInstance source,
        int segmentIndex, L12CompositeEffectSegmentSpec segment, string reason, string playerReason)
        => QueueCompositeSettlementTerminal(item, source, segmentIndex, segment, "failed", reason, playerReason);

    private bool QueueSkippedCompositeSettlementSegment(L12StackItem item, L12CardInstance source,
        int segmentIndex, L12CompositeEffectSegmentSpec segment, string reason, string playerReason)
        => QueueCompositeSettlementTerminal(item, source, segmentIndex, segment, "skipped", reason, playerReason);

    private bool QueueDeclinedCompositeSettlementSegment(L12StackItem item, L12CardInstance source,
        int segmentIndex, L12CompositeEffectSegmentSpec segment, string reason, string playerReason)
        => QueueCompositeSettlementTerminal(item, source, segmentIndex, segment, "declined", reason, playerReason);

    private bool QueueCompositeSettlementTerminal(L12StackItem item, L12CardInstance source,
        int segmentIndex, L12CompositeEffectSegmentSpec segment, string resultStatus, string reason, string playerReason)
    {
        var data = new Dictionary<string, string>(item.Data, StringComparer.OrdinalIgnoreCase)
        {
            ["compositeSegment"] = segmentIndex.ToString(),
            ["atomicFlow"] = segment.Flow,
            ["atomicContinuation"] = "true",
            ["skipCompositeSettlement"] = "true",
            ["effectResultStatus"] = resultStatus,
            ["effectFailureReason"] = reason,
            ["effectPlayerReason"] = playerReason,
            ["unrespondable"] = "true",
            ["preserveSourceSnapshot"] = "true",
        };
        data.Remove("effectResultPublished");
        data.Remove("presentationSceneId");
        data.Remove("presentationFlow");
        data.Remove(EffectProcessedPublicTargetIdDataKey);
        data.Remove(EffectProcessedPublicTargetNameDataKey);
        data.Remove("wisdomRewards");
        if (CompositeUsesSingleSettlementWindow(item))
            data["sameStackContinuation"] = "true";
        var trigger = item.Data.GetValueOrDefault("compositeOriginTrigger") ?? item.Trigger;
        if (State.Phase == L12Phase.GameOver)
        {
            // Reuse the terminal result protocol without queueing or executing
            // any gameplay. This isolated carrier is never added to state.
            var terminal = new L12StackItem
            {
                StackItemId = $"{item.StackItemId}:terminal:{segmentIndex}",
                Controller = item.Controller, SourceInstanceId = item.SourceInstanceId,
                SourceCardId = item.SourceCardId, SourceName = source.Name,
                SourceSnapshot = CaptureLastKnownSourceSnapshot(source), Trigger = trigger, Text = segment.Text,
            };
            foreach (var pair in data) terminal.Data[pair.Key] = pair.Value;
            AddEffectResultEvent(terminal, TrackStackCompletion(terminal));
            return false;
        }
        PushEffect(item.Controller, source, trigger, segment.Text,
            CompositeSegmentTargets(segment, item.Data.Where(pair => pair.Key.StartsWith("declared:", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(pair => pair.Key["declared:".Length..], pair => pair.Value
                    .Split('|', StringSplitOptions.RemoveEmptyEntries).ToList(), StringComparer.OrdinalIgnoreCase)), data);
        return true;
    }

    private bool ValidateCompositeSegmentTargets(int controller, string flow, L12StackItem item)
        => flow switch
        {
            "draw-discard-discard" => CompositeDeclared(item, "discardTarget").SingleOrDefault() is { } discard
                && State.Players[controller].Hand.Any(card => card.InstanceId == discard),
            "nyx-secondary" => DeclaredEnemyTarget(controller,
                CompositeDeclared(item, "secondaryTarget").SingleOrDefault()) is not null,
            "round-table-buff" => FindOnField(State.Players[controller],
                    CompositeDeclared(item, "buffTarget").SingleOrDefault(), out _, out _) is { } target
                && IsFieldLegion(target) && !target.Hidden && target.HasTrait("圆桌骑士"),
            "march-kill-effect" or "march-kill-segment" => DeclaredEnemyTarget(controller,
                CompositeDeclared(item, "killTarget").SingleOrDefault(), target => target.Troops <= 6000) is not null,
            "yomi-kill3" => CompositeDeclared(item, "kill3Target").SingleOrDefault() is { } kill3
                && (kill3 == "mode:none" || DeclaredEnemyTarget(controller, kill3, card => L12StructuredCardRules.CurrentCostAtMost(card, 3)) is not null),
            "yomi-kill1" => CompositeDeclared(item, "kill1Target").SingleOrDefault() is { } kill1
                && (kill1 == "mode:none" || DeclaredEnemyTarget(controller, kill1, card => L12StructuredCardRules.CurrentCostAtMost(card, 1)) is not null),
            "honda-kill" => DeclaredEnemyTarget(controller,
                CompositeDeclared(item, "killTarget").SingleOrDefault(), card => L12StructuredCardRules.CurrentCostEquals(card, 0)) is not null,
            "amaterasu-kill" => CompositeDeclared(item, "killTarget").SingleOrDefault() is { } amaterasuKill
                && (amaterasuKill == "mode:none" || DeclaredEnemyTarget(controller, amaterasuKill,
                    card => L12StructuredCardRules.CurrentCostEquals(card, 0)) is not null),
            "wisdom-recover" => CompositeDeclared(item, "recoverTarget").SingleOrDefault() is { } wisdom
                && State.Players[controller].Graveyard.Any(card => card.InstanceId == wisdom
                    && IsWisdomCodexRecoveryCandidate(card)),
            "blood-eagle-recover" => CompositeDeclared(item, "graveOrder") is [var handCard, var bottomCard]
                && !handCard.Equals(bottomCard, StringComparison.OrdinalIgnoreCase)
                && new[] { handCard, bottomCard }.Any(id => State.Players[controller].Graveyard.Any(card =>
                    card.InstanceId == id && card.InstanceId != item.SourceInstanceId
                    && CanEnterHandOrLibrary(card)
                    && L12StructuredCardRules.HasFaction(State.Players[controller], card, "asgard"))),
            "oiran-ready-morale" => CompositeDeclared(item, "moraleTarget").SingleOrDefault() is { } moraleTarget
                && State.Players[controller].Morale.Any(card => card.InstanceId == moraleTarget && card.Tapped),
            "oiran-enemy-debuff" => DeclaredEnemyTarget(controller,
                CompositeDeclared(item, "enemyTarget").SingleOrDefault()) is not null,
            "oiran-own-buff" => FindOnField(State.Players[controller],
                    CompositeDeclared(item, "ownTarget").SingleOrDefault(), out _, out _) is { } oiranOwn
                && IsFieldLegion(oiranOwn),
            "valhalla-kill-low" => CompositeDeclared(item, "lowTarget").SingleOrDefault() is { } valhallaLow
                && (valhallaLow == "mode:none" || DeclaredEnemyTarget(controller, valhallaLow,
                    card => card.Troops <= 1000) is not null),
            "valhalla-kill-broad" => CompositeDeclared(item, "broadTarget").SingleOrDefault() is { } valhallaBroad
                && (valhallaBroad == "mode:none" || DeclaredEnemyTarget(controller, valhallaBroad,
                    card => card.Troops <= 5000) is not null),
            "hijikata-kill-broad" => CompositeDeclared(item, "broadTarget").SingleOrDefault() is { } hijikataBroad
                && (hijikataBroad == "mode:none" || DeclaredEnemyTarget(controller, hijikataBroad,
                    card => L12StructuredCardRules.CurrentCostAtMost(card, 2)) is not null),
            "hijikata-kill-low" => CompositeDeclared(item, "lowTarget").SingleOrDefault() is { } hijikataLow
                && (hijikataLow == "mode:none" || DeclaredEnemyTarget(controller, hijikataLow,
                    card => L12StructuredCardRules.CurrentCostAtMost(card, 1)) is not null),
            "cosmos-yin-buff" => CompositeDeclared(item, "buffTarget").SingleOrDefault() is { } cosmosTarget
                && FindOnField(State.Players[controller], cosmosTarget, out _, out _) is { } cosmosLegion
                && IsFieldLegion(cosmosLegion),
            "palace-exchange-revive" => CompositeDeclared(item, "entryCard").SingleOrDefault() is { } palaceCard
                && State.Players[controller].Graveyard.Any(card => card.InstanceId == palaceCard
                    && card.CardType == "legion" && L12StructuredCardRules.HasFaction(State.Players[controller], card, "tianting")
                    && L12StructuredCardRules.CurrentCostAtMost(card, PalaceReturnedMorale(item))
                    && IsDeclaredEntrySlotLegal(State.Players[controller], card,
                        CompositeDeclared(item, "entryBattlefield").SingleOrDefault(),
                        CompositeDeclared(item, "entrySlot").SingleOrDefault())),
            _ => true,
        };

    private bool TryResolveDrawDiscardSegment(L12StackItem item, L12CardInstance card)
    {
        var flow = AtomicFlowKey(item, card);
        if (flow is "draw-discard-draw-1" or "draw-discard-draw-2")
        {
            var drawCount = flow.EndsWith("-2", StringComparison.Ordinal) ? 2 : 1;
            if (!Draw(State.Players[item.Controller], drawCount))
            {
                AddEvent("effect-failed", item.Controller,
                    $"〈{item.SourceName}〉抽取{drawCount}张牌时牌库数量不足", card);
                SetWinner(OpposingLeader(item.Controller), $"{item.SourceName}效果抽牌时牌库为空");
            }
            FinishStackItem(item);
            return true;
        }
        if (flow != "draw-discard-discard") return false;

        var player = State.Players[item.Controller];
        var discardId = CompositeDeclared(item, "discardTarget").SingleOrDefault();
        var target = player.Hand.FirstOrDefault(candidate => candidate.InstanceId == discardId);
        if (target is null)
            RecordTargetSettlementFailure(item, discardId, "已选择的手牌不再位于手牌中");
        else
            MoveHandToGrave(player, target.InstanceId, causedByEffect: true, card);
        FinishStackItem(item);
        return true;
    }

    private bool TryPayCompositeSegmentCost(int controller, L12CardInstance source,
        L12CompositeEffectSegmentSpec segment, L12StackItem item)
    {
        if (segment.Cost == 0 || segment.CostKey is null || segment.CostKind is null) return true;
        var declared = item.Data.Where(pair => pair.Key.StartsWith("declared:", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(pair => pair.Key["declared:".Length..], pair => pair.Value
                .Split('|', StringSplitOptions.RemoveEmptyEntries).ToList(), StringComparer.OrdinalIgnoreCase);
        var hpBefore = State.Players[controller].Hp;
        var canContinue = TryPayCompositeDeclaredCost(controller, source, segment, declared);
        var actualDamage = Math.Max(0, hpBefore - State.Players[controller].Hp);
        if (segment.CostKind == "conditional-master-damage" && actualDamage > 0)
            RecordCompositeSegmentPaidCost(item, segment.Flow,
                $"对我方主宰造成{actualDamage}点伤害");
        if (!canContinue) return false;
        var publicSummary = segment.CostKind switch
        {
            "god-power-flip" => $"消耗并翻转{segment.Cost}神力",
            "morale-return" => $"返还{segment.Cost}士气",
            "ordinary-payment" => $"消耗{segment.Cost}士气",
            "discard-hand" => $"弃置{segment.Cost}张手牌",
            "grave-bottom" => $"将墓地卡牌按效果合计{segment.Cost}张置于牌库底部",
            _ => null,
        };
        if (publicSummary is not null)
            RecordCompositeSegmentPaidCost(item, segment.Flow, publicSummary);
        return true;
    }

    private static void CopyCompositePaidCostReceipts(L12StackItem item, Dictionary<string, string> destination)
    {
        foreach (var pair in item.Data.Where(pair =>
                     pair.Key == PaidCostSummaryDataKey
                     || pair.Key.StartsWith(CompositePaidCostReceiptPrefix, StringComparison.Ordinal)))
            destination[pair.Key] = pair.Value;
    }

    private bool TryPayCompositeDeclaredCost(int controller, L12CardInstance source,
        L12CompositeEffectSegmentSpec segment, IReadOnlyDictionary<string, List<string>> declared)
    {
        if (segment.Cost == 0 || segment.CostKey is null || segment.CostKind is null) return true;
        var player = State.Players[controller];
        var ids = declared.GetValueOrDefault(segment.CostKey, []).ToArray();
        switch (segment.CostKind)
        {
            case "god-power-flip":
            {
                var resources = player.Morale.Where(card => ids.Contains(card.InstanceId, StringComparer.OrdinalIgnoreCase)
                    && card.IsGodPower && !card.Tapped).ToArray();
                if (resources.Length != segment.Cost || resources.Select(card => card.InstanceId)
                        .Distinct(StringComparer.OrdinalIgnoreCase).Count() != segment.Cost) return false;
                foreach (var resource in resources) { resource.Tapped = true; resource.IsGodPower = false; }
                AddEvent("cost", controller, $"〈{source.Name}〉消耗并翻转{segment.Cost}神力", source);
                return true;
            }
            case "morale-return":
                return ids.Length == segment.Cost && ReturnSelectedMoraleById(player, ids, segment.Cost);
            case "ordinary-payment":
            {
                // 临时士气以数量存在。基础费用可能已经消费了未预留的临时士气，
                // 因此在真正支付复合段费用时，把声明中的临时令牌重新映射到当前令牌。
                var temporaryCount = SelectedTemporaryMoraleCount(ids);
                if (temporaryCount > player.TemporaryMorale) return false;
                var selected = TemporaryMoralePaymentChoices(player).Take(temporaryCount)
                    .Concat(ids.Where(id => !TryParseTemporaryMoralePaymentChoice(id, out _))).ToArray();
                return TryConsumeSelectedResources(player, segment.Cost, selected);
            }
            case "return-field-legion":
            {
                if (ids is not [var id] || DeclaredOwnLegionTarget(controller, id) is not { } cost
                    || !MoveFieldCardToZone(player, cost, "hand", $"作为〈{source.Name}〉的发动费用回手")) return false;
                AddEvent("cost", controller, $"〈{source.Name}〉将1张我方军团返回所有者手牌作为发动费用", source, cost);
                return true;
            }
            case "discard-hand":
            {
                var costs = player.Hand.Where(card => ids.Contains(card.InstanceId, StringComparer.OrdinalIgnoreCase)
                    && card.InstanceId != source.InstanceId).ToArray();
                if (costs.Length != segment.Cost || costs.Select(card => card.InstanceId)
                        .Distinct(StringComparer.OrdinalIgnoreCase).Count() != segment.Cost) return false;
                // 费用在入栈前支付，此时还没有可供 MoveHandToGrave 反查的结算堆叠。
                // 必须显式携带来源，才能让“本回合因主宰弃置过手牌”这类条件读取到
                // 阿尔忒弥斯等经公共复合费用协议支付的真实主宰弃牌。
                foreach (var cost in costs)
                    MoveHandToGrave(player, cost.InstanceId, causedByEffect: false, source);
                AddEvent("cost", controller, $"〈{source.Name}〉弃置{segment.Cost}张手牌作为发动费用",
                    [source, .. costs]);
                return true;
            }
            case "conditional-master-damage":
                if (player.Hp > 5) return PayMasterDamageCostAndCanContinue(controller, segment.Cost, $"〈{source.Name}〉的发动费用");
                else AddEvent("cost", controller, $"〈{source.Name}〉的主宰伤害费用因血量不高于5而不减少血量", source);
                return State.Phase != L12Phase.GameOver;
            case "grave-bottom":
            {
                var costs = ids.Select(id => player.Graveyard.FirstOrDefault(card => card.InstanceId == id
                    && CanEnterHandOrLibrary(card))).ToArray();
                var representation = declared.GetValueOrDefault($"{segment.CostKey}Copies", []).SingleOrDefault();
                if (costs.Length == 0 || costs.Any(card => card is null)
                    || ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Length
                    || !L12StructuredCardRules.IsExactGraveCardRepresentation(player,
                        costs.Cast<L12CardInstance>().ToArray(), representation, segment.Cost)) return false;
                MoveGraveToLibraryBottom(player, costs.Cast<L12CardInstance>());
                var physicalText = costs.Length == segment.Cost
                    ? $"{segment.Cost}张卡牌"
                    : $"{costs.Length}张实体卡牌（按效果合计视为{segment.Cost}张）";
                AddEvent("cost", controller, $"〈{source.Name}〉将墓地{physicalText}依声明顺序置于牌库底部", source);
                return true;
            }
            default:
                return false;
        }
    }
}
