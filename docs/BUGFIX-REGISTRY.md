# Legion12 Bug 修复记录

## CLOCK-20261201-982FFA1E｜主宰/阵营技能大图演出期间无法操作，演出时长计入操作计时（已定性，待裁定，未改代码）

- 状态：queued_awaiting_ruling
- 现象：玩家报告 `982ffa1e`（/battle，正式服 `46238ba9`）：主宰/阵营技能播放大图动画期间完全无法操作，希望动画时间不计入操作时长。
- 根因：演出层逐条排队、每条 3000 ms（`GameBoard.vue:419`、`:987` 队列消费），通道互斥期间输入被冻结（`:837` `passivePresentationPaused`）；服务端时钟按 tick 扣正在行动方（`L12RankedClock.cs:170-171`），不区分客户端是否在播动画，于是"不能操作的时间"被照常计费。
- 同型扫描：`grep "l12AnimationDuration(3000"` 与 `grep "passivePresentationPaused"` 各单点命中；受影响面为所有 effect-result 公开展示，不止主宰技能。
- 改动：无（未改代码）。同批已由 B1 同批并排 + B2 并行预解码压缩不可操作窗口；是否给服务端计时补偿属产品裁定（清单 D1）。
- 回归：无新增（未改代码）。
- 验证：仅完成代码事实核对，未跑门禁。
- 回滚：无改动，无需回滚。

## CLOCK-20261201-5F55F7F8｜总用时 38 分钟、持续操作却被判「单次操作用时过长」（待取证，未改代码）

- 状态：queued_evidence_pending
- 现象：玩家报告 `5f55f7f8`（/battle，正式服 `46238ba9`）：总用时 38 分钟、2 分钟内持续操作，却被判操作用时过长。
- 根因：未定位。已核相关机制——单次操作预算（`OperationTimeSeconds`，平台配置 15–900 s，`L12PlatformStore.Ranked.cs:2507`）在 `Acting` 切换或 `completedActor==index` 时重置（`L12RankedClock.cs:191-200`），正常时钟每 tick 递减（`:170-171`），结论文案由 `:325-336` 输出 `operation-timeout`/`total-timeout`/`both-*`。
- 同型扫描：`grep "OperationRemainingMs"` 与 `grep "ConclusionKind ="` 覆盖全部计时/结论写入点，共 11 种结论种类。
- 改动：无（未改代码，先取证）。
- 回归：无新增。
- 验证：待取该局 roomCode 的 conclusion 与 rank-runtime checkpoint 时间线；取证后再定"修"或"已核不复现"。
- 回滚：无改动，无需回滚。

## CLOCK-20261201-1384FBF1｜天灾选择阶段时间是否计入整局操作时间（口径已由代码确定，界面未说明）

- 状态：queued_copy_pending_ruling
- 现象：玩家报告 `1384fbf1`（/battle/records，正式服 `46238ba9`）：不清楚天灾选择阶段的时间是否计入整局操作时间。
- 根因：非规则缺陷。准备阶段（Initiative/DisasterPreparation/Mulligan，`L12RankedClock.cs:204-205`）只扣单次决策预算（`DisasterDecisionSeconds`/`MulliganDecisionSeconds`，`:207-214`），不扣 `TotalRemainingMs`（`:159-167` 的 `continue` 分支）；即准备耗时计入"单次决策"，不计入"整局总时长"，而玩家看不到这层区分。
- 同型扫描：`grep "IsRankedPreparationPhase|SetupDecisionLimit"` 覆盖准备阶段全部计时入口；`PlayerTurnClock.vue:56-61` 已分别显示"准备剩余/总时剩余/重连剩余"。
- 改动：无（未改代码）。文案更正按用户 2026-12-01 裁示暂缓，待产品口径。
- 回归：无新增。
- 验证：代码事实核对完成；界面说明未做。
- 回滚：无改动，无需回滚。

## CLOCK-20261201-D3DCB410｜看不到剩余时间、不知掉线扣谁的时间、突然被判结束（一句界面文案与实现相反）

- 状态：queued_copy_pending_ruling
- 现象：玩家报告 `d3dcb410`（/battle/records，正式服 `46238ba9`）：看不到对局剩余时间，不知道掉线时扣谁的时间，突然被判结束。
- 根因：三条并存——① 正常时钟对未连接玩家跳过扣时（`L12RankedClock.cs:169` 搭配 `:230-231` `PlayerConnected`，2026-09-06 起即如此）；② 准备阶段相反，断线也继续扣单次决策预算（`:161-166`）；③ 掉线满 `ReconnectGraceSeconds`（15–900 s）即判负（`:290-291`、`:305`）。玩家可见文案 `OperationDeadlineNotice.vue:34` 却写"连接中断，本次行动仍在计时"，与 ① 相反；`SetupDecisionClock.vue:47` 的"断线时继续计时"与 ② 一致。手机端时钟只在 `mobileLandscapeViewport` 下挂载（`GameBoard.vue:1874`），竖屏拿不到。
- 同型扫描：`grep "断线|连接中断|仍在计时"` 命中 22 处，其中玩家可见文案 4 处；`grep "reconnectRemainingMs"` 覆盖时钟视图与 3 个渲染点。
- 改动：无（未改代码）。文案更正按用户 2026-12-01 裁示暂缓；战绩页"结束原因"缺数据源（`MatchSummary` 无 `conclusionKind`，`replayModel.ts:13-28`），属跨栈批次。
- 回归：无新增。
- 验证：代码事实核对完成；界面与文案未动。
- 回滚：无改动，无需回滚。

## ROOM-20261201-E34E5EBE｜勾选「启用运营禁限卡」后报「没有可用于对局的官方预组」（未核，未改代码）

- 状态：queued_not_investigated
- 现象：玩家报告 `e34e5ebe`（/battle，正式服 `46238ba9`）：房间模式勾"启用运营禁限卡"后报没有可用于对局的官方预组，但自建牌组符合赛季天灾。
- 根因：未定位（本轮只做入队，未读预组/禁限卡资格代码）。
- 同型扫描：未做。
- 改动：无。
- 回归：无新增。
- 验证：未验证。
- 回滚：无改动，无需回滚。

## PLATFORM-20261125-ANIMATED-CARDART-POSTER-GUARD｜动画卡牌异画缺静态首帧缩略图的上传期守卫（本地已验，未部署）

- 状态：local_verified_not_deployed
- 现象：列表页卡顿长期存在。根因是动画卡牌异画（异画主宰等）把**同一份动画**同时当作桌面/移动/缩略三个变体提交，列表拿到的「缩略图」其实是整段动画——23 个资产合计 179.7 MB，单张最大 13.8 MB。2026-11-25 已用回填补齐（缩略图降到 25.34 MB），但那只救了存量；服务端不生成海报，之后用非浏览器工具上传动画仍会退回同一形态。
- 根因：上传校验只要求「桌面/移动/缩略统一为静态或动态」，因此「三份都是动画」是**合法**输入；海报只由前端上传 UI 在浏览器侧生成，服务端从未强制。替换缩略图的入口也不校验新缩略图是否静态。
- 同型扫描：`grep "IsAnimatedWebp" 服务端WebSocket` → 动画检测只在上传校验与 sanitize 两处；`grep "IndependentVariants"` → 独立变体语义只对 hero 与 `independentPoster` 生效。受影响面为**所有** `card-art` 上传与缩略图替换，共 2 个入口，均已加守卫。
- 改动：① `UploadSiteMedia` 在动画检测后追加：桌面为动画且缩略图也为动画 → 拒绝（"动画卡牌异画必须同时提交静态首帧缩略图"）；② `ReplaceSiteMediaThumbnail` 在 sanitize 后追加：缩略图是动画 → 拒绝（"缩略图必须是静态首帧海报"）。存量资产不受影响（替换入口用静态海报仍可修）。
- 回归：新增 `SiteContentPlatformStoreTests.AnimatedCardArtWithoutAStaticPosterIsRejectedAtUpload` 与 `AnimatedBytesCannotReplaceAStaticPoster`（后者还断言拒绝后旧海报原样保留）。既有三条按旧契约书写的用例同步改为携带静态海报：`AnimatedCardArtAcceptsSixMiBVariantsWithinExpandedHotfixLimit`（范围下界 6MiB×3 → 6MiB×2）、`SiteContentHttpMutationsRejectPlayerTokensAndAcceptAdminPermission` 的动态异画上传、`ReplacingOnlyTheThumbnailLeavesTheDeliveredAnimationUntouched`。
- 验证：定向 `SiteContentPlatformStoreTests|SiteMedia` **80/80** 通过（回执 `cache/primary/test-evidence/test-2b1271bb5a694ff19f3c66623e257530`）；`scripts/verify-l12-change.ps1 -Level Focused` exit 0。
- 回滚：删掉两处守卫判断即可；无协议、无存档、无存量数据变更。

## RULES-20261125-TRIAL-ADVANCE-OVERFLOW｜试炼推进溢出被丢弃，不结转到下一张（本地已验，未部署）

- 状态：local_verified_not_deployed
- 现象：玩家报告 `BUG-20261124-d5ca2036`「安格斯溢出的试炼值应该可以增加到下一张试炼」；用户在 2026-11-25 明确裁定**反馈正确**，属缺陷。表现：一次给多点试炼推进的效果（安格斯主控等）打在一张快满的试炼上时，超过 8 的点数凭空消失，下一张试炼进度不动。
- 根因：`AdvanceTrialCore`（`L12S2FactionEffects.cs:223`）只挑**一张**未完成试炼，并把结果夹断在 8：`trial.TrialProgress = Math.Min(8, trial.TrialProgress + count)`，`count` 的余量从未被分配给后续试炼。
- 同型扫描：`grep "AdvanceTrial\(|AdvanceTrialWithoutAngusTrigger\(" 服务端WebSocket` 共 18 个调用点（含 `L12TrialAdvanceEffectPlans.cs` 的 Finn/安格斯共用 batch、`L12AtomicRuntimeIntegration.cs:136` 的原子效果、`L12StarterRemainingEffects.cs` 等），**全部汇聚到同一个 `AdvanceTrialCore`**，因此一处修复覆盖全部。既有用例 `SimpleDeathTrialAdvanceTriggerConsistencyTests.CompletedTrialIsSkippedAndOnlyTheFirstIncompleteTrialAdvancesWithCapEight` 断言的正是旧行为（`later == 3`），已按裁定改名并更新为 `4`。
- 改动：`AdvanceTrialCore` 改为循环——每轮取第一张未完成且进度 <8 的试炼，补到 8 后把余量留给下一张，直到点数用完或没有可推进的试炼；每张各留一条「试炼进度 x → y」玩家日志。`TrialLevel` 维持原口径（指向本次实际推进到的那张，结转时为最后一张），不改成多张聚合值（那会改变既有 UI 语义，与本题无关）。安格斯符文触发仍然只在 `advanced` 为真时发一次。源码契约 `test-l12-trial-completion-declarations.ps1` 的对应字面同步为 `trial!`（`trial` 改为循环内赋值、编译期可空），契约意图不变。
- 回归：`AngusSecondTrialTests.OverflowingTrialAdvanceCarriesTheRemainderIntoTheNextTrial`（7 + 4 → 第一张 8、第二张 3）；更新后的 `SimpleDeathTrialAdvanceTriggerConsistencyTests.CompletedTrialIsSkippedAndTheRemainderCarriesIntoTheNextIncompleteTrial`（7 → 8 后余 1 点进下一张 3 → 4）。
- 验证：定向 `Angus|Trial|SimpleDeathTrialAdvance|S2Faction|TrialAdvanceModeBranch|Bug20260920UnifiedRules` **484/484** 通过（回执 `cache/primary/test-evidence/test-7c079b17dee4445d878c4111b661bc0f`）；`scripts/verify-l12-change.ps1 -Level Focused` exit 0，规则 **8,821/8,821**（回执 `test-e4ebb0820e654d18912e93dd62c4ca6a`）。
- 回滚：把循环体换回单张 `Math.Min(8, …)` 赋值并删掉结转日志即可；不动协议、存档与卡面数据。

## LOG-20261125-RESPONSE-VISIBILITY-AND-TIMING-ATTRIBUTION｜互相绝防只剩一方记录、响应时点被记成进攻方卡片（本地已验，未部署）

- 状态：local_verified_not_deployed
- 现象：① 玩家报告 `BUG-20261124-8548fff3`：双方先后使用〈绝对防御〉时，战报里只剩"抵挡"那一方，"无效"那一方没有任何条目。② 玩家报告 `BUG-20261124-f8bd01fb`（阿伊）：对局记录显示她的效果 `fizzle`。
- 根因：两处都在记录层，不在规则层。① 引擎事实齐全（`State.Events` 有 `defense/blocked` 与 `effect-negated`，回放映射 `replayIndex.ts:16` 也有），但"无效"侧只写 `effect-negated`/`stack-resolve`/`combat-stage`，三者都在客户端 `PLAYER_LOG_HIDDEN_TYPES`（`logViewModel.ts:46-60`）里，唯一放行条件是 `playerLogSemantic`（`:1191`），而这几条不带 → 只剩可见的 `defense`。② `OpenDefenderAttackTiming`（`L12CombatTimeline.cs:192-201`）给防守方开响应时点时，把占位堆叠项的 `SourceCardId/SourceInstanceId` 设成**进攻方**那张卡以复用绑定逻辑，而 `TrackStackFact`（`L12CardFactSignals.cs:65-77`）无条件把事实记到 `item.SourceCardId` 名下 → 防守方那个空转窗口被记成进攻方卡片的 `fizzle`。实测对局 `68792c0affce4c9bb20e2ed44d2dba` 里 `stack-37`(attack) 是 `resolve`、`stack-38`(opponent-attack) 才是 `fizzle`，且阿伊卡面无"对方进攻时"能力（`cards.s1.json:753`），可证归属错误。
- 同型扫描：`grep "AddPlayerCombatEvent\(" 服务端WebSocket` 覆盖 9 类战斗事件（attack/defense/defense-invalid/support/attack-aborted/attack-ended/combat/piercing/damage）；前端隐藏集合还含 `effect-prevented`／`heal-prevented` 等，本次只处理响应类四类，其余按原样。
- 改动：`L12CardFactSignals.cs`（`TrackStackFact` 增 `attributeToCard`，`TrackStackCompletion` 识别 `combatTiming` 时点项记 `attribution=timing-window` 且不归属卡片）；`L12GameEngine.cs` 新增 `ResponseCombatSemantic` 给 `defense-invalid`／`attack-aborted`／`support-skipped`／`attack-ended` 四类补玩家侧语义；`L12PromptsAndSetup.cs` 把"被无效／抵挡本次进攻／将抵挡原进攻／无效对方效果"四条路径改走 `AddSemanticPlayerLogEvent`。前端零改动（`logViewModel.ts:792` 已是"有语义即按语义投影"）。
- 回归：`scripts/test-l12-public-response-declarations.ps1` 新增 7 条源契约断言（无效侧/抵挡侧必须有语义、响应时点不得归属到卡）。修前红：`CounterBlockAuthorityRegressionTests`／`NewSystemsTests.AbsoluteDefense*`／`DisasterDamagePriorityTests`／`CombatTimelineRegressionTests`／`EffectPresentationBranchSegmentTests` 共 7 例因 `params` 传入可空卡实例而 NRE，修后 233/233 通过。
- 验证：Focused 门禁 exit 0——规则 **8,820/8,820**（回执 `cache/primary/test-evidence/test-1e805c32e568447c8852975cdb7cbe4c`）、平台 **3,228/3,228**（回执 `cache/primary/test-evidence/test-65936976c1864590a7d1686882ec27dd`）。
- 回滚：撤回三处语义与 `attributeToCard` 开关即可；不动协议字段、不动存档、不动公开视图，也不改前端隐藏集合。

## PLATFORM-20261125-QUEUED-DECK-ALTART-COPY｜匹配队列轮询把单副本异画洗成原画（本地已验，未部署）

- 状态：local_verified_not_deployed
- 现象：玩家报告 `BUG-20261120-2e7ce237`（异画傀儡）。为牌库里**某一张副本**配了异画（编辑器只写 `AlternateArtCopies`、不写整卡 `AlternateArtSelections`）时，进对局后场上那张回落目录原画；整卡异画不受影响，所以只有"挑单独一张配图"的玩家能撞见。
- 根因：客户端排队期间每 5 秒发 `pollMatchmaking`（`net.ts:552-557` → `L12WebSocketServer.cs:4489`），服务端 `PollMatchmakingAsync` 用**重建的提交体**替换队列条目（`L12RoomManager.cs:695`）。旧重建只拷了 `AlternateArtSelections`，漏掉 `AlternateArtCopies`、`BenchIds`、`RepresentativeCardIds`；配对成功后 `entry.Deck` 直接成为 `session.CustomDeck`（`L12RoomManager.cs:608-610`），解析异画时只剩基础键。**不是实例化缺陷**——注册表原文"已排除实例化路径"的判断成立，漏的是队列这一跳。
- 同型扫描：`grep "new L12CustomDeckSubmission" 服务端WebSocket` 只有 `L12DeckValidator.cs:19`（校验归一）与 `L12RoomManager.cs:695`（唯一重建点）两处；`grep "new L12PresetDeckDefinition"` 无第二处重建。`CreateCard(` 88 处调用点里另有 2 处同类残差（太阳城守卫补建 `L12GameEngine.cs:1183`、效果来源快照重建 `L12AttackPublicTriggerPlans.cs:355`），已登记为独立待办，不在本条夹带。
- 改动：`L12RoomManager.cs` 新增 `RebuildQueuedDeck(L12PresetDeckDefinition)`，**逐字段**拷全部展示字段（含 `AlternateArtCopies`／`BenchIds`／`RepresentativeCardIds`），`PollMatchmakingAsync` 改为调用它；以后新增展示字段只改这一处。`internal` 可见性仅为让回归用例直接钉住这层重建。
- 回归：`MatchmakingAlternateArtProjectionTests.QueuedDeckRebuildKeepsEverySubmissionFieldIncludingPerCopyAlternateArt`（新增；现有两条只覆盖 `AlternateArtSelections`，所以本缺陷此前全绿）。修前必红：断言 `AlternateArtCopies["S02-0005"] == ["art-copy-1", ""]`。
- 验证：定向 `TwelveLegions.Platform.Tests` 3/3 通过（回执 `cache/primary/test-evidence/test-7665f92dc709490cbb1a529222604d08/receipt.json`）；全量 Focused 门禁待跑（本机受限沙箱下门禁的 node 契约脚本 `spawnSync git` 得 EPERM，需放宽权限重跑）。
- 回滚：把 `PollMatchmakingAsync` 改回内联构造并删掉 `RebuildQueuedDeck` 即可；无协议、无存储、无 V2 存档影响——`alternateArtCopies` 字段本就存在于 `L12CustomDeckSubmission`／`SavedL12Deck`／`gameStatePropertyNamesV1.json`。公开牌库"必须回落原画"的契约（`DeckDomainStorageTests`）未被触碰。
- 备注：`BUG-20261120-b99c66cc`（孙悟空变身）与此条无关，它已由 `307b7adc` 修复并随正式服 `798f6777` 上线；队列里仍是 `new` 是终态 CAS 未写，不是代码缺失。

## EFFECT-20261125-SILENT-FAILURE-PLAYER-REASON｜效果失败不再静默：原因进入玩家回执（本地已验，未部署）

- 状态：local_verified_not_deployed
- 现象：玩家只看到「〈X〉的效果未能完成结算」，不知道是目标失效、费用仍扣、还是自己没得选。对局事实（`effect-failed`／`effect-noop`／`effect-cancelled`）其实都写了，缺的是**原因**。
- 根因：`effect-result` 回执只在 `item.Data["effectPlayerReason"]` 存在时才拼「原因：…」（`L12GameEngine.EffectPresentations.cs:151-165`），而 `RecordTargetSettlementFailure`（:192）与 `RecordResolutionFailure`（:211）都把 `playerReason` 默认成 `null`；`grep "playerReason:"` 全仓 **0 命中**，即 176 个结算失败调用点没有一个写原因。召唤路径更直接：11 处 `_ = TrySummonFromAnyPrivateZone(…)` 的失败原因只写进 `effect-cancelled` 事件正文，从不进回执。
- 同型扫描：交接文档列的 28 处 `_ = Try…` 逐条 triage 后 **A 类真实缺陷 0、B 类 0、C 类无害 3、D 类已被共享层覆盖 25**——共享义务本来就由 `L12S1FactionEffects.cs:2140` wrapper→`:2156` 核心（6 条出口写 `effect-cancelled`）与 `RecordTargetSettlementFailure` 承担，所以调用方丢返回值本身不是缺陷。真正的缺陷面是"原因从不写"，以 `grep "RecordTargetSettlementFailure("` 计 **176 处**。
- 改动：① `RecordPlayerSafeEffectReason(item, playerReason ?? reason)`——结构化 `reason` 本来就插在同一条事件正文里、对同一受众出现，因此默认即安全原因；调用方可传更精确措辞覆盖。回执在源卡隐藏时整体不产生 `L12PlayerLogSemantic`，故不扩大泄露面。② 召唤 wrapper 的 false 分支补公开安全文案（覆盖 11 处召唤丢弃的唯一汇聚点）。③ 无声明对象改记 `effect-noop`（原文把"没得选"记成"结算失败"）。④ 图坦卡蒙两条被抑制路径补 `effect-noop` + 原因（原来 `FinishStackItem` 静默结束）。⑤ 月读位移失败改 `recordFailure:false` + 局部 `effect-noop`（费用-1 已生效，不能整段标 failed）。
- 回归：`SilentEffectFailureReasonTests.FailedDeclaredTargetSettlementCarriesAPlayerFacingReason`、`TutankhamunTombGuardPlanTests.SuppressedEntryLeavesAnObservableNoopFactWithAPlayerFacingReason`（均为新增）。`SilentEffectFailureReasonTests.AyFrontlineAttackMayDeclareHerselfAndKeepsHerOwnTroopsModifier` 钉住 `BUG-20261118-f8bd01fb` 的选择层：候选集合本就含攻击者自己，**该场景在现行树上不复现**。
- 验证：定向 `TwelveLegions.Tests` 5/5 通过（回执 `cache/primary/test-evidence/test-00fe791388524fae98cc3a9dbeb437e3/receipt.json`）；全量 Focused 门禁待跑（同上，受限沙箱 EPERM）。
- 回滚：把两处 `playerReason ?? reason` 改回 `playerReason`、撤回 wrapper 与两条 `effect-noop` 即可；不动状态语义、不动 `effectResultStatus` 取值、不动协议与存档。

## TIMER-20261123-OPERATION-DEADLINE-NOTICE｜断线仍计时与移动端无超时提示（本地已验，未部署）

- 状态：local_verified_not_deployed
- 现象：玩家反馈 `BUG-20261122-a3a83162`「连不上也算操作超时 + 移动端没有超时提示」。现行树里行动按钮组上方没有任何断线/超时说明；`net.ts:278-297` 只有 4 s「服务器响应较慢」；`PlayerTurnClock.vue:56-61` 的「本次剩余／重连剩余」只出现在玩家时钟内，移动端视线不落在那里。
- 根因：服务端按墙钟计时（设计如此，裁定保持不改），而客户端把计时只渲染在玩家时钟组件里；移动端布局把行动按钮放进 `lane="primary"` 门户、时钟在 `lane="tools"`，两个不同屏区之间没有任何提示出口，于是断线照旧计时却看不出来、超时也没有交代。
- 同型扫描：`grep -rn "服务器响应较慢|剩余|remaining" opcgpro-vue/src/l12` 全池只命中 `net.ts` 的 4 s 提示与 `PlayerTurnClock`／`SetupDecisionClock`／`PromptOverlay` 三处计时显示；行动按钮组所在的 `GameBoard.vue` `lane="primary"` 无任何提示出口，需补的仅此一处。
- 定位（现行树复核）：`net.ts:278-297` 只有 4 s「服务器响应较慢」提示（与 `CLIENT-20261120-HEARTBEAT-PENDING-HINT` 同一契约）；`PlayerTurnClock.vue:56-61` 已有「本次剩余／重连剩余」，但只出现在玩家时钟里；行动按钮组所在的 `GameBoard.vue` `lane="primary"` 门户内、`action-panel` 上方没有任何断线或超时说明，移动端因此完全没有提示。
- 改动：新增 `OperationDeadlineNotice.vue`，只读服务端已下发的 `rankedClock`（`receivedAtMs`／`operationRemainingMs`／`reconnectRemainingMs`／`connected`）做本地插值，**不新造截止时间、不发请求**；插入 `GameBoard.vue` 的 `lane="primary"` 门户、`action-panel` 之前，与按钮组同一 `!combat && !readOnly` 条件，桌面与移动端共用同一元素。文案三态：断线且尚可重连「连接中断，本次行动仍在计时（重连剩余 mm:ss）」；断线且重连用尽「连接中断且重连时间已用尽，本次行动将由服务器代为处理」；在线但本回合计时归零「本次行动已超时，服务器将代为处理」。
- 性能锁：该组件登记 1 个 1 s 本地时钟（`ops/performance-budgets.json` 的 `approvedIntervalModules`，purpose「本地行动超时提示显示」），与 `PlayerTurnClock.vue` 同类；未放宽其他任何预算。
- 回归：`check-mobile-action-dock.mjs` 新增 3 条断言——① 提示与行动面板同属 `lane="primary"` 门户且位于按钮组之前；② 只从既有快照派生（含 `operationRemainingMs`／`reconnectRemainingMs`／`receivedAtMs`，不含 `deadlineUtc`／`fetch(`）；③ 两种提示文案与 `data-ui-contract` 齐备。做过去掉「仍在计时」即红、恢复即绿的验证。
- 验证：`vue-tsc --noEmit` 通过；`check-mobile-action-dock.mjs` 通过；`scripts/verify-l12-change.ps1 -Level Focused` exit 0。
- 备注：服务端计时口径零改动（墙钟照旧，符合裁定）；移动端提示的浏览器级截图证据待部署后补；本条目与 `CLIENT-20261120-HEARTBEAT-PENDING-HINT`（`net.ts` 4 s 未确认提示）是互补关系，不重复覆盖。
- 回滚：删除该组件与插入行、撤回 `performance-budgets.json` 登记与三条断言即可；无协议、无存储、无数据影响。

## VIEWPORT-20261122-REPLAY-GEOMETRY-GATE｜回放被几何视口误判阻断（本地已验，未部署）

- 状态：local_verified_not_deployed
- 现象：1280×1024、1152×864、1024×768 的桌面窗口打开回放直接显示「请到电脑端查看回放」，切到 1600×900 立即恢复。
- 根因：`mobileViewport.ts` 的 `compactLandscape` strict 档把 4:3/5:4 低分桌面判成移动端（phone：`w≤1120 && h≤820 && r≥1.24`；tablet：`w≤1366 && 700≤h≤1060 && 1.18≤r≤1.50`），而 `isMobileDeviceExperience()` 只是布局分类的别名，回放门禁跟着一起误判。
- 同型扫描：`isMobileDeviceExperience()` 全仓仅 `ReplayPage.vue:38`、`MatchRecords.vue:22` 两处；`isMobileViewportExperience()` 供 GameBoard、`battleViewportLayout.ts`、`horizontalScrollArrows.ts` 使用——两个问题必须分开，混用即本缺陷。
- 改动（决策5＝A+C）：① A：strict 档 ratio 下限 1.24 / 1.18 → **1.30**，把 5:4 桌面（1280×1024；没有任何在售平板是 5:4）移出移动布局；4:3 桌面与 4:3 平板几何完全重合，1024×768 与 1152×864 保留移动布局（取舍已文档化）。② C：新增纯几何 `canRenderReplayCanvas(width, height) = width >= 1000 && height >= 700`，`isMobileDeviceExperience()` 改为 `!canRenderReplayCanvas(物理视口)`——回放问的是「这块视口能不能放回放画布」，与布局分类解耦，仍满足守卫「分类不得依赖设备身份」。
- 矩阵实测（复算同一公式，relaxed=false）：移动布局 1280×1024 Y→**N**、1024×768/1152×864 保持 Y；回放 1024×768、1152×864、1280×1024、1180×820、1080×810、1366×1024 由 N→**Y**；同时**收紧**原先的漏洞——390×844 竖屏手机与 820×1180 竖屏平板由 Y→**N**（旧逻辑不看竖屏，竟可进回放），844×390 手机横屏保持 N。
- 回归：`check-mobile-replay-block.mjs` 增两条断言（必须存在 `canRenderReplayCanvas`；回放门禁不得复用布局分类），该脚本 12 项全部通过；`vue-tsc --noEmit` 通过；production + testrun 双构建通过。
- 验证：Focused 门禁 exit 0；`npm run build` exit 0。
- 回滚：恢复 `compactLandscape` 两个 ratio 下限与 `isMobileDeviceExperience()` 原实现（复用 `isMobileViewportExperience()`）即可；不涉及协议、存储或数据。
- 未做：浏览器实机回归（`verify-deck-stale-tabs.mjs`、`verify-site-detail-reachability.mjs` 等 Playwright 脚本在本机缺依赖，见台账环境缺口记录）。

> **域信息基线（2026-11-22 实测）**：正式站是 `legion-12.com`（`/health` 返回 `serverVersion = c9b91fde…`）。
> 本文及登记表中出现的 `legion12.grand-umi.com`、`cards.legion12.grand-umi.com` 一律是**已下线的旧域历史记录**，
> 只用于还原当时的故障与处置，**不得据此执行任何操作或推断当前线上状态**。

## DECK-20261122-COPY-NULL-SECTIONS｜公开牌库复制到我的牌库全量失败（本地已验，未部署）

- 状态：local_verified_not_deployed
- 现象：线上可用性核验 107 次公开牌库「复制到我的牌库」全部失败，提示「牌库缓存卡牌字段或数量超出限制」。
- 根因：公开牌库视图 `L12AccountDeckView` 的 `BenchIds`/`AlternateArtSelections`/`AlternateArtCopies` 命中默认值 `null`（公开视图按既有契约不暴露发布者异画），序列化成 `"benchIds":null` 这类显式空值；客户端 `DeckLibraryPage.vue:566`、`PublicDeckDetailPage.vue:414` 裸展开服务端对象后进入 `decks.ts:460 normalizeSavedDeck` → `deckCacheCodec.ts:82`（及 `:99-100`）的 `!== undefined` 守卫把 `null` 当成数据，`validateCards(null)` 抛错。
- 同型扫描：客户端 `benchIds`/`alternateArtSelections`/`alternateArtCopies` 引用逐个核对，只有缓存编码器的空值守卫直接吃服务端对象；`L12DeckEditor` 与站点页多用 `?? []` 派生，不受影响。服务端 4 个 `L12AccountDeckView` 构造点（`L12PlatformStore.cs:2145`、`PublicDeckDetailQueries.cs:146`、`PublicDeckVersionQueries.cs:188`、`PublicDeckDetails.cs:228`）全部核对：公开/历史视图确实不带这几个值。
- 改动：① 客户端共享归一——`decks.ts normalizeSavedDeck` 把 8 个可选字段的 `null` 归一为「不存在」，远端同步、列表、复制三条路径共用同一漏斗；② 服务端 `L12AccountDeckView` 三个可空节补 `WhenWritingNull`，线上不再出现 `"x":null`。**未改**公开视图的异画语义：首轮按「传真实异画值」实现，被 `DeckDomainStorageTests.PublishedDecksPersistAlternateArtForPlayButPublicViewUsesOriginalArt` 打红（该契约要求公开视图为 null、异画只留在 `published_decks.*_json` 供对局使用），已回退。
- 回归：新增 `DeckViewWireShapeTests`（2 项：未持久化的节不落线、持久化的节仍序列化）；平台定向 `DeckDomainStorageTests` + `PublicDeck*` **186/186**；前端 `test-deck-cache-codec.mjs` 通过、`vue-tsc --noEmit` 通过。
- 验证：Focused 首轮 1 红（上述契约，3,173/3,174）→ 回退后定向 186/186；Batch 门禁结果见提交记录。
- 回滚：恢复 `normalizeSavedDeck` 与三个 `WhenWritingNull` 即可；不涉及协议版本、存储格式或数据迁移。
- 未做（决策6 待裁）：公开牌库本身不带备牌（`PublishedDeckRow` 无备牌列），复制出来的牌库也没有备牌；要带就得给公开牌库增列（与「尽量让存储更小」相反），不带则在界面上明示。

## PLATFORM-20261121-ALTART-ANIMATED-UPLOAD｜动态异画上传 413（已修复，待部署）

- 现象：后台上传 9.4 MiB 动画 WebP 作为异画素材，点击上传后按钮回弹且没有任何提示。线上 nginx 访问日志 `20/Nov/2026:22:16:28`、`22:17:33`、`22:20:28` 三次 `POST /api/admin/site/media` 全部 413（139 字节响应），同路径 `11:19:03` 的静态上传为 200。
- 根因：`20261120-webp-upload-hotfix` 只在存储层放开动态异画 16 MiB（`SiteMediaAnimatedCardArtMaxBytes`）并让前端把同一份动画文件原样提交为 desktop/mobile/thumbnail，但 HTTP 端点 `ReadRequiredFormFile` 仍按静态 5MB/5MB/(card-art?5MB:2MB) 读文件，desktop（9.4 MiB）在读取阶段即抛 `SiteMediaUploadTooLargeException` → 413，存储层从未被执行。前端把提示写在 `AdminPage` 底部 `notice`，长面板下不可见，因此表现为"无提示回弹"。
- 同型扫描：`ReadRequiredFormFile(form` 全仓仅此一处上传入口；`SiteMediaMaxAnimatedFrames` 仅存储层动画校验一处；`SiteMediaAnimatedCardArtMaxBytes` 原先只在存储层使用。
- 改动：端点按 `kind == "card-art"` 用 `SiteMediaAnimatedCardArtMaxBytes`（16 MiB）读取三个交付版本，静态异画仍由存储层按 5MB/5MB/2MB 复核；`SiteMediaMaxAnimatedFrames` 120 → 400（用户批准，16 MiB 与 15 秒上限不变）。
- 回归：`SiteContentHttpMutationsRejectPlayerTokensAndAcceptAdminPermission` 新增三段——238 帧 6 MiB 动画异画 HTTP 上传 200 且 `IsAnimated`、401 帧 400（提示含"400 帧"）、静态异画 6 MiB 交付版本仍 400（提示含"5MB"）。红基线：撤回端点改动后同一用例失败（200 vs 413）。
- 验证：红基线平台用例 1/57 失败；修复后该类 57/57 通过；平台项目全量结果见交接记录。
- 回滚：端点三处限额改回静态常量、帧数上限改回 120；不涉及协议、存储格式或既有素材。

## CLIENT-20261120-HEARTBEAT-PENDING-HINT｜心跳收紧与未确认操作提示（本地已验，未部署）

- 来源：《存储与卡顿最终优化方案》§4.3"静默掉线 + 输入锁"。在权威树复核时**推翻了其中一条前提**，见下。
- 已实现：
  - 心跳间隔 `25_000` → `10_000`（`startHeartbeat`）。容错仍是 2 次，因此最后一条入站消息后的判死窗口由 **75 s 收到约 30 s**——半开连接不再有 75 s 的"显示在线但点了没反应"。
  - 未确认操作提示：动作发出后 4 s 内没有对应响应，就在 `notice` 上给出"服务器响应较慢，上一步操作仍在等待确认…"；动作完成或被取消时自动撤掉（`armPendingActionNotice`／`clearPendingActionNotice`，5 个发送点全部接入）。
- **被推翻的前提（有证据，不得再照旧文档执行）**：原方案要求"断线无条件解锁"。权威树 `net.ts` 的关闭分支对**未协商 requestId** 的连接本来就在任何关闭码下取消（`if (!negotiatedRequestIds || [4001,4002,1008].includes(code)) cancelPendingAction()`）；对**已协商**的连接，保持待重放是既有契约——用例 `a negotiated action remains retryable across disconnect` 明确要求断线后 `pendingAction` 仍为 true，因为服务端按 requestId 幂等重放。抢先解锁会让玩家发出**第二个真实动作**，所以本批只加可见提示、不解锁。
- 回归：新增 `an unacknowledged action surfaces a wait hint instead of looking dead`（空闲不提示、4 s 内不提示、第 4 s 给出提示）。按新节拍更新 3 条固定时间的既有用例：半开连接判死由 `advance(75_000)` 改 `advance(30_000)`；"回应保持心跳"与"资源回退在线静默"两例改每 15 s 回应一次以维持在线稳态——三条均是节拍耦合，不是放宽断言。
- 验证：连接恢复契约 `51/51`（含新增 1 条）、UI 契约 `362` 项、`vue-tsc --noEmit` 通过。
- 验证（完整 Release，无部署）：规则 `8809/8809`、平台 `3155/3155`、前端合同与 production/testrun 双构建、服务端发布与归档全部通过；发布包 `artifacts/deploy/c1472e0f9f013f6e1a04431fd27a735b3f53bd4c/l12-release-c1472e0f9f013f6e1a04431fd27a735b3f53bd4c.json`。提交 `c1472e0f` 已非强制推送，远端 `ls-remote` 读回同 SHA。
- 未做：`ZoneMovementPresentationLayer` 的批量布局／锁内读 rect（方案 §4.2，属视觉风险项，需前后截图，另批处理）；界面置灰随该批一起做。
- 回滚：心跳改回 `25_000`、删除提示定时器与两处调用即可；无协议、无存储影响。

## SNAPSHOT-WIRE-20261120-FRAME-PATH｜全量帧短路与锁内编码（本地已验，未部署）

- 来源：《存储与卡顿最终优化方案》§4.4.1（三行纯浪费）与 §4.5（投影活引用撕裂），在权威树 `a7d94fdc` 复核仍成立；不是新的玩家反馈缺陷。
- 根因一（纯浪费）：`L12SnapshotWireCodec.PrepareSnapshot` 先 `JsonDocument.Parse(queued.FullPayload)` 再判 `ForceFullGameState`。我方回合、恢复边界与终局帧 100% 走全量分支，等于每帧白解析一次几十 KB 的载荷。
- 根因二（正确性）：`BroadcastGame` 产出的 gameState 载荷是对活权威对象的投影（`player.MoraleDeck`、`Library.FirstOrDefault()`、`Relic/ExtraRelics/Resolving`、`State.ActiveDisaster`、`PendingDefense`），而编码在出站循环 `SendManyAsync`（闸门已释放）才发生；客户端接受门槛是 `revision >=`，撕裂帧会覆盖一帧好帧，表现为单帧闪烁或卡牌回弹。
- 改动：
  - `L12SnapshotWireCodec.cs`：全量边界判定移到解析之前，全量帧不再读载荷；非法载荷仍在可增量路径上被 `InvalidDataException` 拒绝。
  - `L12RoomManager.cs`：`OutgoingMessage` 新增 `PreparedWire`（已物化字节，null 表示待编码）；新增 `MaterializeWirePayloads`，在 `BroadcastGame` 调用方仍持房间闸门时就对每个 gameState 载荷编码并按引用去重；`duration.websocket.serialize` 与 `bytes.websocket.full-payload` 指标名不变。
  - `L12WebSocketServer.cs`：新增 `SerializeForWire`，`SendManyAsync` 优先复用 `PreparedWire`，仅在无预备字节时才自行编码。
- 已知代价（有证据、非缺陷）：对已断开成员的消息现在也会被编码一次——原先出站循环在无连接时跳过该接收者，故这是新增的少量 CPU；同一次广播内按载荷引用去重，不按接收者重复。
- 回归：`ForcedFullFrameNeverParsesTheQueuedPayload`（强制全量送出非法 JSON 不抛、同一段载荷在可增量路径仍被拒）、`BroadcastMaterializesEveryGameStateFrameBeforeTheOutboundLoop`（真实房间广播后每个 gameState 消息都带字节且帧内容与投影一致）、`SenderUsesBytesAPreparedFrameAlreadyCarries`（载荷不可序列化时发送侧仍必须复用预备字节）。
- 验证：Focused 全量——规则 `8809/8809`（含新增 3 条）、平台 `3155/3155`（重跑）。首次平台运行有 1 条 `CardAnalyticsCacheIdentityTests` 在夹具删除 `matches.db` 时抛 `IOException`（另一进程占用），同用例在整项目重跑中通过，判为临时目录清理抖动、与本批无关；未放宽任何断言。
- 验证（完整 Release，无部署）：规则 `8809/8809`、平台 `3155/3155`、排空消费者、前端合同与 production/testrun 双构建、服务端发布与归档全部通过；发布包 `artifacts/deploy/d593cd703be67666df762b73ac25d1267aa26b44/l12-release-d593cd703be67666df762b73ac25d1267aa26b44.json`。提交 `d593cd70` 已非强制推送，远端 `ls-remote refs/heads/main` 读回同 SHA。
- 回滚：三处互相独立——恢复 `PrepareSnapshot` 的解析顺序、删除 `PreparedWire` 与 `MaterializeWirePayloads` 调用、`SendManyAsync` 回到统一编码即可；协议、字段与客户端均未改，无需数据迁移。

## PERF-20261120-STORAGE-PHASE-ATTRIBUTION｜保存路径四段埋点与进程指标归档 v3

- 背景：镜像退出保存写路径后，生产 6 小时窗口 155 次 `platform.operation.transactional-save` 平均 9602 ms，已埋点阶段合计 4523 ms（47%）；剩余 5079 ms 落在 `UpsertSnapshotCas` 的 118.7 MB blob 写、牌库域快照、排位广播同步与 FULL 提交 fsync，没有任何 phase 覆盖。本批只补观测，不改保存、提交或回滚语义。
- 改动：新增四个 duration 阶段 `platform.phase.deck-domain`、`.ranked-broadcast-sync`、`.snapshot-write`、`.sqlite-commit`，span 分别落在 `PersistDeckDomainSnapshot`、`SynchronizeRankedBroadcastObjectsForFullSave`、`UpsertSnapshotCas` 与 `transaction.Commit()`。新阶段只登记 duration 不登记 bytes：最坏构造窗口在 47 行时超出 8 KiB 单行归档预算（本批该用例实测失败），43 行仍在预算内。
- 格式契约：v2 归档用序号而非名字标识阶段（冻结 39 名），新增阶段会平移序号并让历史文件不可读。故 `CurrentVersion` 升 3，`PerformanceMetricWindow.V2FixedStageNames` 冻结原 39 名，v2 行按 39 校验、当前版本按 43 校验，历史 v2 文件继续可读。
- 回归：新增 `StoragePhaseAttributionTests.OrdinarySaveRecordsEveryStoragePhase`——一次普通保存后四个新阶段计数都必须增长（首建库走 `PersistInitialSnapshot` 不计入，故用例先建库再量），证明生产侧真的会产出这四个数，而不只是编译通过；新增 `ProcessMetricArchiveTests.HistoricalV2LinesKeepTheirFrozenThirtyNineOrdinals`（39 行 v2 必须接受、43 行冒充 v2 必须拒收）；`PlatformOperationMetricsTests` 补四段映射与 43 计数；窗口计数 39→43、归档版本断言 2→3、未知版本拒收改用 4。指标四类专项 74/74 通过。完整 Batch 门禁：规则 8806/8806、平台 3154/3154、0 失败 0 跳过；回执 `D:/GPT/Legion12/cache/primary/test-evidence/test-247fc1e3808a4ef981a814e2ac9de6a5/receipt.json`（规则）与 `test-ae2ee1bb84ea4e4f928bdffa62e61b10/receipt.json`（平台）。
- 状态：`local_verified_not_deployed`。线上归属结论要等一次生产窗口读到新的 `platform.phase.*` 阶段后再下，本批不报任何节省比例。

# CHECK-20261117-ALTERNATE-ART-WEBP-MIME｜异画 WebP 上传的浏览器 MIME 兼容

- 现象：异画上传选择 `.webp` 后，在部分 Windows/浏览器组合中仍被前端拒绝，无法进入上传流程。
- 根因：`MediaUploadField.vue` 只按 `File.type === image/webp` 判定格式；文件选择器返回空 MIME 或 `application/octet-stream` 时，合法 WebP 被误判为不支持，动态图 WebP 检测也不会运行。
- 修复：图片类型校验同时读取规范 MIME 与 `.jpg/.jpeg/.png/.webp/.avif` 扩展名；WebP 动画识别同样按 MIME 或扩展名进入。服务端仍按真实文件字节识别 WebP，未放宽安全边界。
- 回归：`check-ui-contracts.mjs` 增加 MIME/扩展名双重识别契约，`test-site-media-pagination.mjs` 通过；未能启动 `vue-tsc -b`，原因是当前 Windows 进程内存不足，未产生 TypeScript 错误证据。
- 状态：`local_fixed_not_deployed`。

# CHECK-20261117-THOR-FAITH-ZEALOT-HEALTH-GATE｜雷神索尔血量条件不能被信仰狂热者无视

- 核对问题：效果弃置〈信仰狂热者〉后，若我方主宰〈雷神索尔〉血量高于3，能否用信仰狂热者无视2士气消耗发动“血量不高于3”这条主宰效果。
- 规则结论：不能。〈我方主宰血量不高于3时〉是发动条件，不是可被信仰狂热者免除的消耗；信仰狂热者只能免除需要消耗士气的支付，不能改变血量门槛。
- 实现核对：雷神索尔的普通按钮可用性、普通发动提交以及信仰狂热者免费发动声明均检查 `player.Hp <= 3`；免费路径即使收到 `thorCharge` 选择，也会在入栈前拒绝，不扣士气、不写入本回合阿斯加德冲锋或“主宰不可回血”状态。
- 同类扫描：已检索 `L12ActiveAbilities`、`L12S2RemainingEffects`、`L12PostResolutionGeneratedEffects` 及信仰狂热者统一弃置触发入口；未发现把主宰条件误当作费用而放行的旁路。公共信仰选择仍保留固定卡面能力集合，但对公开可判定的索尔血量、目标、墓地对象和登场位置条件统一置灰并显示原因，提交时继续由后端条件守卫复验。
- 回归：新增 `S2FactionRegressionTests.FaithZealotDiscardedByEffectCannotBypassThorChargeHealthCondition` 与 `FaithZealotMasterAuditRegressionTests.PublicFaithChoiceDisablesKnownUnavailableOptionsWithoutFilteringTheFixedRoster`，覆盖效果弃置信仰狂热者后的索尔血量、梅杰德目标、瓦尔基里/洛基墓地对象、天照/须佐/众神之乡公开目标和荷鲁斯登场条件。相关专项共 108/108 通过；证据：`D:/GPT/Legion12/artifacts/bug-20261117-faith-public-gates/test-09902a788f8241ed918c6edefc2b813c/pass-proof.trx`。
- 状态：`rule_correct_checked`，无产品逻辑修复、未部署。

## CHECK-20261117-HORUS-FAITH-ZEALOT-FIELD-DISCARD｜荷鲁斯弃置战场信仰狂热者不触发其弃置效果

- 核对问题：荷鲁斯发动效果时将战场上的〈信仰狂热者〉作为费用弃置，是否会让信仰狂热者再发动荷鲁斯效果。
- 规则结论：不会触发。〈信仰狂热者〉卡面只覆盖“从牌库弃置”或“因效果从手牌弃置”；荷鲁斯弃置战场军团属于战场费用弃置，不满足触发区域，不能再发动信仰狂热者效果。荷鲁斯本次复苏效果仍正常结算。
- 实现核对：`NotifyCardsDiscarded` 只接受 `originZone == "library"`，或 `originZone == "hand" && causedByEffect`；荷鲁斯通过 `RemoveFromField(..., leaveKind: Discard)` 处理战场费用，没有调用信仰狂热者弃置触发入口。全量检索信仰狂热者弃置入口、荷鲁斯费用支付及同类手牌／牌库／战场弃置路径，未发现绕过来源区判定的分支。
- 回归：新增 `HorusActiveLifecycleTests.HorusDiscardingFaithZealotFromTheFieldDoesNotTriggerItsHandOrLibraryDiscardAbility`，并联跑荷鲁斯生命周期、效果弃置触发、冒号费用弃置三组场景，共 10/10 通过。证据：`D:/GPT/Legion12/artifacts/bug-20261117-horus-faith-check/focused/test-9d64972a353842bc8f3c1c4cbca8b879/pass-proof.trx`。
- 状态：当前行为规则正确，无需产品修复；线上反馈不作 Bug 关闭写入，仅保留本地核对证据。

## FIX-20261116-MOBILE-FIELD-ACTION-HITBOX｜移动端场上主动效果按钮与结束回合分离

- 反馈：`BUG-20261112-1749ac85` 指出手机版使用须佐之男将草薙剑置入场上后，发动草薙剑效果的按钮夹在移动与结束回合附近，点击区域过小，容易误触结束回合。
- 根因：所有场上卡牌动作共用 `.card-context-actions` 的通用网格规则；主动效果与试炼没有单独的动作身份和优先级，依赖最后子项补位，多个动作时无法稳定保证主动效果位于动作组底部、与结束回合保持清晰边界。
- 修改：在 `PlayerMat` 为所有场上卡牌的“发动”和“试炼”按钮增加统一动作标记；移动端动作停靠区对 `field-actions` 改为单列流布局，主动效果／试炼统一排到动作组底部，所有按钮固定为至少44px、宽度铺满动作栏并保留触控间隔。移动、进攻、骑兵位移等其他卡牌动作沿同一容器继续复用，不新增卡牌分支或独立组件。
- 同类扫描：检索 `BattleDockPortal lane="context"`、`card-context-actions`、`field-actions`、`modalAbilities`、`canTrial`、移动／进攻／骑兵位移动作及 `MobileBattleDock.css` 的所有移动端按钮规则；覆盖手牌打出、场上进攻、移动、免费位移、骑兵位移、主动效果、试炼、提示选择与结束回合，未发现其他绕过统一动作停靠区的同类场上操作入口。
- 回归：`check-mobile-action-dock.mjs`、`check-mobile-responsive-layouts.mjs` 通过；真实浏览器 `verify-mobile-action-dock.mjs` 在 844×390、780×360、740×360、667×375、915×412、932×430、1024×600、1024×768、800×600、667×320 及安全区／缩放场景通过，最多动作场景确认主动效果按钮实际高度不低于44px、位于结束回合上方且全点位可命中；隔离到受管 D 盘临时配置的 `vue-tsc` 前端类型检查通过。截图：`D:/GPT/Legion12/artifacts/bug-20261116-mobile-action-dock/browser/844x390-maximum-actions.png`；完整回执：`D:/GPT/Legion12/artifacts/bug-20261116-mobile-action-dock/browser/manifest.json`。
- 状态：当前源已修复并通过本地移动端回归；尚未部署测试服，线上 Bug 保持未关闭。

## FIX-20261114-ANDERSTORP-RELIC-ZONE-LIFECYCLE｜安德华拉诺特按当前圣物区持续生效

- 反馈：〈安德华拉诺特〉即使不是开局从牌库置入，只要后来进入圣物区，也应持续生效：我方回合结束时将手牌弃置至不高于6张，且我方不能从手牌打出圣物。
- 根因：手牌打出限制已经通过结构化规则读取当前圣物区，但回合结束弃牌只检查主圣物槽 `Relic`，没有复用“圣物区包含主槽与额外圣物”的统一区域判定；因此额外圣物存储或非开局入场路径可能漏掉回合结束限制。
- 修改：新增 `L12StructuredCardRules.RelicZoneCards/HasRelicInRelicZone`，把主圣物槽与 `ExtraRelics` 统一视为当前圣物区；手牌打出限制和回合结束弃牌均从该入口读取。开局置入仍只影响起始手牌数量，卡牌后来从手牌或效果进入圣物区时不再依赖开局标记。
- 同类扫描：检索 `S02-0305`、`Relic`、`ExtraRelics`、`HandPlayBlockReason`、回合结束弃牌和圣物置入入口；已覆盖直接打出、开局可选置入、效果置入、主圣物槽、额外圣物存储、快照展示与权威提交，未发现仍按“是否开局置入”判断的同类分支。
- 回归：`AnderstorpDamageFloorLifecycleProfileTests.AnderstorpEndTurnRestrictionStartsWhenTheRelicIsPlayedFromHand` 验证非开局从手牌打出后在回合结束触发弃牌提示；`AnderstorpDamageFloorLifecycleProfileTests.AnderstorpEndTurnRestrictionAlsoObservesTheExtraRelicStorage` 验证额外圣物存储；对应类 3/3、手牌打出限制类 10/10 通过。证据：`D:/GPT/Legion12/artifacts/bug-20261114-anderstorp-relic-zone/focused/test-e2385416fec0446baeee83f21f51ebe8/pass-proof.trx`、`D:/GPT/Legion12/artifacts/bug-20261114-anderstorp-relic-zone/hand-play/test-84f1107c95544fcc980403b4211a9827/pass-proof.trx`。
- 状态：当前源已修复并通过本地回归；尚未部署测试服，线上状态不提前关闭。

## FIX-20261114-HEAVEN-EARTH-PUBLIC-LIBRARY-INFO｜天地异变期间抽牌与牌库顶查看公开

- 反馈：〈天地异变〉生效期间，抽到的牌以及查看牌库顶／牌库顶多张牌的卡面应当属于公开信息；原实现只公开翻转后的牌库顶快照，普通抽牌仍按隐藏信息处理，牌库顶查看提示也默认仅控制者可见。
- 修改：在 `L12ActiveDisasterRules` 增加统一的天地异变牌库信息公开判定；`Draw` 在该天灾期间为每张抽牌生成公开 `reveal` 事件；所有携带 `displayCardIds` 的牌库顶查看提示自动将对应牌公开并取消私有提示；牌库整理的回库身份事实同步沿用该判定。其他天灾、手牌和墓地私有信息保持原有可见性。
- 同类扫描：检索 `Draw`、`Library.Take/FirstOrDefault`、`displayCardIds`、牌库整理提示及牌库顶展示事件；已有明确 `reveal` 呈现的卡效保持原路径，新增逻辑覆盖统一抽牌出口和统一提示出口。
- 回归：`DisasterContinuousRuleLifecycleProfileTests.HeavenEarthChangePublishesDrawnCardsAndInspectedLibraryTop` 验证双方玩家与观战者均收到抽牌和牌库顶查看的公开卡面；受影响持续天灾类 13/13 通过，后端编译 0 警告、0 错误。证据：`D:/GPT/Legion12/artifacts/bug-20261114-heaven-earth-public/class-evidence/test-b17d28948304409aa1cb1f7f5cf4dfd6/pass-proof.trx`。
- 状态：当前源已修复并通过本地回归；尚未部署测试服，线上状态不提前关闭。

## FIX-20261111-DECK-COVER-CAPABILITY-V2｜代表卡摘要缺失

- 现象与根因：用户测试服截图只有主宰横幅。客户端 `getRepresentativeDeckRequestHeaders` 发送精确能力 `2`，共享 `L12DeckCoverCapability.IsEnabled` 仅接受 `1`；薄摘要没有正文卡号，省略 `coverCardIds` 后无法在封面本地推导。
- 同类扫描：检索能力头、`IsEnabled` 与 `coverCardIds` 消费者；本人摘要和公开摘要都使用该共享谓词。仅增加精确单值 `2`，保留 `1`、无协商省略、非法／重复头拒绝、账号隔离与正文不展开，不改变手动或自动代表卡选择规则。
- 具名保护：`DeckCoverSelectionTests.CoverCapabilityRequiresOneExactSupportedHeader` 与 `DeckSummaryHttpTests.NewPrivateReadRoutesUseCurrentOwnerWithoutExpandingOtherBodies` 的 `2` 分支。完整候选 `f8ee9cde` 规则 8782、平台 3148 及全部 Release 阶段通过。
- 状态：`e3788aed` 修复、`f8ee9cde` 发布账本已进入测试服；真实公开摘要在头 `1`／`2` 下均 10/10 含代表卡。本轮浏览器桥接超时，用户登录页面的视觉核验仍待验；不关闭线上反馈、不宣称正式服已修复。唯一回执为 `artifacts/test-release-20261111-representative-fix-final/release-session-summary.json`。

## BUG-CLOSEOUT-20261108-ONLINE-BATCH｜当前线上整批对账

- 通过固定指纹 SSH 在服务器内部加载既有隔离管理员环境，只读读取 `/api/admin/bugs/query`：运行版本 `eceb6c27d826328b28a24b4e92c615b25f11ac42`，平台版本 `64507`，Bug 总数 955，初始非终态 14 条。
## BATTLE-UI-20261123｜手机对局抽屉可退出性、提示用词与验收夹具盲区（未部署）

- 根因 A（**玩家可卡死**）：`.mobile-record-overlay` / `.mobile-morale-overlay` 是浮在战场上的卡片，只提供「最小化/关闭」两个按钮；没有 Escape、没有点击外部关闭。任一坐标问题或按钮被遮挡，手机玩家就没有返回战场的路径。
- 根因 B（**验收盲区**）：`capture-current-battle-acceptance.mjs` 的预览 target 未带 `canvas=1`，因此 `html[data-l12-viewport] #l12-landscape-teleports …` 这一整层抽屉/宿主导则在视觉验收里**从未生效**；且 `.mobile-record-overlay` 只做 `waitFor` 不做边界断言。可移植的宿主元素已在 `scripts/lib/battlePreviewDocument.mjs`，缺的是激活与断言。
- 根因 C（**用词分叉**）：同一个规则层 `skip` 在 `PromptOverlay.vue` 两处仍写作『不加入手牌』『不选择』，与战场确认条的『不发动』不一致。
- 根因 D（**触控下限**）：`.prompt-minimize` 为 32×27，低于 32×32 的手机可点下限。

- 改动：
  - `src/l12/game/GameBoard.vue`：新增 `closeCompactDrawers / onCompactDrawerKeydown / onCompactDrawerPointerDown`，三个紧凑抽屉（对局记录、士气选择、内联提示信息）共用一条关闭路径；`onMounted` 注册、`onBeforeUnmount` 释放；外部点击排除抽屉本体与三个恢复入口。
  - `src/l12/game/PromptOverlay.vue`：skip 用词统一为『不发动』（2 处）；`.prompt-minimize` 改为 36×32 且 `box-sizing:border-box`。
  - `scripts/capture-current-battle-acceptance.mjs`：target 增加 `canvas=1`；对 `.mobile-record-overlay` 调用既有 `assertSafeDialog`。
  - `scripts/check-battle-compact-drawers.mjs`（新）：断言 ①Esc 处理器注册+释放+共用关闭路径，②skip 用词唯一，③`.prompt-minimize` ≥32×32，④预览文档保留 Teleport 宿主，⑤验收 target 带 `canvas=1` 且断言记录抽屉边界。已接入 `npm run check:ui-contracts`。

- 验证（本分支 `codex/battle-ui-overlay-fixes`，基于 `origin/main d0c6b199`）：`npm run check:ui-contracts` 退出码 0（含新守卫）；`vue-tsc -b` 0；`vite build` 0。浏览器实测（844×390，`canvas=1`）：记录抽屉 `insideViewport=true`、`headerInside=true`、`closedByEscape=true`；士气抽屉 17 个按钮 17 个在视口内；宿主 `z-index` 读数 100000（本次未改动层级，见下）。
- 明确未做（记录在案）：宿主 `z-index:100000` 与页面级 `.toast(30)/.game-over(40)` 的相对层级未改动——该层级与 `--l12-battle-fixed-controls-z`、`BattleOverlayPortal` 的移动端停靠机制耦合，改动需要独立的层级专项与截图矩阵，不在本批范围。
- 回滚：删除新增的三个函数与两处监听、恢复 2 处文案与 `.prompt-minimize` 尺寸、移除 target 的 `canvas=1` 与记录抽屉断言即可；新守卫随改动一起清除。
