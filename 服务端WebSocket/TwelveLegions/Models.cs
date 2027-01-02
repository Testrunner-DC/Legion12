using System.Text.Json.Serialization;

namespace TwelveLegions.Server;

[JsonConverter(typeof(JsonStringEnumConverter<L12Phase>))]
public enum L12Phase
{
    Initiative,
    DisasterPreparation,
    Mulligan,
    Disaster,
    Reset,
    Draw,
    Morale,
    Main,
    End,
    Defense,
    GameOver,
}

public enum L12FieldLeaveKind
{
    Defeat,
    Discard,
    PutIntoGraveyard,
}

[JsonConverter(typeof(JsonStringEnumConverter<L12CombatStage>))]
public enum L12CombatStage
{
    AttackerAttackTiming,
    DefenderAttackTiming,
    DefenseChoice,
    CombatDamage,
    KillTriggers,
    DefenderKillTriggers,
    AttackerDeathTriggers,
    DefenderDeathTriggers,
    FinalizeDeaths,
    AttackerAfterAttack,
    DefenderAfterAttack,
    Complete,
}

public sealed class L12CardDefinition
{
    public required string Id { get; init; }
    public required string Number { get; init; }
    public required string NameZh { get; init; }
    public string? ImageUrl { get; init; }
    public required string CardType { get; init; }
    /// <summary>战术的独立反击身份；主动战术为 tactic 且本值为 false。</summary>
    public bool IsCounterTactic { get; init; }
    /// <summary>该反击战术是否直接无效或改变它所响应的效果；用于受保护效果的统一候选判断。</summary>
    public bool AffectsRespondedEffect { get; init; }
    /// <summary>该卡是否具有“抵挡本次进攻”响应分支；必中攻击不得选择该分支。</summary>
    public bool BlocksAttack { get; init; }
    public required string Product { get; init; }
    public required string Faction { get; init; }
    public int? Cost { get; init; }
    public int? Hp { get; init; }
    public int? Troops { get; init; }
    public int? DisasterLevel { get; init; }
    public int? TrialValue { get; init; }
    public int DeckLimit { get; init; } = 3;
    public List<string> Traits { get; init; } = [];
    public string? Profession { get; init; }
    public string? Effect { get; init; }
    /// <summary>
    /// 由产品数据库人工拆分的能力边界。它只决定后台原子清单的能力分组，
    /// 实战仍必须由验证过的原子程序或公共复合流程接管。
    /// </summary>
    public string? AtomicReference { get; init; }
}

public sealed class L12PresetDeckDefinition
{
    // Optional explicit publication provenance; the platform verifies ownership and immutable content at lock-in.
    public string? PublicationId { get; init; }
    public int? PublicationVersion { get; init; }
    public List<string>? RepresentativeCardIds { get; init; }
    public required string Name { get; init; }
    public required string MasterId { get; init; }
    public required List<string> CardIds { get; init; }
    public required List<string> MoraleIds { get; init; }
    public List<string> SpecialIds { get; init; } = [];
    /// <summary>私人编辑器备选区；不参与构筑合法性、公开版本或对局牌表。</summary>
    public List<string> BenchIds { get; init; } = [];
    /// <summary>玩家选择的异画：规则卡牌编号 -> 已拥有的异画编号。服务端会再次校验权益。</summary>
    public Dictionary<string, string> AlternateArtSelections { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>主牌库每个同编号副本的卡图：规则卡牌编号 -> 按该卡在牌库中的出现次序登记异画编号；空值表示原画。</summary>
    public Dictionary<string, List<string>> AlternateArtCopies { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class L12CustomDeckSubmission
{
    public string? PublicationId { get; init; }
    public int? PublicationVersion { get; init; }
    public List<string>? RepresentativeCardIds { get; init; }
    public string Name { get; init; } = string.Empty;
    public string MasterId { get; init; } = string.Empty;
    public List<string> CardIds { get; init; } = [];
    public List<string> MoraleIds { get; init; } = [];
    public List<string> SpecialIds { get; init; } = [];
    public List<string> BenchIds { get; init; } = [];
    public Dictionary<string, string> AlternateArtSelections { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, List<string>> AlternateArtCopies { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class L12RoomOptions
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? VariantId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? SeatRevision { get; init; }
    // Empty values are intentional: the room manager authoritatively normalizes legacy/partial payloads
    // into a friendly-room scope. Clients may opt into the current season disaster snapshot, but cannot
    // turn a friendly room into ranked play or inject arbitrary season-pool contents.
    public string MatchModeId { get; init; } = string.Empty;
    public string Spectating { get; init; } = string.Empty;
    public string HandVisibility { get; init; } = string.Empty;
    public string DisasterMode { get; init; } = string.Empty;
    public bool UseCardRestrictions { get; init; }
}

public sealed record L12PromotionCost(int Printed, int Paid, string? Source)
{
    public string Description() => Source is null
        ? $"神力原价{Printed}，实付{Paid}"
        : $"神力原价{Printed}，{Source}减{Printed - Paid}，实付{Paid}";

    public string Receipt() => Source is null ? $"神力实付{Paid}" : $"神力{Printed}→{Paid} {Source}";
}

public sealed class L12CardInstance
{
    public required string InstanceId { get; init; }
    public required string CardId { get; init; }
    public required string Name { get; init; }
    public required string CardType { get; init; }
    public bool IsCounterTactic { get; init; }
    public required string Faction { get; init; }
    public string? ImageUrl { get; set; }
    public int Cost { get; init; }
    /// <summary>卡面是否实际印刷费用；与支付计算使用的数值0分开保存。</summary>
    public bool HasPrintedCost { get; init; } = true;
    public int CostModifier { get; set; }
    /// <summary>由当前公开场面持续产生的费用修正，与限时/一次性 CostModifier 分层计算。</summary>
    public int ContinuousCostModifier { get; set; }
    /// <summary>当前场面下从手牌打出此牌实际需要支付的费用，仅用于快照显示。</summary>
    public int? PlayCost { get; set; }
    /// <summary>
    /// 计入玩家尚未决定的可选费用减免后，本次打出能够达到的最低费用。
    /// PlayCost 只显示已经生效的费用，客户端仅用本字段判断是否可开始打出流程。
    /// </summary>
    public int? MinimumPlayCost { get; set; }
    /// <summary>只在可执行晋升的手牌投影上赋值，不写入实体、事件卡或检查点。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PromotionCost? PromotionCost { get; set; }
    /// <summary>当前公开场面下禁止从手牌打出此牌的权威原因；为空表示未被静态规则禁止。</summary>
    public string? PlayBlockedReason { get; set; }
    /// <summary>当前快照中该公开场上卡可作为哪一类支付资源；为空表示当前不可支付。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SpendableResourceType { get; set; }
    public string? EffectText { get; init; }
    public int BaseTroops { get; init; }
    public int Troops { get; set; }
    public int ContinuousTroopsModifier { get; set; }
    /// <summary>当前条件声明的持续正兵力层总量；伤害只消耗其未消耗部分。</summary>
    public int ContinuousTroopsBonusGranted { get; set; }
    /// <summary>当前持续正兵力层已经吸收的伤害；条件失效时不得再次扣除此部分。</summary>
    public int ContinuousTroopsBonusConsumed { get; set; }
    /// <summary>持续负兵力修正单独保存，避免与可消耗的正兵力层混算。</summary>
    public int ContinuousTroopsPenalty { get; set; }
    /// <summary>按实际持续效果来源保存正兵力层；不同来源失效时只移除自己的未消耗部分。</summary>
    public Dictionary<string, L12TroopsBonusLayer> ContinuousTroopsBonusLayers { get; set; } = new(StringComparer.Ordinal);
    /// <summary>本实例可恢复的兵力层身份序列；旧局不分配身份。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long TroopsLayerSequence { get; set; }
    /// <summary>当前兵力被临时设定前仍有效的常驻设定，随检查点恢复。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PersistentTroopsBeforeOverride { get; set; }
    public int? SetTroopsValue { get; set; }
    public int SetTroopsUntilTurn { get; set; } = -1;
    public int DisasterLevel { get; init; }
    public int TrialValue { get; init; }
    public List<string> Traits { get; set; } = [];
    public string? Profession { get; init; }
    /// <summary>随位置或持续效果变化后的当前职介；离场时恢复印刷职介。</summary>
    public string? EffectiveProfession { get; set; }
    /// <summary>离场前最后一次公开场面中的派生职介，供离场触发读取。</summary>
    public string? LastKnownEffectiveProfession { get; set; }
    /// <summary>离场前是否满足远程进攻配置，避免重置后按印刷文本误判位置条件。</summary>
    public bool LastKnownWasRanged { get; set; }
    /// <summary>离场前叠放卡实例快照；离场触发不得依赖已清空的 AttachedCards。</summary>
    public List<string> LastKnownAttachedCardIds { get; set; } = [];
    public int? OwnerIndex { get; set; }
    public bool HasCharge { get; set; }
    public bool HasStrongAttack { get; set; }
    public bool HasSureHit { get; set; }
    public bool HasShock { get; set; }
    public int AttackNoLossUntilTurn { get; set; } = -1;
    public int NextAttackNoLossUses { get; set; }
    public int ReadyAfterNextKillUntilTurn { get; set; } = -1;
    public string? ReadyAfterNextKillSourceName { get; set; }
    public int SureHitAgainstLegionsUntilTurn { get; set; } = -1;
    public int CannotReadyByEffectUntilTurn { get; set; } = -1;
    public int DiscardAtEndOfTurnUntilTurn { get; set; } = -1;
    public bool Hidden { get; set; }
    /// <summary>仅用于按观察者投影的快照；权威状态中的盖伏卡保持 false。</summary>
    public bool IdentityKnown { get; set; }
    public bool Tapped { get; set; }
    public int SummonRound { get; set; }
    public int LastMovedTurn { get; set; } = -1;
    public int LastCavalryMoveTurn { get; set; } = -1;
    /// <summary>月读：本回合该军团由后排位移至前排的累计次数。</summary>
    public int TsukuyomiFrontMoveBonusCount { get; set; }
    public int TsukuyomiFrontMoveBonusTurn { get; set; } = -1;
    /// <summary>高文已结算的本回合后续进攻主宰伤害增量。</summary>
    public int GawainMasterDamageBonus { get; set; }
    public int GawainMasterDamageBonusUntilTurn { get; set; } = -1;
    /// <summary>本回合震击对相邻军团造成的额外兵力伤害。</summary>
    public int ShockDamageBonus { get; set; }
    public int ShockDamageBonusUntilTurn { get; set; } = -1;
    /// <summary>只在此军团作为进攻方时计入的临时兵力，战场常态兵力不受影响。</summary>
    public int AttackOnlyTroopsBonus { get; set; }
    public int AttackOnlyTroopsBonusUntilTurn { get; set; } = -1;
    /// <summary>本回合该军团进攻主宰时追加的伤害。</summary>
    public int MasterAttackDamageBonus { get; set; }
    public int MasterAttackDamageBonusUntilTurn { get; set; } = -1;
    /// <summary>只阻止所属玩家的下一个实际重置阶段；不阻止效果使其转为活跃。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CannotUntapAtNextReset { get; set; }
    public int CannotUntapUntilRound { get; set; }
    public int CannotRespondUntilRound { get; set; }
    public int SetRound { get; set; }
    public int AttacksThisTurn { get; set; }
    public int TrialProgress { get; set; }
    public bool TrialCompleted { get; set; }
    public bool CannotAttack { get; set; }
    public bool CannotSupport { get; set; }
    /// <summary>孙悟空等主宰临时作为军团登场时的权威标记。</summary>
    public bool IsMasterLegion { get; set; }
    /// <summary>当前公开场面中实际生效的关键词；由快照层按位置与限时状态计算。</summary>
    public List<string> ActiveKeywords { get; set; } = [];
    /// <summary>当前公开场面中实际生效的短期状态图标；由快照层权威派生。</summary>
    public List<string> StatusIcons { get; set; } = [];
    public List<L12StatusEffectView> StatusEffects { get; set; } = [];
    public int CanAttackBackAndMasterUntilTurn { get; set; } = -1;
    // Omit the unused new permission so old checkpoints retain their serialized shape.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? CanAttackBackUntilTurn { get; set; }
    public int CanAttackMasterOnSummonUntilTurn { get; set; } = -1;
    public int CanAttackLegionsOnSummonUntilTurn { get; set; } = -1;
    /// <summary>由限时效果赋予的挑畔持续到哪个回合结束；前排判定仍由进攻规则实时计算。</summary>
    public int TauntUntilTurn { get; set; } = -1;
    public bool TauntRequiresFrontRow { get; set; }
    /// <summary>若不小于0，则挑衅在该玩家的下个回合开始时精确失效；用于兼容额外回合。</summary>
    public int TauntExpiresAtPlayerTurnStart { get; set; } = -1;
    /// <summary>临时挑衅在该玩家下一次完成回合时失效；授予当回合结束不失效。</summary>
    public int TauntExpiresAtPlayerTurnEnd { get; set; } = -1;
    public int TauntGrantedTurnSerial { get; set; } = -1;
    public int ImmortalUses { get; set; }
    public int ImmortalUntilTurn { get; set; } = -1;
    public bool ImmortalRequiresFrontRow { get; set; }
    /// <summary>只能在前排生效的免死另获本回合不限排的授权，两者共用一次。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ImmortalAnyRowUntilTurn { get; set; }
    /// <summary>若不小于0，则免死在该玩家的下个回合开始时精确失效；用于兼容额外回合。</summary>
    public int ImmortalExpiresAtPlayerTurnStart { get; set; } = -1;
    public int SuppressDeathUntilTurn { get; set; } = -1;
    public List<L12AbilityView> Abilities { get; set; } = [];
    /// <summary>不进入效果堆叠的规则动作；按钮资格、禁用原因和呈现文字均由服务端投影。</summary>
    public List<L12RuleActionView> RuleActions { get; set; } = [];
    public List<L12TimedModifier> TimedModifiers { get; set; } = [];
    public List<L12CardInstance> AttachedCards { get; set; } = [];

    public int CurrentCost => Math.Max(0, Cost + CostModifier + ContinuousCostModifier);
    /// <summary>对规则消费者和玩家投影公开的当前兵力；内部修正累计可以暂时低于0。</summary>
    public int CurrentTroops => Math.Max(0, Troops);
    /// <summary>场面兵力 UI 的比较基准；设定兵力不是兵力增益。</summary>
    public int DisplayBaseTroops => SetTroopsValue ?? BaseTroops;
    /// <summary>按原本兵力筛选时保留军团形态和王者之剑，排除免死等当前兵力设定。</summary>
    [JsonIgnore]
    public int OriginalTroops => (SetTroopsUntilTurn is >= 0 and < int.MaxValue
        ? PersistentTroopsBeforeOverride ?? BaseTroops
        : DisplayBaseTroops)
        + AttachedCards.Count(attached => L12StructuredCardSemantics.IsKingsSword(attached.CardId)) * 1000;
    public bool HasRangeBonus => L12StructuredCardRules.HasAnyRowRangeBonus(this);
    public bool HasRangedNoLoss => L12StructuredCardRules.HasAnyRowRangedNoLoss(this);
    public bool HasAttackNoLoss => L12StructuredCardRules.HasAnyRowAttackNoLoss(this);
    public bool CannotBeRanged => L12StructuredCardRules.CannotBeRangedInAnyRow(this);
    public bool HasTrait(string trait) => Traits.Contains(trait, StringComparer.Ordinal);

    /// <summary>
    /// 创建与权威实例完全隔离的卡牌快照。事件、最后已知状态、Prompt 审计和玩家投影
    /// 都会长期持有该对象；任何可变集合或集合元素都不得与原实例共享，否则在线结算与
    /// JSON 检查点恢复会因引用别名不同而产生两套权威结果。
    /// </summary>
    public L12CardInstance Clone()
    {
        var snapshot = (L12CardInstance)MemberwiseClone();
        snapshot.ContinuousTroopsBonusLayers = ContinuousTroopsBonusLayers.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Clone(),
            StringComparer.Ordinal);
        snapshot.Traits = [.. Traits];
        snapshot.LastKnownAttachedCardIds = [.. LastKnownAttachedCardIds];
        snapshot.ActiveKeywords = [.. ActiveKeywords];
        snapshot.StatusIcons = [.. StatusIcons];
        snapshot.StatusEffects = [.. StatusEffects];
        snapshot.Abilities = [.. Abilities];
        snapshot.RuleActions = RuleActions.Select(action => action with
        {
            TargetKeys = action.TargetKeys is null ? null : action.TargetKeys.ToArray(),
        }).ToList();
        snapshot.TimedModifiers = TimedModifiers.Select(modifier => new L12TimedModifier
        {
            TroopsDelta = modifier.TroopsDelta,
            ConsumedTroopsBonus = modifier.ConsumedTroopsBonus,
            TroopsLayerId = modifier.TroopsLayerId,
            ReductionConsumedTroopsBonus = modifier.ReductionConsumedTroopsBonus,
            TroopsReduction = modifier.TroopsReduction?.Clone(),
            CostDelta = modifier.CostDelta,
            ExpiresAfterTurn = modifier.ExpiresAfterTurn,
            OwnerTurnEndExpiry = modifier.OwnerTurnEndExpiry,
            Source = modifier.Source,
        }).ToList();
        snapshot.AttachedCards = AttachedCards.Select(card => card.Clone()).ToList();
        return snapshot;
    }
}

public sealed record L12AbilityView(
    string Id,
    string Label,
    bool Enabled = true,
    string? DisabledReason = null,
    bool TriggerOnly = false);

public sealed record L12RuleActionView(
    string Id,
    string Label,
    string Text,
    bool Enabled = true,
    string? DisabledReason = null,
    string? PresentationSceneId = null,
    IReadOnlyList<string>? TargetKeys = null);

/// <summary>卡面短期状态的结构化投影；Kind 决定图标，Label/Source 用于提示。</summary>
public sealed record L12StatusEffectView(string Kind, string Label, string? Source = null);

public sealed class L12TimedModifier
{
    public int TroopsDelta { get; init; }
    /// <summary>正兵力加成在当前回合已经吸收的伤害；回合结束清伤时与仍有效层一并归零。</summary>
    public int ConsumedTroopsBonus { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? TroopsLayerId { get; set; }
    /// <summary>可撤销负层占用的正加成，与真正伤害分开。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ReductionConsumedTroopsBonus { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12TroopsReduction? TroopsReduction { get; set; }
    public int CostDelta { get; init; }
    public required int ExpiresAfterTurn { get; init; }
    /// <summary>新局显式所属回合期限；旧检查点缺省为null，继续原数字期限。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12OwnerTurnEndExpiry? OwnerTurnEndExpiry { get; init; }
    public required string Source { get; init; }
}

public sealed record L12OwnerTurnEndExpiry
{
    public required int Controller { get; init; }
    public required int GrantedTurnSerial { get; init; }
}

public sealed class L12MoraleCard
{
    public required string InstanceId { get; init; }
    public required string CardId { get; init; }
    public bool Tapped { get; set; }
    // 奥林匹斯士气的卡面与活跃/休整是两个独立维度：
    // false = 士气面，true = 神力面；Tapped 只描述活跃/休整。
    public bool IsGodPower { get; set; }
    /// <summary>只阻止所属玩家的下一个实际重置阶段。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool CannotUntapAtNextReset { get; set; }
    public int CannotUntapUntilRound { get; set; }
}

public sealed class L12PlayerState
{
    public int PlayerIndex { get; init; }
    public required string Name { get; init; }
    public required string DeckName { get; init; }
    public required string Faction { get; init; }
    public required string MasterId { get; init; }
    public required string MasterName { get; init; }
    public string? MasterImageUrl { get; init; }
    // Team seats share the same resource, including writes by existing card effects.
    private int _hp;
    private L12PlayerState? _teamLeader;
    public int Hp
    {
        get => _teamLeader?.Hp ?? _hp;
        set { if (_teamLeader is null) _hp = value; else _teamLeader.Hp = value; }
    }
    private int _maxHp;
    public int MaxHp { get => _maxHp; init => _maxHp = value; }
    internal void RestoreTeamLink(L12PlayerState leader)
    {
        _teamLeader = leader;
        Field = leader.Field;
    }

    internal void SetTeamBoard(L12CardInstance?[][] field, int combinedHp, L12PlayerState leader)
    {
        Field = field;
        _teamLeader = ReferenceEquals(leader, this) ? null : leader;
        _hp = _maxHp = combinedHp;
    }
    public bool MasterTapped { get; set; }
    public List<L12CardInstance> Library { get; } = [];
    public List<L12CardInstance> Hand { get; } = [];
    public List<L12MoraleCard> MoraleDeck { get; } = [];
    public List<L12MoraleCard> Morale { get; } = [];
    // Arrays cannot be populated in place by System.Text.Json. Restore must replace the complete board.
    [JsonInclude]
    [JsonRequired]
    public L12CardInstance?[][] Field { get; private set; } =
    [
        new L12CardInstance?[3],
        new L12CardInstance?[3],
    ];
    public L12CardInstance? Relic { get; set; }
    /// <summary>
    /// 主宰临时作为军团登场后返回主宰区时保留的同一权威实例。
    /// 旧检查点没有此字段时保持 null，并在下一次军团化时按旧行为创建实例。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12CardInstance? MasterLegionState { get; set; }
    public List<L12CardInstance> ExtraRelics { get; } = [];
    public List<L12CardInstance> Resolving { get; } = [];
    public List<L12CardInstance> Graveyard { get; } = [];
    public List<L12CardInstance> Removed { get; } = [];
    // Each resolved death lasts until this controller finishes a later turn.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? TachibanaDeathFieldCostGrantedTurns { get; set; }
    public L12S2SpecialZones SpecialZones { get; } = new();
    public HashSet<string> UsedAbilities { get; } = new(StringComparer.OrdinalIgnoreCase);
    public int? NextLegionChargeMaxCost { get; set; }
    /// <summary>本回合下一张军团的通用登场减费总量；成功打出军团后一次性消费。</summary>
    public int NextLegionEntryDiscount { get; set; }
    public int FreeTacticCount { get; set; }
    public int TemporaryMorale { get; set; }
    public bool BackRowCannotSupport { get; set; }
    public string? LastActiveTacticCardId { get; set; }
    public int LastActiveTacticTurnSerial { get; set; } = -1;
    public int ReturnedMoraleThisTurn { get; set; }
    public int MasterDamageTakenThisTurn { get; set; }
    /// <summary>本回合已由非天灾来源实际造成的主宰伤害；安德华拉诺特的首次伤害替换只看这一项。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MasterDamageTakenOutsideDisasterThisTurn { get; set; }
    /// <summary>本回合是否曾由主宰来源令该玩家从手牌弃牌；由权威区域移动入口记录。</summary>
    public bool HandDiscardedByMasterThisTurn { get; set; }
    public int NextFactionLegionDiscount { get; set; }
    public int NextS2SunDisasterLegionDiscount { get; set; }
    public int NextS2OlympusLegionDiscount { get; set; }
    public int NextS2PromotionGodPowerDiscount { get; set; }
    public int MasterMoraleWaiverUntilTurn { get; set; } = -1;
    public int NextOtherworldLegionEntryDiscount { get; set; }
    public int PendingStarterMoraleReturnEvents { get; set; }
    public int PendingStarterRuneSpendEvents { get; set; }
    internal int MasterMoraleWaiverCredit;
    /// <summary>平阳昭公主：本回合主宰或其转化的军团对对方主宰造成的下一次伤害变为2。</summary>
    public int NextMasterDamageToOpponentBecomesTwoUntilTurn { get; set; } = -1;
    public int S2ArthurDiscountUntilTurn { get; set; } = -1;
    public int FactionMoraleAdditionForbiddenUntilTurn { get; set; } = -1;
    public int MasterCannotBeAttackedUntilTurn { get; set; } = -1;
    public int MasterCannotBeAttackedExpiresAtPlayerTurnStart { get; set; } = -1;
    public int TombNamedLegionsLeftThisTurn { get; set; }
    public int NextActiveTacticSurcharge { get; set; }
    /// <summary>受影响玩家正在行动时，新产生的下回合加费须与本回合生效的加费分开。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DeferredActiveTacticSurcharge { get; set; }
    public bool MulliganDone { get; set; }
    public bool TrialOrderDone { get; set; }
    /// <summary>雷神索尔发动第二项效果后，本局不能再因效果增加血量。</summary>
    public bool MasterCannotHeal { get; set; }
    /// <summary>玛格丽特一世：在指定回合内不能因军团效果增加血量。</summary>
    public int LegionEffectHealForbiddenUntilTurn { get; set; } = -1;
}

public sealed class L12S2SpecialZones
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12CardInstance? NezhaToken { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? NezhaEndTurn { get; set; }
    public int Runes { get; set; }
    public int TrialLevel { get; set; }
    public int TrialCapacity { get; set; }
    public List<L12CardInstance> GodPower { get; } = [];
    public List<L12CardInstance> Trials { get; } = [];
    /// <summary>伊西斯以主宰效果完成的五种卡诺匹斯圣物进度；不占用通常圣物区。</summary>
    public List<L12CardInstance> CanopicProgress { get; } = [];
}

public sealed record L12AttackTarget(string Type, string? InstanceId = null);

public sealed class L12PendingDefense
{
    /// <summary>一次进攻的公开日志关联键；旧检查点没有此字段时保持 null。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CombatId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DefendingSeat { get; set; }
    public required int AttackerPlayer { get; init; }
    public required string AttackerInstanceId { get; init; }
    public required L12AttackTarget Target { get; set; }
    /// <summary>可持久化的进攻子阶段；快照和重连均以此为唯一流程依据。</summary>
    public L12CombatStage Stage { get; set; } = L12CombatStage.AttackerAttackTiming;
    /// <summary>双方【进攻时】时点全部结束、进入防御时冻结的本次进攻数值。</summary>
    public int AttackValue { get; set; }
    public bool IsRanged { get; init; }
    public bool RangedNoLoss { get; init; }
    // 攻击声明后结算的动态效果也可令本次攻击无损失。
    public bool AttackNoLoss { get; set; }
    public bool SureHit { get; set; }
    public int MasterDamage { get; set; } = 1;
    /// <summary>
    /// 本次进攻声明时已计入 MasterDamage 的天灾分量；只用于判断伤害替换能否减小这笔伤害，
    /// 不得从确认总值中拆出或在替换后重新追加。
    /// null 仅表示来自尚未保存此字段的旧 V2 检查点；新声明显式保存0或1。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DeclaredDisasterMasterDamageBonus { get; set; }
    /// <summary>理查的独立抵挡费用段成功结算后，才对本次进攻生效。</summary>
    public bool RichardDefenseTaxActive { get; set; }
    /// <summary>
    /// 本次抵挡/支援需要额外弃置的手牌张数（同类效果叠加，用户 2026-12-01 裁定）。
    /// 狮心王理查一世与〈地主的胁迫〉等同类效果都累加到该字段，由一次提示统一收取。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int DefenseExtraDiscardRequired { get; set; }
    /// <summary>额外弃牌要求的来源名称，用于提示里说明「还要弃几张、分别是谁要求的」。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? DefenseExtraDiscardSources { get; set; }
    public int TemporaryAttackerTroopsBonus { get; set; }
    /// <summary>本次进攻实际正加成余额；不含兵力视为产生的有符号基值差。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ActualAttackerTroopsBonus { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? GrantedAttackerTroopsBonus { get; set; }

    internal L12PendingDefense ForSnapshot(int viewer, bool bothHands)
    {
        var copy = (L12PendingDefense)MemberwiseClone();
        copy.ActualAttackerTroopsBonus = null;
        copy.GrantedAttackerTroopsBonus = null;
        // A second decision can arrive while the first substitute is still in hand.
        // Detach all mutable collections so earlier frames cannot acquire later choices.
        copy.DefenseExtraDiscardSources = DefenseExtraDiscardSources?.ToList();
        copy.DeclaredSupportIds = [.. DeclaredSupportIds];
        copy.DeclaredBlockIds = bothHands || viewer == (DefendingSeat ?? 1 - AttackerPlayer) ? [.. DeclaredBlockIds] : [];
        copy.LethalReplacementDecisions = new(LethalReplacementDecisions, StringComparer.Ordinal);
        copy.LethalReplacementSubstitutes = new(StringComparer.Ordinal);
        foreach (var (id, substitute) in LethalReplacementSubstitutes)
        {
            var controller = id == AttackerInstanceId ? AttackerPlayer : DefendingSeat ?? 1 - AttackerPlayer;
            if (bothHands || viewer == controller)
                copy.LethalReplacementSubstitutes[id] = substitute;
        }
        return copy;
    }
    /// <summary>贯穿等规则生成的进攻仍进入通常响应/抵挡流程，但不会建立【进攻时】卡效。</summary>
    public bool SuppressAttackTriggers { get; set; }
    /// <summary>同一次交战内“即将阵亡”替代效果的决定；true=代替，false=不代替。</summary>
    public Dictionary<string, bool> LethalReplacementDecisions { get; private set; } = new(StringComparer.Ordinal);
    /// <summary>
    /// 由另一张卡承接致命结果时，记录“受保护实例 → 代替实例”。
    /// 决定与实例分开保存，使阿喀琉斯/王者之剑的自我替代继续只使用 bool，
    /// 而霍列姆赫布/海伦可在战斗伤害真正落地时重验代替牌所在区域。
    /// </summary>
    public Dictionary<string, string> LethalReplacementSubstitutes { get; private set; } = new(StringComparer.Ordinal);
    public List<string> DeclaredBlockIds { get; private set; } = [];
    public List<string> DeclaredSupportIds { get; private set; } = [];
    /// <summary>旧快照兼容字段；新流程统一使用 DeclaredSupportIds。</summary>
    public string? DeclaredSupportId { get; set; }
    public bool ForceInvalidDefense { get; set; }
    /// <summary>佣兵部队等响应已抵挡进攻；仍须结算已发动的【进攻时】效果。</summary>
    public bool BlockedByResponse { get; set; }
    public bool DefenderAttackTimingOpened { get; set; }
    public bool StarterDefenderMasterTimingOffered { get; set; }
    public bool AttackerAfterAttackStarted { get; set; }
    public bool StageEffectsQueued { get; set; }
    /// <summary>仅在本次进攻中临时获得震击；交战结束或中止时必须移除。</summary>
    public bool AttackerShockGrantedForThisAttack { get; set; }
    /// <summary>战斗伤害已确认阵亡、等待各自触发完成后才进入墓地的实例。</summary>
    public string? DefeatedAttackerInstanceId { get; set; }
    public string? DefeatedDefenderInstanceId { get; set; }
}

public sealed class L12TroopsBonusLayer
{
    public int Granted { get; set; }
    public int Consumed { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? GrantId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ReductionConsumed { get; set; }

    public L12TroopsBonusLayer Clone() => (L12TroopsBonusLayer)MemberwiseClone();
}

/// <summary>负限时层的因果账；Amount保留历史吸收，RestorableAmount只代表仍存活的同代来源。</summary>
public sealed class L12TroopsReduction
{
    public required string TargetInstanceId { get; set; }
    public List<L12TroopsAbsorption> Absorptions { get; set; } = [];
    public L12TroopsReduction Clone() => new()
    {
        TargetInstanceId = TargetInstanceId,
        Absorptions = Absorptions.Select(entry => entry.Clone()).ToList(),
    };
}

public sealed class L12TroopsAbsorption
{
    public required string Kind { get; init; }
    public long? LayerId { get; init; }
    public string? SourceKey { get; init; }
    public string? CombatId { get; init; }
    public string? AttackerInstanceId { get; init; }
    public required int Amount { get; init; }
    public required int RestorableAmount { get; set; }
    public L12TroopsAbsorption Clone() => (L12TroopsAbsorption)MemberwiseClone();
}

public sealed class L12Prompt
{
    public required string PromptId { get; init; }
    public required int PlayerIndex { get; init; }
    public required string Kind { get; init; }
    public required string Text { get; init; }
    public required List<string> ValidChoices { get; init; }
    public int MinChoose { get; init; }
    public int MaxChoose { get; init; }
    public bool IsPrivate { get; init; }
    public required string Continuation { get; init; }
    public string? StackItemId { get; init; }
    /// <summary>
    /// pending-activation 提示的不可变事务绑定。普通提示保持 null；客户端可回显这些字段，
    /// 但服务端始终以本对象与 PendingActivation 的权威对应关系为准。
    /// </summary>
    public string? ActivationId { get; init; }
    public string? SourceInstanceId { get; init; }
    public string? SourceCardId { get; init; }
    public int? Step { get; init; }
    public long? CreatedRevision { get; init; }
    public int? Controller { get; init; }
    public Dictionary<string, string> Data { get; init; } = [];
    /// <summary>
    /// 玩家界面专用的自然语言选项标签。规则提交始终使用 ValidChoices 中的稳定协议值；
    /// 客户端不得把协议值、Continuation 或 Data 中的 action 标识直接显示给玩家。
    /// </summary>
    public Dictionary<string, string> ChoiceLabels { get; init; } = [];
    /// <summary>
    /// 玩家弹框的权威叙事结构。旧检查点没有该字段时保持 null，由客户端使用安全的自然语言降级；
    /// 等待视角只能取得 WaitingSummary，绝不能取得其余私密内容。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PromptPresentation? Presentation { get; init; }
    /// <summary>
    /// 服务端专用的匿名选项映射。公开快照只投影 ValidChoices 与 Data，绝不传输此映射；
    /// 用于从随机槽位恢复隐藏区域中的真实实例，避免客户端获得手牌顺序或实例标识。
    /// </summary>
    public Dictionary<string, string> HiddenChoiceMap { get; init; } = [];
}

public sealed class L12PromptPresentation
{
    public required string Title { get; init; }
    public required string Situation { get; init; }
    public required string Instruction { get; init; }
    public required string WaitingSummary { get; init; }
    public Dictionary<string, string> ChoiceConsequences { get; init; } = [];
    /// <summary>Only explicitly declared payment facts reach the acting player. Null means unknown.</summary>
    public string? PaymentStatus { get; init; }
    public string? PaymentSummary { get; init; }
    public string? SubmissionConsequence { get; init; }
}

public sealed record L12PromptAutoCloseView(
    string Reason,
    DateTimeOffset DeadlineUtc,
    DateTimeOffset ServerNowUtc);

internal sealed record L12ResponseAutoCloseLease(
    string PromptId,
    string StackItemId,
    int PriorityPlayer,
    DateTimeOffset DeadlineUtc);

public sealed class L12StackItem
{
    public required string StackItemId { get; init; }
    public required int Controller { get; init; }
    public required string SourceInstanceId { get; init; }
    public required string SourceCardId { get; init; }
    public required string SourceName { get; init; }
    public required string Trigger { get; init; }
    public required string Text { get; init; }
    /// <summary>由触发候选传入的来源最后已知快照，不参与区域归属。</summary>
    public L12CardInstance? SourceSnapshot { get; init; }
    public int Step { get; set; }
    public bool Negated { get; set; }
    public List<string> Targets { get; } = [];
    public Dictionary<string, string> Data { get; } = [];
    /// <summary>
    /// 本效果结算期间实际产生、并可由表现层消费的公开事实事件序号。
    /// 只保存既有 ActionEvent.Sequence，不引入第二套序号。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<long>? PresentationFactSequences { get; set; }
}

public sealed class L12PendingActivation
{
    public required string ActivationId { get; init; }
    public required int Controller { get; init; }
    public required string SourceInstanceId { get; init; }
    public required string SourceCardId { get; init; }
    public required string Ability { get; init; }
    public required string Text { get; init; }
    public required List<string> ValidChoices { get; init; }
    /// <summary>事务建立时的修订，仅用于不可变身份绑定；不要求等于后续不断增长的当前修订。</summary>
    public long CreatedRevision { get; init; }
    public int MinChoose { get; init; } = 1;
    public int MaxChoose { get; init; } = 1;
    public List<L12ActivationSelectionStep> SelectionSteps { get; init; } = [];
    public int CurrentStep { get; set; }
    public List<string> DeclaredTargets { get; } = [];
    /// <summary>
    /// 仅记录声明步骤显式标注的公开战场效果对象。费用、来源、私有区卡牌、
    /// 位置、模式及内部控制值不得写入；该集合会随检查点序列化。
    /// </summary>
    public List<string> ResponsePresentationTargetIds { get; } = [];
    /// <summary>仅在本次激活同步提交堆叠项期间为 true；完成或失败后必须清理。</summary>
    public bool IsCommittingResponsePresentation { get; set; }
    /// <summary>
    /// 复合效果按声明键保存每一步的选择边界。旧主动/触发流程继续读取扁平的
    /// DeclaredTargets；事务化复合计划不得再靠实例类型猜测“哪个目标属于哪一段”。
    /// </summary>
    public Dictionary<string, List<string>> DeclaredValues { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>
    /// 非空时表示这不是主动效果，而是尚未进入堆叠的触发效果声明。
    /// 目标与费用全部声明完成后，才会把对应候选压入堆叠。
    /// </summary>
    public string? TriggerCandidateId { get; init; }
    /// <summary>非空时表示这是尚未支付费用、尚未入栈的手牌打出声明。</summary>
    public string? PlayCardInstanceId { get; init; }
    /// <summary>
    /// 非空时表示复合战术已由另一效果免费打出，声明完成或取消后必须
    /// 恢复该父效果，不得把已离开隐藏区的卡或父堆栈卡死。
    /// </summary>
    public string? CommittedParentStackItemId { get; set; }
    public string? CommittedCompletion { get; set; }
    /// <summary>
    /// 由效果生成的免费打出在声明期间保留真实来源区域与公开日志原因。
    /// 这两个字段只描述已展示卡牌的权威事务，不承载任何尚未揭示的牌库身份。
    /// </summary>
    public string? CommittedOriginZone { get; set; }
    public string? CommittedReason { get; set; }
    public string? PlayerLogGroupId { get; set; }
    /// <summary>非空时表示这是尚未揭示、尚未入栈的响应卡目标声明。</summary>
    public string? ResponseTargetStackItemId { get; init; }
}

public sealed class L12FreeMasterActivation
{
    public required int Controller { get; init; }
    public required string Ability { get; init; }
    public required string SourceInstanceId { get; init; }
}

public enum L12ActivationCancellationPolicy
{
    /// <summary>
    /// 仅当本步骤没有显式拒绝选项（mode:none/no）时，提供“取消发动”。
    /// 显式拒绝已经完整表达不发动语义时，不再追加同义协议值。
    /// </summary>
    WhenNoExplicitDecline,
    /// <summary>本步骤不可取消整次发动；常用于仍有强制后续效果的声明。</summary>
    NotAllowed,
    /// <summary>
    /// 同时保留“跳过本段”和“取消整次发动”；调用方必须为两者提供不同的自然语言标签。
    /// </summary>
    SeparateChoice,
}

public sealed class L12ActivationSelectionStep
{
    public required string Kind { get; init; }
    public required string Text { get; init; }
    public required List<string> ValidChoices { get; init; }
    /// <summary>可见但不一定可选的完整选项集；用于保持同类弹框结构稳定。</summary>
    public List<string> DisplayChoices { get; init; } = [];
    /// <summary>选项不可用时的服务端权威原因。</summary>
    public Dictionary<string, string> DisabledChoiceReasons { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public string? UiPattern { get; init; }
    public string? EffectText { get; init; }
    /// <summary>即使只剩下拒绝选项也必须显示，不得自动关闭。</summary>
    public bool RequireExplicitDecline { get; init; }
    public int MinChoose { get; init; } = 1;
    public int MaxChoose { get; init; } = 1;
    /// <summary>
    /// 本步骤的取消语义。包含后续强制效果的触发应使用 NotAllowed，并以显式 mode:none
    /// 仅跳过可选效果，避免把同一张卡的强制后续效果一并吞掉。
    /// </summary>
    public L12ActivationCancellationPolicy CancellationPolicy { get; set; }
        = L12ActivationCancellationPolicy.WhenNoExplicitDecline;
    /// <summary>
    /// 请求确定性自动选择；仅费用或内部控制标记可生效。
    /// 效果对象即使唯一也必须选择；由公共声明层强制保护。
    /// </summary>
    public bool AutoSelectWhenExact { get; init; }
    /// <summary>显式按该效果段冒号前的文字标注费用；不可从候选数量推断。</summary>
    public bool IsCostSelection { get; init; }
    /// <summary>本步骤选择的是响应窗口可展示的公开战场效果对象，而不是费用或控制值。</summary>
    public bool IsResponsePresentationTarget { get; init; }
    /// <summary>
    /// 本费用步骤仅在全部候选都是同卡号、同锁定后果的普通士气时允许确定性自动选择。
    /// 临时士气、神力、黑色莲花、陵墓守卫及任何不同后果仍必须由玩家明确选择。
    /// </summary>
    public bool AutoSelectEquivalentOrdinaryMorale { get; init; }
    /// <summary>复合效果预声明中的稳定字段名；为空时保持旧的扁平声明协议。</summary>
    public string? DeclarationKey { get; init; }
    /// <summary>动态声明步读取哪一个已声明字段作为公开对象来源。</summary>
    public string? ReferenceDeclarationKey { get; init; }
    /// <summary>费用提交时效果来源会离场，因此其当前位置可作为后续登场位置。</summary>
    public bool IncludeSourceSlotAfterCost { get; init; }
    /// <summary>
    /// 仅用于显式展示“玩家正在处理的公开卡牌”；为空时即使步骤引用了卡牌，也不得把
    /// 效果来源或场面目标自动当成中置预览。当前允许值为 handled-card。
    /// </summary>
    public string? PreviewPresentation { get; init; }
    /// <summary>引用列表至少达到此数量才执行本步；用于“最多选择多张对象”后逐个声明位置。</summary>
    public int MinimumReferenceCount { get; init; }
    /// <summary>引用的稳定数值选项至少达到此值才执行本步；用于可变数量费用后的逐项目标声明。</summary>
    public int MinimumReferenceNumericValue { get; init; }
    /// <summary>从引用选项解析数值时使用的稳定前缀，例如 rune-count:。</summary>
    public string? ReferenceNumericChoicePrefix { get; init; }
    /// <summary>本步对应引用列表中的第几个对象；用于公共多对象位移的逐一位置声明。</summary>
    public int ReferenceChoiceIndex { get; init; }
    /// <summary>引用字段为 mode:none 时跳过本步；用于可选登场对象之后的战场/位置声明。</summary>
    public bool SkipWhenReferenceIsNone { get; init; }
    /// <summary>公开位置属于哪位玩家的战场；为空时沿用能力控制者。</summary>
    public int? TargetPlayerIndex { get; init; }
    /// <summary>动态费用目标筛选阈值；只承载规则数值，不承载卡牌实例。</summary>
    public int? CostThreshold { get; init; }
    /// <summary>仅用于界面呈现；规则判断始终使用稳定的 ValidChoices 标识。</summary>
    public Dictionary<string, string> ChoiceLabels { get; init; } = [];
    /// <summary>
    /// 当前步骤依赖紧邻的前一步选择；前一步合法选择 0 项时直接跳过本步骤。
    /// 用于“选择最多 1 张军团登场”这类只有选中军团后才需要声明位置的效果。
    /// </summary>
    public bool SkipWhenPreviousStepEmpty { get; init; }
    /// <summary>
    /// 非空时，仅当此前已经声明该稳定选项才执行本步骤。
    /// 用于“先选效果，再仅为其中一项声明额外费用对象”的公共预声明流程。
    /// </summary>
    public string? RequiredDeclaredChoice { get; init; }
    /// <summary>公共多选的跨项约束；由统一 Prompt 校验层在移除 Prompt 前拒绝非法组合。</summary>
    public string? SelectionConstraint { get; init; }
    /// <summary>墓地数量替代类选择所要求的阵营；与具体卡号解耦。</summary>
    public string? FactionConstraint { get; init; }
    /// <summary>墓地数量替代类选择最终需要精确代表的张数。</summary>
    public int? RepresentedCount { get; init; }
    /// <summary>墓地数量替代类选择是否只接受军团。</summary>
    public bool LegionCardsOnly { get; init; }
}

public sealed class L12TriggerCandidate
{
    public required string CandidateId { get; init; }
    public required int Controller { get; init; }
    public required string SourceInstanceId { get; init; }
    public required string SourceCardId { get; init; }
    public required string SourceName { get; init; }
    public required string Trigger { get; init; }
    public required string Text { get; init; }
    /// <summary>触发时来源的最后已知快照；来源随后离场或衍生消灭时仍由此快照结算。</summary>
    public L12CardInstance? SourceSnapshot { get; init; }
    public Dictionary<string, string> Data { get; init; } = [];
}

public sealed class L12TriggerBatch
{
    public required string BatchId { get; init; }
    public required int Controller { get; init; }
    public required List<L12TriggerCandidate> Candidates { get; init; }
}

/// <summary>
/// 由规则内核建立的权威动作事件。卡效只能响应这里登记的时点，不能再从日志文本或
/// UI 操作反推时机。事件先进入堆叠，响应完成后才由规则内核提交其实际状态变更。
/// </summary>
public sealed class L12AuthorityEvent
{
    public required string EventId { get; init; }
    public required string Type { get; init; }
    public required int ActorPlayer { get; init; }
    public int? SubjectPlayer { get; init; }
    public string? SourceInstanceId { get; init; }
    public string? TargetInstanceId { get; init; }
    public string? OriginZone { get; init; }
    public string? DestinationZone { get; init; }
    public bool CausedByEffect { get; init; }
    public bool Resolved { get; set; }
    public Dictionary<string, string> Data { get; init; } = [];
}

public sealed class L12ResponseWindow
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12VariantPriority? TeamPriority { get; set; }
    public int PriorityPlayer { get; set; }
    public int ConsecutivePasses { get; set; }
    /// <summary>窗口创建时冻结的双方响应模式；null 表示双方均为历史默认模式。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? FrozenPlayerResponseModes { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AutoClosePromptId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AutoCloseStackItemId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? AutoClosePriorityPlayer { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? AutoCloseDeadlineUtc { get; set; }
}

/// <summary>
/// 玩家日志使用的权威公开语义。规则入口在状态实际改变时同时声明来源、动作、对象和终态，
/// 客户端只负责组合卡牌链接与这些公开短语，不得再从审计文本或数值结果反推动作含义。
/// </summary>
public sealed record L12PlayerLogSemantic(
    string ActionLabel,
    string OutcomeLabel,
    string? SourceInstanceId = null,
    string? SourceName = null,
    string? TargetInstanceId = null,
    string? TargetName = null);

/// <summary>仅包含已公开战斗事实的日志合同。所有字段可缺省，以兼容旧事件。</summary>
public sealed record L12PlayerCombatPresentation(
    string? CombatId = null,
    string? EventKind = null,
    string? OutcomeCode = null,
    string? PublicReasonCode = null,
    string? AttackerInstanceId = null,
    string? TargetInstanceId = null,
    int? AttackerTroops = null,
    int? DefenderTroops = null,
    int? MasterDamage = null);

/// <summary>单次公开战场位移的已完成位置事实；字段可空以便旧回放安全降级。</summary>
public sealed record L12PlayerBattlefieldMovementFact(
    string? InstanceId = null,
    int? BattlefieldPlayerIndex = null,
    int? FromRow = null,
    int? FromSlot = null,
    int? ToRow = null,
    int? ToSlot = null);

/// <summary>一次事件可包含多张军团的有序公开位移，例如双卡互换。</summary>
public sealed record L12PlayerBattlefieldMovement(
    L12PlayerBattlefieldMovementFact[]? Facts = null);

/// <summary>仅记录已公开的跨玩家战场置入终态；不记录来源位置。</summary>
public sealed record L12PlayerPublicPlacement(
    string? InstanceId = null,
    int? OwnerPlayerIndex = null,
    int? ControllerPlayerIndex = null,
    int? Row = null,
    int? Slot = null,
    bool? Tapped = null,
    string? DurationCode = null);

/// <summary>已完成的单目标本回合兵力修正；不是伤害或击杀结论。</summary>
public sealed record L12PlayerTroopsModifier(
    string? TargetInstanceId = null,
    int? TargetControllerPlayerIndex = null,
    int? TroopsDelta = null,
    string? DurationCode = null);

/// <summary>响应前已选、当时公开的对象快照；不从之后的棋盘或审计文字重建。</summary>
public sealed record L12PlayerSelectedTargetFact(
    string Id, int Owner, string Zone, int Row, int Slot,
    string? PublicName, int? CurrentCost, bool Tapped, bool? IsGodPower = null);

public sealed record L12PlayerSelectedTargets(
    string SourceInstanceId, L12PlayerSelectedTargetFact[] Facts);

/// <summary>已结算的公开天灾值变化；旧事件缺失时不得从文字或当前状态补算。</summary>
public sealed record L12PlayerDisasterValue(int? Before = null, int? After = null);

/// <summary>一笔已完成的公开卡牌横置状态事实；同修订可按事件序号保留多次真实变化。</summary>
/// <summary>
/// 离场原因的结构化事实：`Code` 取 `L12FieldLeaveKind` 的小写名（defeat / discard / putintograveyard），
/// `Cause` 取 `L12DefeatCause` 的小写短名（combat / card-effect）。客户端据此判断"这是不是一次阵亡"，
/// 不再对玩家可见文本做正则推断（文本会随文案调整而变化）。
/// </summary>
public sealed record L12PlayerDeparture(string Code, string Zone, string? Cause);

public sealed record L12PlayerCardStateTransition(
    string InstanceId,
    bool FromTapped,
    bool ToTapped);

/// <summary>成功回库的公开数量/方向事实；不包含隐藏身份或排列索引。</summary>
public sealed record L12PlayerLibraryReturn(
    string OperationId,
    int LibraryOwner,
    int TopCount,
    int BottomCount,
    int ShuffledCount,
    bool IdentitiesPublic);

public sealed record L12ActionEvent(
    long Sequence,
    string Type,
    int? PlayerIndex,
    string Text,
    L12CardInstance[] Cards)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EffectText { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EffectSceneId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EffectAbilityId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EffectSegmentId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EffectSegmentIndex { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EffectSegmentCount { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EffectBranchId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EffectBranchLabel { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EffectResultStatus { get; init; }
    /// <summary>该事件所属玩家操作的意图事件序号；本身即意图事件时指向自身。玩家战报按此字段折叠成"一行一操作"。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? CauseSequence { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? OriginZone { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PlayerLogGroupId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PlayerLogTiming { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PlayerLogDecisionLabel { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerLogSemantic? PlayerLogSemantic { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerLibraryReturn? PlayerLibraryReturn { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerCombatPresentation? PlayerCombat { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerBattlefieldMovement? PlayerBattlefieldMovement { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerPublicPlacement? PlayerPublicPlacement { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerTroopsModifier? PlayerTroopsModifier { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerSelectedTargets? PlayerSelectedTargets { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerDisasterValue? PlayerDisasterValue { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerCardStateTransition? PlayerCardStateTransition { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12PlayerDeparture? PlayerDeparture { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long[]? PlayerPresentationFactSequences { get; init; }
}

public sealed class L12GameState
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonInclude]
    public L12VariantSetup? Variant { get; internal set; }
    // Display-only history. Never serialize in state hashes, analytics or live snapshots.
    internal List<L12ReportRound>? ReportRounds { get; set; }

    /// <summary>0 表示历史全事件哈希；2 表示有界表现窗口 + 独立完整事件日志。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int StateFormatVersion { get; init; }
    /// <summary>
    /// 新建 V2 对局显式启用表现事实引用。旧 V2 检查点缺省为 false，
    /// 其 Journal 重放不会生成新字段，因而保持历史 state_hash。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PresentationFactProtocolEnabled { get; init; }
    /// <summary>
    /// 新建 V2 对局显式启用公开移动来源。旧 V2 检查点缺省为 false，
    /// 其 Journal 重放不会生成新事件字段，因而保持历史 state_hash。
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool MovementOriginProtocolEnabled { get; init; }
    /// <summary>仅新V2局启用所属玩家回合结束期限；旧局重放保留原规则。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OwnerTurnEndModifierProtocolEnabled { get; init; }
    /// <summary>仅新V2局启用负限时层抵消正加成；旧局缺省关闭，保持历史Journal尾。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool TimedTroopsReductionAbsorptionProtocolEnabled { get; init; }
    /// <summary>仅新V2局记录明确进攻加值日志，旧Journal尾保持原事件字节。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool AttackBuffLogProtocolEnabled { get; init; }
    /// <summary>新局声明可使用确定由盖伏来源离场腾出的己方格位；旧尾保留原候选。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceVacatedEntrySlotProtocolEnabled { get; init; }
    /// <summary>新V2局发布结构化回库事实；旧检查点缺省关闭以保留Journal尾字节。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool LibraryReturnFactsProtocolEnabled { get; init; }
    /// <summary>新V2局使用持续在场减费；旧检查点保留逐卡修正与原 Journal 结果。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool TachibanaDeathFieldCostProtocolEnabled { get; init; }
    public required string MatchId { get; init; }
    public required string RoomCode { get; init; }
    public required int Seed { get; init; }
    public required L12PlayerState[] Players { get; init; }
    public required L12OperationsPolicySnapshot OperationsPolicy { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<L12FrozenEffectPresentation>? EffectPresentationSnapshot { get; init; }
    public int ActivePlayer { get; set; }
    public int FirstPlayer { get; set; }
    public int DiceWinner { get; set; }
    public int[] InitiativeRolls { get; set; } = [0, 0];
    public L12Phase Phase { get; set; } = L12Phase.Initiative;
    public int Round { get; set; } = 1;
    public int TurnSerial { get; set; }
    public int DisasterValue { get; set; }
    public string DisasterMode { get; init; } = "all";
    public List<L12CardInstance> DisasterPool { get; } = [];
    public List<L12CardInstance> DisasterDeck { get; } = [];
    public List<L12CardInstance> BannedDisasters { get; } = [];
    public List<L12CardInstance> RemovedDisasters { get; } = [];
    public List<L12CardInstance> SelectedDisasters { get; } = [];
    public List<L12CardInstance> RevealedDisasters { get; } = [];
    public List<L12CardInstance> ChosenDisasters { get; } = [];
    /// <summary>测试沙盒自定天灾的稳定四槽清单；第四槽固定为最终天灾〈湮灭〉。</summary>
    public List<L12CardInstance> CustomDisasters { get; } = [];
    public Dictionary<string, int> ChosenDisasterOwners { get; } = [];
    public L12CardInstance? ActiveDisaster { get; set; }
    /// <summary>〈天地异变〉持续期间牌库是否已按权威列表翻转，防止重连或 GM 刷新重复翻转。</summary>
    public bool LibrariesReversedByDisaster { get; set; }
    public int DisasterPreparationStep { get; set; }
    public L12PendingDefense? PendingDefense { get; set; }
    /// <summary>贯穿等击杀时生成进攻使用的可恢复父交战栈。</summary>
    public List<L12PendingDefense> SuspendedCombatContexts { get; } = [];
    public List<L12Prompt> PendingPrompts { get; } = [];
    public List<L12PendingActivation> PendingActivations { get; } = [];
    public L12FreeMasterActivation? FreeMasterActivation { get; set; }
    public List<L12StackItem> EffectStack { get; } = [];
    public List<L12StackItem> DeferredEffectStack { get; } = [];
    public List<L12TriggerBatch> PendingTriggerBatches { get; } = [];
    public List<L12TriggerCandidate> PendingTriggerStackCandidates { get; } = [];
    public List<L12AuthorityEvent> AuthorityEvents { get; } = [];
    public L12ResponseWindow? ResponseWindow { get; set; }
    /// <summary>为空表示双方均使用历史默认响应流程，以保持旧检查点与默认局哈希不变。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? PlayerResponseModes { get; set; }
    public bool IsResolvingStack { get; set; }
    public bool ResumeTurnStartAfterStack { get; set; }
    public bool ResumeGmResetAfterStack { get; set; }
    /// <summary>防止同一回合开始流程因同步结算重入而重复执行同一张天灾的回合开始效果。</summary>
    public int LastTurnStartDisasterEffectTurn { get; set; } = -1;
    public string? LastTurnStartDisasterEffectInstanceId { get; set; }
    public bool CheckDisasterAfterStack { get; set; }
    /// <summary>已越过阈值但尚待当前堆叠关闭的天灾触发来源；检查点恢复后仍决定分支、日志与回放语义。</summary>
    public string? PendingDisasterTriggerSource { get; set; }
    public int ExtraTurnsForPlayer { get; set; } = -1;
    public int CounterTacticsDisabledUntilTurnSerial { get; set; } = -1;
    public int CounterTacticsDisabledExpiresAtPlayerTurnStart { get; set; } = -1;
    public int? Winner { get; set; }
    public string? WinnerReason { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool EndedByAgreedDraw { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool EndedByRuleDraw { get; set; }
    public long Revision { get; set; }
    public long EventSequence { get; set; }
    public long PromptSequence { get; set; }
    public long StackSequence { get; set; }
    public long ActivationSequence { get; set; }
    public long TriggerBatchSequence { get; set; }
    public long AuthorityEventSequence { get; set; }
    public L12ActionEvent? LastAction { get; set; }
    public List<L12ActionEvent> Events { get; } = [];
    public List<string> Log { get; } = [];
}

public sealed record L12GameSnapshot(
    string MatchId,
    string RoomCode,
    long OperationsPolicyVersion,
    int You,
    long Revision,
    int ActivePlayer,
    int FirstPlayer,
    int DiceWinner,
    int[] InitiativeRolls,
    L12Phase Phase,
    int Round,
    int TurnSerial,
    string DisasterMode,
    int DisasterValue,
    object? ActiveDisaster,
    object[] DisasterDeck,
    object[] BannedDisasters,
    object[] RemovedDisasters,
    object[] RevealedDisasters,
    object[] ChosenDisasters,
    object[] SessionDisasters,
    int DisasterPreparationStep,
    object? WaitingPrompt,
    object[] Prompts,
    object[] EffectStack,
    object? PendingDefense,
    int? Winner,
    string? WinnerReason,
    object[] Players,
    L12ActionEvent? LastAction,
    L12ActionEvent[] RecentEvents,
    Dictionary<string, string[]> LegalAttackTargets,
    string StateHash)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonInclude]
    internal object? Variant { get; init; }
    // Public rule projection only; not a field of the authoritative game state.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? LegionPlacementRows { get; init; }
    // Actor-only estimate at the current timing. Omit when no master can be attacked.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, int>? MasterAttackPreview { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public L12ReportRound[]? BattleReport { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BattleDurationSeconds { get; init; }
}

public sealed record L12Command(
    string Type,
    string? CardInstanceId = null,
    int? Row = null,
    int? Slot = null,
    L12AttackTarget? Target = null,
    List<string>? CardInstanceIds = null,
    List<string>? TopCardInstanceIds = null,
    List<string>? BottomCardInstanceIds = null,
    string? SupportInstanceId = null,
    string? PromptId = null,
    string? Choice = null,
    string? Ability = null,
    string? Destination = null,
    int? TargetPlayerIndex = null,
    string? ActivationId = null,
    string? SourceInstanceId = null,
    string? SourceCardId = null,
    int? Step = null,
    long? CreatedRevision = null,
    int? Controller = null);

/// <summary>
/// 单人测试沙盒专用的服务端权威调试指令。该结构不进入普通 gameAction；
/// 房间管理器只会在 IsSandbox 且调用会话为沙盒控制者时转交给规则内核。
/// </summary>
public sealed record L12GmCommand(
    string Type,
    int TargetPlayer = 0,
    string? CardId = null,
    string? CardInstanceId = null,
    string? Destination = null,
    int? Row = null,
    int? Slot = null,
    int? Value = null,
    string? Phase = null,
    bool TriggerEffects = true,
    string? TargetInstanceId = null,
    string? RefereeName = null,
    string? RefereeReason = null,
    string? RefereeAccountId = null);

public sealed record L12SandboxRequest(
    L12CustomDeckSubmission? PlayerDeck = null,
    L12CustomDeckSubmission? OpponentDeck = null,
    string DisasterMode = "none",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? VariantId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<L12CustomDeckSubmission>? SeatDecks = null);

public static class L12PlayerFacingText
{
    private static readonly (string Internal, string Natural)[] DirectReplacements =
    [
        ("预先声明", "选择"),
        ("预先选择", "选择"),
        ("预先分配", "分配"),
        ("私密选择", "选择"),
        ("公开登场位置", "登场位置"),
        ("公开目标", "目标"),
        ("公开对象", "对象"),
        ("公开区域", "场上"),
        ("私密区域", "原区域"),
        ("公开资源", "支付资源"),
        ("结算模式", "效果"),
        ("独立段", "随后效果"),
    ];

    /// <summary>
    /// 将仅供规则实现使用的术语从 Prompt、选择标签与拒绝消息中移除。
    /// 协议值、Continuation、Data 和日志结构仍保留原始元数据。
    /// </summary>
    public static string Naturalize(string text)
    {
        var natural = text;
        foreach (var (internalText, naturalText) in DirectReplacements)
            natural = natural.Replace(internalText, naturalText, StringComparison.Ordinal);
        natural = natural.Replace("独立的随后", "随后", StringComparison.Ordinal);
        natural = System.Text.RegularExpressions.Regex.Replace(natural, "独立的(.+?)段", "随后的$1效果");
        return natural.Replace("独立的", "随后的", StringComparison.Ordinal);
    }
}

public sealed record CommandResult(bool Accepted, string? Error = null)
{
    public static CommandResult Ok() => new(true);
    public static CommandResult Reject(string error) => new(false, L12PlayerFacingText.Naturalize(error));
}
