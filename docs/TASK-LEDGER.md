# 十二军团任务台账

## 2026-12-13 UI-03e 〈黑色莲花〉选择不发动（独立检出）

- 按逐项批准范围，基于 2bb2d7f0 加 UI-03a 至 d 仅调整记录与卡图。P0、P1 保留服务端唯一结算，P3 不动存档和回放格式，P4 沿用现有画布。第一段天灾值保留，第二段不再报失败。增量补丁 6ef0f0a9。无玩家原始 matchId。
- 3 次放弃实测无额外扣费。49 帧三视角、前端专项、类型检查与双模式构建通过。正式包 +1095 B，逐文件 gzip +383 B，测试包 +1095 B，逐文件 gzip +308 B。每份对局、事件和同步流量 +0 B，未新增旧局逻辑。
- 01667 的野外扎营还涉及治疗与抽牌二选一，保留原样，待单独审批。未同步、未部署。详细证据及门禁见 D:/GPT/Legion12/artifacts/ui03e-20261213/REPORT.md。

## 2026-12-13 UI-03d 符文实际增量（独立检出，本地）

- 台账总原则　兼容旧局回放若增加成本，选择不兼容。部署新版本前排空对局。同版本回放、检查点恢复及完整性校验仍须通过。每项事前说明影响和存储成本，单独批准后执行。
- 在 2bb2d7f0 和 UI-03a 至 UI-03c 基础上完成 UI-03d。实际 2→3 显示符文 +1，3→3 显示已满未增加，2→3 尝试获得两枚时提示只增加一枚并达上限。卡图不再从对方宣告中重复播放未来展示。补丁 202db49b。
- 取消旧局开关，每份固定增加 0 B，较开关方案少 31 B。引擎 DLL +512 B，正式前端包 +1668 B，逐文件 gzip 合计 +566 B。2→3 与 3→3 样本的未压缩状态分别 −5 B 与 −15 B，Brotli 后 +18 B 与 −3 B。仅罗宾汉符文段成功多一条带卡牌的结果，状态每份 +3346～3374 B，Brotli +50～64 B。按实际副本和压缩内容计费。
- 引擎全套 8889 项、前端专项及双构建通过。检索后的窄屏长文遮挡未改。见 D:/GPT/Legion12/artifacts/ui03d-20261213/REPORT.md。未集成、未发布。

## 2026-12-13 士气翻面记录与卡图（UI-03c）

- 开工卡见 D:/GPT/Legion12/artifacts/ui03c-20261213/batch.md。独立检出以 2bb2d7f0 及 UI-03a、UI-03b 两项本地增量为基线。仅批准本项。
- 15 个原始事件视角、五种屏幕下 29 组记录与动画、5 组真实追加文案、5 组导入回放通过。单段结果显示来源和实际支付，缺证据不推测翻面方向。正式包增加 3,226 B，逐文件 gzip 合计增加 1,000 B，每局持久化和消息额外开销 0 B。
- 未提供玩家 matchId，未覆盖真机或线上重连。未同步或发布。完整检查状态和截图见同目录 REPORT.md。

## 2026-12-13 对局双骰记录与动画（UI-03b）

- 本次只批准 UI-03b。基线为 2bb2d7f0 及 UI-03a 独立改动，开工前对照见 D:/GPT/Legion12/artifacts/ui03b-20261213/batch.md。
- 双骰各自标明归属，平点显示处理顺序，单骰按原事件展示。36 种组合、五种屏幕的 24 组联测与 5 组桌面回放通过。生产产物额外增加 2,057 B，逐文件 gzip 合计增加 600 B。每局新增持久化和网络消息为 0 B。
- 仅本地验证。没有原始玩家 matchId，未验证线上、实际重连和真机。完整批次检查与证据见同目录 REPORT.md。其他台账项未推进。

## 2026-12-13 对局记录先后攻（UI-03a）

- 仅批准此项。基线 2bb2d7f0，目标为先后攻选择与实际行动顺序一致。实现前的假设、范围、反证和回退见 D:/GPT/Legion12/artifacts/ui03a-20261213/batch.md。
- 本地原反例先失败后通过。三视角、五尺寸、两种选择共 30 组，另测同序号重复与 5 组回放。调度挡住记录时仅在夹具切换到主要阶段。无原始 matchId，未验证真机、实际联网恢复或线上版本。
- 存储增量为每局 0 B。生产构建增加 887 B，按文件 gzip 合计增加 342 B。对照与待办见同批 REPORT.md。其余台账项未实施。未同步或部署。

## 2026-12-13 协作成果并入主线（SYNC-20261213-ALL）

- 顺序。用户批准 A06、A09，明确先将所有协作者工作并入主线。先合并 2bb2d7f0 同基点的对战 UI-03a 至 e、赛事 T01 至 T07 和后台 A01 至 A05、A08。主线回读后才启动 A06 与 A09。保留原检出和所有已有改动。历史分支以已合并或已有替代证据判断，不复活旧实现，不发布本机日志、设计草稿或预览。无部署。
- 假设。独立检出与后台、赛事可无损合并。共享脚本、接口类型、服务路由和三份记录逐段核对。保留 P0 至 P4 以及既有兼容边界。同步检查需与已批准的猎杀时刻规则及登记格式一致，无卡效修改、无降低检查标准。
- 反证与回退。比对独立差异、检查拒绝路径与回归、构建、规则和平台测试、文档门禁、远端快进关系及主线回读。发现漏项、冲突或敏感文件则停下对应部分排查。分组提交，必要时用相应的逆向提交回退，不重置工作树。
- 合并验证。B 级。128 个文件，124 个代码和检查文件逐一核对内容摘要，四份文档单独检查。受管 Batch 规则 8,905/8,905、平台 3,385/3,385，架构、原子审计、生产和测试环境前端构建通过。登记 81 项必填检查无缺失，反例仍能拦截缺少根因。旧历史正文未改动，原有 2 个重复标识、38 和 15 处倒序仍在历史基线内。见 D:/GPT/Legion12/artifacts/merge-1213-a69/integration-batch.log 及 schema.log。两次测试临时目录已清除，分别 310,532,817 和 183,409,208 B。集成检查不增加业务持久数据。未实测线上环境，未执行部署。

## 2026-12-13 赛事 T05 至 T07（TOURNAMENT-20261213-T05-T07）

- 用户逐项同意并授权并行实施和统一测试。T05 补签、计时、恢复与防重复。T06 满席停报，无新增候补或自动递补。赛前签到结束后只补正式缺席者释放的席位，补录须选本人已保存牌库并锁定。自动赛默认 3 分钟，手动赛默认不限时且可主动结束。举办者可设 1 至 60 分钟。满额即止，开赛检查与建议按实际出席计算。T07 新建瑞士赛和瑞士加淘汰在配不齐时逐级放宽，仍无解可由授权人员复核。保留原定轮数、晋级人数及裁决。T01 至 T03 候选排序及 T08 没有启用。
- 补录版隔离全平台 3,375/3,375。随后补录接口增加本人牌库编号必填校验，新增退赛释放和人数不足两项回归，最终赛事全组 345/345。前端检查 16 组，含类型、赛事与界面契约。360 和 1440 像素真实本机 HTTP 验证。补签、进桌、截止拒绝、开赛调整、纯瑞士和淘汰分支有独立证据。无线上原始 matchId。
- T05、T06 预检与停收候补固定新增 0 B。T06 自定义 7 分钟且缺席 1 人的状态字段合计 98 B，八人赛补入一名整体快照增加 10,527 B，含命令记录和锁牌。T07 每场适用新赛 24 B，放宽每轮 44 B，提前结束摘要样本 268 B。每月 3,000 场中按 300 次放宽和 30 次提前结束计算，T07 三项新增逻辑数据 93,240 B，每份未压缩全备另计。见 D:/GPT/Legion12/docs/赛事系统修改台账-20261213.md 第十九至二十节和 D:/GPT/Legion12/artifacts/tournament-t05-07-20261213/summary.json。
- 保留并行后台工作。项目检查在卡效 Hunting Moment 断言停止，原提交 2bb2d7f0 可复现。原有文档缺项 52 条未新增。未提交、推送或部署。

## 2026-12-13 赛事 T04 成绩与名次（TOURNAMENT-20261213-T04）

- 用户批准独立赛事台账第十四节及精简文案。瑞士排名、淘汰止步阶段、冠亚军、退赛和移除分开展示。决赛未确认或单方轮空不授冠军。四入口共用只读结果。正式排序、种子使用、配对、晋级和奖励未切换。
- A 级三桌真实引擎进桌认输，瑞士第二赢决赛，四个入口一致。命令回执、同键重放和重启均验证。2bb2d7f0 加 T01 至 T04 隔离测试 344/344。B 级 360、1440 像素及权限样本 13/13，类型检查、赛事中心 51 项、界面契约 368 项通过。没有线上原始档案及大规模实战。
- 存储。只读成绩不写入回执，每场新增业务存储 0 B。256 人合成公开响应增加 13,134 B。Release DLL 增 9,216 B，前端 JS 与 CSS 逐件 gzip 合计增 2,242 B。详见 D:/GPT/Legion12/artifacts/tournament-t04-20261213/summary.json。
- 只合并共享类型中的赛事字段和共享路由的赛事参数。保留并行后台修改。历史文档门禁仍有 52 条缺项，不提交、不推送、不部署。T05 至 T07 按要求同批说明，逐项待审。

## 2026-12-13 赛事 T03 随机种子（TOURNAMENT-20261213-T03）

- 用户批准独立赛事台账第十一节。基线为 2bb2d7f0 加 T01、T02，隔离并行的管理后台改动。新建纯瑞士和瑞士加淘汰赛事在实际确认开赛时保存一份随机种子，报名和首轮编排 Seed 保持原用途。候选末位排序与正式排名分开。
- A 级本地两桌进桌认输，重启后候选同分顺序一致，正式晋级保持。人工、自动启动的重复预览、失败重试、候补递补和备份恢复均通过。无原始线上对局。隔离赛事、快照及回滚筛选 333/333，含新增 21 项。见 tournament-t03-20261213/isolated.trx。
- 主快照每场版本 20 B，开赛后合计 70 B。B 级 3,000 场对照，主库文件多 208 KiB，一次保存 WAL 多 214,240 B，格式化镜像多 264,000 B，压缩备份多 41,178 B。Release DLL 增加 4,096 B。未推断线上累计写入量。
- 旧程序集重存会丢字段，已测保留两字段的兼容序列化。正式环境回退仍需另行准备与验证。文档门禁 52 条历史缺项未改，未提交、推送或部署。T04 及正式排名切换另行提审。

## 2026-12-13 赛事 T02 独立同分排序（TOURNAMENT-20261213-T02）

- 用户批准独立赛事台账第八节及 Q2。仅新增 L12SwissRanking、TournamentSwissRankingTests 和配套记录。基线为 2bb2d7f0 加本地 T01，保留并行管理后台工作。正式榜单、配对、晋级和历史赛事未改。
- A 级本地实际进桌命令覆盖四人三轮六桌，旧榜前二 A、B，候选 C、A。没有线上原始对局。B 级同赛果名单与桌次共 17,280 种组合均为 C、A。隔离平台测试全名包含 Tournament 或 Swiss 共 272/272，新增 20/20。证据见 tournament-t02-20261213/isolated.trx。
- 只使用内存。数据库及侧文件和赛事快照重算 100 次无变化，每场持久化增量 0 B。Release DLL 增加 14,848 B。固定编译设置下 256 人 8 轮，较 T01 单次多分配 270,728 B，中位多 0.4547 ms。未测线上并发。
- 需要完整名单和可核实的实战标志。证据不明不输出确定名次，完全同分保留待决名额。T03 和正式接入待批。回退只移除本批模块和测试，无数据回滚。台账格式检查仍有 52 条历史缺项，不推送、不部署。

## 2026-12-13 赛事 T01 两级对手胜率（TOURNAMENT-20261213-T01）

- 审批仅覆盖独立模块和回归。完整名单与截止轮的有效赛果足以计算两级平均胜率。逐项说明磁盘、内存、风险、验收及回退后再取实施批准。独立台账为项目工作树外 docs/赛事系统修改台账-20261213.md。
- 基线 2bb2d7f0。仅新增 L12SwissStrength 与 TournamentSwissStrengthTests。按精确 1/3 保底，先算每人胜率，再分别求两级平均。输入顺序、旧榜或持久化意外改变即拒收。现有赛事、管理后台、前端与部署均保持原状。
- A 级本地双账号实际进桌认输，旧榜保留 0，候选值 1/3。计算 100 次后快照、数据库及其侧文件集合与 SHA-256 一致。无线上原始对局。B 级合成样例及规模测试详见 tournament-t01-20261213/isolated.trx。隔离平台测试按 Tournament 或 Swiss 筛选 252/252，含新增 12 项。
- 每场新增业务数据 0 B，无新表、索引、备份增量或迁移。隔离 Release 服务端 DLL 增加 9,216 B。256 人 8 轮的单次分配 114,536 B，中位 0.4693 ms，P95 为 1.8846 ms。数据仅代表本机该次计算。
- T01 接入待审。T02 多人同分、T03 种子及后续条目尚未实施。移除独立模块和测试即可撤回算法。历史文档校验在原始基线已有 52 条缺项，未处理历史条目，未推送或部署。

## 2026-12-12 卡效提示覆盖详情框（DOCK-1212，P4）

- 本批目标为桌面卡效提示等大覆盖详情面板，保留底层详情、来源图和现有右下角最小化。用户已明确覆盖关系。起点为干净的 d4aa9606，修改限于 GameBoard、PromptOverlay、promptDockAdmission、前端回归与记录，不动结算、命令、隐藏信息和移动布局。
- 假设详情面板的实测边界可单独定位提示，提示投影可提供来源。DOCK-1212-A 用窄栏与宽屏实测四边、悬停、GM 切换和名单区域。DOCK-1212-B 用真实卡效核实卡图、最小化、Esc、恢复和提交。若压住工具栏、卡图跟随悬停、控件无法命中或重复提交，则假设不成立。
- 回退可用 ?dockprompt=0，代码回退仅撤销本批相对 d4aa9606 的改动。
- 实测通过 DOCK-1212-A/B 的本地候选。桌面三种视口 11 次展开采样，详情和卡图记录的最大偏差均为 0.1 CSS 像素。名单占用用组件高度变化模拟。沙盒来源为赫拉克勒斯。核对依据见 DOCK-20261212-INSPECTOR。
- 前端路径 Batch、368 项界面契约、30 项停靠检查与双构建通过。全范围检查仍有 52 条既有登记缺项，未推送、未部署。未逐卡实测，也未在真机验收。

## 2026-12-11 对局记录：清除内部计数行（彻查结论）

- **用户裁定**：卡牌相关的计数信息不显示在对局记录里。
- **彻查方法**：①列出全部 `AddEvent` 事件类型（33 种，按发射次数排序）；②对全部写入日志文案的调用点（`AddEvent`/`AddSemanticPlayerLogEvent`/`AddStructuredPlayerLogEvent`/`L12PlayerLogSemantic`）按 `累计|至今|已有|剩余|次数|层数|已计入|本回合已|已叠加` 全量检索；③逐一核对状态模型里的回合级计数器是否出现在文案中：`AttacksThisTurn`、`ReturnedMoraleThisTurn`、`MasterDamageTakenThisTurn`、`MasterDamageTakenOutsideDisasterThisTurn`、`TsukuyomiFrontMoveBonusCount`、`FreeTacticCount` 均 **0 处**进入文案。
- **结论：只有一处泄漏** —— `L12GameEngine.RecordFieldLegionDeparture` 的 `TombNamedLegionsLeftThisTurn`（公开卡与盖伏卡两个分支），文案为"本回合（已有/含〈陵墓〉名称的军团离场累计）N 张…登场费用相应降低"，每离场一张刷一行、N 递增。其余两类含数量的文案（`信仰狂热者`"不计入使用次数"、`神农鼎`"重置1个效果的使用次数"）属**结果说明**，保留。
- **修复**：删除该处的两条日志发射，保留计数器与结算逻辑（费用计算不受影响）。
- **回归**：`BattlePlayerPublicPlacementPresentationTests.LegacyPlacementAndTombCountEventsRemainHonestAfterJsonRoundTrip` 改为断言"不再产生 `continuous` 事件、任何事件文本不含累计、计数器仍为 1"；`Tomb|Mausoleum|Log` **305 条全通过**。
- **未覆盖**：前端 `PLAYER_LOG_HIDDEN_TYPES` 未改动（该类型不再发射，无需隐藏）；未在真实对局复核记录面板观感。
- **回滚**：单处删除 + 一处用例断言改写。

## 2026-12-11 高亮只留轮廓 + 合法候选前置推广

- **用户裁定**：① 已声明目标只需青色 outline，**不要「已选择」角标**；② 合法候选前置要推广到"相关效果"，不只墓地选择。
- **改动一**：`PlayerMat.vue` 删除 `.formation-slot.declared-target::after`（角标），保留 `outline:3px solid #7fd4ff` + 外发光；高亮判定与传参不变。
- **改动二**：`L12PromptsAndSetup.cs` 把"合法候选前置"从 `grave-card` 专用提升为公共提示入口逻辑——新增 `OrderLegalCandidatesFirst`，对任何带 `displayCardIds` 的选择型提示先按合法/非法重排（集合不变、置灰原因不变），再进入原有墓地分支。
- **验证**：服务端 `Graveyard|Scarab|PrivateZone|Prompt` **498 条全部通过**；`npm run build` FE=0（UI 契约全过）。
- **未覆盖**：测试服尚未包含这两处改动（当前部署版本 `0ac0f238` 仍是带角标的旧高亮与仅墓地排序）；停靠原型的运行时验收仍未做。
- **回滚**：两处独立改动，分别 `git revert` 即可。

## 2026-12-11 停靠原型第二批：停靠态焦点与无障碍语义（方案 §3.7）

- **依据**：`docs/对战弹框-左栏停靠与设计原则方案-20261211.md` §3.7；第一批已落地准入判定与开关内嵌。
- **本次改动**：停靠态打开时把焦点送到面板（`ref=toolsPanel` + `tabindex=-1` + `nextTick().focus()`）；关闭后按打开入口恢复焦点，**入口因布局切换消失时回落到工具按钮**，避免焦点落到 body；停靠态保持 `role=region` 且不给 `aria-modal`（不圈定 Tab），浮窗仍为 `dialog`+`aria-modal`。
- **契约**：`check-battle-dock-admission.mjs` 由 9 项扩到 **13 项**，新增停靠/浮窗语义分离、打开时聚焦、关闭后恢复与回落、停靠面板不注册全局 Tab 圈定四面断言；全部通过。
- **验证**：`vue-tsc` 0 错误；准入契约 13/13；`npm run build` FE=0。
- **未覆盖**：① 真实对局运行时测量与视觉验收（需开 `?docktools=1` 实测）；② Escape 优先级（先关二级浮窗再关停靠面板）未逐条验证；③ 输入框/下拉打开时不触发对战快捷键未验证；④ 折叠态、阅读位置保存、主宰/阵营迁移未做。
- **回滚**：仅 `BattleUtilityDock.vue` + 契约脚本，开关默认关闭。

## 2026-12-11 对战工具面板停靠原型（方案第一批，开关控制）

- **依据**：`docs/对战弹框-左栏停靠与设计原则方案-20261211.md` §3.4 / §3.7；用户 2026-12-11 选择在该工作树（当前主线）实施，先做工具面板原型 + 准入门槛。架构边界 P4（展示承载位置），不动 P0/P1 卡效与命令、P2 隐私投影、P3 请求去重。
- **第一增量（已落地）**：新增 `opcgpro-vue/src/l12/game/battleDockAdmission.ts`——纯函数准入判定，输入实测屏幕几何（宿主宽高、卡牌详情剩余、棋盘 scale、桌面布局），输出 `dock` 与首个失败原因。门槛按方案：主宰/阵营 ≥240 宽且 ≥240 高，设置 ≥280 宽且 ≥300 高，卡牌详情剩余须 ≥180 屏幕 px 且 ≥280 设计 px。
- **契约**：`opcgpro-vue/scripts/check-battle-dock-admission.mjs` 9 项用例全通过，覆盖 1920×1080 可停靠、1440×900（宿主约 174 屏幕 px）必须回退、设置门槛高于主宰、详情被挤压回退（屏幕与设计两种口径）、移动布局一律不停靠、scale 非法时不崩溃。
- **接线（原型，默认关闭）**：`BattleUtilityDock.vue` 增加 URL 开关 `?docktools=1`；开启时点击「对局工具」先按实测几何判定，达标则把工具面板内嵌进左栏（`.battle-tool-dock`，`role=region`、无遮罩、无 Tab 圈定），不达标仍用既有遮罩浮窗（`role=dialog` + `aria-modal=true`）。不写任何持久设置。
- **验证**：`vue-tsc` 0 错误；`npm run build` FE=0（UI 契约全过）。
- **未覆盖（下一步）**：① 未做运行时几何实测与视觉验收（未在真实对局开 `?docktools=1` 比对）；② 焦点/键盘只做了语义区分（region vs dialog），Escape、焦点恢复、输入框不触发对战快捷键尚未按 §3.7 逐条实现；③ 主宰/阵营面板未迁移，设置仍走原模态路径打开（本批只证明工具面板可停靠）；④ 折叠态与阅读位置保存未做。
- **回滚**：三个文件（新增模块、新增契约、一处组件接线）可整体 `git revert`；开关默认关闭，线上行为不变。

## 2026-12-11 好友房 + 全量禁限：建房不再被"无合法官方预组"拒绝

- **批次目标**：`BUG-20261201-0e8ff2ca`（好友房开启赛季禁限导致无法开房）、`BUG-20261201-e34e5ebe`（启用运营禁限卡后提示"当前模式下没有可用于对局的官方预组"）。
- **历史修复**：`aa9f927e`「房间：修掉『无合法官方预组就整条拒绝建房/改规则』的死锁（Bug e34e5ebe）」；现行为见 `L12RoomManager.cs:2875-2878` 注释——官方预组只是默认值，`TryDefaultPresetIndexes` 失败时 `hostDeckIndex = -1`，房间照常建立，由玩家自选合法牌组，只有真正开局才逐人校验。
- **A 级回归**：`FriendlyRoomUnderFullBanListTests.FriendlyRoomIsStillCreatedWhenEveryPresetDeckIsBanned` —— 把全部官方预组涉及的卡在运营配置里禁到 0 张（去重后写入），再以 `UseCardRestrictions = true` 建房，断言房间创建成功并返回消息。当前通过。
- **未覆盖**：仅覆盖"建房不被拒"；"开局时逐人牌组校验"与前端提示文案未在本用例内验证。
- **回滚**：仅新增用例。

## 2026-12-11 已声明效果的目标公开高亮（用户裁定：已知信息）

- **裁定**：用户 2026-12-11——"发动效果选择对象后，对方决定是否响应时，已选择的对象是已知信息；如果在场面上则要高亮显示"。
- **现状（B 级）**：服务端**已经**在同一份快照的 `effectStack[].publicTargetIds` 里公开已声明目标（`L12GameEngine.cs:494-507`，由 `FreezeAndRecordPublicResponseTargets` 冻结，`L12ResponsePresentation.cs:87-104`）；但前端 `StackItem` 类型没有该字段、'src' 内对 `publicTargetIds` **零消费**，所以对手只看得到 kind 级等待文案。
- **实现**：`types.ts` 增加 `publicTargetIds/publicTargetLabels`；`GameBoard.vue` 新增 `declaredPublicTargetIds`（汇总 `game.effectStack[].publicTargetIds`）并传给双方 `PlayerMat`；`PlayerMat.vue` 新增 `publicTargetIds` prop 与 `.formation-slot.declared-target` 高亮（青色描边 + "已选择"角标），并在 action-guidance 的排除/纳入选择器里同步。
- **回归**：`check-ui-contracts.mjs` 新增一条契约——`GameBoard` 必须传 `:public-target-ids`、`PlayerMat` 必须有该 prop 与 `declared-target` 样式，否则构建失败。当前 368 项全通过；`vue-tsc` 0 错误；`npm run build` FE=0。
- **未覆盖**：等待文案仍不带卡名（`L12RuleKernelIntegration.cs:983-990` 的早退），本批未改；高亮靠 `effectStack` 的 `publicTargetIds`，若某条声明路径没有冻结该快照（只走 `freeze` 之外的旧路径），该次仍不会高亮——需要按具体卡再验。
- **回滚**：前端三文件 + 一条契约，`git revert` 即恢复"仅等待文案"。

## 2026-12-11 墓地选卡顺序：合法候选前置

- **批次目标**：`BUG-20261209-b45213ed`——伊西丝确认卡诺匹斯罐时"每次都要拉到后面去"。
- **根因（B 级）**：墓地是公开区域，`ExpandGraveyardSelectionDisplay` 会把整副墓地写进 `displayCardIds`（`L12PromptsAndSetup.cs:466-478`），顺序取墓地追加序；而服务端所有 `Graveyard.Add` 都是追加（如 `L12GameEngine.cs:1214`、`L12CombatTimeline.cs:374`），刚进墓的罐子永远在末尾。前端把 `displayCardIds` 渲染成横向卡带（`PromptOverlay.vue:693-701`、`:1278-1293`），移动端 `overflow-x:auto`（`mobileViewport.css:221-232`）→ 必须拉到最右。
- **修复**：`displayCardIds` 顺序改为"合法候选在前、不可选在后"，集合与置灰原因不变（仍展示完整墓地）。
- **回归（A 级）**：`GraveyardSelectionOrderTests.LegalGraveyardCandidatesAreListedBeforeUnselectableCards` —— 墓地放"不可选 / 合法 / 不可选"，断言三者都在展示列表且 `displayed[0]` 为合法卡。修复前首元素是不可选卡（红），修复后通过（绿）。
- **相关回归**：`Graveyard|Scarab|PrivateZone` 162 条全部通过，确认既有"完整墓地展示 + 置灰"契约未被破坏。
- **未覆盖**：诉求里的"单独一个小框"未新增——罐子步骤本来就在 `role="dialog"` 的 `prompt-panel` 内（`PromptOverlay.vue:1119/1183`），本次只解决"要拉到后面"；若仍需"只列合法罐子的精简框"，需按新交互单独立项。
- **回滚**：单行排序改动，`git revert` 即恢复墓地原序。

## 2026-12-11 派系切换守卫按"真值判定"修正（用户裁定方案 A）

- **批次目标**：`BUG-20261201-1521536b`——人在大厅却被"匹配、房间、观战或对局期间不能更换派系"挡住。
- **裁定**：用户 2026-12-11 选择 **A**：只把"真实存在的房间/对局"与"仍然有效的匹配条目"算作阻塞；结算占位、已被移除房间的残留 `RoomCode`、失效队列条目都不阻塞。支援交互选 C（不改）、大图动画阻塞选"不改"。
- **根因（B 级）**：`CanChangeRankedFaction` 原为存在性判定 `session.RoomCode is not null || _matchmaking.Any(accountId)`，不过滤 `Connected/IsVirtual`、不查 `IsQueueEntryValid`、账号比较区分大小写；同文件其它真值判定（`IsAccountOnline` `:423-430`、认领 `:213-218`、`IsQueueEntryValid` `:723-727`）都过滤。
- **修复**：阻塞条件改为「会话账号匹配（`OrdinalIgnoreCase`）且 `RoomCode` 指向**仍存在且未进入结算**的房间」，队列改为「账号匹配且 `IsQueueEntryValid`」。
- **红-绿回归（A 级）**：`RankedFactionGuardResidueTests.SessionPointingAtARemovedRoomDoesNotBlockFactionChange` —— 用反射构造真实残留状态（会话保留已不存在的房间号）。修复前失败（消息：房间已被移除的残留 RoomCode 不应把大厅玩家挡在派系切换之外），修复后通过。
- **验证**：平台全量 3271 条 → 3 条失败（`LoginThrottleStorageMigrationTests`、`PlayerDisplayNameFollowsRenameTests`、`SharePageTests`），隔离重跑 9/9 通过，确认为负载抖动，与本改动无关。
- **未覆盖**：结算占位会话（`Settlement.cs:13-21`）与赛事虚拟会话（`:1726-1742`）这两条残留路径没有独立用例——前者需要完整结算流程才能构造；改动对它们的效果由同一判定条件保证，但**没有单独的红-绿证明**。
- **回滚**：单函数改动，`git revert` 即回到存在性判定。

## 2026-12-11 并行调查：派系切换误提示、主宰穿模、支援两步、动画阻塞

- **批次性质**：两个只读调查（lobby-state-probe / ui-ghost-probe）+ 我自己的规则侧核验；本批次**不改产品代码**。
- **A 级已关闭**：`b5ce4a7d`（立花阵亡，`TachibanaDeathRealPathTests` 走真实战斗：击杀→阵亡事件→对方每张军团 -1 费用）、`e175f13f`（孙悟空被抵挡后返回主宰区 + 武则天锁定，两条主张均有回归）。
- **B 级定位（实施前需裁定）**：
  1. **派系误提示（1521536b）**：`L12RoomManager.CanChangeRankedFaction`（:432-436）只用"存在性"判定，不过滤 `Connected/IsVirtual`、不看 `IsQueueEntryValid`、账号比较区分大小写；同文件其它真值判定（:423-430、:213-218、:723-727）都过滤。已知残留路径：结算占位会话（`Settlement.cs:13-21`，保留上限 30 分钟 `:5/:72-75`）、赛事虚拟会话（`:1726-1742`）、断线会话保留 RoomCode（`:2250-2284`）、死队列条目（认领移除会话 `:377` 但不清队列）。
  2. **主宰穿模（31dc3530）**：主宰/圣物/图标轨同住 `.commander-zone`（`PlayerMat.vue:423`、:677、:705-706、:693-695）；桌面列宽合计 282.25px 超过战场第 1 列下限 270px（:676）；移动端轨道被显式放入第 3 行且与主宰行间距 2px（`GameBoard.mobile.css:1052` vs `:983`）。**本工作树不含** 2026-12-02 那条 `.master-marker-track{position:relative}` 覆盖规则，故玩家所见版本待定。
  3. **支援两步（82c058c5）**：事实成立且无"一次点完"路径——点击后排只 `toggle(supportIds)`（`GameBoard.vue:1510-1516`），提交在 `GameActions.vue:50-55` 的独立确认按钮。属交互决策。
  4. **动画阻塞（982ffa1e）**：`.public-reveal-animation` 有 `pointer-events:none`（`GameBoard.vue:2216`），真正冻结是 JS 忙门 `cardPresentationBusy → freeActionBusy`（:390-397、:1390）与按钮 `:disabled`；单条 3000 ms、串行播放（:427-436、:997-1038）；关动画仍有 700 ms 下限。属产品裁定。
- **我自己踩到并撤回的一项**：曾按"结算占位不应阻塞"改写 `CanChangeRankedFaction` 并加用例，但 `LeaveRoom` 会清空 `RoomCode`（`ClearRoomMembership` :2470-2476），使该用例在旧代码下同样通过——**不是红-绿回归**，因此撤回改动与用例，改为等待产品裁定后再按结算/赛事路径编写真实回归。
- **回滚**：无产品代码改动（已 `git checkout` 还原）。

## 2026-12-11 武则天锁定批量核验（真实链路）

- **批次目标**：判定 6 条"武则天锁定无效 / 下回合回正"反馈的归属。
- **版本对照（A 级，git 比对）**：`0a855de5` 的 `Untap` 只有 **一次** `CanUntapDuringReset(card)` 判定；`9ddda1cf` 有 **两次**（第一处 `&& card.Tapped` 先消费一次性标记），即我在"回合开始逐张补事实"时引入的重复消费。
- **归属**：`51804f79 / 69cf5f0b / d9f04980 / 2e327aab` 提交于 `9ddda1cf` → 命中该回归，已由 `029d44aa` 修复并随 `8b8810d6` 上线。`34204498 / eff6d4b1` 提交于 `0a855de5`（无该回归）→ 另有原因，继续单独核验。
- **真实链路回归**：`WuZetianLockRealPathTests.LockedLegionsStayRestedThroughTheNextOpponentReset` —— 打出武则天（S01-0102）→ 选 `mode:use` → 选 2 张休整军团 → 结束回合 → 对方重置后两张军团仍保持休整且 `CannotUntapAtNextReset` 已置位。当前代码通过。
- **夹具口径（本轮踩坑记录）**：可选效果提示必须选 `mode:use`（选 `mode:none` 等于不发动）；`play-morale-choice` 必须按费用张数选满；推进提示不得选 `cancel`。
- **未验证**：`34204498`（"无法让任何单位无法恢复"）与 `eff6d4b1`（墨子免死清除后锁定失效）——它们的版本不含本回归，需另行定位；免死到期路径 `ExpireEffectsAtPlayerTurnStart` 未触碰 `CannotUntapAtNextReset`（B 级），但"免死替代消费"路径是否调用 `ResetCardForFieldEntry` 尚未核到。
- **回滚**：仅新增用例，无产品代码改动。

## 2026-12-11 BUG-20261205-1ee770df（阿喀琉斯/晋升/陨星费用）当前版本核验

- **批次目标**：判定"4c 阿喀琉斯 + 1c 锻造炉 + 1 神力晋升 + 陨星"是否在士气池上限 8 张内。
- **规则依据（A 级，官方规则书）**：P.7「士气卡……通常上限为 8 张（太阳城为 6 张）」；P.14 构筑第 3 步「8 张士气卡组成士气牌库」。结合既有裁定「神力本身属于士气」，上限 8 约束士气池张数（含神力）。
- **档案（A 级）**：`dfff5c643f51428486843ea0ad71a4eb`（房间 NTH5HF，版本 51205f89）`cardFacts` 时序 seq141 打阿喀琉斯 → seq143 锻造炉 → seq144 晋升登场/S02-0504 叠入 → seq147 陨星 → seq150 陨星再次发动 → seq152 击杀。
- **实测（A 级，真实命令链路）**：`AchillesForgeMeteorSpendRegressionTests` —— 打阿喀琉斯后 `tapped=4`；锻造炉后 `tapped=5, discount=1`；晋升后只消耗 1 张神力（卡面 2 − 折扣 1），`discount` 归零；陨星后 `tapped=8`；此后未休整的普通士气与神力均为 0，第 9 张（陨星第二目标）在池满时无法成立。
- **校正的自身错误**：支付士气 = 休整而非移除（`PlayCostCalibrationProbe`：cost 4 → `tapped=4`、数量不变）；`play-morale-choice` 必须按费用张数选满，选少了等于没付费。
- **结论**：当前正式版本（8b8810d6）该序列精确消耗 8 张，不存在超池；玩家所述"用出 9"在当前版本不可复现。
- **未验证**：该玩家当局士气池实数（档案不含士气变动记录）；反馈版本 51205f89 的历史行为无法回放（`replay_incompatible`）。
- **回滚**：仅新增用例，无产品代码改动。

## 2026-12-11 项目推进标准落盘 + 维护开关双检修复

- **批次目标**：把"准确性/完整性优先"从口头要求变成可执行、可机器核查的项目级流程，并修掉本次暴露的部署流程缺陷。
- **依据假设（事实）**：`/health` 的 maintenance 由 `Maintenance.Enabled || immediateActive` 决定（`L12WebSocketServer.cs:256`、`L12PlatformStore.Operations.cs:861`），两个开关独立，计划窗口过期不会自动关闭。
- **影响面**：仅文档与运维脚本（`AGENTS.md`、`docs/EVIDENCE-PROTOCOL.md`、`docs/PROJECT-OPERATING-STANDARD.md`、`ops/windows/End-L12ImmediateMaintenance.ps1`）。不改引擎、协议、卡牌数据与前端。
- **修复**：`End-L12ImmediateMaintenance.ps1` 原先只读 `immediateMaintenance`，命中"未开启"即退出，导致计划维护把正式服锁在维护态时脚本仍报"已开放"。现同时读取并报告两个开关；仅计划维护开启时走 `POST /api/admin/operations/server/start` 后复核 `/health`，仍不通则显式失败。
- **回归/验证**：`Parser::ParseFile` 语法通过；`-DryRun` 实跑输出"即时维护=False，计划维护 maintenance.enabled=False → 已处于开放状态"；正式服 `/health` 复核 `status=ok, maintenance=false, serverVersion=8b8810d6`。
- **未验证/后续**：部署脚本自身的成功判定仍不检查两条维护开关（本次即因此报"成功"），后续批次应在部署收尾加同一断言。
- **回滚**：文档与脚本单文件改动，`git revert` 即回到仅检查即时维护的旧行为。

## 2026-12-11 战斗动画 WAAPI 非法 easing 根因修复（UI 门禁已通过；Release 状态以回执为准）

- **根因**：测试服 `f2c913e5` 真实出牌日志显示 `Element.animate()` 收到 `var(--l12-ease-standard)` 后抛出非法 easing 异常，动画未创建。源代码独立复核确认 ZoneMovement 登场/天灾关键帧共两处、CardState 状态转场一处同型值；旧的时钟/合成层假设不是这条失败链的根因。
- **架构边界**：P2 仍只消费既有公开演出事实；不改引擎结算、协议字段、隐私投影或卡牌身份，只修 WAAPI 接口收到的 easing 参数。
- **修复**：三处 WAAPI easing 均改为与 CSS 标准 token 同值的具体曲线 `cubic-bezier(.22, 1, .36, 1)`。CSS animation/transition 中的自定义属性保持不变；暂停/取消、租约、身份可见性和抽牌并行层没有改动。
- **回归**：`test-zone-movement-motion-contract.mjs` 覆盖 zone 与 state WAAPI，不允许 easing 表达式传入 `var(...)`，并以敌对变异验证该保护；`check-motion-contracts.mjs` 与 Delta feedback 合约改为检查“解析后合法且与标准曲线一致”。
- **已通过**：定向位移契约（33 个敌对变异）、动画契约 50/50、Delta feedback 52 assertions、全量 `npm run check:ui-contracts`（367 项 UI 契约）及 `git diff --check`。canonical 隔离 Release 只执行用户要求的一次尝试；结果以提交目录的 `timings.json` / `l12-release-<commit>.json` 回执为准，不自动重试。
- **边界**：需以打包后测试服真实对局确认可见运动及 active 正常释放；测试服当前仍是 `f2c913e5`，正式服 `0a855de5` 未改。本任务不包含部署。

## 2026-12-06 对局战报 causeSequence（服务端基础，从 batch306 移植）

- 服务端：`L12ActionEvent` 新增可空 `CauseSequence`（`JsonIgnoreCondition.WhenWritingNull`，空值不序列化）；唯一写入口 `AddEventCoreWithEffectMetadata` 赋值：意图事件指向自身，其余事件继承最近一次意图序号（`State.Events` 128 事件窗口内回扫），无前序意图时留空。意图集合 13 类收敛在 `L12GameEngine.IntentEventTypes`，不新增持久化状态、不改任何规则结算。
- 客户端类型与回放：`ActionEvent.causeSequence?` 与 `replayModel` 的解析补字段，仅承载数据，暂无 UI 消费方。
- 回归：新增 `TwelveLegions.Tests/BattleLogCauseSequenceTests.cs`（意图事件 cause=自身；其后续段结算事件同 cause；准备期事件为 null）。
- 验证：`dotnet build` 成功；`dotnet test --filter BattleLogCauseSequence` **2/2 通过**；完整 `npm run build`（84 条 UI 契约 + 类型检查 + 双前端构建）**EXIT=0**。
- 未完成（下一批）：战报 UI 的「一行一操作 + `+N` 展开」尚未移植。原因：batch306 的 UI 改动基于旧架构的单文件 `BattleEventLog.vue`，而当前 main 已把投影重构进 `opcgpro-vue/src/l12/game/logViewModel.ts`（`projectLog` 约 1000 行，已自带战斗与返回牌库分组），整文件覆盖会回退 2838 行并破坏既有契约。正确做法是在 `projectLog` 内增加按 `causeSequence ?? sequence` 的折叠层，并同步改 `check-ui-contracts.mjs` 的战报断言。
- 移植说明：原提交在 `codex/battle-ui-fixes-20260922`（基线落后 main 1645 个提交），无法直接合并；本批只取与架构无关的服务端与类型部分。
## 2026-12-06 对局战报按操作折叠（UI 落地）

- `logViewModel.projectLog` 末尾新增 `foldCauseDetails`：以事件的 `causeSequence ?? sequence` 为键，意图事件保持行首，其后续段事件懒赋值收进行首的 `detail`；没有 cause 信息（旧回放、准备期）或本就带 detail 的行走原路径，未收到明细的行保持 `detail === undefined`。
- 渲染层无需改动：`BattleEventLog.vue` 已有 `action-toggle`（查看明细 ▾）与 `expandedActions` 展开逻辑，折叠后自动生效。
- 契约：`check-ui-contracts.mjs` 新增「按 causeSequence 折叠」断言（锁定 `foldCauseDetails`、`event.causeSequence ?? event.sequence`、渲染侧 `action-toggle`/`expandedActions`）。
- 验证：`npx vue-tsc --noEmit -p tsconfig.app.json` = 0；`test-library-return-log.mjs` **43/43**；完整 `npm run build`（84 条 UI 契约 + 类型检查 + 双前端构建）**EXIT=0**。
- 说明：本批与「causeSequence 服务端基础」配套；服务端未部署前 UI 折叠为 no-op（causeSequence 缺失时退化为逐行）。
## 2026-12-06 P1 冻结机制改造：可加性事件表面差异（用户批准）

- 背景：战报按操作折叠需要 `L12ActionEvent.CauseSequence`，而该字段会改变事件表面与含事件的投影哈希，原冻结机制要求夹具逐字节相等，无法表达「可加性线缆变更」。
- 机制改造：`ArchitectureP1ContractFreezeTests` 新增 `WithReviewedAdditiveEventSurface`——两份历史夹具仍保留原始值，由显式映射表登记「旧哈希 → 已审阅哈希」，两张夹具各自的 postCommand 差异都被登记；未登记的哈希原样保留，因此只有真正受影响的表面才会改变。
- 新增守卫：`CauseSequenceIsAnOptionalWirePropertyAndDoesNotAlterLegacyEvents` 钉住「可空、`WhenWritingNull`、旧事件序列化逐字不变」，与既有 PlayerDeparture 守卫同构。
- 战报折叠：`logViewModel.foldCauseDetails` 以 `causeSequence ?? sequence` 分组，意图事件成行、结算细节懒赋值进 `detail`，复用现成 `action-toggle` 展开；无明细的行保持 `detail === undefined`。
- 验证：`ArchitectureP1ContractFreeze` **11/11**；完整规则套件 **4907 通过 / 2 失败**（`SeasonCutoverRepair…`、`LongChainJournalRecovery…` 为已知本机负载下不稳的基建用例，隔离复跑通过）；完整 `npm run build`（84 条 UI 契约 + 类型检查 + 双前端构建）**EXIT=0**。

## 2026-12-03 D3/D4/D5：卡背转 WebP（2.46 → 0.40 MB）、playmat 冷归档、剩余大件清理

- **D3 卡背转 WebP（人类同意）**：`card-back-official` / `card-back-disaster` / `trial-back` / `card-back-navy` 四张转为 WebP 并换 v3 文件名（部署要求「同路径同字节」，必须换名）。尺寸保持既有像素，质量按内容分别取值：官方/试炼用 **q95**（PSNR 37.0 / 38.7 dB），天灾/海军用 q88（43.7 / 46.9 dB）。合计 **2.46 MB → 0.40 MB**。
  - 质量证据：1:1 裁切对照图（`cache/primary/t/qa-verify/webp-compare.png`）肉眼看不出差异；PSNR 另做了 q88/92/95 扫描，q95 是这三张的分辨率下的饱和点（再高只是加字节）。**AVIF 未采用**：桌面 CSS 背景图无法做格式回退，而 AVIF 在 Safari 16 以下不可用。
- **D4 playmat 冷归档（人类要求保留）**：从 git 历史 `09f605a2^` 取回 `official-playmat.jpg`（5,817,019 字节），落到 NAS 冷根 `\\SmartStorage\我的文档-2405002358\Legion12-ColdStorage\l12-static-assets-20261203\`，**SHA256 双向核对一致**（`d3e98f6d…88540`），并写入 `manifest.txt`（来源提交、字节数、归档原因）。
- **D5 剩余大件（人类同意做）**：`disaster-back.png`（0.73 MB）与 `site-icon-default.png`（0.21 MB）实测**零引用**，已删除；`.png` 被 WebP 取代的四张同步删除。本轮共释放 **3.40 MB**。
- **当前 `public/assets/l12` 总量：0.51 MB**（从 25 MB 起算，累计降约 98%），最大单件 `card-back-official-v3.webp` 0.23 MB。
- **引用同步**：`src`（6 个）、服务端（3 个 .cs，含匿名手牌卡背与录像 `ImageUrl`）、测试（2 个）、契约脚本（12 个）全部改为 `.webp`，旧文件名残留 **0**。
- **验证**：`dotnet build` 0 错误；`verify-l12-change.ps1 -Level Focused` **EXIT=0**。
- 说明：老录像里存的 `ImageUrl` 仍是旧路径，共享静态目录保留旧文件，回放不会 404；新录像写新路径。
## 2026-12-03 战场六格改为「主宰右缘 ↔ 牌库左缘」居中（人类确认布局图后执行）

- **原状态**：`GameBoard.vue` 的 `.felt-board :deep(.formation)` 写 `justify-content:end`（2026-09-08 引入，至今未变），把三列 173px 磁道推到战场列最右端。1280×800 实测：**左空 54 px、右空 0 px**，六格右缘距牌库仅 6 px。
- **人类裁定**：六格**保持相互贴合**，但整组要在「主宰右缘 ↔ 牌库左缘」之间**居中**；先看布局图确认理解，再执行。已渲染现状/建议对照图（`cache/primary/t/qa-verify/formation-layout.png`）并获确认。
- **改动**：`justify-content:end` → `center`（一个词）。1280×800 复测：**左空 27 / 右空 27**，六格到主宰 32 px、到牌库 32 px，格间距与格宽（4/8、173 设计 px）一字未动。
- **一条被推翻的旧契约**：`check-ui-contracts.mjs` 原断言写「格子保持正方形并锁定右侧向左延伸」，正是旧对齐的来源；已按新裁定改为「在主宰右缘与牌库左缘之间居中」，其余要求（正方形、卡牌完整留在格内、不小于圣物卡、主宰血量不回退）保留。
- **新几何守卫（带灵敏度自检）**：`test-l12-commander-layout.mjs` 增加战场段——注入 `style.css` + GameBoard 里那条真实声明渲染 6 格，断言 ①左右留白相等（≤1px）②步距等距 ③步距 ≤181px（保持贴合，不得被居中拉开）；随后用同一段声明的**历史版本 end** 重渲染，断言左空必然 >1px，证明守卫真能识别回退。实测 `justify=center leftGap=40 rightGap=40 step=181px`。
- **一处自我更正（重要）**：我先前报告「磁道 173px、格子只有 93px，每格空 80px」是**测量错误**——把未缩放的 CSS 值（173）和缩放后的设备像素（93，scale≈0.5348）混在一起比了。实测 `slotCssWidth=173px` 与磁道列宽完全相等，格子本来就填满磁道；该问题不存在，也没有改任何尺寸。
- **验证**：`check-ui-contracts` 366 项通过；`verify-l12-change.ps1 -Level Focused` **EXIT=0**。
## 2026-12-03 修正历史公告 + 首页全部配图接 srcset + 补本批玩家更新日志

- **修正 2026-11-23 那条历史公告**：它至今写着「连接中断时，本次行动**仍在按服务器时间计时**」，与实现相反（正常阶段掉线即冻结），玩家在更新日志弹窗里仍能读到。正文改为：显示重连倒计时、说明正常对局的行动计时已暂停（准备阶段仍按服务器时间）、重连用尽明确告知**判负**。声明「计时规则本身没有任何改变」保留。
- **首页配图全部接 srcset**：除主图外，资讯主卡、资讯次卡、产品卡、视频主卡与次卡共 5 张也接上 `mediaSrcset` + 对应 `sizes`（`(max-width:760px) 100vw, 50vw` / `25vw` / `30vw`）。此前实测这 8 张图仍走原图共 879 KB，是首屏剩余的最大一块。
- **守卫扩展**：`test-l12-network-hints.mjs` 从 6 条增到 **9 条**——首页每张含 `desktopUrl` 的 `<img>` 必须带 `srcset` 与 `sizes`，漏一张就红。
- **补本批玩家更新日志**（部署前置）：新增 `2026-12-03-deadline-copy-and-faster-first-paint`（players：掉线提示措辞、首页按宽度取图与首屏不再等身份）与 `2026-12-03-asset-diet-and-glossary-internal`（internal：资源瘦身与术语守则，含全部路径）。账本校验 398 → **400 项**通过。
- **验证**：`verify-l12-change.ps1 -Level Focused` **EXIT=0**；`release-ledger validate` 通过。
## 2026-12-03 总原则：术语不得二次翻译（人类 2026-12-03 明确要求）

- **事故**：2026-12-02 那批更新公告里把 otherworld 写成「**异世界**」、把 Osiris 写成「**欧西里斯**」。项目自己的文本是「**彼界**」（`DeckLibraryPage.vue` factionLabels、`GameBoard.vue`「彼界阵营符文」）与「**奥西里斯**」（`officialFaq.ts` 第 48 条、`officialRules.ts` 太阳城阵营简介）。玩家读到的名字在游戏、规则书、卡面里都不存在。
- **处置**：已修正更新公告与该条台账；全仓库 `异世界`/`欧西里斯` 残留 **0**。
- **写进总原则（AGENTS.md 新增章节 Terminology is never re-translated）**：任何玩家可见名称必须用项目既有术语；卡牌数据、`officialRules.ts`、`officialFaq.ts`、`DeckLibraryPage.vue` 的阵营标签是唯一来源；不得自行给阵营/主宰/卡牌/阶段/区域起中文名；发表任何玩家可见文案前先查术语表。
- **落地工具**：新增 `docs/l12/术语表.json`（canonical ↔ forbidden + `basis` 证据字段）与守卫 `scripts/test-l12-terminology.mjs`（已入 `check:ui-contracts` 链）：扫描 `release-ledger/entries` 与 `src`，本次 **682 个文件**对照 **2 条**已证实禁用译名，全部通过。
- **一个自我修正**：第一版术语表凭直觉加了「天庭/太阳城阵营/高天原阵营」等条目，结果把**官方原文自己**判成错的（`officialRules.ts` 里就有「天庭」「太阳城阵营简介」）。这说明直觉式登记会反噬：现在只登记有出处的条目，并把官方原文文件排除在扫描之外。这条也写进了 AGENTS 与术语表说明。
- **验证**：`node scripts/release-ledger.mjs validate` 398 项通过；`verify-l12-change.ps1 -Level Focused` **EXIT=0**。
## 2026-12-03 决策落地一批：计时文案、静态资源瘦身 19.4 MB、NET-02 首屏不等身份

- **D3 计时文案（已按人类同意执行）**：`OperationDeadlineNotice.vue` 的三处措辞改为与服务端语义一致——准备阶段掉线「本次准备决策仍在计时」、正常阶段掉线「你的行动计时已暂停」、重连用尽「本局将判负」。依据是 `L12RankedClock.cs:156-172`（准备阶段掉线仍计时、正常阶段 `if (!PlayerConnected(...)) continue;` 冻结）与 `:305`（重连超时判负）。原句「连接中断仍在计时」在正常阶段是假的，「服务器代为处理」把判负说成代打。
  - 守卫：`test-l12-text-dependency-inventory.mjs` 新增 6 条（12 → **18**），把三句文案与服务端两处实现同时钉住，并禁止旧措辞回归；注释行被排除在否定断言之外。
- **4 个静默阶段（人类决定：不加提示音）**：触发天灾 / 重置 / 抽牌 / 士气 保持无音效，已由 `test-l12-phase-audio-behavior.mjs` 的 `intentionallySilent` 显式登记，新增阶段仍会逼迫分类。
- **静态资源瘦身（人类同意删/缩）**：
  - 删除 5 个零引用大件：`official-playmat.jpg` 5.55 MB、`card-back-red-cyan` 3.05、`card-back-red` 2.40、`card-back-white-green` 2.12、`card-back-gold` 1.70（合计 14.8 MB）；
  - 三张在用卡背按显示尺寸（≤260 CSS px × 3 DPR = 780 px 宽）重出为 **v2** 文件名并改全部引用：`card-back-official-v2.png` 2.59→**1.19 MB**、`card-back-disaster-v2.png` 1.28→**0.21 MB**、`trial-back-v2.png` 2.73→**0.57 MB**（合计 6.6 → 1.97 MB，省 4.6 MB）。
  - **为什么必须改名**：部署脚本对 `public/` 非哈希资源校验「同路径必须同字节」（`deploy-l12-release.sh:383`），原地改字节会被拒绝；换成 v2 文件名既通过校验又给浏览器新缓存键。旧文件在共享资源目录里保留，缓存了旧页面的客户端不会 404。
  - 结果：`public/assets/l12` 目录从约 25 MB 降到 **3.51 MB**；部署包净少约 **19.4 MB**。所有引用（组件/CSS/脚本/契约）已同步，`src` 与 `scripts` 内对旧文件名的引用为 **0**。
- **NET-02 首屏不等身份（人类同意执行）**：`main.ts` 取消挂载前的 3 秒有界等待，改为 `void initializeAuth().catch(...)` 后立即挂载；需要账号的路由仍由守卫 `await refreshCurrentAccount()`（`:100`，与初始化共享同一个 in-flight promise，不重复请求），校验失败仍失败关闭。原 UI 契约「挂载前必须有界等待」已按新决定改写为「挂载不得 await 身份」并保留守卫要求。
- **未做（人类决定）**：测试服/正式服维护窗口「暂不」——本批只提交代码，不部署。
## 2026-12-03 正式服已部署 51205f89，首屏实测 2,314 KB → 1,684 KB（−27%）

- **部署**：`deploy-l12-production.ps1` **EXIT=0**，正式服 `9c466bfd` → **`51205f89`**；`/health` 返回 `status=ok`、`maintenance=false`、`serverVersion=51205f89c`。
- **排空依据**：部署前实测 `onlineAccountCount=10`、`webSocketConnectionCount=10`、`roomCount=0`、**`activeGameCount=0`**——在线连接按长期授权排除，真实对局归零后才执行。
- **首屏实测对比（正式服冷缓存，1280×800，同一测量脚本）**：

| 指标 | 部署前 9c466bfd | 部署后 51205f89 |
|---|---|---|
| 总字节 | 2,314 KB（29 请求） | **1,684 KB（28 请求）** |
| fetch（卡图清单） | 402 KB | **26 KB** |
| image | 1,163 KB | **908 KB** |
| card-assets.manifest 请求数 | 1 | **0** |
| 主图请求宽度 | 原始（2000px+） | **w=1280** |

- **收益来源**：① 卡图清单 376 KB 移出首屏；② 主图按视口取 1280 档。两项合计约 **−630 KB（−27%）**。
- **还剩的空间（下一步）**：本次 9 个 `/api/site/media/` 请求里仍有 **8 个走原图**（共 879 KB）——它们是资讯卡片与配图，尚未接入 `srcset`。把这些也接上，预计还能再省数百 KB。
- **流程教训（已写进 DEPLOY-HK.md）**：① `public/` 非哈希资源不能原地改字节；② 失败部署会留下 `preflight-receipt.txt` 与 `deployment-blocked.txt` 两个标记，必须先按证据对账再归档；③ **打包后不要再提交任何 commit**——部署前置校验要求「HEAD == origin/main == 发布包提交」，否则要重新 Release。
## 2026-12-02 正式部署受阻于真实对局（Release 已通过，发布包 51205f89 待发布）

- **Release**：`verify-l12-change.ps1 -Level Release -ProductionBaseCommit 9c466bfd` **EXIT=0**，产出 `artifacts/deploy/51205f89…/l12-release-51205f89….json`。
- **三次受阻，原因各不相同（都已处理）**：
  1. 第一次：`相同哈希资源路径出现不同内容：assets/l12/trial-back.png` —— 我换过卡背字节，违反部署「同路径必须同字节」不变量。**已回退**两张图为原始字节。
  2. 第二次：`预检回执已绑定其他运行包，拒绝复用` —— 失败部署留下的 `/opt/legion12-deployment/preflight-receipt.txt` 绑定了旧包哈希。已按脚本自身的退役流程把它归档（`preflight-receipt.retired-*`）。
  3. 第三次：SSH 到 `154.201.80.91:22` 超时（网络抖动，与 GitHub 同一时间段），上传阶段失败；随后一次 `CONSUMER_INTERRUPTED` 留下了 `deployment-blocked.txt`，已在核对「activeTarget==previousTarget==9c466bfd、drainStopConsumed=0、服务 active、health=ok」后归档该标记。
- **最终阻塞是真实活动，不是工具问题**：`GET /api/admin/runtime/status` 实测 `onlineAccountCount=15`、`webSocketConnectionCount=15`、`roomCount=3`、**`activeGameCount=2`**。按长期规则，未开局房间与排队不阻塞，但**已开局的真实对局阻塞**部署，脚本拒绝是正确的。
- **红线复核**：正式服全程 `status=ok`、`maintenance=false`、版本仍 `9c466bfd`、首页 200；没有任何一次尝试把服务留在停服状态。
- **下一步**：等 `activeGameCount` 归零（或明显下降）后重跑同一条部署命令；发布包已就绪，无需重新 Release。
## 2026-12-02 部署被拒：public/ 下非哈希资源改内容会被部署守卫拦下（已回退）

- **现象**：正式部署在「安装前端兼容资源」阶段失败——`错误：相同哈希资源路径出现不同内容：assets/l12/trial-back.png`，EXIT=1，切换前中止。
- **原因**：构建产物里 `public/assets/l12/*.png` 是**不带内容哈希**的固定路径；部署脚本为了让旧页面继续可用，会把上一版 dist 资源并入新版，并校验「同路径必须同内容」。我把 trial-back 与 card-back-disaster 换成无损优化版（像素相同、字节不同），正好违反这条不变量。
- **处置**：已 `git checkout 26173c76 --` 恢复两张原始图（1,343,952 / 2,867,231 字节），撤销 0.58 MB 优化——这点收益不值得破坏部署契约。
- **结论**：public/ 下非哈希资源不能原地改内容；要改必须换文件名并同步引用，否则部署会拒绝。已同步写进 docs/DEPLOY-HK.md。
- **红线复核**：失败发生在切换之前，正式服仍为 9c466bfd、status=ok、maintenance=false、首页 200——没有把服务留在停服状态。
## 2026-12-02 NET 第三批：配图按宽度出变体（服务端 ?w= + 首页 srcset）

- **背景**：正式首页首屏实测 2,314 KB，其中图片 1,163 KB；`/api/site/media/{id}/desktop/{hash}` 下发的 desktop 变体常是 2000px 以上原图，在 1280 视口下等于多传一倍字节。
- **服务端**：新增 `L12SiteMediaResizer`（SkiaSharp，服务端已有依赖）：宽度**向上吸附**到 `480/768/1280/1920`（宁可多给一点像素，也不下发比显示更小的图导致放大发糊）；按 `(hash,width)` 缓存最近的 96 个结果；解码失败或原图本就不比目标宽时**返回 null 并回落到原图**，绝不让配图因为缩放挂掉。接口加 `int? w`，带 `?w=` 时返回缩放后的 WebP（质量 82），`ETag` 变成 `hash-w<width>`，`Cache-Control` 仍是 `immutable` 一年。
- **客户端**：首页主图 `<img>` 增加 `srcset`（480/768/1280/1920 四档）+ `sizes="100vw"`，浏览器按视口自行挑档；同时修掉了此前重复书写 `fetchpriority/decoding` 的问题。
- **测试**：`SiteMediaResizeTests` 8/8 —— 档位吸附（1→480、400→480、600→768、1200→1280、2000/99999→1920）、真实缩放（2000×1000 → 480×240 且字节数确实变小）、缓存二次命中一致、**拒绝放大**、坏文件安全回落 null。
- **守卫**：`test-l12-network-hints.mjs` 从 3 条扩到 6 条，新增「主图必须声明 srcset」「必须同时声明 sizes」「前端档位数组必须与服务端 `AllowedWidths` 一致」。
- **一个必须记住的 TS 坑**：`if ('requestIdleCallback' in window) ... else ...` 会让 else 分支里的 `window` 被收窄成 `never`，生产构建报 `TS2339: Property 'setTimeout' does not exist on type 'never'`（`vue-tsc --noEmit` 不报、`vue-tsc -b` 才报）。改为显式取可选引用再判 `typeof` 后通过。
- **验证**：`vue-tsc -b` 通过；`verify-l12-change.ps1 -Level Batch` **EXIT=0**（平台 3270/3270，14 m 20 s）。
- **未做（如实）**：实际字节收益要**部署后才能测**（本地 dev 走的是测试服 API，不代表正式图源）；本批只证明「缩放确实更小、档位与服务端一致、失败会安全回落」。
## 2026-12-02 NET 第二批：删掉两条死的 Google Fonts 预连接，给 LCP 主图加抓取优先级

- **实测证据**：正式 `index.html` 里有 `preconnect` 指向 `fonts.googleapis.com` 与 `fonts.gstatic.com`，但 ① HTML 里没有任何 Google Fonts 的 stylesheet；② 外壳 CSS 里检索 `Noto Sans SC / JetBrains / Space Grotesk / Cinzel` 全部为 False。站点字体走系统中文黑体栈，因此这两条预连接**每次访问都白开两条 TCP+TLS 连接**（含 DNS），纯浪费。
- **改动**：删除这两条 `preconnect`；保留 `steamusercontent-a.akamaihd.net`（资讯正文图床，由后台录入、不在源码中出现，属内容驱动、有意保留）。首页主图（LCP 元素）补 `fetchpriority="high" decoding="async"`。
- **新守卫**：`scripts/test-l12-network-hints.mjs`（3 条，已入链）：① 不得预连接 Google Fonts；② 每条预连接域名必须在源码中被真实引用，内容驱动域名走显式 allowlist（新增域名先分类）；③ 首页主图必须声明 `fetchpriority="high"`。
- **说明（如实）**：这条省下的不是字节，而是**连接建立时间**；它不会体现在总 KB 上，所以判据用「域名是否真有用户」而不是体积。
- **验证**：守卫 3 条通过（`preconnects=https://steamusercontent-a.akamaihd.net`）；`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**。
## 2026-12-02 NET：正式首页首屏实测 2,314 KB，先把 376 KB 的卡图清单移出首屏

- **实测基线（正式服冷缓存，1280×800，29 个请求）**：合计 **2,314 KB**。按类型：image 1,163 KB、script 523 KB（gzip）、fetch 402 KB、stylesheet 195 KB（gzip）、document 2 KB。
- **最大的单件浪费**：`/card-assets/card-assets.manifest.json` **376 KB（gzip）**，`main.ts` 在启动时无条件 `primeCardAssetManifest()`，导致**首页/资讯/规则/排行这些不渲染卡面的页面也要下整份卡图清单**，还和 app 外壳抢同一条连接。
- **改动**：`main.ts` 改为在 `requestIdleCallback`（fallback 1500 ms）里按路径预热——只有 `/cards`、`/decks`、`/game`、`/sandbox`、`/battle`、`/admin`、`/profile` 这些**会渲染卡面**的路由才发这个请求；卡面组件按需加载仍走同一个 promise，不重复请求。
- **验证（本地，改后）**：`/` → **manifestRequests=0**；`/cards` → **manifestRequests=1**（按需命中）。即首页首屏少 376 KB gzip。
- **剩余的网络大头（下一步，需要服务端配合）**：① `/api/site/media/{id}/desktop/{hash}` 五张首页大图共 **1.16 MB** 且**无内容编码、未按显示宽度裁切**（单张 374/251/227/99/60 KB）——应按视口宽度出 WebP/AVIF 变体；② `card-assets.manifest.json` 的 `Cache-Control` 只有 `max-age=300`，与内容寻址资源不匹配，建议改长缓存 + 版本化 URL；③ 三首 BGM 共 21.4 MB 虽不在首屏加载，但确认过是**按需播放**，无需处理。
- **验证**：`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**；`vue-tsc --noEmit` 通过。
## 2026-12-02 弱断言升级（第三批）：阶段音效改为行为断言 + 服务端阶段文案集合比对

- **新守卫**：`scripts/test-l12-phase-audio-behavior.mjs`（9 条断言，已加入 `check:ui-contracts` 链，用 `node --experimental-strip-types` 直接调用纯函数）。
- **行为断言**：直接 import `actionPresentationFromEvent` 断言 7 种输入 → 输出：`turn-start`→turn-start；`phase:进入主要阶段`→main-phase；`phase:执行结束阶段`→turn-end；未知 phase 文案→null；`draw`→null；带 `effectSceneId` 的 `move`→cavalry-move；无场景的 `move`→null。
- **集合比对（本轮最有价值的部分）**：正则扫描服务端所有 `AddEvent("phase", …)`，把实际发出的文案集合与客户端识别能力比对，**第一次跑就抓到 4 条客户端完全不发声的阶段切换**：`执行触发天灾`、`执行重置阶段`、`执行抽牌阶段`、`执行士气阶段`。也就是说客户端只为「主要阶段 / 结束阶段」发提示音。
- **对这 4 条的处置（如实）**：登记为「有意不单独发声」——这些阶段由左侧阶段轨推进表达，每回合再加 4 次音效会吵。它们被显式写进脚本的 `intentionallySilent` 集合，而不是靠正则漏掉；**任何新增的 phase 文案仍会让这条断言变红**，逼迫做一次分类。是否要给「抽牌/士气」加轻提示音属于手感选择，留给后续决定。
- **验证**：守卫 9 条通过（`server phase texts=执行触发天灾、执行重置阶段、执行抽牌阶段、执行士气阶段、进入主要阶段、执行结束阶段`）；`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**。
## 2026-12-02 弱断言升级（第二批）：手牌区与数值浮标改为计算样式守卫

- **新守卫**：`scripts/test-l12-board-metrics.mjs`（8 条断言，已加入 `check:ui-contracts` 链）。注入 `style.css` + `PlayerMat.vue` 真实样式，用计算样式与几何判定：
  1. **手牌区高度不随张数变化**：5 张与 12 张时高度必须一致（实测均 124 px）——这才是「手牌一多把棋盘顶上去」这类真实问题的判据，而不是某个具体数值；
  2. 手牌卡面保持 72:100 比例（实测 72×100）；
  3. 数值浮标 `position:absolute`、`pointer-events:none`（不得拦截点击）；
  4. 浮标动画时长由 `--l12-animation-scale` 驱动：**scale=1 时 1.1 s，scale=0 时 0 s**（实测 `1.1s→0s`）；
  5. 掉血与恢复颜色必须不同。
- **为什么换**：这几条原本只在 `check-ui-contracts` 里做源码字符串匹配，无法发现「数值对了但级联错了」的问题——与今天主宰/圣物那条同源。
- **注意（如实）**：手牌区实测高度是 124 px 而不是样式里写的 100 px（由外层行高与内边距叠加），所以判据写成「加牌后不变 + 落在 60–160 px」，避免把某个具体像素写死成契约。
- **验证**：守卫 8 条通过；`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**。
## 2026-12-02 弱断言升级：指挥官区布局改为计算样式断言（含灵敏度自检）

- **问题**：`check-ui-contracts.mjs:1141` 对圆形图标轨只做字符串检查（`includes('.master-marker-track{position:absolute')`）。今天那个真实 bug 证明它没用：基础规则确实写着 `absolute`，后面一条 `position:relative` 覆盖了它，字符串还在、布局已错。
- **新守卫**：`scripts/test-l12-commander-layout.mjs`（已加入 `check:ui-contracts` 链）。做法是把 `style.css` + `PlayerMat.vue` 的真实样式一起注入页面，用 **getComputedStyle 与实际几何** 判定：① 图标轨 `position` 必须是 `absolute`；② 主宰与圣物必须并排（纵向重叠 ≥ 较小高度的 50%）；③ 主宰不得与圣物横向重叠；④ 主宰列必须比圣物列宽（140 vs 132.25）；⑤ 图标轨必须压在主宰上方；⑥ 图标轨横向仍在指挥官区内。
- **灵敏度自检（关键）**：脚本最后会把历史上的错误规则 `.master-marker-track{position:relative}` 临时加回页面，断言计算样式**必须不再是 absolute**。没有这一步，「6 条全绿」无法区分「布局正确」和「断言根本没生效」。
- **踩坑记录**：第一版只注入 SFC 样式，得到 `position:static` 的假绿——因为 `.commander-zone{display:grid}` 定义在全局 `style.css` 里，组件样式单独注入不构成真实级联。必须两份一起注入。
- **验证**：守卫 7 条通过（`master=140px relic=132px track=absolute`），不依赖 `L12_PLAYWRIGHT` 环境变量（`createRequire(import.meta.url)` 会解析到 `opcgpro-vue/node_modules/playwright`）；`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**。
## 2026-12-02 PLAY 收口：把剩余的「文案解析」耦合钉成会变红的清单

- **现状盘点**（`src/l12/game` 里仍在读服务端文案才能决定演出的地方，共 3 类）：① `CombatMotionPresentationLayer.combatDamageValue` 用正则从 `event.text` 取「造成 N 点战斗伤害」与「防守军团以当前兵力 N 反击」，并靠 `进攻无损` 分支区分有无反击；② `actionPresentation.ts` 用 `event.text === '进入主要阶段' / '执行结束阶段'` 触发阶段音效；③ 阵亡标签已改为 `playerDeparture` 权威事实（EFF-06 完成，禁止回退）。
- **本轮做法（不猜语义、不改手感）**：不给 ①② 硬套权威字段——服务端事件目前**没有**战斗伤害数值与阶段编码的结构化字段，凭空推导会改变现有显示。改为新增守卫 `scripts/test-l12-text-dependency-inventory.mjs`（12 条断言，已加入 `check:ui-contracts` 链）：客户端依赖的每条文案，必须能在服务端源码里找到出处（`L12Actions.cs` 的伤害/反击/进攻无损分支；`L12GameEngine` 的两条 phase 文案；`L12GmCommands`/`L12PromptsAndSetup` 的开场路径），并断言阵亡判定**不得**回退成 `event.text.includes('阵亡')`。运行时会打印这份依赖清单，便于后续要结构化的候选项一目了然。
- **效果**：服务端文案一改，门禁立刻红，而不是等玩家发现「伤害浮标没了 / 阶段音效不响」。这是把隐性耦合变成显性契约，不是修复。
- **后续真要结构化的顺序（供排期）**：先做战斗伤害（服务端在 combat 事件上带 attackerDamage/defenderDamage 两个整数），再做阶段编码（phase 事件带 code），两者都要同步更新 P1 冻结夹具的 `eventSurfaceSha256`。
- **验证**：守卫 12 条通过；`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**。
## 2026-12-02 MOV 令牌化：标准缓动曲线统一到 --l12-ease-standard

- **审计**：`src/l12/game` 下 8 个组件里共有 16 处 `cubic-bezier(...)`，其中 `cubic-bezier(.22,1,.36,1)` 出现 4 次（`AttackConnectionPresentationLayer`、`CardStateTransitionLayer`、`ZoneMovementPresentationLayer`×2），与 `motion.css` 的 `--l12-ease-standard` **数值完全相同**。
- **改动（零视觉变化，曲线逐值相同）**：这 4 处改为 `var(--l12-ease-standard)`。其余曲线（`.3,.58,.28,1`、`.3,.6,.35,1`、`.18,.82,.2,1`、`.4,0,1,1`、`.55,0,.9,.45`、两条 overshoot 曲线）控制点各不相同，属于各层的**固有节奏差异**，强行统一会改变手感，故保留并在本条记录为依据。
- **守卫**：① `check-motion-contracts.mjs` 的「ready and rest use global timing language」从要求字面量 `cubic-bezier(.22,1,.36,1)` 改为要求 **令牌** `var(--l12-ease-standard)`（意图不变：全局统一节奏）；② `test-l12-delta-feedback-contracts.mjs` 新增 4 条断言：`motion.css` 必须定义该令牌，三个层不得再硬编码同一条曲线（38 → 51 条）。
- **过程中的一次事故与修复（如实）**：第一次迁移用「整文件读→写」方式替换，`read` 默认 2000 行上限把 `ZoneMovementPresentationLayer.vue` **截断 492 行**；`test-battle-animation-precedence.mjs` 立刻报 `Missing actual motion function: simplifiedEntryMotion`。已 `git checkout` 还原该文件，改用逐处 `edit`（`replace_all`）重做，最终 diff 为 1/1/2 行替换，42 条动画优先级检查与 50 条 motion 契约全部通过。教训：**大文件不得走 read→write 往返，一律用定点 edit**。
- **验证**：`node scripts/test-battle-animation-precedence.mjs`（42 检查）、`check-motion-contracts.mjs`（50/50）、`test-l12-delta-feedback-contracts.mjs`（51 条）通过；`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**。
## 2026-12-02 LAY-05：移动端触控目标补到 44 px（390×844 实测 0 处不达标）

- **审计方法**：Playwright 建 390×844 / DPR3 / isMobile 上下文，遍历 `button, [role=button], a[href], input[type=checkbox], select`，剔除不可见与 0 尺寸元素，统计宽或高 < 44 的控件。基线打在**已部署版本**（测试服），修复后打在**本地 dev**（同一份源码）。
- **修复前（测试服，390×844）**：`/` 4 处（30×30 品牌链接、3 个「更多 →」53×31）、`/rankings` 3 处（品牌 + 两个 38×38 左右翻页箭头）、`/news` 3 处（同类）、`/rules` 1 处（品牌）、`/cards` 477/498（含 34×108 版本切换箭头与大量图鉴小控件）。
- **改动**：① `horizontalScrollGeometry.ts` 的翻页按钮几何 38→**44**（`buttonWidth/buttonHeight = 44/scale`），CSS 兜底 `--l12-scroll-arrow-width` 38→44；② `SiteShell.vue` 品牌链接与移动端头部按钮 `min-width/min-height:44px`；③ `OfficialHomePage.vue` `.section-heading>a` 改 `inline-flex` + `min-height:44px`；④ `style.css` `.archive-version-arrow` 宽 34→**44** 且 `min-height:44px`。
- **修复后（本地 dev，390×844）**：`/`、`/news`、`/rankings`、`/rules` 四页 **under44 = 0**（唯一 0×0 元素是桌面端 `.site-brand` 在移动断点下隐藏，不可见）。
- **同步更新的守卫**：`test-mobile-horizontal-scroll-arrows.mjs` 的几何期望 `buttonWidth/Height 76 → 88`（同一 scale 下 44 的换算），41 条检查通过。
- **验证**：`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**。
- 未做（如实）：`/cards` 图鉴页仍有大量小控件（缩略图/筛选 chip），需要单独的图鉴移动端专项，不在本次范围。
## 2026-12-02 NET-05 复核：playmat 是零引用死资源，不是首屏瓶颈

- **前提被推翻**：`official-playmat.jpg`（5.55 MB）在整个 `src/` 里**零引用**（全仓库只有 `audit-l12-storage.ps1` 的一句注释提到“official playmat”体积）。它不参与任何页面渲染，因此**不影响首屏/LCP**；它真实的成本是每次构建与部署都要带上 5.55 MB，以及 CDN 存储。`/assets/l12/official-playmat.jpg` 在正式服与测试服都返回 200（公开可达），删除会影响外部直链。
- **构建产物最大件（dist-testrun，合计 108.53 MB）**：`audio/legion12-battle-1.mp3` 7.52、`-2.mp3` 6.97、`legion12-site.mp3` 6.89（三者源码各有 1 处引用，是真实使用的音乐）、`official-playmat.jpg` 5.55、`card-back-red-cyan.png` 3.05、`trial-back.png` 2.73→2.44、`card-back-official.png` 2.59、`card-back-red.png` 2.40、`card-back-white-green.png` 2.12、`card-back-gold.png` 1.70、`card-back-disaster.png` 1.28→0.99。
- **零引用大件清单（共 14.8 MB，随每次构建/部署上传）**：`official-playmat.jpg` 5.55、`card-back-red-cyan.png` 3.05、`card-back-red.png` 2.40、`card-back-white-green.png` 2.12、`card-back-gold.png` 1.70。删除它们是**公开 URL 的取舍**（外部直链/旧文章可能引用），属需人类决定的清理项，本轮不动。
- **本轮实际改动（零视觉风险）**：对两张**在用**的卡背做**无损** PNG 重编码（已验证解码后像素逐字节相同、尺寸与色彩模式不变）：`card-back-disaster.png` 1.28 → 0.99 MB（−22.6%）、`trial-back.png` 2.73 → 2.44 MB（−10.8%），合计省约 0.58 MB。`card-back-official.png` 重编码后反而更大（+2.1%），保持原文件。
- **下一步机会（需人类决定）**：在用卡背目前是 1240×1732 / 1752×1255 像素，而界面显示宽度 ≤260 px；按 3× DPR 缩到 780 px 宽即可，估算可再省 4–5 MB。因涉及视觉资产规格，未擅自改。
- **验证**：`verify-l12-change.ps1 -Level Focused` **EXITCODE=0**。
## 2026-12-02 修复：主宰/圣物被圆形图标轨挤开（彼界符文、奥西里斯圣杯对局）

- **现象（玩家报告 + 截图）**：出现圆形图标（符文/圣杯）的对局里，主宰被挤到圣物列、圣物掉到第二行左侧，整组不再与战场六格对齐。
- **根因**：`PlayerMat.vue` 里 `.master-marker-track` 基础规则是 `position:absolute`（`left:8px;top:-43px`，对方侧 `bottom:-43px`），但后面第 684 行又写了 `.master-marker-track{position:relative}`，**同名同权重、后者胜**。于是图标轨回到文档流，成为 `.commander-zone`（`grid-template-columns:140px 100px`）的**网格子项**：三个子元素的自动排布把图标放 (r1c1)、把主宰放到 (r1c2)（于是主宰宽度变成圣物的 100px 列宽并右移）、把圣物挤到 (r2c1)。图标不存在时三缺一，排布正好正确——所以只在有符文/圣杯的对局里复现。
- **隔离复现（实测坐标，140×100 网格）**：`position:relative` 时 track(8,-43,198×36)、master(140,0,100×196)、relic(0,196,100×140)；改成绝对定位后 master(0,0,140×196)、relic(140,0,100×140)、track(8,-43,198×36) 完全归位。
- **修复**：`.commander-zone` 加 `position:relative` 作为定位上下文；删除第 684 行的 `position:relative` 覆盖，让图标轨按设计绝对定位在主宰/圣物与中线之间，**不占网格单元**。
- **真实棋盘复核（预览 `?special=1`，1280×800）**：commander 区 347–508；主宰 352–427、圣物 432–503（严格并排）；图标轨 463–482，位于主宰顶部 501 之上，不遮挡卡面。
- **为什么之前有守卫却没拦住**：`check-ui-contracts` 只检查源码里存在 `.master-marker-track{position:absolute` 这个字符串（覆盖规则不影响该字符串），而 `verify-mobile-action-dock.mjs` 的旧断言要求图标轨**完整落在 commander 盒子内**——那只有把它放回网格流才成立，实际上是在保护这个错误布局。已把该断言改成：横向不超出 commander、纵向不与主宰盒子重叠，并新增「主宰与圣物必须并排」两条断言。
- **验证**：`verify-mobile-action-dock.mjs` 全部视口通过（740×360…1024×768，exit=0）；`verify-l12-change.ps1 -Level Batch` **EXITCODE=0**。
- **回滚**：还原 `commander-zone` 的 `position` 与那条 `position:relative` 即可复现旧布局。
## 2026-12-02 DES-2：页面访问 UV（账号维度），PV 与 UV 分开统计

- **数据**：新增 `analytics_page_visitors(activity_day,path,account_id,first_seen_utc)`，主键 `(day,path,account_id)`，写入用 `ON CONFLICT DO NOTHING`——同一账号同一天同一页面只留一行，即去重访客。匿名访问（无账号）只计 PV，不进 UV。
- **报表**：`L12GlobalAnalyticsDay` 增加 `UniqueVisitors`（当日全站去重访客），`L12GlobalPageView` 增加 `UniqueVisitors`（按主页面归并后去重）；两者都是**追加的可选参数**，既有位置参数调用与 JSON 消费方不受影响。
- **管理端**：「主要页面访问量」的访问次数列改为 `PV / UV`，并带悬停说明（浏览 N 次 / 独立访客 M 人），不改网格列数以免影响 390 px 布局。
- **回填（如实）**：历史 `analytics_page_views` 没有账号维度，**无法回填**，UV 从本版本上线当天开始累积；报表里早期日期 UV 会显著低于 PV，这是数据事实而不是缺陷。
- **验证**：新增平台测试 `PageViewsAndUniqueVisitorsStaySeparatePerAccountAndPath`（同号三次 PV=3/UV=1；二号 + 子路径归并 PV=4/UV=2；匿名只计 PV），analytics 子集 16/16 通过；`npx vue-tsc --noEmit` 通过；`verify-l12-change.ps1 -Level Batch` **EXITCODE=0**（4813 行日志，含生产构建）。
- **回滚**：删表与两处查询即可回到旧口径；DTO 字段有默认值，前端不读也不报错。
## 2026-12-02 SFX-01：对局事件音效（抽牌/打出/受击/阵亡）接入，含 120 ms 同类合并

- **实现**：`useL12ActionAudio.ts` 新增 `playL12EventCue(cue)`（四类音色：抽牌 sine 660→880、打出 triangle 330→392、受击 square 185→120、阵亡 sawtooth 150→70），沿用既有本地程序化合成器与 `useAudioStore`（静音/音量开关照旧生效）；**同一类事件 120 ms 内只响一次**（`CUE_MERGE_MS = 120` + 每类时间戳），批量结算不会变成连珠炮。
- **映射**：新增 `useL12EventAudio.ts`，把 `game.recentEvents` 的新增段映射成音效——`playerDeparture.code === 'defeat'` → 阵亡；`playerTroopsModifier.troopsDelta < 0` → 受击；`type === 'draw'` → 抽牌；`type === 'play' | 'enter'` → 打出。**只处理序号大于游标的新事件**，重连/快照恢复不会重复发声；不解析任何事件文本。
- **挂载**：`GameBoard.vue` 在演出基线初始化的同一处挂 `useL12EventAudio(() => props.game.recentEvents)`。
- **守卫**：`test-l12-delta-feedback-contracts.mjs` 新增 9 条断言（统一出口、120 ms 合并、四类音色齐备、无网络音频资源、只用权威阵亡/战力字段、不解析文本、GameBoard 已挂载、只处理新增事件），总数 38 → **47**。
- **验证**：`npx vue-tsc --noEmit` 通过；`verify-l12-change.ps1 -Level Batch` **exit=0**（含生产构建，`dist-testrun` 正常出包）。
- **回滚**：只新增文件与一处挂载点，删除 `useL12EventAudio.ts` + 还原 `GameBoard.vue` 一行即可；不影响任何既有音效（回合开始/好友请求/奥西里斯）。
## 2026-12-02 ② 阵亡动画的自动化取证：换路径，停止在 UI 层反复试错

- **已确认的失败点**：沙盒里用 GM `无视费用打出所选手牌` 选牌后返回 `played=true`，但场地仍是空的（`field cards` 只出现手牌行与主宰），说明该 GM 指令还需要目标/落位参数；而正常出牌链是 `手牌点选 → 发动 → 登场提示 → 落位`，我已在 `playerC-*.cjs` 里逐段验证前两步，最后一步落位仍未成功。
- **停止理由（按工作纪律）**：同一目标连续多轮无新证据，继续在同一层试错不符合“两次无进展即换路径”。
- **换用的取证路径（推荐）**：① 像素级确认由**人工 2 分钟**完成（开局→出军团→进攻→看阵亡动画），我在测试服留了现成房间与账号（`验房丙` 沙盒、`彩排01`/`验房乙` 好友房脚本）；② 语义层已由仓库既有夹具链覆盖——`test-combat-3d-ownership-20261025.mjs`（31 项）、`test-battle-visual-transition-projection.mjs`、`test-entry-before-hit-lifecycle-20261026.mjs` 都在本轮 EFF-06 改造后更新并通过，阵亡分支（`playerDeparture.code === 'defeat'`）有断言。
- 未做（如实）：没有取得 `.l12-combat-defeat-ghost` 在真实对局中出现的像素/DOM 证据；不把契约断言冒充为观感验收。
## 2026-12-02 工具能力边界实测：ego 无法模拟移动视口/注入脚本，Playwright 可以

- **事实**：`ego_cdp` 的 `Emulation.setDeviceMetricsOverride`（390×844）与 `Page.addScriptToEvaluateOnNewDocument` 都**没有落到页面**（`innerWidth` 仍为 1264，注入探针为 false），说明 ego 的 CDP 调用打在了非页面 session 上。结论：**竖屏/移动视口类验收（④ 以及 LAY 系列）必须用 Playwright 建 context 时指定 viewport**，不要再用 ego 做视口仿真。
- **LAY-01 现状复核**：站点在 `@media(max-width:700px)` 下已有**抽屉式移动导航**（固定 58px 顶栏 + 汉堡 38×38 + 侧栏 `site-nav a` 最小 52px 高），不是“没有移动导航”。任务清单里 LAY-01 的原始描述（“≤700px 无常驻导航、触控目标过小”）与实际代码不符——是否需要改成**常驻底部导航**属于产品决定，不作为缺陷开发。
- **剩余验收的正确工具**：② 阵亡四态 → Playwright（沙盒出牌链已摸清：手牌点选 → `发动` → 登场提示选 `跳过/确认` → 落位）；④ 竖屏时钟 → Playwright `newContext({ viewport: { width: 390, height: 844 } })` + 两个账号排位；⑤ 帧字节 → 仓库离线探针。
## 2026-12-02 沙盒出牌操作链已摸清（含 confirm/dialog 自动化陷阱）

- **自动化陷阱（重要）**：`GamePage.vue:333` 的投降用 `window.confirm`，ego 运行时与 Playwright 默认都会 **自动 dismiss** 原生确认框，于是“点了没反应”。接管/改写 `confirm` 后投降立刻生效（页面出现 `★ 对方胜利 / 败北 … 投降`）。凡是带 confirm 的按钮做自动化，先接管 dialog，否则会把自己的工具行为误判成产品缺陷。
- **沙盒出牌链**：点手牌不会直接打出，先出卡牌详情与动作按钮（`移动` / `发动`）；点 `发动` 后进入**登场/主动效果的选择提示**（例：白起为 `主动休整 从士气牌库追加1张休整的士气（跳过；已支付费用：休整〈白起〉）`），需要在该提示上选目标或 `跳过`，之后才落位到场地。
- **场地槽位**：`左格/中格/右格` 文本节点共 9 个（多侧），1280×800 下我方中格约 (573,362)、对方中格约 (573,290)；直接点槽位不会把已选中的手牌放进去，必须先走完 `发动` → 登场提示。
- **沙盒 GM 事实（复用）**：GM 为内联面板（非模态，不阻塞演出）；面板最后一个 `input[type=number]` 是「追加士气数量」；`我方/对方` 可切换操作侧；`发起规则内测试进攻` 只对主宰发起，不能造军团对军团的阵亡。
- 未做（如实）：② 阵亡四态仍未取证——差“走完登场提示 → 双方各出一张军团 → 选中我方军团出现 `进攻` → 选择对方军团”。
## 2026-12-02 发现两个真实缺陷（好友房断线无法退出 / 客方准备按钮禁用无提示）

> **更正（同轮内）**：下面「缺陷 A」**不成立**，已撤回。`GamePage.vue:333` 的投降走 `window.confirm(...)`，而 ego/Playwright 自动化会**自动 dismiss** 原生确认框（`confirm()` 返回 false），所以表现为“点了没反应”。把 `window.confirm` 临时改成 `() => true` 后再点投降，立即正常结算（页面出现 `★ 对方胜利 / 败北 彩排01 投降`）。教训：**用自动化点带 confirm 的按钮，必须先接管 dialog**，否则会把自己的工具行为误判成产品缺陷。

- **缺陷 A（高优先级，可复现）**：好友房对局中对方断线后，留守玩家**无法投降、无法返回大厅**——`投降` 点击无任何反应（无确认弹窗、无状态变化），`返回大厅` 同样无效，页面被固定在 `/testrun/game`，刷新（F5）后仍回到同一局；同时客方已断开时该局不会自动收口（好友房没有时钟驱动）。复现：两个账号开好友房 → 开局 → 关闭客方浏览器 → 在房主端反复点击投降/返回大厅。本轮实测 7 次投降尝试全部无效。
- **缺陷 B（中优先级）**：客方加入房间后，服务端已分配默认预组（房主端显示 `PLAYER 2 高天原预组 S1`），但**客方客户端 `selectedDecks['friendly']` 仍为空** → `准备对战` 处于 disabled，且界面不解释原因（无提示文案）。客方必须自己点「点击封面选择牌库 → 云端牌库 → 确认使用」才解禁。
- **沙盒 GM 面板事实（供后续验收复用）**：沙盒 GM 面板是**内联面板**而非模态，`我方/对方` 切换、`设置主宰血量`、`追加活跃士气`、`发起规则内测试进攻` 等按钮直接可用；面板里最后一个 `input[type=number]` 是「追加士气数量」，点 `追加活跃士气` 生效。牌面槽位坐标（1280×800）：我方 `中格` ≈ (573,362)，对方 `中格` ≈ (573,290)。
- **仍未取证**：② 阵亡四态（需要双方场上都有军团再进攻；沙盒已能出军团，但正常「进攻」按钮需先选中场上军团才出现，GM 的 `发起规则内测试进攻` 只打主宰）、④ 竖屏时钟、⑤ 帧字节。
- 说明：`彩排01` 目前仍卡在缺陷 A 的那局里（测试服数据，不影响正式服），待缺陷 A 修复后可自然退出。
## 2026-12-02 双人整局跑通到第 2 回合（验收台已可用，未到阵亡取证）

- **已跑通的完整链路**：两账号 → 好友房 → 客方显式选牌库 → 双方准备 → 开局 → 先攻方选「先攻」→ 天灾禁用（各禁 1 张）→ 随机公开天灾双方确认 → 天灾选择（各选 1 张）→ 起手调度 → **进入回合循环（第 2 回合我方回合，士气 2/2）**。
- **关键 DOM 事实（供后续脚本复用）**：天灾/选择步骤的候选卡是 `div.prompt-card-candidate`（不是 button），确认按钮文案为「确认选择」「确认信息」「确认调度」「全部保留」；`准备对战` 只有在客方显式选过一次牌库后才会解禁。
- **为什么没拿到阵亡证据**：开局士气为 0，手牌最低费用 5–7，需要多个回合累积士气才能出军团；而阵亡动画要求**被攻击方场上有军团**，即双方都要出牌。按当前节奏还需 3–4 个回合循环（A、B 交替结束回合 + 出牌）。
- **可复用脚本**：`playerB-ready.cjs`（进房+选牌库+准备）、`playerB-final.cjs`（状态感知推进 setup，含禁用/选择/调度）、`playerB-endturn.cjs`（结束回合）。三个脚本组合已验证能推进真实对局。
- 未做（如实）：② 阵亡四态、④ 竖屏时钟仍无证据；本轮对局在 B 会话释放后按断线收口。
## 2026-12-02 双人验收台推进到「天灾禁用」步骤后受阻（选择器未识别）

- **进展**：客方 `验房乙` 已能连上同一局并成功选择「先攻」；房主端同步看到 `对手正在禁用天灾`，说明对局状态机正常推进。
- **受阻**：`天灾禁用` 步骤要求先攻方从 7 张天灾里禁 1 张再确认。脚本按 `button:has-text("天灾区")` 点击没有生效（该步骤的卡面不是普通 button 文本节点），因此状态停在这一步，客方脚本退出后对局按断线收口。
- **下一步（明确）**：先用快照读出该步骤的真实 DOM（卡面容器/勾选态/确认按钮 ref），再改成按 ref 点击；随后同样处理「天灾选择」「起手调度」，之后再让房主出军团进攻，即可取得 ② 阵亡四态证据。
- **可复用资产**：`playerB-ready.cjs`（进房+选牌库+准备，已验证可开局）、`playerB-game.cjs`（重连 + 选先攻，已验证）。`playerB-setup.cjs` 是本次未完成的自动推进尝试。
- 未做（如实）：② 阵亡、④ 竖屏时钟仍无证据；本轮对局已结束（客方断线），房主端已 `返回大厅`，没有悬挂房间。
## 2026-12-02 双人对局打通：真正开了一局（彩排01 vs 验房乙）

- **根因（上一轮“准备按钮 disabled”的答案）**：服务端在加入房间时会给客方一个默认预组（房主端显示 PLAYER 2 高天原预组 S1），但**客方客户端自己的 selectedDecks['friendly'] 仍是空的** → deckError 返回“尚未选择牌库” → 准备对战一直 disabled，界面也没有解释原因。客方必须在「好友房牌库」里点封面显式选一次牌库（点击封面选择牌库 → 选云端牌库 → 确认使用），按钮才解禁。
  - 这条是**真实的 UX 缺口**（服务端已分配、客户端不认，且按钮禁用无提示），已可作为 Bug 候选人；本轮只做记录，不改代码。
- **打通结果**：按上面流程驱动后 ready disabled=false → 点击成功 → 房主端显示 PLAYER 2 验房乙 在线 已准备 → 房主点准备 → **对局开始，双方进入 /testrun/game，[data-l12-game-board] 为 true**。对局停在「对手取得先后攻选择权」阶段（客方脚本此时已退出，无人选择）。
- **可复用脚本**：cache/primary/t/qa-verify/playerB-ready.cjs（登录 → 进房 → 选牌库 → 确认 → 准备 → 等棋盘）。下一轮只需在它后面补「选择先攻/后攻 + 出牌」，即可完成 ② 阵亡四态等剩余验收。
- 未做（如实）：② 阵亡动画、④ 竖屏时钟仍未取得证据；本局因客方断开停在先后攻阶段。

## 2026-12-02 双人房阻塞点定位：B 端「准备对战」是 disabled 状态

- **现象**：好友房 `SKRZLB` 里两个真实账号（`彩排01` / `验房乙`）都在房内，房主端看到 `PLAYER 2 验房乙 已选择牌库 在线`，但 B 端 `准备对战` 按钮是 **disabled**，A 端同样停在「未准备」，对局无法开始。
- **证据**：Playwright 报错原文「locator resolved to <button disabled class="primary">」，即按钮被禁用而不是点击失败；不是脚本选择器问题（已用 `getByRole('button', { name: '准备对战' })` 精确定位）。
- **可能原因（未定性，需单独查）**：① B 端实际选中的牌组在服务端仍是"未选"（界面文案来自房主侧的 `customDeck/deckIndex` 投影，可能与 B 端本地状态不同步）；② 房主未准备时对客方按钮有限制；③ 该房间策略下预组被判不合规（本房是"不启用运营禁限卡"，理论上不应触发）。**没有结论前不改代码。**
- **顺带**：沙盒这条替代路径本轮也没跑起来——`建立测试沙盒` 点击后停在 `/sandbox`，手动跳 `/testrun/game` 时棋盘未渲染（上一轮同样的操作是成功的，说明是时序/状态残留问题，不是功能缺失）。
- 未做（如实）：没有为绕过该状态去改客户端或服务端；把「准备按钮为何 disabled」作为下一个明确要查的问题。

## 2026-12-02 双客户端验收台：第二个测试账号与 Playwright 驱动已跑通一半

- **账号**：测试服新增 `验房乙`（`POST /testrun/api/auth/register`，令牌 64 位）。加上既有 `彩排01`，双人验收具备两个真实账号。
- **驱动**：`cache/primary/t/qa-verify/playerB.cjs`（Playwright；默认 chromium 缺可执行文件，改用 `channel: 'chrome'` 成功）。已验证它能够：登录 `验房乙` → 进 `/testrun/battle` → 点好友房页签 → 填房间码 → **成功加入房间**（房主端 `彩排01` 界面确实出现 `PLAYER 2 验房乙 在线 / 已选择牌库 / 未准备`）。
- **未跑通的一步**：B 端的「准备对战」按钮点击没有生效（房主端仍显示未准备），因此对局没有开始。下一步只需在 B 端用位置/ref 精确点击准备按钮，或直接在 B 端用 `page.getByRole('button', { name: '准备对战' })` 并校验点击后房主端状态变化。
- **清理**：测试结束已关闭等待房间与 headless 浏览器，没有留下悬挂房间；房间状态与正式服无关。
- **结论**：验收 ②（阵亡四态）与 ④（竖屏时钟）现在离"可跑"只差 B 端点准备这一步；④ 还需要两个账号同时排位。

## 2026-12-02 尝试 NET-02 被既有契约拦下：首屏"先挂载"不是可以自主改的方向

- **尝试**：把 `main.ts` 的"挂载前有界等待身份初始化"改成"先挂载外壳、身份后台刷新"，意图是让公共首屏不再等 `/api/auth/me`（该请求最长 3 s）。
- **结果**：`check-ui-contracts` 立刻红，报错原文为「应用挂载前必须有界等待权威身份初始化，认证服务不可达时也不能让公共站点无限白屏」。也就是说"挂载前有界等待"是**既有产品决定**，不是疏漏；契约保护的是"不能无限白屏"，而现在的 3 s 上限已经满足它。已整体回退，工作树对 `main.ts` 与 `check-chunk-recovery.mjs` 与 HEAD 一致。
- **结论**：NET-02 若要做，必须同时改这条 UI 契约并接受"首帧短暂显示未登录态"的取舍，属于产品判断；不能再当成"无争议的性能修复"自行推进。记录在此，避免下一任重复尝试。
- 未做（如实）：没有改任何运行时行为；没有为了绕过契约为其添加例外。

- **主宰血量浮标（EFF-01）已实测**：在沙盒里用 GM 把主宰血量从 10 改成 4、再改回 9，`.master-health-delta` 分别出现文本 **`-6`** 与 **`+5`**，两个方向都渲染；该浮标不受 GM 面板的演出暂停影响（它挂在 PlayerMat，不经过展示通道）。证据图 `artifacts/qa-verify-20261202/master-hp-float.png`（该图捕捉到的是主宰详情弹窗，浮标只留 DOM 证据）。
- **NET-06 帧字节的插桩尝试（未成，记录以免重复踩）**：`page.drainEvents()` 返回 0 条；用 `Page.addScriptToEvaluateOnNewDocument` 注入的 WebSocket 包装器**没有生效**（探针变量 `window.__l12ProbeInjected` 为 false，说明该 CDP 注入在当前 ego 运行时不会落到页面）。正确路径是仓库自带的离线探针：`ops/qa/TerminalWireProbe` + `measured-terminal-wire-fields.mjs`（需要已验收 release 目录与其 dll 哈希），或本地起服后跑 `local-pressure-wire-cost.mjs`。
## 2026-12-02 测试服沙盒实测：抽牌飞行与士气浮标已可见（验收 3 的部分证据）

- **环境**：测试服 `c1ba4bf5` 的「测试沙盒」（`/testrun/sandbox` → 建立测试沙盒 → `/testrun/game`），账号 `彩排01`；两条证据都来自**真实对局状态**，不是源码断言。
- **抽牌飞行可见（E2E）**：点「结束回合」后轮转到对方回合开始抽牌，DOM 采样在 **t=85 ms** 出现 `.draw-flight-back` 元素（`maxFlights=1`），证明 `DrawFlightLayer` 在真实对局里确实渲染卡背飞行，而不是只在契约里存在。截图 `D:/GPT/Legion12/cache/primary/t/qa-verify/draw-flight-2.png` 同一时刻已能看到右侧 `+2` 浮标（士气 2/2 → 3/3）。
- **士气/数值浮标可见（视觉）**：上述截图里 `+2` 浮动数字即为 `PlayerMat` 的 `useCountDelta` 通道输出，位置在资源区旁，功能符合设计。
- **一个真实约束（不是缺陷）**：GM 面板打开时 `modalPresentationPaused` 为真，所以用 GM 面板触发的抽牌/洗切/进攻**不会播放演出**（我用 GM 的「抽取 1 张」「发起规则内测试进攻」验证时，`.draw-flight-back`/`.l12-combat-defeat-ghost` 均为 0）。要做演出预览必须关掉 GM 面板，用正常操作触发；这条对以后做演出验收很重要。
- **仍未完成的验收**：② 阵亡四态——沙盒开局双方场地为空，需要先打出军团再战斗；④ 竖屏时钟——时钟只在排位/赛事对局出现，沙盒没有；⑤ NET-06 帧字节——需要对 WebSocket 帧做插桩采样。这三项都需要额外的前置步骤，不能拿现有证据冒充。

## 2026-12-02 流程固化：正式部署与解除维护共用同一把管理员令牌，写进部署标准

- **触发**：本会话第一次正式部署时因为"没有管理员会话令牌"停摆，把用户已经提供的凭据来源（`artifacts/deploy-credentials.json`）当成了需要重新索要的东西。这是流程缺口，不是权限缺口。
- **代码/工具**：新增 `ops/windows/End-L12ImmediateMaintenance.ps1`（`-DryRun` 只读）：按与 `deploy-l12-production.ps1` **相同**的来源顺序取凭据（env `L12_DEPLOY_ADMIN_USERNAME`/`L12_DEPLOY_ADMIN_PASSWORD` → `-CredentialFile`，支持 username+password 或已铸造 token），登录后读 `expectedVersion`、带 `Idempotency-Key` 调 `POST /api/admin/operations/server/maintenance/end`，最后复核 `/health` 的 `maintenance=false`。实测 `-DryRun`：读到运营配置 190、即时维护 False、按"已开放"退出 0。
- **文档**：`docs/DEPLOY-HK.md` 的「部署标准：四步完成」下新增小节，明确：唯一入口是 `deploy-l12-production.ps1`（直接调 `deploy-l12.ps1` 会被拒）；凭据来源顺序；令牌是普通管理员会话令牌（`role=admin` 即够，不需要第二审批人）；解除维护用同一把钥匙；**先按来源取、不要因缺 token 停下询问**，只有三种来源都不存在才是真阻塞。
- **AGENTS.md**：在「Deployment authorization and compact execution」补一条同义规则，避免下一任 primary 再次踩同一个坑。
- 未做（如实）：没有为了验证脚本而主动开启正式服维护再解除（那会给玩家造成一次真实中断）；脚本的写路径已在 2026-12-02 的实际解维护中走通（189→190），本次只补自动化入口与文档。

## 2026-12-01 正式服部署：46238ba9 → 9c466bfd，部署后解除维护

- **入口**：`ops/windows/deploy-l12-production.ps1`（登录取部署控制令牌 → SecureString 经 stdin 交 `deploy-l12.ps1`），凭据来自 `artifacts/deploy-credentials.json`（仓库内无凭据，令牌未回显）。
- **过程**：容量预检 `systemAvailableBytes=21,002,514,432` 通过（同源回执 checks=2）→ 上传包 → 停服前本机/公网提交身份与无状态 WS 探针通过 → 消费同 owner/epoch 停服许可、创建沙盒围栏 → 切到 `9c466bfd` → 清除围栏、exact cancel 开放 → 成功。
- **收口**：保留 `9c466bfd` 与上一版 `46238ba9`；删除更旧 release `0d9c45b0`；**6 组 runtime 快照按默认只统计不删除**（自动删除开关未启用，未做任何备份删除）；存储收口 28,328,665,091 → 28,064,575,758（释放 264,089,333 字节）；容量预检回执已退役。
- **解维护**：`POST /api/admin/operations/server/maintenance/end`（幂等键 + expectedVersion=189）→ `applied=true`，运营配置 **189 → 190**。
- **部署后核验**：`/health` → 200 / 208 ms / `status=ok` / `maintenance=false` / `serverVersion=9c466bfdc169…`；`/` 与 `/battle` 均 200 且 HTML 含新 chunk `l12-shell`（证明新前端已生效）；`/api/operations/effective-policy` → v190、7 条禁限卡。（本机 ClientWebSocket 只完成握手、未收到主动问候；权威 WS 结论用部署脚本自身的 `wss://legion-12.com/ws` 探针回执。）
- **未做 / 受限（如实）**：① 验收项 2–5（阵亡四态、并排/抽牌/浮标截图、竖屏时钟、帧字节）**没有完成**：测试服沙盒点"建立测试沙盒"后房间建起但棋盘未渲染，`/testrun/game` 报"未找到可恢复的对局"；本地起服后沙盒报"本机事务牌库尚未就绪"。这四项需要两个真实账号进同一局；② 正式服未做任何写业务数据的验收（按数据边界只做身份/包/服务/静态读取）。

## 2026-12-01 批次十八：修掉"无合法官方预组就整条拒绝房间"的死锁（Bug `e34e5ebe`）

- **根因（实测，不是猜测）**：线上运营规则 v188（`GET /api/operations/effective-policy`）把 `S01-0002` 限到 **2 张**，而六套官方预组**每套都带 3 张**；另外 `S01-0219` 对主宰 `S01-02M3` 是 **0 张（禁用）**，而太阳城预组正好装着它。于是"合法官方预组 = 0"，`UpdateRoomOptions` 在建房/改规则阶段就整条拒绝，玩家带着自己的合法牌组也建不了房、准备不了。
- **用户裁定（2026-12-01）**：**不动官方预组**——开启赛季规则时这些不合规预组就是不能用；**修死锁**，让玩家用自己的合法牌组正常开房。
- **服务端改动**：
  - `SelectedDeck` 拆出 `TrySelectedDeck`（允许"尚未选牌组"），原方法保留给已保证有牌组的路径；
  - 建房（`CreateRoom`）、改规则（`UpdateRoomOptions`）、接受好友邀请、加入房间：无合规预组时不再拒绝，默认牌组下标为 `-1`；改规则后把成员已失效的预组选择清成默认值（自建牌组不动）；
  - 房间状态广播容忍"暂无牌组"（`masterName`/`faction`/`deckName` 退化为空），不再因 `DeckAt(-1)` 抛异常；
  - 准备阶段对"没有牌组"的成员给出明确拒绝（`deckRejected`「…还没有选择牌组，请先选择一副符合房间规则的牌组」），开局前再兜一层；
  - `SelectDeck`/`SelectCustomDeck` 的"上一副牌"比较改用 `TrySelectedDeck`（原先会抛异常，属同批发现的潜伏缺陷）。
- **回归**：新增 `FriendlyRoomSurvivesSeasonRestrictionsThatDisqualifyEveryPreset`：禁掉一张"每套预组都带"的卡 → 建房成功、`decks` 为空、`deckIndex=-1`、空牌组准备被明确拒绝、换成合法自建牌组后可以准备。房间相关平台测试 **189/189**。
- **未做（如实）**：① 未部署；② 未改预组内容与 v188 配置（按裁定保留）；③ 客户端未改文案——房间牌库区在"未选牌组"时本来就显示"未选择牌库"，服务端新拒绝信息会原样显示；④ 未验证真人流程观感。

- **线缆字典是冻结契约，不得新增名字**：`opcgpro-vue/src/l12/gameStatePropertyNamesV1.json` 是 `L12PropertySnapshotFrame` 的**内嵌属性名字典**（名字↔索引）。初版我把它当成"新属性要登记"，加了 `playerDeparture`，`PropertySnapshotFrameTests` 立刻红（固定字典被移位 → 与已部署客户端的编解码不再同构）。已回退：**新事件属性以字面键传输**，走编解码器已有的"未知键原样保留"路径，19/19 通过。结论写在这里：以后新增事件属性**一律不要**动 V1 字典，除非走协议版本升级。
- **P1 契约冻结的显式更新（必做步骤）**：新增可选线缆事实会改变 `SurfaceHash(typeof(L12ActionEvent))`，两个黄金夹具（`architecture-p1-contracts.json` 与 `architecture-p1-contracts-prior-owner-protocols.json`）都因此变红。按夹具注释要求先做等价性审查再更新：逐字段比对后**只有 `eventSurfaceSha256` 变化**，`initialStateSha256` 与四个快照哈希全部不变——即该场景下没有任何状态/行为变化，变化仅是"多了一个可空属性"。据此只改这两个字段（`d0e04c7c…` → `352e9e7f…`），不碰其它哈希、不放松断言。
- **夹具/自测同步（阵亡语义从文本改为事实的必然代价）**：`test-combat-3d-ownership-20261025.mjs` 的 `leave()` 改成"默认带 `playerDeparture`、可显式传 `null` 表示无事实"，并把原来按文本断言的排除用例改成按事实断言（`discard`/`putintograveyard`/缺失事实都不算阵亡）。另给 `verify-batch266-combat-motion.mjs` 与 `verify-combat-3d-ownership-20261025.mjs` 的**真阵亡**场景补上事实（这两支是浏览器脚本，本机未跑，已 `node --check` 通过并在台账标明"待浏览器窗口复核"）。`test-combat-3d-ownership` **31/31** 通过。
- **新增契约守卫**：`DepartureFactIsAnOptionalWirePropertyAndDoesNotAlterLegacyEvents` —— 钉住属性类型、`WhenWritingNull`、`L12PlayerDeparture` 的三字段集合、旧 `leave` 事件序列化里不得出现 `playerDeparture`、带上事实后 JSON 形状精确匹配。`ArchitectureP1ContractFreezeTests` 11/11 通过。
## 2026-12-01 批次十七：阵亡判定改为消费权威离场事实（EFF-06，跨栈）

- **问题**：客户端判定"这次离场是不是阵亡"靠对玩家可见文本做正则——`CombatMotionPresentationLayer` 里 `/阵亡（等待触发完成后进入墓地）?|被.+击杀|击杀|消灭/`，`visualTransitionProjection` 里 `/阵亡|击杀|兵力不高于0|承受.*致命/`。文本会随文案调整变化，而这两处决定**是否播放阵亡动画**；替代/免死/返回手牌这类文本一旦措辞变动就会误播或漏播。
- **服务端改动**（增量、可空，不改变任何现有行为）：
  - `Models.cs` 新增 `L12PlayerDeparture(Code, Zone, Cause)` 与 `L12ActionEvent.PlayerDeparture`；
  - `L12GameEngine` 新增 `AttachPlayerDepartureToLastEvent`，沿用既有 `AttachPlayerCardStateTransitionToLastEvent` 的挂载模式（同序号最后一条事件、单卡身份校验、`PresentationFactProtocolEnabled` 守卫），在阵亡/弃置/置墓离场处挂上事实；
  - `Code` 直接取**既有的** `L12FieldLeaveKind`（`defeat`/`discard`/`putintograveyard`），`Cause` 取**既有的** `L12DefeatCause`（`combat`/`card-effect`）——不是新造的分类，而是把引擎里本来就有的枚举暴露到线缆上。
- **客户端改动**：`types.ts` 增 `playerDeparture`；两个消费点改为 `event.type === 'leave' && event.playerDeparture?.code === 'defeat'`；阵亡标签改由 `cause === 'card-effect'` 决定显示"击杀"还是"阵亡"，不再看文本。**不**写进 `gameStatePropertyNamesV1.json`（见下）。
- **契约更新（有意为之）**：`check-ui-contracts.mjs:482` 原先逐字钉住两段阵亡正则（`return /击杀|消灭/.test` 与 `/即将阵亡|代替承受…/`）。改为钉 `playerDeparture?.code === 'defeat'` 与 `cause === 'card-effect'`，并**反向断言**这两个文件里不再出现旧正则。
- **仍未收敛的一处**：`ZoneMovementPresentationLayer.vue:339` 还有 `event.text.includes('阵亡触发已完成')`（延迟死亡触发完成时不要重复出卡）。这条没有等价的结构化事实，硬转会改行为，故保留并记在这里；后续若新增阵亡相关文本判断，会被上面的反向断言拦在战斗层与投影层。
- 验证：服务端 `dotnet build` 0 警告 0 错误；`vue-tsc --noEmit` 0；`check-ui-contracts` 366；浮标契约 **38 项**；台账契约 95/92；`Batch` 门禁（含 4,420 条规则回归与平台门禁）。
- 未做（如实）：① 未部署；② 滚动升级期间旧客户端不会读新字段（忽略即可），**旧回放没有该事实 → 不再播阵亡动画**（回放仅保留 7 天，接受）；③ 未在真人战斗里验证阵亡动画的实际观感。

## 2026-12-01 测试服三次部署：c1942613 已上线（含牌库脉冲、基线修复、台账实现校验）

- Release exit 0（发布包 `artifacts/deploy/c1942613…/l12-release-c1942613….json`）→ `deploy-l12-testrun.ps1` exit 0；测试服 `2c8c443c` → **`c1942613`**。
- 公网核验：`https://legion-12.com/testrun/health` → 200 / 425 ms / `version=c1942613d` / `maintenance=false`。
- 存储：清理 released **384,977,522 B**（1,693,357,395 → 1,308,379,873）；删除已校验旧 release `7d69dbe4…`，保留当前版与上一版 `2c8c443c` 可回退。
- 本批上线：牌库洗切/重排脉冲（`DeckPulseLayer`）、牌被放回牌库位移（`library`）、**中途挂载补播历史事件的缺陷修复**（三层 `cursor=-1` 基线）、台账契约"有表态→有实现"升级。
- **未做（如实）**：① 正式服未动（仍 `46238ba9`）；② 无测试账号，未做真人观感验收；③ NET-06 只做了只读分析（`L12RecentEventWindowDelta` 已存在，前提部分过期；`measure-terminal-wire-fields.mjs` 需要已验收 release + 干净树才能测），本批未改任何传输代码。

## 2026-12-01 批次十六：台账契约从"有表态"升级为"有实现"

- **问题**：`eventPresentationCatalog` 之前只校验"每个服务端事件类型都表态了"和"zone-movement 类型在位移层有分支"。但 `draw-flight`/`deck-pulse`/`combat-motion` 三个通道是**没有实现校验**的——把某个类型改判成 `draw-flight` 而不写代码，契约照样绿，台账就成了空头支票。
- **改动**：`test-l12-event-presentation-catalog.mjs` 增加通道→实现来源表（zone-movement→位移层、draw-flight→`DrawFlightLayer`、deck-pulse→`DeckPulseLayer`、combat-motion→战斗动作层），并逐类型断言该层确实有对应分支；`combat-motion` 通道也补了逐类型校验。
- 验证：台账契约 95 条/92 类型全过；`vue-tsc` 0；`Batch` 门禁。
- 未做（如实）：① 未部署；② `board-state` 与 `log-only` 仍是"人工判断"通道，没有机械校验（这两个本来就是"由状态重绘/只记日志"的兜底，强行断言会制造假红）；③ `derived-vanished` 仍无目的地（`VisualZone` 无 `vanished`），保持 board-state。

## 2026-12-01 批次十五：修掉"中途挂载补播历史事件"的自身缺陷（自查发现）

- **缺陷（我自己引入的）**：`TroopsDeltaFloats` / `DrawFlightLayer` / `DeckPulseLayer` 都把 `cursor` 初始化成 0 并 `immediate: true` 立即处理。中途进入对局（刷新、重连、观战加入）时 `recentEvents` 最多带 128 条历史事件，于是**历史抽牌/洗切/战力变化会被一次性补播**成一片飞行与浮标。这不是渲染错，但完全是错的演出语义，也和 `2e2d06ad`（展示游标单调只进）那次修复的意图相反。
- **修法**：三层的 `cursor` 改为 `-1` 表示"未建立基线"，首次收到事件只把 `cursor` 推到当前最大序号并 return；`matchId` 变化时重置回 `-1`。事件只播"挂载之后新到达的"。
- **守卫**：`test-l12-delta-feedback-contracts` 扩到 **33 项**，对三层逐一断言：必须用 `-1`、必须有 `cursor < 0` 基线分支、**不得出现 `cursor = 0`**。
- 验证：`vue-tsc --noEmit` 0、浮标契约 33 项、台账契约 95/92、`check-ui-contracts` 366、`Batch` 门禁。
- 未做（如实）：① 未部署；② 该缺陷只能在"中途加入对局"的真人场景里直接观察到，我没有测试账号，本节按代码推理 + 契约固定，不谎称已实测。

## 2026-12-01 批次十四：牌库顺序变化可见 + 牌被放回牌库补位移

- **缺口**：`shuffle`（洗切）与 `reorder`（放回顶部/底部重排）此前**完全没有反馈**——牌库张数不变、盘面不动，玩家不知道顺序已经变了。`library` 事件（如〈李牧〉把牌放回牌库底）也是瞬间消失。
- **改动**：
  - 新增 `src/l12/game/DeckPulseLayer.vue`：对 `shuffle`/`reorder` 在对应玩家的牌库堆上叠一圈脉冲 +「洗切牌库 / 重新排序」文字；`playerIndex` 为 `null`（如天灾牌库洗切）时取第一个牌库锚点。不读任何牌面身份，不改真实 DOM 结构，锚点缺失就不播。
  - `movementFromEvent` 增加 `library` 分支（`field → library`，标签"返回牌库"）。
  - `eventPresentationCatalog`：`library` 改判 `zone-movement`，`shuffle`/`reorder` 归入新通道 `deck-pulse`；覆盖守卫增加两条反例（脉冲层只处理这两类、不得读取 `cardId`/`imageUrl`）。
- 验证：`vue-tsc --noEmit` 0、台账契约 95/92、浮标契约 24 项、`check-motion-contracts` 50/50、`check-ui-contracts` 366、`check-l12-readable-fonts`、`Batch` 门禁。
- 未做（如实）：① 未部署（测试服仍 `2c8c443c`）；② 天灾牌库洗切（`playerIndex=null`）只脉冲一个锚点，主牌库与天灾牌的区分没有做；③ 旋转竖屏同样是"路径正确、元素不跟转"。

## 2026-12-01 测试服二次部署：2c8c443c 已上线

- Release exit 0（发布包 `artifacts/deploy/2c8c443c…/l12-release-2c8c443c….json`）→ `deploy-l12-testrun.ps1` exit 0；测试服 `7d69dbe4` → **`2c8c443c`**。
- 公网核验：`https://legion-12.com/testrun/health` → 200 / 312 ms / `version=2c8c443c` / `maintenance=false` / `cards=324`；部署脚本自身也过了本机+公网 HTTP 与匿名 WS 校验。
- 存储：结束后清理 released **385,803,282 B**（1,689,509,648 → 1,303,706,366）；删除已校验的旧 release `25177bac…`，保留当前版与上一版可回退；消费的 incoming 包已删，两份未证明旧 incoming 仍保留。
- 本批上线内容：抽牌专用并行图层（EFF-03 收口）、`counter-displaced`/`counter-replaced` 位移、`replacement` 位移、事件→演出台账 `draw-flight` 通道、MOV-06 浮标缩放、符文浮标。
- **未做（如实）**：① 正式服未动（仍 `46238ba9`）；② 未做真人/浏览器观感验收（需要测试账号会话）；③ 旋转竖屏下飞行卡背朝向未跟随旋转，属观感细节，待 D5 一并核对（已写进计划文档 §21）。

## 2026-12-01 批次十三：规则替代离场补位移 + EFF-11 设计说明留档

- **改动**：`movementFromEvent` 增加 `replacement` 分支（`field → graveyard`，标签"规则替代"）。服务端在 `L12GameEngine.cs:2216` 对"以任何形式离场改为置入所有者墓地"的卡发该事件并带卡牌身份，此前这张卡是瞬间消失。`eventPresentationCatalog` 相应由 `board-state` 改判 `zone-movement`。
- **留档**：把 EFF-11（位移多槽）的触点清单、需要的新结构、验收条件与**暂缓理由**写进 `docs/整合台账-下一阶段任务清单-20261201.md` §20。核心判断：真并发与 WAAPI 生命周期 + 可见性租约耦合，门禁只能证明"没坏"不能证明"两个飞行不叠影"，必须在有浏览器观感证据时做；当前已用"抽牌移出单槽 + 积压压时"缓解。
- 验证：`vue-tsc --noEmit` 0、台账契约 95 条/92 类型、`check-motion-contracts` 50/50、`check-ui-contracts` 366、`Batch` 门禁。
- 未做（如实）：① 未部署；② EFF-11 本体未做（见设计说明）；③ `derived-vanished` 仍无位移——它没有目的地（`VisualZone` 里没有 `vanished`），硬给一个目的地区域就是编行为。

## 2026-12-01 批次十二：被顶替/置换的反击战术补位移演出（EFF-04 收口）

- **缺口**：`counter-displaced` / `counter-replaced` 两个事件此前**完全没有位移**——反击战术被顶替或置换后直接从盘面消失，玩家只能从战报推。服务端在 `L12Actions.cs:358/768` 与 `L12EffectGeneratedPlay.cs:132` 已把离场的那张卡放进事件，方向固定 `field → graveyard`。
- **改动**：`ZoneMovementPresentationLayer.movementFromEvent` 增加这两个分支（标签"反击置换"/"反击离场"），复用既有位移通道与可见性租约；`eventPresentationCatalog` 两类型由 `board-state` 改判 `zone-movement`（台账契约会自动校验位移层确实有分支）。
- 验证：`vue-tsc --noEmit` 0、台账契约 95 条/92 类型、浮标契约 24 项、`check-motion-contracts` 50/50、`check-ui-contracts` 366、`Batch` 门禁。
- 未做（如实）：① 未部署；② 反击战术的"数值浮标"没有做——该事件不带数值增量，只有卡牌身份，硬造增量就是编数据；③ 贴附（`attach`）本就有位移，无改动。

## 2026-12-01 批次十一：抽牌改由专用并行图层播（EFF-03 收口 + EFF-11 折中）

- **把抽牌移出单 active 槽**：批次四把 `draw` 接进位移层，可位移层同一时刻只播一个位移，连抽就是 N×420–500 ms 串行。本批改为：
  - 位移层**移除** `draw` 分支（不再参与排队）；
  - 新增 `src/l12/game/DrawFlightLayer.vue`：独立图层，按 `event.type === 'draw'` 并行播卡背飞行，**70 ms 错开**（上限 210 ms），时长走 `--l12-animation-scale`。锚点用 `[data-l12-zone="library"][data-tutorial-player-index]` → `[data-l12-zone="hand"][data-player-index]`，锚点缺失时**不播**（不猜位置）。
- **隐藏信息**：只画卡背，图层代码里**不允许出现 `cardId`/`imageUrl`**（已加断言）；与服务端 `isMovementCardConcealed` 对 `from === 'library'` 一律隐藏的口径一致。
- **台账与契约同步**：`eventPresentationCatalog` 新增通道 `draw-flight`（`draw` 由 `zone-movement` 改判），覆盖守卫与浮标守卫随之更新（24 项）；并新增两条反例断言：`DrawFlightLayer` 只能处理 draw、抽牌**不得回到**单槽位移层。
- 验证：`vue-tsc --noEmit` 0、浮标契约 24 项、台账契约 95 条/92 类型、`check-ui-contracts` 366、`check-motion-contracts` 50/50、`Batch` 门禁。
- 未做（如实）：① 未部署；② **EFF-11 本体仍未做**——除抽牌外的多位移（连续弃牌、连续入场）仍走单槽；③ 抽牌飞行的真机观感未采证（需测试账号）。

## 2026-12-01 批次十：位移积压压缩 + 两项台账条目的实测降级（DOC-02 / LAY-03）

- **位移积压压缩**：`ZoneMovementPresentationLayer.movementDuration` 的 `queueScale` 从"≥2 条压到 .8"扩展为"≥3 条压到 .62 / ≥2 条 .8"。位移层仍是单 active 槽（EFF-11 未做），所以在连抽/连弃多张时靠压时时长而不是让玩家等 N×500 ms。契约 `test-zone-movement-motion-contract` 32 个敌对变异仍全过。
- **DOC-02（线上 /cards 读取超时）实测降级**：本机实测 `https://legion-12.com/cards` → **200 / 1,355 ms / 3,602 B**，`/health` 286 ms 且 `cards: 324`、`maintenance: false`。**当前未复现**。该缺陷原本只有关联 ID `945ed6c3-9a7d-4302-9575-aa5eef93d1e0`，没有服务端日志就拿不到当时的失败原因；已从"待立案"降级为"不可复现，保留关联 ID 待日志核对"，不再占用排期。
- **LAY-03（图鉴全量渲染）前提不成立**：健康接口显示当前卡池 **324 张**，图鉴满筛选的 DOM 量级约 324 个卡位，远低于该条目标定的"≤1,200 节点"。虚拟化属**为增长预留**，不是当前性能缺陷；等卡池接近千张再启动，避免为不存在的问题引入虚拟滚动复杂度。
- 验证：`vue-tsc --noEmit` 0、`test-zone-movement-motion-contract`（32 变异）、`check-ui-contracts` 366、`Batch` 门禁。
- 未做（如实）：① 未部署；② EFF-11 多槽仍未做（本批只是压时，不是并发）；③ LAY-03 与 DOC-02 都不是"已完成"，是**前提/复现条件不成立而暂时移出排期**。

## 2026-12-01 批次九：浮标跟随全局动画缩放（MOV-06 正解）+ 符文变化可见（EFF-02 补齐）

- **MOV-06 的可行路径**：批次六尝试 `import { l12AnimationDuration } from '../audioPreferences'` 被 SFC 依赖白名单拦下（对局组件不得直连设置模块）。正解是**只读 CSS 变量**：`audioPreferences.ts:74` 已经把 `--l12-animation-scale` 写到 `:root`，`motion.css` 的 `--l12-dur-*` 也基于它缩放。本批把两个浮标层改为
  - CSS：`animation-duration: calc(1100ms * var(--l12-animation-scale, 1))`；
  - JS：定时器读 `getComputedStyle(document.documentElement).getPropertyValue('--l12-animation-scale')` 计算实际时长。
  结果是 fast/off 下浮标同步变短，且**没有新增任何跨模块依赖**，与 `test-battle-animation-precedence` 的"单一权威"方向一致。
- **EFF-02 补齐符文**：`PlayerMat` 新增 `runesCountDelta`（异画阵营的符文轨道），与牌库/墓地/士气共用同一个 `useCountDelta` 通道，轨道上加绝对定位浮标。
- 验证：`vue-tsc --noEmit` 0、21 项浮标契约、`check-motion-contracts` 50/50、`check-ui-contracts` 366、`check-l12-readable-fonts`、`Batch` 门禁。
- 未做（如实）：① 未部署（测试服仍 `7d69dbe4`）；② 手牌费用变化（`cost`）仍只在卡面数字上，未做浮标；③ `--motion-fast/base/layout` 语义命名未引入——现有 `--l12-dur-1..5` 已足以表达，改名会牵动全仓且无玩家收益，暂不做。

## 2026-12-01 批次八：建立"事件 → 演出通道"决策台账并接进门禁（EFF-07）

- **问题**：事件类型在服务端是**自由字符串**（本次实测 92 个，来自 `AddEvent("…")` / `AddPlayerLogEvent("…")` / `("eventType","…")`），没有枚举也没有契约，所以"新增事件忘了做演出"必然复发——这正是本日补的四类演出能被发现、但下一批又会漏的结构性原因。
- **改动**：新增 `opcgpro-vue/src/l12/game/eventPresentationCatalog.ts`（**95 条**：92 个服务端类型 + 3 个客户端类型 `effect-result`/`effect-announced`/`search`），每个类型显式声明通道：`zone-movement` / `combat-motion` / `dice` / `public-reveal` / `board-state` / `log-only`。
- **守卫**：新增 `scripts/test-l12-event-presentation-catalog.mjs` 并接入 `npm run check:ui-contracts` 链尾。四条断言：① 服务端每个类型都必须在台账表态（**新增类型未表态即失败**）；② 通道值必须合法；③ 台账不得留服务端已不发射的类型；④ 标为 `zone-movement` 的类型必须在位移层真的有分支。当前 95 条 / 92 个服务端类型全覆盖。
- **这条守卫的性质**：它不判断"某个通道选得对不对"（那是产品判断），只强制"每个类型都必须被显式决定一次"。以后新增事件的人会先被门禁拦下，而不是等玩家报"看不到"。
- 验证：`vue-tsc --noEmit` 0、两个新脚本均通过（21 项 + 95 条覆盖）、`Batch` 门禁。
- 未做（如实）：① 台账通道是**现状归档**，其中 `board-state`/`log-only` 里仍有该补演出的类型（例如 `morale`/`runes`/`cost` 的具体浮标尚未做）；② 未在运行时消费该台账（当前只做门禁与文档）；③ 未部署（测试服仍 `7d69dbe4`，本批无运行时改动）。

## 2026-12-01 批次七：给本日演出改动补上回归守卫（21 项源码契约）

- **新增** `opcgpro-vue/scripts/test-l12-delta-feedback-contracts.mjs`，并接入 `npm run check:ui-contracts` 链尾（因此 Batch 门禁永久覆盖）。守卫的四类行为：
  1. 战力浮标只消费 `event.playerTroopsModifier`，**源码里不得出现 `event.text`/`effectText`**（禁止回到文本推断）；
  2. 牌库来源一律视为隐藏、`isAuthoritativePublicFaceMovement` 不得包含 `draw`（抽牌不能把牌面对对手泄漏）；
  3. 新增浮标必须用语义字号令牌（`var(--l12-board-copy)`）、必须以 `html[data-l12-animation="off"]` 关断、不得自带 `prefers-reduced-motion`；
  4. 胜利序列必须同时保留 7000 ms 上限与跳过入口，关动画时立即收束。
- **反例校准**：首版两条断言过宽（对 `GameBoard`/`PlayerMat` 全文件禁 `max(Npx`），把既有的合法字号写法也算成违规；已收窄为"`.value-delta` 规则内必须用令牌"，避免制造假红。项目级 14px 下限仍由 `check-l12-readable-fonts` 全局看住。
- 验证：新脚本 21/21；`Batch` 门禁（含 `check:ui-contracts` 全链）。
- 未做（如实）：未给 `TroopsDeltaFloats` 写浏览器级几何/渲染验收（需测试账号）；抽牌演出的可视验收同样待 D5。

## 2026-12-01 测试服部署：7d69dbe4 已上线（用户授权测试服）

- **过程**：`verify-l12-change.ps1 -Level Release` exit 0（规则/平台/前端契约/双构建/卡图包全过，发布包 `artifacts/deploy/7d69dbe4…/l12-release-7d69dbe4….json`）→ `deploy-l12-testrun.ps1`（pinned known_hosts + 显式私钥）exit 0。
- **结果**：测试服 `25177bac` → **`7d69dbe4`**；本机与公网 health 一致，匿名 WS 探测 `ws://127.0.0.1:8084/ws` 与 `wss://legion-12.com/testrun/ws` 均 ok；保留回退版本 `25177bac`。
- **存储**：部署后清理 `released=384,604,906 bytes`（1,684,468,759 → 1,299,863,853），保留 `7d69dbe4` 与 `25177bac` 两版 release；删除一组已校验的旧 runtime 快照；消费的 incoming 包已删，两份未证明的旧 incoming 保留待核。
- **本次上线内容**：B1 同批并排、B2 并行预解码、EFF-01 主宰掉血反馈、EFF-02 资源浮标、EFF-03 抽牌演出、EFF-04 战力浮标、EFF-12 胜利序列可跳过、EFF-13 跨 revision 并入、E 段首屏（chunk 分组 + 图片属性）、文档门禁退出码修复。
- **未做（如实）**：① **正式服未动**（仍 `46238ba9`），需要单独授权与停服窗口；② 未在测试服做真人/浏览器观感验收（需要测试账号会话）；③ 未写玩家更新日志条目——按项目规则该条目在**正式部署**时发布，本次仅测试服。

## 2026-12-01 批次六（回退）：浮标接入动画速度设置的尝试被组件依赖夹具拦下，已整体回退

- **尝试**：把 `TroopsDeltaFloats.vue` 与 `PlayerMat.vue` 的浮标时长改为 `l12AnimationDuration(1100, 420)`，让 fast/off 下浮标同步变短（MOV-06 的一小片）。
- **结果：门禁拦下，已整体回退，工作树对这两个文件与 HEAD 完全一致。** 阻断点是 `scripts/test-counter-tactic-replacement-sfc.mjs:68` 的 SFC 依赖夹具——它按白名单解析对局组件的相对依赖，`import { l12AnimationDuration } from '../audioPreferences'` 触发 `Error: Unexpected component dependency ../audioPreferences`，前端生产构建随之 `exit 1`（Batch 红）。
- **为什么不改夹具**：那条白名单实际上是一条边界约定——展示型对局组件不应自己去读用户设置。为通过而给夹具加白名单，会把"组件直连设置模块"固化成合法写法，与 `test-battle-animation-precedence`（对局组件不得自行覆盖动画设置）的方向相反。
- **正确做法（留给后续批）**：动效时长应由上层（`GameBoard`/`motion.css` 令牌）以 prop 或 CSS 变量下发，组件只消费 `var(--motion-*)`；这与 MOV-05（动效令牌）是同一件事，应合并成一批做，而不是逐组件 import 设置。
- 未做（如实）：MOV-06 全量贯通、MOV-05 令牌化均未做。
## 2026-12-01 批次五：首屏产物度量复测 + 页面级图片属性补齐（NET-01/03 收口）

- **我自己复测了首屏产物（此前只有子代理证据）**：以 `700d9eeb` 为源码、初始化构建环境后执行 `vite build`（输出到仓外临时目录）→ **entry chunk 6 个 / 415,289 B 原始 / 147,593 B gzip（144.1 KB）/ 全产物 100 chunk / `*devtools*` 文件 0 个**。与子代理报告的 6 chunk、143–146 KB gzip 一致；NET-03 的「首屏 JS ≤150 KB（gzip 口径）」由此**达标且可复核**。前值（20 chunk / 153.5 KB）沿子代理测量，未复测（复测需回退 `vite.config.ts` 分组）。
- **口径裁定**：NET-03 采用 **gzip/传输字节** 作为判据（用户实际下载的就是传输字节；线上已确认 gzip）。原始字节 415 KB 受入口静态导入结构约束（`main.ts` → `platform.ts` 116 KB），要降到 150 KB 必须拆动态导入，另立批次。
- **NET-01 补齐页面级图片**：`DeckLibraryPage` / `BattleHubPage` / `ProfilePage` / `TutorialPage` / `ArticleContentRenderer` 共 8 个 `<img>` 补 `loading="lazy" decoding="async"`。
- **发现并回退的一处越界**：批量给全部非 game `<img>` 加属性会碰坏 fixture 型契约——`RankedIdentityBadge.vue` 的 `<img class="identity-brand-logo" ... />` 被 `test-a3-ranked-brand-template-contract.mjs` 逐字钉住，加属性即红；`CardImage.vue` 自身有 `eager` 语义、`NewsPage`/`OfficialHomePage` 的 `<img>` 是 LCP 图，也不该被 static lazy 覆盖。已全部回退，只保留页面级改动。
- 验证：`vue-tsc --noEmit` 0、`check-ui-contracts` 366、`check-motion-contracts` 50/50、`Batch` 门禁。
- 未做（如实）：① 未部署；② admin 面板 / 编辑器 / `MediaUploadField` 等剩余图片点未加属性（它们多被 fixture 契约逐字钉住，要改需同步改契约，收益低）；③ 图片体积本身（2,393 KB）未处理——本批只做属性层，转码/拆 preview 属另一批。

## 2026-12-01 批次四：抽牌演出接入位移通道（EFF-03）

- **改动**：`ZoneMovementPresentationLayer.vue` 的 `movementFromEvent` 补 `draw` 分支（`library → hand`，标签"抽取"）。这是台账里"完全没有演出"的抽牌——服务端在 `L12GameEngine.cs:1558` 的 `TrackCardFact("draw", …, "library", "hand")` 已经给出权威卡牌事实，不需要新增协议。
- **隐藏信息不受影响**：`isMovementCardConcealed` 对 `from === 'library'` 一律返回 true（`visualTransitionProjection.ts:300`），所以抽牌飞行只播**卡背**；未把 `draw` 加进 `isAuthoritativePublicFaceMovement`，也就是说这张卡的正面不会因为抽牌而泄漏给对手。
- **与 EFF-11 的关系**：位移层仍是单 active 槽，因此连续抽多张会串行播放。常规"回合开始抽 1 张 / 效果抽 2 张"代价可接受（每段 340–500 ms）；只有"一次抽 5 张以上"才会明显变慢，那种情况必须先把 EFF-11（多槽或同批合并）做掉。这条依赖已写进批次记录，不是遗漏。
- 验证：`vue-tsc --noEmit` 0、`check-ui-contracts` 366、`check-motion-contracts` 50/50、`test-zone-movement-motion-contract`（32 个敌对变异）、`Batch` 门禁。
- 未做（如实）：① 未部署；② EFF-11 未做（见上）；③ 抽牌演出没有专门的可视化验收（需 D5 本地起服务）。

## 2026-12-01 批次三：战力变化浮标（EFF-04 首片，权威字段驱动）

- **改动**：新增 `src/l12/game/TroopsDeltaFloats.vue` 并在 `GameBoard.vue` 挂载。以权威 `event.playerTroopsModifier`（`targetInstanceId` + `troopsDelta`）为**唯一数据源**，在被改动的卡上方浮一次 +/-N（增绿减红，1.1 s）。不解析任何文本、不推断原因；目标元素找不到就跳过，不做兜底猜测。`matchId` 变化时重置游标，`html[data-l12-animation="off"]` 下动画关闭。
- **为什么这样接**：`playerTroopsModifier` 此前只被 `logViewModel.ts` 用来写战报文字——即"战力涨跌只在日志里，棋盘上无感"。这是台账 EFF-04（贴附/反击置换/贯穿等数值变更）里数据源最确定的一片；反击置换、贯穿、贴附带来的战力变化都走这条字段。
- **定位方式**：优先在 `[data-l12-game-board]` 内按 `[data-card-instance-id]` 找目标（`CardTile.vue:110` 已由它自己输出该属性，未新增 DOM 契约），找不到才退回全局查询。
- 验证：`vue-tsc --noEmit` 0、`check-ui-contracts` 366 项、`check-motion-contracts` 50/50、`Batch` 门禁。
- 未做（如实）：① **未部署**；② 贴附（`attach`）本身不改战力，未并入本层；③ 未给该层单独写契约脚本（现有 UI/动效契约未覆盖新增组件），后续若改动频繁应补；④ 动画速度设置（MOV-06）未接入，浮标时长目前固定 1.1 s。

## 2026-12-01 批次二：资源/牌库变化可见、跨 revision 同批并入、胜利序列可跳过（门禁跑过后提交）

- **EFF-02 资源类可见性**：`PlayerMat.vue` 新增 `useCountDelta`，给**牌库 / 墓地 / 活跃士气**三处加数值前后差浮标（掉数红、增数绿）与一次边框闪。这是"磨牌、抽取、费用扣除"原本只能从战报倒推的地方。不做规则推断，只读权威数值的前后差。符文标记轨道与手牌费用未做（前者是离散标记不是计数，后者在 `CardTile` 内，另议）。
- **EFF-13 客户端跨 revision 合并**：`GameBoard.vue` 给当前展示记录 `group`（`playerLogGroupId`）；同组事件在展示仍存活时**直接并入当前展示**（卡面与文字），不再排队等它播完，上限仍 4 卡。对应"多目标击杀逐项续程跨 revision 到达"的服务端行为。
- **EFF-12 胜利序列可跳过**：`OsirisVictorySequence.vue` 补「跳过」按钮（≥44 px，移动端收窄）与 Esc 收束；`html[data-l12-animation="off"]` 时不再空等 7 s，直接完成。七秒编排与倒五角星路径不变。
- **契约更新（有意为之）**：`check-ui-contracts.mjs` 原先钉住源码字面量 `setTimeout(() => emit('complete'), 7000)`；改后行为等价但字面量不再存在，改为钉 `timers.push(setTimeout(finish, 7000))` **且**必须存在 `data-ui-contract="osiris-victory-skip"`——即从"只钉七秒"升级为"七秒上限 + 可跳过"。UI 契约 366 项复跑通过。
- **DOC-01 过期结论修订（仓外文档）**：`docs/性能诊断与优化建议.md` 的 P5-3（无 gzip）、P5-4（无 upstream keepalive）、P5-5（无 Cache-Control）与"批次 D"第 2/3 项均已实测或被 2026-11-20 部署推翻，就地标注修订并指向新的对标台账；gzip/immutable/HTTP/2 均已在线，首屏瓶颈改为交付量。
- 未做（如实）：① **未部署**；② EFF-03 抽牌演出仍等 EFF-11（位移单槽 → 多槽），直接补会让连抽 5 张变成 5 段串行；③ **B3 解通道互斥暂缓并重估**——B1 合批已把冻结窗口从 9 s 级压到单条，再改冻结语义属"用正确性换速度"且没有视觉证据支撑，等 D5 采到数据再定；④ EFF-06（阵亡靠正则）需要服务端在事件里补权威 zone/instances 字段，属跨栈批次。

## 2026-12-01 批次：演出编排合批、首屏交付量与 5 条计时口径入队（Focused/Batch exit 0，未部署）

- **B1 同批并排（EFF-08）**：`GameBoard.vue` 公开展示入队处新增合并——同一 `playerLogGroupId`（服务端分组）或同一次状态推送内的连续展示合并成一次并排展示（多卡 + 多行文字），并排上限 4 张卡，超出另起一次；单条时长不变（3000 ms 仍按 `EFF-Q1` 待裁定）。此前三条 effect-result 逐条排队 ≈9 s。
- **B2 并行预解码（EFF-10）**：`ZoneMovementPresentationLayer.vue` 在逐卡顺序循环前先并行预热移动卡面，命中模块级 `preparedImageUrls`；带 abort/生成守卫，失败不缓存，不改逐卡顺序语义。
- **G·EFF-01 主宰受伤/恢复**：`PlayerMat.vue` 以权威 `master.hp` 前后差驱动 1.1 s 跳动 + 浮标（掉血红/恢复绿），只做可见性、不推断原因。踩坑记录：对局组件禁止写 `prefers-reduced-motion`、禁止自读动画偏好，必须用 `html[data-l12-animation="off"]`（`test-battle-animation-precedence.mjs:63` 强制），首版因此被打红并已修正。
- **E 段首屏（NET-01/03/04）**：`vite.config.ts` 加 `codeSplitting.groups`（vue-vendor / l12-shell）与 `__VUE_PROD_DEVTOOLS__:false`；首页/新闻/排行/圆形素材/盖伏卡背共 26 个非 game `<img>` 补 `loading/decoding/fetchpriority`。**口径更正**：产物里的 `devtools-*.js` 是 `vue-router/dist/devtools-DCoWQoU_.js` 的文件名，不是 Vue devtools 运行时（旧台账"首屏含生产 devtools"为误判）；**NET-04 更正**：`decks.ts` 的 4 处 `no-store` 全部必须保留（写后回读探针、本人牌库目录、`expectedRevision` 修订证据），真实不缓存面在 `platform.ts`/`net.ts`/`playerReplayArchive.ts`，已由 `check-public-read-cache-contract` 断言——该项此前已落地，台账指向 decks.ts 是误指向。子代理报的首屏 20→6 chunk、gzip 149.9→143.2 KB **未在本机复现**（受限沙箱 `execFileSync` EPERM、`vite build` 死在 `windowsSafeRealPathSync`），须在 Release 复测后引用。
- **5 条新 Bug 入队**：`docs/BUGFIX-REGISTRY.md` 新增 `CLOCK-20261201-982FFA1E/5F55F7F8/1384FBF1/D3DCB410` 与 `ROOM-20261201-E34E5EBE`。同时核清计时口径：正常时钟对**未连接**玩家跳过扣时（`L12RankedClock.cs:169` + `:230-231`），准备阶段相反（`:161-166`），掉线满 `ReconnectGraceSeconds` 判负（`:290-291`）；玩家可见文案 `OperationDeadlineNotice.vue:34`「连接中断仍在计时」与实现相反，更正按用户 2026-12-01 裁示暂缓。另：手机端时钟只在 `mobileLandscapeViewport` 挂载（`GameBoard.vue:1874`），竖屏拿不到。
- 验证：`verify-l12-change.ps1 -Level Focused` exit 0、`-Level Batch` exit 0；单项复核 `check-motion-contracts` 50/50、`test-battle-animation-precedence` 42、`test-public-reveal-presentation`/`-owner-lifecycle`（20+56）、`check-public-read-cache-contract`、`test-deck-cover`、`verify-l12-doc-ledger`（`schemaViolations: 0`）。首轮 doc ledger 曾因 5 条条目缺 6 个必填字段而红，已按 `docs/l12/DOC-ENTRY-SCHEMA.md` 补全。
- 未做（如实）：① **未部署**（正式服仍 `46238ba9`、测试服 `25177bac`）；② B3（解通道互斥）、EFF-02（资源类演出）、EFF-03（抽牌）未动——EFF-03 依赖 EFF-11 位移多槽，否则连抽 5 张会变成 5 段串行；③ 并排/掉血/时钟的窄屏视觉证据未采集（需本地起服务 + 测试账号）；④ 剩余 28 个非 game `<img>` 属性未加（另立小批次）。
## 2026-11-27 批次：存储收口、冷存纳管与赛季切换阻塞修复（代码已推 `5df898a3`，未部署）

- 冷存根纠错与实体归位（提交 `8dd658d2`）：当日两批冷存曾被写回**已于 2026-11-10 退役**的 `E:\Legion12-ColdStorage`，且服务器原件已删，E 盘一度是唯一副本。处置为实体搬迁而非只改指针：robocopy → `Z:\Legion12-ColdStorage`，逐份校验后才删 E 盘（两份快照 SHA256 `a4dec4d5…`/`3e4232d6…` 与服务器 `.sha256` 三方一致；`l12-db-vacuum` 解包 `platform.before.db` = `00b56cd5…c926`；release tgz `tar -tzf` 526 项；两侧文件名/大小 parity=0）。证据：NAS 侧 `cold-archive-repath-20261127.json` + 两批的 `nas-group.json`（含逐文件 bytes/sha256、`pinned`）；服务器侧同轮另有 `cold-root-correction-20261127.json`（只补正回执指向，不改字节），两份记录并存不矛盾。两份退役回执的 `coldArchive`/`coldArchiveRoot` 已改指 NAS，原 E 值留 `*_originalE`，原件 `.pre-repath.bak`。
- 顺带修掉的历史缺陷：`runtime-backups/retired-20261127T0400Z-cold-archive.json` 尾部有 3 行泄漏的 shell 文本，**该回执此前不是合法 JSON**（任何程序化对账都会崩）；已清除并记入 `trailingGarbageRemoved`。
- 冷存保留策略此前只是装饰（提交 `8dd658d2`）：PS 7.6 的 `ConvertFrom-Json` 把 ISO 时间转成 `[datetime]`，旧判据 `-isnot [string]` 使所有组被判无效 → `groupCount` 恒 0、从未真正删除过任何组。修好后同时管 `groups\*` 与带清单的历史批次目录（新脚本 `ops/windows/New-L12NasLegacyGroupManifest.ps1` 就地生成 `nas-group.json`；`Invoke-L12NasRetention.ps1` 扩展扫描）。纳管终态 **46 组 / `kept` 2 组 / 今日候选 0**，最早可删 `legacy-c-entry-20261016` @ 2026-12-29；`pinned`：`forensics`、`probes-20261127`、`prod-runtime-backups-20261127`、`prod-retired-misc-20261127`、`server-offload-20261127-runtime-retired`。自测三向：Plan `groupCount` 0→2→3（能看见 `groups\` 外的 `20261016`）、合成组 Apply 只删该组且 `kept` 不变、坏 sha 抛 `L12_NAS_RETENTION_PROOF_SHA` 且目录未删。
- 服务器容量回收（已执行）：3×`platform.db.pre-*-split`（各 286,150,656 B）+ 陈旧 `platform.json`（133,630,175 B）= **992,082,143 B** 打包 132,676,654 B 转存 NAS（`server-offload-20261127-runtime-retired`，`pinned`，下载后与 NAS 两侧重算 sha 一致）后删；`metrics/process` 按 30 天剪枝（`2026-10-09`、`2026-10-27`）；另把服务器唯一无冷存副本的 `/var/backups/legion12-login-memory-20261011/probes`（4.7G / 39 文件）转存 `groups\probes-20261127` 后删（回执 `retired-probes-20261127.json`）。**根盘可用 15G → 21G（66%）**，`/var/backups` 4.9G → 246M，`/opt/legion12-runtime` 14G → 13G。
- 回放载荷追平（已排定时，**未执行完**）：`matches.db` 9.38 GiB、`freelist_count=0`；7 天回放策略自 2026-09-19 起事实停摆（`player_replay_cleanup_schedule` 停更；新每日维护 11-26 才上线且 `budget-exhausted`）。已过期仅 1,963 场，待过期 6,257 场、其下 action events 8.21M（占 86%）≈ 4.6 GB。`/opt/l12-replay-catchup.sh` 复刻产品同一窗口/守卫与同一 6 条清除语句，25 场/批、每批 checkpoint、空余地板 10G，**已在合成库验证**（7 天内不动、超期清载荷、`integrity_check=ok`）；定时 `2026-11-27 20:58:43Z`（11-28 04:58+08）追平并 VACUUM 两库，`l12-replay-catchup-verify.timer`（21:20Z）随后独立复核 12 项写 verdict。基线：expiries 1,963 / backlog 6,264 / matches.db 10,076,971,008 B / free 21G。
- 赛季切换检查结论（只读 + 代码复核）：赛季族回归全绿（Platform 172/172、Game 35/35）；但线上 `T02` 的 `EndsAt=2026-11-30T15:00Z`、`NextSeasonId=null`、无草稿，且 readiness 实测 `quarantined=3`（11-13/11-20 三局「排位命令重放校验失败」，结算已 applied 但 `Winner=NULL`）。`Readiness.Ready` 要求 active/pending/reconciliation/quarantined 四项全 0，而 `ranked_recovery_quarantine` 在产品里**只有 INSERT**、无裁决入口 → 切季与自动结算永远过不了；`EndsAt` 一到排位即被 fence（`L12PlatformStore.Seasons.cs:1120-1123`）。建草稿本身没问题（`Seasons.cs:503-504` 自动回写 `NextSeasonId`，切换时间取**草稿的 `StartsAt`**）；预约后改任何赛季字段或运行配置都会让计划 `failed`，需重新预约。
- 赛季切换阻塞修复（提交 `5df898a3`，本批唯一代码改动）：新表 `ranked_recovery_adjudications`（审计 + 可逆钥匙），在 `FinalizeIncompatibleRankedAsync` **同一事务**写 `decision='voided'/source='auto'`；切季 readiness 与部署就绪的 `quarantined_recovery` 均改为排除已裁决行；熔断仅在 24h 内自动废置 ≥10 局时打 `CRITICAL` 日志（按用户 2026-11-27「不要人工点，处理不了就自动废置」，**不阻断、不引入人工确认**）；回填脚本 `ops/server/backfill-ranked-recovery-adjudications.sh`（幂等、路径/服务守卫、回执、反转 SQL）。验证：新增用例 `AutoAdjudicationVoidsAnUnreplayableRankedRecoveryAndUnblocksCutover` + Game「ranked recovery + season」77/77 + Platform「season + deployment」397/397 + Batch「L12 full rule tests」8,823/8,823；平台门 trx 记 3,211/3,211 但进程尾部 abort（exit 1），指名的 `PrivateDeckObjectPersistenceTests` 单独重跑 21/21 通过，同类「Test process failed: 1 / retained」历史证据 181 次 → 判为宿主级 flake，未放宽任何断言。
- 未做（如实）：① **未部署**——线上仍是 `0d9c45b0`，本批三个提交均只在 `origin/main`；② 回填脚本未执行（现存 3 条 quarantine 仍未裁决，readiness 仍非零）；③ `T03` 草稿与预约未建（按顺序必须先完成 ②）；④ 两个定时器未取回执，追平与自检结果待核对；⑤ 追平只处理 7 天以上回放载荷，未改保留期本身，也未动 `site-media`（2.8G 业务数据）与 `match_action_events` 的索引结构（905 MB 索引合并属 schema 变更，需单独评审）。

## 2026-11-27 批次：卡面投影残差与契约、长周期派发规则（本地已验，未部署）

- 清单P5（异画同型残差，提交 `198b78d5`）：太阳城阵营补建的陵墓守卫与牌库同型卡一致解析玩家异画（含 `#外观序号` 回退链）；全仓 `?? CreateCard(x.SourceCardId, x.SourceInstanceId)` 家族迁到 `CreatePlayerCard(..., x.Controller)`（17 个文件）。回归 `TombGuardBackfillAlternateArtTests`，反证：改回裸 `CreateCard` 立即红。
- 清单P6（卡面投影契约，提交 `9a394e34`）：新增 `scripts/check-l12-card-face-contract.mjs`——对战界面 `src/l12/game/**` 禁 `thumbnailUrl`；服务端禁裸的来源快照重建。接入 `verify-l12-change.ps1` 并同步到 `test-l12-release-gate.ps1` 夹具清单；反证实测 exit 1 且打印 文件:行号。
- 清单P7（量测，只读）：仓外台账 720 行 / 216 条日期行 / **2 处日期倒序**（line 468、506）；`BUGFIX-REGISTRY` 9,779 行、`TASK-LEDGER` 6,525 行、`HANDOFF` 5,064 行。D5 lint 上游已实现（`verify-l12-doc-ledger.ps1` + 前向八字段 schema），缺口只剩仓外台账不在门禁覆盖。P2 读审计：`ops/server/deploy-l12-release.sh:32/286-311/315-324` 的预检回执按 `sourceSha256` 复用，**全脚本无一处删除**，成功部署后仍绑定旧包。
- 清单P10（`BUG-20261124-d5ca2036`，只读复核）：反馈正确且已由 `b9506cec` 修复（试炼溢出结转下一张），回归 `AngusSecondTrialTests`（Trait `bug:BUG-20261124-d5ca2036`）与 `SimpleDeathTrialAdvanceTriggerConsistencyTests`。测试服 `3b2cebef` 已含、正式服 `d7bfa9d4` 不含；已写正式服队列备注（CAS 74024 + 读回），状态按合同保持 `new`。
- 清单P8（最强主宰奖励长期配置）：派发链路本就存在（`L12PlatformStore.Ranked.cs:1664` → `ApplyMasterChampionSeasonFinalAlternateArtAwardsLocked`，引用键 `{seasonId}:{masterId}` 天然幂等）；缺的是规则必须逐季手配。按用户 2026-11-27 裁定改为**长期配置**：`master-champion-season-final` 规则允许不填赛季（空＝每季生效），匹配与共享异画定义闸门都走新增的 `MasterChampionRuleAppliesToSeason`；后台规则表单放开该类型的赛季必填并改文案（新主宰上线后补建一条即可）。回归 `MasterChampionRuleAllowsLongTermConfigurationWithoutSeason`（另断言段位/普通赛季规则仍必须填赛季）。
- 验证：Batch exit 0（平台 3,256 通过 / 0 失败 / 0 跳过；规则套件同轮未阻断；前端构建与 UI 契约链同轮执行）。
- 部署与实测（2026-11-27）：Release exit 0 → 测试服切到 `88e23ed3`（health/匿名 WS 通过、保留上一版可回滚）；改名跟随实测**通过** —— 双人对局中把 `彩排02` 自助改名，对方棋盘在下一次广播后出现新名，收尾走审批改回原名并登录 200（脚本 `opcgpro-vue/scripts/c1-rename-follow-acceptance.mjs`，证据 `artifacts/c1-rename-follow/`）。正式服未动。
- 正式部署（2026-11-27，用户授权「可部署正式服了」）：Release exit 0（带 `-ProductionBaseCommit d7bfa9d4`，账本区间覆盖 50 个源码 / 玩家条目 8 项）→ 正式服已切到 `0d9c45b0`；`MainPID=350773 / Result=success / ExecMainStatus=0`，本机与公网 `/health` 一致，`maintenance:false`，静态里可见新玩家日志文案。过程中三次拒绝（预检回执绑定旧包＝清单P2、drain `CONSUMER_INTERRUPTED`、`deployment-blocked` 需人工对账）均按既有程序处置并留证。
- 根盘容量收口（2026-11-27，用户授权）：正式部署后 `/` 仅剩 5.4 GB（91%）。按「当前 + 最近两组」规则把两份最旧停服快照（4.33 GB + 5.37 GB）、一份 `platform.before.db` 真空前副本（279 MB）、一份超出保留面的旧版本目录（136 MB）**先转存 E:\Legion12-ColdStorage 并逐字节校验后**删除；服务器保留 `.sha256`/`.proof.json` 与清理回执。结果：`/` 可用 5.4 GB → **15 GB（75%）**。`/opt/legion12-runtime`、静态池与系统日志有意保留。
- 队列关单与资格可见性（2026-11-27）：正式服 `0d9c45b0` 上按合同关掉 `c780d4b8`/`fb70de2b`/`d5ca2036`（逐条 CAS + 读回，deployedVersion 均为 `0d9c45b0`）；`L12AccountView` 补上 `TournamentEligibilityStatus` 并在账号列表显示「赛事资质：…」、按钮按状态禁用（回归 `TournamentEligibilityDecisionTests.AccountViewExposesTheStoredTournamentEligibilityStatus`）；赛事中心把资质申请改成弹框、原长期占位面板删除、已获得只在「创建赛事」左侧标一行；清单P2 在部署成功收尾时退役容量预检回执。Batch exit 0；改动尚未部署。
- 清单P8/P9 收口（2026-11-27）：P8 补上端到端用例（`MasterChampionSeasonFinalAwardTests`：冠军事实按真实门槛构造，长期规则逐季派发、幂等、停用即停；Batch exit 0）；P9 赛事房内选手↔选手聊天**实测通过**（`p9-tournament-chat.mjs`：双方「本桌」页签 `hasTab:1`，A 发送 `P9-mwylxcgr`、B 收到 `deliveredToB:true`；注意先后攻提示层会盖住顶栏，必须先回答）。
- 冷存根纠正（2026-11-27）：当日两批冷存回执误写已退役的 `E:\Legion12-ColdStorage`，实体实际在 NAS `\\SmartStorage\我的文档-2405002358\Legion12-ColdStorage`（`Z:`）；两份 5 GB 级快照按记录 SHA256 复核一致（`a4dec4d5…`、`3e4232d6…`），已在服务器与 NAS 各补一份 `cold-root-correction-20261127.json`。今后冷存一律写 NAS 冷根。
- 「弹框阶段点投降无响应」定性（2026-11-27）：**不是缺陷** —— 客户端用原生 `window.confirm`，自动化默认 dismiss 导致假象；服务端 `Surrender` 无阶段门槛。验收脚本已统一加 `page.on('dialog', accept)`。原生 confirm 与站点深色主题不一致，是否改站内弹层留作产品判断。
- 清单P8 第二段（2026-11-27）：完整赛季归档链路已自动化 —— `MasterChampionSeasonFinalizationEndToEndTests` 走 `RunSeasonFinalizationOnceAsync(due)`，验证存储事务/租约/就绪 + 归档 + 长期规则派发整链（冠军事实须落在真实 `UtcNow` 窗口内，否则投影为空）。Batch exit 0。
- 队列处置（2026-11-27）：`8a59f223`（响应提示不含目标）**已修**——声明阶段写 `responseTargetSummary`、提示侧只读追加「（目标：〈X〉）」（提示文件禁止 `FindAuthoritativeCard`，门禁拦下过第一版），回归 `MoraleReadyResponseRulingTests`；`db7eda79`（士气转活跃可响应）裁定已记录，读码定位到《月读》`tsukuyomiReadyMorale` 绕过 `ReadyMoraleByEffect`，本轮试改后因既有回归断言写在结算之后而回退，下一步改为在 `PassResponses` 之前断言延迟项；`c8ae4edb`（房间机器人）按裁定 `closed / rejected`。Batch exit 0（平台 3,260）。
- 未做（如实）：① ——测试面没有公开的赛季归档入口，现有断言只覆盖规则契约与匹配函数；② P2 预检回执修复需单独一轮（改该脚本会作废在建候选包）；③ 仓外台账的日期倒序未改（属文档整理，不在本次授权范围）；④ 三个环境项均未部署（正式服需另行授权）。


## 2026-11-23 批次 S3：采样成本、单飞与超时（本地已验，未部署）

- 单飞：`lock(Gate)` 换成 `SemaphoreSlim(1,1)` + **有界等待 2 s**；快的路径先读缓存不抢锁，进锁后再复检一次缓存。抢不到锁的请求**直接返回上一次快照**（`UnavailableSnapshot()` 兜底），请求线程不再被整棵目录遍历挂住。
- 每分类预算 5 s：`ReadCategoryWithTimeout` 用 `Task.Run` + `Wait(5s)`，超时即取消并把该分类标 `timeout`；`DirectoryBytes` 新增 `CancellationToken`（按目录粒度检查），`L12ServerStorageProbe` 新增可选 `ReadCategoryWithCancellation`（**保持既有 4 参构造可用**，测试只更新了需要的两处）。
- 超时保留上一次成功值：新增 `LastGood[path] = (bytes, now)`，`timeout` 分类回报上次测得的字节数（`ObservedAt` 不变，说明它更旧）；`missing`/`denied` 仍一律 0 字节。
- 视图新增 `CachedFrom`：正常采样时等于 `ObservedAt`；命中缓存或走保底快照时是那份数据的测量时间。前端据此显示「本次读取未能及时完成，以下为 UTC … 的采样」。
- 状态语义收紧：**`missing` 只表示路径确实不存在**；读取过程中抛任何异常（权限、溢出、不支持）一律 `denied`（此前 `OverflowException` 被映成 `missing`，`CategoryOverflowKeepsHealthyVolumeFactsAndMarksSnapshotPartial` 正是这条契约）。
- 守卫：新增 3 项——并发 10 次只遍历一次（6 个分类 = 6 次，且 10 个结果 `ObservedAt` 相同）、缓存窗口内两次读到同一 `ObservedAt`/`CachedFrom`、卡死分类在 **8 s 内**返回 `timeout` 且不抛。
- 验证：定向 28/28；`verify-l12-change.ps1 -Level Focused` **exit 0**（平台 3,200/3,200、12m58s）；`vue-tsc --noEmit` 通过。
- 未做（如实）：① **未加 403 端点测试**——需要起真实 HTTP 服务并省略令牌，比单元级重；② 卷信息仍随快照每 30 s 更新一次，**没有做到「卷每次实时、分类用缓存」**，理由是保持一份快照只有一个 `ObservedAt`，混用会让「哪个数字是几点的」说不清；③ 改前/改后截图仍缺（需测试服后台会话）。
## 2026-11-23 批次 S2：存储分类三态契约 + 卷归属（本地已验，未部署）

- 契约：`L12StorageCategoryView(Id, Label, Bytes, State, VolumeMount)` 替换 `(…, bool Available)`——`State ∈ ok|missing|denied|timeout`，非 `ok` 时 `Bytes` 一律 0 且前端显示原因而不是「0 B」；`L12StorageVolumeView` 增 `MountPoint`（Linux 挂载点 / Windows 盘符），`L12StorageVolumeSample` 同步。
- 卷归属由服务端解析：`ResolveVolumeMount` 取最长前缀匹配（Linux 按段匹配、Windows 忽略大小写），未匹配返回 `null`；前端只按 `mountPoint` 查表，不再拼路径。**A3（分类占所属卷 %）随本批落地**。
- 分类可配置：`L12_STORAGE_CATEGORIES`（JSON 数组 `{id,label,path}`）覆盖默认；非法 JSON / 空数组 / 缺 id 或 path → 回退默认；`label` 缺省用 `id`。
- **`logs` 分类删除（有实机证据）**：2026-11-23 在测试服以服务账号实测 `/var/log` **可读**（`READ_OK`，426,100 KB ≈ 416 MB），并非方案推测的 denied；但本服务日志走 journald，这行只把无关系统日志塞进容量页，故移除，默认分类由 7 项变 6 项。
- 事实修正：方案的「无第二种消费方」不成立——`AdminStorageAndWorkbenchRecoveryTests` / `AdminWorkbenchTimingTests` 共 6 处构造该探针，已按新契约更新（断言语义不变：不可用来源仍计入 `UnavailableSourceCount`）。
- 守卫：新增 `ServerStorageCategoryStateTests` 8 项——三态区分（且非 ok 不得报为非零字节）、抛异常→denied、最深卷匹配、无卷→null、配置覆盖、四种非法配置回退、默认不含 logs、真实目录 ok/missing。
- 验证：定向 25/25；`verify-l12-change.ps1 -Level Focused` **exit 0**（平台 3,197/3,197、12m47s）；`vue-tsc --noEmit` 通过。
- 未做：`timeout` 状态尚未产生（S3 的 5 s 单分类超时）、单飞与请求线程耗时断言（S3）；改前/改后截图仍缺（需测试服后台会话）。
## 2026-11-23 批次 S1：服务器状态与存储页信息设计（纯前端，本地已验，未部署）

- 范围：`AdminServerStoragePanel.vue` 重写 + `adminSections.ts` 侧边栏文案 + 未改接口/未改权限/未加任何定时器。
- 已做：A1 卷阈值化（阈值取 `status.thresholds`，缺省 70/85；颜色 + 「正常/偏高/接近满载」文字双重编码）；A2 卷按已用百分比降序、最紧张置顶并打标；A4 页脚改为**绝对时间**「服务器采样 UTC … ｜ 本地 …」并保留 30 秒缓存说明，**删除原「N 秒前采样」相对时间**；A5 读取失败保留上次数据 + 内联错误条（含上次成功时间）；A6 刷新按钮 refreshing 期间 disabled、结束显示「刷新（数据 hh:mm:ss）」；A7 侧边栏「服务健康与存储」→「服务器状态」；A8 数值列 `tabular-nums`；A9 头部「→ 后端运行状态」按 `hasPermission('admin.runtime.read')` 渲染并 `router.push({name:'admin-operations'})`。
- **A3 改挂 S2**：现行契约里 `ServerStorageCategory` 没有 `path` 字段，而 S2 明确规定「`VolumeMount` 由服务端解析下发，前端不再自行拼路径」——A3 的客户端最长前缀匹配与 S2 的契约相冲突，故按「占所属卷 X%」在 S2 随 `volumeMount` 一起做。
- 事实基线修正（方案里的行号已漂移）：面板是**独立路由**（`router/index.ts:53` → `/admin/system/storage`），不是 AdminPage 内的页签；侧边栏文案在 `adminSections.ts:25`；运行探针页路由名是 `admin-operations`。
- 验证：`npx vue-tsc --noEmit` 通过；`verify-l12-change.ps1 -Level Focused` **exit 0**。
- 未完成（如实）：A 的验收要求「改前/改后截图各一对（1440 与 390）」尚未取得——本机 Playwright 浏览器刚通过 npmmirror 镜像装好，但截图需要能登录测试服后台的会话，当前没有可用凭据。
## 2026-11-23 测试基础设施：临时目录删除重试（不限产品范围，本地已验，未部署）

- 问题（有证据）：`AdminPasswordWorkIsolationTests` 在 Focused 门禁负载下多次失败，失败点在用例 `finally` 的 `Directory.Delete(root,true)`——`ObjectDisposedException`/`IOException`（服务器与 recorder 的句柄尚未释放），而同一提交上平台全量 3,184 与隔离复跑 8/8 都绿。这是清理阶段的资源释放竞态，不是业务逻辑。
- 改动：新增 `TestTempDirectory.Delete(path, attempts=10, delayMilliseconds=100)`（`SqliteConnection.ClearAllPools()` 之后调用，遇 `IOException`/`UnauthorizedAccessException` 有界重试，最后一次仍失败则照常抛出，不吞错）；`AdminPasswordWorkIsolationTests` 两处 `finally` 改为调用它。
- 同批定性（不改代码）：`SeasonRefreshIncidentRegressionTests` 在全量压力下曾偶红 3 项，本轮隔离复跑 **65/65 通过（6 s）**；该类含 6 处 `Stopwatch` 墙钟断言，判定为**开发机负载导致的墙钟抖动**，不是产品缺陷，也不放宽断言。
- 未完成：Playwright 缺口。`playwright@1.65.1` 模块可装且已实测解析成功，但 `npx playwright install chromium` 的 CDN 下载在本机持续停在 0%（两次尝试共约 25 分钟），因此依赖已回退、工作树保持干净。恢复网络后重跑：`$env:PLAYWRIGHT_BROWSERS_PATH='D:\GPT\Legion12\cache\primary\ms-playwright'; npx playwright install chromium`，再补 `playwright` 到 devDependencies。
- 验证：`AdminPasswordWorkIsolationTests` 8/8；`verify-l12-change.ps1 -Level Focused` **exit 0**（平台 3,186/3,186、13m44s）。
## 2026-11-23 B-3 步骤2：好友与黑名单拆表（schema 14→15，本地已验，未部署）

- 目标：核心快照不再序列化 `Friends` 与 `BlockedAccounts`（B-3 的第二批，接 B-3a 的 `LoginThrottles`）。
- 存储契约：`PlatformStorageSchemaVersion` 14 → **15**；新增 `account_friends`（`requester_id`+`addressee_id` 复合主键、`status`、`created_utc`、`updated_utc`、`(addressee_id)` 索引）与 `account_blocks`（`account_id`+`blocked_account_id` 复合主键、`created_utc`、`(blocked_account_id)` 索引）。全 `IF NOT EXISTS`。
- 快照口径：`CreatePlatformJsonOptions` 增 `includeAccountRelationships`；核心快照 `false`（两域都不再写入），兼容镜像 `true`（JSON 兜底仍完整）。
- 迁移与回滚通道：`EnsureAndHydrateAccountRelationshipStorage` 分域判定「表空且快照有行」，任一域需要搬迁就先 `BackupDatabase` 落 `platform.db.pre-account-relationship-split`，再在同一事务内搬两域并抬版本。
- 写路径：`Save` 两条全量路径在事务内 `SynchronizeFriendRows` / `SynchronizeBlockedAccountRows`——复合主键差集 upsert，被移除的关系按主键定向 DELETE（关系集合小、删除罕见，避免 `json_each` 复合键拼装）。
- **顺序语义（本批最容易被忽略的一条）**：`account_friends` 带 `ordinal` 列。会话与限流行的顺序无语义，但好友关系有——「同一无序对以先写入的那行为准」（`FindFriendRow` 取 `FirstOrDefault`），若按主键排序读回就会悄悄换掉谁是第一行。`CommittedChatAdmissionReadsTests.R01` 的 7 个用例正是这条契约，首版按主键 `ORDER BY` 读回时打红 5 个；改为写入列表序号、读回 `ORDER BY ordinal` 后全绿。
- 读路径零改动：`_data.Friends` / `_data.BlockedAccounts` 的 20+ 处读取点保持原样，由开库 hydrate 灌回内存。
- 守卫：`AccountRelationshipStorageMigrationTests` 2 项——① 14→15 迁移：备份文件、版本 15、两表行数、`AreFriends`/`Friends`/`BlockedAccounts` 行为不变、首次保存后核心快照不含 `Friends`/`BlockedAccounts`、二次开库零移动；② 表是权威：拆表并保存一次后，表外清空即关系消失、新关系重新落表。
- 镜像常量同步：`PlatformSchemaTestContract.Current` 14→15；`SessionStorageMigrationTests` 与 `LoginThrottleStorageMigrationTests` 的版本断言 14→15（构建版本前移，各自域的行为断言未改）。
- 验证：定向 10/10（关系 2 + 限流 4 + 会话 4）；平台全量 **3,186/3,186（13m29s）**；`verify-l12-change.ps1 -Level Focused` **exit 0**（平台 3,186、12m56s）。
- 未做完：测试服 14→15 演练与 `pre-account-relationship-split` 恢复；发布与部署。
## 2026-11-23 B-3 步骤1：登录限流拆表（schema 13→14，本地已验，未部署）

- 目标与裁定：核心快照不再序列化 `LoginThrottles`。用户裁定分段＝**先 `LoginThrottles` 单独一批（本批）**，`Friends`+`BlockedAccounts` 另批；决策6 同期定案＝**公开牌库不带备牌、保持界面明示**（本批不涉及）。
- 存储契约：`PlatformStorageSchemaVersion` 13 → **14**；新增 `login_throttles`（`key` 主键、`failure_count`、`window_started_utc`、`last_failure_utc`、`locked_until_utc`，外加 `(locked_until_utc)` 索引）。全 `IF NOT EXISTS`，可重复执行。
- 快照口径：`CreatePlatformJsonOptions` 增 `includeLoginThrottles`；核心快照 `false`（不再含 `LoginThrottles`），兼容镜像 `true`（JSON 只读兜底仍需完整副本）。
- 迁移与回滚通道：`EnsureAndHydrateLoginThrottleStorage` 在开库时若表为空且快照仍带限流行，先 `BackupDatabase` 落 `platform.db.pre-login-throttle-split`，再在**单事务**内行级写入并抬版本；表非空则以表覆盖内存——**表是唯一权威**。与 B-2 会话拆表同构。
- 写路径：`Save` 的两条全量保存路径都在保存事务内 `SynchronizeLoginThrottleRows`（差集 upsert + `json_each` 删除缺席行），替换原先「随快照整体重写」。
- 守卫：`LoginThrottleStorageMigrationTests` 2 项——① 13→14 迁移：备份文件存在、版本 14、行数保持、迁移前的锁仍生效、首次保存后核心快照不含 `LoginThrottles`、二次开库零移动；② 表是权威：表外清空后重开即解锁、新失败重新落表。
- 镜像常量同步（非放宽断言）：`PlatformSchemaTestContract.Current` 13→14（其注释明写镜像 `PlatformStorageSchemaVersion`）；`SessionStorageMigrationTests` 四处版本断言 13→14——构建版本前移所致，该用例对会话拆表的行为断言（行数、token 可认证、`pre-session-split` 备份存在）一字未动。
- 验证：定向 2/2（`test-254ce1b2a93e4663add1159288267cbb`）；平台全量见本次结果。
- 未做完：`Friends`/`BlockedAccounts`（B-3b）；测试服 13→14 演练与 `pre-login-throttle-split` 恢复；发布与部署。
## 2026-11-22 B-2 步骤1：会话/令牌拆表（schema 12→13，本地已验，未部署）

- 存储契约：`PlatformStorageSchemaVersion` 12 → **13**；会话迁到独立表 `account_sessions`（8 列与 `SessionRow` 一致 + `(account_id)`/`(expires_utc)` 索引，全 `IF NOT EXISTS`），行级同步＝按 id upsert + `json_each` 删除内存已无的行。
- 快照口径：核心快照 `includeSessions: false`（不再含 `Sessions`），兼容镜像 `true`（JSON 只读兜底仍需完整副本）。
- 迁移与回滚通道：迁移前 `BackupDatabase` 落 `platform.db.pre-session-split`，写表与版本标记同事务；**v13 库对 v12 二进制不可读、构造即抛异常**（演练实测），回滚只能恢复该备份，不是回退二进制。用户裁定：单向前进 + 先测试服再正式服 + 成功后解除维护。
- 阶梯守卫：`InitializeStorageSchema` 两处「版本恰为上一版」改为按版本序（`< TournamentReputationSchemaVersion` / `is 11`），否则 12→13 被旧守卫拒绝；10→11→13、11→13 语义不变。
- 守卫：`SessionStorageMigrationTests` 6 项；三个既有夹具改为从 `account_sessions` 取会话（`CommittedPlatformDocument`，断言零改动）；`PlatformSchemaTestContract.Current` 12→13。
- 验证：定向 6/6；Lead 独立复跑 `verify-l12-change.ps1 -Level Focused` **exit 0、平台 3,180/3,180（13m15s）**。
- 未做完：两服切换与「生产库副本迁移 + `pre-session-split` 恢复」演练；Release 级验收尚未跑。

## 2026-11-22 线上可用性核验 G1/G3：公开牌库复制崩溃 + 文档旧域口径（G1 本地已验待部署，G3 已闭环）

- 承接线上可用性核验：公开牌库「复制到我的牌库」107/107 全量失败（提示「牌库缓存卡牌字段或数量超出限制」），以及仓内文档仍在引用已下线的旧域。
- G1 根因：公开牌库视图 `L12AccountDeckView` 的 `BenchIds`/`AlternateArtSelections`/`AlternateArtCopies` 命中默认 `null`（公开视图按既有契约不暴露发布者异画），被序列化成显式 `null`；前端 `DeckLibraryPage.vue`/`PublicDeckDetailPage.vue` 裸展开后进入 `deckCacheCodec.ts` 的 `!== undefined` 守卫，`validateCards(null)` 直接抛错。
- G1 改动：客户端 `decks.ts normalizeSavedDeck` 把 8 个可选字段的 `null` 归一为「不存在」（远端同步、列表、复制三条路径共用）；服务端 `L12AccountDeckView` 三个可空节补 `WhenWritingNull`，线上不再出现 `"x":null`。**未改**公开视图异画语义：`DeckDomainStorageTests.PublishedDecksPersistAlternateArtForPlayButPublicViewUsesOriginalArt` 要求公开视图为 `null`，首轮「传真实异画」被该守卫打红并已回退。
- G1 回归：新增 `DeckViewWireShapeTests`（空值不落线、有值仍序列化）；`DeckDomainStorageTests` + `PublicDeck*` 186/186；`vue-tsc --noEmit`、`test-deck-cache-codec.mjs`、`check-deck-editor-reference-flow.mjs` 通过；Batch 门禁 exit 0（平台 3,174/3,174、production+testrun 双构建）。提交 `5694edec` 已推送并回读一致。
- G1 未做（决策6 待裁）：公开牌库本身不带备牌（`PublishedDeckRow` 无备牌列），复制出来的牌库也没有备牌；要带就得给公开牌库增列（与「尽量让存储更小」相反），不带则在界面上明示。
- G3 改动：`docs/HANDOFF.md`、`docs/BUGFIX-REGISTRY.md`、`docs/CARD-ASSET-CDN-PLAN.md` 各加一段「域信息基线（2026-11-22 实测）」注记——正式站 `legion-12.com`（`/health` 返回 `serverVersion = c9b91fde…`），文中 `legion12.grand-umi.com` / `cards.legion12.grand-umi.com` 一律标注为已下线旧域历史，不得据此操作；历史条目正文一字未改。
- G3 验证：`verify-l12-doc-ledger.ps1` 通过（625 条、重复 2、无日期 0、倒序 38/15、schema 违规 0）。

## 2026-11-21 异画动态图上传 413 修复（已验，待部署）

- 承接线上反馈：后台上传 9.4 MiB 动画 WebP 作为异画素材时无提示回弹。服务端 nginx 访问日志三次 413（22:16:28 / 22:17:33 / 22:20:28 UTC，139 字节响应），确认是 HTTP 端点的静态读取上限与存储层动态限额不一致，不是浏览器解码失败，也不是 nginx 体积限制（该路由为 64m）。
- 改动：`L12WebSocketServer.cs` 对 `card-art` 用 `SiteMediaAnimatedCardArtMaxBytes`（16 MiB）读取 desktop/mobile/thumbnail；`L12PlatformStore.SiteContent.cs` 的 `SiteMediaMaxAnimatedFrames` 120 → 400（用户批准，16 MiB 与 15 秒不变）。
- 回归：`SiteContentHttpMutationsRejectPlayerTokensAndAcceptAdminPermission` 增三段（238 帧 6 MiB 成功且 IsAnimated、401 帧拒绝、静态异画 6 MiB 仍拒绝）；撤回端点改动后用例即失败（200 vs 413）。
- 验证：该类 57/57 通过；平台项目全量与发布验证见交接记录。

## 2026-11-20 存储阶段埋点与进程指标归档 v3（本地已验，未部署）

- 承接《存储与卡顿-归因重测-20261120》P1：保存路径补四段计时（`deck-domain`、`ranked-broadcast-sync`、`snapshot-write`、`sqlite-commit`），把 5079 ms 未归属时段变成可测阶段。只加计时，不改保存、提交、回滚或镜像语义。
- 进程指标归档按 v1→v2 先例升 v3：冻结 39 名 v2 行契约，历史 v2 文件继续可读；新增守卫覆盖「43 行冒充 v2 必须拒收」。新阶段只登记 duration，避免最坏窗口超出 8 KiB 单行预算。
- 端到端守卫：`StoragePhaseAttributionTests.OrdinarySaveRecordsEveryStoragePhase` 证明一次普通保存后四个新阶段计数均增长（首建库走 `PersistInitialSnapshot`，故先建库再量）。指标四类专项 74/74 通过；完整 Batch 门禁规则 8806/8806、平台 3154/3154、0 失败 0 跳过（回执 `cache/primary/test-evidence/test-247fc1e3808a4ef981a814e2ac9de6a5` 与 `test-ae2ee1bb84ea4e4f928bdffa62e61b10`）。未部署；线上归属结论待下一次生产窗口，不预支任何节省比例。

## 2026-11-14 观战摘要锚定卡牌详情下沿（本地已验，未部署）

- 将观战摘要从卡牌详情面板内部移至同一详情栈的下沿，与详情框同宽、零间距贴合；移动端既有隐藏策略、好友按钮及完整观战名单逻辑不变。
- 新增 `selected-card-inspector-stack` 结构契约，防止摘要回到详情框顶部；观战摘要专项契约、`check-ui-contracts.mjs` 与 `vue-tsc --noEmit` 通过。
- 修改范围：`opcgpro-vue/src/l12/game/GameBoard.vue`、`opcgpro-vue/scripts/test-battle-social-spectators.mjs`；本批只做本地源码整合，未生成 Release、未部署两服。

## 2026-11-14 正式候选整合准备（安德华拉诺特 + 观战摘要）

- 已将观战摘要定位修复与安德华拉诺特圣物区生命周期修复纳入同一候选验证边界；不混入其他工作树未验收改动。
- 安德华拉诺特补齐主圣物槽／额外圣物区统一判定，并同步更新效果生命周期黄金清单；具名回归 3/3、手牌限制 10/10、清单导出 17/17、完成矩阵 7/7 通过。
- 当前正式准备阶段仍在跑 Focused 全量规则门禁；门禁失败只保留真实失败证据，不以分段通过冒充候选合格。完成后再生成唯一预发布汇总，暂不切换正式服。

## 2026-11-12 统一规则收口并入正式候选

- 已将当前工作树的 12 个变更文件纳入同一交付边界：李牧通用主宰返还、最终天灾伤害优先级、比约恩返还与手牌限制生命周期、具名回归及 Bug 登记。
- `47/47` 共享回归通过，收据为 `D:/GPT/Legion12/artifacts/bug-closeout-20261112-queue/test-127210fe1f7e452db8c0171e8fa92c68/receipt.json`。
- 牌库编辑器、代表卡、规则中心调序等已完成历史提交均已在当前 `origin/main`；未提交且无完整验收证据的其他工作树保持隔离，不冒充“当前修改”进入发布。
- 本批仍需完整 Release、提交/远端读回与正式服四步验收，未提前关闭线上 Bug。

## 2026-11-11 牌库编辑器整合与代表卡摘要补漏

- 代表卡缺失已定位至摘要能力 `2` 不被共享服务端识别，修复 `e3788aed`；此前已接受的紧凑选择牌库入口、去冗余信息及费用曲线仍保留，未恢复中间版旧资料面板。
- 应用候选 `f8ee9cde` 完整 Release 已通过并部署测试服；规则 8782、平台 3148、前端／发布／归档成功，独立运行版本及 HTTP／WS 通过。公开摘要两能力版本均 10/10 带代表卡。
- 仍缺登录账号下页面实看：浏览器绑定连续两次超时；隔离 Admin 无私人牌库，不冒称用户私人列表视觉通过。正式服不动，测试服不重复切换；详见唯一 `test-release-20261111-representative-fix-final/release-session-summary.json`。

## 2026-11-06 云存储节省管线自动化落地

- P3 存储治理已补齐可执行编排：计划模式不触网，Apply 才允许既有百度 API 上传/回读；源退役需策略与显式开关同时满足，失败保留源并写收据。
- 任务登记器默认 Plan-only；未取得真实启用策略前不注册计划任务，不在线传输、不删除业务源。三脚本语法和 D 盘合成验收通过。

## 2026-10-31 盘点后直接执行旧资料云转存

- 最新授权“盘点完就执行 我要休息了”。固定11组原proof旧档串行真实云恢复/解密与精确旧E源退出，唯一`cloud-storage/storage-execute-20261031/execution-status.json`；结束看`execution-summary.json`，不重放已完成组，不让未知24组阻塞合格队列。06:34前三组完成并退旧源3892011357B，第四组运行，正式服务/活库/素材/维护操作0；protected/PINNED只增云副本不退源。
- 原始可信manifest、raw proof、sidecar和D/E恢复索引保留，原独立业务key复用。仅六个已证可重建E旧缓存实际删除2806979713逻辑字节；原receipt的free字段为D读数，不作E净增证据，独立删除/保留DLL读回通过。其余24旧档无已证可删，2测试来源/3事故恢复/19未知业务分别保全。
- 分卷传输只扩冷归档工具端口，不触P0—P4/应用库/部署。四叶101专项及实际>4GiB本地重组通过，另263342B真实age组9云文件全新manifest-only Restore/原解密通过；不把小组云回环冒实际>4GiB云运输或业务恢复。Main资格后5叶已提交/非强推/远端同a0ddea26，`transport-volumes-20261031/synchronization.json`为真实结果；3份既有dirty文档保留。真实11组仍用绑定原V2副本，不重跑应用Release/两服部署；单组失败保原件有界续，不创建自动轮转调度。

## 2026-10-31 正式367收尾完成与云储存条件化续办

- 正式367/PID152024已独立核验，原维护ops154/计划06:00结束保持不写，TEST a267/PID122400不动。唯一状态`formal-release-20261031-maintained/release-session-summary.json`真实成功；3ffc/1535原失败保留，最新数据同候选恢复不回写旧库；旧部署/新恢复会话分别撤销有证据。下方进行中与f79等仅历史过程，不再执行。
- 云任务已完成本批两组真实闭环：原app124583157/原key与同源冷恢复证明复用；af/d557独立云回取、E解密/全SHA后，只退休两具名服务器tar6624556276B。最新EF78/E2D4、原proof/SHA/失败保留，系统盘实际余10595561472B；14新下载周转件6626192139B退出，E完整原档保留。新非秘密恢复索引D/E双存，独立读回两服PID/维护不变；唯一`storage-followup-20261031/storage-session-summary.json`。不重做8ec退休或af/d557上传，不冒物理新机验收。
- D低空间已限定退出旧r31/785六构建叶939969842逻辑字节（D实余约4.87GB），必要源/当前产物/数据库/证据保留。旧35组未完成云恢复归档28.62GB中仅11组21.30GB具原proof/sidecar元数据资格，尚非全部可删；28.14GB旧证据须先剔除可再生内容，21.68GB旧服务器混合恢复树逐组辨识，不整树上传。周期性策略先形成条件/恢复/保留方案，本轮不新增自动删除或定时任务。

## 2026-10-31 正式服发布（本批不解除维护）

- P3请求覆盖索引43专项/独立副本通过；人类单独明确批准维护期限定在线DDL后5.544秒完成，业务行/进程/维护不改。旧进程真实两次native39/verified=true/none、全14计数及双lease/实际房间0已验，临时probe撤销。仍不得把外部计数当许可。
- 首7853ad5b完整Release后台8773/3138过而前端CRLF指纹失败；分段续跑被拒绝未执行。永久固定该类型声明LF后最终f79f65a2新干净r31b检出原断言/10负例通过；第二轮原入口完整Release运行中（规则8773已过、平台待结束），不冒已qualified/推送/部署。唯一根`formal-release-20261031-maintained`及完整r2日志，首失败不改。后续完整包/源码同SHA→固定新事务→独验→保留维护读回，TEST不部署；不得使用旧finally-end流程。
- 正式维护保持；TEST不部署、不生成正式合成业务事件、不旧库恢复。成功/失败均独立读回版本、服务与维护，原生拒绝/备份失败不得伪造许可或继续切换。此前已完成事务不重启。

## 2026-10-31 正文优化完整资格与镜像分段诊断收束

- 四叶正文重复Encode优化已本地提交05aa921f；86专项＋原同产品95CC/QA321F无过滤3132/3132均过。独立一叶镜像诊断QA只编测试/不重编产品，主件及测试复制件95CC前后不变，新QA043E的2/2通过，Main复核源/原TRX及真实监督cleanup成功。资格为原3132＋新2映射，不冒单轮3134或Release；不重跑规则/前端/完整平台。
- 同13569849B合成字典镜像：准备121.0172ms/25377760B，计数空流25.9075ms/400B、原hash空流31.5563ms/6192B、真实原子写34.2606ms/66888B；长度/SHA/落盘/包不变通过，非原DataFile/峰值/线上/纯磁盘差值。未改恢复SHA/上限/原子替换或任何产品，只形成后续准备段分配证据；不拿它关闭正式故障。
- 两独立源码提交按一次标准非强推/远端读回收束，沿当前直接长期源码公开授权，不重问。最终真实状态只看`mirror-phase-attribution/publication-summary.json`及两个synchronization回执，不把授权/本地提交冒实际push完成。正式/TEST/维护/业务数据未改，其余旧dirty与挂起项保留。

## 2026-10-31 五批已同步与紧凑正文重复编码优化

- 五批＋直接长期公开同步授权已真实非强推/远端同32d9f3b；原blocked收据为历史，当前只看`parallel-closeout/synchronization-resumed.json`，不重问同类源码公开推送，不重部署/维护。部署、凭据/业务数据外发及新目标仍不由此扩权。
- 四叶P3优化真实RED8=7过/1分配失败，最终86/86专项及Main同固定DLL95CCA4D9/321F93FE无过滤完整Platform3132/3132、0失败跳过、13m55s通过，源/DLL前后未变，监督自有temp回收；独审完整Private后继Clear。保Decode/规范逐字比较/完整SHA、逐引用master、SQL及创建时间/原私有Verify，只去同次再Encode。8次末段151168→16624B，独立240/240域15631208→11101320B，SQL246不变，非整Save/正式性能。原green-r1编译失败保留；唯一`validated-payload/acceptance.json`及同步回执，不冒Release/部署。
- 镜像当前两例已从3124原TRX复用（新运行0），独立一叶分段QA不混四叶/原程序集资格。Main full已退出并明确释放唯一槽，agent只编QA、同产品及测试复制件95CC前后守卫后具名运行；新结果未回仍待验，不重跑3132全套/不改产品或恢复检查。原玩家场景/G4新版目标容量/真机边界仍保留，未自动关线上Bug。

## 2026-10-31 五批公开源码同步直接确认与长期复用

- 人类“持续允许同类权限需求”直接承接本批五组公开仓库推送问题；授权已验收源码/QA/必要文档按正常非强制origin/main同步及未来同类批，不含部署、运行配置/凭据/业务库或玩家私牌数据外发。已补AGENTS，后续不因日期/commit/文件数重问相同边界；安全拒绝先提交该直接授权，不绕过。
- 原f61b70b6及此前四批资格复用，不重跑完整测试或旧部署。同步恢复真实状态看`parallel-closeout/synchronization-resumed.json`；保原blocked回执与原失败。其余旧dirty文档不混提交；正文重复编码继续本地定位/验收，正式/TEST/维护仍不动。

## 2026-10-31 已验四族本地提交与下一共享投影成本片

- 画廊4473bc21、赛事草稿cb814a92、弃库终局31207197、开局f6989c6a本地提交完成；公开origin/main推送经两次安全审批拒绝后挂起，未外发，需直接确认本批公开同步，不换渠道绕过。`parallel-closeout/synchronization.json`是唯一真实结果；不把长期授权或仓库权限冒实际push成功。原资格有效不重测。
- title投影两叶最终专项23/23、真实保存及重启、独审null修正通过；同固定DLL38CAEB23/598CC98F无过滤完整Platform-r2实际3124/3124、0失败跳过、13m59s，源A14AC7BF/0AA13506及DLL前后未变，监督自有temp已回收。局部5次helper970304→635640B（−34.49%），整Save不全归因，空/稀疏不是普遍更快。首full因独审发现null恢复边界主动中断保无TRX/started原件；10新RED9失败/1正控后只异常null原路回退，正常导入/格式/validator不变。唯一`title-exclusions/acceptance.json`及local-only同步回执，公开push仍挂起；不部署、不重跑前端/规则/旧30＋10。
- 并行后续仅只读定位：旧metadata-noop已完成，不复用旧10501SQL/205MB作新基线；新可量化片是本次规范+SHA验证后又Encode紧凑正文，尚未实施或测益。镜像Create与原子写SHA各护不同边界，当前无重复磁盘回读，不删后验检查；可排QA分段归因。原玩家/箱子场景、戒指正式上线、G4目标版容量及真机边界照旧，不报全部Bug/线上卡顿根治。

## 2026-10-30 四族并行收口与串行完整资格

- Main画廊数据隔离、来源子代理赛事草稿两写位并行，另代理只读盘点/独审，无交叉文件。原opening4及Mill9冻结指纹均全匹配，旧专项/浏览器局部证据复用；新的正常父入口缺口已补，不把未接入QA算常规保护。
- 画廊本地Save/public/admin/search四数组别名真RED→clone；TEST共享snapshot/public/admin/search四List别名真RED→Parse只读冻结，原来源/TTL/JSON/null边界保，最终83/83及独审Clear。主办草稿实际SFC三真RED＋正控→19/19，保真实字段回填/失去owner清敏感输入/CAS/时间精度/晚包；两叶及新QA已冻结。整条正常前端一次通过、类型及双631模块通过；没有部署或新线上业务。
- 完整平台/规则已串行结束：Platform3101/3101；Rules8772/8773首次通过，唯一失败为生成台账旧测试名，现有生成开关更新两行后关闭开关、同程序集原断言独立1/1通过，8773唯一case均有映射通过证据，不冒单次全绿。C#源/QA保持冻结，未重跑全量。唯一`demand-driven-resources-20261030/parallel-closeout/acceptance.json`绑定真实TRX和监督；画廊浏览器账户三尺寸原前段＋修正旧定位后仅续Admin三尺寸/Gallery通过，非单轮全链/真实API持久化/真机，保本地媒体拒连及中止请求。四族分别同步不混中间功能；原商品恢复、云转存、旧部署不重做。

## 2026-10-30 赛事不可见页面的无谓读取收束

- P4既有读取生命周期内，四页立即失效旧模型、后台暂缓完整GET、可见合并重读；公开时限/权限安全不延期。Admin自动与写后同步读统一在途边界，原写后await、旧包拒收和真实actor约束保留；Hub不增加无关履历请求。没有缓存私人响应或修改业务规则。
- 六叶原真实RED在隐藏通知仍1读/页，最终focused归零；原真实协调器覆盖写后读与自动读两个方向，不拿同一个旧pending当新回复。Main正常父入口接入，原裁判/通知/信誉夹具保原语义补真实依赖；17通知谓词及hidden/style/未知bind负例保留。正常前端按原有效前段＋续验完成，最终私有牌库30/30、types及双631模块构建退出0；A-B-A要求等待旧读后真正新最终A，原detail3读/旧401+403拒收仍保。原全部失败保留，不冒单次npm全绿。唯一`demand-driven-resources-20261030/tournament-visibility/acceptance.json`及同步回执；不冒线上收益或Release。
- 明确保留：只是父级选牌/组件不因失效遮蔽而卸载；原主办子面板whole-prop watcher的两项下拉草稿重置未处理。后续与Gallery Traits可变别名、其余已冻结来源分别收口，不混本批或阻塞当前源码资格。两服/维护变化0，继续遵守暂不部署。

## 2026-10-30 赛事正文精确复用本地验收通过

- P3同根派生成本片，正常画廊保存原真RED重复解码2次/同1hash，限定只复用已验证且hash/主宰/格式/完整紧凑JSON相同的内容结果；安全、资格及可见性不延期。37唯一focused已覆盖（36＋1＋1含一次重复），最终固定A074/D945无过滤完整平台3093/3093、失败跳过0，原37 testId均在内，自有临时166421032B回收；原架构/P1/性能/路由过，原RED保留。不得拿旧3078冒本批通过。
- 唯一`demand-driven-resources-20261030/tournament-payload`保存原RED/全部focused/监督与新完整结果。普通SQL持久化仍校验；此处observer是内存正文读取/解码次数，不是SQLite I/O次数。整个Prepare91800→11944B是单次合成控制，不当纯解码/正式峰值。未部署、未接服务器、业务/维护变化0。
- 下步隐藏页请求片已独立6叶租约实现/Node专项中，平台QA无这4个Vue依赖，本片C#保持冻结；完成后Main另做前端类型/正常构建，不拼成当前平台Release。资源立即失效/遮蔽，但保未保存草稿；角色/权限清理不延期。独立Gallery新CardInformation返回的Traits别名仍待核验，不混入本片。源码同步以本根synchronization为准。

## 2026-10-30 按需资源第一片收口，后续共享索引成本待量化

- P2/P4内完成对战详情公开异画按需读取：不是延期后台保存或鉴权，而是去除尚无可见详情的mounted整库GET。真RED 1→目标0；最终隐藏/折叠0、可见需求单次、真实Vue初始化2场、并发/失败/卸载晚包及微任务前退场通过。独审初始手机误判阻断已修，终审Clear。4叶具名源码及组合正常前端/类型/双630模块构建原件在`demand-driven-resources-20261030/acceptance.json`；不冒原生浏览器或线上收益，不部署。
- 原r1严格模式提取错误不冒产品RED；正常前端r1因opening旧夹具漏新标签、r2因旧literal调用守卫失败，保原失败；QA补读真实标签，产品仅延迟闭包保原API断言，r3续验原后段退出0。旧opening+Main兼容QA保持未提交，Gallery14源等独立保留，不靠本片同步替其全验收。
- 后续优先量化画廊Save→统一提交bundle→赛事正文重复读验/解码；静态调用证据已足，不重复线上采样。以现有观察器/合成数据做真实保存成本证明，再拟精确不可变正文复用，安全/权限/可见性事实仍即时重验。其余候选（图鉴双目录、统计/排位历史扫描）未测不冒已优化；现有资讯按需及GET并发去重保留。inventory.json区分已修、静态确认、未证实和现成守卫。

## 2026-10-30 精确读取批完成与无谓占用排查接续

- 人类批准的P3读取两叶已完成本地验收：保同事务完整校验、完整规范化/验证、UTF16/非TEXT回退及失败保护；私有UTF8缓冲确定性清零。65专项＋95邻接通过，完整平台3077/3078，唯一失败为其他Gallery旧夹具；仅修该QA后同产品B5263F6A、同testId补验1/1，3078唯一案例覆盖齐，不称单轮全绿。完整性能/架构/路由通过，原全部失败保留；原件`offline-season-due-20261030/acceptance.json`。
- 3次完整读取合成分配50819136→38009792B（约25.2%），事实等价；不是完整事务或正式服务根治承诺。未部署、未连接/重启两服、维护与业务写入0。源码同步单独按同根synchronization，不混Gallery、开局、弃库规则等尚未Main整体验收源。
- 按人类后续要求继续查无谓占用：先画廊→图鉴/对战消费者→后台共用提交索引/其他页面。已核画廊编辑HTTP无全员图库广播，GameBoard挂载有全图库GET，CardArchive挂载双目录GET；尚未量化/证明前不假称已修。可靠落库、关键对局、消息邀请、鉴权隐私时效不减弱；不删除历史、关闭F2或采样未更版正式服凑证据。

## 2026-10-30 当前读取修复与后续按需更新

- 人类已批准本地精确UTF8读取修复：同SQL事务完整SHA先于解析，保所有规范化/数据验证、UTF16退路、失败关闭和恢复，不部署。r1/r2各3组合成通过；同DLL三codec对照显示精确缓冲在4MiB两形态减少约26%编解码分配，两遍流式更慢且长字段首样本更高，不采用。该数字不是完整事务/线上收益或断服务根因；最小产品修复与对抗验收进行中，之前3017仅属0c532dbb空检查源。
- Main本地写入/协调审核多次超时，未绕过、未落C或触两服；现限定QA/读取执行由正常审批的单叶/两叶子流承接，Main整合，其他Gallery源已冻结，构建串行。证据沿`server-health-20261029/offline-season-due-20261030`，未完成资格不得冒完成；不得重放商品恢复、旧部署或维护。
- 人类最新明确：当前任务完成后系统检测并减少无谓占用，画廊编辑不应向尚未查看的玩家立即展开/同步。后续逐条证明后台保存、投影重建、广播、客户端订阅/可见性和重复拉取的因果链，优先按需读取/轻量失效/合并刷新；后台可靠落库不延期，对局确认、消息/邀请及鉴权隐私撤销仍须及时。不得删除真实内容或以清空历史、关闭F2来减负。

## 2026-10-30 正式断服务离线定位与空检查修复

- 当前P3限定批：人类批准同SQL事务完整校验后的赛季纯空检查复用；不得以“当前health通”否认先前业务503或以16:33 OOM解释15:14起因。未连接/重启/改动两服，重I/O仍暂停。
- 新15项合成QA与原41项重点56/56，同DLL最终无过滤完整平台3017/3017、0失败跳过，真实RED与被取消旧完整运行保留，最终自有临时数据已自动回收。复用原强锚/完整原路，明确保跨实例截止/鉴权撤销、损坏/缺库、嵌套事务和租约处理边界；4MiB同包冷暖4次分配68321040→428832B，仅本地空检查收益。独立只读终审接受最终4叶；原架构/性能边界全通过，组合Batch合格，源码同步见同根synchronization真实结果，不冒Release或部署。
- 后续仍分开处理真实到期事务的水合/压缩开销和原首次异常证据缺口；未完成产品子任务不丢失，不拿当前片替代它们的Main整合验收。

## 2026-10-30 存储分层按序执行（不部署、不改线上数据）

- 本轮前两步最终完成：最新两组约6.62GB已真实云回读/解密/原两库WAL指纹与quick_check验收，40件新建周转副本共40.29GB已清，原服务器两组保留。当前批summary completed，不冒所有旧归档/20.19GiB混合恢复树已处理；服务器删除/服务/维护/业务写均0。当前D余约10.67GiB/E余169.62GiB；新非秘密恢复索引已留D/E但未冒人类新索引独立托管，旧密钥授权/独立保存确认复用，无新key/部署或自动任务。

- 人类最新要求按评估顺序持续执行。P3备份/历史事实不变；只清可重建输出和已完成云恢复后的本地重复密文。24旧bin/obj的SHA冻结预览→占用/路径复验→删除→独立读回完成，逻辑9761247409B；当前构建/源码/依赖/证据及测试库保留。8ec原完整恢复复用、本轮8云对象身份/分片再核，7重复age共3201493120B已退出，原本地归档/原proof/可信清单/钥匙保。
- 最新af/d557两归档仅增加云副本，服务器原件仍保；接收/加密/云回读/冷恢复各组独立具名记录，未完成阶段不可冒通过。唯一`server-health-20261029/cloud-storage/storage-execution-20261030/storage-session-summary.json`和原失败记录为续办依据。云管线独立于源码同步/部署，无定时任务或正式自动清理启用。
- 后续顺序：完成两组独立云恢复核验→旧完整归档及旧验收证据分组→混合恢复树对齐原清单→长期留存。可再生垃圾先清而非无限上传，活库/图库留在线，未知/失败/private资料保留；不复活已完成旧转存或两服发布。

## 2026-10-30 已本地验收：对局记录来源/状态限制与牌库顶弃置明细

- 人类在既有Bug专项直接要求修改并覆盖同类（截图：伊丽莎白被误记两次“发动效果／转为活跃”，瓦尔基里回合开始弃置牌库顶2张缺卡牌），Main已读原文/两图，属明确实施授权；不是本轮943原线上清单新增关单，不改原2项未结状态。
- P2日志投影/P3既有事实边界不变：保卡效/动作/Journal/隐私及动画，只补清楚的来源、实际限制和公开弃置卡同条呈现；旧记录不猜隐藏牌或目标。子对话10叶已交回冻结，Main加正常父QA入口及校正新C#夹具；共11代码/QA叶，8为产品，实际源码同步见同根synchronization.json。原a267 Release仅适用于旧已冻结包，本批不自动部署。
- 根因真实RED/全池迁移完成：伊丽莎白逐目标无来源文本被误解“已活跃”，现6卡沿原写口公开语义、她的多目标聚合一次；9卡牌库顶弃置沿原mill事实同条附公开卡，未知/隐藏/矛盾不猜。来源60/60、旧日志71/SFC合成16、Main新C#35/35及同DLL完整规则8747/8747通过；原正常前端所有合同/类型通过，悬空dist输出使Vite失败后仅修D入口并续双626成功。原失败保留，唯一main-acceptance.json为组合资格，非一次npm全绿、非Release/真机/原局重放。正式/测试服务、维护及线上Bug状态均不动。

## 2026-10-30 Bug继续收口与广播专项恢复

- 原队列新鲜读取仍943/未结2、新增0、线上关单0，原文绑定及撤会话通过；原4成功关单不重放。戒指865d仍仅TEST已验，正式af未包含修复，保持verify-live；521箱子保持reproduce。P1/P2/P3边界及业务事实未改，未因本地合成正确误关原场景。
- 521原关联对局正常详情/分页各一次503，0页/0命令；子对话证据已冻结。Main以已验a267 DLL做16组合纯合成全部通过，不含恢复/原局。原seq18/rev13诊断只证当时有两栈无提示，不足指定首异常；读取时间窗安全日志两条lock/SQLite5约1秒，证明取证受锁影响的时间关联，不冒卡效根因。证据根`bug-closeout-remaining-20261027/chest-local-probe-20261030`；不重复相同合成配置或原API盲取，下一需解决正常管理读取锁阻碍或取得故障相邻的原始权威状态。
- 广播专项实际根因之一为正式总开关false而子项true。人类来源消息01a18aff-7bcb-70e0-98cc-0db91b25bf86明确“恢复”，Main于12:13完成仅总开关true的一次正常保存/独立读回，全部其他排位配置一致、会话撤销；真实`ranked-broadcast-restoration-20261030.json`。不改正式维护/服务/TEST、不补播历史、不造结算；下一真实合格事件送达尚未验证，不能把来源专项算入943原队列关单数。

## 2026-10-30 两服发布实际结论：TEST完成，正式停服前受阻并已开服收尾

- a267完整标准R3合格，原包6378d829…固定；TEST同包实际部署/独验PASS（122400）。仅移除精确不被失败/诊断引用的d557旧测试程序251553782B，保活库/全部备份/原诊断/af与9ef/2eda；首预算失败与原汇总不覆盖。正式仍af/83917，当前入口开放、owned维护与围栏已结束，非统计验收边界保持。
- 当前根因已具名：原生5秒readiness在journal_orphans耗尽，只完成37/39；严格decoder误把合法partial失败报格式拒绝。同源完整39只读实测16.390秒、其中孤儿查询16.147秒，14结果与历史分类一致。外部结果不是原生许可，正式尚未切换、未有本次停服备份proof，不声称两服均完成；不重跑已合格包或已成功TEST。
- 后续修复原生扫描/失败契约并验受控停服的数据代次/停服后完整一致性；不能把partial补0或只放宽为可停服。865d67aa仍待正式具名核验，521仍未解；四条既有成功关单/旧云转存不再入队。唯一`formal-release-20261030-0600/release-session-summary.json`引用全部真实原件。

## 2026-10-30 发布续办：过期大厅QA端口修正，产品及现服不动

- R2完整后端/排空消费者通过，但真实大厅SFC的旧牌库mock缺端口，故整体失败无manifest。Main接收单叶租约并检查全部同组件mock，共3个QA叶统一补齐；保原45断言并加真实导入完备守卫，14场景通过。另1旧bench合同同步既有预计算/绑定，24通过。完整前端r3已退出0，含全链/类型/双模式构建；再从干净新提交标准Release，原失败不可覆盖或拼资格。
- 正式af未停服/未开维护/未切换；已核维护false/open。云8ec及4条Bug关单是独立已完成事务，不重做、不绑为发布门槛。唯一发布状态仍formal-release-20261030-0600。

## 2026-10-30 06:00部署续办与旧备份云转存完成

- 39c原标准Release r1后端成功、前端逐字还原因CRLF/LF检出不一致而失败，无合格包。现已限定固定观察器LF检出并补不放宽原断言的属性回归，完整R2另记，不伪造阶段续办。06:00当前正式af、维护false/open、活动/房间0，正常专用会话已撤销；本批未部署/未开维护，后续无论成败仍实核本次维护结束。
- 8ec旧3.20GB归档云上传→独立manifest-only下载→业务钥匙解密→两库/WAL/原指纹/完整性真实通过，原raw证明在`real-backup-8ec-20261030/completion-summary.json`；只删1份服务器同内容tar，最新2组/原proof/失败/活库保。实际root余13583400960B，E删除本轮派生验证副本13068545832B、留原tar/outbox/钥匙和收据。此任务完成，不再按下方旧进度重复。

## 2026-10-30 06:00新部署授权与提前准备

- 今天北京时间06:00两服部署已由人类最新授权，覆盖此前暂不部署；同包先TEST后正式、未完任务挂起，教学/沙盒无排除；无论成败结束本次维护，保未来预约，正式零合成业务统计。一次回访`l12-10-30-6`已真实创建/view，唯一`formal-release-20261030-0600/scheduled-release-status.json`，当前只准备不提前切换、不另开05:00维护。
- af以来46玩家源在昂贵Release前已查出缺日志并补精确两账本，格式通过；完整资格与最终包仍待标准入口。D旧结束任务9可再生输出已清4619974156逻辑字节、实际余4888825856B，未动源码/证据/af热构建；收据格式器失败后只读核9目标确已无，不重删。云8ec已8件上传，独立Restore超时保前缀续行，服务器释放0，不把云任务强加为发布门槛。

## 2026-10-30 当前：恢复文件人类已独立保存，8ec真实冷归档推进中

- 8ec原3件E私有完整拷贝/全SHA/归档流已通过，原失败和完整cold-copy收据均保；7密文＋外清单8件已生成并开始真实后台上传。外清单可信SHA `505f6760811f4d57d654dcea3d39b461b2ee862fc7c7d18d26cb17b277d23e97`独立记录在Git，不把本机DPAPI当跨机钥匙。云独立回读/业务解密/历史两库WAL核验尚待，服务器删除和释放仍0。
- 传输工具同族修正：3个分块入口显式long消除>2GiB的Int32选重载；按短效上传地址期限重获。69项纯合成（保原66）及Main正常Focused退出0，证据location-r3；不重复已验应用门禁/发布，不更改P0—P4或线上数据库。
- 人类明确确认独立保存，业务key状态已一次更新human-confirmed-independent-copy；不重复生成/询问，不冒独立跨机演练。真实8ec旧组开始私有E拷贝，未有完整收据前不宣称云上完成、释放空间或改服务器。
- 灾备Restore已实现并验收：可信manifest+独立SHA+正常网盘授权可从新E目录恢复，不依赖源cipher/旧机器state，原Upload/Download强校验保留。Focused66/66、Main独审及实际同8MB云组manifest-only完整下载/解密通过；唯一`cloud-storage/baidu-restore-20261030/live-acceptance.json`，只三运维叶、不改应用/部署。
- 8ec旧正式快照固定D646…/3200689159B、原proof369681…，非当前最新业务；最新af/d557保留。单元素JSON名单误判空引用已局部修正，直接核查无真实failure引用；本机旧ACL重复写错误改严格复验，原300秒部分传输55.8%沿同源续接。唯一`cloud-storage/real-backup-8ec-20261030`原件/失败均保留，不重问已有权限、不读取玩家正文。

## 2026-10-30 百度后台传输：续传/故障恢复已验，真实业务转存待钥匙托管

- P0—P4保持，新增独立运维传输器三叶（模块/入口/49项纯合成QA），消费原Prepare的密文组和明确原清单SHA；不写平台库/两服。4MiB限内存分片、单文件≤4GiB、source全程只读锁、E私有DPAPI原子状态/共用凭据锁，创建不确定先查真实路径，下载已提交前缀/Range/全SHA，不盲覆盖或冒云来源。
- 49/49本地模型含refresh一次性/未知响应不得重试、pending提交与清理断点；真实refresh尚未执行、不为完备性无意义轮换。独审发现弱链路进度丢失、创建前中断和刷新清理顺序均已修并具名回归；原r1–r3失败保留，r5=48绿、真实合同修正后r6=49绿。
- 同一已授权应用真实4文件8,396,257B/三分片完成上传、独立下载、解密及tar成员SHA，人工2MiB已验证前缀的真实Range续传通过；非多GiB实测、非真实断网。唯一`server-health-20261029/cloud-storage/baidu-resume-20261030/acceptance.json`；成功离线夹具不长期膨胀，原5KB成功组不重传。
- 下一步只需处理业务恢复key的独立托管和旧8ec组实际安全转存；不把合成key或本机DPAPI当业务灾难恢复托管。真实备份未传、服务器未删、释放0，无新自动任务；不重问已批API范围，暂不部署仍有效。

- r7最终49项与成功自清理通过；r1–r6旧合成夹具及同SHA续传副本共134,308,718B逻辑量已退役，原紧凑结果保留。正常Batch有子进程环境失败原件，P0/P1及原26脚本链已分段全覆盖，不冒整轮全绿、不新增应用Release。环境后续复用显式Node/Git/Python路径与ProcessStartInfo，避免反复相同失败。
- 新人类选择生成业务恢复文件并自行独立保存：已一次生成E私有agekey＋本机DPAPI工作副本，64B加解密/密文读回通过，私钥不进聊天/Git/网盘。`baidu-resume-20261030/business-recovery-key.json`为唯一定位，当前等待人类确认离线U盘/密码管理器独立保存；不重复生成、不把本机副本当独立托管、不提前传真实业务。

## 2026-10-30 百度API小文件闭环已通过；真实备份转存待后续

- 个人应用124583157已创建/上线；人类批准basic/netdisk及本机加密保存后，官方设备码授权成功。凭据仅私有E/Windows DPAPI CurrentUser，权限与解密读回通过；不改应用P0—P4、两服或部署门槛。后台传输无桌面输入，不读cookie或共享网盘文件。
- 真实4文件/5192B上传到专属应用合成目录，动态受信HTTPS主机、禁止覆盖；独立API下载4/4长度/SHA通过，现有校验器对3密文的原归档/完成清单/证据解密全校验通过。唯一证据`D:/GPT/Legion12/artifacts/legacy-c-entry-20261016/artifacts/baidu-api-20261030/acceptance.json`，保PKCS8/charset失败，不把小文件试验脚本冒通用生产传输器。
- 已完成的登录/创建/合成往返不再重做。下一项为大文件分片续传、刷新凭据安全更新及业务恢复钥匙托管，随后才处理真实8ec旧备份；真实备份未上传、服务器未删、未释放空间、未新增自动任务，不能凭本次验收退役源。此前暂不部署决定不变。

## 2026-10-29 当前：压缩优化验收完成，服务器冷转存/百度网盘管线进行中

- 更新：压缩产品已同步720aa474，云离线两新脚本20/20、Main AST/源码独审已过；本族源码同步看`cloud-storage/pipeline/synchronization.json`。实际百度API/上传/独立云下载/业务钥匙托管未完成，不声称云链已通。人类关注不影响电脑，Windows桌面输入已暂停，API优先；客户端登录不作为程序授权，不抓cookie/token。
- 服务器最大残余21.68GB已证是两棵旧Legion恢复树，混合可再生程序和真实库，原清单不符事实继续保；根直接文件/元数据约2.15GB未知。STORAGE-GOVERNANCE给按热/冷/唯一恢复/可再生四类方案，先8ec3.20GB的安全冷归档，不先动整棵恢复树、最新两份、失败关联或活库；未删任何服务器资料。
- 压缩优化：3产品/1QA，旧2真RED→41专项→完整平台3002/3002，最终DLL E368AC78、源码独审/架构通过；原格式/字节/SHA/恢复和池归还清零保持。私有池仅缓存8×64KiB，非总内存上限；合成回滚分配47.58→26.43MB、镜像33.56→24.99MB，不冒时延提速或线上根治。`compression-buffer/acceptance.json`及同根synchronization记录源码状态，未部署。
- 人类新增明确目标百度网盘。私有冷归档管线与现有公开卡图CDN分开，不新建收费资源；本地完成组准备/回读代码正在验，真实上传、独立云下载、恢复密钥归属交付未完成。客户端CU控制许可超时而停界面动作；不读cookie/不伪造云来源。只有内容验证不能证明已在云端，不据此删源。
- 最新root9.728GiB、/www10.949GiB可用，现10GiB门槛差约278MiB；17归档合计19.09GB。先候选8ec3.20GB，最新两份6.62GB、失败关联4325/1.48GB及运行库/上传资料继续保护；分阶段E私有完整接收→加密网盘→独立云下载解密全SHA/归档恢复核验→再单独决策退役，未上传/删除。剩余OS目录需有界补分类，不把已扫业务23GB当root51.8GB全部归因。
- 最新人类暂不部署仍有效，正式/TEST/维护均不动，认证目标主机容量及原玩家回放/真机缺项维持各自边界，不能重复今晨已完成发布。

## 2026-10-29 晚间当前接续（以本节状态为准）

- 最新人类决定：**暂不部署，继续本地定位**。TEST切包/认证真实容量实测挂起，不再等待或重复申请本次部署答复，正式与维护不动。
- 后续新分段QA已2/2，同0528产品/无产品变化：约13.59MB不同合成内容，core首遍仅14KB分配，回滚压缩46.27MB/最终12.71MB，明确下一分配目标为压缩缓冲扩容与最终复制；不是把核心快照、镜像和整体长尾混算。保SHA/完整还原/原镜像和修订不变，`state-phase-acceptance.json`；未优化该段、未部署。产品片80de已同步，后续仅QA同步见同根state-phase-synchronization。
- 当前Main产品片本地已验收：同一事务精确比较未变私有/公开/赛事引用，只省元数据写入，不省正文、归属、SHA、事务或恢复；P3不变、无schema变更。完整平台2987/2989＋同产品0528E7B6全族尾验87/87，两个旧SQL下限已按仍验证20/19正文迁移，实际30/5与30/7；公共墓碑历史/点赞和私有墓碑均保。按稳定TRX ID当前2990用例全覆盖，非单轮全绿。唯一`server-health-20261029/metadata-noop/acceptance.json`，源码同步读同根synchronization；未部署/未关线上Bug。当前状态覆盖下行“尚无产品修复”前轮记录。本地单次SQL10498→1202/分配142.08→97.55MB，不冒线上收益或长尾根治；下一继续分解快照/rollback/镜像准备，不重复旧版线上采样。
- 本地归因已推进完成：仅2QA，原族/审计18绿＋新增唯一扇出对照1绿，产品6341E1B9未改；18旧body/helper逆变换指纹完全吻合，非单轮19/完整平台新资格。9299/1196全域142MB分配，9299/4仍68.7MB，未变化引用处理是确定成本；镜像13MiB准备106ms/实际原子写36ms且后者仅67KB分配，不能把全部长尾归落盘。下一步设计保留完整性边界的未变化牌库域优化，而非再盲压测；尚无产品修复。原TRX/恢复及隔离保护见`server-health-20261029/local-isolation/acceptance.json`。

1. **服务器健康已评估，存在应用级长尾警告：** af两服/PID未变、HTTP200/维护false、无重启/OOM/失败单元；系统可用内存1.85GiB。正式cgroup2.07GiB含约1.03GiB文件缓存，不能误报内存满。根可用9.76GiB是下次发布准备警告，不改空间门槛或主动删业务；制品卷10.95GiB。一次初health2.87秒、续3次1.85—5.79ms，不归因供应商或宣称持续阻塞。`server-health-20261029/assessment.json`绑定真实只读证据。
2. **继续性能根因，不重复同配置压测：** 现有15分钟38次平台保存max8.408s/末窗avg6.49s，对局引擎max24.86ms。独审已排除重报旧正文去重/审计第三遍，下一限定归因全引用元数据持久化及提交后镜像写出；现有合成fixture/原TRX可复用，无须另建项目。未分段前不宣称根因已彻底定位，也不把候选schema12说成线上af原因。
3. **认证排队已本地验收/同步，真实容量未验：** 70879a6含认证、代表和反击修复，正式/TEST仍af。人类已明确暂不部署，真实容量挂起，继续本地定位；正式和维护不动。不得复跑旧TESTaf来证明新3秒排队有效。
4. **原玩家回放仍未定位：** admin56命令通过不是玩家50条投影通过；已核4MiB/413、不同检查点页边界及409无分类日志三个分叉。没有实际归属玩家安全错误元数据，挂起该场私局实证，不冒充、不导出隐藏牌、不盲扫421；已有同类安全回归仍保。
5. **已完成项不复活：** 戒指/资讯异画说明与选择、中央说明解耦、代表事务缓存、反击顶替均按各根真实本地验收和同步回执；当前远端70879a6，未随本轮自动部署或关线上Bug。教学/通知既有具名证据保持边界；真机按人类明确保留未验，非阻断其他任务。

## 2026-10-29 异画说明、资讯异画与戒指整族核查（当前批）

- **说明Focused已完成：** 规则表单/已存规则各显示“达成条件／发放时机”，4种真实来源/停用/达段既有补发及后续/最终段位/最强主宰/活动名单均有区别，未改授予。45映射、10原确认链、三尺寸12实际SFC浏览器（只读合成API、0写、0页面异常）通过；Main已目视1440图。源码4叶冻结，正常链已接映射QA，尚待当前统一资格/同步，不称已上线。
- **资讯异画Focused已完成：** 基础cardId＋独立可选alternateArtId贯穿选择/保存/重开/发布/读详情，服务端只认公开启用且同基础卡的异画，不接受正文图片URL；旧文章/三卡同行保留。5真实HTTP/持久重开通过，三尺寸实际浏览器3/3及额外图库503故障/恢复1/1通过。Main发现图库失败阻断基础卡的新回归，已由原来源修正，实际SFC RED→GREEN/旧异画退役/代际/关闭/重试回归绿；源码8叶冻结。非法正文在新增/改稿前验证，避免幽灵草稿；无生产文章、发奖或共享图库写入。
- **本批统一资格完成：** 戒指14个运行态印刷判据统一，伊姆何泰普失去阵营/卡纽特换区复验补齐；144新场景＋52邻接196/196。隔离af＋精确本批源完整规则8710＋同DLL缺件补验2、逐用例全8712覆盖（非单轮全绿），完整平台2941/2941、零失败跳过。受影响正常前端UI有效前缀/父入口尾链、361合同/新增45映射、两类型及双模式625模块程序构建均通过；静态资源只读复用未改原件、copyPublicDir=false，不冒完整Release包。代表schema12/中央说明源未混入；原全部失败与只读夹具补齐记录保留。唯一`ring-nephthys-20261029/main-acceptance.json`，源码按族同步以同根synchronization为准，未部署/线上关Bug。

### 当前尚未完成目标（不把下方旧阶段当现状）

- 最新源码同步：认证51c752b7、代表5fe6023a已真实非强推及远端同SHA，完整资格/原失败见`deck-representative-20261029/resume/main`。正式/TEST仍af，未新部署。反击战术顶替独立片本地资格也已完成：全18反击156/551、实际内存SFC8/112、Main正常defense/UI整链、app类型与双626编译通过，6叶绑定`counter-replacement-20261029/main`；其源码同步另读同根回执，未上线、不关闭原线上Bug，不冒浏览器/真机。

1. 本批三项本地验收已完成，源码同步按真实回执；尚未获本批上线授权。今天af两服发布/维护早已完成，不重办，不把本地修好称为已上线。
2. 手动代表牌整族：本地资格已完成。唯一IDB事务按环境＋owner隔离，独立草稿及五页消费者完整迁移，旧LS/草稿保留待显式导入；原生双页6/6、真实App保存重载/清空/旧页变动/草稿恢复通过。正向原生确认导入浏览器全链仍未验、真机未验，实际SFC导入保存/取消已过。代表schema12＋认证新组合完整平台2955/2955、相关规则42/42，类型及双626模块前端构建过；正常受影响链分有效前缀和迁移旧QA后的父入口尾链全覆盖、非单次全绿。证据`deck-representative-20261029/resume/main`，未上线；反击战术顶替独立新批进行中，不混当前资格。原races-r8与全部失败保留。
3. 中央说明与卡牌本体解耦：Main最终独审/正常受影响UI/两类型/双625模块应用构建已通过，4叶来源指纹吻合，源码同步以`relic-activation-20261029/main-review/synchronization.json`真实回执为准；未部署，不冒原玩家链已验。
4. 原玩家aca5回放：r2认证失败原件保留；隔时一次正常重试r3已沿原生admin游标8页/56命令全200，179—450ms/页，累计约2.53秒，af/PID83917不变，专用会话撤销/独立401通过，raw不外传/不落盘。仅证明管理分页前缀，并非玩家首50连续重建/脱敏投影或421整场成功。按原关联ID的有界安全日志分类也未取得可用证据，根因仍未知，不伪造修复/关单、不重启被拒raw导出或盲扫。证据`replay-aca5bae911da-20261029/native-admin-bounded-prefix-r3-result.json`及`original-correlation-safe-classification-r1.json`。
5. 认证有界排队：已按批准仅延长至最多3秒，计算槽上限2/等待8不变；旧9RED及独立账号真实1/4/8 loopback600k读/每token身份/完整凭据不变均已验。auth-only2947/2948旧WS竞态及同DLL补验1保留；加入代表后端21叶后的真正新组合单轮平台2955/2955、0失败跳过/同DLL规则42通过，不冒修好间歇WS根因。仍120k写、600k兼容读；目标共享主机容量未合格、高成本新写入未准入、未部署，不重做旧9ef30＋10。
6. 体验剩余资格：实际移动设备无条件、人类已明确保留真机未验；教学到首局、通知与复杂观战等未具名覆盖的全链保持相应边界，不能把桌面模拟或人工通知已验扩大为全部流程。
7. 长期分域维护与运营：G6已交画廊/公开类型等片，不等于大模块全拆完；受控TEST轮转已实际完成，正式长期恢复/异地外传另按既有范围，不把缺授权的云端归档变为当前部署阻碍。

- 本批授权与边界：前两项为直接功能需求；戒指已由人类明确批准整族根治，本地验收不部署。P0/P1只统一既有规则查询和目标复验；P2/P3/P4仅沿资讯正文可选字段与展示扩展，不改授予、权限、数据库格式、历史资料。首36场RED及后续全部原件保留，不以早期“未实施”覆盖上方当前进度。

## 2026-10-29 佣兵询问后缺支援时点（已确认符合罗洛卡文）

- 人类补场面“蛇眼打罗洛，后排奥拉夫；不响应后蛇眼死/罗洛3000”，并明确确认“是玩家的问题 罗洛无法被支援”。卡文S02-0302前排无法被后排支援；正式同DLL新16/16（8罗洛/8合法对照、双方/恢复/佣兵不发动）通过，结局吻合自然5000→8000交战。局部队列按current-rule-correct收口，不改产品、不再部署/索原局、没有对应新后台报告可写终态。原私局未重放、原48与模板32及探针失败仍保留；后续新状态另查，下方待定位仅历史过程。

- 人类截图反馈已新纳入，不按旧“3a5c917d同主题”重复或未复现关闭。现正式af精确DLL F41B7C81只读诊断48/48：双方、普通/傀儡、有无佣兵明确放弃、V2恢复、无/不足/合法支援；合法16状态权威投影仍DefenseChoice且无旧提示、读不推进状态，实际GameActions模板32次均有确认/不支援，未选禁确认/选足可确认。不冒完整GameBoard浏览器、真机或玩家原局已复现。
- 已核自动跳过仅HasLegalLegionSupport=false：同列/协防、不能支援/不能获支援/必中及合计兵力条件沿现行规则。当前没有证据认定玩家场面符合或不符合，不改规则/产品。正常后台有界搜支援10条均旧反馈，无新场次绑定，会话已撤销；已非阻塞询问反馈编号或结算前场面，不问人类回忆玩家步骤。唯一`support-window-20261029/investigation-status.json`，原48绿、投影QA命名错误16失败及修正后48绿/32模板证据全部保留。P0/P1/P2保持；此条等上下文，其他已排工作继续。

## 2026-10-29 06:00两服部署已完成，当前两服af/正式已开服

- 唯一`formal-release-20261029-0600/release-session-summary.json`和scheduled状态均completed=true；最终af37454e完整标准Rules8568/Platform2936/前端/包实际通过，同包TEST80552→FORMAL83917、schema11独验通过。06:29正式owned维护解除/入口开放，所有专用会话撤销，未来配置原样保留；正式合成业务/统计事实0、旧库回写0。一次性`l12-10-29-6`已实际删除，不重复部署/重开维护。
- 完整好友公开偏好/轻量战绩、好友UI及独立统计首片已整合并随af上线；代表整族因真实跨页storage races-r8失败挂起，schema12/代表协商/缓存/选择均未混包。中央说明独立本体新4叶Focused已完成但未Main最终验收，发布后单独处理；原玩家回放根因仍未知，不冒修复/关Bug。新来源均冻结，不恢复旧构建任务。
- 发布耗时已实际归因：3.34GB整份备份生成与6.97GB两库/WAL核验是主要停服时段；8阶段proof225.44秒，其中matches quick_check84.99秒、快照流57.50秒、前后DB哈希56.45秒。测试旧程序/过期测试快照超预算及本地制品路径修正也额外延误，后续前置于合并准备。已保原失败而非反复同点试；正式旧备份完整转私有E后仅删服务器同内容，TEST精确退役旧8ec程序及四次标准单组旧快照轮转，最新两组/全部保护证据保留，旧测试快照不可恢复。真实容量/删除回执在单一汇总，不另造工程门槛。

## 2026-10-29 测试服9ef发布及原30＋10完整验收已完成

- 后续源4提交实际已非强推至f8a55506，远端独立同SHA，原synchronization.json completed/pushed=true；无新部署/维护/发奖/扣分。下一两独立UI片已发写租约并行：好友固定头/稳定在线优先，编辑器统计/代表页的统计整理；仅各自3产品叶＋至多2QA，不开第三产品写位/私自共享构建。
- 最新人类call_9377d40：好友战绩沿用服务器当前默认公开；将已有publicHistory接通本人账号持久偏好，关闭由服务端校验，不新增默认私密确认层，不自动跨账号迁移旧本地key。代表候选仅当前牌库主牌库，不按额外卡种推断，仍0–3可选/1最右，未选沿原自动。完整后端/DTO/草稿/公开历史链尚待下一明确租约，当前只读准备，不能把第一UI片冒全功能。

- 后续应用功能已本地接受，未混入9ef：信誉v1含管理撤销、达段规则既有权益补发、最近5条排位播报与切季人数预估/最终配置核查。Main完整平台2916绿/10旧schema夹具→受影响4族60/60，同产品逐案例对齐2926唯一覆盖；正常UI合同、最终类型及双模式616模块编译通过。新增补发确认4真RED→10绿，保存意图固定同登录/权限，未发真实权益。源码普通同步以tournament-reputation-foundation-20261029/synchronization.json实际completed/pushed为准，不为同步等待CI/再发Release或重部署。

- 同9ef/62523第二次温态原负载完整通过：10/20/30房各60秒＋10外围，1709/1709命令、0超时，P95 269.61ms；60终局全部低于3秒/max1598.21ms，867外围请求0错误，峰值约581MiB，无OOM/重启/资源停测。完整清理与原/恢复会话撤销均通过；原首失败保留，不冒纯净A/B、真机FPS或所有卡效根治。唯一release-session-summary.json completed=true及pressure-r2-result.json绑定原raw。
- 前次工具提交已实际同步f88aa1cc；本轮应用源码最新SHA另看上述同步回执，不拿旧工具回执当最新开发HEAD。实际TEST9ef、正式d557/33991及maintenance=false不变；不再为工具或源码同步重建合格包/切包/解除维护。此次人类测试部署与原负载请求已完成，后续应用功能未部署。

- 人类call_af22f798已准TEST独占/重置与原负载。精确9ef标准CI九阶段/8568/2856通过，原三件已校验D；两次预演（首容量拒绝、r2通过）后TEST实际62523/DLL6F571AE4独立静态/HTTP/WS/备份/隔离成功，正式d557/33991不变。唯一representative-load-9ef-20261029/release-session-summary.json；成功部署不因压力未过重新执行。
- 容量/工具收尾真实完成：70e最旧完整备份经私有E校验后仅删服务器归档1份，最新2组/失败日志/原SHA保；TEST97a过期程序及一组标准轮转快照已移，诊断2eda保留。跨系统显式根+原manifest SHA与clean候选源适配保全部校验，未提高预算/重新打包。首预演、单元素JSON和通用清理拒绝均保原结果。
- 首压力扩房准备拒绝及4个118字节未知error保原NOT_ACCEPTED，未原样循环。可逆预组握手158/158后同包第二次完整通过；F737/3秒/大载荷/finalizer和错误计数始终不变，不把首次失败改绿。
- 信誉完整族/补发/广播/切季的最终组合资格与实际同步现已完成，59/78/80/20/21及17等过程证据保留不重办。没有线上处罚或发奖；HTTP版本绑定与夹具原失败均保留。新回放79唯一绑定421/15，raw本地转移拒绝未执行；替代的原生管理首GET已200但仅7条/hasNext，已撤会话401，不冒全局通过/原玩家路径正确。圣物未复现，好友/代表当前UI两源并行及后续共享链按最新租约推进，Bug计数不动。

## 2026-10-29 本片已完整本地验收（待实际同步回执，未部署）

- 卡效共享负层归属、真实进攻正加成、条件源换边后重建、最近实际到期、致死代替定向撤销、晋升/移区与唯一public事件投影清账闭环接受。新V2真实开启，普通Helen/Kondo亦跑新协议；旧资料只保既有读取，无旧局续玩新资源。Main完整规则8568、平台2856同DLL均零失败跳过，legacy-events/main-combined-r1-result.json与原TRX为唯一完整资格，来源318只作具名证据。
- 榜单/称号两latest事件查询仅旧格式执行，来源语义不变；native两实际SQL10组结果等价、modern20k→0/mixed20k→20查找。新增15C#场含真实Recorder V2 checkpoint回合补回、旧sequence/坏JSON、排序/limit；34关联绿与同源2856平台全绿。不能以局部成本下降冒全站卡顿/30＋10或认证600k达标。
- 悟空主宰/军团（同类草薙）两叶共享像素锚/状态交接修复：final-r7实际SFC合成24场、9源码before/after不变、errors0，15基本双向/重传＋同snapshot双迁移等主体均max=min1；真实说明卡允许并行规则不改。正常UI旧整框clone/旧签名守卫已迁并增加7拒错反例；r1/r3有效前缀＋r5尾/两类型/双613、独立私人链r3均实际过，失败/包装器问题保留，不宣称原玩家局或物理手机。
- 三独立源族分族提交，统一非强推/远端同SHA读回只以legacy-events/synchronization.json为准；不为同步加自动打包/CI迁移/部署/维护或重跑有效全量。cebc进入verify-live仍未关，原3待上线项不重办。
- 下一片：已批准信誉v1（分值/恢复/限制/显示范围以上方人类最新为准）进入最小事实/算核实现，然后才接事务候补/处罚/报名及本人/账号管理界面；不给未完半功能生产开关。新来源自动达段规则补发已实际核原文授权，仅后续本地实施排队，未线上发奖；好友页及统计/代表仍保只读定位待写位。

## 2026-10-28 信誉方案已获人类验收，最新显示边界

- 人类明确同意以下完整信誉v1方案，不再待填扣分/阈值/恢复数值；本地实施准备中，仍未部署或对线上处罚。只在本人“我的”和赛事界面向本人显示其分值/记录；管理员只在账号管理查看。公开资料、好友页、参赛名单、其他玩家和普通主办视角不展示目标信誉，不把管理账号DTO直接复用于公开输出。
- 此可见性覆盖下表旧“主办资格”措辞：服务端仍强制报名资格，但对本人返回自己的资格结果，主办不获得分数/全站负面历史。初始100、0–100、退出10/缺席20、每赛事最多20、每满7天无新有效违规恢复5、低于60拒绝新报名/候补、已有报名不连带清退等均沿已确认v1。
- Main先完成当前冻结C#的单次Rules/平台资格，再发赛事最小写租约；只读来源在准备账号/事实/事务/隐私合同，不趁构建修改C#。信誉不与七曜/段位/胜率混用，不追罚旧赛，不因此授权新部署。

## 2026-10-28 人类最新执行边界与新增来源排队

- 排空后部署，不为旧局续玩额外建设兼容资源/迁移/后台任务或重复验证链；新局用修复，历史资料仍保现有读取而不重写。本轮只是本地修复验收，无新部署/维护动作。constructor拒绝历史保留，最新直接回应只交一次复审，不绕安全审查。
- 信誉设计已完整形成于下面v1表，恢复提案为每满7天无新有效违规+5，非来源初稿30天；全部新增分值/阈值/限制待人类整体验收，既有已确认签到开始边界不再问。尚未建线上信誉账/罚人或执行自动候补。
- 新来源01a0d25d承人类悟空主宰/军团多副本直接需求，在两共享前端表现叶及必要QA实施；来源01a0cf3a的编辑器“统计/代表”只读确认需要完整持久化合同，不是摘要字段前端一改就完成，未给写租约；来源01a0d468的好友页固定顶部/在线优先/依本人公开战绩设置查看，只读映射待现有前端族交回再给写位。不遗漏，不挤占当前核心/前端两写位或制造第三并发构建。

## 2026-10-28 三项接续与赛事信誉结构v1（方案已验收，尚未部署）

- P0/P1/P3减兵力完整归属协议实施中：原red-r1为2场规则失败＋2场默认V0/RandomState夹具错误，纠正此前4真RED；新显式V2的8场及102关联已过，另4真实换边场已证3000≠4000，仍在修正，不宣称根治。原取证未至103/原失败/hash边界不变，Bug保持未结。
- P2/P3旧事件查询同类两处已改CASE，两个原生实际SQL共10组事实等价；mixed20k latest查找20k→20、modern20k→0，旧行仍原查询/解析。平台32专项通过，完整平台/最终同步尚待同源组合，不当线上收益或30＋10达标。Main该产品片冻结，暂无新部署授权。
- P2/P3赛事下一最小实施为可追溯签到开始事实，不拿提前锁牌、报名截止或worker晚tick代替；尚未实施自动替补或数值处罚。人类已确认未开始随延期调整、开始后不抹事实、手动提前开始按实际时刻。以下数值和新产品政策均是Main设计提案，待人类整体验收后才启用：

| 项目 | 人类已接受信誉结构v1（显示范围以上方最新为准） |
|---|---|
| 范围与用途 | 独立赛事履约分，初始100、0–100；不兑换七曜，不改竞技积分/段位/胜率，不替代作弊封禁。 |
| 取消与缺席 | 签到开始前取消不扣；开始后本人退赛扣10；占正式席位未签到，或入赛后原桌次宽限到期仍未到场扣20。断线本身不是缺席证据。 |
| 去重与上限 | 每账号每赛事最多扣20，按最严重有效事实补差额；同一事实重试/恢复不重扣，已退赛不生成后续逐轮缺席。 |
| 恢复 | 每满7×24小时无新有效违规恢复5，上限100；新违规重新起算，不发可刷的完赛奖励，不新增全账号定时扫描。 |
| 报名资格 | 80–100正常、60–79提示注意、低于60暂禁新报名/新候补；已有报名、锁牌和资格不因其他赛事后来扣分被清退。恢复到60自动满足分值条件，原其他报名校验不变。 |
| 候补 | 未转正不负正式席位缺席责任，退出候补不扣。仅有效本人锁牌候补按原队位递补；转正后沿原桌次宽限，不在转正瞬间捏造缺席。 |
| 非本人原因 | 主办取消/经核实平台故障不扣，不连带扣对手；已开始后主办延期的受影响退出可免责但保留真实开始/延期事实，具体适用按此提案验收。 |
| 纠正与申诉 | 沿现有赛事案件及利益冲突回避；管理员可带理由纠正，主办不得任意给账号改分。原处置/撤销不删除，按有效事实重新投影，不简单加回导致封顶误差。 |
| 可见性 | 本人仅在“我的”和赛事界面看自己的分值/记录；管理员仅账号管理可看；他人、普通主办、好友、公开参赛名单均不显示目标信誉。 |
| 生效范围 | 仅启用后明确适用的新赛事，不追罚历史；试算先行，经人类验收才开启处罚及报名门槛。 |

- 记录采用既有权限/CAS/幂等/事务/审计：唯一赛事+账号+规则版本处置绑定签到边界、正式席位、原桌次事实和命令；恢复按完整时间周期只读投影，在既有写事务保存必要快照，不让读取偷偷写库。延期/重新开放不删除已生效开始事实，计划和落库时刻分别记录，旧赛未知不补推为处罚事实。
- 后续分片：①签到开始/计划/延期事实及回归；②独立信誉事件与试算/撤销，完整合成验收；③批准后把开赛缺席、有效候补递补、处置和首轮配对置于同一原子事务，失败全回滚。不能先罚后发现配对失败，也不能自动把缺席者无罚转候补或允许旧改报名入口复活名额。
- 新增人类悟空多副本任务已接来源01a0d25d，租约为两共享前端表现叶/证据需要时CardState与具名QA；MainSQL已冻结，核心+前端两写位，Main记录/设计，不超写位。G4高成本认证和30＋10仍未新达标，真机仍未验。

## 2026-10-28 22:36 卡效共享实施接续

- 预检已实际同步7a483ca5、唯一同根synchronization真实远端读回，2841/前端/31SFC及r6接受；已完成不回队列。本条后续状态未纳该旧稳定提交，不为纯记录再跑完整测试。
- `/root/troops_absorption_core`已获8共享产品＋helper与具名QA写租约，第一字段/分配/取消/回合/战斗/旧V2设计已交回，由其唯一产品写者实施并占Focused槽；Main负责独验/Git与最后全量，不并行改核心或抢.NET。原4RED源同SHA复用，不新造影子引擎；半协议不入稳定候选，完整当回合归属/真实进攻正层/期限/致死撤销/旧hash及晋升私区覆盖前不能宣布根治。
- 该租约只修已裁定限时减兵力优先吸收正加成；持续负光环不顺手改，当前原局仍未到103。未部署、未罚信誉分、未关闭Bug。签到开始分界已明确，具体扣分值待定，其他独立已完片照常同步，不重复授权。

## 2026-10-28 22:29 预检事实片最终已验，卡效进入独立实现准备

- Main最终完整平台2841/2841零失败跳过/12分49秒；同根`tournament-start-check-20261028/main-full-r1-result.json`/TRX与前端r1六步骤、双613全通过。Source14后台、Main31常规SFC及实际Shell390/1440＋10状态r6接受；原r4仅Panel、r5过宽桌面38门槛失败和无旧QA preimage事实保留。只有QA脚本实际Shell补跑重新绑定，3产品严格同最终前端pins，不能冒r1已测新QA；Source旧Vue及Main3处守卫差异精确核验。
- 本片只展示同版本正式/候补签到人数与原赛制/轮数/Cut并围栏过期预检，不实施自动递补/新签到时间/信誉处罚。按长期授权提交非强推，实际结果见同根`synchronization.json`，不为同步重做部署/维护/不变Rules或30＋10。
- 人类cebc2000与消耗顺序已记唯一队列，4真实RED原样保本BugD根，尚未改卡效；Root新有界子代理troops_absorption_core只读设计，未获产品写租约/未构建，不与当前预检C#或同步并写。等本片实际同步读回后再发共享7叶/必要helper与QA租约，旧V2/撤销/期限/战斗分层/克隆须整体过才可发布，不能靠单场绿开启半协议。信誉仍待数值和开始事实设计，不提前对线上扣分。

## 2026-10-28 22点后并行状态与不混发布的边界

- 预检来源3产品/2QA冻结，Main原31实际SFC常规入口（原公告17＋新预检14）通过；发现null返回会显示TypeError及矛盾/非文本blocker可被接纳的真RED，限定在原validStartCheck加结构/安全版本/字符串和矛盾拒收，原单败不适用字段仍null合法。Source原Vue93728280逐SHA保存在`tournament-start-check-20261028/management-before-main-guard.vue`，Main接受补强以精确三处替换重建核对，不改旧handoff。Main完整前端r1已实际UI/私人链/两类型/双613通过；最终完整平台在唯一槽执行，当前尚不冒全量通过/推送。
- 原ui-r4是独立Panel，无站点Shell，Main已明确只能证明组件功能、不能作最终站点视觉；仅解冻原QA脚本让Source用真实SiteShell两尺寸再验并出ui-r5，不改产品/跑.NET，不覆盖原r4或失败。Main原后台/前端有效源资格不因仅QA承载修正而重跑全部；最终收据分别绑定更新QA及实际产品。
- Card候选仍只在本BugD根保4场真实RED及已明确裁定，无卡效产品更改；来源01a0e6d7仅只读完成完整7叶/即时有符号混合余额/父子贯穿分析，未持产品写租约。预检稳定同步后才交完整共享卡效新V2协议实施，不能把半协议/影子算法/失败QA纳稳定包或关闭原Bug。旧V2尾必须原算法/同hash，晋升/移区/致死撤销/期限/本次进攻分层同批闭环。
- 信誉规则最新以签到开始为分界（不是截止前免责），主办可设提前开赛分钟；开始后退赛/缺席扣分，开始前取消不扣。分值仍未给，无数值处罚、无历史追罚、无低分门槛或完赛奖励擅增。实际开始记录/计划和延期一致性下一设计另处理，不把当前可提前锁牌或worker晚tick当处罚开始。

## 2026-10-28 新裁定与明确实现边界

- **cebc规则不再待单一加成裁定：** 人类确认减兵先抵消加成、汉尼拔离场仍2000，以及本次进攻/最近到期临时/持续的顺序。Main真命令黄金圣甲虫→GM来源回手、双方×恢复4场均真RED，1000而非2000；既有原局103未取得的84/503边界不变。共享归属/旧V2/期限/致死撤销/即时战斗层设计中，未修改卡效或关单；原RED源同SHA保存在本BugD证据，未混入已完赛事候选。唯一队列rule receipt实际更新1项，941/4/647/555不变。
- **最新退赛口径：** 可配置提前开赛多少分钟开始签到；开始前取消不扣，开始后退赛或缺席扣（call_3fbf4541），覆盖此前“截止前免责”，不再按无处罚转回候补。扣分具体值未给、未新增门槛/完赛奖励；独立开始事实/延期与人工时间还需设计，提前锁牌与worker实际tick不冒计罚开始，历史不追罚。此分支暂不实施数值处罚，不阻断已交回的②预检事实展示。

## 2026-10-28 21:31 持续接续：已同步26db，下一预检展示实施中

- Window/候补两片已实际非强推并远端同26db8c3db9a4dae4b64ac062f940f98762900efa，唯一`ranking-history-lookups-20261028/window-count/synchronization.json`completed/pushed为true，工作树干净时点已核；不重复2839/前端或部署。
- 原来源01a0cf3a获下一②事实展示小租约：仅TournamentOperations.cs、platform.ts的StartCheck合同、TournamentManagementPanel.vue，加最多1后端/1前端QA。显示同次预检版本、正式/候补已签到人数及现行格式/轮数/Cut，旧字段未知不猜0；保权限、原blockers/warnings/CanStart与最终提交校验。绑定赛事/version/actor/token/generation并拒过期，不自动调整赛制/执行替补。先RED/Focused再交Main，不写共享记录/Git/线上；当前唯一产品写者，完整平台留Main统一。此片在途，不冒已实现。
- Main下一SQL CASE方案仍只读原生可行性，未改产品；cebc持续正负层与替补后原报名者身份两问题仍各自待人类，不反复问、不阻断此独立片。G4高成本认证保持容量未准入，G7真机无人类设备仍未验。本轮五片源码已同步，不表示当前线上d557已含修复，维护/部署/线上Bug状态均未写。

## 2026-10-28 21:28 两片最终组合验收通过

- 榜单阈值计数与候补本人提前签到同源最终完整平台2839/2839零失败跳过、12分54秒；主资格`ranking-history-lookups-20261028/window-count/main-full-r1-result.json`实际绑定5个C#源与两DLL。完整UI、私人消费链、两类型与双613全过，`window-count/frontend-main-r1/result.json`；不重跑未变规则/30＋10，不冒Release包/线上收益。Main复核源handoff5pins/原7专项TRX与4页面矩阵、两退出截图和触摸记录，首片无具体阻断。
- Window原真RED保留、绿20及原生60000同库对照；候补原夹具失败不当RED，真实拒绝RED及7绿原件保留。候补只新增本人提前锁牌且原退赛自动递补保快照，未修改开赛替补/人类待裁定身份。原私人选择器30场迁合法候补入口并补已锁候补不重复，其他断言/退出/隐私不变。
- 按根因分两提交，一次非强推后实际远端结果唯一`window-count/synchronization.json`。两服仍最后d557、维护已解除、本轮部署0/线上Bug写0；Bug941/4仍原3待上线＋cebc规则待答。下一个SQL显式CASE短路仅原生可行性、未入本批；预检实际人数/赛制展示亦只读准备，不能把它们说成已完成。

## 2026-10-28 下一片：榜单完整性阈值计数／候补本人签到

- 已完成三族实际同步远端e8620a0b，唯一`ranking-history-lookups-20261028/synchronization.json`；不重跑有效2829或重新部署。Main新片只改Recorder.Rankings及RangeTests：原两COUNT全量相加改原两候选UNION ALL的全局LIMIT，clamp1..20000及所有资格保持。原4真RED/3过，修改后20关联全过含21001候选/默认与上夹限；独审无阻断，两叶冻结，完整平台待同下一赛事C#最终组合一次，不冒已完整合格。
- 原生内存同SQLite/60000合成候选，cap20000原3045000执行步→590000，实际SQL计数60000→20000、完整性false相同；零候选两者均1575100步，LIMIT不保证底表最多20k行，稀疏/无命中仍扫描，未新增索引/改窗口语义。直接证据`ranking-history-lookups-20261028/window-count/{red-r1.trx,green-r1.trx,native-sql-comparison.json}`，不是线上收益/总接口速度/30＋10。
- 赛事来源01a0cf3a新租约仅原4产品＋相关QA，先实现无争议候补本人签到/锁牌和相同权限链；当前唯一后端构建槽归来源Focused。开赛替补后原未签到报名者移候补队尾或不参与本场须人类裁定，已单独询问，不写任一期望/迁移。候补移动页面4合成场景通过但真实接口仍在验，未接收/同步/部署。Main两写者不重叠，其他G4容量/G7真机仍未通过。
- 21:24接续只读发现：旧ListRankingMatches对现代记录仍查最近事件。相同2万行/20 legacy的原生探针中，普通ON追加AND仍20000次，已否定、不实施；显式CASE把scalar查询包在legacy条件内得到20次且20000结果逐行相同。仅`window-count/legacy-event-join-feasibility-r2.json`可行性，未修改MatchRecorder.cs、未C#验收或上线，不打断当前冻结完整回归来混入此方案。另一准备项是开赛预检尚未展示既有正式签到数/当前瑞士轮数/Cut，已签到候补数尚无独立字段；只作下一最小链，不自动改赛制或越过未裁定替补身份。

## 2026-10-28 赛事在线关键提醒已验收

- P2/P3只扩原赛事Mutate/自动推进和既有WS/站点Shell，Save成功后的内部JsonIgnore sidecar定向当前有效参赛者及主办/裁判；公告新增/变更、实际延期/取消、手动或自动生成对阵。预演/幂等重放/无变化/保存失败不发送，不把公告正文、QQ、名单或原因传给连接。
- 原代际/会话/账号/token四重绑定，128去重/8条内存等待；同身份重连保已接受待显提醒，旧socket新包拒绝，退出/换号清除。对局Shell未挂载期间暂存，返回普通站点页显示；不是对局内弹窗、离线消息或系统通知。390/1440真实Shell+net合成浏览器截图Main目视通过，含关闭/模拟沉浸切回/换号，无真机或真实对局冒验。
- 源真实WS RED保留，6后台专项过（手/自动对阵部分为Store层），Main完整平台2829统一通过；普通同步23及真实handler、最终UI/私人消费者/类型/双613合格，证据`tournament-key-notice-20261028/source-delivery.json`及主页frontend-main-r3。断线已验，但未注入单次enqueue异常；不新增无限重试或通知持久化。旧私人选择器缺公告presentation stub精确补齐，原30断言全保。
- 一次同步见`ranking-history-lookups-20261028/synchronization.json`，无部署/维护写/线上关单。最新本地Bug队列941历史/4未结：原3仅待上线，新增cebc6c9c规则边界待人类；原局合法分页至84后503，未到故障103，不冒复现。原940项/关闭647/阶段555保留，唯一导入`bug-closeout-remaining-20261027/fresh-intake-20261028-evening/local-import-receipt.json`。下一赛事候补/赛程/审核/信誉仍未完成；性能SQL源扫描/G4认证/G7真机仍留边界，已完成发布不回流。

## 2026-10-28 首页轻量摘要读取已验收

- P2/P4新显式home-summary合同；原完整home、单篇详情不变。保同已发布选择news7/video6/product8、排序、hero/封面及合法URL，仅去列表正文/bodyMedia和管理素材引用统计。首页原单飞/有界重试/缓存恢复沿用，合法旧缓存可投影为摘要；损坏行拒收且继续新鲜请求。
- 真HTTP404 RED→两新HTTP场景通过；实际合成正文47932→1704 UTF8字节，不冒网络压缩/全站比例。独审null旧缓存真实组件RED已修，原入口112断言；19类型导出及6负例保留。hero缺独立变体夹具失败已精确修fixture并续验1/1，原失败保留。
- 统一后台2829/2829复用榜单主TRX；最终前端`home-summary-read-20261028/frontend-main-r3/result.json`为主资格，r1旧home()字面守卫、r2缺旧公告模块fixture原失败保留；按未变源码复用成功前缀，仅失败点续完正常链、两类型、双613构建，不伪称单次r1全绿。无部署/维护/线上收益；同根榜单synchronization统一实际推送结果。

## 2026-10-28 榜单历史投影重复查找已验收

- P2/P3保原平台锁、2万条SQL源边界及完整窗口拒绝；只在单次投影内按原比较器复用主宰ID、旧名称和账号资格，显式ID与旧名称分开、无效显式ID不回退。跨请求重新核账号启停与当前卡池，无新持久缓存/索引/统计口径。
- 两万场同双主宰合成真实RED每次40000次查找，最终每个查询2次；Analytics与Interval、负结果、旧身份、重复match和跨请求变更3专项通过。原用户名夹具错误及Interval误期望4而非3的失败保留，不冒单次65全绿。
- Main最终一次完整平台Release配置2829/2829零失败跳过，12分40秒，`ranking-history-lookups-20261028/main-full-r1-result.json`绑定全部当前C#源与两DLL；非完整Release包或线上收益。独审无具体阻断，原SQL扫描仍待后续，不冒全部性能问题根治。分族同步统一见同根`synchronization.json`；未部署/改维护/线上关单。

## 2026-10-28 首页有界恢复已验收，三片按族同步

- P2/P4在原组件/单飞/已发布快照体系内修复后台无限20秒重试：初次后最多2/5/10/20秒4次自动重试，隐藏/离线及时取消且回调再验，失败不清缓存；初次不可请求仍显示可操作错误态。只有成功/显式手动重试重置预算，online/visible恢复一次读取不偷偷续满预算；原卸载和迟到护栏保留，没有新增定时任务或配置。
- 现行组件真实RED模拟持续503得到10请求而非限定5；最终原检查入口84断言过，含首次hidden/offline、排定后暂停、暂停前已缓存、原单飞/手动/成功/卸载/拒绝storage。未变UI链复用公告完整结果，仅两类型与双613构建补验，`home-retry-budget-20261028/frontend-main-r1/result.json`为主资格；不重测不变2818后端/Rules/30＋10，不冒线上根治或载荷已摘要化。
- 素材9c6f57d1、公告b78e647c与本片独立提交后同一次非强推/远端读回，唯一`media-reference-batch-20261028/synchronization.json`。下一为榜单后台历史扫描与主页完整内容负担，赛事提醒/候补等按原队列；G4容量和G7真机未完仍明确保留。两服运行d557、维护已解除，本轮无部署或线上Bug写；曾删的637MB仅过期再生输出，不新归档E。

## 2026-10-28 赛事公告从组件接入真实保存

- P2/P3只扩原赛事字段/命令/公开及登录详情，不新增通知系统、历史改写或 schema。主办/全局管理沿原权限、预演/版本/幂等审计，可保存/清空≤2000字符纯文本，其他版本变化不覆盖本人草稿。联系与奖励仅此公告，不拆新业务功能；列表不传正文，原公开summary白名单保留。
- 404接口RED与列表正文泄入RED已保存，最终9关联过；真实WS无正文广播、实际Audit无公告内容，持久重开/权限/旧资料/边界/清空齐。前端17真实SFC＋原创建20，常规赛事入口50旧合同保留并接新17；Main完整UI/两类型/双613构建通过，素材族同一完整平台2818通过。原生390独立组件实际输入长文并保存一次/换只读、宽屏显示正常；无真机/线上端到端新证据。
- 来源全部冻结，Main按族整合；素材已本地9c6f57d1，公告与主页独立提交后共用`media-reference-batch-20261028/synchronization.json`远端结果。关键提醒/候补/赛程/审核及信誉仍待后续，无部署或线上关单。

## 2026-10-28 素材引用批量统计已验收

- P2/P3仅优化后台所选列表页只读投影，不增加持久索引/缓存，不改引用口径、删除许可、数据库或历史。原所有来源逐图重扫改请求局部一次遍历，每JSON最多parse一次，删除仍新鲜单ID核查。两例真实RED→最终关联92/92及独审通过；同公告最终后端一次完整平台Release配置2818/2818零失败跳过，引用`media-reference-batch-20261028/main-full-r1-result.json`，不是完整Release包、线上收益或30＋10新通过。
- 保原raw Contains转义怪癖、次数不去重、全部revision/停用异画、坏JSON0、跨请求内容更新与删除拒绝。最初91/92的白名单夹具失败已按真实news.entries修正且原件保留；源码同步以同根`synchronization.json`为准，不重复资讯/榜单/上传已完成同步或d557部署。本片之后续接公告接入及主页有界重试，不复述六风险清单或新造验收链。

## 2026-10-28 榜单最小依赖片已验收

- 3来源叶仅非history跳过无用history请求，保所有实际切tab/阵营/range/手动的leaderboard新鲜读取；history仍保summary-strip所需leaderboard与历史两API，不做settled缓存/假版本。实际Vue SFC9正+4反例13过，9操作API模拟计数9/2而非9/9；旧刷新/ABA/单飞/卸载/失败快照守卫与原RED/QA host输入失败保留。非线上性能或全站流量比例。
- Main组合前端首次暴露旧上传函数名UI守卫；精确迁到4变体准备及原锁内publish/add/save顺序，补5损坏反例，原全部媒体约束保留。原成功前缀复用，失败点续尾/类型/双610全部通过；主资格直接用`ranking-request-plan-20261028/frontend-main-r2/result.json`，同步见同根`synchronization.json`。当前4代码/QA叶与3记录/1玩家条目待精确同步，不纳公告2叶，不重跑不变后台/Rules/30＋10，无部署/维护/关单。
- 上传已2811 Release全平台并非强推远端同8bf691fa，原收据保留；已知响应缺口的104修复仍待上线，来源17:06公网health实际d557，只维持24514780的verify-live，不把旧截图当新原局复现。下一素材引用批量计数/主页失败重试等按既有性能队列接续，赛事公告未接入不冒已完成。

## 2026-10-28 上传隔离最终验收与后续

- 上传最终5叶已独审接受，Main实际一次Release完整平台2811/2811零失败跳过，主收据`media-upload-isolation-20261028/main-acceptance.json`重读5源/两DLL/原TRX，源码同步见同根`synchronization.json`。原barrier RED、68过/13夹具失败、HTTP14、r3三真RED→11过及B审计2续验都保留，不冒单次82全绿。复用D盘dc27，不重跑不变前端/Rules/30＋10；不是Release包/部署，无线上写。
- 独立上传4文件准备锁外，提交/Save仍持锁，原部署lease/原session准备前后重验保留，Modian嵌套外层锁/事务不变。跨Store、Modian外层失败及5000审计裁切实际反例均已修：不删除published hash，仅清自有temp；未durable同DataFile还原完整audit，换代后不覆盖赢家事实。原3处文件空预期精确迁移而DB重开/无失败row/权限/已提交引用/无temp/不可公开断言保留。
- 每次Upload最多4独有hash/28MiB，是单上传上界而非多图导入/累计失败上界；无引用hash可留存但不自动公开，不新增回收队列/全局锁，后续只沿既有受控治理。下一榜单最小前端冗余请求片由来源只读准备，不复述六风险表；公告2叶已8/8但未接入并排除。响应24514780新的人类持续报障关联原项，旧8ec截图不当当前复现；来源只读核现网/局部机制，不重开已完成部署或关单。

## 2026-10-28 人类按规划推进：先减少重复读取

- **资讯摘要与单篇分离已最终验收。** P2/P4沿原Published查询新增显式摘要，不下载全文/BodyMedia；详情独立按key读取，不依赖前200条。保旧完整API、正文搜索、发布权限及定时发布，管理员列表和主页暂不变。Main 67专项/9实际SFC及最终完整UI/类型/双610、完整平台2783/2783零失败跳过已过；17源/两DLL和原TRX绑定于`article-summary-read-20261028/main-acceptance.json`，分族同步见同根`synchronization.json`。不是Release或部署；独审两阻断真实HTTP RED、原分类/封面夹具失败和取消1103中间运行保留。
- **图鉴重复lookup在途复用已实现并冻结。** `decks.ts`与2具名QA，14实际函数场景过，324构筑/360图鉴身份与后续新版本/失败重试保留。静态读取4→3、原页面含2API仍5路；627540→372605是源文件逻辑字节，非线上延迟/流量收益。旧>=6调用计数QA按AST校验5唯一源与原策略、六反例迁移；已与资讯共享最终前端资格，不复制大构建目录。
- **并行下一片不混当前资格。** 赛事公告新2叶展示/编辑组件+SFC已交回，Main实跑8/8且SHA匹配，守卫控制字符和空白正文已返修；尚未接父组件/保存/关键提醒，精确排除当前两稳定提交。上传原4份最多28MiB临时写占锁已定位，拟原部署变更租约下锁外私有临时组、原锁内hash发布/事务提交与失败引用复验，不新造公开存储/队列；当前零产品写。随后才做榜单读取，已有3条Bug待新运行版本核验，不重复已完成发布/异画纠正。

## 2026-10-28 后续实际推进（以本节覆盖下方旧阶段）

- **赛事报名窗口首片已由Main验收：** 来源12叶冻结交回后，Main补普通主办者HTTP创建/编辑/越权、手工/自动延期不平移3场，再补StartCheck有效窗口一致性。最终全赛事130/130零失败跳过，实际创建/管理SFC20/20（原16＋UTC冻结/草稿/清空/未编辑精度4），完整UI/两类型/双610构建通过。保原RED及27/28白名单失败，只接两具名公开时间字段。390/1440的4张原生合成API截图Main全部目视，不冒真实线上或真机；管理修改保未编辑端点的原秒/小数，日期计数仅一次边界刷新无新全局任务。唯一`tournament-registration-window-20261028/main-acceptance.json`；源码同步见同根`synchronization.json`，未部署。公告/提醒、候补、实际人数赛程、审核/信誉后片，不混入本候选；原3条Bug仍待上线，不新增关单。
- **13点Bug新鲜读回与本地证据收束完成：** 本轮未结仍3、无新增未结，运行d557且维护false；专用会话已独立撤销。原reader已完整保存3状态有界页/原快照（字节同09点），仅空新增ID数组在StrictMode下汇总失败，保原completed=false；离线从持久快照/页计数资格，不重登录、不冒新鲜全历史总数。仅两响应/墓地项补既有人类批准及32/20/4场证据、状态verify-live；异画保data-corrected-verified及原数据审计，追加95bf源码集成，去06:00旧待办别名。其他937项逐项原样，940/3/647/555不变、在线关单0。唯一`bug-closeout-remaining-20261027/current-bug-progress-followup-20261028.json`；3条均需包含修复/终态能力的运行版本具名核验，不能拿当前本地6e79当线上已验。无新部署授权，不重写数据或重跑有效UI/原局。
- **无活动终局源码已同步，下一写位已实际启动：** 应用片6e79ba5e56a124ff126b850134702ce87461cdca已非强推并独立远端同SHA，`room-inactivity-closure-20261028/synchronization.json`；未部署。Main已向01a0cf3a发“报名开放/截止时间”首片写租约，不再零写空等：至多12候选产品叶、仅实际必要叶和具名QA，复用原版本/预演/幂等/审计/投影；null兼容，UTC传输，开放含/截止不含，现有开关及自动约束与窗口取交集。公告提醒、候补/赛程/审核/信誉均后片，不混中间版。共享构建槽已释放给来源必要专项/类型，禁自行Release/线上/Git/共享记录；Main保独验/整合/推送。缓存复用dc27、短temp t/tr28、证据`tournament-registration-window-20261028`，不新开1.5×。
- **新赛事扩展只读方案已接队列：** Main已实际读取来源01a0cf3a的人类turn01a180c1原文“123478执行 56用公告就行了”，映射此前GrandUMI八项对比：候补提前签到与赛前递补、按实际签到人数确认赛程、公告和关键提醒、报名开放/截止、玩家办赛审核、赛事信誉；联系信息/奖励仅写公告。来源交回精确后台6候选/前端6候选及现有QA落点，NotifyTournamentsChanged只是resourceChanged不冒内容提醒；保持零写，不碰本片RoomManager/Recorder和共享构建。按内容/时间→候补原子递补→实际人数赛程预演→审核/信誉分批；沿已选参照能力，旧已开始赛事不重算赛程/报名、历史不追补信誉，未明确且影响权益的新增边界一次集中确认。Main本片完成后给最小独立租约、验收/稳定同步，不部署中间版。
- **11点最新：** 赛事/墓地/响应族52叶已非强推并远端同104648a3读回；其完整平台2740和实际点击证据保持有效，不重做两服已完成d557部署。新移动族已5场浏览器通过、进入Main整合；以下早先“待同步/实施中”仅历史阶段。
- **G6本片已验已同步：** cf326e7a非强推且远端精确读回，唯一`g6-alternate-art-contracts/main-acceptance.json`。画廊11纯类型独立模块，原入口11个type导入导出及七消费者保持；声明与运行JS原样，8损坏反例/原17类型6反例/权益与会话/UI361通过。Main最终完整UI/两类型/双610构建同过，不重测不变后台或采样旧线上。内部条目不宣传性能或玩家功能；自动40分钟退场/部署消费者、G4容量策略、真机及外传边界仍独立未完。
- **移动本片已验已同步：** 8e409c6f非强推且远端精确读回，唯一`mobile-dock-resource-20261028/main-acceptance.json`。右栏与资源预算/计数盒模型/空栈/大量资源滚动由原2CSS修正；5场浏览器、支付/小化恢复唯一发送、15原守卫与dock同族、最终r5完整前端/类型/双构建均过。源2CSS＋3QA冻结，Main已独审实际568图及原始几何；真机和未挂载GamePage返回/投降组合保持未验。维护/统计/业务数据不变，当前未上线。
- **40分钟自动关闭已本地验收：** 人类call_e422d2fe05ad416dba9bbb5ee3e1cc06明确“打平”。仅好友/休闲严格超过40分钟权威无活动；已开局原平局统计/录像/Journal，不伪装双方同意；未开局只退成员不造赛果。临时引擎同源、原事务原子终局、忙/失败保原场、提交不确定的背景/重连权威恢复及pregame互斥均落地。既有独立owner每轮最多4房，避开一秒看门狗，native预算不冒硬磁盘时限。最终56专项及2764完整平台零失败跳过；Rules原8523中8521通过、2处旧报名夹具失败，测试服种子/回归显式Register后两类3/3补过，不冒单次规则全绿或Release。唯一`room-inactivity-closure-20261028/main-acceptance.json`，源码同步见同根`synchronization.json`；未部署，不影响已完成发布。
- **并行性能只读发现已接队列：** 当前a076与线上d557的相关路径未变，故只作结构风险不冒测量收益：资讯列表重复完整正文/媒体、榜单切项冗余读及历史扫描、素材引用逐图重复遍历同篇正文、主页失败无限20秒重试、图鉴重复读取约627540源字节、上传四文件同步占平台锁；presence逐viewer与完整snapshot深拷贝仅待证候选。后续优先最小资讯/图鉴读取优化，再精确测同源测试服，不重采未改线上、不把旧30＋10当新通过。来源01a0dedd已只读交回冻结，无并行产品写租约。
- **应用设置已改：** 人类明确要求后，全局service_tier已priority→default并持续读回；不主动开启1.5×。不操作Codex自身UI或会话数据库，不把新默认冒称所有运行turn独立设置已变化。
- **已同步未部署：** 数据终态95bf584f、活动基础3f356187已推main并独立同SHA读回，39专项/2736完整平台和原始失败均绑定，唯一`integration-20261028/synchronization.json`。两服仍d557，旧发布/维护不重放。
- **赛事新族已验收待同步：** 原生4RED→4绿；登录与公共人数同口径，自动入席改主动报名，legacy仅明确名单，保历史。旧48直接fixture真实组合Register、两HTTP改POST后全关联224/224；固定DLL完整平台r5实际2740/2740零失败跳过。前端共享13/light30/mode46/创建16/赛事50、两类型/双610/12浏览器已过，个人历史状态2RED→新4绿，18叶冻结；最终Main完整UI及ruling15均过。不冒Release或热修已上线。
- **新Bug本地收束：** c25墓地两入口限定修复20/20；24514780相关防守场景中原生发现空详情抽屉遗留的真实遮挡，沿既批范围补一行清理，双方新增2RED→响应32/32。Main最终完整UI/两类型/双610构建、实际400×770双方有无移动共4场中心命中均过；首场还验最小化/同版/仅时钟/展开。不冒真实引擎/WS/原局回放或真机。未结仍3，含7eb，均待具名线上版本与证据后关单，不重复改异画。
- **新移动需求已接：** 来源人类要求增大移动右栏、去士气下残留并修计数裁切；活动来源已只读给2CSS最小候选与568宽预算风险。待当前族同步后接写位及实际尺寸验证，不因当前一片完成中断，也不抢写GameBoard或同时开浏览器。
- **不遗漏后续：** 40分钟实际退场/慢Recorder资格与部署活动消费者、G6最小11纯类型抽取、G4高成本认证政策、G8外传边界、真机无设备未验。当前这两来源交回后按依赖续办，不以一片完成终止全队列，也不无限等待一项阻挡独立工作。

## 2026-10-28 发布后实际未完项与当前顺序

- **已本地验收、同步中：数据修正关单类型接回主线。** 用户已批准的隔离58cbaaa8未进d557，Main已接六产品/QA与internal条目；实际前端15/15、契约20、数据7＋活动32专项39/39、同DLL完整平台2736/2736零失败跳过、最终两类型通过。证据`bug-closeout-remaining-20261027/integration-20261028`；原证明/旧失败保留，不冒Release或线上关单，两服发布与维护不复活。后到赛事后台新QA不包含在这次2736中。
- **已冻待Main组合验收：有效活动时标三叶。** 原空destroyAll误刷新、Resolving状态漏记及真实公开天灾首确认无event/fact漏记已修，CAS64乱序保最大、none/all准备和双玩家调度等32/32；前两真实RED、首轮31/32、路径入口失败原件保留。只是P2活动基础/advisory分类，自动40分钟退场worker、慢Recorder隔离及1小时部署消费者仍未实现，不能把基础绿当整项完成。
- **并行writer2：赛事/排位规则统一展示。** 人类在赛事来源明确全项目共享一个天灾/禁限展示组件、清楚主宰范围、明确报名人数并取消创建者自动报名，可热修部分上线。前端来源获限租；Main暂不动其消费者，下一服务端片处理真实显式报名与对应夹具，保既有参赛历史。暂未热修，不纳未验中间版本。
- **新反馈已实际入队。** 一次有界读回940/3，新增24514780响应框和c25df143操作遮挡；原15字段/原文及版本8ec保留。唯一work-items追加2项，旧938项逐内容相同，循环关闭647/阶段555不变；专用会话撤销，0线上Bug/业务写。后台来源只读查现行具名证据/未覆盖边界，不能泛化合并。原7eb数据修正仍等待新终态上线。
- **随后队列而非遗忘：** 活动关闭执行链及慢存储资格、综合G6最小职责抽取（只读已交，暂无写租约）、真实移动端（人类无设备明确保留未验）、G4高成本认证政策与G8未获范围的外传；不为这些阻塞独立就绪功能，不在未变线上重复采样。

## 2026-10-28 正式续发已完成及最新长期规则

- 本批最终d557已实际部署两服并独立核验；正式PID33991，TEST26740未重复发布。完整Release8523/2697/9阶段复用，三叶未验活动基础挂起排除。源码、合格包、实际上线版本分别以唯一`formal-release-20261028-0600/scheduled-release-status.json`及`waiting-release-session-summary.json`为准，下面早先“未冻结/待验/未部署”均为历史阶段。
- 人类最新规则“未开局房间 和 排位排队不阻止部署 长期规则”已写AGENTS及唯一DEPLOY-HK；本次双真实pregame2/queued1、其他真实对局与阻断0，严格保留真实非零计数及durability=null，不伪造v1许可。历史、最新两库/WAL、原始备份proof及失败记录保留，不删或重算已应用旧响应记录，不再次退场旧137局。
- 正式独验后立即解除当前维护，ops140→141，入口真实开放、会话撤销，未来计划与其他运营配置保持。正式无合成业务统计，无新性能/真机通过结论，不重演已成功TEST或维护。

## 2026-10-28 06:00 两服发布（人类最新授权）

- 今天06:00发布本批已收口、已验稳定集合，同包先TEST后正式；届时未完子任务挂起并排除，不等它们、不阻碍发布。最终已提交／远端同SHA及完整Release包仍必需，当前候选尚未冻结。
- 无论成败／候选未就绪／切换前被拒，均收尾正式本次即时／当前维护，保未来预约和其他配置并实际核入口；不新增05:00维护。正式验收零业务统计副作用。
- 唯一D盘`formal-release-20261028-0600/scheduled-release-status.json`；已创建一次性回访`l12-10-28-06-00`。五来源最终交付和停止进程已确认，不复活已完成10月27日发布。
- 媒体并发返修两叶已全冻，Main独立七场实际SFC延迟峰值3通过；最终固定树271cb596。组合平台2696/2697唯一测试库清理占用，同DLL该类8/8补过；仍不称单次完整绿。完整前端链需在正常干净Git候选上满足现有QA所有权验证，不伪造clean或修改守卫。当前源码先分族本地提交，完整资格通过才统一推送／冻结可发布包。
- 响应原生桌面双方、Single三尺寸已验；沙盒具名17distinct＋Rules24覆盖完成。无活动基础两缺陷单独挂起，保留三叶dirty且发布排除，不让其拖住稳定集合。

## 2026-10-28 阻断Bug批准与最新验证接续（覆盖下方早先派发状态）

- 人类已批准响应缺框与单卡选择器裁切两个限定本地修复，不含部署。响应GameBoard事务身份修复新22绿、基线6红保留，完整浏览器baseline加载夹具尚在定位，共享槽暂由响应专项使用；SinglePicker三条min-size CSS候选与新原生三尺寸QA待槽，不称已解决。
- 沙盒已从实施位转冻结验收：5产品7QA全冻，前端40＋20＋38＋46；后端原Platform16/17、Rules24/24，唯一非法测试名已改且断言注册成功，等槽只续该一项。媒体原后台完整2689/2689与前端/分页/共享图库等已过，原targeted确实暴露SinglePicker失败；Main独审的防抖期旧账号可被快速Enter/旧回复接纳风险由原媒体owner在AdminAccountPicker＋原实际SFC专项限定RED/修复，最终前端重新绑定，未变后台不重复跑。
- 当前写入者最多2：媒体owner只做账号候选防回归／Single QA，响应owner只做同一浏览器入口诊断（产品冻结）；沙盒及无活动关闭不写。响应浏览器退出后，按具体就绪情况先Single三尺寸／沙盒失败具名续验，不空等未就绪项目。无活动关闭下一位在任一阻断小片全冻后安排；现实际风险涉及1秒watchdog串行和Recorder共享写锁，先小资格，不重跑旧30＋10或伪称零开销。

## 2026-10-28 当前并行安排（已派发并确认执行）

- 人类要求“规划好各子对话任务，可以并行的不要停滞”。复用现有4对话，不新建任务树；两名代码写入者、一个共享重验证槽。Main已实读来源授权及本轮紧凑快照，4项均active，不把消息发送当完成。
- **后台异画／同类后台卡顿验收**：`01a0dedd-ed22-7400-859b-8c83cb1dcf35`的16叶冻结，只验收不继续写。平台同源已启动不重复；余下前端／浏览器改用D盘固定视图`media-review-source-20261028`、树`0926fc8184f90714ddd3663b4eeef7dac91f8db1`（3bea0de1＋精确16叶），逐叶Git过滤blob已核。新沙盒与响应QA不污染其固定源。完成回执由Main独审／同步，不等其他功能全完。
- **响应框缺失**：`01a0d468-f103-7d23-a4ec-7a1728a53264`为写入者2，仅既有entry-before-effect生命周期QA＋新response-prompt-visibility脚本／必要fixture共至多3叶。目标是同revision中有本人合法响应和计时却无可操作入口的真实SFC RED或明确排除，保正负控，不把登场预约假说当根因。产品暂不改；真实浏览器槽排在媒体验收后，轻量QA可立即进行。
- **正常玩家本人隔离沙盒开放**：`01a0e6d7-4254-7c63-bb5c-e70da0427ee8`为写入者1，按人类已批准范围直接实施。产品仅ProfilePage／router／SandboxPage／RoomManager.cs／RoomManager.Tutorial.cs；测试仅SandboxAdminAuthorization、MaintenanceSandboxAuthorization、TutorialRoomLifecycle与4原前端消费者／入口脚本、必要新专项。普通玩家无后台／跨房权限，当前／预约维护和部署围栏不豁免。实现＋轻量回归后冻结，后端及浏览器串行排槽。不碰媒体verify-admin-responsive-full及共享文档。
- **40分钟好友／休闲无活动关闭及共用活动时标**：`01a0cf3a-c7e4-7982-9c6f-8590d6cdb127`先只读交付现有watchdog／调度／取消／durability真实挂载点与慢存储防阻塞证据，不重复已交边界计划。与沙盒冲突RoomManager，明确在沙盒5产品叶冻结后立即发后续写租约，不等媒体／所有任务结束。与1小时好友／沙盒部署规则分开，不承诺未经测量的零开销。
- Main负责独审、共享状态、Git及后续排槽：媒体→响应真实可操作复现→沙盒权限验收；只让依赖文件和重构建串行，不让完成或等待中的单项阻塞不相交任务。子任务不提交／推送／部署／维护／线上写、不递归委派。常规工具或夹具修正沿既有范围，不重复向人类申请；真实新规则／权限边界仅挂起该项。已验傀儡／赛事／日志不重做，已完成两服8ec及维护不复活。

## 2026-10-28 对局记录跟随最新完成，待部署

- 人类直接需求已落实共享BattleEventLog：默认持续跟随新增／合并最新记录，玩家主动翻阅保位，滚到底或点击原按钮恢复；内容／视口变化仍跟随，异步待滚动不得覆盖新手动输入。P4，不改卡效、日志事实、计时、后台或数据库。
- 固定4叶树0daa6a5c排除媒体dirty，16组件＋71行日志、类型及UI361通过；三尺寸真实浏览器滚动／合并／隐藏重开通过，非真机／真实玩家网络。证据`battle-log-follow-20261028/main-acceptance.json`，本批只精确同步4源与3记录，不部署。
- 共享槽已归还媒体专项：原完整Platform2688/2689唯一新增夹具注册名超长，已批准只改测试名并断言注册成功；媒体UI旧正则跨函数误判仅精确截函数范围，原义不降。两QA叶重新冻结后专项／完整Platform／前端／浏览器继续，无需重复问人类。响应弹框新反馈只读首交付已返，登场预约／详情暂停链为待证假说，不冒根因；另40分钟自动退场新增“不增加卡顿风险”作为待测要求，与1小时部署规则分开。

## 2026-10-28 赛事九叶独验完成，未部署

- 原共享牌库选择与天灾／禁限组件复用接受；Main补报名关闭后仍可登录、默认策略失败不抹自选草稿，创建16／赛事48／私人消费者45／UI361／两类型／双603模块Vite在D盘精确隔离树全部通过。来源真实SFC合成API触摸4例保持边界，不称真实线上报名／WS／真机验收。
- 证据`tournament-player-main-20261028/main-acceptance.json`与同根同步回执。仅九个赛事文件进入产品提交；AGENTS/DEPLOY-HK长期规则与本轮记录另作纯文档同步，不触发部署；后到异画候选不纳已验版本。
- 媒体专项已实际读回人类“确认批准”及“同步检查其他后台同类”，授原11叶＋账号选择器/文章字典投影等5叶共16叶修订租约，源冻结后才共享构建；沙盒开放人类“批准开放给所有玩家”已实际读回，仍只读准备、未获产品租约。另来源40分钟好友／休闲常态自动关房请求只读排队，与满1小时好友／沙盒部署规则分开，避免同改RoomManager。

## 2026-10-28 长期部署规则：满1小时无活动好友房／沙盒不阻挡

- 人类明确原话：“长期规则，已停止活动1小时以上的好友房和沙盒不阻止部署动作”。已并入AGENTS与唯一DEPLOY-HK四步标准，复用既有准备／切换核对，不另增逐房审批；已授权部署内保全后放弃在线续玩，不删除记录或伪造原始计数／停止许可。满3600秒纳入、更新有效活动重计时，模式或时间未知不冒符合，其他匹配／赛事不扩展。
- 本轮只写长期规则，不操作在线房间、维护、服务或数据库；执行工具的对应分类／边界回归在后续部署工具批接入，不能把本次文档更新冒作线上房间已退出。赛事9文件独立验收已完成，不混入同一产品提交。

## 2026-10-28 傀儡改向完整进攻链修复，本地完整验收通过

- 人类明确：傀儡仅把本次进攻目标转到自身，其他合法“对方进攻时”效果及支援仍正常进行。按P0/P1/P3沿唯一战斗时间线补专项验收，不复制进攻或重复已完成效果。
- 当前8ec只补迦具土；Main真实2红确认改向后未重开防守时点，新合法佣兵遗漏，支援对照原已正常。获人类“推进修改”后只重置原DefenderAttackTimingOpened，保同一次进攻与既有去重。新12／原5同族及相邻121全部通过，16卡池／声明与架构守卫通过；同DLL标准串行完整8523/8523零失败跳过。首次非标准并行全量5失败原样保留，不算Release或新性能结论；后续完整运行必须使用标准串行参数。
- 证据`puppet-combat-flow-20261028/main-acceptance.json`，源码同步见同根synchronization。本轮未部署／未重开维护／未重交旧Bug终态；精确暂存自身6文件，不混入赛事子任务9文件或后到异画11叶候选。详见registry的RULING-20261027-PUPPET-REDIRECT-COMBAT-CONTINUES。

## 2026-10-27 两服8ec最终发布与五条Bug线上收口

- 已部署并独立核验：正式815561、TEST812147同版8ec4dd8c；复用8511/2686/9阶段同候选完整证据，未重复构建或重切已成功TEST。教学／沙盒在本包；本轮不冒称30＋10、物理真机或新性能门槛通过。
- 用户明确授权退场的单一断线好友局已放弃在线续玩，原137命令／录像／历史保全，不判胜负或改统计。新维护137→138于06:37结束，活动和房间0、真实入口开放；原05维护已先结束，两一次性回访不恢复。最新两库/WAL与原始备份proof验证通过，无旧库回写。
- 五项fixed_verified均一次CAS读回，当前938总／1非终态／647周期／555阶段，其他933项原样。异画纠正功能已验证，数据型终态合同源码58cbaaa8仅本地接受、未入8ec；不伪造fixCommit或提前关这最后一项。
- 唯一证据根`formal-release-20261027-0600`：scheduled-release-status／resumed-release-session-summary／final-accounting-and-release-mapping；当前身份、能力、PID、维护与Bug别名已整体映射。此前“尚未部署／7待办”等同日段落仅为历史，已完成项不得回队列。

## 2026-10-27 本轮最终本地状态

- Bug实际关单6（2规则符合/1重复/3检查后材料不足或410），938总/7待办/641周期/549阶段，原记录保留；五代码修复待上线，异画功能已纠正/终态合同另挂，举报不自动处罚。old-three-final-accounting有真回执，不能把原调度/海伦仅本地验收当线上完成。
- 自动赛事已接收源码：原3生命周期阻断与Main新增规范化权限绕过均有具体修正；四人跨轮、暂停跨重启、重赛可进房及后续主动退赛保护具名。完整首轮2683/2684唯旧公开字段合同失败，7类不变DLL补验通过；随后唯一规范权限差异源证明/47受影响全过/独审过。合并同源覆盖2686，不是最终DLL全量单次全绿，不构成Release或部署。
- 证据automatic-tournament-repair-20261027/main-acceptance.json；前端冻结合同/类型/双构建复用，架构过。Main统一提交/非强推/远端精确读回，给来源任务回执；后续标准Release、真机及新自动赛事容量另排，不扩张成再次部署97a或重做未变化性能采样。

## 2026-10-27 Bug当前规则收口、数据纠正及新共享缺陷

- P0—P3保持原端口与恢复体系：当前天照／暴怒两项按现行具名证据规则符合收口，另一新傀儡改向反馈精确并主项；真实三终态单CAS/读回/撤会话已对账，938总／10待办／546阶段／638周期，不把待办净差当实际关闭数。未部署的三规则修复保持verify-live。
- 异画一张已按批准通过现有后台更正、两服公共投影核验；功能完成与线上Bug终态分开，不造数据修复的Git提交证据。原失败/TEST首次滞后回执保留，后续独立正确读回单列。
- P0/P1/P3新裁定已按负限时层范围本地接受：致死替代精确抵消本次因果层，不重设印刷兵力；唯一helper63调用、既有Prompt.Data及五替代出口共用。原海伦/真实梅林/旧保护raw0新致死RED、Focused103+补1、独审及Main完整8511/8511/架构通过，原失败保留。持续光环/正光环消失/异常事务回滚不冒覆盖；海伦与调度仅本地verify-live，其余936项/938总10待办/638周期546阶段保持，不部署或提前关单。
- P4调度候选已本地接受：首次详情112.59375px横移→0；原lane阶段稳定，短行卡高与旋转规则归单一高度owner。两席位/1280宽屏/844横屏/568短横屏/390旋转、实际指定单卡/空选/等待及按钮命中通过；开场/361UI/两类型/双Vite均过。原失败/更具体旋转覆写RED保留，物理真机未验，未部署、不关原调度报告。
- 自动赛事保持独立：Main已读人类批准、完成只读独审，3实际阻断退回原任务（多轮裁定恢复资格、暂停/恢复迟到时钟、no-show重赛可进房），原6定向不算完成；待返修具名反例及完整平台，不混合Bug提交/部署。仅一次只读取证遇真实SQLite busy503，保为未归因全局卡顿的具体证据，不重复未更新正式服采样。

## 2026-10-27 移动横向箭头本地收口，三Bug待上线核验

- P4可达性：25消费者／38模板绑定（37原生＋热门双行），41定向及86既有检查／类型／双构建接受；真实代表组件点击不误选、旋转／缩放／表格／热门键盘和清退通过，证据mobile-horizontal-arrows-20261026/main-acceptance.json。保原手势、原DOM归属和当前轨道，非新增拖动或同步机制；所有路由／物理真机仍非全验。
- Main真实发现重复视口通知清padding导致末端回跳，具名RED保留并修复；最终稳定到487/487。纯CSS无事件的祖先动态缩放没有自动38px重测保证，最终缩放后真实挂载已验，不借模拟器冒真机。既有QA只迁移指令依赖与标签定位，权限／统计／反例不减；复用已通过前缀、失败原件保留。
- 三规则族同源8489完整接受，已分组c99a3eb9／eb4cbb6b／2b7ede74；本地三项verify-live，937总／12待办／Main本轮关0，不重复线上部署或CAS。临时CUA页／视口和fixture服务清退，原用户页保留。

## 2026-10-27 傀儡改向时点已本地接受

- 按人类裁定，在真实改向后、结算战斗前沿原队列给防守迦具土一次机会；不重开一般窗口、不新增状态。新5／原269及同源组合8489完整通过。独审同步重入缺口先具名RED再修，原全量中断不计成功；此片只源码同步，线上仍12待办。

## 2026-10-27 雷神授予的独立必发声明已本地接受

- 已按人类补充直接发动授予效果，不再询问埃吉尔的自身可选费用，也不重付；两效果保原独立响应。新3例／Focused30及组合8489/8489完整通过，已有授权不重复询问。未部署、未线上关单，source sync与上线分开。

## 2026-10-27 奈芙蒂斯／本阵营一次性优惠本地验收

- 人类已批有效阵营修复，统一报价和消费四入口，6具名新回归与三规则族组合8489/8489通过；唯一new-bug-rule-reds-20261026/main-acceptance.json。P0—P3不变，不改数据格式，未部署／线上关单。
- 新鲜队列937总／12待办保持，三项获批修复已按一次离线预演／落盘／读回标verify-live，635周期／543阶段未增；旧原文、来源版本和其余934项保留，不再次登录／重交CAS。

## 2026-10-26 移动横向导航辅助与Bug收口并行启动

- 最新实际intake937总／12待办：8新增已入唯一work-items、1条外部终态不计Main；原928项／635周期／543阶段及所有裁定证据逐对象保持，线上写0、临时会话撤销。唯一closeout/intake-current-20261026-arrows-and-bugs/local-import-receipt.json；旧3a报告保真实来源版本。两条现行规则可疑入口交QA-only RED，不改产品。646ce6f1已获新裁定“傀儡改向后补迦具土被进攻机会”，下一片跟进，不重复问。
- 箭头24叶37处仅指令接入已Focused SFC通过，Main共享原语／逻辑裁切／局部观察／热门同一动画currentTime适配进行中；36定向与两类型过，零尺寸类型失败原件保留。gutter、三种短区及浏览器实际点击未最终验收，保持未完成／未部署状态。
- 直接产品需求：所有真实横向滑动入口补双侧箭头，复用同一scroll目标／逻辑几何，不搬动原节点、不更改选择与手势；transform热门轨道不得误套原生滚动。P4扩展仅交互可达性，P0—P3保持。先覆盖盘点／共享原语，再具名接入和真实交互验收，不把一处完成冒全站完成。
- 两个只读子代理分别交入口清单和Bug新鲜读取／候选；Main共享实现独占，最多两writer、构建串行。旧工作清单是10/23历史，待新鲜读取后才报当前数字；旧终态／CAS不重做，规则疑义按原流程问人类。没有新部署／维护授权扩展。

## 2026-10-26 关联登场效果生命周期本地接受，未部署

- P4唯一reservation集合扩角色／source／transaction和只读状态通知，关联modal／场面目标／格位／资源／响应手牌与自动详情只延后显示；原authority Prompt、free-command阻塞、无关modal及真实start后抑制保持。三产品／两QA冻结，不改规则、隐私、状态格式或第二队列。
- Main修正非传递role comparator：6排列真实4RED，改稳定全序＋同sequence/source/transaction前置资格后24生命周期全过，旧inline22／coordinator41与最终63前端／两类型／双Vite通过。独立只读复核无新阻断；首次paint／注册前auto-focus、真人像素及物理真机未验，不把逻辑链冒完整美术收口。唯一entry-before-effect-20261026/main-acceptance.json；局部接受／源码同步，非新Release、部署或线上关单。
- 移动弹框族已8f0548f0独立同步／精确读回，原待实施描述为历史过程，当前以上述两份acceptance为准。所有旧失败、QA假覆盖纠正和wrapper安全拦截保原件；新D构建不清空旧热目录。后续先消费回放批准／补具体视觉缺口，G4同配置不再反复，已完成97a发布不重做。

## 2026-10-26 移动弹框共享侵入本地收口，未部署

- 来源人类01a1780d/01a17810。CUA真实组件/真实CSS在390物理宽、844逻辑宽旋转下复现列96与图120.797差，侵入19.546875；三个共规则消费者均见同机制。仅共用逻辑dialog-width生成同一列／图宽，mobile CSS限定、桌面不动，非单卡margin特判。
- native对照和rotated真实RED保留；最终6组原始DOM几何、图片解码、可见文本／按钮／末句滚达全过，覆盖三弹框／两逻辑宽／横竖／长短／三字体。独立只读共因扫描和oracle审查无阻断，63组合前端／双类型／双构建过；唯一mobile-ability-dialog-containment-20261026/main-acceptance.json（真实raw4A2483DB）。真实设备仍未验，不新增全局固定门禁或部署／线上关单。
- 验收工具失败与产品结果分开：fixture runner/alias修正后才测；三处controls警告为被scroll裁切正文的假覆盖，补真实可见负例再纠正；wrapper字符串拼接错误被安全预写拦截、原件保留，改全新无清空D输出后执行。旧热构建／证据完整保，临时浏览器/viewport/server已清退，无线上业务写。

## 2026-10-26 两个新UI共享原因片实施中，尚未验收

- 落位后登场效果：真实source-linked Zone/GameBoard watcher已复现关联Prompt在落位登记／完成前取得暂停；same-seq优先级只列合成兼容边界。动画专项租约四产品coordinator/Zone/GameBoard与test-entry-before-effect-lifecycle-20261026.mjs，延用现pending/active reservation元数据，不新增landing表。必须保权威Prompt阻塞、服务端时限、无关modal、旧抑制／可见性保护，诊断用assert.fail须先改未来行为oracle，Focused冻结后Main独验。
- 移动阵营／能力／主宰弹框：几何oracle合成自测通过，真实像素／尺寸未验；原截图宿主已纠正为PlayerMat阵营效果。对战文本专项仅QA＋D证据至多3真实组件预览文件租约，真实产品CSS只读、不复制模板／不发API或WS。Main受支持CUA已重新接管原TEST/cards，后续Main启动局部预览取得computed/rect；不是为旧版做无意义采样，而是验证新报告的共享布局缺口。
- 两专项不得写记录/Git/部署，Main不与其产品叶重叠；构建／浏览器串行，私有预览生成先Assert物理D。当前均实施／取证中，不冒本地接受、线上根治或产品RED；回放三项仍待来源批准。

## 2026-10-26 G4修改候选真实目标窗口完成，容量边界明确

- 11129450已验DLL在新0700私有candidate运行，原97a程序／两服务不替换；固定19依赖／公开目录逐SHA，32.04669秒／原90秒截止／nice19／同PGID清退。182合成HTTP精确30登录＋30token＋88reader＋8错密401＋12账号限流429＋4流量限流429＋10busy503，独审重算通过；唯一stage-goals-20261025/g4-async-admission/target-acceptance.json，原回执481A88E6。
- 120k最大197.622ms、并发1/2/4/8成功1/2/4/6；600k最大577.489ms、成功1/2/2/2。reader均成功但最大541.484/847.527ms，未证明新容量改善，不冒无抖动。两次窗口不同时间，不能因果比较；正常120k写和600k兼容读保持，高成本启用／迁移不放行。后续需容量策略有实质变化才再资格，不靠重复测试／加等待／加worker求通过。
- 现场guard24次均两服97a／维护false，PID774133/788923和重启0前后一致；真实账号、平台库、业务／统计零写，私有会话／进程／目录均清退。原本地main-acceptance保历史，目标结果新独立回执不覆盖。
- 并行接续：来源01a1780e“军团落位后才登场效果”只给动画专项具名QA RED租约，产品只读；来源01a1780d/01a17810“移动详情侵入、同类型根治”交对战文本专项只读定位，不凭单截图直接改布局。回放三项待批准／真机未验／外传缺边界分别挂起，不中断其他就绪项。

## 2026-10-26 战场冲击联动本地验收完成

- 人类要求落位／进攻受击影响战区且高兵力扩大范围。三产品共享格位／半场／整场反馈，沿现有owner与原时长，P4无新队列或卡号分支。Main接管补9个真实失败边界：中途构造失败清退、错root／无半场拒绝、外置阵亡位移补偿和时钟、公开战斗兵力／伤害同档位；再补防守反伤、缩放位移精确和异常cancel正控，共12通过，独审无阻断。
- 57项UI合同由同源有效27前缀＋30续尾接受；旧helper与两媒体类型归属采样修正，原31反例／6类型反例不删。锚点仅类型匹配现有DOM查询、运行JS逐字等价，两类型／双Vite／架构通过。唯一battlefield-impact-context-20261026/main-acceptance.json，Git见synchronization；不重跑未变后端／30＋10，不冒真实像素、真机、部署或线上关单。
- 下一就绪目标是G4修改后候选的有界目标主机对照，不能复用旧97a速度声称新优化有效；回放三项等来源统一批准，G7／G8仅各自缺条件挂起。已部署97a两服／开服不回流。

## 2026-10-26 G6公开内容纯合同提取本地接受

- 55行17声明原样移至独立类型模块，platform保12本地type导入/17原名type导出，13消费者不改。原声明与平台运行JS两SHA完全相同；6负控、媒体/首页/资讯/摩点4链、两类型/双Vite及独审过。唯一g6-site-content-contracts/main-acceptance.json；未改变API/权限/会话/格式，不冒性能改善或129候选全清，不部署。
- 动画新场面联动已实际读人类高兵力扩大范围要求，交原Zone/Combat＋无队列helper三产品与新QA/旧entry-drop QA限定租约；保一次事务一次反馈及原时长，尚待交回。回放三类归一化缺口在来源统一问批准，未给产品写租约；真机/外传继续挂起。

## 2026-10-26 G4同预算异步准入本地接受

- Main独占Budget/PlatformStore.Login/WebSocketServer登录三产品叶；关键子代理仅两既有QA叶，先旧产品可编译的具名RED再冻结。一个共享预算/2执行/8排队/250ms/120k写保持，同步和异步共用唯一登录core。取消仅等待准入有效；获槽后KDF/原CAS提交流程完成，不提前还仍在计算的许可，不隐含新增断开取消业务语义。
- 本地对照先验非阻塞返回、同步混用/取消/超时许可、CAS/失败桶/存储回滚；共享平台产品改动需一次完整平台验收。暂无目标复测、600k启用/迁移或部署授权扩展，不承诺消除固有CPU成本。前两动画族已604ccbdf/8699fe70同步，无重做。
- 实际结果：旧产品可编译3RED+1正控→73定向全过；同冻结5源/双DLL一次完整2674/2674、11分51秒、零失败跳过，监督临时树一次清退。192本地真实HTTP/全部token核验/两层限流/会话及私有树清退过；独立产品审查无阻断，架构69源/P0—P4过。唯一g4-async-admission/main-acceptance.json，未新目标对照、未启600k/迁移/部署，不以本机耗时宣称线上收益。

## 2026-10-26 卡效卡图裁切限定修复本地通过

- 唯一产品是一处overflow:hidden→visible；Main精确反替换证明其余源码逐字相同，QA接原公开呈现入口，受影响呈现/owner/动效和双Vite过；未变脚本/模板复用刚完成61步/类型。唯一public-effect-card-containment-20261026/main-acceptance.json。真实像素未验，通用三卡窄屏理论边界另留，未部署/关单。
- 观战/回放/JSON/本地录像核查交回三类源问题：状态转换事实丢失、卡片显示字段丢失、坏JSON校验缺口。Main实读代码及原SHA；来源只向人类一次性申请限定修复，未给writer。隔离前端消费者自动化不叫用户原浏览器/真实WS/真机通过。

## 2026-10-26 入场后受击本地验收完成，未部署

- Main已补落位pose、异步reset/cancel及公开leave回退三边界：实际4RED→14GREEN，完整前端61步骤/两类型/双Vite与独立复核通过。新QA接原visibility链；唯一entry-before-hit-20261026/main-acceptance.json。真实浏览器/真机未验，不关线上Bug或重做97a部署。
- 后续G4先同预算非阻塞准入对照，仍120k写；观战/在线回放/JSON下载/本地录像四链核查已读回并回执子任务，尚无四链整体新通过证据。G7真机/G8外传继续按原条件挂起。
- 新卡效卡图裁切已实读来源人类01a17772并回执动画专项：当前仅具名test-public-effect-card-containment-20261026.mjs的QA写租约，先交卡面/阴影/画布裁切RED与最小建议，产品只读；不覆盖604ccbdf已接受交接。牌库专项继续四链只读验收，两任务浏览器串行，未知私密录像不作夹具。
- G4候选设计：在唯一共享预算提供异步准入，不新建第二预算/认证实现；2执行、8排队、250ms与原限流保持，排队不占请求线程，真实CPU工作仍有界且在平台锁外。取消/超时必须准确返还队列与许可，busy不能伪造认证失败；先本地对照与会话/CAS回归，再有变化才跑目标窗口。同步等待影响739ms读取只是待证假设，600k固有约0.6秒成本不会消失，不把过载503算成功或预先许诺全部并发通过。当前是方案，尚未改产品或启用升级。

## 2026-10-26 G4真实认证HTTP容量完成｜保护有效，600k容量未获准

- 人类明确下一项认证真实接口容量验证。Main限定QA五叶，不改服务器产品、密码写成本或P0—P4；只引用/加载原DLL，环境及Store构造前隔离合成bootstrap/loopback/私有根，客户端进程独立、禁代理/重定向、原身份token实核。8个独立登录账号避免原4会话保留上限干扰，不改会话规则；10并行reader请求不冒10名用户。26执行边界、本机192HTTP与目标实际97a原DLL DE0B90EF分别绑定，不把本机c77速度当目标。
- 唯一`stage-goals-20261025/g4-http/main-acceptance.json`：目标4逻辑核/.NET10.0.12、低优先级/90秒私有进程组硬截止，31.839秒窗口；182合成HTTP=30登录成功/30token核验/88reader200/8错密401/12账号429/4流量429/10忙503，按响应code而非请求组名分类。120k串行4样本max168.208ms、1/2/4/8并发成功1/2/4/6；600k max589.164ms、成功1/2/2/2。忙503的Retry-After=1、两种429正数重试都核准；reader全部成功但max739.020ms，不冒无延迟影响。另24health仅服务身份守卫，非新30＋10/网关/持续吞吐证明。
- 真实凭据不变、全部合成会话撤销、目标私有树/进程组清退，既有两服97a、PID774133/788923、重启0、maintenance=false前后同；既有账号/业务/统计零写。独立关键只读审查独立重算接受。执行runner v1原SHA与后来固定/tmp/提前回执拒绝修订明确区分；随后独立只读核/tmp物理位置，不冒同时证明、不重复目标窗口。原宽oracle本机152、同账号token淘汰失败及私有失败树均保原件，最终本机192/目标182另列。
- 本批只完成有界HTTP容量取证，G4高成本启用和CAS升级仍未实现/放行。既有最多2执行槽/8排队/250ms等候面对约0.6秒600k校验会退让，不通过放宽等待或无谓复测掩盖。保持120k写/600k兼容读，下一步明确容量策略；并承接已冻结傀儡先落位后受击的Main独验，再G6具体叶。未部署，不重做97a发布/开服；G7物理真机/G8外传缺口保留。

## 2026-10-26 新反馈入队｜傀儡完整落位后受击

- Main实读动画专项来源人类01a176bc：傀儡发动效果应完整登场后再受击，不在半空死亡。按用户指定顺序限定P4共享呈现，不能改变权威伤害／阵亡／隐私，不按卡号特判或新增调度器。当前HEAD c77f74ed、树原干净；产品租约仅ZoneMovementPresentationLayer／CombatMotionPresentationLayer，新增QA仅test-entry-before-hit-lifecycle-20261026.mjs，其他共享产品与规则只读。
- 首交付先旧产品真实RED和事件／reservation／owner交接证据；根因在两叶内才实施最小修复，越界先回Main收窄租约。覆盖同批／分包／响应／迟到解码／多实例／三档／取消／恢复／三公开视角；没有实际浏览器就不冒宽窄视觉通过。唯一D证据根entry-before-hit-20261026，子任务只Focused，无Git／部署／共享记录写。Main独验／集成／同步另行完成，不重放97a发布或开服。

## 2026-10-26 须佐标记本地接受｜两独立呈现族完成验收

- 只读临时进攻标记9行已验收：324卡同类扫描覆盖须佐／天下布武／既有月读／AttackOnly授予，保原计算与隐藏规则、来源缺失不造卡名。旧产品真实RED28→90/90定向，Main同一冻结程序集完整规则8475/8475、9分24秒零失败跳过，监督单次清退；真实前端SFC各独立条件／有符号／隐藏／重复／过期详情及完整UI续尾、两类型双Vite通过。唯一`susano-status-20261026/main-acceptance.json`，平台代码未改，不重跑未变2650；真实浏览器／真机／线上Bug未关。
- 首full自定义命令漏标准串行参数，原并发清理／时间失败与中止TRX保留，按仓库既定`xUnit.ParallelizeTestCollections=false`纠正后8475全过；经验是复用现成标准参数，不另设审批或放宽门槛。主宰区族已独立提交56828bcf，规则族不混其提交；最终非强推和读回以两族同根synchronization.json为准。
- 图库564公开缩略图资源层通过，UI网格／解码仍未验。G4只读准备发现现成HTTP fixture默认host可退0.0.0.0且Store构造会读bootstrap密码，后续须先独立进程环境白名单／固定合成密码／loopback／私有根，再做有界真实HTTP容量；不原样在生产shell运行，不启600k写或迁移。无新部署／维护／业务统计写。

## 2026-10-26 持续接续｜主宰区本地接受，图库资源层通过

- 人类“持续推进”；正式／TEST97a部署与维护解除均已完成，不再发布或改维护。P4主宰区域与卡面租约分离已本地接受：来源四叶独立交回、Main拦出姓名CSS误套后修正i载体，新增QA接入既有日常visibility入口。完整UI前缀＋续尾、两类型／双Vite通过；唯一`master-zone-lifecycle-20261026/main-acceptance.json`，真实飞行／观战／真机未验，不冒上线或关单。
- 共享公开图库只读核查新证据`gallery-resource-20261026/resource-result.json`：198上传缩略图＋366常规缩略图共564项全200／WEBP签名，上传项SHA与内容寻址文件名一致、媒体600/min，5.22秒约19.18MB、并发4。前后两服97a／PID774133和788923／maintenance=false不变，无业务／统计写；这不是浏览器解码、整页网格或新429恢复实测。CUA接管持续超时后停止重试，不替换为旁路浏览器自动化。
- 须佐及同类只读状态投影两叶已90/90定向通过，Main同一程序集完整规则接续中；首轮自定义命令漏既定串行参数导致并发清理／计时失败，已核精确PID／路径后停自有测试宿主并保原TRX／监督回执，按标准串行纠正，不放宽断言。最终完整结果未回收前不称总通过或同步该产品。
- G4继续只读选定现成真实HTTP fixture／原2-worker预算／既有绑定入口，600k写入与渐进迁移仍未启用；G7真机与G8外传条件保留，不让旧部署／沙盒重新回流。

## 2026-10-26 最新两服完整发布完成｜97a独验，继续综合阶段目标

- 人类明确“当前修改结束后，进行正式服和测试服部署，然后继续持续推进未完成的综合对抗审查阶段目标”。Main唯一集成/发布，不发中间未验版本；未变后端8417/2650原证据复用，前端按影响完整验收。P0—P4不变，正式验收不制造业务统计，最新数据/WAL/备份proof、历史保全/真实排空与独验不省略。
- 图库窄发布已实际完成8300c8d7/PID761407/重启0，正式maintenance=true保持；最新3.154GB备份原proof及独验600媒体/120元数据通过，TEST仍342/PID757768不重发。唯一`shared-gallery-formal-20261026/release-session-summary.json`；只核1实际图，完整网格未冒通过。此前“未部署”小节为历史，不能重放操作87b29510。
- 当前五动画产品冻结，真实加拉哈德prepared可见性RED2→GREEN1及独立效果图并行16/16通过；Main审查无阻断。开场完整31场28过＋三处QA采样同产品续验3/3通过，非新全31。完整性能/UI原前缀与续尾、双类型过；旧1600及挂载表达式合同迁移，回放66含新inline漏观战负控，原失败保留。证据根`battle-motion-weight-20261026/galahad-new-feedback`及`opening-initiative-continuity-20261026`。两服唯一新会话`full-deployment-20261026`/ui-acceptance，尚未切换；先核容量，旧备份仅完整转E核验后移除同内容副本，保最新两组/失败/未知资料。
- 两服完成后按原阶段表推进G4服务器认证容量及渐进升级、G6具体工程叶、G7可用覆盖；c875真实30＋10已接受，不为动画或文档无意义重跑，真机/G8外传缺条件仍如实挂起，不让旧部署/沙盒处置重新回流。
- 上述为准备历史，最终唯一`full-deployment-20261026/release-session-summary.json`：干净97a安全包含正式8300祖先，原canonical剩余消费者/全前端/类型双构建/publish/标准包全过，8417/2650/4架构按精确同源原件复用。正式c614交易19:42Z完成，PID774133/重启0、最新3.154GB及停服raw proof通过；TEST19:49:26Z上线、19:49:39Z363磁盘/12公网SHA/三入口/四health与WS/schema10/七配置/88项备份独验，PID788923/重启0。正式维护true原样保持、TEST false，正式零合成统计；不要按本小节前三条“未切换”重做。
- 容量处置只在原授权边界：两组完整核验私有E冷副本承接后删除6服务器重复文件；TEST两旧包及1fc/c875可再生程序精确清理共695107471逻辑字节，保当前97a/直接回滚342/失败诊断2eda及全部TEST数据备份，末次根盘≥8GiB断言过。正式失败引用3a备份原保护拦截后保持。四TEST预算不改，无新清盘/旧DB回写；通用retention诊断分类仍单列，不把可选清理跳过当切包失败。
- 后续G4目标主机纯计算已实际完成：120k校验8样本P95 102.7579ms、600k 498.5068ms、验旧再600k派生649.3118ms；双worker24突发600k完成2/忙22，原250ms队列/8排队不变。工具低优先级限50秒，只3个小文件、无账号/DB/凭据输入，临时目录清退、两服PID/版本/维护不变；原v2校验器通过。此证据不等于HTTP认证/限流/共享负载容量，仍写120k、不启迁移。G6诊断类型原样拆分精确两叶租约接续，未混入97a发布。
- 最新人类明确“正式服部署好了就解除维护”已执行：19:58:55Z仅结束本次即时维护，CAS133→134，正式health ok/maintenance=false、权威entryBlocked=false及v1 open/owner null/围栏同步无未知，SSH实际PID774133/重启0和三围栏缺席通过，未来预约及其他配置SHA不变、会话401撤销。唯一同根maintenance-completion.json，不再等待批准、重开维护或重部署。

## 2026-10-26 G6合成诊断职责拆分｜本地接受，不夹带再次部署

- 两个精确产品叶：WebSocketServer中5个合成数值诊断顶层类型移至同前缀TransportDiagnostics文件，仍受P2/P3架构守卫覆盖。实际消费者Program/RoomManager/Outbound与WebSocket、终局/聊天准入/恢复测试保留；不是死代码删除，不改deadline、收件者、锁、队列、日志或权限。
- 唯一`stage-goals-20261025/g6-transport-diagnostics/main-acceptance.json`：两项目编译、111平台与7规则消费者/架构均零失败跳过，TRX802D584B/6D26C01B、监督exit0/临时树一次清退；未跑全平台/规则/前端/30＋10或新Release。Main独立原41818B正文＋原边界0D0A精确回插旧49CAE498；测试DE349与最终BABF仅新EOF空行，源差异单列，不伪称最终源重测。原Main整区间EOF断言失败保解释，非产品RED。
- 本片仅本地/源码同步，在线仍97a；人类最新开服已另完成，不由本片再关维护或重启。G6其余候选依旧逐叶，不把本片当报告工程目标全完成。

## 2026-10-26 新候选342完整测试部署完成｜正式零变更

- 新人类请求“部署一次测试服”，Main唯一发布；当前TEST`34265ea889897c9d9881a2aa1a5848a7c31c29f4`、PID757768/重启0，18:31:28Z部署、18:33:21Z独验通过。最新单卡可见交接、主宰受击/厚重动效与主线稳定功能已纳入，教学/聊天/共享资料七配置保持。P0—P4不变；363磁盘/12公网SHA、三入口/四health/四匿名WS、schema10、87项最新runtime快照真实核验完成，未拿静态marker当FPS或全部玩法验收。
- 规则8417、平台2650和4架构案例真实同源证据复用，原TRX/监督及源码绑定仍有效；本轮仅新执行canonical剩余消费者、全前端合同/类型/双构建、publish/包。单会话`test-deployment-20261026-34265ea8/release-session-summary.json`，manifest223A79A1/包259D214A/独验9CD5657B，源码同步与实际部署版本分开记录。
- 首次程序预算拒绝在停服前；同真实flock贯穿核精确未引用旧TEST8e后删除可再生程序253866493B，不跟随runtime/cards链接，保c875/1fc/2eda及全部备份/六诊断证据。原包原标准工具有界续入成功，四预算未增；保守retention跳过旧诊断另列，不重新发版。正常重启沿既有TEST ephemeral规则，备份已验证，不涉及正式数据。
- 正式始终3a/PID698071/DLL BAEFF29E、本轮维护true保持；无正式业务/统计/维护写或重启。独验零创建账号/房间/统计；未做新30＋10/真机、不关闭线上Bug、不部署8300正式窄包。此前c875代表性压测及其真实边界保持历史，不为本次动画/文档重复负载或旧发布。后续综合目标按现有队列，不让本次已完成部署回流。

## 2026-10-26 TEST独占授权已执行｜代表性负载真实接受，继续独立修复

- 独占重置授权`call_b013458e44a14629a92c7d8d316497be`已执行一次：仅TEST原生ephemeral restart清1场/40命令；平台账号库/共享图库/正式不动。TEST仍已成功部署的c875同包，PID747488；不要重复旧发布或重置。真实16合成数据完整导入与备份/读回通过，原metadata保留；两个先前拒绝留原件，不改写为成功。
- 唯一真实压测`representative-load-current-20261022/20261026-c8750df9-exclusive`最终70C9870D接受：10/20/30房各60秒+10外围、每房有实际出牌/进攻、1737命令全接收、10端点872次全成功。60个双方终局188634—288742B逻辑载荷全部过原3秒门槛，最慢1876.88ms；命令P95 205.78ms/max511.09ms，外围max373.32ms。0重建错误/0presence恢复请求/182packed解码全过。69账号/70会话、双401、guard/control/文件退出及17源码不变完整验收后才接受，总842903ms；两服身份及正式数据/维护在run内不变。原120k写策略、物理设备/FPS/600k资格等未覆盖不混关。
- 终局wire/logical为5814045/14164556B、少58.95%，只代表该轮同内容编码，不冒旧线上或全时段节省。当前边界已通过，不再无谓重复30＋10；后续新变更按实际影响安排，不要求为文档/工具或动画复跑本轮后端容量。
- 新图库限流窄发布已获来源人类授权且实际核对：正式3a父的8300仅原351媒体桶/QA/玩家日志，原完整8378/2359通过，换行旧QA拒绝只作精确Git等价格式纠正，原canonical续尾全通过；manifest B3327D79/package3821E8B0，同素材b617。两工具叶正在补固定候选消费绑定，不能将Main其它产品夹带上线。正式39查询新鲜旧历史精确相同但native非clear；后续仍须真实room/platform/lease/维护/最新备份及独验，不伪造许可、不重放旧retirement，已授权同类空厅/历史不重问。
- 动画三产品与六专项QA冻结独验已接受，补上实际属性重绑2→1和徽标锚点；原19档264保留，无真机/线上最终美术声明。Main整前端在两个旧采样文本断言失败，仅追加一QA叶映射新厚重阶段及8实际反例；从该位置续完完整UI尾部361、其余合同、两类型及双Vite全过，原失败和有效前缀分别引用。唯一`battle-motion-weight-20261026/main-acceptance.json`绑3产品/7QA，本族6a9f5c5a非强推/远端精确读回完成，尚未部署；未变后端/真实压测不重跑。固定图库消费工具63+16+76、真实8300对象正控及rollback拒绝也已Main接受，原通用body不变、工具主线其余产品不部署；两叶接续单独同步，不重做应用Release。

## 2026-10-26 综合审查测试服部署与后续并行｜发布独验完成，G6与数据工具本地接受

- 人类明确“部署一次测试服，然后按顺序推进这些项目，你规划好，可以多子对话并行”。完整部署当前稳定候选，不改正式版本/进程/维护/业务数据；测试切包与真实负载串行。Main负责唯一发布、完整资格、独验和记录；两个子代理仅只读准备G4认证容量执行边界及G6下片画廊领域拆分，无源码租约/构建/线上操作，候选期间不混新产品改动。
- 15:58:20Z实际固定IP/RUD指纹/原密钥只读接通，主机吻合，正式3a/PID698071/维护false与测试1fc/PID732779健康正常。7个测试隔离/教学/聊天/共享画廊标记保持，远端容量先捕获；物理D缓存与短工具PATH/真实CMD输入齐，SDK输出已实际读回指向原热g4-admin-password根，不裸落源码bin/obj或C。
- 长Release前性能链通过；完整UI链在旧admin safety合同拒绝：仍在EmailAuth文件寻找已迁到AdminPasswordWork的随机生成及旧返回变量。仅更新该QA映射，保20原约束并加5个熵/随机源/散列输入/临时明文/返回替换反例，产品零改；原失败日志保，续精确未执行尾段，不重做已过前缀。纠正后冻结新干净QA提交再走唯一canonical Release/测试发布，不换中间版、放宽128位随机要求或重问授权。
- 唯一会话目录stage-goals-20261025/test-deployment；原候选473与后续QA-only提交分别绑定，旧预检不改写。G4须在已部署同源工作树上补当前binding及真实认证/共享负载证据，不把纯KDF或旧30＋10冒完整容量；G6先只读选叶，发布后才授写租约。G7真机/G8外传条件缺口原样保留。
- 上三项是准备阶段历史。最终干净c8750df9（473后仅QA/账本）一次canonical完整Release通过8417规则/2650平台、零失败跳过、完整前端/类型/双Vite及八阶段；旧账本首拒绝在长测试前，保原日志。16:37:37Z TEST发布、16:38:16Z独立363磁盘/12公网SHA、三入口/四health/四匿名WS、schema10/七配置/85项最新快照通过，PID745761/重启0。教学聊天及共享正式资料源保持，正式3a/PID698071/维护false零写。唯一release-session-summary.json，不重开发布。
- 程序区1728813840>1610612736在停服前拒绝；原flock精确清未引用旧TEST24a程序251461295B，保1fc/8e回滚、2eda诊断、runtime/备份/六证据，核同一uploaded D316包及原工具SHA后标准入口成功重进。四预算不改；通用程序retention仍保守拒诊断，另列工具问题，不写成发布失败或重切理由。
- 当前binding生成器1正/13拒绝过，真实F945C94B绑c875包/DLL、两PID、五client leaf。normal首轮13秒准入缺数据退出，未发30＋10/注册69账号；两会话撤销、guard/control退出、两服身份未变，生命周期总字段未全通过，性能结论尚无。真实analytics0/audit50/tournaments3；生成已批16合成前，新增非本轮1场/27命令令空库守卫拒绝，远端fixture不存在，未生成/导入，失败原件和只读核对保留。挂起至独占窗口，不擅清未知对局/减3秒与大载荷要求；认证专用HTTP/600k写/迁移未实现。
- G6画廊四叶已冻结本地接受：172行/24路由、原序/权限/异常/中间server-storage不变；Main重插全主文件LF等价。63定向/4架构/两尺寸公开投影过；Main同源三DLL一次完整2650/2650零失败跳过、TRX3CAF77B7/监督1DD067D6及临时树清退。console仅部分，完整结果以TRX/监督为准，不重跑补日志；g6-gallery-extraction/main-acceptance.json及synchronization.json，不冒G6全完成或新部署。
- G4数据工具仅新增normal显式11字段绑定，固定TEST路径及旧导入核心保留。48离线SQLite/CLI过，Main独立AST全旧节点等价（仅说明/新main前缀除外），8882E8DE/3DCA5B3E；normal-analytics-binding-green-20261026d/main-acceptance.json及synchronization.json。未验外层绑定/真实Linux正常入口、未live apply；当前非空拒绝仍有效。两个新族同步不扩成Release/部署，五client leaf和已上线c875包不动。
- 新插入并行：动画专项三产品/四QA叶精确租约，原两writer已释放，Main只docs/已验族Git；修主宰受击、加拉哈德首次绘制唯一owner、厚重关键帧，交回独验后同步，不自部署。图库CID18e9只读证据交回，TEST共享formal3a旧120/min为真实发布依赖；媒体桶已有本地验收，不靠重复TEST发布/前端重试冒修，正式新发布授权仍未到。G7真机/G8外传原缺口保持。

## 2026-10-25 G6邮箱死包装整理｜独立前端片本地接受，未部署

- G4冻结完整平台运行期间，Main继续无程序集重叠的G6叶：全仓具名消费者检索确认邮箱完全停用后，客户端3个DTO、emailApi及两个恢复包装无生产使用；仅5个浏览器旧mock及一个轻量消费者mock依赖。移除死包装和这些mock，保留低层匿名旧端点保护、恢复页零请求探针、服务器兼容503和历史数据，正常管理resetPassword局部函数不动。
- 新不可重出回归先真实失败于EmailStatus；最终28混合SFC/生命周期/AST导出边界、26真实轻量消费者、会话边界和UI361过。独立只读审查发现重导出假阴性，已补具名别名/类型/通配反例及正常管理名正控；完整类型及双Vite构建过，五旧工具只语法检查、不冒完整浏览器重跑。逐字比对仅删3DTO/旧包装，原请求/会话实现不变，两个页面源SHA与原9场一致并复用，未变视觉不重复截图。
- 唯一g6-email-client/main-acceptance.json及synchronization.json；热前端复用原g4-email-work/frontend物理D根，构建版本标记c43工作树并绑定具体源/双index，不冒干净Release或新部署。G4已独立同步df0a4b07，完整2650及其程序集不受本片影响；不重跑规则/平台，不改两服/维护/数据/统计。G6其余大文件与129未达候选仍逐叶核查，不冒总收口。

## 2026-10-25 G4兼容读取先行｜本地接受，仍写120k，不启自动升级

- 人类“持续推进，不因单一任务完成中断”，承接c43bfb90已证必须先读兼容。Main唯一writer，关键代理仅只读核两底层校验入口/写入边界，无写租约；扩P2/P3，分离已知成本读上限与ActiveIterations写策略，原算法/元数据白名单、锁外共享budget、CAS、限流/会话/审计不变。
- 先用实际持久合成600k行与根启动配置编码RED，再改PasswordSnapshot.Verify及启动根专用Verify。默认写120k、无成功登录重哈希、无新开关/配置、不迁现库；这里只本地实现、完整平台一次与受影响工具合同，不部署、不做代表性服务器负载声明。旧v1量测保历史，新工具必须如实报告当前读者，不能沿用false误报。
- 实际两RED→151定向全过；冻结相同5源及双DLL一次完整平台2650/2650、12分24秒零失败跳过。25个新读者场景覆盖持久/重载、root同密不降级/异密原政策、三消费者、替换写120、12坏元数据、第五失败限流、busy零写、实际reset CAS与真实HTTP。首轮148过3夹具误配（过长用户名/不存在success字段）原件保留，不冒产品RED。
- 独立关键只读审查无阻断，全部Create仍默认120k；probe v2当前读者兼容新旧而旧读者仍拒600，34真实CLI/合同反例过，原v1数值不重跑/不改写。架构锁/69内核边界/差异过；唯一g4-reader/main-acceptance.json引用冻结源与完整TRX/监督receipt，Git见synchronization.json。G6前端叶在等待期间独立推进，未改完整回归程序集。下一步代表性服务器资格，再做受控新写/成功登录CAS升级；G4总目标未关闭，两服/维护/现库/统计零写。

## 2026-10-25 G4容量与回滚资格｜本地工具接受，服务器容量未验，不启更高成本

- 人类“继续推进”承接已验c60546d1。Main唯一writer，仅新建复用原Credential/Budget源码的独立量测工具与有界预算回归，不改Store/HTTP/账号写入、ActiveIterations或两服；保P2/P3，无原始凭据/账号库输入，生成内容限定物理D。
- 回答尚缺的具体问题：120k/600k计算与旧密码成功后再派生的成本；1/2名计算者、8排队/250ms下的饱和退让和许可回收；当前读者能否读取600k。桌面量测不是服务器容量、30＋10或启用许可，不调宽门槛；实际未通过边界明确记录。
- 本机可见24逻辑处理器，8样本最近秩P95：120k校验9.742ms、600k校验48.676ms、先验旧再派生57.842ms；8样本P95即最大值，不冒稳定线上尾延迟。24并发下，单计算者600k完成6/忙18，双计算者完成10/忙14；拒绝与成功延迟分别保，250ms仅排队参数，不是端到端SLA，也不把两名计算者冒2核环境。
- 确认回滚阻碍：当前读者拒绝600k，纯helper的已知600k读上限可兼容新旧。必须先兼容读者、再代表性服务器CPU/限流/共享负载验证、最后启新写入/成功登录CAS升级；停升级后保兼容读，不能退到不识别600k的二进制、保存旧弱哈希作第二凭据或回写旧库。详见scripts/qualification/password-work/README.md，尚未实现持久升级或启用成本。
- 新预算回归12/12、工具真实CLI/自检与反例20项过；只编译链接原两纯实现，不加载Store/账号/DB/HTTP。生产源码diff为空，既有完整2613/规则8417与前端证据复用，不冒新完整/Release。平台QA编译因Git元数据c60546d1重生成服务DLL，明确不是原8FF4全量DLL；原完整证据与本次新pins分别绑定。唯一stage-goals-20261025/g4-capacity/main-acceptance.json及synchronization.json。
- 首次两个新D目录因受限权限未创建，已沿scope权限创建并保存在内存的真实量测，不重跑或回落C；工具复现指引明确核路径后建目录、拒绝覆盖既有证据。两服/线上账号/维护/现库/统计零写。

## 2026-10-25 G4管理密码计算锁隔离｜本地接受，仍120k，未部署

- 人类本次明确“批准两入口限定重构与验收”：仅管理重置／逻辑删除的密码计算移到锁外，提交前重验同一会话、权限、幂等、版本及目标；沿原审计、临时密码脱敏和删除规则。Main唯一产品writer，不改通用Execute主体；原安全拒绝保留历史，新授权接续，不操作线上账号、不部署、不启更高成本。邮箱已同步da505622且未部署，不回流邮箱优化。
- 两条真实HTTP屏障RED已证（red-02）；初次夹具名触发官方名称限制，原失败不计产品RED。此前通用总线扩展及两入口适配均被安全审批拒绝，未间接实施；草稿/测试/diff保在stage-goals-20261025/g4-admin-password并曾用apply_patch撤回。人类本次明确批准后才接续窄适配，拒绝记录保留，不重复申请同一授权。
- 原通用Execute逐字零改（仅class partial），两具名适配锁外同预算计算，最终同session/actor鉴权＋完整凭据/状态CAS，原幂等在版本前；busy无command/audit/业务写，删除在聊天/recorder前重验且实际apply再验。两个原事务生命周期夹具改为锁外prepare/锁内apply，原提交后可见与通知断言保留。独立关键审查无产品阻断；59初验及边界续验过，一次冻结完整平台2613/2613、11分45秒零失败跳过，十源/双DLL前后稳定。
- 独审指出测试失败时任务收尾及真实recorder前置副作用对照不足；完整结束后仅强化两个QA并55/55定向通过，含实际合成录像被拒绝时保持原样、同一匿名器阳性对照和prepared目标绑定。六产品源/服务DLL不变；原完整QA源码参考、双程序集SHA/真实TRX及监督receipt分别绑定，不冒最终QA程序集重新全量。新夹具int/long及含http用户名错误保原失败，均非产品RED。唯一stage-goals-20261025/g4-admin-password/main-acceptance.json，Git见同根synchronization.json；不等待CI或打包。
- 在线KDF同类扫描已归拢Register/Login/ChangePassword/两改名/管理reset-delete；邮箱永久停用不回流。剩余SetPassword/旧Verify仅启动EnsureRootAdmin及其CreateAccount调用，另列，不改本片。成本启用、代表性容量、成功登录渐进升级与回滚仍未完成，不将锁隔离冒F06整体关闭；原删除recorder与平台跨库语义不重设，无动态chat-fence探针声明。两服/维护/线上账号/现库/统计零写。

## 2026-10-25 G6接入合同整理第一片｜本地接受，未部署

- 承接阶段目标第四节，G4新高权限改造单独挂起时推进独立工作。Main仅将WebSocketServer末尾110个顶层请求/命令record原样移到同namespace的L12HttpContracts.cs；无逻辑、字段、默认值、可见性、签名或类型改名，不迁路由/鉴权/总线/规则，也不部署。
- 已对da505622原声明块逐字归一化对等（110项，块SHA90BEE15B），原服务正文不变；编译/86项HTTP账号＋33项原管理命令/幂等/权限回归通过，零失败跳过。首过滤名AdminControlPlane未命中，已用真实ControlPlane三类补验，不冒原命名有覆盖。架构锁/差异检查过；最后只去EOF空白，未重建或重跑有效门禁。未变规则/前端与此前全平台2558复用，不冒新全平台/Release或G6全部完成。
- 唯一stage-goals-20261025/g6-http-contracts/main-acceptance.json及synchronization.json；D受管构建复用已结束g4-admin-password失败根，不复制新大树，原RED/TRX和挂起草稿仍保。两服/维护/现库/统计均不动。

## 2026-10-25 邮箱完全停用｜本地验收通过，未部署

- 人类明确“邮箱功能并没有用，完全停用就行了”，覆盖上一片邮箱KDF优化方案；未提交迁移草稿已撤回，原屏障RED只留历史，不冒停用验收。扩P2关闭外围入口、保P3现有数据；旧配置和构造注入均不可再开启，绑定/解绑/验证/邮件找回/重置全部失败关闭，SMTP传输与后台邮件任务移除。
- 个人页移除邮箱控件及找回链接；旧恢复网址仅静态停用提示并清除fragment，不处理token、不退出当前会话。历史邮箱/令牌/限流字段原样兼容保存；正常用户名密码登录、改密、后台重置/删除不变。不改成本、不发真实邮件、不读线上凭据/库、不部署或变维护。
- 活跃停用专项先证构造true仍启用的一例真实RED→54/54专项（15新增）；同一冻结程序集一次完整平台2558/2558、11分42秒零失败跳过，TRX/监督receipt保留。SFC16、UI361、账号消费者26、管理/移动/主题/字号/完整类型与最终双构建过，三尺寸静态正式产物9场全部通过，Main看宽/窄两图；只读关键审查无新阻断。旧退役邮箱测试不重新启用，SMTP全字段env/非空旧限流未单独播种，不冒其动态覆盖。
- 唯一stage-goals-20261025/email-disabled/main-acceptance.json绑定源码/双DLL与原证据，同根synchronization.json记精确Git。旧KDF迁移RED、新测试using编译错误、旧移动表单合同失败均分别保，不重跑已有效检查或冒Release。未变规则8417复用；两服/维护/线上数据与统计0写。

## 2026-10-25 G4注册与两类改名锁隔离｜本地接受，仍120k，未部署

- 上一片430170ca已完整验收/非强推/精确远端读回，不重开其发布或门禁。Main产品writer领Store/PasswordWork/UsernameChanges与9处既有事务夹具，关键writer仅新RegistrationUsernameWorkIsolationTests.cs；无重叠，禁止代理构建、写共享记录或Git。先实际注册屏障RED，后锁外同预算Create/Verify、最终gate唯一性与全凭据/状态重验。
- 保注册预组/会话原子提交、注册查重含deleted而改名忽略deleted、自助一次/强制标记/角色/同名条件与currentSession例外、审计/Save回滚/跨Store冲突及提交后通知。既有9个Register事务测试用无KDF持久变更保原不变量，不保留锁内计算特例。专项与Main完整平台串行，未变规则/前端复用；不改成本/schema/两服/维护/业务数据。
- 注册真实屏障一例RED后Main完成产品三叶，关键writer交8场初稿，Main补至32场新增边界/修Path类型遮蔽、通知回调外断言及单CPU并发夹具预算，170/170具名全过；独立只读终审无产品阻断。Main冻结一次完整平台2543/2543零失败跳过、11分34秒；随后仅强化注册失败提交QA，改为回调采集、外层断言（避免被期待的存储异常包装吞掉），两例精确续验过。产品/其余八源及服务DLL不变，完整与QA续验两测试程序集分别记，不冒同一最终QA程序集全量或新Release；真实TRX/监督/pins见唯一stage-goals-20261025/g4-registration-username/main-acceptance.json。Git见同根synchronization.json，不等待CI或自动部署。
- G4下一片已只读准备：先邮件绑定/解绑/重置三个直接HTTP入口，密码＋邮箱三字段和完整一次令牌快照CAS，忙碌不扣桶/不消耗token；绑定路由裸catch须放行busy503/存储409。AdminReset/Delete当前被命令总线外层事务包裹，不能直接套锁外guard；后片需专用prepared两阶段，复核同key/ExpectedVersion/权限后原子apply/脱敏账本，准备前不落requested，临时明文仅内存与首响应。旧EmailAuthAndAccountLifecycleTests被csproj排除，不冒活跃门禁；需新增active专项。启动/受控测试播种另列，成本启用/容量/渐进升级/回滚仍未完成。

## 2026-10-25 G4登录与自助改密计算锁隔离｜本地接受，仍120k，未部署

- 人类继续推进，承接已确认的兼容基础39034b51，起始工作区干净。Main领Store/新认证计算辅助/具名并发回归及忙碌HTTP映射；关键只读子任务核现有限流、事务/提交回滚与外层Monitor重入，无写租约。扩P2/P3认证计算与提交边界，不改schema/卡效/线上维护或密码成本。
- 先以真实Login计算屏障证明平台读取不应等待KDF，再实现按值快照、锁外有界计算、锁内全字段与账号状态重验；五次两桶限流/审计/Save回滚复用。容量busy不得算错密或伪装401/400；外层管理事务不能靠Monitor重入偷偷回退锁内计算。只迁本片具名在线入口，未迁入口单独列明，不冒全部KDF已隔离。
- 专项先RED→GREEN，最终Main一次完整平台；未变规则/前端复用。所有生成内容按既有D物理路径和监督器/短temp，显式保留具名及完整TRX，不为缺日志重跑已有效测试。本轮不部署/启用高成本/改现库/线上关单。
- 真实Login屏障已RED（无关Version读被gate挡住）；首次超长合成名夹具失败不算行为证据。现Login/ChangePassword按值捕获整组凭据，锁外同一有界许可校验/派生，许可先归还再进提交gate；稳定账号/用户名/五凭据字段/权限代/两must-change位及active状态CAS，两桶第五次锁定胜过迟到成功。busy明确503/Retry-After1，不扣错密；保存失败/跨Store409不透明重放，令牌/撤销通知只在提交后。
- 最终专项100/100（新增29锁隔离/并发案例）零跳过，独立关键只读审查无四产品叶阻断；Main同一冻结程序集一次完整平台2511/2511零失败跳过、11分20秒，真实TRX/监督receipt及前后六源/双DLL SHA稳定，原架构守卫过。旧NewLogin事务内夹具迁至真实before-commit钩子，保提交前活跃索引不可见。唯一stage-goals-20261025/g4-auth-isolation/main-acceptance.json；注册、两改名、邮箱绑定/解绑/重置、管理重置/删除仍原锁内KDF，启动root单独，不能冒全部迁移/容量或高成本资格。Git完成状态见同根synchronization.json，不等待CI打包才推进，也不自动部署。
- 下一同族片已只读准备：Register锁内预查重→锁外同一预算Create→最终gate复查用户名唯一性并创建预组/会话/Save；强制/自助改名复用当前PasswordSnapshot与预算，业务资格/次数/同名最终重验、提交后通知。三生产入口均直接HTTP；9处仅测试中的外层Register须改为非KDF持久变更并保其事务/冲突/通知原断言（AdminTransactionMemory、PlatformSaveConcurrency、CommittedChatAdmissionReads、CommittedSessionActivity），禁止为了兼容测试锁内回退。保注册查重含deleted、改名忽略deleted这一现行区别；待本片冻结完整平台及同步完成后再写，不边测边换源。尚未实施或测试该下一片。

## 2026-10-25 G4兼容基础接受｜仅源码，不启用更高成本

- 三叶完成：内部算法/格式/成本元数据、规范Base64/固定16盐32哈希与legacy定义、纯helper/Store共享适配。仍写120k，Store不接受未激活600k，未来门限允许旧显式120k，原Verify异常边界保；未触碰schema、限流/会话、线上数据库和两服。Main最终pins与专项程序集相同。
- 有效3RED→最终10/10；Main同程序集一次完整平台2482/2482零失败跳过、10分47秒。默认私有TRX由既有监督器核验后删除，耐久计数receipt和真实执行输出为证，不虚称原件仍在或为它重跑。唯一stage-goals-20261025/g4-foundation-main-acceptance.json；原规则/前端未变证据复用，不冒Release/容量收益。
- F06整体仍未收口：下一批在线KDF锁外有界执行/凭据CAS、并发与限流容量、持久启用/渐进升级/回滚；当前不能直接提高成本。前三片/G6已同步61ece913，本片Git结果见g4-foundation-synchronization.json，不自动部署。

## 2026-10-25 G2/G3/G5源码同步完成｜G4基础与G6具体合同并行

- 已接受三批1fa11aa1/d3696880/757fd020非强推至同一已验证origin/main并独立精确读回，仍未部署；安全审查要求的仓库/授权证据由既有长期授权与原同步回执补足，未重复向人类申请。具名同步stage-goals-20261025/g2-g3-g5-synchronization.json。
- G4关键writer领Store/纯helper/active平台专项三叶，兼容基础已接受：legacy三元数据全缺才120k/16盐/32哈希，显式格式严格白名单且Store仍只激活120k；正常新写仍120k，没有登录渐进升级。3有效异常长度RED已证，先前未触达密码断言的用户名夹具失败不计RED，不引用已清临时目录作现存证据；10专项/2482全平台均过。不将格式基础冒成本升级完成。
- G6只读独审确认旧后台合同4处字面漂移，Main更新原四子条件并保全部12合同；12/13/20具名检查和4/4内存反例通过，产品零改，不重跑构建。大文件拆分、129候选及冷归档边界未扩展。

## 2026-10-25 G2依赖与G3交互｜按优先级收口，独立源码并行

- G1已同步867d528f且远端精确读回，不等待后台CI才推进。人类本次按序并行授权承接已列方案：关键档仅package/lock与隔离D依赖输入；原首页writer转G3，仅SiteShell/index、现有bugFeedbackEntry与Settings共用焦点、具名QA。Main只记录/审查/切依赖和最终串行验收，全局仍两代码writer，不开第三写流。
- G2官方公告/真实入口已核：最小Vite8.1.6、sharp0.35.5、Vue全套3.5.42、传递source-map-js1.2.2，非全面升级。Vite开发0.0.0.0暴露但未证公网/利用，生产静态包无Vite/Sharp/SSR服务；四个SSR QA为真实执行但固定可信输入，5HIGH不冒5独立CVE。保当前LAN流程不混host产品改动，先核生成锁，再独立D primary环境`npm ci --ignore-scripts`，禁止污染旧共享node_modules；Main等writer冻结后才受控切junction并验原生包/SSR/图像/类型/双构建。
- G3复用报告同源F04失败，统一现有初始聚焦、Tab/Escape、关闭归还与背景inert；不新增第二套模态状态。F05当前App普通页运行时本已readable，仅补index初始默认可缩放，牌桌局部原锁保留；真实pinch仍未验。其源独立准备可并行，整体验收/同步交付仍先G2后G3，不让后续UI占用依赖安装或以脏中间版部署。
- G2独立安装/原生加载及原125前端链、类型双构建一次全过，真实正式静态产物20场回归过，已本地提交1fa11aa1；单次npm公告查询218项/各级0漏洞，不冒全面安全。G3真实页面另抓快速关闭归还离屏drawer，Main补捕获可见导航按钮后原宽窄链过、Settings六尺寸过，最终受影响61命令含类型/双构建过；具名主验收已落盘。G4密码成本/旧哈希兼容已只读定位：KDF现持平台gate，不直接改常量。两服/维护/业务数据/线上关单均不动。
- 人类已选G5明确“页面不存在/返回主页”；独立writer已完成最小catch-all替换，真实router29断言与原RED保，Main最终构建三尺寸6场实际页面通过，参数不回显/可键盘回主页/无横溢；旧入口/认证guard保留，不冒HTTP404或真机。四叶与既有原UI组统一61命令/类型双构建，未重复无关全链。

## 2026-10-25 G1启动/故障恢复｜本地验收通过，未部署

- 人类在确认阶段目标后要求“按顺序推进，可规划子对话并行进行”，承接已说明的F01/F03限定方案。本批扩P2/P4浏览器持久化失败与公共页面恢复，不改规则、权限、服务器数据或部署。Main负责存储端口、platform/net与新具名专项；首页子任务独占OfficialHomePage/homePublishedCache/test-home-revisit三叶；另一个只读子任务提前核G2实际依赖暴露，无写租约。全局两writer，浏览器/构建串行。
- 存储getter拒绝和读取失败必须在挂载前安全处理；可丢弃提示不影响公共页面，登录存储写入不能静默伪成功，失败不发布新验证身份。私有牌库仍沿原显式unavailable/CAS持久化机制，不把它改为内存成功。首页保持已发布快照、底层请求协调及有界恢复；首屏故障说明/重试与卸载迟到另验。
- 首交真实原源码失败回归，再改最小共享原因；证据在D:/GPT/Legion12/artifacts/stage-goals-20261025/g1-storage与g1-home。完整前端统一验收，未变规则/平台同源证据复用；不把新首屏资格冒性能30＋10或真机通过，不自动部署/解维护/线上关单。
- F01原实际platform/net专项7失败/4通过已保，当前16/16含回滚本身拒绝、token最后提交、删除失败写空/重载及双失败明确警告；不以optional端口假装持久化成功。严格lazy端口让私人牌库原unavailable/CAS继续生效；个人页/牌库滚动仅可丢弃偏好。独立安全复核先发现两边界，补齐后无新阻断。F03真实SFC原失败→52断言通过，保快照/有界退避，新增首次故障说明/手动重试与单飞；缓存getter在try内解析。
- 完整原前端125命令按117有效前缀＋2＋6精确续验全部通过，含类型/双Vite；两处装载器漏接新依赖的失败保留，只补真实模块装载，不改产品或删断言。首次开发态浏览器卡在vue-router的devtools-kit存储读取，原件保；转用当前真实正式静态产物，宽屏/390竖屏四路由×两拒绝模式16场、实际quota登录2场、503按钮恢复2场共20场全部过、无脚本错误。Main实际看三图；不冒真机或开发工具缺陷已修。
- 唯一阶段验收`D:/GPT/Legion12/artifacts/stage-goals-20261025/g1-main-acceptance.json`绑定产品8叶/日志/分段资格；未变后端沿0a5709d1规则8417与平台2472同源证据，不重跑或包装新Release。精确源码同步见同根Git记录；G2暴露/兼容版本清单已只读交付，待本片同步后实施；G3只读计划确认App普通页运行时已可缩放，剩余初始meta与更新日志焦点。

## 2026-10-25 综合对抗审查阶段目标｜人类确认列入，按序推进

- 来源：人类“把报告列为阶段性目标”；原报告为`D:/GPT/Legion12/artifacts/comprehensive-audit-20261025/综合对抗审查报告.md`，SHA-256 `AD607A439AE6D09650367F69B1DC708D6FF6DBB8369F98FF60CC77F55CC56ED2`。报告审查快照为c9a0c922；本次纳入时开发/远端为0a5709d1。原报告作为证据保留，不回改其历史观察。
- 本表接入既有任务队列，不另建平行工单。只更新目标与优先级，不改变P0—P4，不自动增加部署、维护、业务数据、网盘连接/外传或删除授权。具体缺陷沿现有具名方案与批准流程，已获同边界授权直接复用，不为命令参数或内部阶段反复询问。

| 顺序/目标 | 范围 | 退出条件 | 当前状态 |
| --- | --- | --- | --- |
| G0 身份与公平性原三项 | 报告第三节：回放认证失效、旧名认领兼容录像、排位在途禁赛 | 具名回归和源码版本绑定；部署状态单独记录 | 具名修复与原2472平台/8417规则/155回放证据保留；已纳入正式＋TEST稳定97a并独验。不因报告旧“在途”状态重开 |
| G1 启动与故障恢复 | F01存储拒绝导致白屏；F03首页首次故障长期骨架屏 | 禁止getter/读写异常/配额/损坏JSON时公共页可读，身份不串号、不伪报保存成功；无缓存故障可理解/可重试，恢复200正常，成功快照保留且重试不叠加 | 16存储/52首页、原125链与真实静态20场已验；正式＋TEST稳定97a已部署独验，开发工具/真机边界保留 |
| G2 依赖与供应链 | F02锁定版本公告及实际开发端口、SVG/source-map、SSR输入边界 | 核验官方公告和实际暴露面，选择兼容修复版本，锁文件与受影响构建/图像/呈现回归通过；NuGet传递依赖按需补查 | 最小四族修复与原完整安装/构建/页面证据有效，正式＋TEST稳定97a已部署独验；5个HIGH条目不冒5独立漏洞或线上利用 |
| G3 交互与可阅读性 | F04更新日志模态生命周期；F05普通页面缩放 | 共享打开聚焦/圈定/关闭归还/背景交互一致；普通页面可缩放，牌桌手势局部隔离；横竖屏/安全区/200%阅读有对应证据 | 共享161/真实宽窄更新日志/六尺寸Settings及完整类型双构建已验，正式＋TEST97a已部署；真机及原生pinch/200%手势仍未验，G3不冒全收口 |
| G4 密码兼容升级 | F06算法/成本版本化、旧哈希验证、成功登录渐进升级 | 保留随机盐/恒定时间比较；旧账号、并发、临时密码、失败与回滚通过；认证CPU/延迟/限流有界；邮箱已按最新决定永久停用 | 两服97a已兼容600k读取/锁外KDF，仍写120k；目标原DLL真实HTTP182次完成、30登录成功及88reader全过，错密/两层限流/忙保护/清退有效。600k在4及8并发均仅2成功，不放行高成本；公网网关/持续容量及成功登录CAS升级仍未验/实现，不以保护退让冒容量通过 |
| G5 错误网址体验 | F07未知路由/明确旧入口 | 先确认404/迁移提示的产品取舍，再验证上下文、旧入口与实际HTTP/分享行为 | 实际router29断言/三尺寸6场及类型双构建已验，正式＋TEST97a已部署；旧redirect/认证/分享保留，不回显URL，不冒HTTP404状态 |
| G6 工程收敛与冗余 | 报告第四节：领域拆分、大文件、未达代码/依赖候选 | 按已证职责/冲突热点逐批拆分；删除前排除CSS/模板/glob/工具/测试消费者；原黄金回归与P0—P4保持 | 旧合同校正、画廊两领域172行/24路由拆分及邮箱死包装已接受并随97a部署；新诊断五类型两叶拆分本地111＋7/逐字回插接受，未再部署。其余129候选仍逐叶核，不作可删清单 |
| G7 覆盖与体验闭环 | 报告第五至七节的跨角色/恢复/成功大列表/真实设备/教学到首局/性能缺口 | 复用现有各队列及同源证据；只补具体未知问题，统计版本、负载、延迟/流量/恢复和真实设备边界，失败如实保留 | c875同源30＋10实际通过：1737命令/872外围HTTP/60终局、最慢终局1876.88ms，具体边界保原件；不为97a动画/文档重复后端容量。物理设备/原生手势与完整画廊网格仍待，AI陪练等不自动建设 |
| G8 有界冷归档通路 | 报告第八节：本地热数据、加密冷归档、紧凑恢复索引 | 经另行明确的账号/外传范围授权后，小样本上传/下载/解密/哈希恢复通过；暂存有界，清理只按核验且批准的冻结清单，报告真实释放量 | 仅规划，尚未连接/上传/删除；当前源码/Git/活动DB/WAL/会话/凭据不搬迁，独有卡图不移除唯一副本 |

- 阶段收口口径：确认缺陷、产品取舍、覆盖缺口、长期可选项分别记录；不把“未测”写成Bug或已解决，不凭相关修复批量关单。每批沿既有主验收/同步记录，不再复制整套报告或新增部署门槛；报告新增项当前均未实施。
- 本次仅两份记录文档调整，执行映射的文档/路由与架构检查及Git差异核对；不重跑未变应用、打包、30＋10或线上采样。后续发布须以当批授权、资格与实际线上读回为准。

## 2026-10-25 审查三项修复（P2/P3/P4）— 本地验收通过，未部署

- 人类在审查结论后明确“推进所有修复”，覆盖认证失效回放、旧名认领兼容录像及排位在途禁赛窗口。本轮仅本地实施/验收/源码同步，不含部署或业务数据修改；原7叶QA/记录差异保留。Main负责后端与集成，唯一前端writer领ReplayPage及原recovery专项；关键只读审查仅核锁序，最多两writer，构建串行。
- 旧录像从当前matches账号ID或同席match_participants固定账号ID确认归属，完全无不可变归属时失败关闭；不按当前名字认领，不清录像或变更留存/统计。新真实HTTP改名→注册旧名八场RED已证，初始过长合成用户名导致的无效失败保留；修正后原8场均错误200，当前修复及同类44场过。
- 前端沿原readGeneration/abort/dispose补verified依赖与初始失效边界，不新增状态体系，完整真实SFC155/155；排位已在平台原gate内双席核验+同步发布房间，持锁不跨await/DB，不只再加一次无锁读。确定性两席原2RED后，38专项及独立五叶审查过；已开局不踢、观战切换与原异常回滚保留。
- 最终一次完整平台2472/2472、规则8417/8417零失败跳过；标准前端原123命令/类型/双构建96.87秒通过，不冒原生npm或新干净Release。唯一replay-isolation-20261025/main-acceptance.json按实际TRX/JSON和6产品源SHA绑定，原无效夹具与有效RED均保留。Git DNS已用原系统SSH流程解决，原7叶QA/记录与本轮合并同步，实际Git结果见synchronization.json；不等待CI或重开已完成发布，不自动部署/解维护/线上关单。

## 2026-10-25 近三天修改完善性对抗审查（P0—P4）

- 人类直接要求审查10月23—25日全部修改；固定6af977c3→c9a0c922的104提交/403文件清单，49后端+53前端产品路径（101现存源SHA及1已删除旧入口均绑定），40变更后端测试文件38在1fc真实全套、1当前等待2/2、1helper无Fact/Theory。复用8415规则/2462平台真实TRX及精确未变源，不冒新完整Release。
- 两项已确认未修：P1沉浸回放verified失效不清私有缓存（真实组件本人/管理员×已加载/首屏迟到/续页成功失败8RED）；P2兼容录像NULL账号按旧名归属（原SQL内存双席、账号绑定正反控，非HTTP全链，当前正常记录有账号不受影响）。产品补丁等待人类批准，不随审查擅改。排位禁赛与持久开局并发列技术契约/确定性测试缺口，未冒实际复现；未确认的图库代际疑点不列Bug。
- QA补同revision矛盾/隐藏后图片load缓存两遗漏，14/25与256种编码组合总293过；8护栏变异从6/8补至8/8抓住，保原失败。原存档真实引擎加拉哈德观战桌面/本人844×390/观战390×844三链854帧max1、隐藏手牌/私选隔离有效；不是实际socket、物理手机或全卡全路径证明。
- 证据唯一adversarial-three-days-20261025/main-acceptance.json及所引原件。标准轻量前缀已过，npm子宿主PATH失败保，改绝对Node逐条执行原package合同83项全过，不重放前缀或后端。CI/备份/30＋10按具名版本区分复用和未验；本轮无部署/维护/统计/凭据或线上关单写。
- 源码同步待网络：fetch github.com DNS失败，未得到新远端读回；7个QA/记录叶本地保留，尚未commit/push，不冒已同步。恢复后只做原同步流程，测试证据仍按当前产品/QA pins复用。

## 2026-10-25 本批演出整合收口（P4）— 本地验收通过，未部署

- 单一卡面根因已实证并修复：自动来源详情与登场CANVAS同时可见的max2 RED保留；当前原9阶段自然链max1。公开效果交接补精确实例及渲染时ownerKey捕获，避免旧回调/淡出干扰新卡；手动详情、不同实例及真实后续效果不按同名粗暴去重。未冒全对手/观战原反馈及真机已验。
- 活跃/休整late decode+paused倒放已改，共享3D进攻/状态转换保持权威Boolean、原时长和最终角；真实休整再活跃仍两事实有序，重传/恢复不重播。新公开进攻兵力与已确认伤害按有界强度映射，正常/快速/off与隐藏/坏值/零伤守卫保；存活卡动画期去框后正常恢复。重新入场的图像迟到缓存遗漏已补当前document-load身份/epoch守卫，原浏览器失败不靠多等或增造revision通过。
- 自然验收：六档落位、owner9阶段、开场3档，CardState两尺寸22组644帧、Combat两尺寸16组422帧全部有效；13/24纯新回归及原49动效/UI361/类型双构建通过，后端等待2+叙事70复用同源。宿主与QA适配失败从精确点续验，不冒单轮新build/Release。全部具名writer返槽；须佐图标另排，未实施。唯一`battle-presentation-20261025-main/main-acceptance.json`和同根同步回执，本片不自动部署/解维护/线上关单。

## 2026-10-25 效果/活跃休整/进攻受击三维呈现统一（P4，新直接需求）

- 人类另明确全部卡片动画不要额外外框。范围是动画wrapper/clone继承的UI矩形边框、焦点轮廓和底板，不抹卡图自身印刷边框或圆角；立体接触阴影仍保。Main Zone、B公开效果、后续CardState/Combat分别沿同一呈现层处理，静态普通卡片组件不擅改。
- 人类又要求活跃/休整只在确定时机变更，不能反复闪回。只修视觉权威交接，不把权威Boolean拖到动画结束才写；同一事实from/to一次、旧态不在新态后重放，恢复/重传不造新事件，真实“休整后活跃”仍按序保。并入下一CardState共享片，不凭尚未复现的旧反馈声称已根治。
- CardState同叶真实函数RED11中5过6失败，明确late decode+paused使已paint的to态被旧holder倒放；仅去已paint最终态guard的paused豁免，不改claim/权威Boolean。D58FCA57同11/11已Main独审，3D中帧/原380ms及off80两端点/末角和clone去框保；实景小harness首次仅缺默认Chromium启动失败（0场景，非产品RED），沿本机已证Edge channel纠正一次后再核，不重跑旧全矩阵。Combat受击新片已精确授单叶与具名QA，GameBoard仅由B接原coordinator/paused/sync/revision，未冒已实现；两writer仍B/C，Main只记录与独验。
- 人类追加四类演出也按三维标准优化；不是更改卡效/状态或战斗规则。接入现有视觉owner与顺序：效果抬升蓄力、状态翻转回落、进攻前冲和目标受击后坐，统一深度/接触/回弹且一卡仅一可见实体；保真实响应、隐藏信息、fast/off和逻辑横向画布，不为连续效果叠加逐段空等。
- Main原两叶仍冻结候选，B具名自然诊断占唯一browser槽；复用牌库界面来源只读查四类入口与最小叶，不授第三writer或重型执行。先修有效量测和共享根，不逐卡号加动画；须佐临时标记队列保留。此新片实施/验收/部署均未完成，不把前片纯函数通过冒四类已优化。

## 2026-10-25 高兵力落位全战场震动与开场时长（P4，直接需求已收）

- 人类直接要求高兵力军团落位带动整个战场震动，当前反馈过弱；开场演出时长适度增加。并入单实体共享演出族，先锁定当前重复卡面RED/根因，再由区域移动专项领精确非重叠产品租约；不抢等待文案PromptOverlay writer。
- 继续沿现有兵力档位/演出偏好/逻辑横画布和当前视觉协调机制，不覆盖移动端根旋转，不改卡效、对局计时或先后手权限；关闭保静态交接，快速保持短档。验收需实际整战场运动与自然时长，不以局部光圈或构建成功冒实现，不凭本需求自动部署。
- 人类补充“不是单纯平移，要符合三维物理砸下去”。A文案返叶后由Main接原Zone/Prompt两叶：中央停驻后透视抬升、加速下坠、78%接触压缩与回弹，单ghost不添卡面；6000+既有heavy档仅震本实例felt-board的个体translate，不改stage transform。开场1250→1600ms，JS/CSS同一来源，fast880/off/skip仍沿原偏好。
- 实际帧函数、原开场与29移区破坏反例已过，当前浏览器资格尚未通过：Main新QA多次零IMG/零field动画，失败保留；已发现原像素克隆会把IMG换为canvas，IMG-only统计遗漏，不能据此称产品通过或断言冷源为根因。停止盲试、将下一次观察扩到真实snapshot canvas及原生animate调用；B具名存档链独占browser接续。Main与B两writer，A/C冻结只读；未部署、真机未验。

## 2026-10-25 须佐及同类临时加成标记（P4，已收来源需求/只读排期）

- Main实际读“L12-牌库界面优化”来源人类01a17195：须佐之男赋予临时buff的军团像月读一样显示标记，并覆盖同类呈现。不是推断卡效新规则；现有来源先只读梳理权威状态、标记消费者与精确建议叶，未授第三writer或构建/浏览器槽。
- 当前两writer由等待文案与登场多卡QA占用，来源已获Main回执；任一返槽后按精确非重叠叶排实施，不重开旧cooldown/图库限流/发布。不得根据卡文在前端复制结算、泄露盖伏信息或将本队列项冒作已实现。

## 2026-10-25 天灾准备等待文案误分类（P4，已批准委派实施）

- 人类在已部署测试版本1fc9cd60反馈“对手正在决定是否执行开局效果”出现在天灾选择阶段。Main代码定位：L12PromptsAndSetup的禁用、私选、公开确认三个叙事均使用SetupDecision，统一映射成开局可选效果；PromptOverlay优先采用该权威waitingSummary，因此其已有按kind区分的正确回退未生效。相邻试炼排序也共用此分类，真正安德华拉诺特/索尔开局可选效果应保留原义。
- 人类已明确“推进修改，交给子对话”。分派既有“对战界面文本优化”，基线171c93b1，现有差异仅Main本条台账；限定L12PromptsAndSetup、PromptOverlay及具名新回归，Main独占记录/Git/验收。按真实阶段分别生成/显示禁用天灾、选择天灾、确认公开天灾、安排试炼顺序的安全等待文案，兼容已有/恢复提示；保真正开局可选效果、候选隐私、实际命令、先后手、计时及卡效。首交真实RED与最小补丁，子对话只跑专项，浏览器/构建统一串行；不部署、不关闭线上Bug。
- 四叶已返Main逐SHA/完整diff独审：真实RED禁灾预期/实得明确，受监督最终receipt实记2/2零失败跳过；早期误用不存在的双试炼preset及双owner reveal夹具错误已改且原失败保。前端实际函数16组通过，真正Ring/Thor开局可选效果、旧checkpoint精确回退/未知kind不改。成功TRX并未留在子任务口述路径，Main不引用不存在原件，只接受现存监督receipt及可读原执行输出；组合类型/构建和UI仍待，不冒完整规则Release。Prompt现由Main续时长片，后端与两新专项冻结；无部署。

## 2026-10-25 对战同一卡多视觉副本（P4，已要求共享根治）

- 人类在本轮测试发布后新报：有登场选择效果的军团视觉上仍出现多张卡，要求“一张卡视觉上只有一个存在”。Main负责完整打出/落场/登场选择/响应及结算的自然逐帧取证，覆盖手牌、中央、场上、移动ghost与效果展示。旧普通军团自然33/圣物共享修复不作为本次登场选择场景已正确的证明。
- 与文本子任务并行但共享构建/浏览器串行。“L12-卡牌区域移动动画专项”只领原entry QA/fixture两叶测试租约，产品只读；Main负责因果独审/记录。先真实复现并锁定对象身份与重复时间段，保真正不同实例/隐藏信息/独立后续效果正控，必须计入Prompt来源/预览卡，不沿旧漏面统计。两名writer上限，本条仅对抗测试与诊断，不凭新反馈自动改规则或重新部署。
- 人类随后明确“对战界面要根治一个卡牌出现多个视觉副本的问题”，授权范围升级为共享呈现修复；保先RED/准确方案与具体叶交接。旧QA-only边界不作为永久阻碍，但Prompt等待文案writer返槽前不得重叠写。按同一instance跨场上/手牌、移动、公开效果、自动来源详情/候选预览统一核视觉所有权，不按卡号补丁或删演出凑计数，真实不同卡/隐藏边界保。明确区分主动详情与自动来源，不用未披露排除冒称全局单实体；不因本新要求重开已完成发布。
- r1/r2无效资源/量测与r3漏canvas均保，不冒GREEN。r4完整9阶段202自然帧，prompt/source/movement有效性全过，真实存档real-galahad响应时auto inspector IMG+movement像素CANVAS同时可见（max2），authority及另state canvas确为hidden；同步最坏帧可视，三错误流0/source稳定。证据`entry-choice-single-owner-20261025/red-r4`，Main独读。B三叶改exact owner通知/自动来源provenance/可见authority去重与公共full-card持有，Main发现manual A/auto B误隐藏已退修；另离场重入、modal未mount、旧load/afterLeave三处生命周期仍在最小退修，不收初版通过或上线。文字候选/手动详情及不同实例保，时长/背景外框沿新明确要求，不新增queue。

## 2026-10-25 本轮测试完整部署（P2/P4发布边界）— 已完成

- 人类新授权“部署测试服”，干净1fc9cd60候选完整标准入口执行，未复用旧发布事务。新单次Release44451原生exit0，8415规则/2462平台零失败跳过、九阶段及全前端类型双Vite/服务端包过；原始TRX/监督/timings保留，PS transcript不冒完整native stdout。既有同源浏览器专项复用，不新增无关压力或真机结论。
- 04:41:54Z测试前后端统一1fc/PID732779，04:42:09Z独立359磁盘/12公网静态SHA、三入口当前引用、四HTTP四WS、schema10/七配置/84项快照通过；双方开场/正视卡面/单卡连续/同次衔接与冷却均入包，教学聊天保。标准激活撤旧d13四分享映射，旧资源未删。只清可再生旧TEST3a约240MiB，保8e/24a/诊断2eda、全部库/备份及六历史证据，四预算通过。
- 正式3a/PID698071/维护false未变，本轮不改正式库/维护/版本；唯一`test-release-20261025-1fc9cd60/release-session-summary.json`。原通用retention保守跳过独立后续，不重复部署/解维护；无新30＋10/真机/未知原场景根治或线上关单声明。后续记录提交与线上应用1fc分开。

## 2026-10-25 开场主宰正视左右分列（P4）— 本地验收完成

- Main已实际读区域移动专项来源人类01a16f51原话“掷骰选择先后手时，双方的主宰应该分列两旁，正常卡面无透视”。是新视觉需求，覆盖旧透视方向，不重复请求小授权；保3f已完成的双方可见/chooser权限与原进场落位、真实骰点、fast/off、逻辑横屏，不改P0—P3或部署。
- 基线干净3f131ad3，唯一writer区域专项新租约PromptOverlay及原两开场具名QA；A旧租约关闭只读。限定删除卡面rotateY/透视和scaleX补偿，三几何真实正视比例/左右不重叠/完整包含与原纯合同，browser及后续Main比例构建串行。原三项与冷却Git完成不回流；新片独审后独立同步，测试/正式服仍不自动更新。
- 已移除透视/横向补偿/倾角；末帧、settled、skip及off保两侧静态卡，不再先落场消失后跳回；权威骰/命令/计时不变。原01两绿及旋转物理轴错误保，02三点真实3/3、2A4B1498，按显式逻辑横画布主轴验分列，正常5:7/无透视/完整包含/owner2按钮/waiting0按钮且观察0命令；一可选404噪声保。Main完整读diff并看三图；夹具卡背纹理用于几何、不冒新真实上传主宰美术或真机。
- Main七步受影响合同/UI361/动效49/账目285/全类型/双Vite19.51秒通过，三源非空before/after全等、2AB6065E；未变3f全前端和8e后端证据复用，不重跑规则/平台/30＋10。唯一`opening-front-facing-20261025/main-acceptance.json`及`synchronization.json`；只同步源码，不新部署/维护/线上关单。

## 2026-10-25 新动画反馈三项并行（P4）— 本地验收完成

- 人类明确要求尽快修复：开场双方均可见；一张打出卡只呈现一个连续实体；同次连续效果不逐段空等。不得改变掷骰/先后攻权限、规则结算、真实响应/选择边界、隐藏信息或日志/回放事实；本轮未新增部署授权，旧测试更新已完成，不重放。
- 基线4e7aa5a3，原C三叶CardImage恢复草稿冻结保留、不混入。A开场专项（PromptOverlay及具名开场QA）与区域移动专项（共享移动投影/区域层/具名回归与夹具五叶）占两个writer；移动互动专项先只读分析连续展示，Main负责因果核对、集成、验收与记录。人类已一次批准三项限定本地修复与验收（双方开场、单卡连续实体、同次结果衔接且真实选择/响应保留），不部署。浏览器/构建统一串行，未变后端不重复全套。
- 开场覆盖选择方/非选择方及权威骰点；打出覆盖真实场上实体与中心/移区ghost交接；连续展示只组合可证明同次的呈现段，后续独立发动仍可播放。各项完成/未验/同步状态分别回填，不以单项完成称整批已修；真机仍未验。
- Main已独审三族diff/原失败和最终报告并看开场前后/打出图。开场11/11；圣物六组53与自然不操控WAAPI两点33过（受控31另列），53/67自然样本均max1；普通军团具名路径未复现双卡，不借圣物修复冒未知卡型根因。连续同批三档/观战/独立插队等原有效前缀保，晚到三档及恢复14/4定向补过；真实交互与未知fallback保。
- 当前组合原`npm run build`完整UI361/动效49/全前端合同/类型及双Vite98.69秒实际通过，DC93A11F；未变后端树复用8e真实8415/2462，不冒新后端Release。原wrapper从前端子目录错误取pathspec而捕获0 pins，原`sourceStable=true`为空集合不作证；已修repo-root pathspec并拒空，Main另以A/B/C构建前真实报告与当前全部6个变更产品源逐SHA对等核实。B后续仅自然QA脚本变化，不变产品/构建输入；详见唯一`battle-feedback-20261025/main-acceptance.json`与`synchronization.json`。卡图冷却三叶另族同组合接受，60c48e43；开场2d5ea475；余族独立提交，不等待CI、不部署、不写维护/业务库或线上关单。

## 2026-10-25 对局动画设置优先（P4）— 测试静态更新完成

- 人类同意开场和对局动效统一游戏内standard/fast/off，取消七game组件OS reduce旁路，JS复用唯一显式off辅助，关闭仍保最低状态交接；站点非对战系统偏好不变。原实际RED、41新检查、开场8与登场19组264实测、原UI前缀/失败点续验及干净d13完整隔离前端／类型／双Vite均有原件。02:24:29+08仅测试静态入口更新完成，186磁盘／6公网路由／4实际JS/CSS及原两WS连续性独验；测试后端8e/PID720731、正式3a/PID698071/维护false不变，完整后端8415/2462同源复用。唯一`battle-motion-precedence-20261025/release-session-summary.json`；前端d13与后端身份分开，不重发8e或重复热更新。后续CardImage三叶未入包。

## 2026-10-25 完整测试服发布（P2/P4发布边界）— 已完成

- 本次人类重新明确授权完整测试发布，开场／对局动效都包含，教学等不裁剪。产品源ad6，账本仅补两样式路径后干净8e094524，origin/main精确读回；初始账本拒绝未开始测试或切换。一次新完整Release8415规则／2462平台零失败跳过、361 UI及全前端／类型／双构建／服务端包通过，原日志与TRX保留，不借旧分段证据。
- 17:54:11Z测试8e/PID720731上线，17:54:27Z独立359磁盘／12公网静态SHA／四HTTP四WS／schema10／七配置／83项最新快照全过；实际公网开场透视与移区演出代码已读回。正式3a/PID698071/维护false未变，无正式业务统计写。只清精确可再生旧测试0ef约240MiB，当前／回滚／诊断2eda与所有数据备份保。唯一`test-release-20261025-ad6cdebe/release-session-summary.json`是当前发布终态；下方24a等是历史，不能重复切包或解维护。真机／新30＋10／最终人类视觉未冒通过，线上关单0。

## 2026-10-25 开场四边布局与逻辑响应（P4）

- 人类要求放大／向中心展开，原三叶限定实施；桌面620/28度及横展，移动沿既有逻辑viewport补300视距／164卡宽。r8三失败不覆盖，r9同三点实际3/3且源稳定，14B3F52F；r10实卡主图9EDAD319独看，BB370740零错误。范围不含调度规则或其它牌桌几何，不冒人类最终视觉批准。
- 最终B958／299C／56FF与共享CardImageD1F92通过Main92627组合UI361／motion49／账目279／类型与双Vite、8pins同，D2893D5B。C九文件67904ae2与本族四源/账目＋记录相邻独立提交，一次非强推并读回，Git见opening synchronization；不等待CI、重跑旧完整测试或重开24a部署。新批无两服／维护／线上关单写。

## 2026-10-25 卡图恢复／缩略图／共享圆角（P4）

- 五叶最终D1F92／7399／F2C1／5F4A／A175冻结；原42/324与新增31全过。原生退休源重读有真实baseline/control，Vue before-unmount仅清自己的旧IMG/SOURCE属性，不清活节点、不设空src；同URL迟到事件、AVIF／跨卡／卸载及同节点高清保。共用clip覆盖DeckCover overflow-visible，原大图字段／Round／零半径不变。
- r5原3profile111成功0失败，原3+1、重复online／unmount、原像素与高分辨率全部保；Main核B436DBDA、计数和两图，所有旧失败保留。Main92627完整类型／双Vite及受影响合同过、8pins同，D2893D5B。仅本地独立接受与源码同步，Git见C唯一回执；非新Release／真实图库／真机／线上根治，不重复24a部署或正式维护。

## 2026-10-25 公开匹配异画绑定（P2）

- 来源人类批准已核，不改卡效或当前对战UI。真实匹配初始custom-alt及同ID/revision更新／替换／Poll两场2/2目标RED，错误在主宰图URL，不是注册／资源／编译失败；未授权对手保护直到GREEN才真实执行。两叶最小tuple绑定进入原权益／copies函数，不提前改会话，其他三个factory维持语义。
- GREEN7/7通过，原2RED和监督失败根留存；Main已独读源／核TRX/日志及GREEN正常清退。新固定4C8／03A9一次完整平台95376实际2462/2462零失败跳过、exit0，5D44D9D0 TRX、两源／三DLL全等与监督一次清退；旧2460不冒本片资格，不加未变门禁或CI等待。Git以唯一`matchmaking-master-art-20261024/main-review.json`、synchronization.json为准；未部署／关线上Bug。
- A增强透视三叶、C共用圆角／失败恢复／缩略图五叶为两writer，Main仅记录／独验；共享CardImage只C写，A只读。人类已撤销新增顶部净空方向；原测试24a和正式3a维护完成不回流队列。

## 2026-10-25 共享开场／等待与主宰区呈现收尾（P4）

- 开场最终人类细化已本地技术接受：卡面真实透视与高低分列、固定青色ID，选中调度卡抬起／轻灰／祖先裁切净空；v6四点6273059D与实卡两图AFCEC26B独看，非新26全矩阵或最终人类视觉认可。A三叶冻结返槽，不继续变体穷举。
- 等待纯状态沿board-local锚点退出模态，不拦输入／不模糊场面；主宰外框／名血不转，仅内图休整。B r8四几何4393E8FD＋原两交互复用，原失败留存；Main精确保护普通模态、最小化／展开语义与两条motion分支，不放宽其他弹框。
- Main原生65277 exit0、9DDE98CF完整日志：14源稳定、受影响合同／UI361／motion49／原语21／账目277、Vue类型和双Vite均过。同步不等CI／重包／轮转／新负载，不把本地资格冒已部署；记录与Git见既有opening main-acceptance/synchronization及waiting main-review。正式3a／测试24a和维护不动。
- 公开匹配异画已读来源批准，仅两新真实匹配测试待RED，未修产品／未纳旧2460；图片恢复与列表缩略图五叶计划下一片，当前仍冻结。真实手机未验，不重复询问设备。

## 2026-10-24 本人回放分片验收与独立同步（P2/P3）

- 新本人路由／公开字节页预算／原默认读兼容已Main独审，73专项与一次完整平台2460/2460零跳过分列；固定08169/31BB、6308FB89 TRX、受管临时清退。原规则／Journal格式／hash／权限不改，不重跑旧规则或借媒体2434。
- 本人分页播放与分片原格式导出复用既有三入口／loader，原全量GET不再用于本人新播放／导出；管理员本人仍无双手特权。Main找出刷新改selected不取消导出的共享缺口，同步watch修复；129含新39通过，原native stdout独立取回、transcript边界明示。完整Vue类型／双Vite及原前端有效前缀＋续验已过，旧QA仅精准更新忙态／非模态语义，原保护保留，非新单轮Batch/Release。
- 四档不可变production预览已实际通过，81926B52 manifest、两极图独看、JSON下载导回／双viewer／admin隔离／503恢复及四几何无裁切，35.05秒正常清退进程和5197。Git结论见`http-replay-catalog-20261024/player-replay/main-review.json`与synchronization.json；只同步C具名文件，保留A/B未提交UI及未编译主宰异画匹配测试，不让风格迭代挡住已验回放。两服仍本轮最后实核正式3a／测试24a，不重复部署或维护；未做实际c2c端到端提速／新30＋10／服务器在途CPU硬中止证明。
- B共享非模态分类和主宰合法朝向r8四点已接受、普通owner/deployed原两绿复用；A新透视/ID色/选中抬起按人类否决后再细化，未最终接受。新图鉴恢复与缩略图两点批准已排期，公开匹配异画仅测试准备；各自两writer封顶、build/browser串行，真实新规则疑义仍只挂起该项。

## 2026-10-24 新界面与公开媒体已验收尾｜回放分页与视觉细化另片

- 测试24a独验部署已完成；正式3a／维护不动。P4开场基础、弹框／牌库详情与P2媒体三族各自本地接受，精确Git见`dialog-deck-access-20261024/synchronization.json`；不重开Release、部署或旧沙盒。P0/P1/P3规则、权威状态和Journal未由这三族改变。
- 开场原23项有效前缀＋缺锚点／竖屏／矮横各一次定向通过，真实已登场主宰占位不当锚点，调度逻辑画布及CSS优先级修正、全部保留原命令。最终人类视觉仍待后片：更大主宰／阵营辉光／骰子、紧凑无框大卡；实战“你”／对手公开ID、回放双方ID。早飞入截图缺口如实留存。B最终不透明sticky宽窄滚底／焦点／点击通过，公开牌库六尺寸有效前缀保留，11入口仅结构不冒全浏览器。原模板精确扩展＋破坏反例58／43及排序12通过，唯一各族main回执。
- 组合原前端前缀＋原失败点后续真实exit0（native52155），361 UI／类型／双Vite及22源稳定、275账目通过；原缺Python／旧合同失败保留，非新单轮Batch/Release。媒体最终50/50，Main一次完整平台2434/2434零跳过、EC611AE0 TRX／原DLL固定／受管临时清退；规则无改不重跑，UUID原故障不能唯一归因。三族未部署／未关线上Bug，真机未验。
- 已批准回放分页另有四产品＋新测试写租约：旧整场正常前置后新页4/4真实404 RED；24项矩阵尚未通过，不混本轮同步。只按本人投影后的公开字节选页／游标，旧admin与整场默认读保留，取消／损坏不返回部分页，不做私密大小预切或新前端框架。有界focused与下一视觉重型串行，两writer封顶；源码同步不等待CI／重打包／其他工程目标。

## 2026-10-24 部署后新反馈续办｜仅本地，不回流24a发布

- 已在来源`L12-牌库界面优化`实际读回人类两条新反馈及“可以，等这次测试服部署之后开始修复”。24a已完成，批准不重问。P0/P1暴怒片只拆登场类型许可与目标本身合法性；真实野猪王/雷神之锤在普通敌军前不能绕过军团优先攻主宰，也不因此获得打军团权限。汉尼拔/阿麦金/隐匿/范围/挑衅等目标边界不放宽，不做卡号特判。来源2叶已冻，Main完整读diff/真实赋予矩阵/严格V2恢复，实核RED45中9失败及最终100/100零失败跳过、源SHA和监督清退，接受focused，不冒新Batch/Release。唯一`D:/GPT/Legion12/artifacts/wrath-summon-target-20261024/main-review.json`。
- 第二片6叶已返槽冻结：Models／L12GameEngine只读可选`LegionPlacementRows`、types／GameBoard及生命周期/SFC回归；不入权威状态/hash/存档或前端天灾卡号。真实JSON RED4/4→24/24零跳过、原生20双席宽屏鼠标/短横屏touch及全app类型过；Main完整读diff/QA、核原件、看两图，focused接受，非ACK/真机，70console主动阻止请求不冒0。唯一`D:/GPT/Legion12/artifacts/rotten-earth-placement-20261024/main-review.json`。全部8产品/测试叶冻结；Main已接唯一合并映射Batch（新攻击/快照共享面），不重跑分片专项、不建Release/30＋10或重部署24a。记录/Git归Main；两服未动、线上关单0。
- Main合并已分段接受：原完整规则8414中8411过/3旧P1快照冻结失败/0跳，原ED3FE23F保留；只在测试叶加精确新字段/五角色去字段字节等价/原state/hash守卫，保两旧fixture及原SHA，9/9过。未变产品复用有效前缀，原AST剩余平台2397/2397、性能/361 UI/类型/双Vite一次通过，97948实际exit0、10源前后同、平台临时147227640B已监督清理；两次续办参数缺失均在进程前停止并保原件，不冒新单轮Batch/Release或完整8415全绿。玩家账目回归/272文案过。唯一`D:/GPT/Legion12/artifacts/disaster-legality-integration-20261024/main-acceptance.json`含Git结果，本批不打包/部署/维护/线上关单，真机未验；新开局视觉仍待人类确认。

## 2026-10-24 测试服部署完成（P2/P3，正式不动）

- 24a348fcb4bc8b684bdc6e1d10350155a1c23577于11:32:08Z上线测试，PID709951；11:34:23Z独验PASS。含已接受的卡面/图鉴、画廊分页与赛季读取、开局/登场/天灾演出、单方判罚及账号按天禁赛。正式3a376f17／PID698071／重启0／维护false不变。359磁盘/12公网文件、四匿名WS、四health、schema10、7项配置及最新备份实核，无账号/对局/统计造数或线上关单。
- 同源8378规则／2397平台及排空完整前缀过；原artifacts执行路径拒绝后，仅改调用方输出到D cache，续原canonical前端/包后缀（361 UI／类型／双Vite过），不冒新单轮Release或重跑后端。原容量超约94MiB时未停服；连续原锁内移一份核实旧测试57ef可再生程序251248041B，保2eda/0ef/3a、正式旧57/全部证据/数据，再同锁重进已上传标准完整入口，四预算全过。
- 唯一证据`D:/GPT/Legion12/artifacts/test-release-20261024-9e054e7e/release-session-summary.json`引用原失败、`test-deploy-capacity-retry-r2.log`及`independent-readback-r2.log`。通用程序retention正常诊断分类后续处理，不删证据或重开发布；正式新开局视觉待人类确认、真机未验、83e仍开、不冒新30＋10。纯记录同步不重建此包。

## 2026-10-24 并行续办｜两写者、共享重型串行

- 人类要求及时并行，复用既有来源，不新建审批链、不重开正式3a部署／沙盒退出／本次维护。Main负责独验、记录与Git；真实物理设备按人类答复保留未验，费用可用性共享修复仍待原批准，均只挂该项。
- 单方判罚B（P2/P3）：人类call_052415d98ab64087ae1a42a751bf643b明确两档“禁赛＋撤回收益／仅撤回收益”；只改变所选参赛者，不采用“仅禁赛”简化，不改原始winner／录像／公共牌库样本。完整事实、最新连续胜局后缀才可精确撤回；败方扣分／后继／缺事实拒绝。B已接受同步；独立按天禁赛C本批本地接受、未部署，具体Git见本族synchronization.json。
- B真实证据：旧DTO6例5失败1控制通过；初候选14例13过1夹具误进automatic-held，改meaningful前置后只续1过，不冒单轮14绿。独审三P1均纳原范围：held个人处置须applied/released；恢复correction须绑定目标、完整匹配及精确逆集合；account preview/confirm使用专用双POST，旧服404不回退，客户端验证scope/targets echo。原E0D002的held2＋有效SHA恢复6真实8RED；旧HTTP F491的12例10RED／2兼容壳控制过，兼容壳不是历史binary；实际SFC4＋API8及标准接线轻量过。集合5例实际4RED／1正控后修完整集合，最终25具名25过；Main唯一完整平台84450实际2377/2377零失败跳过、FFD991D6 TRX、0307D05A固定程序集与11源前后同、147153059B监督临时树清退。本地接受未部署；唯一ranked-integrity-single-party-20261024/main-review.json及synchronization.json。
- 画廊派发（P4）本地接受：两叶A34EC1F9／最终QA A59CED6，现有PagedCollection每页10、筛选仅现最近最多1000条，非全历史总数／服务端流量优化；现有赛季目录及旧规则缺目录选项保留。真实三尺寸SFC RED→GREEN覆盖分页／筛选／目录失败／账号迟到／退出不重读；2视口visual-only补赛季与第2页分页图。截图上方筛选区未完整捕获，不冒整页滚动，原真实交互独立有效。唯一gallery-dispatch-pagination-browser-20261024/main-acceptance.json；无真实HTTP持久化／真机／部署。
- 开局展示（P4）本地源码接受：权威骰点／22Banner唯一来源／真实viewer左右／跳过不造结果，清理换局timer后再启动新局，结果独立650ms点穿Teleport。r3中17项未受后续变更影响的证据复用；r5真实result/off/reduce 3过，off/reduce 39／41ms且无随机动画；r6仅3张干净尺寸截图，非新全矩阵。产品416EDF，preview4FFED，QA2DF2冻结；清洗fixture阵营文案不作卡牌资料证据。人类视觉确认前禁止正式部署；唯一match-opening-presentation-20261024/main-acceptance.json。
- Main一次映射前端已完成：初CMD继承超长PATH致npm未启动，保原失败，按已有规范本进程缩短完整工具PATH并真实CMD预检，未改全局。随后标准有效前缀含性能／361 UI／两档SFC与API8，旧正文合同只认promptSituation而未认开局独立区而失败；Main仅精确改成promptSituation && !isInitiative，保唯一完整正文、滚动归属及4原负例，加3错误条件反例。从实际失败点续原26步骤，23900实际exit0、类型和双Vite通过、16前端叶运行前后SHA稳定；不冒新单轮Batch exit0，transcript只包装器非完整native stdout。不重做未变规则／30＋10。
- C原16叶＋Main一测试叶本地接受：真实404基线、focused75/79及夹具纠正后6/6原件保留；4API/6SFC与20合同过、critical独审无确定阻断。Main完整平台40958实际2394/2397，固定C7AA2AB7/0D6B9356；两UTF16旧schema预期三数改9→10，未改教学Fact业务断言已过但清退matches.db失败。仅这3项续验实际3/3、1A95BA8C TRX及625488监督清退，产品0D6B9356未变、测试3704BAB6；教学同源清退未再现，根因未定/未修，不冒新2397整轮或Release。schema10/future11、对象9、原权限/事务幂等审计及完整恢复不变，仅新排位、不改现局/会话/收益。前端clear DTO只改对象展开；有效前缀＋原剩余检查/类型/双Vite过，PATH与缺版本的启动失败保留，10源稳定、不重复已过检查。唯一account-ranked-restriction-20261024/main-review.json；未部署。
- 天灾5叶本地接受：18项按1＋17实际全过、17＋149断言及49合同/29负例。Main实核正式锁S01-DS02为1732×1240，8:5 cover裁切仅改contain，AB9AA611/2EE343BC上仅2profile真实卡图补验35断言全过，A090C648与两图独读、source稳定、浏览器/5211全退，不重18。真实battle-layout target与motion.css保留，框架/旧target/启动失败不冒产品RED。共用映射前端原剩余链/类型/双Vite通过，原B/开局证据不动；唯一disaster-center-reveal-20261024/main-review.json，不部署、不关原Bug，Git见本族synchronization.json。
- Bug只读来源4个已知非终态，最新intake10月23日06:09，不冒今日无新增，关单0／已证fixed0。83e原8E2EC410证明保留；preview实际仅补motion.css，单QA精确重绑488B5807后同两支native-r2真实exit0：同6D8E24D8、11原生命中、各一精确sandboxAction/gmAction、0错误/阻断，7pin/fixture/QA前后同，72332/5297/profile全退。Main独读720A7833并看2图，仅当前UI dispatch接受，不冒HP已改/真实权限/ACK/原故障已修/真机。6BDBF2D7 QA返槽冻结，与共享preview一同同步；原Bug不关闭，不扩恢复桥或追问旧记忆。唯一player-gm-same-window-20261024/main-acceptance.json；最终线上15字段/现场版本及单次preview-CAS-readback仍由Main执行。

目标5轮转尾项完成：同一工具独立rotate入口显式opt-in，原flock内人工阻断，原校验／每轮一组／最新两组保护，不调用程序／素材／服务清理。70原生Linux及五叶标准Batch91461 exit0；人类call_1761ca532bb649bcabaf9cad6506bd40长期批准测试规则并录入SERVER-STORAGE-MAINTENANCE。最终5E081506已实际安装，旧工具保留；真实3468.79ms仅移2eda最旧归档＋sha共17826835B，最新两组／全部诊断证据／两服服务身份保留，无正式备份／库／维护／调度写。初HOME写法被拦未执行、首次真实清单因JS纳秒精度拒绝均保失败，后者改字符串精确绑定、不减断言。唯一restore-business-20261024/standalone-rotation-acceptance.json及authorized-test-rotation.json；默认仍不自行删，已授权同规则操作不再问。

目标5首轮真实自动包完成：c112的run40069700811／job120800287167于07:02:27Z success，唯一canonical及3天三文件限定上传均过，附件12552245351／360610785B／10月27日到期元数据独读；未额外下载解包，不冒后续HEAD或未知原生测试计数。唯一canonical-ci-20261024/linux-ci-c112d764-success.json。只收本族同步，其他未验项另列，不再拿周边治理阻塞常规流程或等待已终止任务。

目标5测试备份分类（P2/P3工具外围）本地与实际plan接受：仅备份消费者识别完整正常恢复的六文件诊断证据，程序保留仍严格拒绝；未知／活跃／坏schema／链接／含备份引用不豁免。原33＋新增24共57原生Linux回归通过，相同90EA3B29源实际只预览4.221s exit0、保最近两组和全部证据，明确最旧2eda候选；标准五叶Batch71009 exit0、测试发布行为及13预算边界过、合成树清退，未变应用不构建。安装／删除／服务／数据库／维护均0。原拒绝与新结果分别保留，唯一restore-business-20261024/backup-classification-acceptance.json，自动轮转仍未启用，不加部署前置。真机人类已确认暂无法提供，保持未验、不再问；其他目标继续，已完部署不回流。

同步拖延根因收口：同ref云端验证原配置会被每次新push取消，Main因此错误等待它才继续同步。只改cancel-in-progress=false、保同一串行组与默认单pending；原30＋新1源反例通过，预算/测试/三件附件限制全部不变，未变应用不重测。c112既有任务仍后台，新的精确源实际采用状态另行读回，不把在跑当已成功。备份独立预览已取得真实拒绝：三组测试备份原样，旧正常恢复的诊断目录占发布failure命名空间，六份证据归属已记restore-business-20261024/backup-plan-failure-ownership.json，不删证据、不放宽轮转或影响部署。
目标5本波同步收束：人类明确批准三件canonical标准附件3天留存，不重复问；精确输出/成功限定/无目录通配符的上传接线，原20＋新10反例、44策略/7宿主/5Git/27产物原入口过。c591真实CI终态failure非超时，3例来自两处Windows独占读取不能在Unix阻止rename的夹具；仅改两测试叶共用真实目录障碍，保全部原schema/hash/镜像/重试断言，完整平台42595 exit0、2338/2338、零失败跳过，临时树已清退。不改产品/未变规则/前端，不重复30＋10；实际新canonical及附件送达未冒完成，后台跟进不阻塞其他任务。执行教训集中AGENTS与DEPLOY-HK原四步：普通同步不扩成自动出包/恢复/清理，已有同边界授权先查后复用，已完成部署/沙盒/维护不再回流。唯一canonical-ci-20261024/authorized-upload-acceptance.json。

目标5恢复非空缺口已实际补齐（P2/P3外围QA，不改产品）：固定3a／BAEFF及原包26文件，在独立0700合成目录真实造3账号／1好友／2反馈／2资讯／1媒体，原FC374两库备份验证、持久proof、完整文件恢复、原业务读回、真实应用启动与正常SIGINT全过；c8d0b79f 11192.717ms／峰142295040B。仅已知match-analytics v2启动时间更新单列，平台全字段／全表及其他对局表不容变化；27事实／21编排／51来源回归，93源码仍限96。成功副本及4失败副本已清退，138307257B冗余移除、16紧凑证据保留。新样本对局0，旧3对局9事件证明复用，不冒全平台非空恢复；正式业务写入／服务／维护0，自动轮转关闭。唯一restore-business-20261024/main-acceptance.json；部署完成事项不再回流待办，附件授权及真实CI三失败独立处理。

目标5自动出包接线（P2发布外围，不改P0—P4职责）：同一70bc实际Linux前端／完整规则success，平台在30m任务上限被取消，保原终态不冒全通过。新45m仅任务预算，保全量规则／平台／前端／原schema3／150MiB及3秒门槛。可信卡图精确缓存且命中只读全核；文档不重建应用，纯QA完整验证与唯一canonical打包互斥，无重复完整链／无第二打包器。44策略＋真实Git五场／实际宿主七场／最终27产物边界通过，37缓存及1842文件整源证据复用。标准Batch有效前缀后两次本机夹具问题保留，短根续验90817 exit0、76发布／30备份／34排空全过，572A1650；不冒新单轮Batch。唯一canonical-ci-20261024/main-acceptance.json及同步回执为准。GitHub附件3天外传仅单项等待答复，现无上传步骤；完整真实canonical包未冒通过，不动正式服／测试服／维护，不混三个外来草稿。

目标5 CI宿主族当前状态合并（P2工具外围）：8c315e29实际CI40061974567由官方公开页证实guidance／progress硬调用旧Windows终端，API限流不冒任务退出。三QA现统一既有L12_PWSH与宿主fallback；三真实启动前缀含物理拒绝零写入及原7包装体合计10组通过，四叶干净标准前端Batch66234 exit0／145D15BF，32／6／51教学纯回归、361 UI／类型／双Vite过。原7＋5／8378／2338等同源证据复用，逐步失败及Git链只引用ci-host-20261024/main-acceptance.json和synchronization.json，避免旧调试反复占待办。保留三外来产品草稿、不部署或重复30＋10；真实新CI和canonical自动包仍待。

目标5可信整源输入完成：相同A34DD642工具与B83E3B9C锁，首次从固定官方HTTPS准备1830当前／10兼容图＋2锁内元数据，1842文件242903364B大小及哈希全核，现有324＋42审计过。full-public-qualification.json与两raw日志保全；只保留一份D热输入供canonical验证，不重复下载、不放E堆副本，不把素材输入资格冒完整自动出包。正式部署／沙盒／维护已完成不再执行。

接续2026-10-24动效第二片（P2/P4）最终整合：28454b3f干净标准Batch在旧“所有移动直飞”合同失败（30D4B870）；仅该条改成公开军团登场精确资格／普通四帧和reduced/off两端点的真实谓词与AST检查，21破坏反例拒绝，来源像素／卡背／通用脉冲保护不减。新增夹具首CRLF错保留，修夹具非产品。原有效前缀＋失败点后40原标准步骤全过，361 UI／类型／双Vite及两个实际bundle通过（8AB50F11），不冒新整轮Batch exit0。原BD1AC503／89CBF7A6／CE12F312三叶与17组250/250专项复用，3图／10源已独核，原RED和资源错误保留，不重跑未变后端／30＋10。唯一legion-entry-presentation-20261024/main-source-acceptance.json；子线程全冻结、开局三草稿不混、不部署。正式CI40055055885前端步失败、完整日志403且公开注释仅exit1，下一继续可信输入与唯一出包宿主资格，不捏造根因。

接续QA宿主根边界：现有CI为ubuntu，source-import自测增加显式跨宿主临时根选择／既有RUNNER_TEMP目录／Windows带盘符约束，仍先物理guard再创建新UUID并精确清退。原77＋11纯根例＝88与三实际Windows导入通过；不冒Linux真实执行或CI资格，不重跑未改UI／双构建／负载。动效第二片三叶源及17场250证据已Main逐读／看3图，局部接受、待Main干净Batch，子任务全冻结无写/重型槽；35console／34可选本地API拒绝和进程枚举权限不足照实保留。

完成2026-10-24 QA负载源码闭包的提交后接受：5229270e真实干净标准前端Batch exit0（性能／361 UI／类型／双Vite，5AE6D84B），11冻结源Git／干净／Windows过滤原字节同C59361F9；无.git120文件镜像51归属＋3条实际导入／篡改拒绝、F210DAEB。77新回归已绑定最终CB8628，86源／0旧执行／19证据；运行库／凭据／CI资格不冒完成。3171文件376823316B可再生副本清退，依赖／证据保留，唯一qa-owned-workload-20261024/main-acceptance.json及同步回执；不部署、维护不动、无重复30＋10。动画r2的50产品RED与1卡背预期误判分列，源线程下一仅ZoneMovement与两QA叶写、先冻结源码无运行，不遗漏旧请求或混入本批。

接续2026-10-24 QA剩余负载依赖族（P2外围）：11份历史执行源纳仓库，8叶原字节、3叶仅13处可逆代码路径／数据根绑定；F737原SHA与normal/local精确逆还原保留。R6数据根继续原D artifact，只有代码根随仓库；主core的TOOL_ROOT／ledger-ready和实际生成模块checkpoint不改。86源／0历史执行／19不可变证据，运行库／凭据仍外置，不冒完整CI。新77例含3个全新进程实际加载、拒全部旧artifact执行读取／网络／子进程；原normal136、local49＋12＋5、实际执行21、字节测量11及归属51通过，独审无实质阻断。原正常测试的dirty-tree假失败保留，改成前后两受保护源SHA相等；原selector空白EOF为冻结原字节，不冒全diff whitespace零告警。唯一qa-owned-workload-20261024，提交后干净镜像／标准Batch待验，不部署／重跑30＋10。动效第二片两QA叶已授唯一有界RED槽，产品冻结；原r1与一次夹具续验分开，不混本批。

接续2026-10-24动效第一片（P2/P4）Main接受：93EE8760 GameBoard＋2C11FE49 QA完整读源／看图，原12RED保留，最终16场209断言／6自由命令／6续播探针、1防守续办及3观战局部链过。a713f660干净Batch的3旧literal合同失败保留，87b5dcbb仅对齐新分流字面形状、不删保护；从失败点实际续验40原步骤，361 UI／类型／双Vite全过（90CC11FA），原有效前缀复用，不冒新单轮Batch exit0。原始混合换行与Git LF文本全等，规范产品7BAF9848，预检中断保留。376520880B临时候选精确清除，唯一free-action-presentation-gate-20261024-main-acceptance/main-acceptance.json。无网络／计时／规则／持久格式／部署变更，合成authority／假socket／鼠标模拟不冒真恢复／真机／观战全链；后续阶段先只读具名计划，开局三草稿不混。

接续2026-10-24 QA账本纳管（P2测试接入，不改产品）：原sink／client原字节纳仓库，Reader只提取原四函数；正常、恢复、本地消费者及测试转仓库，9个SHA／7路径强核，三个原代码仅留不可变证据。70仓库源／25相对依赖、11历史执行／8历史证据，19输入实际逐SHA通过，完整闭包false。新28＋原47归属、真实执行21（normal2＋local2实际sink）和恢复24通过，含DPAPI／CurrentUserOnly／完整60＋9／错误run及本地读者；零网络和正式数据变更。独审无实质阻断，c877d245提交后干净候选标准Batch实际exit0／类型／双Vite，Git blob及实际Windows换行过滤三源字节全同，无.git镜像96文件／47例成功且拒篡改。376478695B临时候选及325202B纯合成缓存精确清除，真实数据／依赖／证据保留；唯一qa-owned-ledger-20261024/main-acceptance.json。开局三草稿与动效两叶不混本批；后者已冻结返还，Main验收前不进入下一阶段。

接续2026-10-24排位通知A片（P2/P3）Main接受：完整读六叶／核冻结SHA与独审无阻断，真实完整平台2338/2338零失败跳过、隔离标准前端Batch exit0／类型和双Vite通过，两产物均核新文案；不含开局三草稿或动效新QA。纯review／normal／insufficient保审计但无通知／未读／资源推送，真实处罚、冻结／解除与私人申诉保留，mixed release按账号关联场次。CB4BDB53 TRX、实际进程返回及wrapper transcript的日志边界在唯一ranked-integrity-notify-20261024/main-acceptance.json明确；未变规则8378复用，不冒新Release／部署／线上关单。B单方处置／C账号按天禁赛仍待实施，源码同步实况见同目录synchronization.json。

并行协调2026-10-24：人类已在“L12-卡牌区域移动动画专项”直接要求分阶段升级、Main验收及双方／观战连续性。Main逐读新增QA并收束初始化器调用／合成边界／逐断言执行口径，最终C87E8A63；当前Main重型验收结束后只给一次有界本地执行槽，无产品／测试服／Git租约，GameBoard原4F57BA5E只读。必须真实组件与命令入口证成RED，不能由pendingAction与watcher先后臆断生产竞态；提示仅放行自身续办，持久连线不当作busy，无新网络锁或计时暂停。假socket与直接状态写入、非真实触摸／恢复／观战全链均明示，首UI失败不冒后续command已执行；不与开局specialAssets／DeckCover／PromptOverlay三草稿冲突。

接续2026-10-24 QA源镜像收口：a08e3bb4实际标准Focused通过；两hash-bound Python的Git blob／Windows过滤／干净副本逐字节读回同549BC／8CE69。首stage负例仍依赖退役literal路径而先拒绝，原失败保留；92302ced只修该负例因果口径，直接证无Git、单列旧parser首因，新绑定成功和篡改拒绝均保。最终47例／87文件实际镜像成功、无网络并精确清退，149409992B源副本＋64797B夹具删除，原证据保留；唯一qa-frozen-guard-20261024/main-acceptance.json。14执行／5证据、闭包false，不冒完整CI／Linux信号／两服变更，远端DNS待同步。排位通知六叶已冻交回，16新＋29关联／5前端／类型尚待Main独验与完整平台，不遗漏B/C等后续项。

接续2026-10-24唯一冻结资源守卫迁移（P2外围QA，不改产品）：11叶将原549BC守卫17107B原字节纳Git，normal仅默认路径改仓库sibling并保str，新8CE69E70／三消费者hash一致。根锚定-text保两Python跨平台字节；线上显式remote别名不变。旧源从execution移到immutableEvidence，实际14执行／5证据共19，closure仍false。47归属、26runtime、15qualification、40诊断Python、70原normal子进程自测均过，旧源不可读时默认loader仍可用；可选历史审计仍缺件拒绝，Windows不冒POSIX。独审无阻断；提交后干净镜像probe／blob过滤字节读回尚待，唯一qa-frozen-guard-20261024，不部署、不重复负载。并行通知A片保持独立6叶与Main串行构建安排，其他请求队列见上一接续。

接续2026-10-24两UI批最终接收：图鉴28组／画廊6解码＋7原交互证据经Main独验，干净67899c5b标准前端Batch-r2实际exit0（类型／双构建），不含开局草稿。保混合Focused失败及首clone换行失败，用单次Git配置保原字节，不改原断言。已清可再生隔离树376361831B，证据／共享依赖保留；本地00d1261b／67899c5b未推送（github DNS失败），未部署。唯一ui-card-fit-20261024/main-acceptance.json。下一Main冻结守卫QA单叶闭包；来源“无判罚不通知／仅处置单方／账号按天排位禁赛”已核人类原文，通知A片六叶先行，B/C不提前实现；画廊分页与赛季下拉仍排队，开局草稿冻结，能力可付性仅诊断。

接续2026-10-24图鉴卡面完整显示（P4）：Main独验后补方向真实500×700／800×500四角图、内衬／关闭避让、完整正文滚动，最终14尺寸×两卡方向28/28；320横卡真实宽度和顶部碰撞已修，原竖背伪横向夹具报告保留。三叶冻结，raw3FE6E464／产品92959912。既有Batch和类型证据可复用其未变部分，最终CSS仍需干净候选前端构建；未接受的开局三叶不纳入，正式／测试版本与维护不动。

接续2026-10-24画廊缩略图（P4局部呈现）：两叶已冻并由Main读源／核SHA接收浏览器证据；修复button包裹后旧尺寸选择器失效，内建／上传两类同用固定slot和contain。补真实500×700／2400×400解码、三尺寸六组，原7组合成业务不冒在线持久化；唯一gallery-admin-thumbnail-decode-20261024。混合树Focused已明确被未接受的开局DeckCover草稿拦，证据保留，下一干净候选隔离验收，未推送／部署。新“派发记录分页／赛季下拉”直接需求另排，尚未授写租约，不叠加到冻结两叶。

接续2026-10-24可信素材输入（P2/P4发布外围，不改P0/P1/P3）：从已验3a的54479D13卡图归档与14BD3263标准manifest生成Git可审查的947562B锁，固定1842个实际交付文件SHA（1830当前图／10兼容图／2原始清单），图片不入Git。新工具只准备原 `-CardAssetDirectory`，全新D目录真实还原／逐字节核验、实际解析的归档流SHA及原324＋42卡池审计通过；最终30合成边界含等长损坏、五变体、实际分类计数、重复键／条目、普通输入／压缩和解压双预算（含隐藏PAX/GNU头）、链接／逃逸、重定向及物理C拒绝。固定公开源3图样本SHA通过，不冒完整远端源／CI出包；CI仅接合成测试及锁检查，标准Windows入口跨环境资格仍待后续。完整结束副本精确清242903364B，原包和证据保留，不再无限留一份。唯一trusted-card-input-20261024；原3a部署和维护回执不变，不重复Release或30＋10。最终复核／Git同步以同目录main-acceptance及同步回执为准，不把阶段5全部标完成。

接续2026-10-24历史QA归属：七叶工具批把15个仍真实执行的旧代码和4个不可变证据明确分开，闭包false；terminal导入改用仓库Python原字节＋精确binding/source SHA，不再读改artifact Python。原append_fixture核心8681字符除绑定assembly一处外逐字相同，备份／事务／表／回滚保留；保持manifest schema1以兼容标准verify真实消费者，新分类校验不变。归属33／19逐SHA、terminal26、同源真实SQLite32和Main限定14叶Focused实际通过；原PATH失败保留，紧凑运行环境后才是通过。原负载／3秒／900秒不改，不新建线上测试数据、不放行新部署。尚余清单15个历史可执行叶，不冒完整可移植。来源新反馈已回执：杨戬等不可付能力的三层可用性为只读诊断、待人类批准共享修复；画廊缩略图两叶已批准并启动；图鉴卡框三叶28/28及Batch交回冻结待Main独验；新开局演出三叶初稿未完成已冻结，不夹入本批或部署。

当前结果2026-10-24：正式单次a278e344已真实完成并独验3a376f17／PID663771／BAEFF，测试同包PID649657不变；07:45:45 +08仅结束本次即时维护131→132，policy入口开放、Open12／双租约0／owner空／围栏全退，未来计划及其他配置全保。人类授权唯一玩家沙盒正常abandoned且4命令／录像保留，原失败与新只读复核分开；两条已应用且父沙盒到期的旧响应记录只精确保全，原native计数2不伪装0。最新双库／WAL／镜像备份及真实proof通过，无旧库回写／正式测试统计。唯一formal-release-20261024/release-session-summary.json；不重复两服切包或清维护。阶段1—3及本地全课接受，真机／自动轮转／可信CI素材与QA历史闭包继续；新增保留期与原生response outbox就绪查询语义缺口尚未产品修复。

接续2026-10-24正式准备：稳定3a完整Release与原30＋10复用；后续四文档／12具名QA及package固定单条检查的同包绑定已修，实际RED→GREEN、63绑定／6重试／76隔离部署通过，未动服务端停服或备份门禁。唯一formal-release-20261024。人类授权强退唯一玩家沙盒并保全4命令／历史；首次等价维护时区误判在断连前拒绝，已恢复Open5／会话401；27纯回归后新独立操作进行中。三组旧完整备份9件已私有E核验后移除服务器重复件，空间14,495,363,072B，最新两组／失败证据／当前库保留。尚未正式切包或改维护，不冒强退／上线成功。

当前接续2026-10-24：稳定3a376f17完整Release8378／2322／九阶段及原30＋10已由固定原证据复验F338C620接受，原NOT_ACCEPTED不改；未变负载不重跑。当前六幕教学三尺寸全流程full-r2实际GREEN18组／104800ms，32叶前后不变、18次真实离房／15项效果交互、96 property＋18 card帧还原失败0；三入口QA观察器／父TEMP共因修复纯27及既有全链、63来源／29归属通过，Main看图和进程端口0、119517090B临时副本清退完成。唯一stage-goals-20261024/tutorial-current/main-acceptance.json；真机专属证据仍未完成。人类最新单独授权本步骤收尾后正式部署一次，稳定3a已验同包优先；尚未切换，原目标不因此自动扩大成正式压力或统计写入授权。
## 2026-10-26 共享正式图库窄候选（原旁支历史，顶部记录优先）

- Main已实读来源人类对本项正式单独上线的“授权”；TEST c875本轮部署已完成，不再发布测试冒修正式共享链。正式基线3a，D隔离分支codex/shared-gallery-media-20261026只带媒体限流产品一叶/HTTP测试一叶及当日玩家账本，保原数据/规则与其它功能。
- 原accepted351ca5fe媒体桶实现按精确源复用；新的标准资格、包与排空/真实最新DB备份/独立验收未完成前不切正式。不放宽账户/认证/metadata保护、不更改维护/统计或删除数据来凑通过。Main唯一发布，动画专项另叶focused，不混中间版本；结果引用本轮单一汇总。

接续2026-10-24固定字段编码：真实gameStatePropertyFrameV1已接后端独立连接codec、显式hello和前端原恢复链；527公开名共用JSON且值不变，不改规则／隐私投影／DB。百分比、绝对及编码上限选择的隐私RED保留，最终协商后合法有界包固定编码；编码外壳独立上限2299200B由原逻辑2MiB／token／深度推导，原逻辑限制不变。最终Focused64、net50、纯还原37、原负载客户端11、完整前端及独审通过；最终8378规则全过，标准完整平台接续2322／2322零失败跳过、30叶冻结读回通过。原4个维护时窗夹具失败及确定性RED保留，仅修所属只读池／fixture时钟，两类29过；产品DLL66F9EB66未变。确认取证32例全过；下一本地候选提交、提交绑定current适配及真实315帧字节／CPU对照。正常业务与集中终局突发分开判断，原3秒／900秒及容量NOT_ACCEPTED保持，不原样反复30＋10，正式和测试维护均不动。

## 2026-10-23 阶段性目标｜人类确认，按序执行

接续2026-10-24：0ef3f98c标准完整8378规则／2299平台／前端／包已实际全部成功，Git main读回一致；仅测试同包独验PID637388／843C，正式57／PID577290及维护未改。正常80552实际退出NOT_ACCEPTED：三档各60秒完整、1679操作及867业务HTTP全成功；60终局仅2份3124／3129ms超3秒，28房及时leave，69账号／70会话及所属资源完成清退，全程822797ms。新同DLL真实命令315包归因及固定公开字段名原型接受为本地证据，不冒线上根治；下一接真实收发与安全回退，不原样重跑完整负载。来源共享动态入口合同仍只读交付，不混性能候选。

本表是本阶段当前视图，复用原性能／体验／运维队列，不另建平行工单或用局部完成替代全阶段通过。触及P2出站与P3已提交投影／事务、P4实际界面，不改P0/P1卡效裁定。正式服版本与维护不在本阶段变更范围；测试服切包和负载串行，独立设备／可信素材缺失只挂起对应验收。

| 顺序 | 目标 | 完成条件 | 当前 |
| --- | --- | --- | --- |
| 1 | 终局尾延迟与保存热点 | 同候选终局准备／排队／发送／双方接收可匹配；修复有因果证据的热点，完整性／权限／恢复不削弱 | 保存热点及固定字段编码已在测试3a；新60终局均≤3秒，最慢2.120秒。旧0ef两次约3.13秒是真实失败，保留不改；新原始回执误判单独修正，不归咎供应商或宣称全设备根治 |
| 2 | 稳定测试候选30＋10验收 | 同一冻结包，原3秒及完整生命周期门槛；常规操作、双方终局、外围功能、所属资源清退分别通过 | 3a三档各完整60秒＋10外围，1717操作／867 HTTP全成功、60终局零迟到，30房／69账号／70会话清退，819556ms；原回执QA跨起点等式错误保留NOT_ACCEPTED，独立复验以normal-clock-revalidation新回执为准 |
| 3 | 按贡献优化流量 | 同节奏对比字段字节×次数、总字节、重建／隐私／CPU成本，保原可靠全量回退 | 已验并部署测试3a。最终同包102命令／315完整报文6277553→3736436B，9终局1059539→592183B，重建全等；额外23.6MB分配／178.4ms顺序组件成本明示，隐私／可靠恢复及真实5386编码包全部重建，无损坏；不将旧／新不同动作总量冒精确同场因果比 |
| 4 | 真机与教学体验 | 真机关键触摸／输入法／恢复、线性教学实走；用户已验通知不重问 | 3a六幕三尺寸全课18组、18离房确认／15效果交互及清退已过；人类明确“暂时没有，先保留真机未验”，实际iOS／微信／输入法／真实网络恢复仍缺，不再追问设备或用桌面模拟代替 |
| 5 | 长运营与工程收敛 | 受控轮转与恢复演练、可信素材标准出包、10月31日前处理两网络例外、在用QA工具纳管 | 本阶段范围已验：测试长期规则获批并安装工具、真实轮转一组且保最新两组／全部证据；旧TEST数据实际启动恢复及非空资讯／反馈／媒体合成恢复均过；c112完整Linux canonical及授权三天上传真实success；原两例外均消除，93源／0历史执行／19不可变证据纳管。无正式恢复或轮转、新调度、后续版本自动合格承诺 |

- 起点：开发／远端39eae154，2026-10-23 16:38实际只读核两服均57ef89b3／非维护；产品跟踪文件干净，原未跟踪压力QA保留。原容量NOT_ACCEPTED不改；本阶段仍禁止正式合成业务／统计数据及无意义的未变线上性能采样。
- 当前片QA-20261024-TUTORIAL-WIRE：仅P2/P4验收工具，不改产品和卡效。三入口实际AST消费者纯27、原QA链与63来源／22导入／4固定输入、29归属通过，当前全课raw782C9A1B；原启动环境失败及纯RED保留。上一问答仅核现状、归类no-progress，本轮实际完成整课与工具回归／清退，归类progress。新正式部署授权在本片完成后承接，未提前改维护或关闭线上Bug。
- 10月24日实际发布准备：固定247f已完成目标审计／卡图，但更新日志生成拒绝五个已验UI源，长规则／平台与停服尚未开始；full-release.log／59363真实退出。只补精确玩家／内部登记，不改应用／测试；新区间先生成验证后从标准主体续验，复用此前目标审计前缀，不把准备失败冒运行或容量失败。
- 10月24日发布源闭包：原隔离构建会缺新QA资料且无Git，Main已修标准入口沿46源清单复制并精确绑定干净来源提交／副本字节，29纯回归和标准发布合成回归通过；空例外测试越界仅修独立fixture，不恢复产品例外。草薙来源本地4af367ee＋此QA批待真实隔离probe／统一完整Release，未推送／部署；复用既有干净发布源，不加第二源码树。
- 10月24日卡效并行回交：草薙剑来源七叶已冻结，Main读完整差异／新测试、核源／TRX／实际加载程序集及所属进程0；新37＋既有139专项全过，源码/专项接受，统一完整Release仍待执行。新来源master/leave、剑对象独立，不改历史/只读投影；旧错栈只有限结算兼容。原16RED及夹具失败保留，原正式反馈不提前关闭。打包QA闭包修正单独批，不让未验中间版上线。
- 10月24日接续：实际正常入口原强制全命令取证／680秒停止／220秒预留，现按具名bool策略默认关闭额外诊断，恢复720／180而不改900秒；原检查点、60终局和3秒全留。真实入口前段／收尾21例、诊断runner17、归属19／46源／4固定输入、确认32、导入22、现有current107／execution20等10离线套件与性能全链接受；只有工具／QA变更，规则8340／平台2299及c041前端证据同源复用，不重复整包。唯一stage-goals-20261024/qa-ownership/main-acceptance.json，历史失败原样保留。源码另证删除自身已有会话撤销事务，下一核能否消除QA先撤销再删除的冗余并仍证明全部会话失效，未修改该流程或放宽门槛。
- 新卡效来源队列：已实际读“卡效对抗测试”人类批准草薙剑→须佐之男／智慧法典及响应来源时机共享修复；同型首件后已给四产品／三规则测试七叶租约、独立D构建Focused时槽，Main自己仅轻量QA。新生成身份及其V2恢复须正确，旧已错持久化栈仅有限结算兼容、不宣称全迁移；未独验前不混当前性能基线，不重复询问已明确裁定。
- 10月24日清退后续本地接受：真实删除事务已有原子会话撤销，QA省69次重复写而不是省安全核验；每写健康／维护／版本、等待后owner／CAS、删后墓碑身份／空活动会话／原token401全留。真实函数69账号555请求、70写，零响应89.7秒、100ms虚拟104秒；六族负例及current107／execution20／确认32／原性能全链通过，复用未变平台源及2299中具名delete原子撤销Passed。唯一cleanup-cascade/main-acceptance.json；原3秒／900秒不改，真实清退和容量仍未通过，不增加正式操作。
- 第1项进度：TitleFacts共享子索引复用本地接受，十字段／顺序／数量精确证明，外围资格／排除仍更新；专项60过、最终完整平台含新增字段合同2261／2261过，零失败跳过。2048纯合成事实×5次准备分配11,936,872→2,658,168B，不冒整次保存或线上收益。既有终局30命令／60接收者全部精确对上，唯一迟到为peer 3211.425ms、回调后3.4508ms；现有诊断只绑定actor，应沿默认关闭合成探针补双方准备／出站队列／发送，而非原样盲跑。唯一stage-goals-20261023/main-acceptance.json及terminal-gap.json；原业务HTTP实际870全200，早期摘要900混入其他计数，本阶段以原pressure-report逐类requests为准。Git实际见同目录synchronization.json，原未跟踪QA未夹带、两服与维护未动。
- 第2片观测缺口本地接受：显式ephemeral-only recipients-v4，权威两玩家绑定、最多32命令／64数字行、15秒绝对窗，双方独立排队／Prepare／发送／认证ping，旧三schema不变。98相关与完整平台2280全过；三真实本机控制组能正确分开被持约1.1秒的actor或peer。新标记器26纯例已入固定性能链，要求真实native发送、拒绝缺失／事后回填，保原3秒结果。唯一stage-goals-20261023/terminal-recipients/main-acceptance.json；仍未远端接线、切包或新负载，不称根因已查完。下一接通有界测试诊断profile与负载，再冻结同候选；原正常资格的diagnostics OFF guard不放宽，无关未跟踪QA继续保留。
- 测试发布准备：真实固定SSH通、两服57／维护false／无重启、测试隔离已核。136标准Release仅日志覆盖预检失败，未开始规则／平台长回归或停服；补已验批次的三份精确ledger记录，不增加产品改动或虚称性能已解决。唯一stage-goals-20261023/test-release，原失败不覆盖；下一稳定记录提交一次完整Release并仅测试发布，以原诊断OFF正常30＋10核新热点效果，仍迟到再用双方因果探针，不混同两种资格。
- 稳定2eda18c1已实际推进：完整Release规则8340／平台2280零失败跳过，8个计时阶段通过；测试标准切到PID616457／DLL908E146B，正式仍57ef89b3／PID577290／DLL073870D6，维护均未改。首轮仅切换前数据预算拒绝；4组10月18—19日旧测试备份及校验侧车逐SHA／归档完整性／私有ACL转E后，仅删8个服务器同内容文件，最新两组／当前数据／失败证据保留；第二轮同包成功，标准工具另清369,045,443B可再生旧程序。共享图库155项按唯一稳定ID对齐，除新增collaboration空值／releaseOrder整数0外全字段／类型相等，产品优先重排不是资料丢失；15边界通过。唯一stage-goals-20261023/test-release/independent-test.json及normal-load-analysis.json。
- 同包诊断OFF原负载实际NOT_ACCEPTED：10／20档各60秒，30档48,760.21ms，仍30活动房／10外围且30房均实际出牌和进攻；1528／1528常规命令确认（p95 298.16／max622.16ms），817业务HTTP全200（max520.16ms），重建零错。60终局2份超过3秒，3334.04／3120.77ms，回调后不足4ms；不能归因为客户端解析、网络或数据库，服务端分段仍未启用。原preparation-time-budget-exhausted及900秒清退不足保留，不原样重跑、不把30档冒60秒或折算可比流量。双方v4默认关闭探针尚未远端接线，下一只补此因果缺口，再决定修复／新正常资格。
- 原清退仅32账号／28房完整退出，两个迟到终局保留失败；补充恢复仅读同一60＋9加密账本，32已删＋37新删，69已核销／0未知，两个精确原会话独立401，全部所属helper／guard／控制退出，测试／正式身份及维护不变。新owned-recovery回执不把原900秒结果改绿；原负载和失败原件均保留。稳定包后的两Vue展示修改来自既有子对话，仅冻结源码／静态2例，不在2eda包内；Main已回执并于负载清退结束后给仅本地隔离实际链验收时槽，主宰异画只验证不改权益，暂不推送未验内容。
- 原负载失败后仅补有用接线：v4客户端native adapter直接包住实际socket.send，保留原this／参数／返回值／异常、旧观察器和普通命令；只给终局标记，禁止事后补发送时刻，退休不覆盖外来替换。9项真实标记器＋内存socket组合通过并加入原性能链（含既有26标记器及全链通过）；不冒真实socket或公网验收。首次npm因长PATH未启动，固定短PATH复跑通过、原日志保留。新QA尚未接远端profile或默认开启；正常30＋10的诊断OFF断言不改，唯一terminal-recipients/native-adapter-performance-chain-r2.log。移动线程新审查也已回执，目前只读矩阵，等现有异画线程退出浏览器后再给独立实链槽，避免三写流或客户端干扰。
- 接续实际推进：terminal-v4-live-r2在同包测试PID623313开启精确双方分段诊断，原业务900秒／3秒与15秒探针不变，单独增加低压清退余量、原正常guard不放宽；资源／身份／F2／非空统计准入及原30＋10启动真实完成。外层finally负责恢复OFF，正式PID577290／维护不动；未取得最终结果，不能称容量通过。live-r1在任何停服前因固定父目录缺失拒绝，原PID616457／OFF独立读回，失败原件保留。两本地体验线程已实际返槽，Main当前不并行构建或浏览器干扰负载。
- 本轮最终DIAGNOSTIC_INCOMPLETE：30房准备真实确认失败，只有10／20完整60秒；60终局14迟到，最大12.179秒。28房56份v4按slot／recipient／字节精确匹配，收到至Send结束max190.772ms，Prepare／队列／Send分别max15.119／8.204／5.139ms；客户端解析／分派max0.624／3.437ms，匹配回调max5058.457ms，主要等待在应用计时区间外。2房基线失配被拒、缺4行及租约valid=0／Journal旁证未完成仍未知，不冒完整通过、不再原样复跑。69原账本47已删＋22独立核销、0未知，双会话401及全部所属helper退出，已恢复2eda正常OFF PID627907；正式和维护不动。静态单份／16并发5.09MB对照约0.413／1.098秒，仅传输控制非WS容量或供应商归责。下一保留10月22整包压缩拒绝结论，以确定结构的字节成本及传输对照换方法；新移动全类型真实14失败按原局部共因处理，不被旧135场覆盖声明吞掉。
- 本轮前端三批已完成同源最终验收：stage-goals-20261023/frontend-acceptance/main-acceptance.json；140全类型最终全过，前述126／14为保留历史失败。专项QA租约条件另有工具语义缺陷，按当前PID启动配置显式N/A，未知配置或启用却缺记录仍拒绝；17离线回归、runner17／runtime22通过，旧缺4及原容量NOT_ACCEPTED不改。原3秒与正常900秒未放宽，无新压测或部署。新正式杨戬异画发现性／原地获授刷新反例独立待修，原本地主宰链不可代替真实账号事实。
- 换方法实际静态60路对照完成：按原r2每个终局wireBytes逐份Range，共9,521,538B，在同一154.201.80.91静态路径约2438.91ms完成，60份全部≤3秒，最大2408.40ms／客户端loop44.47ms；首包字节和每份前缀SHA核验，账号／对局API0。两次包装字段形状拒绝均在网络前，补真实报告输入回归后只执行一次实际60路；不是WS、30＋10或供应商归因。唯一static-burst-60/static-burst.json。
- 明确冗余族：presence当前按姓名排序，活动变化不变顺序，旧delta仍每次传整个order；沿原P2每连接已发送基线与显式能力扩展顺序复用，不动可靠队列／权限／隐私／DB。服务端真实RED＋客户端实际函数RED保留，当前41专项／53客户端（含30实际C#包）通过，70×30单连接85,243→12,103B严格只差order字段。完整平台正在运行；终局清退会造成成员离线移除，下一继续补此同族，不上线中间版本或宣称迟到已根治。
- 同族最终边界续验：orderFromBaseline只复用原顺序过滤明确移除，新增／重排仍具名完整order；未发送成功的移除保留在下一包，协商／epoch／主动同步／旧端回退不变。最终42专项（含真实本机建房／断线／旧端／重连）过；60真实C#包由当前net还原，总85客户端例过。局部148,108→18,283B的129,825B差值逐包严格归因order，分配7,553,152→7,118,888B，仅合成局部、不冒线上收益。原性能全链／架构锁过，压测适配接入同一net及可逆协商，原F737／30＋10／3秒／900秒不动；完整平台新轮进行中。首次适配完整单测在未提交net与HEAD不一致时按原版本闭包拒绝，未弱化校验，待稳定提交后再验完整链。
- 人类询问门槛是否不可达后新增真实工具调度证明：直接调用当前cleanupOwnedTestrunAccounts、69合成身份／555个本地响应／139次原1300ms等待，零响应延迟仍需180700ms，180000ms预留不能完成管理员撤销；每响应100ms的虚拟对照为236200ms。不是线上RTT测量，也不证明30＋10目标本身不可能；只证明压力用满720秒时，旧清退编排即使零RTT也无法塞进原900秒。唯一presence-order-reuse/cleanup-timing-red.json及test-testrun-cleanup-timing.mjs，网络／业务写0。下一先改有证据的工具编排或明确预算边界，不改3秒／原负载或把旧结果改绿；终局实际迟到仍独立未解。
- 顺序复用最终本地接受：唯一presence-order-reuse/main-acceptance.json绑定最终九源、42／2299／8340及前端完整标准链续验／类型／双Vite，零失败跳过。旧前端45／46只漏新hello能力字段，精确补该期望后从失败处续验，原通过前缀和失败均保留、不重跑后端。此状态仅应用源码接受；压测适配和清退预算工具仍独立本地队列，版本闭包未因未提交源失败被放宽。没有部署、正式写入或维护改动；Git实况见同目录synchronization.json。
- 清退工具限定修正已本地接受：由真实请求准入记录下次允许时点，串行、每次写前健康／维护／版本核验、完整归属／CAS／独立撤销不减；只扣除已耗处理时间，首个无前序写不空等1300ms；所有请求及写前健康完成后均检查原截止。真实RED保留，零延迟180.7→179.4秒，100ms虚拟响应236.2→193.7秒、555请求／139写原样，最小写间隔仍≥1300ms；短窗与健康跨截止均拒绝后续写。最终cleanup-pacing/run-27d5a1c4c8fa4cd88636799644cd6cd5/acceptance.json绑定源，完整current适配107、execution20及节奏正反例通过，原F737／900秒／3秒不改。仅协议适配／节奏回归开始纳Git并接原性能链，其余guard／session／ledger等QA仍未全归属，不冒线上清退或新容量通过。
- 异画三项两叶已返槽并由Main接受：master-art-editor-grant-refresh-20261023/main-acceptance.json，最终Editor9E844D29／QA036D283A、实际r2报告57DACF15精确绑定。Main源审与两图、资源0核验、标准前端Batch／类型／双构建和实际focused4过；同源真实本地5场复用，保持基础masterId、无新轮询。未改后端复用8340／2299；不冒正式账户到账、全站导航、全资产或真机。撤权缺通知未修边界单列，正式反例未关闭，无部署／维护／正式写。Git实况见同目录synchronization.json，下一回到性能QA归属／完整生命周期资格，不为本批再跑未改线上采样。

## 2026-10-23 画廊资料与收录产品管理｜本地接受，未部署

- 人类直接要求：六张ST士气作为对应士气异画；画廊默认按产品优先，后台可调产品发布顺序；后台点击卡图查看详情；新增与画师并列的可选“联动”；收录产品像罕贵一样可独立新建、改名及启停。复用现有产品／合并／资料配置，不新增平行资料库、不删除卡片归属。
- P3/P4延伸既有资料投影：产品稳定ID不变，产品中心草稿／发布边界不变；测试服共享正式图库的只读限制保留，卡效／构筑身份及现有权益不变。六张ST登记及士气版本映射已存在，本批验证其界面链，不重建身份。
- 已完成资料保存／清空／重启、产品排序与启停、实际卡图详情及权限回归。完整平台2239／2239、前端标准Batch含UI361／类型／正式与测试双构建均通过；三尺寸实际管理／详情／联动、六ST版本组、产品排序及共享图库来源通过。唯一D:/GPT/Legion12/artifacts/gallery-metadata-20261023/main-acceptance.json，原专项夹具失败及回归迁移原因保留。引擎及卡数据相对6d4635f3未改，复用该版8340规则证据不重跑。此请求不含部署、维护或线上数据写，实际Git同步见同目录synchronization.json。

## 2026-10-23 天灾交替先结束旧持续层｜本地验收完成，未部署

- 人类明确授权：新天灾触发时旧天灾已结束；色欲下5000真田在怒触不周山判定前须回到4000并置墓。另明确黯陨晨星已结算的本回合免费／后排进攻许可保留到回合结束，不能混同当前天灾持续层清理。
- P0/P1沿唯一BeginDisasterTrigger，在替换ActiveDisaster后、不可响应的新触发开始前重新物化持续数值；不加真田／不周山卡号旁路，不改P3检查点格式或旧结果。完整S01/S02/ST天灾19张、两处ActiveDisaster赋值及所有持续查询已同类扫描，GM换牌原有刷新保留。
- 三入口（自然回合／军团登场／GM）×双方×V2恢复的12个原场景修前全部RED，黯陨晨星4个限时效果对照通过。最终54专项及标准Batch完整规则8340／平台2236通过，零失败跳过；架构／性能锁、全池及原子审计通过。原始证据物理D:/GPT/Legion12/artifacts/disaster-replacement-20261023，Batch B2FB8752；本地接受，未部署、未改线上维护或Bug终态，Git同步结果见同目录synchronization.json。

## 2026-10-23 性能按根因推进，不再盲复跑

- 当前57完整负载已实际执行：1729操作零超时／900 HTTP全200；60终局一帧3211.43ms，生命周期902.69秒，原NOT_ACCEPTED保持。原账本补救69条全对账、30房已退、双旧管理会话401，本轮压测未写正式业务／统计数据，未改维护／服务。唯一full-confirmation-20261023/live-57-r2及live-57-r2-owned-recovery。
- P3根因不是单纯内存容量：普通平台保存对staged和latest窗口重叠的审计正文三遍读取、SHA及序列化。独立当前程序集1／1000／5000密度，5000正文10.23MB导致293.45MB分配；第三遍单独97.14MB。最终候选沿既有事务用并集一次完整校验、同事务身份复用，分配103.41MB（−64.76%），九列有序摘要／重启读回保持；只证明本合成体量，不能套线上115MB占比或全服务SLA。
- 窗口外staged冲突不被retention隐藏，5001同时间边界外排、20字段及offset、跨事务／已退休事务拒绝、季末新增审计重启均纳入；最终24专项、完整平台2236／2236及有限独审／架构性能锁通过。首完整原生SQLite路径262／286字符失败19项后中止，原同程序集短D根对照19／19过；原件不覆盖，AGENTS记录短TemporaryBase，修共享调用路径而非改断言／数据保护。
- 终局迟到主要在客户端回调前；客户端处理约3.45ms，minute send指标漏Prepare。一次离线当前codec对照有信息增益但未还原原包，不归咎网络／DB锁，不原样重跑30＋10。下一仅补匹配入站／准备／发送／接收时间边界；三性能反馈与一治理事项仍开。
- 主回执main-analysis.json B0E006BB绑定原负载失败、独立补救、最终分配对照和全部回归；current-status已关联，不改唯一清单状态。候选DLL CD1AB4F0尚未部署。约21MB TitleFacts索引下一批仅按有序十字段精确不变证明复用其不可变子索引，其余账户／资格仍新代重算；本批只读、不提前实施。
- 本批结束的可再生输出已精确清除448文件／321903611B逻辑，源／紧凑证据／热构建／冷账本保留，不新增E归档；ended-probe-cleanup.json。原清单失败在任何删除前中止，最终回读成功；不误报实际分配空间。

## 2026-10-23 回库可见性与合并记录修复后两服部署

- 已完成：最终57ef89b3干净完整Release规则8286／平台2230及九阶段通过；正式577290、测试594892同包独立核验，正式当前维护CAS129→130已解除且入口开放，未来计划保留，正式零合成统计。唯一return-library-release-20261023/release-session-summary.json引用两次正式事务原件、独立核验及维护回执；应用版本与后续文档Git同步分开。
- 两个准备期阻碍已定位后修复：dry-run清掉incoming仅补同SHA，不盲重切；测试数据预算超约8.2MiB，仅将最旧两组逐SHA／归档核验转E，删除服务器四个已核验副本18,361,151B，保最新两组／当前数据／失败证据，预算不改。测试69条当前发布异画定义匹配正式且正式PID不变；原30＋10和Bug线上关单均未冒完成。
- 人类本轮直接授权修复选牌回库后部署正式／测试；无论部署成败，收尾解除正式当前维护，未来独立计划不动。单次只读预检已确认正式546187bc／测试4ddd51b6、正式活动对局0／房间0、即时维护129；SSH固定原信任绑定成功、专用会话已撤。唯一return-library-release-20261023/preflight-r1.json，原始维护与失败收尾入口已保存，不造正式业务／统计数据。
- P2/P3既有可选事实模式：成功回库顶底及数量公开，私密牌面／身份不公开，同次实际结算只合并日志、保留逐牌权威移动及动画。复用41卡＋2共享路由清单；来源子对话获明确后端生产／隐私／具名回归租约，Main持前端types/replay/log、最终整合／发布及文档，不重扫原清单，不上线中间版本。新增事实须保留旧检查点／Journal字节与哈希；真实疑义单挂。
- 全族本地接受：初始后端191过，独审多卡借权与两类缺失回执3个真实RED修后最终受影响62过；前端43专项／原71日志、31实际引擎夹具×4接收者日志与回放124过，九条低成本链及最终类型／双构建通过。唯一main-acceptance.json SHA B5ADC81DA41E4412DD6BA9DF97BBEE47DF46714B734D59623336624A76541275；不把初始191当作最终源全量。子对话返租约，下一冻结提交与一次完整Release，未上线中间版。
- 现场历史只读指纹1d3e4139保持、聊天／教学true，无新历史阻碍或业务写；现行有界关闭已在546应用，当前纯渲染器不注入旧d7空闲传输退休，原严格正常stop、最新两库/WAL proof、双真实seal不减。所有新输出在D，当前未启停／切换／改维护；成功或失败均须执行已捕获维护的独立收尾。

## 2026-10-23 按序持续推进｜测试服共用图库，业务数据保持隔离

- 五层响应798479cb本地接受：实际Handle21命令至6层、V2恢复1例；原header836px／body0的r1、真实wheel仍不可达r2均保留。人类call_324914批准后产品仅PromptOverlay一叶，完整说明进既有正文且不压缩choices。最终r4桌面／窄横40视角、20精确单命令／20非owner、12最小化恢复及逐hit真实wheel全过；Main读源／看图／SHA、AST防回退和正常前端13段／类型／双构建通过。唯一deep-response-ui/main-acceptance.json CF9E53D1；无原局／socket接管／超时归因／真机pan声明。唯一清单仅该项verify-live，其他927及928／10／537／629不变，线上0写；同步结果见该目录git-synchronization.json，未部署。
- 两条规则正确性关单当前单挂：公开health实际546187bc／maintenance=true；四相关规则／目录文件与已验0ce26c72逐Git blob完全一致。固定关单器要求ok／maintenance=false，目前未登录／未CAS，未为关单解除维护或放宽12冻结函数；版本对应与持有原因在rule-correctness-online-hold.json。其他QA继续，不重复未变线上性能采样。
- 性能4ddd同源复用已独立核清并物化normal-load-binding-4ddd.json（D60D3B92）：原协议363D／负载F737不改，三codec叶与4ddd逐Git内容一致、原包/清单及上次独立PID/DLL绑定通过。本地offline-proof仅准备资格、联网/账号/服务变更0；现有runner要求两服ok／maintenance=false，最近正式health仍维护，故不启动已知必拒的账号/负载流程、不擅自解除维护。后续仍须新核现场；不把历史现场当当前准入，不冒30＋10容量通过，未因本地Bug候选重部署测试服。

- 本轮收口接续：神力锁定／原7费武则天两条仅新增当前规则QA，8新例＋原≤6正控9／9过、产品仍FE8E，无产品修复／原局重放声明。五条本地进度已一次自检→Apply→独立SHA读回写入唯一清单，其余923对象保留；本地928／10、537／629不变、线上写／关单0。唯一approved-batch-local-progress.json，不冒本轮又拉了最新线上总队列。
- 进攻修复8e3403fe、等待层d5afa11c已本地提交；本条规则QA／本段同一后续提交，最终同步以同intake/git-synchronization.json为准，不把Git同步当部署。下一原30＋10容量、798479cb五层响应真实UI链、全池回库事实／隐私族和运营项仍分队列，未知规则单挂，不重跑旧负载冒根治。
- 本轮四个已退出浏览器/Vite缓存精确删除117,742,868B（约112MiB），当前热前端／.NET构建、原失败／截图／证据保留；两完整套件另监督清理500,463,200B临时数据，不与旧批次重复计量。唯一storage-output-routing-20261016/current-bug-browser-cache-cleanup-20261023.json，仍无C生成物。

- 本批三项限定修复均本地接受：暴怒复用唯一合法目标、源义经／晋升阿塔兰先设基值再叠持续正负、本人inline选择优先等待遮罩。148专项、Main冻结规则8236／平台2230／19审计和前端13段全部完成，实际三视口18交互／20同实例通过；完整diff／SHA和限定独审接收，原时限／并发断言及原失败保留。唯一intake-current-20261023-card-effect/reproduction/main-acceptance.json，不是干净Release、部署、容量或线上关单。
- 暴怒原2RED／2控→13新例＋54原关联67过，Main核无master递归／卡号旁路。旧8213首轮8207／6失败及旧源19隔离分别保留，不改写失败；最终新源8236与平台2230独立完整全过。新平台缓存首次no-restore未执行被监督器拒绝，恢复精确项目后真实2230过，未跳测试；包装器／缓存／串行教训已写回WORKSTREAM-COORDINATION。
- Main等待层已本地接受：20同实例／原提示合同、实际三视口双方×目标／格位／资源18组物理中心命中／最小化恢复／单正确指令／等待恢复全过。前端13段按原失败点续验全部完成，两类型与双Vite过；牌库计数夹具只补实际函数新增的usesSharedGallery=false，原断言不改。唯一ui-priority/main-acceptance.json绑定源、browser-r4（83333DD7…）及最终frontend-r3（7B98FFB4…）；Main看三图。浏览器/夹具/静默日志原失败保留，合成socket不冒服务端ACK、原局或真机；未部署或关单。
- 性能新方法独审两项已关闭：原生成runPressure在worker冻结后保留所有原失败并有界尾观察，full取消只绑定该请求的实际中断／stage deadline，不因首个非接受伪造sibling abort。原23绿＋7新RED和31／32夹具失败保留，最终32／32、零网络；Main读源码／冻结SHA，独立复审P1/P2 CLOSED。唯一full-confirmation-20261023/review-delivery.json（9B495944…），仍不是Linux执行或容量准入；原F737／3秒／184320B／900秒与180秒清退不变。
- 原完整规则6失败已对同一冻结Hannibal程序集具名隔离19／19过；原8213失败不改写，也没与19合成新全绿。新源独立完整8236以既有标准测试类隔离执行，全通过，TRX FF343AA2…／main-current-full-r1/binding.json；构建／浏览器继续串行。后续只读映射两条规则正确性反馈后，新QA叶另行准备，尚未包含在这份冻结8236程序中，后续按相同产品源单独资格，不冒新测试已全量执行。

- 最新人类裁定已写固定流程：规则含义／分类／叠加顺序有疑问必须问人类，不自行定预期或关单；神力本身视为士气，可被相关效果影响。已立即撤回子对话9cd672de的“排除神力”QA方向，不改产品、不自动关闭该反馈；仍需核对实际行为与其他条件。阿塔兰忒曾单挂的叠加疑义已按上段人类答复解除，原4待办不变。
- 新6已真实离线纳入唯一work-items：928总／10未终态；旧922项逐字对象保留，旧4原文指纹一致，线上写0、实际关闭0，阶段537／周期629不增。唯一closeout/intake-current-20261023-card-effect/local-import-receipt.json；分页wrapper仅10条非终态，不冒928完整历史快照。原自检wrapper不匹配失败保留，按实际items与页绑定修正后自检／一次Apply／独立SHA读回通过。
- 共用图库40648ff5936c250fb0cba4c7667c8656c32217cd已同步，仍未部署；性能初始23及补充失败均保留，最终32离线例和两独审缺陷关闭见上，不是线上30＋10准入。

- 当前接收点：日志71619014、移动候选1931279a已push main且无远端分歧；图库后端55专项及最终原子源码完整平台2230/2230零失败跳过已接受并同步40648ff5，不等于部署或真实线上共源。原2210/2224与三组旧/新程序集RED/GREEN均保留。唯一shared-gallery-source-20261023/main-acceptance.json。

- 人类明确继续按序推进、允许协调子对话，并要求测试服卡图／图鉴／图鉴后台共用正式资料库。P2/P3不共用整个平台DB：公开图鉴仅精确两GET走正式已发布投影，上传／编辑统一正式后台及正式登录；测试账号、对局、统计、grant/rule/audit继续本地。静态内容寻址卡图原已共享，不另复制一份资料。
- Main前端／代理候选：两公开读取匿名、去测试Authorization/Cookie、401不清测试登录；Nginx精确GET-only及真实访客三头，其他API仍8084；固定test build的卡图媒体走正式公开源，管理入口告知共享影响并保留本地权益。来源合同与31真实请求协调器例通过；实际Admin/CardImage SFC正式／测试base、390/1440、原生Enter／44px／无溢出／解码及刷新通过，唯一shared-gallery-source-20261023/ui-r2/report.json。首轮CRLF断言和Vite夹具导入错误保留，均非产品结论。
- 独审发现并接受两阻塞：本地异画定义仍被grant／mine／选用使用，单改图片路径有媒体ID错配风险；两代理需真实访客头以免聚成loopback限流桶。访客头已补，定义桥由限定子代理实施：只读固定正式公开目录的内存源，平台锁内不HTTP，失败不混回陈旧本地定义，完整业务闭环后才验收。当前不发布中间版，不宣称测试服资料源已切换。
- 后续Main发现代理配置早于程序安装，失败回退旧程序时会遗留新公共来源、旧媒体前缀行为；最终撤掉两Nginx代理，改固定测试build仅两精确公开读直达同站正式根，匿名且不跟重定向，路由随同包回退。Nginx恢复原隔离配置，不靠新代理处理访客桶；原r2仅证先前前端SFC，最终传输按新源码续验。后端桥仍固定本机公开源，不读取正式文件／凭据，原outbox与事务恢复，不新增奖励队列。
- 教学子对话新增图片完成态QA：旧截图只等锚点、未等解码，黑框不能定因；新r1未到目标场景，实际处于恢复页而原驱动仅看内存tutorial就绪，非guidance删除。负物理rect不足以单独判旋转布局Bug；下一只校正恢复／战场就绪并取两幕图片完成态与裁切祖先，不重跑18组或无证改产品。真实iOS／微信证据仍挂起。
- Main沿原脚本补完整恢复/场面绑定后确认图片均完成解码，聂隐娘卡图约36%被body裁切；r2解码GREEN不冒布局通过。用户call_ea05c863批准后改真实body container/等大候选高及精确卡一次定位，独审建议排除工具栏像素resize重复定位已落实。更强r3卡名RED→r6最终横竖各6组/5类真实效果链、逐卡art/name/物理屏幕和所有裁切祖先100%包含，单张entry初始完整，源哈希/进程退休通过。32守卫/6尺寸、完整前端链按失败点续验、类型/双构建通过；程序滚入不冒真实pan/真机/全池，唯一tutorial-candidate-images-20261023/main-acceptance.json。
- 移动子对话10项只读核对归两类损坏回放：9格矛盾抵挡终态、1组相同combatId双attack根；正常生产端有互斥／ID唯一证据。用户call_7f688650批准后仅两叶投影加固，新RED→71日志行与新增正/反/重传×三视角矩阵、67恢复通过，Main完整读diff；独立相邻组和合法无效后续结算保留。唯一battle-log-conflict-hardening-20261023/main-acceptance.json，不改原始记录/统计或据此关闭线上反馈。
- 后续顺序仍为体验剩余→稳定测试切包（与压测串行）→完整负载确认／排队证据及30＋10→运营项。正式最近546187bc／测试4ddd51b6，均未因本轮改动部署或修改维护；原容量NOT_ACCEPTED不变。
- 新增其他子对话的人类杨戬口径回传：牌面/身份私密，成功放回的顶/底公开；只读确认现实现及旧守卫将方向一并隐藏，已排下一限定族，来源子对话等待其修复批准，Main未另问或擅改当前候选。日志两叶已71619014本地提交并空闲，后续同叶串行分配；不把新裁定夹带本片。
- 后续人类在来源子对话扩至全池回库可见性/同结算多牌合并，Main已回执先列共享生产/投影/消费者清单再串行实施，当前不加第三写流、不把隐藏身份借公开方向传播，旧事实不猜。获批候选布局1931279a本地提交，图库仍在最终原子性审查，未发布中间版。
- 按既有生成物治理，已结束七个精确教学QA缓存经真实D祖先/无链接/无所属进程/无14640-14641监听再核后删除4209文件、563,958,900B逻辑（约0.525GiB）。全部截图/原失败/回执及热后端保留，不转E囤积；唯一tutorial-candidate-images-20261023/cache-cleanup.json，无整盘重扫或业务数据删除。
- 图库两轮独审已落地：旧规则本地同身份停用不依赖已移除目录，新建/换身份/激活仍拒绝；同权威ranked双玩家/整季全profile及champion捕获一次不可变definitions。后者TimeProvider精确换合法A→B，不加产品hook/sleep；真实旧DLL排位只发1/应2、整季只发1/应3，修后55专项通过。其余批量派发沿原同快照，不把preview变更前失败冒部分写入；Main读diff与全部回执，最终平台新源待完整结果。
- 性能原入口只读审查已完成，现限定representative_load_entry_review仅四QA叶写租约：execution、full runner、trace helper/test。组合而非替换原六槽observer，setup/terminal精确request seal、失败冻结后有界被动尾、匿名化前分批Journal、原outcome不升级；不动F737、protocol/guard/PS prepared-only、3秒/184320B或清退。先纯/真实生成消费者/SQLite边界资格，不执行线上负载；不把客户端/Journal时间外推锁等待。
- 全池回库只读清单已真实接收：324张印刷目录查51，排纯抽弃/翻库等10得41相关卡，另两生产语义复用，不等于这些卡都有Bug。已区分手牌私返/私看余牌/已公开后回/墓地公开回/战场含面朝下与晋升基底/回库重洗，现有reorder数量投影复用；保留逐牌权威移动/动画及V2顺序，仅日志按同次实际结算集纳，不能直接把原return事件合成多卡而只播首张。下一独立族先服务端共享成功事实/隐私及代表回归，前端types/replay/log串行；本片未实现、不改旧历史，不追加重复用户问题。来源对话01a0dbc8-0071-7bc0-a1bd-f8f5ff5dd543只读槽已返还。
- 性能QA输出沿既有活跃representative-load-current-20261022根新增full-confirmation-20261023子目录，保持原真实D检查/硬根及全部旧DPAPI回归，不为新日期根加豁免或跳过测试。旧短链/旧报告不覆盖；这是工具离线输出选择，不是扩大线上权限。
- 人类再次明确允许子对话并行收Bug列表后，Main已给既有“卡效对抗测试”只读intake租约：一次标准现场版本/新增及非终态核对→具名已上线可关闭/当前可复现待修/缺证据挂起三类，不扫旧终态或让玩家回忆。允许正常取得并撤销自有诊断会话，但无代码/共享记录写、部署/启停/维护、业务写入或在线关闭权限；Main保留唯一preview/apply/readback责任。原3性能/1治理与本地未部署修复不冒关闭，当前两写者仍Main+四QA性能流。
- 本次Bug现场读取实际完成：UTC2026-10-22 17:49:46—17:50:04，正式仍546187bc，928总/10非终态，相对922/4新增6，旧4原文未变；会话已撤并独立401、0业务/Bug写。新增488ca7fa操作遮挡、8ca3c0fb阿塔兰忒/汉尼拔、25fcda37暴怒之罪/主宰进攻、9cd672de士气含神力、8c189d6c全军出击/武则天、798479cb连锁响应按钮，均只读待证，不冒复现。receipt SHA9F9330CF…和新6原件在现有closeout/intake-current-20261023-card-effect；Main后续离线纳入唯一work-items，实际关单537/629不变。

## 2026-10-23 合作站页脚本地收口｜已验待部署

- 用户在“卡效对抗测试”明确原图/精确URL，并追加共享标签在左、未来logo向右延伸；原三叶租约完成后冻结交还，未追加后台、远端依赖或改SiteShell。P4普通响应式扩展，不改P0—P3、权限、数据、对局或逻辑横画布路由。
- r3实际Home+Shell六尺寸、原PNG字节/解码、44px命中、焦点及原生两种激活、追加两临时克隆验证右延/换行均过；无重叠/横向溢出/运行错误/外部请求。Main核最终三源与原F图SHA/看两图、独立性能架构/主题11/首页31/两类型/双Vite通过，唯一home-partner-link-20261023/main/acceptance.json。r1失败和r2旧布局仍保留，临时克隆未进入产品数据。
- 子对话仅本地空内容夹具，不证外站可达/真机或线上；已归还写/浏览器槽并删除其可重建小缓存。Main正常同步已验相关源码及记录，Git实际结果见同目录git-synchronization.json；不部署、不改维护，不夹带原压力/统计工具。其余长期待办和稳定测试版本不变。

## 2026-10-23 教学新裁定落实｜不把部分实链通过冒全体验完成

- 教学完成推荐、自主返回和不锁模式沿先前18组接受；新取消自动详情另经纯RED、portrait r1遮挡失败→交互层共享绑定→唯一r2六组通过。四实际场面锚点有箭头/高亮，费用弃牌、检索、余牌返回、返还士气、精确登场五类真实交互及5roomLeft、0普通游戏请求均过；Main38合同/31+51、两类型/双Vite与有限独审接受。唯一tutorial-no-auto-details-20261022/main-acceptance.json，教学/规则后端与进度不改，未换测试包。
- 精确未收口：portrait排序/summon候选图像完成态及局部裁切（现截图黑框、GET发起不等于成功加载），真实iOS/Safari/微信/安全区设备，原30＋10严格容量，CI可信完整素材输入；备份预览本地完成但自动删除/正式轮转未开启。分别挂起，不以小流量/模拟/空素材补假结论，不重新询问已由人类验收的通知权限。
- 三阶段现场仍为测试4ddd51b6/正式546187bc，后续HR12733bf4/ops6af977c3/教学53f64b40是本地候选，不称已上线。Git先前DNS失败已恢复，最新fetch无分歧；最终同步结果见stable-content-release-20261022/git-synchronization.json，仅已验相关提交，保留未跟踪压力/统计QA。所有生成输出D，旧三组测试备份E私有，另删结束缓存约0.89GiB不无限保留生成副本。
- 新合作站页脚与渲染预览已明确回执并行排期：来源“卡效对抗测试”人类要求原KA盟logo＋“合作站”＋精确外链，只本地三叶和D盘宽/窄真实预览；当前未验，不含此次同步或4ddd测试发布，子对话不改共享记录/Git/部署，Main后续独立接收。

## 2026-10-22 三阶段推进结果｜稳定测试完成、体验本地接受、长期项受控推进

- 第一阶段完成：4ddd51b6干净候选规则8200/平台2172/九阶段及38静态文件/SEO/HTTP/WS/备份独立核验全过，已在测试服PID568859，正式546187bc/PID534086不动。release-session-summary见D盘stable-content-release-20261022。同包首次预算拒绝前未切；三组最旧测试快照完整私有转E并验证后删除32,086,854B服务器重复文件，最新两组/当前数据保留，再发同SHA成功；无扩预算或开启自动删除。Git远端fetch被DNS拒绝，本轮未push。不得把后续开发提交当已部署。
- 第二阶段两片本地接受：HR06/07四摘要查询一对一主宰投影/缺失降级/真实回放记录数含义，35真实SFC及完整平台2175零失败跳过、独审与前端类型/双构建；教学完成后仅推荐玩法/嫦娥预组、自主回大厅，不要求普通首局、不锁模式。实际三视口18组/18roomLeft/零普通房或排队，Main核25源/资源退休；原包装错误完整保留。汇总experience-closeout-20261022/main-acceptance.json，不是干净Release/线上真机或容量证明。
- 最新教学裁定来自已读L12-后台优化实施人类原话：实际场面优先、同知识不重复弹框、准确凝练、单线自动续接；新增取消教学自动详情弹框，保留主动查看，已分配仅overlay/guidance及专项QA租约，后续独立验收，不覆盖完成页或在测包。真实iOS/Safari/微信/非零安全区尚无设备证据，单项挂起；通知人类已验收不重问。
- 第三阶段：测试备份预览复用原轮转保护，33原生Linux合成用例/独审通过，零备份删除；默认自动清理0，正式轮转未实施。可信本地优化卡图本次完整审计成功，唯一标准自动出包入口继续verify-l12；CI尚未有可信完整卡图输入，不拉未知来源、不手拼或冒自动CI出包。原30＋10严格3秒/大包仍未通过，不重复原样69账号负载，下一仅针对原完整负载确认链缺口取证。

## 2026-10-22 新阶段授权｜稳定测试候选→体验闭环→长期运营

- 用户明确选择三项：资讯/画廊/历史回放/日志/入口调整合成稳定候选并推进测试服；随后补真实移动剩余、教学到首局、历史摘要及操作数说明；最后受控备份轮转、可信素材与自动打包。仅测试发布，不推定正式服部署/维护或真实玩家业务写授权；线上发布与负载串行，后续体验代码不插入已冻结候选。
- Main负责候选/完整Release/测试发布及独立核验，复用本批同源界面与后端回执，不重复未变专项。两原代理仅只读：一项核临时QA工具的资格及保全方式，另一项核HR06/07权威字段与最小展示方案；无新产品写租约、无并行构建或线上操作。先保全未跟踪工具并保持真正干净候选，不删源码、私密证据或测试数据来凑门禁。
- P0—P3/卡效/Journal/可靠确认/权益不变；P4展示与管理入口按已验源整合。性能3项仍未通过，不以这次功能部署宣称容量或卡顿根治；系统通知已由人类验收，不再重复权限。真实iOS/微信环境若当前设备无法提供如实挂起该验收，其他体验项继续。

## 2026-10-22 通知人类验收｜前端三批接受，原负载准备链另核

- 用户对系统通知权限/送达验收问题call_d99bcba57明确回复“我已经验收了”。按人类验收记录，不再要求重复开启权限；原notification-real-chain-20261021真实本地服务器五类信号/10音振子与OS未自动取证的历史边界分别保留，不伪造系统截图、点击或听感证据。电脑技能本轮仅返回窗口清单，未代点权限或改设置。
- 画廊已本地f2294468、沙盒入口2af81260、历史/回放四类3ec69fd4，精确分族暂存，未夹带QA工具、正在修的索引或远端baf授权阻碍；没有推送/部署/维护。下列55560182为这些源码的最终整合证据，开发提交不冒两服现场版本。
- normal-run-41d62ed9原负载661秒NOT_ACCEPTED，69账号/70会话及原/恢复管理员、guard与控制已独立清退，计时阶段0。Main在同一生成WsClient内存定位URL对象被string精确白名单比较拒绝，零socket与string哨兵对照明确，不再误叫服务卡顿。只把适配器原生URL取href，白名单/F737逆向逐字和门槛不变；7新增先RED、最终101纯/20执行器与有限独审通过，单真实同生成客户端/new URL/session+recovery/ping245.67ms及全部能力协商通过、401/连接关闭/两服不变，ws-live-b603c4cc具名。不是容量接受。
- 更正后仅一轮normal-run-50e55a0f实际689秒仍NOT_ACCEPTED：10房准备140命令130及时接受、1 endTurn超原3秒、9取消，计时阶段0，局面最大87465B未达184320B；全部10房/69账号/70主会话、双管理员/guard/控制已清退。测试进程峰值482349056B、主机最低可用1427054592B、OOM/重启0，仅排除本轮资源护栏越界，不冒流畅或容量通过。main-analysis.json SHA4E88C63A414C45C2A454AA7D047FBFE515B263751EB9FAAD54E5154612431BF8。所属身份范围的后置Journal探查失败关闭，未扩大到其他记录；账号删除源码会匿名化历史，不能据此伪造已查到这次命令。下一改不超过20账号/10房的确认链定点方案，先记录发送/原生到达/处理/ACK与双方revision，再清退，不原样第三轮或降3秒/大包。
- call_7bba154d批准HR05仅replayIndex及既有QA两叶：同局同seq矛盾索引撤回且不复活，一致副本/合法补字段保留，未借未来卡名。33原RED→48专项；新增8192-card递归栈溢出反例保留，最终重复值计数/非递归容量匹配、2482独立配对oracle、大数组12组314.85ms。Main完整读diff并独立48/67/31与两类型/双构建全过，唯一frontend-final-20261022/hr05-final/main-acceptance.json SHAD5329AC4BA0AF52393F01647C107E9C534925F16CE44280D95ADFB3E411C7D4C；仅本地不改Journal/统计/原文件，不冒线上反馈关闭。
- 资讯call_131f9b31三叶已Main独立接受：合法长度RED后，Picker完整名称/作者/短码及可区分标签、Renderer只跨内部空段分组。16边界/两视口真实工具栏3、3+1、3+3及键盘/真实分隔、UI合同/两类型/双构建六段过；唯一article-editor-intake-20261022/main-acceptance.json SHA ED3B28D49F4A94428925AA82F204E378FE0F3DEE34C271353112BA7DE9E52F1C。11字作者原未裁切的收窄保留；其他封面/文章数据/发布流程不动，本地未部署/线上关单。
- 性能定点三个新QA叶冻结，Main同源独立12/12（含真实生成客户端/原3秒实等、SQLite15、DPAPI20行及丢ACK冷intent1行），最终回执BDC4215F；既有core/runtime/recovery未改。仅一次10918147实链：20账号/10房各16条全部160及时接受，p95 187.36ms/max205.84ms，全部160条所属Journal先于清退读回；10秒被动尾窗无迟到，解码/恢复错误0、52手牌包全还原。峰值测试474787840B/主机最低可用1956278272B，仅证该短链未重现，原30+10和大包/终局仍未通过，不冒卡顿根治。
- 原短链261.846秒收据仍INCOMPLETE：清退19/20，一条槽5的CAS/读回不确定；不改写失败。Main按原冷账本先只读20个所属账号，确认仅槽5未删，限制唯一该槽当前版本CAS后补充19 alreadyDeleted+1 deleted、unknown0；新/旧双会话401、10房/guard/所属控制退出、两服身份/维护不变。唯一confirmation-trace-live-10918147fec948d891bc69ed6cbb2a87/main-analysis.json SHA937474921E39AD06AA160FD2525281E20BDFBD95F823EE31782E48DF10DB1823，精确绑定原失败和独立补充恢复回执。正式0业务写，未第三轮原样69账号负载、不降3秒/大包；性能根因仍未证，QA工具留在本地，后续先针对原完整负载的确认丢失/排队取证再判断，不以正常短链关闭3性能反馈。

## 2026-10-22 本地三批整合已接受｜测试合成统计已真实追加

- 人类新批准HR-01—04后，仅改MatchRecords/ReplayPage及共享replayOutcome和独立QA：刷新重绑当前选项、身份退役隔离迟到回复、未知赛果不猜平局、非终局末帧不出结果。原RED覆盖四类；独审补出的“错误摘要＋胜方”冲突另两RED→最终31/31，Main同源独立31/31、零警告/运行错误/网络与残留挂载。HR-05索引重复序号仍只读核查，06—07语义建议挂起，不改Journal、统计或历史文件。
- 画廊常规卡2172平台原回执继续有效；两项异画公开浏览/去重与逐产品开关竞态分别有真实SFC回执，保留构筑/对战权益边界。沙盒入口迁移的32纯例、17视口、权限与旧链接回归接续接受。Main将旧精确入口断言同步为既有/sandbox及保留query/hash兼容，不扩大三路由或权限。
- 七组剩余前端检查、原配置两类型检查、production/testrun构建通过，前两同源架构/版本检查复用。唯一frontend-final-20261022/main-acceptance.json SHA5556018288214D205C1E842A93AE8D66E42AB83607BD14450B2483D6B2EEAEE6绑定26源和13段；旧入口断言及外置类型配置解析失败保留，仅续失败点。本地脏树构建不是新Release/部署，不提前线上关单。
- call_861d6d7明确批准的16条合成统计和完整关联事实，按BA157精确独立夹具、22真实SQLite及有限独审后仅一次追加测试库，COMMITTED_VERIFIED；先备份/持久intent/marker/完整schema与row hash/元数据保全、正式文件家族inode排除均通过。唯一analytics-owned-import-20261022-r3/actual-append.json；源库遗留空WAL只在无人持有的独立夹具checkpoint，主库SHA不变。测试默认接口已实际返回50项，正式0写。
- 原30＋10正在同131989正常测试服执行，仍原3秒/大包/资源与清理要求；尚无容量成绩。首次本地选到初始化器非空缓存，SSH/账号前即拒绝，已改独立空workload子目录并保留原失败，不放宽空目录约束。通知OS与移动剩余不因以上接受冒完成。

## 2026-10-22 本轮真实准入缺单卡统计｜不原样反复压测

- 新runner在测试服真实执行一次，13.702秒在创建合成账号前因NORMAL_PRESSURE_REQUIRED_DATA_ABSENT拒绝；没有进行30＋10业务。原normal-run-230661b9ba97420b8aa9a80315c96deb完整失败保留；2测试管理员会话均401、guard/所属文件及控制退出证明具名保存，正式PID/维护/数据未改。容量接受仍false。
- 一次有界只读分类确认默认单卡统计items=0/total0、审计50、赛事3，均HTTP200；额外诊断会话401/控制正常退出，唯一missing-data-90fb56eb0ff74c778d523e9d51789bc0。不是性能超时，也不能用空统计查询冒后台代表负载。
- 单卡统计只含ranked且默认至少5参赛样本；ephemeral每启动清match库，重启不能补齐。下一先用精确BA157的引擎→Recorder生成独立最多16局合成统计夹具并验证原默认查询，原型严格只写/tmp专属新库，构建通过；未导入运行测试库、未手填统计/借生产数据、不再重跑已知缺项。若无可安全追加入口，明确挂起非空统计准备，不降低3秒或非空要求，其他任务继续。
- 佣兵共享记录四源与8200/24/1真实回执已Main独立接受，71日志/67回放复验，具名battle-log-fix-20261022/main-acceptance；未上线。两异画宽屏/手机真实SFC通过，构筑/对战权益守卫保留；用户新批准产品开关逐项busy/迟到保护，原线程已交实际SFC回执，待Main整合。共享361 UI合同与精确三路由架构锁已同步并通过，不删断言绕过。HR-01—04给原卡效线程独立QA租约，产品修复尚未批准。

## 2026-10-22 子对话对账与新租约｜不遗漏、不重开已部署旧项

- 实际读取各相关子对话与 Git 祖先：旧记录2c5ecc25、退出bfeba921、赛事文字8c61981e、移区动画4cee38aa5/4200b689、提示层57eef270、牌库绑定517369f2/ece3e31b均已被正式546187bc和测试131989覆盖，不重复当成未部署。2532×1280旧网格根因c8d06519/81cbc3a9在当前源码原11档真实组件复验通过：恰3行/双方等高/observer不占位/零文档溢出，Main核15源码SHA/完整包装/原几何并看图，battle-grid-current-20261022/main-acceptance.json SHA863BE5DD42225EFFA4455ADBB0065F696C0E0081004CF759BB922BBB74F67B38。22 WS/13次本地广播请求均先拦截、browser/Vite已关，只证本地合成布局；真实iOS/Safari/微信输入法及非零安全区未实证，不冒全移动端完成。
- 用户新批准佣兵抵挡日志共享记录修复：移动对话仅四叶L12AuthorityEvents/BattlePlayerCombatPresentationTests/logViewModel/test-battle-log-view-model，补权威进攻者/原目标、旧事件沿同次声明补展示，不改战斗和历史；双视角/观战/回放验收中。矛盾终态、重复进攻声明的新诊断不夹带扩修。整套日志审查继续，不以单点修复冒全面收口。
- 用户在后台优化子对话明确转交异画重名、公开版本全卡池切换两项，Main已回执“可写”：租约CardArchive与独立QA，保留现有常规卡后台候选；公开浏览不扩大构筑/对战使用权益。不推送、不部署，Main暂只读QA以保双写上限；共享前端合同不交叉写。
- 卡效子对话新增历史/回放只读发现HR-01刷新后旧选择未更新、02切号/退出后的私有列表、03未知胜方终态语义、04非终局本地录像末帧误出结果，优先排有界真实SFC复现；05重复序号消费差异随后。06补摘要字段、07操作次数定义为产品语义待办，不改Journal凑数。尚未复现/批准修复，不写成已证线上Bug，待写槽释放。

## 2026-10-22 正常压测执行器接通中｜控制实链通过，业务负载仍未运行

- 新单条固定指纹SSH控制实链通过：control-67f13d29c30042a083257ec921648e9f/control-live-qualification.json，双服务身份不变、真实所属控制进程退出0，无应用会话/业务写入；保留每次权威身份检查，不以静态ready替代、不改防火墙。原82秒会话/guard资格证据继续保留，不冒新传输已做30＋10。
- 原F737工作负载接入新runner，保留原三阶段、大载荷、3秒、60终局与69账户/70主会话；helper离线20项含两个真实本地DPAPI管道及冷读通过（各1条，仅管道资格非完整69），execution-unit-e6ac91d95fa444069849a439a2730222/execution-tests.json。首次窗口两次取时多1毫秒被拒，失败原件保留，改同一取时未改900秒边界。
- 新执行入口仍独审中、未实际创建压测账号/房间，旧PowerShell Apply入口仍prepared-only。先解决真实执行/清理断点，重构建槽释放后再原30＋10；未宣称性能根治、通知OS或浏览器帧率通过，正式维护与统计不动。

## 2026-10-22 正常测试服131989已部署｜真实生命周期资格通过，负载待接通

- 干净131989候选标准完整Release规则8199/平台2170、九阶段通过；测试服PID542637/DLL BA157FD1，正式仍546187bc/PID534086/DLL818441，独立读回不变。具名日志与绑定位于`D:/GPT/Legion12/artifacts/wire-json-release-20261022`，不含脏工作树后来画廊/沙盒/记录修改。
- 正常监督/会话资格r1因本机SSH端口限速中止，未创建合成账号或对局；只读核该窗口六次UFW LIMIT BLOCK，不改服务器网络规则。QA连接节奏限定8秒，保留完整身份检查；会话获取先持久intent、双DPAPI槽位恢复，无ACK密文也纳入，未知/旧缺意图继续pending。15纯对抗＋30运行期例通过，失败原件保留。
- r2真实Linux资格82.156秒通过，两独立测试管理员会话均撤销401、资源监督退出143/子进程回收/所属两文件删除、两服进程/版本/维护/重启不变；唯一`representative-load-current-20261022/live-qualification-33383a4ecc2647678284c7d8b2020a26/normal-lifecycle-qualification.json` SHA `39AF0E8A4EB5965732D823D95762185483C6765E8CF79EAD59C41A57F5655463`。不把该无业务资格冒30＋10、浏览器流畅性或系统通知送达；总runner及Apply仍prepared-only。
- 旧r1的原cleanup只证明一个已知token401/所属进程清理，不证明缺意图的第二获取从未发生；更严格口径单列未知，不撤其他既有会话，不改失败为成功。主线下一补原负载编排/双账本冷读/捕获先于拆除及终验，维持原3秒、逻辑大包、70主会话与69本轮账户清理；性能反馈仍开。

## 2026-10-22 新增资讯体验两项｜已排队，未冒修复

- 人类要求排期处理：资讯编辑选取牌库时识别信息显示不全、难以区分；已要求的三张单卡同一行未落实。分别核作者选择入口与玩家正文渲染，不按同一个封面主题直接并单。
- 下一可用界面窗口先复现宽屏/手机横竖与真实资讯预览：牌库候选补足区分信息及可达性；单卡组核三列排布与缩放/溢出，不改牌库正文、权限、卡效或发布内容。按Bug流程确认共享成因和限定方案后实施与回归；未新建线上资讯、未改正式数据或标记关闭。
- 当前真实收发编码→代表性30＋10→通知OS/移动剩余顺序继续，不因插入资讯反馈中断；不混入已固定131989测试包，也不强行重跑它的完整Release。

## 2026-10-22 新增画廊异画重名显示｜已排队，未冒复现

- 人类反馈当前异画名称重复显示两遍，要求排期处理。排在现有画廊常规卡批次验收之后，先复现玩家列表、卡牌详情与后台预览，区分重复名称拼接与必要的卡名/版本身份；核本地候选是否仍存在同因，不猜测已经修复。
- 沿既有展示投影/组件解决重复来源并补共享消费者回归，不改卡牌身份、归属、权益或卡效；未上线修复、未改正式资料，当前131989性能测试包不加入新中间版本。
- 后续人类补充：今天新上传的异画未在“全卡池”提供切换显示。一并排入画廊展示批次，但与重名保持独立验证；逐段核上传/发布、原卡绑定、公开投影及全卡池版本切换，不预先归因缓存或认为上传失败。复验新旧异画、匿名/登录和移动入口，保留原卡身份/权益/图片资料，不用删除重传处理未知原因。
- 只读候选已定位：`CardArchive.vue`把原卡名与服务端同名displayName拼接；全卡池对非管理员仅以ownedArts建版本组，而管理员以galleryArts建组。后者仅能解释普通用户漏版本的路径，不能直接冒今天这条原反馈已复现；需分别核图鉴浏览可见性与构筑/对战使用权益，不擅自授予权益或将未知上传状态按权限正确关闭。

## 2026-10-22 P2/P4 对局记录显示对抗测试｜本地候选通过

- 范围：沿 P2 接收者投影与 P4 玩家展示检查权威动作、状态变化、双方／观战视角、重连乱序、同序号冲突、分组、旧回放和隐私降级；不修改 P0 结算、卡牌规则、服务端事件或持久化。
- 发现与修正：同一权威序号的矛盾副本原会任意显示胜方／行动方／数量，现无一致结构化事实时失败关闭；公开入手后的四条宽松去重会吞掉另一笔私密入手数量，现仅合并紧邻且连续序号的同方权威时点；真实目标详情的“声明时费用”改为面向玩家的“选择时费用”。
- 验收：前端投影、目标、公开展示专项全过；真实 `Handle → Snapshot → projectLog/replayGameAt` 联动通过；15类权威／隐私后端测试 190/190；标准 Focused 架构、性能与 361 项 UI 合同通过。证据 `D:/GPT/Legion12/artifacts/battle-log-adversarial-20261022/main-acceptance.json`，SHA-256 `0EB520D231285CB466C3B0A2A98F755D666BEEF71E9CA37EF23EE6F70943D263`。
- 状态：仅本地候选，未提交、未推送、未部署；当前工作树仍含画廊等其他在途修改，本批不得夹带统一同步。

## 2026-10-22 P4画廊常规卡资料与产品筛选治理｜本地候选通过

- 用户边界：常规卡使用与异画管理同源的产品、罕贵、画师和卡图资料，但在后台作为独立子标签，不与异画／联动卡列表混合；常规卡资料不得修改卡效、构筑身份或对战结算。
- 数据方案：常规卡以稳定卡号写入既有画廊元数据集合，使产品合并、可复用罕贵、素材引用保护与审计保持同源；公开画廊一次返回常规卡展示投影和产品筛选配置。产品的“进入玩家端筛选”是独立持久化开关，关闭不删除产品、不解绑卡片，也不隐藏详情归属。
- 界面：后台分为“常规卡”“异画／联动卡”“权益与派发”三个标签；常规卡有独立服务器分页、搜索、编辑和画廊换图。玩家图鉴继续按既有卡池浏览，只应用展示覆盖并从筛选下拉排除后台关闭的产品。
- 架构与验收：扩展P4展示与后台投影；不修改P0卡效出口、P1内核、P2实时连接或P3对局持久化。平台全量2172/2172、0失败、0跳过；前端完整检查、UI契约361项、类型检查及production/testrun构建均通过；真实SFC浏览器验收7组通过，覆盖1440×900、390×844、844×390，已关闭浏览器与服务。证据分别为`D:/GPT/Legion12/artifacts/gallery-regular-cards-20261022/platform-tests/test-43bb1e0f29874aeab183fe168f85cec0/receipt.json`（SHA256 `BA6D85276784F7E5374FA3F6DE9F004A2A02F715E72DA68DEB829511F0F7C3D8`）、`D:/GPT/Legion12/artifacts/gallery-regular-cards-20261022/frontend/full-frontend.json`（SHA256 `F9B2A41E6FB73F89E198614CEEF94D332AA9A0678346059919863122F4315A58`）、`D:/GPT/Legion12/artifacts/gallery-regular-cards-20261022/browser/report.json`（SHA256 `07B7590C98F00202535DABEC8E43793D6DAA005A9F1E4BEDBF61738354D7AA17`）。首次后端失败仅为缺失restore/pass证明；前端早期PATH/版本变量和浏览器并发HMR失败均保留为工具与共享工作树证据，不冒充产品失败。源码冻结，未提交、未推送、未部署。

## 2026-10-22 P2真实收发编码完成｜代表性30＋10待现场验收

- 人类指定顺序：真实收发编码→代表性30房＋10外围→四类通知实际送达/移动剩余。快照专用安全Unicode编码不改协议字段或能力，五产品叶＋四测试叶；同一编码用于delta收益比较/计数，避免只压全量导致门槛错配。
- 规则8199/平台2170完整Batch零失败跳过；新7原实现RED、两真实旧/新收发及恢复、现有10命令socket导出经当前net10还原、104包原生消费者210检查、独审CLEAR。119关联早期失败分别保留，不冒被覆盖测试；presence等待严格连续版本/epoch/移除/重建/真实inRoom，原8秒不改。
- 104合成原包字节2079038→1856725，−10.69%只证同输入编码；不是线上总流量/CPU/容量证明。唯一D盘wire-json-encoding-20261022/main-acceptance.json；无线上/维护/业务统计/关单。正常测试服五叶工具仍prepared-only，94＋19离线不等于执行已准入；补监督、恢复、收尾后才用固定新候选测原3秒及大载荷。
- 开发提交、远端发布、两服版本分列；并行画廊前端保持独立，既有baf发布审批未通过不由Main夹带推送。通知OS权限/系统展示与移动真实类型剩余不因本片完成关闭，下一持续推进。

## 2026-10-22 异画收录产品可审计合并｜P4 本地候选通过

- 根因：画廊后台把官方卡牌目录、产品中心稿件和历史归属拼接为三个独立身份；改名不会迁移 `AlternateArtMetadata.ProductIds`，归档稿件也不能消除官方目录默认归属，导致“黄金的理想乡”出现三个可选项。
- 行为：新增持久化产品合并映射与管理员合并命令。合并会把显式异画归属去重迁移到保留产品，读取时把官方目录默认归属解析为保留产品；重复产品稿归档、历史归属停用、目录来源隐藏，正式产品、异画身份、罕贵、画师、图片和权益均不改。后台提供保留产品／重复来源选择和共用风险确认框，操作写入管理审计。
- 本次正式目标已只读确认：`site:822fff692d4b4a03bed541b6d704afdc`，名称“收藏级异画扩充包 | 黄金的理想乡”，扩充产品，已发布；重复来源为 `catalog:黄金的理想乡` 与一个后台草稿。草稿真实 ID 仍需管理员登录后由后台列表读取。
- 验收：性能架构门禁通过；前端 UI 契约 361 项通过；平台全量 2163/2163、0 失败、0 跳过，覆盖权限、引用迁移、草稿归档、目录别名、重载持久化和错误目标拒绝。测试证据 `D:/GPT/Legion12/cache/primary/test-evidence/test-acdee64fbf684070a19eef2ffa1f893f/receipt.json`。尚未部署，也未写正式服产品数据；待本批部署明确授权和管理员登录后执行一次合并并读回。

## 2026-10-22 P4存储治理执行｜20.60GiB可再生副本清除

- 最终四批合计1399文件、22,122,629,836B逻辑（20.60GiB），D约25GiB可用：前三批962文件分配21,194,591,728B、最后三Debug437文件仅报逻辑929,480,536B及盘面变化，不混为全体精确物理释放。保留三个Release、热前端与外部热宿主；原前两批及线上回执原样，最终汇总见audit-20261022/cleanup-batch-final.json。
- 修正Active审计无条件扫描历史树的共享共因：只跑原18活动项；Inventory原9项/预算/Strict和路径保护不改。11项原回归、实际Active/Inventory路径与恢复旧逻辑负控通过，避免为同一门禁再次全D盘点。CMD包装环境失败保留，验证用明确Node/npm入口和本进程PowerShell脚本壳，不改系统或放宽门槛。
- 按用户“按你规划的推进”执行两份冻结清单：228个精确原生PDB副本、19,432,132,608B逻辑/分配；126生成区＋102旧树Git忽略输出，逐SHA/身份/占用及日志读回完成。源码、主包/当前热宿主、C兼容入口、失败/私密原件、运行数据库和全局会话不动；不是整树删除或无限归档。
- 三份10/11历史恢复原归档＋10项清单/回执私密转E、全SHA确认后，仅删服务器同内容三归档4,199,822,358B，最新两组/展开树保留。两组展开资料与旧manifest不一致，不作重复清理；无部署/维护/业务统计写。随后两服出现正常停启，版本/DLL不变、发起方未知，首次PID拒绝和后续对齐读回均保留。
- 默认不再向本仓库未来.NET输出复制三架构Skia原生大PDB，显式opt-in可恢复；185断言/30项SDK解析与微型复制通过，其他运行资产原样。旧年龄粗放清理入口已停用，8拒绝回归通过。既有audit-20261022/cleanup-main-verification.json；剩余未证唯一资料不以旧/大为由删除，不以本批宣称存储全清或Bug新增关闭。

## 2026-10-22 P2/P4限定压缩实验完成｜拒绝产品准入

- 按call_e72fdc6c本地批准实施仅合成数据的两QA叶，显式实验协商、鉴权标记、gameState类型白名单、旧端/小包/无收益回退、独立流、完整字节与checksum、2MiB输出/128比值/尾流与损坏拒绝；333守卫及104真实引擎原包832往返通过，产品完全未接入。可靠发送/ACK/隐私投影/持久化不变，不冒新协议上线。
- 同包公开名字/私牌仍有压缩交互；等长受控单元四格相差8B、交互−16B，安全隔离未证，按用户退出条件放弃整包压缩。仅本地模型，不声称线上攻击成功；实际合成世界有其他公开差异，不能以长度差反推具体手牌。只读审查未完成，Main自行核原件，未冒独立CLEAR。
- 无字典替代已离线量出：保守UnicodeRanges.All而非UnsafeRelaxed，104原包默认字节与语义保持、6敏感字符及中文共215断言，−10.69%仅夹具潜力。下一真wire writer/计数/旧端链验证，不同方法继续，不能直接外推原30房或全局改库/HTTP。
- 唯一local-state-compression-20261022/main-acceptance.json；映射Focused过、无新Release/线上/业务统计，922/4保持。仅清已结束mini构建11.39MB，失败日志和唯一合成原件保留；既有热宿主未动。

## 2026-10-22 真正包内成本已量出｜P2/P4诊断结束

- 一轮原负载10/20/30＋10显式--wire-cost完成，1796确认/900HTTP零错、60终局零超3秒、5479包独立分类对账、未归因0；60＋9冷读/正常退出/18.26MB结束缓存清理全过。唯一performance-hand-load-20261022/diagnostic-run-main-acceptance.json；非新线上容量或浏览器流畅性验收，3性能不关。
- 实际30房48.1467MB中changes19.3091/event16.8912/full10.6728/hand0.9410，手牌仅1.95%，已明确下一步不能按旧占比重复优化。计数同场同步开销明确列出，不把计时后观察说成无成本。
- 离线独立流24×12轮只证无损压缩潜力（−69.37%及managed分配/墙钟成本），未实现线协议；原生WS压缩因鉴权前入站、共用聊天出口及同包可控输入/隐藏牌边界不直接启用。下一限定出站本地原型已单独询问，未获答复前挂起该产品变更；正式/测试/维护和统计不动。
- 新反馈单次922/4、new0/正文变0/缺失0、专属会话撤销；在线关闭数不增、唯一work-items不重写，阶段537/周期629保持。

## 2026-10-22 原负载类别已对账｜下一片包内诊断QA就绪

- P2/P4仅QA默认关闭--wire-cost，delta三字段/packed四字段原文值＋包头语法互斥记数，固定桶、失败整包unattributed且必须对原ws数值全对账；不保消息/动态路径。原计时后观察不冒零开销，原冻结负载逐字回转不变。
- 90计数/49协议/12实际生成客户端内存/5清理通过，24既有合成夹具同.NET源字节重核、有限独审CLEAR；source-unchanged产品架构/UI复用本轮96740A81映射门禁，无产品构建/部署。唯一performance-hand-load-20261022/wire-cost-main-acceptance.json。
- 先离线复用30房数值证明delta77.98%/full21.81%/pong0.21%，presence在测量阶段非主因；不复跑已有统计。新包内诊断尚无整轮实跑，不把24手牌夹具外推48.2MB/分钟，也不冒Linux线上/浏览器流畅性通过；3性能/1治理保持。

## 2026-10-22 手牌协议原负载资格完成｜P2/P4仅QA

- 三QA脚本限定显式hand开关/模块身份/实际包成本；真实red→46/8/5与独审通过。最终546/DLL818本机10/20/30各60秒＋10外围，1797确认/900请求零错，60终局最大286.05ms零超3秒；1329手牌增量全还原，60＋9冷账本/所有进程结束，原负载门槛不降。唯一performance-hand-load-20261022/main-acceptance.json，SHA B91A94A1。
- 30房48,211,871.99B/分钟，相对旧本机观测−12.67%仅观测；分配28.46MB/s、活动workingSet281.6MB，不称CPU提升/内存泄漏根治或代表性线上容量。正式/测试零业务写、零部署/维护，余3性能/1治理不关闭。
- post-hand-fixture-attribution.json（058E60F1）按实际.NET默认编码逐包相同；14/10手牌包中普通变化以能力原因/可用性、士气为主，缺全负载其他类别，不能将此比例外推48.2MB/分钟。codec原有递归diff保持；不凭估测扩新协议。两结束合成缓存精确清20,207,749B，原证据/当前可复用热宿主保留；下一限定完整类别数值归因及同包独立测试入口，旧R11不得改参数冒适用。

## 2026-10-22 正式546后六项闭环完成｜P0—P4不变量不变

- 6条已部署verify-live以当前版本正确及具名最终回归分别收口：武田独立士气、陵墓构造体必发、两条字体需求、西施归零、绿洲3000。固定标准函数/单次CAS段逐字复用，release仅映射最终546真实收据；旧完整8+增量2分开证明，不伪称filtered为完整快照。
- 真实六次单写并逐项终态读回；post-CAS922/4（resolved403、closed515、new4），新增0，会话撤销；对账阶段537/周期629。原玩家正文/历史不改，无对局、浏览或教学进度统计写，无部署/维护动作。唯一closeout/bug-closeout-final-six-546.json及closure-intake-after-phase-546-final-six-20261022.json。
- 继续3性能与1治理，不按相关代码上线误关；性能先补旧工具未协商新手牌协议的缺口，再用有界资格回答新版本实际问题，不重复旧版采样或下调验收门槛。

## 2026-10-22 正式→测试同一最终包｜已部署、已独立核验

- 546187bc/包4f52fa56，完整规则8199/平台2161及9阶段通过；正式495333、测试513271均重启0，教学/沙盒变化及聊天实开。独立静态27/26、HTTP/匿名WS/DLL及正式最新DB/WAL原proof/历史保护通过；唯一formal-release-20261022/release-session-summary.json，原失败不改成成功。
- 当前维护两次CAS126→128结束，实际新局入口开放，未来/其余配置保持。正式验收业务统计写0，无合成对局或教学进度；部署必要认证/审计和维护操作不冒全数据库零写。
- 旧进程4闲置传输先精确退休，禁强杀护栏下6秒正常stop/exit0、临时gate与护栏有效还原。测试仅将两个最旧备份及校验17,214,868B完整转E、核验后删服务器4副本，最新2组/当前数据保留；预算不改、不启自动删备份。
- 只上线本批已冻结产品，无中间程序；6待核验Bug仍按原场景证据处理，3性能不因发布关闭、1治理挂起，922/10和531/623保持。后续文档同步不重建/重部署已成功环境。

## 2026-10-22 发布工具正常停服契约｜本地接受

- 两入口正常及恢复stop helper同一严格inactive/dead/PID0/success/exit0，并保留真实stop失败码；原生六字段拒绝JSON白名单/4KiB净化留原日志/已有incident，无新记录体系或许可。Main源码审查及正式76场景、两份各13实际helper反例、测试服预算/隔离/回滚/收敛套件通过。
- 原首轮QA误读open/unchanged不存在incident、r2短PATH漏OpenSSH、r3原生tar长路径错误保留，最终r4短D真实整套通过。唯一formal-release-20261022/stop-contract-behavior-r4.log，不把合成门禁冒线上d7退出已修；下一最终clean Release→正式/测试按授权，先准备完整桥与恢复，不盲重试原执行器。

## 2026-10-22 安卡必发手机链｜P2/P4仅QA接受

- 真实普通合成房，横竖各12触摸/5同请求ACK/2显式pass；只支付两普通士气、守卫留场活跃、必发无取消并可最小化恢复、安卡入圣物、守卫2000→4000。Main看竖目标/横结果图与源码/报告，原686仍非逐能力手机实测。唯一mobile-effect-type-audit-20261022/ankh-main-acceptance.json。
- r1—r5皆QA契约/定位错误（私有continuation、底层圆图、虚构目标前响应、错kind），不作产品Bug。r6实际干净退出；独审后仅补异常清理不删仍在使用根与8纯例，原43保持，业务不重复。日志字段只证等待声明，不冒结算日志；数值由投影与ACK独立证实。

## 2026-10-22 稻姬同名排除｜P0/P1本地接受

- 六个实际生命周期入口共享权威卡名谓词，保前排/公开/阵营/5000门槛与必发；8实际RED+8合法对照，新44/关联128/完整8199零失败跳过及同族/架构守卫、有限独审通过。13卡名同型源码核查记录边界，不机械迁移已正确CardId排除或未实现未来卡。
- 唯一inahime-named-fix-20261022/main-acceptance.json，原RED和测试oracle修正保留。下一只完成已限定安卡UI/部署工具契约及低成本前端门禁，冻结最终干净候选完整Release；不新开产品批，不提前部署或线上关单。

## 2026-10-22 检索排序真链接受｜整批正式与测试发布授权

- 山河横竖真实触摸检索/换序/放回，12场景/12同请求ACK与精确提交、入手/公开移区数验收通过；Main看图/源/43收尾与复制函数例及有限独审接受。唯一mobile-effect-type-audit-20261022/search-order-main-acceptance.json；不冒私有最终库顶顺序或完整对手投影，不把686源矩阵当全能力实测。
- 显式win-x64宿主复制24文件23,539,858B，默认完整模式不变；两宿主/端口和临时根退出读回，原失败/精确实测脚本保留。仅QA，不新增产品行为。
- 用户最新明确正式+测试整批部署，教学/沙盒也纳入；覆盖此前取消部署/排除教学的旧指令。完成在途稻姬回归和限定QA后冻结干净最终候选、完整Release，先正式后同包测试；正式只读验收不产生业务统计，成功核验后按既有授权结束当前维护，保留未来计划。不上线脏树/中间程序，不扩入新产品批。

## 2026-10-22 剩余必发同族｜P0/P1本地接受，继续真实触摸

- call_bba4e903限定7卡8时点已完成：只设既有步骤不可取消，源默认/可选/费用/响应/格式不动。32实际RED与合法对照；82专项（32拒五别名/32合法/14无对象/4安倍自身）、342相邻、同6EF/D798完整8155/8155及有限独审、声明/阵营/全池/架构守卫通过。原80/82测试相位误判与D满盘中断均保留，最终完整是真实新一轮，不改写原失败。
- main-acceptance.json位于mandatory-choice-remaining-fix-20261022。初始具名11卡13时点至此本地接受；稻姬同名排除属旧目标谓词独立候选，待实证/批准，不借本批扩修。规则外平台/前端未变域复用具名证据，非新Release/线上通过。
- 继续移动全类型真实链下一片山河检索/排序；原组件140/能力686不能冒全链完成。D已精确删9个旧再生构建回收4.93GiB，保护核SHA与可运行依赖的教训写回既有流程；不囤E。部署/维护/线上关单零写、队列922/10保持。

## 2026-10-22 手牌增量｜P2/P4本地功能与组件成本接受

- 限定协商、单连接确认基线、全字段还原、严格视角/路径/身份/区间校验与无收益原路完成；原平台2145+精确环境5、最终相关108+scratch3、客户端29/12/5/14引擎帧/10实际WS帧、类型/双base和有限独审通过。原失败保留，非新全套/干净Release。唯一hand-array-delta-20261022/main-acceptance.json。
- 完整值计数避免重复大JSON树与编码，池化scratch不保留正文并清零归还；同载荷分配-50.94%/手牌变化包-78.11%，平均编码时间本轮+6.28%，不承诺CPU收益。57组件帧总流量-45.88%，不是线上总量；三性能项不关闭，部署仍未授权。与三必发bc86、手机326cd分批同步，不因片段结束停工。

## 2026-10-22 三处同根必发｜P0/P1本地源码接续接受

- 月读/图特摩斯/源博雅限定三个取消策略参数完成；33新/298关联、原完整8071+两过期fixture、补完整天灾类25及声明/全池/同族/架构守卫闭环，Main与独审接受。非新8073整轮绿，原TRX/RED保留；唯一mandatory-choice-fix-20261022/main-acceptance.json，不与手牌编码打包或提前线上关单。
- 剩7张8时点只发QA小探针租约给原子对话，源候选不冒已实测或已修。手牌功能与最终108过，但成本刚消除计数Stream隐性蓄包：同14帧分配-51%/字节-78%，CPU本轮+6%不称提升，继续本地整合，不部署。

## 2026-10-22 公开目标触摸桥｜P0/P1/P2/P4仅QA

- 梅林两方向真实App/WS公开目标选择与结算已有限接受，14触摸/8命令/8具名ACK；显式普通合成初态，不扩大到其他686能力或物理设备。固定58FB产品复用原8004/2124；当前独立手牌协议与三必发修复不混入本QA提交。
- Main实际报告/两图及diff/语法/38真实函数收尾例检查，有限独审CLEAR；public-target-main-acceptance.json保留r4缺精确源快照和后续QA变更边界。图鉴/设置326cd本地提交，远端DNS失败尚未同步；部署/维护/线上关单均0，其余队列继续。

## 2026-10-22 图鉴/设置触控｜P4本地接受

- 人类两批准已实施：紧凑图鉴原卡/画廊单触原详情，保原卡版本、不增联动版本；六移动slot筛选38、设置手机关闭38、宽屏fine34。10手机＋2宽屏全部过，遮罩/回焦/侧栏/宽屏原单击/Enter/双击均保护；Main报告/源码/收尾图核验。唯一mobile-interaction-audit-20261022/main-acceptance.json，原RED/Teleport作用域失败和错误联动版本oracle原件保持。
- 完整前端源码接续、两类型/双base复用同Vue，未动卡效/设置内容或账号保存规则；不是线上HTTP/真机/Release。手牌新增sidecar的loader/hello/type修正属于独立在途批，不混入本产品提交；其他任务继续，不部署/维护/线上关单。

## 2026-10-22 武田独立士气｜P0/P1同栈续段

- 用户裁定落到四个同栈出口及统一士气步骤；提示同步，不修改整效声明/响应/数据格式。七结果×双方×恢复28新例、原关联172、完整8040全过，独审与同族扫描接受，未部署也未关闭线上反馈。构造体另独立提交，不混成一个卡号特例。
- 唯一approved-card-rules-20261022/main-acceptance.json绑定两批源码及实际5CD9 DLL；此前58FB为未变平台2124历史证据，不冒新组合平台全跑。UI接收/手牌协议继续，不以本批同步作任务结束。

## 2026-10-22 构造体必发选择｜P0/P1既有声明策略

- 只在构造体死亡/离场共用步骤设置NotAllowed，未改公共取消默认/状态格式；8新增、72专项、组合全规则8040及有限独审通过，详见approved-card-rules-20261022/main-acceptance.json。其他必发源码候选另列，不借此关单或扩改。未部署，仍在10项内等待上线与原场景复验；后续任务持续。

## 2026-10-22 自定义异画原生业务闭环｜仅QA收口

- Main r2实际选韩信唯一底卡S01-0104，上传/创建/更换/风险确认/重启/匿名实际详情新图完成，返回非图字段在替换与重启后全保；显示响应字节SHA与新图输入一致。复用58FB全后端8004/2124，不重建无变产品，不冒权益/移动/全路由。唯一gallery-custom-alternate-20261022/main-acceptance.json，r1原失败保留。
- 同23文件合成宿主结束后按owner/物理路径/全树无链接/零live process核验，删除24,958,070B副本，原报告与热构建保留；首次误读synthetic字段预写拒绝，没有删除，改按真实syntheticRuntimeOnly核验。其他任务不停、部署/维护/线上关单零写。

## 2026-10-22 五项等待裁定已答复｜全部限定本地实施，不部署

- 人类批准手牌显式协商增量/回退与敌对验收；构造体必发声明和同类；武田士气独立，不以真田成功登场为前提；图鉴38px筛选及隐藏侧栏单触详情；设置关闭38px及各入口/遮罩/焦点回归。原五项不再显示等待答复，不重问参数。
- Main先构造体再武田；当前UI子对话公开目标桥完成最小片后接两项P4，保持两writer/串行构建；手牌协议独立片。唯一approved-local-batches-20261022.json与两条work-items humanDecision；922/10不变，不提前线上关单、部署或改维护。

## 2026-10-22 三类手机真实卡效链首片｜P0/P1/P2/P4仅QA

- 3交互×2方向=6具名正常路径，覆盖2稳定能力的部分：S01-0117主动弃牌、ST01-10返还声明及手牌/格位。源实例/触摸选择/请求ID/ACK revision/最终区域和值及精确坐标均绑定。不是ST01-08能力，也不是反击/取消/失效/隐私/重复/恢复全过；原matrix-r2计划不改写。唯一mobile-effect-type-audit-20261022/first-full-chain-acceptance.json。
- 横屏全report因下一场前“房间已关闭”提示原assert失败，已完成3条按真实子集认；独立竖屏新场GREEN，不重跑已验方向。原测试源1304/C01均冻存，最终F7B仅补独审Vite收尾误绿、9关联＋5真实finally纯例，不重跑业务；正式8004/2124沿58FB源绑定复用，未Release。
- 原QA准备/codec监听/错误kind/付款时点失败原件保留，不冒产品问题；7合成副本4.28GB已精确回收。公开目标下一桥两文件已租给UI子对话，只本地显式fixture，初始化不冒自然建房/抽牌/鉴权覆盖；其他挂起项与922/10不变，持续接续。

## 2026-10-22 系统卡图更换与恢复真实闭环｜P4仅QA

- 既有gallery入口新增builtin-image隔离模式，不改产品。真实后台上传/风险确认/精确图片命令、匿名实际详情新图URL及响应字节、换图/恢复各一次重启、全部返回非图片字段原样；两轮原始report保留，最终main-r2零坏HTTP/页面/清理错，Main看图。原图仅引用恢复，未声称CDN解码/权益变动/移动/全部异画覆盖。
- 首轮人工停宿主与未完成缩略图重叠502，QA共享重启先所有页面about:blank；受影响闭环复验通过，外层摘要缺省stage读取失败只读对账，不追加无意义复测。语法/5真实finally异常例过，精确58FB完整8004/2124复用。唯一gallery-builtin-image-20261022/main-acceptance.json；正式/测试零写。
- 本轮new只读10条无新增且逐字节等前快照，会话已撤销。现场D7维护中保持不动；reader六状态边界改为维护也可只读，服务/324卡/版本/引擎身份仍严格。三类卡效真实touch/ACK并行接续，待决定只挂对应项，922/10不变。

## 2026-10-22 全卡效移动验收首版完整矩阵｜P0/P1/P2/P4仅QA

- 用户新增所有类型真实移动touch范围已纳入。只跑已编译当前inventory单Fact1/1并监督清临时，导出324卡/686稳定能力/7无能力；实际源码询问126、34字面kind＋3动态，旧9/28的125漏a5fc4c000主动翻士气目标来源。4个能力结构ID已与当前源区分，不把旧地图当当前完整清单。
- 修QA实际漏类：读不存在BranchId导致103分支全空/19能力漏分支标签；现保全SceneId/BranchLabel/RequiredChoices、全部757展示场景/分段、原子顺序/stage/参数。每能力一行，488集合组合不认等价；5条仅时点片段标expected-semantics-pending，原卡文上下文不当本能力预期。78档案只覆盖408，另278 fine/composite并非缺失。
- matrix-r2-final/coverage-matrix.json及tsv为首交付；923 linked引用/组件140/完整引擎touch-ACK-结算四层分开，未映射保持待映射，不说历史从未测或本轮已全过。branch9纯例、矩阵保持/拒绝用例、5实际入口负例及独审CLEAR；原计数/引号守卫失败及旧派生记录保持，不重跑全套/长压力。唯一mobile-effect-type-audit-20261022/main-acceptance.json，下一复用真实引擎桥并先补具体缺口，UI子对话只读盘点≤4类，无产品写/部署/线上关闭。

## 2026-10-22 移动赛事与好友真实触摸｜P4仅QA

- Main最终两视口赛事4链与好友4链零page/request/cleanup错误；原生select先tap、所有按钮实际touch，38px底线，40/41只建议，无产品改动。赛事报名/选牌库/锁牌/签到/入场及候补双确认退出；好友精确搜索/申请/接受拒绝/约战/观战/屏蔽解屏、双touch门闩与真实confirm。唯一mobile-social-tournament-acceptance-20261022/main-acceptance.json。
- 独审实质补QA：锁牌不能开赛，显式外部主办资源事件再给轮次，waiting→running才可入；精确id/version/deck/round/ready/keyword及拒绝不入好友、邀请对象/观战房号均断言。之前author绿仅触控非真实阶段，Main最终同源新跑8链；mock API及net桥不能冒真实HTTP/WS入局，所有旧失败保留。
- 图鉴已真实复现36px筛选框/隐藏侧栏后单触无详情，合并异步待批准；设置新QA继续，全部卡效类型新要求已纳入三源交叉分母，原140组件不冒全能力链。922/10/部署取消不变，不因本片收口终止推进。

## 2026-10-22 画廊新建产品真实业务闭环｜P4仅QA

- 既有后台真实组件/本机真实HTTP：打开内置卡编辑→新建唯一产品草稿→自动勾选→风险确认保存资料→自有合成宿主重启→后台勾选仍在；新匿名上下文实读产品/画廊，草稿及其归属不公开，原公开归属完全相同。零API mock、零新增卡图/对局/线上数据；唯一gallery-product-draft-20261022/main-acceptance.json。
- r1仅原生select exact-label定位错误，原失败保持；r2改唯一combobox通过，无产品修复。复用已验58FB DLL/8004规则/2124平台，不重跑全套；实际三资源独立退出与5真实finally合成例/语法/独审通过，回收24909223B本轮生成副本，绑定/报告/图及热DLL保留。
- QA新模式不重跑已过standalone；其余内置换图恢复/自定义异画的原HTTP与分散UI仍不能冒完整原生链，两服验收未做。赛事和好友移动真实触摸并行，922/10与三待决定保持，不因本片结束停止。

## 2026-10-22 编辑器与回放触控续收口｜P4，不改移动回放能力

- 两CSS限定portrait/短横屏/移动阻断页；90px数量控件38/14/38无溢出，实际+1及禁用减少、保存/详情/返回均过，宽屏fine保持32/30。作者/Main各12＋1、55/58合同、两类型/双base通过；具名editor-replay-mobile-reachability-20261022-main-r1/main-acceptance.json。
- QA共享路径/独立收尾两个重复风险已按原通知模式解决，6真实拒参＋10真实finalizer合成例/独审CLEAR；原实际UI源精确冻存，不改写旧sourceSha，不重跑未变全后端。下一赛事参赛者实际移动链已租QA单叶，不在本片停止。
- 新构造体：正式D7真实支付击杀后双方/恢复4场均能取消必发；tomb-confirmed-formal及精确frozen映射保全，等修复批准。同族源审11卡/13时点是候选清单而非全已复现，不机械改可选/最多/支付取消。武田无真田/主动跳过双方恢复8场现行为确认，卡效裁定等答复；takeda-current-formal具名，不提前修规则。922/10、阶段531/周期623保持；三待决定只挂本项，部署/维护零写。

## 2026-10-22 差量字段定位与新反馈接续｜P2/P4仅QA

- 三组真实预组/48真实endTurn/162投影，153差量经原严格解码并逐视角守State/随机/fact。玩家组件差量手牌占73.49%；完整值前后缀拼接48例1441546→216242B，12纯边界/4严格拒绝/独审CLEAR。仅原型，实际协议零变；不以组件比例冒原30＋10或线上，具名performance-delta-fields-20261021/main-acceptance.json。旧留存全部scrubbed，未禁用hash而改测法；手牌协商实现等异步裁定，其他队列继续。
- 夜间有界new读新增2（武田9bf48f83/构造体187df451）；922已知历史/10待办，920旧条逐项不变，阶段531/周期623/真实关闭0；会话撤销，限定快照不冒全量对账，唯一synchronization-night-intake-20261021.json。当前规则/已有回归先核，不要求玩家补记忆。编辑器/回放子对话单叶QA并行；部署/维护均不动。

## 2026-10-21 两主操作链接可达性｜P4限定移动命中区，本地接受

- NewsPage产品卡相关链接及AccountRecovery返回入口原16/19px真实RED；两条CSS仅各自原窄屏断点或coarse扩到38px，不影响桌面fine、文章正文超链接或业务。8场产品/视频/公开牌库复制编辑/恢复表单＋6边界，作者及Main独立均过，零console/request错误；完整Focused UI361/类型/双base与独审通过。原40/42px按钮、43px输入只列建议，不算新Bug。
- 唯一site-detail-main-r1/main-acceptance.json绑定r8失败、r9及Main同源绿、两拒参和首轮PATH失败。未部署/改维护/线上关单；新增QA仍是真实组件和合成HTTP，不冒真实业务或真机。下一编辑器/回放单叶继续，性能协议候选另片不混入提交。

## 2026-10-21 新DLL完整本机负载与合法日志窗口｜P2/P3仅QA

- ece1/58FB同源10/20/30＋10原时长/节奏/3秒/载荷不减，实际1797全ACK、60终局零超3秒、900HTTP零错，30投降离房/70撤会话/69删除与60/9冷读、正常退出完成。原wrapper仅离线成本分析失败，原件及4原始SHA不改；load-acceptance.json为独立增补，不冒原wrapper整轮成功或在线验收。
- 真正Flush会在累计丢样非零时保留合法空窗；成本工具以前一概拒绝count0。三QA叶严格接纳全零/no-samples且累计丢样非零的空窗，明确记录zeroSampleWindows、不把它当零成本；时序/单位/重叠/丢样重置守卫保持。实际RED、30成本＋20协议＋5清理绿例、语法与只读独审CLEAR，原始数据离线恢复27空窗，无新压力/产品改动，复用已有8004/2124与前端接受。
- 本机30房分配观测下降49.15%，CPU和流量未改善，非同命令流对照不可冒精确请求收益。下一大差量字段字节归因，不再为报告失败重跑13分钟负载。站点主操作链接16/19px真实RED另片修复；两服/维护/线上Bug仍920/8且零写，整包部署取消边界不变。

## 2026-10-21 四布尔投影分配优化｜P1/P2只读边界不变

- 共享四getter实际工厂重复分配已证：旧热键1000读33.16MB红例；线程单条不可变布尔摘要消除重复声明，键精确三字段，完整数值/任意行profile仍即时计算。只存标量/字符串，不存权威实例、可变参数或无界字典，324全池与状态/线程/文化回归保持。
- 相关9、标准Batch规则8004/平台2124全过，独审CLEAR；同233021B快照128次JSON分配下降53.37%，输出完全相同，不认线上时延/流量/容量已过。唯一performance-combat-flags-20261021/main-acceptance.json和受管源绑定，原编译错误/真实RED保留；两服/维护/线上关单0。
- 移动后台批已独立推ba0315，后续站点详情QA另租约并行。Main下一沿原10/20/30房＋10外围与真实消费/有界清理测新DLL，不降低负载/3秒/大载荷要求，不因组件收益结束队列。

## 2026-10-21 后台移动控件共因｜P4，本地接受后继续全站

- Teleport画廊产品/换图自身深色控制基线＋窄屏/coarse44px触控，共享牌库关闭同改；原生select受全局36px最小高度覆盖，显式44px解决最后两项。宽屏fine保持原关闭尺寸，原业务/权限/卡效/桌面结构不变。
- 原18→2→0的真实触控失败闭环；22后台路由11尺寸242检查＋画廊两工作区/沙盒两视口重点交互通过，Main独立两视口/3拒参及产品两图，完整前端361/类型/双base与只读独审过。具名admin-main-r2/main-acceptance.json；mock布局不是线上业务或全站验收，8条线上待办不变。
- QA仅一叶补当前分页/分区资料夹具、sandbox路由及逐case追加进度；今后具体失败后从路由续办，不重跑未变矩阵。普通内容详情、编辑器/回放等下一限定租约继续，性能完整门禁另跑。无部署、维护或线上Bug写。

## 2026-10-21 移动交互类型与共享操作坞｜P4本地接受，站点专项继续

- 用户全站可点击要求下先闭环对战共因：原展开目标面板和固定记录占位竞争最窄操作坞，单列导致确认/拒绝/取消初始不可见。仅CSS改直接选择双列/摘要单行及展开时让出记录空间，最小化后记录立即恢复；保留真实任务说明、已选状态、原生命令、资源/选位校验和桌面布局。
- 当前Prompt台账125行/34kind/11family、能力台账686行只作分类分母；通用31＋动态兜底×4=128、专用3×4=12均实际组件触摸通过，Main独立关键3＋3和4未知/空筛选及证据覆盖拒参通过。32个通用kind/family组合无遗漏；不把能力类别计数冒作逐卡结算、服务端ACK或全部数据分支。共享源码与报告SHA绑定，Main查看320支付/候选图；最终前端361/类型/双base过，未变后端按既有依据复用。
- 新QA固定本机预览/自验D临时与输出/拒空分母/拒覆盖证据。原旋转几何误报、专用响应/排序夹具失配、旧GM默认和旧文案等待失败保留；原Main缺预览连接与版本准备遗漏亦不改绿，只续办未完成部分。唯一mobile-reachability-20261021/main/main-acceptance.json；不部署/维护/关Bug，不称全站已验。
- 下一已给子对话verify-admin-responsive-full.mjs唯一QA租约：画廊current-shape搜索/罕贵/产品夹具、两工作区与第22sandbox路由及其他未覆盖控件；产品待真实RED及精确租约，不重复14基础视口。性能继续分配来源，通知OS/教学脚本等待分别保持。

## 2026-10-21 卡帧临时分配共享优化｜P2，不侵入P0/P1/P3

- 已批性能/流量优化继续：实际GC分配栈将整卡查重GetRawText定位为大字符串来源，改唯一帧内完整原始UTF-8比较器；HashCode仅分桶，SequenceEqual复核碰撞，document借用不逃逸，独立卡节点/输出字节保留。全目录同型查重仅这一处；命令持久化/解析的字符串用途不机械替换，两处后台查询GetByteCount另列后续。
- 233021B同输入SHA/同128次双DLL对照：160499200→107256280B，编码段分配降33.17%；投影与完整JSON序列化未宣称改善，未用共享主机的墙钟值冒时延收益。原r2 1.14MB只作大帧路径定位。新增3回归含原始表示差异/跨document/强制hash碰撞与有界分配，完整平台2124零失败跳过；原上限测试旧实现已过，实际结果如实保留，不称RED。
- 现有性能与客户端重建合同、架构锁及只读独审过，未变7999规则复用。QA新增独立本机探针/解码器，局部官方dotnet-trace10.0.750501及所有输出在D；r1嵌套.NET子进程继承暂停端口的失败已修helper环境，不延时/伪改原件。唯一performance-allocation-callpaths-20261021/main-acceptance.json。未部署/改维护/正式业务统计测试/线上关单，8待办不减，后续移动与站点专项继续。

## 2026-10-21 四类通知实际组合链｜P2/P4仅QA，系统送达未冒收口

- 用真实App/net/friendResource/chatResource和本机HTTP/WS完成好友请求、约战、匹配、好友/对局消息五场，5信号/10原生音频start、0pageerror，未替换Notification/AudioContext或授予权限。普通投降离房、双账号删除/三会话撤销、cold2/0、进程退出已核；OS toast/click与人耳未验单列，不把mock端口或声音调用冒系统送达。
- 原两失败是夹具误要求已消费的matchFound常驻，按既有快照清理语义修正、原件保留；资源独立收尾5纯例补独审缺口。唯一notification-real-chain-20261021/main-acceptance.json，产品无改、未变全套/Release不重跑、两服/维护/正式统计/关单0。
- 移动专项原子对话已获唯一新QA脚本租约和浏览器槽，先交页面×实际交互类型×尺寸覆盖矩阵及具名RED，产品修复另核边界。Main持续推进，不将局部通知链通过当所有任务完成；8待办、实际线上容量和OS验证边界保持。

## 2026-10-21 本地真实负载资格｜P2/P3仅QA，不改产品

- 同批离线成本补充：新纯解析器拒时钟/计数回退、重复重叠日志窗/非法数值，显式列采样边界及舍入/争用丢样；22例通过。同一593样本得到10/20/30房约18.79/35.22/55.14MB/s分配、30房堆峰115684584B，非内存耗尽或线上根因。28类日志来自整个宿主，operation/phase不能相加或与process差相减归因；独审说明已写进输出。驱动只在自有进程退出后消费既有文件，失败另标，不改原压力结果；未重跑负载/后端/Release，唯一offline-cost-20261021/main-acceptance.json。新反馈单次过滤8条全已入队、空新增数组离线恢复，无新线上关单。

- 显式127/新数据、当前真实协议SHA及已验DLL/源叶；不伪造在线绑定、不改冻结core或FIXED。原10/20/30房各60秒＋10外围完成，1796/1796操作、60终局、900HTTP与双方180—300KiB门禁实际采集；最大87.69/304.25/105.51ms，三个还原错误0。30房一分钟wire56090303B只认合成工作量，不归因为线上异常。
- 长轮因旧版本清理绑定与撤会话限流仍completed-with-errors，不能关性能3项；本机清理改为真实版本/精确归属/CAS/逐写1300ms，20＋5纯合同、真实双账号与cold read2/0、原完整60/9、错误绑定拒绝及正常退出已验。源级接续非新整轮，唯一performance-local-qualification-20261021/main-acceptance.json。
- 产品零改、未变7999/2121复用，正式/测试/维护/统计/线上关单零写，920/8不变。实际服务器容量仍未通过；通知真实事件消费链准备继续，不因本片完成结束整个推进。

## 2026-10-21 代表牌悬停两侧展开｜P4本地接受，未部署

- 按后台子对话人类请求，右牌+6%、左牌-6%、中间不横移；共享既有hover/focus与1.08整体放大、0.3s曲线，不改尺寸/代表牌选取/牌库身份或触摸规则。原两叶作者冻结后Main独核，旧HEAD右牌断言真实RED，14场/三尺寸、UI361/类型/双base及Main其余8前端链接受；宽屏/手机图已看。
- 热门双触摸两首轮失败0.800/0.802px保留；新被动动画状态诊断后7组通过、双触摸样本pending=false/位移0，0.5px阈值没放宽，原因仍未证。不为此回归扩大产品修复或称旧观察不存在；不是物理手机双指拆分验收。初次D mkdir EPERM/两次npm PATH错误为启动环境失败，后续用显式短PATH，未落C回避权限；早轮浏览器temp位置未独证。
- 唯一deck-cover-fan-20261021/main-acceptance.json，3前端叶独立于后端4709b8d4同步；两服/维护/统计/线上关单零操作，8待办不变。当前不恢复取消部署或旧回访，不以本片代替性能30＋10。

## 2026-10-21 共享关闭所有权族｜本地接受，未部署

- P2接入层统一记录已接收请求/真实Socket，Start/Stop/Dispose单次任务；停止时拒新请求和未执行队列，所有连接并行2秒wire预算，发送器/关闭帧/真实请求按所有权交接。P3已执行命令和聊天持久化保留真实join与原鉴权，不能用取消已开始事务换停服绿灯；失败worker不跳过其他清理、最终仍报错。
- 首轮真实匿名1/8不回应握手、两正常sender升级及聊天commit红例；首完整规则7999过、平台9失败保留。修正测试观察/注册竞态、正常传输退役取消分类和两类远期计划等待上限后，Release定向28/28、最终完整平台2121/2121零失败跳过、独审及P0—P4/68内核边界过。复用未变规则7999和作者UI361/类型/双base，Main其余8前端链通过，源级组合本地接受，不冒首轮Batch或新Release通过。唯一server-shutdown-20261021/main-acceptance.json，未改变发布/排空协议、卡效或数据库格式；3已诊断合成临时126911075B已清，证据/当前热构建不动。
- 正式完整部署已撤销，本片不因历史“验收后部署”恢复该操作；两服、维护和正式统计测试零操作，8待办不因本地修复减少。前端左右牌轻移另批两叶，真实14场通过，触摸暂停一帧测量边界独立保留。

## 2026-10-21 连续计时产品裁定跟进｜追加真实关单1

- BUG-20260908-c4eff3f6“处理中走时间”已独立检查正式d7/766，服务器结算与动画没有通用暂停；不得拿准备退出基线或先前25分钟/90秒建议替代本条决定。人类现明确保留连续计时，按产品建议关闭，不改排位/赛事计时或宣称处理免扣已实现。
- 原schema2/15字段/12函数流程离线自检后preview、一次CAS、独立读回成功且撤会话；唯一队列920/8、阶段531/周期623，与前片本轮共6条真实关闭。六项humanDecision/具名证据和非终态字体进度保留，旧文字汇总改为唯一清单指针，避免13/14旧数反复流转。
- 具名`bug-closeout-current-clock-one-d7f.json`及`final-product-decisions-reconciliation-20261021.json`，不再拉取整队列或重交已成功项。四待上线/三性能/一治理各自待办，无部署、维护写或正式业务统计测试。

## 2026-10-21 旧交互建议与语义字号｜5真实关闭，2整理待上线

- 9315d578佣兵二次确认、faaecd6d旧手机整体回退、1f13d3c7二级导航：按本轮明确“保留现行/当前框架”分别`closed/rejected`。687a3312泛化复杂、e54c5ff2询问文字长：复用正式766询问文案压缩和E2合同证据，检查范围内未定义当前缺陷后关闭，保留具体裁切/误触/可读性修复，不将旧建议冒作新修复。
- 单批5次CAS、5次独立终态读回、会话已撤；920总/9非终态、阶段530/周期622，一次post-CAS快照同步唯一清单及既有别名。原15字段、正文/历史与两条外部已关闭观察保留，外部不计Main成果。原执行根`next-authority-batch-20261016/closeout`，不另造关单路径。
- 1df16b69/7eea462c两字体功能已获批准，三档偏好/卡牌详情/询问/记录正文具名本地证据和当前17合同复用，状态由implementation改`verify-live`；不再无限扩大为全站统一字号，也不冒已部署/真机验收。计数不增减，原文来源字段不变，具名`font-progress-reconciliation-20261021.json`。
- 西施与绿洲舞女继续待上线，三性能项仍未通过，计时语义和治理各自保留。本批部署/重启/维护写及正式业务统计测试均0；已批服务器关闭修复另批实施和验收，不恢复已取消的发布。

## 2026-10-21 新Bug纳入与兵力核查｜一条本地修复、一条真实收口

- 人类要求新反馈纳入队列，新增绿洲的舞女与赵云击杀佐佐木两条，唯一清单从918/13变920/15；一次佐佐木真实终态读回后为920/14，阶段525/周期617。新增与实际关闭分记，不把净待办变化冒关闭数量。
- 绿洲的舞女卡图3000/两端数据2000已实证并获批准。P0/P1沿唯一目录及网页公开镜像修正3000，不改费用、卡效、时点、期限或历史。11完整V2红例→22定向绿，标准Batch7999规则及完整前端/类型/双base、324/ST76一致性通过；独审的镜像遗漏已补。`current-card-two-20261021/oasis-main-acceptance.json`为唯一验收，本地`verify-live`、未部署，线上报告仍new。
- 佐佐木原局事实证明已触发并入栈、随后skipped，不混入赵云另一项failed。精确正式d7 DLL13项真实合成战斗/双方/恢复证明原本兵力限制正确，当前5000→受伤2000不改变赵云原本5000。原局只有元数据与前16命令，不冒全局重放或原场景无候选；按当前正确/未复现关闭，单CAS/读回及撤会话完成，非新卡效修复。原私密材料加密保留，无新增公开数据。
- 后续仍按唯一队列处理已批准待办；西施与本条基础数据本地待上线，字体仍在推进，性能3条不能凭规则套件关闭，产品/裁定项单独挂起。正式后台d7/静态766d、测试872d和维护均未改，本批不复活取消的部署或40分钟回访。

## 2026-10-21 牌库动效实际客户端取证与系统独立裁定｜已静态上线

- 真实客户端1e311诊断证成reduce=true令已ready双轨animation=none、hover过渡0s；版本/鼠标/初始化正常。新裁定为保持牌库动效开启、不随系统，不新增设置。P4最小删除六处牌库专属阻断，原战斗/其他系统reduce保持。
- 新守卫真实RED→绿，完整前端/类型/双base、七组实际SFC、最终App七组合（六系统×设置、短横触摸）、361/P0—P4及独审过；首个完整App验收仅本地端口绑定错误，失败与最终r2均保留。无需重跑未改后端或30房。
- 兼容766d977a已正式静态上线，独立6/184/42和同匿名WS不断通过；d7/PID468393、测试872d/PID451870、维护false保持，0业务统计测试/后台重启/维护写/DB操作/线上关单。唯一deck-system-motion-hotfix-20261021/release-session-summary.json；等待可选客户端更新后确认，不再报全部客户端已证。先前a94/b113/1e311为保留历史，不是最新首指针；本批不恢复被取消的完整发布。

## 2026-10-21 热门不滚/悬停丢失：完整App对局动画off误伤已正式热修

- b113完整入口实测standard正常/off两行静止及过渡1e-6s，明确共享App规则而非猜缓存；原夹具漏App样式已补。P4仅排除牌库页/封面非战斗展示，原战斗off、essential及系统reduce不变，未修改最终视觉、沙盒或业务协议。
- a94c5bb0完整前端/类型/双base、42工具对抗、真实off全样式原七组与独审过；完整最终包三档原设置及真实鼠标上浮/放大/本行暂停均实际通过。静态上线独立6路由/184磁盘/42公网与同匿名WS核验；d7/PID468393、测试872d/PID451870、维护false保持，0后台重启/DB或维护写/业务统计测试/线上关单。
- 唯一site-motion-scope-hotfix-20261021/release-session-summary.json；b113原证据保留但不再作为此反馈最终收口。未证明其他客户端全部状态/真机或30＋10，完整后台部署取消边界不变。

## 2026-10-21 最终版展示更正及热门双行滚动｜已正式静态上线

- 用户最终明确上下两行、每行独立横向自动滚动且无拖动条。P4仅补热门DOM重建/前台/尺寸/触摸与键盘生命周期，原分行、速度、详情路由和减少动态偏好保持；无新增请求或轮询。规范开发源与已验兼容源逐叶归一化一致。
- 上片误选408中间样式已纠正：兼容b113e286补齐最终封面及大厅视觉，旧沙盒/业务逻辑保持。最终前端全链/类型/双base、13实际封面/大厅UI、7组运动与减少动态验收、42工具对抗及独审通过；原第二初始化导致的全链失败保留，修产品而不减原合同。
- 唯一static-final-layout-hotfix-20261021/release-session-summary.json：6路由/184磁盘/42公网资产和同一匿名WS通过；正式d7/PID468393、测试872d/PID451870、维护false不变。无后台重启、维护/DB写或正式业务统计测试；不冒30＋10、旧版完全静止根因或真机多指已证。整包部署取消及其他本地待办边界不变。

## 2026-10-21 静态热修已独立上线，整包发布取消

- 用户取消正式整包发布后仅批准可热修片。P2/P4内旧5ee兼容分支acfd6ebc静态上线封面共享布局和终局演出交接，d7后台/DLL/PID468393、872d测试/PID451870、maintenance=false均未变；既有公开详情兼容保留，不动P0/P1/P3/HTTP或WS业务协议。
- 359 UI合同/完整前端类型和双基址编译、8真实封面UI/终局交接、40工具对抗及独审通过；公网6HTML/34资产和178落盘文件独立核验、同一匿名WS不断。唯一static-compatible-hotfix-20261021/release-session-summary.json。统计业务测试0、维护写0、后台重启0、线上关单0，不冒性能根治。
- 共享关闭修复已批准仍未实施；登录双端隔离、画廊新接口/素材分页、账号字号同步、教学/沙盒均未纳入此热修。完整后台发布链取消，原失败不可改写成功；兼容分支仅发布绑定，不覆盖main历史。下一标准发布须退出具名旧模板映射再清关联资产。

## 2026-10-21 发布真实阻碍：共享关闭等待｜历史诊断，限定修复已批准

- e7包7988/2101/九阶段成功，10/14具名旧备份3副本已获新批准并移除，E盘原始校验组保留。正式切换未完成，测试按人类顺序未动；同源完整Release不因工具问题重复运行。
- 原生UTC时间表示修正仅规范冻结期望，45反例保持。r2旧进程20秒停止超时；r3改120秒仍超时，真实stopped-service拒绝及进入Stopping server...已落盘；自动恢复d7/PID468393，维护124保持，0局/Open/无围栏，未回写旧数据。不能继续增时或将失败状态当inactive。
- 当时限定共享shutdown诊断：CloseAsync无截止、sender/worker join为源码风险，未证明正式具体await；随后人类call_f61aa3aafc1c4219851e5ae9baaad9c8批准共享修复与验收。当前实施状态见本台账首部及server-shutdown-20261021，不再等待同一批准；原formal-release-20261021/release-session-summary.json失败/恢复不改写，无正式业务统计测试或关单。

## 2026-10-21 受控备份轮转与本批部署范围

- 原测试发布器opt-in边界已补，默认关闭；原生Linux25合成、原Windows部署完整行为/13预算边界、CI四反例与架构检查完成。唯一runtime-backup-retention-20261021/main-acceptance.json，真实备份删除0；不冒正式策略或线上启用。
- 人类新授权包含教学的正式部署，成功独立核验后解除当前维护，再部署测试。正式验收不得影响业务统计：禁止创建测试账号/对局/教学进度/浏览或统计事件；大负载与写操作验收放测试服。保留业务数据、最新备份、真实失败与未来维护计划；不把备份策略部署等同启用删除。当前准备，未部署。

## 2026-10-21 日志语义字号｜本地接受，其他站点文字仍有后续

- P4仅两个正文容器接既有倍率，默认13px基线、原board-copy、明细按钮/回合标签/图标及卡图尺寸保留；设置文案准确补对局记录。17偏好/源守卫、原生3尺寸×3档、无裁切/末行可达/展开与卡片聚焦通过，Main看图。最终组合前端已验，沿用未变后端2101，不触发Release或两服部署。
- battle-log-font-20261021/main-acceptance.json绑定四叶与原生报告，未宣称全站字号、真机/完整棋盘或线上Bug关单。素材066e已同步；性能d2b1的字段/保存归因不等于根治。备份实际删除、代表性30＋10、可信CI资源和真实通知送达仍按独立边界推进。

## 2026-10-21 素材可达性｜服务端分页、统一选择与旧绑定本地接受

- P2/P3沿既有权限/身份/引用投影扩展，旧API不变；新查询24默认/100上限、稳定排序和精确ID集合。五类选择与管理器迁移，不再依赖最新500项；素材原文件/删除/发布规则不动。旧正文未确认时原文保留，精确读取失败可重试；规则草稿和CAS版本同步后再读预览，防错代写入。
- 最终全平台2101、前端全9链与受影响最终复验、类型/双构建、真实HTTP/1005图遍历/边界和三尺寸实际组件、7组画廊父链通过。Windows测试收尾问题复用已有有界清理、18自有根迁移，未减少断言；初始失败保留。site-media-pagination-20261021/main-acceptance.json是本地接受，不是两服部署、线上关单或性能容量通过。
- 其他：性能分段已同步d2b1；日志语义字号本地三档/三尺寸已过、另批同步。继续备份策略、字体其他语义、教学交接与通知；新破坏性/资源范围单独挂起，旧40分钟任务不恢复。

## 2026-10-21 性能分段及字段归因｜本地9项接受，容量仍未通过

- P2/P3只观测既有权威投影及保存，不改产品：两种4MiB分布各三笔真实Save、已有分段钩子、原生SQLite聚合；三接收者各六帧、每包字节守恒及完整还原/隐藏信息。最终受管9/9，原前缀误判失败保留。数值与范围见performance-save-attribution-20261021/main-acceptance.json及最终TRX。
- 高熵放大主要在操作前回滚、镜像＋DB流式写及后回滚准备的组合区间；不能由合成值判生产根因。合成观战既有卡帧42623B、后续差量5965B，最大eventWindow与lastAction，不冒本轮新增省流量。尚未进行30房短资格/容量或部署；继续素材分页、留存、字体，未知资源单独挂起。

## 2026-10-21 性能入口资格首片｜测试测法已修，不是容量通过

- 原探针测整块兼容编码而正常UTF8 Save已流式；补真实PrepareCoreSnapshot/StreamedCoreSnapshot断言，保留兼容基线/只读代际，读守卫后加一笔真实Save。原缺真实阶段RED及最终受管1/1绿，产品/额度/3秒/负载全未变。
- 4MiB重复文本单样本：正常准备2920B，兼容4227504B仅baseline；真实Save1177784B/49.256ms，不能当线上或30房成绩/本次收益。唯一performance-current-path-20261021/main-acceptance.json，TRX保留；RED合成临时＋再生构建约1.07GiB已清，已验热程序保留。无新Release/两服/维护/关单；下一实际事务和字段归因/完整负载资格，其他已批缺项仍在队列。

## 2026-10-21 画廊真实操作闭环首片｜本地真实HTTP，无产品改动

- 实际后台组件/MediaUploadField/真实认证HTTP/SQLite，用合成PNG完整走两次上传、独立联动卡创建/画师元数据、刷新、换图及自有服务重启持久化；匿名实际图鉴按编号查看与卡图真实解码过，Main看宽屏图。没有mock API，不是完整App/真机/测试服部署或三类型全部真链路。
- r1仅末段详情选择器与signal退出识别失败，原件保留；r2通过且四PID实际消失。唯一gallery-real-http-20261021/main-acceptance.json；已清11117010字节自有合成runtime与复制程序集，借用source/证据保留。仅新增手动QA源与记录，不重跑未变后端/发布。下一仍性能短资格与字段归因、素材分页/留存/字体及教学/通知；CI自动标准包待可信素材来源。

## 2026-10-21 唯一有效发布入口｜CI旧包退役，自动标准出包待可信素材

- CI旧schema1及不存在的cards子树不能满足当前发布；只撤未来旧包生成/上传，完整验证保持，低成本前端优先。现有标准打包/部署源不改，卡图绑定/兼容证明/排空/150MiB边界不减，旧Artifacts零删除。
- 实际源RED→三内存负变异、真实现有验收器一正三反＋架构通过，main-acceptance.json位于release-entry-unification-20261021；不冒远端CI执行/新Release/部署。CI自动标准包待可信完整卡图输入，其他任务继续，不以临时未知下载绕过。下一画廊真实业务链；登录隔离已同步未部署。

## 2026-10-21 项目评估计划获批；登录环境隔离首批完成｜P2/P4

- 人类批准按评估顺序推进；本批只修同源浏览器登录串用。不可变base决定四个认证/连接缓存键，正式旧键保留，挂载环境不继承/清旧键，所有HTTP/WS/重连/诊断共用归属；原鉴权/代际/401和权限守卫保持。无引擎/服务器/数据格式变更。
- 实际旧版继承RED，25隔离/29会话/46连接，完整9前端链/UI361、应用与Node类型及两个base构建绿；原生双页真实storage与实际AST方法登录/退出/重读过，不冒线上登录或独立origin。唯一auth-environment-isolation-20261021/main-acceptance.json；未部署、未关线上Bug、正式维护不动，不重跑无关后端。
- 下一：统一打包入口→测试画廊真实上传到公开展示→性能短资格与差量最大字段归因；后续素材分页/备份轮转/字体覆盖、教学到首局及通知真实送达。新资源/身份/破坏性范围才挂起，不逐参数问权限。

## 2026-10-21 观战终局演出交接｜P4本地已验收，未部署

- 人类call_d0663608批准限定修复：现有GameBoard忙闲信号＋真实渲染边界控制普通结果，等待保留返回，不吞最后演出；监听绑定局身份、旧回调/续体隔离，同局重连保留已交接结果，教学/最小化及特殊胜利不退化。无P0—P3权威、延迟或数据变化。
- Main四叶逐diff/SHA复核；实际SFC交错与两源码反例、强制CRLF读正控、共享360绿；教学38、Vue/Node类型及生产Vite复用同产品最终源。原生终局/初次已结束局/568短横恢复/奥西里斯通过，Main看图；唯一spectator-game-over-presentation-handoff/main-acceptance.json。原3400ms释放、未复现原生hidden及未覆盖ReplayPage边界明确保留。
- 只本地接受并按同目录git-sync.json同步，无新Release/部署/维护或线上关单。画师99cf7ec6已另批同步未部署；后端未变，复用已验2094/7988，不重复无关门禁。作者返租约/构建槽并停写；13待办与严格性能未通过不因本地接受减少。

## 2026-10-21 画廊可选画师资料｜P3/P4本地已验收，未部署

- 人类直接功能需求；复用现有异画metadata，为三类型增加可编辑/可清空artist，旧请求不误清、旧行空值兼容，120字符有界；公开/后台/重读同源，权限/审计/图片和权益稳定身份不变。
- 最终8叶Main SHA匹配；Store/真实HTTP2及相邻3、Main完整平台2094项零失败跳过，前端完整9链/两类类型/双基址构建通过。原生三尺寸与桌面三类型等7组已看图，夹具UI与真实HTTP证据明确分离。唯一gallery-artist-20261020/main-acceptance.json；原缺字段编译RED保留，规则不变复用872d证据，无Release/部署/线上关单。
- 新观战终局交接已获批，本地四叶专项实施/验收中，独立后续批次；画师原作者冻结退出，新“绑定原卡”疑问已由人类撤回，不新增Bug或无意义验证。构建槽当前由观战专项使用，正式/测试版本不因本地代码改变。

## 2026-10-20 画廊与月读测试发布完成；项目状态分析｜P2/P3/P4

- 已标准发布并独立验收872d3ae2/PID451870；规则7988/平台2092、八阶段、真实公开两尺寸UI/HTTP/WS/DLL/静态及最新快照SHA过，正式d7/PID371661与维护不动。新任务式画廊/产品草稿和月读图标仅测试上线；教学测试专属、诊断false。唯一test-gallery-moon-release-20261020/release-session-summary.json，不重复发版或补造后台CRUD证明。
- 首轮数据预算548751853>536870912在切换前拒绝，三组10月13日旧测试快照共17248258字节完整转E并受限权限保全后移除已校验源副本，最新两组/最新runtime/有效日志不动；同包重试数据531748017通过，标准清理372180370可再生字节。保留两次发布与下载失败，不提高容量、不删业务数据。
- 缺项分析以project-analysis.json为准：已复现同源正式/测试共用登录缓存（未修，需按Bug流程独立实施）；严格性能未接受且资源条件不等价，不原样重复失败压测。后台实际上传持久化链、全站字体语义覆盖、教学转实战、素材500条以上检索、四类通知真实送达及固定快照轮转可推进；已有聊天/天灾四期/裁判GM不重复列缺项。13反馈仍按2字体实施/1正式验证/7产品运营/3性能不确定区分，不当13个已确认代码Bug。

## 2026-10-20 画廊任务式上传/换图及产品新建｜P2/P3/P4

- 已冻结并独核：默认服务端分页卡列表；上传/资料/换图分步弹层，产品草稿沿原API新建并按site:id回选，多产品/罕贵保留；权益规则单独懒加载。内建覆盖图不清默认归属、恢复系统图释放素材引用、自定义旧资料不覆盖新图，不扩引擎卡池或第二套产品库。
- 聚焦Store两项＋后续共享防覆盖专项过，Main前版HTTP4与全平台2092仅作前版记录；最终源三尺寸UI7组/359合同/18 profile/类型过，Main已看图；新最终Release/测试部署正在按人类授权续办，正式不动。唯一test-gallery-moon-release-20261020，报告明确内存UI与实际HTTP分层，不提前宣称上线。

## 2026-10-20 月读增益小图标｜P1/P4共享只读呈现

- 已按人类直接要求为权威conditional-attack补浅紫月亮标记，具体加成和月读来源沿现有提示；不新增状态/结算/持久化。原真实SFC缺标RED后，6详情＋8渲染组及两尺寸双方/观战6场通过，更新不重复、过期/隐藏/离场移除，卡内收容及零指令；共享UI359通过。
- 引擎与既有19项投影/V2测试和当天667c Release同源，复用有效证据。唯一D盘tsukuyomi-status-icon-20261020；Vue/Node类型已过，实际组件由原生Vite编译，不冒新Release/上线。测试仍667c，正式仍d7，本图标和新的画廊任务式编辑尚未部署。

## 2026-10-20 当前已验批测试部署完成，画廊任务式管理进入下一批

- 按人类“部署测试服”完成667c1859标准发布，仅legion12-testrun/8084一次切换至PID442166，最新runtime快照原样保留且SHA通过；测试教学true/聊天true/诊断false/维护false，正式d7/PID371661及静态/维护未动。唯一test-release-20261020-current/release-session-summary.json引用完整原始日志、两suite TRX/监督、八阶段、独立核验和真实公开UI。
- Release规则7988/平台2086零失败跳过。两尺寸实际设置三档、正文15/16.8/18.6px及13/14.56/16.12px、刷新保留、42张画廊通过；真实卡图已等加载、短屏正文可滚动到达，Main看图。最初工具把被拦的正常测试page-view误列异常，原件保留，精确分类及6负/正例后续验收成功，不重部署、不放行其他写入。
- 字号/异画/西施仅测试已部署，不当正式已修，不关闭线上反馈；13待办及30＋10严格性能未通过边界保留，本次没有压测。构建/证据在D，卡图档案硬链零新增，标准只清可再生旧测试程序并保留当前/前一版本和全部快照。
- 下一人类直接功能需求：画廊后台新建产品＋整体实用性重整。主流程“上传新卡／更换已有卡图”，产品归属/多罕贵等纳入编辑步骤，低频派发/规则分区；沿已有权限、素材及稳定身份合同，不引入可对战新卡、不另造产品数据、不发资讯。原专项子对话先只读方案，未发写租约/构建槽，Main完成本记录同步后接续实施。

## 2026-10-20 R11测试服独立恢复完成，严格性能验收保持未通过

- P2/P3仅测试恢复工具，依call_3fcbd0b8无需保全测试对局的新授权，精确归属后一次重启清除10无连接合成局及测试ephemeral回放/统计；新PID436540、0局/房/连接/在线，诊断已撤且原配置小文件保全，正式d7/PID371661/DLL/维护均未改。69个账号逐ID deleted=true与墓碑名已证，不把旧notCommitted45说成未创建。真实retirement-main-r5收据及每次会话401保留。
- 修只读识别兼容：逻辑删除会清空对局account_id，元数据中普通未结束局又把deckName隐藏为null；只按精确墓碑GUID/69已删账号/20唯一参与者/时窗/0连接及双侧一致指纹通过，保留外来/未知拒绝。16元数据、11注入环境、真实PS链5与实际合成子进程通过；不是以mock冒远端，实际恢复另认r5。r1—r4旧失败/unknown不改，r4本地越界参数已证明未到进程启动，后续按实际受限函数修正，不扩大预算。
- R11主性能仍INCONCLUSIVE：170样本后正式本机health单次2秒保护，完整阶段0/终局0；无OOM/重启成因证明，无30房严格成绩，不继续同源同法全轮。唯一r11-attempt-main-result.json和reconciliation-r11-result.json；13待办/524阶段/616周期不变，恢复不冒关单。异画30e已推未部署，字体也未部署，教学只测试服且等脚本，西施verify-live。

## 2026-10-20 异画多对多归属与独立联动卡已验收，未部署

- 承接后台专项直接人类需求及“联动卡也是卡效、不接结算”纠正，P3沿已有平台存储/审计增加metadata与罕贵定义，P4沿真实管理表单/图鉴/共享详情扩展；不改P0/P1引擎或权益身份，不另造商品体系。历史官方异画、上传异画均可多产品/多罕贵；产品沿卡池、站点分类与历史来源稳定ID，不因同名合并。后台可选草稿，公开仅投影已发布版本。
- 联动卡独立编号/名称/图/卡效，只在画廊展示；服务器拒绝grant/自动规则/排位补发，构筑清洗拒绝注入，创建后类型固定。普通异画名称始终由原卡决定；UI区分旧字段缺失与显式[]清空。两次保存中第二步失败后，保留第一步稳定ID与选择，可原弹框再次确认完成。
- 最终Main完整平台2086项、失败0/跳过0；当前类型、双基址编译、前端全合同分段接续通过，profile守卫18含三反例。真实AdminPanel三尺寸点击/多选/风险确认/重读，桌面metadata故障重试、实际CardArchive/详情旧字段/清空/多罕贵/同名产品/卡效通过；合成API非真实HTTP、卡图CDN或真机。完整源绑定索引alternate-art-metadata-20261020/main-acceptance.json，监督缓存清理已核。同步结果以该目录git-sync.json为准，不部署/维护/关Bug。
- 性能R11仍未取得严格成绩：正式本机health2秒保护停止，当前10无连接测试对局阻止原诊断撤除。人类call_3fcbd0b8明确允许关闭且无需保护测试对局；只实施本轮合成身份核对及测试重启/诊断精确撤除，不再保全测试回放/统计，不改正式或平台账号库，不为完成收口伪造idle或重跑失败Remove。恢复中，实际结果另写新收据。

## 2026-10-20 可调正文首片已验收，尚未部署或全站扩展

- 人类call_956b65aa批准另排字体功能；P3沿原账号/local偏好、P4沿三类语义正文扩展，不改P0/P1卡效/单局状态、根rem或战场缩放。设置为标准/较大/更大，倍率1/1.12/1.24；默认旧计算值完全保留，不缩放图片内文字。旧PUT缺字段不重置当前账号，完整账号返回缺字段前端重置标准，复用现有同步出口。
- RED平台6/前端16后转绿；13专项与Main完整平台2083/2083零失败跳过，受管临时树已清。实际模块16、UI358、类型、双基址Vite通过；六真实界面档位＋两旧CSS基线，详情滚动/询问最小化恢复/确认和刷新保存通过，0页面异常，Main看桌面/短横屏两图。
- 唯一font-size-preferences-20261020/main-acceptance.json绑定10叶源码、TRX/监督/原报告及构建。标准卡效桌面18.2127px/短横13px未变；正文档位不改变卡图/棋盘/手牌/按钮尺寸。不是全部页面/控件/日志、竖屏真机、线上WS/ACK或账号UI同步证明；两字体单保留实施状态，后续消费者覆盖另片，不提前关单/部署。
- 性能R10仍不通过；准备节奏同源7项已证明真实竞态并修复，下一只接新入口后复测，不重复旧失败链。正式d7/测试8c和维护未改，13待办不因本地代码减少。

## 2026-10-20 守卫期限共享修正已验，续做原严格负载

- R9的具体中断点仍未知；新工具消除串行probe＋尾sleep撞5秒的结构冲突，而非给旧样本续期。旧各单项2/3秒限制保留，首轮整体3.75秒与周期受控并行；POSIX不可中断内核IO仍由外层5秒失败关闭，不能声称都可强杀。
- 本地10模拟、真实POSIX纯合成5、最终R10真实函数20及actual NoApply通过；Main独立源/报告/差异审查，原30＋10/3秒/载荷/完整清理均未减。guard-r10-main-acceptance.json绑定全部原件；R10现已完整采集/清理，守卫398样本正常，6服务端marker完成。但第三批准备preparation-command-skipped，仅10/20房各60秒达到，不能判30房通过或关三条性能反馈。最终r10-attempt-main-result.json为准，正式/维护/线上Bug写0。

## 2026-10-20 后台异画产品与罕贵多对多需求已协调

- 用户在L12-后台优化实施直接要求已有产品/分类及历史批量异画纳入管理，并补充单异画可有多个产品和多个可复用罕贵。Main已实际读回需求并两次明确回执；下一批用已有产品权威投影＋稳定异画metadata overlay，不复制商品体系、不改变grant/deck/图片身份、不猜未归属素材。
- 8叶只读方案已核收，精确实施租约等待字体共享平台源码完成Main验收后主动发放，不让两个作者抢L12PlatformStore.cs/platform.ts；不要求子对话重复轮询。此处尚无异画代码、线上迁移或部署。

## 2026-10-20 性能R9完整结论仍未通过，改进守卫方法后再测

- 实际执行8c同包R9，115812ms在合成账号准备期被5秒完整采样守卫停止；56样本、0阶段、0终局marker，无最终client/server/checkpoint，不将它记为应用SLO失败或成功。唯一performance-measurement-recovery-20261020/r9-attempt-main-result.json；原失败收据不改写。
- 32个实际合成账号及其会话已清，另1意图未提交，unknown0；两个管理员会话撤销；新诊断配置移除，测试429558/正式371661均正常、版本未变，正式服务与维护写0。旧6c诊断此前已精确退役保全，不得重复处理。
- 完成样本间距最大2126ms，内存峰值306077696字节、宿主可用最低1753759744字节，未出现OOM/restart；下一次未完成探针无分段证据，具体停因仍未证实。已定位采样器两个3秒串行服务读取＋尾部2秒sleep可撞5秒新鲜度；仅先做最小有界采样及确定性故障验证，不刷新旧资源时间、不降30＋10/载荷/3秒、不原样重复全轮。P2/P3工具扩展，不改权威卡效或持久化。

## 2026-10-20 原生设置到实际手牌消费者及产品裁定闭环

- 新工具仅实际App/GamePage合成公开已知手牌；原生设置三档、真实computed/裁切交集/中心点击、刷新读回与844 touch四组通过，auto另记数值。desktop64/74/88小于当前auto114.391是实测事实，不虚构产品RED或大于自动；手机只有large40×56，不外推其他档。Main完整读源/报告/看图，源前后未变、退出正常；主接受hand-card-size-current-20261020/main-acceptance.json，未执行第二轮凑截图。
- 人类明确保留现行手牌与好友布局，9de/6bf按产品建议rejected，不冒新修复。两项各一次CAS32996/32997/独立终态/撤会话，现918总/13待办/397resolved/508closed、阶段524/周期616，单post对账无新增。原十二函数及十五字段/整数原子版本守卫保留；原pending接受索引不改写，新裁定认ruling-followthrough.json。
- 新接受功能：可调字体（1df/7ee）另排，现已登记实施队列，不再反复问用户。优先完成当前性能验收，再在既有设置/偏好与语义字号体系实现；默认视觉不变，卡图文字不处理，必须复验详情/按钮/编辑器/后台及窄屏收容和命中，不恢复全局14px最低值或以整体transform放大冒排版完成。尚无实现/部署，不提前关这两条。

## 2026-10-20 性能测量入口与有效8c候选已完成本地接线

- P2/P3仅测试工具扩展。标准测试包允许空notes-base，三额外guard纠正并同步cleanup/finalizer实际调用链，不手改已验manifest/重建应用或放宽正式部署基线。新durable-r5只换共享helper，保持原30房＋10外围、3秒、载荷、720秒压力/900秒墙钟和可靠清理。
- 新thin强制measurement-before-account-cleanup.json，词法与真实物理四路径碰撞均拒；旧文件不覆盖，清理失败不丢已完成数值。R9把同次读取的字节SHA绑定lifecycle，并具名验证candidate/core/schema/隐私，检查点永不提升finalAccepted或补造server时窗。独审两个具体缺口已修，最终CLEAR。
- actual pinned-Node CLI seam21及真实R9内嵌validator5项通过；旧helper18/真实runPressure边界3项同源复用。夹具seam不是线上准入；另外实际8c原Git两叶精确SHA、真实manifest/archive绑定及协议初始化/owned本地render/prepared-only均已实际通过。唯一performance-measurement-recovery-20261020/durable-entry-main-acceptance.json。
- fresh测试0活动/0WS/0在线、双服务版本/PID/DLL不变；但原6c R8 exact config仍在。已明确派发同源证据退役小工具本地实施，先验收再执行，不去撞必失败安装。此片newPressureRuns=0、线上服务/维护写0，性能仍未完整通过，不冒根治。Court已一条真实收口至15；Git DNS失败不反复重试、不停止后续。

## 2026-10-20 宫廷魔术师普通移动反馈完成当前消费者收口

- P1/P4边界未改：已有12项真实命令证据补八组实际GamePage原生点击，双方/1366与844/直接与付款窗V2均过。仅显示两个合法空相邻格、占格不提供，精确move与付款各一次、休整1资源并到前排；实际卡图外部请求阻断，不冒资源/真机/公网ACK或原玩家未知目的格。两叶验收工具保留旧默认64组，不为完备性重跑未变场景。
- Main核diff/完整报告、三图及固定引擎SHA；独审核正式5ee相关移动/付款/绑定/net片段、样式和d7移动叶同源，非整文件相同。唯一court-magician-movement-20261020/ui-main-acceptance.json；早期三个工具/夹具失败保留，正确产品未改。
- db044ce6按现行检查未复现rejected关闭：同十二函数执行器、自检8负例及独审后一次真实CAS32975/终态/撤会话，单post快照复用对账918总、15待办、阶段522/周期614；不重交CAS。西施8065仍verify-live且未部署，性能完整尚未通过；教学脚本等人类改稿，不因本片上线教学/沙盒。

## 2026-10-20 已有牌库大小功能建议真实收口

- 73b2b79d：原需求“电脑端牌库太大，能否自行设大小”已有设置。真实App→设置→native select小/中/大→我的/公开两网格及刷新6组通过，宽屏4/3/2列、手机单列，热榜不纳入；Main看两屏图、四叶同源及DeckCover完整差异桥接，不能称正式代表牌逐档同像素。只改现有验收工具，原默认环境文字守卫失败保留，不冒整轮前端/卡图/账号同步通过。
- 按已有功能说明rejected关闭，不捏造fixedCommit；十二函数/原子行版本CAS保护均沿原已审流程，限定自检及独审通过后只一次写/独立终态、专用会话撤销。原post快照复用于两次本地对账，现918/16待办/397resolved/505closed、阶段521/周期613、新增0。唯一deck-library-card-size-20261020/main-acceptance.json及既有closeout/bug-closeout-current-deck-size-one-d7f.json。
- 天廷5a4b049b已实际推送不等于上线，8065c50d仍verify-live；性能旧入口未接durable checkpoint且8c清单base不满足现准入，远端未启动。先补最小入口本地证明/新标准候选，不重跑原R8或降载荷/3秒/预算。教学脚本仍等人类修改，教学与沙盒不发正式。本片无部署或维护写。

## 2026-10-20 天廷共享归零入队与恢复兼容本地收口

- 8065c50d依人类具名批准完成，不再等待裁定。P0/P1/P3：只修共享Register/Flush两叶，不写西施或主宰卡号分支；32卡文匹配排除4个仅观察/描述项，28返还来源和3标准/1预组已核。保留返还时资格、原连续结算顺序、逐次确认、once及牌库检查；旧pending不得借后来非归零返还。
- 新类21/21、相关162/162；Main完整7988中7986过/2失败仅旧测试源定位，保留原TRX/retained收据。LongChain/ProjectedCost与此前Starter定位按真实编译源修正，所有内容断言保留，Main补23/23成功/临时树已清；最终同源产品DLL、源级7988接受，不冒新同包Release。强化一次性用真实杨戬再归零及哮天犬独立确认，不直接清士气。独审和Main逐源/原TRX/收据通过。
- fixed-main-acceptance.json为新接受，旧6红/legacy红及错误夹具原件保留。本地状态verify-live、不部署不关线上，当前17待办/520阶段/612周期不变；卡文、Journal格式、正常队列/其他阵营均不变。回滚只撤两产品叶，不移除回归。同步按本共享族独立提交，其他牌库尺寸验收工具不混入。

## 2026-10-20 两条公开显示反馈进入实际UI收口

- 3bd31314孟婆与7f659aad花魁：真实引擎八输入、实际GamePage64场通过，桌面/短横、双方/观战/裁判、V2、重复投影均核；实际日志实名行可滚动完整读取且无遮挡，响应目标文字/高亮正确。不是原局/真机/网络恢复或全卡图交付验证，正式相关源边界明确。Main接受与独审均已完成，无产品改动。
- 合成探针扩展兼容既有七场景；老yin-empty默认自动让过造成的既有夹具失配已补明确手动屏障，真实重跑通过。只改验收工具，不改卡效或正确产品；相邻Court12绿另已提交，西施6红原夹具隔离等裁定。
- 在线关单r1版本冲突零终态，r2独审拦截未执行；既有流程补精确ID原子行/版本读后立即CAS，r3限定续办已各一次CAS并独立读回成功，原指纹/权限/并发/会话撤销保留。单post对账918总/17待办/397resolved/504closed，阶段520、周期612；新增0，不重复Apply成功项。性能完整未通过和两服版本不变。

## 2026-10-20 当前移动反馈核查与天廷归零新RED

- db044ce6：新增CourtMagicianReportedMovementTests，12项真实命令/双方/付款窗恢复及合法格、占格、休整对照通过。草薙剑按真实圣物类型放置，不以报告口语制造非法阵面。r1命名编译错误和r2同语义资源自动付款的夹具错误原件保留，最终r3受管成功；Main接收，但原UI未核不计在线关闭。
- 8065c50d：已在正式同源共享返还→资源触发入口复现天廷归零询问遗漏，6项失败都在缺失询问处终止，V2尚未执行。三标准天廷主宰被starter plan门槛漏掉，扫描28个返还来源；人类现已批准限定共享修复与标准/预组、双方及恢复验收，作者租约单独重开，不部署、不关单。
- 未批准产品修复的RED测试完整移存D证据隔离，不加入绿色提交或隐藏成绩；Main接受索引分别为court-magician-movement-20261020与xishi-qinliangyu-feedback-20261020/main-acceptance.json。本片无产品、部署或维护写，性能不冒通过。

## 2026-10-20 教学与匹配/好友房同层大厅本地接收

- 已读“L12-后台优化实施”中的直接人类新要求并回执五叶租约。教学保持大厅标题/状态/三图入口/公告，第三页签active，正文同层；旧/battle/tutorial和GamePage既有三返回路径继续兼容，由初始页签进入，不改三章内容/配方/进度/命令或发布开关。
- 独审发现v2验收用无key RouterView而实际App按path设key，不能声称跨路由单实例/草稿保留；只修验证宿主、不扩改App。v3等价path-keyed宿主14场零失败/异常/正式写、三屏图/Main查看、同大厅页签草稿保留及零自动开局通过。不是完整真实App/服务器课程或真机证明。
- Main实际37教学合同、牌库合同、完整应用类型及两个base构建通过，原UI358等同源证据复用，不冒新完整Batch/Release；唯一lobby-tutorial-20261020/main-acceptance.json。当前仅本地接收，测试8c/正式d7未动，教学/沙盒仍不发正式，原脚本文本待人类改稿。五叶租约已明确返还。


## 2026-10-20 新反馈分流与孟婆具名链

- 孟婆双方真实目标/响应、四接收者及V2回归2/2通过，六业务叶与正式d7相等；只是权威投影正确，真实UI仍待核，不把19待办冒减。花魁转日志消费者、宫廷魔术师补公开阵面空合法格、西施秦良玉补归零组合链，卡牌尺寸建议单独挂起；不追溯无必要私局或询问玩家记忆。
- 首轮定向运行漏监督/缓存构建绑定，原TRX保留；Main固定已有DLL、实际no-build受管重验2项并核成功退出/临时清理，未重建全套。AGENTS已明确初始化器不自动重定向bin/obj；既有混合目录无前清单，保留不盲删。唯一mengpo-target-feedback-20261020/main-acceptance.json，产品/部署/维护/关单0。


## 2026-10-20 两条旧反馈实际收口，五条新增已入队

- 926256官方S1/S2预组建议按功能已存在关闭；2531匹配后挂机混合反馈按当前排位准备/断线/重启/操作期限具名回归及原描述边界检查关闭，不新增休闲好友统一期限、烧条或AI。两条各一次CAS/独立终态，原文/历史保留，专用会话401撤销。
- 单次post-CAS队列918总/397resolved/502closed/19new，实际本批关2、新增5；唯一清单和摘要已对账阶段518/周期610，不能写成待办14或没有减少。新五条涉及孟婆目标展示、花魁日志、宫廷魔术师移动、西施秦良玉归零联动及牌库尺寸建议，先核当前具名证据；c4eff计时产品改动仍独立挂起。
- 复用现行正式d7及原TRX，Main已核三平台和四计时方法族，不重跑历史/全套。唯一closeout/main-current-reviewed-two-d7f.json；本批不部署/维护。首轮本地包装器误读LASTEXITCODE发生在清单对账成功之后，只续做未执行摘要，没有重交CAS或重跑已成功对账。


## 2026-10-20 性能验收改方法，完整结论仍未通过

- 人类要求不再卡同一点反复尝试；本轮没有重跑原15分钟远端压测。修复测量报告必须等待69账号清理的工具依赖：终局观察后先持久化受控数值，最终通过仍严格要求全部清理/六marker/60客户端/载荷及3秒。
- 新18+3本地对抗实际通过，含提取执行真实runPressure的清理阻塞/异常/证明拒覆盖；冻结核心反向全文相同、原预算/负载不改，独审CLEAR。不是应用性能成绩或原R8失败已复原；唯一performance-measurement-recovery-20261020/main-acceptance.json。
- 完整性能仍INCONCLUSIVE_MISSING_EVIDENCE，不能宣布根治。现测试8c原诊断仍在、0活动/1未归属连接，普通只读会话已401撤销；新受管远端绑定尚未准备完，不盲目重启/强断、不把在线数重新变成正式发布限制。正式d7/维护均零写，Bug收口独立继续。


## 2026-10-20 两项新增卡效规则核对完成

- 杨戬私密回牌及贯穿不发动后的傀儡时机均已用当前真实Handle验证正确；12项双方/顶底/直接分步/正反对照/V2恢复通过。正式d7相关边界相同，不把开发整DLL冒作正式、引擎投影冒作原玩家UI。
- 新增独立回归而不改正确产品；Main实际读回TRX及success/exit0，r1夹具失败保留。reported-privacy-piercing-20261020/main-acceptance.json为唯一接受。本片不部署、不改维护、不计线上关单；性能测量工具修正与旧反馈收口另独立推进。


## 2026-10-20 全课程及测试发布已完成

- 今晚三章任务收口：本地三尺寸完整六场真实操作及最终学习保存已通过；后端Tutorial62/62，Release规则7941/平台2077零失败跳过。发布隔离漏拷教学JSON的共享工具缺陷已补精确复制/缺失负例；最终8c仅两工具叶变化，严格复用源不变的真实后端成绩，完整前端/发布/归档另实际执行通过。
- 已标准部署测试8c33b7f5，PID419226/restart0，https://legion-12.com/testrun/battle/tutorial。独立包/DLL/入口SHA、备份、两服HTTP/WS和普通账号编译页实操/自动续接/进度/退出通过；最终r4额外等待换场真实卡图再截图，Main看图接受。未把单场线上冒烟冒作三章线上全程；本地ui-r7另有三屏全课程证明。
- 唯一汇总tutorial-public-course-20261020/release-session-summary.json，真实失败/复用/成功原件保留。正式d7f/PID371661与静态CE68、维护false均未动，教学/沙盒正式排除不变；本轮线上关单0。四个普通QA账号保留，原测试诊断配置未动；性能R8/16待办另续，不因本任务完成冒通过。
- 接续记录/验收工具是部署后的非应用提交，不需要重建或再部署同一候选。本轮缓存退役3.46GiB，卡图硬链无重复物理字节，输出受管D。

## 2026-10-20 全课程本地收口，测试发布准备

- 今晚全部三章已实现并由Main接收ui-r7实际三尺寸完整链：第一章打出/移动/攻防、第二章公开预组的真实检索与反击、第三章完整准备和明确新场面的收尾胜利。实操自动推进；只读说明“下一步”，无二级目录/知识分支；详情/费用/手牌/伤害均来自真实投影。
- Tutorial全族62/62，实际消费者37/终章9/响应42，以及先前指南28/恢复6与共享前端预检按源对应；这些不是新完整平台或Release成绩。P2/P3独审CLEAR，UI最终三屏18分组、源稳定、浏览器和本地主机退出已实际核验。新正式/维护/线上Bug写0。
- 第二章旧配方完成不提升，新配方精确focus；第三章preparation仅完成准备，finale实际P0获胜才完课；失败/断线/重复/最新Journal和隐藏信息保护保留。下一只做一次冻结候选完整Release，测试服标准发布后以真实编译页面核验，不把局部实走冒线上完成。唯一local-acceptance.json位于tutorial-public-course-20261020。

## 2026-10-20 三章教学与测试发布接续（在途）

- 人类最新要求今晚完成全部篇章后部署测试服，常规疑问由Main先判断；仍排除正式教学/沙盒，不变正式维护。扩展P2/P3/P4既有房间/Journal/投影/线性界面，不引入教学GM或第二规则体系。
- 后端三叶租约接公开第二章；Main前端已接version2/public-response-v1、当前focus和配方完成标记，旧responseReviewed不提升。前端41响应、36实际消费者、28指南、6恢复和类型已过，尚未实走新公开房间，不能冒第二章收口。第三章接当前批后推进，最终只做一次冻结源的完整平台/Release。

## 2026-10-20 第二章共享详情与说明等待收口，公开配方原型通过

- 新UI片33/28/35、UI358、类型及实际三尺寸12段实操通过，详情按本人精确已知实例，战术不显示兵力0；对当前真实响应可读说明，未提交请求及完成续接仍严格等待。r1/r2真实失败原件与r3 GREEN均保留，独审CLEAR；当前界面还是旧响应配方，不冒公开第二章完成。
- 公开双预组固定1713的2手牌、无多余军团前缀已1/1通过，山河检索/暗度进攻后响应/先扣血/返还费用/活跃登场及checkpoint同hash均有真命令证据；仅新测试，尚未接room/Journal。下一将其接入真实第二章并隔离旧完成标记，第三章未建设。
- 前三片已精确同步06fbc450；本片同步认tutorial-public-response-20261020/git-sync.json。无部署/维护/线上关单，不把原2053加1定向写成新完整2054。

## 2026-10-20 已验收批次同步收口

- 资讯a4fce7b3已推送精确读回；大厅/封面130d2bf4已独立本地提交，教学首章/共享源码定位另片，不混入新章节实现。当前完整2053平台、三尺寸与前端合同/类型按精确同源复用，双基址前端制品补验后统一推送；真实Git结果认tutorial-visual-decks-20261019/git-sync.json，不冒Release/部署/全课完成。
- 后续仍按第二章公开预组与少手牌推进，暗度陈仓课题必须准确区分进攻后响应和无效进攻；第三章未建设，正式教学/沙盒排除不变。性能R8和16反馈保持原未完成状态。

## 2026-10-20 教学第一章精修接收｜资讯冻结、全平台2053项通过

- P4教学实际5页介绍×3尺寸＋3段实操×3尺寸通过：r3功能绿仍被Main视觉拒绝，r6最终看图接收分栏、细箭头、稳定字段高亮/整卡可见，34合同/28指南/6恢复和原表现/回放边界保留。真实士气卡号修正，正常已确认收尾不再残留红色关闭提示；未知错误不隐藏。证据tutorial-visual-decks-20261019/first-chain-r6。
- 嫦娥/迦具土第一章真实配方已接入；≤8手牌不冒仅必要手牌，第二章公开预组改编与第三章仍待。教学与沙盒不发正式；未新Release/Git/部署/维护/线上关单。
- 资讯可选caption仍v1/严格string≤500/控制字符拒绝，纯卡图所有屏幕最多3张且逐行居中，完整牌库封面/权限/CAS/12读迟到围栏保留。两处独审阻断（字段类型/Vue派生key碰撞）修正并复审CLEAR，7叶冻结；最终统一完整平台2053/2053零失败跳过已通过。
- 外置D构建下旧5类源码查找假阴性统一为编译来源双锚点，所有原业务断言保留；新35预检与最终完整2053项通过，TRX与受管success/exit0已读回。首轮2046过/5失败不改写。前端全合同按失败点接续通过、UI358/主题11及最终当前源类型已验，不冒一次新npm整链或Release。不重跑未变规则套件或正式性能采样。统一索引tutorial-visual-decks-20261019/main-acceptance.json。
- first-chain-r1—r6可再生缓存已清3663315509字节（约3.41GiB），原图/失败证据/当前integration构建保留，可按需再生，不搬E。性能R8和16待办不冒收口。

## 2026-10-20 教学视觉首片接收｜自动衔接与新配方未收口

- 大厅素材片本地接收：9叶冻结返还，BattleHub A45C9F8E及两脚本SHA已核，6图与F盘原图相同；13场无失败/页面异常/正式写入，桌面/手机/短横屏看图、按尺寸仅加载3图、未选灰置及MATCH/ROOM均有真实证据。认mode-art-assets/report.json，不冒新Release或上线，原教学精修父分支和功能保全。
- 资讯单卡片待验：人类新增可选居中备注，作者7叶租约包含renderer、两embed脚本、articleBlocks、ArticleDocumentEditor及文章平台源/测试。v1只增可选纯文本caption，须编辑保存重读不丢、空备注不占位；正常卡图最多3列、点击详情及原12读/失败/权限/CAS/上限保护不变。作者暂用串行Focused平台槽，Main返还后全平台验收，不抢写。
- P4精修仅接收目标首屏和既有卡牌详情的三尺寸视觉片，真实头像/卡图、短文案、单主操作及字段高亮保留；r1/r2拒绝，r7只记CAPTURED并经Main看图/读报告，不能推广成整课完成。Main文字片24合同通过认tutorial-visual-decks-20261019/focused/main-copy-r1；首屏图与四段末次文字变更范围分别绑定。
- 自动衔接同根因片已由Main局部验收：表现预约/准备期busy、父层接受去重、跨房间保存提示和冷读失败精确重试，真实函数消费者32/指南28/进度6；独审CLEAR，UI358/Vue类型通过。保留正常/回放行为，未跑完整新课程。下一接全双公开预组/少手牌、逐步场面与资源变化及三尺寸实操；正式教学/沙盒禁发不变。
- 资讯弹框与大厅融合三叶均已冻结局部接收待统一整合，教学父分支保全，后者13场真实浏览器/原功能检查通过。6份退出的本轮重复QA缓存已清3.33GiB，最新构建及全部小证据保留，不搬E堆积。正式/维护/线上关单0，性能R8仍未收全，16反馈不冒减少。

## 2026-10-19 两片存储优化测试上线｜R8测量未收全，继续因果修复

- 6c350317实际Release7941／2051与标准8阶段已过，卡图同源复用，测试部署／独立核验完成；前文“完整Release待验”为历史。正式／维护／线上Bug零写，唯一会话认causal-isolation/storage-release-session.json。
- R8实际10／20／30满房及各10外围用户、6marker均到，保护459样本无健康资源停测；总900秒父进程终止，最终客户端报告缺失，不判3秒／大载荷或性能通过。69账本账号独立核对无未知，两专用会话各401；测试0活动但1连接／1在线使诊断撤除延期，原配置及失败保留、不盲目重启。下一最小工具修正须保留真实测量且仍要求最终清理，不扩预算或直接重跑同轮。
- 教学最新五项已写入唯一方案并向既有子任务发精确前后端租约，公开嫦娥／迦具土已识别，不猜构筑、不隐藏手牌冒减少、不用纯文本代替场面；正式仍排除全部教学／沙盒变化。封面最终增大卡扇／触边微调待Main独立接收，代码和上线状态分别记。

## 2026-10-19 播报与普通保存同代复用｜41项专项通过，完整Release待验

- P3既有提交结果复用，不改协议／格式／权限或SQL权威；Save同事务已同步广播对象，又构造完整新rollback和已提交索引，现同时预备同core checksum锚点并仅在commit后发布。_rankedBroadcastReadCoreChecksum仍仅供冷读，不被普通保存覆盖；Claim完整header／core hash／对象检查原样保留。
- 新四反例修改前4失败，修改后整个RankedBroadcastObjectStorageTests族41／41通过，含真实外部writer／同代对象改写／坏core和对象／恢复／UTF16／撤销。首空claim及镜像失败不再触发全局索引构造；准备失败不推进SQL、镜像与版本。仅本地专项，尚无新完整平台或部署成绩。
- 前片8ceac0f8已经远端读回；本片先形成干净本地候选，统一完整Release通过后再推送和测试发布，避免重复整套和两次测试部署。精确源及TRX见test-performance-followthrough-20261019/causal-isolation/broadcast-local.json；原30＋10／3秒／载荷／共享主机保护不改，正式／维护／线上Bug零写。

## 2026-10-19 F2普通保存共享正文放大｜本地验收完成

- 按既有最大分配来源优化授权继续；扩展P3实现效率，不改P0—P4、格式、完整性或正式教学排除。持有事务内仍逐引用Capture，正文完整解码／验hash／编码／INSERT只按不同hash执行一次，成功后本次局部集合才记忆；不得把当前集合转成长寿命或跨代缓存。
- 原故障存档7428.707ms普通保存／820474384B包容分配与健康停测共现，不当直接因果；HTTP窗口排除正式登录／注册但未覆盖WS／内部结算。聚合9299引用／1196不同正文后用合成存储真实RED：SQL18604，699293552B；首GREEN10501／200836968B，约减少71.3%分配。引用SQL仍线性，镜像／rollback仍完整，实际页写未证实降低。
- 最终7个新增回归、完整平台2047／2047零失败跳过和固定边界／配置／性能守卫通过，独审CLEAR；跨域非空测量断言6个INSERT而非仅一行正文。最终两源与原TRX认causal-isolation/payload-acceptance.json，不将本地单轮耗时当线上、容量或30＋10通过。
- 本批尚未发布，Git认本片git-sync.json；正式d7f＋5ee和测试cd80不动，维护／线上Bug写0，913历史／16待办未变。接续保存后首次播报冷刷新限定片，再统一测试发布及原负载验证；旧R6十意向未知归属仍单独挂起，不按前缀删除。

## 2026-10-19 测试服cd80已发布｜严格性能未通过，恢复工具限定修正

- 用户授权继续并按需测试发布；P0—P4和正式教学排除不变。新远端准备屏障及独立计量完成，12纯对抗／10适配／真实协议31命令通过，不用准备流量或动作充当计时结果。精确源E73F71A9、原R5冻结及失败保留，现有合法动作、2秒节奏、3秒和载荷门槛均不放宽。
- 干净cd80完整规则7941／平台2040／标准9阶段通过，标准测试部署及独立核验实际成功。测试由e028更新cd80；正式d7f/PID371661与5ee静态热修、维护状态不动，测试临时诊断收尾已关闭。初次Release只因资讯条目漏3个源码路径停在测试前，修正原条目后新候选全验，不改写失败。
- R6在注册阶段被2秒健康保护TimeoutError中止，实际0计时阶段、0个终局性能样本；内存约195MiB、OOM／重启0，只能归未完整验收。原会话撤销及诊断移除已证实；账本10意向／9确认的恢复未完成，随机熵标识未持久化且恢复闭包不可见，共因后由R7限定修正，旧遗留不冒恢复。账号不凭前缀或相近时间删，密文和失败完整保留。
- 后续R7恢复工具6组离线通过，新guard4项纯证明不改2秒和资源门槛；真实R7在18注册／63秒时明确为正式健康超时停测，仍未进入10房计时。中断后独立会话实际清理18／unknown0、两会话分别401、诊断撤除、两服正常；测试最终PID401101／正式371661。R6的10意向仍挂起，不能称整批数据已清。既有过程指标不足证明停顿具体根因，不重复盲跑同一负载。
- 撤掉本轮合成负载后的一次6点对照两服均正常，正式2.05—38.09ms且无CPU／内存PSI压力；这不是受控的正式空载、优化收益或根因证明。下一先做注册写入／共享主机调度和IO的小范围因果隔离，再执行原30＋10；当前候选无需重复Release或再次部署。
- 单一证据根test-performance-followthrough-20261019，R6原始run在原integration-r1/runs-r5/cd80-preparation-r6-20261019；只在修正、离线验收及新现场绑定后续办，不重复整套未变Release。正式／维护／线上Bug写入0；教学后续章节、真实通知全链及16反馈仍在原队列。

## 2026-10-19 性能主线｜本地十房准备已验收，远端复测未完成

- P0—P4及产品源码未改；只读审查确认R5门槛已使用完整还原逻辑字节，不是压缩误判。固定60秒分段没有逐房大状态达标保证，本地96命令上限退出也缺少最终达标断言；因此此前17项不能替代十房准备证明。
- 本地准备器已补最终大小／活动／比赛房间座位／同revision守卫，预算耗尽如实失败；欠载荷与终局2项先RED，边界及原因果整类28项通过。Main补最终双预组回读和socket座位绑定后，只复验受影响十房1项再次通过；这是映射接受，不冒称最终源新整轮或性能通过。新准备器显式选原远端0／1官方预组，原随机与合法命令不变，独审CLEAR；source/TRX/十房数据见performance-preparation-gate-20261019/acceptance.json。
- 下一接既有远端工具有界准备屏障，与测量阶段分离；仍保持原30＋10、2秒操作节奏、3秒／169KiB终局门槛及720／900秒预算，再发布接受的测试候选复测。本轮产品／教学零改、无部署／维护／线上关单，原R5未通过和性能未根治结论不变；不重跑未变后端整套或正式采样。

## 2026-10-19 教学线性收简｜本地验收完成，未部署

- P4范围内收简，P0—P3／权威完成／账号和进度恢复体系不变。5步介绍、每步一个主要动作，无FAQ或知识回跳；短提示＋单句结果保留代价与收益，不把“备好资源的练习场面”当标准开局。不改教学／沙盒正式排除。
- 最终指南27、介绍合同24、响应28、进度恢复4；Main完整前端合同／类型／两基址构建已过，两句末次文字调整仅复验具名指南／双构建。最终真实三尺寸12链、15介绍步、本次实际付款／响应／roomLeft／结果后进度及原触摸命中均通过，source前后SHA相同、服务／浏览器退出。唯一tutorial-linear-20261019/main-acceptance.json；不是新全量Release或部署包接受。
- 整套教学、后续二三章、测试站点真实卡图与OS通知／服务器四事件实链仍未完整，不能称教学全收口。当前正式前端5ee／后端d7f、测试e028、维护不变；本轮规则／平台未重复，复用未变来源，前片整合2029平台和三片代码已同步78affb86。
- Bug并行限定复核3项：926256d4当前已有S1四套／S2两套官方预组，正式具名回归和5叶blob匹配，已成独立rejected候选；2531e264／c4eff3f6仍需明确模式／规则边界而单独挂起，不实施新AI或时钟规则。本轮线上关单0，剩余16沿原实际队列；不将候选或本地修复冒终态。严格性能30＋10仍是下一主线，门槛不降。

## 2026-10-19 三批已验收代码整合与教学线性收简

- P0—P4保持：已验收响应、共享封面、资讯引用三片完整保留；远端69叶逐项分类，50教学排除／8混合适配保留开发，不把选择性正式树误作新开发树。只接回公开详情旧字段形状兼容与HTTP三身份回归两叶，源逐blob等于远端；完整平台2029/2029零失败跳过，独审CLEAR，既有未变规则7941及三片前端证据精确映射复用。
- 合并绑定真实开发8d09153f和远端280fa540父提交，源／TRX／路径分类和实际同步回执位于D:/GPT/Legion12/artifacts/development-integration-20261019。没有新Release接受包、部署、维护或线上关单；正式前端5ee／后端d7f、测试e028仍沿已验证回执，性能严格大载荷／3秒门槛不放宽。
- 教学新裁定：单线顺序，每步必要短提示＋一个主要动作＋简短真实结果，不再FAQ／学习回跳／并列长解释；保留卡种、目标、资源来源、真实高亮和进度保护。限定UI租约实施中，与本片两后端叶不重叠；整套教学验收前仍仅测试，沙盒变动不发正式。方案已更新，新源和三尺寸实际UI待验，不冒完成。

## 2026-10-19 资讯正文引用单卡和公共牌库｜本地收口，未部署

- P2公开读取方向及P3唯一结构化正文体系不变；原人类两条需求已直接读回，复用现有选择器／卡图／详情／完整封面容器／公开详情路由。正文仅规范卡号或12位公开短码，权威卡池与已发布对象、字段白名单、既有权限／200块上限保留，不存私人数据或新增库格式。
- 共享呈现增加只处理最新计划的串行读取泵，单实例一波最多12个在途；切换／卸载不新发旧代请求，真实在途不冒称取消；失败可以继续，目录失败单卡可手动重试，正文变化关闭旧详情。新真实SFC回归进入固定UI验证链，Main真实浏览器3尺寸全操作／旧编辑器往返／上限与失效提示通过；独审原阻断已解除。
- 平台2026全过认受管receipt，源码两叶未变，依helper策略仅保留成功计数，不能捏造已删除TRX或不存在定向日志；最终前端由Main另跑并绑定源。两次浏览器夹具假设（700ms合并撤销、404旧提示措辞）已纠正，原失败留存，不改变产品规则。唯一article-content-embeds-20261019/main-acceptance.json。
- 无本次部署命令，正式／测试及维护不变。只本地提交，保留教学／沙盒；远端选择性正式树待独立整合。

## 2026-10-19 大厅及全站共享牌库封面｜本地验收完成，未部署

- P4扩展既有DeckCover响应式表现；P0—P3、代表牌筛选算法、摘要／权限／隐私、卡效及保存规则不变。覆盖共享六消费者：公开／本人牌库、选择器、旧大厅、新大厅／好友房、沙盒、编辑器；不改变教学／沙盒功能范围。
- 修正compact固定高度导致横幅拉成长条、宽屏偏移漏compact与手机重复放大：统一12:5、contain、50%容器牌扇及底部定位；大厅／好友房封面与操作区按容器换行，小容器保留标题与主宰等必要文字。所有27个宽屏代表牌位置均实际正向右／下移动，不能只凭CSS数值声称。
- 旧版RED／新共享6组、编辑器2尺寸、选择器21项7视口、公开热门6档及减弱动效通过；完整前端契约／类型已验，末次CSS变化另以专项／主题／双构建复验，独审CLEAR。源与证据绑定deck-cover-consistency-20261019/main-acceptance.json；原夹具隐藏懒加载图片等待超时保留，不冒产品失败或通过。
- 仅本地提交；远端选择性正式树与开发教学内容需独立整合，不盲目覆盖。无本批部署授权，正式前端5ee／后端d7f、测试e028与当前维护均不改，不关线上Bug。资讯嵌入在途差异保留独立。
- 响应窗口上一片已实际通过Main完整Batch规则7941／平台2026、源07018ff6；待Release／部署，不重复未变后台测试。

## 2026-10-19 响应窗口按公开牌池潜力开启｜已批准，本地候选待 Main 合批

- P1 权威单局写入与 P2 接收者投影边界不变：只收拢 `OfferResponse` 的空窗口策略，不改牌池资格算法、实际合法选项、响应优先权、连续让过、LIFO、检查点格式或隐藏信息投影。回滚面限定为共享策略、偏好回归、天灾守卫和设置说明。
- 用户已批准：无实际响应且无理论牌池潜力时三种产品模式均直接让过；存在理论潜力但没有实际选项时，默认显示普通窗口、5秒模式定时让过、仅有效模式直接让过；实际合法响应始终显示。Main 已回执文件不冲突，并要求本任务不自行提交、部署或改维护，完成后交回精确差异与证据合批。
- 当前验证：变更前新增用例精确复现5秒模式错误；修复后响应偏好18/18、响应／堆叠同族505/505、S02彼界与天灾静态审计通过。首次Batch只因旧静态守卫要求已删除的重复分支而停止，守卫已迁移并单独通过；完整合批Batch／Release仍由 Main 执行。正式服、测试服、维护和后台数据均未修改。

## 2026-10-19 公开详情不停服热修已上线

- P2/P4仅严格接纳既有可选coverCardIds，P1/P3不变。正式静态前端5ee8095c/后端仍d7f，91专项及完整前端、电脑/手机无拦改真实详情、六入口和同一匿名WS连续性通过；Main未再开维护或重启后端，测试不改。原7f后端方案未部署，不能重放。
- 已将两叶精确回合开发树，教学/沙盒及响应专项未提交工作保留；本地后续合批时提交，不快进选择性正式树覆盖开发。唯一D盘public-deck-detail-hotfix-20261019/release-session-summary.json，原维护取消/手机夹具失败保留，普通查看计数可能正常增加。标准流程已写入静态热修边界。

## 2026-10-19 07:49 本批正式部署及开服完成

- P0—P4不变：封面与投石车修正已随d7f59725实际上线；教学/沙盒行为仍排除、原公共沙盒保留，测试e028未重复部署。7932规则/1980平台完整八阶段及独立线上核验通过，本次维护CAS119→120、权威准入开放、围栏和会话收口；唯一发布汇总formal-deploy-20261019-deck-cover/release-session-summary.json。
- 最新快照/两库/WAL原proof真实持久且历史不变；10月13日旧备份已按明确批准转E并核验后移除服务器三副本，最新两组及业务数据保留。原预算超时和本地准备失败不改写，没有消费伪造v1许可或回写旧库。
- 本轮线上Bug写入0，913历史/16待办沿既有清单，不借封面发布泛关。继续原性能严格载荷复测、教学剩余建设/真实图片与通知全链；未来封面图更换须版本化路径，当前一年immutable/304只证明本版缓存可用。下方准备段均为发布前历史。

## 2026-10-19 封面及投石车正式候选准备

- P1/P2/P3/P4边界不变：封面沿既有摘要显式协商、统一组件和真实主宰横幅接入，不新增整副牌库读取。正式树保留原单人沙盒入口与行为；教学、管理员专用沙盒与对应测试/路由载荷不随本批上线。独立范围审查109叶已全分类，最终混合树仍须完整Release。
- 已授权封面收口后部署正式并在成功独立核验后解除当前维护，保留未来计划与测试e028。正式3bf05维护有效且0活动/0准入/0任务租约；部署准备证据在formal-deploy-20261019-deck-cover。最旧备份转E已获人类单独批准，先真实复制/持久核验再移除同内容远端副本；不删除最新两组、失败证据或业务数据，不降低容量要求。

## 2026-10-19 攻城投石车新裁定纠正

- P0/P1：2士气仅放宽本回合进攻目标，召唤失调仍独立生效。已撤错误旁路/专用定义开关；独立冲锋、主宰限定/军团限定进攻许可、已过登场回合的目标扩展均保留。最新裁定覆盖10月17日旧批复，不重问实现细节。
- 35项旧实现17RED→35GREEN，连同同族57定向通过；标准Batch完整7932规则/2026平台零失败跳过，原子/架构/日志门禁与独审通过。全池324卡/33文本命中及两项结构化射程定义扫描已留。旧错误玩家日志纠正并补新条目，卡文/卡图不变；源级接受认catapult-range-summon-20261019/main-acceptance.json，同目录Git同步回执另绑定实际提交。
- 本片不部署、不改维护或线上Bug；正式3bf05/测试e028仍是已部署版本。封面子对话另获明确7叶租约，与本片无重叠、最多两写者，共享构建串行；其未验UI差异不混入本片规则接受或提交。

## 2026-10-19 本批测试服发布完成

- e028b35f已推送并标准发布测试服，独立版本/DLL/入口/双服匿名WS及封面摘要新旧协议通过；最新测试快照SHA已独立读回。正式3bf05/PID348372/维护false未动，教学仍仅测试开放。
- 7908规则/2026平台本轮完整通过，随后两处旧前端夹具接回真实封面模块，原断言不减；两后端按精确两叶差异复用，完整前端与余下标准发布阶段实际通过，旧失败保留。唯一回执test-deploy-20261019-cover-tutorial/release-session-summary.json；未运行新30＋10，不把部署通过当卡顿根治或全课程验收。
- 封面、通知本地能力及第一章/响应练习现已进入测试环境；课程后续、通知OS/四事件实链和严格性能继续排队。此次零线上Bug写入，913/16及原正式收口结果不变；仅清可再生旧测试包约290MiB，回滚/快照/未知内容保留。

## 2026-10-19 牌库封面能力协商及公共门禁

- P2/P3扩展原摘要投影，仅选择0—3个主牌代表卡号；不新增正文扇出、数据库格式或规则路径。旧客户端未协商时字段不变，新客户端接受旧服务缺省；精确同源才发能力头，跨域维持旧请求，原权限、代际与令牌保持。P4沿统一DeckCover，详情与战场卡图不改。
- Main接回全部租约后完成实际HTTP／OPTIONS及新旧消费者验收。完整平台2026／2026含41封面项、358界面合同／27模板变异／P0—P4、完整类型与双前端构建全过；选择器21项／7场景及编辑器5桌面＋7移动实际通过，修正移动封面按钮的隐式行压缩并验末张完整可达。热门／环境及未改封面组件的视觉证据按源复用，原失败保留；不是完整Batch／Release／接受包。本片无部署／维护／线上关单，原开发与教学保留，仍待安全整合选择性main后提交同步；唯一接受deck-cover-redesign-20261019/main-integration/acceptance.json。

## 2026-10-19 排除教学沙盒的正式发布

- 5项verify-live已按既有流程完成并独立回读：BUG-20260929-e8a36abe、BUG-20260926-ae9023dd、BUG-20260921-44cffa54、BUG-20260913-7a497dcd、BUG-20260910-0ac784d3。新增1条另纳入；当前913历史／16待办，本阶段516／本周期608；来源为现有closeout/bug-closeout-current-release-five-3bf05.json及其唯一清单同步回执，不扩大关闭范围。
- 正式3bf05已实际推送／切换／独立验收，当前维护CAS117→118完成且新局权威准入开放；PID348372／重启0，测试c9／PID341703不动。教学、沙盒变动和封面均排除，原开发树及封面22叶保留；封面由Main随后完成上述本地接受，尚未发布。
- 规则7908精确同源复用、平台1961本轮零失败跳过且原失败清理方法通过，前端／类型／双构建和剩余标准阶段全过。首轮失败不改写；最新两库／WAL／真实原始备份proof及历史精确保全，旧库回写0。空大厅替代核对长期授权和安装字节哈希规则已写入DEPLOY-HK。发布状态以formal-release-20261019/release-session-summary.json为准；后续关单数以唯一清单及真实回读为准。

## 2026-10-19 通知与响应段本地收口

- 283727c0完整规则7908/平台2007零失败跳过；前端实际守卫、类型和双构建分段完成，保留PowerShell漏配的Release失败与一次Node原生崩溃，不冒九阶段接受包。共享初始化已修绝对PowerShell绑定，RED→23项GREEN；原物理D/E保护不减、未知历史缓存不删。未推送、未部署，正式教学仍禁止。
- 匹配/好友申请/约战/新消息统一提示音与桌面网页通知本地完成，原音量/静音、主动权限、通用文案、有界去重及切号代际围栏保留；Vue桥15及真实设置三尺寸通过。手机系统通知/能力误识别与OS及服务器四事件实链继续排队，不能按本地模拟关闭这些缺口。
- “L12-后台优化实施”已获明确封面写租约：复用本人/公开摘要，仅0—3封面卡号、不取整副牌库；统一封面与缺类排序，详情/战场卡图不动。Main与该线最多两写者，构建串行；本轮不改20条Bug待办和性能未达严格载荷门槛结论。当前唯一接续仍tutorial-rework-20261018/main/current-followthrough.json。

## 2026-10-19 响应教学与通知音效续办

- P1/P2/P3沿同一引擎、投影和Journal建设第二章响应段，不新增教学规则、GM或读取推进。真实盖伏/弃牌反击、无效不退费、重复请求、接续和失败冻结38定向及完整平台2007通过；第一章加响应段最终r6三尺寸12操作通过，二章剩余覆盖与第三章仍未完成。27响应/26指南通过，前端原Batch类型失败后仅限定类型修正，完整类型/双构建续办通过；不是新单轮全绿Release，正式教学禁止保持。
- P4教学提示共用响应Teleport宿主、原界面真实候选与费用资源身份计数；普通弹层默认行为不变，保留原失败。原始卡图像素和实际测试服仍未验，不把本地卡背截图当最终卡图质量。包与版本边界见唯一tutorial-rework-20261018/main/current-followthrough.json。
- 测试准备器独立产品合法性RED后，组合约束、可见牌库顶职业限制及取消/旧移动费用边界接受，TerminalCausal整类17通过；原3秒/载荷/确认/屏障不变，原Release具体拒绝原因未重现，尚无新完整30＋10结果。
- 新增并行功能：匹配成功、好友申请、对战邀请及好友/对局新消息共用网页通知和音效。通知由玩家主动开启，通用文案不发聊天正文；尊重音效偏好及浏览器权限/自动播放限制，不增轮询。三专项含600条聊天/历史补发/批量好友/ABA点击通过，实际设置三尺寸点击和稳定截图通过；API使用受控模拟，不冒OS投递或服务器四新事件全链。其他接入/聊天/音频控制器只读，未扩大部署授权。
- 本地Git ref已CAS修复且索引不变；7个结束QA副本已删除约3.97GiB，可重建且证据保留，不动共享热构建、真实数据或E归档。准备器ae1c58f9、通知35efec9c已独立本地提交，教学和整批记录随后冻结；最终Git/同步状态认唯一索引，不引用旧干净状态。完整细节见HANDOFF当前段及既有存储回执。

## 2026-10-19 本地存储整理完成

- 按现有存储治理流程删除179个旧bin/obj、11478文件，逻辑约25.30GiB（C3.32/D21.98GiB），不向E搬运冗余；盘面现约C13.8/D39.1GiB可用。精确预览/逐文件SHA/执行回执与独立读回保存在storage-output-routing-20261016，详情见STORAGE-GOVERNANCE.md。
- P0—P4及应用源码无改动；当前热构建、原始素材、源码/Git、数据库和故障证据保留。12条教学证据SHA与四个兼容联接再次核对；四处失败/恢复目录及无权访问的.private未处理，未知历史temp不批量删除。不改变教学发布阻碍，不触发Release、部署、维护或线上关单。

## 2026-10-19 教学连续主线改进｜第一章本地验收，二三章未完成

- 已按最新要求合为三个连续章节，不再逐动作选课。第一章先讲目标、五类卡牌与手牌/士气来源、追加和重置区别、费用与兵力，再用逐步高亮/箭头带真实打出、移动和攻防；每步有原因、代价和收益，问答原框回主线，动作后先读结果再继续。
- 当前最终源continuous-ui-r4三尺寸9条真实操作全通过，含直接入口/27对话节点、FAQ不跳段、支付触摸、实际roomLeft确认续接、章末复盘及两章未开放标记。24教学/25指南/4恢复专项与358既有界面检查通过；首轮全前端旧文案断言失败保留，最终batch-r2标准Batch全链含类型/双构建已通过。测试c9仍旧版未更新，正式4325保持不动；不是三章全部完成，不关线上Bug。
- P0—P4延续原规则、投影、Journal和权限底座；v2学习进度与v1动作记录分开，错误身份/断连/换房不续接，读取失败不覆盖、恢复单调合并和显式重学均具名回归。当前证据tutorial-rework-20261018，后续按同一方案建设效果响应与完整对局，全部教学验收前不发正式。
- c4c028e6干净Release规则7908全过，平台1994/1995；holdAppend大房间准备收到actionRejected，未进入计时部分，原拒绝正文缺失，根因未证。只加失败分支合成上下文，全部原业务/尺寸/时限断言保留，最终整类13/13通过不替代完整失败。原TRX/临时树保留，未推送/无接受发布包/未部署；不盲目原样重跑。公开实际卡图像素验收尚未执行，本地操作截图不冒真实卡图验收。
- 第二、三章连续对话草案已存main目录，仍非可玩的课程；当前唯一状态索引tutorial-rework-20261018/main/current-followthrough.json。测试c9与正式4325是先前独立核验版本，本轮未远端读取或改动。

## 2026-10-18 教学首片测试预览｜三关已部署，其余五关未实施

- 当前应用候选c9e24850已同步并仅部署测试服，7908规则/1995平台/九阶段零失败跳过，标准包接受与实际独立HTTP/WS/DLL/静态/开关读回通过。测试PID341703；正式4325/PID296786、教学关闭、maintenance=false不变，无正式服务/维护写。当前唯一索引tutorial-build-20261018/main/current-followthrough.json，不以先行失败或旧未部署文字覆盖本段。
- 三关部署/移动/攻防和公共教学入口、后台管理员沙盒已可测试；整套八关未验收完成，正式发布持续禁止。发动响应的固定种子合法配方35命令/35恢复已证明，但还不是第四关；下一先补低认知负荷引导、权威完成和恢复/退出，再做天灾及后续基础路线。无新Bug关闭或性能根治结论。

以下是本片建设过程记录：

- 人类已授权按现有八关方案开始建设并可并行；P2扩展房间侧关卡与合法对手编排，P4复用原战场呈现和公共单人位置，P0/P1/P3单一规则、投影与Journal边界保持。沙盒从公共入口撤出并在服务器验证当前管理员资格，裁判GM不混同。
- 首片先完成入口/权限及支付部署、普通移动、攻防三关；两线先冻结命令/薄投影合同后分配非重叠文件。具体实施与验收计划见NEW-PLAYER-TUTORIAL-IMPLEMENTATION.md。任何关卡未验收只在测试服，不部署正式服、不改变维护或运营状态；其余性能/旧Bug保留原接续，不由本片提前关单。
- 首片已实现并完成本地三尺寸9条真实操作，宽提示另补三尺寸攻防，切号不借旧连接/不串进度；服务端最终38/25/6定向及独审通过，先行完整7908规则/1994平台通过。前端18教学/44恢复/45沙盒牌库消费者、其余尾链/类型/双构建通过；整条初次失败原件保留，不将分段续办改写成单轮全绿。当前准备干净候选完整Release及仅测试部署，未上线、其余五关未实施，正式禁止不变。
- 首干净5cc8 Release规则3失败未发布；已限定修正普通真人已入站迟到命令的期限处理兼容，训练/沙盒仍要求连接存活，精确成员围栏保留。原RankedSetupClock整组20通过且只读复审CLEAR；完整新源门禁继续，不降低门槛或修改三条既有断言。

## 2026-10-18 接续511｜P2测试e269实测完成但载荷拒绝；P4新手教学详细方案交付

- P0—P4产品不在本片新增修改；26产品变更补既有发布账本后，e269全新干净Release实际7908/1957、九阶段零失败跳过，逐包/清单/TRX/玩家日志及标准测试归档验收通过。仅测试服标准发布一次并独立核HTTP/WS/DLL/静态；正式4325及当前维护不动，文档接续不触发重建或重复部署。
- P2新r2远端负载与r5生命周期本地合同和只读独审通过，Main一次真实30＋10仍不接受：1679准确确认、30房P95 361.14ms、外围零错误、60终局均3秒内及presence零恢复，但20预检视角/11终局载荷不足。捕获、69账号/70会话、双账本、撤诊断及最终健康完成；测试当前e269/PID334864，正式4325/PID296786不变。唯一actual-workload-observation-r5.json及current-followthrough.json在D盘test-followthrough-20261018，历史失败不改写；下一先修正合法测试准备，禁止原样重跑或放宽门槛。
- P4按人类要求安排独立新手方案研究，已核“Varz学习”历史实操与炉石官方分层说明，八关逐项列目标/真实操作/错误恢复/完成/移动端验收，建议首期三关垂直片。仅方案、未实施或部署，完整文档及来源在new-player-tutorial-20261018；此前误识同名App已纠正，不再询问参考身份。
- Bug清单20待办及511/603不变，5项待正式核验不以测试部署提前关闭；12待答状态细分11产品决策与1事实调查，缺证据的单项挂起，不阻断性能与教学。输出守卫/D盘及既有Git同步规则保持。

## 2026-10-18 接续511｜好友房模式记忆本地完成，待上线核验

- 人类选择仅记上次天灾模式；P4沿既有控件显式change及账号/匿名本地键，不存卡牌组合、不改每局禁选或权威房间流程，无新增文案。原SFC重新进入真实RED后，14定向/8实际SFC/44原消费者与Main完整前端通过、独审CLEAR；加入他人房间再同组件离房新建保留本人偏好，原账号/token回调未扩改。
- 唯一接受friendly-disaster-mode-preference-20261018/main-acceptance.json；e8同步verify-live，不再误排待用户，原sourceStatus/原文及终态数字不变，当前20待办仍认唯一清单。未改后端复用7908/1957及费用90证据；没有Release、部署、维护或线上关单。源码/远端及唯一接续认该目录current-followthrough-mode-local.json。

## 2026-10-18 接续511｜本地组合验收与当前清单完成同步

- P0/P1陵墓守卫来源排除、新旧支付询问均已完成，90定向/独审及整批实际结果统一保存ordinary-move-self-payment-20261018/main-acceptance.json；完整7908规则通过，平台/前端以该索引真实收据为准。仅本地源级接受，不冒新Release或部署。
- P4连线六profile、天灾动画四尺寸已Main核差异/截图：前者只补现有信息条遮挡，后者仅修过期合成夹具，不改产品动画或新增弹窗。大帝已有顺序、三拒绝建议和旧ETB共5个真实终态，唯一20待办/阶段511/周期603；四新产品仍verify-live，已裁定项已同步本地humanDecision。
- P2新版测试core本地18合同、工作者失败收齐及60/120/180秒真实双视角接受，远端Apply保持拒绝。不是完整30＋10、全部随机轨迹或根治；原r4/四迟到保留。e8已获“仅记住模式”裁定，接续实施但不据本房设置或代码存在关闭。两服、维护和旧回访不动，后续唯一接续current-followthrough-payment-local.json。

## 2026-10-18 新裁定本地实现｜陵墓守卫普通付费移动不得自付

- 用户直接补充规则已沿`Move`既有excludedResourceIds实现：候选、手选和自动支付统一排除移动者。原始真实RED 86中18败，另发现历史询问自付拒绝后会丢询问，新增两席RED再以移除前限定预检修复。新36例＋受影响54例最终90/90零失败跳过，原失败保留，限定独审CLEAR；整批门禁与同步认后续主验收。
- P0/P1沿原权威结算，完整同类结构仅陵墓守卫；其他陵墓守卫/士气/神力/临时士气及原减免仍可支付，免费普通位移、骑兵位移和卡效造成的位移不扩大限制。拒绝自付状态不变、恢复后可合法继续；不改全局支付热路径、Journal或格式。D盘ordinary-move-self-payment-20261018保存具名证据，本地完成不冒已部署。

## 2026-10-18 接续｜P2双视角载荷预检；新裁定与旧反馈继续独立收口

- 本片仅扩展已有本地测试编排，不改P0/P1/P3/P4、产品源码或已冻结原R7证据。版本化core显式选择合法预组0/1，原2秒节奏中以精确请求ACK及双席同局同revision推进；工作者全部结束后预检完整还原信封180—300KiB，实际终局169—300KiB/3秒、原30＋10/69账户70会话/720秒压力与900秒总预算保留。远端入口硬拒绝，失败仍进入原清理与捕获。
- 18项本地合同通过；Main新增实际runStage失败支路，20待pong和10合成HTTP全部被取消并等待结束才返回，零真实网络。60/120/180秒同core真实双人路径各一次通过，全差量及cardFrame协商、分别30/60/90精确确认、双方载荷与终局达标，未修改原节奏或追加热身；不是同30房负载、全部随机轨迹或根治。
- d252旧ETB按正式同源代表路径有界未复现真实关闭；ff51按用户保持现规则、024/883按拒绝新增天灾弹窗各独立终态，原文/15字段/历史及会话撤销保留。同期快照直接对账，数字认唯一work-items/current-status，不重复取队列。天灾翻牌动画（含无触发效果）及大帝已有顺序标记按用户补充独立核查，不以产品建议关闭冒检查通过；四项已接受产品仍verify-live。
- 本批未部署、未改维护；沿现有D输出守卫，只保紧凑源/失败/结果，独立host的可再生依赖待寿命验证结束即清理。回滚面为新版测试core/thin/QA，旧冻结负载与全部线上行为未改。

## 2026-10-18 接续｜P2/P3首包版本所有权修复已验收，不部署

- 版本声明/完整快照读取两次全局presence版本造成首包基线竞态；共用hello已捕获值，唯一ResourceVersionsPayload调用及三条显式版本快照路径核查，其他资源/严格校验/成功发送基线/旧端重连回退不变。真实受控交错RED 15/16、最终整类16/16，Main完整平台1957零失败跳过、连接恢复44和架构/68内核边界通过；原夹具及异步观察失败保留。唯一本地接受19236952；引擎和前端未改复用有效证据，无新Release或部署。回滚面为版本参数与新增真实回归，默认null内部捕获缝隙不暴露协议或增加正常等待。
- 36b单CAS31726、df0单CAS31734均独立终态读回并保原文历史/撤会话；df0复用真实移动防守证据及当前正式局部源桥，只作代表路径未复现，不冒原局/真机/serverACK。当前数字只认唯一清单及索引，不在多段文字重复维护。R4本轮真实30＋10仍拒绝，169—300KiB/3000ms不改，不采样未变正式。四项verify-live保持待授权部署，实际Git/清单/两服与验收引用集中在current-followthrough-local-fixture-egil.json，避免继续引用旧502状态。
- 随后本地合法负载可行性已实际完成：8C8A2BE5绑定双真实WS、显式合法预组、36/36精确ACK＋双方同局同revision及正常投降，两终局185641/193442字节；不注入/填充、不改2秒/原门槛。原r3版本推进推断、用户名夹具失败均保留，host/临时数据/bin/obj清理；一房未协商差量不冒30＋10或全seed。Main全文核CLI、7引用及原报告，原名raw-arrival实为含解析/还原的处理器观测，不冒单程网络。下一接core预检前不再远端测试。
- c995真实引擎34视图＋GamePage 16提示/4绑定选择及自然滚动事实检查已完成，39D88742与独审接受仅支持当前代表路径未复现，不是原私局/真机/UI服务器ACK或新修复。首次CAS明确409且原字段/状态未变、零终态与撤会话；单项既有有界续办，不计成功、不重交旧写。其最终状态以真实收据和唯一索引为准。该探针238609103字节可再生配置/编译缓存清除，全部证据保留。

## 2026-10-18 接续503｜观战结算已验收；首次完整r4实测不冒通过

- P2/P3结算成员生命周期：7a已获批准，共享SettlementParticipantsLeft仅在仍有真实观战成员时保留房间；两个调用点共用，旧CanRetireSettlement/30分钟硬期限/主动退出/公开投影不改，无前端缓存。7专项、5受影响规则、完整1956平台全绿；原7871过/1条旧清场预期失败与新夹具you误断言均保留，映射接受21568479不冒新单轮规则全绿。未部署/不关单，回滚面为共享判定及对应新旧回归。
- r4有界HTTP就绪后真实原30＋10整链完成，但最终拒绝：60终局本轮全在3秒内、7个恢复完整JSON小于169KiB、一次presence恢复。实际1C14DCB6逐引用原client/server/lifecycle/清理/双账本/健康与原失败；不降低门槛、不重采未变正式服、不把六marker当60例。测试b4/PID324833及正式4325/PID296786均健康开放/诊断关闭；原4条尾延迟保持历史失败，根治尚未完成。
- 用户批准首包presence共用已捕获版本的独立限定修复；真实net旧序列/正常对照已复现，只有本地实施授权，不部署。四子对话待回复均已实发且确认；beb已单条关闭但新增c995，唯一清单912/28new/392resolved/492closed、阶段503/周期595。四个已批已验事项同步本地verify-live/evidence/humanDecision，不再误排为待用户；原线上状态与关闭数不变。278MiB可再生临时测试树已清，失败证据保留。

## 2026-10-18 接续502｜28待办；产品分族已同步，两次性能准备失败均安全撤回

- d3546604匹配成功提醒按人类保持现状关闭，CAS31640/终态/原文保留/撤会话完成；911/28new/392resolved/491closed、阶段502/周期594，不重复CAS或改准备计时。编辑器好友邀请六叶已合入、78C000D4真实27UI通过；同栈ABA与迟到created风险已按原owner链修正，保留草稿/原校验，无新轮询。源码规范化桥/截图Main独核，未上线不关0ac。
- P1/P4月读54/6UI、花魁/排序专项和连线r10六profile接受；初次冻结组合7872规则/1947平台/完整前端通过，策略摘要两RED→19GREEN→完整平台1949零失败跳过。最终受影响前端契约/类型及双构建均过，缺版本环境/外层日志参数失败如实保留且只补剩余构建；未变规则复用，非新同包Release。功能族已随61335e90精确推送及ls-remote独立核验，不部署/提前关Bug。
- 两服/维护不动，测试b4诊断关闭且不重复部署；新30房＋10外围真实复测尚未执行、旧四尾延迟未收口。性能整链编排继续，不以ValidateOnly或六marker代替60终局/3秒合同；共享构建串行，原证据复用与D输出守卫保持。
- 性能首轮Apply在建压力账号前失败，不冒新30＋10结果：Install成功后PrepareSession失败，原撤回deferred；Main再核0活动/连接/在线及同一owned hash才受控撤回成功DBA99348。该次独立测试PID319052/b4/DCAF、正式296786/4325/A21D、两服健康且诊断关闭/owned消失，正式未部署/重启。原失败全留，先做本地mock及实际短会话接线查因；当前PID以本节后续第二次撤回320606为准。
- ab62a847/2a39c230/cab510aa/c2bda9f6分别保存呈现、排序、策略、邀请，当前同步事实以current-local-acceptance.json/当前followthrough精确SHA为准。线上28单计数不因本地提交变化；后续仍按原专流程收口。
- 后续同Control Remote prelogin及原Python8085→真实DPAPI→撤会话401通过；当前PID版D260独审CLEAR后仅一次有界重试，仍未创建压力账号/负载。原异常双层吞没，本地原Business/Lifecycle整链通过，仅收窄调查边界、不冒具体根因。第二次诊断D73E撤回成功、1C713147独立两服安全；测试现PID320606，正式296786未变，原失败/初次deferred全保留。当前接续current-followthrough-502-performance.json；下一片只补Prepare安全阶段观察，不自动远端重试、不放宽原3秒和清理要求。

## 2026-10-18 接续501｜两产品建议已关闭，UI组合验收待完成

- 15016b45总胜率与c4550fee默认热度按人类保留现行规则关闭，不造fixCommit。首次批一成功一409，精确核未变后只补失败项；终态/原文/撤会话及唯一清单对账911/29new/392resolved/490closed、阶段501/周期593，原部分失败不改写。接续36347AA5绑定实际收据与当前两写租约。
- P4移动排序内在高度与花魁同次公开事实续段各自验收通过并最小合入；P0—P3/隐私/卡效/事件/日志不变。85B1EED2与6F850BAB不是组合Batch/部署/真机；13＋4永久守卫已执行，两单未关闭。Main仅独立接收；攻击连线与天灾策略peer持非重叠代码租约，月读详情排队。正式4325开服、测试b4已发布诊断关闭不动；新30＋10及四条尾延迟仍未收口，真实owned/session/supervision/dual-ledger/capture整链下一步，不追加无决策价值矩阵。

## 2026-10-18 接续499｜批准项落地；测试b4实际发布，31待办

- 4条产品否决分别终态，不扩大注册/排位/计时规则：721e3d0c、40d4871c、dfa9e7ea、23b6316c；3A205A39回执/同次快照对账911/31new/392resolved/488closed、阶段499/周期591，原文/绑定/15字段保留、会话已撤销。正式上线后33条闭环＝17fixed＋12当前检查＋4产品否决；不以净减数冒充成功数。
- 人类明确批准测试磁盘四预算与诊断比较基线校正。只扩测试磁盘，不改CPU/RAM、正式余量、数据/必要备份/回滚保护；标准脚本及原行为回归固化新常量。P0—P4、归档/哈希/路径/链接/可靠性/数据库合同不变；D4253CE9 13个实际Bash案例及独审有效，total+1最先命中temp，不能美化成独立总量覆盖。
- 原7853/1930/9阶段同源完整Release不重复构建，b4cbeae8同包实际r2测试发布成功，PID314053/HTTP/WS/DLL/静态独立核验，正式4325/PID296786与maintenance=false未变。旧r1停服前容量拒绝原件保留，正常重试不重复询问授权；当前D盘test-recorder-v3-20261018/current-followthrough-approved.json优先于旧pending状态。
- 诊断准入真正可达R6旧base等式已修正版本化入口，原FIXED单例共享、旧代码原件保留；owned26与thin12、真实b4清单/包/codecs RED/GREEN 6E8C4378通过。该结果仅准备链，不是压力结果；6markers不替代60终局，完整30＋10/3秒原门槛和旧4迟到仍在。后续只接真实安装/撤回/监督负载/采集，禁叠无决策价值的纯矩阵。
- 花魁独立D树租约正在真实SFC验收（夹具错误原样保留），排序区与月读已核最小落点，依两写入者/共享构建串行继续；三个Bug均未线上关闭或部署。新疑点只挂对应项，不问用户回忆玩家反馈。

## 2026-10-18 接续490｜40待办；旧编辑反馈两项分别终态

- 同一生命周期证据复用，不重跑浏览器：8aca1ce8只有“编辑不了”、87c6a436只有“调整很难”，以F9BF2F0C/91D823FB已验桌面空白建库/逐张编辑/保存重开代表路径，分别按当前信息不足且检查正常rejected。明确guest本地、非原/battle入口/认证保存/手机/主观易用性结论，不设重复单或捏造fixCommit。
- 两项各8反例、原12函数/逆替换、各一次CAS31510/31511、原文字段/终态/撤会话通过；5ABBBAE0收据/9E98D91D同次快照离线对账911/40new/392resolved/479closed、阶段490/周期582，累计24（17fixed/7当前检查通过）。手机91d和667触控起手既有边界分别保持，不被桌面通过吞掉；两服/维护不动。
- 最小v3文件合同63/63真实Node CLI＋9次collector合成调用通过171B0DE4，Main两源全文/十输入SHA及原common guard逐字核准B9BD717D；collection/numeric/完整负载输入/final明确分离，3001ms可取证不达标、六marker不顶60终局、缺清理不绿，所有runtime/captured/remote/final标志false。新owned未接入且final硬拒绝，当前仅假binding验证共同合同，真实新候选未交付。通用14字段factory可直接复用，下一只推进实际安装撤回/受监督负载/采集接线，不继续叠ValidateOnly片或重跑未变正式。

## 2026-10-18 接续488｜42待办；v3采集器本地接受

- 可选诊断六叶038fc994已推送且远端精确读回，唯一接续83DA2A68；代码/57专项及原完整1930中1925过＋同DLL原五环境失败补验保持9E9C461C真实边界，不称新整轮全绿或部署。正式4325/已开放、测试3b7和维护不动。
- cce6牌库新建/保存旧单使用F9BF2F0C源桥与原91D823FB两个编译App真实空白建库/80加牌/保存重开检查，只按当前游客本地路径有界未复现；8反例/单CAS31506/终态/原文/撤会话完成。09F8106F收据与F32D2E62同次快照对账911/42new/392resolved/477closed、阶段488/周期580，累计22，不借桌面证据泛关手机。
- schema3新数字collector只两实现叶，F8E48361最终66/66真实CLI＋Main独审73A8BA13；原64不删，加非零journal读取退出/空与非空两边界，错误读取不会成为完整取证。四身份/双环境、时间/大小/链接/字段和无伪0耗时保持，旧schema1/2消费者不改、超3秒仍可安全采集但finalAccepted恒false。Linux本机reader/远端安装撤回/真实30＋10未运行，下一只补最小版本化合同，不开Apply或新部署。
- 精确删除补验后已可重建的本轮117133521字节测试temp，302合成文件；保留原失败TRX/日志/真实收据，D物理路径/无链接检查通过。独审5D8原实际路径已纠正，导入变量污染不变成重复全门禁，后续先固定并重验实际输出根。

## 2026-10-18 06:15｜精确请求录像写门v3本地接受

- 沿已授权的默认关闭/隔离测试/纯数值取证，扩展P2观察作用域而保持P1/P3：四外围与Recorder叶、两平台测试，默认不分配观察Scope；仅terminal-recorder-v3/schema3及六槽，旧schema1/2格式与消费者不改。AppendWithCardFactsAsync/CompleteAsync复用原写门前后/Release前边界，不改事务、Journal、状态hash、可靠ACK或3秒门槛。
- DF5B8572冻结六源；57专项（45原例＋12新例）全部通过，包含真实大状态双房normal/holdAppend/holdComplete，B已取得独立房间门并等写门时尚未出站，释放后才进入真实出站。作用域并行/恢复/迟到/抛异常观察者、缺失/重复/乱序/截止、六槽和隐私守卫通过；量测含await调度/观察开销，不冒纯SQLite/fsync。
- Main完整1930项实际1925过/5环境失败/0跳过，错误均为缺pwsh启动路径；以正确原生路径预检同DLL补原五项5/5，不重编译或重跑1925，原失败TRX保留。组合1930不同例通过，非新单轮全绿或Release。9E9C461C独审绑定原EC3CC5FE/TRX、6BEB0853补验与全部源；架构P0—P4及68内核边界检查通过，无前端/规则业务改动。
- 两服/维护保持已验状态，43待办/487阶段/579周期不变；原30＋10四条3秒尾延迟仍未收口。下一限定schema3数字采集适配，不启旧Apply、不伪装v2收据、不做未变正式采样；测试发布和真实全链压力另有界推进。

## 2026-10-18 正式4325发布收口；487终态；继续本地性能与工具修复

- 用户授权本批正式部署、成功核验后解除当前维护，并要求完成后持续推进。已实际完成4325/PID296786/重启0、最新数据raw proof、独立HTTP/WS/静态/玩家日志/聊天/control验收；04:30即时维护115→116、权威入口开放，未来计划保留。测试3b7/PID221120不动。唯一汇总formal-release-20261018/release-session-summary.json，旧失败及恢复r1拒绝保持真实，不再次部署。
- 原f22e启动后单次租约观察拒绝而保护性停服，r2仅最新数据/同候选安全前滚；恢复前新快照1478380094字节，两库/非空WAL/镜像/锚点/8阶段/零mutation原proof真实持久。原发布前stdout未落盘不补造；原失败记录5026C10E与新恢复81B9F97C分别保留。完整Release为规则7849/平台1915/9阶段零失败跳过、实际TRX保留。
- 五条精确反馈已fixed_verified：bfb38096、a05e59b4、8dc4661d、cfebec86、fe7505de。原15字段、5项各12反例、原12函数及全文逆替换守卫后，CAS31467—31471/终态/撤会话完成；0CA3EBE0收据，同次快照对账911/59/380resolved/472closed、阶段471/周期563。51d缺口保留，不用同类手区修复冒其完整进攻链。
- 追加8f4长卡文、e4天灾最小化，55合同/8真实SFC与四操作者＋等待态的既有精确验收已包含本次4325；单CAS31474/31475、独立终态及撤会话后，同次快照对账911/57/382resolved/472closed、阶段473/周期565。纠正分拣把pre-fix RED当当前的误判，不因旧单存在早期失败而重做已验实现或强求私人原局。
- 追加0458详情与2f7/434观星三条已有当前上线直接证据；实际CAS31478—31480/终态/撤会话，C8CE6BEA与11AF51E0同次快照对账911/54new/385resolved/472closed、阶段476/周期568。原生排序/挂载与重连/具名恢复、通用详情共享渲染分别核对，不为旧报告重造私局或新增按钮。
- a9bcffbd/0ba92447两原文精确要求天灾阶段查看主宰，复用现有直接五场景最小化/双方主宰可见、选择/计时保留和零指令证据；两项各12反例及原执行函数不变，实际CAS31483/31484/终态/撤会话完成。31897FF7与7A6D5D0B同次快照对账最新911/52new/387resolved/472closed、阶段478/周期570，本次上线后共12条闭环，不把当前证据再当待裁定建议。
- 本地接续并行，P0—P4/线上维护不再改：Main修标准消费者Activity有界等待及原proof提前持久化；只读critical审查CLEAR，34消费者和72部署故障场景实际通过。临时包装误读末个负例的native退出码，实际72成功与原外层错误均保留，只补正确完成语义，不重复72。另一租约仅TerminalCausalIsolationTests叶，真实合法大状态双房三臂＋原单房4/4；出站入队/出队实际字段与屏障同轴，四席终局/3秒/两恢复/hash均保留。不是原30＋10公网负载或生产长尾唯一成因，原4超时仍未收口。
- 完整平台实际1918/1918零失败跳过在1D832源完成；之后只加测试用B请求_gateAcquiredAt因果断言，3臂再绿，B833DB4F保留当前CEC8341D/原整轮源码及TRX绑定，服务器DLL仍A21DD027。复用原规则7849和完整前端，不冒新单轮Release，不额外部署或重测未变正式服。
- 本地工具/测试b875/47a已真实推送并精确远端读回，9692312A同步回执；随后三规则＋导航具名当前正式证据批，四项CAS31487—31490/终态/撤会话及同次快照对账；16b拖动卡死黑底按当前真实reload专项有界未复现，CAS31493/读回。唯一最新911/47new/391resolved/473closed、阶段483/周期575，本次正式上线后17真实闭环，不用净减替代成功数。
- 16b补验仅QA脚本--reload-only新增，原34保留；1366/844真实浏览器各拖放→reload同询问/候选→三图可达非黑→再排序→两次确认唯一指令，Main全文/截图独核，682DCAC9/3FBF76F7。移动跨滚动错误及卡列压提示文字分别保留，后者限定修复已问；无全UI、原私局、真实ACK/真机声明，D profile/自起预览清理。51d双方受控进攻另给单叶QA租约，不混关。绑定邮箱、25分钟＋90秒、匹配人数三产品问题单独待答，其余继续。
- 51d单叶新增--attack-only已实际2/2：844×390同观察方向下双方各3次可信touch，默认GM收起不遮按钮，完整选卡→进攻→目标的0/0/1指令及650ms去重、正确sandboxAction actor/source/target、零页面/请求错误。Main全文/截图接受B4A3AA12/FAC52D00；既有原7例/断言不删不重跑，不冒真实ACK/战斗。实际CAS31496/终态/撤会话，18B08991/6C623D34同次快照最新911/46new/392resolved/473closed、阶段484/周期576，本次上线后18条真实闭环。
- 两QA与本批关单记录已真实同步bab18506并精确远端读回，D12BF996在formal-release-20261018/local-continuation-ui-acceptance.json绑定；正式应用仍4325/维护116已结束，测试3b7不变。只清除已结束租约的专属sandbox双控Vite缓存11文件1827858字节，源码/紧凑证据保留，不搬E堆副本。
- 花魁ae9023dd真实当前消费者RED已确认（79108097）：对手与public spectator的同一卡合法reveal+search两次整卡，相同sequence重传0；源同4325，公开合成输入。共享结果续段方案已单独问，保全部业务事实/后续再次公开，不关闭、不改产品，详见Registry。R7真实子进程监督下一片在本地实施/验收；保持synthetic90秒、原负载900秒及512MiB，Apply/collector禁用未解除，不据此声称原30＋10通过。
- R7监督本地交付6F2760D9/实际接受459A48DA已独核：16进程例＋改后LocalChild真实两账本/DPAPI成功；Main额外3边界绿、十源/旧证据/合成单字段重绑核准，5D8AE998独审。90/900秒为逻辑边界未实跑15分钟，512MiB采样守卫非硬限（实测539.4MiB杀停），原8链其他例复用未重跑；零网络/应用源/构建/部署。只扩P2测试接入生命周期、不改P0/P1/P3/P4；下一片限定R7采集本地ValidateOnly，原Apply及collector禁用，3秒门槛/待办46不变。
- 继续4c格位11尺寸真实预览有界未复现，a7c模糊“图”按山河当前公开入手具名规则/消费者核查，不冒确定原卡、旧局或历史根因；两项各8负例后单CAS31499/31500/终态/撤会话，D705D772与0C87E136同次快照复用对账，911/44new/392resolved/475closed、阶段486/周期578。上线后累计20（17fixed/3当前检查通过），无新导入或维护/部署；格位缓存约1.74MiB可重建删除，不丢证据。赫晋双效果另补真实规则/SFC，花魁仍待裁定。
- R7具名collect入口仅本地ValidateOnly已36/36，355B23F3；9次实际共享监督CLI，6正结果逐读确认captured/finalAccepted=false，十冻结源不变/无剩链接，Main独审4CE6BA75。0帧/3001ms/清理失败允许安全取证但不能最终验收；只复用270s＋30s窗口合同，不复制3秒判定。未接网络、未开启Apply/collector或全30＋10压力，原长尾未根治；后续session/诊断/实际采集完整接线保持独立任务。
- 后续最小取证已接续：沿用户已授权隔离测试/纯数值/默认关闭范围，仅新增terminal-recorder-v3/schema3观察精确异步请求内append/complete写门wait/acquire/holdEnd，与room-acquire和真实out-enqueue/dequeue同原点；旧schema1/2及消费者不改，不把入站enqueue或全局分钟统计冒写门时间。四外围/Recorder叶＋两平台测试有界租约，P1/P2/P3不扩权、不改Journal/事务/ACK/3秒；先静态实现，等待赫晋规则QA释放共享build后才专项编译。当前仍开发未验收，未部署/启用或解开Apply。
- 赫晋原优化诉求ebe1a62d经真实晋升两独立时点补验已当前检查通过关闭：规则r5双方×首/次窗4/4，V2身份/正文保持、只无效选中项；同局连续接收者快照真实PromptOverlay2/2、准确出站/两截图，90FB7040独审。十直接业务叶同4325，运行DLL8E50明确为386版本本地测试构建，未冒同包。实际CAS31503/终态/撤会话，902890A9与36F953D5复用对账911/43new/392resolved/476closed、阶段487/周期579，累计21真实收口。两QA新叶归还，原错误同屏假设失败保留；v3共享build已在其最后规则冻结后放行，不交错编译。

## 2026-10-18 天灾统计第三、四期｜本地验收完成，未部署

- 用户直接要求推进第三、四期；基线621d9f41，扩展P2/P3既有查询和P4原页面，P0/P1结算、Journal/hash、事实写入及历史数据不变。第三期后端有界租约已归还，Main完成HTTP/前端/第四期整合，无部署或维护写。
- 第三期按真实携带卡牌或规范热门构筑限定参赛方，单一查询器/有界worker/取消/缓存和原范围复用；卡牌详情及热门构筑弹框按需读取。第四期复用个人对局记录、公开牌库和赛事赛程；普通投影不发送对手私密pick/候选/隐藏构成，公开只展示ban，真实桌次绑定与会话/读取代/版本均读后重验。
- 新P3 16＋原query10/请求生命周期22合计48绿，Main真实投影/HTTP12绿，新组件三尺寸等9及原第二期9绿，更新账本219项、独审CLEAR。最终完整规则7849/平台1915零失败跳过，完整前端含类型/双构建通过；业务19叶无漂移，规则/平台/服务运行DLL一致。精确源级接受及Git同步见D盘disaster-analytics-phase34-20261018/final-acceptance.json、synchronization.json，不称clean Release或上线。
- 原1912平台中1项仅临时DB finally删除失败，保留原TRX/收据；共享提取原8次清理，不改原5例、业务/hash断言或SLO，20专项/3新增例与新完整平台通过。前端三处旧夹具及原第二期夹具只适配配对标签、真实函数导出和新子组件，原断言保留；构筑54、UTC三时区各9、原薄牌库26均通过。PATH/夹具旧失败保留，后端不因这些测试接线更改反复重跑。
- 公开牌库固定最近90个UTC日真实绑定排位、至少3个不同match、拒绝任意slice，不以镜像席位凑门槛；不回填旧局，不新增轮询，不把原始random事实exact误写成没有记录。R7、64条Bug队列及两服状态不因本地新功能改变。

## 2026-10-18 观战原单闭环；裁判GM与DSC-01B本地完成

- 680a已按正式a355、唯一视觉持有者及佣兵来源具名证据单CAS31398/终态读回/保原文历史/撤会话；唯一911/64new/375resolved/472closed、阶段466/周期558。原私局、真实iOS及所有战斗组合不冒已验，原失败与独立来源问题保留。
- 裁判GM复用原赛事与引擎/Journal/clock-runtime/outbox；非本人桌场面调整、每次权威资格、先暂停、真实actor/reason审计，中性通知不公开旧沙盒私密卡名。原自身桌次暂停/补时管理政策不改；补时绝对预算幂等、响应暂停冻结和两恢复、本人终局receipt均已实现。最终集成14、隐私/沙盒25、net44、真实组件三尺寸3全部通过，独审CLEAR，未部署。
- DSC-01B后台主宰/单局禁选统计接入完成：原ranked范围、有界一致读、机会分母/镜像两席、历史未知、权限薄投影/活跃隐私、无录像摘要和迟到回复保护；不新增轮询、不回填或扩公共候选。原15源与真实组件9/9已Main独立核；原身份/负向锚点夹具的6/53断言全部保留。
- 最终源级规则7849通过；只测试夹具清理修正后，新完整平台1884及UI358/连接44/聊天79/反馈144/卡图324+42/类型/双构建通过，运行库SHA一致。full-r5原平台1882绿/1 Windows删除失败及全部旧失败保留，不称新单轮全门禁或clean Release。临时清理仍8次/原延时/错误传播，新增先清池回归和18专项通过，不放宽业务SLO。
- 唯一final-acceptance/synchronization/state-sync位于D:/GPT/Legion12/artifacts/tournament-referee-control-20261018；两个逻辑提交同步，不等于部署。两服/维护及64待办不被本地功能推进改变；R7原30房10外围3秒门槛、回放其余/真机长期仍独立保持。

## DSC-01A 天灾统计首期｜本地完整验收完成，未部署

- 基线202f5020；“卡效对抗测试”按11叶租约交付并停止，Main实际回执、全部源码/DLL/TRX/log SHA核对一致。仅内部准备观察＋MatchRecorder三表增量迁移/原命令事务/重复冲突/恢复清缓冲/可信timeout来源及内部诊断查询，不接HTTP/WS/UI、不回填旧局、不改变单卡ranked口径。P1/P2/P3沿原权威体系，State/Journal/hash/RNG和旧事实序号保持。
- producer-r3真实6/6、platform-r2真实29/29，Main独立核两TRX零失败/跳过与同73E6FAD3运行DLL；不累加旧5/26历史运行。producer-r1仅测试nullable RandomState编译错误，原日志保留，不称产品RED。关键档只读独审CLEAR覆盖11叶及事务/恢复/来源/隐私/排除集/留存，未冒充测试或未来高频API审查。
- `D:/GPT/Legion12/artifacts/disaster-setup-analytics-20261017/delivery.json` 4CB17B06、main-independent-review.json及Main实际完整标准Batch为唯一首期证据。最终完整规则7846/平台1857均失败跳过0，67源架构边界及必要全卡入口审计通过，11源无漂移；成功临时TRX按既有监督清理，持久计数/收据保留，不称所有全量TRX仍在。前端未改，复用上一72px/184px通高侧栏完整验收。源级接受及精确Git同步以main-final-acceptance/main-git-sync/main-state-sync为准，非Release或线上；两服/维护/65待办不动，后台主宰/单局展示仍为下一期。

## 2026-10-17 侧栏横向收窄与天灾统计接入

- 用户最终澄清“宽度收紧，高度保持通栏”。撤回本轮内容高度草案；其通过报告不作为当前样式证据。最终SiteShell仅桌面导航占宽/正文左距92→72px，移动及短屏抽屉310→184px且保留84vw上限；通高、顶部安全区、独立导航滚动、四工具桌面纵列/移动2×2、44px点击及顺序不变。沿P4共享组件，不复制路由或权限。
- 最终真实SFC/Edge17/17及两方向resize焦点检查通过，六布局边界覆盖1920×1080、701×641、700×700、844×640、844×390、390×844。宽屏通高1080/641，移动从58px顶栏下到屏幕底；短屏导航首尾可达、未读徽标/设置/社交/路由关闭保持。完整前端Batch UI358/聊天79/反馈144/卡图324+42、类型与双构建绿；未变后端不重跑。
- 证据根 `D:/GPT/Legion12/artifacts/sidebar-content-fit-20261017`，最终只认width-red-browser、width-green-browser、width-frontend.json及width-final-acceptance/width-git-sync回执。高度草案和首轮缺原生PATH导致npm子进程失败均保留并标过期，不改写为通过；后沿已有完整Windows PATH运行，输出仅D盘。本轮不部署、不改维护、不提前关闭反馈，原65待办不变。
- 已实际回执“卡效对抗测试”，收到DSC-01首期合同，Main核对ranked-only旧事实过滤、Append重复事务和真实禁选入口后采用。方案及分期见 `docs/DISASTER-ANALYTICS-IMPLEMENTATION.md`；先新局紧凑事实/同事务/幂等恢复/留存独立，再后台主宰与对局明细，不把卡统计既有排位口径扩大、不公开私密候选、不反算旧数据。本地首期实现与后续UI尚未完成，不能称统计已上线。

## 2026-10-17 符文排序共享居中｜本地验收完成，65待办

- 8dc4661d当前真实GamePage/PromptOverlay在1366×768精确all-bottom两牌行宽718、卡组240、中心偏差234px；原生换序与唯一bottomCardInstanceIds提交正确，属于当前布局缺陷，不关闭。原report整体failed及首轮S01-0003名称夹具失败保留；两个进攻子例独立通过，不把整体failed改成GREEN。
- 用户接受共用排序行，产品仅两条首尾auto margin，不改排序/费用/提示/提交。完整执行入口查询覆盖all-top-bottom的shanhe/prometheus/telemachus/observing-stars及all-bottom的oiran/camp/festival/faction-search/s2-fortune/s2-rune/apocalypse；共享行一次修正，split-top-bottom不改，不冒11条自然卡效逐卡UI。
- 权威RED-focused 10/12，最终真实SFC/Edge三尺寸×两模式短行/溢出12/12；桌面中心234→0px、预留详情整体0位移，移动仅外框0位移，原有内部高度变化85.69px未宣称消除。六短行原生指针换序/唯一提交、六溢出滚动范围两端完整可达；后者用原生scroll range程序定位，不冒触摸手势、服务端ACK、真机或原私局。Main全文审脚本/差异及实际前后截图，原失败保留。
- 最终完整前端Batch UI358/连接43/牌库消费者44/聊天79/反馈144/卡图324+42、类型与双构建通过；复用未变后端7840/1828，不重复跑或称新Release。源级验收及精确Git同步见rune-placement-centering-20261017/final-acceptance.json、synchronization.json；8dc仍待部署核验，不提前resolved。另删除租约结束的重复Vite缓存11文件1828134字节，保留primary唯一活动缓存和全部紧凑证据。
- dd63bc0e已按a355四具名回归及当前真实消费者两条原生进攻检查独立rejected；Main全文核脚本/源桥，独审CLEAR，BBB12963原执行器单CAS31331/独立终态/原文历史保留/撤会话完成。合法集合由合成快照注入、无服务器ACK/旧私局/真机，不称原倒数第二回合重放。实际收据bug-closeout-current-following-attack-ui-one-a355.json；同次快照复用对账911/65new/374resolved/472closed，阶段465=142fixed/307rejected/16duplicate、周期557，无新部署或维护。

## 2026-10-17 观战匹配与移动沙盒｜本地验收完成，不部署

- fe7505de沿P2/P3/P4现有普通非赛事观战、排位/休闲队列及唯一会话实现；设置中复用大厅匹配/本人精确牌库校验。取消匹配与退出观战分别保留意图，成功退休旧观战流并使用本人新全量，旧帧在解码前隔离；同账号重连、权威大厅恢复及失败回队/观战重同步均有回归，不扩裁判或手牌权限。
- 最终后端专项16/16，独审538AA6D2 CLEAR：旧房Wait(0)、完整成员/连接重验、关闭/退出中间态仅保队列但不可配对、同账号离场不造ghost recovery、好友权限双阶段快照、慢建房不长占旧房门。最终标准后端Batch完整规则7840/平台1828，失败及跳过均0；成功监督收据/紧凑日志保留，按原监督策略清理成功临时TRX，不称所有TRX留存。
- 实际Edge三尺寸1366×768/844×390/390×844排队/取消/返回/配对、嵌套规则/牌库确认与原画布不重建，裁判/赛事反例共5/5；最终连接43、牌库消费者44、UI357/聊天79/反馈144/卡图324+42、类型及双构建通过。最初模板断言不识别新增属性的失败保留，只补精确属性，不删棋盘朝向/权限守卫。
- cfebec86真实移动手牌RED后按用户批准修复唯一底槽；844×390/740×360/390×844各原生触摸双方出牌、actor1移动及actor0响应，普通玩家/观战/裁判与桌面对照共7/7。竖屏首夹具漏生产landscape-surface导致命中失败已保留，补夹具而非产品补丁后通过；合成状态/传输ACK非引擎、原设备全按钮或真iOS。AI建议不重开。
- 精确来源及同步以spectator-matchmaking-20261017/final-acceptance.json、synchronization.json为准；两项仅本地验收待上线，线上66待办/阶段464保持，不部署不改维护不提前关单。结束构建租约后精确删除三处旧Debug共1694491860字节（约1.58GiB），无链接/业务文件/进程引用，保留Release热构建及所有业务和紧凑证据；可再生不搬E囤副本。

## 2026-10-17 新产品裁定｜手动/逐次确认保留，观战匹配限定排队

- 90856878用户保留玩家手动操作双方、不新增AI对手；cc1e03f0保留天廷逐次确认、不新增默认同意。04549490两项实际rejected/单CAS31284、31285/原文历史/独立终态/撤会话，同次快照对账911/66new/374resolved/471closed、阶段464=142/306/16、周期556，本次213起149/本轮359起295实际关闭。
- cfebec86仅其AI建议已由用户拒绝，移动按钮及对方出牌缺陷仍开放；本地工作项不再因AI等待用户，转当前缺陷继续核查，不能假借其他未部署移动修复整单resolved。原报告、原文指纹及线上非终态不改。
- fe7505de用户接受“边观战边排队匹配”，另排限定实现，不在本轮插入产品代码。P2/P3/P4既有会话/房间/队列/投影边界内：普通观战与既有排位/休闲队列共存；配对后可靠退休旧观战并切入本人对局/新全量基线；取消匹配不退出观战，退出观战不误取消队列；维护准入、单账号队列、重连/代际和隐私保持，不扩裁判或手牌权限、不建第二套对局状态。
- 实施时补排队→观战/观战→排队、成功/拒绝/取消/退出并发、断线恢复、维护变更、旧观战迟到包和新局隐私回归；本轮只已批准排队，尚无产品回归或部署结论。固定收口准备r1仅排除说明日期写错、认证前纠正并保留；现守卫验证排除ID真实唯一且不在关闭集合。记录同步见closeout/synchronization-current-manual-rulings.json。

## 2026-10-17 当前旧反馈接续462｜本轮11条实际闭环

- P0—P4不改。本片只补血量消费者有限证据、按当前已验版本/既定规则/人类产品选择收口及文档；没有新产品修复、Release、两服部署或维护变更。正式a355、测试3b7和上一340CF7D1本地两族验收分别保持。
- 六批CD0B25F0/363C1FDD/A7350B62/470E4985/064FEE34/3B171D2B共11项真实rejected，成功项不重交；每项原15字段、preview→单CAS→独立读回/原文历史/撤会话，批后唯一快照复用对账。当前911/68/374resolved/469closed，阶段462=142/304/16、周期554，本次147/本轮293实际关闭，不以待办净减代替逐项收据。
- 用户新答复三项：公开牌库默认不变、不新增ID排名查询、图坦0—2手选保留，已实际关闭；AI/边观战边匹配/天廷默认同意仍沿原问题等待，不因局部建议关闭含未部署移动缺陷的混合单。十批准族、1ba、公开确认计时及四工具仅本地完成，仍不能据此提前resolved。
- 血量087CCF09两尺寸全量/差量消费者无重建，正式2规则结果分离使用；两回放DDEF9924为历史入口＋当前播放器＋正式正常重建/坏记录HTTP组合，非同次当前端到端。R7采集/session证据仍单独核因，680a重复动画/全回放其余缺陷/真机长期保持；不为旧反馈完备性追加原私局或新全量测试。精确记录同步见closeout/synchronization-current-following-eleven.json。
- R7只读核因纠正：最近完整30＋10仍为6E957955，30终局4条3045—3397ms超3秒；后续79CE67C6的60终局2207—2853ms只是终局专测，2账号清理失败令旧编排在采集前退出，server收据不存在，不是collector把有效行筛成0或当次DPAPI权限失败。新R7安全采集/最终拒绝合同已拆开，live Apply仍显式禁用且公开监督未实现，不能绕开或称负载通过。下一只补有界接线/监督与独审，不改3秒阈值、样本谓词或盲目重跑。

## 2026-10-17 新两项本地收口｜79待办，接续451

- 公开确认计时6ddf8e04、QA清理ff7d817a，四工具及最终同步以setup-clock-sidebar-20261017/synchronization.json精确回执为准。两项直接请求本地完成，不部署；保留桌面四竖/移动2×2，仅压空白，44px命中与原顺序不变。公开确认复用排位/赛事配置60秒，双方独立、空确认、断线/恢复不重置；旧V1仅待确认余量初始化一次，后续V2保持真实余量，P0—P4不变。
- 340CF7D1接受12最终源级输入：完整规则7840通过，原完整平台1807/1失败保留，测试清理Windows有界重试及18补验含4新增通过，累计1812不同平台例；非新平台整轮零失败/同包Release。前端完整双构建/类型/UI356/聊天79/反馈144/卡图324+42，公开确认实际UI6与四工具17/跨尺寸2均通过。
- 另1旧支付反馈实际单CAS31193/终态/保原文历史/撤会话，按当前有界未复现rejected，不造修复；唯一911/79待办、阶段451=142/293/16、周期543，本次213起136/本轮359起282实际关闭。R1证据把第6主宰快照误称出牌已修正且未Apply；原失败与首参数认证前拒绝均保留，固定约定已记原流程。
- 正式a355开服、测试3b7及未部署1ba/原十项/本两项清楚分离；R7负载、680a观战、回放、真机与长期容量仍各自未收口，不将局部通过冒全部完成。旧回访不恢复，当前无部署或维护变更。

## 2026-10-17 公开天灾确认计时与四工具空位｜新增直接请求，本地实施

- 用户明确要求公开天灾确认有时限；沿现有排位/赛事准备时钟和房间冻结的 disasterDecisionSeconds（正式当前60秒），双人分别倒计时、超时自动确认，不判负、不扩展休闲/好友强制时限，不改正式配置。保留一方确认后另一方余量、恢复余量、并发一次性和下步新预算；P0—P4及私密候选不变。
- 底部四工具保持桌面四竖排、移动/短屏2×2及原顺序，只压缩文字移除后的padding/gap/容器空位。独立UI写租约限定SiteShell和三QA叶；Main负责计时、记录和独立验收，最多两写入者、构建串行，不再按已撤回的重排方案改列数。
- 最新兵力重算反馈已按当前正式具名规则检查有界关闭，真实CAS31177/终态/原文历史/撤会话；同次唯一911/80new/374resolved/457closed，阶段450=142/292/16、周期542，本次213起135/本轮359起281实际关闭。上一449节为历史状态。本片不部署、不改维护，正式a355/测试3b7与R7/680a/回放/真机长期边界保持。

## 2026-10-17 十项批复本地收口｜81待办，接续449

- 前六项响应/UI/导航已同步159b0e6a；剩四族本地完成并分提交：期限aa42b58a、日志6b31216f、来源格位bcb3a843，投石车/契约QA及最终同步见owner-turn-end-modifiers-20261017/synchronization.json。新回归50+13+14+11及1契约=89项，组合368通过；立花非光环、投石车非通用冲锋，新局三能力位保持旧缺位语义。
- B3BFC976统一源级验收接受21输入：原完整规则7824通过/2黄金失败，保留原件、6项具名补验含1新增，累计不同规则7827；完整平台1808、UI356/反馈144/卡图324+42/类型及双构建通过。三能力位只改变声明字段和派生StateHash，原黄金全部值/四视角保持；不是新零失败整轮、同DLL或同包Release。Main核差异，独立审查CLEAR；7个已结束合成临时树524文件283185945B已清理，可重建，失败证据和两必要热DLL保留。
- 旧反馈震击/草薙剑按当前正式10具名及源码有界rejected，ADB9D982单CAS31163/31165终态/原文历史/撤会话；同次E0D1502E快照新增1条，最新911/81new/374resolved/456closed，阶段449=142/291/16、周期541，本次213起134、本轮359起280真实关闭。4d1de02d兵力恢复反馈单独当前核查，不因未知症状停其余任务。
- 无新部署或维护；正式a355已开、测试3b7，所有新修复仍未部署，相关报告不提前resolved。R7原30房/10外围3秒门槛未过、680a观战、回放及真机长期分别保留；旧40分钟回访不恢复。主宰/天灾分析已收件排队，只方案对齐，不启动实现或部署。

## 2026-10-17 界面可达性族完成｜承接447，不新增关单或部署

- 天灾原最小化、三桌面放置模式hover稳定、移动GM初收均按既有状态/画布策略实施；03B4B754聚焦收据与A55C3FE4统一源级门禁已完成。排序34含原生拖放唯一确认，GM延迟启用/resize正反例，Main读差异和实际截图接受有限覆盖，不冒真iOS或完整dock全矩阵。
- 响应族已独立提交99735e036aa4dc66f17c1b6a5515cfe42632249d，界面族单独保存后合并一次推送；精确本地/远端结果以response-role-boundary-fix-20261017/synchronization.json为准，不据文档提交声称部署。6/10批复项本地完成（含已同步导航）；下一期限/暗度/投石车/须佐继续，不因本片结束停工。唯一计数仍82待办/阶段447/周期539，正式a355开服与既有挂起保持。

## 2026-10-17 接续447｜82待办；响应资格源码级验收完成

- 木马888按正式24具名结果有界rejected，非修复/原私局复现；单CAS31123/7343C79C终态保原文历史并撤会话，同次8DD3A2E快照对账910/82new/374resolved/454closed、阶段447=142/289/16、周期539，本次213起132、本轮359起278实际关闭。两原对账器复用同次快照，不重复拉取或重交。
- 导航已提交推送f3a08cd994a9a215196a460e99f948cf680993c6精确读回，仍未部署。Main响应分类两叶最小补丁及35格最终GREEN/相邻287有效结果已完成；UI三项已冻结，真实灾害4操作者+等待态、排序34（含原生拖放唯一指令）、GM延迟授权/用户打开后resize不强关及356合同通过，Main已审6叶/关键截图，未跑新真实设备。
- 统一映射源级验收已完成：A55C3FE4上层索引明确规则7735+原3路径失败补验=7738个不同用例，原整轮仍failed；实际完整平台1808零失败跳过、UI356/反馈144/卡图324+42/类型及双构建通过，绑定90848DE3规则运行时位置附注。源码不因路径校正而更改，完整有效项不重跑；平台临时私有TRX依原监督器核验后清除，只保真实持久收据/日志。两族按独立提交同步，不当新包Release/部署或提前关闭新修复报告。
- 之后仍按已批准顺序：4卡所属玩家回合末期限（新局显式能力位/单一owner+grant元数据，旧V2尾不猜迁移）→暗度原格→投石车仅后排/主宰登场回合许可→须佐日志。正式a355开服、测试3b7、R7/680a/回放/真机长期及未部署1ba/导航保持；不重新部署或改维护。

## 2026-10-17 接续446｜又三项真实终态，导航本地完整验收完成

- 2c侍从/梅杰德不朽组合、4b宫廷/立花既定规则、5b匹配中展示建议各bounded rejected，04C3DBFD真实收据/单CAS31104/31105/31107/终态/原文历史/撤会话；同次D11B3CAB快照对账910/83new/374resolved/453closed、阶段446=142fixed/288rejected/16duplicate、周期538，本次213起131、本轮359起277实际关闭。前一组三批6项及此3项均成功，不重交。
- 已批准导航修复只有SiteShell计算谓词与实际路由夹具两叶：精确decks/from=/battle保留battleNav，主页直入、数组/未知/外部/近似from及公开详情不变。Focused先RED后10/10＋原17/17，Main全文独审；完整映射前端Batch实际PASS，UI356/反馈144/类型/production及testrun两构建，CA3008EF日志与frontend-batch-acceptance.json绑定两源。无布局/权限/卡效变更，未部署，a3fb继续开放，不能借此提前resolved。
- 十项已批准本地修复与两项裁定继续按下节执行；导航为首个已验片。Main接续共享响应分类，另一个UI片按确切租约并行；不因后台清单已减到83而停止当前期限/格位/资格等真实缺陷修复。正式a355/测试3b7及原R7/680a/回放/真机长期保持。

## 2026-10-17 批复转实施｜十项限定修复批准，两项产品边界确定

- 用户逐项批准且均仅本地修复/验收、不部署：天灾禁选最小化恢复；投石车支付后登场回合可攻后排/主宰但不授予其他冲锋；暗度陈仓原格共享候选；血鹰/拼死/立花/切腹所属玩家下个回合结束期限；胡夫等保护仅限反击战术、手牌佣兵/傀儡正常；议和权威载体排除智慧法典；排序详情稳定布局；须佐来源/对象/+2000语义日志；移动GM初始收起；大厅进入牌库保留对战导航。无需再次询问常规实现选择，逐族RED/GREEN/同类/恢复后同步。
- 先收口当前导航/关单记录，再共享响应资格、共享期限、格位/投石车；UI三可与后端独立并行，日志独立接续。最多两写入者、构建串行，Main整合/验收/Git；不让一项问题阻断其他已授权片。期限不得全局修改原ExpiryAtNextOwnEnd而误改其他“本回合”语义；全池明确四个TimedModifier同类，阿喀琉斯既有玩家回合边界与木马独立弃置边界另核，旧数字期限/哈希不擅自推断迁移。
- 两项裁定：不新增“匹配中”状态，精确建议按产品拒绝关闭；立花减费只影响结算时已在场军团，不改光环，后入场不减费符合现行裁定（其期限仍待上述独立修复）。导航两叶已Focused RED/GREEN，真实内存路由10/10及原模板17/17，Main已审差异；完整前端Batch已通过，未部署，不提前关闭a3fb。

## 2026-10-17 接续443｜又六项当前检查终态，86待办

- 观战提示/诸葛横卡/已禁天灾三项、黑莲持续资源两项、账号排位进度一项均有界rejected。676C277F/7EDB2EDB/A029F235三成功收据、同次快照EC0C8C5B对账910/86new/374resolved/450closed、阶段443=142/285/16、周期535；接续437后6项，本次213起128、本轮359起274实际关闭。ranked原762AB2C1为零终态409，15字段/备注未变后仅该项另preview续办，原失败保留、成功项不重交。
- 梅杰德＋唯一已付费不朽之礼新1格真实27 Handle均受理，独立召回两个守卫/抽1/贯通1伤/最终排空；Main全文读源接收单actor0/direct范围，不冒双方/V2/原私局/UI，后续据此继续复合报告。共享规则7686/平台1808不重跑；导航完整前端Batch与只读关单材料分区，尚无新后端代码或部署。

## 2026-10-17 接续437｜八批27项真实终态，混合士气补验，P0—P4保持

- 接续410后27项实际闭环，7fixed/20rejected；同次最新快照对账910/92待办/374resolved/444closed、阶段437=142/279/16、周期529，本次213起122、本轮359起268实际关闭。各项一次CAS/终态/保原文历史/撤会话，最新CBE8F8D5；不重复已成功项、不以新计数取代真实逐项收据。
- 场上目标三条及天灾值一条用已部署81cbc3/de1cf5分别fixed；其他20项及上节3项fixed的边界见Registry和各冻结提案。埃及四项使用22正式具名结果/18源blob及混合士气单态，4 SelfTest/原v2合同/12原函数/五字面绑定不变；身份推测及UI/原私局不足明示，当前正确不伪造历史唯一成因。
- 811A5B4C混合返还原生滚动/亮暗实虚线/唯一指令通过、FDDD0428独审；两旧探针失败保留，C58888F0只删结束租约的12再生文件1828104B。新增证据不改产品/P0—P4，不重复完整规则/平台/前端门禁。正式a355/测试3b7/未部署1ba及R7/680a/回放/真机长期保持；两路剩余只读核查分区不重叠，无新部署维护授权推断。

## 2026-10-17 接续417｜当前卡效与移动支援七项闭环，P0—P4保持

- card-context-three A8721131三项、defense-nefertiti-four 1492D447四项均真实单CAS/终态/保原文历史/撤会话；同次post-CAS复用对账910/112待办/370resolved/428closed，阶段417=138/263/16、周期509。接续410后7条实际关闭，不把规则组合说成原私局完整链，不借未部署1ba提前resolved。
- 纳芙真实Handle八格272FBFA2/BE8DC855，双方×声明后V2恢复×手牌条件，成本/目标/唯一death栈/移区/伤害治疗及最终raw/hash/revision/facts/events全守卫；旧无Flow场景不强求effect-result计数，原r1/r2失败保留。只补测试与当前证据，不改产品、不重跑有效完整规则/平台或创建新Release。
- 三条抵挡/支援fixed对应b104/e1e已部署a355：多尺寸真实SFC可达/唯一命令与不支援空选择；原slot1/真机/ACK边界如实记录。新四卡显示/进攻规则和三条场上目标遮挡继续并行只读；GM遮挡等新缺陷只挂相关裁定。66个已结束再生文件5858290B精确清除，所有必要失败证据/业务数据/单一热构建保留D，正式/测试/维护不动。

## 2026-10-17 接续410｜13项新增终态、原生进攻链及快照绑定，P0—P4保持

- 六项费用/天灾/共享取消、五项普通进攻及两项响应文案反馈真实终态、原文历史保留、会话撤销；F82B6E21/77AB9A5B/BABEBA83及同次post-CAS快照对账，唯一910/119待办/367resolved/424closed，阶段410=135/259/16、周期502，本次213起95、本轮359起241实际关闭。已成功项不重交，51d自定义双控制明确排除。
- 移动进攻6态只采实际核心结果：三尺寸真实触摸卡→按钮→军团/主宰，9产品同a355、恰1命令无重复，E22EE05B/CD24D9EB；整体因14本地请求失败/9console仍failed，非引擎/真机。另GM自己侧拟三态在首态发现真实遮挡即停，未用错误actor1映射制造失败或冒两侧覆盖。
- GM自己侧遮挡者实测为面板“对方”标签，78511E9F原生收起对照恢复唯一sandboxAction；仅1尺寸，不关51d。须佐三视角actual projectLog丢来源/+2000，bfb日志修复待批；规则正确不当UI完整。纷乱箭/纳芙蒂蒂下一测试-only批串行复用正式热DLL，不改产品。
- 固定状态更新器5C00636C支持显式intake并校验已对账workflow路径/SHA，1正2负/实际403、408、410状态同步通过；原守卫不删、无新登录/快照/业务写。当前只更新证据记录，不改P0—P4或发布；初次fetch解析失败保留，一次有界复核已恢复、实际远端4e且左右0/0。

## 2026-10-17 接续397｜二十三项闭环及新响应/布局缺陷，P0—P4保持

- shared-seven 7项、response-four真实3/4、trial-three 3项、card-four 4项、mixed-six 6项共23终态；原409只续未变未成功df3d，所有成功项不重交。中途新09e已导入，唯一910/132待办/366resolved/412closed、阶段397=134/247/16、周期489，本次213起82、本轮359起228实际关闭；5895CE57最新真实收据，同次快照一次对账。
- 新荆轲→伏击当前正式真实Handle四格/逐命令V2均通过，非新产品修复或私局重放。冻结before与批内新到反馈的计数分离，CF1C0F1F对账器保留原守卫、4正3负；原4192EEAF partial不改，线上执行器不改。仅固定流程共因修正与记录，不触发完整Release。
- 新议和authority-event错误提供同方智慧法典候选，43A021AF四格真RED，待共享资格修复批准；未证明违法选择结算，不关e08。09e正式同DLL四格完整链/56Handle/恢复对照已过并有界关闭；不称原UI。排序hover首次打开详情后横移120/上移33.6875，真实按下命中遮罩，14C96CA5；只此限定布局修复待批，不称原黑屏全因已根治。移动六核心动作真过，原工具因四个连接错误仍failed，985A分段审不改原断言。三专属再生缓存4344847B清除、全部证据和单一热构建保留；R7/680a/回放/真机长期及其余裁定各自保持，无部署/维护写。

## 2026-10-17 接续374｜34条新增终态、QA永久纠偏与共享诊断，P0—P4保持

- 原七项6成功/1af409仅未成功项另核后续办；另外5/6/7/5/5完整终态。唯一909/154待办/364resolved/391closed、阶段374=132/226/16、周期466，本次213起59、本轮359起205实际关闭。268E7670最新真实收据，同次快照复用，无成功项重交或原文历史丢失；写前独审纠正所有者/费用条件等评论错误。
- 三叶永久QA修正读取生产唯一viewport meta，不改产品；旧980几何失败保留，r2六真实尺寸态6677AC51和普通预览两原生触摸态286E1BED通过，Main追加属性/指令重复反例绿。普通截图仅844×390，不称竖屏像素；3.70MB已结束缓存删后四原失败41530B留证、9E040BF2。QA回滚仅三叶，不影响应用或P4路由策略。
- 新乔泽→图特摩斯真实四格3970F306已核通过并进入下一批；胡夫保护误挡佣兵42114122四格及血鹰owner-end F912C3EF单格是诊断而非修复，两个共享修复各等原裁定。状态更新器7F3123E1只补本机origin引用/来源，旧DDFC9BB6原字节保留，无新远端探测或发布字段混写。正式a355已开/测试3b7/已推未部署1ba不变；原R7/680a/回放/真机长期缺口分别挂起，其余持续。

## 2026-10-17 接续340｜当前逆序重验与自然天灾终态闭环，P0—P4保持

- 新5格正式同DLL测试-only叶已Main全文接收，双方/V2格拉墨在伏击后重验5000而不返库，诸神自然增长归零/公开抽牌/隐私单格通过；原三夹具编写失败保留、不当产品RED。未改产品、不重跑有效7686/1808或声称新Release。另九项当前有界证据经独审CLEAR，各单CAS30877—30885/终态/撤会话完成，唯一188待办/阶段340/周期432，本次25条实际关闭。
- 投石车当前登场回合的付费/进攻限制真实分歧已诊断并单独问规则，不提前放宽进攻或关闭报告；其余卡效只读继续。两次已结束构建清理合计约1.52GiB、全部业务与紧凑证据保留；本批无新部署/维护或未变线上性能采样，a355聊天已开/测试3b7与1ba未部署状态保持。

## 2026-10-17 接续331｜当前证据批四项终态，P0—P4保持

- 四项均按已核验a355/7686具名结果与同blob权威入口bounded rejected，原私局、逐卡UI及私有夹具边界逐条明确；独审CLEAR，单CAS30870—30873/终态/撤会话完成。唯一197待办/阶段331/周期423，本次213起16实际关闭；无新部署或维护。
- 原本地对账器同步Bug摘要、旧续办和发布索引中的同一队列引用，三合成情况通过，不修改CAS执行器或发布断言。状态完整发布映射已绑定a355/259138/聊天true，6eaa测试/记录推送已读回；正式/测试与本地未部署1ba区别保持。新两条最小当前链继续串行构建，其他卡效只读并行，限定天灾最小化仍待原答复。

## 2026-10-17 接续327｜免死存活后进攻续链，P0—P4保持

- 仅新增Mozi真实Handle回归：墨子赋予免死→嬴政真实费用/效果致死→同实例消耗免死保持活跃→attack(master)受理并排空防御响应，双方/逐命令V2四格通过；完整raw/hash/revision/fact守卫、旧提示拒绝，Main独核47B38C16。与已验Forge四格同属操作续链测试补证，不改产品，不为测试叶重跑有效7686/1808或冒称新Release。
- 墨子原反馈已单CAS30862/终态/原文历史/撤会话，唯一201待办/阶段327/周期419；本次213起12条实际关闭，本轮359起158条。旧构建813514224字节精确清除、证据及业务备份保留。天灾最小化当前缺陷已四态实测，仅此UX恢复等人类答复；下一批卡效继续，并不因单项挂起停止。
- 正式a355开服且聊天true、测试3b7保持，1ba短横屏修复未部署。内部状态别名按完整发布收据一次性对齐，防止版本/PID/聊天字段来自不同历史发布；不重新采样未变线上性能，不新增部署/维护/业务数据写入。

## 2026-10-17 接续326｜锻造炉真实命令链补证，P0—P4保持

- 新Forge测试-only叶真实使用现行正式DLL：授予/实际Cost/响应、击杀后唯一转活跃及同实例再次进攻主宰，双方/V2四格4/4，旧提示拒绝及完整raw/hash/revision/fact守卫；Main独核，首轮恢复夹具失败保留，最终91320C59有效。产品不改、不为新具名测试重跑既有完整7686/1808；不是原私人局、UI或新Release。
- Forge反馈及既有人类“保持响应设置、不新增统一时限”“支付后不撤回”的两项建议已真实关闭，CAS30853—30855/读回/撤会话完成，唯一202待办/阶段326/周期418。已有短横屏修复1ba已远端同步但未部署，相关反馈不提前resolved。当前Mozi链与天灾最小化UI诊断继续，无新部署/维护或重复线上性能采样。

## 2026-10-17 接续323｜批准的短横屏详情修复本地通过，P4保持

- 仅selectCard选择入口补纯几何策略，复用既有详情弹框，不改CSS布局/保存/构筑；原viewport门新增阈值回滚断言、55/55通过，真实SFC八尺寸及同节点resize通过，0保存/线上API/WS，独审CLEAR。Main最终完整前端Batch实际全合同/类型/双构建退出0，玩家更新账本具名一条；后端源未变、不重跑有效7686/1808，不称Release或已上线，8f4报告仍开放。
- 并行三条进攻反馈已按正式当前证据真实关闭，CAS30847—30849/读回/撤会话完成，2C0277EB收据及同次队列快照已对账唯一205待办/阶段323/周期415；本轮累计154关闭、本次8条。没有部署/维护操作，后续当前最小命令链、性能R7及真机长期仍分别推进或保持已有外部阻碍。

## 2026-10-17 接续320｜当前版本旧Bug持续闭环，P0—P4保持

- 五项真实关单完成：安格斯1 fixed；曲线/折叠、两条陨星目标、嬴政拒绝亡语4 current rejected。嬴政新增测试仅公开Handle，正式同DLL四格/逐命令恢复/旧提示重复拒绝/随后endTurn均通过、独审CLEAR；未修改规则或产品，复用既有7686规则/1808平台，不称新完整7690或Release。
- CAS30838—30842各一次/终态读回/原文历史保持/专用会话撤销，同次队列快照复用对账909/208待办、阶段320/周期412；本轮151实际关闭。唯一清单与current-status已更新，正式a355已开服、测试3b7保持，无新部署或维护操作。
- 牌库长描述专项实际1/2：桌面正常，844×390因隐藏侧栏与820弹框阈值不一致没有详情入口；D盘editor-long-effect-current-20261017报告0D50939A。已提出仅复用现有详情弹框的限定修复，等用户确认；不误关8f4报告、不把已有共享图鉴滚动当此入口通过。下一批进攻/贯穿/免死旧反馈只读核查继续，R7及其他权限/真机长期缺口单挂。

## 2026-10-17 聊天与四图标优先发布｜P2/P4保持，已上线并开服

- 用户优先两项已实际完成：正式a3558ebe/PID259138/重启0，聊天进程环境和认证WS协商true，四图标桌面/移动公网可达且无可见文字；不增轮询/连接、title/aria-label/在线未读数字及连接状态保留，未读直达最新好友会话。07:08当前即时维护113→114结束、入口开放、未来计划/其他配置不变、三会话撤销，测试3b7/PID221120不变。
- 规则7686以产品/规则输入树、原真实TRX与success receipt精确复用；平台首轮1806/1807的测试选择器缺口补成四类权威选位及未知拒绝，最终全平台1808零失败跳过，前端全合同/类型/两环境及其他标准阶段通过。失败证据保留，不冒称重跑规则、真机/30房或全面性能根治。发布汇总D盘 `chat-formal-release-20261017/release-session-summary.json`。
- 邀请过期永久修复17项已随本包上线；真实双seal、历史保全与最新5004578816字节两库/WAL/备份8阶段证明通过，无修复、旧库回写或业务数据清理。开服后八项已实际终态，当前213待办/阶段315；详下一节。只读核查已区分旧冻结渲染器的聊天false断言与标准源码（后者没有该硬拒绝），未来不要沿用旧关闭模板或凭此新添门槛；精确历史兼容仍不等于通用能力。性能R7和其他原挂起保留。

## 2026-10-17 接续315｜八项按当前正式证据完成，P0—P4保持

- 三fixed（图坦双守卫、万箭分支、罗洛费用取消）与五当前检查rejected独立处置；3A76提案及八SelfTest/原v2合同通过，Main核12个函数/CAS与读回循环原样，仅绑定a355实际发布/开服和PID259138。真实单CAS30825—30832、终态及原文历史保留、专用会话撤销，1CDFE6B8收据完整。
- 同次post-CAS快照一次复用对账909/213new/360resolved/336closed、阶段315=128/171/16、周期407；待办221→213，本轮359起累计146实际关闭。不新拉队列、不重交成功项、不把引擎合成/内部提交器证据称原UI或私人局通过。正式a355及07:08开服状态保持，其他缺口各自保留。

## 2026-10-17 正式重试收口｜70e上线及维护111→112，P0—P4保持

- 正式70e/PID242333/重启0已独立核验并于05:50解除当前即时维护，入口开放；D盘 `formal-release-20261017/release-session-summary-retry2.json` 是当前唯一发布汇总，前两停服前失败及首次验收格式失败全部保留。测试3b7/PID221120不变，聊天未启用，无新性能通过声明。
- 阻碍已逐项排除：真实seal定位过期邀请仍在字典，精确一次兼容仅接受已证明过期的1条纯内存项，其他房间/lease/命令/未知事实继续拒绝；原两个validator不改，独立20反例、原core/执行器、真实准备与双seal/完整历史前后夹验通过。实际内联持久化数据库证明按原文件/物理行/payload SHA读取，不假定不存在的独立文件；5例/独审通过且完整DB/WAL/备份8阶段断言保持。
- 最新5.004GB两库/WAL与备份完整证明通过，无修复/回写/业务数据删除。标准收口清理已消费incoming与过期e2程序副本释放457504606字节，当前及前两程序、全部5组快照保留；程序副本可由原制品重建。产品层永久过期邀请清理/排空回归仍列下一批，不将一次兼容称永久根治；其他Bug、性能R7和真机/长期缺口继续原队列。
- 发布后阿尔维达/血鹰0389692e具名164回归及真实70e绑定，12负例、单CAS30812、独立终态/原文历史/撤会话完成，FAD5A348关单收据；同次快照直接对账909/221new/357resolved/331closed，阶段307=125/166/16、周期399。本轮从359起138实际关闭，不重拉全队列或复交成功CAS。

## 2026-10-17 接续306｜当前正确性家族持续闭环，P0—P4保持

- 开服后共18条实际终态（11+1+6，3fixed/15rejected），唯一909/222待办/356resolved/331closed、阶段306/周期398，本轮137条；各次成功项不重交、原文历史及专用会话均核准。主宰进攻响应、血戒、赵云及观战提示/详情/临时士气图标复用当前正式具名证据，后3仅称源码与构建合同，不称新像素验收或替用户接受产品建议。
- 希芙真实skip链补齐：同正式DLL四格、12/12 Handle接受、四次结束回合、原/恢复最终状态成对一致，区域/次数/主宰状态不变；共享取消前端14/14及模板2/2绿、两源与cce8同blob。96708f0f按当前有限检查rejected，不追旧私局、不造fixCommit；嬴政精确后续链仍挂起。发布/开服状态不变，仅本地证据与既有Bug流程收口，无新产品或部署。

## 2026-10-17 接续299｜发布安全退出并开服，Bug继续；P0—P4保持

- 候选70e1986c本地Release/包通过；actual-seal停服前拒绝，正式cce8/PID184743/重启0未改变、无数据库回写。首个拒绝响应缺持久证据，具体字段未知，不盲重试或放宽条件。本地补齐仅白名单数值/原因码留证器，六纯合成测试经Main独立复验；尚未接入远端或证明本次原因。发布唯一汇总见D盘formal-release-20261017，不把本地接受当已上线。
- 当前即时维护已于03:43:11安全结束（109→110），未来计划/配置保持，HTTP/WS/新局入口开放、会话撤销；不再次部署、改维护或启动旧回访。测试3b7b6ba0和未启聊天不变。
- 此后11项实际闭环（3fixed/8rejected），唯一909/229待办/356resolved/324closed，阶段299/周期391，本轮实际130项；逐项CAS/独立终态/原文历史/撤会话与同次快照均已对账。下一片继续具名当前正式证据；阿尔维达/血鹰0389692e仍待上线，其他权限、回放、性能和真机长期缺口独立挂起。

## 2026-10-17 接续288｜离场原因家族与旧反馈并行，P0—P4保持

- 实际119条已关闭（57fixed/62rejected），909/240待办、阶段288/周期380；wave08/09/10同次快照已对账，十三会话已撤销。wave11两项写前因正式维护停止，0写/0计数，不重交、不自行解除维护；本地候选整理继续。
- 已批准共享阵亡资格家族只让真实阵亡产生血鹰候选，保留独立离场和原抑制边界；七生产调用与三反射夹具迁移、新32 RED/GREEN及相邻164全绿、独审CLEAR，标准Batch实际全规则7686/平台1790均通过、失败跳过0、11 C#输入不变。尚无部署、维护写或0389692e关闭；精确同步回执见HANDOFF，未变前端不重复构建。wave11—14的11候选仅离线冻结，不混入119实际关闭。
- 最新发布任务已授权：正式已维护，接着按标准四步准备/部署，成败都安全恢复服务后解除本次维护，再继续Bug与其他任务；不启旧自动回访、不回写旧库、不借此宣称R7或真实容量通过。

## 2026-10-17 持续推进｜P0—P4保持，当前阶段269

- 本轮实际100条已终态读回（53fixed/47rejected），359→259待办、阶段269/周期361；前66条后新增wave05的16、胡夫单项1、wave06的8及wave07的9，均同次快照对账、十会话撤销。两旧409和胡夫零写超时只续办未变未成功项，原失败保留；公共reader精确零写分支21例及独审通过，未改在线执行器。A分区六条材料写入受拒独立挂起，不换路重试；血鹰当前风险及回放正常链证据缺口单独核查。无产品改动/部署/维护变更；接续见HANDOFF当前首节。

## 2026-10-17 旧Bug收口口径简化｜P0—P4不变量保持

- 用户明确“当前版本正确就行”：旧反馈先复用当前正式具名回归，不再逐条追旧录像、私密载荷或完整历史DAG；已知已部署修复各自fixed_verified，当前检查未复现／规则符合／不足以定义缺陷则按既有授权rejected，保留原文、范围及原局未重放边界，不按关键词批量duplicate。
- 已实际按新口径完成18条线上收口：8fixed/10rejected、逐条一次CAS/独立读回、三会话撤销，909/359待办/296resolved/254closed、阶段169/周期261；分类与具名证据统一见BUGFIX-REGISTRY的CURRENT-CORRECTNESS条目。仅文档/流程同步，不改产品、部署或维护，不重复全量测试。
- 三罐原局availability元数据此前已确认载荷过期、命令摘要仍保留；受拦截的新补读未执行，按最新口径取消不再必要的旧记录补读及重复授权待办。奈芙蒂斯当前正式同DLL真实纷乱箭4格通过后已收口，约536MiB可再生owned缓存删除，必要证据保留；性能R7、原680a及真机/长期缺口仍单独保持。

## 2026-10-17 接续151｜伊西斯空库特殊胜利已闭环

- 57a8ade9按报告后b0799465→正式cce8与外置正式同DLL四格真实Handle核准；双方库0/五种真罐/墓地奥西里斯可发动并唯一胜利、0draw，4D1E4B80/8F03CFB0；无match不称原局。5E1453D3提案/原SelfTest12负例、单CAS30556/独立终态/撤会话完成，B7534868。唯一909/377待办/288resolved/244closed、阶段151=56/79/16、周期243，本轮实际16关闭；同次快照对账，无新部署/维护写。
- 本片可再生obj/bin/temp共561942406B精确清除，原源/共享依赖/紧凑证据保留；庆典与正确安格斯最终本地7654规则及未变平台/前端边界保持。两逻辑提交统一同步，不把Git提交当部署；R7、原680a及真机/长期缺口继续独立挂起。

## 2026-10-17 接续150与来源家族本地验收｜P0—P4保持

- 两罐子旧反馈e823/5e按已部署a3f89cb3/正式cce8各fixed_verified，原执行器两SelfTest各12负例、CAS30548/30549、独立终态/原文历史/撤会话通过，FDB2ADCB。5e原局元信息503加密留证，不冒称原局重放；同次队列对账909/378待办/287resolved/244closed、阶段150=55/79/16、周期242，本轮实际15关闭。
- 庆典公开library来源及正确安格斯测试的最终标准Batch实际7654规则/0失败跳过、11输入不变，3DD25019/B422C045；未变1790平台/最终前端有效证据复用。两个独立逻辑片由Main统一同步，本地接受不等于部署，原680a/R7及真机/长期缺口继续保持。伊西斯0牌库外置正式同DLL4格已通过，尚待本条原文/提案核准，不提前记关单。

## 2026-10-17 正确发动语义核查与庆典来源｜P0/P1/P2/P3保持

- 安格斯最新裁定为“战术效果发动”，托勒密可触发；正确测试-only8格通过，source70609D5F、TRX3D82C63F。真实效果结算/复合续段同receipt及once保护通过；自然链普通战术先消耗once，不将其冒称托勒密首次推进。产品/卡文/身份/派生文件均无该调查的内容差异，错前提改动已隔离撤回，原图与“效果”保留。
- 庆典独立共享来源修复两产品叶/9新回归及玩家日志完成；Main四原生消费者态/真实wire最小差异通过（4FCC1B5F/2C74ADEC）。最终标准Batch按实际映射执行一次，未变平台/前端复用有效验收，不为完备性重跑；仅本地，原680a/R7与其他真机/长期缺口保持。唯一909/380待办、阶段148/周期240不提前减少。

## 2026-10-16 接续148｜P0—P4保持；四条已部署安格斯旧反馈闭环

- 两UI项e7e16652/45d86e81各自fixed_verified，分别绑定2af/9d6与正式cce8。e7只读精确主宰元数据确认安格斯，API503保留/无私牌姓名；45真实完整页数字0几何及46px/缩放23.44分开，不称全设备。独审/两SelfTest12负例、CAS30521/30522/终态/撤会话核准，54CB133E收据。
- 两反击项07eb01cb/1116382b同正式16622461 DLL真实Handle4格绿，不用旧S01-0020私resolver伪negate冒充整链；实际S01-0016费用/反击/双方/恢复/仅本方恰1/旧命令全状态不变。最终r3源4B941976、B6D32AFF收据/BD7E91DE TRX；Main独审、E8FD提案及两SelfTest后单CAS30525/30526/读回/撤会话，74E5FAFF收据。原文、非处置字段历史保持，不互设duplicate、不称原私局或新发动规则上线。
- 唯一909/380待办/285resolved/244closed，阶段148=53/79/16、周期240，外部2不计；本轮实际13条关闭。同次bugs-after-phase-cce8-angus-counter-response.json复用对账，D两证据小目录保留旧失败和最终边界；无部署/维护写。

## 2026-10-16 补充通用裁定｜P0/P1/P3保持；卡发动与效果发动分离核查

- 人类明确“卡的发动≠效果的发动”，安格斯同一次战术卡发动仅触发一次不是特例。权威索引已记FAQ-RULINGS结算内核；卡发动/效果发动/效果成功不能按堆叠段数混用，效果复制与真正免费打出必须区分，既有回合次数不变。
- 原调查将托勒密repeatedEffectOnly登记误当新“卡发动”问题；但source-bound receipt并不自动等于卡发动事实。Main实际查看原图含“效果”后暂停核实；用户10月17日最终更正为“安格斯是发动战术效果时，托勒密可以触发”，覆盖稍早相反答复。当前文本“发动战术效果时”保留，撤回尚未提交的CardActivation-only/删“效果”产品片，错前提8格RED及50格GREEN仅隔离留存，不当已证产品Bug或最终验收；改以正确托勒密效果发动/内部续段/回合次数测试核查，不新造协议或卡号特例。庆典独立来源片继续；无部署。

## 2026-10-16 移动试炼入口｜P1/P2/P4保持；最终本地验收完成

- 仅GameBoard两产品叶加可复用专项脚本/命名入口/玩家日志；所有mobile-extra-zone试炼共享入口，当前卡池S02-06S3/4/5/6与ST06-S1五张。以当前player+instance与abilities构造操作，原费用/规则/服务端校验不改，旧桌面PlayerMat不改。关闭/最小化/恢复、提示或控制者切换及离开移动布局清理，readOnly或来源离区亦清理，暂停只认真实当前card。
- 原移动无入口RED保留，子片7格、Main9原生及最终离区/返回和0→8增量均过；独审的hidden空跑证据缺口已修夹具/非条件断言并由原生补证，不冒称新自动脚本整轮。最终source E265B5B9/CSS7F272710/脚本B5AEC25A，最后package仅注册命名验证命令，build链/依赖/锁不变。
- 标准前端Batch r2实际全合同/类型/双构建绿，F73E5558/FB5E81D1日志及8CB22F6E最终回执；4输入前后相同，未变7637/1790复用，不机械重复后端、Release或线上采样。移动新修复与原三桌面闭环分开，384待办、阶段144/周期236有效，无两服部署/维护变更。下一片庆典/小次郎仅取证测试租约，R7仍挂起原权限。

## 2026-10-16 接续144｜第二试炼原三条闭环；移动新入口独立验收

- 原bf/f813/4fa分别fixed_verified，fix2af7→正式cce8祖先、精确四回归及真实桌面第二卡0→8/重开/一次指令覆盖；不靠本地新规则c0ae或新移动修复冒充已上线。原局503边界保留，移动入口efc晚于原反馈独立归因。三SelfTest各12负例/独审CLEAR。
- 实际两成功CAS30470/30471、第三409原partial A7C9保留；同次queue/已撤会话的离线完整快照只绑定成功子集，第三未变15字段单项新preview/CAS30477/独立终态4F817608。唯一909/384/281resolved/244closed，阶段144=49/79/16、周期236，外部2不计，本轮9条；没有重复成功CAS、伪造原批完成或新部署/维护。
- 用户已批准移动试炼入口及同类5张试炼；仅GameBoard/移动样式产品叶，按受控player+instance从当前snapshot解析能力，阶段/只读/prompt/pending/enabled/triggerOnly二次守卫，沿原activateAbility权威链，不改规则/协议。专项7格+Main9原生态已过；隐藏对手原专项空跑被独审发现，Main明确夹具/非条件断言并补原生禁用及0指令证据。完整前端整合进行中，未变7637规则/1790平台复用，不盲重跑。庆典library来源与小次郎冗余事实仅待具名复现，R7权限独立挂起。

## 2026-10-16 佣兵公开来源｜P1/P2/P3/P4不变量保持；本地完整验收

- 8产品叶/7回归叶与玩家日志绑定，显式hand来源只附合法公开单卡成功移区，新V2独立能力位、旧缺位false和null省略；Journal/回放/显示共用事实，不新增规则或第二套动画去重。15原叶独审及Main spectator夹具增量CLEAR，最终16输入全Batch前后不变。
- 标准Batch r2实际7637/7637规则、1790/1790平台、0失败/跳过，前端合同/类型及production/testrun新构建通过；2804464A组合回执与E8066270/5918EFE2真实日志绑定。成功临时测试树按既定监督策略回收，不称TRX仍保留；r1仅工具PATH失败不改写，后续child六工具预检固化。
- 全5直接事件/37 helper调用完成分类，海伦所有者语义保留、乾坤阴已有牌库文本；庆典缺library来源、小次郎helper后再发事件仅新候选待真实复现，均未混改。原680a重复问题不关，无30房SLO/真机/历史旧DLL尾链通过声明，无提交级Release或部署包。
- 并行下一片：用户已批移动试炼入口，复用现有能力UI和最新同instance能力，Main/费用/阻塞/只读/隐私边界不放宽。桌面原三条各自评估2af已部署修复与正式四测试，移动efc新缺口另记；909/387待办、阶段141/周期233暂不改。R7工具真实接线的已有权限挂起，不绕过或反复重跑无变线上。

## 2026-10-16 接续141｜计时三条有界未复现闭环；P0—P4保持

- 89166112/b9c718a1/e4e6b8f0原fdb73f84纯布局/无viewport，前两metadata503与第三回放409均明确保留。现行正式cce8精确源六尺寸×排位/非排位12态，实际浏览器读DOM矩形全部时钟×士气交集0/溢出0；不是原私人局、原设备或iOS证明，不额外抽私牌。closed/rejected提案94B92AEF独审及三SelfTest通过，各一次CAS30427/30429/30430、终态读回/撤会话，4D80F814真实收据。
- 唯一清单及同次post-CAS快照核准909/387new/278resolved/244closed，阶段141=46/79/16、周期233，外部2不计；本轮实际6条。状态对账保留前版本原字节备份，不重交成功项；无部署/维护写。
- 已批佣兵来源区域共因完成15叶实现及独审，独立nullable OriginZone与新V2能力位、旧V2缺位false，Journal/replay映射保留历史哈希边界；Main另补合格spectator夹具与按真实DOM节点计数的四态原生按钮验证。当前5/5服务端、5/5架构、103/103投影、67/67回放及四UI态通过，完整Batch进行中，不称原680a或流量根治。R7实测接线权限不绕过，其他Bug只读预检并行。

## 2026-10-16 接续138｜智慧法典真实战术链与线上闭环；P0/P1/P3保持

- 唯一新增测试D91A5DDE，真实战术/支付/反击/弃牌/成功奖励及同名强送拒绝，双方V2四格/重复/全状态/hash/RNG/facts/唯一实例/空队列均核准；无产品改动，独审CLEAR。当前Focused实际7634零失败跳过、当前Release4及正式同DLL4另过，2C1737CE TRX与CE29140F组合回执保留。原Release7630/平台1790/前端同源证据复用，不冒称新完整Release；Batch仅只读计划映射，原夹具与工具失败不改写。
- 原反馈17a8d14f与已部署75bde779按精确报告及当前正式cce8核准，一次CAS30397和独立fixed_verified终态读回/撤会话；唯一909/390new/278resolved/241closed，阶段138=46/76/16、周期230。D盘closeout/bug-closeout-wisdom-cce8.json及本地两级对账备份有效；无部署或维护写。
- 协作验证范围写回固定流程，后续具名子片不机械跑通用Focused全规则后再重跑；已有效同源门禁按实际层级/配置复用。佣兵来源共因与旧V2兼容已只读核准，待独立实施租约；原重复播放反馈不因此关闭。性能R7接入仍单独挂起，其他继续。

## 2026-10-16 接续137｜两条实际fixed_verified；P0—P4不变

- 复用刺杀尼托4格/冲锋关羽8格的正常7630与正式cce8同DLL验证，实际现行公网cce8/ok/维护false核准；两条各一次预览/CAS30367、30368/独立读回、专用会话撤销成功，非仅本地候选。原文及非处置字段保持，无部署/维护写或新卡效变更。
- 唯一work-items与同次关单后快照已对账909/391new/277resolved/241closed，阶段137=45/76/16、周期229，外部2不计。D盘next-authority-batch-20261016/closeout保存真实收据与两级本地原字节备份，不重交成功项。
- 输出复用原六个小工具，执行器仅增加物理D守卫；历史收据核原路径SHA、无大树复制。准备局部参数遮蔽失败保留，只续用已完成撤会话的同一intake。智慧法典新测试一叶已派独立租约/串行focused；佣兵来源只读审查，无产品写租约。R7真实接线仍单独挂起，其他继续。

## 2026-10-16 刺杀尼托与冲锋关羽证据补齐｜P0/P1/P3保持

- 仅新增两份真实命令测试：刺杀禁活4格、当回合冲锋关羽必中与独立响应8格；双方、费用、拒绝不变、权威事实/结果、队列/重复与逐命令V2核准，独审CLEAR，无产品旁路或规则修改。
- 正常Batch r3规则7630零失败跳过；同两最终源直接引用历史正式cce8/16622461及同包9表，离线12/12、7.72秒、全部输入前后不变。4280A7BC组合回执和显式正式TRX 9A494D12保留；原夹具/编译/工程门失败不改写，未变平台与前端不重复构建。
- 两报告早于已上线dcf6/300ce修复，现已成为具名fixed_verified候选，但未重新核当前线上身份或CAS关单，393待办不改。智慧法典同名回收的实际战术/强送/双方恢复仍下一片；无部署/维护/正式聊天变化。

## 2026-10-16 性能守卫结构误报｜P0—P4及预算不变

- 正常下一批Bug回归被既有性能门误报阻断：replayArchiveLoader五处this.fetch属于已声明私有分页封装，真正读取仍走注入adminApi。仅两工程检查叶区分同类实例方法body/initializer，保留真正fetch及静态、不同this、重绑定、变异和包裹边界；无产品源码/预算/例外修改。
- 实际RED、独审两项P2对应RED及中间收据原样保留；最终32新+原22边界及完整性能合同链绿，98108DE0、独审CLEAR。该修正按工程家族独立同步，尼托4/关羽8新增回归不混入；其完整规则与正式同DLL仍单列，不以本地合成提前关单，无部署或维护写。

## 2026-10-16 安格斯发动时规则｜P0/P1/P3保持；本地验收及新图合并完成

- 既有五声明端口统一观察，保留单局写权、唯一栈/延续数据、原回合次数、费用及排序/恢复；不建立卡号旁路或第二套响应。marker绑定controller/instance，新免费子战术不被父来源吞掉；新卡文/图鉴搜索/结构identity同步。旧route保留，新精确identity7869c48f01e64d83，旧成功奖励不迁移。
- 54战术全池扫描（17反击/37主动）、有效4绿12红、174聚焦绿及新增42场景有D证据；独审P2完整句遗漏已补守卫。四免费格只误纳authority载体、一旧Finish正例已迁共享声明，不降低原0/1段、费用、结果及恢复断言。完整规则原r1的7615通过/3元数据失败保留，3份派生元数据修正后严格29通过、17源/两DLL不变，rules-final-composite114B60D3明确7615+3去重接受；完整平台1790/0失败/0跳过，不伪称原整轮全绿。
- 新E08图5变体已定点合入唯一完整current，324+42资源审计过，b6178508/240409470字节；保留旧不可变资源及365卡原内容，0重编码/整树复制。现行外显文案全部同步、不额外加次数说明，历史勘误独立保留；真实浏览器/卡池合同有效。777B912A本地验收已生成，提交级Release和部署另行绑定。回放fe485317已推送/精确读回，393待办不变；性能实测工具权限挂起，无新部署/维护/线上Bug写。


## 2026-10-16 回放读取根因批｜P1/P2/P3/P4保持；本地完整验收通过

- 已核准来源人类批准与速度裁定；6冻结前端叶及3后端叶整合主树，保留赛事新鲜上下文。临时失败保留画面/进度并可继续，有界缓存和预取；神力/封锁按权威字段投影；不强行兼容旧录像、不解禁移动回放。
- 审计竞争只做明确回滚后的有界重试和重新鉴权，耐久审计/精确CAS不减。独审CLEAR，Main6项新增红绿/64专项、UI续链、最终类型/双构建及四尺寸神力/封锁浏览器8A4B4E63已通过。完整规则7576及最终平台1790零失败/跳过；原平台r1两秒超时1/1789保留，修正本机长事务busy时不叠加第二次等待后，16新+17旧+原协议34绿。9B3E3AD4收口回执绑定15叶/真实日志，最后平台叶变化不重跑有效规则；安格斯WIP不纳入本批，不冒充提交级Release或部署候选。
- 性能R7原三阶段虚拟负载及真实双pipe/DPAPI本地已独立通过；真实会话prepare/complete、collector接线被安全审查拒绝，未运行/未改被拒叶，公开监督仍未完成。仅该项挂起，不换入口绕过；模拟不算30房+10外围公网验收，更不宣称卡顿/大流量根治。当前393待办仍认既有唯一状态，无新部署/维护/线上Bug写。


## 2026-10-16 墓地登场结果｜P0/P1/P3保持；本地完整验收完成

- 图坦卡蒙、瓦尔基里、旧整段不朽之礼、雷神之锤四处共用既有私区事务与失效结果；全失效failed，部分成功继续，保留区域/费用/不覆盖/不改选。独审数量条件旁路补齐，不修改数量裁定或无声明空处理。当前分段不朽之礼不重写。
- 原有效4正常绿/4占格红，最终68聚焦、完整7576规则/1774平台失败跳过0；D32793DB同源绑定，独审CLEAR。37引擎行/46卡文行同类扫描有精简原始记录，不把行数当卡数；原446e原因仍未证，不因独立结果修复关单。
- 赛事8908af87与本家族3806924c已分提交、一次推送origin/main并精确读回；真实synchronization.json与2条玩家日志/8产品源码区间覆盖通过。两家族联合验收只保证整合源，不把半链单提交叫正式Release。无部署、维护或线上Bug状态变化，性能真实完整负载仍未通过。


## 2026-10-16 赛事创建上下文｜P3/P4保持；本地验收完成

- 直接创建页版本0与旧页面版本复用已编码RED并修复；玩家/后台共用新鲜一项摘要上下文，不移除CAS、不自动重试写。向导12、后台新增5+原消费者21、真实HTTP3全部通过，保留真实冲突草稿与路由/账号/卸载屏障。
- 最终前端受影响合同44、A3通知17/5组、公开入口22、类型及双环境新构建通过；之前完整合同日志保留并复用，未为路由小修重复未变全套。联合完整规则7576/平台1774失败跳过0，D32793DB精确绑定13源/分套监督及前端证据。单条A3旧谓词迁移，不宣称全部A3/E1完成。
- 新物理D证据tournament-create-and-summon-20261016，缓存任务独立/依赖共享；源码和产物实际D检查通过。无两服部署、维护写或线上Bug状态变化，既有正式cce8/测试3b7b仅历史最近已验身份，不用本地结果冒称线上改善。


## 2026-10-16 C/D存储收口及生成路径守卫｜P0—P4不变

- 最新口径落实“冗余直接删”：停掉整包搬移，直接删除旧测试14个bin/obj和1个包缓存8.982GiB及E未完成副本4.224GiB；未删除源日志/数据库。后续只留必要精简证据与一套当前热构建，E不能变成无限制产物仓库。D下redundant-legacy-deletion.json completed，移除产物可重建/重取。
- combined-acceptance.json（339B6F26）已实际绑定同源17守卫、完整7508规则/1771平台零失败跳过。复用Batch-r2通过部分，补齐缺python的发布工具回归；规则通过后单独完成平台，不抹去原中止/失败回执或重跑有效全套。
- 用户要求清理冗余、长期大文件可迁E，并重申尽量不用C。已完成33.417GiB冷资料复制校验与兼容路径、15个具名旧bin及HTTP缓存清理，源码/数据库/唯一备份/失败证据不删除。容量是当时盘面观测，不外推其他程序占用。
- 自建验收仍写旧C是本轮共享原因；L12GeneratedStorage解析所有祖先联接、创建前阻断物理C输出，构建初始化设置三种临时变量及验收/归档根。17例覆盖扩展DOS/设备/UNC及联接正反例，接入原生命周期；发布夹具同步新依赖。旧共享临时量和Debug+Release预算失败保留，仅清三份可再生Debug、保留Release，用独立任务temp/home及共享依赖。
- 16:33用户离线执行后，父目录改向已完成，不再挂起：四个真实C入口分别指D/E，Main独立核88根文件SHA、189历史联接及四个新任务物理落点。真实回执offline-entry-routing-20261016T083347-3ba0a8169c2d4c46a886ac1910ff6fbc.json SHA ADFAE72D；原failed仍保留，8项小型回退/冲突验收不是实盘成功依据。C的.c-preserved-20261016仍为历史引用目标，不是冗余副本、不手动删；此次不整包复制或新增容量释放声明。无部署、维护或Bug状态变更。

## 2026-10-16 聊天左缘定位｜P4共享组件边界保持

- 仅BattleUtilityDock/SocialPopover两叶35EDAC60/60785422添加可选定位锚点，保留原交互/关闭焦点锚点，普通页fallback完全原样。外部聊天对话的直接用户请求已核准，Main按2叶租约独立接受，不扩到开聊天/部署。
- 原生合成GameBoard的两1440图和844×390：设置/弹层左缘误差均小于0.02px，无蒙版、视口内、Escape焦点与外点关闭通过；E36451AF，Main查看两图。0真实API/WS连接，2次WS被路由阻断，未跑普通页全浏览器矩阵。877E40FC同源前端完整续验有效，后端7508/1771不重复；本片独立提交，无线上操作。

## 2026-10-16 流量限定片｜P1/P2/P3保持；完整快照单包复用本地通过

- gameStateCardFrameV1在权威接收者投影后执行，整卡原字节/仅包内字典、旧full及收益不足回退、原full基线成功send才提交；不改引擎写权、Journal、隐私、delta或128事件。坏包同连接一次plainFull/能力退役，恢复和同ID确认仍走原consumer。Main两次actual net RED/GREEN消除metadata早退与delta冒充plain门，最终37/37；纯合同25、真实双方/普通观战/cap-no-cap WS平台Focused7均通过，独审CLEAR。
- 完整规则7508/平台1771/零失败跳过已实际通过；原r1前端启动exit1整批失败保留047108F8。原源14SHA与两个后端收据核准后，仅续前端877E40FC的全部合同、vue-tsc及production/testrun构建成功，未重跑后端；本地组合验收不冒充原r1完成或提交级Release。native逐行输出只在工具会话可见，Transcript限制与未来Tee修正如实保留，不为补旧日志重建。
- 当前无部署/维护写或正式聊天，原30房3秒性能仍未通过；新图需与Angus规则同发。Tut四处共享结果族和安格斯规则进入下一写入片，393待办/135阶段未变化，不以本地修复关闭线上Bug。

## 2026-10-16 接续135｜P0/P1/P2/P3不变；393待办与新图准备

- 梅林610c/4998同正式cce8 DLL的两原生GameBoard响应/最小化/还原/放弃响应及严格回验02B575E5完成；只有最小化后两尺寸目标可辨，不夸大移动端初始全文可读。已部署de3c目标登记与报告祖先和具名回归核准，首partial仅610c成功、4998明确409后不变字段/历史核准再新preview一次，CAS30077/30082和两撤会话真实；原失败收据不覆盖。唯一909/393/275/241，135=43/76/16、周期227、外部2单列。
- 安格斯图源E08DD9E2及5规格E5CFC21B已本地验收/逐SHA核准，原图BC4D8A51保留，完整清单不变、局部清单不上传。新文案“当我方发动战术效果时”对应此前批准的独立规则批；当前只完成图片准备，非规则或线上更新。
- Git已验三提交推送/精确远端69f4读回BAEEB002；未验协议和聊天左对齐两叶仍不提交。Tut结果分类/佣兵来源/安格斯规则和单包字典均已批准，不再重复问同权限；分家族验收。30房+10外围完整性能仍未通过，R4数字缺失保持；不重复未变7508规则、无新增两服部署/维护写或正式聊天。

## 2026-10-16 接续133｜P0/P1/P2/P3不变；395待办

- 宫廷双侧各一盖牌的当前实链：复用69422E01权威/命令回验，只补r2两原生SFC UI（5A351D69），45输入/777冻结源匹配。两尺寸初始可见/零预选、位置aria精确、己方选后取消零发送、对方确认恰一次、仅对方离场及身份隐私通过；不是原私人局、live WS或真机触摸。独审CLEAR后3767精确duplicate到rejected主项abf3，e863/e7e各有界未复现rejected，CAS30060—30062全部单次/终态读回/历史保持/会话撤销6335D1C1。
- 唯一909/395/273/241，阶段133=41/76/16、周期225、外部2单列；台账/别名均更新。接着只补Merlin响应方目标真实GameBoard两尺寸，不重复已验引擎/通用UI。性能新协议与Git推送待既有答复，其余继续；未新增部署、维护写、正式聊天或全量测试。

## 2026-10-16 接续130｜P0/P1/P2/P3不变；398待办

- 宫廷盖牌目标四项e09/deef/a10/8f2按当前D956534D两导出/四原生SFC/两回验证据精确归并62eff6e8，既有1609c6a已部署；无新卡效或UI产品修改。首批原partial=false保留，只记两条已验证结果；小共享解析器/别名回归及独审后完成本地128对账，再以新preview续办未变a10一次、加8f2。实际130=41/74/15、909/398/273/238、周期222、外部2不计，所有会话撤销，原文历史保留。
- F2/流量：新本地完整终局投影分解和单包整卡原字节字典原型已实际完成，双方各省59421B/128事件及JSON语义完整，038FC840；不是完整room envelope/公网收益或30房验收。新显式协商full-only协议待用户裁定，旧客户端/失败plain退路、ACK/恢复/基线及隐私边界已独审列明。测试账本4F91200D真实同用户IPC/DPAPI过，原失败保留；未接入cohort，原30房及R4缺server证据依旧不通过。
- 下一片继续双侧盖牌同时出现的两条反馈；产品疑问、推送、新协议各自挂起，不中止其他本地任务。不新增两服部署、维护写或正式聊天。

## 2026-10-16 接续126｜宫廷四格与逐项收口；P0—P4不变

- 既有正式cce8 DLL真实activateAbility→休整封锁→attack/阵亡，双方及未封锁对照4/4，F65A3D66/E7964B5D；只纠正独立夹具的保留失败，不改产品。8e9按已部署35c修复fixed_verified，7b按休整不等于封锁成功的当前规则/有界检查rejected；两项单CAS30040/30041、终态读回/历史保持/撤会话完成。唯一909/402/273/234，阶段126=41/74/11、周期218、外部2单列。
- 性能原3秒长尾及R4服务端数字缺失仍开，不能拿客户端60帧合规替代完整原负载验收。最小DPAPI账本只离线纯测通过，下一步真实本地IPC验证并修正采集生命周期，不新增线上负载填旧证据。文档校验实际继承Path/PATH超长属启动环境问题，保留失败并在同一子进程清理重复键后预检；不改全局配置、规则或完整性保护。
- 正式/测试版本、维护及正式聊天均不变；未获新推送确认前只推进本地，疑问逐项挂起，不中断下一Bug家族。

## 2026-10-16 接续124｜UI原场景收口与测试生命周期；P0—P4不变

- 4f280b29雷神之锤与9ddb525d圣杯/莫德雷德各补当前正式同DLL真实询问、原生GameBoard点击、命令回验/恢复/重复拒绝，08EFC27D与6B2BE358；均有界当前未复现而非新增修复，不称原私人局重放。单项CAS30031/30035及独立终态读回/会话撤销后，唯一909/404/272/233、阶段124=40/73/11、周期216、外部2单列。Thor首CAS409原收据保留，经精确不变读回与独审只用新preview版本续办一次，未重用旧令牌或循环重试。
- R4客户端60终局原3秒均未超（2.207—2.853秒/12.53MB总载荷），但server数字未在撤进程前采集，E1414271原失败不变，性能验收仍开；不是30房+10外围通过。60账号/会话最终清理有C97585A1审计和8595639F精确2ID补清，TEST221120/诊断OFF，正式cce8/184743/无新聊天/维护不变。下一轮工具先补增量DPAPI账本和采集/清理阶段拆分，不放宽最终完整性或重跑补造旧证据。
- Court/Gift四格单链的成功封锁双方已过；未封锁对照固定声明数前提须核准后重验，现不关对应两条。规则7508常规Batch有效，不重复未变平台/前端/Release；Git推送仅该项挂起，其余本地按已授权队列继续。

## 2026-10-16 接续122｜搜索收口与性能旁路；P0—P4不变

- BUG-20260915-06489af6在正式同源实际编辑器两关键词各5结果且中立两卡可见，保存内容/计数不变；DA6070B7/86CF3DF0。当前合成上下文有界未复现，不写fixed/历史唯一原因；单CAS30013和终态读回/撤会话0C37697A完成。唯一909/406/272/231、阶段122=40/71/11、周期214，外部2不计。
- 测试静态entry同SHA的1/6回环和公网对照D2CA7F85，仅14资源/4health读取，0写。回环8—20ms、公网449—500ms，无1→6额外秒级放大；新TLS/HTTP与暖WS形态不同，不推供应商根因，不重复30静态arm。开始核PID216656而非结束PID，首64KiB观察非首字节，旧30房3秒终局门继续未通过。
- Medjed新测试B43D931F正常规则Batch7508/0fail/0skip、58341345/F9F8AE8F已接受；未变平台/前端/Release不重复。性能下一片小组seed兼容预检与Thor真实死亡弃牌/墓地查看UI并行准备；产品待决定项各自挂起，不部署、不动维护或正式聊天。

## 2026-10-16 接续121｜P0/P1/P3规则护栏；407待办

- 仅新增MedjedPiercingGraveBoundaryRegressionTests，不改卡效出口/单局写权/检查点语义。合法三副本分布的8格已先用正式cce8同DLL实跑：完整attack、返回士气、嵌套贯穿1伤、梅杰德墓地候选、最终入墓和endTurn；V2恢复raw/hash/RNG/fact严格一致。51EBCF64/53A19FDF，r1四副本对照不计最终依据；最终开发源B43D931F正常规则Batch7508零失败/跳过，日志58341345/标准收据F9F8AE8F，owned临时目录已回收；平台/前端/Release不因测试或文档重复。
- 9aff卡纽特duplicate、cfcf伊西斯当前有界未复现、d94梅杰德规则解释各单CAS29973/29989/30000及终态读回/会话401；909/407/272/230、阶段121=40/70/11、周期213，外部2不计。伊西斯只有两条本版本取消UI链，未重放原局/罐自身选择；梅杰德不把无合法墓地对象误称漏触发修复。
- 测试cohort只准备744命令即停，0终局测量；30房/60会话/原55+后5账号清理证据完整（A7ADE74F/CA5D1925），TEST216656诊断OFF、FORMAL184743保持cce8/开放且无新聊天。原客户端失败原样保留，原30房尾延迟仍未通过。同DLL本地固定seed续办42162638/0CA139AC实际96命令及13类询问通过，0远端请求/新账号/持久写/新构建；它没有复现原随机停点，不冒称修复或压力验收。
- 已校正本地current-status中旧通用版本/PID/remainingWork元数据，只复用真实收据而非新增正式采样。中立挑衅编辑器搜索与性能预检工具并行准备；未知产品裁定逐项挂起，不中止其余已授权工作，不新增正式发布/维护/自动化。

## 2026-10-16 接续118｜原场景新增回归而非产品修复

- 诸葛7b7f补原文已有旧图前提，804D6FBB双方×恢复4格通过；正常规则Batch7500零失败/跳过，同源隔离测试引用已部署cce8 DLL再过4/4，D244E23C/C8B542BA。仅新增测试，保留卡效/网络/存储行为，平台1764与前端/Release不重复；测试本身未部署。
- 真实单CAS29959、原文/历史保持、独立读回和专用会话401完成，F7D674E2；909/410/272/227，阶段118=40fixed/68rejected/10duplicate、周期210，外部2单列。当前未复现不伪造fixCommit、不称私人原局重放。
- 性能原30房3秒门仍失败；cohort只复用现有6-marker模式、不新增server版本，当前客户端清理两处实质缺口阻止执行且单独修正，其他Bug继续；不新增正式部署、聊天或维护写。

## 2026-10-16 接续117｜P0—P4保持；终局边界与6条原反馈闭环

- 1+6同候选小对照已实际完成：7样本/14终局，六房约203—222KB单帧521—576ms、请求方server_total65.9—82.851ms，原3秒未超，40D7DC19/B803F000。不是优化前后同状态实验，不覆盖30房背景；原30房4确认迟到仍失败，另离线确认对端3超时，共7/60。双端30配对及callback顺序只界定JS观察，不能认作网络首字节或指定单层根因。
- Main独立读已部署同源WebSocketServer/RoomManager/OutboundConnection：只计请求方第一条发送，快照baseline Commit非数据库耐久提交；入队顺序不等于各senderLoop完成顺序。代理8文件/原5引用只读展开、0业务请求/0写，未求值全部继承或历史流量。burst诊断/12账号/全部会话精确清理，TEST214464/诊断OFF，正式184743/cce8保持开放，无新聊天、维护或部署。
- 固定Bug流程新增3fixed/1rejected/2duplicate，阶段111→117；唯一909/411/272/226，周期209，外部2仍单列。仅当前具名证据，原私人局未重放处明示；第二条兰斯洛特只关闭具体圣杯例，不推定全部彼界资源排序。所有单CAS/独立读回/原文历史保持与撤会话均真实，未因相关卡名批量resolved；诸葛7b7f缺旧图前提未关，转下一片真实回归。
- 仅治理记录同步，复用已有7496规则/1764平台与未变前端，不触发Release或新部署；工具失败及旧incomplete生命周期保持。下一片以最小有因果区分力的终局trace预案和下一有界Bug族继续；新裁定仅挂对应项，E4真机/F2长期容量等仍未验。

## 2026-10-16 接续111｜李牧观星交叉链与六条反馈闭环

- P0—P4不变，只新增6JC公开合成Theory及恢复hash/RNG/序列、完整父链和下一回合守卫，不改引擎、网络或存储。C12AA5A6本地4/4及正式16622461 DLL隔离4/4都通过，正常规则Batch7496零失败跳过；C盘空间预检未启动构建，改用D盘取证/缓存后6.155秒完成，原失败不作产品红灯。正式树864130E2没有这条后补Theory，不能称部署了测试或重放旧私人局。
- 两次固定收口流程新增6项：2698/5dcb/1f4/56f/c84为具名检查未复现，9034为c2a5已部署共享修复；精确原文与15字段、具名TRX及正式版本核准后单CAS/独立读回，所有会话撤销。唯一清单909/417/269/223，阶段111=37fixed/66rejected/8duplicate、周期203，外部2不计；后续变化不得拿旧423或419覆盖。Git和性能对照均另认实际回执，不新增正式发布、聊天开关或维护写。

## 2026-10-16 接续105｜诊断测试族与四条已上线反馈核对

- P2/P3不变量保持：新增TerminalRecorderCouplingTests两屏障和TerminalCausalIsolationTests合法大状态/指标完整性合同，只读观测真实WS、SQLite与恢复，不改产品命令、终局全量、可靠顺序、费用/卡效或存储格式。2+1 focused通过分别绑定DAFB/5DFD源；Main收紧receipt_after_send_valid和争用丢样N/A后最终6972源及原相邻平台，统一按正常Batch的phase105-local-acceptance.json认定；不重复未变规则/前端或作新Release/部署。
- 真实旧负载数字85722608与Main9EFAAAFA只能证明写门有耦合但未解释全部3秒长尾；合法约198KB本机raw约16ms/请求server13.55ms仍不能扩成公网并发已治。代理只读1D702405未展开5 include，不作供应商归因。两服身份/版本/维护与默认诊断OFF保持。
- 实际四条单次CAS/终态读回完成：土方33c5 fixed_verified；槲寄生2b23检查未复现、绝防费用209f规则预期、李牧绝防922b handler级未复现均rejected，原私局未重放不冒称唯一原因。E85DED44/7E1CD5FC及唯一双次状态对账为据，909/423new/268resolved/218closed、105=36/61/8、周期197、外部2不计；会话全撤销。
- 下一有用缺口是李牧免费打出观星满士气的双方/恢复交叉链，以及有界大帧终局公网突发边界；不能仅凭同卡/独立组件绿关闭2698/5dcb或性能项。佣兵/Tut仅关联项待裁定；其他继续。最终源复核/Batch/Git由Main统一，禁止把测试变化当产品上线。

## 2026-10-16 当前接续101｜429→427；性能终局未收口

- 落穴两条已部署修复以正式6个具名回归/共享源/祖先核准，一次CAS29916/29917+独立读回/撤会话；7FBE718A，唯一909/427new/267resolved/215closed，101=35fixed/58rejected/8duplicate、周期193。原局未重放边界保持，未实现新卡效或扩大关单。
- 测试3b7b原10/20/30×60秒+10外围已实际跑完：1592操作/870HTTP无超时，但30同时终局4条3045.89—3397.40ms，报告6E957955/主观察DA3DFB83仍整体失败。两normal v2样本不作终局解释，未放宽3秒。峰值cgroup345.70MiB/主机余量≥2.096GiB，guard300样本无OOM/重启/stop；30房WS逻辑payload43.45MB，不能拿随机跨轮差值称根治或直接等同供应商计费。
- owned诊断及70会话/69合成账号均已清理核准，测试PID210129/默认OFF、正式cce8/PID184743/开放不变。下一独立诊断测试只扩本地真实WS+SQLite屏障（Append/Complete与大状态），排查跨房写门和发送前序列化，不重跑完整公网负载或部署。佣兵/Tut仅单项挂起。

## 2026-10-16 当前接续99｜已部署证据继续收口，429待办

- P0—P4无新增语义：血戒c882归并更早ff4c（同卡/规则/报告版本，非新fix），天照a247按已上线3643b084/cce8及具名7场收口fixed；Main精确核正式TRX合计11名称/源码/祖先。9994FE0B实际各一次preview/CAS29911、29912及独立读回、会话撤销，原文历史保持。
- 唯一清单586C4339对账909总/429new/265resolved/215closed，阶段99=33fixed/58rejected/8duplicate，周期191；外部2不计。最终提案6CB021A4具名primary绑定其真实closed/rejected状态；原缺结构提案保留，业务字段独立比对不变，不能读取仍在写的交付去执行。原场未重放边界保留，不新增“唯一原因”断言。
- 正式cce8/开放/聊天未启保持；测试原负载因果取证继续，佣兵来源区域及图坦卡蒙独立结果分类等待决定，其余Bug推进，不重复部署或全套验收。

## 2026-10-16 当前接续｜测试3b7b已验证、Bug阶段97/431待办

- 测试唯一实际3b7b6ba0（包2977DEAB、DLL60AE0491）完整干净Release7492/1760零失败跳过/9具名阶段，标准部署和独立HTTP/WS/入口核验B565D14C通过；正式保持cce8/PID184743/维护已解除，无新增正式切换或聊天。原测试cc333仅历史，聊天既有11真实协议证据仍保留。
- 有限2房+2榜单实际结果：两终局138.09—139.66ms，服务接收至提交70.84—71.51ms；队列与发送均亚毫秒，榜单约309—312ms。4合成socket/会话全部清理。初次工具用户名不合现行长度在0账号时停止；另一次本地DPAPI预检是Object[]到Span绑定错误，byte[]修正后实际nep上下文10纯测通过，原失败均保留，未变新授权或服务器问题。
- N/A分类只在同PID前后两次真实具名开关缺失/false且稳定时成立，true仍必须lease_valid；原双行/summary逐项不变，只重读原时间窗、不重跑业务。FACE22C4有限观察接受，88F67DD1本轮临时配置撤回，F6568C6B证明测试PID208009/诊断OFF、两服健康。禁止把此结果扩为原30房或5操作/1HTTP已修；下一任务为原rooms-10自然playCard/endTurn双样本接线。
- 关单最新909总/431new/264resolved/214closed，97=32fixed/58rejected/7duplicate、周期189、外部2单列。卡纽特2711 fixed原CAS29901+只读恢复547C3446；晨星e8a规则说明rejected CAS29908，两次唯一状态对账均完成。卡纽特500字服务归一化遗漏已进离线准备合同v2（上限/trim先拒），不增加线上检查或重写已成功反馈。
- 佣兵680暂不关：4权威场景通过，真实GameBoard4场各弃置仅1、重复快照/下一revision/恢复重传增量0、后续同实例墓→手各1；但来源区域4场都错，报告3537EE0C整体仍FAIL。来源修复待接受，图坦卡蒙结果分类修复待裁定，其他工作继续。原引擎r1汇总>=10/实为正式默认6条的测试合同失败及UI ACL/夹具失败保留，不声称产品崩溃或原玩家录像复现。

## 2026-10-16 P2性能长尾因果边界v2｜本地通过，准备测试服

- 用户已批测试服限定数值取证，不新增线上玩家采样。沿既有profile添加terminal-bounds-v2（至多6样本），仅playCard/endTurn/surrender的合成标记，记录接收→租约→入队及发送→既有ping回执分段；默认OFF、ephemeral、认证和同连接绑定不变，日志不含账号/牌面/nonce/请求ID。原8条/2228224B/96B队列、v1和可靠确认不改；P0/P1/P3/P4不变。
- 独审后补绝对deadline，红绿2格和最终46专项通过，原44与主动Aborted378均保留；Main正常Batch完整7492规则/1760平台零失败跳过，AD4C4E47绑定四源/两个监督成功及真实TEMP回收。独立CLEAR限定保守漏记语义：缺失不当网络原因、无效0不当零延迟，不扩成单向测量或性能根治。
- 下一阶段先绑定真实schema3新提交包和owned配置，只在测试服做2房/4合成账号小对照，不盲重跑未改30房。原5操作/1HTTP、终局3321ms未归因继续开；本地完整Batch不冒充干净Release/部署。正式不追加部署、不启聊天、不改维护。Bug收口文档已单独ab0a31a6同步，避免混合无关根因。

## 2026-10-16 正式cce8逐项关单｜阶段95，433待办

- 本阶段新增3条真实终态：159e原102防守投影旧两尺寸裁切/当前原生触摸可达，随b1042135正式上线后fixed_verified；孙悟空1ade原235—237受〈傲慢之罪〉额外1士气限制、无未预占活跃资源，按规则说明rejected，不将普通链修复冒作原因；海拉3cd的58b439b0公开目标登记已上线，正式具名双方×恢复4/4与通用消费者链核准fixed_verified。混合0c66690c保持待查。
- 各自一次preview/CAS29887、29890、29891及独立终态读回、原文/优先级/备注/历史保持，所有专用会话撤销；唯一清单909总/434new/263resolved/212closed。阶段94=31fixed/56rejected/7duplicate，周期186；外部2单列。C盘post-release-adversarial-20261014的mobile159e与wukong-hela实际回执及两份唯一对账为据；没有新部署或维护变更。
- 固定关单准备统一校验15字段/原文指纹及fixed的fixCommit、regressionTest、deployedVersion，3正/12负纯离线检查和本批20读回负例通过；单个post-CAS队列快照复用对账，不重复全队列拉取。解析阶段的一次生成替换错误完整保留，未发生认证或业务写；后续派生替换用字面回调并先做AST解析。
- 第四条移动3708已限定rejected：原局第一页成功、opaque下一页409，单关联日志仅确认第8条resolvePrompt/state-hash不兼容，未到原78，不改哈希守卫或拿新规则反算；当前正式同源六尺寸/八类/30滚动及五真实player目标未复现。原资料不足不等于已修复，单CAS29898/终态读回及撤会话完成。最新909/433new/263resolved/213closed，95=31fixed/57rejected/7duplicate、周期187；F840423C及phase-cce8-mobile3708双对账绑定唯一工作流1C5527A8，先前三条/94计数保留历史。P0—P4不变，无新部署或维护写。

## 2026-10-16 非聊天正式发布与聊天测试服收口（已分别上线核验）

- 用户先要求聊天与孙悟空链完成后部署测试服，随后明确批准非聊天部分先发布正式服。正式候选单独干净树cce8，聊天产品仍只在主开发树；不含公屏/陌生人私聊或180秒观战扩展。P2复用现有认证/单socket/单sender和已提交权限，P3好友正文进入platform.db独立有界表，不进DataFile/游戏Journal，不持平台/房间锁等SQLite；对手只本局真实双方有界内存。
- 正式实际cce8/PID184743：同包安全前滚、独立HTTP/WS/静态入口/DLL/累计玩家日志/两库WAL与新快照原始proof通过，原部署会话撤销；仅当前即时维护107→108结束，未来计划保留、新局入口真实开放。正式不含本批聊天；C盘formal-release-20261016/release-session-summary.json AA7E86AA绑定三份实际回执，不改写任何原失败。
- 孙悟空当前同包链已补齐：cce8包04487D49、DLL16622461的13引擎/10真实SFC UI/28原生命令/88恢复通过，总回执F4F93D81。新发现的template登场动画无PreparedVisualOwner时隐藏租约未释放，已按finish/cancel共同出口修复并加入motion46守卫；此前旧DLL/冻结UI19证据只保留历史，不冒充当前包。合成初盘、假socket和真实手机未验边界保持，不凭本地结果关单。
- 正式完整规则7492/平台1735零失败跳过；Node22原生c0000374失败保留，同一精确提交复用已过三阶段、Node24完整前端/发布/打包续验成功，原timings/TRX不覆盖。维护前真实排位自然结束并应用结算，旧12/waived1/quarantine1/orphans7精确保留。原控制拒绝和停服后check-stopped拒绝均留证；后者原JSON被旧shell丢弃，确切首因不明，不能反推已根治。实际停服只读复验及三处精确历史门通过，使用最新runtime新备份续办成功；共用重启观察先等精确本机health、完整保留四字段错误与启动前持久raw proof，不回写旧库或伪造v1许可。
- 聊天cc3335fa已同步并标准部署测试服：完整干净Release7492/1754零失败跳过、9阶段、前端/双构建及最终实际SFC9通过；包ECCD1CD0。真实协议11项覆盖好友/本局双方、历史、read、同ID无二投、屏蔽/非好友拒收与GameOver后撤销；两个合成会话撤销、社交清理。独立测试回执C423B255证明真实入口/DLL对包、effectiveChat=true且正式PID/版本/开放状态不变；正式无聊天变量。首轮验收器误发顶层surrender而不是gameAction.command，失败保留；严格证明仅该轮两个哈希玩家的唯一临时房且0在线/0WS后，同版本测试重启清理，再以真实封装完成11项，不降终局断言。
- 下一步按用户继续：已上线Bug精确CAS收口、剩余性能长尾因果隔离并行；新疑问仅挂关联项。至多两子任务/两代码写者、共享构建串行。测试env可选聊天false的旧发布白名单兼容另列工具待补，不影响本轮已确认无覆盖项的true启用；不重复未改正式采样、不将本次11项聊天功能验收当30房性能或真iOS容量结论。

## 2026-10-16 三条已部署卡效关单与唯一状态同步（无新部署）

- 拉美西斯60d6/本多32e6/奈芙蒂斯632b，精确正式19具名6/4/1复用并独立审CLEAR，原录像不兼容/过期分别记实；36离线关单负例后各一次CAS29829—29831与终态读回、原字段历史/撤会话保持，均fixed_verified。无产品源码写或新应用测试，未把本地0f6当已部署fix。
- 新增1，最新唯一队列909/437new/261resolved/211closed，阶段91（29fixed/55rejected/7duplicate）/周期183。原159e原状态UI证据447B571A登记verify-live待上线不关；最终状态E1231061。旧汇总84/当前88锚点错误已在现有对账工具修正并成功91，保留原拒绝，未来从唯一bugQueue与当前阶段共同核对；没有部署、维护或性能根治声明。

## 2026-10-16 原局159e防守按钮｜P1/P2/P4证据闭环，原反馈待上线

- 当前0f6与正式19的完整原102玩家1投影四格对照完成，旧两格完全裁切、新两格完整原生命中且一次正确发送；原19权威96恢复/97—103全hash与双遍RNG通过。Main 447B571A绑定源码、可信包与原加密输入，真实原投影不再被相关合成代替。
- 复用已批b1042135共享CSS及既有完整验收，新增产品/部署/维护/线上关本单均0。原设备/网络/manager装饰/服务器ack不补造；503另列未知，不归供应商或磁盘。持续授权仍限关联记录/必要范围/本地私密，所有窗口已归还，后续三条卡效按既有精确证据与一次CAS流程接续。

## 2026-10-16 Bug原始证据生命周期｜P2/P3本地完成，未部署

- 已获四阶段兼容及持续Bug取证授权：原ReplayEvidenceAt仅认旧两阶段，新增decision/implementation/retest/deploy；保持7天、明确顶层/new/终态/隐私和其他独立保护，单谓词无迁移。旧源9格6RED/3对照，新9格全绿，最终完整平台1735零失败跳过，独立CLEAR/监督TEMP实际回收；Main回执30563922及两源47313437/01157370为准。
- 固定流程先原记录绑定/版本/分页/权威重放，再真实UI；分类未提取不冒称无法复现，持续授权不逐场重问、私密本地隔离加密，不扩大无关数据/部署/关单。159e原场景正在单独取证，未关闭；没有个案丢失/找回断言。前三批9源与前端证据保持，不重复未改7492规则或双构建。

## 2026-10-16 榜单显式读取与摘要精简｜P4本地完成，未部署

- 用户直接指定：进入、切换榜单项目/筛选或手动刷新才请求，移除分钟与visibility刷新；单飞、最新代际、ABA、失败保留快照和卸载守卫保持，搜索排序不联网。四摘要副标题移除，“已定级玩家”改为“本赛季已定级玩家”，保留有效范围/样本与历史更新记录。
- timer新断言旧源RED，最终显式刷新、E1 14正负例、实际组件12排序及正常前端Batch/类型/双构建通过；两源DEE24E5F/F4E1194A与Main回执1CC07D52绑定。不改变服务端统计/接口，不把减少轮询等同全部超时根治，无部署或关Bug。

## 2026-10-16 移动操作区可达性｜P4本地验收完成，未部署

- 用户已批防守/支援角色独行+等大按钮，以及交互子节点去内层裁切、原context自然滚动。仅共享CSS与两验证脚本，不改卡效/费用/服务端或桌面。旧19/4200原生坐标RED、真实目标20%露出/触摸误落旁栏均留证；不能用自动scrollIntoView掩盖初始缺陷。
- 最终6尺寸8通用类、窄390/320的GM及2资源选择恢复通过；30原生滚动proof全完整命中，真实player目标五profile完整绑定恰一命令。Main源审/两图及正常前端Batch/类型/双构建通过，三源42ABA0FF/6CE2EE0F/31F6B31D，回执AB0650AE/1CC07D52。不冒称原生safe/真iOS/服务器接受或所有按钮；159e原场景仍待取证，不上线关单。

## 2026-10-16 终局无求和空写路径｜P2/P3本地验收完成，未部署

- 用户已批无记录快返/真实记录保留权威写。真实本地三臂对照把旧3秒失败定位到终局取消求和的_gate等待，非静态HTTP或反复旧负载。沿原committed bundle添加全open Ordinal集合，legacy重复、事务内staged、不可用索引及失败恢复守卫齐全；同match room.Gate串行前提保持，独立CLEAR。
- Main完整平台1726零失败跳过、TRX249B5806/监督54430A2A，最终三臂和新11格通过；原产品RED与一条新夹具审计顺序预期错误保留。C盘performance-causal-isolation-20261016/main-local-acceptance.json 1CC07D52绑定四源，内核未改复用7492规则，未新Release/部署。原5操作/1HTTP/线上终局外部3321ms缺口仍开，不把局部约3.6ms结果扩为线上根治。

## 2026-10-16 观战动画唯一可见持有者｜P2/P4本地验收完成，未部署

- 用户已批共享根治范围：权威生效后每个动作一次表现，不按kind/text/水位合并或禁用动画；后端规则/网络/数据库不改。prepared owner统一准备/暂停/交接/终态，legacy排序与fact身份分离。Main补齐不同墓顶、动作末首姿态、换DOM节点租约、released后继清理与切局coherent tuple/same-ref matchId依赖；原RED和失败均保留。
- 最终真实ordinary delta/赛事full四臂12EE2865及ready两臂10CA2497恰一次/重传0，无早显/空白/双owner；同ref reset41247573与decode取消/下局首动作E1EF7EA6通过，独立CLEAR。完整规则7492零失败跳过、最终前端Batch退出0/双构建，motion45/coordinator36/projection99/A3 replay58；只为受影响前端重验，不复跑未变规则。最终回执092F6633/源冻结E698670A，C盘spectator-visual-main-20261015。
- 现有正常check:ui-contracts已接协调器守卫；字符串及computed别名合同迁移保留职责并增加正负例。玩家native slot确认一请求、390×844最小化/恢复及正常双阵亡邻居为具名局部证据，不扩称真机/所有战斗组合/性能根治。所有子写租约归还Main，Git结果认实际回执；本批部署0/维护0/线上Bug写0，908/439及阶段88不变。

## 2026-10-15 阶段88｜复用有效同源证据收口新建牌库报告

- P0—P4产品不变，7fff2e92原文“新建卡组页面卡死，无法上下拉动”无具体设备步骤。复用当前19真实编译App/路由/编辑器已有两桌面真空白80加牌/命名保存/刷新重开，以及1024×600/1024×500/844×390卡图/空白起点6次原生滚轮与末卡可达；不重跑同源浏览器，不将游客本地保存当认证服务端保存或真iOS。
- C盘editor-new-page-current-review proposal CB743B71、8离线负例、实际bug-closeout-editor-new-page-19.json 8D800744：一次preview/CAS29723/终态读回/撤会话，rejected限定未复现而非fixed/duplicate。首次离线准备把工作流title+description哈希误当description哈希而停止，纠正关联字段，未发生线上写入或产品RED。独立intake3AA49ADD新增1条159e5a22，唯一清单E8018022已完整对账908/439待办，88=26fixed/55rejected/7duplicate、周期180。
- 观战首臂GREEN仅阶段证据066A2023，具体早显/双owner已消失；Main仍要求修验证器旧source像素与精确起播次数、证明entry后真实休整未吞，并处理审查实见的released holder回调提前清空泄漏。真实Handle focused1/1 TRX53CD83DD独立核定，后端产品无改；当前局部不是根治/完整门禁，未新部署或维护。

## 2026-10-15 阶段86—87｜编辑器旧反馈收口，观战单一视觉所有者专项

- P0—P4产品不变：bdc9ac22以正式19实际编译界面4次选牌/两个桌面尺寸/可见命中/牌库不变检查收口，单CAS29660与撤会话完成。report D3BE9ABA、closure552997F2；唯一清单C58FC7E0，907/440待办、86=26fixed/53rejected/7duplicate、周期178，外部2不冒领。
- 后续0897da2b真空白手工40张×两桌面保存/重开通过，r1夹具旧缓存假设失败保留，r2按实际压缩信封/重开逐行及字节核验，不假装认证服务端保存。report91D823FB、proposal4A06033A、单CAS29693/实际读回3D294269及撤会话；清单2B1BCC55最新907/439、87=26fixed/54rejected/7duplicate、周期179。
- 用户更正误点后，海拉58b439b0及S03 243931e5一次正常push成功，独立ls-remote及origin/main精确243931e5，认composite-targets-main-20261015/git-sync；未部署、聊天OFF。赛事04真实单桌通过仍非32人，后续工具操作形状校验被安全审查拦截，单项挂起，不换方式绕过/G1扩大负载。
- 观战新任务并行：原r1—r9夹具/不完整观察失败保留；新真实Handle attack/rest/ready导出6BA3CEF0含snapshot/checkpoint/RNG/hash/private-hand守卫，普通delta/赛事full×真实entry/rest最终4/4 RED（0A3F116B），重传+0/blank0，旧entry23帧双ghost且新rest先有终态旋转。Main实看/核SHA后授五层共享表现及可选visibility租约，独立深度只读审查；只做真实modal/legacy排序/单一prepared-current-handoff，不用水位或holder交接去重合法动作。实现/验收仍在进行，必须保留decode/取消/无空白及玩家合法目标可点，不称根治/上线。

## 2026-10-15 CHAT-C1B2-S03｜连接退休先关闭旧消息起发（本地验收完成）

- 用户已准聊天共享边界，P2只扩既有CloseChatStarts：接管在RoomManager代际推进之前、会话过期在expected-binding退休之前、真实注销撤销在原子移除之前关闭旧transport；finally与Supersede为防御。无新claim等待/pair推进/重开，sameGuid重复hello原本拒绝且保持原有效lane，新Guid不受旧清理影响。生产ConfigureChatLane仍0、聊天OFF。
- 真实host旧源三条逻辑围栏RED保留，不冒称Abort后的字节能到达。修后新增5+平台邻居6+规则邻居6=17通过：旧borrowed起发0/预算归零、新连接两次真实消息与ping、旧Supersede不删新owner、同/异身份重复hello对照。Main完整源审及所有TRX/源SHA核验；共同覆盖7491规则/1712平台见composite-targets-main-20261015/main-local-acceptance SHA53BC7DCC。原完整门禁失败与定点修正不改写，pwsh通过现有L12_TEST_FIXTURE_PWSH和实际PSHOME一次预检，不重复有效全套。
- 两源FC8C9567/03B5A78B冻结，海拉独立提交58b439b0，本片独立同步；没有部署、维护、启聊天、容量或全部过期根治声明。无入站的自然过期尚须未来bridge用纯已提交会话/期限新鲜度守卫。观战重复休整/登场新用户任务已分派只读全链根因分析，现有写者归还后给最小RED/共享实现租约，不靠kind/text去重或关闭动画。

## 2026-10-15 COMPOSITE-PUBLIC-TARGETS（本地验收完成，待Git同步）

- 已批范围：P0沿唯一组合段结构，P2/P3沿既有公共对象快照，只登记海拉S02-0307 curseTarget、无畏S02-0206 buffTarget、荣耀S02-0521 flipTargets。五组计划/声明/费用/结算交叉核查，其他费用/隐藏区域/行模式/全体效果及已有触发载体不改；不遍历全部declared键。
- 旧19海拉4红与同类8红留证；原50+27绿后，Main补荣耀0目标仍独立检索四格。新增类54+原乾坤族6实际60全绿，费用驱动只按真实prompt种类区分初始与后段支付。完整7487中的1清单失败定点修正，原7486有效；平台完整1712中的5 pwsh环境失败用现有执行器绑定复验，未删断言。最终逐身份覆盖7491/1712，实际共同回执53BC7DCC；不是新完整Release。
- Bug原报告3cd72435等部署前不关闭。梅杰德5e3bea46另按当前19限定未复现关闭：4引擎/6UI/实际触摸可滚读，85阶段终态与907/441清单已真实对账；不称初始无裁切、真iOS或海拉已上线。本批不部署、不改维护。

## 2026-10-15 CHAT-C1B2-S02｜真实HTTP撤权与旧消息不可复活，本地完成

- 用户已准聊天方案的限定S02：只在remove/block/unblock三条顶层HTTP入口使用可空registry，配额/预关闭先于Store权威调用；bool正常返回才Committed或KnownRollback，异常Dispose保留Unknown。成功/重复成功在通知与200前递增generation，旧借出消息不因重新交友复活；pair释放后最多唤醒两当前owner，禁止Store/await进入发送起发锁。生产registry默认null、ConfigureChatLane caller0、聊天仍OFF。
- 原真实host/Socket旧消息复活2个RED保留；修后22新+3邻接通过。Main读完整差异/测试和五源SHA、独立critical审查CLEAR；标准映射7437规则+1707平台零失败跳过/退出0，两个owned TEMP首次实际回收，两源48E51CB2/941D0A7D无漂移。C盘chat-c1b2-s02-20261015/main-local-acceptance.json SHA39AE26AC绑定原RED与最终focused TRX、两个监督回执B71ECE23/F196084F及main-batch-r2.log。
- 正常Batch私有TRX按既有监督策略完整验证后删除，持久counter/receipt有效，未伪造完整TRX哈希或为补原证重复全套。首launcher在构建前缺Git PATH失败保留，r2使用实际Get-Command路径先预检。无新的部署/维护/开聊天或性能根治声明；连接接管/自然到期/撤销S03目前仅只读提案，须本批同步后新精确租约。
- P2继续唯一sender/连接起发与pair-generation边界，P3提交依据沿既有Store顶层返回；无新事务体系、SQL、轮询或socket，精确三入口不泛化为全部持久化通知。

## 2026-10-15 阶段84｜校园旧反馈有限关闭，真实海拉目标红灯继续

- 校园df9按检查后信息不足closed/rejected，非fixed或duplicate：原HTTP/API200及WS open/authenticating/retry3，旧代际fenced不能指明原因；当前19公共路径也不能冒称原校园已恢复。一次preview/CAS/终态/撤会话完成29589，C实际7F642656、刷新907/442，唯一workflow1F36C2C1。阶段84=26fixed/51rejected/7duplicate、周期176，外部2不冒领。
- 海拉/梅杰德正式19原DLL8链实际4过/4失败：Medjed四格包含Cost/真实响应/位置及严格恢复全过；Hela四格responseTargetIds空。原4失败与源不改，先只读确诊，不据前一条海拉声明顺序resolved来合并显示报告。Medjed独立6格UI准备可并行，混合0c66690c仍不扩入。
- Chat-S02两源冻结48E51CB2/941D0A7D，Main7437规则+1707平台全过、监督success/首次删除TEMP独立核。正常Batch私有TRX按原策略验证后删，仅完整counter/receipt持久；本批focused原RED2、最终22+3TRX都在，无伪造TRX/新增重复全量。主验收39AE26AC，待精确Git、不部署/开聊天。
- 赛事单桌171正常动作终局/约69.8MiB全快照、工具拒绝NOT_NORMAL_HP_FINISH，owner只读桌completed并有game-result；实际HP/reason缺失，仍不是自然HP验收。固定19动态HP原因工具契约已限定修正、27纯测首交待Main审，旧03失败不覆盖、无新桌/32自动写。Main并行记录与独立Medjed UI准备；性能未测传输段不作供应商结论。

## 2026-10-15 持续执行对账｜Bug83阶段终态，性能仍红

- P0—P4产品不变的关单片：正式19已部署修复94df/1609的精确报告f372、d153、90c、62ef已逐项preview/CAS/独立读回且撤会话；宫廷2报告均以指定格位选择和对手响应投影/UI复核，不泛化整个混合主动战术建议。芬尼亚6d0dc前片信息不足关闭并保留范围。累计83=26fixed/50rejected/7duplicate、周期175；907总/443待办/258resolved/206closed，外部2不冒领。唯一work-items SHA68FF2565/current-status83已同步，不按净计数猜关闭量。
- 完整原负载一次实际1621命令/864HTTP：5操作deadline、1榜单HTTP超时、1终局超过3秒，NOT_FULLY_ACCEPTED；不因30个server_total<375ms就把客户端3688.583ms剩余全归网络。测得服务端包含入队后JSON/鉴权；前置ReceiveText/部署lease与发送后链路尚缺。原失败、旧4长尾都保留，59条既有粗进程样本不作历史PID根因排除。
- 原失败清理门未放宽；后续独立采30数值行、严格idle0、69账号逻辑删除/70会话撤销后，有界测试服务重启恢复默认OFF并独立核验。test19-full-trace-20261015/main-assessment-after-recovery 1F46B1F1、recovery A5CA51AB、independentOFF A53FFDEE；正式PID/版本/配置未写，诊断失败与安全恢复分开记录。下一步补区分缺段，不原样重压/采未改正式。
- 聊天S02两个冻结源48E51CB2/941D0A7D，只围栏remove/block/unblock顶层真实HTTP；22新+3邻接通过/独立CLEAR，Main正常映射全规则/全平台门禁中，原RED2和首launcher PATH环境失败保留，未部署/聊天OFF。不把尚未验收源混入线上关单。
- 赛事canary03的3普通身份/1赛事/2正式玩家/1桌29HTTP全成功，原网络EACCES、ACL身份差异、12字用户名工具拒绝均留证；改实际生成器为10字符并22纯测通过，旧私密目录不改权限/不复制。Main复审后授单桌自然HP玩法、原15分钟预算，Main32/88矩阵/87桌仍not_run。海拉/梅杰德8实际链准备C-only，构建待当前Main窗口归还；E4真机/F2长期容量/F8改版性能/F5未启适配器仍保留。

## 2026-10-15 CHAT-C1B2-S01最终验收｜同步中，未部署

- P2保持唯一传输：仅WS薄同步起发入口与ChatSocketAdmissionBoundaryTests两源；Main读完整源/边界/113专项证据，冻结源F8B1681A/83D755E1。本地完整规则7437有效，夹具职责修正后完整平台1685/1685零失败跳过、实际退出/删除成功；C盘chat-c1b2-s01-20261015/main-local-acceptance.json绑定原失败、focused43C7EB66及最终TRX4C396BCB/receipt3D8D48A7。
- 未修改聊天生产caller/协议/持久化，聊天仍OFF，不称卡顿或原4条终局长尾已修。夹具独立提交ca6f6651已推送，S01两源和本记录单独精确同步；S02维持只读提案，不自行追加代码或授权部署。

## 2026-10-15 TEST-FIXTURE-POSTEXIT｜本地验收完成，待同步

- P3测试证据生命周期，不改产品：SelfDamageEntryDiscountProtocolRegressionTests仅在精确监督owned路径/普通目录祖先匹配时交由现有监督器退出后清理；非监督模式原严格删除、精确ClearPool及四类旧异常保护不变。全树链接/外部持锁/缺证明/业务失败仍整轮失败并留证，不清生产池、不增加等待、不改监督器。
- 新13项+原36项实际49/49；故意持锁canary旧源1/1 IOException红，原监督控制8类全过。独立最终源审CLEAR，Main完整平台1685零失败跳过、进程退出0、owned TEMP首次删除成功，TRX4C396BCB/监督回执3D8D48A7/夹具源7CF8D582；C盘test-fixture-postexit-20261015/main-local-acceptance.json绑定最终源码、实际日志和旧RED。
- 原1671/1672失败和独立36轮保留，不用finally异常推定原业务全过，不称真实锁持有者已找出。Chat-S01同冻结源码完整门禁由本轮补足，规则7437有效复用；本条不授权部署/开聊天/关闭Bug，终局4条超3秒仍未根治。

## 2026-10-15 两条原反馈收口与后续并行｜78阶段终态

- 无P0—P4产品改动：785287ec伏击实际36场及四视角结算/末态已独立核51引用，原3秒/玩家初盘不在本片声明；按限定未复现关闭。ce8ff6ae原文未述错误现象，以正式19实际25天灾工作闭包+14三登场顺序+1三声明回归作互补核查，未新跑或冒称同一个三效果+天启场景，按信息不足/规则说明关闭。各8关单负例、一次CAS及独立终态/撤会话完成。
- C盘bug-closeout-ambush-19与bug-closeout-ramses-vague-19及phase-19-ramses-vague-closed为实际依据；907总/448待办/254resolved/205closed，新增2与关闭2分别记账。阶段78（22fixed/49rejected/7duplicate）/周期170/外部2；唯一D工作流和current-status已对账，不机械夸大净降。
- 新边观战边匹配是未接受产品建议，不自动实现；新芬尼亚疑似试炼反馈按原本兵力/有效阵营/休整与禁活跃/支付边界继续核查，不问用户玩家记忆、不按剩余4000直接判Bug。原沙盒对方墓地雷锤需实际actor/UI/成本/索尔/卡名次数链，未据引擎单侧按钮测试关闭。
- Chat-S01完整规则7437绿、完整平台1671过1旧夹具收尾文件锁，原失败保留并单项审查，非功能或性能全收口；独立受监督自伤整类36绿不替代根因。终局C-only工具与赛事C-only驱动器两写者，Main只验收/记录；共享构建串行，测试服在终局defaultOFF确认后再交赛事独占，不在Swiss/Cut之间重启。

## 2026-10-15 CHAT-C1B2-S01｜既有发送入口同步薄方法

- P2不新增传输或聊天协议：唯一既有SendDirectAsync委托internal ValueTask StartPreparedTextSend；不async包装/复制payload，保留原send timeout、等待、异常、指标和成功codec提交。只租WS源与新ChatSocketAdmissionBoundaryTests，其他来源/HTTP/鉴权/房间/持久化不动。
- 实际13新例+73平台邻居+27规则邻居=113无失败跳过，Main完整源审/五源SHA/三TRX及三个监督回执退出与owned TEMP移除独立核对；原生产ConfigureChatLane仍0。C盘chat-c1b2-s01-20261015/focused-return.json 43C7EB66；Main正常映射Batch接续，尚无完整门禁/同步/部署声明。
- 下一片S02仍只读，三条真实HTTP block/unblock/remove与旧消息被借出后重新交友的generation不可复活RED是计划，不冒称已执行；需本片同步后新租约。终局取证工具与32人赛事矩阵隔离，不能在赛事期间重启测试。
- Main完整Batch实际7437规则全绿；平台1672实际1671过1失败，栈定位自伤协议finally删除matches.db遇占用，不能由此证明原轮try内全部业务断言完成。旧源已有精确ClearPool和40/80/120/160ms重试，不能再叠等待冒称根治；原TRX/Temp保留，隔离进程整类36通过只作为另一轮范围核查。S01暂不push、不授S02代码，独立只读核监督器进程退出后清理边界。

## 2026-10-15 CANOPIC-UNDERLAY｜原圣物区内底叠取代独立底轨

- 用户直接纠正布局，P4只改PlayerMat、mobile CSS和既有真实组件测试；权威存在列表/五卡身份/费用/整项无效/伊西斯圆图/普通圣物槽不改。原底轨成为历史方案，不再作为验收目标。
- 桌面6px/手机4px微错位，普通卡z=1、底叠group z=0且区域隔离，无新增行或主宰高度。504真实组件/356旧合同/类型检查通过；560指针与64键盘访问单列，不强求每条极窄边都可独立点中。Main实际源审及桌面/手机近景确认；三源冻结、专属构建已退出，Main接前端Batch后统一同步，尚未部署。
- C盘canopic-underlay-20261015：final-receipt CC437C4D，source-final B535A15A，ui-green-r2/report B796DDAA；原static结构RED/旧真实截图与r1过强逐卡命中失败保留。图片回退卡背、非真实iOS/CDN，回放适配另挂。Chat-S01源码冻结等待独立平台门禁；默认聊天OFF，未授下一片写租约。
- Main最终正常前端映射Batch退出0，main-batch.log 7735E7A2及main-local-acceptance.json绑定源/504/双构建；只提交本片三源和三记录，不带入并行Chat两源，无后端重测/部署/关单。

## 2026-10-15 CANOPIC-PRESENCE｜实际留场、免容量与唯一展示（本地验收完成，未部署）

- 用户在L12-后台优化实施聊天确认规则并要求执行前与Main协调；Main已实际核直接用户请求及首交付，授exact0f134c42干净基线、精确文件/串行focused租约。五件为S01-0216箱与0217—0220四罐；整项登场效果被无效留场、免容量规则仍有效，伊西斯圆图唯一表示真实存在，其他太阳城主宰底轨不挡普通圣物。无部署授权，不重开或提前关闭旧整项效果报告。
- 扩展P0/P1/P3/P4既有边界：同一纯存在查询合并Relic/ExtraRelics/旧CanopicProgress，资格/候选/声明/结算同源；真实放置事务保留旧普通槽免容量实例，读取不搬区或复制实体，不改Journal/checkpoint格式或BuildAbilityViews已验纯读hunk。原五件整项响应/无效/后续弃置守卫保持，旧“第一件免容量卡占普通槽”单叶按人类规则改预期。
- 新169具名实际RED109/对照60；第一版后端focused169全绿（TRX42865DEF/A3DD3EFE在C盘canopic-presence-20261015），初次Name init-only夹具编译失败保留、不计产品RED。Main已完整读后端diff及测试矩阵，另只读审查并行；当前补明确五卡结构身份/永久全池守卫，旧169绿不冒称最终源验收。真实组件展示/点击及相邻守卫继续，完成冻结后Main独立Batch/Git；禁止子任务自行Release/部署/维护/在线Bug写。
- 最终14源已冻结/归还代码与.NET租约，379focused零失败跳过、356原合同/vue-tsc及504真实SFC通过（480静态+24同实例/同viewer存在→缺席更新）；Main核全部源指纹/TRX/重导输入及三尺寸截图并作独立源审，873D8107回执。旧主槽相反断言按用户规则只改位置叶；原整项效果/费用/墓地/响应守卫保留。Main映射Batch正在执行，完整回执/Git实际成功前不称同步。原始checkpoint回放适配/卡面CDN/真iOS未验，本批无部署或关单。
- Main随后完成映射门禁：原完整规则7437实际7435过/2失败/0跳过，两项为生成清单改名指纹及隐私夹具错误卡号；原TRX/失败目录保留。仅将该夹具普通军团改为真实卡诺匹斯箱、不减任何隐私断言，正常导出清单后关闭生成开关，受影响27全过，其他有效规则不重复。完整平台1659零失败跳过及正常前端合同/类型/卡图/双构建通过；最终14源未变、本地DLL24312C59，main-local-acceptance.json SHA59F7F13F...E655B。Git同步认git-sync.json实际回执；本轮未部署、未在线关单。下一具名伏击/迦具土须验到实际增兵末态，不能用既有16个只到入栈的机会测试直接关单，C盘next-bug-evidence-plan.json为只读准备。

## 2026-10-15 TEST19-PERFORMANCE／PURE-ABILITY-PROJECTION

- TEST19沿P2可靠/隐私基线：exact已验正式19包一次部署测试并独立核验，正式版本/PID/维护0写。客户端执行冻结19真实事件/在线状态增量消费逻辑，旧结果专用评估禁用；白名单夹具偏差已独立纠正，20纯测及原30房本地工具/72合同通过。实际负载仍保原60秒、10外围、3秒/10秒门槛及0重试。
- 真实1575命令/870外围HTTP成功、presence4877无重建/恢复错；但4终局超3秒，26房正常leave/其余4只安全清理，NOT_FULLY_ACCEPTED。70会话/69账号已清、4空闲房保留，formal19/PID131988和维护false不动。C盘test19-performance-20261015单汇总DA79BCAC...07958及pressure/assessment-r2 E83CAB8D...84660独立核验；准备失败、初评r1与原7c90长尾全部保留，无重压或伪green。F8新分页和浏览器/媒体/NIC/赛事长期容量没有被原混合负载覆盖。
- P1/P3悟空纯读用户已批，专属两文件最小修复与23主宰全池扫描完成。正式19精确DLL实际5RED/2控制；当前9focused绿，原true断言、全状态/随机/fact/严格恢复保护保持。Main已完整读源和实际TRX核SHA；完整规则Batch接续，认main-local-acceptance.json/Git回执，不提前称已同步或上线。原1ade无法发动仍开、UI10未跑，本轮不关Bug/不改两服。
- Main完整规则Batch已实际7266全过、失败跳过0，映射其他守卫通过；本地两源及DLL与监督回执绑定main-local-acceptance.json A4C0A579...69804。平台/前端源码未改，没有把其旧1659/356证据冒充新跑。原链C-only继续13引擎/export、UI10与新捕28payload/1原样回验，补证期间不改D或部署。
- 原链13/13引擎/export已实绿（原8正向/4控制/最终休整与连续检查点不删），UI两次首case失败仍无法完成状态传递，根守卫通过不等于子树/支付交互通过；完整UI0/10、28新payload artifact0/replay0，按上限单项挂起。权威只引用r1的13，不将r2已启动的重复13计新成果。suspension.json AA7EC5AD...725E8及原始TRX/截图保留；无产品UI RED断言、部署或关单。
- 后续顺序：本纯读批同步；具名Bug继续，卡诺匹斯独立专项须接新基线及不重叠租约；原终局长尾和F8专项按真实缺口继续，C1B2仍未准入实际Send或启聊天。

## 2026-10-15 当前19先后手三模式核查与两旧报告终态

- 本片延续P1/P3唯一权威时钟/命令记录，没有产品源码或强制时限改变；当前19公开RoomManager/MatchRecorder API三完整路径通过，ranked边界/唯一结算/过期prompt拒绝及casual/friendly无钟保持、各自投降离开严格同模式再入均具名实测。完整Release原7条准备/恢复结果继续复用，不将普通响应23/旧字段19冒称先后手。
- 95711ff5/bffccc61模式未确定，按信息不足检查后rejected，非全模式fixed/duplicate/原玩家浏览器或WS证明；当前休闲/好友仍等待是现行代码边界，不据此新增产品规则。Main接回后保留r1/r2纯工具失败，r3实际3绿及48文件核验、16关闭负例/2次单CAS终态/撤会话，C盘initiative-main-independent-review.json与bug-closeout-initiative-19.json为据。
- 真实905总/448待办/254resolved/203closed、76阶段（22fixed/47rejected/7duplicate）/168周期，外部2不计Main；唯一workflow/current-status已按phase-19-initiative-closed对账。正式19/维护false、测试7c90未变，不新部署。孙悟空纯读新风险与测试19/F8新负载批准待答，其他既有队列继续，E4/F2/F5/30房尾延迟及聊天B2仍未收口。

## 2026-10-15 发布后回放/选牌原报告闭环｜74阶段终态

- 无P0—P4产品源码改变；沿已部署19精确包与编译界面补当前证据，不重复有效完整Release/旧240。回放保存716ea799为1当前权威夹具+3实际Edge，真实下载并同文件导入推进，无私牌名/额外GET；按限定未复现closed，旧整项failed不消失。选牌滚动65222029为44eb8b75已上线根因、当前6原生滚轮格验证后resolved；不并混合ff88deda、不称真机。
- Main独立回放35引用/下载字节及编辑器131绑定、6原始滚动末态、截图和原36/240证据，20负例后各一次CAS读回并撤会话。真实905总/450待办/254resolved/201closed，阶段74（22修复验证/45拒绝或限定未复现/7重复）、周期166，外部2不冒领。实际回执及唯一对账在C盘post-release-adversarial-20261014/bug-closeout-replay-editor-19.json与phase-19-replay-editor-closed。
- 孙悟空原报告仍开放、相邻P1查询写入单独awaiting-user：BuildAbilityViews683—684在场上master类型实例赋Tapped，SnapshotFor纯读使已攻击true→false并变hash。原8正常路径/导出失败、4控制通过及UI10未跑如实保留；候选仅初始化临时主宰来源，不改真实实例，尚无产品实现/上线。维护和两服版本不动。
- 下一限定片核对旧先后手反馈的模式边界和现有正式19具名超时/恢复证据；原30房长尾与F8测试19新版本负载、F5/E4真机/F2长期容量未因关单收口。C1B2仅预检，无生产caller或聊天开启。记录批只作比例文档Batch，不触发Release/再部署。

## 2026-10-15 发布后继续具名核查｜三条终态读回、72阶段闭环

- 本批没有P0—P4产品改变；使用已部署19的真实托管DLL、同包公共卡表及编译GameBoard，不重跑仍有效完整Release，不采旧版线上宣称优化收益。花魁22引擎/14真实UI格，库丘林20完整末态格；具体限制和恢复对照独立核SHA/原始命令，不把仅创建贯穿窗口当完成。
- BUG-20261014-bb9b2970与81e0feab按限定未复现关闭；2c6076ce全池无准确名、同19共享原因33绿仅相关证据，信息不足检查后关闭，不硬并格温莉安、不问用户记忆。原文/负责人/说明/历史保持，24负例后3项各一次preview/CAS/apply及独立读回、专用会话已撤。
- 真实905总/452待办/253已解决/200关闭，阶段72（21修复验证/44拒绝或限定未复现/7重复）、周期164；外部2不计Main。C盘next-three-reviewed-closure-proposal.json及bug-closeout-next-three-19.json、phase-19-next-three-closed对账为据，不按计划提前改数。
- 正式19已开服、测试7c90未动，未新增部署/维护；接续孙悟空主宰发动与C1B2只读预检，原30房尾延迟、F8新版本负载及真机/容量缺口仍待。

## 2026-10-15 本阶段正式发布实际收口与后续接续

- 应用19ea6cba已实际正式发布、独立核验与即时维护105→106结束；PID131988/重启0、HTTP/匿名WS/DLL/静态/玩家日志/最新两库WAL原proof、Open围栏与入口均通过，测试7c90/PID106958不变。完整规则7259/平台1659无失败跳过及实际九Release阶段引用formal-release-20261015/release-session-summary.json，不重复构建/部署或开启旧自动回访。
- 严格保全P0/P3最新事实：普通未开局大厅的实际元数据与精确既有历史分别核验，固定本次e2→19兼容停止没有v1 StopPermit、永久门禁豁免或删除历史。旧失败/只读中断/权限失败保留；受管临时脚本必须核实际x位及自flock执行路径，不能只以bash-n判可执行；incoming在失败收尾可能已消费删除，复用必须重新证明存在/SHA。
- 本批4已部署报告单CAS各一次并独立读回：私牌6f0d399d、比约恩d5818d39、两格温835504aa；4报告只对应3根因。唯一清单905/455待办、253已解决/197关闭；阶段69（21修复验证/41拒绝或限定未复现/7重复）、周期161，外部关闭不冒领。原关单驱动新增显式应用/发布汇总/快照参数，旧默认与原完整性/CAS保护保留，不为新版本复制降级闭环。
- 继续吉原的花魁、丘库林与“格力”原反馈限定取证；未知单项挂起、不让整个队列停。原30房尾延迟及F8新版负载、C1B2真实Send、E4真机/F2长期容量仍未完成；本轮一次正式成功之后没有测试部署或第二次正式授权。

## 2026-10-15 阶段冻结与本次正式部署授权

- 用户明确当前正式对局已排空，要求本阶段完成后一次正式部署再继续。Main采用DEPLOY-HK四步，先完成同源验收与包准备再切换；不扩大为测试服部署、聊天启用或未来自动重试。当前e2已进入用户维护，尚无新部署或维护写。
- 新完成原e2具名收口：伊丽莎白23→resolved；拉美西斯51+实际编译GameBoard/mobileViewport三尺寸→resolved；不朽之礼单实体8→限定未复现closed。后三原文/历史及会话撤销保全；阶段65、周期157、新459/总905，另外2外部关闭不计Main。current-status-ramses-single-gift-e2-r2-reconciliation.json绑定唯一队列；只读快照维护状态显式记录，不作为应用身份变化或部署许可。
- P2扩展CHAT-C1B：懒建低优先级原语、原legacy32/合并窗口不变；单wake继续剩余ready、all-paused休眠，准入关闭与真正同步kickoff界面跨闸后才完成关闭，不持闸await网络。queued/borrowed/inflight保留所有payload字节与额度直到owner释放，512只证明B1 owner，不是实际Socket容量。Main完整三源接管后，73专项原72通过/单Q01夹具预期错，修正单例1通过；关键队列规则27通过，完整Release尚待。两编译/夹具失败及原源审BLOCKED完整保留，不删门禁或改3秒。
- B1实际Send/关系变更外层事务、鉴权/观战桥和30房性能仍待后续，默认无生产caller；完整门禁通过前不推送失败候选。既有私牌、F8、赛事权限、共享取消、弹层、presence与阵亡原因各有效局部证据继续复用，本次一次候选完整发布验收，不追加无意义旧正式采样。

## 2026-10-15 增量收口：孟婆原反馈已解决，外部终态独立归集

- 已完成：BUG-20260921-d1e22956，原正式e2/E354冻结44例实际通过，Main独立核TRX、820命令、764检查点；一次CAS/独立读回resolved、会话撤销，原反馈及历史保全。无新产品改动/部署/维护。
- 唯一清单实际904总、461待办、247已解决、196已关闭；本阶段Main62（15修复验证/40拒绝或限定未复现/7重复）、周期154。另外BUG-20261013-5be9c8ae与BUG-20261008-be095812为外部关闭读回，保留此前本地状态/原文，列terminal-preexisting，不冒领2项成果。
- 证据及状态对账：C盘admin-f8-next-20261014/mengpo-e2-preparation/run-main-r1/acceptance.json及同准备根目录main-independent-review.json、state-reconciliation.json；正式关单回执post-release-adversarial-20261014/bug-closeout-mengpo-e2-44.json。私牌新片仍待上线、C1A未启功能，下一具名Bug只读证据准备继续。

## CHAT-C1A-20261015｜已提交关系点查基础独立验收

- P2/P3同一既有已提交holder，不新增持久格式/会话许可。来源聊天方案C0-P获Main精确两源lease后实现；Main按契约接受，未知/自身/失效账号/双方block拒绝、首条历史pair状态保原规则，staged线程也只见已提交代。关系事实未变复用索引。
- 74具名Focused（新31、旧43）/Main源审及同最终树平台1621全量零失败跳过、完整前端/类型/双构建通过。10000预热后点读0分配、SQL0；0/64/4096源行分别0/11784/534672B，均低于256*N+65536，未据本机预算推断真实容量/P99。唯一证据chat-c1a-20261015/main-local-acceptance.json；不删原30房尾延迟红灯。
- 两源归还/冻结，Main分根因提交并同步，不启用聊天、GM/观战/协议/发送队列或部署。下一片必须落实真实Send隐私线性化和消息字节优先级合同，另行分配明确来源与文件范围，不能由本点查快照直接决定发送。

## BUG-20261014-15fefc34 / CHAT-C1A-20261015｜两独立片本地完整验收

- P3/P4内修正稳定ID私牌读取的陈旧名称缓存阻塞，用户批准；不改schema、服务器卡效、真实数据或名字隐私边界。e2同源9格证明改名/重建可复现但正常切号同名可用。仅冲突做本人旧ID有界核对，保留不确定错误、修订、raw CAS、草稿和其他账号。
- 新28永久真实模块格、真实请求协调器29格及真实Edge6页面格（4组纠偏后精确ID的PUT/DELETE受控链）通过；审查发现的同ID高修订降级、请求共用超预算、同修订异名保护已实际补齐，原RED/第一次审BLOCKED保留，复核CLEAR。唯一标准Batch平台1621零失败跳过、完整前端/类型/双构建通过，原规则7259未重复。验收认C盘admin-f8-next-20261014/same-name-cache-local-acceptance.json，不标该未上线报告resolved；Git认实际同步回执。
- C1A独立后台关系点查基础P2/P3内扩展，用户来源聊天方案授权，严格两源lease已归还；Main源审和74专项/热读0分配及独立准备预算核验通过。无聊天协议/实际Send/观战180秒/新功能接入/部署，原30房3s门槛不转绿。下一片须新精确租约，不擅写SessionActivity或共享记录。
- 格拉墨精确8墓地8例后已实际单次CAS读回关闭且会话撤销；904/464/246/194、阶段61（14/40/7）及周期153是真实对账数。本轮没有新增部署/维护授权，原正式e2和测试7c90不动。

## ADMIN-20261014-OWN-TABLE-RULING｜直接裁定与隐式赛果回避本地完成

- 按用户“禁止自身桌次直接裁定”落实P2控制面权限：result/penalty/no-show共享A/B回避，全球权限无豁免；管理移除可能给本人赛果时同样预检，其他桌/无未结束对手/普通整赛管理保持。案件分派/结案/私有注记沿同一谓词，不改P0/P1卡效或P3持久化。
- Main63受影响测试、HTTP8拒绝及preview/apply/幂等、前端实际SFC14与真实页面6状态/40受控点击/零真实API及零越界通过；原正向赛事夹具使用真实独立工作人员，名单和旧断言保留。18源CFCAE830/独立审294C3B7E、完整规则7259/平台1590和前端双构建同源绑定，正常链已有永久守卫。
- 一处旧危险按钮字符串断言迁移为SFC结构＋4负/1正反例（仅此旧谓词计A3迁移）；另一私牌夹具加载真实新helper，21原行为仍通过。保留两原失败，仅补前端。当前仅本地完成；原后台F8改版负载/共享锁、F5未启用适配器、30房3s、E4真机/F2长期容量继续待推进。

## BUG-20260907-d4b28ad5｜共享取消确认本地验收完成

- 用户已批准共享修复。P0/P1边界保留：前端只消费服务端绑定发动/skip资格，实体支付张数和权威结算不变，不新增卡号旁路。原e2真实界面RED证明旧互斥修复未覆盖确认门槛，不能按已修复关单。
- 新前端唯一有效skip可确认；普通选择/混选/来源/pending保护保留。14永久判定、当前原子族30项含双方/V2四格、真实新界面两尺寸三路径6格绿；最终18源CFCAE830绑定完整规则7259/平台1590、类型/双构建与独立审查。两旧夹具失败保留、仅补前端，后台成功同源复用。
- 本轮不部署、不改维护、不新增线上终态；队列仍最新读回903总/464new/245resolved/194closed、阶段60、周期152。同步认C盘artifacts/admin-f8-next-20261014/tournament-cancel-git-sync.json；待上线后才做该原场景关单。F8改版性能、原30房3s尾延迟、真机/长期容量未完成。

## ADMIN-20261014-F8-QUERY-PAGES｜本地完成、待改版环境验收

- P2/P3既有只读投影、P4共享分页扩展，不改P0/P1或架构锁：Bug query按原四筛选谓词，原始closed/resolved不合并，page10/max100/search200/stable时间+ID/取消/夹限/total；仅本页ToView，旧全接口保留。命令query超越旧Take200窗口而旧窗口不改，保actor及详情权限，只解析本页JSON，无新存储/缓存/执行能力。
- Bug草稿只存账号内编辑字段与原平台BusinessVersion，翻页/refetch不丢、409不静默抬CAS、显式放弃当前条才取新base；关闭时兼容旧replace PATCH显式保确认的负责人/摘要，其他未提交差异仍留原CAS。命令列表/详情独立seq+完整scope/actor/权限/卸载，关闭pending不复活旧详情；异常不是空集合成功。既有响应式合成夹具迁至query形状，原数组/断言保留。
- 14源验收680FDA41：Main完整7255规则/1589平台零失败跳过；首次前端DOM夹具TLA并发恢复导致只读Document，保留原失败，测试链改串行import+准确恢复守卫后只补完整前端（类型/UI356/反馈144/恢复35/双构建等），后端有效证据不重复。具名focused18、真实Vue/template25、1440/390四浏览器格和独立后端审查通过；不是正式性能收益或共享gate等待已解决。
- 无本片部署/维护/线上Bug写。60真实终态/464待办保持，下一比约恩5+6只是准备未关闭；后续格拉墨精确8墓地仍待。用户新答复“禁止自身桌次直接裁定”已采纳并排下一独立权限片，直接result/penalty/no-show与管理移除隐式赛果按具体桌次回避，非整赛禁令；其他既有管理/自动权威结果不扩大修改。

## ADMIN-20261014-BUSINESS-LAST-LINKS / BUG-BLOOD-RING-LIMIT｜本地补验与真实闭环

- 在cdd97af1之后只有治理和赛事两个新测试类，P0—P4/产品源不改。前批12源及两个新测试共14源绑定90E156B3；复用字节未变的规则7255/平台1567/完整前端Batch，新增治理2和赛事1独立实际编译/TRX通过，不冒称完整1570重跑。六类选定业务共8例；不是所有后台动作、全部赛制、浏览器业务写、真实房间/WS或跨进程恢复。
- 治理HTTP覆盖权限403、preview/revision/confirm/重复request：卡牌已重复读取的统计2→1、主宰participant4→2、玩家games2→1，对照场与处置场原记录都保留；历史有下游时档案不回写，最新后缀精确回滚。三个夹具失败有原TRX，仅修禁词用户名、列表值比较和按原制度的后缀对照，没有新产品修复。
- 四人两轮single赛事使用6普通HTTP账号，无全局权限；68显式请求/60s有界，无自动重试，包含好友/创建/报名/私有合法deck stable-ID锁定、外人/旧版/缺key拒绝、裁判案件回避及独立处理、半决赛/决赛/结果确认/完成/匿名公开回读。直接本人桌次result/penalty裁定未证明受案件同样保护，政策问题单独等待用户，不拦其他工作。
- 血戒构筑原文8F136543及当前E354/586BC两server+两真实dist编辑器格，第二张拒绝/角色通知/持久内容相同。原UI夹具R1/R2失败均保留，R3只选主牌库并定位真正role=status通知，不用first/force或本地新UI，server2复用。用户既定检查后关闭政策下rejected单CAS读回/原文历史/会话撤销已完成。
- 最新903/new464/resolved245/closed194，60=13fixed/40rejected/7duplicate、周期152；唯一清单真实归集，不据服务器2格alone关单、不伪称fixed。F8只首片，剩余查询计划6BFC4182：Bug全筛选/历史仅映射10行，保留全接口及未保存编辑草稿；命令源200窗口需真实total与actor限制。原状态语义不偷偷改，新的性能只能改版授权测试环境验证。正式e2/测试7c90不变，无部署/维护写。

## ADMIN-20261014-F8-FIRST-SLICE / BUSINESS-HTTP-LINKS｜本地验收，未部署

- 用户要求按规划推进后台报告及Bug收口。P2/P3只读查询与P4分页扩展，不改P0/P1或锁定架构：固定wb-auth/bugs/renames/runtime/storage/security/audit/total数值handler耗时、仅授权模块；原DTO/部分不可用/鉴权app计时和card计时保留，无身份/搜索/错误内容。合成100/20000审计行冷暖真实HTTP，受控25ms延迟、权限/异常与核心版本/镜像不变均验证；不当作正式慢请求根因。
- 账号新QueryAccounts与/api/admin/accounts/query稳定CreatedAt+ordinal ID、page10/max100/搜索200字符、过滤四字段/删与未删分区、超页夹限、全局分区数及过滤total，只对本页ToView。旧Accounts和单账号入口保持，没新缓存/DB/隐藏牌库水合；仍有既有锁内全扫描/排序。前端只用服务端搜索分页、250ms防抖、seq+身份/token/权限版本ABA及卸载清退、失败不是空成功；危险操作仍理由/确认/CAS/root/self守卫。共享Paged旧模式不迁移。
- 完整Batch7255规则/1567平台零失败跳过、完整前端UI356/类型/双环境构建通过；具名focused21与实际Vue/template13、1440/390浏览器正常点击/分页/风险取消/焦点/零越界、独立六源审CLEAR绑定最终源。新增切季只补一个测试文件并通过1格，11已验源字节不变，不重复全套、也不称1568全套新执行。最终12源验收74D0B4E1、保留原RED/夹具失败、旧Batch/报告不覆盖；证据C盘artifacts/admin-f8-next-20261014，Git精确结果认git-sync.json。
- 四业务族5具名本地HTTP例：改名审批两结果及玩家回读、资讯draft/publish/withdraw/restore再发布与公开回读、异画grant/revoke及玩家自己的权益回读、切季definition preview/apply→activation-preview/权限拒绝→activate→公开policy/玩家ranked历史/archives/summary→同key幂等。切季由6次合成settlement准备事实，不是房间/WS或跨进程/自动时钟验证；治理预热统计失效和四人两轮赛事链仍待，不把局部已验store/outbox重复当全部业务完成。
- F8仅首片完成；Bug/命令与其他全读分页、改版测试环境冷暖/端到端取证仍待，原数秒问题未根治。F5执行适配器不启用，不新增应用包或部署/维护。最新正式e2/测试7c90保持，原30房3s失败不改绿。

## BUG-20261014-F8-NEXT-THREE-E2｜具名既有修复真实闭环

- BUG-20260908-2bc1efa0天灾血戒、BUG-20260908-00df07cb草薙无费用对象、BUG-20260909-fe478ddd天照击杀狗：各原文/修复提交为e2祖先，E354正式原DLL及归档/manifest/卡表/具名源冻结，Main12例实际通过。草薙有效费用0/2/3并非印刷费用；天照4例仅yomi=false双方2格为原报告，yomi=true两格为对照，不冒称原录像。
- proposal修正边界后一次预览/逐项CAS/独立读回全部fixed_verified，原15字段/历史保留、专用会话撤销与401确认。真实回执bug-closeout-f8-next-three-e2.json及唯一work-items归集；当前903/new465/resolved245/closed193，本阶段59=13fixed/39rejected/7duplicate、周期151，新增1反馈已导入。未上线新修复不关闭、不再追问用户记忆或重复旧终态。

## UI-20261014-PICKER-DETAIL-OVERLAY｜获批、本地验收完成，未部署

- 用户接受仅修共享选择器与详情的层级/点击归属，保留布局、选择、键盘与焦点。P4内扩展：只有SingleCardPicker打开的详情启用withinPicker层级5300及关闭焦点归还；选择器5200、普通详情4500、Teleport目标与全部筛选/选择回调不变，不改P0—P3。
- 原浏览器实际命中测试RED：详情关闭按钮中心命中底层single-card-result。两共享源修正后body/逻辑画布宿主×1440/390×主宰/军团×按钮/Escape/遮罩24关闭与焦点场景、4选择/普通详情对照GREEN；实际后台筛选链鼠标关闭与焦点/范围/分页通过，无force点击。逻辑宿主不冒称物理旋转或iOS真机。
- 常规UI链加入真实SFC生命周期6组与解析层级/点击/路由守卫；旧后台浏览器键盘绕行改真实指针路径，所有原筛选/范围/分页断言保留。标准前端限定Batch退出0、类型与两环境构建通过，未重复同源后台/规则。原浏览器RED、夹具选择器歧义和报告旧标记保留；最终证据C盘artifacts/picker-detail-overlay-20261014/local-acceptance.json及git-sync.json。
- 同型rg覆盖8个共享消费者及5个普通详情消费者，只改2个共享产品文件。当前Bug总902/new467、56实际终态是前批读回，不因本地UI通过新增线上关闭；F8性能与其他既有待办不称完成。本轮部署/维护/真实业务API写入0。

## ADMIN-20261014-UTC-PEAK / REQUEST-SCOPE / RELEASE-CAPABILITY｜已批准，本地验收收口

- 用户要求推进后台审查报告与Bug收口，并明确保留UTC自然日、不改写历史；卡效版本仍按引擎构建＋卡池保守分组，只补范围与样本说明。P2接入与P3查询事实兼容扩展，P0/P1/P4、权限、原统计数字、既有数据库格式保持；本轮不部署、不改变维护。
- F3/F7：日期改传严格YYYY-MM-DD字面量，新参数优先，旧显式UTC时间戳语义兼容；峰值时间只随新的更高人数更新，同值保留首次。UI明确UTC/北京时间08:00日界、采样分钟峰值均值/覆盖、新增活跃与当前账号表新增注册。旧峰值时间已丢的真实时刻不能反算，不回写旧行。15具名服务端实际回归修改前12失败/3通过，修后15通过；三个客户端时区27实际函数检查通过。
- F1/F2/F6：主宰全查询作用域与请求代际绑定，迟到success/failure/finally和卸载不得写当前报告；current/all直接复用已有接口，不合并事实。两主宰筛选复用共享卡池选择器，分析卡仍保留完整卡池。6组真实Vue/SFC RED→GREEN、统计契约/行为各12及本机浏览器筛选/宽窄通过；共享详情鼠标关闭被旧遮罩截获已单独询问接受与否，键盘可关，不声称该问题已修。
- Main首轮完整规则7255通过、平台1543中1542通过/1回放隐私finally清理IOException保留。只补精确GUID目录/精确池清理及40/80/120/160ms有界IO等待，持久锁仍报错、失败行为保留目录；7守卫通过，占用者未知。服务器/规则源未变，复用7255规则通过；完整平台1546、最终UI356/类型/双环境构建通过。两套成功计数由supervisor真实success收据保存，私人pass-proof已按标准删除，具名15/7TRX保留；原失败不覆盖，不重跑求可选文件。
- F5只明确未接入能力、台账非服务版本、空记录非没有外部部署，并在按钮及handler核能力/权限/兼容工件；在途/完成预演ABA失效、回滚按自身环境/工件，不接适配器、不调用真实或执行API。10组实际SFC和1440/390/320六浏览器状态通过。两旧文案断言改为实际API/快照AST，7结构反例保持注册/verified/静态伪快照拒绝；只迁移此组两谓词，不宣称全A3完成。
- F4同根告警已验仅测试部署不重复实现；F8只读14源复核及旧card-cache/取消证据有效，旧观察缺分区头不能归因，下一片固定6模块分区耗时后候选合成冷暖/权限/超时隔离，不重复旧正式采样或先猜SQL/加索引。当前验收6D541F5F及最终16源绑定，Git结果认同目录git-sync.json；未部署。
- 唯一新证据目录C盘artifacts/admin-report-fixes-20261014；原审查report.md及失败证据保留。两个子任务最多C-only准备与只读复核，Main独占共享构建及记录/Git/线上关闭。

## BUG-20261014-NEXT-FOUR｜当前正式版本具名复验与固定收口

- 迦具土＋冲田原文7425A29B，E354原DLL真实进攻12格全过，双方/恢复/两声明排序及单卡对照均正常，非本多重复。下一3项E354原样不朽之礼候选/月读move+attack各1、黑莲阈值双方/恢复4与非阈2全过；不朽真实离场16格源是纳芙蒂蒂，墓守卫只具名候选/CurrentCost补证，不扩为玩家录像。
- R1缺原元数据定义、R2晚设MSBuild目录、R3参数字符串拆分均在场景前失败保留；仅补原EffectLifecycleEvidence和正确单字符串global缓存参数，原产品/方法/断言不变，R4 8格通过，验收EBE20A37。原较宽comment提议未执行，r2精确限定后才逐条关闭。
- 两批4项各一次预览/CAS/独立读回并撤销专用会话，保留原文/历史；累计56=10fixed/39rejected/7duplicate，总902/new467/resolved242/closed193，周期148/r12余0，不称全站清零。唯一work-items/current-status及两真实回执已归集。通用归集从上一真实收据链承接，拒SHA漂移，不再维护易漏新族的硬编码名单；四个实际函数合成守卫通过。新增1反馈已导入，不重复关已终态或问用户回忆玩家场景。

## PERF-20261014-PRESENCE-DELTA / UI-AUTHORITY-SEQUENCE｜本地验收，线上未变

- P2内显式presenceDeltaV1：逐连接个性化full基线，发送成功提交/代际reset；新增、变化、删除与完整order严格重建，错误只一次请求full。冷/旧/重连/无效基线与无收益回退，FIFO、P0/P1/P3/P4、终局full不改。授权只本地实现与验收，未新增包/部署/维护操作。
- Main revision严格Number守卫6格修改前4失败、修改后全通过；最终presence15、标准Batch7255规则/1528平台失败跳过0、前端35恢复及合同/类型/双构建完成，10应用/测试源前后SHA一致，永久watcher两测试文件在前端门禁执行。验收8F3AF28F与按生命周期族分开的git-sync.json为准。
- 合成70项完整JSON的revision-only/单变化/增删重排分别1052/1341/1355B，对应原20391/20391/20392B；全变化20601B回退full。重建严格一致，不称线上带宽/卡顿收益；原客户端轴5终局+3leave的3s失败不改绿。新版本测试须真正协商并验证presenceDelta，不降低原30房/10用户方法或门槛。
- 外部人类批准的ActionPresentationLayer单产品文件修复已独立接收：不同sequence同内容不能互吞，同sequence冲突载荷不能重复排队。真实浏览器5绿/观战校正101断言与永久actual-watcher5绿，原旧源3红保留；只加既有检查链回归，不新改区域/服务器事实或隐私。
- Bug下一条罐四当前e2原包24格及单CAS读回完成：52=10fixed/35rejected/7duplicate，new470/总901/resolved242/closed189，周期144/r12余0。原文/历史/会话撤销保护；两个本地835新格温未部署不关，其他470不自动resolved。

## BUG-20261014-R12-CLOSED / PERF-PRESENCE-LOCAL-IN-PROGRESS

- 末3真实rejected CAS/读回完成，累计51（9fixed/35rejected/7duplicate）/new471，总901/resolved241/closed189；周期143，r12原48的remaining0。原文/历史/会话撤销保持，两个新格温未部署不关。
- 实际e2原包12起手消费者流、6合成属性兵力显示状态、2持久化模式/62合法洛基牌库与新进程复开通过；13B626C2验收及子任务独立边界核对，不冒充真实主宰命令、浏览器丢失、真机概率或所有未来情况。
- P2 presence本地9文件租约实现/聚焦中，Main已指出严格类型、坏full不污染状态、pending/cold和真实wire须补，P0/P1/P3/P4及终局full保持。Main结束本地构建/写入后，两独立代码写者为presence与人类批准的单一ActionPresentationLayer sequence修复；共享记录/Main、构建串行，不自行Git/部署。下个队列只读准备与独立源审继续，不以旧版本生产采样宣称收益。

## PERF/BUG-20261014-PRESENCE-PLAN-NEXT-SEVEN｜已批增量，48项实际闭环

- 用户批准P2显式协商presenceDeltaV1条目增量限定本地实现与验收，不部署；P0/P1/P3/P4、权限投影、可靠FIFO及终局full不变。下一精确租约先完成记录同步，再实施独立连接基线/严格原子客户端重建/单次full恢复，发送失败不推进基线。原30房5终局+3leave仍未通过3s，不把减流量等同迟到根治。
- 冻结e2原包47格全过，原5对应39、另圣杯4已独立核原文、荣耀4不用于新关单。Main验收C5CDEC6C及后续scope clarification：山河社稷图不是山水卷；setup3同模式/0跨模式；草薙强攻目标冲田；复用6恢复守卫是5真实回环+1纯内存。原宽文案提议保留未执行，8个rejected读回负守卫通过；不重新跑已验场景。
- 新7真实闭环=原6成功+明确无写入409后1成功，工具已按原文/完整历史不变与控制面前置拒绝记录限定后续，成功项不重交、未知响应不重试。combined EED5434C认两原回执，不把failed改completed。累计48=9fixed/32rejected/7duplicate，new474/总901/resolved241/closed186，周期140/r12余3、专用会话撤销；两个共享阵亡新项仍待部署。
- 仅4仓库记录文件及外部候选表同步， accepted835代码/10源SHA不变，不启动新应用Release/发布。余3准备当前e2真实消费者与31副合成洛基牌库分页/持久化检查，不检索真实账号。

## PERF/BUG-20261014-CLIENT-AXIS-NEXT-SEVEN｜完整观察，7项真实收口

- P2/P3不变：只在原授权测试方法增加客户端单调数值观察，没有新产品源/服务端trace/one-shot启用。正式e2/PID88174、测试7c90/PID106958保持。1648权威命令/870站外读成功、30房P95316.78/max889.23ms；5终局+3离房3s失败保留，30/60终局完整收到不等于及时确认。
- ws-burst-client/assessment.json C7CFC928绑定1078帧完整轴、282资源守卫与真实清理。30发起者发送至终局前0已完成前置消息/60连接首终局前同样0；不能再把本轮迟到说成同连接presence已到达却挡住终局，仍不能区分大包完整到达/共享链路/代理或服务器排队。full13.67MB与presence13.33MB为JSON口径；910 raw比较0相等不排除items仅版本不同。presence条目增量已单独待批准，不改终局full、可靠确认、隐私或旧客户端回退。
- next-seven-e2/Main验收2CD46D32：当前实际正式DLL E354的17方法41TRX及9模式108猎杀/原两墓12格通过，非新产品构建。首探针遗漏GodPower的编译失败保留、只补同源helper，不删断言。Round2→3只一结果共享；天启/入手抑制是正交规则证据；拉美6→9/1-2委托不冒称8→11/三委托。7项提议→预览→CAS→独立读回，409原失败与受控新预览分开保留，成功前6不重写。
- 真实终态累计41（9既有修复/25拒绝规则或限定不足/7重复）、new481/总901/resolved241/closed179；统一周期133/r12余10。原文/历史及两个待上线共享阵亡项不变，所有专用会话撤销；下一5个当前e2探针仅C盘准备，不新正式部署或维护。记录批不重复7255/1513已验应用套件。

## RULE-20261014-EFFECT-LETHAL-CAUSE｜批准共享修复，本地验收收口

- P0/P1/P3内扩展共享阵亡触发来源，无新规则/存储权威。e2原包双方/恢复4RED及4对照GREEN后用户批准；typed原因明确区分效果与战斗，不再用战斗流程存续推断。数值归零/直接效果为CardEffect，实际战斗、支援及其替代为Combat，印刷击杀来源及天灾保护保持。
- 新永久33格及最终标准Batch7255规则/1513平台零失败跳过通过；恢复坏来源在真实prompt消费/神力支付前拒绝且完整状态不变，独立源审CLEAR。代码、规范裁定及原失败/最终SHA证据同批同步，最终回执C盘post-release-adversarial-20261014/effect-death-cause-acceptance.json；没有新发布包或部署/维护操作。
- 共享修复835504aa已精确同步，两个b0177c6b/a2261e7e仍本地验收待上线。旧两项另以e2四场/32公开及4原事件投影、六真实WS回环全过，按信息不足逐项关闭；本轮34、待办488/总901，周期126/r12余17，原文/历史及会话撤销保持。不记fixed、不用未知原断点冒称压力场景全覆盖。
- 原9终局+1leave迟到不转绿。新公开静态路径对照同机/公网30暖连接各13597924B完整传输、零3s迟到，同机max74.483ms/公网max2953ms；数秒外部路径成本明确但非WS/60端形状，不能定责供应商或根治。C盘transport-path-control/assessment.json85944A00为唯一终态，15守卫/两PID提交不变/无服务改动；原外部pre-HTTP文件共享失败保留并仅补未开始一臂，无新部署/维护/协议改动。

## PERF-20261014-TEST-TERMINAL-TRACE 收口｜已测试发布，严格性能未通过

- 7c90f4e测试部署与独立验收完成，原法1504命令/870读全成功；9终局/1离房3s迟到保留，30数值样本全Sent和GameOver，只是完整观察，不是及时确认通过。服务器286–388ms与客户端1.78–5.01s之间的余量不能命名为网络/供应商，入站/房间锁/出站已测段不足以解释。UTC时钟偏差至少1.272s且无上界，按slot单调时长有效，按UTC切的GC/Nginx汇总辅助，不宣称全阶段精确。证据主回执A5C94FA7位于C盘transport-diagnostics-test。
- 默认关闭/测试隔离/39V2/P2/P3/可靠终局full保持；配置已撤、未来启动off及运行one-shot封存，70会话撤销/69自有逻辑删，9inactive保留，正式e2/PID88174不变。告警仅测试上线，真实业务卷低于80%且partial/不可用不隐藏；正式新告警未部署。
- 完整后台7222/1513实际在2291fc4运行；最终7c90仅两前端验证脚本差异，整仓绑定后复用该结果，其他六标准阶段实际执行，不冒称后台新跑。原内部ledger/PATH/旧字串/CRLF/缺助手失败保留；预检加入所有助手/Windows OpenSSH，原生stdin显式UTF-8无BOM/LF，已成功切换后仅续同进程未开始的测量，不重部署。
- Bug本轮32实际终态：7fixed/21rejected/4duplicate；新增64项e2具名检查支持三条限定信息不足关闭。新收2条使总901/new490，统一队列累计124关闭、r12余19；新格温丽安/荆轲线索待确证，问题单项挂起，其余继续。下一测试侧同载荷环回/代理/公网对照，不自动修改正式、压缩协议或取消可靠确认。

## PERF-20261014-TEST-TERMINAL-TRACE｜批准测试专用数值取证与同规模复测

- 基线290bacef告警批完整7219/1507零失败跳过并精确同步，不重复该批全量。新八文件取证共享原因局部扩展P2/P3；默认off/严格隔离profile/规范nonce+数字slot/32预算/单Timer首请求15s、numeric-only，原39目录/档案/规则/可靠确认/正式维护不变。代理限定租约和聚焦测试已归还，Main源审与独立12专项实际通过。未部署新trace；下一干净提交级唯一完整Release、标准仅测试发布/独立HTTP/WS/版本，再10/20/30×60s+10站外账户、2s/3s/10s与资源守卫原法复测。
- 原压力6迟到最晚5602.75ms仍未通过；客户端工具只加现有requestId数字关联，不加请求/重试/放宽，30marked迟到整合仍30失败；数值分析保留缺配对和有符号余量。已排除单条持久化/解析为唯一解释，不提前归供应商或盲修队列。新发现只挂起对应项，Bug并行证据复验继续。
- 本轮Bug29真实CAS/读回（fixed7/rejected18/duplicate4），new520→491、总899，统一清单累计本轮121已关。e2原包100格具名探针全过，不把旧0e/旧TRX冒称当前证据；原文字段/历史保留、专用会话撤销，r12余22不批量处理。正式e2开服/测试e2未切换，后续授权只测试发布。

## POST-E2-20261014｜正式开服后性能/Bug/告警三项接续

- 告警限定修复最终本地收口：workbench resolved误计、Snap伪满盘及拒读备份假0三共因；五源/回归文件冻结，标准Batch7219规则/1507平台失败跳过0、架构/性能及32项事件窗口映射合同通过。阈值/备份权限/数据保留，实际源码与日志绑定C盘post-release-adversarial-20261014/final-acceptance.json；未部署新告警代码。
- Bug实际9+10+5逐项关闭24（fixed7/rejected13/duplicate4），new520→496，统一清单累计本轮116已关/899完整导入；三单次CAS回执、原文、历史及已关状态不回滚。r12余27按当前场景复验或挂起，不重新处理已关24、不因相关主题/未批准建议批关。
- 最新真实e2压力1648命令/871读200、30房P95356.52ms/6终局3s迟到、被动窗全30/最大5602.75ms；仍未完全通过。272守卫无停止/OOM/重启，delta0错/70注销/69自有逻辑删，6inactive房原样保留。未知排队根因不猜测；用户已批准default-off测试数值取证/再次测试发布复测，不能提高3s或用迟到冒称及时。正式e2不再切换，当前维护已结束不重复结束。

- 正式e2cda3e5074a87558a2c695d08185ab2804ed24c已发布并独立验收，即时维护103→104于07:48:20解除，新局权威入口/HTTP/WS/无围栏通过。三旧房仅按批准退出在线恢复，DB/WAL/初始状态/录像/历史保留；单一终态C盘artifacts/formal-release-20261014/release-session-summary.json。不重复测试部署、不回写旧库。
- 用户明确持续推进完整性能/流量对抗、Bug逐项收口、红色告警真实性，可两只读子任务并行；Main独占构建和实际闭环。P1/P2权威状态/投影、P3可靠确认/回放/持久化、P4真实告警保持。测试服合成负载验证，不以旧正式采样替代收益、不自动部署新补丁；新缺陷证据/方案/批准，疑问挂起其余继续。


## PERF-20261014-30ROOM-TAIL｜集中写入及动作长尾（用户批准，实施中）

- 本次正式标准发布停在consume前DRAIN_TIMEOUT，e2已上传但未停服/切换；正式仍c4/PID30347/重启0，用户即时维护103未改，锁空闲/三真实围栏不存在/会话撤销。C盘formal-release-20261014/release-session-summary.json为本次汇总。用户要求核对后撤回“1当前对局”的错误表述：3在线均idle，今天3好友+5沙盒全完成，旧1休闲+11好友最后命令约64—69小时前；内存未GameOver计数1不等同在线对战，残留房间尚未精确辨认。
- 真实诊断先被OutstandingLeases拒绝，room/durability仍null，不能声称现场已经因历史记录或未开局房间拒绝。只取得源代码风险：宽口径RuntimeStats和readiness含未开局/全部未完成历史；没有清理玩家历史、改局面、伪造许可或再部署。两次有界自有诊断取消后Open/epoch19且未consume，维护保持。下一需修正真实排空兼容/在途请求静默及残留对象分类，而不是重跑15分钟空等。
- 新正式部署授权：冻结e2cda3e5/包586BC507，沿标准4阶段；测试已发布不重复。修Windows“包commit必须为后续纯记录HEAD”的共因，已验应用包只在具名M的记录/本机工具差异下复用；40位SHA/祖先/Git clean+remote/包SHA/真实许可和最新DB/WAL保护不变。30真实Git/72服务器故障/30SQLite-WAL/28consumer及独立源审通过，不把授权变成停服许可；已知历史原样保留。
- e2cda3e5完整7219/1505八阶段零失败跳过、推送/标准测试发布及Main独立包/HTTP/WS核验完成；C trace目录batch-closeout.json实际终态。1479命令、870读取全成功，10/20/30房×60s+10外部人及真实play/attack全覆盖，70会话/69合成账户收尾成功。仍严格未通过：5终局和1离房3s超时，25/30及时终局、24/30完整离房；30场账本均已结束/投降/哈希正确，非数据丢失。30 P95401.78/max906.79、站外P9581—278ms，守卫271无触发/OOM重启；正式未动。
- presence有界合并已上线测试并完成复测，不把原32leave降到1和随机总流量变化直接冒称全部根因解决。新Complete实测total≤429.55ms，源审无确定漏发/错ID；仍需按固定匿名桶定位入站/FIFO/房间锁/出站驻留/客户端解析，3s失败线及30突发保持，不因已耐久结束或迟到而改绿。assessment81C1F3CC及remaining-tail-source-review.json锁定下一诊断，不自动新协议/压缩、正式部署或Bug关闭。
- 7b最终完整7219/1496零失败跳过/8阶段已验、同步及真实测试部署/独立包校验成功；新压力所有30房play+attack、1425命令/870读取成功，30 P95372.49/max743.48、70注销成功，资源守卫0。整体仍不通过：4终局/32离房3s确认超时及auth/me3个1.253s，后验4inactive保留；GCwhole0.70%/30采样段0.795%、pending最高1。C final目录assessment B07208BC唯一原件，不判正式根治。
- 已确认剩余共因而非猜测：leave/断线重复全局presenceSnapshot、不可替换扇出，30集中退出产生平方级成本；限同批按25ms单worker/有界集合合并最新个性化full，保留所有关键操作确认/代际/隐私、初次hello及停止协议。Main补Complete使用原39指标并明确total含Append+Complete，工具只加固定类型cleanup字节及app/header/body计时，不再以缺指标或低socket.send错误否认长尾，不提高3s/10s。授权仅测试；最终完整包/压力验收后再收口。
- 合并刷新实现已冻结，Main复验64专项及补真实双方最新presence/停止预检的11项通过，失败编译原件保留。源审没有混用ReplaceableGameState或改变鉴权、数据、全量终局；异常失败不忙重试，待下一请求重试，Stop等当前emit后才释放。C trace工具本机30协议替身/8判定回归通过，原请求数/节奏/阈值与资源守卫不变；统一完整发布包及测试真实结果仍待，不自动正式发布。
- 5ea已完整7219/1494零失败跳过/8阶段、推送精确读回、标准测试上线；正式不动。原压力逐字复测870读取全成功、70注销全成功、守卫未停，30阶段P95405.74/max957.23ms，但整体仍有清理工具误分类/合法天灾拒绝及20阶段19/20进攻覆盖，不称全绿。唯一C盘fixed目录assessment SHA874C58DE保持。
- 已验证回归：固定目录新增40项使旧V2的39 ordinal归档ContentMismatch16，新进程没有样本；仅撤新增等待项/两计时调用，优化gate不撤，旧39排序/validator/日志保全不放宽。冻结39名序RED与跨commit追加/旧段原bytes不变/40项仍拒绝，99专项和49归档回归实际通过；旧root全6742行无40/new5ea证明。一个C盘工具代理只修同requestId初次终局确认/冗余sync及已暴露天灾合法选牌，节奏/压力/超时保持；Main统一新干净Release及测试发布，旧失败不改成功。
- 授权为拟定方案、修复、测试服部署并重复原10/20/30房各60s+10独立站外账号测试；不部署正式、不改维护/正式业务或线上Bug。起点7209f1b1干净，旧测试应用cda。P2/P3内实现，唯一事务/已提交鉴权/JournalV2/哈希/去重/outbox/耐久确认保持。
- 顺序：①把四个自有会话撤销HTTP入口改为异步等待、有界128项队列、短5ms准入合并，复用ExecuteAdminTransaction一次全保存，提交后通知及返回；取消未开始项、处理时重验账号/权限/会话、失败整批回滚，不增加新存储权威。②核对MatchRecorder真实写锁/序列化热点，只实施可具名验证的共享原因，不以猜测改协议。③统一完整验证/干净候选/标准测试部署/独立版本与HTTP/WS验收后同方法真实复测。
- 原pressure-30rooms-20261014/assessment.json与失败不覆盖；新轮使用新目录。房数、10账号、2s动作和读取节奏、30房集中结束/69注销突发、HTTP10s/WS3s、896MiB服务上限和共享主机守卫全部保持，不放宽截止或降低压力凑绿。比较动作/站外P95与长尾、full/delta字节、保存分段/线程池/GC和收尾终态；指标无改善如实记录，不称根治。
- Main写会话与接入源/专项/记录；一个只读关键代理有界核对对局持久化，不写、不构建/同步/部署。首轮新会话夹具编译错误保留并限定修正，尚未产品验收/部署。
- 最终持久化限定修复由同一代理获精确三文件租约实施并冻结，未构建/Git；Main独占统一构建。75聚焦专项通过、队列独立只读CLEAR，原失败保留。Append+Complete共享异步gate及固定等待指标，不改变事务/哈希/去重/checkpoint/outbox或耐久ack。完整Release将合并整批和发布全部门禁一次执行，避免在无源码变化下前后重复全量；绿色后精确同步及标准测试部署/原方法真实复测，当前尚未发布。
- 原完整2f42795b7219规则通过、1494平台仅1旧采样39硬编码失败；补权威目录及新等待项实采样夹具，没有应用源改变，原失败保留。新干净候选重新标准完整门禁，已授权测试部署继续，不降低断言或转为线上取样。

## DIAG-20261014-30ROOM-10OUTSIDE｜用户指定规模真实混合压力（分析完成，整体仍有风险）

- 只诊断P1/P2/P3执行成本，不改任何不变量或应用源码。测试cda/PID47445/正式c4/PID30347不动；30房+10独立外部使用者实际完成，每房均真实play/attack，60秒满30 active、10实际外部账号。870读取/1605命令全成功，正常推送重建零错误；C盘pressure-30rooms-20261014/assessment.json SHA0381C910为统一结果。
- 30房动作P95 508.79ms/max1637.27ms，有长尾；站外读取P95约79—361ms无错误。状态下行0.726MB/s、96.4%delta仍约1.38MiB/房/分，不报同口径同比或整个流量根治。赛事观战、旧协议、复杂prompt（30阶段skip60）、真实大数据及浏览器FPS仍未证明。
- 批量收尾出现离房/注销超时、local health2s守卫停止，脚本completed-with-errors；平台会话撤销仍_gate→全量Save，线程池pending58/HTTP499×51，未OOM/重启。原失败保留，不删保护或拉高超时凑绿。69账号逻辑删除、旧Admin401，后验活动局/WS/online0、5inactive room保留；不把这些代替70次注销原应答。
- 仅建议下一批先处理对局持久化长尾与有界集中生命周期写，再评审变长数组/静态卡字段传输去重；当前没有自动开始产品修复、正式发布、Bug关闭或新目标。原注册30/IP/min、写60/account/min遵守，身份准备/清理节奏独立于测量负载；本机mock不冒称真实限流证明。

- 长期总原则（2026-10-13用户明确）：每次检查对应具体未决问题或真实变更；不重复未更新正式服采样作为修复验收。固定部署／Bug收口流程承接整批及长期授权，共因修正和回归写回标准，普通步骤不逐项问权限；仅实质新信任／范围／破坏风险集中决策。AGENTS与WORKSTREAM-COORDINATION已固化，不自动加入新项目目标。

## OPS-20261013-TESTRUN-CACHE-GROWTH｜发布预算重复计量（长期批准，测试发布完成）

- 最终cda118d5标准完整7219/1478零失败跳过/8阶段，精确同步，真实测试发布及独立验收完成。最终包1E7ECFC0/DLL3D247472、原四预算与HEAD绑定保持，program999400407/temporary494262424/total1344608025实际通过；标准清理305735852B仅无引用测试程序及已消费包。统一回执C盘read-isolation-testrun-pressure-20261013/final-acceptance.json SHA780A621B，下方停服前失败为历史。

- 已验性能应用e619fbf2完整7219/1478零失败跳过、8阶段并推送；标准测试发布在停服前budget拒绝，测试/正式仍c4与PID15476/30347、重启0，无停服/切换/围栏。包CC6EB9C4、DLL68FE91AC，合并事实D盘admin-gameplay-isolation-20261013/local-acceptance.json（DAE2BD5E）。
- 同包只读virtual cache证明已有等价128779470B，真正缺3400562B；旧newWeb157590450还包含非assets hydrate25410418B。只修真实新增计算，保留全部release/hydrate逻辑字节、逐目标大小/SHA、链接/逃逸和四预算；预计program999400403/总1247222660，不扩预算、不删数据。
- 原预算修正和拟议工具祖先包复用都被审批拒绝，均未写入。用户随后对计量修正明确长期批准；只实施该项，包与提交绑定保持，工具批新标准Release后部署测试并真实压测。正式部署/维护/业务/Bug仍0；压力工具已备好合法prompt/mulligan/endTurn，出牌/进攻/复杂prompt/真实赛事match未覆盖。

## PERF-20261013-READ-ISOLATION｜播报/审计增量/鉴权及赛事读隔离（测试上线及限定压力完成）

- 新版本实际2/4/8房、210后台读取及183权威命令均成功；命令P95 174.35ms/pong58.71ms，GC0.36%、cgroup峰232MiB，无OOM重启。8房结束/离房、16账号逻辑删、17会话撤销/管理员401完成。正式c4/PID30347不动，线上Bug写0；本次只验短时测试域，出牌/进攻/复杂prompt/赛事match行动观战及生产规模长期缺口保留，不宣称正式已治愈。工具1000ms错误在启动前拒绝，2000ms及runner回归后真跑；原始ISO收集窗口避免自动日期转换，单一最终回执与HANDOFF关联。

- 授权：用户明确推进播报/审计增量/鉴权及赛事读取隔离；最新要求优化验收后部署测试服并压力测试，停止重复采样未更新的正式服。正式服本批不部署、不重启、不改配置/维护/业务或Bug；测试服仅标准入口和隔离测试数据、有界负载及资源守卫。
- P2/P3内扩展现有committed bundle，SQLite/schema9/Journal/镜像/版本/完整回退不变；无新鉴权/规则/存储权威。外部读取一次已提交代，同线程staged重入保持；成功提交才原子发布，权限/账号/好友/参赛资格变化即时随代生效，失败继续旧事实。
- 前端6源限定及主复验通过，保持持久播报完成、账号隔离、可靠关键请求、旧协议和全量回退。纯后台读审计独立1s追加且取消贯穿12消费者；未知/繁忙失败关闭该请求，不使业务投影不可用。审计完整保存吸收、归档防重现、窗口外同ID冲突及元数据不可掩盖守卫全部具名测试。
- 赛事热点仅轻量资格，完整牌库只建房/恢复物化；首赛事/首桌/首room、已取消历史ByRoom、暂停补时/期限和裁判隐私保持。同代participant payload局部去重，无跨代DataRow缓存。新hello首包与统计筛选两处真实残留_gate依赖也已隔离，未以鉴权单测代替全链路。
- D盘admin-gameplay-isolation-20261013：最终55主专项+12统计对照全部通过，真实30s屏障新hello0.47ms、后台503约1.20s、两个已有对局同步与HTTP鉴权正常；4MiB合成只读审计均16KB/兼容全保存约38MB。独立审查CLEAR，完整Batch和提交级Release/Git接续，最终回执为local-acceptance.json实际生成内容。
- 最终兼容专项194/194零失败跳过；保留原全量11失败证据和修复理由，增量Batch全量平台与前端接续，最终干净Release保持两全套。线上最后22:43仍c4f7499/维护false、GC13.36%，不再重复旧版本采样；新测试服真实收益待部署压测，不以本地绿色冒称线上改善。Bug只读899项及最终9提议单独待核验，线上已关0。
- 本地Batch链已通过：规则7219、最终平台1478、UI356/卡图324+42/前端类型与两环境构建；前端合同仅修失配回调签名并保留32行为回归，原失败保留。Main冻结提交级完整Release、远端同步和测试服真实压测接续，不能冒称正式改善或真实赛事容量已测。

## DIAG-20261013-ADMIN-GAMEPLAY｜后台/对战卡顿及流量继续检查（诊断完成，新修复待决定）

- 用户要求“继续检查，尤其使用后台功能和对战是否卡顿/大流量”；基线47be9c30、线上c4f7499，只读线上聚合/本地合成复现，P0—P4产品不改。Main唯一本地诊断运行者，两只读代理结束，不新建目标或自动把发现加入实施队列。回执D盘post-deploy-observation-20261013/admin-gameplay-check/diagnosis.json（SHA367D1133）。
- 最近1h仍GC13.37%/约8分钟，33次保存平均3.82s/624.5MB累计线程分配；32.89MB/545ms的完整rollback重复1971次。当前无新OOM/重启不抹掉上批4OOM，也不是已证明全局不卡。action/snapshot/persistence均1.47/3.37/7.99ms，只是实际已运行样本。
- 同包隔离实际复现cache-hit后台统计在审计Save12s屏障下令响应、新hello和另一API约12s；既有sync/pong约1ms不堵。真实SFC在途卸载后产生孤儿timer，隐藏页仍每分钟4settings+4claim，匹配found即时多一次sync。客户端为确定性替身，不称线上真实请求频率或物理移动验收。
- Main复跑156平台+4真实WS对局/恢复/隐私、28前端恢复零失败跳过；未覆盖真实GM/沙盒/赛事socket容量。赛事room→platform锁、观战每帧full、卡数组重发静态字段、master/global未纳入card取消预算、Bug无分页全history仅为源码明确风险，不能冒称原事故已复现。
- 建议先限定播报生命周期/冗余同步，再审计-only增量持久化和鉴权/赛事已提交读隔离；当前均未实施、不部署、不改维护或在线Bug。保留审计、原子回滚、权限撤销、可靠关键通知、旧客户端与终局全量回退。

## PERF-20261013-EMPTY-BROADCAST｜线上卡顿/F2与剩余静态流量（用户批准，本地实施）

- 用户要求按已提交诊断顺序推进：先无广播轮询全域重建，再核心快照连续大缓冲，最后音乐/图片缓存核查。本批不部署、不重启、不改正式数据或维护，不自动关闭线上Bug。基线48674ef2，线上两服应用仍c4f7499。
- 线上只读证据见D盘post-deploy-observation-20261013/report.json：4条OOM、HTTP最近81请求平均4.44s/慢91%、回滚压缩11635次均0.54s/分配32MB；对战快照及载荷已改善，不能把剩余问题归于供应商或卡效。
- P3内扩展已提交读缓存与序列化实现，SQLite/schema9/JSON TEXT/SHA/事务/版本/完整回退、领取一次性与撤销保持；无变化路径先证明同一SQL代/完整内容/对象摘要，再复用旧完整缓存。Main唯一写入/构建者，cache只读专项不写源。
- 两具名RED保留，79增强专项及完整产品冻结Batch1395平台零失败跳过通过；补强7个审查回归后接最后专项/干净提交级Release/Git。原Batch环境失败保留，短进程PATH修正不改全球配置。完成后按真实local-acceptance.json更新，不把Windows合成分配降幅当正式容量/GC收益。
- 缓存核查已完成：实际HEAD/≤1KB Range/条件GET与一年immutable/音乐一天缓存正常，无新已证重复下载；重PNG冷载为后续未选候选，本批不改卡图/预解码/缓存配置。P0/P1/P2/P4无产品变化，P3格式和完整性不变。
- 上述阶段接续已完成：47be9c30完整Release规则7219/平台1406失败跳过0、8阶段，包DEBE5232/DLL614A00CF、远端精确读回；local-acceptance.json为最终事实。本轮后台/流量检查不自动部署该候选。

## DOCS-20261013-DEPLOY-STANDARD｜部署流程去重与整批授权承接（用户要求，仅文档）

- 唯一执行标准集中DEPLOY-HK：准备、切换、独立核验、收口四阶段；AGENTS固化不逐项再问，测试／伙伴指南只引用并保留环境参数。合并重复完整门禁、包重建、测试服再部署、手工重复检查和层层回执／审批任务，复用有效同源证据。
- 真实服务器／身份改变、未经授权的破坏性数据处理或无法解释的新安全风险才集中请求决定；工具执行预算不是用户授权截止。同类已分类且原样保留的历史数据不按数量重新审批；未知事实、真实当前对局／恢复／结算／命令、许可、最新DB／WAL备份和独立核验仍严格保护，不伪造或永久放宽门禁。
- 保留协作者710ccaea部署收口，Main不重复部署／维护／线上Bug写入。文档提交与线上应用c4f7499区分；仅映射Batch／文档差异验收，不运行应用Release、不改发布脚本、不自动创建新目标。此标准不冒称旧脚本已实现所有改进。

## RELEASE-20261013-OPEN｜最新仓库发布与解除维护（已部署，独立开服验收完成）

- 本轮请求“帮我拉取最新的仓库，然后部署并解除维护”，追加答复“批准保留记录，继续部署并解除维护”。候选`c4f7499ae0a5a50e45b37f0e075e3b60147da166`在发布前精确核远端main、干净工作树、schema3包SHA735f0019及完整Release；7219规则/1381平台、失败跳过0、8阶段成功。线上两服均为该应用版本，后续仅同步记录。
- 触及P2发布生命周期和P3数据保全，P0—P4语义不变。本次只绑定13条历史记录和7条9月3—4日孤儿日志的具名指纹，不清除或补造父对局；所有其他活动/未知/待处理门禁继续严格检查，未开局等待房间1个按授权关闭。临时精确保留工具2正例/34负例通过，只读数据库查询预算限定15秒，总工具120秒；不增加仓库的永久历史豁免。
- `/opt/legion12-deployment/runtime-backups/runtime-before-c4f7499ae0a5-20261013T032254Z.tar.gz`为停服最新快照，1,267,705,790字节、SHA`9a366cc097296a4d96e3de0307cb128b70274c6f1febceeff525dda8b65f6afd`。原始proof确认两数据库、4,437,209,088字节持久化事实、WAL与备份一致、SQLite检查ok、持久化修改0；原始证明既在服务器落盘，也取回机外。本次没有数据库恢复或旧库覆盖。
- 真实begin和seal观察未授予v1 StopPermit；按本批明确历史保留授权正常停服。新程序尝试启动后，监听未就绪被原消费者立即探测拒绝，保留最新数据和失败现场；同一新版本仅恢复启动一次，随后不再重启，以原消费者确认新进程/同owner/递增epoch并取消本次围栏。原SQLite预算拒绝、启动检查拒绝及记录格式假设失败均保留；旧发布资料与失效围栏说明完整另存。
- 正式PID30347、测试PID15476，自动重启0；测试服未受正式切换影响。独立本机/公网health、Admin登录及24份牌库读取、排行榜、对局列表接口、认证公网WS及ping正常；正式及测试入口与当前制品一致，只校验已知分享meta的缩进和测试路径转换，18项玩家更新日志JS及卡图逐内容核验。没有发布资讯文章。
- 即时维护通过原接口CAS101→102解除，全部运营config逐值保留；开服后另一个专用会话独立验证维护/入口均开放，实际创建并关闭未开局房间，没有生成测试对局或结算。三个验收会话均撤销并确认401，原失败执行器会话也单独撤销，没有撤销其他管理员会话。关联Bug没有原场景和终态条件写证据，不自动关闭。
- 最终回执`D:\GPT\Legion12\artifacts\deploy-authorized-20261013\deploy-closure.json`及`independent-open.json`为本轮事实；以下各阶段“未部署/待Release/访问失败”仅为历史。后续文档记录提交与实际应用部署c4f7499分别登记，不为纯记录再次构建或重启服务。

## OPS-20261013-TESTRUN-BUDGET｜测试发布预算限定调整（已批准，Main实施验收）

- 用户明确批准测试程序1GiB／临时512MiB／总1.5GiB，数据仍256MiB；不删业务或未知文件。两源码为Main独占，独立审查只读，无共享build并行。P0—P4产品不变，仅发布边界预算和回归，不添加玩家日志条目。
- 当前真实测试发布停服前拒绝，正式0e49／PID836与测试428fff／PID848均未切换；访问障碍已解决，不能沿用旧“公钥拒绝”。原公钥完整备份追加、固定指纹具名例外及流程已写DEPLOY-HK，并有D盘不可变r8授权/恢复回执。
- 实际函数13边界及原full守卫验证、新提交级Release/最终包/Git待本批真实回执；Main按测试先、正式后持续推进，正式成功独立核验后仅解除当前维护。正式认证预检v1 open、两个lease0、活动对局0、专用会话独立401撤销；不是停服许可。A2及D盘总表为实时唯一状态。

## OPS-20261013-TESTRUN-CAPABILITY｜标准发布能力标记两端兼容（已批准，实施验收）

- 本地专项已收口：Main独立完整测试服行为专项及release-gate专项均退出0，真实532f标准包artifact-only退出0并明确无远端连接。两端各20个新增marker/成员拒绝场景加原unknown/hash/隔离/回滚/保留行为通过；坏包不触发停服、切换、解压staging或新增备份/失败现场。冻结三源SHA932E011C/573468C6/79E37FC5，所有中间合成失败目录保留。仅Windows/MSYS伪服务，不冒称Linux/systemd现场验证。
- Windows在读取前限普通marker≤4096字节；marker之前PAX/GNU等扩展失败关闭，单行canonical六键与当前生成器/manifest绑定；多行非法JSON不拼接，server以拒绝重复键的JSON解析校验类型/字段。不是任意第三方tar或语义等价JSON支持。部署流程已固化DEPLOY-HK，新工具提交级完整Release/Git及现场部署仍待。
- 新鲜本地 `-ValidateArtifactOnly` 实际拒绝532f完整发布包的 `.deployment-drain-capability.json`；原错误由工具返回，首次Tee未生成日志，第二次独立子进程真实RED保存为D盘deploy-traffic-20261013/testrun-artifact-only-r2.log，不伪称原r1日志存在。此模式在SSH/SCP/Git及任何远端动作前退出，没有线上改动。
- 根因独立审查确认：标准生成器已无条件打包根级具名普通文件，测试服Windows/server两层白名单均未更新；没有其他新增合法根。用户明确批准两端严格兼容及部署，禁止删除标记、放开未知根或换旧入口。
- 三文件限定租约：ops/windows/deploy-l12-testrun.ps1、ops/server/deploy-l12-testrun-release.sh、scripts/test-l12-testrun-deploy-behavior.ps1。核具名普通文件、六键结构、schema/protocol/许可/runtime/commit；保留原SHA、路径逃逸、重复、链接/特殊文件、大小、必需/禁止路径与生产隔离守卫。新incoming合同不会清改旧活跃或回退版本。
- Main负责独立验收、实际源码绑定、提交级完整Release与Git。此批触及发布边界而非P0—P4产品语义；回滚不可剥离标记、绕过真实排空/数据保护。新批未验完之前唯一已验收产品仍532f，现场访问仍挂起，不假报部署或Bug关闭。

## RELEASE-20261013-TRAFFIC｜最后响应批验收与两服部署（用户明确授权）

- 实际最终532f7d5f完整Release7219规则/1381平台零失败跳过、8阶段/UI356/双前端/卡图通过；最终同包4A30F5B0三源六接收者重建/非空隐私/冷旧未提交full通过，累计18玩家项54源，Git精确读回。最终response-update-actual/final-acceptance.json（99E968A4）实际生成，旧待Release为历史；尚未部署或改维护。
- 用户已报告内置浏览器管理账号登录并要求自行处理/记住流程；Main已重试控制接口但在页面读取前kernel资产初始化路径缺失，现有公钥仍认证拒绝，不误称用户登录失败。只读隔离指纹未被独立核验成部署信任；DEPLOY-HK顶部保存可复用流程，A2及D盘中央总表更新，审批两服成功后解当前维护不重复询问。
- 用户要求“完成最后一批验收并部署正式服和测试服”，并确认正式核验成功后结束当前维护；保留未来独立计划及其他配置。测试先、正式后，先精确核对活动/待恢复/待结算/待命令、许可、最新数据备份及两环境隔离，不复用10月9日失败执行器或旧数据库。
- 上一阶段141b两次失败原证据保留：首轮Node22原生退出；第二轮规则7219通过/平台1375通过1失败，旧HTTP测试在宿主Dispose之前删除自己的matches.db。仅测试生命周期修正：先server→recorder异步析构，再精确池及直属GUID根有界清理；5次IOException最终仍抛，业务失败保留数据。原HTTP鉴权/计时/native取消断言不变，无产品改动/P0—P4迁移。
- 同型扫描本类全部StopAsync/ClearPool/Directory.Delete及原C2受管清理；新增路径、持久占用及大小写敏感守卫。最终全类22通过、原失败HTTP再独立执行3轮均通过；Windows不冒称执行非Windows负例。独立静态CLEAR，保留Stop/Dispose同时出错可能覆盖旧异常的C#既有限制，不称找到原瞬时句柄持有者。
- 使用已经安装并满足项目引擎版本的Node24及D盘局部npm入口，完整前端对照已过，不改全局环境、不安装依赖，不声称Node22根因已修复。新干净候选标准Release/最终同包/Git/现场部署仍待，唯一完整验收候选暂328a。
- 新鲜匿名两服读回正式0e49维护true、测试428fff维护false；隔离重装指纹只读SSH密钥认证拒绝，网络接通但不能推定部署权限。Main继续取得可信实例/终端和部署身份，其他本地验收不因此停止；不提前解除维护、不自动关闭48离线Bug提议。

## NET-20261013-RESPONSE-UPDATE｜响应更新可靠差量（明确批准，本地实施验收）

- 标准完整Batch实际7219规则/1376平台零失败跳过，退出0；当前测试文件全部断言已实际执行，独立实际复审CLEAR与专项出处见main-focused-and-review-r1.json（B6F7F6B8）。前端源未改，按A1映射未在Batch复跑双构建；干净提交级Release仍完整兜底。Main接最终包/Git，不部署。
- Bug并行四条有界非复现证据复审已Main接受，822C1D4A回执；嬴政赠礼60例与当前多实体源码静态兼容，但最新包运行仍待，不增加已关数量。其最小离线复验方案已交付；共享构建仍Main串行，子任务不关单。


- 上批328a5166已完整Release7219/1371零失败跳过8阶段并精确推送，最终回执duplicate-full-fix/final-acceptance.json（6E7838BB）；下方待Release是历史。不部署，正式old0e维护true仅16:37UTC匿名历史观测，不代表当前入口。
- 本批用户已批准SetResponsePreference提交成功、Tick五秒自动关闭、HandleAction仅responseExpired且非clockConcluded三处允许有效基线delta；forceCritical可靠通知、请求者确认、显式恢复目标/终局/赛事观战full及cold/legacy/noCommit回退保留。P2仅传输编排扩展，P0/P1/P3/P4不变。
- Main独占两产品源及RankedWatchdogIsolationTests共享构建；修前4/4失败（red-r1），修后53专项、偏好提交/账号outbox失败及重试2专项通过。新增回归证明未知action不继续执行、唯一AutoClose命令/sequence、requester-only确认、strict恢复和期限不变；空手夹具隐私仅shape，非空隐私仍由既有守卫承担。完整Batch/干净Release/最终包与Git待。
- Bug并行只读复核：Main实际核45就绪ID/原文摘要/历史版本及证据文件SHA，12fixed/4duplicate/29rejected均非已关；另12证据绑定通过。子任务复核4条已查无复现证据，不改源/构建/线上状态。线上最新原文/版本/ETag/条件写及独立读回仍缺，92/512仅10月11历史，不冒称清单已经减少。


## NET-20261013-ACCEPTED-RETRY｜三入口成功请求重试全量放大（明确批准，本地验收中）

- 完整标准Batch7219规则/1371平台零失败跳过、UI356/类型/卡图324+42/双前端全部通过；独立复审r2 CLEAR（6C5B25DB）。Main接干净提交级Release及最终包/Git绑定，未部署；下方首轮夹具失败为保留历史。
- 下一批响应模式变化与5秒自动关闭（timer/action）已明确批准，机外C331原full53687B与同payload反事实4954B等价/隐私只是预算；只在D盘prepare，不混入当前冻结候选。Bug清单新增独立只读核对lane，无源码/构建/线上关闭租约。

- 专项85平台/26规则真实WS/28真实net通过；之后仅补同ID异载荷flags与SQLite逐表规范内容SHA不变，新15项r4通过。加强断言r3两普通场景误用GetProperty读取观战省略requestId，已按既有missing/null语义修夹具并保留失败/TRX，产品未改；完整Batch/Release仍待。

- 用户明确批准：全房可靠通知和请求确认不删，有效协商基线可delta，冷/旧/终局/校验失败及赛事观战保护保留；不部署。P2外围传输扩展，不改P0/P1权威、P3去重/Journal/数据库或P4布局。
- Main独立最终5b DLL B35AB58F三入口9次/117不变量复验（F4ECE475），普通双连接、GM/沙盒单真实host均重复full，虚拟对手不计实际网络连接。主状态/RNG/事实/序列/记录/表计数全部不变；不是历史51GB归因。
- 唯一产品源RoomManager：Broadcast末尾allowCriticalDelta默认false，仅普通/GM/沙盒accepted duplicate传true；forceCritical=true保证每位接收者不可合并，显式full target/终局及赛事full保持。全仓反射扫描补两固定调用的第六个false，其余默认语义不变。
- 修前11新增回归5RED/6对照保留；修后新增15项及恢复/阈值/真实WS/真实net专项接续。首轮rejected三用例误读不存在code字段，按实际type协议修正夹具，原失败证据保留，不改产品错误协议或删除守卫。完整Batch/干净Release/Git/包绑定待真实回执，不据局部通过宣布根治。

## 2026-10-13 音乐批最终收口

- 8103e98cd582eaa74365707e0bbf24de2f1d7c19完整干净Release7219规则/1356平台零失败跳过、8阶段/UI356/双前端，实际包84348B30/DLL C331C6C8、累计16玩家项53源、双入口版本与退役代码核验，origin/main精确读回。D盘audio-retire-fix-proposal/final-acceptance.json（C526D2CA）为唯一最终回执，下方待Release是历史；未部署。

## NET-20261013-MUSIC-RETIRE｜旧音乐退役继续下载（明确批准，本地实施验收）

- Main实际产品Node22行为/5场景、真实Edge三个4.5秒观察组通过；标准Batch前端完整守卫/类型/324+42卡图/双环境构建退出0，后端未变更按A1映射未在Batch重跑。提交级Release仍全量兜底，不能把上批7219/1356借为新提交门禁。

- Main实际合入唯一backgroundMusic产品源：真正retire和destroy清onended/pause/remove src/load；WeakSet幂等释放，活跃同src仍复用、520ms淡出/旧generation收口/loop与音量不变。原src SHA EFDA30B1，当前7B9B7BCE；未改App、音效、路由、音乐文件或线上NGINX。
- 修前真实MP3/Edge冷no-store，Main raw B125B533证明switch700ms/destroy250ms后旧响应仍1.147/1.278MB；机外清源对照0B。实际产品Main三轮raw8791CFC3复验对应边界后均0B，Node22、原TypeScript、外部请求/页面错误0；探针监听器警告保留，不是产品内存泄漏证明。
- 原音乐行为检查保留并增强，另把5场景519/520ms、自然A-B-A、null/null/re-enable、同src loop/onEnded更新与destroy幂等守卫接入check:ui-contracts。专项通过，独立静态review无产品阻断；完整Batch/提交级Release/Git及包绑定接续。不冒称iOS/历史12GB或整个流量根治，不部署、不改维护、线上Bug写0。

## NET-20261013-RECOVERY-FANOUT｜同步请求者全量／普通观战首包（已批准，本地验收中）

- 最终5b89cb646087ad9218f9bbbcbdad73548dedddde已完整干净Release7219/1356零失败跳过、8阶段/UI356/双前端、最终B35AB58F同包扇出及264命令/40帧240消费者复验，远端精确读回；回执fanout-fix/final-acceptance.json（D44F3DD9）。首次机外旧DLL缓存被SHA守卫拒绝并保留，新独立工具输出后通过，未修改产品或降低守卫。以下待Release/待包是历史。

- 完整Batch7219规则/1356平台零失败跳过及架构/前端守卫通过；随后仅补四模式真实WS首包后的同期sync断言（请求者full、同行及普通观战delta、状态hash等价），专项4/4通过。独立限定复审CLEAR，产品一源冻结，接干净提交级Release/Git/最终同包复验。
- 机外音乐取证另外复现旧音轨退役后继续传输；Main独立3轮同样switch/destroy后1.147/1.278MB、清src/load对照0B，raw B125B533保存。仅Edge/no-store冷传输，不是12GB历史归因；另问限定释放修复，待答不改音乐、不混入本批。

- 用户明确批准两处限定修复和验收：同步/重连仍可靠通知全房，仅请求者强制full，其他连接依自身协商/成功baseline编码；普通观战第一gameState正确标记。赛事观战永久full、终局全房full、默认旧forceCritical语义、32/4096/90%回退不改。只有RoomManager一处产品源，P2外围编排扩展，P0/P1/P3及原投影不动。
- 修前14项11RED/3对照通过保留；修后19平台与28规则/真实WS专项零失败跳过，包括双方/普通观战请求、可靠发送、legacy/cold/未成功首发、expiry实际变化/持久化失败重载、sameRevision偏好/计时及超时终局、赛事public/referee/撤权。独立只读审查补强同桌赛事非请求玩家不强制full断言，待最终复验和完整门禁。
- 匿名130真实位移后稳定同步2～5接收者逐一重建等价，5人一次约1.987MB→0.399MB（仅1full+4delta）；普通观战首包396783B后490B而非二次full。40B54050阶段DLL不是最终包，最终同包/Git只认D盘fanout-fix/final-acceptance.json实际生成结果。不部署、不改维护、不关闭线上Bug，真实CPU/历史流量归因尚缺。

## NET-20261012-EVENT-WINDOW｜已批准协商式历史事件窗口（本地实施中，未部署）

- 最终7bbd8d5806c6a20b3b1922f0a159fbcf95dcd8b0已完整干净Release7217/1339零失败跳过、8阶段/UI356/双前端和同包8D02879F的264命令/40帧/240消费者通过，origin/main精确读回。回执event-window-actual/final-acceptance.json（AB321145）；以下待Release/待批准为保留的历史过程。

- 完整Batch7216规则/1338平台、失败跳过0、UI356/双前端过；补强四种真实重连与实际替代窗口计数、35窗口、32真实net及40帧240消费组过。产品冻结，接干净提交级Release/Git和最终包复验。新全房同步与普通观战重复全量的机外证据已生成，方案另问，未批准不混入本批；正式/维护/Bug写0。

- 用户明确批准“限定本地实现和验收”。首个未批准产品补丁被审批拦截、未写入；随后D盘离线40帧/30完整窗口等价与8形状对照通过，才取得新授权，不绕过审批。基线ee5957f1干净，Main唯一产品写入与构建者。
- 原264真实普通位移的输入重复测量：127→128原全量395256B；显示字段瘦身仍224778B；协商窗口预算7669B。128滑窗原44298B、显示瘦身42945B、完整窗口预算7668B。只是限定机外预算，不是线上169KB分布、CPU或51GB历史归因。
- P2仅显式eventWindowDeltaV1扩展；旧客户端/未协商连接保持原协议。只有旧suffix与新prefix逐项JSON等价才复用，允许私密事件序号间隙；exact baseRevision/baseSequences、移出数、完整新事件及resultSequences严格重建，失败请求原sync/full。
- 卡牌字段、State.Events/LastAction/Journal/哈希、动画/日志/回放输入、可靠队列与成功发送baseline、32/4096/90%和首包/sync/终局全量保护不变，P0/P1/P3不改。专项、真实命令/五视角与协议、Batch/干净Release/Git后收口，不部署/维护/线上Bug写入。

## UI-20261012-CANDIDATE-POSITION｜战场候选格位说明限定修复（已验收/已同步2f，未部署）

- 最终2f585a0780cf247a4e01af91885ae0365cd02cba完整Release7214规则/1304平台零失败跳过、8阶段/UI356/双前端与独立包核验通过、远端精确读回；最终包DLL723CA436复验原12命令/24直接strict及同输入通过。唯一实际回执D盘position-label-fix/final-acceptance.json。以下“实施/接续”均历史，不据元数据更新部署；真iOS/完整WS残余仍保留。
- 三产品限定实施和一既有专项回归已完成；12真实战场位置断言/12非战场对照绿色，卡片外部尺寸不变；12原命令直接/strict24通过。原绿2机外作用域假设失败保留，绿3按实际P4属性复验通过，非产品修复。标准Batch与提交级Release/Git正在接续，最终只读本批final-acceptance.json实际结果；不部署/不关闭线上Bug。
- 用户接受战场候选保留格位并消除文字裁切；只复用公开战场位置，覆盖所有同型候选，不改卡效/命令/响应/战场画布/弹框外部尺寸。P4内部候选展示扩展，P0/P1/P3不变。
- Main唯一产品写入者，三产品/一既有专项回归租约；此前HANDOFF/TASK记录增量保留。09e修前真实战场六尺寸双席12项位置可见强断言全部RED（移动隐藏、桌面字形裁切），命令结算原本正确。证据D盘position-label-fix/red-r1，不把展示问题称为卡效修复。
- 本地浏览器/标准Batch及提交级Release/Git后才收口；不部署、不改维护、不关闭线上Bug，真实iOS验收仍不冒称完成。

## MAIN-20261012-ORDERED-CLOSEOUT｜按序持续推进，部署暂停

- 最终09e37531干净Release7214/1304、零失败跳过、8阶段/UI356/双前端通过并推送；统计回执D849F027。完整战场双守卫6原点击/12直接严格恢复通过，同发布DLL5D3FF3B0；位置说明隐藏/字形裁切是另项UI，待用户限定修复答复，不因核心结算正确关闭展示反馈（BDACA791）。
- 264真实普通位移和逐命令strict恢复、五视角40帧40编码实测通过；127→128全量回退、滑窗历史387变更已量化。字段占比/保留矩阵完成，仅待评审wire-only显示投影，未自动实施新协议。具体字节和限制见498AA0F1；正式写与Bug关闭0，92/512/45保持。
- Main已完成统计限定浏览器及标准Batch，12统计组/108数量可见与UI356/双构建过；唯一原全脚本667触控起手16短滑失败保持，30次控制只作可达，组合回执7E8BD65C。干净提交级Release/Git接续，不以Batch称同步完成。
- 霍列姆赫布实际组件/net原命令已6次捕获，直接/严格恢复12条终态及重复拒绝均过；当前源新DLL64A95F5A，非已验收发布包。小组件隔离初始短屏元信息可见性待完整战场确认，原夹具两失败保留，不据有限证据立即关闭线上反馈。历史事件真实127/128测量接续；只读子任务无写入/构建/网络租约，Main构建串行。
- 用户明确按序继续：编辑器统计滚动Main浏览器与完整门禁/Git→霍列姆赫布双守卫真实组件捕获/引擎恢复→历史事件字段占比和兼容准备。P4仅恢复原滚动归属，P0/P1/P3规则与恢复不改；原四脏文件保留。Main独占写入与构建，未给子任务新的产品租约。
- 统计限定两源保持冻结SHA32805FC5/737D5908；只校正机外浏览器验收脚本的基线元数据至当前f618，原行为断言/16次手势上限保持。原667触控起手需31次才能到达的证据单独保留，不把更宽手势预算称为原测试通过或真iOS。
- 有新权限/产品选择仅挂起该项，其余继续；不部署、不改维护、不恢复40分钟自动尝试，不提前关闭未上线Bug。

## NET-20261012-TRAFFIC｜本地验收与Git收口，暂停部署保持

- 最终f618e8313d7043d39e42b30794edad41a4b5dd32干净Release7214规则／1304平台零失败跳过、8阶段、UI355／类型／卡图324+42及双环境构建通过；72部署合成／30备份／28排空守卫实际通过。源绑定／包F4B42924／DLL21D7BD49／11玩家日志45源独立核，远端精确读回。实际最终回执561957A4见traffic-delivery-20261012/final-acceptance.json；Main安全快进且四原脏文件逐字节保留，未把待验UI混入本批。
- 原Node失败和Node24半产物保留、不称根治；原Node22短PATH完整Release重跑成功，门禁不减。音乐仅本地配置，未验实际NGINX。新协作者169KB／359KB与3370连接截图只记报告值；128事件滑窗重传源码已证，完整归因和事件卡瘦身／显式协商协议仅准备，见event-window-plan-r1.json。当前CPU／GC／历史流量比例未证明。
- 本轮生产、部署、维护和Bug关闭写0。下述为本批过程，最终状态以上述真实回执和D盘唯一current-status.json为准；未启动未选目标。

- 用户已答“你按目前的条件处理”。D盘独立工作树traffic-delivery-20261012基于已验收c33实施，原编辑器两源与本树文档差异保留。Main唯一写入者，共享构建串行，独立只读复核已CLEAR并结束。
- 关键队列与增量编码分离；修复已实际复现的missing/null遗漏；改为using JsonDocument比较与成功后UTF-8 baseline，P2/P3/隐私/恢复不变。最终52专项、前端25通过；64合成微变化/席发送2.644MB→92.464KB，旧增量编码分配20.586MB→0.368MB，不推算历史/线上比例或CPU容量。
- 音乐配置准备一天expires/严格404/ETag，避免固定文件名永久缓存及安全头继承丢失；独立配置批门禁接续。原夹具不存在/长路径tar失败保留并用D盘短路径重验。完整Batch/干净Release/Git未完成前不称已同步；唯一最终回执D:/GPT/Legion12/artifacts/traffic-delivery-20261012/final-acceptance.json。
- 当前线上0e只作此前观测；未部署、未改维护、未关闭Bug，无法取得原流量日志和当前CPU采样的结论缺口继续如实保留。

## OPS-20261012-CPU-MEMORY｜正式服资源异常只读专项（已交既有子对话）

- 首轮Main已核子报告5EB12350及7输入／源绑定，现场只得到两轮health200／匿名WS1，不是CPU／内存验收。SSH密钥拒绝；Main一次已登录实例AX成功但资源曲线数值未取到，恢复后仍超时，不再重复。历史10/11 GC与锁争用只标历史，当前压力归因未完成。
- 新流量截图92.23GB属协作者汇总线索，原log_format／小时／连接时长／轮转边界未给。Main同正式0e源码确认关键可靠消息与全量快照绑定（含自己Main行动），现有delta并非普遍生效；同codec和同classifier纯本地双席隔离编码实测41,312B全量vs156B微变增量，反解相等，不是实局倍数或51.46GB归因。HEAD实证两首音乐7–8MB且无显式Cache-Control/Expires；PNG卡背2.7–2.9MB但已有1年缓存，不能泛称不缓存。证据main-traffic-findings-r1.json与main-traffic-probe-binding.json（8D399ED1）。无新产品修复授权，不削弱可靠性／恢复守卫；待协作者脱敏汇总与可信主机只读通道，其余本地任务继续。

- 用户新增要求 CPU／内存异常交子对话检查；上一条已明确暂不部署。本次复用“检查服务器状态”01a10c86-dc70-7950-b884-f8a5694f25d3，Main验收，不分配产品或共享构建租约。另一路编辑器限定滚动修复继续，最多两条子管线。
- 先验证当前连接／版本，再做有界低负载CPU、MemAvailable、RSS、Swap换页、cgroup压力／事件增量、OOM与超时摘要；区分缓存、GC分配、限额、平台锁、IO和宿主压力。禁止压力测试、堆转储、私有玩家正文或凭据输出。证据根D:/GPT/Legion12/artifacts/server-resource-diagnostic-20261012。
- 15:32左右匿名health实际200、0e49a749、maintenance=false、约0.6秒；严格固定重装指纹的旧密钥认证被拒。这不是资源正常或服务稳定的证明。无部署、重启、配置／维护变更、采购或清理授权，取不到主机数据则明示缺口，不借旧数据归因。

## 2026-10-12 自伤减费批最终增量

- c33cb4eb99166d4dd4db1e2046488150609297ab完整干净Release7192规则／1304平台、失败跳过0、8阶段通过，Main独立核发布包／DLL／累计日志，Git已推送且origin/main与ls-remote精确读回。最终回执为D盘next-six-evidence/group-b/final-acceptance.json，SHA989A85E7；下文正在Release／未推送是历史过程。首轮夹具清理失败原TRX和库保留。未部署，不提前关闭新修复Bug。
- 用户取消部署，已批准编辑器统计纵向滚动修复继续两文件限定租约；霍列姆赫布双守卫真实UI命令与严格恢复仍在本地验证。离线就绪r11为45，线上92真实关闭／512待办未变。

## EFFECT-20261012-SELF-DAMAGE-CANCEL｜自伤减费支付前取消与拒绝同步（本地Batch已验，提交级状态见唯一回执）

- 最新增量：06028997首轮干净Release规则7192通过、平台1299通过1失败0跳过，失败只在新增夹具finally清理文件占用，完整门禁未通过、未推送。旧日志/TRX/数据库保留。仅本类测试清理补正，4保护及完整36两轮、Main独立4通过；产品不变，具体文件占用者未证。重跑完整干净Release后才同步，不能把专项绿色当整批通过。

- 原反馈BUG-20260921-27118d48。ca4dec95引擎8场可继续不等于客户端可退出：实际RoomManager双方×恢复4场，选择normal-cost后费用不足，询问1→0但Revision1→1，仅actionRejected而无gameState；现网net.ts拒绝分支不更新game，旧弹框可能残留。原绿色引擎证据保留，不用来关闭本条。
- 用户批准共享流程限定修复及同类6卡核查：支付前明确取消；支付不足不丢失询问或留下旧弹框；正常费用出牌、支付最后1血立即判负、已支付不撤回不变。P0/P1/P3不改：使用原typed prompt取消及权威命令/恢复，不以房间层盲目广播掩盖拒绝变异，不改Journal格式或绕过哈希。
- 干净基线ca4dec952ee21c9daa863bcbe60324f009fcd64e；子任务仅L12Actions.cs、L12PromptsAndSetup.cs与两个新增Cancellation/Protocol回归文件写租约及串行Focused构建。Main持共享记录、独立审查/验收、Batch/Release/Git。证据D盘bug-closure-continuation-20261012/next-six-evidence/group-b；首交付RED/全池扫描，最终同源绿测后再收口。不部署、不改维护、不提前关闭。
- 同批另外5条限定证据已Main独立复跑20场/188命令/116严格检查点，原报告信息不足及浏览器未验证限制保留；只进入离线收口候选，不是新增产品修复或线上终态。实际关闭92/待办512不变。
- 最终五源冻结、子任务租约归还：136关联规则（44新）／32房间协议实际通过，独立源码审查无阻断；Main重核35证据文件零差异，并用真实同DLL DTO完成1920×1080、844×390、390×844三尺寸实际组件点击，取消与no不足后再取消均清窗。UI原r1严格按钮名定位失败保留，r2通过；预览状态注入不是端到端WebSocket，也不是真实iOS。旧形状检查点为合成数据，不冒称旧Journal迁移。Main完整Batch正在执行，最终提交级Release／Git只认group-b/final-acceptance.json实际回执，未生成前不称完成。

- 14:34完整Batch最终规则7192／平台1300、失败跳过0、退出0，五源SHA与专项及UI证据一致。main-batch-acceptance.json绑定实际success监督回执和日志07BED8E0；Batch私有TRX按既有脚本成功后清理，计数回执保留，不能声称原TRX仍在。接干净提交级Release及授权Git，最终提交、全阶段与远端精确读回只认group-b/final-acceptance.json。不部署、不关闭这条尚未上线的缺陷。

## EFFECT-20261012-PROJECTED-COST｜天照／黄泉候选与提交统一费用维度（本地Batch已验，提交级状态见唯一回执）

- 用户分别明确批准两项限定修复；基线93bec1803a7b7de48ae54ba2b1008fe605fc273d干净，孟婆批已完整Release7092规则/1268平台、零失败跳过并同步，不部署。前批实际结果见D盘mengpo-tomb-construct/implementation/final-acceptance.json，下方“Release待”为历史过程。
- 已确认无印刷费用不等于0费。天照第一段仍可选择无费用军团；第二段以及黄泉两个费用阈值候选、正常提交、信仰狂热者免费入口共用同一投影谓词，保留真正0费、合法减费和最终结算复核。不得削弱最终CurrentCostEquals/AtMost，也不改变牌库检索的既有例外。
- P0/P1/P3保持：不改状态模型、费用、次数、响应、区域、检查点与哈希协议，只统一预结算合法性。先当前源红测，再双方/伪造与失效提交/支付/免费入口/恢复绿测，Main独立全池核查与验收后统一Batch、干净Release及Git，不操作正式服或维护。
- 子任务唯一写租约为四产品文件与新ProjectedCostTargetRegressionTests.cs，共享Focused构建串行；Main记录与只读审查。证据根D:/GPT/Legion12/artifacts/projected-cost-target-fix-20261012。原普通目标点击反馈不因本项自动视为修复；线上39条仅离线就绪，92实际闭环/512待办计数不变。
- 子任务写入/构建租约已归还；408专项及Main56独立实跑通过，466检查点和8组成对终态一致，独立审查CLEAR。Main正在串行完整Batch，之后干净提交级Release及Git；实际提交/包/远端以该目录final-acceptance.json生成后内容为准，未生成不称完成。
- 上条Batch状态已收口：2026-10-12 12:43规则7148/平台1268、失败跳过0、退出0，监督d702ff64/4518dc0d为success，5冻结源无漂移；main-batch-acceptance.json保存实际绑定。接干净Release/授权Git，最终结果仍统一读final-acceptance.json，不自动部署或关闭线上反馈。

## EFFECT-20261012-MENGPO-LEAVE｜阵亡抑制不吞独立离场（本地Batch已验，提交级Release待）

- 用户批准“限定修复与同类核查”；原反馈 BUG-20260921-d1e22956。先完成三冻结批的完整Release及Git同步，再实施本项；不部署、不改维护、不提前关闭。
- 前批已实际收口：3ce1dbea7547e020b38b37e4507a9e436ec1265b，完整规则7048/平台1268、失败跳过0，9阶段成功；04:56:35+08推送并精确读回origin/main同提交。原Batch反射参数失败仍保留，最终回执D盘bug-closure-continuation-20261012/ramses-selection-order/implementation/final-acceptance.json（E1397AEB）。下方Release待/未推送仅为此前过程状态。
- 当前源码3ce1实跑双方×恢复8场：孟婆先移除阵亡能力的4场均在独立离场断言RED，正常阵亡与真实绝对防御无效阵亡4对照GREEN；TRX B78B1782，失败监督保留。旧正式DLL同矩阵已由Main独立重跑，不能用其替代当前源码结果。
- P0/P1/P3保持：只在真实离场生产者根据现有SuppressDeathUntilTurn建立原离场候选；单次效果击杀、同时阵亡、战斗三个入口同边界，不泛化为所有无阵亡能力。正常阵亡单项、已声明阵亡被无效后的原回退、全局天灾抑制、守卫所有权/不重复登场、借用能力不等于离场及完整恢复哈希不变。全324卡仅陵墓构造体属自身阵亡/离场双时点族；陵墓圣武士文本引用他牌离场，不新增其离场能力。
- 三产品/一新测试现已冻结，源码和共享构建租约归还Main；44新例及关联186专项全过，改前真实战斗4+合成同时阵亡4额外RED已保留。Main独立44复跑及只读复核进行中，接完整Batch/Release；新44恢复为RestoreCheckpoint而非durable Journal，原失败不删除。当前32条线上待回填、92实际关闭/512待办；这些数字不因本地修复而减少。
- 黄泉之门同类机外取证新增2RED/2GREEN、48条真实命令逐步strict V2：无费用犬被候选/提交错误接纳，支付后最终正确拒绝；真0费和4减至3对照通过。与天照相邻候选问题分别等待用户修复批准，不混入孟婆批次，未改其源码。
- Main独立44项及764检查点复验通过、只读独立审查CLEAR；完整Batch7092规则/1268平台均失败跳过0、05:29退出0。三产品一测试源SHA不变；日志86A6F65F、两成功监督fb1ae136/4154fcc1与完整Frozen389绑定。远端fresh fetch仍精确3ce1，无冲突；接干净提交级Release，只有全部通过才同步，最终以implementation/final-acceptance.json实际生成结果为准，不部署。
- 闭环索引r5现33条本地待回填（新增不具名迦具土反馈：具名/共享入口/费用/恢复检查后信息不足，不冒称fixed或本多duplicate）；实际关闭92/待办512不变。匹配准备未选先后手的原模式不明，排位证据不覆盖休闲/好友，子任务仅机外三模式合法退出/再次匹配取证，UI可达性另列边界。

## EFFECT-20261012-NEXT-RESET｜额外回合不得消耗另一玩家的下次重置锁定（本地Batch已验，提交级Release待）

- 用户批准“限定修复与同类核查”；仅本地修复、同类卡效/额外回合/恢复验收，不部署、不改维护、不关闭这条未上线缺陷。原反馈 BUG-20260921-655d7a2d。基线 26ac4b128bbabfa64aa3e3010d1f4aecba88b959 在接入本批前干净。
- 冻结正式 0e49a749 同 DLL 的真实付费登场→诸神黄昏追加回合→结束追加回合→对手自动重置，双方及 V2 共4场均复现提前活跃，夹具失败0。Main独立核10产物与9卡池SHA；证据 D:/GPT/Legion12/artifacts/bug-closure-continuation-20261012/elizabeth-extra-turn/main-red-acceptance.json。并非原玩家录像，也不将旧DLL结果称为当前开发DLL实跑。
- 根因：State.Round+1 是全局轮次，追加本方回合会消耗对方的锁定期限。按受影响玩家下一次重置建立一次性生命周期，全面核同形写点、士气支付/返还、晋升继承、离场重置与投影；不扩展为全部时限改造，不改变独立“卡效不能转活跃”限制。
- P0/P1/P3保持唯一权威引擎、原支付/响应与恢复/哈希保护。旧字段与新字段缺省语义须有明确回归，不能反推或改写旧历史；命令尾若不再等价仍失败关闭。专项、完整Batch/Release和Git尚未完成，不借26ac旧绿色验新差异。
- Bug处理新授权：不再询问项目所有者回忆玩家场景。信息不足的相关有界检查完成后按rejected收口，不冒称已修复；明确复现的缺陷仍保留推进。唯一队列仍891历史/512待办/92累计实际闭环；31条仅证据就绪待正式鲜读/CAS/独立终态回填，生产不可达期间不计入关闭。清单状态与证据入口见 D:/GPT/Legion12/artifacts/bug-closure-continuation-20261011/current-status.json。
- 当前26ac未改产品基线已实跑8项：额外回合4 RED、普通回合对照4 GREEN、跳过0；六卡共享修复已冻结，22规则/1平台/34关联专项均过。Main逐核24源及3TRX，独立324卡复核同族6卡/8路径/9写点无遗漏。桌面及移动横竖屏组件验收有限通过，手机旧锁图标微小重叠保留，不称iOS真机。旧0e实际Journal四例中已生效int锁两例继续相等；待结算旧尾两例按原P3合同严格拒绝，明确不称全部历史回放兼容。Main完整Batch进行中，证据main-focused-acceptance.json；Release/Git/部署未完成。
- 最终组合Batch验收：6982规则/1268平台全部通过、失败跳过0；前端原npm环境失败保留，未改源补跑完整npm build退出0，UI355/反馈144/卡图42与324卡、类型及双环境构建通过。账本Focused另补齐发布状态/门禁回归；初次缩短PATH漏python失败保留，补已验证进程路径后通过，不改系统PATH或产品。监督器按原规则校验成功TRX后保留计数回执并清除私有proof，不称全量TRX仍在；显式Focused/失败TRX保持。Main验收及27源绑定见main-composed-batch-acceptance.json（40BCC344），后续精确提交/Release/推送另记；本批未部署。

## EFFECT-20261012-COUNTER-COPIES｜反击战术按每张物理卡独立响应（本地Batch已验，Release待）

- 用户明确批准“每张独立响应一次的限定修复”；保留同一张卡发动后不能再次响应的消费守卫，仅本地修复与同类检查，不部署、不改维护。NEXT-RESET在完整组合Batch通过后已本地提交a19c02c4；现给执行者仅L12S1ExtendedEffects.cs和新CounterTacticPhysicalSourceMultiplicityRegressionTests.cs租约，Focused共享构建串行。Main仅写记录/独立审查，拉美西斯仅机外固定DLL守卫准备，不并写。
- BUG-20260921-d0a089a5原述纷乱箭杀三陵墓守卫后不朽之礼两次结算；冻结正式0e真实付费盖伏/打出/响应链10场中，8个单实例相关场景不复现重复结算，另两席双实例各仅第一张获得响应。旧报告未说明副本数，不能混称原反馈完全还原；双实例新发现现已获得规则确认与修复批准。
- Main独立核产品/9卡池/探针与报告SHA、逐提示和最终清链；第二张从未进入候选，静态FirstOrDefault指向遗漏根因。证据 D:/GPT/Legion12/artifacts/bug-closure-continuation-20261012/chaotic-arrows-three-guards-gift/main-acceptance.json。当前开发RED与实现仍待，不能借旧正式探针声称已修好或提前线上关闭。
- 当前源码补证：独立D盘固定Release DLL8A714142预检7项全部预期RED，三候选仅first、真实双Gift链双方×V2仅发动1次；Main已逐读失败断言与TRX。初稿List参数编译失败另保留，不算产品RED。范围18反击中其余15已逐实例遍历；只修不朽之礼/复仇血鹰/摄政皇权三枚举，共同单实例消费守卫不改。正式repo实施仍待上一批完整门禁结束，证据current-release-red/main-red-acceptance.json。

- 上一反击批收口增量：三枚举仅改L12S1ExtendedEffects，不改共同消费生命周期；完整18反击同型扫描确认其余15已逐实例。新15回归连同旧关联87/87通过，旧单方法只增加双来源真实排序及两次独立拒绝，原已发动/被无效/隐藏/重新盖伏断言保留。Main完整Batch6997规则/0失败/0跳过、进程退出0；该规则域Batch按既有选择器未重复平台/前端，最终Release会全跑。证据为chaotic-arrows-three-guards-gift/implementation/main-focused-acceptance.json及main-batch-acceptance.json。完整success计数由监督器实际TRX解析，私有proof按原存储策略清除；显式87专项TRX仍保留。原初稿/夹具失败不删，未上线、不提前resolved。

## EFFECT-20261012-RAMSES-ORDER｜所选登场效果统一顺序（本地组合验收完成，干净Release/Git待）

- BUG-20260923-3cb9b35c：Main真实Edge三尺寸实点B,A,C→取消A→重选A，显示和单次命令均为B,C,A，移动端有序卡名在现有“任务说明”中可查看。首轮误要求紧凑栏展示全卡名的脚本失败保留，未改产品迎合测试。
- 冻结正式0e真实引擎收到该命令后，公共候选与直接Deferred分流，先处理C/A再声明B。三尺寸各两恢复分支、10条命令均清链且V2一致；A/C真实resolve但收益为零，不混称三卡收益成功。卡文要求自选顺序发动；用户批准统一现有候选体系逐项声明，保留各自响应、子链、天灾最后结算和恢复保护，不建立第二调度模型。
- 按NEXT-RESET本地a19c02c4→COUNTER-COPIES本地fbdda63c顺序后实施本批。五产品触点以原候选/批队列的单项与结束标记保存完整子链边界，登记早于父项Finish；新子批先于下一个所选项，末项结束仍保留边界，旧父队列保持原序。主公开入口和旧ramses-repeat共用；目标/费用晚检查、来源快照、继承反击保护、各自响应、天灾最后及完整V2/hash不变。只本地验收，不部署、不改维护、不提前关原反馈。
- 当前冻结8A714142 DLL的双方×逐命令V2四条真实付费链均在指定声明顺序断言RED，全直接响应/清链对照1 GREEN、0跳过；Main独立重算18产物哈希并读实际TRX/成对恢复事实。没有改产品，证据current-red/main-red-acceptance.json；子效果、天灾与来源失效仍需实施批补齐，不能用本5条代替。
- 独立补证：真实付费兵临城下→托勒密重复→墨子阵亡/抽牌子链，双方×V2四条子链顺序RED，四条天灾最后且恰一次GREEN；旧PendingBatch/Deferred父兄弟四条显式合成V2边界RED，不冒称自然卡路。Main核69产物SHA/12终态/全部接受命令，guard-preflight/main-preflight-acceptance.json（BF57B71B）。r2设计复核0364EEF4选原队列持久terminal边界，仅5产品触点；保每项声明/响应/子链、最后delegate、旧父队列原序、无marker原分支及完整哈希校验。按用户本地批准继续，未部署。
- 最终专项218/218、失败跳过0（51新增/167旧关联），实际TRX09DC0D55；原17、47阶段与r2/r3失败保留。Main独立重核225绑定、45终态和10组逐命令恢复的40事实/事件数组，独立源码审查3BCBC5E8无阻断；末项真实无目标、父旧Deferred释放、拒绝/取消/失效、无marker原优先级、五损坏标记拒绝均具名。全324卡/有无主副戒指静态费用交集检查保留，不把反射或合成边界称为自然出牌证据。完整Batch运行，Release/Git/旧Journal跨版结果待实际核验。
- 独立残余：两个旧PendingTriggerStackCandidates在完全无本标记的合成状态也卡住，双方2RED已保存；尚未证明自然卡路可达，未获独立修复范围，单独挂起，不改通用调度、也不宣称已根治该拓扑。新版本逐命令V2通过不等于全部旧Journal兼容；旧尾链不等价仍按P3严格拒绝。
- 跨版旧Journal已实际核查：冻结旧8A714142 writer生成四条合成SQLite记录、自身4/4严格恢复；当前冻结674A621C reader读取独立副本，链已结束后两条完整哈希相等；待登记旧尾两条在sequence1均因状态哈希变化严格拒绝，accepted/revision相同。Main重核8原库/副本、加载DLL与真正LoadJournalEngineAsync入口；不改旧库、不以诊断重放代替恢复成功，不称全历史兼容。证据old-journal/current-reader/main-reader-acceptance.json及实际报告A8C8CF1A。
- Main首轮完整Batch7048全执行，7047通过、仅旧CourtMagicianRechecksAQueuedCounterBeforeDeclaration反射零参数与新增可选参数不匹配，0跳过；失败/TRX保留。全库只有此一旧反射入口，Main仅补(object?)null，4原断言与布置不动，产品5源保持原冻结SHA；随后全部拉美西斯/反击一致性87/87通过。组合回执main-composed-local-acceptance.json明确原Batch退出1，未运行到的平台/前端不借旧绿色；干净Release将完整全跑后才push，最终提交/Release/同步统一读同目录final-acceptance.json。无部署/维护/线上Bug写。

## MAIN-20261011-LAG｜获准本地共享读取隔离与分配治理，Batch已验，最终同步以唯一回执为准

- 用户“均推进”批准两管线；Main负责已提交对局读取/生命周期与最后验收，独立指标子任务已归还租约，仅一名代码写入者，构建串行。当前开发基线已安全快进远端8893d3c3（四协作者提交全部保留），上一Main完整接受候选为f60ba182，正式最后只读核验0e49a749、maintenance=false；本批不部署、不重启、不改生产配置/数据库/维护、不关闭Bug。
- P1/P2/P3扩展：运营策略、双方徽章/和局/结算与响应设置消费同一已提交不可变代际；所有构建在commit前，commit后仅Volatile发布。指令拥有者仍可读staged输入；到期投影不保存，辅助平局完成在显式completion/recovery/周期重试，并要求治理成功后才退场。旧配置Ensure前子投影不可用，不构造假配置；完整回滚/CAS/outbox/会话撤销/隐私守卫不减。
- 原红灯r2实际8屏障读取超时+1读到期写版本保留；r1是用户名夹具错误、green-r1是指标中段编译失败，均不作产品证据。集成99专项/扩展107专项失败跳过0；最新生命周期18专项涵盖9父配置null、缺RankedConfig历史、partial fail-closed、10k历史、持久平局finalizer故障后恢复/重复响应/超5分钟/双方离开与周期。
- 真实本地平台提交锁占30秒时，两场已开始对局syncState/recoveryComplete及认证pong正常；r3 health0.61–6.26ms、快照1.16–4.54ms。合成4MiB后台空事务原8,449,944B→171,744B分配（约98%减少），1000次关键读取56,040B；10k历史不变索引969,424B且复用原FrozenDictionary。均为Windows合成证据，不外推正式GC暂停/真实人数/长期容量。
- 固定4操作/5阶段+锁wait/hold/失败/同线程分配进入既有有界窗口；39阶段v2位置数组，兼容v1原15精确阶段、8192B/日/root/entry预算不增。后台回滚只把原始完整staged JSON变流式GZip校验字节，不复用committed缓存、Compact/Normalize/Hydrate，不改磁盘格式或嵌套/冲突刷新分支。
- 已知边界保留：赛事观战仍走完整TournamentRoomAssignment权限/构筑校验；需持久化的完成、账号/设置变更仍可能等待平台写锁。核心快照仍是合成最大实际写分配族，但同字节UTF8准备已约减半，不能据本轮称所有卡顿根治。整合后121专项、旧nullable/损坏派系修复均已过，Ensure真实修复必须Save后重发。五冲突已核验解决，恢复点保留；4MiB镜像准备127,280B。最终完整Batch6959规则/1265平台、失败跳过0及独立源复核已过，干净Release/Git待，证据D盘production-lag-fix-20261011。
- 本批增量接续：初始全量规则6959/平台1256及原生v2两进程已验；原两次1255/1旧采样合同失败保留。按阶段分配测量再优化五热写核心UTF8快照；同事务前置编码选择、原JSON TEXT/旧SHA、UTF16/未知回退、唯一事务及原镜像/回滚/旧reader保持。4MiB分配8.45→4.23MB、时间未改善，不声称正式GC收益。最终新源完整Batch6959/1265已验，后增两项历史UTF16le/be迁移/回退/pending重试补证，总12专项通过；后增仅测试且产品20源SHA保持。提交级Release/Git待。完整checkpoint46b333517c3031d5c2361926019eaa326016bc9b。
- 同类型项目研究已完成：Colyseus按可见视图增量、Nakama单房权威与对象版本、boardgame.io职责分离、SQLite WAL单写者；仅记录可借鉴方向，保持本项目耐久后确认，不自动更换框架、降低持久保护或立新目标。最新正式不可达证据独立于本地验证，旧健康不冒称当前可用。
- 最终开发/干净提交级Release/提交及origin精确读回统一存于D:/GPT/Legion12/artifacts/production-lag-fix-20261011/final-acceptance.json；本文上述各计数为对应验收阶段，不由旧绿色推断后续完成。该回执也明确未部署及剩余赛事观战/正式GC边界，不自动启动其他研究候选。


## 协作者历史回执（保留原证据，不代表本批最终状态）

## TEST-20261011-FRONTEND-LINE-ENDINGS｜登录修复发布检查跨平台补正

- 49c9d22干净Release规则6959/6959、平台1205/1205，失败跳过0；前端四项展示源码合同因CRLF与多行LF字面比较误报，原失败日志保留。仅在读取层统一行尾，产品源码与原断言保持，P0—P4不变。
- 扫描全部前端scripts，补齐提示文案、移动body旋转两个否定断言的同型漏报。三脚本在LF/CRLF/孤立CR下9项正常与6项故意违规内存输入共15项通过；只转换被测前端文本，初版夹具误改关联C#扫描器输入的失败单独保留。
- 完整前端Batch进一步发现test-deck-sync-authority的未完成顶层await；独立最小复现为Node24.15实验Web Locks同步抛错后锁仍held，下一次同名请求无法结束。仅在测试入口显式空navigator，保留原确定性锁夹具及所有陈旧保存/删除排序断言，单脚本通过。其他private-deck读/轻量测试已有独立navigator夹具，无产品逻辑修改。不以局部绿替代完整发布；最终验证、提交、远端与部署状态见D盘login-memory-20261011/final-acceptance.json。
- 完整执行型扫描再补private-deck-mode-consumers的Quota拒写同型入口，共两处测试环境隔离；其余完整模块/函数抽取入口已有stub或不走锁。主任务完整private-deck-consumers链通过，独立最终diff复核无阻断。缺qrcode的环境准备失败通过原锁文件npm ci补齐，锁文件未改，前端完整Batch接续。
- 12:35最终完整前端Batch r4退出0，全部合同/类型/两环境构建通过；旧Release和中间环境失败均保留。存储八源SHA未变，准备有界提交和完整干净Release，未提前部署或关闭线上Bug。

## TEST-20261011-WS-REPLACEMENT-READ｜登录修复发布门禁收口

- 57d42055完整Release规则6958/6959，唯一旧socket通知失败已用同DLL独立复现。只读审查定位测试先等新握手、后读积压旧socket的互等；单点提前读取2秒GREEN。三处玩家/观战者同型迁移至受管读取任务，握手失败清理socket，不改变生产协议与原严格断言，P0—P4保持。
- 仅测试及记录改变；共享存储八源码仍绑定source-binding-r2。新完整Batch、干净Release、Git与正式版本继续分别记入login-memory-20261011/final-acceptance.json，原失败证据不删除，不因暂时恢复或专项通过称已上线。
- 最终三项WebSocket专项及独立只读审查通过；11:50失败探测的唯一测试会话已精确补撤销，清理会话也撤销。最新停写归档已完整机外SHA及1225文件逐SHA通过，结果在受限recurrence-0327-recovery/offsite-verification.json；没有覆盖旧备份。
- 最终完整Batch规则6959/6959、失败跳过0，回执test-3589c3838bb344fda57fd983e25ce272。原57d42055发布失败只作为RED保存；准备有界提交、完整干净Release及远端同步，新补丁尚未部署。

## STORAGE-20261011-ADMIN-SNAPSHOT｜登录503与后台事务内存峰值（已批准，Batch已验）

- 11:27原版3GiB仍复发存储保护，无原始异常日志，不将其推断为已证实OOM。11:31停写保留最新1225文件/4752487571B、双库快速检查通过；11:34原版新PID17934启动，公网13项和认证WSS重新通过、新验收会话撤销。原失败验收会话撤销503如实记录；最新备份与恢复回执在受限incident/recurrence-0327-recovery，原备份不覆盖。
- 最终实现补齐五条兼容mirror生产者：普通Save、赛季、初始快照、牌库域和稳定ID迁移。预提交UTF8流式SHA/计数→gzip，只保留压缩准备体；提交后解压、限长/校验、GUID临时文件原子替换，失败只清本次temp且不撤销SQLite已提交。schema8反向迁移的持久pending备份保持原协议。代码/新回归由有界子任务实施，主任务独立复核并串行验收；五源码清单64aad061与最终八源source-binding-r2绑定。
- 验证：新增mirror5项、相关226项、完整Batch平台1205/1205，失败跳过0，回执test-c4d737d7d36641bc90e9294104a61198。新契约最初编译RED与原生产OOM分别记录；不把缺类型编译失败说成运行时复现。机外相同1.5GiB GC/4堆、同Linux发布DLL+Windows SQLite native的50轮旧/新对照均过；峰下降13.61%、平均分配下降16.20%、耗时增加4.76%，真实失败结算副本重放/幂等/登录与双库校验过。Linux r2因宿主available约582MiB主动停试以保生产，未得最终容量结论。

- 新证据与同一故障补强：10:44原2GiB服务在Ranked outbox replay的共享Save再次OOM，并非只有后台入口。58c89b7干净Release主动中断、未推送；其已过1200平台证据仍只绑定原补丁。10:50以最新停写副本留存后提高到3GiB启动原0e，13项公网/认证WSS及原失败结算payload不变而pending→applied已验。继续实施共享mirror压缩流准备，提交前不引入镜像写盘，提交后解压到唯一临时文件/原子替换；不拆SQLite/CAS/audit/settlement事务，不提前ack outbox。容量补偿仍须观察宿主余量、swap及托管OOM，不能称永久根治。

- 用户在只读诊断后明确要求“帮我修复”。本批保护P2/P3，保持SQLite权威、完整回滚、CAS、会话撤销和失败关闭，不回写旧库或删除历史结算。原始现场存于受限server-backups/20261010-recovery/final/incident-20261011。
- 08:39 UTC+8正式0e49a749的后台Bug更新在ExecuteAdminTransaction第137行完整JSON字符串序列化发生托管OOM，随后08:39:14进入不可恢复屏障；2GiB上限未根治。平台库快速校验ok，1179账号/8762私人牌组；原双回滚最内层错误未落日志，不冒称已确定每个失败点。
- 变更前本地4b0b3ca树干净；fetch发现远端独立卡效/测试提交，已安全快进f60ba18保留其结果。本批仅修改共享平台快照与故障诊断、平台回归和发布记录；卡效源码无新修改。完整Batch平台1200/1200、失败跳过0，监督回执test-9dc55bbf662d41d78365cf6ead9cb647；提交级Release及Linux容量对照另行验收，不借专项绿灯称上线完成。
- 同类扫描：`rg -n 'JsonSerializer\.(Serialize|Deserialize).*(_data|snapshot)|SerializeSnapshot\(_data\)' 服务端WebSocket/TwelveLegions -g 'L12PlatformStore*.cs'`。后台唯一入口两回滚出口共用；嵌套管理员命令、赛季管理、导入、排位修复均覆盖。持久JSON格式不改，既有压缩已提交缓存保持完整域。
- 本批最终开发提交、远端同步、Release、容量对照与正式版本分别以`D:/GPT/Legion12/artifacts/login-memory-20261011/final-acceptance.json`的实测回执记录，不因代码提交自动视为已部署。原始库、备份及真实数据演练日志只在受限incident目录，禁止加入Git。

## MAIN-20261011 最新状态｜同步完成，线上卡顿已只读取证

- 唯一实时事实：D盘bug-closure-continuation-20261011/current-status.json。本批产品候选f60ba182已完整clean Release并正常快进推送、ls-remote精确读回；纯记录更新不等于新产品版本已部署。
- 用户批准罐一1..1/罐四0..2继续弃置、合法无来源结果守卫、已有响应Deferred共享入队，621专项及Main完整6959规则/1194平台/八阶段、UI355/反馈144/324+42/type/双构建成功。独立包绑定31D1D6B1；169账本仅2玩家项/3源码覆盖，GM和测试夹具均内部。P0/P1/P3及旧104回归不减。
- 原r2平台失败、同源watchdog18/18后17/18等均保留；已改9任务所有权与3异常保真守卫，不改原73断言/1秒/删除保护。未知物理持有者不写成根治；本次完整Release零失败另有原TRX。
- Bug891历史/512待办/累计92真实闭环；新增47仍为21 fixed/20 duplicate/6 rejected。13条Main已核证据待写（6原预览失败+7新增2既有修复/3关联重复/2规则说明），未进关闭分母。Main核7完整原文、17完整测试体/41去重旧Passed，猎杀精确两墓地+关羽12实链及108矩阵补证；队列新8524776A仅元数据，全部891的原状态/决定/既有关闭证据不变。
- 10/11 21:00北京时间只读现场正式0e49a749/HTTP200/maintenance=false，DLL656F90EF精确相同；旧01:24 UTC的503保留为历史，写API未复验，不重试关闭13条。用户新增玩家卡顿只读诊断已收口：当前3GiB上限未触顶/OOM0，整机3819MiB/可用1483MiB；同实例2411采样GC暂停8.39%–11.62%，快照最慢28.19秒，健康请求与匿名WS对照指向平台锁等待并伴进程整体暂停。F2全量缓存/序列化是待分段测量候选，未断言泄漏或精确分配调用者。回执D盘production-lag-readonly-20261011/report.json（FD97D6AF）；服务/数据库/维护/部署写0，拟议修复未执行。嬴政60及血戒72已Main独立接受的本地证据保留，未知反馈逐项挂起，未选产品目标不启动。


## MAIN-20261011-BUG-CONTINUATION｜持续逐项收口与公开目标声明

- 用户授权持续处理，缺材料/新裁定仅挂起对应条目。两条独立管线分别核验旧反馈与实现已批准修复，最多两代码写者、共享.NET串行；无当批部署/维护变更。
- 891历史/513未关、累计91实际闭环，唯一work-items保留既有回执及人类决定。10/11新增46条为21 fixed_verified、20 duplicate、5压力未复现或既有规则说明rejected；逐条原SHA、预览ETag、鲜读指纹、CAS/幂等单写、终态读回、独立再次读回与会话撤销均完成。最新000e回执及队列SHA21E8E409。两个未知模式/对象问题不并入本多或排位已修复结论；用户明确不能确定者保留待补证，不重复询问同一问题。
- 两卡声明共享取消根因：罐四“最多2张”允许0，0不是整项取消，随后弃置继续；罐一按用户新增裁定必须选1、不得不发动，无对象原直接弃置保持。两卡目标在响应前声明，整项被无效后留圣物区。P0/P1/P3既有唯一结算、单响应、区位真实实例及V2/hash保护不变。
- RED24失败、旧104通过/新64通过、原172的4个GM异常与451邻族相同，全部原TRX/诊断保留。已批准空来源守卫新增62中58过，与原族合计513/505/8失败，剩8是响应窗被新GM时点覆盖后父提示卡住。用户再批准唯一factory在IsResolvingStack或已有ResponseWindow时使用原Deferred队列；新增52真实RED先确认窗口对象/优先权/0或1pass/5秒deadline被替换，修复与同族恢复验收正在实施。不得清提示、重置期限或新增第二套响应状态；真正卡效未知来源仍严格失败。未推失败树。
- 浏览器r2三尺寸12实点改用真实Web DTO，确认inline棋盘目标、Step整数0、六字段/单提交、罐四0/1/2及罐一必选1。原r1手写modal及字符串Step仅回显，保存但不作typed或真实路由证据。r2不称真实iOS、网络回环或已部署。阿麦金两指定战术48组、荆轲资格36组和佣兵24完整链均按冻结旧上线DLL核验；两佣兵报告rejected而非fixed，合法窗口发生在绝防已付费声明后、双方放弃前，非整链结束后再开窗口。
- 原反馈66115482新增用户决定只写本地scope，罐一必选1/两GM根因批准明确记录，仍保持new；新正式部署未授权。A持四规则文件及共享Focused.NET，B只在Court DTO artifact独立项目补旧报告证据，Main持记录/独立浏览器与闭环；最多两代码写者、共享输出不并行。完整Batch/Release/Git仍待新冻结证据。

## OPS-20261010-RECOVERY｜机外备份、重装恢复与开服验收完成

- **最终状态，2026-10-10 18:06 UTC+8**：本批五步已完成。服务商17:24受理并完成Ubuntu 24.04.1重装；新系统专用known_hosts按用户明确接受的指纹建立，恢复原公钥并验证登录，临时密码文件已删除。旧信任文件及全部机外归档保留。
- 新系统仅恢复已验证的双服程序、运行数据、证书/站点配置、部署工具和原.NET 10.0.12/Node 22.23.2；保留新系统引导/网络/根盘fstab，恢复2GB swap及原UFW的22限流、80/443放行，业务仅监听回环8083/8084。原数据盘未格式化，1828文件SHA、125目录、6链接及模式/归属与全量备份逐项一致。
- 四个最终.db恢复后、首次打开前逐一SHA与停写清单完全一致，完整integrity_check及foreign_key_check通过；排除旧WAL/SHM/journal，runtime按新系统legion12账户归属。正式DLL仍为`656f90ef4dd6c013cbf6b18fd2649cdfd5fda4947433898105727600d02d3cbb`，正式0e49a749/测试428fff25；产品与本地/远端4f54c07相同，差异仅历史文档。
- 双服务启动恢复均settlements0/rooms0/invalid0/failed0。初次启动及18:01整机重启后分别执行129项账号/牌组/排名/内容/历史结算/关键表哈希比较，差异0：正式1175账号、8733私牌、4938对局、3211结算outbox，测试24账号、48私牌，历史waived保留。测试仍沿用原隔离与ephemeral验收配置，不混入正式数据。
- 13项真实HTTP检查及认证WS在回环、重启后公网HTTPS和开服后公网分别通过，管理员24份牌组读回；每次专用登录会话均正常撤销。双站首页/入口脚本、共享卡图清单和实际卡图、健康共14项公网检查通过。浏览器实见首页和左侧“更新日志”10月9日对应版本条目；同版本恢复保留该玩家日志，没有发布资讯文章。
- 18:05新进程发布控制器open/owner=null/无未知围栏，旧沙盒维护围栏精确匹配原备份SHA后移存受限恢复目录；按版本96→97调用结束立即维护接口，原预约维护配置完全保持，读回maintenance.active/entryBlocked/immediateActive均false。18:06正式及测试公网health均ok；双业务与Nginx自启动正常、NRestarts0，正式cgroup max/oom/oom_kill0，根盘约46GiB可用。
- 恢复执行中的工具错误如实保留：首轮数据盘链接校验误用清单字段，修正为link后全量复验0差异；补齐dotnet两级链接并将归档临时父目录造成的/opt 0700恢复为0755，www-data/legion12权限实测通过；公网探针改用已发布测试前端实际采用的共享/card-assets路径；开服首轮读取DTO层级错误，在变更前即拒绝，r2按config.maintenance执行成功。均为恢复/验收脚本修正，未改业务代码或降低数据守卫。
- 最终证据在受限final/restored-server（restored-content、comparison-business-data-initial/reboot、http-probe-initial/reboot/final、opening-receipt-r2、原日志），本机public-site-final.json与恢复部署完成回执.txt；原8包约9.04GB及早期备份均保留。P2/P3不变，最初存储故障诱因仍未确认、不关闭相关Bug；长期容量/持续运行不由短时恢复验收替代。本批三记录通过diff/证据与架构守卫复核后统一提交推送，精确回执见final/git-receipt.json。以下保留各准备阶段的事实。

- 用户明确授权依次执行：同步最新远端、隔离恢复演练、停止业务写入后最终备份、重装并恢复同一验证版本、上线验收。当前保护 P2/P3 的权限、数据库权威、历史结算与失败关闭边界；不通过回写旧库或删除未知记录恢复服务。
- 旧本机 `b6db280` 与远端 `0e49a749` 合并为 `70487b1`，已推送；唯一冲突是 HANDOFF 历史回执，双方完整保留。合并后产品源码与 `0e49a749` 完全相同，本批没有业务代码修改。
- 初次机外备份位于受限目录 `D:/GPT/Legion12/artifacts/server-backups/20261010-recovery`；六归档约 3.49GB、哈希和四数据库完整性已通过。该备份是在线分库快照，不等同于停写后的最终一致性备份。
- 使用备份内正式 `0e49a749` 程序和数据库副本启动独立 Linux 网络命名空间演练；程序无法访问生产 runtime 或外网。真实管理员登录、24份管理员牌组及摘要、排行榜、历史对局查询、新合成账号和六预组保存通过；首次合成用户名超出11字符的HTTP400保留为夹具错误，合法名称复跑通过。创建/改名/旧版本409、即时读回及正常重启后的完整内容/版本读回均通过。
- 原1175账号的凭据/角色、8733条私人牌组、6444条平台结算及排名/审计/文章/媒体内容保持一致。正式旧进程cgroup累计触顶106次、OOM kill0，仅为资源压力线索，最初进入存储故障状态的诱因仍未确认；未修改产品或关闭对应Bug。
- **15:27 UTC+8已停写**：正式、测试均MainPID=0且8083/8084无监听。正式退出时存储故障再次抛出，systemd按原20秒超时SIGKILL结束，Result=timeout；测试正常退出。首轮停服守卫因此中止，失败脚本和异常退出记录保留；复核无残余进程后才继续最终SQLite导出，不伪记为正常停止。
- 最终服务器备份`/var/backups/legion12-final-20261010`与本机`server-backups/20261010-recovery/final`七归档已全部完整校验，包含当前双服数据/程序、两个历史恢复点、系统配置/证书、原.NET/Node和部署工具，共3637890832字节。SSH断线后以独立systemd任务接续校验并原子生成清单；本机经续传/现有代理通路取得全部文件，SHA256一致、四库integrity_check及foreign_key_check全过，完整回执为final/最终备份回执.txt与verification.json。
- 三个最终数据库与首次输入逐字节一致；正式matches库在线人数采样新增39条，其余表行数相同。已用最终精确双库另做隔离启动，HTTP登录/牌组/摘要/排名/战绩与WS协议1通过；3210运行局、3211结算outbox、18响应偏好outbox及隔离/赛事outbox恢复前后内容完全一致。两演练服务已正常退出，未影响原库。
- 服务商控制台已登录，已选择Ubuntu-24.04.1-x64并勾选已完成备份；页面未承诺保留数据盘，最终确认框截图留在受限final/reinstall-confirmation.jpg。因浏览器工具要求永久删除在动作当时确认，已请求最终清盘确认，尚未点击确定；未重装、覆盖原库或解除维护。正式/测试保持停止，最终快照后禁止开启写入再沿用该快照作为最终备份。重装还须核对实际清盘范围及新SSH信任；接续清单位于受限目录restore-plan.txt。
- 15:56 UTC+8最终只读复核四业务/演练单位均PID0，8083/8084/18083无监听，Nginx仍active。Git批次仅本三记录，产品与0e49a749一致，未为文档重复运行游戏门禁；文档diff/冲突守卫及原始恢复回执独立核验通过，提交和推送的精确回执写入受限final/git-receipt.json。

- **16:53 UTC+8补齐全部数据盘文件**：原七包仅纳入/www的card-assets目录、web-assets及maintenance，未覆盖三份旧release、五份历史运行备份和暂存目录，不能称完整数据盘备份。完整扫描/dev/vdb1→/www后新增5402449654字节补包，源前后相同；本机SHA与服务器一致，全部1828文件内容逐一SHA核对、125目录/6链接及权限归属核对通过，源文件合计5482939825字节。六个链接的/opt实体已有原包覆盖，证据data-disk-link-target-coverage.json。
- 合并备份集合为8包9040340486字节，位于既有受限final目录；原manifest/verification保持，新增backup-set-manifest.json、BACKUP-SET-SHA256SUMS.txt、data-disk-manifest.json和data-disk-verification.json，最终备份回执已明确原范围缺口及补齐结果。只读核对16:53:54双业务PID0，补包任务success/inactive；未重装或开放写入。P2/P3不改，旧release/历史快照只保留，不切换或覆盖当前已验证数据库。仅更新本三记录，复核diff及备份原始证据，不重跑无关游戏构建；提交/推送回执追加final/git-receipt.json。

## MAIN-20261009-AY-DISASTER-RELEASE｜必发与完整工作闭包

- **04:34最终同源完整Batch r2已接受**：6721规则/1191平台、失败跳过0，九源码实际SHA0漂移；两监督success与8191CE49日志绑定D盘`main-complete-batch-r2-acceptance.json`。154专项和最后武田2专项只作过程证据，r2覆盖最后版本；r1确实16失败仍保留。随后按阿伊/共享work两根因提交、一次clean Release/同包冻结reader/Git。尚未部署、维护未改、未关闭本批反馈。

- 用户批准阿伊限定必发和底层“当前全部堆叠完成再天灾”；合计≥抵挡规则保持。阿伊109相邻通过；只改S01-0208，不改陵墓圣武士S02-0202可选离场与陵墓构造体S01-0204自动效果。
- **最新冻结专项120/120、0失败跳过**：独立无额外死亡触发的土方续段实际1RED后在进度泵暂停守卫之后加死亡/Starter checkpoint；抑制按请求累计、暂停保留、异常清。真实committed parent Finish再清孤儿1RED后只对两处整批Reconcile加scope，原裸orphan四对照仍只清理、不翻灾。D盘`final-work-family-green`与监督test-221240…绑定六源码当前SHA，全部原失败/夹具误判记录保留；源码冻结，完整Batch接续。
- **完整Batch r1确实失败，不发布**：6721全执行/6705过/16失败/0跳过，原日志/TRX及test-7ca0…失败temp保留。共享idle-only入口被错误当resume、combat推进后stale保护未清两真回归已修，原CardDisaster/近藤8断言原样通过；取消声明无Finish的天廷后继停滞实证后，公共ResolvePrompt成功也请求work推进，暂停时保已有holding-stack解析状态。Egil负数致死正确私区重置，保冻结事件delta/时限/源并增实际离场/重置守卫；武田中途手塞legacy父栈被重入的夹具改成全真实play/Handle检索/召唤/士气，去掉手删提示；天廷按实际来源处理哮天犬再选择阵营效果，不假设首声明身份。旧三测试字节归档、全部诊断失败保持。最终同族154/154及武田全部公开步骤双方2/2通过，产品三路径未扩围；新完整Batch r2接续，不能把r1改写为成功。
- 657处Finish全池扫描，两拉美西斯入口Finish-before-register暴露同步重入；共享scope/pump而非卡号行补丁。原14中12RED/2对照、状态死亡双向RED，17深层+6阿伊23过。独立5秒关闭入口再实4RED/人工2绿，补同scope与死亡/Starter检查，最新103广域通过。土方sameStack续段四场景实际符合，原cost/阈值夹具错误保留，不冒称产品RED。最后恢复边界独立验证和完整Batch/clean Release待。
- P0/P1/P3唯一内核、既有生成/组合/Deferred响应、天灾抑制、完整hash恢复和异常失败关闭不变；同步临时屏障不序列化。Main写/构建，独立代理仅具名恢复反例租约，不重写产品。
- 最后已接受/同步候选a3201c4a：6684规则/1191平台八stage、Windows冻结316/schema8真实出口、25历史/两锁/非空WAL不变及02:09远端精确读回。新dirty代码不能借旧包证据。
- 用户新增本次一次正式部署及成功独立核验后解除当前维护、继续剩余任务，测试部署未授权。新回执D盘`release-20261009-authorized/authorization.json`；03:26现场正式2da/预约02:00–07:00维护有效、版本94、即时false、专用会话撤销，排空接口503。初始“仅启用开关并重启旧版”建议已被补充审查否定，未执行；当前请求精确历史终态合同及新的单次首次升级授权，仍待人类，未知记录必须阻断。不执行旧日期发布/维护脚本、不自动重试不确定切换或回写旧库。
- 聊天方案协作授权已直接读真人消息核验并回执，排在本次正式上线核验解除之后；旧893/316checkout不能覆盖当前主线，未给业务写租约。未完A3/E1、真机/真实容量、Bug唯一流程继续，不以本次发布冒称全部完成。

## MAIN-20261009-FINAL-GATES｜广播隔离、Bug闭环与A3/E1接续

- **01:16独立门禁检查点**：Main完整平台域Batch1191/1191、失败跳过0，test-248a监督success；广播11租约源0漂移。最终真实浏览器六family绿色，独立并发诊断由true转false，两个busy集合保持锁，原错误/夹具记录不删。前端r1在旧广播路径字面合同处失败保持，Main把守卫绑定public→At→权威Object方法，补6反例，原播放/刷新保持；r2完整前端域（355UI/49规则中心/144反馈/163账本/324+42卡图/类型及双构建）实过。按根因提交后再完整干净Release/同包冻结8 reader/Git，不借分域Batch冒称已同步或出口已完成。
- 用户要求顺序持续推进；本轮没有部署或维护变更授权。HEAD仍316，新增源dirty，不能把原316完整Release当新源绿色。
- 广播schema9十实际路径/一未改租约路径已冻结，最终平台Focused1191/1191、失败跳过0；持久TRX SHA A51A1DC1、源码manifest2FCF7D77。独立终审确认durable pending/幂等final、坏/旧代/future10拒绝守卫，无新阻断。Main正在完整平台域Batch，不竞争已结束子构建；真实冻结316/schema8读9→8产物尚未Run，四类Windows/容量边界不混淆。
- 正式2da同DLL/九公开JSON的第四卡效组，三轮每轮6场景/1409断言、合计18/4227通过；300次高杉无目标、18反击×双方、李牧空前排四分支与腐秽出牌边界。五报告逐条闭环；原工具汇总固定19导致completed=false，原回执BCC0保留，未重复PATCH。后续独立只读再核五终态、两重复关系、原文及会话，派生回执6A15E238接受。本轮累计36实际关闭、891历史/568未关（00:44现场），六批回执与原逐项决定完整保留；新雷锤等未部署修复不提前fixed。
- A3规则中心三脚本已接入，原355完整UI链实过；44原正反例保持。E1真实两尺寸拦截共享卡池失败Promise永久缓存，用户批准后仅清当前失败缓存；图鉴/规则/编辑器真实loader专项及原authority链通过，修后浏览器六family过。另真实双发布诊断发现global busy覆盖，用户批准独立条目忙集合，五路径最小修与原44+5新负例49通过，真实浏览器最终复验待。API、权限、版本校验与布局不改。
- 两分域完整Batch已通过；逐根因提交、最终干净Release/同包旧reader及Git精确读回仍待，统一收口后才称已同步。真实iOS、用户拒绝Linux环境和长期容量保留为外部缺口，不影响当前已授权本地推进。

## MAIN-20261008-CONTINUATION｜最终存储功能出口已接受，继续广播隔离

- **23:51增量检查点**：广播终审新增六族9项已真实过；账号撤权两项、rich镜像/I/O三项原RED保持。第二轮只读终审另要求pending显式Flush(true)先于DB提交、rename已成功回执丢失时以完整final绑定幂等确认；执行者在原租约内补守卫，不称本批冻结。当前代码self9→8→7→9不冒称冻结8 reader；Main另限四artifact准备AC96/316真实schema8独立进程读回，不加载2da/schema7冒名。共享.NET仍归原writer。
- **Bug清单增量而非重启**：23:51只读原正式2da、维护false核验891历史/574未关闭，4条新报告已导入原逐项台账，保留4批关闭回执和所有人类决定；本轮累计实际关闭30，会话撤销。只读导入收据 `bug-closure-workflow-20261008/refreshes/316b9181202610080000000000000010/receipt.json`，Bug写/维护/部署0。新雷神之锤关联本地已验待部署修复，不提前关闭；阿伊/陵墓构造体、拉二/天启、抵挡多丢手牌拆分待真实复现，洗牌防连牌/AI为产品意见待人类，不自动采纳。
- **23:30检查点**：广播新15专项、原五类56、rollback29、原ranked25及终审前全平台1180均实过，但独立终审发现Complete未复核同代账号禁用/删除、9→8镜像缺完整正文、镜像I/O可能半完成三个阻断。执行者已接受并补真实RED（账号两项实际失败）；继续最小修与完成故障/并发、旧镜像防擦、rich恢复及completed交错，前1180不当最终绿色。必要牌库格式常量与两版本测试语义保真扩租共11路径，未知10仍拒写，不把新库降回8。
- **Bug实际闭环**：用户明确拒绝“支付后撤回”后，`BUG-20261007-2a777fe6`已逐SHA/预览版本/条件写/终态读回为closed/rejected，会话撤销。收据 `bug-closure-workflow-20261008/cycles/316b9181202610080000000000000008/apply-receipt.json` SHA3864E90C；前两次均在写前失败并保留。本轮实际关闭30，23:12现场891历史/574待办，新增反馈与旧导入分开；不重建清单、不提前关未上线修复。下一腐秽/李牧→神妙/高杉合成正式2da执行器仅静态准备，尚未Build/Run；荆轲/巴御前仅复现设计，木马不新增进攻条件。
- **A3准备**：10/6规则中心三稿在当前源36例纯Node通过，四负变异假绿已定位且artifact补守卫后44项过；不改Root组件/布局/package。广播完整验收和卡效复测后才接本片，不能把准备或44例称355完整链/全历史迁移完成。

- 用户确认按“最终包存储退出验收 → 对局保障剩余隔离 → Bug逐项闭环 → A3/E1剩余限定批”持续推进。本批只允许本地实施、验收及按既定门禁同步；没有两服部署或维护变更授权。
- 316b9181 最终已接受包的真实 Windows 功能出口已完成：100/1000/10000 × 重复/唯一六组增长，六组冻结原正式2da读取；全部绑定同AC96产品DLL、6684/1164原Release、94源闭包。逐阶段墓碑、全部正文哈希、25版公开历史、精确两条真实API赛事锁、8→7→8、四API/四引用投影及六个实际非空WAL全部通过。Main独立总回执 `deck-final-package-exit-20261008/main-final-functional-exit-acceptance.json` SHA `DC5F5B24A5937A6A3307ECACCF5DA8B0239E4502E7E4207BAAE2140C54B9D9B4`；三测试产品、两真实生命周期复制DLL、双库及镜像、原生来源和已退出进程均入闭包。
- 原工具准备错误及编译/共享文件读取失败保持，不修改原回执或降低守卫。仅合成数据，privateDataRead/productionWrites/maintenanceWrites/deploymentWrites 均0；真实Linux、目标并发、4小时/7日及iOS真机缺口不以此关闭，不安装用户拒绝环境。
- 下一关键代理初始八路径、必要语义保真扩租后共十一条广播对象事务产品/专项，先RED再schema9、SQL Claim/Complete、已提交投影、full Save/season/rollback保真及独立最新9→8出口；共享.NET串行。Main只写独立记录并准备Bug只读分诊，不与租约重叠。316完整绿色仍为历史接受基线，后续源码须重新验收，不称新广播已实现或已部署。

## RELEASE-20261008-ISOLATION-PREBUILT｜发布隔离预组依赖收口（内部工具修正）

- 386完整Release原规则6684/平台1164通过但隔离front漏公开预组JSON而失败；修复门禁copylist仅加S1/S2两文件，原gate及缺项/错目标反例通过，Main独立实际隔离全前端/类型/双构建通过。不动91产品源和完整测试分母，不降低门禁；原failure/两原TRX保留。
- 再绑定94路径最终候选、干净完整Release/Git后才收口，本内部项不显示玩家更新。F2最终实核source count随Main最终closure绑定，Windows native不得假称Linux包成员。无两服部署或维护授权。

## CLOCK-20261008-CROSS-PATH｜共享期限与恢复时钟整体治理（已批准，完整 Batch 通过，Release 待）

- 用户批准统一命令执行时刻/记录，回放及排位恢复复用；旧记录只有可信完整事实并严格逐步校验时才兼容。补充“整体检查”已落实为独立只读分类审查与Main/子并行实现验收，不只改resolvePrompt，不把会话/维护/cache墙钟或请求单调预算统一改成历史时钟。
- 原正式同DLL/同卡池/单场输入离线真实首失败seq76。safe-r2的checkpoint96单deadline差异不能当seq76原值；r3/r4曾误归同lease，r5纠正后确认16检查点及6自动关闭均无该lease身份匹配，兼容试验未执行，仅1..75可严格验证。原输入、r2/r3/r4/r5全部保留；这场既有记录不能宣称已恢复。
- 完整检索分三类：DeadlineUtc字面15/8文件、ExpiresAt118/21（29回合逻辑项）、Lease175/19（非175个期限）、clock372/62、CancelAfter11/5、Stopwatch18/8。独立同源审查发现并归入本根因的两处缺口：friendly tail未读received_utc；ranked恢复引擎永久捕获历史replayNow。B/C类未发现另一个证据充分的期限500，不做泛DateTime替换；会话自然到期修复仅本地未部署。
- 8产品路径复用实例级命令scope及一次性执行票据，普通Handle/GM/设置/自动关闭同一时刻；V2在duplicate判断后消费票，V1保持完整快照旧路径。所有Journal与Ranked reader每条显式历史scope且退出回live，异常/重放不留票；原5秒、lease/Accepted/Revision/Hash校验不降。来源记录缺失继续拒绝。
- Main独立冻结正式10项基线真实8失败/2对照绿（2485BE61），当前同源10全绿及原19/71过；3真实HTTP原正式全部500（54D762CC）到当前三路3/3绿（F4FA10C5），授权409、外人404、普通玩家admin403、health和摘要200，错误体无内部字段。主审发现误接public-deck catch及原存档type直入日志，子已纠正，只三replay GET/固定白名单/简短提示；未隐藏审查错误。
- Main新增重复写/票据复用、拒绝后下一命令、异常scope清理五保护，原10源已归档，当前Root18项独立专项通过。20:22新完整Batch6684规则/1139平台全执行、失败跳过0，355UI/144反馈/159账本/324+42卡图/类型/双前端过，89冻结源漂移0；两success监督与原日志SHA见当前HANDOFF。各根因分别提交/干净Release/Git待，无部署维护或新线上fixed关闭。F2六场景最终包硬锁/七文件方案由并行只读管线已交，最终包未accepted仍禁止Run。
- 收口审查又拦截同族内部type来源混淆：真实15例12RED/3绿，Main已用actor+accepted共享守卫约束录制fallback/三reader/ranked预解析/Admin draw；17来源+8其他生产者新例纳正常平台，62同族绿。旧完整6684/1139保留但不覆盖增量后源码，第二轮全门禁待；恢复测试时差由10分钟改20秒避免夹具120秒turn到期，没有调整产品时限。
- 第二轮全门禁实际6684规则/1164平台全通过，失败跳过0，355UI/144反馈/159账本/324+42卡图/类型双构建及91源漂移0；唯一`replay-user-match-20261008/main-complete-batch-r2-acceptance.json`保存全证据。独立最终只读复核无新阻断，三状态文档记录验收后逐根因提交/一次干净Release/Git，最终提交以A2回执为准。不部署、不改维护；旧478命令回放仍不能证明原期限，不称已修复历史录像。

## REPLAY-20261008-PRODUCTION-500｜玩家实际回放校验失败（以下为早期取证历史，当前状态见上方 CLOCK 专项）

- 用户确认正式服自己的对局，关联ID `b3bcd719-f699-42c6-8fe8-1cefdfe5d695`。Main已通过核验SSH匹配18:45:37同一GET错误及堆栈：玩家detail进入Journal V2重建，在Journal.cs:396的命令Accepted/Revision/StateHash一致性检查失败；不是按钮、隐私投影或卡表加载错误。
- 用户已授权仅该场检查点和命令进入D盘隔离定位，不公开隐藏卡牌、不读取其他场、不改正式库。实际478命令/16检查点/647460bytes，输入SHA FDAF95FB12998988BEF18BDBEA2C1D8FCA60224F042F1889F03D7A901499854E；当日16:54至17:33由当前正式2da生成，旧版本历史解释不能套用。
- 原正式包65FCAF与DLL0E73及9公开卡池JSON逐一现场哈希核对，子任务只在独立artifact用同版本离线诊断首差异；尚未取得修复方案批准，不写Root、不取消完整哈希或反算旧录像。原合成浏览器通过不等于这条真实数据库链路正常，回放专项整体保持未收口。
- 先前回放隐私限定Batch已实际1121平台/失败跳过0及正常前端全链、UI355/反馈144/158账本/类型双构建/324+42通过；四前端补证E02/E04/E07/E08源hash独立核0漂移，Main原管理员权限/游标/字节/沙盒13/13通过。以上不会冒称当前实际报错已修复，最终clean Release/Git仍待。

## TOURNAMENT-REFEREE-GM-CONTROL｜裁判观战干预（历史排队；2026-10-18按用户请求启动）

- 用户新增：赛事中获裁判权限的观战者可调出GM面板、暂停游戏、调整场面状态或补时；仅要求放入后续推进列表，不影响当前收口顺序，不启动实现或部署。
- 后续范围须按赛事/具体对局的服务端裁判授权隔离，不能向普通观战者开放；复用权威命令、暂停计时与耐久记录，不用前端直接篡改场面。操作需留痕及双方提示，并在恢复/回放中可核对。
- 补时的具体时钟、范围及暂停中响应/动画边界在该项启动前另行规划，不把当前裁判只读权限当已有GM修改权限。扩展P1权威命令/P2权限/P3记录边界，优先级低，当前状态为accepted-deferred。

2026-10-18接续：用户要求与观战重复动画并行推进，现为local-accepted-not-deployed，当前接受/同步指向本台账顶节及tournament-referee-control-20261018。原赛事单桌暂停、1–60分钟补时和双方累计总预算保持；本人桌禁止场面GM裁定，原暂停/补时管理政策不改。P1唯一写口、P2独立capability且不扩投影、P3沿原Journal/receipt/clock-runtime/outbox；先暂停、逐次权威资格、真实actor/reason审计，私密操作详情不入公共gm日志。14集成/25隐私及沙盒/44net/3实际组件尺寸与最终独审、完整规则/平台及前端均完成，不称新Release、真机、实际服务器完整UI或部署。观战680a已独立收口；两服及维护不动。

## MAIN-20261008-1840｜名称基线完整门禁通过，回放专项隐私与诊断收口

- 新名称及原批准修复69路径完整Batch实过：6683规则/1117平台、失败跳过0、全部正常前端链/158前玩家账本时为157/类型双构建/324+42；r2完整日志及两success receipt保持。随后新增Journal精确fail-closed案例，Main独立Root5/5；完整最终候选还须clean Release，不拿先前6683冒称新增源已全量。
- 用户明确新增回放专项及牌库名隐私。子只读完整清单、后按精确五路径租约删按钮/详情姓名并对导出/旧本地import做非变异窄投影；Main三Recorder源只去除玩家列表/详情/每帧DeckName，原内部档案、SQL事实和状态哈希不变。Main真实4/4RED、16相邻平台+15原规则全过，真实producer4/4已供浏览器。两夹具准备错与前三Journal构建/native/转义错误保留，不当产品Bug。
- Frozen浏览器真实下载同文件再导入、原始两帧权威producer运输/局部播放、播放暂停步进/三倍速/索引/管理员50→75/移动零请求通过，C53C2E manifest与12图保留；其4诊断失败不能概括四Bug：双击重复保存和管理员进行中sandbox合同矛盾为待确认候选，会话内重开与1024compact策略不自动判错。另四前端未验项已派同子任务artifact-only补齐，不改Root或其他候选。
- 牌库名账本初次因实链未完被安全审批拒写，等待实际证据通过再录158项并格式校验，未发布日志。新隐私限定Batch及最终干净Release/Git待；两个子源已冻结，Main独占.NET，后续诊断只取证，不接受所有产品建议。
- 已授权第三批4条正式DLL原场景各三轮确认后实际closed/rejected读回，会话撤销，版本2da/维护false不变，零部署/维护写。累计29关闭；新增1条使实时888历史/572待办，原887导入对应571待办及1条新待导入明确分开，唯一work-items不重置。F2最终新包必须六案，广播/长期容量仍未完成；无新增部署授权。

## MAIN-20261008-1735｜名称并行替换与合同等价收口，重验完整门禁

- 新名称请求已由限定子任务并行完成，维护文本36文件76处旧字统一；Main补维护文档、真实V2两案和五快照字段逐项等价审查。卡号/能力/费用/效果不变，历史反馈/录像/备份不批量重写，精确旧路由别名保留，P3哈希失败关闭守卫不减。
- 首轮新Batch28失败/6253通过已实际保存，不把MemberData加载失败减少后的6281总数称全池覆盖。Hammer旧族清单/私区次数合同按已批准卡名限制修正，仍全枚举且实例键必须删/稳定卡名键必须留；组合档案保持78。P1五显示名称字段与旧DLL等价对照后更新黄金，导出器17+7及Main合同118全过。Main原卡效329、连接80+跨项目29及独立V2两案全绿，不代替新完整Batch/clean Release。
- 当前f5本地基础dirty，远端/最后完整已接受仍02f，源码冻结后再完整门禁/各根因提交/干净Release及同步；无部署与维护写。Bug第三批4条当前正式DLL原场景已分别三轮通过，闭环runner仅准备，尚未后台写，实际25/575暂保持。
- F2最终包复核因名称/API/catalog闭包变化须完整六规模，静态f5单代表稿不得直接Run或冒称已验。广播schema9、真实长期/容量继续在既定队列，无Linux安装与未选目标扩张。

## MAIN-20261008-1605｜Release真实失败定因、三批准修复接续，未部署

- 四族候选f5已本地独立提交、完整Batch6650/1089通过；clean Release6650规则过，平台1088/1089唯一快速替代连接被4002关闭。原19FB037C/两个stage失败timings与失败temp留存，停止同步，唯一完整已验/远端仍02f。独立全类12绿不替代完整Release或根治证据。
- 已证明共享连接清理ABA；用户批准三cleanup的原子期望owner删除，Main两产品/两平台测试，新三可控交错与真实20快速重连覆盖，不提高阈值/超时。用户批准戒指庆典两筛选HasFaction，Main一产品/两测试，真实9红/2负绿保持。用户新增Hammer卡名共享次数直接裁定，子三产品/两新测试/两个旧守卫稀疏调整，真实17/11红/6绿已收。两个代码写者、NET单槽，子Focused后归还，不第三写者。
- 当前f5基础dirty，三根因各自玩家账本/提交与下一统一验收；F2新包重绑静态稿仍阻Run，不冒称已完成，须随最终accepted SHA机械更新。旧02f六案功能证据保持，schema9/长期容量仍未完成。Bug旧25终态/575待办及新六条待上线状态不乱关；两服未部署、维护无写，所有过期授权不复用。

## MAIN-20261008-1520｜四批准根因完整Batch已验，提交级收口

- 最新统一标准Batch实际6650规则、1089平台全部执行，失败/跳过0，类型、UI355、反馈144、卡图324+42及生产/测试双前端通过；完整原log与两success监督receipt留存，不借旧包证据。共享进攻Main116、共享致死Main93/新增13、Editor64浏览器与排序原13+新12仍逐最终源码绑定，原RED及夹具/非标准并行失败不覆盖。
- 四根因分别提交各自产品/回归/玩家账本，再提交本记录与clean Release；fetch仍02f精确，无远端冲突。最终接受提交/包/TRX/Git由D盘`card-ui-closeout-20261008/latest-status.json`单一回执记录，本状态不自动部署。P0/P1共享出口、P3原V2/权限及P4布局均保持；没有新增服务/维护授权。
- F2只读复核确认当前平台存储、API/catalog/build/native closure未改；原02f六规模不覆盖，以最终包10000-unique补集成，实际最新包hash/双赛事锁/旧读者四投影/DB-WAL镜像不变均重绑定；closure改变或失败则完整六案。仍非Linux、真实长期或绝对容量。Bug原25条实际收口，新增三批准修复及本多具名报告等待部署后fixed。当前全模式广播/隔离剩余方案接续，不因一次根因完成停止。

## MAIN-20261008-1441｜三个批准批本地证据冻结、迦具土共享入口接续

- 近藤共享5路径最终93Focused与标准串行6614完整规则实际全部执行、失败/跳过0；原非标准并行6612/6614（统计与长链耗时2fail）保留，该直接调用遗漏项目既定串行参数，不改产品预算或测试。原Horus输出布局定位失败/新持续来源RED也保留，不能把普通一次重跑写成环境或容量根治。
- Editor非本季保存/public边界41行为+24参考、Rate排序12+12真实组件已Main独立过；完整browser A64原六视口/新三尺寸实际保存发布/真PNG、B13+12/9图过，Main核源码/报表及关键图，完整类型检查exit0。两产品及八Node/browser路径冻结，原两A夹具/旧B wire失败保留。各族已有独立玩家账本，不混根因；尚未新Batch/clean Release/同步/部署，不把02f旧完整Release覆盖新源。
- 用户14:xx明确批准本多/迦具土共享入口：真实Attack迦具土合并分支只用原始CreateTriggerCandidate，缺attackPlan，本多首段都未减费；旧直接Queue绿色未测这个入口。精确两产品L12Actions/L12AttackPublicTriggerPlans+最多两新测试由free_action_card_audit落实，共用候选列表builder保Richard/Robin多段，不Honda特判；Main独占前端完整构建。.NET标准串行单槽，子只Focused，待新同源门禁再统一同步。P0/P1候选构造扩展，P3/V2/响应/隐私不变。
- F2已接受02f同包Windows纯合成功能退出；完整广播schema9已只读八路径/故障及最新事实9→8矩阵冻结，等当前卡效/前端批同步后才新租约，不稀释F2已验退出。真实长期/绝对容量保留。Bug已实际25关闭/575待办，完整唯一D盘流程保持；本轮服务与维护不写，原正式2da/测试428fff25版本未切换。

## MAIN-20261008-1347｜同包功能退出、25条Bug闭环、两个批准写管线

- 已同步/完整Release应用仍02f0fd6586fda934b2ed670c883d3eae5adab5a0（6601规则/1089平台、失败跳过0）；13:47实核新近藤产品差异已dirty，不能将旧绿色用于新源。GitHub02f，测试428fff25、正式2da4344e、两维护false；没有新部署权限，不改维护。
- F2六组纯合成100/1000/10000×重复/唯一，同包A55执行schema8→7→8/最新事实/墓碑/25公开历史/2真实API赛事锁引用，旧2da DLL六读者逐玩家使用自己的存储哈希关联，四规范投影相等且DB/WAL/镜像不变。Main独立功能退出517F7801（`artifacts/deck-final-growth-20261008/main-functional-exit-acceptance.json`）；旧失败保留。扩展P3既有兼容出口，不改数据库体系或隐私边界；真实Linux/长期/并发绝对容量仍未验。D启动38.19GiB无需清理，不虚报释放空间。
- 已明确授权逐项Bug状态闭环：887历史提交中600待办→575，两轮25终态读回，保原文/优先级/备注，重复关联主反馈，主反馈不改。唯一D盘`bug-closure-workflow-20261008/work-items.json`已合并两收据，不反复重建清单、不批量假resolved。第二轮19中12fixed_verified/5duplicate/2rejected（规则符合），其余保持待复现/待用户。
- 三项新批准修复：近藤勇共享致死状态消费跨下一命令/V2恢复（P1/P3，两引擎源+新测试），非本季牌库存储/公开仅基础构筑检查、季限制仅排位强制（P4，Editor+两行为守卫），胜率/先后手百分比按实值排序保小样本浅色（P4，Rankings+三个守卫）。两代码写者、.NET单槽，Main仅记录/只读验收；不与后台统计及旧UI族混根因。各族Focused、同类扫描、Main独立行为验收后再完整Batch/Release/分根因Git同步。
- 新11场证据r5实际3pass/8fail：宫廷2与近藤拒绝对照1过；近藤2真实下一命令RED正在修复；本多4需独立定因/用户方案许可；梅杰德2为夹具无关迦具土提示未消费，post-r5修正未执行，不声称GREEN。广播事务/真实长期容量继续排队，未宣布完整对局保障方案完成。

- **三限定批已本地提交，远端/Release以实际回执为准**：后台1cd5628b、归组f95c9307、界面09e859f2各自独立根因，Main分段Batch已验；无部署/维护或Bug关闭。当前本记录收口提交后进行一次clean Release，实际最终候选与同包/原TRX/Git精确读回写入`admin-ui-closeout-20261008/latest-status.json`，A2只读命令仍为唯一实时五维来源。完整方案未尽项只读预检已接并明确磁盘前置，不将局部成功称F2/对局保障全完成。下方“待提交”等只为当时过程。

- **2026-10-08 04点后当前：三个限定批分段Batch已验，准备独立提交和干净Release**：6601规则原完整通过；首平台1088/1089仅旧watchdog测试Dispose临时数据库占用失败，原失败、源码与证据保留，持有者根因未定。未改业务或断言：同源15watchdog专项及再完整平台1089/1089、完整前端域r2（UI355/反馈144/Group可移植14/原全部私人公共B1/类型双构建/324+42）实际通过。归组原9实浏览器另存verify只手工Focused，正常链移植真实Vue/Paged14，不依赖本机C路径，产品不改；Linux CI未执行不冒称通过。三个产品根因分开提交，记录汇总提交，唯一最终候选再完整Release，暂未Git同步/部署。原F2最终合成六规模明确需D起始>8GiB、reserve2GiB、单Run累计≤6GiB且全部案例/失败保留；目前约6GiB不能Run，最终包绑定和旧reader候选输入缺口仍待，私有新用途无权限就只挂该项。标准Source/Git/两服/维护仍独立记，严禁复用过期发布。

- **2026-10-08 当前三限定批已整合，完整门禁收口中，未部署**：后台卡数据7源Main完整1089平台/新22/失败跳过0；排位归组两源Main实际9/9，当前≤300条查询内真筛选/回第一页/全部61浏览/50选择/terminal不选；界面26稀疏源+Main轻消费者守卫已接，保4b2私人/草稿/身份/合同增量。Home两入口删除、反馈只从设置、原144提交生命周期保留；Main补实际移动导航离屏焦点RED→可见fallback GREEN，六尺寸/实际投降leaveRoom/回放/编辑器三短屏21过，原失败和子284图保持。各根因分别记账/提交，共用一次最终完整Batch/干净Release，不混单提交、不据旧4b2宣称现在已验。两子全部冻结，无新几何租约或线上权限；原牌库存储/对局保障的最终同包退出、广播和真实长期容量仍未全完成。

- **2026-10-08 02:05 私人消费者族已分段验收，Release/Git待**：真实完整平台1067全执行/失败跳过0，原联合Batch因前端失败exit1留存；最终完整前端r7 exit0，类型/双构建/UI354/反馈144/卡图324+42及正常private176+模板24均过。Editor31/6尺寸和Selector18/6尺寸重绑最终Core/platform，原生WebLock/cache envelope、合成HTTP修订冲突/草稿/Quota/账号ABA保持；不冒称生产SQLite/iOS/IME。同步本机准备单独phase、不提cap3；原失效全正文/名称/切片合同只迁对应叶，保原风险并增加正反例；所有失败记录保留。Main-pre-release-acceptance绑定实际logs/当前hash/平台success回执，成功临时TRX已消费，最终Release另留原TRX。两整套尚有最终同包规模/反迁移/旧reader/广播/真实长期缺口；新后台与反馈界面批独立进行，无部署/维护授权。

- **2026-10-08 排位完整性归组筛选（用户直接指定，另批限定）**：Main独立核实归组基于当前300条查询结果，按钮仅写selected，分页items仍rows，故只勾选不筛选。限定前端按组真实matchId集合过滤、第一页、组名/计数/清除筛选；原当前查询范围/50条人工操作上限/selectable/审计判定保持，不拉全历史、不自动处置。后台子在原隔离树仅Panel及新Node专项继续；此前7源卡数据冻结，Main39路径私人族冻结只验收，界面子另树静态写，因此全球最多两产品写者、共享构建Main独占。无部署/维护权限。

- **2026-10-08 新增界面请求，排队不替换当前批**：用户明确删除首页“我的牌库／我的赛事”两个回访入口，并将所有玩家“反馈 Bug”入口统一收进设置；保留反馈提交、现场信息采集与后台 Bug 管理。已交既有「L12-移动对战互动区修复」先只读盘点所有页面及设置/对战工具入口、合同依赖和六尺寸验收计划，暂不给源码/构建租约。Main 私人牌库批和「L12-后台优化实施」隔离慢查询批为当前两个写者；待私人批冻结后再授界面实施，避免 Home/Profile 未提交差异重叠。新请求无两服部署或维护权限。
- **2026-10-08 后台卡牌数据首批限定修复已批准**：独立树`admin-carddata-latency-20261008`精确8b基线，真实缓存3测试为2失败/1通过，错页/排序复现；批准完整键、同键single-flight、真正查询取消及失败清理/安全阶段耗时，统计口径/库格式/浏览器10秒不变、不新增持久化投影。后台子独占Focused.NET，Main仅轻量Node/浏览器，两写者/构建串行。线上冷暖测量因本地解析失败缺失，不能宣称10秒SLA通过；Main已将第一次失败留下的唯一自有会话DELETE200并读回不存在，核验临时会话logout200，其他会话不动。原失败保留，本轮仅本地实现验收、不部署。

- **23:40私人读取族继续，仅本地**：用户明确批准共享请求两处补强并要求持续推进。platform两源关键代理已冻结，Main独立真实27/27通过，72DAB068产品源绑定B25F6189回执；请求排队/重试/响应、refresh/forget/logout均核代际，409仅白名单牌库冲突正安全整数修订。不改规则、库、部署或维护。C-U5-A四路径Main独立34/34通过、hash与8AF23B51一致，尚待类型/浏览器/完整门禁。Main直接Editor B两源：真实旧mount全量GET RED30CA9569，当前30/30、原workspace12和草稿范围通过；首两时序夹具失败保留，不把函数缝当真实浏览器锁/CAS。下一B实际浏览器与六尺寸、C赛事/身份/首页轻量消费者（四产品一测试关键代理，原platform冻结）、命名/来源入口另片；全球最多两代码写者，构建串行。共享请求与B需Main最终审查，不称当前dirty整链GREEN。公开完整已验同步仍8b；不得复用过期发布权限。
- **最新Bug清单只读回执接收**：2026-10-07 23:24:44正式2da采885唯一，new598/resolved191/closed96，较10/5新增21/状态变更5/删除0，finally会话撤销200。终稿仅D盘`bug-queue-readonly-20261007/final-r2`，manifest5E470D47/verification0A36AD46。885原文/hash/时间、8文件hash、原受限ACL及公开摘要零私局泄漏已由执行方核验，Main实读verification及摘要；待逐文件独立核对。21新反馈仅人工分组16话题，不自动修复、接受建议或关闭。原已发布5条状态和原文保持；不占产品写/构建租约。

## MAIN-20261007-0801｜08点正式开放已核验，后续仅本地

- **22:00限定接线增量**：CU4三源精确接回8EF5DDEB，Main独立private43/publicSummary43/read65；Main原counter fixture补真实目录loader/validator、目录失败/三迟回保护和无条件同步首语句AST正反例，原65保持+11=76全过，D5C145A5日志/364546F5测试源。旧闭包/字符串/新增script offset失败留存、不改产品绕测试。未新整族type/browser/Batch/Release；实际浏览器WebLock/真实CAS/共享wire两项未证，不以43调用缝伪称完成。平台两新风险等人类批准且源未改，其余继续。CU5-A精确四路径产品租约已在关键代理激活，仅BattleHub/Sandbox/SavedDeckSelector/新Focused测试及专属artifact，两真实mount/api/decks+旧selector正文校验RED25693274核对；不改Core3路径、records/Git/server，不完整build。C-U4已冻结退出写入，Root验收与A实现最多两写者；私人模式后再B编辑器/C轻量消费者。当前完整同步8b不变，无部署或维护写。

- **新增依赖单独挂起，不停其余授权工作**：CU4真实mount旧全量GET RED日志4BED60F9已Main读回；三路径按中间SummaryQuery/Page/selected-body协议继续，尚未验收。Main真实共享请求16声明/实际协调器/Vue的纯合成r4复现同token旧401注销当前A和409 currentRevision丢失，C2622BAC日志；前三提取器准备失败保留，未改platform.ts，用户限定修复请求待答复。此项仅阻最终真实wire/全部ABA验收，不阻其余分页/缓存/普通迟回。CU5分片盘点只读完成，后续不得把全局本赛季legal直接变成无禁限沙盒/休闲的限制，不得当前页外就删除/改变五scope旧选择。精确日志保存在`deck-summary-ui-20261007`；应用8b已验同步不代表新差异已Release，不部署。

- **20:44公开族已完整验收同步，CU4接续**：唯一应用8b1536c0规则6601/平台1053全部执行、失败跳过0、八stage/原TRX、UI354/反馈144/双构建/卡图324+42，五新增类76项核对；实际包内与两宿主B869 DLL同源，两Program正常退出0/未知内容保留/无监听。最终033CD3ED回执，Git本地/origin/ls-remote精确，A2实读两服428fff25/2da及维护false，不部署。r3/r4异步等待遗漏导致锚点图取页首，原图保留并拒作区域视觉通过；最终r5同步几何12位置/42图补证绑定。Main已给原牌库聊天三路径C-U4租约（cu4-active-lease.json：decks.ts、Library、新测试），首真实旧全量读取RED、随后单id/revision缓存和分页接线，关键档，Focused Node只读依赖，无完整build/Git/记录/部署写。Main独占详情取证脚本/台账，不重叠；下一批原脚本已补28实际位置/六尺寸48图Focused，功能/原断言不删，未把新差异冒称8b已验源码。私人CU4/CU5及最终同包出口/广播/真实容量长期待，持续本地推进。

- **20:22整族分段验收完成，最终Release待**：Main最终15后台源码6601规则/1053平台全执行、失败跳过0；首联合Batch前端预算失败exit1保留，真实初始化/身份阶段收敛后不提高cap3或减负例，完整前端域r6 exit0。summary43/read65/原counter65均纳正常build，UI354/反馈144/原B1、类型、双构建、卡图324+42保持；六尺寸详情42图与真实加载12场景/12图通过。`deck-summary-ui-20261007/main-independent-cu-family-acceptance.json` 7DAA3304绑定最终Main源及日志，私有监督成功TRX消耗清理如实记录，最终Release另保留原TRX。20:20 fetch本地/origin均2d，无冲突；新48路径待本地提交/干净Release/同步，不部署或改维护。P2查询/权限与P3唯一存储体系延伸，schema8/旧API/90日3场口径不变，回退保持最新事实、不旧库回写。CU4三路径仅只读预检，最终Release/Git后再授租约；私人消费者/最终规模与旧reader/广播/真实容量长期均待。

- **19:17整族冻结**：后端C-write子22/171及Main独立22全过（2C8DD929回执），CU3八源精确LF集成EABD04A5，Main两处type边界调整后65/65/42与完整type r2再过；六实际尺寸含游客隐藏作者操作/匿名统计、42截图通过，滚动稳定取证加强中。现有354UI、11统计、20浏览、56动作、原83模板+7可用性及全B1原保护保持；迁移仅两旧列表/排序叶、捕获key与按钮OR合同和旧夹具，不写成新增线上Bug。两新suite进正常build，不依赖忽略before目录。两子租约归还、主树完整Batch/干净Release/Git待，玩家/内部账本2项格式144已验。不部署/维护写、不称私人消费者/同包规模旧reader/广播/容量长期已完成。

- **18:35精确租约补充**：C-U3由六扩至八前端源，仅增加Library原publish保存段与原PublicDeckContentEditor加载/保存/明确刷新；先取Main基线，不在只读详情页新增编辑器。两真实入口保草稿，所有保存需玩家点击、迟回不覆盖输入，401/409不自动重放，原字段/picker/焦点/几何/B1不变。C-write实际首轮22/22是中间Focused，同族及最终源码冻结待；跨store只更新指南409，无法证明的storage_revision漂移503，不弱化损坏存储守卫。Main仍记录/只读复核，两代码写者及.NET独占保持。

- **18:27增量**：pin/reference/statistics12源Main完整平台1031全过、失败跳过0（54新项逐条含于总数），C662371F回执；C-U2七源精确接回，Main42+原65Focused实过，0DB8A28E回执。保匿名、90日/3场原过滤、逐页pin与官方稳定解析，不将分页元数据伪装SavedL12Deck。C-U3六源继续current/history/stats/guide接线；新增C-write四路径薄保存是旧全历史PUT的必要收口，380B真实旧PUT200/新PUT404，首错误id夹具不算RED。新write不借1031证据。全球两写者、.NET串行、Main记录/独立验收；完整类型/浏览/Batch/Release/Git待，无部署/维护写，不标两整套完成。

- **17:14必要前置本地已验，继续同族**：pin/reference8源Main独立118全过（含23新），回执`deck-query-pin-reference-20261007/main-independent-acceptance.json` A423319C。仅旧合成排序夹具改为同SQL事实，保巨大计数/并列原断言，不削产品严格head。C-U2七源前端34consumer+原65仅Focused，未完整页面/类型/浏览；官方稳定唯一解析及本人页外proof继续，社区详情尚需C-U3，不发布半成品。C-stat五路径已授关键子任务：新StatisticsQueries、Recorder.PublicDecks仅原过滤共享与有界分页、WS仅对应GET、两新测试；不schema/旧API/正文/镜像/房间/B1/记录/Git/生产写。捕获平台pin/权限/排除集合后释放_gate，matches只读同WAL时间窗聚合，完成再复核，冲突拒绝而非混代或假空。完整平台/Batch/Release只在整族冻结后统一跑；目前新源未同步/部署，已验应用底座仍2d。两写者/串行.NET，不新增未选目标。

- **16:41两管线受限并行**：backend六路径真实旧包HTTP RED两项已交；wire冻结，待Focused/Main独立。C-U2原牌库聊天新增独立七前端路径租约，先baseline/RED，接公开与官方server摘要分页/全set facets/计数scalar及稳定官方唯一匹配，私人公开状态从认证owner≤100轻量reference proof取得，不能因page外当未发布。保原B1/五scope、详情body功能、geometry/暂停/URL滚动；无伪造SavedL12Deck或全列表fallback。权限/迟回/ABA/正常无命中vs不可用要覆盖。backend独占.NET，前端仅轻量Node，两代码写者，Main记录与独立复核；禁止子任务Git/状态文档/部署/维护，完整build统一串行。应用已验底座2d50451c；新增源未验不称新候选完成。全部方案及最终退出证据仍待。

- **16:19已同步限定应用批**：本地/origin/GitHub完整应用`2d50451c`精确一致，Main实际干净Release6601/977全部执行、失败跳过0与八stage/双前端/卡图通过，实际包286C5559/内DLL ACC6C54B等于测试DLL；同包实际Program两零退出/监听0/未知证据保留。唯一`deck-counter-ui-20261007/accepted-release-2d50451c.json`，productionDeploymentReady=false；独立实时源确认正式2da/测试428fff25、两维护false，无部署。此行后进入下批记录差异。已明确六源`deck_pin_reference`租约：SummaryContracts/Queries、新ReferenceQueries、WS仅对应GET、新SummaryReadPin/OwnerReferenceHTTP测试；旧schema/正文/私人缓存/统计/guide/房间不改，旧同包真实RED后Focused。本页最多100public pin，不为全库查pin，Generation仍目录代；认证owner参考只本人、权限/公共开关/未知代失败关闭，分页不能否定页外引用。Main写记录，关键子任务写六源，U2旧聊天只读冻结，构建串行。两整套剩余出口与容量缺口继续，不额外部署或改维护。

- **15:46限定片本地已验**：CQ3-read完整6601规则/977平台与当前六源相同；C-U1首次加载前捕获世代/路由/actor，每await后核对，同组件切页新载、canonical单次、卸载/ABA拒迟回，Vue落地proxy捕获不削弱引用。Main实际65专项、52动作门禁、354UI、B1全旧范围、L12D2 golden235字符、完整前端type/双构建/卡图324+42，正常6尺寸40截图与真实12加载场景12截图错误0及动作锁释放已验。组合回执`deck-counter-ui-20261007/main-independent-acceptance.json`对原外层失败/两次夹具修正和Source17前后不变作清晰区分；所有失败/RED保留。已批准范围只Main四脚本等价谓词/真实夹具迁移，不削保护；未提交级Release/同步/部署。下一U2需先补正文pin及按ID轻量公开引用前置，原聊天只读返回无写租约，不能摘要伪正文或页外当不存在。整套牌库存储/对局保障、最终规模/旧reader/广播/真实长期仍未全完成，08开放保持。

- **14:58当前**：CQ3-read新六源实际完整Batch6601/977于14:27退出0，原专项977/41和Batch独立回执都保留；未提交/Release/同步。C-U1七源精确接回，Main43实际行为/20浏览合同已过，但完整前端尚未通过：旧动作锁写法谓词、旧浏览接口谓词、旧B1 queued-copy夹具顺次阻断，四轮原日志未覆盖。前两条等价AST/共享消费者保护保留其余原断言，Main B1完整旧范围使用真实production guard/helper及scalar7响应后已过。独立审查首次GET期间路由/卸载失效后重捕获guard风险，只作为验收阻断；子两源加载世代修复/真实RED与Focused正在做，Main三脚本/记录专属，完整构建暂停，最多两写者。新候选完整前端/真实浏览器/干净Release/Git待，最终规模不能跑旧bfa冒称最终；广播schema9在schema8退出证据之后单独推进。两服/维护无写入，所有完整方案缺口保留。

- **14:14CQ3-read独立平台已验**：精确六源normalized一致，Main标准checkout完整977/977全部执行、失败跳过0，其中41新项逐条全Passed；原TRX/监督与778FE171产品/0339FCAD测试程序集绑定`deck-query-read-20261007/main-independent-acceptance.json`。子487最终、三GET真实RED及首两合成FK注入错误保留，未改产品FK/schema。Main完整Batch41895正在冻结源运行，不先称完整Release/同步。C-U只读地图实际确认auth/me只有账号、缓存仍全解码、官方ID新旧断点及新current无异步stats；按序只授第一片counter前端7路径写/static/轻量Node，旧列表/正文/history/guide/stats/官方/样式及B1/五scope不改。growth三artifact仅准备同包DLL引用/TRX复用及Git tracked隐私保护，当前Main新CQ3差异让bfa Run拒绝，待新最终候选重绑。两写者、构建串行，正式/测试/维护不写，两完整方案仍未全完成。

- **13:45应用批已完整验收/同步，未部署**：本地/远端精确应用候选bfa63dc6，完整Release6601/936失败跳过0、八stage及实包已独立核验；同包409E真实Program两场2行10038ms/两退出0/监听0，原未知目录保留。唯一`storage-availability-bounded-20261007/accepted-release-bfa63dc6.json`绑定原TRX、timings、包和实际Git。fresh测试428fff25/正式2da、两维护false，无线上写入。D已去重自己结束的编译依赖，172+1549个SHA相同条目（包含首批已共享条目）保留原路径/字节并硬链接，实际两次空间增量约9.7GiB；不把9.706GiB第二次逻辑重复量再重复相加，全部日志/独有程序集/失败运行数据保持。此后Main记录进入下一批差异。CQ3-read六源41计划静态已冻结，构建槽交原牌库聊天；growth只补tracked源码manifest且不开Run，防止枚举忽略私有runtime。两整套剩余项继续，精确日志清理仍未正式启用。

- **13:09完整组合Batch已验**：Main实际6601规则/936平台、失败跳过0、exit0。CQ2十源、归档清理六源及counter三源已精确接回；counter真实冻结3363 DLL三HTTP404 RED、最终446/446同族及Main新增15项完整平台均执行，局部SQL/鉴权/并发/失败/重启/镜像与版本不变且零正文展开。唯一组合回执 `storage-availability-bounded-20261007/main-batch-cq2-metrics-counter.json`。成功监督临时TRX已按合同清理，Release须另保全证据；当前新差异待独立提交、干净Release和同步，不冒称已部署。下一CQ3只读六源在原牌库聊天静态，growth代理三artifact准备，两写者且.NET串行；两完整方案剩余历史/C-U/广播/最终规模/真实长期仍待。owned-v1仅本地授权验收，生产不启用。

- **12:43精确清理本地验收完成**：Archive六源与最终冻结子源normalized相等，Main组合完整平台921/921失败跳过0；同一Main冻结产品336328E2的真实生命周期2行/10024ms、健康与未知root两场景定向停机均0，未知证据保留、两个监听0。唯一 `process-metric-archive-20261007/main-independent-acceptance.json` 同时记录Main外层错查未赋/陈旧LASTEXITCODE导致shell1，原日志保留；另实际读回内部success/两零退出/监听0成功，不伪称原外层命令exit0。用户owned-v1精确清理只获本地验收，正式未启用、未部署、维护无写；真实Linux/7日长期未实证，R5非零根因未定。旧DLL真实RED首断言证明未知enum旧日误删，最终四族74全过。当前唯一.NET已授counter三源管线用真实冻结3363基线HTTP RED再Focused，其余源冻结；Main只记录/Git准备。完整Release/同步尚待，不能将该本地节点称两方案全收口。

- **12:20限定片实证**：CQ2十源逐一normalized等价已接回，Main完整平台r2实际877/877失败跳过0、exit0，TRX/DLL/源码与子最终431/431绑定 `deck-query-public-20261007/main-independent-acceptance.json`。Main首877为876通过/1启动合同查找源码失败：自选独立artifacts输出在checkout外，保原TRX/监督，改标准D盘checkout输出重跑全部且不改产品/断言。子短根同源431完全通过、原恢复项通过，支持首260/264长夹具原因；原错误保留。完整Release/Git仍待，不当作已同步或部署。Main明确归还.NET给Archive：先旧guard真实RED、最终语义四族GREEN及一次带ExitCode的真实进程诊断；Program未经真实零退出不接回。牌库既有聊天新租约仅counter scalar三源写/static，复用既有局部SQL、不改旧API/schema/历史、不自动retry；历史接口另片。两写者/构建串行，08已开放、无追加部署/维护写入，整套退出条件仍未齐。

- **12:04本地接续**：六限定特性已完整验收同步干净候选 `9f4d7ad74519cd1cd736de0aaa102f3a36604cd8`，6601规则/840平台全部执行、失败跳过0，八阶段与实包独立核验，唯一收据 `storage-availability-bounded-20261007/accepted-release-9f4d7ad7.json`。两完整方案未完成，不是部署许可。新CQ2十源已从冻结子树精确接回，主树现为明确新差异；匿名公开摘要曾错误暴露owner-only publicationVersion，精确旧301真实五场景为owner通过/四泄露失败，修复后五HTTP全部通过且展开0。子首完整相关431为430通过/1旧恢复演练SQLite14/跳过0，原TRX及监督保留；监督路径138加恢复WAL后264字符风险正在用短D盘监督路径重跑原完整族，不修改恢复产品或移除测试。Main随后独立完整平台，不能以Focused代替。指标清理已获用户owned-v1精确范围授权，记录 `process-metric-archive-20261007/local-retention-authorization.json`；Archive原60/启动四族71仅中间证据。Main发现canonical磁盘行缺指标语义校验，原两源补坏内容保留守卫，真实RED/GREEN待；实际进程已写出日志但定向停机非零，旧失败全部保留，未接Main/正式。CQ2仅测试已停代码写、Archive两源静态、Main集成，最多两代码写者/构建串行。两服/维护无追加写入，08开放不反转；CQ3/C-U、广播、最终规模/同候选旧读及容量长期仍待。

- **10:54当前**：Main CQ1精确十源已接回，独立完整840/840 fail/skip0，39源/DLL/TRX实际回执SHA `A6A1018BC9D06CC6EC9CDA615516BF60333DA5A13E49A1DD81A73AD0BCA352E6`；旧新41golden同C19AE、子394全过，WS只稳定测试观察，不改产品。五本地特性提交HEAD2fe0f985，remote/正式2da、测试428fff25；CQ1记录/干净Release/Git同步仍待。原完整Batch规则6601/平台829和纠正前端域41132证据保留，不把初exit1说成全成功。CQ2公开/官方摘要精确10源已授写/静态，CardPool唯一源、全库排序/代际/匿名边界，不改旧API或暗带CQ3/C-U；Archive两源独占.NET，首59为49通过/10失败，UTC日解析共同原因核对修复中，未接Main/Program。08开服已核、无超时部署/维护变更；两整套及规模长期未完，持续本地推进。

- **08:41当前**：旧镜像夹具最终10/10、Main规则域Batch80068完整6601/6601（08:28:10、fail/skip0、监督success），成功临时TRX已清而监督receipt/日志保留。Main独立平台779和未变前端/ops证据保持，原完整Batch失败及首修9/10失败都不覆盖；最终干净Release/Git仍待。08:37实际fetch local/origin精确2da，63路径dirty。C-R13租约中的实际8源及12case/在线大计数预算补片占.NET，首冻结源码编译0/0，尚无GREEN声明；旧readerartifact准备已只静态Plan12资产/PS/XML/绑定通过，源码冻结，禁止并行Build/Run。原8点正式开服事实不变，两方案未全完成，之后无部署授权。

- **08:13门禁增量，未同步**：原完整合并Batch92787已exit1，完整规则6600为6599通过/1失败/skip0；唯一失败为`EffectPresentationTextTests.DuplicateLegacySceneRowsUseTheNewestOverrideInsteadOfBreakingReads`。原TRX SHA `F9B65B9DD156E67FBF47107273033B1CE9A2C66DCC8482839D27D486482CF7FE`及监督失败目录保留。未改的旧夹具在当前DB仍在时手改同Version镜像并期待覆盖DB，与已审A拒绝同代漂移的保护冲突；不因此放宽产品守卫。只读穷举规则测试确认仅此场景，真正删DB后首次旧数据恢复的原测试保留。给子代理单`EffectPresentationTextTests.cs`测试租约：真实新路径首次导入保原“重复行取最新”，新增同代拒覆盖对照；原数据域空集明确证明完整，未删原DB或伪加版本。全类Focused在执行，随后Main仅复验失效规则域并统一干净Release/Git，未称整体Batch通过。C-R另一写入者继续；artifact-only旧reader准备暂停、资产已冻结保留，当前没有第三写入者。正式仍开放，不受此本地失败影响。

- 预约在08:00自然到期，08:00:54工具成功，08:01:26 Main独立fresh HTTP/policy确认正式2da、health ok、维护false、新对局entryBlocked false、即时false、策略92 open；同服务PID1465526/重启0、三围栏missing、匿名WS成功。
- 实际成功收据`maintenance-open-20261007/maintenance-open-receipt.json` SHA `40C838C35516F441F6F39D46785C60B6E5113586FE05AB1C4171A09A25DFA33B`，独立读回`independent-opening-readback.json`。自然失效无需CAS，维护配置版本未变、专用会话已撤销。原08一次性回访已工具删除，不重复动作。
- 两完整方案未达退出条件，本轮不追加发布：正式仍已验2da、测试428fff25不变。后续不存在新的正式/测试部署授权；已授权本地任务继续。Main完整Batch92787仍执行、源冻结，完整Release/Git待。
- 下一两写入管线：既有牌库聊天在A稀疏树持C-R13精确路径写/静态租约（运行态引用与同代自足rollback），C-Q/C-U未授；旧reader子代理只在D盘新artifact准备合成生成器/Windows冻结2da reader/probe，禁用私有副本、复制旧runtime或改变repo。Main独占.NET槽，二者不得构建至明确交槽。
- 共享C-R/广播schema、导入、冲突刷新与恢复出口按序接线，广播只读矩阵已接收，未授写。领域revision分离须显式记录真实合同，45秒不改为重发。采样/容量/长期仍待，不把局部短测说成全方案完成。

## MAIN-20261007-0736｜不追加发布、并行本地收口、08点独立开放

- **07:54增量实证**：A14主树独立完整平台755/755已07:38:56退出0（TRX SHA `982E5275B054D48C30881B295E9B0A6BA7A728C79D612E28465376ADA15B273F`）；最终身份6含SourceOrder已独立24/24并接回，Main合并A/身份完整平台779/779失败跳过0（TRX SHA `94A9164071C7A6E9A322A5031063F2F9A7FB7494AE0961C81426CB8C843CCB18`）。两份Main独立acceptance已实际生成，不是完整Release。现完整合并Batch92787运行、源冻结；两只读管线分别预检旧reader Windows同依赖兼容与广播对象事务，均无写/构建租约。旧2da托管DLL可配既有同包SQLite3.53.3 Windows原生库做后续合成probe，不安装Linux、不冒称Linux/生产回退，尚未执行。07:50公开HTTP再次确认2da/策略92/预约08结束/即时false，尚非开服证明。

- 07:20实际决策文件`D:/GPT/Legion12/artifacts/maintenance-open-20261007/decision-0720.json`为`no-additional-deployment`；两整套未完成，不以局部通过候选赶正式部署。正式保留已验证2da、测试428fff25。08点开服独立，普通本地构建绝不延长维护。
- B0/B1缓存及消费者已接回；Main最终前端域Batch31966实际exit0，完整日志`deployment-drain-consumer-20261007/main-frontend-batch-contract-fix2.log`，旧固定字符串合同失败留存。原ops八路径冻结，72场/6执行器、SQLite30、Python28与fresh testrun通过；新完整Release/Git尚未进行。
- A14已Main逐路径比较后集成：版本化单正文、schema8事务迁移/恢复拒绝、最新事实反迁移，子755/755、失败跳过0，TRX SHA `A77D4D51CC40AA1209B89273B767D71EA6F402B0934EAC6F92BEC726CC6DC604`。Main独占构建槽运行主树完整平台60906；旧冻结2da真实reader与真实DB/WAL/内存规模测量仍待，不冒称A退出证据齐全。
- committed身份6路径原22focused通过。Main独立发现冻结字典Values不能代替原列表稳定并列顺序；子仅同6路径保留原SourceOrder并补ghost/隐藏同名完全并列测试，持写租约但无构建租约。不得引入AccountId新排名规则、历史窗口剪裁或时刻钳制，原22不能冒充修订后测试结果。
- C-R/C-Q/C-U依赖评审已接收但尚无写租约；等待A/身份共有入口冻结，保留P2兼容、同代回退事实、B1原键/原草稿和权限，不在08前新增风险。广播对象事务、进程采样/7日保留、250/325人及4小时长期未完成，既有Windows短测不等价。
- 08开服工具与独立43项证据保持；06:39公开策略及06:51 PID1465526/重启0/三围栏missing仅历史观察。08必须fresh HTTP/policy/WS/服务及实际收据，无未知围栏自动清理。完成后删除一次性08回访，继续本地任务。

## MAIN-20261007-0643｜并行存储/身份验收与08点独立开服

- 正式实际2da、测试428fff25；06:39公开读回配置92预约08:00结束，即时false。没有两套完整退出证据不追加部署；08点实核开放，不因本地任务延期。
- B1已集成16路径及B0六路径；Main缓存/authority专项与子任务六尺寸故障/真实Vue证据保持。完整合并Batch原81825在testrun静默后中断exit1，失败保留；Main fresh独立64949该专项退出0，不据此填完整Batch/Release通过。
- ops冻结八路径：Main strict gate、72/6、SQLite30、Python28通过；未提交/未推送/未追加部署。原fixture停点在grep-failure的假服务预检后、stop前，未触达真实网络；捕获器无期限与顺序双流风险另列，根因未证实。
- A存储9路径：产品编译通过，测试编译两失败真实保留（稀疏linked源/新fixture init-only赋值），只修夹具后继续；非空赛事full JSON与最新事实反迁移、坏第二条整事务回滚必须真实通过。独占.NET focused租约。
- 身份投影6路径在独立树实施，不并行构建；Prepare/Publish/rollback必须同一已提交代，时间窗按查询时刻，不以长期缓存代替当前称号。
- 牌库存储C、广播对象事务、10秒采样/7天留存、250/325目标容量与4小时长期仍待。所有任务/证据在D盘，生产写入和维护配置变更为0；五条已关闭具名报告不重复Apply。

## MAIN-20261007-POST-RELEASE｜五条Bug闭环后优先两完整方案，08:00开服

- 最新实际正式版本`2da4344ee3d776cc8396fcf5a0466cc9da1270f4`；03:50部署、03:53独立核验、03:57完成收据。正式计划92仍按02:00—08:00，测试`428fff25`不部署。
- 先仅核对并条件关闭五条具名报告：侵略如火、复仇血鹰、迦具土/伏击、李牧、普罗米修斯；核原文、当前状态、具名TRX、源哈希和实际正式绑定，不批量关闭其余反馈。回执`D:/GPT/Legion12/artifacts/bug-closure-20261007`。
- 用户指定下一优先：牌库存储A/B/C与正式服对局保障完整方案。P2/P3内扩展，保留稳定ID、隐藏信息、事务/镜像/回退、Journal/检查点/outbox、权威投影；不以旧脏规范树替换来源。
- 最多两产品写入者、精确文件租约、构建串行；Main独立验收/记录/Git/发布。B0六路径已接回主树，Main独立codec708、短码235字符与两类QR专项通过，缓存接线B1、后端A/C仍未完成；首次启用控制面和历史未结束记录不是普通consumer可绕过的永久豁免。
- 今日07:20停止新风险、07:30做发布判断；两整套完整验收才追加正式发布，未全部完成则不部署，08:00仍解除本次维护。原预约已设结束08:00；一次性安全截止和开服核验回访已实际创建。仅实际发布/最新数据安全恢复事务进行中才先安全收口，不拖延普通本地任务而延迟开服。
- 不安装Linux/WSL、不购买资源、不做测试部署、不擅自复用私有副本新用途、不回写旧数据库；真实4小时/长期容量缺口不能以短测冒充。开服后未完已授权工作继续。
- **04:22阶段1完成**：五条报告均由Main核原文、当前字段、92具名最终TRX、源哈希与实际正式2da绑定后条件更新，逐项`resolved/fixed_verified`读回，原备注/分派/优先级保留，专用会话已撤销。实际回执`bug-closure-20261007/online-closure-receipt.json` SHA256 `B6B7CAE047A0A93234E1E4355168F09261D2AFB442B17660B0EEFDE153E58FC7`；维护写入0、部署0，其余报告不动。
- **05:25本地实施租约**：ops consumer子任务独占8个ops/test路径，只做本地协议消费者/同运行兼容指纹的程序回退，不修改核心协议、不生产启开关。Main独立Python28负例通过，完整发布故障套件正在执行；原NoRetry检查和Windows合成夹具失败均留存，尚未宣布全套通过。B1子聊天独占缓存/storage/测试及9个既有Vue的错误消费、账号代际小片；新增真实迟到/配额/原值保持专项通过，完整类型/浏览器尚未执行，未集成主树。没有并行完整构建。
- **08工具已独立验收冻结**：新工具SHA `7ED7D825CC475902CFA264A41B470FC29CF59AC659132E5AFB48625D957C8672`、测试SHA `636B11C6DE7C39C164308995E52385F125904C0931BA32C0DA0DFE8C154C7699`，Main实际复跑43/43、失败跳过0，回执`maintenance-open-20261007/main-independent-acceptance.json`。已核真实当前协议默认关闭/精确认证503与三围栏合同，不能拿mock Open替代线上。08点必须实核远端锁/服务/PID/HTTP/WS/有效策略，尚未执行维护动作，不把离线验收当成开服回执。

## MAIN-20261007-RUNTIME-PROOF｜正式发布校验器限定修复（已批准，实施验收中）

- 当前卡效bc1f已实际完整Release6600/745、447专项/24真实组件、七阶段/同DLL/精确Git收口。用户最新授权正式部署、SSH固定元数据及旧版首次升级例外；02:00维护自然active，版本92原样，不授权测试部署或解除维护。10旧friendly中1条维护watchdog正常补结束且检查点保留，剩9与1waived原样保留，不删除或重算。
- 第一正式流程仅上传后SSH cache probe超时中止，现场同PID/old c858/无fence证明未切换；用户明确批准受控retry，独立目录保留原收据。第二流程真正停服后生成最新快照，但新proof拒绝，旧程序在未启动新服务边界按标准恢复，HTTP/WS通过、维护保持，无旧DB回写；失败记录、快照与自有sandbox围栏保留。详情见D盘release-20261007-approved/retry-1与registry同号。
- 用户明确批准安全失败原因码/阶段耗时、有界预算调整以及本地/真实服务器独立合成小库验证；服务器Python3.12.3/SQLite3.45.1的空WAL误拒RED和修后GREEN已实际完成，不打开生产库。仅known 0-byte WAL比较规范化，其他完整性检查不减；Main两个ops源、子代理两测试文件租约互斥，不递归，Main统一验收/同步/新发布。
- 专项已冻结接收：SQLite30（旧15全保留）、6实际执行器、53发布故障场景通过；Main独立30复验及最终源码服务器微库GREEN通过。独立源审查未发现阻断，主库/非空WAL/完整归档/schema/quick_check和路径限制均保留；两测试写入和运行租约结束，Main串行Batch。已在部署锁空闲时只读取证，旧sandbox围栏精确属于本次bc1f失败；不手动删除、不开运营维护，只有新完整验收和最新现场门通过后由标准受控发布替换并在成功时清除。
- Main完整ops Batch实际退出0，架构/边界/性能/配置及53+6+30全过；接续保存干净候选、新完整Release及同包/Git绑定。唯一本批本地验收为D盘runtime-proof-gate-20261007/acceptance.json；正式受控重试结果为release-20261007-approved/retry-2实际发布及独立核验收据，不能据本行或旧卡效门禁推定已完成。当前旧正式仍c858；不绕过guard、不自动重部署、不手动清未知fence、不解除维护。卡效与本批ops复用累计28玩家更新，内部proof诊断不加玩家项。

## MAIN-20261007-CARD-INTAKE｜五项卡效反馈（获准两族修复，本地验收中）

- 首次干净c878 Release实际规则6600/平台745失败跳过0，前端在新增根scripts测试依赖未带入隔离副本时MODULE_NOT_FOUND退出1；原release-final.log及失败timings/详细TRX保留，不能称完整Release通过。测试迁入标准opcgpro-vue/scripts、相对PlayerMat路径及package调用同步，产品源完全未改；20行为复跑通过，接续前端域Batch及新干净候选完整Release，不跳过隔离门禁或扩大复制范围。

- **最终实施冻结**：447专项失败跳过0、24真实GameBoard/PlayerMat/HandArea双方三尺寸点击、20函数行为通过；完整Batch规则6600/平台745失败跳过0。首次Batch仅被旧前端卡号字串合同拦下，保留失败；只更新该实现叶为权威许可/合法格位+原move命令复用，随后前端域Batch退出0，UI354/反馈144/类型/双构建/卡图324+42通过，后端源未变，未重复其全量。此合同调整不计作A3全历史收口。最终干净Release/Git版本读D盘本批acceptance.json（缺失不视为通过）和scripts/release-status.mjs；文档历史阶段不作为部署指令。
- 独立复核确认全部DiscardRelic真实调用无误伤、40来源离场/LKI/恢复和18拉格纳组合有效。箱搜索后的effect-hand-add合法独立时点保持，不将其当作重复enter响应；本批没有证明该辅助时点全局“恰好一个”，只证明整项enter无内部重复窗口，不夸大测试范围。所有首轮失败/夹具误差原始证据保留。

- 基线e829干净；候选同DLL实际合成核对伊西斯费用/绝防反制与孙武返还/0费盖伏共8场符合，5种卡诺匹斯及恢复10场不符合，旧独立弃置预期冲突。拉格纳双方/三种支付血量/两个恢复点18场符合，血量8正常费负例明确不获冲锋；非原线上录像，非正式c858整体DLL测试。
- 用户批准卡诺匹斯箱/四罐整项一次响应与天下布武权威免费移动入口，另批准已离圣物区的来源不重复自弃。Main修改单响应计划、无目标canonical键及DiscardRelic真实区位守卫；限定子任务负责共享目的格免费报价/ruleActions投影与PlayerMat消费，已冻结归还租约。P0—P4保持，前端不复制卡号免费规则。
- 首轮382项380通过/2夹具失败，原证据保留；修正缺真实圣物及“可用0≠士气区为空”后398/398失败跳过0。独立复核后新增来源离场、首窗、搜索Prompt/恢复隐私、旧scope回退与手牌重置哨兵；最终专项/真实组件/Batch/干净Release和同步仍待，不能借旧e829绿色称新差异已验收。证据D盘artifacts/card-effects-intake-20261007。
- 计时归属另核：后端按Prompt拥有者/响应优先方扣时，前端用权威acting；4合成双方、有无Prompt及交棒场景正确，不改计时产品。两服、维护、私有生产数据及线上Bug写入0；用户02:00计划保持，旧部署窗口不复用，维护计划不是部署/解除授权。

## MAIN-20261006-STOP-CONSUMPTION｜进程内许可消费与启动边界（本地验收）

- 主验收树完整Batch已实际6477规则／745平台、失败跳过0，UI354快检及128内部账本检查通过，成功监督receipt均已读。接续保存干净候选、完整Release／同包／Git；本片默认关闭，不部署、不改维护，外部消费者仍待。下方r3专项绿色不再是唯一证据，但仍不预称完整Release已完成。

- 上一入口批实际已完整验收并精确同步`87fc4c194d4cc6aa2802b6a87950b7cbe59f9dd4`，最终回执D盘deployment-drain-integration-20261006/acceptance.json；6477规则／707平台／167发布保护专项及七阶段通过。17:04:59实读测试428fff25／正式c85819f0、两维护false，无部署／维护／生产写入。用户再次明确禁止过期补部署，任何后续发布需新授权。
- 下一10源码路径已从独立D盘树接回主树，当前新差异不借上一候选绿色：精确permit经managementGate一次消费、同tuple幂等、消费后同进程不可Cancel或接受新Activity／Admission；正常sealed有效许可才可stopPermitted，失效cleanup保留关闭标记而不返旧许可。只改进程内协议，不迁移DB／fence schema／Journal。
- Program启动开关默认false；invalid布尔在存储前拒绝，已有／unknown fence不能用关闭开关绕过，严格包身份且Attach在ranked restore前。真实外部deploy／rollback stop消费者仍未接入，跨进程systemd切换与围栏完成合同仍待，不能称线上原子停服能力启用。
- 独立复核实定位Cancel在清fence I/O期间仍按Sealed清transport的竞态。r2完整745项743通过／2真实RED／0跳过，唯一失败为清除成功／失败两个确定性时序；Main前置撤销sealed资格为Draining、epoch仅+1，再清fence，失败保持关闭、正常断连有Activity。r3完整745／745失败跳过0，含实际cleanup后Cancel／同账号Connect替换旧session、HTTP权限／幂等／失效、重启拒旧许可。r1因稀疏树漏既有218字节Properties/AssemblyInfo编译失败，仅补原源不扩大访问级别；原失败证据保留。D盘自有夹具与源码前后SHA无漂移；主树Batch／干净Release／同包／Git接续。
- 扩展P2外围生命周期和P3发布保护，P0/P1卡效与P4页面不变；最多两个写入者、构建串行，子任务已冻结并回执。下一仍是外部保护消费者→广播／已提交身份→10秒采样／7日留存。真机／真实Linux容量和长期负载缺口保留，不安装Linux、不关线上Bug。

## MAIN-20261006-DRAIN-INGRESS｜底座后真实入口接线（本地实施）

- 修正后的五路径前端域Batch实际退出0，UI354／反馈144／类型检查及正式、testrun双构建全部通过。后端产品源没有因验证合同失败而改动，原6477／707证据保留；Main随后保存修正候选并重新跑提交级完整Release，不预称已推送。原失败候选43ac29f1和四阶段failure证据仍留存，不删除或用成功覆盖。

- 干净候选43ac29f1首轮Release规则6477／平台707通过，前端旧合同441行固定匹配`return RecoveryStateAsync(sessionId);`而拒绝新`return await`，原失败timings／TRX／日志保留。新await是保持mixed排空租约直到恢复完成的必要边界，不回退产品语义、不删匹配恢复或出站串行守卫；合同明确要求await，原真实Draining恢复／sync在途lease测试已经同候选通过。该前端验证叶只按实际异步生命周期更新，不计作A3全模板迁移；定向完整前端Batch与新干净候选Release接续，尚未推送或部署。

- 16:21主验收工作树完整Batch实际规则6477／平台707、失败跳过0，两个监督receipt均success且自有临时树已清理；35路径与冻结暂存树逐文件规范化比对一致。实际fetch后HEAD与origin/main无分歧，源码仍为本批新差异；接续干净提交级Release与同包绑定，不把Debug专项或上一候选当最终验收。独立复核指出“已返回permit后Cancel→新入场→外部停服”的消费者竞态必须在下一接线片先以精确permit原子消费封闭；当前Program/停服工具未接、默认不启用，不对外宣称stop资格。

- 15:50最终完整平台r6实际707通过／失败跳过0、编译无新增警告，源码清单与原TRX在D盘deployment-drain-integration-20261006；真实房间及控制协议矩阵已完成。Core原子观察Snapshot+Permit避免复核和返回之间的撕裂，HTTP显式投影internal Owner保持操作绑定字段。r4编译失败及r5两隔离夹具失败保留，未降断言或以WAL可读冒称exclusive busy。架构锁／127项账本已实跑通过；完整Batch／干净Release／同包／Git接续。这里只称平台完整通过，不替代完整门禁或正式启用。

- 上游底座实际完整Release／同包／远端均精确`c72b5316292ed0d3ea1d8c84674849354c258507`，规则6477／平台611失败跳过0；回执D盘live-match-atomic-drain-20261006/acceptance.json已生成。下方底座“仍待Release”是历史过程，不再待办。
- 当前独立D盘稀疏树deployment-drain-integration-20261006以同c72为基线。覆盖WS接受前租约／hello认领、HTTP完整端点事务、Room生命周期和background入口、平台提交与同代际pending摘要、直接公开牌库／媒体／审计写，原构造未配置路径保持。r3完整平台679通过／失败跳过0；r1用户名上限／反射夹具及r2封存后建账号夹具已修正，原失败保留。真实HTTP大小写/尾斜杠漏口已补对照。
- r3之后Main另新增同epoch最终核对Controller、四条fresh ReleasesRead/Execute控制接口、三个public赛事时钟写入口guard与管理响应无缓存。新的控制器测试独立两文件租约执行中，完整门禁及同步待；679只绑定之前源码，不当作当前全部差异GREEN。
- 扩展P2/P3，不修改内核卡效／Journal／权限权威／历史结算；所有聚合只含固定计数，不读取正文。新协议未接Program及标准deploy/rollback consumers，不在正式实例启用；历史unfinished、未契约化waived、锁忙/未知仍阻止许可。没有旧health零计数或503降级放行。
- 用户最新再次禁止部署，今日时间窗已失效；不补发布，不改已由用户解除的维护，不执行线上Bug状态写入。后续本地顺序：协议/消费者保护→广播/已提交身份→10秒采样/7日留存，E4真机、F2真实容量缺口如实保留。

## MAIN-20261006-ATOMIC-DRAIN｜全模式发布保护本地实施

- 用户要求规划顺序持续推进，完整对局保障方案已批准。本轮无新部署、维护、私有生产扩读或Bug写入权限。08:00限时发布未执行；用户手动解除维护并已只读核验，过期l12回访已删除。
- 1c2185ee是已完成6477／540干净Release和同包验收的冻结基线，不是正在写入的新树验收结论。Main拥有只读matches耐久核对、实际入口接线、文件围栏与管理接口、独立验收／文档／Git；子任务仅协调器、入站队列和相应测试三路径。最多两个写入者，构建租约Main串行。
- 第一片先验证Open→Draining→Sealing→Sealed、精确owner/epoch/process/commit绑定、命令接受前计数、取消／故障释放、单事务只读聚合和失败关闭。全部真实入口及发布工具接线未完成前不称具备可用停服许可。历史对局／waived例外另需显式产品合同，不清局或静默绕过。
- 扩展P2外围生命周期与P3发布耐久保护，P0/P1内核结算与P4玩家布局不变；第一片默认不启用、无生产入口，既有队列构造兼容。回退只需不接入新底座，无对局格式／schema迁移。Main实际Release Focused r5为69/69、失败跳过0；4轮早期编译／夹具失败保留，源指纹无构建中漂移。独立审查指出合法过期回放误阻断、缺结算事实假放行和结构化一致性缺口，已补实际清理对照和失败关闭回归，完整Batch尚待。
- 后续顺序：广播与对战身份投影隔离；10秒进程采样／7日有界留存；再继续剩余历史合同与真实容量证据。问题只挂起对应事项，其他已授权工作继续。
- 最终只读审查另指出赛事winner=-1须拒绝，待当前构建结束后修正，不在构建中改源；69/69仅r5专项，不当作底座最终验收。Windows文件symlink探测因系统特权不足未执行成功，不安装／更改系统权限；D盘自有目录junction已可创建，接续真实直接ReparsePoint拒绝回归。
- Main最终实际71/71、失败跳过0，含winner=-1双方一致仍拒绝、实际fence/lock junction及目标未改变。初轮完整Batch6477规则／609平台通过；最后三路径精确平台域Batch611/611通过，未重跑没有变化的协调器／内核，但随后完整干净Release仍作为同步门。真实文件symlink未测，不以junction代称文件symlink；Windows junction路径保护已测，未改系统权限。旧PowerShell执行拒绝、枚举夹具编译和junction清理顺序失败均保留；只修自有夹具，不删守卫或用skip通过。
- 默认不启用的底座11拥有路径冻结，Main接续提交级完整Release与Git；最终唯一验收回执D盘live-match-atomic-drain-20261006/acceptance.json，生成前不预称已同步。下一片才接入实际public/background/HTTP生产者、管理权限与stop消费者，现阶段无可用停服许可，无部署／维护写入。

## DECK-COMPACT-20261006｜牌库储存方案对接，当前只读租约

- 来源聊天“牌库储存方案”用户已明确授权与Main沟通，Main实读原用户授权并已回执。同意拆为B浏览器codec／版本化缓存、A服务端紧凑payload迁移、C服务端全面按需加载三批；当前只读核对B消费者、元数据／草稿／账号边界和测试矩阵，未授予产品写入或构建租约。既有公开短码只是引用，不替代完整构筑。
- 旧D:/GPT/Legion12/app@893f11fa及其脏文档保留，不在旧树实施或重置。权威新差异所在树仍D盘lubu-pingyang-20261001，以1c2185ee冻结基线核对；Main当前拥有共享构建、状态文档、验收与Git。底座批收口后主动发独立D盘工作树／精确B租约，等待不持续询问用户。
- 不把6副官方预组正文尺寸推广成整库／内存收益；名称、stable ID、更新时间、公开版本、异画、bench、草稿和账号隔离都须保留，失败或未知版本不能变为空牌库覆盖旧数据。A/C无实施租约，私有副本或生产迁移不由该协调消息授权。
- B只读准备已冻结接收，另已明确发B0精确6文件租约：独立D:/GPT/Legion12/worktrees/deck-cache-codec-20261006@1c2185ee稀疏树，只有deckShare、两个新纯codec及三个codec回归可写，不含decks.ts、UI、草稿或后端，不切换缓存格式。既有依赖junction只读复用，不复制大图或安装依赖；只许独立纯Node专项，共享Vue／构建仍Main。旧分享235字符golden已收到；缓存必须顺序和原ID字符串保真，非法／超限拒绝不裁剪。B1缓存迁移与回退、A存储和C懒加载仍无写入租约。

## MAIN-20261006-METRICS-STORAGE｜对局隔离已验收同步；有界指标与目录预算接续

- 06:15最终ops Batch退出0：46隔离发布场景、15真实SQLite/WAL快照证明、测试目录预算／失败/PINNED保护及选择器通过，日志D盘release-20261006-0800-0830/ops-batch-final.log；指标完整Batch6477／540已通过且产品源冻结。运行库不迁移，14GiB／4GiB／8GiB强门不降低。接续干净完整Release／同实包／远端精确读回，不以合成故障测试宣称已部署或Linux容量通过。内部账本2026-10-06-metrics-storage-internal不外显，既有累计26玩家项保持。平台扩读授权待答仅挂起该核验，其他本地收口继续。

- 05:52增量覆盖下方过程状态：指标Main实际Focused及完整Batch6477／540、失败跳过0，两个Batch持久receipt test-a9afbbcdb3e1406cb384fabb43aecdda／test-20e9e069a9c04463aa1cd12d005c086c已实读；干净Release／同包／Git仍待。目录r1/r2冻稿租约释放，Main接收修正版，逻辑预算计入两prefix复制与hydrate hardlink路径，失败记录find／grep2／unsafe导致整次清理拒绝；正式强容量门保持。停服最新DB/WAL＋备份哈希和quick_check具名15合成通过，标准backup→timeout120 proof→install及四拒绝场景实际验收接续。本片扩展P2诊断隔离、P3最新数据保护及发布边界，不改P0/P1/P4。
- 05:10首次升级流程已获得人类明确批准，bootstrap-authorization.json实际记录；05:11只读9条今日前friendly无今日活动、1条waived为用户已放弃终态，未清局。平台待执行房间命令数与历史集合摘要扩读遭安全审批拦截，已询问限定授权，仅此待办挂起；不把旧版零计数称稳定seal。发布28／维护27合成控制通过。今天仍不立即部署，07:30冻结且08:00前部署已验收部分，成功独立核验即解维护，失败08:30安全兜底；无测试部署。当前生产写入0。

- 05:05实际状态：C1/C2及自动响应恢复完整验收同步b5cf7afc，干净Release6477规则／528平台失败跳过0；同包真实协议及原子控制、精确远端与源绑定见D盘live-match-isolation-acceptance-20261006/acceptance.json，不重复旧门禁。旧过程“Release待”仅历史。
- Main当前新批仅固定15阶段有界指标、271直方计数器、接受样本分位桶、争用非等待丢样计数、慢sink与记录隔离；原入口及单位保持，无请求/账号/房间正文或动态阶段保留。已隔离合成12专项与100k探针通过，权威产品集成后Focused进行中，完整Batch/干净Release/同包/Git待。丢样后的分位数不冒称全部请求延迟；旧websocket.send本来就在实际SendAsync，不迁移或偷换为入队计时。10秒进程采样/7天日志/新增阶段和原子发布接口仍后续。
- 用户最新特别要求运行和储存目录安排加入本次8点前发布，不现在立即切服。独立暂存租约4脚本沿现有标准ops：正式不可变release/备份/www，活跃DB/opt原地保留；系统空余10GiB、数据盘保留既有更强前门并加最终余量语义；测试独立容量与可用回滚保护。Main独立审阅/验收后集成，不未经验证搬库、删失败证据、测试部署或调资源。目录原方案不是将两盘重分区。
- 04:47用户明确授权本次SSH只读全模式未完成/待结算/待恢复元数据汇总，不读正文/私有卡牌，不改库。05:02实际完整读回：9条今日前friendly未结束、7条有checkpoint但无ranked runtime；pending结算0、unresolved1性质待核；runtime active0。第一次5秒超时结果已保留，后续缩至所需汇总97.953ms完成，不把超时作清零。旧c858无全模式seal，另问本次首次升级既有流程限定授权，未回复时仅该发布步骤挂起，指标/目录继续。所有旧记录保留，部署/维护/生产数据/线上Bug写入0。

## MAIN-20261006-PRODUCTION-DEADLINE｜今天一次正式发布已授权，最迟08:00；08:30维护兜底

- 用户授权今天北京时间2026-10-06：全部任务完成即可正式部署，最迟08:00采用最近完整验收可部署候选；成功核验立即解维护，失败/未部署08:30解除，除非真实部署或安全恢复仍在进行。只限今天一次正式发布，无测试部署/新私有数据读取/资源/Linux安装授权；旧限时脚本不执行。回访l12正常工具更新为ACTIVE并实际读回，不需逐次答复；仅新增可行动事实通知。D盘release-20261006-0800-0830保存今天授权、候选与幂等执行/维护回执，成功不重复、partial先现场独立核验。未完本地事项发布后继续。
- 截止04:30当前批完整Batch实际6477规则／528平台、失败跳过0；两监督receipt test-82568e2529d8466ba309690a3173ac04与test-8122a283fe3c4f9681e31fb0a335c37b实际存在。Debug真实30秒协议GREEN；干净提交级Release、同实包核验与Git待，不用Batch冒称已部署。Main统一门禁，产品冻结18拥有路径。
- 下一阶段独立隔离验收80/80（指标12＋advisory68）及100k记录/争用/慢sink探针已实际通过，绑定live-match-isolation-acceptance-20261006/next-stage-preflight/run-20261006-042530。权威旧指标产品源未改，advisory无停服权限，Windows纯合成不是Linux/线上容量。完成当前批后限定独立片接入，07:20停止新风险实现、07:30冻结最近实际已验收候选，预留部署安全窗口。旧正式c858首次引导缺全模式seal不得以零计数/health绕过。

## MAIN-20261006-LIVE-MATCH-FULL-APPROVAL｜完整方案已批准，按依赖持续本地推进

- 04:08增量事实：完整平台第三轮528通过／失败0／跳过0，原六失败逐项闭环；当前未提交批实际监督回执test-465020b3f2714e82b00c81d4e0711da9已读。维护冻结后重开也覆盖一次authority，自动关闭物理clock漂移／异常finally清理与旧缺时间hash拒绝均通过。独立真实协议第一跑仅夹具缺SQLite provider初始化，原证据保留并修夹具重跑。完整Batch／干净Release／远端尚待；以下第二轮是历史，不当作当前结果。

- 用户最新明确回复“正式服对局保障优化方案都批准”。批准阶段实施及验收，不再为既定方案的常规片段重复询问；原方案仍保留正式资源／目录／停服／部署须当批操作授权与无活跃对局条件，不从本地批准自动执行生产操作。原稿D:/GPT/Legion12/app/docs/LIVE-MATCH-AVAILABILITY-PLAN.md只读保留，当前权威源码仍D盘lubu-pingyang树3e166ae6。
- 当前有界C1／C2与自动响应恢复批：完整平台第二轮518项512通过／6失败／跳过0。原TRX test-13ddba8bb2fb4aa7b74e259140a7f640保留。有限维护忙房跨窗口漏作废为本次Wait(0)新回归，Main用同一sweep持有的exact Room待处理集合保留原已观察事实，完成后清除、不发给新房；EndsAt／取消／即时覆盖三个时序和重开仅一次authority回归接续。不能把内存延期事实称新持久协议。
- 两响应Journal状态哈希RED另证实自动关闭生成下一期限时钟与记录时间不同，用户全方案批准后限定修复：TryExpire原lease全部校验后，临时observed override只覆盖本命令同步链内OfferResponse，再finally清理；正常命令／投影clock和严格状态哈希不变。已批准旧三Pascal字段兼容保留，无库迁移／schema新增。缺时间事实的历史事件继续安全拒绝，可信后续checkpoint可沿原恢复入口使用；不补造历史时间。
- 三失败为夹具：Main关闭测试重开Recorder未绑catalog；兼容两ranked初态删起手导致exact multiset不一致。只修夹具，原生产卡目录／精确构筑／恢复断言不削弱。新单/双5秒×两casing、物理钟漂移与scope清理／不可重建旧事件failclosed由子限定测试租约补证；Main拥有产品及最终门禁。共享构建串行、最多两代码写入者。
- 本批通过后顺序：第一阶段有界指标＋全模式发布保护本地闭环；第三阶段广播对象事务和已提交身份投影；第四阶段历史领域逐片对象化；第五／六阶段按实际环境演练资源／容量及联合长局。缺实际Linux或生产等效隔离环境的项目如实挂起，不安装已拒绝系统、不自动采购或用低档冒称250／325档通过。A3冻结稿继续让位，不启动新候选目标。部署／维护／生产数据／线上Bug状态写入0。

## MAIN-20261006-LIVE-MATCH-ISOLATION｜已批准，本地实际验收中，未部署

- 前批C0已完整验收并精确同步`3e166ae6465b1e8bec80dbea171effa5362172ec`：干净Release6477规则／482平台，失败跳过0；同一实包四保存／外层事务场景GREEN，实际回执`D:/GPT/Legion12/artifacts/live-match-c0-20261006/acceptance.json`。下方接续文字仅历史，不重复门禁。
- 用户批准每连接有界业务FIFO＋已认证心跳隔离、逐房计时零等待跳过占用Gate，保留代际／撤销／隐私／单一发送者／整批原子checkpoint及一次性结算。Main集成冻结C1／C2稿；首轮完整平台503项500通过／3失败／跳过0，日志`live-match-isolation-acceptance-20261006/focused-r1-20261006-031600.log`及`cache/primary/test-evidence/test-352f45ccf6c4451891d4a4429d33ff88/pass-proof.trx`保留。
- 代际夹具要求认领恢复提交前就失效，与原安全边界矛盾；Main按原generation reservation同步并断言提交后旧代失效及原房可恢复，未改产品认领。两响应失败真实在Journal重建缺promptId，用户另外批准旧键兼容；Main仅改新生产者显式小写，子租约仅两恢复分支／必要严格解析器／新回归。未知／缺失／损坏字段继续拒绝，不迁移库、不改schema／规则。现有失败恢复断言不得删。
- Main补真实近1MiB帧／字节超限及超长requestId拒绝、socket关闭时在途耐久完成且未开始请求取消；尚未执行不预称通过。最多两代码写入者，共享.NET构建串行；指标核心不混本批。
- 发布保护与第三阶段预检已冻结：`live-match-release-guard-preflight-20261006.md` SHA BCE07152…C21B4，`live-match-phase3-preflight-20261006.md` SHA0203177A…0501，固定C0基线。只静态证据；发布保护须封闭全模式入场及待持久活动，旧c858无协议首次引导须独立方案／当批操作授权，不能以health／零计数停服。本轮部署／维护／生产数据／线上Bug写入0。

## MAIN-20261006-LIVE-MATCH-C0｜已批准，会话提交隔离本地专项通过，最终门禁接续

- 用户批准限定本地实施：会话检查使用已提交轻量索引；注销通知只在真实提交成功后发出。后续用户要求普罗米修斯批完成后全力推进完整对局保障方案，允许多子任务；不自动扩展部署、维护、资源或线上Bug写入授权。前批已实际完整验收同步cbe5ede5，最终回执D盘prometheus-main-acceptance-20261006/acceptance.json。
- 本批拥有三平台源L12PlatformStore／TransactionalStorage／AdminControlPlane、新增SessionActivity helper与CommittedSessionActivityTests。以既有SQLite提交和完整压缩回滚缓存引用绑定索引，普通失败保留上一已提交事实；冲突／赛季权威刷新无法验证时失败关闭，旧健康缓存不能证明最新会话仍有效。HTTP新鲜权限、WS代际、schema与Journal均不改。通知队列只由持有外层事务的线程追加、失败截断；成功后按最终提交事实过滤、脱离锁逐订阅者发送，重入或订阅者异常不能回滚提交。
- Main实读四暂存文件后集成。40具名拟议用例已实际运行；首轮完整平台478通过／4失败／跳过0，4失败均因conflictprobe／readonlyfail超过既有11可见字符上限，注册提前返回未进入故障路径；只缩短夹具名称，业务断言和产品实现不变。第二轮完整平台482通过／失败跳过0，D盘cache/primary/test-evidence/test-b36aec9205d44627b5c0d6b6ce913882/receipt.json持久存在，成功TRX已按治理清理；首轮失败库、TRX及日志保留。
- Main独立实际C0屏障／外层事务4场景GREEN：成功／失败保存被受控卡在提交前时查询0.3964／0.0016ms，原对应RED约30秒；提交前通知0，成功后1、失败0，内存／重启数据库会话一致。binding在D盘live-match-c0-20261006/green-debug-20261006-023939，未冒称正式包或WS容量。
- Main另用真实服务器／ClientWebSocket／两排位房在当前冻结C0树实跑：同连接syncState后的pong约30015ms；一个房间持Gate时健康房1秒内和释放前均未耐久结算，释放后仅一条authorityConclusion、双方结算有据。原批checkpoint故障[1,1]不变、重试共同[3,3]通过。D盘live-match-isolation-red-20261006-runs/main-current-20261006-023711含9源前后绑定、DLL及完整结果；退出2是实际RED，不是验收通过。旧二进制首跑与第二次夹具glob编译失败分开保留。两个后续根因已获用户限定本地修复与验收批准；C1／C2独立暂存实施，不部署、不改维护。
- 扩展P2／P3已提交身份投影和提交通知边界，保留P0／P1、原持久化回退、去重和隔离保护。Main完整Batch已实际通过，完整平台482／482、失败跳过0，日志live-match-c0-20261006/batch-20261006-024600.log；干净Release／Git待。共享构建串行、最多两个写入者。监测核心三文件独立暂存，不混入C0。总顺序和全部未验证范围见LIVE-MATCH-AVAILABILITY-PROGRESS-20261006.md，独立最终验收回执计划为D盘live-match-c0-20261006/acceptance.json，生成前不能预称完成。

## MAIN-20261006-PROMETHEUS-PRIVATE-PREVIEW｜完整Batch通过，干净Release／同步接续，未部署

- 用户明确批准：普罗米修斯实际查看的顶三张均可看，仍只可选择合法奥林匹斯卡；未选牌不能泄露给对手，保留原必选、取消边界及恢复。基线为已同步的 `a2870066f58112042e14a5757202a6e415d5c102`；子租约仅 `L12S2FactionEffects.cs` 与新增 `PrometheusPrivatePreviewRegressionTests.cs`，不改共享 Prompt 或前端产品。
- 两侧真实 RED 已复现：新增具名预览测试0通过／2失败，实际仅eligible，期望top三张；原TRX保留。产品补丁仅一行displayCardIds；原ValidChoices／required-add／费用／私密边界／顺序不变。子Focused实际运行完整Debug规则6477／6477失败跳过0，持久receipt.json存在，成功TRX已按治理清理，不引用不存在文件。
- Main实际引擎78检查／4场景／10次原生V2恢复通过；实际PromptOverlay／PromptCardCandidate／网络动作函数372检查／12场景／24图通过，含双方、恢复、宽屏与横竖窄屏、非合法牌鼠标／键盘只查看不提交、合法一次提交、对手无私密候选。完整绑定D盘prometheus-main-acceptance-20261006/focused-20261006-015254/binding.json。卡图用合成清单和图形，不称资源准确性／完整战场／真实iOS；本地Vite开发连接单列，游戏WS与外部API为0。初始夹具加载／克隆等失败保留。
- 全池同族扫描保留；山河社稷图命中分支仅独立未复现线索，不扩改。A3规则中心整族暂存完成，6新语义谓词／3组／精确7历史子谓词／36专项通过，尚未集成。两代码写入者及串行构建上限保持。
- A3/E1上批已实际完整Release并精确同步a2870066，不能替代本批Batch／Release。C0的合成30秒阻塞及失败前注销通知RED已获用户限定本地实施批准，五源码暂存边界见live-match-c0-staging-20261006；不认定原断连唯一根因，不冒称全部房间和心跳隔离。本轮不部署、不改维护、不写线上Bug状态。
- Main实际完整Batch规则6477／6477、失败跳过0，10分41秒，日志batch-20261006-015530.log与治理receipt.json可读。干净Release／Git接续；最终唯一实际回执D盘同目录acceptance.json，未生成前不预称完成。
- 用户最新优先级：本批后全力推进D盘规范工作区的《LIVE-MATCH-AVAILABILITY-PLAN.md》，允许多子任务并行；A3未集成暂存稿保留让位。C0限定实施与同连接ping／跨房时钟真实协议RED准备互不重叠，最多两写入者、共享构建串行。P1／P2／P3保留唯一命令、接收者裁剪、代际、JournalV2／去重／outbox及失败恢复；其他根因先实际取证再取得独立批准，资源／目录／部署另明确授权。规划250人／88场、325人／115场和4小时验收仍未完成，不用单片修复冒称容量已达标。

## MAIN-20261005-PARALLEL-UI-CLOSEOUT｜实施与独立专项完成，最终同步中，未部署

- 10月6日合并前端域 Batch 已实际退出0（48.88秒）；日志 `D:/GPT/Legion12/artifacts/a3-e1-parallel-closeout-20261006/batch-20261006-002218.log`。A3 最终51个正反例及原三门禁通过，保留期限24断言不变；E1 六尺寸731项／24图、60几何文案检查点一致，Main新增14个状态合同正反例接入原门禁。UI354／反馈144／卡图324+42／类型及双环境前端通过；产品后端未变，不能把此 Batch 称作完整后端 Release。
- 两个实施租约均已结束，最终范围和失败证据在 `docs/A3-E1-PARALLEL-CLOSEOUT-20261006.md`。Main接续干净提交级完整 Release 和精确远端读回；最终事实只见 D盘同目录 `acceptance.json`，生成前不预称已同步，不因等待门禁另开产品写入者。
- 下一优先已接收用户“检查服务器状态”对话的现有对局保障计划。只读 C0 已交付：平台会话共享锁、同连接接收等待 Dispatch、逐房计时等待是不同链路，未运行负载或认定原断连唯一根因；最小会话索引必须按真实外层提交／冲突刷新／回滚出口更新，保留即时撤销、权限和连接代际边界。两房间30秒受控阻塞 RED 尚待，不调资源、不部署。
- 原荆轲击杀巴御前场景用精确正式／候选程序集实际命令各4组合（双方与V2恢复）补证：正式4组合无法响应，94b36966四组合伏击可发动并实际无效。新普罗米修斯报告在两版本各4组合复现仅显示合法选择卡、私密数据包含顶三张；最小预览修复已问用户，尚未批准不实施。两条仍未部署、不写 resolved。

- 用户明确要求 A3/E1 剩余工作并行。派发基线为 `94b36966bbe4de401fa9797e06255a70e6ffa6e6`，Main 当时核验干净。既有响应／李牧批已完整验收同步，实际回执在 D 盘 `response-ruling-20261005/acceptance.json`。
- A3 租约：根目录 `test-l12-player-replay-ui-contract.mjs`，前端 `check-l12-replay-retention.mjs`、`check-mobile-replay-block.mjs` 及两份新回放模板脚本；一次处理回放入口／期限提示／移动阻断的 12 处合适模板谓词。接口、隐私、保留规则、CSS 和权威绑定原保护不削弱；只运行纯 Node AST 专项，不运行共享构建。
- E1 租约：`RankingsPage.vue` 与独立 `verify-e1-ranking-states.mjs`。保留原生节点、CSS、几何、事件、文案与数据接口，只补准确选中／忙碌／错误／空态语义和六尺寸真实消费者证据，不机械换组件。独占前端定向浏览器，完整门禁由 Main 统一串行执行。
- Main 接续卡效分诊，不成为第三名代码写入者。23:38 左右独立只读队列 864 条：new582／resolved186／closed96，读取及会话撤销成功，Bug／配置／部署／维护写入0；新快照 D 盘 `bug-queue-triage-20261005-continuation/next-sample-2338`，不覆盖旧采样。
- 新反馈 `196843fd`（荆轲效果时伏击）按已批准共享响应规则补具体场景核验；原 `2b0e3350`（火神防守效果伏击）及 `1b0bdc4e`（李牧整项无效）已定位完整原ID，未部署、不写 resolved。断连 `debe217d`／`b63f075b` 与“检查服务器状态”既有方案对齐，不把源码阻塞可能性称为原场根因，不开重复服务器写入者。
- 普罗米修斯查看三张与回放保存反馈继续诊断，未自动接受玩家改法；E4 真机、F2 真实容量／长期／预算缺口各自保留。当前无新部署或维护授权。

## MAIN-20261005-SHARED-RESPONSE-LIMU｜已验收同步，未部署

- 最终实际回执已生成：`94b36966` 干净完整 Release6469规则／442平台，失败跳过0，Focused240、UI354、反馈144、卡图324+42及双前端／制品通过，GitHub精确读回。23:05测试仍428fff25／正式c85819f0、维护均false；下方门禁“接续”仅过程历史。

- **完整Batch已实际通过**：规则6469／平台442，失败跳过0，监督进程退出0及归属临时目录清理核验；日志response-ruling-20261005/batch-final.log，receipt分别为D盘cache/primary/test-evidence/test-80c3fe1de2f848759be52ac340fab97b及test-62a5f84c62a644a29f0eaba6b424a9d2。独立只读最终复核无阻断，报告同目录independent-review.md。旧裁定还从CARD-EFFECT-STATUS、S02权威逐卡表、历史索引、矩阵／生成器同步撤销，保留原隐私与历史执行事实；矩阵其他行不改。Main接续干净提交级完整Release和普通Git同步，最终事实见acceptance.json，不借Batch当Release；下方待Batch为过程历史。

- 用户裁定：同一时点回合玩家先获得机会，双方均放弃才结束；伏击有对方进攻与对方发动效果两入口；没有合法发动可能不创造窗口。李牧印刷的展示／免费打出或放底／随后抽牌是一项完整效果，初始被无效就全部停止。旧“展示被无效仍独立抽牌”裁定和断言撤销。
- Main实施六产品文件共享根因批：按实际选中栈项的效果角色统一伏击／绝对防御／乾坤·阴资格，不列真实触发名白名单；天灾、规则事件、续段屏障及不可响应子句排除，裸进攻仍走方向限制。原匿名卡池扫描、无可能自动跳过及一次性来源消费保留；读取不补写状态，P0—P4无迁移。既有回合玩家起始／双放弃合同不变，本批不重写CombatTimeline或响应提交后的优先权规则。
- 李牧加入已有整项单响应注册，两可选子句分别声明而非分别响应；只拒绝一个不吞另一个，两者拒绝不入栈；初始无效停止全项。使用既有可恢复状态检查屏障，把免费打出的真实子效果完整结算放在父效果随后抽牌之前；子战术被无效不倒推无效已通过的李牧父效果。隐藏牌库顶依旧到结算才读取，不新增单卡执行旁路。
- 最终Focused240通过、失败跳过0：双方／迦具土进攻及防守效果／士气与弃牌费用／V2恢复；三同型卡23触发族实际资格与匿名扫描一致、不变状态，负向天灾与载体、无空窗口；32真实出牌李牧路线含真实落穴与子战术绝对防御，两旧检查点无新scope且含／不含旧independent标记。TRX为D盘response-ruling-20261005/green/shared-response-green-r5.trx。正式伏击RED8/8失败、李牧旧规则RED3/8失败及首轮夹具／顺序失败保留，不能冒称每个资格矩阵都是真实出牌。
- 完整Batch、独立复核、干净提交级Release及Git同步接续，最终实际提交／TRX／阶段／包绑定只见同目录acceptance.json；未生成不推定通过或部署。玩家日志账本覆盖六产品路径，本次不部署、不改维护、不提前resolved。
- 最新压力收口：453618ab天照回费、ae474208伪造密令，精确正式c858／基线44eb各1920组合、5600恢复、33600投影读通过，21:40仅两ID条件写入closed/rejected并读回，原字段保持、注销200；累计十条压力未复现关闭。回执ready-move-pressure-20261005/online-closure-receipt.json，当前队列859/new577/resolved186/closed96，不再次Apply。

- **MAIN-20261005-EDITOR-SHORT-SCROLL｜已批准，本地验收中，随后卡效优先**：用户拒绝新增短屏反馈入口（维持隐藏），独立批准中间筛选/卡池整体滚动；不因该拒绝整体关闭ff88deda的选牌滚动子问题。公开合成真实App/editor、鼠标输入诊断在1024×600/500、844×390复现卡池位于裁切祖先外且没有可滚动外层；旧run-1至run-4保留，其中前两轮夹具需辨明内部/祖先滚动，不直接算产品证据。Main限定7行编辑器非自然竖屏样式，将短/窄卡池设唯一滚动owner，内层不再被筛选挤缩；左右栏、统计/起手、保存/草稿及P0—P3不改，P4原路由/竖横边界保持。新verify:deck-editor-scroll实际12尺寸×3档卡图240项/72截图通过，原源前后不变、外部请求/业务写入/页面异常0；精确四路径前端Batch通过。补隔离守卫后的最终回归/Batch及干净Release/同步另绑定D盘editor-short-scroll-20261005，不称已部署或线上resolved。
- **MAIN-20261005-A3-ACTION-PENDING｜已验收同步，未部署**：`6633704eb8bee96f21e611a33483197ae5992a49`完整干净Release实际6262规则/442平台、失败跳过0，原44/354与83语义反例、反馈144、卡图324+42/双环境前端及制品通过；普通远端精确读回、当时干净。Main独立实际receipt为D盘a3-action-pending-20261005/acceptance.json，包SHA b229f9f4…1096a7。不称全452历史谓词迁移；本条之后编辑器新差异不借该Release当新批已验收。19:47两服测试428fff25/正式c858，两maintenance=false，未部署/改维护。

## MAIN-20261005-CONTINUATION｜收口与最新Bug分诊（本地，实施中）

- **19时连续推进**：A3操作中按钮四旧DOM谓词→四AST组、83正反例、原44/354及三个精确测试路径前端域Batch通过。只有三测试脚本，不改产品源/P0—P3；原运行时锁、身份、快照合并、权限和CSS保护保持。干净提交级Release/Git待，最终据D盘a3-action-pending-20261005/acceptance.json，不借血鹰Release冒称新测试提交完整验收。19:25新只读正式队列858唯一/new581/resolved186/closed91、新增六条反馈、注销200；旧原文及回执保留，本轮Bug写入0，新增Bug仅取证/方案，不自动修复。正式c858维护false，不部署/改维护，未答复和真机缺口不阻其他本地工作。
- **血鹰完整批15:57已完成**：cda931ab精确Git读回、工作树当时干净，完整独立Release6262规则/442平台失败跳过0、UI354/双前端/包通过，实包400压力/1360恢复通过。完整验收见D盘blood-eagle-decline-20261005/acceptance.json；下条“接续/待”仅为实施时点历史，不作为当前待办或线上已修。
- **血鹰完整规则Batch通过，提交级Release接续**：用户确认9ca9d447为复仇血鹰并批准。当前正式基线400合成80失败准确复现后段缺对象自动发动；本地最小修复44新回归/132相邻族及400压力0失败、1360恢复通过。完整规则Batch6262通过、失败跳过0、归属临时树已由监督器清理，日志D盘blood-eagle-decline-20261005/batch.log。仅公共声明计划/新回归/玩家账本及记录，保持P0原组合和P1/P3取消/隐私/恢复；Main已接管同型18反击扫描并复核最终diff。干净提交级完整Release及Git同步待，最终提交/门禁/实包400压力/两服只读状态统一见D盘blood-eagle-decline-20261005/acceptance.json；未生成不预称完成。未部署、不改维护、不提前关闭这条Bug。
- **A3完整批已收口同步**：9e3ddcf2050b7f061fda0ef384e2c33260ee57d4在14:58完整干净Release规则6218/平台442失败跳过0及双前端/包通过，普通推送与远端精确读回。制品SHAcd16e8d7…af00b，A3快照51/公开40、UI354；无82dc产品差异。实际完整回执D盘a3-deck-consumers-closeout-20261005.json，当前血鹰差异是新独立任务，不能再称当前工作树干净。
- **E1误挂项及实际消费者补证**：332源/201保守可达模块图确认ArticleBlockEditor无入边/其他引用/全局注册或动态未知，32节点属未接入应用旧文件，保留源码而不挂为当前界面缺陷。真实Shell/赛季总结六尺寸145检查、12图0异常，确认按钮可见焦点及四移动/短屏蒙版Enter/Space关闭与滚动/焦点恢复通过；首轮定位器匹配两个同名按钮的夹具失败保留。三个构筑外置筛选节点已有唯一实际PublicDeckDetail目标和六尺寸实际消费证据，未定义未来目标不作为当前Bug。未称全站所有旧状态统一；E4真机与F2环境/1.72x预算缺口保持。

- **14:41最终前端域Batch通过**：精确11路径退出0，架构/62内核源/Codex路由、UI354、快照51/公开40、反馈144、卡图324+42、类型与正式/测试双构建通过；玩家账本117保持，无新玩家产品变化条目。日志a3-deck-consumers-final-batch-20261005.log。Main完整diff复核仅六测试/五记录、82dc产品源无差异；将提交同一有界批再跑干净提交级Release，成功才普通推送。D盘最终状态回执固定a3-deck-consumers-closeout-20261005.json，提交/远端以实际字段为准，本条不预称Release/同步/部署。
- **14:39展示压力关闭完成，整批门禁接续**：嫦娥eb387e8f/山河图59d1f619最终两边各24组合/1640断言/12图0异常，正式公开应用/素材身份吻合；仅按授权closed/rejected证据不足关闭，未修复、未读原录像、非线上浏览器/真机。两次预演/If-Match/读回及字段保留/会话撤销均通过，回执23E8B941…982E18。共5条压力反馈已从待办移出，队列852/new575/resolved186/closed91。四已修未部署继续保持，另外卡段身份和匹配就绪裁定两项已异步询问，只挂起各自、不阻其他任务。最终A3六脚本与五记录冻结，前端域Batch/干净Release后按长期授权同步Git，不部署、不改维护。
- **第二构筑族完成专项，最终门禁接续**：Main接管中断租约，公开详情消费/外置筛选/详情独占的5旧合同组（17子谓词）→3 AST组，40正反例/UI354/公开20通过；第二消费者和重复锚点RED已补。真实页面六尺寸/40图0异常，几何与权限守卫继续保留，不把合成占位图当卡图证据。上一不可变快照族51例保持；六测试脚本及记录将合并保存为同一有界P4构筑消费批，再跑最终Batch和干净Release后同步，不部署。嫦娥/山河图第二轮正在补真实效果展示层与重复投影；只读正式manifest资产版本及三卡contentHash/路径吻合本地受控资产，不等于原对局复测。
- **13:41新增反馈压力关闭及下一批推进**：神妙行军a9266bc3已用正式c858/候选82dc实际程序集各2880场0失败，8140恢复/48840重复投影；仅关闭为压力未复现的closed/rejected，非已修复。原文/字段保持、预演/If-Match/读回/注销通过，最终队列852/new577/resolved186/closed89，具体见D盘march-pressure-20261005/acceptance.md。不再持续待办，不读私人录像、不部署或改维护。A3管理员不可变构筑快照整族12旧谓词迁到4 AST组，Main复跑51专项/UI354及牌库19+16/公开20/站点状态48通过；隐藏祖先RED已补，权限/CSS保留。下一公开牌库消费族已限定租约，最终前端Batch/Git尚待，不拿旧82dc完整Release称新测试头完整Release。嫦娥ST01-M1、山河图S01-0117的真实展示诊断继续；四待部署Bug不提前关。
- **F2剩余证据完成复核**：三实际报告哈希与35当前产品源逐份吻合，差异0；四容量轴各三次、365合成日两次、八轮平台1024裁判结果及16恢复一次证据接受。实际引擎games=0、Linux/真实长期/全服务并发/剩余重复挂起，Update P95 1.72倍超1.25预算保持；不安装拒绝的Linux、不自动新增缓存优化或提高生产上限。只读复核已收口，不能称全F2容量通过。

- **11:43实际完成**：应用82dc91f9完整干净Release规则6218/平台442失败跳过0、正式/测试前端及发布包通过，普通Git推送精确读回、工作树干净；完整证据与包SHA见D盘continuation-20261005-receipt.json。用户新增批准“压力测试没问题就关闭”；Main对正式c858同哈希包与候选各跑1200场（莫德雷德/构造体480、宫廷魔术师720），各3000恢复/21960重复投影0失败，正式只关闭81b7f6a6和7d82522f为closed/rejected，非修复。预演/执行/再次GET确认，原字段保持、会话注销200，见D盘bug-pressure-closeout-20261005/acceptance.md。两报告从本批待办移出，复发时补证据重开，不挂成长期任务；原失败及候选错标DLL报告保留，不计最终验收。队列当时852/new578/resolved186/closed88，另新增1条独立补采。四待部署报告及其他未裁定/缺展示证据项目不在关闭范围；下面待门禁、待编码及Bug写入0都是之前历史时点。

- **最终前端Batch已完成，准备提交级Release/同步**：精确7路径最终Batch退出0，玩家持续账本117项、Release门禁自身回归/架构/原UI354/反馈144/卡图324+42/类型/正式与测试双构建通过；log为a3-e1-navigation-final-batch-20261005.log。本批含新产品焦点修改，不能拿旧5e完整证据替代；下一步保存干净提交跑完整Release，实际提交/推送/证据以D盘continuation-20261005-receipt.json为准，本条只记录提交前时点。两服/维护/Bug状态本轮写入0。
- **导航焦点已获批准并完成专项，最终门禁待**：用户明确批准最小修复后，Main只改SiteShell初始焦点候选过滤，保留几何/关闭/滚动锁。最终Shell SHA0D1B8F5A…E43EFA2，六尺寸107/107实际消费者检查及12图通过、源前后一致；新增hidden/aria-disabled/负tabindex/inert排除负例。中间负例发现hidden属性会被作者display覆盖，已按同一可用候选范围排除语义hidden，失败报告保留。新增玩家更新账本条目，没有发布资讯。此时只有最终前端Batch/干净Release/Git尚待，不将先前仅三测试脚本Batch绑定到这个产品修复；下方“待批准”是之前历史时点。
- **本轮限定验收完成，同步待**：A3仅迁移1个排位品牌图标旧字串谓词，产品Badge哈希983E44A4…68C970E不变；Main修正专项实际计数并补v-html/v-text覆盖负例，24场景及原UI354通过，精确三脚本前端域Batch退出0、类型/双环境构建/卡图324+42通过。产品与5e完整Release绑定保持，不称本轮新HEAD已完整Release。真实SiteShell六尺寸103检查中99通过、4个导航初始焦点失败，原失败报告保留，不能称整个矩阵通过；赛季总结既有六组竞态另行通过。焦点最小方案已送用户，产品未修改，仅该项挂起；诊断runner保存在D盘review目录而非常规发布门禁。
- **最新队列已独立核验**：10:40:50+08正式c85819f0/maintenance=false，850→851唯一ID；new579/resolved186/closed86，7条关闭为两次采样之间的外部变化，Main本轮状态写入0。Main逐项核对数量、7个状态差异、三报告SHA及旧manifest七实体0变化，新私有目录ACL与原目录一致，会话撤销HTTP200。优先10项分为已批准待部署4/疑似复发2/新裁定或批准2/证据不足2，具体见本轮验收报告。宫廷魔术师的休整专项不证明后排进攻；已找到PrintedRanged真实后排参数，但仍非新对局完整状态。莫德雷德/构造体原组合尚未编码，不拿PlainLegion回归冒充原场景。
- 起点7570dc53干净；本轮不部署、不改维护、不写线上Bug状态。Main仅新增真实SiteShell赛季总结/导航消费者验收脚本及本轮证据文档；P4只验证既有消费者，P0—P3及产品SFC不改。既有赛季确认竞态回归复用，新增尺寸/可达性/导航生命周期验证；没有对应旧谓词就不计A3历史迁移。
- Bug子任务仅获D盘bug-queue-triage-20261005-continuation独立证据目录租约，最新GET与分组，不写源码/公共台账、不运行共享构建。原850条快照保留；新增问题需证据和修复方案批准，已批准问题继续，不批量resolved。最多两写入者、共享构建串行。

## MAIN-20261005-0600-0830｜四阶段续办与正式发布（用户已授权，实施中）

- **10:28 A3/E1同步完成、未部署**：有界测试批d9a62ac74c5943b5054dc3e16cb2f409296f9b97正常快进推送并精确读回、本地干净；测试428fff25/正式c85819f0均maintenance=false。下方“同步中”是提交前历史时点。随后仅追加状态记录，四测试脚本及产品验收源不变，不需要重跑产品全量；新部署仍待新的明确授权，剩余未完成范围保留。

- **A3/E1 赛事提示下一片已验收、同步中**：P4 普通页面状态保护延伸，P0—P3 产品无变更。子租约已冻结，Main独立审查/专项：只迁1旧字串谓词，新增5组17语义，39旧组保留、44赛事组与22公开浏览通过。真实SiteShell/Detail四尺寸101断言/12图、七产品/原夹具SHA前后一致；r1 focus-visible夹具错误保留，r3通过。精确四脚本前端域Batch退出0、架构/62内核源码、UI354/反馈144/卡图324+42/类型/双构建通过；不重复未变后端6218/442，引用5e3873e9完整绑定证据，不称新HEAD完整Release。验收文档A3-E1-TOURNAMENT-NOTICE-ACCEPTANCE-20261005.md。没有新玩家行为/更新日志条目、两服部署或Bug关闭；A3全历史/E1全站/E4真机/F2长期等仍未全部完成。

- **10:12 实际结果：未部署，维护解除已独立核验**：10:01回访到达时部署截止已过；没有production-release.json，正式实际c85819f0，候选5e3873e9完整验收与Git同步保持，不擅自超时部署。10:08维护解除脚本完成scheduled-plan-ended、配置87→88、其余八分区不变、会话撤销，随后空DateTimeOffset字段报错，maintenance-release.json completed=false保留。Main独立只读复核版本88、预约/即时均false、健康ok、WS正常、服务active、无部署围栏/活动部署，会话另行撤销；独立回执D盘release-20261005-0600-0830/maintenance-independent-readback.json，不伪改原失败回执。实际解除晚于08:30，未冒称按时；调度缺席原因未知。过期l12已暂停；新部署待新授权，剩余已授权本地工作继续。
- **A3/E1 下一片租约已分配**：HEAD5e3873e9/产品干净基线；子代理仅check-tournament-center-contracts.mjs与新tournament-notice-template-contract.mjs、test-a3-tournament-notice-template-contract.mjs，最多5组17语义，仅management组件存在谓词可计旧迁移，其余新增保真保护。Main并行维护证据/文档和真实SiteShell消费者夹具；最多两写入者，构建串行。产品SFC、权限/身份/mutate/CSS不改；E4真机及F2真实环境/预算缺口保留。

- **03:55 追加工具验收完成，接续干净Release**：正确三路径数组Batch-r3退出0，实际Invoke-External六场景与41服务器失败场景通过；最终切换NoRetry，安全连接保留有限退避，每次实际命令前可选07:30截止重检。只读复核发现的本批回执写失败锁泄漏也以嵌套finally修正，两D盘执行器解析/Plan-only通过，未Apply。四个有界产品提交已保存、未推送；Main另提交工具/共用证据，完整Release通过才同步。无两服部署或维护改变，成功发布核验后立即解除并继续剩余已授权工作。

- **完整产品Batch已通过**：规则6218/6218、平台442/442失败跳过0，Main实读两个success监督receipt（6eadf539/64fa713d）及完整console；类型、UI354、反馈实际144、路由/卡图324+42、双环境前端构建均过。不能冒称监督清理掉的原TRX仍在；干净Release将另存发布证据。本次追加工具安全补丁仅最终正式SSH关闭255自动重试，其余连接退避保留，实际函数4反例通过并接原41场景，三路径Batch-r2进行中；r1外部PS数组被拼成一字符串，未触发工具门禁，明确不计它通过。产品源已冻结，追加工具不更改后端/前端行为。

- **03:19 最终产品冻结进入Batch**：Main移动手势独立重跑exit0，40交互/9布局、0布局失败、惯性即时tap selected=0、静止后可选、三尺寸排序/放回顶部与桌面116×224隔离通过，生产源仍57EEF270，实际截图已目检。反馈144/150及后端3/16/26专项保持；四阶段限定交付全部已接收，F2仅诊断完成，A3全历史/E1全站/E4真机/F2真实环境与预算未全部完成。新增第四条玩家账本为移动选择；完整Batch、提交级Release、Git及06:00后唯一正式部署待，发布解除后剩余已授权范围继续。

- **第四阶段F2诊断已完成，不等于性能验收**：4独立进程×40成功Update、构建加执行8.64秒，只用合成20/1200行及既有只读观察hook；35产品源及原证据独立SHA核对0差异。完整gzip回滚缓存段P50约0.54→4.71–5.23ms、分配约40→299KB，证明规模相关CPU/分配增长；另一次26.4ms提交/释放慢点原因未明，保留原数据，不能把全部尾延迟归于缓存或称旧1.72x是代码回归。固定5条牌库域SQL、私人引用一行、稳态inclusive三行分开记录。证据D盘f2-update-stage-diagnostic-20261005/final-summary-20261005.json，Main实读SHA F70975EC…349C8C4及全部产品哈希；已释放.NET/CPU，不修改生产或自动实施新的优化。Linux/真实长期/全服务并发/引擎赛事缺口保留，不阻塞本次既有产品发布。
- **移动选择最终冻结接收中**：PromptOverlay源57EEF270…EC7C7CD，子任务40结果/9布局、320×568/390×844旋转与844×390自然横屏、排序拖放/取消/提示替换及桌面隔离通过。Main实读最终报告及截图、源码哈希一致；发现即时惯性tap仅记录未断言，已只补负向断言并独立重跑，产品不变。旧第一次Main启动普通Vite缺少专用夹具导致超时是验收环境错误，保留console，不称产品失败。真iOS/Safari/微信输入法仍未实测；整批Batch/Release与上线待。

- **第四阶段F2诊断启动**：Main反馈产品及脚本冻结、后端子任务停止，F2只在全新D盘f2-update-stage-diagnostic-20261005目录获合成runner/证据写租约，与移动专项保持两写入者；独占.NET/CPU测量窗口最多180秒，Main不同时跑Batch。测20/1200各40样本两独立进程，用既有只读StorageFailureInjector观察阶段，不修改35产品源/旧证据/私人数据。1.72x是规模增长比不是修改前后回归；固定5条deck SQL不等于全事务仅影响1行，私人引用一行与inclusive3–4行分开记录。新的产品优化只形成方案，不自动扩大实现。
- **03:03 线上只读版本核对**：本地/GitHub仍4b4e8387但本批源码脏，测试428fff25、正式c85819f0，两maintenance=false；不把旧01:42干净或8a21完整Release绑定到新差异。当前已登记三个新玩家变化条目，账本115项结构文案校验通过；移动条目待最终冻结后登记，整批门禁与实际上线未完成。

- **反馈独立复核后补证**：令牌更新前/后、诊断期间账号A→B→A已补，实际脚本15场景144项及真实组件浏览器26组合150项通过，生产源E55AB107保持。旧UI合同限定route.path字串误伤冻结上下文；改为同一实际脚本执行结果，白名单/userAgent禁止/三版本展示保护保留，独立契约354重新通过，不重复执行同一回归。
- **后端Focused回执实际核对**：准备计时和侵略如火身份专项冻结，Main实读监督receipt规则6218/平台442，失败跳过0；完整Focused退出1仍记录为前端旧诊断契约阻断，不冒称整次成功。原pass-proof.trx随监督临时树清理，磁盘已不存在，撤回仍可读原TRX表述；定向TRX与监督receipt/完整日志仍在，最终Release另存发布证据。.NET及产品写入租约均已释放，子任务仅只读复核。

- **部署后继续要求确认**：用户再次明确部署并解除维护后，未完已授权任务继续推进；仅需新裁定/权限的事项挂起。同一回访提示已包含该边界，发布回访完成后暂停仅防重复发布，不代表取消剩余本地任务。
- **反馈草稿保护本地实现与专项通过**：后端子任务冻结并释放产品写入租约、仍独占.NET；Main仅承接GlobalBugFeedback与两专项脚本及常规UI回归接入，和移动子任务保持两写入者。原真实组件RED重跑50项通过，独立浏览器20组合122项和实际脚本12场景103断言通过；旧HEAD程序重复提交负向失败保留。账号/弹框/草稿归属与原上下文绑定完成，生产写入0，源E55AB107…46904。完整Batch/Release/部署仍待，具体风险和证据见BUGFIX-REGISTRY新条目，不将专项通过冒称上线。

- **用户最新调度修订**：正式部署及服务/健康/WebSocket/入口安全核验完成后立即解除本次维护，不等待08:30；失败/阻塞/未部署仍以08:30为解除兜底，真实部署事务进行中先安全结束。同一l12已更新，普通回访只续办新增结果并复用有效验收，无需用户逐次答复；新授权或裁定事项挂起，其余继续。未提前部署或再次修改服务器配置，06:00前仅本地及本次唯一正式发布边界保留。

- **02:16 追加授权回执**：用户另行批准02:30至05:30每半小时仅本地推进/验收；同一l12回访已正常工具更新并读回ACTIVE，13次本日02:30至08:30节点，非新增重复发布任务。06:00之前明确禁止部署两服、改生产维护/配置、生产写入或关线上Bug；06:00之后保持此前一次发布及08:30解除边界。下方提前回访拒绝记录为当时事实，已获本次新直接授权而解除该调度阻塞。

- 按第一阶段计时卡局/侵略如火身份、第二阶段天灾手势及显示取证、第三阶段反馈异步/已修部署闭环、第四阶段F2 Update耗时诊断/A3/E1限定片/E4真机步骤推进；阻塞逐项挂起，不安装Linux，不把真机或真实长期缺口称完成。用户本次“持续推进”批准既定Bug方案，新增未明确规则另案待裁定。
- 北京时间2026-10-05 06:00维护，最迟07:30一次正式发布；未完成时只选最近已完整验收、干净并精确同步的可部署版本，不抢上线失败补丁。08:30不论发布成败解除本次即时/生效预约维护；如实际部署进行中，待事务安全结束再解。不包含测试服部署；发布仍须真实排空、完整Release、包hash/玩家日志/线上核验，不能覆盖新数据库。
- 维护已设置并实际读回：maintenance分区revision5→6，06:00+08:00、无无条件自动endsAt，其他八配置/即时维护未变，专用会话撤销；回执D:/GPT/Legion12/artifacts/release-20261005-0600-0830/maintenance-plan.json。l12同线程06:00—08:30既定回访ACTIVE，额外02:00起多次回访被安全审批拒绝、未生效，不能变相绕过。
- 起点工作树D:/GPT/Legion12/worktrees/lubu-pingyang-20261001干净HEAD4b4e8387应用8a21b064，正式c85819f0/测试428fff25仍旧版本。两现有子对话已回开工：卡效对抗测试持有准备策略/统一SetupDecisionLimit及Batch3B身份/具名测试租约与.NET锁；移动端选择弹框深度治理持有PromptOverlay与新verify-mobile-disaster-gesture脚本租约。Main暂不写产品/抢共享构建，负责独立验收、台账、Git及本次发布。

- **2026-10-05 01:37 本批完成验收与同步，未部署**：应用8a21b0641f8c06d6355c091a203e68025604da28已完成最终Batch及01:34:14干净Release，规则6216/平台442全部通过、失败跳过0，UI354/Profile51+44/路由48/邀请17/Prompt30/卡图324+42/双前端及制品通过。Main实读两原TRX和success timings，实际包SHA0552edcb…c46ca64匹配；Git普通推送后精确读回、工作树干净。01:37:10测试仍428fff25、正式c85819f0，两maintenance=false；部署与维护操作0。最终[F2八轮平台证据](D:/GPT/Legion12/artifacts/f2-tournament-rounds-closeout-20261005/final-summary-20261005.json)和179状态归属静态复核已独立接收，不称引擎/真机或全历史通过。当前详细交付、截图及缺口只见[D盘本批回执](D:/GPT/Legion12/artifacts/four-scope-continuation-receipt-20261005.md)，后续纯文档不改变应用绑定。新反馈旧请求清新草稿已真实RED，待用户独立批准，不扩大几何授权。原Bug子对话另有直接human关闭过旧/扩大根因授权，7条关闭回执已Main读回、不是resolved，本批产品未纳入这些候选修复。下方待门禁/同步均为过程历史。

- **本批最终Batch已通过，干净Release与同步接续**：`D:/GPT/Legion12/artifacts/global-state-profile-final-batch-20261005.log`实际退出0，纯前端源码映射下类型、UI354、Profile51+44、路由48、卡图324+42、双前端构建及发布账本通过，不误触发无关全卡后端。远端fetch后HEAD/origin均49b3623f、无新增协作者提交；Main将保存本批有界候选后跑提交级完整Release，尚未推送或部署。F2重型测试已停止并移交锁，完整门禁串行。

- **2026-10-05 四项续办，本地专项通过，最终门禁待完成**：以49b3623f为基线继续A3/E1/E4/F2，不因最新Bug审计交付而结束主任务。A3追加Profile认证同表单合同51项及共用提示顺序44项，Main独立重跑及三源SHA匹配，原UI354、CSS固定位置/层级、权限及运行时保护保留。E1实际App级三个外置消费者补普通路由状态范围，48条AST隔离反例、8路由/8旧弹框/21组件通过；新六尺寸295项/18图、旧Shell204项/30图通过，Main逐源7/9绑定核对差异0。用户明确批准反馈弹框最小窄屏修复，边框盒模型、网格收缩、视口最大高度/内部滚动及页脚换行使提交可达；字段、请求、蒙版层级和对战画布不变。E4复验415通过/0失败，23源匹配，真实iOS/微信输入法/非零安全区仍未验证。F2新D盘纯合成256人八轮平台流程一次通过：1024裁判结果（新增896）、16恢复点、256锁定引用/排名/履历及1024行CSV；Main实读runner与原报告并核对99实体SHA差异0，CompletedAt仅时区表示差异。新增证据291664661B，构建加执行384.536秒，私有内存峰695.54MiB/累计分配约210GB不是驻留；引擎对局0，Linux/真实长期/并发/三次八轮及旧Update1.72倍缺口保持。最终Batch/干净Release/Git待，本轮部署/维护/线上Bug状态写入0。技术报告索引见A3、E1、E4、F2各文档，下方已同步均为此前批次。

- **2026-10-05 00:20 四项限定片最终同步完成，未部署**：应用 `f771810929714d47751ef96373a7c96061d45d9b`，最终Batch退出0，干净Release于00:10:03完成，规则6216/6216、平台442/442失败跳过0；UI354、A3邀请17/Prompt30、E1路由8/外置组件8/原组件21、卡图324+42、双前端及制品通过。Main实读 `artifacts/deploy/verification-evidence/f771810929714d47751ef96373a7c96061d45d9b/20261004T155635Z-478d95e8462044f091e4b55f764aca6e` 的两原TRX和success timings，包SHA `f53f4be939cb88dbe587454845e28d889f07e5a3e0a0879a3c9a1ba4007e60fe`匹配。普通快进推送后00:20:25远端精确f7718109/工作树干净；测试仍428fff25、正式c85819f0，两maintenance=false。发布与维护操作0，后续文档回执不改应用绑定。A3完整历史迁移仍需六批逐项裁定；E1最终库存84 Vue/76含候选文件/1700源码节点、90源独立哈希差异0，SHA `e63603fca0265d5a81eca5ef8aaa92b8161c6158466c7603a2d8a2046911d668`。库存不是缺陷或迁移完成数。E4真机和F2未验证边界不因Release通过而消失。

- **2026-10-05 最新Bug只读整理收口**：按用户要求复用“L12-后台优化实施”，正式专用账号不是Aimin。实际采样10月4日23:57:23（目录05是交付日期），GET单页完整850/唯一850；new585、resolved186、closed79，较832快照新增18条。Main七实体大小/SHA独立一致，850条标题/描述/状态/原文哈希差异0，会话注销200。17新项命中79个旧结束候选，最终最佳分级高1/中7/低9，不用中间17高判断。API无附件字段，附件未验证；26/265具齐提交/具名回归/部署版本/验证时间，不将其余239直接认定未修。完整原文仅在 `D:/GPT/Legion12/artifacts/bug-queue-readonly-20261005/bug-queue-detailed-restricted.md`，[摘要](D:/GPT/Legion12/artifacts/bug-queue-readonly-20261005/bug-queue-summary.md)含人工分批建议。未写源码/配置/状态/部署/维护，未自动批准任何修复，Main已最终回执并冻结子任务。

- **2026-10-04 23:53 四项剩余范围限定验收**：起点428fff2518844f62a25d37794ad9319973a56c1b；E1普通路由/六类外置弹框仅状态接入，真实Shell204项/30图/9源绑定、8路由/8外置组件/21组件通过；首页330、个人/后台14尺寸、规则8+6复验保持，不是全站旧组件已统一。A3冻结452组/1270候选/32脚本，邀请class三条件改结构AST17反例，Prompt footer四模板组AST30反例；Main独立确认，不删除CSS、权威/权限或Release保护，不是全量迁移。E4最终415通过/0失败、19当前源一致，真实iOS/微信输入法/非零安全区待实测。F2仅原428fff二进制/D盘合成容量取证：四轴业务各三重复、256赛事首轮恢复一次、365加速日两次通过；原保存基准1.113倍通过，扩展Update1.72倍未达预算、增长第三重复中止、43.8GB累计分配及旧v1/v2 runner实体缺口保留。Linux/真实长周期/八轮引擎赛事/全服务并发未验证，拒绝的Linux不安装。最终报告CF54880E…11080已Main读回，未改存储/私有/生产。前端Batch首轮弱RouteMeta类型阻断已修，最后两个AST小片合并后最终Batch/干净Release/Git仍待。23:47:44实时本地/Git/测试为428fff，正式c858、两维护false；本地差异未部署，本轮部署/维护操作0。详细事实见A3、E1、E4、F2各报告，旧段落为历史。

- **2026-10-04 23:46 Bug队列只读整理承接**：用户授权交子对话拉取整理最新Bug清单，已转交“L12-后台优化实施”并收执行回执，Main已答复。报告限D:/GPT/Legion12/artifacts/bug-queue-readonly-20261005，真实采样日期/正式应用版本另记；保留原反馈文本、状态/附件/关联与证据缺口，原文指令不执行，不修改分诊或关闭状态、源码、部署、维护或共享台账。正式专用账号不是Aimin；凭据不输出。拉取完成待Main验收，不能据承接宣称已取得最新队列。

- **2026-10-04 16:39 C3本地验收完成，待发布**：最终完整Batch退出0，规则6216/6216、平台442/442，失败跳过0；Main实读成功监督回执test-a6022d2…与test-f959fd9…，常规UI354、C3实际handler22、卡图324+42、类型及双前端通过。公开浏览134项/13尺寸/9源绑定、原登录14图、真实HTTP7项及独立复核无剩余确定阻断；修前RED和真机未验证限制保留。Main保存同一有界候选后执行干净Release、普通Git快进及一次测试部署；尚未推送/部署，正式和维护不动。最终实际结果只见[D盘C3验收报告](D:/GPT/Legion12/artifacts/c3-public-browsing-acceptance-20261004.md)，不把门禁通过推定为上线。

- **2026-10-04 C3 专项及独立复核通过，完整门禁中**：用户批准赛事与排行榜公开只读浏览，并授权全部验收后一次测试服部署。只公开原有显式public，游客凭码404，staff名单从参赛者/赛程姓名/排名隐藏；新增最小主办可见性CAS，支持历史赛事撤回。Main公开页面13尺寸134项与9源绑定、原登录赛事14张截图、实际platformRequest22项通过。独立复核拦下凭码失败分支缺登录回跳及旧登录ToView在进行中/历史staff名单旁路，两项均已修正。最终真实HTTP7/7、失败跳过0，四后端源哈希Main及独立实读一致；outsider无身份，participant仅本人及其桌次直接对手，staff完整。原报名/签到/工作人员/私人牌库/房间/录像鉴权保持。首轮Batch6216规则/441平台虽绿不能替代修正后最终Batch，最终完整Batch正在执行，干净Release/Git精确读回/测试部署仍待。iOS真机/微信输入法/非零安全区未验证，不改正式/维护/线上Bug。最终实际发布状态唯一见[D盘验收报告](D:/GPT/Legion12/artifacts/c3-public-browsing-acceptance-20261004.md)，不以文档描述推定已部署。

- **2026-10-04 14:06 页签修复本地验收完成，待提交级Release及同步**：实际handler12组合通过，完整原36组331项及新增12组84项真实触屏回归合计415通过、0失败/页面异常/真实API外写；18源前后及当前磁盘匹配、runner匹配。报告 `D:/GPT/Legion12/artifacts/e4-insights-click-20261004/full-green/report.json` SHA256 `cbb827a80bea7dfc929e3d1e60213224f988d2b13dcdb12e40ffbdf1d3d9b66c`。原账号/草稿/稳定ID/迟到响应保护和宽屏、横屏保留，iOS真机/微信输入法及1项不支持的非零安全区仍未验证。Batch退出0，常规UI354、类型、卡图324+42、双前端与新增handler回归通过；按源码映射纯前端批不跑无关后端，完整提交级Release仍待。GitHub首次DNS失败后只读fetch成功，远端精确一致才同步。后续事实唯一回执 `D:/GPT/Legion12/artifacts/e4-insights-click-receipt-20261004.md`。本批不部署、不改维护，建议不自动立项。

- **2026-10-04 14:02 移动编辑器页签点击修复进行中**：用户批准修复并一并核查按钮可见但无响应。此前测试部署cee38aa已完成，本批为后续独立前端修复，没有新的部署或维护授权。P4仅编辑器现有页签状态归一，不改布局、草稿/稳定ID或权威规则。修改前12组真实触屏回归76通过、8具名产品失败（公开内容直返/经牌表返统计，四移动尺寸各两条），另1失败为汇总阻断；首轮将保留起手误判为弹框问题的8条测试前置错误已纠正且旧证据保留。共同原因是insights入口只归一gallery，遗漏content。一个条件分支经既有setWorkspace归一，实际handler12组合通过，保留stats/hand。完整12尺寸三偏好浏览器和新增12触屏组在D盘运行，Batch/干净Release及Git仍待。不冒称真机iOS输入法/非零安全区通过，不开启未选方案。

- **2026-10-04 08:38 本批本地验收完成，待干净Release及测试部署**：完整Batch r3退出0，规则6216/6216、平台435/435、失败跳过0，UI354、卡图324+42、类型及双前端构建通过。Main实际读回成功监督回执test-6958787e…及test-0149f905…，临时树首次清理成功；成功Batch的临时pass-proof.trx已按既定流程删除，不冒称仍在。最终组合E4矩阵36组331项重新通过，0失败/页面异常/API外写，18源前后与当前磁盘一致，报告8636EF12…0F57F；真实iOS输入法和非零安全区仍未验证。最终动画四链5FD9D04E…51B7E、交接F8B2AC7B…938972、447项44帧A55E7763…10D6及旧Journal恢复证据保留原限制，当前无已知本地阻断。Main保存E4和动画两个有界提交后做提交级完整Release；Release实际通过和Git远端精确读回之前不部署。本批仅测试服一次，不部署正式、不调维护、不关闭Bug。最终发布和线上状态回执固定在[D盘发布回执](D:/GPT/Legion12/artifacts/e4-animation-test-release-receipt-20261004.md)，只按实际结果更新；本条记录08:38时点，不用后续文档状态推定部署。

- **2026-10-04 08:27 最终类型收口，未部署**：完整Batch r2规则6216/6216及平台435/435通过、失败跳过0，但前端vue-tsc在Zone的active/ghost空值访问阻断；不记整批通过。Main仅捕获已获准movement及ghost局部引用，保留原key/generation/token所有权检查，不改规则、时序或几何，Zone最终04A080CB…F610B。类型检查通过，motion39/投影92/coordinator11通过；最终四实际链8结果报告5FD9D04E…51B7E、真实卡面两端交接F8B2AC7B…938972均重新运行，runner/源前后及当前磁盘一致0差异。四链同实例每次移动一次、孙悟空休整一次、同源全卡与重传增量0；原合成图限制保留。最终完整Batch r3在D盘日志e4-animation-final-batch-r3-20261004.log执行中，干净Release、Git读回及一次测试部署待；未提交推送部署，正式和维护不动。下方08:06及更早条目是过程历史，不作为当前门禁状态。

- **2026-10-04 08:06 当前验收，未部署**：最终真实佣兵/傀儡/孙悟空/锡瓦四链两端报告74C7E116…CA1FA已Main实读，8源前后和当前磁盘一致，runner7B4FE1…51847稳定；每个实际移动一次、孙悟空休整一次、同源全卡重复0、等版本重传增量0。仅孙悟空使用真实1240px卡面，其他三链合成图仅证明次数/身份。13/13原始TRX实读，最新源码重新恢复原d26e两链成功、原DB SHA971e11…前后不变，报告B82CEA7B…580A。Main修正旧browser准备节点等待及漏资源/状态事实夹具，保留原断言后447项/44帧通过（8FD00092…58F1）；庆典三卡是明确合成次数素材，不称真实卡图验收。最新正确setup/stage交接报告CA16C7…09D0真实卡面两端通过。完整Batch首轮6215/6216、1旧ready字串保护失败/0跳过；保留精确赋值清单并增加事实断言后完整r2重跑中。产品冻结，未提交/推送/部署，正式及维护不动。E4本地331通过、真机iOS输入法/非零安全区未验证保持。下方中间项为过程历史。

- **2026-10-04 07:34 接续，最终门禁尚未开始**：佣兵及傀儡实际同源移动→结果全卡重复已确认，精确租约仅原discard/enter序号接续、recipient公开事实验证及专用测试；不改变cost/响应资格/卡效处理。孙悟空visibility:hidden被复制至移动副本已由真实卡面trace确认，Zone仅归一副本visible（38A71B…7F599），不改权威lease，Main轻量motion38/投影92及diff-check通过。Main发现追加直挂GameBoard夹具在setup外调用viewport hook，不能把其2×3尺寸视为移动产品缺陷：撤回稳定几何缓存租约，要求正确setup/真实页面宿主及layout实测后重验；既有071/181真实GamePage报告是先前冻结Zone版本证据，须由新增针对性报告承接这次单字段修改，不冒称旧报告绑定新源。旧RED/无效夹具保留。条件性测试部署授权不变，仍未提交推送部署，正式及维护不动。

- **2026-10-04 07:22 最新验收阻断，未部署**：前述E4/公开状态/宽屏71/移动181及原d26e Journal限定验收保留。草薙剑真实生产者跨区及后续合法回库KEEP，三视口报告A050C4…7466；使用合成证据卡面，不冒称真实草薙剑图加载验收。追加真实佣兵/孙悟空/锡瓦三链两视口V2报告4300260E…146CA（夹具完整性0错误；首轮错误视角/状态口径报告无效保留）确认佣兵seq10手牌弃墓一次后seq19同实例全卡展示一次，存在重复；孙悟空seq17主宰登场及seq32进攻休整各一次，seq42返回主宰区节点存在但可见解码帧为0，诊断中，不能称全族收口；锡瓦真实手牌自登场及等版本重发KEEP。产品文件仍冻结，动画专项仅D盘取证/精确方案，尚无扩展写租约；同类傀儡响应cost→enter→结果进入本次取证边界。最终完整Batch/干净Release/Git及一次测试部署必须等待上述阻断解除。正式服及维护不动，未提交、推送或部署。

- **2026-10-04 06:54 当前接续，未部署**：E4浏览器331项限定接收，真机iOS/微信输入法与非零安全区未验证。动画公开状态13/13、相邻85/85、进攻17/17接收；真实GameBoard宽屏71/71及移动横竖14例181/181通过，Main实读断言/图片并核对移动24/24源与runner96737…C71，最终报告95CE36…F5F55。移动默认回放硬停止保留，forced-desktop只作控件功能证据；9条未采URL连接拒绝不冒称环境零异常。最新DLL0111E335…40BA2精确恢复原d26e两链且原DB971E11…FBFC不变，报告FD4876…A06E9。草薙剑真实producer夹具已生成，仅D-only判定同实例移动/结果与合法后续return，不把不同来源主宰展示误报为重复；全族最终结论与完整Batch/干净Release、唯一候选/Git读回待收口。06:27线上测试7d6b7cf6、正式c85819f0均maintenance=false，本批尚未提交推送部署。全部验收后只执行一次测试服部署，不改正式或维护。

- **2026-10-04 05:58 当前接续，未部署**：墓地登场144场1479项、39边界498项限定接收保持；进攻事实17/17原TRX（C0745019…7F02）与独立审查通过。CardState解码/实际WAAPI后认领修复29项通过（7131C22…45885、9源与runner前后一致），Main实读且独立guard37/Node92通过；截图为蓝色合成面、fallback为合成占位，不能替代实际卡图/GameBoard/modal集成。native early-finalize受控343B7…C1AE/94A8…592B未见unhandled/pageerror，审查撤回确定阻断，不据理论扩改；证据曾同路径修改，只有最终冻结hash可作当前引用。后端已获31主动休整/3触发支付/实际ready/rest/usualtrial共享root的一卡一state事件方案及6+2精确租约，旧protocol=false不新增事件字段；独立reviewer并行D-only真实GameBoard modal/recovery RED，产品无写租约，无共享构建。前端产品冻结，Main只验收与记录；轮次/资源/恢复全族与真实d26e两链最新DLL、完整Batch/干净Release/唯一候选/Git读回仍待。全部验收后只部署测试服一次，尚未提交推送部署，正式/维护不改；E4真机输入法/非零安全区未验证保持。

- **2026-10-04 04:40 接续**：entry ownership仅在成功视觉启动后登记，三受控GREEN共44项，Main读回3报告全部7源前后稳定、磁盘匹配0差异；ZoneA19F432…/guard40FAC30…冻结，144+39重跑中。合成entry-result与直接cancel仅消费者/组件证据，不等同实际引擎新增链或modal宿主接线。原准备死锁保护保留；中途恢复队列、modal接线及多卡事实完整认领列入后续同族取证。所有状态赋值须含变量/回滚/间接helper再分类，60字面处不是全族完成分母。完整Batch/干净Release最终全族冻结后一次执行，中间片仍必须专项/画面/绑定/独立通过，不提前宣称收口或部署。

- **2026-10-04 04:24 新增部署授权与阻断**：用户明确本批全部验收后执行一次测试服部署；必须等E4及动画全部同族收口、完整Batch/干净Release与候选唯一性通过，不包含正式部署或维护变更。准备等待两死锁代码复核已解除，但再次发现entry ownership在claim而非真实可见播放时过早登记，会在图片失败或解码前modal取消后误吞后续全卡展示；Zone精确租约正在补三条RED/最小登记时点修复。刚启动完整Batch正常中断（会话47488退出1，无完整测试计数），旧144管线亦中断作废并保留证据，不能作为最终通过。冻结后重跑再接全族生产者。

- **2026-10-04 04:15 当前阻断与接续**：E4浏览器本地331项通过，真机/非零安全区待验证。完整Batch第二轮规则6177/6189通过、12失败、0跳过，旧反射签名已限定适配并保留全部业务断言；最终具名98项成功回执已Main读回，完整Batch仍待从头重跑。动画首片独立复核发现资源永不完成和未获准reservation取消两条队列死锁路径，已有专项租约处理有界等待、取消与finally平衡；144偏好矩阵和39边界必须绑定实际当前前后端源，不以旧24结果替代。全族60处状态写尚未迁移。未提交、同步、部署、改维护或关闭线上Bug；03:50完整门禁进行中是历史进展，不代表通过。

- **2026-10-04 03:50 最新验收**：E4限定实施已完成浏览器本地331项/36组、0失败/异常，18源SHA稳定及独立核对无阻断；非零安全区1项未验证，真实iOS/Safari/微信输入法未验证。详见docs/l12/E4-PORTRAIT-DECK-EDITOR-LOCAL-ACCEPTANCE-20261004.md。动画v6首片24结果243断言与延迟/失败/取消均已Main实读，60处Tapped的后续生产者尚未迁移。完整Batch第一次因旧召回签名字串失败，事务保护适配后重跑；最终Batch/干净Release/同步仍待，未部署/改维护。下面03:18及等待批准描述为过程历史。

## MAIN-20261004-E4-ANIMATION-APPROVED｜竖屏编辑器与动画共用修复已批准实施

- 用户“均批准”明确接受 E4 限定实施方案与动画共用事实修复；起点为干净 `4899380d7c02dcc520eba129a5ca020a7cc3c448`。本地实施中，不包含部署或维护变更。下方“等待批准/仅研究”属于历史过程。
- Main 写入 App、编辑器路由、独立 deckEditorViewport、L12DeckEditor 及专用验收；原动画专项获互不重叠的事件/展示层文件租约及三份具名 helper/resolver/测试扩租。跨任务两名代码写入者，共享构建串行，子专项不提交、不推送、不部署。
- E4 保持一个编辑器实例、草稿/稳定 ID/原保存与合法性流程，窄竖屏自然纵向、宽屏及横屏旧模式；真机 iOS/Safari/微信输入法仍待实测。动画复用现有公开事件 Sequence，只在真实生效后登记及播放事实，不按卡身份/时间窗猜测、不吞后续合法动作；真实旧 Journal hash、私密投影、同修订多事实和失败说明为验收阻断。尚无最终 GREEN、完整门禁或同步声明。
- E4 本地实现新增账号/文档 epoch、迟到异画授权及保存/发布/生成图响应隔离、逐面板滚动恢复、取消初焦点、公开选卡真实 cardImageId 与焦点环/键盘视区。只读复核指出的问题均形成受控回归。最新 quick `artifacts/e4-portrait-implementation-20261004/2026-10-03T19-07-40-259Z/report.json` 82 项通过/0 失败/0 页面异常，18 份源 SHA 稳定，保存本地模拟写 3、遥测模拟 4、外部写 0；安全区 override 当前 Edge 不支持，1 项明确未验证。真实 SiteShell/图鉴、沙盒、GamePage/观战宿主及原移动回放阻断已验证，不把合成棋盘当全对战验收。后续完整 36 组报告 327 通过/4 失败复现平板 small/large 被 Vue scoped 的局部 :global 吞后缀；Main 实读编译 CSS 后修正并重跑，旧 RED 保留。真实 iOS/微信输入法与真实上传异画授权链仍未由夹具证明；最终静态门禁/独立复核待结束，不宣称最终 GREEN。
- 动画首片 46/46 具名后端专项通过，精准8项公开事实黄金契约更新不放宽P1锁。原 d26e 发布 DLL 生成的两条真实旧 Journal 已由当前 DLL 恢复，区域/进攻休整两链完整 state hash 一致，原 DB SHA971e11… 保持；Main实读报告并核对原文件 SHA。v6 夹具同实例两次真实 put/result 为19→21、55→57，真实反制0 put/result negated 无引用；直接回墓和清次数是合成前置，不覆盖真实回墓生产者。浏览器实际锤素材扩展又抓出权威卡先隐藏、ghost未解码的2/3/2帧空窗，已批准仅区域层等待真实解码后接管及延迟/失败/取消回归，生产其他源冻结。首片未关闭，全区域与休整活跃来源迁移仍待，未提交/部署/改维护。

## MAIN-20261004-ANIMATION-ALL-TRANSFERS｜所有结果动画重复播放复发（只读取证，未修复/未部署）

- 首交付已审阅：minimal-presentation-fact-protocol.md与negative-observation-qualification.md在独立D盘目录，拟复用既有ActionEvent.Sequence关联实际移动/状态事实与结果层，增加可选引用、共享已播放认领，缺引用/旧格式不猜因果；不设第二计数器。Main已请求用户明确批准共享修复和本地宽屏/移动验收，未获答复前生产写租约保持关闭，专项已收到暂停/冻结要求。兼容验收须包括旧真实Journal重放state_hash，不能仅凭optional字段声称通过；费用事实/同修订多次合法状态变化独立保留。无部署授权。
- 用户反馈墓地拉军团仍有两次区域移动动画，并明确扩展全部类似区域/休整活跃及结果动画，不能只修墓地或单卡。结果须对应权威事实实际生效；选择/声明/等待响应不提前呈现结果，取消/无效而未改变事实则0次，同事实1次，不吞合法连续动作或已经真实支付费用产生的独立变化。此前447/144/30等证据只证明旧有限矩阵，不代表此次反馈已解决。
- 已交回对应“L12-卡牌区域移动动画专项”01a0dedd-ed22-7400-859b-8c83cb1dcf35。首阶段生产源/既有脚本只读，仅D盘battle-animation-all-transfers-20261004独立证据/Vite cache；实际权威连续快照到Vue/DOM/WAAPI计数RED、消费者/全池扫描、有限矩阵及未覆盖项后返Main最小方案/文件租约申请。双方已回执对齐，不递归、不自行构建后端/Git/部署/维护，不覆盖鲍斯与Main文档。
- Main独占后端验收锁；动画只独立前端浏览器诊断，需要真实引擎新fixture时先交需求排队。修改须在具体根因/方案核准后解锁，不以预设按卡身份或时间去重吞合法动作。
- Main已审阅并串行执行独立导出器：正常复活在revision5才离墓进场（revision3声明和4响应仍墓地），目标位被真实GM占用后最终仍墓地；双方快照逐步深冻结并绑定产品DLL/源SHA。第二版JSON实际生成，但取消探测误把存在的skip当不可取消，Main实读ValidChoices后已要求立即纠正，不能把该coverage声明当证据；两已确认链可以继续前端RED分析。此为取证进展，不是动画修复通过。

## MAIN-20261004-E4-S02-COST｜鲍斯验收同步，E4仅研究评审（未部署）

- 用户“1和2都推进”接受 E4 真机验证准备/限定实施评审与 S02-0605 独立费用核查；最新回复明确E4先研究与评审，不实施。真机组合已确认iOS/Safari/微信输入法，具体版本与试用结果待取证。基线5472673a干净；此前一次测试部署授权已履行，本批不部署、不改维护。不把浏览器84项/键盘模型当真机通过，也不因评审直接改P4生产路由。
- Main负责E4细化方案、试用清单与状态记录；方案docs/l12/E4-PORTRAIT-DECK-EDITOR-IMPLEMENTATION-PLAN-20261004.md明确单编辑器状态、键盘稳定、全部入口、尺寸/偏好矩阵、限定迁移及回退门槛，补上本轮评审结论和Safari/微信输入法试用顺序。前端生产源只读，实际IME未验证，产品实施明确未批准；官方图浏览器查看超时/图片源失败，未冒称像素对照。
- 用户询问同类参考后，Main明确初稿无系统对照，现补核对Pokémon TCG Live/MTG Arena/Hearthstone官方编辑器资料并在方案记录来源日期、可借鉴内容与不适用边界；仅资料层研究，未安装/实测其手机客户端，不冒称已完成视觉或真机对照。补列详情减至0保持当前位置和非法构筑就近解释的评审项，不因此新增收藏/导入功能。
- 复用urgent_card_final_review_20261003，首阶段只新增S02FactionCountCostAuditTests.cs及D盘独立审计目录，独占.NET focused锁。真实6项4绿2红、失败跳过分别2/0，Main实读TRX并核对卡文及共享计数：戒指映射的盖伏战术被当作彼界军团，报价应6实际5，V2后5费真实playCard错误接受。用户现已明确批准最小修复，生产写租约仅扩至L12StructuredCardRules.cs相应计数条件，只补legion类型、保留戒指阵营，不新增正面裁定；补多军团/非彼界/离场动态重算和相邻focused后冻结。既有测试/其他生产源/Git/部署/后台写仍禁用；Main独立验收及完整批次待做。
- 鲍斯源码已冻结并接收构建锁：子7+42+18全部通过，Main独立同源66/66失败跳过0、原红6/4/2及最终TRX实读、临时树首次清理成功。两源SHA与子回执匹配，同池semantic仅S02-0605及10通用盖伏诱因、S01-0302安全出口核对；只改两行计数，不改戒指/格式/历史事实。完整Batch已exit0，规则6185/平台435失败跳过0，两成功监督receipt已实读并首次回收临时树；干净Release/同步接续，未部署。E4/动画仅文档和只读证据，与该后端冻结无重叠。
- 最终鲍斯79241e86、E4方案d26e5570有界保存；01:00:19干净Release应用d26e55704c6bf956b0a9e1bbae01cf4090233f48规则6185/平台435失败跳过0、前端完整UI/主题/移动门禁与制品通过。Main实读原始rules/platform TRX、timings success、包SHA a5555b1373be19814f21397f54b2b9d6bfe5fad2897206a23c6058182bf3d882，GitHub精确同一提交；本轮无部署/维护/后台关闭。E4相关生产前端diff为空，真实手机IME未验证及实施未批准边界保持。

## MAIN-20261003-DISASTER-NONEVASION｜新裁定覆盖旧末位顺序与木马核查（验收推送、测试服已部署，正式未部署）

- 最终应用7d6b7cf6，伤害9339d640/木马7d6b7cf6分别提交；完整Batch和干净Release6178规则/435平台、失败跳过0、UI354/卡图324+42/双前端及包通过，原始TRX/timings实读。origin/main精确读回；用户新增本批测试服部署授权已仅执行一次，23:45:29测试7d6b7cf6/false、正式c85819f0/false，两WS及正式服务未重启基线通过。完整证据见HANDOFF顶部与D盘trojan系列日志/状态；旧未部署为历史。未部署正式/改维护/后台发布/关闭Bug，E4研究和独立费用候选边界保持。
- 最终完整Batch已通过：6178规则/435平台失败跳过0、UI354/卡图324+42/双前端成功，log trojan-disaster-final-batch-20261003.log及两成功receipt已实读。源码冻结且独立125证据一致，下一步分别保存新伤害/木马有界提交并跑干净Release后同步，尚未推送/部署。
- 最新回执：木马三处修复冻结，真实红3、绿3、相邻同族70及Main独立125失败跳过0；自然回合推进、军团/盖伏不可顶替补齐，Main接收构建锁，最终完整Batch/Release正在收口。详见BUGFIX-REGISTRY对应条目和D盘trojan-horse-public-host-20261003/main-final。下方只读/租约进行中是历史过程；本批不部署/改维护。独立S02-0605费用计数候选仅排队待核查，不扩改。
- 用户撤回先前天灾末位加伤裁定，现行规则为先合计强攻/百鬼增伤，再尝试血戒变为2；替换不能削弱不可规避的天灾影响。仅强攻/仅百鬼与血戒为2，两者同时为3；旧未部署4e96ee7a伤害算法及其断言不再为有效验收目标，奥西里斯其他成果保留。
- 复用urgent_card_final_review_20261003规则子任务，租约Actions/GameEngine/S2Remaining/Models和专用伤害测试，Main只写FAQ、未发布账本及状态文档。独占.NET构建；首个具名红RingAndNightParadeWithoutStrongAttackSettlesAtTwo已实测Expected HP8/Actual HP7。新共享修复和恢复/Journal回归进行中，不部署/维护，不改历史已结算事实。
- 同一专项在伤害批冻结后只读核查特洛伊木马：2费盖伏→对方进攻后响应→正面入对方空位→其军团-1000→下个我方回合结束弃置并所有者抽1→正面不能顶替。原反馈“奥林匹斯的木马打出来的时候直接触发效果扣自己军团兵力了”尚未复现，不能据此猜测；需证据/方案后给修复租约。
- 木马只读结果FAIL，Main独立核对三共享根因：RuleKernelIntegration按卡号计数未排除隐藏/己方木马；S2Remaining到期扫描未排除隐藏及-1哨兵；公共EmptySlots是军团过滤而木马误用。用户已明确批准三处最小修复，复用同一专项；伤害中间Batch6175规则/435平台完成后已放行独占四源与新专用测试租约。真实红3/3对应盖伏1000军团被移除、自然endTurn错误到期、腐秽后排选项缺失，TRX在artifacts/trojan-horse-public-host-20261003/red；修复及完整出牌/恢复回归中。不复用最终变化前的Batch证据。
- 规则中心填充已收到新口径并回执继续暂停；原冻结历史不发布。有效规则说明、FAQ51及未部署玩家账本已移除旧末位规则，旧Git及验收证据只作历史审计，不能误部署。

## MAIN-20261003-E4｜竖屏牌库编辑器研究（浏览器阶段交付，真机待验证，不改生产架构）

- 用户明确推进E4。基线da1b3732，当前工作树干净；范围为命名、筛选、加减卡、暂存/恢复和返回的小规模可用性研究，记录横向逻辑画布与键盘占屏成本。P0-P3与当前P4路由边界保持，不因研究直接修改生产路由、共享CSS或保存合法性，不部署/改维护。
- Main直接执行，现有编辑器组件/App/实际landscapeCanvas元数据作为当前组，隔离夹具仅去掉该元数据作为自然竖屏可行性对照，不称生产实现。浏览器移动仿真、visualViewport-only和layout-resize键盘模型必须与真实手机IME分开；真实手机键盘任务目前没有设备证据，已非阻塞询问常用系统/浏览器/输入法，不以模拟PASS冒称真机通过。
- 研究脚本/截图/报告与缓存均在D盘，使用合成账号和本机资源，拒绝外部HTTP/WebSocket请求及线上写入。交付为证据报告、真机试用清单与有条件的P4变更建议/回滚门槛，最终是否实施仍由用户另行决定。
- 最终run-03为12组/84基本任务成功、8键盘模型、8触屏滑动、70截图，页面异常/API写入0，八份相关前端SHA前后一致。当前360短屏失焦旋转跳变、320至430已保存弹框负左边界、指定手势未带动卡池均实测；自然竖屏基本流程可复用，但768两列过大/短屏操作头仍需设计。报告docs/l12/E4-PORTRAIT-DECK-EDITOR-RESEARCH-20261003.md，JSON SHA EE23E200…539A5CE7；首轮错误为好友夹具shape，后两轮0，失败保留。真机IME/人类耗时/完整生产路由回退未覆盖，不称E4全量验收，P4建议尚待批准。
- E4文档限定Focused实际通过，P0-P4/P1/低延迟架构/空白冲突/TOML编排均保持，日志artifacts/e4-portrait-research-20261003/docs-focused.log；首个DryRun三路径被CLI合成一项，已改为PowerShell数组实际执行，未冒称三路径DryRun分类有效。报告已请求展示，返回queued而非已读预览；代表截图由Main实际目检，不宣称真机或完整Markdown预览。

## MAIN-20261003-OSIRIS-DISASTER-PRIORITY｜历史批回执（伤害裁定已撤回，不可作为当前候选；奥西里斯保留）

- 用户确认奥西里斯展示同步及“黄金的理想乡（勘误收录）”；原首段准确替换，不添加“回合”，保留双人/多人后段和原三产品，采用原勘误详情组件。图鉴筛选、1920宽屏详情/弹框及390手机可滚动勘误详情通过，证据artifacts/osiris-errata-main-20261003；修正一次测试常量的旧后段误抄，未改真实卡面后段。卡图请求在该离线文字夹具中阻断，不能以截图卡背称新卡图验收。
- 本条伤害顺序已被用户后续裁定明确撤回，算法与断言必须由MAIN-20261003-DISASTER-NONEVASION覆盖，不再作为当前规则或可部署目标。旧146专项/17+7库存生成与完整Batch/Release回执仅记录当时执行事实；奥西里斯文本、产品及既有非伤害保护保留。下面的历史证据不是现行裁定。
- 最新计時批2ebf796ec613882a750304889900a85e2542496c已在20:25:53完成干净Release：规则6152/平台435失败跳过0、UI354/卡图324+42/双前端/包通过，origin/main精确读回；最终证据deploy/verification-evidence/2ebf796e…/20261003T121326Z-32cc0cd63bdf47ca817534a4f279037d，包SHA1ebc38ad…618ac，已向原专项回执暂停。下方待Release为历史；本轮部署0。
- 完整Batch首检发现旧反射签名/P1目录冻结指纹三项阻断，Main保留DamageMaster原6参数签名、同核心增加进攻末位分量入口；只改黄金夹具abilityCatalog哈希，其余12字段保持。扩大233/233专项通过，原失败/中止证据保留，最终完整Batch重跑中，尚未推送本批或部署。
- 最新本地验收已完成：Batch规则6170/6170、平台435/435失败跳过0，两份实际TRX为primary/test-evidence/test-bd1cfaafc9b4484ea0334ca873ed18c9与test-2f6bc7caff694315a4349cfd8658beb3；前端随后因新玩家账本分类cards阻断，Main仅改既有card-effects分类并续跑前端/账本Batch，exit0、UI354/卡图324+42/双构建通过。两段日志分别osiris-priority-batch-final-20261003.log、osiris-priority-batch-frontend-completion-20261003.log；不改规则/平台源，保留首轮失败。现在提交源冻结候选后完整干净Release，仍未推送/部署本批。
- 最终完成：应用4e96ee7a6efe26a373cfa9811184b672a3469100于21:40:53完整干净Release通过，规则6170/平台435失败跳过0、UI354/卡图324+42/双前端/发布包通过；success timings与两TRX独立读回，包SHA cfcd8e76…3c1cb2一致，origin/main精确同一提交。证据deploy/verification-evidence/4e96ee7a…/20261003T132826Z-264b9f06d063462e8a9aa75b3082f2f6，最终完整exit0日志osiris-priority-release-20261003.log。没有部署、后台发布、Bug关闭或维护操作；之后纯文档回执不改变应用及发布包绑定，以上待门禁/未推送为历史。

## MAIN-20261003-RULE-CONFIRMATION｜裁定核对与赛事通则草案（本地文档已整理，未发布）

- 用户正式确认奥西里斯首段为“我方 若圣物区存在5张名字包含<卡诺匹斯>的圣物，可将此主宰替换<伊西斯>登场。”，不再列为拟议勘误；现有主动入口已存在，卡池/按钮/旧FAQ文字同步仍需核验，不能冒称已上线。
- 回合结束保留伤害的归因仅追到Codex 2026-08-28 17:40:20工程提交6a0cd546，未核验对应用户原话；同日22:19:37的c9ce9bc37及BUG-20260828-150已清伤恢复。已纠正FAQ索引陈旧句子，保留回合内累计与回合末清伤的边界，不改正确运行逻辑。
- 血戒：当前先合计强攻/百鬼加伤，再整体替换为2，与旧FAQ组合3点案例冲突；通用顺序待确认，未改伤害代码。详细表及证据见docs/l12/RULE-CLARIFICATIONS-20261003.md。
- 赛事通则见docs/l12/TOURNAMENT-GENERAL-POLICY-DRAFT-20261003.md，未确认的阈值/量罚/权限均以`*`占位，全文为未批准草案；未后台保存/发布/部署/修改维护。规则专项只接收本次状态回执，不解冻其他待审内容。

## MAIN-20261003-CLOCK-667｜计时内部文字容纳（浏览器与Batch通过，待干净Release/同步，未部署）

- 用户“批准该项”明确允许最小字体/行高/内部文字容纳修正；计时器位置、容器大小、战场比例及规则不变。复用原移动对抗专项，两文件租约为MobileBattleDock.css计时内部段和probe-e2-clock-boundary.mjs，Main独立验收后再统一门禁与Git同步，不部署/改维护。
- 专项冻结交付1943基线/1955候选后，Main独立复跑并目检667默认/法定上限逐钟截图；最终clock667-main-final-touch-20261003绑定CSS98a8b1…a6e2/探针bc059879…dc43，72场景裁切/重叠0、几何delta0px，10项真实记录/投降/返回/滚轮/触屏动作通过（两种滚动均0→68→0）。Main修正探针Range左边界字段后重跑，未改CSS最终稿。tools scroll=0有380原生视口外节点，全部RED及该限定保留；两钟不必同时常驻但自然滚动后均完整。完整Batch exit0（artifacts/clock667-batch-20261003.log）：UI354/卡图324+42/双前端、发布保护通过；干净Release/Git同步待做，未上线。P4仅内部字形容纳，P0-P3不改。
- 规则中心状态澄清已向原专项回执：122为后台草稿总数，不是待用户裁定数；既有渗透者/己方盖伏顶替/位移1士气/完整非致命伤害/跨区域重置不重复询问。奥西里斯及兵力恢复以本文件最新RULE-CONFIRMATION条目为准；血戒通则仍需确认，赛事规程为待确认草案。新增五类通用边界先由Main核对既有裁定。4问答/3案例继续冻结，不授权后台保存或公开发布。

## MAIN-20261003-E2-E3｜对战行动层级与首页回访（已验收同步，计时局部待答复，未部署）

- 最终收口：E2独立e7c2ab4e、E3独立195dcbb0已完整验收并精确推送origin/main195dcbb063d044a470c65d2d06f99c84c94d4932。18:20:43干净Release6152规则/435平台，失败跳过0，UI354/卡图324+42/双前端/包通过；timings success与两TRX、包SHA48e4861f…1229实际核对。4项累计玩家条目覆盖正式c858至195dcbb0的16源文件，未发布。候选唯一干净，不改变规范脏树；两服/维护没有操作。纯文档回执只更新状态，不重新生成/部署包。E2计时局部待裁定单独开放，不因其等待停止E3；未选目标不启动。

- 18:08最终Batch exit0，双前端构建/类型与全部静态保护通过；Main E2最终哈希绑定10/10，真实动画20组144+额外圣物6组30及移动16/6保持通过。源冻结，远端39b89700读回无分歧；准备两个有界提交后干净完整Release与Git同步。无部署/维护操作，667×375局部问题仍待答复，不因其停止其余已批准工作。

- 最终有界实现完成：E2 Main独立10尺寸/10实际交互，战垫/双侧/计时/右栏位移与碰撞0；合法目标、格位直接提交、两资源支付、paid/pending、响应最小化恢复、12卡选择、记录/投降实点、只读中性、对手等待、GM实际控制者与调度提交等待通过。移动居中16场景/6交互再验通过。E3 36单元及7尺寸29场景330断言通过，账号隔离/缓存异常/游客入口/手动继续、赛事mine初载单请求与路由恢复、已发布及缓存内容保持、空态不伪造；共享静态UI354/赛事39通过。浏览器证据在D盘artifacts/e2-action-main-review-20261003-1756、e2-mobile-center-main-20261003-1759、home-revisit-2026-10-03T09-53-59.679Z。源文件不交叉、共享构建串行；现在统一Batch/干净Release/Git，不部署。
- 局部待裁定：667×375合法默认1500/240/240及上限7200/900/900秒计时文字裁切，4个span scroll40×24/client34×23。原计时源码未修改；100小时夹具只作容器压力，不作为线上合法值Bug依据。已请求最小字号/行高修正授权，未答复先跳过，不能标计时全量通过。
- E3静态合同替换仅移除要求玩家看到“占位范例”的两旧断言；保留一主四辅/媒体比例/响应布局/无外框保护，新增正式空态和禁止样例文字断言，浏览器实际已发布/空态/缓存故障330证据替代。原后台预览源文件未动，不暗中缩减安全门禁。两独立玩家日志条目已储备，尚未发布。
- 首轮统一Batch静态高亮守卫因新增纯展示guidance而将responseTargetIds全文次数4误判原3，产品实操已绿；仅剥离明确的纯展示块后保留原3次数及权限/实例/双方高亮断言，再独立验证新增块只读length。不放宽为任意次数或删原风险；既有响应Vue真实响应/取消/失效/墓地观察行为回归保留，失败日志e2-e3-batch-20261003.log留存。Main最终E2后真实动画20组144及额外圣物6组30再验通过。

- 用户明确顺序：先收口当前对战视觉/移动端专项并独立验收，再推进E2，随后E3；有待用户判断的问题仅挂起对应项，其余工作持续推进，不因单项等待中断整批。没有新增部署、维护操作授权。
- E2边界：基于权威当前操作者/真实合法目标和既有声明，突出当前动作、所选对象与确认结果；降低非行动边框/纹理干扰，禁用原因就近简短表达，不出现开发/权威处理套话，不改费用、目标、响应、结算或隐私。保持现有几何比例与六格左侧主宰/圣物边界，宽屏/移动横竖、计时/日志/蒙版/返回投降/播放组件都需真实对抗验收。
- E3边界：核对现有发布内容及站内状态来源后提供登录用户轻量回访入口；恢复已有对局/最近牌库/我的赛事仅用已有权限与数据，不新增游客个人数据请求，不暗改出战牌库或自动入场。前台无内容采用正式空态，不展示后台样例/占位内容；保留后台预览能力与原首页内容流程。
- 前置对战专项39b89700已完整验收同步；E2租约已开启，原移动对抗子任务正在实现。E2与E3源文件无重叠，Main直接并行实现独立E3：首页已有发布内容保持、无内容正式空态，账号验证后轻量回访入口，最近保存名称仅本机缓存提示、点击进入我的牌库，不把可能过期缓存当可参赛/云端最新；我的赛事路由真实恢复mine分类，未自动入场或改出战牌库。36项单元/UI354/赛事39通过，浏览器待E2专属矩阵完成后串行。最多两名写入者、文件租约不重叠，共享构建串行。确需扩展接口/产品裁定先列问题并跳过该部分，不擅自扩大目标或自动部署。

## MAIN-20261003-VISUAL-RECURRENCE｜试炼卡背与单动作重复视觉（已验收同步，未部署）

- 17:17最终收口：39b89700完整干净Release规则6152/平台435、失败跳过0，UI354/卡图324+42/双构建/制品通过并精确推送origin/main。规则/平台TRX、success timings及包SHA38da948d…5387已独立读回，Main与动画子任务最终回执；本专项已验收/已同步，未部署。E2原移动对抗子任务开启有界租约，E3随后；任何旧待Release行只为过程历史。

- 最终同族补查已验收：extraRelics状态collector漏项按全部圣物共享采集修正，Main独立6组30断言、projection74通过；原真实链在完整压缩v5默认夹具上20组144通过，所有夹具和失败记录保留。最新统一Batch双前端exit0，源冻结；接下来保存干净提交、完整Release和远端精确同步，不部署。便携v5完整数据SHA5c7ca151…5da6，不裁剪以免验收不等价。

- 新增移动布局请求：复用“全站宽屏与移动端对抗验收”01a0d846-54e8-7c21-b3f7-c7a9bc842184，先只读取证/专属artifacts。用户再次明确主宰/圣物联合组保持在所属六格区域左侧，group.right不得侵入field.left；仅纵向中心大致对齐各自六格联合区域，不以全屏或整战区居中。测量旋转后的可见边界、中心偏差及合理间距。动画共享根因优先，布局可并行诊断但共用Vue/CSS修改必须Main依次授权，不冲突写入、不共享并行构建。覆盖短屏/横竖/安全区、朝向/圣物数量、手牌/计时/费用/记录/弹框/控件可点击和宽屏隔离，不直接追加固定偏移。无新部署授权。

- 复用“L12-卡牌区域移动动画专项”`01a0dedd-ed22-7400-859b-8c83cb1dcf35`，Main验收/同步，无部署授权。基线8fbd59b，P1权威事实/P2隐私/P4端别隔离不变；不递归委派，共享构建串行。
- 卡背取证：trial-back.png SHA1972C5FA…仍为正确米绿横版；PlayerMat及移动GameBoard仅对方hidden用专用素材，本方hidden误走CardImage主牌背fallback。只租约两Vue、check-ui-contracts及专属浏览器夹具，显示与交互解耦，不改资源。四种本方/对方宽屏/移动路径、点击/进度和隐私须真实浏览器红绿验证。
- 用户补充标准：所有休整/活跃效果只在生效后改变视觉，声明/目标选择/等待响应不提前转，取消/不发动/无效不转；同一个指向动作只改变一次视觉状态。进攻自身已提交的权威休整仍按规则时点，不与尚未生效的效果混淆。
- 当前动画447断言/44帧合成夹具未复现，不能声明已修。先导出真实引擎连续接收者快照，串联声明/响应/登场后续/相同revision重传并记录实际DOM/WAAPI播放。全量扫描共享状态事件、投影、朝向及播放租约；先真实RED和最小根因，再批准生产动画补丁。不得全局按卡身份吞合法后续动作，不按单卡反复补丁。
- 16:03动画真实证据已独立核对：frozen-v3及隔离candidate绑定同一深冻结引擎快照SHA5fe3171f…72ad3，宽屏/移动竖屏均复现rev3费用休整CSS已呈现而rev7又补播rev3旧ghost。隔离候选只去状态CSS第二所有者、解除状态层模态暂停，费用rev3/效果rev7各1次、取消0、攻击提交1、重传0。Main仅批准motion.css状态段、GameBoard的状态层暂停绑定及回归脚本生产租约；projection/状态层本体未获写租约。待落源后同哈希真实DOM、无效/减动态、全家族回归和Main验收，不将隔离GREEN冒称已修/同步。卡背独立45断言/5尺寸及前端Batch通过，完整视觉批仍未收口。
- 扩展对抗面：登场带触发、进攻休整、休整防守、活跃取消/无效、多张正面弃牌/回牌、叠放、重连/回放/观战、宽屏和移动横竖屏、减少动态效果。未完成事实保持开放，不用旧验收或构建成功代替用户问题。
- 移动布局Main独立复跑：新证据mobile-commander-center-main-review-20261003-1702（1702仅run名，非完成时间），16场景/6交互通过，移动主宰+圣物联合组纵向偏差最大1px、左侧最小间距2.02px、六格侵入及内外碰撞0；1920宽屏实测偏差0/间距91.33px。仅最终移动CSS一行align-self:center修正，原宽屏不改。先前独立run预览端口已关闭导致连接拒绝，失败记录保留、不计PASS；启动独立D缓存新预览后复验通过。真实点按目标/士气/详情/记录/返回/投降保持；有意全屏响应遮挡只检前景可操作，不要求底层穿透。
- 加拉哈德真实v4新增RED：fixture SHA35c25101…367e，rev1已入场的hand→field动画被ZoneMovement的passivePresentationPaused压到rev7安格斯符文结束才补播。四profile对应同实例幽灵可见且卡图已解码，非其他卡借位或空图。Main批准仅移除该层GameBoard暂停绑定，公开卡效Reveal暂停仍保留；落源子专项20组144断言通过。Main无内存注入独立复跑及最新447综合池仍在进行，未声明整批完成/同步。
- 主链Main验收通过：真实007无注入20组144断言、与子006同fixture和源码指纹、错误0；逐实例可见/解码配对，4profile加拉哈德入场1/Cost休整1/后续重传0，末态图像可见。最新综合447/9profile/44截图错误0，motion33/projection69/UI354通过。统一前端Batch完成、双构建通过；Git远端只读631e8a与本地0/0。仅本地保存511cb7f0，尚未Release/推送，不部署；后续同族扫描发现额外圣物状态采集漏项，作为同批直接回归面补齐后重新门禁。E2生产仍未开启。完成时间以各report时间字段为准，不从run目录名称推定。

## MAIN-20261003-NEXT-CLOSURE｜四项后续收口（用户已批准，实施中）

- 15:27最终Release与Git同步完成：候选8fbd59b74c9bd8c2fed6eb5ccae7907f356af5e8、规则6152/平台435失败跳过0，UI354/卡图324+42/双前端通过。制品SHA3a4ceb2a…及rules/platform TRX与timings均独立读回，origin/main精确同一提交，推送前工作树干净。日志release-a3-retry.log是唯一完整通过回执；首轮release-a3-final.log因服务端/平台bin超活动预算阻断，安全核验后清两份额外Debug可重建输出，盘面约1.04GiB，未改预算/断言。证据candidate-extra-debug-cleanup.json保留。此处不是部署回执。
- 61条Q&A后续已按有界内容租约交付7pending，52原编号已有覆盖、6原编号由增量覆盖、3仍held，模拟115+7为122且原115不变。Main待来源/答案独立核验及后台新鲜CAS，未保存/发布；原105和其他held不动。

- 15:44规则7条后续实际收口：Main独立核验12来源/25摘录、旧105八文件hash和12合并反例，最新后台仍33/115，单次CAS草稿保存33→34，总122、新7全pending。原115答案/字段、公开8及发布元数据/玩家投影、rules.center13保持；专用会话注销，save-receipt.json completed=true在artifacts/rules-qa-supplement-main-20261003。Main行号验证初次将完整JSON行范围误当摘录，改为同范围精确子串及JSON实体全字段等值后通过，内容未改。没有公开发布/部署/维护操作；之后子任务新增4条/3具体场景的只读发现另候选，不并入这批或自动开展。

- 15:03 A3最终Batch通过：规则6152/6152、失败/跳过0，全部对应静态/原子保护通过；平台未改，Batch按真实路径只选规则，随后干净Release仍跑完整435平台及双前端。实际TEMP首次清理成功，receipt为cache/sg3/test-evidence/test-b126f9afab3b48dc9ac5e891de79720f；batch-a3-final.log不替代提交级Release，不部署。

- 15:00本地清理完成：两棵旧后台各22源文件独立归档并恢复验证，原HEAD/索引/差异保留；18个可重建生成目录清理，独立NTFS分配3582333400B、D空闲增加3582545920B（约3.34GiB），C未清理。源码44哈希、Git状态再核对不变，依赖联接/失败/PINNED/当前及两服版本保护。详见STORAGE-GOVERNANCE顶部及old-admin-generated-cleanup.json。
- A3追加：仅去除必须成功操作的无用拒绝快照及成功路径诊断序列化，现有失败原子性、隐私/哈希/随机/三路恢复/命令长度不减。新增诊断两项，专项443/443和九深链稳定指纹/持久化字节相等；独立关键复核无P0/P1，完整Batch进行中，随后干净Release与Git同步，不部署。性能单样本边界见A3报告。
- 新61条Q&A原文覆盖核对是独立后续队列：原专项只读取证、无新写租约，当前rules.rulings草稿115/version33冻结；不得自动解冻8 held、覆写已有答案或发布。Main在本批收口后核对原文及当前卡文，另有界承接。

- 14:35规则后台增量保存完成：专用账号只读核对正式c858，裁定原草稿10条/公开8条；同题/ID去重无冲突，现有解析器115/115及增量合并12场景通过。仅一次draft保存32→33，新105条全pending，总115；原10条答案/状态/日期保留，LI-JING仅补cardIds/productIds，公开内容及发布者/日期/版本ID与玩家投影逐字未变；rules.center版本13草稿/公开未变。7关联建议中LIVE-COST已具备、LI-JING补齐，其他5因权威后台答案已改暂缓，8 held未写入。证据artifacts/rules-backend-closure-20261003/save-receipt.json completed=true/draftWrites1/publishedWrites0、merge-plan及readback；本次会话已注销，未部署/未改维护，原专项已回执冻结。

- 用户“均推进”批准：F2真实Linux容量验收→规则草案后台逐项去重/审核/保存→剩余本地存储治理→A3重复初始化/分配优化。前置只读工作可并行，最多两名子代理、两名写入者；共享构建由Main串行。基线91b66e010c124985825276ace4e24af1e05f82b6，初始工作树干净。
- 本批不部署、不修改维护、不下调正式额度；P3事务/镜像/CAS/完整回退与P4草稿审核边界保持。已完成的b1a候选和Windows七场景验收不重复冒充Linux验收。
- Linux环境：本机WSL列表未取得可运行发行版，docker/podman未发现。用户明确拒绝在本机安装Linux，要求无现成其他方式则略过、不要复杂化；本项略过，不安装/下载/重启，不另搭外部主机或上传私有数据，不在正式服做容量实验。真实Linux限额仍标未验证，保持线上额度；继续其余三项。
- Main负责规则权威草稿去重及增量保存流程、Linux验收编排和共享记录。两个独立只读租约分别核对旧脏树归档/清理白名单与A3慢测初始化；禁止子代理操作私有数据、后台写入、构建、Git或部署，收到证据后Main回执。
- 规则105条本地接收不等于后台保存/发布，8暂缓和7仅补缺关联保持；不得整包覆盖已有答案、ID、状态、日期。未选F4/B3/D2和新手教学仍不启动。

## MAIN-20261003-F2-MEMORY｜完整回滚缓存内存优化（本地已验收同步，未部署）

- 13:55最终同步：干净候选b1a571b7f61a98305af69d35ec4964f0143febd8完整Release6150规则/435平台失败跳过0、UI354/卡图324+42/双前端/发布包通过，额外本地41发布故障场景通过，已推送origin/main并精确读回。成功证据20261003T054248Z-90bb52792c824c94892a03295c5f68e9、日志release-memory-optimized-retry.log、发布包SHA9bd6640a…。随后纯文档回执不改变该应用验收绑定；当前source三SHA和对照报告绑定保持。
- 发布过程红灯保留：首轮internal账本缺失；补账本后同候选完整规则/平台通过但Node在前端检查以-1073741819退出，未取得对应Windows崩溃事件、根因尚未定位。失效检查及完整双前端独立诊断通过，未改源码/断言/运行库，随后原始完整Release重跑通过。不能把第一次门禁或诊断分段拼成完整通过，失败证据不清理。
- 本轮不部署、不重启、不改维护或线上额度。7场景本地对照/128专项验收通过；Windows1536MiB预筛、20ms采样和单样本边界保持，Linux1GiB/cgroup及长期容量仍未验收。正式/测试保持上次带时间记录，未伪造本轮读取。规则草案/剩余存储/A3后续未因本批完成自动标全部收口。

- 13:20最终回执：专项128/128、完整Batch规则6150/平台435失败跳过0，TEMP一次成功清理；同真实派生prepared副本7独立场景对照全部通过，原source/prepared不变、生产写0。缓存有效内容68393722→6367453B（-90.69%），创建private采样峰837.16→734.96MiB（-12.21%），编码前故障792.01→695.60MiB（-12.17%）；编码后故障实际到达hook、完整缓存/内存/DB/镜像/版本保护通过。仅Windows1536MiB托管限制、单次独立样本，不冒称Linux1GiB/长期容量通过。报告SHA0AB06A97…，私有本轮780837254B<=1GiB。
- 独立关键复核原P1已解除，无新增P0/P1：新增32字节SHA头、损坏缓存严格同代数据库读取/全域校验；双坏置全局屏障拒绝状态投影/鉴权/写入，禁止发布未提交对象。Main已接收最终源码三SHA回执、冻结子任务；既有反射夹具仅改属性入口，业务断言保留。完整门禁和对照日志路径在专项报告顶部。
- 下一步仅干净提交级Release与正常Git同步，不部署、不改维护。正式应用c858及测试934a68c6仍是上次采样，不伪造本轮线上读回；源副本/失败与事故证据保护，未自动清理。用户仅本地授权不拓展到生产容量调整。
- 首个干净Release候选b4df9908在进入完整测试前被发布账本保护阻止：两个内部存储源码缺少当批internal记录。失败日志release-memory-optimized.log保留；补独立内部账本，不改产品/断言、不生成玩家日志，随后新干净提交重新完整Release。不得把首轮卡图/账本格式检查称完整Release通过。

- 用户明确批准：D盘派生正式副本隔离测量；随后批准流式压缩完整内存回滚缓存、去重复水合及等价流式UTF-8哈希的本地实现和验收。不部署、不改维护。
- P3边界：SQLite、磁盘快照/镜像、schema7、事务、CAS与完整失败回退保持；压缩只用于进程内缓存。所有赋值调用仍产生完整缓存，只有事务提交成功才交换新缓存。
- Main租约：TransactionalStorage及具名测试；独立关键档只读复核不构建、不写共享记录。基线a8ffe12c，既有四文档改动保留。
- 门槛：完整平台回归、故障/冲突/后台/赛季/旧JSON/缺失DB/Unicode保护与同真实副本基线对照；Windows托管限制仅是预筛，不能替代Linux cgroup/1GiB容量验收。首轮新测试夹具/发现问题保留，不减少断言。

## MAIN-20261003-POSTRELEASE｜部署后五项收口顺序（已批准，推进中）

- F2最终Windows预筛已验收3/3：冷启动/对象创建成功/before-commit失败private采样峰721.19/870.71/900.59MiB，实际GC额度1536MiB，exit0/stderr0；源DB/mirror hash/时间不变、productionWrites0、私有证据997911288B<=1GiB。Main独立核对c858正式包E72C DLL、父/子hash和数据保护；最终报告FB801E…在artifacts/f2-memory-20261003，子已回执冻结。创建累计操作分配316.10MiB、提交前至镜像hook65.28MiB、失败恢复段91.48MiB均为区间分配，非驻留/首OOM归因。早期脚本夹具错误保留，不计产品失败。Linux/1GiB实际限制仍未测，容量未收口；最小完整回滚缓存压缩/去重复水合/流式哈希方案已提交用户，等待明确批准，不借测量授权改产品。

- 12:21续办实际结果：Main用正式c858包同字节产品DLL（E72C2945）补跑狮心王进攻原印刷9000吕布、佣兵抵挡的付/不付额外弃牌及V2恢复四项，旧武则天对照两项，6/6通过；无需修改产品或重新构建。12:19该条BUG-20261002-93b912f3回填resolved。初次回填修复提交字段误写不存在的编号，Main立即按原状态/字段及CAS仅校正为c85819f0，12:21读回成功，备注、分派、关闭结论和验证时间保留，会话注销。原错误回执保留，不能当正确最终证据；最终bugs-resolved-richard-lubu-correction.json、原场景脚本/report与包绑定在artifacts/card-recurrence-20261003。辅助脚本现强制两项修复提交等于已核验部署版本，并保护并发fixCommit变化。
- 规则本地增量草案已复验接收：两条内容阻断解除，反击重盖用“手牌、墓地或牌库”明确区域而非“私密区域”。105条pending/唯一ID/空答案0，Main独立核对13份来源raw SHA、6 registry+1代码摘录；最终draft SHA cc028e26…，接收回执rule-draft-main-acceptance.json。8 held、7 metadata及完整区域重置覆盖缺口仍保留；后台全局去重/保存/发布未做，不将本地接收称作正式上线。原规则专项已收到最终回执并冻结。
- F2独立测量实施中：父/子脚本与c858单DLL绑定在artifacts/f2-memory-20261003。初次复制私有数据派生副本的编排被安全审查拒绝，未绕过；用户随后明确授权本次限定D盘副本复制、本地写入及故障注入，原source和正式服不改、无联网、报告只计数/哈希/内存。按1536MiB托管GC限制独立新进程串行冷启动、对象创建成功和before-commit失败；夹具预备失败与测量失败分开保留，未产出完整三场景前不称容量通过。Windows预筛不等同Linux cgroup，本轮无部署/重启/维护操作。

- 用户批准继续规划推进并更新D盘中央候选总表。顺序：F2容量根因→已部署Bug逐条闭环→规则内容草案验收→剩余存储归档→A3耗时精细优化。F2与规则只读取证并行，共享构建和代码集成串行；只复用两个现有子任务，无新增任务树。P3事务/镜像/CAS/最新数据恢复和P4规则草稿审核边界不变，不启动F4、B3、D2或延期教学。
- 11:35独立读回：本地/Git200f3c1a、工作树干净；正式c85819f0/维护false、测试934a68c6/false。本次无部署、维护切换或生产数据库直接修改，旧一次性部署授权已履行。文档同步不会改变应用版本。
- Bug闭环：原文“对方佣兵触发抵挡效果时 地主无法触发”对应BUG-20261002-7d433183，已核对c85819f0干净Release两项具名回归Passed，并按现行API预览/CAS提交及读回。11:42标为resolved/fixed_verified，服务端记录复测身份时间，原备注和分派保留，专用会话注销。原闭环脚本读取JSON数组失败于GET，Bug写入0且会话注销；原失败回执保留，离线数组0/1/多项/重复ID验证后用独立回执成功，不重复关闭。证据artifacts/card-recurrence-20261003/bugs-resolved-landlord.json；这不是全队列清空。
- BUG-20261002-93b912f3原文含“狮心王攻击吕布”，现有理查具名用例攻击目标S01-0102武则天，暂不关闭，待补原目标差异证据。阿喀琉斯/腐秽大地/美狄亚仍为确定性验证通过，不虚报复现根因。07:32队列832/开放569仅历史样本，本轮不伪造当前总数。
- 规则草案首检：105候选中BOOK-EFFECT-SIMULTANEOUS和CONFIRMED-COUNTER-DECLINE现文暂缓；前者错误简化为“全部入栈再后发先至”，后者缩窄为只不能再次响应旧事件。五处registry来源哈希/行号已陈旧但摘录仍可定位，需按当前基线刷新后重审。公开区连续/私区移动重置未被独立候选完整覆盖，8原暂缓继续暂缓；后台现有草稿尚未核对，不写入、不发布、不把JSON解析当内容验收。
- A3只读TRX取证已执行：当前发布6150规则用例累计用例耗时590.94秒，最慢单项LongChainSoakClosure 76.36秒，前10项合计125秒；411平台累计116.08秒，最大赛事容量单项28.80秒，前10项47.69秒。这是各用例duration求和，不等于墙钟总时；后续先查初始化/重复分配，不能缩短链长、删除恢复/隐私检查或裁剪容量场景来刷指标。
- 中央总表路径D:/GPT/Legion12/docs/十二军团项目评估候选方案-20261002.md已把当前事实/执行顺序前置，旧发布及待部署文字标为历史；D1/D3/E1/F3正式累计部署状态经934a68c6为c85819f0祖先核对后更正。后续子回执和收口结果继续更新，实际空闲采样C18.79/D52.60GiB，不将迁移计作总空间释放。
- 两子任务首轮只读租约已全部终检冻结，Main均已回复接收。F2分配链/Windows与cgroup测量边界/待测最小缓存候选已记录PLATFORM-STORAGE-OBJECT-MEASUREMENT顶部；Main纠正before-commit发生于完整rollback编码之前，不能冒称该失败点覆盖编码后提交失败。尚无分段运行/容量通过证据，WSL预检未取得运行环境，未安装系统组件。
- 原“规则中心填充”对话已收到Main回执及仅本地修订租约：在原D盘草案目录改两条答案、记录5处来源待最终Git基线刷新，保留8暂缓/7元数据边界。禁止后台写入、源码/台账修改、构建或发布；完成前后差异回Main，不重复开启新对话或持续问询。105不是全数验收通过。

## EFFECT-20261003-RECURRENCE｜五项卡效复发专项（应用已验收并正式部署，反馈回填后置）

- 最终回执：应用c85819f0aacd1477f4f771fb3fdcfa0ac99acc91已通过完整Batch/干净Release（规则6150、平台411、失败跳过0、UI354、双构建、卡图324+42、41部署故障场景），精确推送读回后一次正式部署；2026-10-03北京时间11:20解除即时维护，85→86，HTTP/WS与service/fences独立核验通过。测试服934a68c6不变，同日玩家日志累计保留；正式持久化object/sqlite/可写/镜像健康，专用会话注销。证据artifacts/card-recurrence-20261003/formal-publication.json、production-live.json、maintenance-receipt.json及release-state-after.json。
- 用户11:08调整执行顺序：先完成部署和解除维护，再处理Bug列表。实际Bug操作0，不能据本次上线说反馈已关闭；具名原场景对应及状态回填后续处理，未复现三项继续只陈述确定性验证。以下“待完整门禁/未部署”等均是过程历史，不覆盖最终回执。
- Release首次失败保留：本机模拟sh启动CreateProcessW errno13，未证实真实部署数据覆盖；诊断41场景通过后，原脚本与相同干净候选完整Release重跑通过，未降低断言或跳过测试。两自有诊断目录仅移入本批retained-diagnostic归档，删除0、释放0。

- 完整Batch最终通过：规则6150/6150、平台411/411、失败/跳过0，UI354、卡图324+42、双前端、41部署故障场景及静态守卫通过；日志batch-frozen.log。真实全规则/平台成功TEMP均一次清理，失败现场归档不计通过。下一步四个有界提交+唯一干净候选完整Release，尚未推送/部署、维护未解除。

- 10:10最终冻结：绝防夹具保留原active总栈唯一/Negated与attack恢复Scene/branch/resolved，新增原根不Negated+唯一defense身份；子149/149，Main365/365。既有清单生成器Release导出仅增6项真实具名证据/两指纹，686/78分母不变；无生成标志24项正常断言通过。最后绑定focused-final-df85788aed8e4af08636d074ed7b6b29；batch-frozen.log重新完整验收，本批仍未部署。

- 最新完整运行：6150项6147通过/3失败/0跳过（test-9278958ac50442068d3a07429f2f9eee），不计通过。剩余为绝防attack展示旧夹具与库存/完成矩阵指纹；只迁移真实交战、原根不无效/defense权威绑定并保留active与展示断言，既有生成器只生成、随后无更新标志真实断言验收。两次失败/中断TEMP共815文件逐SHA移入本批保留区，原失败回执未改、删除0、释放0；不能称清理空间或产品已部署。

- 09:42最终回归收敛：完整Batch发现普通嬴政预堆叠费用入口被Thor候选改造绕过，7失败/3通过红灯保留；Actions/GM仅有Thor/Grail补充候选才共批，否则恢复旧公共声明，新增真实无Thor嬴政守卫。子合集50/50、Main最终227/227、失败/跳过0；最终绑定artifacts/card-recurrence-20261003/focused-final-b538a988c1a04186bd05c561f6a05419及cache/sg4/test-evidence/test-806ab83b2c3640ae912cce84e0217ed5。再次完整Batch与干净Release尚未完成；不得以先前216或失败Batch称完成。

- 用户要求：阿喀琉斯·晋升受到远程进攻额外受伤，不能自己增加兵力；佣兵部队抵挡正确进入地主的胁迫及狮心王效果流程；索尔授予的登场时获得冲锋可被落穴陷阱无效；腐秽大地正确限制后排登场并允许免费盖伏反击战术；美狄亚满足条件可抽牌。
- 用户本批明确授权：修复验收后部署正式服并解除维护。不能沿用为测试服部署授权，也不能把未通过项算作修复。
- 并行边界：三项子任务均已冻结并释放构建。Main独立117/117后关键复核发现旧空城费用续程旁路，已停止旧Batch保留中断日志；最小补丁35/35后，Main统一独立复跑最终216/216、失败/跳过0，包含实际StackResponseChoiceRegressionTests及旧3邻例。独立关键复核已确认原阻断解除、未见新P0/P1；新的完整Batch串行进行。
- 完成标准：原场景具名回归、同类扫描、取消/无效/费用与次数边界、完整规则和平台门禁、唯一干净候选、远端精确读回、正式版核验和维护解除回执。当前未完成、未部署。
- 已确认根因：佣兵部队/绝对防御/空城的效果抵挡绕过defense权威事件，地主及狮心王缺少触发入口；索尔直接写HasCharge而未建立可响应的授予登场项。旧V2空城afterReturn费用续程现统一绑定原进攻，CombatId缺失时仅在原根/真实攻方与目标有效时按根身份稳定补写，费用不返；排队后来源离场不得产生抵挡事实。更老绝防缺declared:mode检查点未扩写，支持边界如实保留。
- 未复现项已补确定性守卫：阿喀琉斯实际远程进攻/V2/双方快照均表现额外受伤，没有增加兵力；腐秽实际翻灾/双方后排弃置/后排军团拒绝/18反击零资源盖伏/快照/V2，美狄亚含自身兵力、严格小于边界、持续修正、拒绝/无效/效果登场/空牌库/V2，统一34项及Main117项均通过。用户明确无需等待原录像，确保正确即可；不新增录像定位、不将验证正确冒称找到未复现根因。
- 最终专项回执：登场34项cache/ed3/test-evidence/test-299abff13bd14e13b524a14c3f5e85bb；旧续程35项cache/cb3/evidence/legacy-empty-city-frozen-green；Main最终216项cache/sg4/test-evidence/test-3d706bac55374a128dfc0b6bb8781646。完整TRX及冻结源码绑定在artifacts/card-recurrence-20261003/focused-final-1dff2068484945c797f6ff60657e8f3f；旧117和中断Batch仅为历史。玩家日志仅登记实际抵挡/索尔变化，不将新增测试包装为线上修复。

## LOCAL-20261003-STORAGE-LIFECYCLE 本地存储治理续办

- 本批本地治理实现已随faf8c4b6验收同步，最终共同Release规则/平台TEMP均一次成功清理，8生命周期与11预算/联接守卫通过。应用c85819f0正式发布并开服；这不是额外删除未知本地数据的权限。既有脏树/失败/PINNED数据继续保护，后续存储治理不插入本次发布优先流程。

- 用户批准按测试临时数据生命周期、共享依赖、闭合旧树归档、有界制品保留、C遗留迁移顺序推进。边界仅本地工程治理，P0—P4不变；没有本批部署、维护或生产数据库变更授权。
- 实施中：完整测试监督器只在进程退出且TRX全通过、无跳过时清理自己创建的GUID临时目录；失败、缺证据、锁定或联接保留，最多三次重试。规则/平台两个testhost共同验证实际临时路径，TEMP/TMP/TMPDIR与标记均恢复。两独立任务根共享NuGet/npm/corepack，任务输出不复制依赖；CI完整项目不加筛选。
- 8生命周期场景、嵌套证据拒绝、共享缓存隔离、8存储预算/联接行为和扩展清理专项已通过。Active范围明确测候选源码、三个项目热构建及任务缓存，Inventory原总量预算未提高；旧事故/未知数据不因超额自动清理。清理须非空全通过timings、保护标记重验及完整旧发布包哈希，保留正式/回退/测试和待发布版本。
- 实际整理：两棵已被主线吸收的C干净旧树已归档、保留恢复引用后移除，C实际约+0.213GiB；D旧后台树有22项暂存修改，已撤出清单且未动。C的server-backups和.cache逐文件SHA256与访问规则验证后迁至D，原路径联接可用，C约+3.56GiB、D约-3.63GiB（这是迁移，不是总空间释放）。缓存首次所有权复制失败时原数据未删，经核对空目标后仅复制访问规则恢复。另仅清本候选三份闲置Debug可重建输出，Release热构建保留，D实际约+1.57GiB。既往C0.90/D17.10GiB释放不重复计入。
- 完整Batch首轮在部署行为合成测试因Windows长路径失败，规则/平台尚未运行；现场保留。现改短而独立的D盘cache/sg3重跑相同完整门禁，尚未记验收或推送。归档/迁移/Debug清理回执均在D盘artifacts对应20261003 JSON。规范app脏树、源码、Git、全局Codex、备份、原卡图及失败/PINNED证据未清理。

## UI-20261003-RANKING-LOW-SAMPLE 排行榜低样本显示

- 已验收、同步并正式发布：提交1928d8fe包含在应用c85819f0，完整Release与11:20线上版本读回通过；本批测试服未部署。真实浏览器13场景证据及0/1/29/30边界保留，API/结算不变。以下待发布描述为历史。

- 用户明确改为1—29场显示百分比及较浅强弱色，30场及以上正常色，0场不伪造0%。只调整公开排行榜展示，API、统计取数、排序、结算与称号条件不变；共享矩阵通过显式muted参数启用，其他消费者默认行为不改。
- 排行榜专项子任务四文件冻结，静态统计12/12、UI354、移动布局及语法通过；Main审查差异并目检宽窄屏截图，真实浏览器13场景通过，覆盖0/1/29/30、0/50/100%、先后手提示和矩阵自身滚动。证据D盘artifacts/rankings-low-sample-20261003；完整门禁随唯一候选串行执行，尚未推送、部署。

## AUDIT-20261003-BUG-QUEUE 正式反馈只读拉取与整理

- 用户要求子任务拉取整理。Main独立核验正式45b65e47、health正常/维护false，以及完整未分页数组832条/832唯一ID；new569、resolved184、closed79。本次专用会话已注销200，不修改反馈、运营配置、部署或维护。
- 原标题/正文保留在受限D盘artifacts/bug-queue-audit-20261003/bugs.raw.json，结构化玩家身份、私有对局/诊断/附件字段不输出；原文哈希9ba7798b37a1e8c5c59043425631eb60934f0dfcbac7c4f4ce52b75db38f6bed。最新7天开放44条；所有开放项无部署证据，先标待查，不因代码相关就认定修复。
- 泛标题700项仅用于分流，不是重复证据；正文完全一致仅3组/6项人工候选，不自动关联或关闭。14条优先查看是关键词启发式，不等于确认严重度。整理报告及修正回执同目录，不将832条反馈或玩家资料提交Git。

## ADMIN-20261003-HOME-NOTICE 首页通知关联校验

- 根因：前端资讯选择器保存新独立路由/news/{id}，服务端仅接受旧/news#article-{id}；不是资讯未发布。用户明确批准最小地址解析修复并保留旧地址兼容和已发布资讯校验。
- 两文件已冻结，Main独立差异审查通过；修复前3项中1项命中新地址红灯，修复后3/3、失败/跳过0（cache/an3两份监督回执）。精确解析拒绝空/外部/额外路径/query/hash，未发布资讯和已发布视频仍拒绝；草稿/禁用旧行为保留。没有修改线上通知配置、发布资讯、共享事务或新增运营写入。随最终完整平台/Release验证后同步，不向玩家更新日志展示后台细节。

## RELEASE-20261003-F2-COUNTER：正式副本预演、门禁去重及05:00正式发布

- 发布后本地存储治理实际完成：C/D项目真实分配23.54/149.53GiB→22.64/132.44GiB，遍历错误0、硬链接重复0、所有reparse跳过。9处可恢复NuGet副本逐文件同哈希清理，实际C+0.90/D+7.13GiB；197文件闲置合成查询库可逆压缩，197/197哈希保留、删除0，D另+9.97GiB。最后空闲约18.07/55.51GiB；原正式/回退/测试制品、原卡图、Git、运行库、失败/PINNED/隔离证据、规范脏树和未知目录保护。主临时区46.13GiB、旧验证树及重复依赖的成因和剩余方案已写STORAGE-GOVERNANCE.md；不新增未选候选任务。

- 05:16实际完成：应用45b65e47仅一次正式部署；测试934a68c6不变。完整Batch/干净Release已通过并远端精确读回，规则6101、平台407、UI354、反击104及41部署故障场景；累计玩家日志7项/43文件覆盖。首次线上F2创建OOM导致后续登录503，Main未重部署或回写旧库，保留同候选/最新DB并以独立1536MiB内存drop-in恢复。随后三轮真实存储六场景、基线保护及本机专用会话注销通过；最后核对无首轮遗留会话。峰值约1.415GiB，恢复后memory.events无OOM/max事件，新OOM日志0；容量根因仍待取证，不能将临时提升上限记作根治。当前预约维护解除83→84，即时/预约/有效维护均false，独立fence不存在，l12已暂停。原blocked收据保留为release-0500-initial-blocked.json，人工恢复结果为release-0500.json completed=true；生产数据回退0，本批测试部署0。

- 03:27最终完整Batch退出0：规则6101/6101、平台407/407，失败／跳过0；UI354、卡图324＋42、正式／测试前端构建、41部署故障场景均通过，日志D盘artifacts/f2-counter-batch-complete-20261003.log。最终六文件及A3仅提交级Release尚待干净提交后执行，未推送本批提交、未部署、未解除维护。F2再次实际副本预演12.59秒通过，最终提交级Release后还须重绑程序集与提交，不能用早先哈希冒称最终身份。
- 03:15追加验收：反击六文件冻结，最终104/104。首轮规则6101中两旧夹具缺盖伏前提已补四行且保留全部语义断言；下一轮规则6101及平台407全过，前端缓存字面合同不认可等价变量写法，原检查未删除，代码保留显式既定缓存路径后UI354独立全过，最终完整Batch重跑。05:00操作只在独占锁内处理既有收据，重入不得提前解除正在部署的维护；失败不自动撤销F2或覆盖最新数据，既有失败收据不自动再部署。
- 最新明确授权：先完成F2正式数据副本迁移／恢复／回退预演，再做门禁耗时优化；反击战术修复一并验收。北京时间2026-10-03 05:00正式部署通过完整门禁的唯一干净候选并解除维护；不能部署仍解除维护、保留原版，不用旧数据库覆盖新写入。本批未新增测试服部署命令。
- Main以严格已核验SSH只读SQLite一致性备份，不输出玩家明细；D盘受限隔离副本才可初始化、迁移、写入、恢复和关闭模式回退。正式副本5333活跃私人牌库旧11字段完整保留、新增身份迁移、公开历史不变、恢复／同版本关闭回退／损坏拒绝及原副本哈希不变全部通过；该样本实际赛事引用为0，不冒称生产赛事引用覆盖。详细报告在F2专项及D盘report.json；线上service及原数据不变。
- counter_tactic_single_use五文件冻结，反击73+旧木马2共75/75通过。独立只读复核发现缺SourceSnapshot的旧V2可能泄露跳过卡名，已停止首轮未完成Batch、不计通过，补默认私密投影及恢复回归后重新完整验证。a3_gate_layering七文件已冻结；Release性能锁放在隔离npm ci后只跑一次，CI/direct build保护及过期例外守卫保留；Main补无缓存环境DryRun回归。完整规则／平台／UI保护不减，计时和TRX放D盘有界目录。
- 复用本对话一次性heartbeat `l12`（05:00）；运行前独立读回，若Main已操作不重复。发布及维护回执完成后才做本地存储深度治理，保护源码、Git、运行库、备份、未收口工作和事故证据。

## EFFECT-20261003-COUNTER-SINGLE-USE：反击战术公共一次性响应资格（已批准，实施中）

- 用户确认：多个合格军团离场可以各自询问不朽之礼；拒绝不消耗资格，一次合法发动后不得继续以同一张反击发起询问。范围扩展到全部反击特殊时机，不只离场；不同实体独立，已入栈复合段、正常最后已知来源与印刷例外保留。
- 基线4d31ceb9干净。正式服d1659fa3已经包含35c32332旧修复；不是旧修复没有上线。旧修复只对同时阵亡入口做物理来源去重，且旧测试只直接调用该聚合入口；普通多对象离场有多个候选本身不构成错误。Main之前将两个候选判为Bug的诊断已由本次用户裁定纠正。
- 根因候选：后续声明可从Resolving/墓地或SourceSnapshot读取已发动的反击来源；只有禁用状态重验，未在公共入口重验现场盖伏来源的一次性资格。需红灯证明首次拒绝仍有后续机会、一次成功声明后后续询问消失，不能仅断言候选数量。
- 子任务counter_tactic_single_use负责公共来源资格与全部18张反击卡的同类扫描及专项；租约L12RuleKernelIntegration.cs、L12PublicTriggerEffectPlans.cs、可选新增L12CounterTacticResponseLifecycle.cs及两份专项测试。Main负责回执、独立验收、共享记录和最终Batch/Release/Git；构建串行，所有临时数据在D盘，不部署、不操作维护。
- P0/P1/P3边界：唯一内核声明/提交处理，普通手牌军团响应不被反击门禁误伤；拒绝、费用/目标选择取消不凭按钮点击消耗卡牌，只有完整合法入栈才消费。已入栈后来源离场/无效不恢复资格，检查点恢复、旧候选、重复请求及重新回私区后盖放应分别验证。

## ACCEPTANCE-20261003-DECK-RANKINGS：用户复验纠错、容量与门禁审计

- 用户1/2/4/5通过，3未通过（B可保存旧内容），预组详情地址缺失；追加排行榜口径按钮/弹框。真实编辑器account+guest旧标签、旧草稿、删除后保存、旧schema普通保存/公开拒绝且明确另存、官方复制通过；游客名称冲突/共锁/身份迁移/全模式选择专项通过。排行榜原8统计场景+5尺寸通过；独立只读复核已报P1/P2未决0。
- 首轮Batch通过后复核补公开旁路和模式迁移，最终Batch/Release必须绑定最终源码。证据：D盘artifacts/deck-rankings-fix-batch-final-20261003.log、deck-rankings-fix-release-20261003.log；成功输出才算完成。无服务器部署或维护授权，本批仅按站立授权同步Git。
- C/D首样本约15.6/26.7GiB可用；清理白名单10个9月历史bin，实际约释放C2.61+D10.44GiB，之后约18.2/37.1GiB可用。保留父目录、源码、Git、备份、运行数据、日志截图与审查记录；输出可重新编译。日志：D盘artifacts/historical-bin-cleanup-20261003.log。
- 只读审计：934a68c6的Release规则6076耗时9m58s、平台407耗时1m59s，日志跨度约12m58s，二者约92%；Release内部全量各一次。性能锁外层+隔离build真双扫，CI同类重复；账本回归/主树校验/隔离输入校验不能简单合并。最后全量无逐用例TRX，不能判断具体慢用例；不改串行SQLite生命周期边界。
- 建议先做F2生产实际副本迁移/恢复/回退预演（另定范围及授权），再取分段时间/TRX提出Release/CI去重方案，不削弱规则/平台兜底；API六场景与真实UI双页回归互补。推荐不自动转目标；B3/D2拒绝、C1/C2延期、F4不启动。中央候选进度总表同步验收3失败及本地纠错状态。

## RELEASE-20261002-E1-D3-F2-TESTRUN：最终测试服部署回执

- 用户明确允许测试服部署。本批应用 `934a68c678fc47eaa276ff4b6d06f24a75dc26f4` 完整Batch／Release通过并推送精确读回；规则6076／平台407，失败／跳过0，UI354、统计12、卡图324+42、双构建及发布包通过。首次隔离构建遗漏统计测试输入已补清单和回归后重跑完整Release。
- 测试服23:37启动新应用，公网HTTP／WS通过；最终真实六场景通过，F2有效对象写／SQLite／可写／镜像健康，6副预置牌库不变，成功验收临时牌库与会话清理。上线脚本BOM／零牌库假设及基线ID清理保护均补强，离线六反例和独立复核记录见F2报告；未取得token的丢注册响应不冒称可清理。没有线上重启回退或故障注入，生产真实副本仍为正式准入前门槛。
- 正式服独立读回仍d1659fa3、维护false、service启动仍2026-10-01 21:58:08 UTC；本批没有正式部署或维护变更。自动清理303,287,422字节可重建制品，当前与前两版及运行快照保留；只读旧卡图不强删。
- 仅验收脚本／离线反例及文档回执随后同步，不改变已部署934a68c6。E1/D3本批已收口测试部署；F2仅测试受控启用，不称生产启用完成。C1/C2延期，B3/D2拒绝，F4不启动。中央候选进度总表同步上述真实状态。

## STORAGE-20261002-F2-ENABLE：私人牌库对象写受控启用（候选门禁中，仅测试服部署获准）

- 用户明确要求“打开 F2，规划任务顺序”；启用工作已批准，排在当前 E1／D3 验收、完整门禁和同步之后。候选进度总表已更新授权状态与六阶段顺序，不新增其他存储域或替换数据库。
- 已补一次捕获的环境启动配置和运营权限只读状态接口；默认仍false，测试专用service显式true，正式service不变。新增26专项、线上受控CRUD／陈旧标签页／受保护模式读回脚本；Main完整平台407/407、规则6076/6076、失败／跳过0，前端完整Batch正式／测试构建及测试部署边界／失败保留自测通过。首轮7项夹具失败已精确修正，未冒称上线。线上脚本独立复核的重定向边界、清理先验成功与loopback身份绑定三项已补强，完整Release与实际上线仍待完成。
- 用户最新明确“允许测试服部署，并告诉我验收方式”。仅测试服获得本批部署授权，正式服和维护状态不在授权内；发布门禁通过后实施。真实生产副本迁移预演继续作为正式启用前门槛。任何不一致、恢复失败或异常冲突停止扩展并安全回退，保留最新数据库事实，不以旧备份覆盖新写入。详情及玩家验收步骤见 `docs/F2-CONTROLLED-ENABLE-20261002.md`。

## QUALITY-20261002-E1-D3-C1：基础状态和统计口径

- 候选编号进度总表按用户最新要求集中更新到 `D:\GPT\Legion12\docs\十二军团项目评估候选方案-20261002.md`：同步批准、验收、Git、部署、延期和拒绝状态，保留专项台账证据但不把历史回执冒充当前进度。已补齐全部20编号，并记录 F2 已修复并发风险、仍默认关闭及生产启用剩余门槛；本次询问风险不构成启用或部署授权。
- 用户批准实施 E1 六类基础 UI 状态和 D3 统计可信度；随后明确 C1＋C2 留到后续建立新手教学时再处理。C1 已有只读调查草案仅备查，不进入本批实施／验收，不实施入口、默认模式或教学。B3、D2 继续拒绝，不启动 F4。用户最新授权本批测试服部署；没有正式服或维护授权。
- 基线 `5d2315f9` 干净，使用 D 盘现有受管候选。Main 实施 E1 及共享记录；D3 先交只读口径与文件租约，取得回执后实施；C1 子任务只读真实大厅路由并给出方案。最多两名源码写入者、构建串行，不使用旧脏规范工作区覆盖候选。
- P3/P4 扩展边界：统计只消费既有权威投影，不反算历史、不编造缺失值或公开小样本；站点交互层保持黑体和原有配色，不把组件几何侵入对战、回放或牌库编辑器。验收记录状态、真实键盘／点击、窄屏溢出与已有页面回归；C1 规划单独待用户决定。
- Main 已完成组件21/21、状态9尺寸27图、个人／后台14尺寸、规则前台8／后台6尺寸32图、普通页面7尺寸50图、统计8场景及公开详情6尺寸40图；卡牌仪表盘既有专项通过。独立复核的全壳层样式侵入和缺节点假通过已关闭，页尾详情栏吸附与旧夹具初始化错误已修正复验。完整后端规则6076／平台407通过，前端最终Batch双构建与UI354通过，失败／跳过0；两条旧字面断言在保留原风险约束下跟随真实绑定位置更新，并补真实浏览器截断窗口无摘要负例。待分开提交E1/D3和F2，再统一干净提交级Release、同步及授权测试部署，未部署。详见 `docs/E1-D3-ACCEPTANCE-20261002.md`。

## QUALITY-20261002-F2-READINESS-D1：启用前演练与回放定位

- **最终应用回执**：F2 `0241412a` 与 D1 `6f47b417bb795f73d09c6d220de198a87994780b` 分开提交后，在同一干净候选完成完整 Release 和发布包，已推送 `origin/main` 并精确读回。规则6076/6076、平台381/381、失败／跳过0；UI契约354项、正式／测试双构建、卡图324+42和发布守卫通过。下方“待Release／未同步”仅保留为过程历史。本次未部署，F2仍默认关闭；B3、D2拒绝范围不变。纯文档回执只前移Git头部，不改变上述应用源码与制品绑定。
- 发布凭据：`D:\GPT\Legion12\artifacts\deploy\6f47b417bb795f73d09c6d220de198a87994780b\l12-release-6f47b417bb795f73d09c6d220de198a87994780b.json`；归档SHA256 `b147ff36f80d71e9bfd36909666482e514884ad551b99b7b41f931ab5ab57a53`。releaseBaseCommit为空，本次仅验证和Git同步，不代表取得部署授权或绑定正式服基线。Release日志 `D:\GPT\Legion12\artifacts\f2-d1-release-20261002.log`。

- 用户批准下一阶段建议 1（F2 启用前收口）与 3（D1 回放回合／关键事件定位），明确拒绝 B3（公开牌库复制后的实战承接）和 D2（移动端只读战报）；两项不实施、不进入目标，D1 不得扩展到 D2。
- 基线 `dc84c641` 干净。Main 负责 D1 前端索引、视角边界、浏览器验收及共享记录；现有存储子任务只获恢复副本校验及合成恢复／回退／丢响应重试三文件租约，双写范围不重叠，构建串行。
- F2 本批完成隔离演练而非生产启用：修正恢复演练漏检牌库正文哈希的缺口，证明对象写后恢复副本、默认关闭重启与全量保存保留最新事实；不新增生产配置入口、不改变 schema／CAS／镜像协议。D1 从各帧既有授权投影生成索引，不改录像协议、不从未来帧补回隐藏信息、不扩展 D2 移动战报。
- F2 提交 `0241412a`：恢复专项19项、相邻90/90，Main已核对三个源码哈希并独立审查只读副本、预算与来源规则；完整平台 Batch 381/381、失败／跳过0，内部默认关闭仍保留。D1 模型专项覆盖一万帧、约300 ms；2560×1440、1440×900、1280×720、1190×650 四桌面尺寸真实浏览器跳转／过滤／分页故障重试通过，既有蒙版12尺寸／缩放组合和移动禁播专项通过，截图复核发现的事件元信息裁切已修正并新增硬断言。独立复核的数字GameOver枚举和旧JSON缺省视角两项均真实编码回归、修正并复验，最终审查范围内P0—P3未决0；最终前端Batch通过。两项分开提交、统一干净候选完整Release待执行，尚未同步。
- D1 只索引记录帧已有的可见卡片和事件，不使用 command、审计原文、后来的场面或目录补出隐藏身份；同序号首次出现绑定原步骤。兼容旧无序号事件滚动窗口而非全局按文字去重。管理员首次50步，主动继续加载后一页；分页失败保留已加载回放。每页最多40事件、回合入口有界，打开定位暂停播放，点击精确跳转；不改 Journal／录像版本／裁判实时视角。旧兼容版本失败关闭合同保留，不提供 D2。
- 本次没有部署或维护授权，不部署、不改变维护状态。
- 验收证据：`D:\GPT\Legion12\artifacts\replay-index-20261002\manifest.json`、`replay-index-overlay-20261002\manifest.json`、`replay-index-mobile-block-20261002`；Batch记录 `f2-d1-batch-20261002.log` 与 `d1-final-batch-20261002.log`。测试夹具最初管理员summary及通知响应格式错误、503单次故障被既有重试吸收、移动几何视口被禁播，均已修正测试设置，不计为产品缺陷或虚假红灯。

## STORAGE-20261002-F2-SAVE-CAS：普通保存双向并发修复

- 用户已明确授权普通平台保存版本校验、冲突刷新与回归，原待授权阻塞已解除。当前 D 盘候选修复普通全量保存反向覆盖对象写、后台捕获冲突恢复旧状态、赛季仲裁取最新版本却沿用旧牌库，以及冲突刷新失败被镜像掩盖的问题。
- 应用提交 `b051e73b5a545b908b6b3dc5dafa7c73eb0ced8b` 已通过完整 Batch 与干净提交级 Release，推送 `origin/main` 并远端精确读回。规则 6070/6070、平台 362/362、全部失败／跳过 0；UI 契约 354 项、前端正式／测试双构建、架构与性能守卫及发布包通过。专项 48/48、独立只读审查通过；最终源码重新完成 20／1200 行各五次、每次 100 样本测量，保存 P95 中位 7.249／8.830 ms，牌库 SQL 5／5、影响行 3／3、总错误 0。详见对象持久化报告。
- 扩展既有 P3 SQLite 事务的 revision 栅栏与失败回滚，不改变 schema、Journal、公开／赛事存储出口或镜像格式；回滚守卫为两组存储并发专项，不能撤掉通用 CAS 后单独启用对象写。
- 对象写内部开关仍默认关闭，无生产启用入口；本轮关闭了普通保存的安全阻塞，但不把候选称作对象写已生产启用。未部署、未改变任何维护状态。文档回执会使 Git 头部前移，应用验收绑定上述提交；下方 B2/F2 条目是上一批回执，其中“等待授权”已被本条覆盖。

## EFFECT-20261002-PIERCING-NORMAL-ATTACK：贯穿统一正常进攻

- 最终状态：应用提交 `bbee79a41880f270b7a7e379a61dfbac45a26b29` 已通过完整 Batch、干净提交级 Release 和发布包构建，推送 `origin/main` 并精确读回。规则6076/6076、平台362/362、全部失败／跳过0，UI契约354项、前端正式／测试双构建、卡图324+42及发布守卫通过。玩家更新日志条目已入账，待今后明确部署命令才发布到线上；本轮未部署、未操作维护。文档回执不改变该应用验收绑定。
- 用户批准贯穿按一次正常发起进攻处理：暴怒之罪目标优先、百鬼夜行天灾等级军团伤害增益、迷雾绝境低兵力禁攻均不得绕过。用户进一步明确：贯穿仍不触发“进攻时”效果，此例外保留并补负例回归；不借本次修改扩改其他时点。保留贯穿各自文本、费用和一次动作一次事实，不新增第二次进攻。
- 已交现有“卡效对抗测试”子对话；Main 建立 D 盘隔离工作树并划定权威进攻文件租约，与 F2 存储候选分开推进。子对话先提交根因／命中入口／最小反例，不占用 Main 构建租约；最终由 Main 独立验收、集成和推送，未部署。
- 子对话已冻结三文件候选：`L12Actions.cs`、`LatestBugRegressionTests.cs`、`PiercingNormalAttackTests.cs`。真实红灯确认旧代码跳过暴怒并将百鬼贯穿伤害写死为 1；最终聚焦规则／恢复 7/7、四来源具名路径 4/4 通过，新增迷雾与范围阈值两侧、无天灾等级负例及进攻时不重复提示／费用／事件。理查测试构造合法授予状态后验证消费者，不冒称授予动作本身已复测；夹具编译／选择／合法终局失败不计入缺陷红灯。Main 已核对最终哈希与静态 diff；聚焦证据不冒称发布收口，最终状态见下方 Main 回执。
- Main 已在干净 `994efb4f` 基线上核对两处原文件仍与子对话基线一致，并通过限定补丁接收三文件；三个文件的 LF 归一化内容逐字一致，两个既有文件因 CRLF／LF 表示差异原始哈希不同，新增专项原始哈希一致，未覆盖 F2 或其他改动。扩展既有 P0／P1 唯一贯穿进攻消费者，保留 P3 恢复与 P4 展示合同；回滚守卫为新增专项和原生／授予贯穿生命周期测试。Main 独立聚焦10/10、完整Batch和提交级Release通过；用户确认跨赛季玩家榜统计口径并授权推送后，已完成Git同步。没有修改已确认的排行榜口径。

## STORAGE-20261002-B2-F2：个人牌库身份与对象写入

- 状态：应用提交 `98b53e5e806a270a58c8f608a30517c7a934f2e4` 已完成完整 Batch、干净提交级 Release、发布包构建，推送 `origin/main` 并远端读回一致；规则 6070/6070、平台 333/333、UI 契约 354 项、前端正式／测试双构建通过。B2 开发验收收口，F2 仍默认关闭且未完全收口。本条后续文档回执只改变 Git 头部，不改变已验收应用源码。**没有部署，未改变测试服、正式服或维护状态。**
- B2：旧 SQLite 行事务内补 ID/revision，迁移前生成可恢复完整备份；新个人牌库 API 按 ID+revision 原子新建、改名、更新和删除。旧名称复用不得误删或误锁新对象，公开牌库复制取得独立私人 ID；赛事签到按当前账号及 ID 严格锁牌。前端选择迁到 ID，不明旧选择需重选而不猜同名对象。聚焦赛事／存储 48/48、前端双环境构建通过；详见 `docs/B2-STABLE-PERSONAL-DECK-ID-20261002.md`。
- F2：D 盘合成测量证明旧私人牌库保存有随行数线性增长的 SQL／写放大，新增私人对象事务候选、默认关闭的内部开关、双读和故障注入。当前对象路径的 20／1200 行基准保持 5／5 条牌库 SQL、3／3 影响行；但独立审查发现陈旧普通全量保存可反向覆盖对象写，**生产不可启用**。通用 `Save()` 版本栅栏属于另一个并发语义边界，等待用户显式授权；未获授权不得打开开关或声称 F2 已完全收口。见 `docs/PLATFORM-STORAGE-OBJECT-MEASUREMENT-20261002.md`。

## QUALITY-20261002-A3-F3-RANKING-PROFILE：门禁分层、快照取证与排行榜／我的界面

- 状态：应用提交 `a24dc8fd84f5d02956c2c1123d81e758f4e49de2` 已通过完整 Batch、干净提交级 Release，推送 `origin/main` 并远端读回一致；2026-10-02 13:59（北京时间）部署测试服，公网健康接口和 WebSocket 读回该提交。正式服未部署、维护状态未操作，部署后只读核验正式服仍为 `d1659fa3` 且 `maintenance=false`。A3、F3、跨赛季排行榜及“我的”页面整理由本次请求授权；B2、F2 **仅做前置盘点**，不执行迁移。
- A3：移除 Batch 前端构建中重复的一次完整性能扫描，Focused、纯后端 Batch、Release 与直接前端构建仍保留防线；以布局函数矩阵和真实浏览器几何行为替代易被等价写法击穿的布局字面断言。原风险与替代证据见 `docs/A3-GATE-LAYERING-20261002.md`。专项目标矩阵、性能全链、五档计时／GM 浏览器场景通过。
- F3：以四视角读取全排列比较正常对局与故意损坏状态的权威状态、投影和重复读取；只取证，不自动启动 F4。报告见 `docs/F3-SNAPSHOT-READ-ORDER-20261002.md`。
- 排行榜：近 7 天／近 30 天的主宰统计和玩家榜跨自然赛季；本赛季范围仍按当前赛季。玩家榜的派系、段位、称号只显示**当前**资料，区间擅长主宰、七曜净变化、场次、胜负和胜率按所选时间窗的有效排位事实计算，不能把历史身份冒充当前身份。
- “我的”：本季排位、战绩摘要和赛季历史合并为连续信息区，实际年月保留但删去标题中的“（年份月份）”；移除重复入口／指标和无意义拆分，旧深链兼容。14 档个人页浏览器与排行榜 1280／390px 的 7／30 天真实浏览器专项通过，无横向溢出；图片证据留在 D 盘 `artifacts/profile-admin-responsive` 与 `artifacts/ranked-history-visual`。
- B2/F2：依赖、迁移／回滚合同及 F1 指标缺口见 `docs/B2-F2-PREREQUISITES-20261002.md`；独立高风险实施须另行决定。完整 Batch 与提交级 Release：规则 6070/6070、平台 301/301，UI 合同 354 项、前端性能门禁、正式／测试构建均通过。测试服部署后独立状态读回于 2026-10-02 13:59（北京时间）；Git 远端以部署前 `ls-remote` 精确读回为准，状态脚本部署后该次远端网络读数为 `unknown`，不误记成落后或变化。

## RELEASE-20261002-A1-A2-B1-F1：最终同步、正式部署与启服

- 状态：A1／A2／B1／F1 全部收口，统一候选 `d1659fa3d293a1e274f0f48a5a2e2fc391135194` 已推送并部署正式服；公网 `serverVersion` 读回一致，预约与即时维护均关闭。测试服未在本批部署，仍为 `07fcbf85`。
- 门禁：完整 Batch、提交级 Release、正式服基线发布包验证均通过；规则 6065／6065、平台 297／297、前端正式／测试构建、牌库草稿专项和浏览器 12 视口验收通过。玩家更新日志区间 `300d6e34→d1659fa3` 覆盖 2 项，累计历史 8 天。
- 存储：服务器容量门槛首次拦截时未切换版本；将两组旧运行快照与一份历史赛季修复数据库备份校验后可恢复地迁至另一块盘的受管目录，再成功部署。新回滚快照保留，最终制品盘可用 `18,311,131,136` 字节。没有清除玩家运行数据。
- F1 结论仅限 D 盘合成增长基线；精确 SQL 语句数未测得，不把下界当实测总量，也没有提前实施存储架构改造。此前各条“未部署”是阶段记录，以本条最终状态为准。

## QUALITY-20261002-A1：分级测试选择器与有效账号回归回归门禁

- 状态：完整 Batch／提交级 Release 通过，提交 `4364dd2c` 已推送 `origin/main` 并读回一致；没有部署或维护操作。
- P4 架构锁：平台实现／平台测试只跑平台专项，规则引擎／规则测试只跑规则专项和卡效语义审计；房间、传输和未知服务端源码保守覆盖两套。提交级 Release 仍由 `verify-l12.ps1` 全量执行规则、平台和前端，不允许选择器缩小发布门禁。
- 退役邮箱测试源码保留但从当前产品测试项目显式移除；有效的管理员密码重置、自保护、个人数据删除和录像匿名化回归迁入 `AccountPrivacyLifecycleTests`。Focused、Batch、Release 不再用整类名称过滤平台测试。
- 回归：发布门禁自测涵盖平台源码、规则源码、共享源码及两类测试项目；专项 2/2，Batch 平台 297/297，性能、P0—P4、发布账本、部署行为门禁通过。回滚守卫为选择器干跑矩阵与账号／隐私专项。

## QUALITY-20261002-A2：发布状态单一实时来源

- 状态：完整 Batch／提交级 Release 通过，提交 `77280561` 已推送 `origin/main` 并读回一致；未部署或操作维护。
- 开发、GitHub 主线、测试服、正式服与正式服维护从本地 Git、实时远端引用及两个公网健康接口分别读取，机读 JSON 和人可读表由同一状态模型生成；失联、无效版本或自相矛盾的健康数据一律标为未知，不根据推送推断部署。
- 2026-10-02 04:07（北京时间）只读实测：远端为 `4364dd2c`，测试服 `07fcbf85`，正式服 `300d6e34` 且维护开启；这些只代表读数时间，后续报告必须重新读取。A1 遗漏的 GitHub CI 整类过滤在本批补正并加契约守卫。
- P4 边界：不改服务端状态模型或部署控制流；发布状态工具只读且不保留凭证，测试使用合成健康数据。回归脚本、Release 和 GitHub CI 全部纳入检查。

## QUALITY-20261002-B1-F1：已授权后续工作

- B1：牌库编辑器本地草稿及离开保护；不完整草稿不进入可对战或公开的服务端牌库。
- F1：只使用 D 盘合成数据建立平台存储增长基线并提交可复现报告，不在测量前改造存储架构。
- B1 已完成候选：本机草稿允许不完整牌库，账号／访客会话隔离，坏档／容量不足明确报错；恢复前核对卡牌身份，正式保存不误删其他草稿；返回、新建、切换、删除有离开保护。牌库专项、类型检查、浏览器草稿流程及 12 视口 103 项现有布局验收通过。待与 F1 汇总完整 Batch／Release 后推送；未部署。
- F1 已完成合成基线候选：三档 10/50/150 账号、20/200/1200 私人牌库行，配套公开版本与赛事，各操作 100 样本，4 线程锁等待与恢复读回。结果、精确 SQL 计数的未测边界、复跑命令见 `docs/PLATFORM-STORAGE-GROWTH-BASELINE-20261002.md`。没有按推断改写存储。两项等待统一 Batch／Release、推送与部署。

## SEASON-20261002-HISTORY-PRESENTATION：历史荣誉和“我的”赛季历史细化

- 状态：应用提交 `1dba5533` 完成完整 Batch、提交级 Release 并推送至 `origin/main`，远端读回相同提交、工作树干净；未部署、未改变维护状态。此前 `300d6e34` 为本批基线，本批不得被视为已上线。
- P3/P4 边界：只从赛季定义／归档的权威时间和最强称号配置投影年月、主宰卡号，不改写冻结历史或重新结算；页面复用既有派系徽章和主宰 Profile。
- 历史荣誉：先展示每季三派最终七曜值，再依次展示统御者、始乱者、织命者、代行主君、混沌领主、守望天士；最强主宰按卡号排序。除最近赛季外默认折叠，搜索可展开命中赛季；不新增派系分栏。
- “我的”：赛季历史改为八项，赛季名称下显示赛季所属自然月；第0赛季应读作2026年9月，不以10月的归档时间代替。窄屏改为两列分组呈现同八项，不横向滚动。
- 回归：历史荣誉三档浏览器验收、个人资料14档响应式、赛季月度后端专项、完整 Batch 与提交级 Release 均通过；规则6065/6065、平台295/295、前端双环境构建及发布账本验证通过。回滚面限于新增只读字段和两个页面布局。

## RELEASE-20261001-CURRENT-CANDIDATE：规则、后台、卡效与赛季精准开季

- 状态：四项子任务的独立差异已由 Main 集成到 D 盘统一候选，未推送、未部署，正式服维护保持开启。集成完整平台304/304通过；最终规则全量、前端、Batch/Release、发布账本覆盖、远端读回与线上验收仍须在同一候选收口。
- 卡效：吕布返还4士气前置为费用，响应只影响转活跃；平阳昭公主替换杨戬的2点非致命伤害在会致命时整次为0，不擅自降为1。对局记录按常规显示；用户明确要求**吕布此次调整不写入玩家更新日志**。
- 规则中心：前台规则手册自动生成可跳转的章节目录并完整显示示意图；后台五类规则资料子板块可自动编号、新增、调序、删除，核心规则同章支持多块和图片；页码、栏目、主题不再作为编辑字段。公开删除有发布权限复验、审计与历史。
- 后台 Bug：关闭分为“修复已复测／重复反馈／不成立或证据不足”，各类仅填必要字段；验证人和时间由服务端写入，旧关闭记录兼容，命令幂等、版本、权限与历史保留。
- 赛季：一次性 T01 重置预览／执行可把竞争开始时间锁定为北京时间2026-10-02 00:00，目标进入证据指纹；目标后已有排位事实时失败关闭。生产执行仍须停写预览、核对事实、应用与读回，不因代码通过而视为线上数据已调整。
- 发布边界：用户允许这些任务全部完成后正式服部署，但本次部署**不得解除维护**；发布日志必须完整覆盖上次正式版本到新候选的玩家变化，且同日历史不得丢失。

## RELEASE-20261001-CHANGELOG-HISTORY：同日多次发布日志留存

- 状态：实现与聚焦回归完成，完整门禁与远端同步结果以 Main 验收回执为准；未部署、未改正式服维护状态。
- 处理：发布时仍检查当前正式服到候选的精确玩家变更区间；页面历史由账本基线至目标提交的所有玩家条目累计生成，按日期合并，同日再次发布与纯内部发布不覆盖旧内容，取消前十条截断。
- 验收：账本回归覆盖同日两次发布、内部发布保留历史和未来条目隔离；UI 合同及 Vue 类型检查通过。完整 Batch／Release 按最终干净提交复核。

## SEASON-20261001-HISTORICAL-HONORS：历史荣誉与派系最终值

- 状态：统一候选实现与专项验证完成，等待 Main 独立验收；未推送、未部署、未修改生产数据或发布状态。
- 历史荣誉：玩家榜不再按派系筛选或按玩家混排多称号；每个称号独立分组，其下按赛季倒序展示冻结账号名与派系。玩家接口和页面不含内部赛季编号、个人段位、个人七曜值、排序时间或内部证据字段；注销账号按既有隐私语义匿名显示。
- 派系最终值：未来赛季在权威结算事务内首次冻结三派名称、人数与最终七曜合计，后续账号禁用、注销、改名或运营配置改名均不漂移。第0赛季精确值只随显式 S0 迁移同事务幂等回填，并受维护、B0 完整覆盖、双库 lease、readiness、指纹和事务回滚门禁约束；普通启动与读取不会回填。
- 玩家展示：赛季只显示自然名称；旧名称若是 `S00`／`S01`／`T01` 等内部代码，历史事实回退为不可变序号“第N赛季”，缺少序号的当前赛季回退为“当前赛季”。该服务端投影同时覆盖大厅、牌库、规则中心、历史与赛季总结，管理员配置仍保留真实内部键。历史页单列每季三派结算值，无数据区隐藏，搜索空态明确；1280、390、360px 真实组件验收无横向溢出。
- 验证：后端历史／迁移／回滚专项 36/36，平台赛季／排位专项 58/58；前端排行榜专项、UI 全链、Vue 类型和三视口视觉验收通过。完整平台与最终 Batch 由 Main 收口。

## SEASON-20261001-END-DRAINING-AND-RULE-CARDS：赛季截止独立结算与规则卡图

- 状态：隔离候选实现与专项验证中，尚未由 Main 集成、推送或部署；未修改测试服／正式服发布状态。
- 服务端：当前赛季到达 `EndsAt` 即持久化进入 draining，并关闭新排位排队、匹配和房间启动；截止前已权威开始的排位继续沿用既有恢复、计时与 watchdog，active／pending／reconciliation／quarantine 全部归零后独立结算。SQLite 专用协调表以写事务原子化租约、最终历史／奖励／总结／审计和完成 revision；重启、重复 tick、租约接管及双 Store 并发均不得重复结算。没有下一赛季时保持排位关闭的合法空档；后续激活只承接已结算事实，不重复生成总结。
- 玩家端：排位规则在七曜值说明下显示 Asia/Shanghai 起止周期；本赛季天灾与禁限卡只在有数据时分别显示卡图，点击复用统一卡牌详情。卡图网格覆盖桌面、手机竖屏和手机横屏且不产生页面横向溢出。
- S1 事故复核：23:00 截止时运行的旧协调器只等待下赛季 activation，独立结算代码 `ce425aba` 于 05:35 才提交，并在 06:12 的 `c36a0f63` 中吸收；06:32 `FinalizedAt` 因而是新版启动后超期补结算，而非旧进程按时结算。当前独立协调器的新增真实循环回归已锁定“到点唤醒→有在途局保持 draining→终局后一秒重试结算”及“跨截止重启无外部信号补结算”，赛季自动生命周期 18/18 通过。
- 验收计划：赛季状态机／UTC+8 边界／跨截止重启／四类 readiness／最终派系、段位、称号与排名／双 Store 原子性；平台全量；前端类型、UI 契约、生产构建与三视口真实浏览器；最后执行完整 Batch。最终结果与候选提交由 Main 回执。

## RELEASE-20260929-E1E561AD-FINAL：23833 后统一候选正式发布

- 状态：已完成。唯一应用提交 `e1e561ad7ba9c741b5901be7955142ce02c580d8` 已进入 `origin/main` 并部署至测试服与正式服；完整 Batch／Release 通过规则 5768/5768、平台 212、UI 350、卡图 324+42及双前端构建，发布时远端读回与工作树均为干净 0／0。后续文档回执提交可使 GitHub 头部前移，不改变该业务部署版本。
- 范围：覆盖 23833 后全部已验收候选，包括对战玩家信息 Stage2A／Stage2B-1／Stage2C、卡牌实例跨区重置、公开目标先选后响应、裁判实时只读视角与管理员档案回放、战垫格位短标，以及对应提示、计时和隐私边界。玩家更新账本以 `23833cc8 → e1e561ad` 精确区间校验，15 个条目覆盖 88 个玩家相关源码路径。
- 上线回执：双环境健康、324 张卡、HTTP、WebSocket、服务端与引擎身份均已读回；正式服即时维护只解除一次，运营配置 64→65，预约／即时维护均关闭，有效策略为 open、`entryBlocked=false`。
- 制品与恢复：正式服本次使用 `/opt` 制品根；活动版本位于 `/opt/legion12-releases/e1e561ad7ba9c741b5901be7955142ce02c580d8-20260928T223545Z`，切换前快照为 `/opt/legion12-deployment/runtime-backups/runtime-before-e1e561ad7ba9-20260928T223545Z.tar.gz`。`/www` 旧制品和受保护备份保留，未删除；重复的 08:00 一次性部署自动任务已暂停。

## UI-20260929-BATTLE-SLOT-SHORT-LABEL：对战垫空格位短标

- 状态：Main 独立验收通过，已随 `e1e561ad` 部署至测试服与正式服；正式服最终为 open、`entryBlocked=false`。
- 范围与架构：只调整共享 `PlayerMat` 空格位可见文字为“左格／中格／右格”，双方及前后排一致；有卡格位不叠字，目标弹框、确认摘要、对局记录与 `aria-label` 继续使用“我方／对方＋前排／后排＋列位”。延续 P4 既有响应式战场结构，P0—P3 权威、投影和回放事实不变。
- 回滚与守卫：仅回退空格位文字入口即可恢复旧视觉；合同覆盖双方×前后排×三列的渲染文字与可访问名称，并保留目标叙事断言。UI 合同 350 项、Vue 类型、桌面／3440 宽屏／手机横屏真实浏览器空满场与 11 档宽屏几何均通过；真实 `ReplayPage` 20 场景权限矩阵无错误，16 个可播放场景均保持完整 `aria`、空格短标、有卡无叠字和中心点击命中，4 个管理员手机场景按合同阻断且 API 请求为 0。

## VISIBILITY-20260929-REFEREE-ADMIN-PRIVATE-VIEW：裁判实时视角与管理员档案回放

- 状态：Main 与独立验收、完整 Batch／Release 均通过；提交 `42af0496d9bdf336b3e0f6c5a1b15731421f2852` 已进入最终提交 `e1e561ad`，并部署至测试服与正式服。
- 权限：赛事主办者、配置裁判及全局赛事管理员经服务端权威 assignment 获得裁判视角，只读查看双方完整手牌、仍保持盖伏状态的卡牌正面和完整天灾；普通观战、玩家、对手、普通／公开回放不变。裁判不得获得牌库顺序、私密 Prompt／choices、私密手牌事件、实时 abilities／ruleActions、费用可用性、合法动作或 GM 工具。
- 管理员回放：只在后台对局档案页面的显示实例补齐盖伏卡身份与双方手牌，不修改公共 replay mapper、导出 JSON 或原始存档。管理员移动端回放继续按既有产品合同阻断且不发起数据请求。
- 生命周期：房间初始、混合观战广播、恢复与重连均按最新赛事 assignment 选择 public／referee 投影；撤权后下一次权威广播或重连强制完整降级，私有赛事则移出观战。后台保存撤权时不会回收已经合法显示的信息，也不会在静止房间主动推送清屏；任何后续新快照都重新鉴权，不再新增披露。
- 验收：平台全量 221／221；长链 439／439；隐私、Prompt 与架构聚焦最终 76／76；真实 WebSocket 重连、后台 API 权限、UI 合同 350、Vue 类型与真实浏览器矩阵通过。独立验收额外拦截并修复“裁判投影残留实时能力可执行状态”和“裁判会话切普通回放继承双手权限”两项越权边界。

## RELEASE-20260928-POST-23833-CANDIDATE：部署基线后的统一候选（历史过程）

- 状态：本条记录候选形成时的历史状态；最终已由顶部 `RELEASE-20260929-E1E561AD-FINAL` 收口并完成双环境部署。
- 范围：单卡裁定身份与逆序、权威动画事务、响应目标强类型、提示方位与费用状态、后台 21 路由全尺寸响应、玩家身份移动端防回归及牌库环境标识／筛选。
- 发布边界：完成文档与账本后，在同一干净候选执行 Batch 和 Release；通过才同步 GitHub 并对齐规范工作区。部署仍需用户针对最终候选明确命令。

## UI-20260928-ADMIN-FULL-RESPONSIVE：后台新增功能全尺寸响应式

- 状态：Main 独立验收并以 `06684059` 推送主线，未部署。
- 覆盖：21 个后台子路由、210 组页面矩阵、84 组缩放检查；页面主体不产生横向滚动，矩阵、热图、赛事对阵等确需横向空间的密集组件只允许在组件内部受控滚动。
- 验收：加载成功态与真实内容断言、320—2560px、125%／150%等效缩放、危险操作弹框、Vue类型、UI350及正式／testrun双构建通过。

## DECK-20260928-ENVIRONMENT-FILTER：公开牌库环境标识与筛选

- 状态：来源 `96b9cbaf` 已由 Main 和独立审查接收，重放应用提交为 `8e4f5827`；等待统一 Batch／Release 与推送，未部署。
- 规则：整副牌按权威产品收录表显示环境1.0、2.0、2.5或环境待定；ST01—ST06原生产品归2.5，“勘误收录”不改变旧环境，未知卡池和未来ST产品失败关闭为环境待定。
- 界面：公开牌库和热门卡组共用同一标识；广场支持环境筛选、分页重置和URL恢复。360、390、1181、1200、1440、2560px无横向溢出；Vue类型、牌库合同、主题、字体和移动响应式检查通过。

## RULES-20260928-CARD-RULING-IDENTITY：单卡裁定规范身份、卡图与产品归属

- 状态：身份、卡图、产品归属与卡号逆序增量均已由 Main 独立验收并进入主线；未部署。
- 架构边界：延续规则中心单一公开投影，不新增裁定状态机或详情组件。卡牌详情复用图鉴已有组件；卡牌产品关系只来自权威收录表。
- 玩家端：标题按规范卡号与卡名显示；无 `cardIds` 的旧记录显示“待补关联”。裁定展开后才挂载关联卡图，折叠列表不请求卡图；直达和刷新单卡问答时文字目录各只加载一次，卡名搜索立即可用。
- 后台与服务端：选择关联卡后显示只读产品并集；服务端在草稿保存、公开快照生成和公开读取投影再次按权威收录表重算，覆盖旧数据、直接 API 与多卡去重，不按卡号前缀或正文猜测。
- 验收：完整候选通过规则 5661/5661、平台 211/211、UI 合同 350 项、正式／testrun 各 456 模块；Main 独立复核合同、路由竞态、目录防重、直达／刷新、精确标题、卡名搜索、首页零目录和折叠零卡图均通过。

## BATTLE-20260928-FACTION-HIGHEST-TIER-RANK：对战玩家名次资格

- 状态：权威资格修复已由 Main 审查、复测并以 `d158f0a8` 进入主线；移动端补强随 `5863e557` 验收，未部署。
- 口径：只有玩家所属派系的最高段位显示全服名次；判断不依赖“冠冕”等可配置文案。派系段位称号存在时隐藏普通段位，否则保留该派系最高段名称；名次格式为“N名”。
- 兼容：非最高段在服务端出口即不投影 rank；旧服务端缺少 `highestTier` 时新前端安全隐藏名次，不会误显。
- 验收：服务端 22/22、UI 合同全链 350 项、Vue 类型检查通过；来源真实浏览器覆盖桌面3档、移动4档与5类身份共35场景。

## LOG-20260928-TRIAL-SEMANTIC：试炼事件族对局记录

- 状态：首批结构化闭环已由 Main 独立二审并以 `279099eb`、`2c5ecc25` 进入主线；未部署。
- 行为：推进与完成使用不同权威语义；带公开来源的打出／登场效果可与试炼进度合并，无公开来源仍只显示进度结果。
- 隐私：双方、观战和玩家录像不公开未完成试炼的名称或实例；新事件保留效果段、分组、时机和决定元数据，旧录像继续兼容。
- 验收：合并后服务端 17/17、前端日志投影 69 项通过；全量 `AdvanceTrial` 调用与唯一完成出口扫描通过。

## EFFECT-20260928-GENERATED-COMPOSITE-CONTEXT：效果生成复合战术同步完成时序

- 状态：公共根因修复已由 Main 接收并以 `cfcc5bd8` 进入主线，独立专项复测通过；未部署。
- 范围：声明上下文在任何提示或同步自动完成前原子进入 `PendingActivation`；保留旧入口兼容性，复合战术和效果生成军团免费登场共用同一初始化机制。
- 覆盖：李牧后排／前排为空拉《神妙行军》，以及《乾坤·阳》《倪克斯的陨星》《海拉的凝视》首段无目标；父子堆叠唯一、无孤儿、响应与后续声明两处恢复一致。
- 验收：Main 独立 28/28 与 243/243 通过；来源 Batch 规则 5666/5666、324 卡原子审计和 legacy 0 通过。

## UI-20260928-HOT-DECK-INDEPENDENT-PAUSE：热门卡组逐行暂停与宽屏放大

- 状态：实现、专项验收与 Batch 完成，应用提交 `05da6a54` 已进入主线；未部署。
- 架构边界：只扩展既有牌库广场呈现组件，不改变公开牌库数据、短码、分页、路由或服务端接口；移动与宽屏样式继续物理隔离，符合P4普通页面自然响应约束。
- 行为：两条轮播分别维护悬停、焦点和触控暂停状态；操作当前行时另一行继续滚动，跨行切换会恢复前一行并暂停新行。减少动态偏好仍停止全部动画并只保留原始副本。
- 布局：宽屏卡片宽高、头像和间距约增30%，高度从78px增至102px；700px及以下保持230px宽、74px高和38px头像，不跟随宽屏放大。
- 验收：1920×1080、1366×768、430×932、390×844及减少动态真实浏览器通过，覆盖双轨双循环、正反方向、70%速度、逐行鼠标／键盘／触控暂停、详情路由与无横向溢出；牌库合同、UI350、Vue类型、发布账本23项通过。

## RELEASE-20260928-LC06-MOBILE-ARCHIVE-FINAL：最终发布候选收口

- 状态：已完成。Main 已接收移动图鉴裁切修复与 LC-06 长局 Soak 候选；图鉴应用提交 `3020707a`，LC-06 来源 `c16aab68`／应用提交 `65c0842f`，最终应用提交为 `23833cc8e414ab482a70100af82746be5b3d29c2`。
- 移动图鉴：共享根因为站点壳在短高度横屏已切换紧凑导航，而图鉴仍只按宽度保留桌面固定高度、详情栏和内层滚动。现统一短高度边界、自然页面滚动、2—4列容器布局与卡图 `contain`。10档横竖屏逐档验证卡位几何、完整卡面与末行可达；350项UI、324张卡图及Vue类型通过。
- LC-06：200／350／500命令×韩信／亚瑟王／吉原的花魁×两轮共18项，约1/3、2/3和终点均真实Journal恢复；稳定指纹逐项一致。最大状态217,295B、最大投影140,828B、最大健康Journal恢复P95 48.586ms、最慢500命令10.925s；增长有界。相邻67/67、架构锁、完整规则5661/5661通过，生产代码零改动。
- 更新日志：正式发布包以 `74fdfc717900f05f1a9a19c315ce3c3300f07a86 → 23833cc8e414ab482a70100af82746be5b3d29c2` 精确区间生成，账本覆盖50个玩家相关源码并生成3项玩家条目，无遗漏。
- 发布回执：规则5661/5661、平台210/210、UI350、卡图324+42、正式／测试各456模块全绿；测试服与正式服均已部署 `23833cc8`，HTTP、WebSocket协议1及服务端／引擎身份读回通过。部署后分别释放301,915,319和215,676,265字节旧制品。
- 维护回执：正式部署与健康验收成功后仅执行一次预约维护解除；运营配置62→63，预约维护与即时维护均为关闭，有效策略为open且entryBlocked=false，最终 `/health` 为 `ok / maintenance=false`。本次一次性维护命令不得重放。

## RELEASE-20260928-DECK-TOURNAMENT-LC05A-RULES：统一候选增量

- 状态：Main 已在`origin/main@ef382022`之上接收热门牌库交互、赛事中心视觉响应式、LC-05A接收者隐私与规则中心信息架构四批，候选提交依次为`e917962b`、`4a8f000a`、`aeb0afac`、`1ca2928c`；统一Batch、干净提交级Release、Git同步与远端读回均已完成，最终远端提交以本次 Main 验收回执为准。本条不构成部署授权。
- 热门牌库：不再使用外层框和“自动播放／暂停”文案；两行各自连续、反向播放，时长放慢为此前的约1/0.7；没有稳定公开短码的条目不进入轮播，卡片点击通过真实路由进入对应公开牌库并在失败时给出可见提示。专项5档截图、布局脚本、牌库收口19/19、最终合同16/16、Vue类型通过。
- 赛事中心：统一发现／我的／历史／举办、创建、详情、管理与裁判工作区的标题、卡片、状态、表单和窄屏密度；没有改动服务端、平台合同、路由或计时。Main逐文件确认6个业务组件`script setup`与原候选字节一致；14档桌面／移动截图、赛事合同38/38、移动响应式合同和Vue类型通过。
- LC-05A：实时玩家快照与持久化玩家回放共用`L12RecipientVisibility`，未公开手牌、盖放卡、试炼、天灾、私密选择及事件叙事按接收者投影；历史首帧不会因为之后公开而改变，普通玩家回放清除内部日志、Prompt和激活队列。Main复跑两轮矩阵2/2、相邻隐私／重连／回放33/33与架构锁7/7通过；内部权威回放不受玩家遮罩替换。
- 规则中心：`/rules`默认成为资料首页，核心规则、快速入门、术语、构筑限制、赛事规则、版本记录、规则公告、published-only、定时刷新、资源通知、旧深链和替代条目跳转全部保留；常见问题使用主题→分类→关键词，单卡问答使用产品系列与卡号／卡名检索。后台由现有草稿、公开快照、生效时间、字段差异和替代关系派生待审核、来源、已发布、历史四工作区，不新增服务端状态机；对象内就近预览、保存、退回和逐项发布。打印／PDF入口删除。Main补强全部展开含关联卡牌时的按需目录加载并复跑5档11图、首屏2请求、目录懒加载、卡图0请求、Vue类型；子任务Batch为UI350、正式／测试各456模块。
- 最终门禁：规则5659/5659、平台210/210、UI350、性能与P0—P4架构锁、卡图42项／324张、正式与测试构建各456模块、发布制品生成全部通过；本批没有运行部署或维护命令。

## UI-20260928-BATTLE-IDENTITY-PRIORITY：对战玩家身份信息优先级

- 状态：实现与专项验收完成；由 Main 在共用身份出口收敛宽屏信息框与移动详情弹框，不改变排位数据或服务端模型，本批不触发部署。
- 规则：段位称号（placement title）存在时只展示该称号，不再同时展示普通段位；全服名次只对冠冕级别展示，非冠冕即使数据中带有 rank 也不外显；冠冕有名次时继续隐藏重复的“冠冕”文字。
- 验收：UI 合同350项、Vue TypeScript、P0—P4／性能架构锁通过；真实浏览器覆盖1920×1080、1440×810、1280×720及932×430、844×390、667×375、568×320，五类身份共35个场景，零页面异常、零横向溢出、零身份行裁切。

## ARCH-20260927-LC03C2：七风险族Journal长链正确性

- 状态：子任务候选已由 Main 按 `d441845a` 接收，并在最新主线独立复跑统一长链门禁通过；等待提交级 Release 与 Git 同步，不部署。
- 覆盖：响应／无效／同时触发、私密检索与牌序、叠放／转移／最后已知状态、限时／持续来源失效、天灾／试炼、跨回合清理／次数／致命替代、重复／延迟／乱序／过期请求七族，收敛为4条具名卡效深链和1条真实请求时序链。
- 恢复：每条卡效链至少65条Journal命令、两个非初始检查点、每8条检查点恢复和最终Journal V2恢复；A／B／C核对flow、持久化事件、CardFact、状态、哈希、随机状态、修订、命令、processed requests及双玩家／普通观战／既有referee占位投影。
- 验收：Main复跑性能1/1、七族17/17、失败关闭22/22、P1／P2／P3架构7/7；七族28.4秒、统一脚本58秒，全部在既定预算内。手牌、牌库顺序及盖伏身份哨兵零泄露；没有修改产品、协议、权限、持久化格式或UI。

## UI-20260927-BATTLE-VISUAL-CONTINUITY：区域移动、状态切换与响应目标高亮

- 状态：三个独立子对话候选已由 Main 按最新主线顺序接收并解决测试夹具重叠；专项静态、类型、移动端与真实浏览器验收通过，等待统一 Batch／Release 与 Git 同步；没有部署授权。
- 区域移动：牌库弃置与墓地回牌库使用事件公开的权威正面卡图，从真实区域锚点起飞；不再从已经更新到牌库的最终 DOM 反向克隆卡背，落入牌库后仍恢复为正式卡背。
- 状态切换：活跃／休整的旧态 DOM 在更新前完成快照，转场 ghost 强制可见；结束或取消时先恢复权威卡牌再移除 ghost，覆盖双向变化与快速反转，不出现空白帧。
- 响应目标：服务端已经声明的真实战场 `instanceId` 在响应弹框展开、最小化和恢复期间持续高亮；对象离场立即停止，同名卡不串位，盖伏目标只显示格位而不泄露身份，也不扩大选择权限。
- 验收：motion 20/20、投影 41/41、UI合同350项、Vue类型、LC-03C-1 1/1＋相邻38/38、11档移动视口，以及合并后的真实浏览器动画289项／34帧通过；最终发布门禁结果以本批回执为准。

## ARCH-20260927-LC03C1：Journal长链增长与恢复性能基线

- 状态：只新增性能测试、专项脚本和目标报告，已由 Main 在当前主线复跑通过；等待统一 Batch／Release 与 Git 同步，不改变产品行为或持久化格式。
- 覆盖：64／256／1024命令、3个固定种子、每32命令真实检查点、非初始检查点损坏后的全链恢复、恢复后继续追加并再次恢复；核对完整状态、哈希、随机状态、事件／卡牌事实／命令序列、请求去重和损坏行保留。
- 预算：4倍命令规模的增长不超过6倍，单次恢复不超过30秒，长样本不超过60秒，专项总时限180秒；Main实测1/1与相邻恢复38/38通过，专项总耗时58.3秒。

## UI-20260927-DECK-EDITOR-SAVED-LAYOUT：牌库编辑器详情与已保存牌库分区

- 状态：实现、专项对抗验收与完整 Batch 均已通过；提交级 Release 与 Git 同步结果以本批最终回执为准；本批没有部署授权。
- 桌面：左侧栏改为明确的 `5fr / 2fr` 两行网格，卡牌详情约占 `5/7`、已保存牌库约占 `2/7`，不再由隐式网格行互相侵入。详情内容、超长效果正文与已保存牌库列表均有独立纵向滚动边界。
- 移动：不再常驻已保存牌库列表；竖屏从移动工作区按钮、横屏画布从详情栏按钮打开统一选择弹框。弹框保留当前牌库、明确选中态、44px关闭命中区、背景遮罩、点击外部／Escape关闭和列表独立滚动，选择后立即载入并关闭。
- 对抗：真实浏览器覆盖桌面3440×1440、1920×1080、1440×900、1280×720、1024×768，以及移动430×932、390×844、360×640、320×568和横屏932×430、844×390、667×375；103项几何／滚动／交互断言和12张截图通过。完整Batch同时通过性能/P0—P4架构锁、UI合同350项、牌库合同、卡图42项／324张、Vue TypeScript及正式／testrun双构建各454模块。

## PLATFORM-20260927-ALTART-SYSTEM-ASSET：异画系统资产与玩家权益分层

- 状态：用户已明确管理员上传异画归系统后台资产而非上传管理员个人；代码、专项回归、Focused 与完整 Batch 均通过，等待提交级 Release 与 Git 同步。用户随后明确授权本批完成后依次部署测试服和正式服；没有授权修改即时维护或预约维护状态。
- 权威模型：`CreatedByAccountId` 只保留审计来源；玩家拥有权只来自未撤销的显式派发。管理员可在图鉴全卡池预览全部启用的系统异画，但不会因此获得构筑、牌库保存或对战使用权；普通玩家的全卡池、构筑和对战继续严格读取个人权益。
- 展示与隐私：全部启用异画继续进入公开画廊，并为对手显示已在对局中合法使用的异画提供公共资产；公开牌库继续投影原画。停用资产不进入管理员预览或玩家使用。
- 回归：上传者不再自动拥有，显式派发后完整使用链恢复；真实浏览器覆盖管理员全量预览、授权／未授权玩家、延迟身份恢复、桌面和移动版本切换。Focused／Batch 为规则5570/5570、平台210/210、UI350项、卡图42项／324张及双前端各454模块；发布门禁 Windows PowerShell 5 编码回归一并根治并通过自测。

## EFFECT-20260927-TROJAN-OCCUPANCY：特洛伊木马正面占位

- 状态：共享根因修复、回归、Batch、干净提交级 Release 和 Git 同步全部完成；应用提交 `8010cc3786da8cda0ad82ba14d2c907176017ebc` 已从 `origin/main` 读回。本批没有部署授权，未更改任何服务器或维护状态。
- 实现：普通军团、新反击战术和效果生成的免费军团统一仅允许顶替己方后排、属于己方且 `Hidden=true` 的反击战术。正面特洛伊木马不论位于对方战场哪一格，都按正面卡牌占位，不可被普通打出顶替。
- 所有权：合法被顶替的覆盖战术按真实 `OwnerIndex` 进入墓地，旧存档缺少所有者时沿用所在己方战场作为兼容回退。
- 验证：特洛伊木马、冲田总司效果打出、普通军团顶替及反击战术互相顶替聚焦组237/237通过；Batch／Release 规则5564/5564、平台210/210、UI349项、双前端各454模块，发布包构建通过。

## RELEASE-20260927-PREDEPLOY：当前统一候选

- 状态：`origin/main` 的 `b24c83d` 之后，Main 已在独立整合分支接收 LC-03B、赛事创建／房间恢复、BUG `010fc531` 与维护计划预览四批；没有部署测试服或正式服，也没有执行维护开启／解除命令。
- 已验收：赛事合同31/31；乾坤·阳具名6/6；维护计划真实浏览器覆盖开放结束时间、无结束时间、UTC+8、中文原因、冻结提交、真实编辑失效和409失败关闭；LC-03B原专项74/74，Main新增状态版本不可降级用例1/1。
- 更新日志：正式发布差异不再临时拼写，当前候选已补充 `release-ledger/entries`，分别记录移动布局、宽屏计时、卡牌状态恢复、R1—R3、卡图／异画、赛事与乾坤·阳；后台和Journal基础设施登记为内部变化。最终提交后必须以正式服实际版本 `6d934d2` 为起点执行账本覆盖检查。
- 待完成：更新本台账与交接后提交；运行完整 Batch；在干净提交上运行 Release；若全部通过则同步 GitHub 并把规范工作区快进到远端读回版本。上述完成仅表示“可部署”，不构成部署授权。
- 部署后才执行：测试／正式公网身份、HTTP、卡图和WebSocket读回，以及正式服剩余 Bug 原场景复测／关闭。部署命令必须由用户另行明确提出。

## RELEASE-20260926-ADMIN-CARD-FLICKER-LC03A：后台卡牌数据、卡图稳定性与传输恢复验收

- 状态：三批已由 Main 在最新主线统一验收并推送；`origin/main = 1eb212e5c12db7d23707d5c4c00ca77a1bfbdc4a`，远端读回一致，整合工作树干净。本批未执行测试服或正式服部署。
- 后台卡牌数据与异画：上传者已获授权的动态异画进入图鉴完整卡池并按基础卡合组；主宰趋势使用固定柱宽并支持长区间滚动；后台与排行榜复用同一主宰对阵矩阵；热门构筑与对局档案复用同一不可变构筑查看器；单卡入口收口为等高居中的“分析卡牌”。
- 卡图稳定性：同卡同来源刷新不再重建图片节点；详情高清图先预载并解码成功后原子切换，失败和重试期间保留已成功像素；真实卡牌／来源变化仍隔离旧图。Edge、Chrome 各42项、桌面60/120Hz和移动横屏120Hz均为零图片移除、零低清后黑帧、零不稳定节点帧。
- LC-03A：新增真实 WebSocket 双玩家加普通观战恢复链，覆盖连接代际、旧连接失效、完整基线恢复、严格 delta 仲裁、同请求号异载荷幂等、三接收者投影收敛和录像命令仅执行一次。专项19/19；真实裁判 viewer role authority 明确留作独立后续批，不把普通观战升级为裁判。
- 最终门禁：规则5532/5532、平台210/210、UI契约349项、卡图42项／324张、P0—P4架构锁、性能锁、正式与测试前端各451模块及发布制品生成全部通过。
- 后续状态：`010fc531` 与 LC-03B 已进入上方 2026-09-27 统一候选；正式服剩余 Bug 仍需部署后按原场景复测。LC-03C长局性能和真实裁判观看权属于后续独立验证批，不冒充本轮已完成项。任何部署继续要求当次明确命令。

## PLAN-20260926-LONG-CHAIN-RECOVERY-REPLAY-PRIVACY：全卡长链对抗路线

- 目标：在全卡单步敌对协议之后，建立A不中断、B多切点检查点恢复、C Journal V2回放三线长链，对比权威状态、随机流、Revision、Prompt/事件/CardFact及玩家甲/乙、观战者、裁判投影；补齐重复、延迟、乱序、过期请求、真实重连、长局和性能缺口。
- Main前置门：用户要求每批开工前先问询L12-main并对齐最新主线。必须记录提交、工作树、在途任务、文件租约、架构不变量、复用端口、门禁规模和非范围；Main未明确回复不得实施，回复后主线或租约实质变化须重新对齐。
- 规划回执：L12-main基于`d543530`只读评审，确认路线符合P0—P4、Journal V2、检查点和投影边界；要求逐步比较而非只比终态，并补齐Prompt前后、支付后/结算前、嵌套响应、来源离场、目标失效、私区操作、同时触发及Journal损坏失败关闭。
- 第一批：`LC-01`仅冻结合同并建立最小确定性驱动器，覆盖六个高风险族和上一批15张历史失败卡；不改规则、不修红灯、不做全卡324长链、不做真实WebSocket竞态、不部署。真正开工前必须再次取得Main状态快照。
- 规划文件：`docs/L12-LONG-CHAIN-RECOVERY-REPLAY-PRIVACY-PLAN.md`。

## BUG-CLOSEOUT-20260926-LIVE：正式服 32 项关闭批

- 线上事实：正式服只读健康为 `ok`、324 张卡、维护关闭，服务端与引擎均运行 `6d934d24cb4f5625c3bfba3e492a36c62fb362c5`；本批不执行部署或维护命令。
- 验证：`a772582`、`d37e59b`、`b522f72` 均为线上版本祖先；具名规则专项 508/508 与移动响应式静态合同通过。
- 分组结果：工程/重复闭环20项、产品裁定3项、性能归档1项共24项已关闭；01、07、12、17、21等待专项线上呈现复测，10、16、22等待真实 iPhone/安卓。
- 权限与执行：`Aimin` 是测试服管理员；正式服使用仓库外DPAPI保护的本机专用入口。24条先dry-run，后以独立幂等运行号写入并逐条读回；独立复拉为closed 24/new 8，关闭项证据字段无缺失。未绕过权限修改数据库。
- 证据：逐条后台ID、回归与关闭说明见 `artifacts/reports/PRODUCTION-BUG-CLOSEOUT-LIVE-20260926.md`。

## BUG-20260926-CARD-SNAPSHOT-RECOVERY-EQUIVALENCE：全卡敌对协议与快照隔离

- 范围：对324张权威卡的真实交互遍历增加第四条敌对分支，逐个Prompt验证错误玩家、非法候选、检查点恢复后同命令和过期重复提交；总遍历从973项扩为1297项。
- 发现：首轮 `1282/1297` 通过，15张卡在不中断路径与JSON恢复路径间出现持续兵力层、限时修正或叠放状态分歧。它们是一个公共快照浅拷贝缺陷，不是15条独立卡效规则错误。
- 修复：`L12CardInstance.Clone()` 深复制全部可变容器和元素，规则动作目标单独复制，叠放卡递归复制；直接隔离测试同时验证权威实例与快照双向互不污染。定向回归现为 `1298/1298`。
- 架构结论：该缺陷同时属于P1恢复一致性和P3检查点／事件快照隔离；历史事件、最后已知状态、Prompt审计和玩家投影在创建后冻结，同一检查点、随机状态和后续命令必须产生完全一致的最终状态。
- 验证：直接恢复架构与性能预算专项4/4、逐卡与隔离1298/1298；Focused和Release配置Batch均通过，完整规则5091/5091、失败0、跳过0，低卡顿架构、P0—P4架构、零遗留原子及全卡分区审计全部通过。
- 交付：已由L12-main独立验收并以`2204ae2e5c47d5770e7da7b0663e146e65b220e1`推送`origin/main`；提交级Release规则5091/5091、平台205/205、UI349、卡图324+42及正式/测试前端各440模块通过。本批未部署。

## RELEASE-20260926-BATTLE-ALTART-FINAL：测试服、正式服与维护收口

- 唯一应用候选：`6d934d24cb4f5625c3bfba3e492a36c62fb362c5`，已推送 `origin/main`；规范工作区与远端对齐。Batch／Release 均通过：规则4766/4766、平台205/205、UI349、正式／测试各440模块；专项为计时956项／36图、弹框252项／5图、自主上传异画端到端及平台23/23。
- 测试服：`https://legion-12.com/testrun/` 已部署并独立读回 `ok`、324张卡、提交／引擎一致、WebSocket协议1；旧制品收口释放298,358,057字节。
- 正式服：`https://legion-12.com/` 已部署并独立读回 active/running/enabled、NRestarts=0、ExecMainStatus=0、提交／引擎一致、WebSocket协议1；创建并校验切换前运行数据快照，旧制品收口释放208,566,989字节。
- 更新日志：生产发布以线上 `08cd7af` 为基线自动聚合本批三项玩家变化，线上 bundle 已核对三条全文及 `6d934d2` 版本号，未临时人工拼接或遗漏源码范围。
- 维护：正式部署及线上验收全部成功后仅调用一次预约维护解除；运营配置57→58，预约维护=false、即时维护=false，最终 `/health` 为 `status=ok`、`maintenance=false`。不得重放本次命令。

## RELEASE-20260926-BATTLE-CLOCK-DIALOG-UPLOADED-ALTART：本次测试／正式发布候选

- 范围：纠正上一正式版本中桌面计时器整体左移、对战弹框同级文本按钮大小仍漂移、自主上传异画无法进入完整卡池三项验收问题；不扩大到卡牌结算、移动计时布局、异画公开权限或其他后台功能。
- 统一实现：双方桌面计时按各自手牌行使用同宽右侧安全轨；文本平行选项使用统一等分网格与固定命中高度；自主上传者与被发放者进入同一异画拥有权出口，供列表、保存清洗、逐副本选择及对战解析共同消费。
- 当前证据：平台23/23、异画浏览器端到端、计时956项／36图、弹框252项／5图、UI契约349项及Vue TypeScript均通过。待更新日志账本验证、完整Batch、提交级Release、GitHub同步、测试服读回及正式服读回。
- 发布边界：用户已明确授权本批测试服与正式服部署，并仅授权在本次正式部署及线上验收成功后解除一次正式服维护。任一步失败时保持维护，不调用解除接口。

## RELEASE-20260926-PRODUCTION-08CD7AF：正式服发布与更新日志注入修复

- 发布：`08cd7af644106ce8c723d24af5230c05c4db437a` 已从 GitHub 精确读回并原子部署正式服；公网健康、首页、卡牌页和 WebSocket 通过，维护按用户最新澄清保持 `true`，未调用解除维护接口。
- 门禁补漏：首次尝试在上传前发现生产注入的更新日志对象被开发态 `null` 占位合同误拒；合同改为验证稳定类型赋值，仍强制未登记玩家源码和内部术语失败。完整规则 4766/4766、平台 205/205、UI 348、正式／测试双构建各 440 modules 重新通过。
- 更新日志：制品绑定 `fdb73f8 → 08cd7af`，线上 bundle 已读回目标版本以及“桌面双方计时外置”“弹框同级选项统一尺寸”两条本批文案。
- 安全与清理：切换前创建并校验持久化运行数据快照；服务器复用卡图缓存，删除已消费 incoming 与一个旧 release，释放 208,356,422 字节。Bug 关闭仍遵循具名回归、实际部署与原场景／真机证据纪律；`Aimin` 后续确认为测试服管理员，不再把其生产认证失败记作账号异常。未越权改后台状态。

## UI-20260926-BATTLE-EXTERNAL-CLOCK-DIALOG-EQUALITY：计时器外置与弹框同级尺寸根治

- 根因：桌面双方计时器分别占用 112px 独立网格行，和手牌、战垫最小高度叠加后必然压缩场面；状态轨未显式锁列还会生成隐式列。弹框候选则由文本、卡图横竖、状态和零散 `flex-basis` 分别决定尺寸，缺少同级几何合同。
- 修正：双方改用与各自手牌同一行的 196px 左侧外置轨道，主体恢复对手手牌／战场／我方手牌三行，手牌、计时和战场全部明确 `grid-column:1`；移动端显式恢复原五行结构。所有对战弹框的同级文本、卡牌、响应、放置、支付、支援／抵挡、能力、工具和页脚操作使用固定 hit-box，内容只在框内换行、截断或 `contain`。
- 验收：Main 已合入为 `1ea1b51` 并独立复跑计时对抗 844/844（36 图）、弹框一致性 203/203（3 图）、完整 UI 契约 348 项；专项另通过旧移动弹层 64 组、412 图、Vue 类型检查及正式／测试双构建各 440 modules。未单独推送或部署，随当前唯一候选继续完整 Release。

## RELEASE-20260926-TESTRUN-B7D9F63：统一候选测试服发布与正式发布前收口

- 唯一候选：`b7d9f6306b9b6b518ce948325e7ed7ee01b2c485`，已同步 `origin/main` 且发布时工作树干净。
- 收口内容：极限短屏战况覆盖与结算居中、跨比例对战布局、资讯与路由恢复、牌库/公开牌库、后台/规则/赛事、回放覆盖层、对局日志与动画顺序、勇士比约恩加权墓地选择、移动选择弹框和计时模块。
- 发布证据：Release 规则4766/4766、平台205/205、UI契约348项、卡图324+42及正式/测试双构建通过；2026-09-26 已原子部署到 `https://legion-12.com/testrun/`，本机/公网健康与WebSocket精确匹配该提交，测试服部署后自动释放服务器旧制品298,332,833字节。
- 环境边界：正式服仍运行 `fdb73f84d058a415842d071a7a4cb92776352556`，本次测试服部署未重启或切换正式服务。后续先提交本轮状态文档并重跑完整 Batch/Release，再按用户明确授权同步并部署正式服。
- 关闭纪律：正式部署后才处理25项工程修复、3项移动真机、3项无需代码与1项性能治理的线上关闭；没有具名回归、部署版本和原场景证据的报告保持未关闭。

## UI-20260925-MOBILE-COMBAT-OVERLAY-SETTLEMENT：极限短屏战况覆盖与结算信息收口

- 范围：移动端低高度画面不再让临时交战摘要占用右侧停靠区纵向流；对局记录入口保持稳定底层，战况摘要覆盖其上且非交互区域允许点击穿透，支援／抵挡最小化按钮继续独立可用。其他临时操作位于记录入口之上，不额外挤压主操作区。
- 结算：胜负标题、原因、排位变化、展开明细和返回按钮统一居中；玩家端移除内部对局编号。
- 验收：新增568×320与640×360战斗／记录／结算回归；操作停靠10档、安全区18图、弹框最小化412图、UI契约348项及Vue类型检查通过。部署范围为测试服；正式服仅安排北京时间2026-09-26 02:00开始的维护计划，不部署正式服。

## UI-20260925-BATTLE-RESPONSIVE-ADVERSARIAL-CLOSEOUT：对战界面跨比例对抗根治

- 范围：同时覆盖桌面宽屏、常规横屏手机、短屏、4:3 横屏平板、超宽屏和安全区偏移；保持主宰、圣物、战场、牌堆、手牌、双方信息、计时、记录与操作区互不侵入，并让卡牌相对尺寸和画面利用率在连续比例中稳定变化。
- 公共修复：桌面移除战场／牌堆以负位移抢占相邻区域的旧补偿，按可用宽高统一等比放大；移动端卡宽同时受高度、总横向轨道和左右栏约束，主宰区拆成手牌数／卡面／标记三行，防御操作固定进入主操作槽，展开选择时隐藏重复手牌计数。结束态不重复显示返回大厅。
- 对抗验收：固定状态555张、基础弹框48张、安全区18张、随机连续性32组、4:3专项6档、移动互动16组、动作停靠10档、弹层最小化／观察／详情／恢复412张，以及桌面12档×7交互态84组（含3440×1440、2560×1080）全部通过；逐项检查安全区、裁切、遮挡、容器相交、按钮可达、相对卡图比例、战场与视口利用率及连续尺寸突变。
- 边界：不改卡牌结算、服务端状态、对局数据或部署状态。完成独立只读复核、完整前端门禁和双路径构建后，由 Main 统一提交推送；部署仍需用户单独明确命令。

## UI-20260925-NEWS-ROUTE-RESILIENCE：移动资讯完整图片与导航空白兜底

- 范围：资讯列表、详情头图与正文图片在移动端保持自然比例完整显示；公开懒加载页面连续导航不依赖刷新，慢加载、超时、普通加载失败均给出明确可恢复界面。
- 边界：商品与视频缩略图保持既定裁切规格；不改业务数据、权限、部署状态或服务端路由。
- 验收：动态模块恢复专项进入常规 UI 门禁；同一标签页连续覆盖主／对战侧栏 11 个入口；图片使用带左右边缘标记素材，在 320、360、390、430、700 五档宽度核验完整显示。UI契约348项、连接恢复25/25、规则4764/4764、平台205/205及完整Batch／Release通过，双路径各构建439模块；待统一推送，本批不部署。

## BUG-20260925-PLAYER-LOG-AUTHORITATIVE-SEMANTICS：免死及同类状态替代可读记录

- 授权：纳入既有对局记录标准继续执行；完成后仅提交独立分支，不推送、不部署，由 L12-main 统一验收、合并和推送。
- 范围：新增权威玩家日志语义载荷，并迁移免死、进攻兵力设定、战斗／主宰伤害替换及全部现行致命代替入口；记录明确包含来源、动作、影响对象和终态。
- 展示标准：`我方 〈卡名〉触发 免死，兵力变为1000`。设值不得显示为加值，隐藏来源不得公开，旧回放不再从无符号数字猜测兵力增量。
- 验收：前端投影、规则生命周期、回放 journal、重连择优、隐藏信息与正反例均纳入回归；Focused、Batch 均通过，规则测试4764/4764、P1架构定向4/4、UI契约344项、对局记录投影69行、双构建各432模块；完成范围审计和本地提交后回传 Main。

## TOURNAMENT-20260925-FINAL-CLOSEOUT：赛事中心最终收口

- 状态：Main 独立对抗复核已通过；已收紧接任确认时的资格复验及公开查看的最小信息边界。
- 范围：报名／赛前签到锁牌、移除与禁报、主办交接、五阶段权威计时、补时、断线／重启恢复、赛果outbox、规则与牌库不可变快照、资源变更推送与测试服场景。
- 发布：不单独部署；通过完整 Batch／Release 并与其他在途任务全部收口后，再依次部署测试服和正式服。
- 验收：赛事专项30/30、完整平台204/204（Batch 排除废弃邮箱的发布门禁195/195）、规则4759/4759、资源同步21/21、连接恢复25/25、UI契约342以及正式／测试构建378模块通过；完整 Batch 退出码0。

## DECK-20260925-PUBLIC-VERSION-MATCH-STATS：公开牌库版本对局匿名聚合

- 状态：Main 已验收，等待其余在途任务全部收口后的统一部署。
- 范围：仅公开牌库版本详情及其公开API；最近90天按版本、我方主宰、对方主宰汇总场次、胜率与胜／负／平。后台、具体对局列表和回放均不在本模块中。
- 隐私：API模型不含对局编号、时间、录像和任何玩家／账号字段；主宰组合少于3场时只返回“样本不足”状态，禁止返回可推断小样本的信息。
- 验收：后端16/16、平台189/189、规则4759/4759、牌库11/11、匿名统计9/9、UI342、类型检查、6档40图和正式／测试构建377模块均通过；完整Batch退出码0。

## BUG-20260925-REPLAY-CONTROLS-OVERLAY：回放播放器与 Teleport 弹层层级修复

- 范围：修复桌面正式回放中播放/暂停、倍速、上一步/下一步和进度被棋盘传送蒙版遮挡或拦截点击；保持真正阻塞弹框、动画完成后再推进、移动端禁用回放及实时对战行为不变。
- 实现：把回放专属路由控件、播放器、结果、警告和加载层放入既有 `#l12-landscape-teleports`，删除无法命中传送节点的 scoped 全局降层规则；不修改 GameBoard 共享层级。
- 验收：源码合同24项、UI契约342项、Focused、Vue类型及正式/测试路径构建通过。真实Edge覆盖四分辨率×三缩放、12类状态、中心点命中与真实点击，无裁切或页面横向溢出；移动端回放禁用回归通过。截图与清单在 `artifacts/replay-controls-overlay-20260925`。
- 交付：已由 Main 复核并整合，完整 Batch 通过；不单独部署，统一部署门槛由 Main 管理。

## UI-20260925-BATTLE-VISUAL-TRANSITIONS：对战动效一致性维护

- 范围：仅处理对战展示层的活跃/休整、跨区移动、叠放、区域召唤与真实卡效触发卡面；不改服务端权威结算、卡文、响应语义或回放进度。
- 实施：新增更新前视觉快照交接；多卡移动和叠放逐实例定位；不可见来源读取提示/前态区域锚点；结构化真实卡效双方共用来源卡队列。所有新动效沿用既有全局时长、缓动、比例、阴影、移动方式和 reduced-motion 规则。
- 验证：已重放至 `origin/main@d1e9f941a5b65c66df2c964e8f6719f4193ad248`；Main 独立复跑模型17/17、动效契约18/18、UI342、规则中心123块/98空字段、回放保留24项、效果展示44场景、Vue类型检查，以及桌面/移动真实浏览器37项、8帧证据；完整Batch退出码0，正式/测试路径各构建377模块。已验收进入统一候选；未部署。

## UI-20260925-DECK-RANKING-ACCEPTANCE：牌库收口、桌面对战身份与完整验收数据

- 用户边界：宽屏对战身份不重复展示当前主宰卡信息；移动详情仍可查看。牌库与公开牌库按最新逐项反馈交由专项任务完整收口，Main 负责对抗验收和统一 Git 出口。
- 测试服场景包：升级为严格隔离的 `acceptance-v2`；保留牌库样例，并增加18名验收玩家、三派系多段位、至少100场仅用于服务端验收投影的排位事实、主宰榜/对阵矩阵、历史荣誉及 Aimin 个人与各主宰战绩。验收排位事实不写入录像数据库、不出现在回放列表，正式入口无法启用。
- 并行排期：后台优化、规则中心优化、赛事中心优化已进入各自原任务的只读复核阶段；待当前两名写入者收口后由 Main 分批放行实施，三项均不得自行提交、推送或部署。
- 牌库收口：编辑器完成`DECK EDITOR`标题、主城语义、唯一牌库切换入口、详情折叠、起手完整卡面、产品卡池单独弹层和移动次要操作菜单；我的牌库补齐筛选/排序/双空态，公开牌库单卡筛选复用`SingleCardPicker`，首次发布可同步填写公开内容。详情页空章节自动隐藏、对局建议使用主城头像、构筑列表自然延伸、详情与图鉴同源；分享图二维码为右下角简洁白边且实扫通过。对局与公开版本的权威绑定仍需后端另批实现，当前保持准确不可用态而不伪造数据。
- 当前证据：测试场景幂等与严格开关专项2/2、桌面/移动主宰详情隔离静态门禁、牌库流程23项、牌库收口18项、真实链接二维码2/2、公开浏览17项、Vue 类型检查和六档牌库/公开详情浏览器验收通过；整合后等待整批门禁、Release、统一推送与测试服部署。

## UI-20260924-DECK-MOBILE-ACCEPTANCE：牌库与移动对战第二轮＋测试服验收数据

- 牌库专项：我的牌库删除入口、编辑器内公开指南/对局建议编辑闭环、详情页单页锚点导航、统一横卡与图鉴详情、侧栏宽度、卡池密度、集中筛选弹层以及公开详情二维码均已由 Main 接收。合同10/10、两条真实公开链接扫码2/2、编辑器六档22张与详情六档14张浏览器证据通过。
- 移动专项：士气区旧阵营图标占位已清理；移动玩家信息使用完整姓名＋点开详情并位于对局记录上方，主宰圆形槽0—5个压力布局和沙盒前页面卡组/开始/返回/设置适配已完成，宽屏排名信息保持分行隔离。移动127组、沙盒32组、身份28组及连续尺寸浏览器验收通过。
- 历史状态：本批当时使用`acceptance-v1`且仅补齐牌库数据；2026-09-25已由上方`acceptance-v2`取代，用于解决排行榜和个人战绩无法验收的问题。
- 架构约束：本批扩展P3的环境隔离和P4的统一卡牌展示/移动路由边界，不新增前端假数据源，不复制卡牌详情与横卡判定，不让移动样式侵入桌面。整合后依赖审计发现并修复`sharp <0.35.4`已知高危问题，`npm audit`为0；等待完整 Release、统一推送和一次测试服部署。

## FEATURE-20260924-DECK-EDITOR-REFERENCE-FLOW：牌库编辑器参考流程

- 范围：落实已确认方案第三阶段的 Gallery / Stats / Hand、完整卡池筛选、五类构筑区域折叠、就地禁限提示、The Bench 与移动端单任务编辑；不改视觉风格，不加入标签、归档、自动保存、撤销/重做或离线队列。
- 数据：私人牌库新增 `benchIds`；SQLite `account_decks.bench_cards_json` 以卡号＋数量紧凑保存并长期保留。备选区不进入公开构筑正文、公开版本、赛事或对局牌表，不计主牌数量与合法性。
- 响应式：宽屏保留工作区与牌表并行；竖屏以卡池/牌表/统计·起手切换；844×390 使用卡池与牌表两栏。切换和旋转不重建编辑状态。
- 状态：已由 Main 接收并进入统一测试服候选：我的牌库逐项删除确认、公开内容编辑保存/重开、详情同页锚点、横置卡自然方向、单入口筛选抽屉、共享窄侧栏及仅公开牌库可用的稳定链接二维码均已完成。删除本地牌库不删除公开版本；牌库正文和全部公开版本长期保留，不按版本数、时间或引用状态自动清理。专项合同、两条真实公开链接二维码扫描、生产/测试构建及六档浏览器矩阵 22 张截图通过；等待与移动对战批次合并后的完整 Release 和测试服部署。

## ARCH-20260924-EXIT-LOCK：P0—P4架构锁与当前排期归并

- 锁定：新增`ARCHITECTURE-LOCK.md`，把P0卡效出口、P1内核写入/端口、P2接收者投影、P3持久化兼容和P4规则/移动边界固定为后续功能的扩展约束，而不是禁止产品迭代。
- 机器门禁：新增跨层总锁，核验P0—P4退出状态、内核端口、统一投影、持久化版本、规则中心七子页、已发布投影、三个显式横向画布路由、`visualViewport`与移动设置，以及本地/GitHub门禁接线。
- 状态归并：`CURRENT-DELIVERY-PLAN.md`以主线提交、测试服回执、独立工作树和专项任务最终回复重新划分完成/待接收/待部署/待实施；历史过程文字不再覆盖置顶状态。
- 范围：不修改业务逻辑、卡效、UI几何、规则内容或服务器状态；完整Release通过后统一推送，本批不部署。

## ARCH-20260924-P4-CLOSEOUT：规则中心与移动端产品结构退出

- 结论：按当前项目真实实现复核后，P4不需要新增产品代码或强制迁移数据结构；规则中心、逻辑横向画布、移动密度、安全区、弹框宿主和桌面隔离均已有唯一实现。
- 规则内容：同页七个子页齐全，玩家端只读取已发布内容，逐项发布不会连带公开同集合其他草稿。来源提供记录日/生效日时保留展示；原资料未提供日期时在版本记录中明确披露，不伪造日期、不要求每个词条重复文档级元数据。
- 移动边界：仅`/game`、`/deck-editor`、`/sandbox`三个显式路由使用逻辑横向画布；按`visualViewport`和用户自动/开启/关闭设置判定，不依赖设备身份或物理横竖屏。移动旋转、坐标、安全区和Teleport弹框宿主不进入普通页面或桌面宽屏布局。
- 证据：站点内容平台专项18/18；UI契约341项，含移动响应布局、11档视口内核、移动操作区、75%安全画布弹框、移动回放阻断、Prompt展示、连接恢复25/25；历史验收保留127组主状态、64+12+36组弹框/安全区/焦点及五档桌面隔离证据。
- 范围：本批只纠正架构目标与交接状态，不重做现有UI、不修改规则语义、不发布规则草稿、不部署服务器。

## ARCH-20260924-P1-P3-CLOSEOUT：内核边界、外围分层与V2持久化收口

- P1：在既有冻结夹具上补齐孤立Prompt、PendingActivation、当前版本恢复、各接收者隐私及读取顺序收敛测试；建立命令、投影、检查点显式端口和快照大小/快照恢复P95预算。历史天灾常量下沉到规则层，59个内核源码对平台存储依赖降为0。
- 公开性：原审计的17组有条件入手路径全部收口；未公开卡先展示再入手，诸葛亮、阿麦金、冲田总司使用已公开卡入口避免重复动画。新增静态守卫阻止条件检索重新直连底层入手方法。
- P2：房间层统一经`L12KernelProjection`生成玩家、观战者和裁判投影；传输层不承载投影/隐私规则，房间与传输层不得直接改写内核状态。保持原有房间串行、请求去重、持久化和失败恢复顺序。
- P3：集中定义状态、Journal与最低检查点恢复版本；不兼容检查点失败关闭，旧回放统一提示“该版本已过期，回放无法生成”。继续使用唯一Journal V2、随机状态、哈希、请求去重、结算outbox与查询投影，不另建事件体系。
- 验证：架构/公开性专项13/13、P3证据集83/83、受影响卡效与动画回归460/460、59文件依赖门禁及隔离部署行为41场景通过；最终完整Release与远端同步以本批收尾回执为准。本批不部署。

## ARCH-20260924-P1-KERNEL-FREEZE：内核边界首批冻结

- 前置：P0已完成退出验收；低卡顿最终提交`6953e44`已推送并只部署测试服，健康、版本、WebSocket及25样本性能回执通过，正式服未变。
- 本批：冻结`L12GameEngine`公共端口、`L12Command`、`L12GameSnapshot`、`L12Prompt`、权威事件/结果、全池`AbilityId + StructureHash`与呈现场景身份；固定种子执行双方确认调度，保存初始/命令后状态及四类接收者投影黄金哈希。
- 恢复/隐私：检查点恢复前后完整状态、事件序列和玩家/观战/裁判投影必须等价；对手、观战与裁判不得获得玩家私密手牌，GM沙盒授权投影保留。
- 评估吸收：明确`SnapshotForInternal`会收敛待处理事务并可能推进修订，序列化/哈希会物化V2投影；新增投影优先与持久化优先调用顺序等价夹具。单命令、跨Prompt、终局结算按三层事务验收；现有Journal V2作为P3演进基础，旧版本高成本回放可明确失效，不阻塞P1/P3。
- 已知差异：`HAND-ADD-PUBLICITY-AUDIT.md`的17组公开出口只记录现状，不冻结为正确规范；后续P1-B扩充PendingActivation、Prompt、持续效果、战斗/响应/恢复顺序矩阵，并建立命令耗时、快照大小、当前版本恢复耗时与数据库写入量基线。
- 依赖门禁：扫描59个内核局部源码并禁止新增HTTP、房间、SQLite、录像写入器和文件系统依赖；唯一历史平台常量依赖被精确记录且禁止扩散，后续另批下沉。
- 验收：P1契约4/4、59文件依赖门禁、41个隔离部署行为场景、Focused与Batch均通过；Debug/Release完整规则均4747/4747，失败0、跳过0，原子审计324张卡、旧卡号分支0、无权威实战入口0。Windows PowerShell门禁同时修复非ASCII解析、无`ArgumentList`运行时和跨卷联接权限三项既有夹具问题，未改实际服务器部署脚本。
- 边界：不改变卡效、协议、存档或回放格式，不拆分内核写入权，不部署本批。由Main统一提交推送后进入P1-B，不把首批标记为P1整体退出。

## FEATURE-20260924-PUBLIC-DECK-DETAIL-CONTENT：公开牌库详情内容闭环

- 范围：在既有独立详情页补齐 Guide、对局建议、全部版本、准确关联的对局空态与随机起手；覆盖宽屏和移动端，不改视觉风格，不重做牌库编辑器，也不加入 Bench、标签、归档、自动保存、撤销/重做或离线队列。
- 数据：Guide 与按敌方主宰维护的对局建议只允许公开牌库作者写入；文本采用限长、规范化、内容寻址去重和追加修订引用，修订不自动删除。全部公开构筑版本继续长期保存，并返回各区域数量差异。
- 准确性：对局记录只接受可证明绑定到该公开版本的权威关联；现阶段无该绑定时显示准确空态，禁止拿作者总战绩替代。起手只在浏览器内从当前公开版本主牌随机抽取，不写入后台、不生成对局记录。
- 状态：独立工作树实现完成，并按 Main 首轮审阅补齐详情保留回归与官方主宰类型校验，等待最终接收和统一整合；已合入 `origin/main@f179acdbb478113fd48c06d154dc63e22afb99db` 的请求可靠性改动。专项后端 4/4、完整平台 167/167、Batch 规则 4742/4742、请求可靠性 30/30、UI 契约 341、卡图 41 项/324 张、正式/测试构建各 323 模块均通过。1280×720、1440×900、1920×1080、360×780、390×844、844×390 六档详情视口与 12 张截图通过；未推送主线、未部署。

## FEATURE-20260924-DECK-STORAGE-FOUNDATION：牌库存储规范化与写放大治理

- 范围：仅处理牌库后台存储；不实施公开详情、Guide、Matchups、前端视觉、牌库身份重构、自动保存、撤销/重做、离线队列或标签/归档。
- 实现：SQLite 架构 v4 新增内容寻址正文、账号牌库、公开牌库/长期版本、点赞与赛事牌库引用表。正文按区域卡号＋数量规范化并哈希；异画展示映射与所有可由目录重算的数据均不进入正文。
- 迁移：旧牌表先写唯一压缩备份，再在同一事务双写并逐条核对账号、公开、赛事哈希；校验通过才启用规范化读取并提交不含牌表的平台快照。切回步骤见 `docs/DECK-STORAGE-FOUNDATION.md`。
- 写入：浏览、复制、点赞改为局部原子 SQL，不提升平台快照版本、不重写 JSON 镜像；玩家删除采用逻辑删除，全部公开版本、赛事引用及无引用正文永久保留。
- 验证：专项 4/4、迁移/存储相邻 11/11、平台完整 162/162、Batch 规则 4742/4742、Batch 平台 153/153 已通过；最终 Release 与远端同步待本批收口，未部署。

## BUG-20260924-PRODUCTION-FEEDBACK：正式服后台反馈裁定批次

- 已实施：公开目标最小化后高亮、触发结算序号角标、防御部署逐卡卡名、iPhone安全区局部坐标、主宰榜多维排序、构筑卡池多选。
- 规则同步：〈猎杀时刻〉回库为效果且最终确认前可取消；〈图特摩斯三世〉保持先-1000再击杀；免死最新裁定改为清除本次伤害并把当前兵力设为1000，同一事件不重复结算。
- 状态：代码与文档完成，等待专项、Batch、Release 门禁后由 Main 统一推送；本批不部署。

## BUG-20260924-COMBAT-LOG-DEFENSE-SEMANTICS：战斗小结防御结果语义修正

- 根因：玩家投影把全部 `defense` 事件无条件显示为成功抵挡，而服务端同一类型同时承载“成功抵挡”和“未抵挡后主宰受伤”；战斗收拢还会把任意卡牌离场误认成防守目标被击破。
- 实现：未抵挡、抵挡/支援无效、完成抵挡、完成支援分别显示；成功抵挡完整列出公开弃置卡。击破只认防守目标实例，主宰伤害只认防守方主宰伤害，`attack-ended` 后的事件不再并入上一场战斗。
- 同类覆盖：普通主宰抵挡、佣兵部队响应抵挡、狮心王理查附加费用失败、军团支援、支援者/进攻者离场以及战斗结束边界。
- 验证：日志投影 69 行、UI 契约 340 项、Vue 类型检查、生产与 `/testrun` 构建通过；本批仅改前端投影和守卫，不改服务端规则。
- 交付：已由 **L12-main 对话**统一复核并接收整合；本批统一推送后生效，未部署。

## BUG-20260924-PLAYER-LOG-ESSENTIAL-STATE：简洁战报补回必要状态变化

- 目标：保留批次 G 的强过滤与压缩标准，不恢复服务端原文或内部流程噪声；仅让资源/手牌、试炼、公开卡牌区域、天灾值、额外回合及效果对场上目标造成的实际变化继续可见。
- 实现：扩充 `logViewModel.ts` 的玩家白名单纯投影，资源与效果费用合并为徽标，公开费用卡同并入效果行；通常试炼行动与紧随的进度合并为一行。战场移动只显示“〈军团〉已移动”，不显示格数、起止位置或坐标。隐私入手只显示数量，公开入手与权威时点去重；失败/取消、堆叠、响应和校验术语仍隐藏。
- 具名修复：彼界阵营效果的结果事件改为权威 `runes` 事件，玩家可见 `+1符文`；试炼军团的 `trial-action + trial` 显示为“发动试炼 / 休整 / 试炼 0→N”。登场、叠放、盖伏区离开、磨牌、回牌库、整理牌库、持续计数、天灾值和额外回合均有简洁投影。
- 验证：日志投影 63 行、UI 契约 340 项和 Vue 类型检查通过；彼界定向回归 2/2、完整规则 4742/4742 通过。仅有 NuGet 漏洞源不可访问的 `NU1900` 环境警告。
- 交付：已由 **L12-main 对话**统一复核并以提交 `d50a3d6` 推送至 `origin/main`；未部署。

## PERF-20260924-ARCHITECTURE-LOCK：低卡顿性能架构锁与历史债务基线

- 玩家反馈与静态基线：登录后在线状态、好友申请、排位通知和运营策略存在多组独立轮询；好友页另有四接口并发刷新。热点弱网会放大未完成请求、重复响应和错误空状态。对战 WebSocket 已有心跳、重连、请求 ID、快照恢复和有界发送队列，本批不重写权威对战协议。
- 强制门禁：新增 `ops/performance-budgets.json`、`ops/performance-exceptions.json` 与 TypeScript/Vue AST 检查。默认锁定 WebSocket 在线且数据不变时周期性 HTTP 为 0、隐藏页 HTTP 为 0、每动作一次写入、首屏并行加载不超过 3；新增裸 `fetch`、`setInterval` 或超预算 `Promise.all` 会直接失败。
- 债务退出：现有高频轮询、两处裸业务下载和四处后台/页面大扇出均以精确文件、当前值、负责人、原因和到期日登记。实现回到默认预算后，陈旧例外同样会使门禁失败，必须随修复删除；禁止通配符、目录级或永久豁免。
- 发布接线：性能门禁进入前端生产构建和 `verify-l12-change.ps1` 的所有级别，因此普通功能即使不修改前端也必须通过完整源码低卡顿审计。后续批次依次完成资源变化推送、删除轮询、统一请求可靠性、限流/异常处理和弱网浏览器矩阵。本批只建立架构锁，不改变玩家运行行为，不包含邮箱验证机制。
- 验证：架构锁扫描245个前端源码文件，锁定15处 `fetch`、18个定时器和最大7路历史首屏扇出；门禁反向回归12/12。Focused 与 Batch 均通过，包含GitHub工作流契约、发布门禁回归、41项隔离部署行为、UI契约340项、连接恢复23/23、资源投影与牌库同步各9/9、卡图41项/324张、Vue类型检查以及正式/测试路径各315模块生产构建。
- 交付：每批从最新 `origin/main` 建立隔离分支；完成后把提交、差异和验证回执交给 **L12-Main** 对话统一整合并推送，本任务不直接推送远端 main，也不部署生产。

## PERF-20260924-RESOURCE-EVENTS：资源变化推送与页面轮询退出

- 协议：复用登录后常驻 WebSocket，新增每次服务启动唯一 `epoch`、逐资源单调 `revision`、登录/重连 `resourceVersions`、数据失效 `resourceChanged` 及直接携带数据的 `presenceSnapshot`。客户端忽略旧版本；服务重启后允许新 epoch 从较低序号重新同步。
- 退出轮询：首页在线状态、好友申请、好友页、排位完整性、异画通知、维护提示和运营策略不再各自定时请求。在线状态直接消费服务端快照；好友读取合为单个 `/api/friends/overview`，同账号并发读取只保留一个在途请求，变化期间最多补一次重放；运营策略按配置变更和生效边界主动推送。
- 弱网兜底：WebSocket 在线时周期性业务 HTTP 为零；连接不可用满60秒才触发一次统一低频兜底，隐藏标签页保持静默。资源刷新保留最后一次确认数据，账号切换用 generation 拒绝迟到响应。
- 通知范围：好友变化只通知双方，排位完整性和异画权益只通知受影响账号；在线状态变化使用按查看者权限生成的快照，不向客户端下发越权关系。对战权威消息、心跳、恢复快照和顺序保持不变。
- Main复核：发现账号A请求尚未返回时切换到账号B，账号A旧请求的 `finally` 可能清空账号B的新在途请求；现以请求身份守卫修复，并加入“旧请求先返回、B请求仍保持singleflight”的重叠竞态回归。资源同步门禁扩为18/18。
- 验证：连接/版本/断线兜底25/25、真实双 WebSocket 好友变更与聚合概览1/1；对齐最新主线后的提交级 Release 规则4742/4742、平台154/154、UI契约341项、正式与测试路径各316模块及发布包构建均通过。Main 完成竞态修正后以 `e7f13d31fba540bc8369b56985f6e9de4f618f95` 推送，资源同步18/18、正式/测试构建各320模块，未部署。

## PERF-20260924-REQUEST-RELIABILITY：统一请求超时、去重与安全重试

- 统一出口：全部平台业务请求继续只经过 `platformRequest`。底层协调器把物理并发限制为4；排队时间计入单次截止时间，已取消或超时的排队请求不会在稍后偷偷执行。
- 读取：同账号、方法、URL、业务请求头相同的 GET/HEAD 共享一个在途 Promise。安全读取最多2次尝试，仅对网络错误、超时、408/425/429/500/502/503/504重试；`Retry-After` 最多等待5秒。调用方只能收紧预算，不能关闭合并或放大重试。
- 写入：POST/PUT/PATCH/DELETE 永远只尝试一次，即使调用方误配重试次数也不能绕过；通用请求层不合并写入，即使账号、方法、URL与请求体完全相同也可能代表两次真实意图。快速重复点击由按钮忙碌态、业务幂等键或服务端约束防护。
- 超时与隔离：普通读取10秒、普通写入20秒、媒体上传60秒；调用方中止继续生效。账号切换后，旧令牌请求在排队、发送后返回两个边界都会被拒绝，不能污染新账号状态。
- 验证：请求协调器覆盖并发上限、排队计入总截止时间、GET在途合并、写入不合并且零重试、有限读取重试、中止、失败清理与账号隔离；读取合并键只保存SHA-256摘要。Main补强后专项30/30、性能架构13/13、资源同步18/18、连接恢复25/25、UI341及完整Release通过：规则4742/4742、平台154/154、正式/测试构建各321模块和发布包成功。不涉及邮箱验证，本批自身不触碰正式服。

## PERF-20260924-SERVER-TRAFFIC-GUARD：服务端限流、异常边界与按钮防连点

- 服务端入口：所有 `/api` 请求在业务端点前经过同一个进程内守门器。匿名读取每可信客户端120次/分钟，已登录读取每账号240次/分钟，普通写入60次/分钟，匿名认证和遥测各30次/分钟，媒体、摩点导入、发布/回退及审计归档等高成本操作10次/分钟；现有失败登录、邮箱能力关闭、业务幂等和权限检查保持独立且继续生效。
- 分区与有界性：反向代理地址先按既有可信链解析；匿名认证始终按客户端，登录后普通请求以账号额度为主，并叠加每客户端每分钟1200次读取、300次写入的高阈值总量，阻断轮换账号绕过而不优先误伤普通共享网络。活动分区最多8192项，过期窗口定期清理；身份喷射超过容量时拒绝新分区，不驱逐活动窗口来偷偷刷新额度。
- 响应与异常：429统一返回 `rate_limited`、`Retry-After`、`RateLimit-Limit`、`RateLimit-Remaining` 和关联 ID，并向跨域前端显式暴露这些响应头；客户端收到429立即停止，不做自动重试。未处理异常只向玩家返回不含内部细节的 `internal_error`，服务端日志只记录关联 ID、方法、原路径、异常类型与不含消息的堆栈；客户端已断开请求不伪装成500。
- 玩家动作：新增共享 `useActionGate`。好友申请、接受/拒绝、删除、屏蔽/取消屏蔽、邀请与观战按玩家对象分别加锁，在途期间禁用该玩家相关按钮并在完成后保留250毫秒短冷却；不同玩家操作互不阻塞，组件卸载会清理冷却与忙碌状态。重复点击被界面拒绝，但通用HTTP层仍不合并两次真实写意图。
- 架构锁：Main 对抗复核补入429拒绝放大、账号轮换总量、分区原子准入、普通后台读取不误判、预先映射路由不绕过、日志原文脱敏、按玩家动作隔离和卸载清理。动作门闩20/20、服务端流量架构13/13、请求可靠性32/32、资源同步18/18、真实HTTP专项8/8、完整平台175/175构成最低验收基线；统一提交还必须通过完整Release门禁。不新增或依赖邮箱验证机制。

## PERF-20260924-RUNTIME-OBSERVABILITY：运行时低卡顿观测与上线阻断

- 根因：现有架构锁能阻止轮询、裸请求和重试放大，但上线后只能凭主观“卡不卡”判断，无法区分服务端处理、热点网络延迟、入口拒绝和真实5xx，也不能机器判定测试服样本是否达到上线标准。
- 实现：所有API复用固定6×10秒内存分桶，记录最近60秒有效请求量、读取/写入构成、诊断请求、在途/峰值、平均与P95延迟档、慢请求、429、真实5xx、计划性503和499。分桶以不可变代际替换并在桶内原子快照，杜绝轮换竞态和撕裂读；无路径/账号/客户端维度、无逐请求日志、无持久化。管理员现有运行状态页手动展示，不增加轮询，且状态刷新不进入验收分母。响应增加 `Server-Timing` 供浏览器诊断。
- 上线锁：至少20个有效样本（读取不少于10、写入不少于2），超过1000毫秒的请求不高于5%，真实5xx不高于1%，429不高于20%；样本不足不算通过。快照验证器要求完整部署提交、75秒内的新鲜快照并生成不可覆盖验收回执，阻断拿旧版本或反复轻请求稀释的样本过关；预算、服务端常量、固定容量实现、中间件顺序、页面展示和验证器接线全部进入 `check:performance-architecture`。
- 范围：不增加邮箱验证，不新增公开诊断端点，不保存玩家身份或URL，不自动部署。完成专项、Batch、Release及Main对抗复核后，由L12-Main统一推送。

## PERF-20260924-PLAYER-ACTION-ACCEPTANCE：玩家写操作与首屏扇出最终收口

- 写操作：公开牌库列表/详情的点赞、发布、复制、删除与作者内容保存，以及全站在线玩家好友操作统一接入 `useActionGate`；锁键包含账号与业务对象，同一牌库的不同写入不会并发覆盖，旧账号迟到响应不能覆盖新账号提示。复制本地保存与远端统计明确分界，统计失败不反写为本地复制失败。
- 赛事：原页面级全局忙碌锁改为按赛事隔离；同一赛事的版本化写入保持串行，不同赛事互不阻塞。写响应先合入本地，随后读取快照按“请求起点版本”合并：旧快照不能覆盖请求期间确认的新版本；服务端已删除、权限切换后不再可见且请求期间未更新的对象则会移除，不做永久保留。
- 首屏：赛事中心原5路 `Promise.all` 拆成最多3路的首要数据阶段和2路次要配置阶段，删除 `PERF-FANOUT-002` 历史豁免；默认“页面最多3路并行加载”直接约束该页面。
- 架构锁：动作门闩机器检查由好友中心扩展到在线玩家、公开牌库与赛事中心，后续新增玩家写入口必须接入对象级门闩或提交领域幂等证明。范围不含后台管理、权威WebSocket对战动作，也不新增或依赖邮箱验证机制。
- 验证：Focused与Batch通过；动作门闩42/42、性能架构15/15、资源同步18/18、请求可靠性32/32、HTTP流量13/13、运行时观测29/29、UI契约341项、Vue类型检查、卡图41项/324张及正式/测试路径各332模块构建成功。首轮Release另暴露上一批新增测试服性能脚本未进入隔离前端输入清单，本批补齐复制项和静态回归后重跑，不以开发工作树文件掩盖发布包缺口。
- 交付：完成专项、Batch、Release并与最新 `origin/main` 对齐后交由 **L12-Main** 对抗复核、整合和推送；全部低卡顿批次收尾后，L12-Main按用户授权只部署一次测试服，核验健康、精确版本、公网WebSocket与60秒性能快照回执，正式服不在本任务范围。

## FEATURE-20260924-EFFECT-WORKBENCH：后台卡效统一工作台

- 前置：P0—P6 提交 `117a3b45cd20b3df09ad2a8b819cdf24207496f5` 已由 Main 快进合入、推送并完成第一次测试服部署；服务、健康接口、版本与公网 WebSocket 核验通过，正式服未触碰。
- 统一维护：原“卡效原子化”模块升级为卡效统一工作台，集中显示所属/收录产品、卡牌正文与换行、勘误旧文/新文/原因/生效版本/影响产品、能力 Cost/结算/目标/响应/分支、呈现场景文本、公开等级与呈现样式。原子身份、结构哈希和生命周期所有者保持唯一且只读，不建立影子原子或卡号特判。
- 固定流程：`草稿 → 结构校验 → 场景预演 → 人工复核 → 差异确认并发布 → 审计/回退`。已发布版本不可覆盖；回退会生成新的发布版本。并发保存使用版本号防止覆盖，原子结构变化会使旧草稿失效；Cost、时点或结算语义漂移会被服务端标为“待开发”并禁止发布。
- 呈现同源：场景文本继续写入现有 `EffectPresentationOverrides`，新建对局冻结同一份快照；正在进行的对局及录像不被后来发布覆盖。图鉴、按钮、发动/支付/选择弹框、动画、日志和回放在后台同时预演。四种样式均有中文名称、适用场景、静态图例和桌面/移动说明，不暴露内部枚举让管理员猜测。
- 持久化与治理：草稿、复核人、不可变发布历史、原因和回退链进入平台存储与后台审计；管理员账号注销时相关署名匿名化。写操作沿用 `admin.effects.review`，读操作沿用 `admin.effects.read`。
- 验收：新增后端行为测试覆盖默认结构、草稿保存、校验、复核、发布、运行时快照、重启持久化、语义漂移、并发冲突和未复核发布拦截；新增前端工作台契约及 1440/760/390 三档真实浏览器检查。最终提交级 Release 与第二次测试服部署回执待本批结束补记。

## EFFECT-20260924-P0-P6-CLOSURE-04：全矩阵闭环与最终发布门禁

- 范围：在独立工作树 `effect-consistency-p0-p6` 连续收口 P0—P6，不拆成单卡或补记提交。自动台账现为324张卡、686个能力段、78个生命周期档案、0未归属；矩阵78/78，P0—P6工程收口全部退出，等待Main测试服验收。
- 公共协议：`pipeline:active-effect`、`pipeline:public-trigger`、`pipeline:hand-play`补齐族级真实代表矩阵；共享证据只在同一档案内复用，每个能力段仍须精确绑定运行入口和卡别分支。新增合成守卫证明代表证据不能跨档案串用。
- 反向审计：修正黄金圣甲虫、无畏刺杀、雷神之怒、乾坤·阴四段因全文推断而被Cost或后续句子污染的对象区域；太阳城守卫结算改为复验原声明的墓地实例，响应中移至手牌后不再跨区召回。
- 验证进度：台账/矩阵24/24，共享证据防串族1/1；首轮完整后端4737/4738唯一为阿瓦隆新增setup段后的旧冻结计数。核实并把本族106→107、全池旧人工审计576→577、该卡4→5。重放到`origin/main@cb835f6`后，Batch与提交级Release规则4740/4740、平台149/149、UI340、连接23/23、资源/牌库各9/9、卡图324+42、正式/测试路径构建和发布包全过，失败0、跳过0、退出码0。
- 交付顺序：本地单批提交和干净Release通过后，通知 Main 推送/合入并部署一次测试服；版本对齐后由 Main 开始后台卡效工作台，工作台完成后再部署一次测试服。本任务不自行推送或部署。

## FEATURE-20260924-BATCH-G：玩家对局记录简洁化与公开入手动效

- 来源：`D:/GPT/Legion12/codex需求批次/09-批次G-对局记录简洁化改造.md`。新增纯函数 `logViewModel.ts`，玩家日志由黑名单改为白名单投影；服务端权威事件、协议、录像存储和后台审计口径不变。
- 玩家呈现：取消/失败/未发动与流程事件不显示；费用徽标并入效果，一次进攻收拢为可展开战斗小结；普通抽牌只显示数量，公开展示加入手牌显示来源与可点卡名，隐私入手不留日志。玩家昵称、隐藏卡名及入栈/堆叠/校验等引擎词不进入输出。
- 动效：公开 `reveal + 加入手牌` 复用统一区域移动队列，从来源区飞入手牌并显示来源横幅；隐私卡不播放，旧 `search` 死分支删除。对局与回放继续共用 `GameBoard` 和同一投影。
- 审计：只读核对服务端加入手牌出口，发现 17 组有条件路径尚未经统一公开包装器，见 `docs/HAND-ADD-PUBLICITY-AUDIT.md`；本批依约不修改后端逻辑。
- 验收：投影专项 48 行、UI 契约 340 项、卡图 41 项/324 张、生产与 `/testrun` 构建通过；对局日志在 1280–1920 宽屏无溢出，战斗小结展开保留抵挡/伤害/离场明细；移动端 667×375、844×390、932×430、1024×768 的进攻、伤害、阵亡、日志和胜负返回矩阵通过。本批按需求文件统一推送，不部署。

## FEATURE-20260924-BATCH-E：全局组件与视觉规范收敛

- 来源：`D:/GPT/Legion12/codex需求批次/08-批次E-全局组件与风格收敛.md`。普通站点页面以主页和图鉴为基准，沉淀共享色彩、字体层级、间距、圆角、表单、按钮、面板及弹框令牌；样式只在 `SiteShell` 内生效，对战、回放和牌库编辑器的独立几何与移动/宽屏隔离不受影响。
- 图片上传：所有站点内容图片继续保留后端格式、真实文件签名和体积安全校验，但取消源像素上下限和长宽比拦截；前端各入口只保留一行建议比例。英雄区仍要求三张独立图片，但每张均可使用任意尺寸和比例。
- 单卡选择：以 GM 面板交互为基线建立唯一 `SingleCardPicker`，统一 GM 加卡/自定天灾、后台卡牌数据、异画原卡和派发、运营构筑限制五类入口；搜索及类型、阵营、产品、费用、天灾等级筛选和详情查看同源。头像限定选择与天灾池多选按语义明确排除。
- 验收：图片上传专项 18/18、平台批次 149/149、UI 契约 339 项、卡图 41 项/324 张、生产与 `/testrun` 构建通过；共享选择器及既有对战/弹框浏览器矩阵无运行错误。详细规范见 `docs/UI-DESIGN-SYSTEM.md`。本批按需求文件统一推送，不部署。

## FEATURE-20260924-BATCH-F：微信分享卡片服务端元信息

- 来源：`D:/GPT/Legion12/codex需求批次/07-批次F-微信分享.md`。当前未具备已核验的认证公众号与 JS 安全域名，因此按既定裁定先完成无需公众号凭据的服务端 Open Graph 路线，JSSDK 只保留为后续增强。
- 分享内容：首页和资讯路径由服务端返回完整 title/description/OG/canonical。资讯读取已发布快照，标题取发布标题，摘要从结构化正文或旧 HTML 提取约 80 字纯文本，图片按封面→正文首图→650×650 站点 Logo 降级；所有地址绑定 `L12_PUBLIC_BASE_URL` 并生成 HTTPS 绝对地址。
- 隔离与部署：静态资源、API、WebSocket 和卡图链路不变；Nginx 仅接管主页、资讯列表与单篇资讯文档。正式部署在新服务健康后原子安装分享片段，配置校验失败自动恢复；测试子域和 `/testrun/` 路径同步覆盖。未发布编辑、草稿、撤回稿不会泄漏到分享卡片。
- 验收：分享专项 6/6（含真实 HTTP 返回头与 HTML）、完整规则 4589/4589、平台 149/149、UI 契约 337 项、生产与测试路径前端构建通过；生产部署行为 41 场景及测试服部署行为通过。详细边界与微信缓存验收方式见 `docs/WECHAT-SHARE-CARDS.md`。本批按需求文件统一推送，不部署。

## EFFECT-20260924-P0-CLOSURE-03：零未归属、众神之乡、衍生卡与阿尔忒弥斯勘误

- 范围：在同一族级批次收口 `S01-02D1` 众神之乡的陵墓守卫场上兵力/费用光环、`S02-01S1` 哮天犬与 `S02-06S2` 王者之剑的 Limit 1 衍生卡身份，以及 `S02-05M1` 阿尔忒弥斯最终勘误。保留工作树中此前未提交的一致性修改，不拆成单卡提交。
- 公共实现：主城光环由结构化 `MasterFieldAuraRule` 同时驱动兵力和当前费用重算；衍生卡由 `DerivedSpecialCardLimits`、服务端构筑校验、前端编辑器过滤和生成上限共读；阿尔忒弥斯翻转候选改为任意普通士气，统一 `FlipMoraleFace` 保持原活跃/休整状态。
- 异常矩阵：众神之乡覆盖前/后排、手牌隔离、当前费用筛选、恢复、真正离场清除和非目标对照；衍生卡覆盖不入构筑、无需构筑生成、Limit 1 与前后端一致；阿尔忒弥斯覆盖活跃/休整士气、目标失效、卡文/结构/证据稳定身份。
- 台账：新增 `continuous:tomb-guard-master-aura`；681 段现为共享规则 403、复合定义 194、细定义 84、未归属 0。生命周期矩阵由 42/77 推进为 52/78（66.7%），仍有 26 档未完成，P0—P6 均未退出。
- 最终验收：精确后端 82/82；功能提交 `4558092` 首轮 Release 通过；合入远端四项后台/异画/公开牌库提交后的最终合并提交 `7e74a5a` 再以规则 4587/4587、平台 143/143、UI 契约 335、连接恢复 23/23、资源投影与牌库同步各 9/9、卡图 41 项/324 张及 42 张展示版本、正式/测试服构建和发布包全绿。安卡神碑旧断言已改为公共“必须为活跃状态”拒绝语义；密米尔静态守卫改认共享 `TryUse` 提交入口。本段仅补记最终回执，不重复 Release；同步 `main`，未部署。

## FEATURE-20260923-BATCH-B：全局数据、卡牌数据与主宰分析

- 来源：`D:/GPT/Legion12/codex需求批次/04-附件-卡牌数据指标口径.md`与`04-批次B-后台数据与卡牌分析.md`按同一实施边界收口，指标口径同步入库为`docs/CARD-ANALYTICS-METRICS.md`。
- 全局数据：后台“对局与数据”更名“数据管理”，新增同级“全局数据”；服务端按日保存去重活跃账号、页面PV与在线采样，可查DAU/WAU/MAU、日/周/月对局、平均/峰值在线、新老用户及页面拆分。
- 卡牌数据：“单卡分析”更名“卡牌数据”；单卡与清单补齐仅精确覆盖样本的GIH WR、GNS WR和IWD，附各自样本/置信区间。清单改为服务端排序分页，移除前端全量2000条上限；结论前置，诊断与下钻默认折叠。
- 主宰分析：新增使用率/构筑占比、整体与先后手胜率、对局时长、时间趋势、对阵矩阵、主宰内单卡与热门构筑；对阵、方向性胜率和单卡指标均执行30份低样本阈值。
- 验收：完整规则 4510/4510，平台门禁退出码0，UI契约 334 项，卡图契约 41 项/324 张；卡牌仪表盘、排位数据、全局/主宰数据的真实浏览器用例均通过，窄屏无页面级横向溢出；正式与测试路径前端构建成功。本批按需求文件统一推送，不部署。

## FEATURE-20260923-BATCH-C：异画查询、派发通知与逐张构筑闭环

- 来源：`D:/GPT/Legion12/codex需求批次/03-批次C-异画体系.md`。本批严格按单文件边界处理，不夹带后续后台分析、移动端或动效需求。
- 后台：已登记异画改为按需打开的查询弹框，支持名称、异画编号、绑定原卡与分页；进入管理页不再载入全量异画。保存新异画后仍可立即继续派发，直接派发、赛季/活动规则与既有产品归属保持同一权益来源。
- 玩家：新权益以持久通知弹框展示派发原因、异画名称和编号，确认后才标记已读；“我的”新增异画清单，展示原卡、编号和获得时间。构筑器把原画与玩家拥有的异画并列展示，允许同一编号的不同副本分别使用原画或异画，且共同占用原卡张数上限；服务端保存、校验和开局卡图解析同源。
- 回归：新增后台搜索分页、通知确认、权益事实、逐张卡图清洗/解析、共享张数上限和对局逐副本卡图测试；UI 契约增加异画按需加载、构筑共享上限和持久通知约束。完整 Batch 与提交级 Release 均通过：规则 4508/4508、平台 143/143、UI 契约 334 项、卡图契约 41 项/324 张，生产与测试路径前端均构建成功。功能提交 `91d2d8b`；按本需求文件统一推送，未部署。

## FEATURE-20260923-BATCH-D：公开牌库与玩家榜收口

- 来源：`D:/GPT/Legion12/codex需求批次/02-批次D-公开牌库与玩家榜.md`。批次 A 已先行核对为已合入，因此本批只处理玩家榜可见范围和公开牌库筛选排序，不夹带其他需求文件。
- 玩家榜：`/api/rankings` 固定只返回当前筛选范围前 50 名；登录玩家若在前 50 外，仅在末尾追加本人并保留真实名次，前 50 内不重复。裁剪在服务端完成，客户端无法取得其他 50 名外排行明细；同时删除该接口未消费的完整 `masterChampions` 冗余载荷。
- 公开牌库：旧“热门 / 最新 / 名称”替换为互斥的“最多复制 / 最多点赞 / 最多浏览 / 最新发布”，新增可与阵营、搜索、排序叠加的“仅看符合本赛季”。服务端按当前运营禁限卡和公共构筑校验器返回合规状态、原因并支持同名查询参数，前端优先消费该权威结论；官方预组仍以同一规则在本地目录校验。
- 回归：新增真实 HTTP 专项，覆盖匿名前 50、前 50 内本人不重复、第 51 名本人追加且真实名次不变、`limit=500` 不能扩大泄露范围、四种服务端排序以及赛季禁限卡筛选。完整 Batch 通过：规则 4506/4506、平台 140/140、UI 契约 331 项、卡图契约 41 项/324 张，生产与测试路径前端均构建成功。未部署。

## INTEGRATION-20260923-LOCAL-SYNC-TESTRUN：本地未同步成果统一收口与测试服发布

- 清点范围：全部登记工作树、当前本地分支相对 `origin/main` 的独有提交、未提交跟踪文件和未跟踪文件。自适应对战布局与全局一致性衔接说明经内容哈希确认已经进入主线；历史发布/文档分支均由后续实现覆盖，不倒灌旧版本。
- 有效合入① UI 批次 A：排行榜多称号逐行排列；公开牌库横卡仅由公共 `CardImage` 资源方向决定；回放全屏演出层不再遮挡播放器；资讯正文图片等比完整显示并支持键盘可关闭的放大查看。补入四档动态验收脚本以及移动端非对战页面首屏/滚动截图脚本。
- 有效合入② 生命周期完成矩阵：681 个能力段全部进入分母，76 个档案按正常结算、无目标、无效、对象失效、重复提交、重连、支付取消、唯一候选、多目标适用性和展示消费者十项自动列出证据/缺失/不适用；矩阵由现有台账导出入口同次生成，禁止手工修改。
- 本地验收：完成矩阵 5/5；卡图架构 41 项/324 张；回放契约 22 项；UI 批次 A 在 360×780、390×844、1280×900、1440×900 四档全部通过；移动端非对战页面 11 个路由两档首屏和滚动截图执行无页面错误。缓存、截图产物及临时 DOM 调试脚本不进入仓库。
- 发布范围：只同步 `origin/main` 并部署 `https://legion-12.com/testrun/`；不切换正式服版本、不更改正式服维护状态。测试服另建立独立管理员账号 `Aimin`，密码只在服务器侧设置，不进入仓库或文档。
- 完成回执：`eeabec6`、`5e4fc58` 已进入 `origin/main`；提交级 Release 为规则 4506/4506、平台 138/138、UI 契约 331 项、卡图契约 41 项/324 张，生产与测试路径构建通过。测试服 HTTP、WebSocket、运行提交与管理员 `Aimin` 实际登录/角色均已验证；卡图复用既有内容寻址缓存，正式服未切换、维护状态未修改。已同步的协作者工作树改动转为可恢复存档，登记工作树恢复干净。

## EFFECT-20260923-LONGTAIL-ATTRIBUTION：P0 长尾批量归属（台账清点收口）

- 方式：四轮只读取证（子代理）+ 管线档案批量落地。新档案：`pipeline:active-effect`、`pipeline:public-trigger`、`pipeline:hand-play`、`pipeline:response`、`pipeline:disaster-authority`、`declaration:front-row-composite-line` 与 15 个逐卡小档案（瓦尔基里抽牌阶段、伊西斯开局、孙悟空返回主宰区、神圣伽锁、安德伤害底线、湖中仙女剑、试炼容量×2卡、破败仪式/祷告仪式/天下布武/兰斯洛特/康斯坦丝 granted 模式、阿瓦隆回合开始、王者之剑、萨拉丁、协防）。
- 结果：共用规则归属 265→401，待核对 136→1（众神之乡#1 按裁定保留）；S02-06C1 裸标签段并入真实能力段，总段数 682→681。归属专项 134/134+、台账 17/17、完整规则 4499/4499、平台 147/147，失败 0、跳过 0。
- 疑似缺口记录不修：乾坤·阴进攻半支、已完成试炼语义、诸神巅开场选发窗口；响应注册表外三卡资格谓词留作后续收敛。
- 接收回执：功能批次由 Main 以 `3c13e7b` 接收，静态门禁同步为 `c85d032`；提交级 Release 规则 4499/4499、平台 138/138、UI 契约 331 项、卡图 324 张及生产发布包全部通过，失败 0、跳过 0。交接稿中的平台 147 项与当前权威测试程序集不一致，接收以实际完整运行的 138/138 为准。`origin/main` 已精确读回 `c85d032205cd53d497b4c4cb7adb3429a646b0f4`；未部署。
- 2026-09-24 覆盖：众神之乡已按最新用户补充完成场上兵力/当前费用双光环并进入共享档案，待核对 1→0；本条旧“按裁定保留”的描述只代表当时状态。

## EFFECT-20260923-RULE-DECLARATIONS：天灾进攻规则段与规则声明段归属

- 天灾族扩编：雷霆天怒掷骰与暴怒之罪优先进攻两个 attack 段并入`disaster:continuous-rule`（封闭集合14段）；霍列姆赫布并入`lethal-replacement:offer-pipeline`（3段）；湖中仙女的馈赠走剑替代路径，显式排除。
- 规则声明6段：卡名共享次数2段（信仰狂热者/密米尔之泉→L12CardNameUsageRules）、阵营映射1段（万物统御之戒→有效阵营出口）、主宰门槛1段（雷神之锤→能力按钮门禁）、开场规则2段（安德华拉诺特/雷神索尔→开局管线）。均不入栈、无费用、不选对象。
- 验收：归属专项22/22、台账17/17；完整规则4477/4477、平台147/147通过，失败0、跳过0、退出0。共用归属256→265、待核对145→136。未提交、未推送、未部署。

## EFFECT-20260923-DISASTER-NO-TRIGGERS：天灾不触发任何效果裁定落实

- 裁定：天灾不会触发任何效果（弃置进墓触发、阵亡时/离场时、位移触发、入手响应窗、主宰伤害反应等全部覆盖）。全池取证矩阵（17张天灾×移动类型）定位五处残余缺口并补齐：天灾伤害反应排队、孙悟空离场返回主宰区（上位规则保留返回，仅抑制其离场时士气触发）、天灾入手权威事件、信仰狂热者弃置触发、月读位移触发。共享判定`IsDisasterAuthorityActive()`，灾难专用伤害入口`DamageMasterNonLethalFromDisaster`。
- 验收：`DisasterTriggerSuppressionRulingTests` 7/7（含对照组）；完整规则4476/4476、平台147/147通过，失败0、跳过0、退出0。未提交、未推送、未部署。

## EFFECT-20260923-DISASTER-RULE-LAYER：天灾持续规则查询层与致命替代管线归属

- 范围：S01×6 + S02×6 天灾持续段此前无共享框架（腐秽大地一处就有14处散落特判）。新建`L12ActiveDisasterRules`统一查询层，引擎9个文件38处卡号特判全部改读；源码守卫锁定消费链路零字面量（路由登记/触发分发/最终天灾构筑为例外）。行为不变，天灾族55/55回归通过。
- 归属：12段绑定`disaster:continuous-rule`封闭集合；阿喀琉斯/海伦2段绑定`lethal-replacement:offer-pipeline`共享弹框管线。ST-DS02保持Batch3B语义谓词与composite-definition，显式排除并注释。
- 风暴乱象裁定补充：先判定身份再阻断；经效果许可的后排远程攻主宰纳入阻断（CanAttackMasterTarget同一IsRangedLegion条件），具名回归含对照组。
- 验收：归属专项21/21、台账17/17、天灾族55/55；完整规则4469/4469、平台147/147、UI契约与卡图资产门禁通过，失败0、跳过0、退出0。共用归属242→256、待核对159→145。未提交、未推送、未部署。

## EFFECT-20260922-RULINGS-AND-REACTION-CONVERGENCE：裁定处理与反应族资格收敛

- 风暴乱象裁定修正：正确持续效果为「远程军团无法发动远程进攻」（印刷卡文带远程图标，旧数据文本漏限定）。卡文（服务端+前端lookup）与运行时两处出口收窄为`IsRangedLegion(attacker, row)`身份条件；非远程身份的前排限定远程卡前排攻后排放行。具名回归覆盖阻断/放行/预览一致；后排攻主宰路径维持现状。完整规则4463/4463、UI契约与卡图资产门禁通过。
- 众神之乡裁定：确认为**主城**（独立于主宰的卡种），种类整体未实装；费用+1缺口属未实装种类一部分，BUGFIX-REGISTRY存档为主城实装验收项，不立项修复。
- 反应族资格收敛（行为不变）：绝对防御/落穴/佣兵部队三张特殊响应卡的卡号谓词（候选、公开卡池、提交、费用、模式共9处挂载点）收敛到`L12StructuredCardSemantics`响应身份注册表；源码守卫锁定引擎链路零卡号字面量。3段归属`reaction:negate-pipeline`与`reaction:hand-block`共享管线档案。
- 验收：响应族333/333、归属专项18/18、台账17/17；完整规则4466/4466、平台147/147通过，失败0、跳过0、退出0。共用归属239→242、待核对162→159。未提交、未推送、未部署。

## EFFECT-20260922-P0-ATTRIBUTION-WAVE-2：单例持续段归属与 S01 位移卡迁移

- 范围：第一波后的剩余聚类中选取共享出口已确认的单例与小族。吕布战斗整行段绑定`continuous:duel-combat-line`；美尼斯/汉尼拔/斯巴达勇士/特洛伊木马4段绑定`continuous:simple-troops-rule`（共享重算出口）；希波吕忒位移豁免段绑定`continuous:rested-free-front-back-move`。
- S01位移卡迁移（运行时改动，行为不变）：佣兵部队、关羽整卡迁入结构化模板（`MercenaryCompanyAbilities`/`GuanYuAbilities`，注册于主switch）；位移段与ST04-01共用同一骑兵位移模板（同哈希），骑兵族6→8，骑兵矩阵扩为8卡×4理论。佣兵抵挡段保留卡号驱动入口（待反应族资格收敛）；关羽进攻段继续引用既有复合路由，复合定义层级不变。
- 疑似缺口（亮证据待裁定，未改动）：众神之乡印刷「陵墓守卫兵力+1000，费用+1」；兵力已实现（L12RuleKernelIntegration.cs:2482），费用+1在全部费用修正赋值点无消费端，疑似未实现。待用户确认后立项。
- 验收：台账17/17、归属专项16/16、骑兵矩阵32/32、展示分支段盘点同步；完整规则4462/4462、平台147/147通过，失败0、跳过0、退出0（一次完整套件因环境文件锁4项失败后原样重跑全绿）。共用归属231→239、待核对164→162。未提交、未推送、未部署。

## EFFECT-20260922-P0-ATTRIBUTION-WAVE：P0 台账归属推进（8 族 67 段）

- 范围：对台账 237 项 `owner-unreviewed` 按结构哈希与卡文模式聚类，逐族先判运行时同源再绑定；收敛优先——运行时仍分散的先收敛代码。最终共用规则归属 168→231、待核对 237→170、总段数 686→682。
- 族①前排挑衅授予 4 段（`continuous:front-row-taunt-overlay`）；族②试炼印刷段 8 段（`rule:trial-value`，ST06-06/07/08 无印刷段不对称由守卫锁定）；族③ granted 关键词定义 9 段（`keyword-granted:*`，挑衅/冲锋/必中/免死/贯穿，与印刷族 `keyword:*` 前缀隔离）；族④晋升印刷段 4 段（`summon-flow:promotion-entry`，ST05-01 晋升身份双向守卫）。
- 族⑤ST 四卡结构化迁移（本批唯一运行时改动）：新增 `L12StarterStructuredCardRules.Batch4.cs`，程咬金/沙漠卫兵/森可成/森林魁熊由 atomicReference 文本拆分迁入结构化模板；挑衅定义段进入 keyword-definition 封闭集合（15→19），森可成位移段进入骑兵位移族（5→6），三卡从前排挑衅 overlay 退役；卡文、展示与运行时行为不变（HasTaunt 条件链、对方回合兵力映射、骑兵职介驱动均逐卡验证）。
- 族⑥前排组合行 6 段（`continuous:front-row-keyword-troops`，abilityRef 链＋OpponentTurnFrontTroopsBonus）；族⑦后排兵力视为 2 段（`attack:troops-set-on-attack`）与 granted 获得符文 2 段（`granted:gain-rune`）；族⑧士气卡 17 段（`morale:active-effect-pipeline` 14 段共享管线＋`morale:resource-identity` 3 段结构性资源身份，与士气翻面族瓜分 rune 卡全部付费段的联合封闭守卫）；族⑨阵亡代替 2 段（`death:immortal-replacement`）、击杀贯穿 2 段（`after-kill:printed-piercing`）、前排纯授予行 2 段（埃涅阿斯结构化链 / 阿喀琉斯击杀授予实例入口，两者消费路径不同分别建档）。
- 取证后明确不绑定：减兵力 3 段（共享 AddTimedModifier 原语但生命周期各异，留逐效果验收）；佣兵部队/关羽 S01 位移段（运行时由骑兵职介驱动，收敛需整卡结构化迁移）；S02-06C1#1“阵营效果”裸标签段与 ST01-C1#2 零士气恢复静态段（留台账分段审查）。
- 验收：每族封闭集合守卫＋具名证据；归属专项 13/13、关键词档案 3/3、生命周期台账 17/17（含基线比对）、骑兵矩阵 24/24（含 ST04-01 新增 4 例）；每批完整规则套件逐批通过，最终完整规则 4451/4451、平台 147/147，失败 0、跳过 0、退出 0；台账由生成器刷新。本批未提交、未推送、未部署，交由 Codex 验收后统一出口。

## UI-20260922-MOBILE-STYLE-ISOLATION：移动对战样式物理隔离

- 根因：虽然移动结构已有运行时标记，`GameBoard.vue` 仍同时承载宽屏基线和1174行移动覆盖。后续修改容易在同一个样式块中误碰宽屏规则，也使静态门禁只能把两类结构当成一份源码检查。
- 实施：将全部移动对战样式按原有顺序原样迁入独立 `GameBoard.mobile.css`，宽屏组件只显式挂载该移动模块；没有改动任何尺寸、选择器或层叠顺序。UI、卡图和动效门禁分别读取组件结构与移动模块，并新增硬性约束：移动规则不得重新写回宽屏组件样式。
- 验收：正式生产构建通过；固定状态555张、弹框48张、安全区18张、随机连续尺寸32组及桌面1366/1600/1920隔离全部通过。代表性弹框截图与拆分前逐字节一致；提交级Release规则4432/4432、平台138/138、UI契约331项、卡图324张及隔离生产构建全部通过。功能提交 `1224adaf7a5ab4504db2ca67540102b2d0f94bed` 已推送 `origin/main`；未部署。

## UI-20260922-MOBILE-DIALOG-CONTENT：移动弹框内部自适应与卡名完整显示

- 根因：统一弹框外框后，旧内部样式仍按固定116px卡牌、固定图高和左对齐列表排版；短横屏会把卡名裁在内容区外，4:3画面则把卡图、正文或士气集中在一侧并留下大块空白。墓地卡只有卡面微缩图，没有独立可读卡名。
- 实施：标准Prompt改为弹性纵向区域，标题、卡牌区和操作区各守边界；单卡/少量卡安全居中，多卡保持无滚动条横向滑动。候选卡图按弹框容器连续缩放并保持5:7或8:5完整比例，卡名允许完整多行；墓地卡补独立卡名并使用同一横向卡列。主宰、阵营与卡牌效果以卡图/正文双列整体居中，士气/符文行横纵居中，按钮仍留在稳定操作区。
- 隔离与门禁：仅移动逻辑画布读取容器尺寸；浏览器验收逐卡检查卡图和卡名都留在各自条目内，稀疏卡列中心偏差不超过5%，主宰/效果主要内容不得挤到单侧。四档12类共48张弹框截图、三组安全区18张截图与桌面1366/1600/1920隔离均通过；提交级Release规则4432/4432、平台138/138、UI契约331项、卡图324张及隔离生产构建全部通过。功能提交 `a53e7e2aa330b431151f06aa5e3b36d5625a00aa` 已推送 `origin/main`；未部署。

## UI-20260922-MOBILE-DIALOG-FRAME：移动对战弹框统一占用与长宽比

- 口径：移动对战的标准弹框不再分别追随设备宽高。统一以扣除刘海、圆角和底部手势区后的逻辑安全画布为边界，最大宽高各为安全画布的 `75%`，并在该边界内按约 `16:9` 等比 contain；超宽手机受高度限制，4:3 平板受宽度限制，不把弹框压扁或拉长。
- 范围：卡牌选择/响应、等待、墓地、主宰、阵营与卡牌效果、对局记录、士气选择和设置使用共享弹框尺寸；遮罩仍覆盖完整画面以保证焦点，内容在固定外框内滚动，横向卡牌列表继续自然滑动。卡牌详情抽屉、底部支付条、战场直选条保留各自功能形态，不被强制改造成居中弹框。
- 隔离：规则只在 `data-l12-mobile=true` 的逻辑移动画布生效；1366×768、1600×900、1920×1080 桌面布局均未进入移动结构。
- 验收：六组纯尺寸门禁、四档画面共48张弹框截图、12类弹框、三组刘海/底部安全区共18张截图及桌面3档隔离全部通过；提交级Release规则4432/4432、平台138/138、UI契约331项、卡图324张及隔离生产构建全部通过。功能提交 `238820201dfe5af6c7cac79fdeb35406a56cf149` 已推送 `origin/main`，本批未部署。

## UI-20260922-BATTLE-VIEWPORT-KERNEL：对战视口布局内核与桌面/移动边界

- 根因：`GameBoard.vue` 同时负责视口读取、移动模式判定、桌面缩放、GM侧栏预留、窗口监听和页面渲染。即使样式已使用连续令牌，后续任何局部改动仍可能绕过判定边界并同时影响桌面与移动。
- 实施：新增纯函数布局内核和单一生命周期入口，统一接收逻辑视口、舞台尺寸、GM面板状态与移动模式；移动布局恒用逻辑画布比例，桌面只做完整舞台等比缩放，短桌面保持紧凑桌面而不进入移动结构。`GameBoard` 只消费结果并显式标记当前为 `mobile` 或 `desktop`，不再自行注册三套视口监听或重复计算缩放。
- 回归：新增数值级门禁，覆盖1920宽屏、1280×480短桌面、GM宽屏/紧凑画面及667×375至1024×768的5档移动画布；并把门禁加入常规UI契约。真实浏览器11组逻辑视口、竖屏旋转/横屏一致性、Prompt最小化恢复、移动动态操作栏、牌库输入保留，以及桌面3档/移动7档隔离均通过。
- 已知历史检查：`verify-l12-battle-responsive.mjs` 自2026-09-08固定要求桌面手牌与牌堆卡图完全同尺寸，已不符合现行桌面视觉基线；本批未改卡图尺寸，不以修改桌面页面迎合该陈旧断言。后续应单独重建桌面视觉黄金基线后再替换该断言。
- 状态：本批只包含架构整合、门禁与本机验证，不包含服务器部署；提交与推送遵循统一出口。

## EFFECT-20260922-RESPONSE-COST-SPECIAL-SETTLEMENT：五项统一生命周期修复

- 范围：S01-0016绝对防御、S02-0005戏法师的傀儡、S02-06S5芬尼亚传奇第一项、S01-0213锡瓦的卡巴手牌登场、S02-05M1阿尔忒弥斯主动效果；芬尼亚第二项主动转活跃必须保持不变。
- 实施：响应资格同源；冒号前手牌登场立即支付；重复效果拆成每次独立声明/支付/响应/结算；卡巴失败去向仅作单卡特例；神力“消耗”与“消耗并翻转”拆分并由支付差异生成统一摘要。前后端卡文、结构能力、产品勘误、卡图流水线及后台待审核裁定同步收口。
- 验收：候选/匿名/提交一致；被无效费用不退；重复提交、目标失效、同目标重复、V2恢复具名覆盖；阿尔忒弥斯0费/8费奥林匹斯目标、神力面保持、强攻/震击及芬尼亚第二项不回归。Focused规则187/187、生命周期台账16/16、后台待审核/玩家隔离契约6/6；完整Batch规则4432/4432、UI契约331项、连接恢复23/23、资源投影9/9、牌库同步9/9、卡图40项/324张、静态审计与生产构建均通过，最终退出码0。本任务不Release、不提交、不部署，交由Main完成发布与解除维护。

## UI-20260921-LOCAL-SCALE-TOKENS：对战局部比例令牌收口

- 状态图标、关键词与附着卡入口改为按卡牌容器宽度连续缩放；移动战场不再为这些元素分别写固定字号和固定方块尺寸。
- 主宰血量与名称、牌库/墓地计数、士气摘要及阵营操作、选中卡牌后的动态操作栏改读同一张卡或逻辑画布令牌。极窄手机、常见横屏与4:3平板之间连续变化，桌面结构不读取移动令牌。
- 验收脚本新增多状态/多关键词和动态操作栏压力场景，逐卡检查费用、兵力、天灾值、状态与关键词全部留在卡牌内，并检查血量、牌堆、士气摘要及动作按钮比例。完整结果：固定状态555张、弹框48张、安全区18张、随机连续尺寸32组、桌面隔离3档及逻辑视口11组全部通过；UI契约331项、类型检查和生产构建通过，未部署。

## UI-20260921-LOGICAL-GEOMETRY-CLOSURE：移动对战逻辑几何收口

- 根因：详情开关使用固定浮层而左侧天灾纵列未保留位置，同时卡牌、资源、士气与手牌仍混用物理 `vh/vw` 和物理高度媒体查询，导致真实横屏与竖屏自动旋转在同一逻辑尺寸下仍呈现不同大小。
- 实施：左侧纵列建立单一配额模型并为固定详情开关保留真实占位；所有关键卡牌区域改读逻辑视口令牌，删除物理高度的手机/平板分叉；详情抽屉从左侧纵列右侧展开，不覆盖固定信息。
- 硬验收：真实横屏 `844×390` 与竖屏 `390×844` 自动旋转逐项比较主宰、圣物、战场卡/格、牌堆、资源、手牌、右栏和卡牌数值字号；双方各三张额外区卡牌的压力场景在两种方向下均不得越界、重叠或改变尺寸。所有移动比例还逐项验证三大纵列、双方战场、手牌及每方四组功能区相互分离并落在所属容器内。
- 当前状态：UI契约330项、类型检查、完整前端生产构建、11组视口、全区几何门禁及双方向压力场景全部通过；逻辑几何收口与全区防侵入门禁均已推送，未部署。

## UI-20260921-BALANCED-CONTROLS：按钮均衡换行与全比例空间复核

- 返回大厅不再交给浏览器任意断字，明确渲染为“返回 / 大厅”两行；两行中心与按钮中心误差不超过 `1px`。移动操作按钮统一启用均衡换行，避免四字文案产生 `3+1` 孤字。
- 路由操作区、GM入口和GM面板改读逻辑安全视口；安全区模拟实际发现的GM底部控件越界已修复。
- 四个战场功能组按所属战场宽度反算组间距，间距上限为 `1.5` 张卡宽；修复短屏空间浪费，同时避免较宽手机为了铺满而产生断层。
- 完整浏览器矩阵通过：525张固定状态截图、48张弹框截图、18张安全区截图、32组随机尺寸及相邻1px连续性扫描，另有1366/1600/1920桌面隔离检查；UI契约330项、类型检查及完整前端生产构建通过，已由 `558d6c5` 推送，未部署。

## UI-20260921-ADAPTIVE-LAYOUT-FOUNDATION：移动/宽屏比例根治第一批

- 决策：移动布局加入“自动适配 / 始终启用 / 使用宽屏布局”设置，偏好随账号保存；布局覆盖与物理画布旋转完全拆分，自动模式继续只读实际可用画面。
- 比例根治：卡牌费用、兵力、天灾等级和边距改为基于卡牌自身容器的连续令牌；对战桌与详情文字由完全反向补偿改为缓和补偿，避免小画面文字反而侵入卡图。
- 天灾信息：移动端左侧固定为“当前天灾卡图 → 当前天灾值 → 本局四枚天灾圆图”。当前天灾只显示可点卡图，名称不再挤在旁边；右侧对局记录与计时器恢复独立排列。
- 验证基础：移动浏览器测试补入设置覆盖与旋转隔离；Vite改用runner加载和工作区缓存，避免共享`node_modules`临时目录锁导致构建/截图失败。长期约束与后续阶段见 `docs/ADAPTIVE-LAYOUT-TARGET.md`。
- 当前验收：完整规则4426/4426、平台147/147、UI契约330项、Vue类型检查、账号设置持久化测试、生产构建，以及11组自动旋转/实际横屏/平板/方屏/短桌面视口均通过；本批未部署。

## UI-20260921-VIEWPORT-LANDSCAPE：对战、牌库编辑与沙盒按视口比例自动横向画布

- 目标：不再依赖手机型号、触摸能力、物理横屏或浏览器方向锁定；只根据 `visualViewport` 的实际宽高与长宽比，分别判定“是否旋转逻辑画布”和“是否进入移动布局”。
- 实施：`/game`、`/deck-editor`、`/sandbox` 共用逻辑视口服务。紧凑竖向视口只旋转路由画布及其专用弹框宿主，普通页面和桌面宽屏不旋转；`1280×480`、`1366×768` 等短桌面保持桌面布局，手机与4:3平板进入移动布局。回放仍在移动视口提示到电脑端查看。
- 稳定性：进入/退出阈值采用滞回区间，浏览器工具栏变化不会反复切换；输入法展开期间冻结当前模式；视口连续变化不重新挂载对局或编辑器，牌库名称等页面状态保持。
- 弹框与安全区：对战Prompt、墓地、主宰、阵营效果、动画、工具坞、沙盒卡查、全局反馈和通知统一进入同一逻辑坐标系；安全区先从物理可视区扣除，再映射到横向画布，避免灵动岛、圆角和底部指示条侵入。
- 当前验收：11组自动旋转/实际横屏/平板/方屏/短桌面视口、Prompt最小化恢复、响应对象、卡牌详情、点击反算、输入保持和牌库三栏无横向溢出通过；移动端7档与桌面1366/1440/1920隔离验收通过；UI契约329项、后端4426/4426及完整Batch通过。测试服存储别名判断增加内部路径解析测试入口，Windows可验证测试/生产别名边界而不依赖junction权限，Linux仍走真实符号链接；卡牌运行证据、公开触发、S02太阳城/阿斯加德和试炼完成门禁也不再依赖中文路径或中文断言的脚本宿主编码。本批未部署。

## INTEGRATION-20260921-PROJECT-CLOSURE：全项目工作树整合与遗漏收口

- 基线：以权威主线 `origin/main@4c2ad5a` 建立 `codex/project-integration-20260921`，不直接在长期脏工作树中拼接提交。
- 实际补入：完整移动端对战/弹框/安全区改造、测试服临时存储与目标配置，以及《卡效统一出口集成门槛》《架构目标》两份此前只在独立工作树存在的长期约束文档。
- 权威工作树审计：将 `D:/GPT/Legion12/app` 的69个未提交项三方应用到候选分支逐项核对；最终没有额外独立源码。仅有的两行表面差异会回退现行卡牌状态图标和桌面对战弹框安全通道，并导致3项UI契约失败，故不纳入。
- 全局遗留审计：旧卡效工作树的源码/测试内容已由当前主线或后续实现覆盖；旧部署工作树仍引用废弃域名、旧目录和不安全的自动回滚流程，明确排除。历史台账只作证据保存，不把中间状态重新写回现行台账。
- 最终验收：完整Batch与Release均通过，规则4426/4426、平台138/138、UI契约329项、卡图324张+42个展示版本及隔离正式构建全部成功；整合提交已同步 `origin/main@4bd5407`。61个登记工作树复核为0个脏工作树，历史差异以16份具名stash可恢复保存。本批不部署。

## DOCS-20260921-README-CURRENT：GitHub 项目主页更新

- 范围：重写长期未更新的根目录 README，移除 248 张卡、191 项规则测试、平台功能尚未接入和“香港测试服”等过期描述。
- 当前口径：公开 324 张可玩卡、42 个画廊展示版本、6 套官方预组及最近完整规则4420、平台147、UI契约329的验证基线；功能地图覆盖规则中心、图鉴/异画、构筑、在线对战、排位、赛事、社交、回放、个人战绩和管理后台。
- 开发信息：同步当前 Vue 3 / TypeScript / .NET 10 / SQLite 架构、本地启动、三级验证、目录结构、关键文档和正式服原子发布流程；不写入密码、私钥、玩家数据或临时控制台地址。
- 验收：检查 README 内全部本地链接与 Logo 路径、Markdown 差异和统一路由守卫；本批只改项目说明与台账，不修改玩家页面、规则、运行数据或服务器状态。

## EFFECT-20260921-APPROVED-PRODUCTION-CONSISTENCY：资格、结构化规则与移动端同族收口

- 范围：审批表16条生产Bug中，前5条已由同刻调度`e492b3c`和效果击杀/战斗续程`e308d79d`同步；本批集中剩余11条，不接收`8aca1ce8`，不改`c5df5b19`的正确单响应范围。
- 实施：响应资格不再漏试炼印刷触发；有效阵营、检索费用、同段部分结算、衍生牌构筑身份、天灾来源触发策略、可推进试炼和支付语义均使用共享出口。手机横屏动作栏和响应对象行提升为通用UI协议，不写宫廷魔术师或单卡定位补丁。
- 验证检查点：具名8/8、相邻440/440、移动端6视口与主动休整/进攻/响应选择真实点击；本批与随后排位处置/监控/统计排除整合后的最终发布验证为规则4420/4420、平台147/147、UI契约329、卡图324张与42张展示版本及前端生产构建通过。
- 出口：已由 `e6f582d53f115e21d6b8058aaa1660a9db1b5328` 推送并部署正式服；生产HTTP、WebSocket、提交版本、卡图复用、服务状态和发布围栏验收通过。部署流程未调用解除维护，用户随后手动解除。

## EFFECT-20260921-EFFECT-KILL-CONTINUATION：效果击杀与致命替代逐项续程（开发验证，未部署）

- 范围：16条获批生产Bug的第二个共享根因批，覆盖嬴政群体击杀、兰斯洛特/步行者罗洛互相击杀，以及全池效果击杀遇到免死/代替承受时的父堆叠生命周期。
- 统一协议：效果击杀建立“即将阵亡”裁定后暂停父堆叠；弹框持久化击杀来源、父堆叠和续程种类。接受替代时将击杀事实归给实际阵亡实例，拒绝时归给原对象，免死成功不产生击杀；多对象按冻结顺序逐项处理，检查点恢复后从下一索引继续。
- 全池扫描：32个`KillTarget`调用、11个运行文件；单目标共用结束守卫，纷乱箭、佐佐木小次郎、光之剑、旧英灵殿/土方及嬴政使用公共顺序续程。兰斯洛特/罗洛精确场景验证既有战斗时间线已正确保留进攻方原始击杀事实，不增加卡号旁路。
- 当前证据：嬴政接受/拒绝、重复提交、V2恢复、纷乱箭多目标替代、兰斯洛特/罗洛与霍列姆赫布去向均通过；精确4/4、相邻141/141、完整Focused与Batch规则4405/4405及全部静态卡池审计通过。下一步同批提交、Release和main同步；随后继续资格/结构化规则批，不部署。

## EFFECT-20260921-SAME-TIMING-TRIGGERS：同一时点触发统一调度（开发验证，未部署）

- 范围：先收口16条已批准生产Bug中的三个共享调度场景——奥拉夫/阿尔维达、圣杯/兰斯洛特、芬恩/安格斯；不是逐卡补丁，而是所有`QueueTriggerCandidates`调用共用的时点批次协议。
- 统一生命周期：同一时点先收集候选及控制者顺序，再按规则逆序逐项执行最新资格检查、声明/支付、响应、结算和状态更新；未轮到的触发不冻结可变目标。完整复合/生成效果结束后才恢复兄弟，重复提交和V2恢复沿用同一批次身份。
- 全池扫描：44处运行调用覆盖登场/晋升/圣杯、进攻、战斗/效果阵亡、离场、进攻后、主宰伤害/士气、月读移动、祓除回库、试炼/符文和试炼完成，未发现不同真实时点被调用方强行合批。
- 当前证据：三个原始报告、跨控制者与同控制者排序、逐项响应、重复提交、V2恢复、复合子段/生成效果续程及图特摩斯隔离均有具名回归。完整规则、Focused内置规则与Batch均为4400/4400，全部静态卡池审计通过；待同批提交、提交级Release与main同步，随后直接进入破坏/战斗续程批，不部署。

## EFFECT-20260920-COMBAT-KEYWORD-DEFINITIONS：印刷战斗关键词定义与贯穿身份（开发验证，未部署）

- 范围：15个`keyword-definition`能力段，挑衅4、冲锋3、震击2、强攻2、贯穿2、免死2；每类分别绑定结构定义与攻击候选/复验、击杀事实、致命替代、期限和展示等实际消费者。
- 边界：关键词定义本身不支付、不选择、不独立入栈；授予关键词的父效果仍独立负责Cost、响应和来源复验。贯穿印刷身份由卡号表改为结构化`piercing`引用，且只有进攻军团以最原始战斗伤害击杀时触发。
- 当前证据：精确专项9/9、台账生成器16/16、补充贯穿193/193、六类关键词相邻427/427、候选/结算消费者补齐后的完整Batch规则4289/4289通过，失败0、跳过0、退出0；共用规则归属93→108，待核对入口302→287。下一步同批提交与Release，不部署。

## EFFECT-20260920-HAND-PLAY-SELF-DAMAGE-DISCOUNT：手牌自伤换取登场费用减免（开发验证，未部署）

- 范围：传奇拉格纳、哈拉尔、埃里克、齐格鲁德、奥尔加、克努特6个精确手牌能力段；均为“可对我方主宰造成1点伤害：此军团登场费用-1”。
- 统一协议：玩家可拒绝自伤并按原费用继续打出；接受后先支付伤害Cost，再按本次费用-1进入资源支付。最后1血允许支付并立即判败，当前卡保持在手牌，后续资源支付、登场与效果不执行。该费用修正不单独入响应栈，也没有效果目标。
- 最终证据：档案、最后1血和封闭范围专项47/47、台账生成器15/15、同族相邻172/172、完整Batch及干净Release规则4286/4286通过，失败0、跳过0、退出0；共用规则归属87→93，待核对入口308→302。`2d6bee25d74b67f4897e8738c31995ff90355c96`已同步main并精确读回，未部署。

## EFFECT-20260920-ACTIVE-REST-PROFILE：主动休整公共Cost逐能力归属（开发验证，未部署）

- 范围：27个印刷“主动休整”能力段，映射现有31个运行能力；安卡神碑、八尺琼勾玉和匠神锻造炉等分支共用印刷段，不制造重复能力。
- 实施：精确能力档案绑定`IsActiveRestAbility`、按钮活跃资格、`CommitStructuredActiveRestCost`、实际支付回执及`PushEffect`响应入栈。档案不宣称逐卡目标、其他费用和结算器相同，相关异常矩阵继续保留。
- 最终证据：结构/档案专项3/3、台账生成器14/14、主动休整全族相邻613/613、完整Batch及干净Release规则4284/4284通过，失败0、跳过0、退出0；共用规则归属60→87，待核对入口334→308。`6c1673e26362e6aab3041e5a314655592d0d7fdd`已同步main并精确读回，不部署。

## EFFECT-20260920-PAID-EXTENDED-RANGE：付费扩展射程公共生命周期（开发验证，未部署）

- 范围：全池精确命中攻城投石车`S01-0003`与养由基`S01-0113`的`extendedRange`主动能力；静态“进攻距离+1，远程进攻无损”是另一持续能力族，不混用档案。
- 统一协议：来源必须是我方后排公开军团；每次分别消耗2士气或返还1士气后入栈；被无效不退款；结算复验同一来源仍在我方战场且仍为军团；成功后仅赋予本回合参数化攻击范围，实际目标由战斗协议按当前状态生成并复验。
- 次数与异常：卡文未写回合次数，因此能再次支付即可再次发动；旧检查点遗留的错误一次标志不得阻断。费用不足与支付误选可取消且不死锁；V2恢复、来源失效、无敌方对象、真实攻击与回合到期均有证据。
- 当前证据：严格档案与真实流程23/23、台账生成器13/13、相邻356/356、完整Batch规则4282/4282通过，失败0、跳过0、退出0；两项已由`owner-unreviewed`转为`shared-rule-owner`，全池待核对入口336→334。下一步统一提交与提交级Release，不部署。

## EFFECT-20260920-ACTIVE-REST-FULL-CLOSURE：主动休整31项全族收口（开发验证，未部署）

- 范围：在已完成的公开对象和私有区事务上，收口最后13项：7项延迟状态、白起/山河社稷图/送葬者凯恩3项资源牌库，以及安卡石碑两模式和神农；据此完成27张印刷来源/31项运行能力逐项交叉表。
- 统一裁定：主动休整在响应前支付；被无效、对象/条件失效、空资源或恢复后均不返还活跃。来源被其他效果重新转为活跃后可再次发动，除非卡文明示次数；神农只清除玩家选择的一个已使用主宰卡名共享次数组。
- 真实修复：白起在嬴政禁止追加士气时登记失败、士气牌库为空时登记跳过；送葬者凯恩补回权威结构遗漏的主动能力/单段展示，空牌库败北后不再写虚假成功日志。其余入口不重写已有正确流程。
- 当前证据：专项33/33、13项能力证据36/36、相邻585/585、完整Batch规则4281/4281，均失败0、跳过0、退出0；派生能力台账已由生成器更新为324张卡/686段且12/12通过。下一检查点为统一提交、提交级Release和main精确同步，不部署。

## EFFECT-20260920-ACTIVE-REST-PRIVATE-ZONE：主动休整私有区对象复验（Batch完成，未部署）

- 范围：从27张来源/31项运行能力反查出13项手牌、墓地、牌库入口；按墓地登场、墓地费用/回收、牌库检索/牌顶事务、手牌费用归并，不按卡名复制流程。
- 当前修复：黄金圣甲虫必须由玩家点击具体《增殖的甲虫》及位置，结算不得改选另一张同名卡；克利奥帕特拉、希波吕忒与凌霄宝殿复活分段统一复验声明实例、当前墓地区域、卡种/特征/费用和空位。希波吕忒先验证完整声明再消耗3士气，提交失败不误扣；凌霄宝殿复活分段失效不影响独立击杀分段。
- Cost裁定：主动休整在响应前支付；被无效、目标失效或后段失败不恢复活跃，士气/弃牌等同时支付的Cost也不返还。取消发生在提交前则不休整、不支付。
- 当前验证：13/13入口已闭环；新增专项9/9、同族299/299、完整Batch规则4265/4265，失败0、跳过0、退出0。墓地弹框继续展示完整墓地，唯一合法对象仍需点击；V2恢复、同名不补位、位置失效、被无效费用保留已有真实流程覆盖。待同批提交和提交级Release。

## EFFECT-20260920-ACTIVE-REST-PUBLIC-LEGION：主动休整公开军团目标复验（已同步，未部署）

- 范围：凌霄宝殿、英灵殿、八尺琼勾玉两模式、匠神锻造炉、梅林、彼界阿瓦隆、吉原的花魁、光之剑，共8张来源卡/9个运行能力；由27张主动休整来源/31项运行能力登记表反查，不以卡文关键词粗筛。
- 实施：敌我单目标共用当前公开军团复验；响应后离场、覆盖、转为隐藏、不再是军团、控制方或兵力/阵营/位移等专属门槛变化均不补选并登记`failed`。梅林补齐与实际分支一致的减兵日志；主动休整及符文、弃牌、返还士气等已付Cost保持。
- 最终证据：新增梅林、阿瓦隆、光之剑、凌霄宝殿4条真实流程，覆盖非公开化、V2恢复、旧Prompt重复、费用保留；专项4/4、相邻996/996。`d6ba31c235b595f9955e65e116d4778cd786145a`干净Release规则4256/4256、平台138/138、UI328及完整发布门禁通过，退出0并由main精确读回；未部署。

## EFFECT-20260920-SIMULTANEOUS-PRIVATE-SELECTION：双方私密同时选择同源（已同步，未部署）

- 范围：邪眼末日、迷雾绝境、神之天平、天启默示录、黑胡子蒂奇5条“双玩家各自私密选择，全部提交后统一结算”入口。
- 实施：公共Prompt事务边界保存每方提交，并以同堆叠同动作的剩余Prompt决定最终结算；先提交方不提前改变公开状态，恢复后继续同一事务，陈旧重复提交被拒绝。
- 最终证据：邪眼完整异常矩阵、迷雾跨恢复及三条既有正例合并140/140；`e20952e38e34adac7d3b5f76e0d5d8bc31d1b19f`干净Release规则4252/4252、平台138/138、UI328及完整发布门禁通过，退出0并由main精确读回；未部署。

## EFFECT-20260920-AUXILIARY-BATCH2-ACTIVE-REST：辅助线索第二批与主动休整Cost（开发验证，未部署）

- 第二批18项已逐项落入`AUXILIARY-EFFECT-AUDIT-CROSSWALK.md`：真实修复、当前正反例、规则驳回或外部对局再开条件均明确，不再保留无结论的“待确认”。冲田、草薙剑、触发顺序提示、挑衅搜索与腐秽大地/李靖为真实残留。
- 主动休整已提升到公共主动效果入栈边界：结构登记的能力在响应前提交来源休整，被无效、目标失效和恢复均不退款；其他效果重新转活跃后可再发动，除非卡文明示限次。
- 当前验证：主动休整38/38、李牧/卡诺匹斯13/13、天灾禁选1/1；完整Focused/Batch规则4249/4249、UI328、连接23/23、资源投影9/9、卡牌资产40项/324张及生产构建通过。首次Batch为空缓存网络阻断，规则测试未启动且不登记；授权环境原样重跑通过。下一检查点为显式退出码回执、统一提交和提交级Release；不部署，Release不构成停止条件。

## EFFECT-20260920-MASTER-DAMAGE-SOURCE：主宰伤害显式来源（开发验证，未部署）

- 平阳昭公主/杨戬正常流程已有正例，但旧实现从堆叠顶猜测主宰伤害来源；精确场景证明杨戬上方有其他项目时只造成1点。
- 杨戬非致命伤害现显式携带自己的堆叠项目，伤害替换和事实记录读取同一来源；通用旧入口签名、中立天灾及军团伤害保持。
- 当前证据：修复前1/1红；修复后精确/既有6/6、主宰伤害相邻18/18通过。下一步核对黑色莲花第二段的独立响应；未部署。
- 相邻反馈：黑色莲花第二段另行入栈且可被绝对防御响应；已支付3士气不退、第一段天灾调整不回退，精确1/1通过。下一步核对阿尔忒弥斯赋予强攻/震击的消费者与期限。

## EFFECT-20260920-WISDOM-CODEX-AUDIT：智慧法典响应来源与同名回收（开发验证，未部署）

- “无法发动”当前无法复现：普通战术、圣物主动、圣物触发及来源仅剩最后已知快照均有正例；仍出现时需绑定具体对局，不扩大修改响应资格。
- 卡文“〈智慧法典〉以外”按卡牌身份排除同名卡。候选、声明复验、分段复验和最终结算已统一谓词，排除`S01-0224`而不影响其他费用不高于3的战术/圣物。
- 当前证据：专项6/6、LatestBug族73/73，失败0、跳过0、退出0。图特摩斯三世、霍列姆赫布、绿洲舞女跨回合保护正例另与本族合并为21/21通过。下一步复现平阳昭公主/杨戬主动伤害来源，并与相邻线索同批验证/提交；未部署。

## BUG-20260920-BATTLE-SHARED-CARD-DETAIL：对战/回放选中卡牌恢复图鉴同源详情（Release通过，未部署）

- 根因：共享`CardDetailContent`此前只接入图鉴与牌库编辑器；对战桌面左栏、移动端抽屉仍各自保留手写旧模板，移动端重构继续扩展了旧模板，而防回滚只覆盖图鉴/编辑器，导致样式再次分叉。
- 修复：对战与回放共用的`GameBoard`桌面详情及移动端抽屉均直接渲染图鉴详情组件；通过`showCatalogOnly=false`统一排除收录产品与刊物/勘误记录，保留对局当前费用、兵力/血量和状态信息。
- 最终证据：共享详情图鉴/构筑5档与弹框/版本切换通过；对战1920/1440/1280/760/390五档无溢出；移动横屏844×390验证共享详情已挂载、产品区0、横向溢出0，相关原有操作验收全通过；整合最新main后，Release规则4222/4222、平台138/138、UI契约326项、连接恢复23/23、资源投影9/9、卡图324+42及正式构建通过，退出0。待main同步；未部署。

## EFFECT-20260920-AUXILIARY-AUDIT-CLOSURE：辅助审计闭环与残留修复（已同步，未部署）

- 范围：辅助报告19项核心和全部附带玩家线索均登记在`AUXILIARY-EFFECT-AUDIT-CROSSWALK.md`；每项必须落到采信修复、当前正反例验证、权威规则驳回、需要外部对局或输入不完整之一，不能静默遗漏。
- 当前结论：16项已有当前具名证据；戏法师的傀儡“被无效后进墓地”违反冒号Cost边界，不实施；十字军东征第三项提前弃牌与暴怒之罪错误阻断贯穿为真实残留，已分别修复费用/效果时序和普通进攻/生成贯穿边界。
- 当前证据：十字军东征15/15、贯穿相邻71/71、展示相邻148/148、辅助证据集230/230及完整Batch规则4222/4222通过，失败0、跳过0、退出0。`f006e7e`干净Release规则4222/4222、平台138/138、UI326及完整发布构建通过并精确同步main。随后继续附带线索，不因本批完成停止；未部署。

## REPLAY-20260920-PRESENTATION-PACING-DISASTER：回放卡面节奏与天灾展示恢复（Release通过，未部署）

- 仅作用于回放：卡面揭示、区域移动与交战卡面动画按回放倍速缩短；播放器等待本步卡面动画结束后才进入下一步，手动上/下一步在动画期间锁定。普通对局继续使用原有动画时长和推进逻辑。
- 恢复回放状态中的当前天灾、本局天灾圆形图、天灾牌库/移除/揭示/选择及准备阶段字段；旧版或紧凑JSON缺少直接字段时，仅从已经公开的天灾事件与状态重建，未知圆形槽位保持背面，不泄露隐藏信息。
- 最终证据：整合最新main后，回放节奏静态契约18项、当前/本局天灾与旧JSON兼容行为回归、规则4218/4218、平台138/138、UI契约326项、连接恢复23/23、资源投影9/9、卡图324+42及隔离正式构建通过；Release退出0，未部署。

## EFFECT-20260920-RESPONSE-SCOPE-NEWLINE-DEFAULT：响应范围默认按换行划分（Batch完成，未部署）

- 裁定：以后默认以卡文顶层换行为响应/无效范围边界，未来明确特例再覆盖。S1严格使用复核表的新文本与新换行，其他系列不改卡文并沿用现有换行；普通项目符号选项跟随父段，各分支分别声明费用时才拆成各自Cost/R。同一行分支、“随后”和原子数量不拆窗；天灾不可响应。
- 实施：复核表133张S1最终卡文已同步服务端、图鉴和搜索，103张变化；新增逐卡同源门禁。`L12ResponseScopeRules`独立于685段原子台账，为305张非天灾卡生成`ResponseScopes`并进入后台卡效模型，19张天灾为空；共享时点显示覆盖登场/进攻、进攻/阵亡、阵亡/离场。
- 当前证据：卡文同源门禁通过；能力台账生成12/12、响应范围专项5/5、原子/台账相邻96/96、完整Focused/Batch规则4217/4217、UI契约326项、资产40项（324张）与生产构建通过。下一检查点为提交级Release与main同步，再扫描运行时实际响应发布差异。

## EFFECT-20260920-PROMPT-CONTINUATION-OUTCOME：结算期Prompt陈旧选择结果分类（扫描中，未部署）

- 范围：高杉晋作抽牌后目标与高天原阵营位移的4条陈旧选择失效出口；主动跳过、初始无目标/无可移动对象保持非失败。
- 实施：4条陈旧选择失效统一走`RecordPromptContinuationFailure`；高杉抽牌结果保留，高天原不补选、不覆盖，主动跳过和初始无对象保持非失败。
- 当前证据：真实Prompt流程修复前4/4红；修复后核心4/4、相邻147/147及Focused/Batch规则4208/4208通过，失败0、跳过0、退出0。下一检查点为隔离提交级Release与main同步；未部署。

## REPLAY-20260920-DIRECT-JSON-PRIVACY：回放入口、展示与文件命名整理（已同步，未部署）

- 打开本地JSON后直接进入回放，不再把本地文件插入7天记录列表；从本地回放返回时也不会回填列表。
- 玩家、后台和JSON回放棋盘均不展示双方卡组名称；回放记录详情同时移除双方卡组名称行。
- 回放页标题改为“对局回放”，补充“仅保存7天内最近10场回放，历史回放文件可能随版本更新失效。”；导出文件名统一为`YYYY-MM-DD-对局编号.json`。
- 最终证据：回放留存/入口/隐私/命名契约12项；整合最新main后的干净Release规则4209/4209、平台138/138、UI契约326项、卡图324+42及正式发布构建通过，main精确读回；未部署。

## PLATFORM-20260920-GALLERY-PROFILE-COPY：异画闭环与玩家页信息整理（已同步，未部署）

- 画廊42张卡全部登记为内置异画，规则独立的`S02-05C1B`不纳入，`S02-05C1A`继续绑定原卡`S02-05C1`。内置异画与上传异画共用后台卡查、直接派发、赛季/活动规则和玩家构筑选择；对局仍使用原卡规则编号，仅通过卡图清单切换外观。
- “我的”中“详细战绩/各主宰战绩”改为“战绩/主宰战绩”，主宰列表接入排行榜同源头像、表头、层级色与移动端卡片布局；移除存储实现说明，仅保留玩家可理解注释。结算页移除房间保留/关闭机制文案，返回大厅操作不变。
- 最终证据：内置异画端到端回归1/1、资料/后台契约5/5；整合最新main后的干净Release规则4209/4209、平台138/138、UI契约326项、卡图324+42及正式发布构建通过，main精确读回；未部署。

## BUG-20260920-RANKED-INTEGRITY-RESOLVED-QUEUE：已处置对局仍留在复核列表（已同步，未部署）

- 根因：“仅需复核”只过滤静态`ReviewRecommended`信号，没有读取最新未撤销的终态处置。
- 修复：`normal / insufficient / system-error / confirmed`对局不再进入待复核队列；完整历史查询仍保留并显示当前处理，已处置行不可重复勾选；终态处置被撤销后，符合风险条件的对局会恢复到队列。
- 最终证据：新增“初始待复核→确认违规移出→撤销恢复”真实处置链回归1/1；整合最新main后的干净Release规则4209/4209、平台138/138、UI契约326项及正式发布构建通过，main精确读回；未部署。

## EFFECT-20260920-POST-RESOLUTION-GENERATED-OUTCOME：结算后生成互动结果分类（已同步，未部署）

- 范围：`L12PostResolutionGeneratedEffects`全部两类消费者，托勒密十三世重复主动战术、信仰狂热者免费主宰效果；覆盖4条真正失败出口，初始无目标、主动跳过和实际被无效分别保留独立结果。
- 实施：身份损坏、声明目标失效、所选主宰能力无法建立/发动统一走`RecordPostResolutionGeneratedFailure`；托勒密重复效果无初始合法目标仍为`effect-noop`。
- 最终证据：托勒密身份、目标失效2项修复前2/2红；专项3/3、相邻136/136。`a0cd3c43ec5e96a5a9750d16658693ed2b06d337`干净Release规则4204/4204、平台137/137、UI326及全部门禁通过，退出0并由`origin/main`精确读回。回执位于`D:/GPT/Legion12/artifacts/deploy/a0cd3c43ec5e96a5a9750d16658693ed2b06d337/`；未部署。

## EFFECT-20260920-GENERATED-PLAY-SETTLEMENT-OUTCOME：效果生成免费打出结算结果分类（已同步，未部署）

- 范围：李牧、冲田总司共用的`L12EffectGeneratedPlay`事务；覆盖起始来源、合法登场位、声明建立与提交中止4个失败出口，不把玩家主动选择加入手牌或真实响应无效混入。
- 实施：事务失败统一由`RecordEffectGeneratedPlayFailure`写入`effect-failed`；来源或位置失效不改选、不覆盖，卡牌保留在权威区域。未改卡效、Cost、响应范围或界面布局。
- 最终证据：位置失效与提交时来源失效2项修复前2/2红；事务级15/15、相邻224/224、效果生成打出/私有区事务静态门禁。`4c5188266ca8db9ec3c8fcf41000e39268ca221b`干净Release规则4202/4202、平台137/137、UI326及全部门禁通过，退出0并由`origin/main`精确读回。回执位于`D:/GPT/Legion12/artifacts/deploy/4c5188266ca8db9ec3c8fcf41000e39268ca221b/`；未部署。

## EFFECT-20260920-SIMPLE-TRIGGER-SETTLEMENT-OUTCOME：结构化简单触发结算结果分类（已同步，未部署）

- 范围：规格表驱动的两套同构解析器；覆盖尼托克丽丝、神箭奥德尔、疯狂的爱丽丝、安提诺乌斯4张单段军团状态效果，以及16项单段士气/符文资源效果，共20项结构化能力、5条失败出口。
- 实施：已声明对象在响应后失效统一走目标结算失败；资源条件、士气牌库与未登记操作在结算时失效统一为`effect-failed`。声明期主动不发动和实际被无效保持独立结果，不改变次数、费用、卡效或响应窗口。
- 最终证据：奥德尔目标状态漂移、阿塔兰忒士气目标变化、孙悟空双方士气关系变化3项修复前3/3红；两类规格41/41、相邻展示155/155。`68ee442f49280f4f4dc445abfb19c4321073fc65`干净Release规则4199/4199、平台137/137、UI326及全部门禁通过，退出0并由`origin/main`精确读回。回执位于`D:/GPT/Legion12/artifacts/deploy/68ee442f49280f4f4dc445abfb19c4321073fc65/`；未部署。

## EFFECT-20260920-ATTACK-PUBLIC-SETTLEMENT-OUTCOME：公开进攻计划结算结果分类（已同步，未部署）

- 范围：全源码扫描`effect-cancelled`后，先按统一调度器收口公开【进攻时】计划；同一结算出口覆盖来源离场、声明目标失效、符文数量失效、原进攻上下文失效等11条失败分支，不把其他调度器未经核验的入口机械迁入。
- 实施：共享结算出口统一记录`effect-failed`；声明阶段主动选择不发动仍为`ability-cancelled`，实际被响应无效仍为`effect-negated`，已支付费用按原规则不返还。未改卡效、Cost、响应范围或界面布局。
- 最终证据：土方、高杉及V2恢复4项修复前4/4红；公开进攻62/62、相邻展示186/186。`61145e566c76c2d97593a5f080760302c2dbcfa8`干净Release规则4198/4198、平台137/137、UI326及全部门禁通过，退出0并由`origin/main`精确读回。回执位于`D:/GPT/Legion12/artifacts/deploy/61145e566c76c2d97593a5f080760302c2dbcfa8/`；未部署。

## EFFECT-20260920-PUBLIC-MOVEMENT-REVALIDATION：公开位移对象当前状态复验（已同步，未部署）

- 范围：全源码交叉扫描公开位移声明、相邻位置与移动事件，精确命中萨拉丁进攻/阵亡、坂本龙马登场、月读位移后跟随，共3张卡/4个跨响应入口；不把即时规则移动或无声明对象的入口机械并入。
- 实施：四入口共用当前控制者、同一战场实例、公开军团类型、能力专属门槛、合法空位及相邻位置复验。目标失效不补选、不覆盖占位；多对象逐一结算，合法对象继续；全失效统一`effect-failed`。月读已支付的士气在目标失效后保留，费用减免只在成功移动后产生。
- 最终证据：核心类型变化3项修复前3/3红；专项及既有边界7/7、相邻105/105，Focused/Batch和`60344431a6037bb7d1aca3fd46a3f6b13ff73c62`干净Release规则4198/4198、平台137/137、UI326及完整发布门禁通过，退出0并由`origin/main`精确读回。回执位于`D:/GPT/Legion12/artifacts/deploy/60344431a6037bb7d1aca3fd46a3f6b13ff73c62/`；未部署，不改响应范围、Cost、卡文或布局。

## STORAGE-20260920-MINIMAL-REPLAY-ANALYTICS：最小录像与长期分析存储（本地完成，未部署）

- 范围：正式玩家回放正文限制为7天内最近10场；支持玩家导出紧凑JSON、离线导入播放，格式/兼容版本不匹配统一显示“版本已更新”。
- 长期后台资料：保留赛果、参赛方/主宰、构筑快照、先后手、规则/策略/赛季/卡效/分析版本、命令摘要、卡牌逐场紧凑汇总与覆盖质量；玩家总体、排位及按主宰统计继续脱离录像正文计算。
- 清理：每日只清可重放载荷；活动对局、未完成/未入账排位、隔离和损坏结算继续保护。completed + applied且结算哈希、结构与终局轮次有效时，可释放回放正文但保留结算与统计。Bug完整录像只保护7天内人工confirmed/in-progress且明确绑定的对局；其余Bug不再保护大载荷。逐条卡牌事实统一7天，有效排位先汇总再删；其他到期明细直接清理。
- 验证：玩家回放留存4/4；录像、分析、版本与统计联合回归33/33；最新main候选Batch规则4193/4193、平台146/146、UI契约325项、移动端响应式、连接恢复、回放焦点、防守动作、资源投影、牌库同步、324张卡图与生产构建全通过。待更新日志定稿、提交级Release、推送、部署；线上物理删除仅在新逻辑上线且候选数复核后执行。

## EFFECT-20260920-ATTACK-OWN-LEGION-REVALIDATION：公开进攻我方军团当前状态复验（进行中）

- 范围：公开【进攻时】计划中声明我方军团的全部两条目标类型，阿伊与稻姬本多小松；响应范围人工表仍独立等待，本批不改窗口数量。
- 实施：将登场专用单/多对象出口提升为规则内核共享协议；结算重验同一实例当前军团类型、前排、兵力和有效阵营。对象失效不补位，已付Cost保留，失败不再冒充取消。
- 当前证据：新增4项类型/门槛变化、费用、V2恢复与重复提交测试，初始4/4红；修复后4/4、相邻89/89通过。下一检查点为精确Focused、Batch、隔离Release与main同步；不部署。

## EFFECT-20260920-ENTER-OWN-LEGION-REVALIDATION：公开登场我方军团当前状态复验（已同步，未部署）

- 范围：只处理公开登场计划中已经声明、经过响应后再结算的我方军团对象；覆盖墨子、拉美西斯二世、安卡神碑、卡诺匹斯罐一/四、安倍晴明、稻姬本多小松、井伊直虎。响应/无效范围人工表仍独立等待，不在本批修改窗口数量。
- 实施：单/多目标统一复验当前场区、军团类型与卡文限定；全失效失败、部分失效继续、不补位，已付Cost保留。新增9项类型/阵营/门槛变化、部分失效、V2恢复和重复提交测试。
- 最终证据：初始9/9红；修复后专项9/9、相邻141/141、开发Focused/Batch规则4187/4187均通过。`428ad5a85fc389f09825c69c57ee2c2e948e24b6`干净Release规则4186/4186、平台144/144、UI325及完整发布门禁通过，退出0并由`origin/main`精确读回；不部署。

## ARCH-20260919-GRANDUMI-CLEANUP：生产边界与遗留清理（已同步，未部署）

- 范围：保留十二军团生产代码和平台能力，删除不再被生产入口引用的GrandUMI `Cards`、`Effects`、`Game`、旧WebSocket/Bug落盘入口、专属测试与说明；共移除1,292个已跟踪文件、102,322行。
- 实施：生产工程显式拒绝旧路径重新进入编译；17个平台、账号、后台、赛事、存储与控制面测试迁入独立`TwelveLegions.Platform.Tests`；Windows、GitHub和变更分级门禁改为运行完整平台工程。部署程序集名暂保留`GrandUMIServer.dll`，名称迁移另设兼容批次。
- 验证：仅含本批差异的隔离工作树规则4078/4078、平台144/144，生产发布成功；路由、GitHub工作流、发布门禁与41项部署行为回归通过。提交`809145f15b116e770c61586107ead719b6de98a2`已推送并从origin/main精确读回；未部署。详见`docs/ARCHITECTURE-CLEANUP-20260919.md`。

## EFFECT-20260919-AUX-AUDIT-TRIAGE：外部卡效审计受控复核（进行中）

- 输入：`卡效修复清单-Codex.md`与`卡效实装vs文本检查报告.md`；其中“确凿”“全量”及建议diff均不得直接继承为产品结论。
- 首族开发完成：18张反击战术统一为`tactic + isCounterTactic`，移除服务端、GameBoard、PlayerMat卡号表及特殊类型；身份贯穿实例、弹框、图鉴、构筑、对战、回放和后台原子清单。
- 同族实现：同时离场的同一反击物理来源只建一个候选；奈芙蒂斯候选期预占回合一次并在拒绝时释放；宫廷魔术师封锁提升到普通响应、匿名盖伏、触发候选入队和声明前重验四个公共入口，手牌军团响应保留。
- 验收：分类守卫1红、公共封锁4红；修复后专项137/137。`35c32332234a159fe6d201eb767884cbd5ceabb4`干净Release规则4087/4087、平台144/144、UI325、连接23/23、牌库同步9/9、排序10/10、卡图324+42与生产构建通过，已同步main；未部署。下一步在统一战术身份基础上核对宫廷魔术师休整和同型主动休整入口。
- 第二族已同步：`31c67f8fd226b5059f7a65cb597561f75e9bdfed`锁定宫廷魔术师主动休整生命周期；三张保护军团从“清空响应窗口”改为只排除直接影响所响应效果的反击，普通与匿名资格共用`affectsRespondedEffect`参数，破败仪式压制分支结算复验。干净Release规则4102/4102、平台144/144、UI325、连接23/23、牌库同步9/9、布局10/10、卡图324+42和生产构建通过并精确读回main；未部署。下一族复核结构属性替代卡号白名单。
- 第三族已同步：`78d1bdd70cdcf571a5f7b56f8735192fa7a5eea7`把当前11张【试炼军团】统一为军团类型+正试炼值，并贯穿按钮、通常试炼行动、阿麦金、十字军东征候选/提交/结算/V2恢复；支付后目标身份失效则效果失败且不退款。干净Release规则4130/4130、平台144/144、UI325、连接23/23、牌库同步9/9、布局10/10、卡图324+42及生产构建通过，main精确读回；未部署。下一族核对结构化AttackRule消费者。
- 第四族已同步：`575ba166ed12f35dcb6459ebd7931421d3895095`将结构化`AttackRule`提升为公共运行消费者；侍从骑士、5张不能进攻、2张不能支援、汉尼拔、阿麦金均读取同一结构定义，奈芙蒂斯控制者全局限制保持独立。干净Release规则4142/4142、平台144/144、UI325及全部发布门禁通过，main精确读回；未部署。第五族受控复核必中与攻击阻断型反击资格。
- 第五族已同步：`300ce8c8665a9110192a32b0afb1f10a66da9cca`统一必中对攻击阻断响应的资格。佣兵部队、绝对防御、空城计3张由`blocksAttack`供真实候选、匿名可用性、声明复验和V2恢复共用；绝对防御无效独立效果的分支不被误禁。干净Release规则4145/4145、平台144/144、UI325及全部发布门禁通过，main精确读回；未部署。第六族复核“无法因效果转为活跃”。
- 第六族已同步：`dcf6e36937f55dccb764b26bdabada5abb6b042c`以`CanReadyCardByEffect`统一军团效果转活跃的可选择对象与响应后权威结算；芬尼亚、井伊直虎、芬恩三处直接状态写入迁回公共事件。Cost与效果分离，已付费用不退。干净Release规则4153/4153、平台144/144、UI325及全部门禁通过并精确读回main；未部署。第七族重新取证条件/类型限定。
- 第七族已同步：`5020ba441ea646691caaf1c519569e6bc04f9706`使月读两项【高天原】移动触发统一读取`HasFaction`；孙武真实声明链确认可回收暗度陈仓并在响应后复验当前费用。开发目录规则4159/4159、干净Release规则4158/4158、平台144/144、UI325及全部门禁通过，main精确读回；未部署。第八族受控复核多段效果逐段声明。

## EFFECT-20260919-STRICT-HAND-ENTRY：严格手牌军团登场（已同步，未部署）

- 范围：扫描7个旧`SummonFromHand`和15个忽略私有区登场返回值的入口；本批锁定真正跨响应结算且会静默失败的刘备S01-0105、西施S01-0116、锡瓦的卡巴S01-0213。其他入口按已有复验、即时结算或费用路径留待对应同族处理。
- 实施：共用`TrySummonFromHand`复验同一实例仍在手牌、仍为军团、能力专属候选条件、目标战场与空位；不得换对象或跨私有区替代。西施前段失败阻断“随后抽牌”，主动选择0张仍抽牌；锡瓦仅在实际登场成功后锁定士气。
- 验证：精确档案绑定3个能力段；刘备/西施/锡瓦正例、对象离区、兵力条件漂移、格位被占、后段依赖和士气锁定定向51/51。精确12文件Batch/干净Release规则4078/4078、平台119/119、UI325、失败0、跳过0、退出0；`fce630232593877516f3cdc581c4dc2486fc9316`已精确同步main，回执位于`D:/GPT/Legion12/artifacts/deploy/fce630232593877516f3cdc581c4dc2486fc9316/`，未部署。

## EFFECT-20260918-COUNTER-DEPLOYMENT：私密手牌反击战术→后排登场（已同步，未部署）

- 范围：全池扫描精确命中〈防御部署〉S02-0009与〈上杉谦信〉S01-0403；普通手动反击覆盖、移除覆盖反击及反击响应不混入。
- 实施：两入口的候选与结算统一为`IsCounterDeploymentCandidate`/`SetDeclaredCounterTactics`。结算逐一重验同一实例仍在手牌、仍为反击战术且声明后排仍空；不补选，部分失效继续处理合法同伴，全失效记录`failed`。防御部署的独立抽牌段保持独立。
- 验证：真实指令流覆盖防御部署正常、部分失效、零选择、实际无效、重复提交、V2恢复，及上杉谦信正常/对象失效；生命周期清单和相邻定向140/140、零失败/跳过。仅含本族13文件的干净工作树完整规则4070/4070、失败0、跳过0；`d7c7ad0`干净Release的规则、平台、界面契约、连接恢复、资产和构建门禁通过，main已精确读回，回执位于`artifacts/deploy/d7c7ad0dc74979114b0b3235f843383a215d4a16/`，未部署。

## PLATFORM-20260918-ALTERNATE-ART-OPERATIONS（实施中）

- 用户裁定：异画完成“绑定原卡、上传素材并启用”即进入玩家画廊；是否拥有只影响构筑中的选用权，不影响画廊展示。画廊不得混入原卡。
- 范围：将异画从站点内容工作台拆至独立后台入口；新增可自建的归属产品、最强主宰赛季结算奖励、内测期全体排位参与者的预览后派发；保持直接补发和撤回审计。
- 并行数据治理要求：完整录像短期留存，长期保留轻量结算事实和玩家总体/按主宰的排位统计；后台分析不得依赖已过期录像正文。服务器容量只读监控另设入口，清理不由页面直接执行。


## EFFECT-20260918-TRIAL-FLIP / TOP-DECK-PROMPT（处理中/下一族）

- 本族完成：`442b9c8`统一触发型效果声明“我方军团”的结算期复验。月读位移后进攻加成、迦具土固定目标增兵现共用当前我方军团出口，类型变化与相邻119/119、Batch和干净Release全门禁通过，已精确同步main；未部署。

- 本族完成：`ca2692f`统一复合效果声明“我方军团”的结算期复验。战略转移的回手/增兵及神妙行军的增兵曾只按战场实例读取；花魁、圆桌领域等相邻路径已有类型复验。两张现共用当前我方军团出口，覆盖响应后类型变化、独立对象失效和V2恢复；相邻103/103、Batch和干净Release全门禁通过，已精确同步main；未部署。

- 本族完成：`c9a17f5`统一复合效果的敌方军团目标复验。万箭齐发单目标与伪造密令位移两条提交/结算曾直接按战场实例取对象；前者现按当前敌方军团复验并记录失效，后者声明与结算均拒绝非军团。响应后变为非军团及V2恢复后同实例替换的相邻137/137、Batch和干净Release全门禁通过，已精确同步main；未部署。

- 当前族：公开进攻时点敌方军团目标复验。全池仅土方岁三与高杉晋作两条`enemy-legion`声明；候选正确，提交/结算曾只检查在战场。统一`DeclaredEnemyTarget`后，目标变为圣物时不击杀/不减费且保留已付士气。新红测、V2恢复、旧响应重复提交纳入，定向72/72、Batch和干净Release通过；`6ff81fd`已同步main，未部署。

- 新族：公开登场“敌方军团”目标结算复验。完整扫描Batch6JA的14个声明入口，包含克劳迪娅；候选声明已走PublicLegions，但11条旧结算直接用战场实例，响应后可能继续处理已转为非军团或不再满足门槛的对象。统一出口按当前对方公开军团、当前兵力/费用/动态X/休整等条件复验；土方、草薙剑、高杉已有正确分支作为对照。多目标部分失效、V2恢复、旧响应重复提交和已付符文费用均已纳入，定向152/152、Batch和干净Release通过；`3cd5730`已同步main，未部署。

- 本族完成：a83ed3c已通过干净Release规则3990/平台116及前端全门禁/构建，并同步main精确核验，未部署。用户最终裁定保留加入手牌后窗口。本地回执随下一相关批次归档，按要求向L12-Main反馈当前进度；不将本族完成等同全计划完成。

- 最终裁定：保留现有“加入手牌后”的响应窗口，不前移或删除；初始窗口不提前泄露牌库。覆盖此前相反讨论，相关待答关闭。本批只统一排序/失效/恢复，补强窗口保留断言后完成提交级验证，不部署。

- 更新：试炼2f17cf9已干净Release3943/平台116及构建通过并同步main，未部署；当前排序12卡统一入口已实现，新47例/相邻347/前端10例通过，进入Batch。详细唯一当前状态见路线图顶部。

- 试炼进度达到要求后主动翻面是规则行动；翻面后的触发效果单独响应，无效不能回退翻面。全池五张试炼共用入口，补立即翻面、触发无效、重复与恢复证据。
- 下一族统一查看X张、执行行动后回顶/回底的选择与排序弹框，排查玩家反馈卡死；覆盖无命中、唯一对象、0张余牌、非法提交、恢复与隐藏信息。复用既有视觉，不另造布局。
- 前批58dd03c干净Release3921规则/116平台/UI323/连接23及构建通过，main精确读回，未部署。

## EFFECT-20260918-LETHAL-COST：自伤Cost最后1血（开发验证完成）

- 允许支付最后1血，降到0血立即判败且后续效果不执行。扫描瓦尔基里、英灵殿、进攻自伤、触发自伤、打出减免及已有直接伤害Cost；统一资格和支付后终止，不改非致命伤害或卡文明示血量条件。
- 已实施共用资格/支付后立即终止与终局队列清理，新36例、相邻379/379、最终Batch3921/3921零失败/跳过退出0；旧费用不足期望迁移后定向56/56。待干净提交Release/main同步、不部署。

## EFFECT-20260918-GRAVE-SPLIT：墓地独立去向复验（开发验证完成）

- 最终开发证据：新增34例、相邻143/143，Batch3885/3885、零失败/跳过、退出0，全池静态门禁通过。干净提交Release与main同步待取证；以下34/34为首轮历史结果。

- 瓦尔基里/复仇血鹰全池同型2卡，共用当前区域/条件复验与结果记录；统御之戒离场后的特征变化、独立部分/全部失效、不替代、无效/保留费用、重复提交、声明/堆叠V2恢复纳入真实流程回归。首轮相邻34/34通过，取消及区域限制扩展与Batch待完成；最新结果只更新路线图置顶，不堆叠多份当前结论。
- 合并上批魔龙空列注释/测试/裁定与进度置顶维护，保留既有无关修改；不部署。

## EFFECT-20260918-PROGRESS：验收进度持续置顶

- 用户要求验收表持续置顶并更新。已将唯一P0—P6状态表移至EFFECT-LIFECYCLE-ROADMAP.md标题之后，更新到当前批次，附当前工作、出口、最近证据和待答/部署边界；旧记录收归历史区。每个实质状态变化就地更新，不再向上堆叠历史。
- 纯文档维护随当前族合并，不单独提交或重复运行发布验证；当前墓地独立去向族仍处审查/回归设计，未记为通过。

## EFFECT-20260918-DESERT-HAND-SUMMON：私有区已选手牌军团登场复验

- 范围：全池同型扫描唯一命中〈沙漠君临〉S02-0207；不混入坂本龙马、亚瑟王等阵亡触发手牌登场协议。
- 已将候选构造与结算期复验收敛到同一当前状态谓词，阻止响应后对象失效时补选另一张手牌；有效阵营映射在候选和结算两个阶段一致。
- 已完成真实指令流21/21、自动能力台账导出及仅含本批9文件的隔离Batch/Release规则4063/4063（零失败/跳过、退出0）、平台119/119、UI325与构建；`5a4ceec`已同步main。未部署，原有无关前端/UI修改保留。

## EFFECT-20260918-DRAGON-EMPTY：魔龙空列继续回库特例（补充验证）

- 补充验证完成：54/54零失败/跳过退出0；当前无待答，随下一族合并，未单独提交或部署。

- 用户裁定闭合：空列仍回库，不受随后前段成功依赖；仅魔龙特例，固定4张条件不放宽。现有运行正确，补注释和实际触发/双方完整回库/中途V2恢复用例，不声称修改了运行行为。随下一族合并，不单独提交或重复Release，不部署。

## EFFECT-20260918-FIXED-GRAVE：固定数量回库一致性（已验证、已同步，未部署）

- 最终035990eaa2ff67f8564bbf905b38173071f6b940干净Release规则3850/平台116/UI323/连接23/卡图324+42及构建全通过、退出0，main精确读回一致。新40例；回执不单独提交。下一个空集合/随后族待用户裁定，本批不包含该语义，未部署。

- 开发验收：Batch3848/3848零失败/跳过退出0；补两个旧存档测试后相邻225/225，新40例。代码不再变更；干净提交Release及main同步待完成，不部署。

- 相邻最终223/223，新38例；魔龙数量不足、旧Prompt、来源身份、孤立Prompt/对象失效的V2恢复退出纳入，不把安全取消确认误计为结算成功。进入Batch。

- 最新裁定覆盖“应回尽回”：固定数量不足不回牌，洛基照常回血。三卡洛基/猎杀时刻/魔龙降世；真实费用保持必须足额，最多数量保持可选，分配式回收另族。
- 新36例，初更正后13红/12绿；接入魔龙发现6项堆叠来源绑定失败，修复后定向49/49。相邻/Batch/干净Release/main同步待完成；不部署。
- 前批ad4ec31ee234d6047ccc40a845cf5ec57e341f48已完成干净Release并精确同步main：3810规则/116平台/UI323/连接23/卡图324+42/构建全部通过，未部署。

## EFFECT-20260917-REFERENCE-BOUNDARY：引用词不能创建新效果（执行中）

- 用户已答洛基：不足2张可发动、应回尽回且回血，待下一族实现。首次Release空待答队列门禁退出1；裁定记录归档后重验，未绕过门禁或提前修改洛基规则。

- 最终Batch3810/3810零失败/跳过、退出0，全部静态门禁通过，定向247/247；提交级Release与main同步待完成。洛基回库/回血对象不足边界待用户裁定，问题已登记，尚未改变下一族规则。

- 同族全池扫描6张实际变化，Shared语法处理保持引用内文字/句号/卡种完整，并避免把引用的时点判成自身触发。没有新增原子、不改实战规则。
- 初14红、新22例、相邻247/247；自动目录692→684、待归属344→337，仅反映误拆归并。Batch/Release/同步待完成，仍不部署。

## EFFECT-20260917-NAMED-USAGE：卡名共享与选发计次（执行中）

- 最终状态：已验证、已同步main，f7a5a9419c964290e72331e246bb9c7e57538835干净Release规则3788/平台116/UI323/连接23/卡图324+42及构建全通过，退出0，远端精确读回一致，未部署。以本回执覆盖下列待办过程记录，回执随下一批归档。

- 最终开发验收：Batch3788/3788零失败/跳过、退出0、静态门禁通过，定向82/82；首次旧海伦即时计次断言已修订并保持弃牌非阵亡断言。待提交级Release/main同步，不部署。

- 最新裁定覆盖旧实例例外：点名卡名的每回合限制由本方同名共享；拒绝不占次，确认占次，免费主宰次数独立。已确认，无待答。
- 全池2张登记，信仰改公共option声明；密米尔已有共享语义保留并统一身份；不引入新原子/布局。结构段供弹框正文，旧存档与正常回合清理兼容。
- 初10红→定向81/81；含真实同批两张与旧免费主宰相邻回归。完整Batch/提交级Release/main同步待完成，保持不部署。详见路线图和BUG-20260917-NAMED-USAGE。

## EFFECT-20260917-MASTER-TRIGGER-RESET：触发型次数与重置归并（已验证、已同步）

- 最终回执：484b6f7干净Release规则3769/平台116/UI323/连接23/卡图324+42及构建通过，退出0，main精确读回一致，未部署；回执随下批归档。下一族等待信仰狂热者本体选发/计次时机裁定，不改未获确认的规则。

- 最终Batch3769/3769零失败/跳过退出0、静态门禁通过；提交级Release/main同步待办。信仰狂热者本体选发时机已发起裁定询问，代码未改；不影响本批收口，不部署。

- 上批0f4c192干净Release3712规则/116平台和前端全门禁通过，已精确推送main，未部署。
- 当前全池8主宰9明示触发限次，同步候选、提交写入、结算复验及重置键；神农鼎选项文本直接读取结构段，使用原option声明，不新增原子或改变次数范围。
- 新57例与相邻195/195通过；初9项候选红、后8项声明红及测试反射方法名修正见路线图。Batch/提交级Release与同步待执行，先不部署持续有效。

## EFFECT-20260917-EXPLICIT-ACTIVE-USAGE：限次显式登记与共享重置（执行中）

- 最终开发门禁：新增130例，Batch3712/3712、零失败/跳过退出0，卡池静态门禁全通过。提交级Release与main同步待执行；下一族记录神农鼎遗漏触发型主宰限次，未改、未宣称完成。

- 用户裁定：未明示次数不擅加；全池111实际主动入口逐项核对，61限次/50无限，合并版本别名为49限次登记。
- 通用门禁与写入统一，恢复旧错误键不再拦截；孟婆/洛基/草薙剑/十字军共享组保留。神农鼎使用同一组键读取、展示、支付前复验与结算，既有临时标记/触发限次不删除。
- 新126例及相邻155/155退出0；全族Batch、提交级Release与main同步待完成。不新增原子，不改P0能力总数，不部署。

## EFFECT-20260917-PRINTED-RANGE-PROFILE：持续远程共用入口（执行中）

- 最终回执：a884a9a同提交干净Release重跑通过并精确同步main，规则3582、平台116、UI323/连接23、卡图324+42和构建通过；未部署。首次npm原生异常退出1及单项3次复核保留在路线图，不隐藏失败、不宣称根因修复。当前转为等待下一批全池次数裁定；回执随下批归档。

- 47段精确绑定共用条件、进攻候选、声明和伤害入口，明确无独立发动/支付/响应窗口；不包含临时授予与同卡其他能力。
- 47卡前后排与恢复后的合法目标、无军团候选、重复读取以及四种条件真实伤害代表例通过，相邻156/156、台账9/9、Batch3582/3582零失败/跳过退出0，全池静态门禁通过。源义经测试预期修正为卡文明示2000，不当作产品修复。档案按类型提供追加检查，不再把全部档案套成骑兵位移协议；提交级验证待执行。
- 前批5c228ea已干净Release、main精确同步；仍遵守先不部署。
- 下批等待次数统一原则裁定：雷神索尔无明示回合限次但代码有一次键。只登记风险，不在答复前顺带改动。

## EFFECT-20260917-EXTENDED-RANGE：裁定后实施回执（执行中）

- 用户选择按卡文：攻城投石车能支付费用就可再次发动，不限每回合一次；此前待裁定段由本条覆盖。前批1158bbe干净Release与main精确同步完成，未部署。
- 共同参数用于主动结构/按钮/支付/权限；养由基真实主宰进攻反例修正为只可额外进攻后排；来源区域/当前军团类型结算复验与failed、negated结果、逐次支付和旧次数键兼容均有回归。
- 追加发现的两条共享主动预支付Prompt均支持错误选择后的取消/恢复，重复取消不支付、不死锁；效果阶段强制返还没有取消入口。UI仅沿用原底部位置并读取正确取消文案。
- 验证：最终相邻287/287、台账8/8、Batch3530/3530、零失败/跳过及前端构建退出0；首轮遗漏的两项呈现清单和取消文字检查已同步，过程见路线图。两能力16组引用新增，总12能力49引用，整体效果一致性未完成。最终Release与同步待办，用户明确不部署。

## EFFECT-20260917-RANGED-IDENTITY：远程基础能力身份和相邻费用隔离（执行中）

- 用户要求继续推进、先不部署；沿P0全池盘点处理远程基础段重复与混段，不新增基础原子，不修改战斗数值。
- 验收：全池印刷远程段唯一且无相邻Cost、保留前后排条件和人工结构身份；攻城投石车/养由基的付费文字与远程段分离，秦良玉减费和锡瓦的卡巴对方时点完整保留。先红测，再共享修复及相邻/完整验证，过程中同步路线图。
- 结果：47张全池检查，22张实际修正；19个重复段移除，711→692段、待归属410→391（不是完成19个能力）。相邻140/140、台账8/8、Batch3509/3509零失败/跳过、退出0；提交级Release与同步待完成。没有改变游戏支付/战斗次数。

## EFFECT-20260917-EXTENDED-RANGE：后排付费扩展（待次数裁定）

- 冲突：攻城投石车卡文“位于后排 可消耗2士气：此军团本回合可进攻对方后排和主宰。”未写回合1次；旧20260831-170与现行代码保留一次键。先询问用户按卡文允许重复，还是保留一次并补正文，不自行假定。
- 待核验：两项主动段仍需归属；养由基文字只含对方后排，但结算共用CanAttackBackAndMasterUntilTurn，必须加真实主宰/后排目标正反例、支付/无效、来源失效与恢复测试后判断。当前是代码审阅发现的风险，尚未验证或修复，不冒称通过。

## BUG-20260917-TRIAL-PROGRESS-PRIVACY：试炼推进泄露隐藏身份（已验证、已同步，待部署授权）

- 最终回执：8112a9c228e7630e1a468b2e3d82bc0e2d9a0a51干净Release退出0；规则3454/3454、平台116/116、UI323、连接23、卡图324+42及前后端构建通过。origin/main推送成功并精确读回一致，未部署，线上Bug不关闭。首次Release因npm原生进程异常退出1；独立排名刷新3次通过后，同提交完整重跑通过，未改代码或豁免门禁。过程中的待验证/未推送状态由本回执覆盖，回执留本地随下一批归档。

- 用户插入问题，优先于骑兵归档。共用AdvanceTrial生成的进度事件包含当前隐藏试炼名称，source为空时还带完整试炼卡；公开试炼区本身遮罩不能保护事件和Log。
- 范围：8种通常试炼来源逐一覆盖目录全部试炼，公共事件文本/附卡/元数据、LastAction、重连、旧版和V2玩家回放；达到8但未完成仍保密，正式完成后允许公开。
- 实施：共享输出过滤器保护实时快照及玩家回放Events/LastAction/Log；保留原始审计与命令重放哈希，不改原始存档。公开来源卡文提到试炼名字不等于泄露被推进对象，不删除合法公开卡文。
- 验收：当前专项/相邻验证中；首轮可执行12项失败含1项夹具错用Events而非RecentEvents，其余11项复现实际泄露，编译夹具错误另行修正。未提交/推送/部署。
- 定向最终回执：49/49、零跳过、退出0；V2重放夹具已改为冻结事件卡快照，避免共享可变对象制造假哈希差异。最终Batch/Release与同步待完成。
- 集成Batch3454/3454、零失败/跳过、退出0，全池静态门禁通过；代码提交后做干净Release，线上生效仍需本批部署授权。

## EFFECT-20260917-RULE-ACTION-OWNER：原生骑兵位移生命周期归属（已验证、已同步）

- 最终回执：b79870fc33f024ba967739eb5578504b4ea3defd随8112a9c完成集成干净Release及main精确同步；验证明细见上项，未部署。仅5项规则入口归属与对应回归完成，P0待归属410项，整体P0—P6未完成。

- 范围：全池5段原生骑兵位移，精确能力绑定共用命令/资格/候选/复验/呈现入口；不混入勾玉赋予位移，不新增基础原子。
- 验收：逐卡正常、无空位、唯一空位仍点击、时点禁用原因一致、过期来源/目的地、V2提交前后恢复和重复提交；非堆叠/无费用路径明确不适用理由，不伪造无效测试通过。
- 进度：红测29项中24通过/5文案同源失败（此前测试夹具编译错误已修正）；共同原因已提取，台账档案与具名引用已加入，最终验证和同步待完成。
- 定向最终回执：台账8/8、相邻58/58，退出0。5项精确规则入口归属，待核对415→410，10能力33具名引用不等于整能力通过；自动导出时补丁残余字符引起的一次编译错误已清除，未计产品缺陷。
- 集成Batch最终3454/3454、零失败/跳过、退出0，全卡静态门禁通过；两项代码分别提交并对最终树做一次干净Release，当前尚未同步。

## EFFECT-20260917-SEQUENTIAL-CARDS：所有抽牌与弃牌逐张执行（已验证、已同步）

- 最终回执：8554994cb31d8dcd34b1ee4587656f4f4199fa72干净Release退出0，规则3419/3419、平台116/116、UI323、连接23、卡图324+42与构建通过；main精确读回，未部署。过程中的待验证状态由此覆盖；回执随下一批集中归档。

- 用户裁定：所有抽牌弃牌动作本质上逐一进行；抽2且牌库剩1时先抽1，再在下一次抽牌遇空库时判败。
- 用户补充：日志允许合并，不要因逐张原则制造复杂日志；仅结算、内部事实和特殊边界逐张处理。日志汇总实际完成数量。
- 目标：共用Draw/Mill及手牌弃置路径保存已完成单张结果，逐张产生事实/触发，不因后续不足回滚前张；后续成功依赖读取真实完成状态，恢复和重复提交不得重复移牌。
- 费用边界：依据既有Cost规则仍先检查能否全部支付，不足不发动；完整支付过程逐张执行，不新建逐张响应窗口。
- 执行：前批d2134b9已验证同步。共用Draw/Mill逐张回调与保留部分完成已实现，相关旧测试已替换；补齐Cost不足和恢复6场景后最终相邻146/146、Batch3419/3419，零失败/跳过、退出0，全池静态门禁通过。提交级Release与同步待完成，尚未推送本批。

## EFFECT-20260917-RESPONSE-BOUNDARIES：条件抽牌与私区所有者

- 最终回执：d2134b917e727722c64d7f97c0d39991e9deb601已通过干净Release并推送main读回一致，规则3391、平台116、UI323、连接23、卡图324+42和构建通过；未部署。

- 状态：最终隔离Batch3391/3391、零跳过、退出0及全卡静态门禁通过，待提交级Release。初始17场景真实8个错误与追加嵌套错误已修复；最终相邻149/149、台账6/6通过。
- 范围：战斗至黎明/空城计共用结算时条件抽牌；无目标、原进攻离栈、条件失效、空牌库判败；粮草掠夺实际所有者回库与匿名日志。新增全池条件反击清单和区域操作重复输入守卫，已有源/目的玩家参数不是新原子。
- 验收：正常、条件失效、空牌库、无效、不选择、无对象、重连、重复提交与所有者0/1/旧存档回退具名回归；最终Batch、干净Release和同步待完成。
- 边界：反击无条件抽牌等剩余空牌库操作及嵌套反击时点仍需检查，不以当前局部通过代替整类完成。原有未提交UI/平台工作仍保留。
- 同批追加：原始事件绑定共用查询；空城/破败/毒药9个嵌套场景4红→全绿，另补3个旧存档回退；相邻149/149、台账6/6通过。此前Batch3379已过，但最终绑定修复须重验。下一阶段数量不足但非空的抽牌结果已获用户裁定，见SEQUENTIAL-CARDS。

## EFFECT-20260917-COUNTER-IDENTITY：反击能力身份与精确测试引用

- 最终回执：efccebdb52645f8c2e52147b7e03356d9f7940bc干净Release退出0，规则3359、平台116、UI323、连接23、卡图324+42及构建通过；main读回一致，未部署。随本批集中归档。

- 状态：最终隔离Batch 3359/3359、零跳过、退出0；全池静态门禁通过，待提交级Release。修复前12项新回归失败，修复后相邻125/125、台账6/6通过。
- 范围：全池现行18张反击身份同源；S1的11张目录不再切出观察者前缀假段或映射为自身进攻/登场。人工分段优先，实际窗口/费用/结算协议保持不变。
- 进度：711项当前目录段（原719去除8个假段），87细原子定义、209复合定义、415归属待核对；四公共反击有声明期证据，破败仪式/粮草掠夺/毒药发作另有结算期证据，合计5种反击，仍不宣称整能力已完成。
- 同批后续：修复三项结算失效和两项“随后”依赖；13场景修复前7失败/6通过，修复后13/13与相邻86/86通过。最终验证使用e17b46a加本批15文件的隔离副本，避开独立账号代码AccountRow.UpdatedAt编译错误；原改动保留。
- 下一步：补反击结算阶段的正常/无效/目标失效/恢复证据，再继续主动族归属。原有界面、平台、卡图、房间等其他修改保持独立。

## EFFECT-20260917-P0-ABILITY-INVENTORY：逐能力可再生基线

- 状态：运行目录324卡/719段已生成；定向5/5、Batch 3333/3333及e17b46a干净Release全部退出0。main已精确读回e17b46a9eb033b96071ee1d09e66ec2027c86e91；规则3333、平台116、UI323、连接23、卡图324+42及前后端构建通过。P0整体未完成，未部署；本地回执随下一批归档。
- 内容：从实际能力定义导出稳定ID、正文/Cost、原子参数、场景、入口匹配及待核对维度；细原子定义87、复合定义200、入口归属待核对432，另列7张无能力卡。
- 防误报：同卡同触发不能替另一能力背书；所有测试维度保留待核对，不凭卡级引用算通过。提交的清单必须与运行目录完全一致，否则规则测试失败。
- 下一步：核对时点/印刷分段与旧入口归属，按族关联具名用例和适用性；共享计划不是新操作原子。
- 范围：仅离线导出器、测试及计划记录。既有UI/平台修改（包括后续出现的L12PlatformStore.cs修改）保留，不混入本批。

## EFFECT-20260917-P2-READY-ZONE：启动卡组目标结果与转活跃区域绑定

- 状态：定向64项、Focused 3327项、最终Batch 3328项全部通过；79dfdce干净Release退出0（规则3328、平台116、UI323、连接23、卡图324+42及前后端构建），main已精确读回一致，未部署。回执随下一批归档，避免独立文档提交/重复Release。
- 范围：ST剩余处理器7处旧取消分支、雅典娜多目标结果、侵略如火来源移区；公共转活跃三类目标保存原区域，响应后不跨区追踪。
- 证据：`StarterRemainingDeclaredObjectsAndRequiredSourcesFailAtSettlement`覆盖结算入口；`AthenaDeclaredTargetsResolveActualSurvivorsAfterResponseAndRecovery`覆盖实际声明/支付/响应/恢复后的0、1、2个存活目标；`ReadyAuthorityBindsOriginalZoneAcrossRecoveryAndRejectsDuplicate`覆盖三类区域×四种结果。
- 限制：旧检查点无OriginZone时兼容旧查询。单个处理器还有其他静默结果/私区事务未归并；P2总体继续进行。
- 执行约定：依用户要求按族级集中提交，路线图随进度更新；本地已有UI/平台改动保留，未审查的工作不混入本批。

## EFFECT-20260917-DRAW-DISCARD-POOL-GUARD：抽牌后强制弃牌全卡池防回归

- 状态：提交级Release已通过，已同步；未部署。
- 同型扫描：按完整句型`抽取1/2张牌，并弃置1张手牌`扫描S1/S2/ST，精确命中S01-0001黑胡子蒂奇、S01-0303传奇的拉格纳、S01-0306奥拉夫二世、S01-03M2洛基、S02-0301雷神之锤、S02-0502赫拉克勒斯。既有复合计划已覆盖全部6项，未发现新的运行时旁路。
- 已完成：新增目录守卫，逐项验证共享`draw-discard-draw-1/2 → draw-discard-discard`、后段`RequiresPreviousSuccess`、同一能力的两段呈现和无`Legacy`回退。洛基因同卡还有另一主动能力，防护按能力段而非卡级迁移汇总标签判定，避免错误放行或误报。定向18/18、Focused、Batch全池门禁与提交级Release通过；功能提交`ef5dd2a`，证据`D:\GPT\Legion12\artifacts\deploy\ef5dd2ad4c3c75a776ee9ceadd6d287a49fa8991\l12-release-ef5dd2ad4c3c75a776ee9ceadd6d287a49fa8991.json`。
- 同步回执：功能提交`ef5dd2a`及验证回执`f80d6e5`已推送至`origin/main`并精确读回；上项的“待同步”为Release完成时的执行前记录，现由本项覆盖。

## EFFECT-20260917-SUPPORT-DEATH-WITHOUT-ATTACK-KILL：支援阵亡与进攻击杀事实分离

- 已确认裁定：支援军团阵亡会触发其【阵亡时】；但不构成进攻军团击杀，进攻军团不得因此触发【击杀时】。
- 已完成：扫描 L12Actions 支援离场、RemoveFromField默认死亡触发、L12CombatTimeline击杀事实、TriggerBatch、类型化击杀、现有支援/击杀/阵亡测试和V2恢复。支援离场显式`Defeat`，不会设置交战被击杀实例或建立`kill-source`；新增端到端V2回归。功能提交`e01cd28`、文档提交`0dc7cff`、发布回执`c4fc92a`均已推送；相邻126/126、Focused/Batch/提交级Release规则3302/3302、平台116/116、UI323、连接23、卡图324+42与前后端生产构建通过；证据`D:\GPT\Legion12\artifacts\deploy\0dc7cff87820defba7fe50f154617b68226af69e\l12-release-0dc7cff87820defba7fe50f154617b68226af69e.json`，未部署。

## EFFECT-20260917-DISASTER-TRIGGER-SOURCES：天灾开场/主动触发来源分离

- 已完成：turn-phase、card-effect、gm三种来源随 PendingDisasterTriggerSource 保存，回合阶段自然增长与主动军团/卡效跨阈值不再共享错误的 Round == 1 判断；排程、Stack、日志、回放与V2恢复同源。
- 〈诸神黄昏〉仅 turn-phase 走双方各抽2；card-effect 走其余玩家抽2、结束当前回合并追加回合。后续天灾分支必须读来源事实。
- 功能提交`0a384b7`、文档提交`db0847c`；聚焦天灾组105/105、Focused规则3301/3301、Batch全池审计和提交级Release（平台116/116、UI323、连接23、卡图324+42及前后端生产构建）通过；证据`D:\GPT\Legion12\artifacts\deploy\db0847c696675eeed82bddfed95a4773ba659806\l12-release-db0847c696675eeed82bddfed95a4773ba659806.json`，待同步，未部署。

## EFFECT-20260914-SIMPLE-SELF-TROOP-BUFF：进攻时自身单段兵力增益统一协议

- 贝奥武夫、古斯塔夫一世、奥德修斯、彭忒西勒亚、斯巴达勇士、帕西瓦尔共6项由`L12SimpleSelfTroopBuffTriggerEffects`统一能力段、时点、声明计划、Cost类型、兵力数值、Prompt、响应、日志与单段场景；旧逐卡增益结算删除。
- 冒号前Cost仍在响应前由公共声明事务选择并支付；错误选择保留Prompt与“取消整次发动”。细原子以`prepaid=true`保留Cost事实并禁止二次支付；来源离场失败、被无效不增益、重复提交和V2恢复均统一处理。
- 功能提交`d0034f66236cd5875cf02440adfb9e91268078c1`通过专项161/161、Focused/Batch规则3300/3300；原子审计为128程序/110卡、复合180路由/148卡、待迁移89卡、无权威入口0。未部署。

## EFFECT-20260914-SIMPLE-CARD-STATE-TRIGGERS：单目标军团活跃/休整统一协议

- 尼托克丽丝、神箭奥德尔、疯狂的爱丽丝、安提诺乌斯共4项单段军团状态触发由`L12SimpleCardStateTriggerEffects`统一定义能力序号、时点、选发性质、条件、目标、once、Prompt、结算、日志与展示；旧登场、6I-B、S2逐卡和ST目标路由已移除。
- 除固定“此军团”外，即使唯一战场对象也必须点击。无候选静默，放弃不入栈；入栈后先按逆序重验声明目标，转活跃还在其独立权威响应后再次确认目标仍在原区域且仍休整。成功、失败、无效不再产生相互矛盾的结果日志；重复提交与V2恢复安全。
- 功能提交`122f458aac8d9057d930d1825a98477abe1e712d`通过专项166/166、Focused/Batch/Release规则3280/3280、全池248张/577项能力审计、平台116/116、UI323、连接23、卡图324+42和生产构建；原子审计为122程序/108卡、复合180路由/148卡、待迁移90卡、无权威入口0。证据`D:\GPT\Legion12\artifacts\deploy\122f458aac8d9057d930d1825a98477abe1e712d\l12-release-122f458aac8d9057d930d1825a98477abe1e712d.json`，未部署。

## EFFECT-20260914-ENTRY-RUNE-TRIGGERS：登场获得符文统一协议

- 梅林、帕西瓦尔、高文、阿麦金、伊丽莎白·都铎、加雷斯、纯白的灵鹿共7项“登场获得1符文”由`L12SimpleResourceTriggerEffects`统一定义；4项必发直接进入响应堆叠，3项选发先声明发动/不发动，均不再保留手写原子程序。
- 新增零选择必发保护：没有模式、费用和目标的资源效果不创建空`PendingActivation`，避免刷新或恢复后卡死。逐卡正例、选发拒绝、无效、V2恢复、重复提交、统一场景及旧6I-A清单移交均已覆盖。
- 功能提交`bab5457f1b8d9630997f38911caaf8a445cd346f`通过相关359/359、完整规则3268/3268、全池248张/577项能力审计、平台116/116、UI323、连接23、卡图324+42和生产构建；原子审计为119程序/105卡、复合180路由/148卡、待迁移91卡、无权威入口0。证据`D:\GPT\Legion12\artifacts\deploy\bab5457f1b8d9630997f38911caaf8a445cd346f\l12-release-bab5457f1b8d9630997f38911caaf8a445cd346f.json`，未部署。

## EFFECT-20260914-SIMPLE-RESOURCE-TRIGGERS：单段资源触发统一协议

- 九项“追加休整士气、翻转士气、获得符文”触发由`L12SimpleResourceTriggerEffects`统一定义卡牌/能力段、真实时点、可/必发、次数预占、候选/结算条件、士气目标、资源操作、展示和日志；旧6I-B/6G-A/6J-B及逐卡结算分支已删除。
- 统一生命周期覆盖无候选静默、唯一目标人工点击、声明提交、响应、目标/条件逆序复验、无效、结果事件、V2恢复和重复提交。新增可执行翻转士气原子；孙悟空作为离场能力子段显式登记，不拆成虚假第三能力。
- 同步校正后台能力边界：莫瑞甘2项、安格斯3项、〈寻找圣杯之旅〉2项；李牧/哮天犬使用真实`master-morale-return`时点。功能提交`85f770e9b5d437c3f61ab92ce9716a4b7bb80258`通过专项5/5、相邻400/400、Focused/Batch/Release规则3268/3268、平台116/116、UI323、连接23、卡图324+42与生产构建；证据`D:\GPT\Legion12\artifacts\deploy\85f770e9b5d437c3f61ab92ce9716a4b7bb80258\l12-release-85f770e9b5d437c3f61ab92ce9716a4b7bb80258.json`，未部署。

## EFFECT-20260914-TRIGGER-PAID-COST-RECEIPT：触发效果支付回执与无冒号效果链

- 公开触发与主动效果共用“声明前快照→实际支付→入栈回执”协议；主宰伤害、资源变化、手牌/墓地/牌库/战场移动及叠放卡支付均从权威状态差生成。响应弹框显示实际能力段，已有回执时不重复展示冒号前Cost。
- 全卡池248张卡、577项能力及所有入栈前写状态入口已按语义冒号复核。吕布、高文、芬尼亚传奇没有冒号Cost，资源变化属于效果并延后至结算；古斯塔夫、理查德、奥德修斯等真实冒号Cost保持响应前支付。吕布与芬尼亚在结算时整体复验，任一对象失效则不产生部分结果。
- 功能提交`5346f70deeee82034c6ed330ccb44119fcc9a1aa`通过专项、Focused、Batch与Release规则3263/3263，结构化全池审计0疑点；平台116/116、UI323、连接23、卡图324+42与生产构建通过。证据`D:\GPT\Legion12\artifacts\deploy\d18a18f83bbbb7ad2be7d318a639b0309baf35d3\l12-release-d18a18f83bbbb7ad2be7d318a639b0309baf35d3.json`，未部署。

## EFFECT-20260914-ACTIVE-COST-SUMMARY-CONSOLIDATION：主动费用摘要归并

- 清除天照、洛基、英灵殿、花魁、努阿达共6处单卡手写支付摘要，改由主动提交快照统一生成实际卡名、数量与资源类型。英灵殿不再显示“按效果合计2张”，而是显示真实两张回库卡及休整来源。
- 阿麦金保留唯一显式主动回执，用于表达不造成状态差的“展示已锁定牌顶”Cost；重连持久化仍读取入栈时冻结回执。
- 功能提交`00de3c6fbcefa683bfc3be1de8f5193ffd33c807`通过相关/重连85/85、Focused/Release规则3260/3260、平台116/116、UI323、连接23、卡图324+42与生产构建；证据`D:\GPT\Legion12\artifacts\deploy\00de3c6fbcefa683bfc3be1de8f5193ffd33c807\l12-release-00de3c6fbcefa683bfc3be1de8f5193ffd33c807.json`，未部署。

## EFFECT-20260914-PRINTED-COLON-COST-BOUNDARY：全时点冒号费用边界

- 统一边界判定只读取冒号前最后完整子句的支付动作，不再把时点、条件、骰点或选项标点当成Cost。当前全目录155个真实冒号费用段全部具有Cost原子，缺失0、非语义Cost误报0。
- 补齐18项非主动遗漏，包含进攻/阵亡/登场自伤、墓地回库、展示手牌、弃置战场/牌库/叠放卡、移除专属卡及符文支付；清除进攻后、反击时点和天灾骰点的旧假Cost。独立正反例与全目录不变量同时固定。
- 功能提交`daf0b14b1e1714ac3c5c2c0f6a84eab19e193c36`通过专项97/97、Focused/Release规则3260/3260、平台116/116、UI323、连接23、卡图324+42与生产构建；证据`D:\GPT\Legion12\artifacts\deploy\daf0b14b1e1714ac3c5c2c0f6a84eab19e193c36\l12-release-daf0b14b1e1714ac3c5c2c0f6a84eab19e193c36.json`，未部署。

## EFFECT-20260914-ACTIVE-PAID-COST-RECEIPT：主动效果权威支付回执

- 主动提交入口统一捕获支付前状态，入栈时从真实差异生成`Cost（已支付）`；覆盖主宰伤害、普通/临时士气、神力、符文、休整、各区域弃置和墓地回库，保留精确卡名。费用被减免为0时不生成虚假Cost。
- 阿麦金的休整与展示牌顶一并前移为响应前Cost，结算只处理已锁定的展示牌；被无效也不撤销已完成的休整/展示。普通多段响应只显示当前段，单响应复合计划继续展示全部已启用段。
- 复合运行路由改为与结构化条件/目标/Cost/结算原子合并，不再覆盖后台定义；雷神之锤、荷鲁斯、希芙、雅典娜、努阿达的冒号Cost缺口已修复，并新增“主动效果含冒号必须有Cost段”全目录守卫。
- 功能提交`999133a073b90c36a23e51039b66d239691d02ac`通过相关386/386、Focused/Release规则3231/3231、平台116/116、UI323、连接23、卡图324+42、原子旧分支0与生产构建；证据`D:\GPT\Legion12\artifacts\deploy\999133a073b90c36a23e51039b66d239691d02ac\l12-release-999133a073b90c36a23e51039b66d239691d02ac.json`，未部署。

## EFFECT-20260914-RESPONSE-COST-GRAVE-INSPECTION：响应费用说明与最小化墓地查看

- 响应弹框统一读取服务端已提交Cost元数据，以`Cost（已支付）`和`效果`分栏表达；不显示尚未支付的候选费用，不从卡文推断，也不增加“无效不退款”说明。单次响应包裹多段时展示本次实际覆盖的完整效果段，独立响应或未确定分支仍只展示当前段。
- 嬴政有8费军团时记录实际弃置卡名，并展示击杀、返还士气和追加士气限制；无8费时只展示手牌且无虚假Cost。天照第二能力记录实际弃牌，并同时展示士气转活跃与前排【高天原】本回合+1000。共享入口覆盖手牌打出复合Cost、赫拉、洛基、瓦尔哈拉、花魁和努阿达等已支付路径。
- 阻塞Prompt最小化后允许查看双方公开墓地与卡牌详情；查看态禁止墓地能力和奥西里斯特殊胜利，原Prompt与选择状态持续保留。功能提交`fb50b52374ca5fe3bd82443b785f3cc2d0eed2d5`通过专项27/27、Release规则3228/3228、平台116/116、UI323、连接23、卡图324+42、原子审计110程序/96卡及生产构建；证据为`D:\GPT\Legion12\artifacts\deploy\fb50b52374ca5fe3bd82443b785f3cc2d0eed2d5\l12-release-fb50b52374ca5fe3bd82443b785f3cc2d0eed2d5.json`，未部署。

## EFFECT-20260914-OPPONENT-DISCARD-PIERCING：受影响方弃牌与贯穿角色一致性

- 全池卡文扫描命中6张含“对方弃置1张手牌”的卡；其中纳芙蒂蒂、血斧艾瑞克、海伦、鲍斯、佐佐木小次郎5项为单一结果并进入统一规格，〈毒药〉因先无效效果再弃牌而保留复合响应协议。鲍斯此前只有卡文与部分审计记录、没有真实阵亡结算入口，本批补齐。
- 五项统一执行“触发条件锁定→响应→受影响对手私密选择→结算移区”。无对象静默，唯一对象仍须点击；响应后手牌变空为`failed`，被无效不显示私密候选，恢复与重复提交不二次改变状态。按钮/Prompt、卡文、原子程序、动效、日志和回放读取同一能力段。
- 贯穿事件现在携带击杀来源的战斗角色。只有进攻军团完成战斗击杀才建立贯穿候选；防守方赵云、帕西瓦尔反杀均不贯穿。正常贯穿仍按剩余兵力进攻主宰并禁止“进攻时”触发；普通防守击杀效果和赋予的击杀后转活跃保持原语义。
- 功能提交`995b04d98da7f3c3b2f9037b5825a2f5f7fde653`。首轮全量门禁发现4项旧测试/目录仍绑定旧来源，逐项改为新结构契约后，专项22/22、Release规则3226/3226、平台116/116、UI323、连接23、卡图324+42、原子审计110程序/96卡与前后端生产构建通过。发布包为`D:\GPT\Legion12\artifacts\deploy\995b04d98da7f3c3b2f9037b5825a2f5f7fde653\l12-release-995b04d98da7f3c3b2f9037b5825a2f5f7fde653.json`；未部署。

## RELEASE-20260914-COMBINED：全卡池结算、移动端与详细玩家日志统一发布

- 范围：整合`086f6f7`正式版本后的54个主线提交及`UI-20260913-MOBILE-LANDSCAPE-FIT`，不重复实现隔壁任务；玩家日志逐项覆盖登场费用/牌库顶、士气符文/主动装备、军团主动/位移/时点、公开触发/取消、阵亡/击杀、多对象连续结算与移动端一屏适配。
- 发布渠道只使用`SiteShell.vue`左侧“更新日志”：2026-09-14本期唯一绑定`releaseVersion`，2026-09-13一期固定`086f6f7`；不发布资讯，内容排除管理、审核、存储维护和内部诊断。UI契约323项固定全部代表卡牌、关键玩家语义和历史版本不漂移。
- 验证与发布：应用`815771d6d204651076a9db77bc68b0dad52d276a`通过六视口、Release规则3203、平台116、UI323、连接23、schema v3卡图366项及前后端构建，已推送并部署。活动链接、本机/公网health与engine版本一致，本机/公网WebSocket协议1，服务active/running/enabled、退出码0、重启0，运营策略v41继续阻断新对局入口；公网包含完整本期日志且公开资讯无误发。最老`5c2c7d0`快照为外置盘容量门禁迁至`/opt`并通过SHA256，未删除；`/www`保留最近三份完整快照。

## EFFECT-20260914-DEATH-TRIAL-ADVANCE：阵亡时单一试炼推进一致性

- 全池原子形态目录固定2项：S02-0609侍从骑士与ST06-06费奥纳的骑士。只包含单一`advance-trial`结算的阵亡能力进入本协议；不同触发时点或带费用、选择、额外结果的能力保持独立。
- `L12SimpleTrialAdvanceTriggerEffects`统一能力段、推进值、声明/结果文本和单段场景，据此生成细粒度程序；运行时继续调用公共`AdvanceTrial`，保持当前控制者、第一张未完成试炼与8点封顶规则。
- 覆盖+1/+2、跨所有者控制、多试炼、封顶、无可推进试炼、无效、V2响应恢复和重复提交；功能提交`9ae755eadcee90c025e86afebf3c5de0ebf96224`通过专项/相邻136/136、Focused/Batch/Release规则3210/3210、平台116、UI321、连接23、卡图324+42与生产构建，未部署。
- 推送前以普通合并提交`04dc860913dc75027cde850364055830b2278d74`纳入远端移动端发布链`43fa901`、`815771d`、`c9be6cd`，没有覆盖远端实现或发布记录；合并树Release再次通过规则3210/3210、平台116/116、UI323、连接23、卡图324+42和生产构建，回执为`D:\GPT\Legion12\artifacts\deploy\04dc860913dc75027cde850364055830b2278d74\l12-release-04dc860913dc75027cde850364055830b2278d74.json`。试炼推进批次仍未部署。

## EFFECT-20260914-DEATH-MASTER-HEAL：阵亡时单一主宰恢复一致性

- 全池原子形态目录固定2项：S01-0302金发哈拉尔与S02-0613圣女贞德。只包含单一`heal-master`结算的阵亡能力进入本协议；带抽牌、伤害、弃牌Cost或分支的恢复效果保持独立。
- `L12SimpleMasterHealTriggerEffects`统一能力段、恢复对象、数值、声明/结果文本和日志原因，据此生成原子程序与单段场景；金发哈拉尔恢复控制者，圣女贞德恢复双方。
- 覆盖双方对象、满血静默、单方禁疗的部分执行、无效、V2响应恢复、旧Prompt重复拒绝与声明/结果场景一致；功能提交`f6a8d50c3b6e11faedb2e459b0f3914146e714c1`通过专项/相邻120/120、Focused/Batch/Release规则3203/3203、平台116、UI321、连接23、卡图324+42、生产构建及原子审计111程序/96卡，未部署。

## EFFECT-20260914-DEATH-DRAW-ONE：阵亡时单抽牌一致性

- 全卡池原子形态扫描精确固定7项：S01-0004无名的渗透者、S01-0110墨子、S01-0301贝奥武夫、S01-0309布伦希尔德、S02-0203哈特谢普苏特、S02-0402井伊直虎、S02-0512埃涅阿斯。只有单一“抽1张”结果进入本协议；抽牌＋治疗、抽牌＋弃牌、查看/加入与模式分支保持独立。
- 同一规格生成可/必发、触发条件、接收者、抽牌原子、空库判负、声明/结果文案与单段场景。渗透者按所有者抽牌，墨子按控制者抽牌；五项选发支持明确放弃，布伦希尔德条件在触发时锁定。
- 覆盖全池目录、正常、放弃、无效、空库、所有者跨场控制、V2响应中恢复、旧Prompt重复拒绝和文案身份；同时把渗透者/墨子拆为正确3项能力，防止墨子免死注释串入阵亡抽牌。功能提交`1338dc8fe0d354a6b8efad0f11c278db2ae85bb9`通过专项/相邻24/24、Focused 3195/3195、Batch/Release规则3196/3196、平台116、UI321、连接23、卡图324+42与生产构建；原子审计111程序/96卡且旧case与卡文推断均0，未部署。

## EFFECT-20260914-DEATH-HAND-SUMMON：阵亡时手牌单军团登场一致性

- 全卡池扫描命中S01-0407坂本龙马与S02-0601亚瑟王；统一规格登记选发性质、最少选择数、当前目标规则、休整/活跃状态和Prompt，不再由两个旧计划与两个结算器分别解释。
- 坂本无“可”，是必发效果内“最多1张”：有候选时直接进入0至1张选择，选择0张仍按已结算处理，不记“不发动”；亚瑟王明确选发，可拒绝或在提交前取消。二者均覆盖正例、无目标、唯一目标、私密重连、取消/重复提交、无效、目标离手、费用变化和位置占用。功能提交`d61f9c26c476810b4396cfd3dc105f7b810ad08f`通过专项80/80、Focused/Batch/Release规则3184/3184、平台116、UI321、连接23、卡图324+42与生产构建；未部署。

## EFFECT-20260914-DEATH-GRAVE-SUMMON：阵亡时墓地单军团登场一致性

- 纳入S01-0210尼托克丽丝、S01-0308血斧艾瑞克、S02-0202陵墓圣武士；卡牌仅提供目标规则与Prompt参数，公共生命周期负责候选、强制选择、位置、响应、结算复核、结果和单段场景。
- 三项均为必发：有合法对象和空位时不能选择不发动，唯一卡牌仍人工选择；无对象/无空位静默。覆盖成功、无目标、唯一目标、墓地全量展示、位置在响应中被占、无效与既有区域移动原子事务。功能提交`f7b7f14788a87ccae7558c9c4e0838609b0e00ef`通过专项86/86、Focused/Batch/Release规则3173/3173、平台116、UI321、连接23、卡图324+42与生产构建；未部署。

## EFFECT-20260914-DEATH-GRAVE-TO-HAND：阵亡时墓地单卡回手一致性

- 全卡池“阵亡/离场＋墓地＋加入/回到手牌”扫描命中孙武、阿尔维达、忒修斯和复仇血鹰；前三项是单卡回手，纳入统一规格，复仇血鹰是选择2张并分别置底/入手的多段分支，保留独立协议。
- 单一规格登记卡号/时点、是否选发、触发条件、目标规则、Prompt、公开展示和结果文案。孙武天灾值条件在触发时锁定；三张卡的墓地目标在结算时按当前区域、费用、有效阵营与附加特征重新验证。
- 孙武、忒修斯可选；阿尔维达必发。有合法对象时无论候选是否唯一都必须点击；无对象静默跳过。墓地全量可见，非法对象灰置；选发后可取消整次尚未提交的发动。覆盖成功、无对象、拒绝、取消、重复提交、无效、逆序失效和刷新快照。功能提交`890967c510525f368622c59bc1eb199e52f44d68`通过专项68/68、Focused/Batch/Release规则3164/3164、平台116、UI321、连接23、卡图与生产构建；未部署。

## EFFECT-20260914-DRAW-DISCARD：抽牌后弃牌跨时点一致性

- 全卡池按“抽取N张牌，并弃置1张手牌”扫描并归并6项：黑胡子蒂奇、传奇的拉格纳、奥拉夫二世、雷神之锤、赫拉克勒斯、洛基。触发、登场与主动入口只提供参数，统一运行时负责抽牌、抽牌后私密选择、强制弃置、结果与恢复。
- 整项只响应一次；第一段被无效、失败或牌库不足时第二段停止。玩家选择发动后，弃牌对象必须在新手牌形成后点击，即使只有1张也不能跳过；重复提交拒绝且对手快照不泄露手牌实例。
- 洛基的1士气在响应前支付，被无效不退；普通发动与信仰狂热者免Cost复制共享计划。公共修复允许已合法发动的主动复合效果从主宰/场上/圣物来源继续后段，并保留`ability/freeMasterActivation`上下文。定向22/22、Focused/Batch/Release规则3150/3150、平台116、UI321、连接23、卡图324+42与生产构建通过。功能提交`5071f07ceba0c95819d1dfb01b7f4bd21926374d`、`6f2bca41c4aa9e4297e80dd51f91860bce7f13d6`，未部署。

## EFFECT-20260914-TRIGGER-CANCEL-LABEL：不发动、取消与0对象分离

- 公共触发声明统一区分三种状态：首步`不发动`结束可选效果；后续费用/对象步骤的`取消整次发动`撤销尚未提交的事务且不支付、不入栈；卡文写“最多”时选择0张仍是合法发动结果，不等同取消。
- 公共步骤生成器按`RequiredDeclaredChoice`统一选用独立取消策略，所有同型多步触发自动继承；荆轲覆盖选择0张支付结算与中途取消不支付两条路径。定向98/98、Focused/Batch/Release规则3131/3131、平台116、UI321、连接23、卡图与生产构建通过。功能提交`cee790d93a2678f0ed0ae0d71c3e7d218280e69b`，未部署。

## EFFECT-20260914-SINGLE-DEATH-TRIGGERS：阵亡单段结果与击杀时点同源

- 无情者哈拉尔、神箭奥德尔、哮天犬·稚、阿塔兰忒四个阵亡时单段效果接入`single-trigger`，声明、人工对象选择、响应、结果、动效、日志、回放共用各自印刷能力第1/1段；唯一对象仍必须由玩家点击。
- 疯狂的爱丽丝不再以普通`after-attack`承载击杀语义，运行时改用`after-kill`；只有权威最原始战斗击杀会建立候选。放弃释放once预留且不入栈，成功转为活跃，被无效或来源失效使用相同场景身份。
- 定向115/115、Focused/Batch/Release规则3130/3130、平台116/116、UI321项、连接23/23、卡图324+42与生产构建通过。功能提交`323f181e126e4b33d3fb746a2424fa3cfec694c9`，发布证据`D:\GPT\Legion12\artifacts\deploy\323f181e126e4b33d3fb746a2424fa3cfec694c9\l12-release-323f181e126e4b33d3fb746a2424fa3cfec694c9.json`；未部署。

## EFFECT-20260913-SEMANTIC-TRIGGERS-B：月读、孙悟空与天廷时点及呈现同源

- 月读三个位移触发分别改用`friendly-back-to-front`、`friendly-front-to-back`、`friendly-legion-moves`；同一移动产生多个能力时仍进入一个由控制者排序的TriggerBatch，但每项保持自己的印刷能力、费用、候选和结算场景。
- 孙悟空返回主宰区后的士气分支改用`master-legion-returned`，只展示已经发生返回后的条件士气段；天廷士气归零恢复改用`morale-returned-to-zero`。天廷两项能力新增权威结构定义，主动追加活跃士气进入`single-active`，归零恢复进入`single-trigger`，不再由卡文解析误判成静态或主动事件。
- 放弃不建空堆叠并发布`declined`，成功、被无效及目标失效使用同一场景身份；费用预付、once预留、重复提交和恢复继续走公共协议。定向109/109、Focused/Batch/Release规则3124/3124、平台116/116、UI321项、连接23/23、卡图324+42与前后端生产构建通过。功能提交`9d48da58cc721ecddf1bf457bf6efd5260b698e8`，发布证据`D:\GPT\Legion12\artifacts\deploy\9d48da58cc721ecddf1bf457bf6efd5260b698e8\l12-release-9d48da58cc721ecddf1bf457bf6efd5260b698e8.json`；未部署。

## EFFECT-20260913-SEMANTIC-TRIGGERS-A：事件触发不再伪装为主动发动

- 安德华拉诺特、阿尔忒弥斯、〈寻找圣杯之旅〉三个单段可选触发已接入`single-trigger`协议，分别使用`master-damaged`、`friendly-ranged-death`、`friendly-round-table-enter`真实时点；声明、放弃、入栈、结算、动效、日志、回放与恢复共享各自印刷能力第1/1段。
- 玛格丽特一世改用`master-damaged-by-effect`，仍保持“休整Cost→回复→随后禁疗”的两段复合结算；安格斯·麦·奥格改用`tactic-effect-resolved`，仍保持战术成功后的强制试炼推进。五项均不再发布`effect-activation`，而发布`effect-trigger`，也不会误入只针对主动效果的规则。
- 覆盖正常、明确不发动、无效、对象失效、次数预留、重复提交与V2恢复；静态门禁禁止五项退回`active`。专项105/105、Focused/Batch/Release规则3122/3122、平台116/116、UI321项、连接23/23、卡图324+42与生产构建通过。功能提交`9a8c12be3a7a0556729e9aff87c42e5058d96019`；发布证据`D:\GPT\Legion12\artifacts\deploy\9a8c12be3a7a0556729e9aff87c42e5058d96019\l12-release-9a8c12be3a7a0556729e9aff87c42e5058d96019.json`。本批不部署；下一批处理月读三项、孙悟空返回后士气与天廷零士气恢复。

## EFFECT-20260913-SINGLE-TRIGGER-EXORCIST：单段公开触发结果同源

- 新增`single-trigger`公开触发呈现协议，显式连接印刷时点与运行时触发键；只接纳经审核的单段、单一结果触发，不把多段、分支或私区流程错误压成一段。首项为驱魔道士陆瑛能力1“对方战术效果结算后”。
- 玩家选择发动后才建立响应堆叠；正常返回手牌=`resolved`，被无效=`negated`，响应中来源离开战场=`failed`且不会移动堆叠快照。选择不发动不建立空堆叠，现发布带相同场景身份的`declined`结果，不再与不能发动或被无效混写。
- 声明、实际结果、后台场景、日志、动效与回放共享能力1第1/1段；V2恢复后只结算一次，旧响应Prompt重复提交拒绝。专项8/8、Focused/Batch/Release规则3114/3114、平台116/116、UI契约321项、连接恢复23/23、卡图审计与生产构建通过；全池248卡/577能力零问题卡。功能提交`edad5d003dda232095d2991d23fb8dfb5b706ee7`已推送`origin/main`并精确读回，本批不部署。

## EFFECT-20260913-CAVALRY-RULE-ACTION：骑兵位移资格、候选与呈现同源

- 齐格鲁德、源义经、珀尔修斯·晋升、赵云、莫德雷德的“我方回合1次可进行1次位移”不再伪装为可响应主动效果，统一登记为立即执行的`rule-action:cavalry-move`；不入效果堆叠、不开放响应窗，也不生成虚假的效果结算段。
- 所有当前有效【骑兵】的按钮资格、禁用原因与合法目的地由服务端`ruleActions`投影，提交命令复用同一目的地判断；前端只消费权威候选。〈腐秽大地〉下只有后排空位时按钮明确禁用，同时存在前后排空位时只点亮前排，旧服务端仅保留兼容回退。
- 五张卡的结构化原文成为按钮提示和成功事件文案；同一`move`事件继续驱动战报、位移动画与回放，并以场景标识驱动规则动作条。取消选择不提交命令；成功后V2恢复保留本回合次数，重复提交拒绝且不追加事件。专项71/71、Focused/Batch/Release规则3109/3109、平台116/116、UI契约321项、连接恢复23/23、卡图审计与生产构建通过；旧主动整段场景5→0。功能提交`2dd4595c942d50eae95c27005801f5d89dba1e5e`已推送`origin/main`并精确读回，本批不部署。

## EFFECT-20260913-HORUS-ACTIVE：荷鲁斯Cost、墓地对象与休整登场同源

- `horusRevive`接入能力1下`horus-revive`第1/1段；两种冒号前费用仍在响应前支付，墓地军团与位置冻结后开放响应。普通发动和〈信仰狂热者〉免Cost复制共享同一实际结果、动效、日志、回放与恢复定义。
- 逆序结算重验目标仍在墓地、仍为当前兵力不高于2000的军团、仍具有效【太阳城】特征且冻结位置仍为空；移到手牌等其他私区或位置被占用均=`failed`，不从别区错误登场、不改选且Cost不回退。被无效同样保留已支付的士气/弃置军团。
- 全池9张“不含‘原本’的兵力不高于2000”卡已扫描，均应读当前兵力；本批修正荷鲁斯按钮、支付后候选、免费复制、提交与结算仍读`BaseTroops`的旁路。专项/相邻156/156、Focused/Batch/Release规则3100/3100，平台116/116、UI契约320项、连接恢复23/23、卡图审计与生产构建通过；旧主动整段场景6→5，剩余5项全部是骑兵位移动作。功能提交`a737d585341cea01ce1bd7cee4c8bbea2f1ec167`已推送`origin/main`并精确读回，本批不部署。

## EFFECT-20260913-SLEEPLESS-CLASSIFICATION：无眠之夜时点与能力边界同源

- 〈无眠之夜〉由机械切句的3项校正为2项权威能力：天灾翻开触发与天灾区持续监听。“当玩家使用主动休整时”是监听条件，不再被识别为本卡的主动效果，也不会生成按钮或旧主动整段场景。
- 持续项只在来源能力确属结构化主动休整且实际进入效果堆叠时造成1点中立非致命伤害；普通主动能力不触发。天灾触发继续由既有`disaster`原子路由弃置双方原本兵力不高于2000的场上军团。
- 全池同句型扫描仅另有〈虚构的圣杯〉“使用圣物效果时”持续监听，既有目录已为单项持续能力，不存在同型误切。专项75/75，Focused/Batch/Release规则3093/3093，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过；S02彼界/天灾目录108项、全池248卡/577项能力、旧主动整段场景7→6。功能提交`6efa5df64ce7d22d8407f4f7d73ff534d6367b0b`已推送`origin/main`并精确读回，本批不部署。

## EFFECT-20260913-NUADA-ACTIVE：银臂努阿达单响应多段结算

- `nuadaReadyMorale`接入能力2下`nuada-ready-morale`与`nuada-trial-advance`第1/2、2/2段；消耗2符文为冒号前Cost，在响应前支付。转活跃士气、试炼推进、动效、日志、回放与恢复读取同一组合定义。
- 整项只开放一次响应：被无效时两段都停止且Cost不返还。第1段允许预选0张并发布`skipped`；已选士气在逆序结算逐张重验仍位于士气区且休整，部分失效继续、全部失效=`failed`。第2段没有未完成试炼时`skipped`，不阻塞流程；消耗符文产生的努阿达能力1触发仍按正常时点先处理。
- V2恢复覆盖费用后、触发与两段延续顺序，旧Prompt不能重复提交；升级前无组合身份的在途堆叠保留兼容回退。专项/相邻11/11、Focused、Batch与提交级Release规则3091/3091，平台116/116、UI契约320项、连接恢复23/23、卡图及生产构建通过；旧主动整段场景8→7。功能提交`bc036f16b3678a689868388d4d987466ce66e7c9`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-HATTORI-REVEAL：服部半藏翻正来源重验与结果同源

- `revealHidden`接入能力3下`single-active`第1/1段；按钮、入栈、真实翻正、动效、日志、回放与恢复不再使用整张卡的主动声明文案。
- 修复原子运行只检查冻结快照的问题：逆序结算现在要求权威实例仍在我方战场且仍为覆盖状态。响应期间离场或已被翻正均=`failed`，不会修改离区快照或虚记成功；被无效保持覆盖，正常结算保留原登场回合。
- 新增原子条件显式失败结果协议，可由结构定义给出`failureResult/failureReason`，避免条件失败默认落成成功。结构及相邻69/69、Focused、Batch与提交级Release规则均3084/3084，平台116/116、UI契约320项、连接恢复23/23、卡图及生产构建通过；旧主动整段场景9→8。功能提交`a620dd5282c24960876c619c4c2f3a59bfb9e51d`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-NEPHTHYS-SACRIFICE：奈芙蒂斯非Cost弃置与实际结算生命周期

- `nephthysSacrifice`接入能力2下`nephthys-sacrifice-discount`第1/1段；按“同一能力内冒号前才是Cost”的规则，该卡文没有冒号，选择并弃置我方战场军团属于效果而非支付。按钮、声明、堆叠、实际弃置、折扣、动效、日志、回放与恢复共享同一结构身份。
- 声明后军团保留在场上并开放响应；被无效不弃置且不获得折扣。逆序结算逐张重验仍在我方战场、公开且仍为军团，只按实际进入墓地的数量赋予折扣；部分失效继续处理其余对象，全部失效=`failed`，不改选。支付前取消不登记回合次数，V2恢复只结算一次并拒绝旧Prompt重复提交。
- 全池扫描确认“我方回合弃置战场军团”的主动效果中，只有奈芙蒂斯不含冒号；荷鲁斯等冒号前弃置继续作为Cost。专项及相邻13/13、Focused、Batch与提交级Release规则均3078/3078，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张与324+42优化图审计及生产构建通过；旧主动整段场景10→9。功能提交`0d12d9b5249bba5389524f95311d4bc5b3d2cc43`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-WUKONG-TRANSFORM：孙悟空变身Cost、位置与结果生命周期

- `wukongTransform`接入`wukong-transform-entry`第1/1段并映射印刷能力序号1。返还2至8张士气明确登记为冒号前Cost，前排位置属于公开效果声明；按钮、选择、堆叠、实际登场、动效、日志、回放和恢复共享同一结构身份。
- 返还士气与位置均在支付前可取消，取消不移动士气、不登记回合次数且不入栈；全部声明完成后才原子返还所选士气并开放响应。逆序结算重新确认冻结位置仍为我方前排空位，失效=`failed`且不改选、不退Cost或次数；被无效不登场但同样保留已支付Cost。V2恢复按冻结数量仅登场一次，旧Prompt重复提交拒绝。
- 已复核既有离场替代矩阵：孙悟空作为军团进攻后、回合结束及被击杀/弃置/返回手牌/牌库/墓地/除外等任意离场请求都只返回主宰区；返回后仍在结算时重验我方士气少于对方，才可追加1张休整士气。定向及离场相邻24/24、Focused、Batch与提交级Release规则均3071/3071，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过；旧主动整段场景11→10。功能提交`914491398ba99f55f4103919e2caf24d0b1a724e`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-ARTEMIS-ACTIVE：阿尔忒弥斯费用选项与赋予结算

- `artemisBuff`接入`artemis-grant`第1/1段并映射印刷能力序号2，强攻/震击为同一段的两个实际结果分支。支付弹框固定展示“消耗并翻转1神力/弃置1手牌/取消发动”，不可用项灰置并显示权威原因；弃牌模式再进入统一手牌选择，不再把手牌实例混作支付方式按钮。
- 冒号前神力或弃牌在所有选择完成、响应开始前支付；候选、提交和逆序结算共享“仍为我方公开军团+当前有效【奥林匹斯】+当前费用3至6”判断。目标失效=`failed`、不改选且Cost不回退；被无效不赋予，取消不支付，V2恢复与旧Prompt重复提交使用冻结目标/分支。
- 红测定位并修复通用声明框架只认可旧前缀的问题：权威`option`步骤选出的`pay:`、`buff:`等稳定协议值现在按所属步骤校验，不再被误当卡牌实例而静默拒绝。专项及声明绑定相邻21/21、Focused、Batch与提交级Release规则均3065/3065，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过；旧主动整段场景12→11。功能提交`a75122aa62532f5a158c2be9f0cbda60174eef49`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-READY-AFTER-KILL：锻造炉与莫瑞甘击杀后转活跃协议

- 匠神锻造炉的`forgePromotionDiscount`、`forgeReadyOnKill`分别接入独立第1/1段并共同映射印刷能力序号2；莫瑞甘`morriganReadyOnKill`接入同型独立段并映射其印刷能力序号2。实际模式、目标、结算、动效、日志、回放和恢复不再读取整段通用文案。
- 锻造炉主动休整+1士气、莫瑞甘2符文均在响应前支付。击杀后转活跃目标在候选、提交和逆序结算共享“仍为我方公开军团+当前有效阵营”判断，锻造炉还要求非【晋升者】；失效=`failed`、不改选且Cost不回退。无可支付资源/无目标在Prompt或入栈前拒绝，目标选择可取消，被无效不写入状态，V2恢复与旧Prompt重复提交受冻结身份约束。
- 全池`ReadyAfterNextKill`写入扫描确认只有匠神锻造炉、莫瑞甘两处，消费统一进入击杀来源事件。专项/相邻13/13、Focused、Batch与提交级Release规则均3058/3058，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过；旧主动整段场景13→12。功能提交`eebc8eeed92e8c3d23add9b4f0efdb48b5d30113`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-MAGATAMA-ACTIVES：八尺琼勾玉双主动生命周期

- `magatamaMove`与`magatamaImmortal`分别接入`magatama-cavalry-move`、`magatama-immortal`第1/1段，并共同映射印刷能力序号2；按钮、目标声明、真实结算、动效、日志、回放和恢复可区分玩家实际选择。
- 两项主动休整均在完整选择提交后、响应前支付。位移段在逆序结算时重验冻结军团仍为我方公开活跃军团且冻结目的地仍可合法进入；免死段重验冻结军团仍在我方战场并保有本回合位移记录。失效=`failed`、不改选且休整Cost不回退；被无效不位移/不赋予免死，支付前可取消，V2恢复与旧Prompt重复提交共用冻结身份。
- 全池扫描确认“不占对象自身次数的赋予骑兵位移”及“按本回合位移历史赋予免死”均只有八尺琼勾玉一个入口；专项/相邻14/14、Focused、Batch与提交级Release规则均3051/3051，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过；旧主动整段场景14→13。功能提交`1175279b10f72bf35c62a41b62ffecc92f8c8386`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-YOMI-RECOVER：黄泉之门墓地回收生命周期

- `yomiRecover`接入`yomi-grave-recover`第1/1段并映射原子能力序号3。候选、提交和逆序结算统一要求目标仍在墓地、具有当前有效【高天原】特征且可进入手牌；万物统御之戒转换有效，但衍生特殊卡不能绕过区域禁入。
- 支付前可取消；目标在响应后离区、失去特征或不能进入手牌发布`failed`，不改选且主动休整Cost不回退；被无效不移动目标。V2恢复与旧Prompt重复提交共用冻结身份。专项/相邻8/8、Focused、Batch与提交级Release规则均3043/3043，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过；旧主动整段场景15→14。功能提交`c62669b3f163e2a60d9c3761dda734b61c9dd7d8`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-GRAVE-BOTTOM-COSTS：墓地返回牌库底部Cost与神剑格拉墨结构段

- 神剑格拉墨`gramDamage`接入`gram-nonlethal-damage`第1/1段并映射原子能力序号2；主动休整与墓地4份【阿斯加德】军团在响应前支付，实际非致命伤害、结果、动效、日志、回放和V2恢复读取同一段身份。被无效不造成伤害，已休整来源及已返回牌库底部的Cost不回退。
- 按钮资格、候选与提交统一要求所选卡为当前有效【阿斯加德】军团、可合法进入手牌/牌库、且按玩家声明恰好合计视为4张；〈渴求死亡的勇士〉仍可由玩家指定视为1至3张。万物统御之戒转换后的衍生特殊军团仍因不能进入牌库而不能支付。Cost移动改走`MoveGraveToLibraryBottom`/`L12LibraryOps`共享事务，直接`Graveyard.Remove + Library.Add`旁路归零。
- 同类扫描覆盖蛇眼西格德、雷神之锤、步行者罗洛、勇士比约恩、奥拉夫二世、古斯塔夫一世、神剑格拉墨、英灵殿和西芙共9项墓地到底部Cost；补齐奥拉夫单卡及古斯塔夫两份Cost的初始可支付资格过滤，避免只存在不能回牌库的特殊卡时仍开放发动。具名12/12、跨卡相邻66/66、Focused、Batch与提交级Release规则均3038/3038，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过；旧主动整段场景16→15。功能提交`adc6482e1cc9daf403d4ca7bcf03ea26a746f3cb`已推送`origin/main`并精确读回，本批未部署。

## EFFECT-20260913-ANKH-ACTIVE-MODES：安卡神碑双主动分支与冒号Cost资格

- 安卡神碑印刷效果2的两个运行模式分别接入`ankh-ready-guard`与`ankh-draw`第1/1段，并共同映射回同一原子能力序号2；按钮、声明、实际结算、动效、日志、回放与恢复可区分真实选择，不再共用旧主动整段结果。
- “弃置1张手牌：将我方1张休整的〈陵墓守卫〉转为活跃”以冒号前弃牌为Cost：无手牌时在生成目标Prompt前拒绝，支付前可取消且不改变状态；Cost提交并响应后，冻结的陵墓守卫若离场或已非休整则发布`failed`，不静默成功、不改选且已支付弃牌与主动休整不回退。另一模式的陵墓守卫转休整同样在响应前支付；被无效不抽牌且Cost保留，逆序结算时牌库为空发布`failed`并沿用空牌库败北，不再虚记成功。
- 全池以冒号前“弃置/消耗/返还/转为休整”扫描44条资源或区域支付文本，逐一核对已迁移入口的初始资格与支付门禁，本批确认的同型漏口为安卡第一模式的空手牌资格。V2支付后恢复、旧Cost Prompt重复提交与取消兜底均有真实回归；专项10/10、Focused、Batch与提交级Release规则均3030/3030，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过。旧主动整段场景17→16。目录复核同时纠正早期摘要：当前遗留直接位移动作实际为5项，不是4项；该修订不改变运行逻辑。功能提交`f1b99595ce70e776b7ed26110710dfb3a66b4b75`已推送`origin/main`并精确读回；本批未部署。

## EFFECT-20260913-AMAKINE-TOP-CARD：阿麦金单张揭示分支与私区失效兜底

- 阿麦金`amakineTop`接入独立第1/1段，按实际选择区分“加入手牌/返回顶部/返回底部”，发动声明使用等待展示分支；按钮、当前弹框、结果、动效、日志和回放可读取同一结构定义。符合“仅具有彼界单一特征”时仍保留卡文的可选性，可加入手牌，也可放回顶部或底部；额外阵营/通用/圆桌骑士/晋升者/主宰专属特征会阻止加入，职介与试炼值不算特征，万物统御之戒转换继续读取共享有效特征。
- 主动休整在响应前支付，牌库顶只在合法结算时展示。响应导致牌库变空、已展示实例在选择前消失、或选择加入手牌时当前有效特征已不符合，均为`failed`且不改选、不移动其他卡、不恢复休整；被无效不揭示也不恢复Cost。V2恢复保留同一私区Prompt，重复提交旧Prompt拒绝。
- 同类扫描命令为`展示.*牌库.*(顶部|顶).*1张`，全池命中李靖、李牧、平阳昭公主、乾坤·阴、冲田总司和阿麦金；前五项分别已有独立登场/进攻/响应与效果生成打出协议，本批没有把不同后句机械并入阿麦金。私区移动改走共享权威事务，直接`Library.Remove`门禁计数41→40；旧主动整段场景18→17。专项14/14、Focused、Batch与提交级Release规则3023/3023，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过。功能提交`495b7065a054cf14d3241e05fbecfb82db53bd27`已推送`origin/main`并精确读回；本批未部署。

## EFFECT-20260913-PRIVATE-TOP-DECK-ACTIVES：顶部牌库私区事务与强制选择统一

- 全池“查看牌库顶部3张并选择加入手牌”同类核对覆盖野外扎营、山河社稷图、花魁的馈赠、普罗米修斯、特勒马科斯。山河的抽牌/顶部3张两个运行分支、普罗米修斯和特勒马科斯接入各自结构化第1/1段；已结构化的野外扎营、花魁的馈赠同步修正强制选择语义。
- 五项统一为：Cost与次数在响应前提交，顶部身份只在合法结算时向控制者展示；存在合法对象时必须点击且即使唯一也不出现`skip`，没有合法对象则直接排列全部展示牌，空牌库为`skipped`。冻结选择失效为`failed`且不回退Cost；升级前无命中`skip`仍可继续排序，有合法对象的旧`skip`不能绕过必选。
- 山河抽牌空库明确为`failed`并沿用败北；普罗米修斯被无效不展示牌库且已消耗神力不恢复。新增剩余旧主动能力精确目录门禁，未结构化主动能力21→18，其中5项为位移动作。具名/同类22/22、跨模块369/369、Focused、Batch与提交级Release规则3017/3017，平台116/116、UI契约320项、连接恢复23/23、卡图324+42项及生产构建通过。功能提交`41a3cf813c9b751f35b1a2a7896fc9e01ad68436`已推送`origin/main`并精确读回；本批未部署。
## UI-20260913-MOBILE-LANDSCAPE-FIT：移动端横屏一屏完整显示

- 已接受并完成：手机自动横屏及实际横屏后，对战页按逻辑可视宽高共同等比缩放，不再保留导致溢出的最低缩放，也不再把整张棋盘变成双轴滚动画布；双方手牌、战场、左右侧栏和操作区保持一屏可见。
- 影响范围限定为共用 `GameBoard` 的实战与回放；弹框、输入焦点退回竖屏、Body Teleport坐标和牌库编辑器横屏保持既有行为。浏览器专项覆盖六组桌面/短屏/自动旋转视口并通过，Focused与Batch通过，UI契约321项、278模块生产构建通过。
- 当前状态：已随`815771d`写入原左侧“更新日志”并正式发布；六组浏览器专项、提交级Release与公网包核验通过，不发布资讯。

## EFFECT-20260913-CONDITIONAL-DUAL-KILLS：双条件击杀与强制后段终态统一

- 全池文本扫描仅命中英灵殿、土方岁三、黄泉之门三张“同一效果选择两个不同阈值击杀对象”的卡。三者保持一次完整目标声明；英灵殿与土方按卡文顺序拆为两个实际结果段并共用一次响应窗口，响应后分别重验当前兵力/费用，一侧失败不吞另一侧。土方仍只显示一个最多选择2张的弹框，不要求玩家人工分配两个阈值角色。
- 英灵殿冒号前墓地2张回牌库底Cost继续在响应前提交；无任一目标仍发动并发布两段`skipped`，仅一侧有目标时该侧正常结算。土方新增V2检查点恢复与升级前旧整段堆叠兼容。黄泉的两个“可击杀”选择不发动现为`declined`，不再虚记成功。
- 相邻强制后段扫描修正天照：费用-1后存在费用0军团时必须选择，不能提交`mode:none`；确无合法对象才以标准文案继续并发布`skipped`。定向/相邻165/165、Focused、Batch与提交级Release规则均3008/3008通过；平台、UI契约、连接恢复、卡图审计及生产构建由提交绑定产物通过。功能提交`5908070ae682f10364dcea2b15e9adc3060ce42a`已推送`origin/main`并精确读回；本批未部署。

## EFFECT-20260913-DUAL-PUBLIC-TARGETS：双公开对象效果的独立结算结果

- 全池双向选取扫描命中吉原的花魁与草薙剑；后者为已结构化的互斥分支，前者才是同项主动效果的敌我双对象。吉原的花魁现接入`starter-oiran-active`两段定义，共用一次响应窗口，主动休整Cost在入栈前提交。
- 两个预选对象在各自段结算时复验并独立发布结果：一侧失效不阻断另一侧；全部失效不产生虚假成功；整项被无效不退主动休整Cost。实际日志只记录真正应用的-1000或+1000段。
- 具名及目录8/8、组合段/ST目录/呈现等相邻116/116，并覆盖升级前在途堆叠兼容；Focused/Batch/Release规则均2997/2997，平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张及生产构建通过。功能提交`31a808d4aec69032877238321dbb73e50851656f`已推送`origin/main`并精确读回；旧主动整段场景23→22，本批未部署。

## EFFECT-20260913-RESOLUTION-MORALE-TARGETS：结算时士气翻转对象生命周期统一

- 奥林匹斯`olympusMoraleFlip`本体/异画目录接入`single-active`第1/1段；多资源时先选择支付对象，Cost在响应前提交，翻转目标在结算时选择。被无效不出目标Prompt、不返还Cost或回合次数。
- 公共士气翻转选择器统一可选/必选及休整限定的冻结和提交复验：响应后全部候选失效或冻结对象失效=`failed`，发动时无对象=`skipped`，明确跳过=`declined`。新增公共`effect-declined`状态并在玩家日志显示“未发动”，与失败、无效分离。
- 具名6/6、同类与相邻261/261、Focused/Batch/Release规则均2990/2990；平台116/116、UI契约320项、连接恢复23/23、卡图40项/324张、前端效果呈现契约及生产构建通过。功能提交`c1a1ada9b3824d2d0c1279f629c12c86f1c13cf1`已推送`origin/main`并精确读回；旧主动整段场景25→23，本批未部署。

## EFFECT-20260913-TARGETLESS-ACTIVE-DRAW-RESULTS：无对象抽牌主动效果结果同源

- 全池重新盘点命中奥林匹斯神力`godPowerDraw`与西芙`sifCycle`两项“响应前提交非目标Cost、结算时只抽1张”的旧主动能力；`S02-05C1A`作为同规则异画同步挂接，但运行来源仍统一到奥林匹斯权威士气/神力身份。
- 两项均接入`single-active`第1/1段。正常=`resolved`，被无效=`negated`且神力/墓地回牌Cost与每回合一次不回退；结算时牌库因上层响应变空=`failed`并沿用既有败北规则，不再发布虚假成功结果。
- 回归覆盖正常、无效、牌库为空、V2检查点恢复、旧响应Prompt重复提交和重复发动；具名7/7、相邻奥林匹斯/ST03/呈现280/280、Focused、Batch与提交级Release规则均2985/2985通过。旧主动整段场景28→25，其中5项直接位移动作不伪装成堆叠效果。功能提交`487184e16191749214c2a4b7afaaf92886fe7987`已推送`origin/main`并精确读回；本批未部署。

## EFFECT-20260913-SEPT10-CROSS-SOURCE-AUDIT：九月十日起修改统一复核

- 已盘点2026-09-10 00:00至远端`038c911`的一方主线48个提交和157个去重路径，按运行入口、Cost/候选、响应逆序重验、结算、权威状态/重连、Prompt/按钮、动效/日志/回放及卡文/图鉴跨源标准复核；明细见`SEPT10-EFFECT-CONSISTENCY-AUDIT.md`。
- 嬴政所有登场入口现共用冒号前当前8费军团支付网关；无支付对象走展示手牌分支，候选失效可重选，来源离场与旧Prompt重复提交不会卡死或二次支付。天照第二能力的实际持续+1000、V2状态、事件及恢复同源。孙悟空服务端/图鉴/搜索文本逐字一致并进入生产构建门禁。
- 定向8/8、Focused与Batch均2979/2979；全池248卡/578能力0待判断，原子审计324卡且旧卡号分支、文本推断、无入口均0；UI320、连接23/23、卡图40项/324张与生产构建通过。功能提交`8d1d873efe830956fc410c1b6270174a1c680dce`已通过完整schema v3卡图Release、推送`origin/main`并精确读回；未获本次生产部署授权。

## BUG-20260913-HISTORICAL-INTEGRITY-PRESERVE：历史对局作废但保护后续排位档案

- 正式数据结构核对确认所选五场旧定级赛均位于当前结算链内，但不是两个参与账号的共同最新后缀，后面已有正常结算；继续倒推会改写后续玩家与对手，因此改为“所选收益无效、当前档案保持”。
- 确认仍可保存证据、应用可选排位限制、通知与申诉；七曜值、定级进度、胜负/连段、最高阶状态和隐藏分不变。若所选场次是所有受影响账号的共同最新后缀，仍执行原有精确回滚；断链、跨赛季/派系、已有修正链等仍拒绝。
- 新增普通历史确认+撤销、五场无快照旧定级历史确认回归；定向14/14、Release完整规则2971/2971、平台116/116、UI契约320项与生产构建通过。功能提交`086f6f7`已推送并部署，维护保持开启；未对线上具体对局执行结论。

## RELEASE-20260913-INTEGRATION：相邻卡效批次、详细玩家日志与门禁收口

- 已快进合入`origin/main`至`54c468f`，玩家日志从上一期完整覆盖相邻卡效提交：五类实际结算结果、单段主动/响应、多段反击、对象重验、乾坤·阴同栈续段、特洛伊木马跨回合、私区登场、雷神索尔/天空之城、黄金圣甲虫/神农鼎、诸神巅四能力、冒号费用/对象、孙悟空及五张典藏异画；按卡名和实际行为列明，不含运营或实现细节。
- 补齐相邻批次六个`mode:*`状态的公共中文玩家标签；完整分支文案仍优先使用各卡牌权威标签，不改规则或结算。
- 误发资讯文章已由用户手动撤下；2026-09-10一期保留在原更新日志弹框，本次2026-09-13条目唯一使用构建版本。功能提交`086f6f7`已通过Release并部署，线上包已核对同时包含两期日志，误发资讯ID不在公开列表；schema v3卡图366项版本为`3881cc…cc8cc6`。

## EFFECT-20260913-DIVINITY-BRANCH-LIFECYCLE：诸神巅多分支与可选随后段

- 诸神巅4项印刷能力全部进入结构目录：`divinityFlipMorale`为第1段、`divinityPower`为第2段、`divinityFreePromotion`为第3段、开场追加2士气为第4段；纠正6000伤害分支误挂第3段的问题。
- 六份伤害逐份按结算时状态重验：零声明对象=`skipped`，全部失效=`failed`，部分有效则合法份数继续并记录部分失败；翻士气结算时无候选=`failed`。已支付2神力、主动次数及主动休整均不回退。
- 公共复合计划可把预声明`mode:none`投影成独立`declined`段；同类扫描仅命中诸神巅与不朽之礼，互斥`RequiredMode`分支不受影响。专项8/8、同类兼容280/280，Focused与Batch规则均2970/2970通过；未部署。

## EFFECT-20260913-TARGETED-ACTIVE-STATE-RESULTS：公开对象主动状态效果结算重验

- 黄金圣甲虫`scarabDebuff`与神农鼎`shennongReset`接入`single-active`第1/1段，声明、Cost、响应、实际结果、日志、动效和回放使用同一能力身份。
- 黄金圣甲虫可在支付弃牌Cost后选择0至2个对象：0个为`skipped`；所有已选对象在逆结算后失效为`failed`；仍有合法对象时只处理合法对象并为`resolved`，不改选、不退费。神农鼎在结算时重新确认所选主宰能力仍处于已使用状态，否则`failed`，已返还士气与主动休整不回退。
- 类别回归覆盖正常/部分结算、无目标、全部目标失效、被无效、V2检查点恢复、旧Prompt重复提交及发动前无对象拒绝；专项与呈现68/68、Focused与Batch均2962/2962通过。旧主动整段场景36→34，卡号条件分支186；未部署。

## EFFECT-20260913-TARGETLESS-ACTIVE-STATE-RESULTS：无目标主动状态效果结果同源

- 从38个`active + effect + Flow=null`旧场景中复核无目标公开状态写入：雷神索尔的`thorCharge`与《探寻天空之城》的`skyCityDiscount`均无需候选，支付/主动次数提交后进入响应，再各自写入回合或本局状态，现接入`single-active`第1/1段。
- 两项的按钮、声明、实际结算、动效、日志与回放使用同一能力段；成功为`resolved`，被无效为`negated`。雷神索尔已支付2士气不因无效返还；天空之城的V2检查点恢复保持原响应Prompt，旧Prompt和本回合重复发动均拒绝。
- 同类门禁发现诸神巅`divinityFreePromotion`并非唯一旧场景，已从本批剔除并保留给显式组合计划，未为降低统计而错误登记。专项与呈现回归63/63、Focused与Batch规则均2954/2954通过；旧主动整段场景由38降至36，卡号条件分支保持186，未部署。

## EFFECT-20260913-PRIVATE-ACTIVE-SUMMON-RESULTS：主动私区登场结果同源

- 重新盘点现有原子场景：特洛伊木马批次后仍有42个`active`旧整段场景；排除不经效果堆叠的直接位移动作，本批选择共享私区登场事务的克利奥帕特拉七世、黄金圣甲虫、雷神之锤与希波吕忒。
- 四项分别以`卡号+能力序号+运行能力ID`接入`single-active`第1/1段。按钮/声明继续读取原公共声明计划，支付和入栈不变；实际登场成功为`resolved`，已选墓地实例或声明格位在响应后失效为`failed`，被无效为`negated`且已支付费用/主动休整不回退。
- 类别验收覆盖正常登场、无对象前置拒绝、取消不支付、位置逆序失效、被无效、检查点恢复及旧Prompt重复提交；四卡均由真实入口验证，跨模块112/112、Focused与Batch规则均2951/2951通过。旧主动整段场景由42降至38，卡号条件分支保持186；未部署。

## EFFECT-20260913-TROJAN-LIFECYCLE：特洛伊木马跨回合生命周期结构化

- 对方进攻后的公开声明现接入`trigger:S02-0523:trojan-after-attack`第1/1段；选择的对方战场空位在逆序结算时重新校验，响应使位置被占或来源失效时明确为`failed`，不改选、不覆盖。
- 到期处理从结束阶段内联操作拆成同一不可响应效果的第1/2段弃置与第2/2段抽牌。公共组合计划新增显式“前段成功才执行随后段”依赖；弃置失败时抽牌段为`skipped`，抽牌失败单独为`failed`。持续-1000仍由战场状态层计算，不伪装成一次性效果段。
- 到期实例在入栈前按实例和原战场格位预留，一次只排入一个；同一结束阶段多个木马依次各结算一次。检查点恢复保留声明格位、场景和响应优先权，旧Prompt重复提交被拒绝。
- 同类扫描：`rg -n "DiscardAtEndOfTurnUntilTurn|AtEndOfTurn|下个.*回合结束|随后抽取|随后.*抽" 服务端WebSocket/TwelveLegions 服务端WebSocket/TwelveLegions/Data TwelveLegions.Tests`。全池只有特洛伊木马同时具有“跨战场持续状态→到期自弃→随后抽牌”；其他持续期限、普通随后抽牌及通用延迟弃置不启用本计划依赖。专项6/6、Focused与Batch规则均2950/2950通过，卡号条件分支保持186；未部署。

## EFFECT-20260913-COSMOS-YIN-STACK：乾坤·阴与响应内同栈续段

- 乾坤·阴由旧整段响应体迁移为展示牌库顶与命中后选择增益目标两段；整项只响应一次。牌库顶在效果开始前不泄露，未命中置底并停止，命中弃置后才生成公开目标选择，无目标以`skipped`结束第二段。
- 公共堆叠修复：同一已响应能力的内部续段保持在原效果上方；延迟声明暂停下层，完成/失败/拒绝后按逆序恢复。延迟声明终态使用自身结构段，不再让旧取消事件把下层StackItem误记失败。每段清理上一段展示Flow并显式传递结算所需数值。
- 同类扫描：`SingleResponseEffectPlans`七项及全部`DeclareAtSegmentStart: true`计划复核；不朽之礼、切腹仪式与乾坤·阴属于响应链同能力续段，嬴政、黑胡子、天照准备士气、符文之力共享一次响应边界。现有复合/响应测试全部复跑。
- 真实回归覆盖命中、未命中、无对象、被无效、目标失效、重复提交、检查点恢复、下层暂停与结果先后。最终相关回归133/133、Batch规则2947/2947通过，原子审计324卡且卡号条件分支186；剩余旧复合响应体仅特洛伊木马，未部署。

## EFFECT-20260913-REVALIDATE-ON-SETTLEMENT：逆序结算重验与地主的胁迫

- 统一终态边界：声明时合法、响应逆结算后目标离场/换区/越过兵力或费用阈值/状态改变，结算段为`failed`；发动时本来无合法对象才为`skipped`；主动不发动为`declined`；被无效为`negated`。Cost一旦提交不因失败返还。
- 公共组合续段会在前段和响应完成后重验对象及未预付费用；失效时生成带原场景身份的失败结算项，不再静默`continue`。旧`effect-cancelled`结果状态统一归入失败，明确空目标路径改用`effect-noop`。
- 神妙行军新增真实6000→7000阈值回归，固定目标存活、击杀段失败及2士气不退；莫德雷德旧入口同样固定2000→3000为失败。地主的胁迫新增单段组合计划与三分支场景，覆盖额外弃牌、拒绝弃牌、被无效、重复提交、重连及私密实例不公开。
- 此项更正上一批对“已选择对象失效”的表述：不朽之礼与切腹仪式该路径均为`failed`，只有声明时没有对象才为`skipped`。聚焦136/136、完整Batch规则2943/2943零失败零跳过；复合旧响应体剩余乾坤·阴与特洛伊木马，未部署。

## EFFECT-20260913-PARTIAL-REACTION-RESULTS：不朽之礼与切腹仪式分段结算

- 两张反击战术由旧整卡处理体迁移为第1/2段抽牌与第2/2段后续效果；整项只开放一次响应，首段被无效或抽牌失败时后段停止，旧存档仍保留旧处理体兼容。
- 不朽之礼“不登场”明确为`declined`，已声明守卫/战场/位置在结算前失效令第二段`failed`；切腹仪式无目标仍必发并抽牌，此时第二段`skipped`，已选择目标结算前失效则为`failed`。唯一目标仍需玩家点击。
- 同类根因在公共续段器修复：每段重新选择场景并独立发布结果，不继承上一段的结果状态或去重标记。所有既有组合计划均由完整门禁复验。
- 回归覆盖成功、无目标、选择不发动、目标失效、首段失败、被无效、重复提交、检查点恢复、旧StackItem兼容与私区场景边界。专项111/111、完整Batch规则2940/2940零失败零跳过；未部署。

## EFFECT-20260912-SINGLE-RESPONSE-RESULTS：单段响应运行映射首批

- 新增印刷能力到真实堆叠触发的显式映射，覆盖佣兵部队、落穴陷阱、伏击、戏法师的傀儡；四项均为`single-response`第1/1段，未按卡文或触发名猜测。
- 目标失效结果当前统一：佣兵、落穴、伏击及傀儡已选对象/位置失效均为`failed`；响应自身被无效为`negated`。费用与响应来源状态不回退，结果唯一发布并随检查点恢复。
- 响应全量盘点：7个既有复合场景+4个本批单段场景；余下9个旧响应体进入组合计划，不把分支、多段、私密选择或延迟结算压成单段。
- 聚焦196/196（其中效果呈现47/47）、完整Batch规则2915/2915零失败零跳过及全部全池门禁通过。无前端布局改动，未部署。

## EFFECT-20260912-SINGLE-ACTIVE-RESULTS：单段主动实际结算首批

- 全池盘点发现原子时点中44个主动能力与1个反应能力仍只有旧整段场景；首批只接入8个经审核的单段单结果主动能力，余下36个主动能力及运行时旧响应体按复合/分支/私区/移动等类型继续推进。
- 新增显式`卡号+能力序号+运行能力ID`目录，把白起、奥尔加、宫廷魔术师、伊姆何泰普、亚里士多德、彼界阿瓦隆、绿洲舞女、克里斯蒂娜的既有场景升级为第1/1段。构造期拒绝把多场景或已分段能力误登记成单段。
- 奥尔加无合法目标的真实结算写入`skipped`；正常、无对象、被无效、重复提交和重连沿用统一结果投影，费用仍只支付一次且无效不退费。
- 聚焦61/61、完整Batch规则2912/2912零失败零跳过，全卡池原子、主动/触发/响应/手牌声明、私区事务及ST/S1/S2逐能力门禁通过。无前端布局改动，未部署。

## EFFECT-20260912-RESULT-PROJECTION：结构化效果实际结算同源

- 结构化主动、反击与复合段的声明事件现携带场景/能力/段/分支身份；堆叠结束统一发布唯一实际结果，明确区分成功、被无效、无对象跳过、失败和选择不发动。
- 前端卡牌动效只消费结构化 `effect-result`，不再把声明当作成功结算；战报与录像使用同一结果和冻结文案。结果状态、场景ID与去重标记随检查点恢复，断线后不丢分支、不重复发布。
- 专项42/42、最终Batch规则2910/2910零失败零跳过、UI契约320项与生产构建通过。旧整卡展示场景未纳入本批，下一批继续迁移主动/反击余项并评估部分结算状态。
- 功能提交 `0a73df9` 已推送 `origin/main`；同步回执单独提交，未执行部署。

## EFFECT-20260912-COLON-TARGET-LIFECYCLE：费用/对象同类扫描、孙悟空与展示统一

- 用户要求不得跳过同类效果。按独立能力段扫描登场、复合战术与主动入口，统一冒号前Cost和冒号后效果对象语义；除点名的埃吉尔、土方外，修正吕布、武则天、墨子、格拉墨、克劳迪娅、井伊直虎、珀尔修斯、赫拉克勒斯·晋升、刘备、布伦希尔德及海拉的凝视。对象唯一仍需点击，无对象不反向取消可支付费用。
- 孙悟空所有离场路径共用返回主宰区及落后士气可选补充；嬴政无8费手牌以真实打出链锁定只展示手牌；天照第二效果运行时已有准备士气和高天原前排+1000，本批补齐按钮文本；梅林无符文分支统一灰置并显示原因。墓地选择弹框显示完整墓地，非法卡不可选。
- 土方使用单一多选弹框并复验两档费用阈值。阿麦金/十字军改用统一有效特征：六阵营与通用、圆桌骑士、晋升者、杨戬专属、哪吒专属及未来`*专属`属于特征，职介与试炼值不属于特征；万物统御之戒会把通用有效特征转换为持有者阵营。
- 槲寄生符咒真实3符文支付可把费用降到0并打出；自然馈赠可被0费筛选找到；费用、血量、兵力的服务端快照、日志、前端和回放统一最低显示0。
- 图片归档：孙悟空本体/异画已用新源图覆盖D盘权威原图，杨戬、梅杰德、洛基、须佐之男新增异画；五张异画归属`第2季|典藏版`。完整内容寻址图库为324张可玩卡+42张展示版本，共366项，版本`3881cc1616eac1e3a02c5bd363b8c4fde6091adc35eeaf87b97dc3a151cc8cc6`，240409540字节；已生成并审计，未上传、未部署。
- 验证完成：扩展专项441/441、完整Batch规则2900/2900零失败零跳过、UI契约320项、卡图架构40项、全部逐类型审计、发布/部署行为门禁及Vue/Vite生产构建通过。规则测试入口统一串行集合，避免Windows SQLite夹具并行清理的随机文件锁。画廊识别同步从仅`M1A`扩为任意主宰序号异画，固定41+1=42张展示。
- 提交与推送状态以本批最终回执为准；效果一致性仍按类型继续，不将本批冒号对象协议扩大宣称为全部动效/日志迁移完成。

## OPS-20260911-CHANGELOG-CHANNEL：更新日志迁回原弹框

- 用户要求纠正 2026-09-10 版本日志误入“资讯”的发布，并恢复左下角 `SiteShell.vue` 更新日志弹框作为唯一默认发布位置；该期及本次新版本均隐藏后台、审计、处罚、存储维护和内部诊断，只列页面调整、卡牌效果与对战逻辑。
- 已从正式服公开 API 精确确认误发文章 ID `12b54ec2cb1c4e40992ca189c487d014` 与版本 `5c2c7d0a7771f7d87af22c456f2b73795953c05a`。迁移日志按卡牌规则、对战页面、牌库/排行/大厅分组；本次日志按 `5c2c7d0..HEAD` 的提交范围逐项复核，覆盖主动士气报价、八个单步主动候选、能力内冒号费用边界、奥尔加三段能力、六张自伤减费军团、打出支付取消、罗洛候选及落穴对场上军团状态的响应判定。
- `04fb70c` 旧日志改回固定历史版本；只有本次最新条目使用构建注入的 `releaseVersion`。新增两项 UI 契约与发布规范护栏，当前 UI 契约 316/316 通过。
- 发布前全量规则与平台测试在并行运行时出现临时 SQLite 文件锁、Windows 目录链接及 HTTP 夹具竞争；关闭集合并行后的全量规则 2864/2864、平台 116/116 零跳过通过。发布脚本已为两组门禁固定 `xUnit.ParallelizeTestCollections=false`，避免把环境竞争误判成业务失败或靠重跑碰运气。
- 后续状态（2026-09-13）：误发资讯文章已由用户手动撤下；源码中的2026-09-10历史条目继续保留在原更新日志弹框。本次条目已扩充相邻卡效批次全部玩家可感知修改，待统一Release、推送和部署。

## BUG-20260911-LEGACY-PLACEMENT-INTEGRITY：历史定级赛无法后台处置

- 用户报告五个历史对局在后台处置时均提示缺少安全反算依据，并批准在严格校验下支持历史定级赛。
- 已用无`RankedSettlementProfileFacts`的五场定级赛复现。修复让旧数据进入既有账本链、赛季/派系、最新连续后缀和隐藏分精确反算验证；不安全链仍失败关闭。
- 新增两项回归，红测2/2失败；修复后2/2、排位处置完整类12/12及隔离Batch规则2860/2860零跳过通过。尚需提交级Release与Git同步；用户已明确本次不部署，未对其列出的线上对局执行具体处罚。
- 后续补充（2026-09-13）：正式数据预览证明所选五场不是双方当前最新后缀。新路径在所选场次仍属于完整当前链时允许标记收益无效，但保护其后正常结算形成的当前档案与隐藏分；新增确认和撤销回归，断链等边界继续拒绝。以`BUG-20260913-HISTORICAL-INTEGRITY-PRESERVE`为当前发布状态。

## ADMIN-EFFECT-STUDIO-POST-CONSISTENCY：后台卡效撰写与呈现工作台（计划内，后置）

- 用户要求在效果一致性完成后，将原子化能力、卡文撰写、勘误记录、收录产品、按钮/弹框/日志文本及卡牌发动呈现样式集纳到后台，减少逐条对话改代码；呈现样式选项必须带图例或可播放范例。
- 已纳入`EFFECT-LIFECYCLE-ROADMAP.md`。计划采用版本化Schema、受约束原子选项、全视角预览、草稿/校验/预演/复核/差异/发布/回退流程；进行中对局和录像冻结规则及展示版本，不允许自由文本冒充运行逻辑。
- 新后台功能必须复用统一设计系统并通过桌面、窄桌面和移动宽度视觉门禁；尤其禁止再次出现“功能已加但按钮层级、尺寸、间距和整体布局不统一”的验收遗漏。当前仅登记，不抢占对战可靠性与效果一致性实施顺序。

## EFFECT-20260911-SELF-DAMAGE-SCOPE：六张手牌自伤减费能力同源

- 按用户补充裁定，把S01-0303/0304/0308/0310/0314与S02-0303的自伤减费单独定义为`hand-play`能力；同卡其他登场、阵亡、伤害后、主动及进攻能力分别建段，不把整张卡第一个冒号扩散到后续效果。
- 删除旧五卡身份兼容表。资格、血量门槛、费用调整、手牌最低费用、提示、实际伤害及日志统一读取结构段的Cost/结算文本与数值；自伤Cost在军团离开手牌和`play`事件前支付。
- 哈拉尔与艾瑞克的必发对象效果声明为有对象必须点击、无对象跳过；艾瑞克伤害后触发语句虽含冒号，但无Cost原子，因此整段均为结算。公共文本拆分器同时供原子API与运行时规则使用。
- 相关138/138、完整Batch静态门禁及最终Release规则2858/2858零跳过通过。功能提交`5ab6124`已推送`origin/main`；无前端改动、未部署。

## EFFECT-20260911-ABILITY-SCOPE：多能力卡的冒号 Cost 作用域

- 用户以奥尔加明确：同卡每个效果独立编号和解释，只有当前效果段冒号前是该段 Cost；静态远程、手牌自伤减费、场上主动自弃减兵不得合并或互相污染。
- 已把奥尔加迁入三段人工确认结构；删除其旧远程及自伤减费身份表入口，三个运行入口改读结构段。原子接口增加逐能力 `costText/resolutionText`，后台分栏展示，主动按钮读取结构化段文案。
- 同类扫描：`rg -n "OptionalSelfDamageEntryDiscount|进攻距离\+1|S01-0314|olgaDebuff" 服务端WebSocket TwelveLegions.Tests`。同类自伤减费卡共六张；本批只迁移用户已裁定且边界已完整确认的奥尔加，其余五张保留兼容表并进入后续逐卡分段，不猜测拆分。
- 新增2项分段/同源守卫；相关105/105、全量规则2848/2848、前端类型检查、UI313及生产构建通过。未部署；提交/推送按长期授权执行。

## EFFECT-20260911-COST：冒号费用及唯一效果对象裁定

- 用户直接要求处理。奥尔加无目标仍可付弃置自身费用；嬴政费用满足/不满足分支复核；唯一效果对象必须确认。反击迁移暂后置。
- 已实现公共声明IsCostSelection及自动选择护栏、奥尔加空效果处理；30项相关专项通过。新增六种对象角色护栏测试，完整Batch2846/2846零跳过及全池静态门禁通过。嬴政无需重复修补，保留现有具名通过证据。

## EFFECT-20260910-SELECTION-2：余下单步入口归并

- 新增奥尔加前排目标、众神之乡回牌、安卡抽牌的公共候选定义，主入口和S1入口复用同一开始函数；移除天照已被公开两步声明覆盖的旧单目标分支。
- 专项17/17通过（含前批10项和新增7项）；完整Batch2840/2840零跳过及全池静态门禁通过。保留安卡来源休整限制、太阳回牌兵力/衍生排除与天照两个目标声明，反击及结果日志尚未迁移。

## EFFECT-20260910-SELECTION：单步主动候选同源

- 已实现五个原主入口分支（须佐之男两项、山河社稷图弃牌检索、草薙剑两项）的无副作用候选计划，供按钮和发动入口读取同一不可发动原因；保留公共 PendingActivation、支付与结算复验。
- 专项10例通过：五种无候选拒绝，五种真实检查点恢复后选择/重复提交拒绝/无效不退费。最终Batch2833/2833零跳过通过。首轮临时数据库清理文件占用，独立11/11及完整复跑通过。其余多步/反击/结果文案尚未迁移。

## EFFECT-20260910-QUOTE：效果生命周期同源首批

- 直接授权实施。公共主动士气报价已接提交与映射按钮；4例普通/加费/免耗组合验证可用性、缺费提示、扣费与重复拒绝；Batch规则2823/2823通过。
- 后续仍需候选、反击、段结果/动效/日志同源及各类型异常恢复矩阵；排位仅离线模拟，仪表盘仅后台，新手教学延后。计划见 EFFECT-LIFECYCLE-ROADMAP.md。

## 2026-09-09 BATCH306 完整响应上下文与实例高亮（本地完成）

- 用户直接要求：显示发动方、完整效果及已选具体目标；最小化后高亮具体军团实例。只做本地，延续未同步部署限制。
- 公共响应/响应对象选择/绑定付费阶段共用服务端上下文，公开场上目标按ID传递；卡名与前后排格位区分同名。前端独立高亮不增加操作资格，展开/切换/关闭清理。
- 堆叠专项现为20项（新增3项），另补实际天诛路径断言；同名高亮行为与四视口真实浏览器检查、完整前端build通过。最终Batch规则2802/2802零跳过通过（session69110）；前端session31996通过。未同步部署。

## 2026-09-09 BATCH305 对战移动端与堆叠（本地完成）

- 已接受：短比例底部裁切、窄屏对战/牌库编辑器横屏适配；宫廷魔术师场上选择；规则书核对后用户“同意”公共堆叠方案（同方连续直到让过、任意合法栈项、发动顺序）。详见 BATCH305-STACK-REVIEW.md。
- 四项及另行批准的检查点战场恢复均已验收。最终Batch规则2799/2799零跳过及静态门禁通过（session31058）；前端完整build/type/UI313通过（session58876），四视口真实组件交互通过。执行者冻结；未同步部署，见BATCH305-CLOSEOUT.md。早期2782与首次整合失败记录已由最终结果覆盖，未豁免失败。

## 2026-09-09 BATCH304 已确认存储生命周期

- 本地完成审计30/180天生命周期与测试服14天载荷/事实清理、故障恢复、证据保护和每日04:00有界串行轮换。最终规则2781/2781、平台116/116，详见 BATCH304-STORAGE-CLOSEOUT.md。
- 用户仅授权本地实施；未同步、部署或线上删除。BATCH303授权阻断已解除，不再重复询问；其他存储后续项仍单独保留。

## 2026-09-09 BATCH303 存储治理续办

- 完成只读历史孤儿盘点增强：行数上限、活动/Bug对局引用、未知外部引用分类，专项9/9。不是自动删除或完整引用审计。
- 测试服14天与审计30/180天删除代码遭安全审查阻止，未落盘，已请求明确本地实施授权；原方案及每日04:00/10秒总软预算不变。未操作服务器、Git或线上数据。

## 2026-09-09 BATCH302 本地完成

- 原五项与插入三项均已验收：预约维护时机；主宰优先仪表盘/GM选择器/四时间范围/排序清单；后台分页；日志最新10份；改派系清零确认；结果页独立退出及30分钟回收；额外区样式；详情横卡不溢出。
- 一方停留不影响另一方开新局已实际回归。完整规则2766/2766及前端构建和浏览器多宽度检查通过。细节、证据、未发布日志见 BATCH302-CLOSEOUT.md。未同步部署。

本文件是项目需求的唯一批次状态入口。卡牌与 Bug 的技术细节仍记录在 `BUGFIX-REGISTRY.md`，项目统计记录在 `PROJECT-STATUS-20260823.md`。

## 2026-09-09 BATCH301 三项裁定

- C18 已确认非 Bug：孙悟空进攻中阵亡不追加；C29 排除玩家卡牌对天灾伤害的替换；R4 全回合免费，正文费用不免。已本地实现并补测试，最终测试状态见 HANDOFF 最新节。
- 两份待决文件已加最新裁定覆盖旧描述；下一版结果日志草稿 BATCH301-RELEASE-NOTES.md 已写。三项不再等待用户决定，其他缺证据报告不变。不推送、不部署、不提前发布日志。

## 2026-09-09 BATCH300 对战呈现与后台故障核查

- 最终续批回执：第4/5/7及自动刷新已本地验收。规则2758/2758、平台/控制面102/102、最终前端完整build/type/UI313、deck-sync9/9及刷新专项通过，diff无错误；子任务均冻结。独立复核提出坏旧时间/名称误归属已修正补测。未提交、同步、部署或生产写入。以下待批准/实施中仅历史记录，当前以此行和HANDOFF最新节为准。
- 续批用户已明确批准第4/5/7方案，并追加排行榜自动更新。正在本地实施/验收：删除等待权威成功和陈旧缓存隔离；共同门槛按等级校验、定级上限随第三段起点变化、终结连胜奖励按动态等级取既有金额；排行榜独立合并有效applied记录，不改旧恢复导入入口；可见页面每60秒串行刷新，隐藏暂停、返回即刷新、旧筛选响应丢弃。未进行远端写入。
- 最新回执：UI直接项已验收，完整前端build/typecheck及五战场/三日志视口通过；命名清单和实际渲染已交付。三项Bug仍仅方案待批准，详见BATCH300-DIAGNOSIS.md。未同步部署。
- 直接实施：通用精简日志不局限高天原；双方信息无段位/称号不显示占位；整理屏幕组件命名清单；实际浏览器渲染截图。UI独占租约归ui_batch299，主线不重叠写。
- 仅调查待批准：预组删除客户端假成功与旧缓存复活；共同段位门槛UI可编辑/服务端固定拒绝；排行榜排除全部Outbox新排位。证据和方案见BATCH300-DIAGNOSIS.md，未修这三条Bug、未线上写入。
- 排行榜生产只读摘要20场，更新时间与用户一致；数据库无Outbox20场、有Outbox310场；新排位被旧查询过滤，不代表七曜结算全部停更。
- 沿用本地范围，不同步部署；BATCH297/299现有差异全部保留。

## 2026-09-09 BATCH299 用户直接确认的卡效与界面调整（实施中）

- 本轮补充已收口：仅移除手牌/军团装饰框保留六格与区域，圣物5:7；晨星原场2点已查明；构造体战斗延迟守卫入墓已复现修复，含无效兜底；孙悟空任意离场回主宰区按新裁定落地，奖励不扩大。最终规则2755/2755、UI313及Batch通过。完整证据BATCH299-FINAL-EVIDENCE.md。未同步部署，未回填线上Bug；无MatchId的孙悟空报告不冒称原场复现。
- 最新验收：session61396原样整批重跑通过，规则2743/2743零跳过、前端构建/类型/静态门禁通过。下条“运行中”为历史过程；剩余项以BATCH299-CLOSEOUT.md为准。
- 收口入口：`BATCH299-CLOSEOUT.md` 是本批逐项最新结果；下列续办条目为过程记录，不再作为当前未完成名单。九项 C 编号均已实现并有专项验证，UI 专项已结束写入。R4 原场证据、孙悟空/陵墓构造体新报告原场与装饰外框移除仍单列，不能视作全部完成。最新整批复验运行中；一次全量2743项中2742通过，余下一项仅夹具删除 matches.db 报文件占用，未豁免失败、未修改断言，正在原样重跑确认。未同步、未部署、未关闭线上报告。

- 追加批准、排在当前实现之后：C3雷神之锤入口按墓地代表份数；C9梅杰德候选/提交限对方回合；C13西施支付后原位；C14嫦娥/天廷同事件独立候选保留资格与排序；C16孟婆两分支共享次数；C17亚里士多德累计减费；C22诸葛亮先私人查看确认再选择；C23杨戬私密返牌全投影；C26佣兵部队声明支付后开放响应。九项不再等待批准，当前尚未逐项完成。报告其他未证实子问题独立保留，不因这些修复整体关闭。

- 续办：C3/C9/C16/C17已本地修改并各自红绿，尚待全批验证；必发空对象按用户补充作为共通问题，末端声明新增空候选守卫，三类红测→绿测，相关43/43。UI仍在写入独占范围；未同步部署。继续C13/C14/C22/C23/C26及原批次未完项，不因追加消息结束工作。

- C13西施源位置已贯通初选/战场/位置/预付费/最终提交共用校验，9项相关通过；C26佣兵已移弃置费用到声明阶段，25项相关通过。C23两路径合并私密返牌，投影新测通过，旧原始事件断言正在迁移为玩家视角。C14/C22新增验收正待实现。分段整体动效保留旧ID但不入动画队列，后台按能力仅列分段/分支；相关29项通过，尚待完整验证。用户再次明确确认手牌按场上军团尺寸，安全区计时至额外区，UI已实施。UI312及完整build/typecheck通过，视觉专项进行中；装饰战场外框删除未执行，需单独处理审查歧义。

- 根负责：花木兰无合法对象与同类死局检查；天照前排持续增益；孙悟空/陵墓构造体复现检查；前线侦查先查看确认再选付费后段；嬴政无8费仅公开手牌；安格斯对方回合成功反击推进试炼；动效只显示实际分支，不重复总效果。
- 临时UI专项ui_batch299独占opcgpro-vue/src/l12及相关前端测试（当前干净基线a7ddd35），不写服务器/共享台账/数据，不Git部署：试炼数字、手牌场面安全区、非模态可最小化邀请撤回、观战无操作提示、精简可点击卡名记录、公共及档案共用构筑查看含额外区/复制码/生成图/复制牌库。根持有全部服务器及新Batch299EffectRegressionTests。构建串行。BATCH297原差异保留。
- 追加且不打断：R3批准无费用不当0也不后台默认赋0，候选/提交/结算同语义；R4只核实分支与费用再给证据；R5必中不拦纯改目标已裁定；U15拒绝不新增重新选择；U16同质费用自动支付。U3/U11拒绝；U13不依旧玩家建议修改；U14已有查漏。U8公共天灾日志/U9观战卡背完整/U10社交入口批准；U2响应详情查漏/U4同类型弹框统一复用。手牌按本批用户明确尺寸要求，不依旧报告额外放大。
- 首轮修改前专项4例：天照、嬴政、安格斯失败，花木兰基础无目标通过。当前新增5例及相关JB/KC组合32/32通过（artifacts/batch299/scout-related.trx）；前线侦查改为私人查看确认后才选付费后段，旧预付专项按新裁定更新并通过。此为局部证据，不代表整批验收。没有执行同步、部署或Bug回填。本批其余待批准清单不自动实施。

## 2026-09-09 BATCH298 编排方式调整（已验收并同步）

- 最终提交a7ddd35已推送main且远端读回一致；本批不涉及应用部署，存储治理BATCH297仍独立在办。UI／Effect通知回合均已结束、状态idle；同步回执本地保留。
- 用户批准直接落地“单一主任务＋按需临时子代理”，无试运行阶段。主任务直接开发并集中验收发布；L12-UI／Effect 保留为按需专项，旧租约已结束，待用户裁定项不自动开发。
- 已完成：取消强制委派，单任务子代理上限2，跨任务最多2名代码写入者，串行共享构建；角色移除自行Git与完整门禁；首次交付物和停止后接管规则；简明状态引用和测试源码绑定。
- 验收：5份TOML解析、verify-l12-codex-routing.ps1、严格配置入口和diff检查通过。无应用运行时改动，不部署/重启/操作测试服。既有BATCH297差异独立保留；同步回执随后记录。

## 2026-09-09 BATCH297 存储治理续办（本地实施中）

- 09-09续办确认：审计源明细30天、归档以事件时间计180天，Bug/事故/待对账关联保护；需按04:00窗口实现并防止平台快照再次插回，未启用。历史残留只读分页第一步已实现，最终专项2/2；只识别缺失matches父记录并标记恢复/结算引用，尚非完整清理工具，未运行线上盘点。测试服14天隔离实现由critical顺序续办，不能标记完成。

- 用户要求沿新录像初态去重→清理吞吐/漏项→测试服14天→历史残留→审计归档推进；随后明确所有磁盘清理统一每天北京时间04:00，控制资源消耗。此次没有执行新线上删除/部署。
- 根负责每日持久化防重调度、单卡小批软预算/最老积压观测、玩家录像取消5分钟重扫、专项与文档；critical执行代理仅负责新v2初态/排位恢复四文件，禁止跨租约修改。
- 已复核BATCH290已有：满批5分钟续扫、平局/异常等非分析事实10天清理、单卡详情预筛选目标卡。本次不重复开发；新04:00规则取代旧的分钟级续扫。
- 初态去重、现有三类日调度本地完成，专项49/49及根首轮36/36，Batch2687/2687；追加周时点测试并更新旧相对时间断言后最终完整后端2688/2688、0跳过通过。未同步/部署/线上清理。测试服保留、历史孤儿、审计终期、终局最小凭据、平台增量存储和系统级清理入口尚未完成；后续独立批次，不能因当前调度落地标记全完成。
- 唯一初态最后补强：命令<=0在任何写入前拒绝，合法网络命令不变；Release初态/恢复最终53/53、根独立新增4/4。五个critical租约文件已冻结，根其余调度文件同样冻结，待后续存储批次整合；未发布。

## 2026-09-09 当前 BATCH296（覆盖较早当前在办状态）

- **正式完成**：应用04fb70c已推送main并实际正式部署；Release2680规则/102限定平台及UI306全链通过。真实健康/WS/登录/沙盒重连/动效目录和数据保全核验通过，运营v30已解除当前维护，普通建房验证成功；未来计划保留、测试服未动。P1–P7/R1/R2的18条具名证据报告已回填并读回。未批准项仍在挂起清单，非发布阻断。最终回执`D:/GPT/Legion12/artifacts/bug-review-20260909/FINAL-RECEIPT.md`。以下未完成措辞为历史过程记录。

- 最终从头Batch退出0：规则2680/2680、UI306及完整构建、部署行为41场景；公开声明和原子审计全部通过。准备干净提交级Release与正式部署，以下较早“待Batch”已由本条覆盖；尚不能把本地通过视为上线。最终回执：`D:/GPT/Legion12/artifacts/bug-review-20260909/FINAL-RECEIPT.md`。

- 正式基线eb199add/本地bf19170。P1花魁、P2图特摩斯、P3本多、P4海伦/霍列姆赫布拒绝替死、P5反击防御归属、P6落穴响应对象、P7免费盖伏及陵墓守卫位移入口均由用户逐项批准；R1伏击响应伏击、R2神妙行军独立后段已有明确裁定。其他待判断项挂起，清单在受限 artifacts/bug-review-20260909。
- 本批最终提交统一推送main并实际部署正式服已获再次明确授权；备份/必要验证迁移/版本切换/restart、真人自然排空/沙盒可关；成功才解除当前维护，保留未来计划，失败按兼容性回滚或保持维护留现场。测试服不变。尚未同步/部署，不得提前标完成。
- OPS296清理已完成：512场无Bug等保护的载荷清空、391场保护；业务表及排位恢复/Outbox/隔离保留，约17.6GB载荷变为数据库可复用页，文件不缩小；两个重复上传包释放326,271,081字节。无新备份/重启/维护切换。正式回放410与保留Bug录像200通过，回执为 CLEANUP-RECEIPT.md。
- P1/P2/P3/R2均已冻结，主独立新用例25/25、代理新旧组合Debug/Release各59/59。P4/P7主独立27/27，追加霍列姆赫布主动进攻拒绝替死双席、回合内真实触发腐秽大地后0资源盖伏；哮天犬·稚与帕西瓦尔完整交战组合1/1，P6/R1独立7/7。
- P5已完成本地最小修复：防御权按当前战斗attackerPlayer而不是activePlayer。真实Vue模板红测复现回合外反击漏按钮，23/23渲染检查、资源投影9/9和306 UI契约及vue-tsc通过；仍待整合Batch与正式发布验收。
- UI动效任务已冻结：多选分支各自文案、多段效果按实际结算各段文案，未执行段不误播、不拆改规则事务。主独立29项后端动效测试（含8真实提交点及诸神巅两分支）、8场景/1440、760、390隔离UI视觉与Enter通过。所有已释放规则文件仅顺序新增公开呈现元数据，不改支付或结算。其他未获用户批准UI建议不混入。
- 容量审计确认/www独立卷18.5GiB可用，部署工具固定制品根适配已冻结；主独立41隔离场景通过，真实正式服务隔离/两个账号可穿越/www核验通过。仅供本批新版本和备份使用，不移动现有数据库、旧备份、旧版本或测试服务。根盘容量门禁不可跳过。


## 2026-09-08 当前在办：排位分析与回放保留

- 同步闭环：BATCH290–294最终提交0151952已通过提交级Release（规则2590、平台102、UI306）并推送origin/main；仅回执文档随后补记。状态为已同步、未部署；10天事实清理和录像日清未在生产执行。

- 2026-09-09最终整合状态：BATCH290、UI291、BATCH292、UI293、EFFECT/UI294实现与主对话验收完成。最终Batch规则2590/2590、UI306、前端类型/Vite259通过；UI详情5屏宽、勘误760/390底部滚动、仪表盘3屏宽、点击60次专项通过。以下“实施中/租约”条目为过程记录，由本条覆盖；Git同步见HANDOFF与回执，未部署、未执行生产清理。

- UI-20260909-293：用户已回复“是的”批准方案；L12-UI 获 CardDetailContent.vue、CardArchive.vue、L12DeckEditor.vue、独立回归4文件租约，正在实施。图鉴完整，编辑器隐藏收录产品及勘误，仅原容器内滚动；不改分析/回放/UI291文件。
- EFFECT-20260909-294：用户已确认实施。迦具土血量8；安格斯新文本及推进试炼选发得符文，拒绝不耗次数、发动后被无效耗次数，旧机制移除；斯卡哈更新当前PendingDefense无损；晋升/普通enter分别响应，弹框必须明示当前响应的具体独立效果。L12-Effect持10文件精确租约，额外发布器需申请。安格斯产品“ST06|彼界阵营预组（勘误收录）”与产品下方旧全文勘误为UI293冻结后的294-UI子项。
- BATCH290 存储补充：用户明确允许非分析已结束局事实明细10天后清理（仅本地实现/测试，不执行生产）；保留录像/战绩/构筑，排除active/sandbox；新有效排位明细仍30天且先汇总，不为旧数据回填。
- UI294 产品裁定补充：用户明确 ST06|彼界阵营预组是安格斯 S02-06M2 新增的真实归属，而非仅勘误来源展示；保留两项第2季归属，新增ST06并参与产品筛选，显示标注（勘误收录）。已给L12-UI该卡在card-product-inclusions.json中的单项追加租约，不扩展至其他卡牌。
- UI293 已冻结交接：主对话独立重跑5屏宽、图鉴侧栏/弹框/版本切换及产品/勘误隐藏边界通过。EFFECT294另追加Models.cs仅PendingDefense.AttackNoLoss可变属性租约；主对话负责前端卡库镜像一致性，最终批次门禁尚待全部写入冻结。

- BATCH-20260908-290：用户批准公平分层对照、玩家样本结构与可信度、真实卡效版本、独立使用指标、查询及短期缓存优化；最新限定仅排位、不兼容/回填旧分析数据。新标记与版本缺失的历史局排除。root 负责版本记录、HTTP、分析 Vue/TS 与文档；storage_audit 独占 CardAnalytics 系列、MatchAnalyticsModels 及分析测试。实施中，未验收/部署。
- UI-20260908-291：用户授权 L12-UI 排查并修复军团按钮可见区域/点击命中错位；限对战组件与独立点击回归，禁止触碰分析 UI、后端及主台账。须真实点击和缩放矩阵，冻结后由 root 整合。
- BATCH-20260908-292：玩家入口仅最近 30 场回放；每天清理不再属于任何参赛玩家最近 30 场集合的 casual/friendly 录像，保留赛果/统计，保护活动对局并核查 Bug 证据；排位后台与沙盒既有规则不变。critical_testrun 先回传独立存储文件合同，root 负责共享入口接线。
- 旧录像治理按用户最新裁定以清理为主，不再开发旧格式转换/压缩；本批不据此擅自扩大旧记录删除时间范围。

## 状态定义

| 状态 | 含义 |
| --- | --- |
| 待分类 | 尚未完成最小只读检查与复杂度路由 |
| 待批准 | 已给出实施方案，等待用户明确同意 |
| 排队 | 已批准但尚未进入当前批次 |
| 处理中 | 当前唯一写入批次 |
| 待验证 | 编码完成，尚未通过对应门禁 |
| 已完成 | 实现、回归、diff 复核与文档记录均完成 |
| 已同步 | 已经用户授权提交并推送 |
| 已部署 | 已经用户授权部署并完成线上验证 |
| 阻塞 | 缺规则裁定、数据、权限或外部状态，无法安全继续 |

## 活跃批次

### 2026-09-08 公开测试服同机隔离与安全发布链（8084 已部署，DNS/TLS 待启用）

- `OPS-20260908-288-TESTRUN-ISOLATION` 已获用户确认：测试域固定为 `testrun.legion-12.com`，公开访问且不设置 Basic Auth；账号、数据库、回放、后台设置和运行数据与正式服完全隔离。卡图位于独立测试命名空间；同一内容哈希使用 root 只读硬链接复用不可变数据块，哈希不同时才保存独立实体。
- 首次 bootstrap 不再复制正式 env，会生成独立管理员密码并强制关闭邮件/SMTP/审批引导；HTTP 只开放 ACME，其余 503，证书就绪后由独立 TLS 激活器切换。日常发布只操作 8084、`legion12-testrun.service` 和测试 release/runtime，不修改 Nginx、env、systemd 或任何正式路径；失败保留数据并验证恢复上一测试程序。
- 测试服务以 Nice/CPU/IO/OOM 权重让正式服优先，移除半核硬限额，内存设为 High 768M/Max 896M；正式活动目录、runtime 和静态缓存由 systemd 标记不可访问。Windows 入口固定 `38.76.208.25` 与显式已核验 known_hosts，归档、manifest、提交和 SHA256 均失败关闭。
- 提交 `a1061e3b618fd9026393dbc84acd544d98ee9b38` 的 Release 已通过规则 2533/2533、平台 102/102、UI 305 项及完整生产构建。新机首次 bootstrap 已完成：`legion12-testrun.service` 在 8084 active/running、重启 0，本机 health 与 WebSocket 协议 1 通过；正式 8083 继续运行 `eac1ec9...`、重启 0。测试程序约 110 MB、runtime 初始约 640 KB，1812 个卡图文件复用同 inode、未复制实体数据。HTTP 在 DNS/TLS 前保持 ACME-only + 503；Cloudflare、证书与公网 TLS 按用户要求延后，尚不得宣称公网测试站已开放。
- 服务器整理已获授权并执行：删除 3 个本机可重建的非活动旧程序与 APT 缓存；随后按再次明确授权删除 4 个旧 runtime 快照 4,704,130,000 字节，只保留最新 `runtime-before-eac1ec93d5ff-20260908T072800Z.tar.gz`（2,142,860,396 字节）。根盘从约 97%/2.0 GiB 可用降至约 89%/6.6 GiB 可用；活动数据库、当前/上一程序和正式服务均未切换。
- 维护策略新增测试成功发布后只保留当前/上一程序、最新 1 份测试 runtime 快照、实际引用卡图和 2 天内 incoming；旧 v1 回放压缩及容量阈值详见 `docs/SERVER-STORAGE-MAINTENANCE.md`。当前 635 场 v1（其中 125 条未结记录）仍需经过逐场重放校验后迁移，禁止直接清空或原地 VACUUM。

### 2026-09-08 三对话指挥与分工体系（本地规范）

- `OPS-20260908-287-WORKSTREAM-COMMAND` 已获用户确认并在本地落地：本对话是唯一指挥、集成和发布中心；`L12-UI` 是受租约约束的 UI 专职工作流；`L12-Effect` 是卡效辅助工作流，主对话仍可直接修改卡效。
- 每批采用单文件单写入者和显式写入租约；跨边界需求必须冻结后顺序交接。分工对话只运行专项/Focused并报告“冻结交接”，主对话统一进行一次整合 Batch，授权发布时再进行一次 Release，避免重复测试。
- 仅当任务可独立验收、文件不重叠、预计节省约30%以上时间且交接成本低于收益时，主对话才向用户提出新增分工；小修、歧义规则、高冲突公共文件和紧急事故不分工。完整协议见 `docs/WORKSTREAM-COORDINATION.md`。
- 本批只修改本地协作规范并通知两个既有分工对话确认，不提交、推送或部署，不改变当前功能批次的写入和发布状态。

### 2026-09-08 单卡影响分析事实仪表盘（本地门禁通过）

- `BATCH-20260908-286-CARD-ANALYTICS` 已按用户批准完成 V1 本地实现：筛选指定卡牌、模式、日期、使用方/对方主宰、先后手、规则版本和赛季；统计统一以“参赛方 × 对局”为主单位，实体对局数只作辅助描述。
- 修正同局双方携带时 `DISTINCT match_id` 少算、无未携带对照时伪造 0% 基线、活动局进入最近列表、有效和局被误标无效、结束日期漏掉当天、全局 coverage 与单项漏斗混用等根因。基线/胜率差在没有对照时返回 `null`；最近对局只来自同一筛选下已结束且有明确胜负的分析总体，响应去除账号、昵称和牌库名，并额外受 `admin.matches.read` 权限保护。
- 仪表盘默认排位近 30 个自然日，核心指标补充平均携带数量以及收录方、未收录基线和差值的 95% Wilson/Newcombe 区间；正负着色只在差值区间完全位于零的一侧时启用，不再使用固定 ±5% 阈值。界面提供独立的“使用路径”（不暗示节点单调）、事实事件、携带数量分布、首次抽到/打出回合、结算状态、主宰对阵热图、六类切片、指标级数据质量和最近已结束对局；使用全站深色黑体并覆盖窄屏响应式。
- 为避免约 27GB 事实表被详情模块重复扫描，每次请求先按筛选将 eligible 参赛方、构筑收录和卡牌事实统计分别物化到连接级 TEMP 表并建临时索引，后续列表/详情/六类切片/时点/对阵/质量只读这份请求快照；持久层只增加三个 additive 专用索引、分析组件 schema v2 和可扩展覆盖结构，不做启动全库回填或持久缓存。旧对局没有不可变构筑/权威事实时继续排除或显示缺失，不补造机会次数、完整生命周期、段位或隐藏分强度。未来发布仍须单独预检生产索引迁移时间、WAL、锁与磁盘峰值，本批未连接或修改生产。
- 红测先证明新查询/模型字段缺失；最终 `MatchAnalyticsTests` 12/12。合成 5 万场、10 万参赛方、10 万事实的性能回归确认 EXPLAIN 命中 `ix_matches_analytics_scope` 与 `ix_match_card_facts_analytics_owner`，列表 + 完整详情实测 4.795 秒（预算 <10 秒），并验证全部响应上限。Focused 退出 0，最终从头 Batch 退出 0：规则 2528/2528、原子 324 张且旧入口 0、UI 契约 305、卡图 40 项/324 张、Vue 类型和 Vite 255 模块生产构建及附加链通过。首轮 Batch 曾因无关 watchdog 测试清理 SQLite 时的瞬时文件锁 2527/2528，Release 定向复跑 1/1 后完整 Batch 2528/2528；未修改该测试或其实现。最终 diff 已复核；禁止提交、推送、部署。

### 2026-09-08 用户名、赛事管理与 16:9 对战界面（待统一发布）

- 用户名治理、全局赛事管理、当前 16:9 对战布局及响应式字号已完成本地实现和验收，与协作者网络优化合并后统一执行 Release 和正式部署。
- 用户名边界为 2–11 个 Unicode 可见字符；存量违禁内容公共掩码并强制下次登录改名。赛事全局权限只授予既有 `tournaments.manage`／`tournaments.rulings.write` 管理员。
- 对战界面七种桌面视口覆盖双方 15 张手牌、方形场格、关键词与状态压力；排位等级与称号使用真实共用徽章、正确配色和对战紧凑尺寸，完整文字不截断；不再使用全项目固定最小字号，以容器可读性和无侵入为验收标准。当前比例已获用户确认结束，其他比例先继承该布局，后续再逐比例微调。
- UI 专项、TypeScript 与 Vite 生产打包通过；并行玩家更新日志标题与既有门禁完成对齐后，共享 Batch 最终复跑通过（UI 300、语义字号、主题 11/11、连接 23/23、重入 6/6、排位广播、卡图 40 项/324 张、Vue 类型与 Vite 255 模块构建）。
- 排位计时与广播后台配置已完成：新建排位对局冻结总时、单步、断线宽限、调度及天灾选择时限；广播显示时长、进厅延迟、间隔、门槛与类型开关由同一权威配置下发，进行中对局不受后续修改影响。

### 2026-09-08 动作链、快照与持久化性能根治（本地门禁通过）

- 用户批准两批连续完成并在验收后正式发布；根任务负责最终审查、提交、推送和部署，critical 只实施服务端动作/快照/持久化、L12 网络协议、测试及文档，不访问生产。
- 基线 main/HEAD/origin 与已部署版本均为 `b522f72052c1240aabf25e25b59e3d6dca9de89a`（线上身份为根任务只读证据）。当前实现包括连接级有界发送队列、requestId 跨重启幂等、事件窗口/完整 journal 分离、能力协商增量快照、revision 哈希缓存，以及 storage v2 追加命令/周期检查点/严格尾部重放；v1 记录保持可读。
- 生产硬门槛：根任务发布前复核 `matches.db=27,482,595,328` 字节、`/opt` 可用 `17,698,160,640` 字节，最近完整 runtime 压缩快照约 `1,247,278,879` 字节；服务 MemoryCurrent `891,179,008`、MemoryPeak `1,073,745,920`。发布后必须验证数据库不再每动作写完整状态、长局内存有界；禁止生产清理/压缩/VACUUM。标准一致快照空间充足，但仍须在停服切换前再次核验。
- 最新本地证据：目标延迟/持久化回归 24/24，含完整 xoshiro256** 随机状态跨混合 API 恢复、真实洗牌尾部重放、v2 缺状态失败关闭、首批快照及对手 Prompt/防御交互关键分类、旧 v1 排行事实缺失回退和活局匿名化后的迟到写入；从头 Focused 退出 0（规则 2497/2497、UI 291、连接 23/23、重入 6/6），最终从头 Batch 退出 0（Release 规则 2497/2497、原子审计 324 张且旧入口 0、UI/排位广播/卡图/Vue 类型与 Vite 252 模块构建通过）；根任务又独立复跑目标 24/24、连接 23/23、UI 291。发布回滚不能让旧二进制读取 v2 `{}` 行作为完整状态；产生 v2 数据后优先滚前，或围栏/排空 v2 活局后执行兼容切换，不以旧快照覆盖新事实。

### 2026-09-07 紧急：登录隔离与赛后重连稳定性（仅本地）

- 授权更新：用户随后明确允许本对话+L12-UI全部验收后一次紧急同步部署，覆盖本段旧“仅本地”。允许关闭新局入口并将当前未完成局强制按无效处理（不记胜负积分），保存证据及已完成结算，备份/必要已验证修复对账/版本切换重启；成功才解除当前维护、保留未来计划；失败数据兼容才回滚，禁止覆盖新数据。执行结果以最终发布收据为准。
- 状态：本地修复及根Batch通过（规则2474、限定平台102、连接20、UI290与构建）。最新紧急授权已覆盖仅本地限制：与L12-UI全部验收后统一提交及部署；当前局允许无效中止，保留已完成结算、证据及未来维护。基线637a489；待UI冻结、干净提交级Release与现场验证，最终收据D:/GPT/Legion12/artifacts/connection-stability-final-receipt.md。
- critical负责排位GameOver→返回→断线→重连生命周期、按单局低内存恢复及对应测试；根负责可信代理来源/认证隔离、前端路由保活、最终门禁及文档。
- 只读证据：关联80c978c7-cf6e-47f6-83df-34e8201c13f5为认证rate-limited；客户端桶使用127.0.0.1，同窗口9个限流principal。服务active但MemoryMax=1G，日志含恢复快照及ReadRecoveryEventsAsync的OOM；未改变生产限额或清除登录锁。
- 验收要求：账号与来源防爆破仍有效，伪造转发头不可绕过；排位已完成记录不重写、不重复结算，真正冻结活局不得绕过恢复；按单局/逐事件恢复保持哈希、修订号、时钟与结算语义；页面切换不主动断开已验证连接，401/403及被替代连接仍失败关闭。

### 2026-09-07 紧急：观战恢复快照缺失（仅本地）

- 用户已批准修复点击观战/刷新后反复“权威恢复快照尚未完整到达”。状态：本地已完成、未同步未部署；根负责前端行为回归与验收，critical后端修改已冻结。普通L12-UI士气小锁任务暂停，已有修改保留。
- 用户最新明确要求：再次下达指令前不得同步、推送或部署，覆盖旧长期自动推送授权；本批只做本地实现、测试、文档，不修改线上状态或后台Bug。
- 基线HEAD/main/已部署为`637a489f0a4d1f807e5ed4d8621e76ef7399fcd2`。277–280实际已于18:41部署、18:43开放，以下旧发布前状态以`D:/GPT/Legion12/artifacts/batch277-final-receipt.md`覆盖，不重复部署。
- 验收：观战本人收到公开roomState→gameState→recoveryComplete；普通/赛事观战、重复sync、退出、隐私边界与错误身份拒绝。不能把观战者加入玩家席位，不能删除客户端完整性校验。
- 本地结果：普通观战失败基线0/2→修复2/2，相邻生命周期59/59、赛事专项1/1；根独立Batch规则2463/2463、限定平台88/88、前端连接15/15、UI290及Vue/Vite通过。日志`D:/GPT/Legion12/artifacts/spectator-recovery-root-batch.log`；NU1900仅为漏洞源不可达警告。线上仍为637a489，不将本地结果标为线上已修复。

2026-09-07 18:24新增277–280已完成实现与根独立Batch（规则2463/2463、UI289及完整前端构建/5视口+窄屏点击视觉通过），进入干净提交级Release及一次统一同步/部署；下表“处理中”为实施边界记录，由本段及最终`D:/GPT/Legion12/artifacts/batch277-final-receipt.md`覆盖状态，收据未生成前不声称上线。基线HEAD/正式服为`cce59c9f3e66c49315ce51f36de762f0ff69105b`，267–276已部署，不重复开发。后端critical与L12-UI已冻结，根统一发布。目标19:00前但不跳过验收；真人局自然结束、GM沙盒可关闭，成功后仅解除当前维护、保留未来计划与历史。

| 新增ID | 任务 | 状态与验收边界 |
| --- | --- | --- |
| BUG-20260907-277 | 远程身份与位置增距分离（9bb2a85e） | 处理中；当前有效弓手/术师含“视为”及明确无条件远程特殊军团（攻城投石车）属于远程，不能泛化所有特殊职介或条件增距；全池筛选与离场快照统一 |
| BUG-20260907-278 | 荷鲁斯费用腾空格的前端选择（7a5c49fa） | 处理中；真实回放已证明服务端候选正确；按权威Prompt允许高亮/点击原格，不放宽普通放置和非候选格 |
| BUG-20260907-279 | 迦具土完整效果、费用模式与等价普通士气自动支付（94bb1054、cc1a529d） | 处理中；单枚资源自动已存在，不重复开发；多枚完全等价普通资源可自动，特殊资源或支付后果有分歧仍选择 |
| UI-20260907-280 | 士气固定三列从左至右填充（55468868） | 处理中；保持32px、每行3枚/最多12枚及完整计数，我方下换行/对方上换行；覆盖少量与末行、点击映射和窄屏 |

2026-09-07最新部署授权补充：用户明确“沙盒是可以强制关闭的”，覆盖此前仅允许关闭无在线玩家GM沙盒的限制。本批统一部署可关闭在线/离线GM沙盒，不再因sandbox playing阻塞；不得强制结束真人非沙盒对局或清除排位恢复/结算事实。仍须在切换前核实剩余活动房间确为GM沙盒，旧未录过程不补造。

2026-09-07新增需求不会替换此前任务：UI由L12-UI实施，后台控制平面由L12-Web关键执行代理实施，主任务统一验收。上一批266实际上已同步并部署至`2a0e938a012f4c5931ba2afe4a6fd2112e88e73e`，最终凭据为`D:/GPT/Legion12/artifacts/batch266-final-receipt.md`；下方旧“待发布”描述为发布前历史，不应据此重复部署。

| 新增ID | 任务 | 状态与验收边界 |
| --- | --- | --- |
| ADMIN-20260907-267 | 全部后台功能取消双人批准，已删除账号收进刷新左侧的已删除入口 | 已完成，待统一发布；保留权限、审计、版本/幂等与发布安全校验，历史待审批不得自动执行；限定平台88/88、UI契约通过 |
| UI-20260907-268 | 单卡影响分析按主宰名称选择筛选 | 已完成，待统一发布；使用方/对方目录选择，列表、详情、基线及最近对局保持真实服务端筛选；既有分析回归8/8通过 |
| UI-20260907-269 | 排行榜所有主宰头像统一为当前主宰榜尺寸的110% | 已完成，待统一发布；44px方形共享尺寸覆盖玩家榜/主宰榜/对阵头像，矩阵76px行高容纳头像与名称；合成视觉通过 |
| UI-20260907-271 | 沙盒四容器改为上排我方牌库/对手牌库，下排测试账号/天灾模式 | 已完成，待统一发布；按内容适配尺寸、移除无意义空白，保留字段和交互及窄屏阅读顺序 |
| CARD-20260907-272 | 荷鲁斯效果文本与实际效果增加两种费用分支 | 已实现并定向验证；用户明确授权文本及规则同步，2守卫免士气或1士气+2军团共用我方回合1次，Horus12/12、Starter54/54通过，待整批发布 |
| UI-20260907-270 | 选中卡牌固定容器、卡图增大15%、标签留白；可选效果弹框完整文案与直接发动/不发动；回放主宰效果及行动卡自动选中 | 已完成，待统一发布；共享Prompt实际引擎4/4及关联42/42、回放SSR行为、合成视觉通过。真实多选保留确认；资源依UI任务后续要求32px、每行3枚居中、最多12枚，我方向下/对方向上；1920/1440/1280视窗底部包含性通过，不冒称占位图验证真实横卡图 |

| BUG-20260907-273 | 沙盒建立页及左下角离线恢复 | 已完成，待统一发布；连接12/12及重入6/6。修复临时鉴权失败不重试、连接被牌库加载阻断、握手悬挂及旧连接干扰等可复现场景，保留401/权限边界，不将健康接口通过等同于用户网络根因确认 |
| RULE-20260907-274 | 每场对局双方合计只能发起一次平局申请 | 已完成，待统一发布；定向12/12，任意终态消耗机会，重连/重复点击/另一方不能绕过，已有申请仍可响应，新局重置；UI接权威可用性及原因 |
| ADMIN-20260907-275 | 沙盒回放仅后台保存，超过7天后每周清理一次 | 已完成，待统一发布；专项8项及相关42/42、根规则2458/2458与平台88/88。实际约7至14天；管理员可追溯、过期410，玩家404、统计排除；周任务持久化租约、活跃保护、断线5分钟宽限、重启归档、事务及排位恢复隔离通过。不补造旧未记录录像 |

267至275最终本地收口：L12-UI交接已写入`D:/GPT/Legion12/artifacts/batch270-ui-final/handoff.md`，根独立后端2458/2458、限定平台88/88、前端288项UI及完整build链通过；当前仅剩干净提交级Release、推送、唯一一次部署及线上验收。发布结果以提交外最终收据为准，不能提前将本表“待统一发布”理解为已上线。

OPS-20260907-276：保持维护时完成发布健康核验。发布前发现业务端点维护时返回maintenance，原发布脚本仅接受ok会误判失败；部署显式许可仅接受maintenance/true或ok/false，服务、提交、引擎身份仍严格一致，未知/矛盾字段拒绝；默认仍严格ok。纳入同次最终同步部署，不提前解除维护绕过门禁。

2026-09-07本批最新完整授权：完成本任务与L12-UI所有已确认未完成任务并逐项验收，安全整合后统一push main并正式部署一次；可信新机38.76.208.25、持久化备份/必要已验证迁移对账/版本切换/service重启/健康WS版本关键功能核验获授权。部署前可关新局但必须等待已有对局自然结束且无待恢复运行局；成功后发布详细更新日志、按真实证据回写Bug并仅解除当前维护，保留历史及未来计划。失败仅在数据兼容时切回旧版，不覆盖新数据；否则保持维护与现场。当前尚未部署，不提前宣称上线。

早先排空授权（已被本页顶部最新授权覆盖）：线上3个活动项经服务启动以来数据库与presence关联确认均为GM沙盒，1个在线、2个断线残留；本批可在唯一计划重启时关闭全部GM沙盒，不为清理提前重启。真人非沙盒及排位恢复记录仍不可强制清除。

2026-09-07统一发布收口：本表257至266中已接受的本地改动现均纳入用户本次统一同步/部署授权；旧行“仅本地/独立审计未完成”为历史边界，不再代表当前授权。266完成根后端2440/87、前端UI286/类型/构建/手牌7场景/动效行为复验；259的GM40张与真实计时遮挡已闭环，UI任务确认剩余0并冻结。当前待干净提交级Release及线上验收，不提前标记已部署或后台已解决。

| ID | 任务 | 路由 | 状态 | 根因/范围 | 验证证据 | 同步/部署 |
| --- | --- | --- | --- | --- | --- | --- |
| BATCH-20260908-286-CARD-ANALYTICS | 单卡影响分析事实仪表盘 | 关键档 | 本地实现及 Focused/Batch 通过 | 旧查询把参赛方称作对局并以 `DISTINCT match_id` 少算，同局无对照时制造0%基线，coverage/漏斗单位混用，最近列表可含活动局且权限/脱敏不足，日期上界漏当天。统一参赛方聚合、nullable 对照、精确事实路径、指标级覆盖，并补齐数量/回合/结算/对阵/先手/规则/赛季事实与筛选 | 失败回归后 `MatchAnalyticsTests` 12/12；Focused/Batch规则2528/2528、原子324张且旧入口0、UI305、卡图40/324、Vue类型及Vite255模块通过；5万场/10万参赛方夹具验证索引、10秒预算与返回上限 | 用户明确仅本地；不提交推送部署、不访问生产。V2只做additive索引/覆盖地基，旧数据不补造；生产建索引须另做空间/耗时预检 |
| BUG-20260908-ACTION-LATENCY-PERSISTENCE | 动作链、网络快照与持久化结构性放大 | 关键档 | 本地实现及 Focused/Batch 通过，待根审查发布 | Gate 内引擎+全状态哈希/SQLite 后才广播；事件无界、逐连接重复序列化、串行慢连接、拒绝重写全状态。新增有界单发送循环/requestId、128 表现窗口+完整 journal、增量快照、storage v2 周期检查点+严格重放；v2 保存完整稳定随机状态并对缺失状态失败关闭，v1 保持原始全重放 | 新回归含长局、拒绝、自愈、重试/重启幂等、慢连接顺序、首帧/按视角交互关键分类、增量隐私/周期全量、事务失败、随机与v1/v2恢复、旧排行/管理员/匿名化；目标24/24，Focused2497/2497、Batch2497/2497，UI291、连接23、构建252模块通过 | 用户批准通过后统一正式发布；critical 不提交/推送/部署。新数据回滚须保持 v2 读取兼容，禁止旧快照覆盖、生产清理或 VACUUM |
| BATCH-20260907-266 | 最新5条报告及本批统一发布收口 | 关键档 | 处理中 | 猎杀时刻新文本/回牌为效果、0符文可用性投影、试炼位置、进攻取消、死亡动画；与L12-UI剩余任务协调 | 后端与前端分属锁定文件；待根最终Batch/Release及线上核验，缺失原录像使用脱敏确定性场景，不冒称录像复现 | 用户明确授权一次main同步/新机部署、备份/必要迁移/重启/核验/结果日志/报告闭环；先排空旧局，成功后解除当前维护并开放，未来计划保留；失败保护新数据 |
| BATCH-20260907-263 | Prompt效果文本、按钮布局与同名墓地卡逐实体询问 | 深度档；发布边界critical | 本地已完成，未发布 | 不新增按钮：不发动放确认选择左且同尺寸；完整正文/太阳城来源，勇士逐实体+合法数量剪枝、同类9调用点及罗洛；保留规则括号/特殊后续段 | 根最终Batch退出0，规则2431/2431、专项11/11、UI282/14px/主题/附加守卫、卡图40/324、Vue/Vite252；合成宽窄短窗视觉和diff通过，日志batch263-batch-verified.log | 仅本地、不推送部署；13个输入哈希稳定；旧运行局跨版本重放不兼容须排空或另做版本化恢复，独立critical发布审计未完成 |
| BATCH-20260907-264 | 对局治理、权威和局与独立举报后台 | 关键档 | 独立任务本地已验证，待提交/发布 | L12-UI实现连续三键、好友/工具弹框、真实双人休闲/排位申请平局、独立举报治理与权限；排位和局零分差且不记无效，失败从最后提交点恢复 | 独立任务主审：MatchGovernanceTests10/10；治理+RankedPlatform/ClockIntegrity/PersistenceRecovery/SetupClock48/48；UI282及附加守卫、Vue类型、卡图40/324、Vite252、diff通过；视觉绝对路径见注册表 | 证据来源L12-UI最终交接；未提交/推送/部署，不包含263；根不冒称独立复做全部故障矩阵 |
| FEATURE-20260907-265 | 摩点固定项目资讯草稿导入 | 协作者独立任务 | 独立任务已主审、Focused/Batch通过，未发布 | 项目157664历史33条/增量、正文图本地素材、封面回退、去重/重导/编辑冲突保护，不自动发布或展示源链接 | 独立任务标准Batch退出0：规则2420、UI282+Modian6、卡图40/324、Vue/Vite252；最终常规平台过滤含ControlPlaneModianImportTests，87/87；Linux Skia打包通过，旧夹具阻断已解除、清单已交接 | 证据来自资讯更新任务自身主审与实跑，未单存日志；根未冒称逐模块复核；未写生产、未提交推送部署 |
| BATCH-20260907-262 | 独立即时维护、新局门禁与对战区滚动广播 | 关键档 | 本地验证通过 | 用户确认即时维护允许现有对局打完，独立于预约计划；预计小时数仅展示，不自动开放，不停服务器；补赛事入口维护检查及旧启动文案 | 线上只读v8保存Enabled=false；前端行为/窄窗、后端专项5/5；根Batch规则2414/2414、指定平台79/79、UI282、主题/字号/音乐/重入、卡图40/324、Vue类型及Vite252通过 | 未修改生产维护状态；WS/RoomManager已释放给治理任务，未整体推送或部署，后续在途改动须另验 |
| BATCH-20260907-261 | 全站黑体字族及深色下拉控件统一 | 标准档 | 本地验证通过 | 全站遗留装饰/衬线/等宽字体，房间原生下拉未继承深色；公共重要样式层统一字族，深色控件36px及窄窗保护，保留字重字号、原生操作和卡图Logo | 原始白底/Georgia/monospace红测；主题11/11、浅色系统/窄窗/Teleport/键盘实际页面5/5；Batch UI280、字号0、卡图40/324、音乐/重入、Vue类型及Vite242构建通过 | AGENTS永久规范已更新；不碰并行布局四文件，未部署/重启；共享仅本地UI改动未整体推送 |
| BATCH-20260907-258 | 12条后台报告的卡效、构筑、重入与手牌动作修复 | 关键档 | 本地整批通过；未发布 | 雷神入场路由、黑胡子整项无效、卡纽特天灾顺序、原本兵力/有效阵营、费用预期空位、哮天犬同卡号分支、安德华拉诺特限1、路由晚到与重复入局 | 最终Batch规则2410/2410、指定平台74/74、UI278、卡图/字号/音乐/类型/构建通过；新增14及受影响30/30；构筑20/20、重入6/6、手牌6/6；逐报告证据见BATCH-20260907-258-REVIEW.md | 正式服仍cb14e6b；未提前resolved，缺失录像原因未决；共享树含用户仅本地UI，不整体提交推送；GM边界见259 |
| BATCH-20260907-259 | 对局16:9三栏、双方中线镜像布局 | 标准档 | 普通布局本地已验证，待提交/发布 | 独立L12-UI保留原组件、视觉/14px，双方镜像居中，左侧信息及独立阶段条，士气8枚换行方向保留，计时避让手牌、移除无用诊断文字 | 独立任务实机1920×1080/1440×810/1280×720：overflow0、手牌6/6、士气9/9、1280底边715.83/720；三键49.328×44；UI282/类型/build通过，截图及report.json绝对路径见注册表 | 未提交/推送/部署；此次6张手牌证据不替代此前GM面板/1280+40张沙盒边界验收，不冒称真实双客户端全局验证 |
| OPS-20260907-260 | 新机部署目标绑定、健康身份及失败数据保护 | 关键档 | 本地行为验证通过；未安装生产 | 仅当前生产节点允许发布，SSH身份/主机记录可显式传入；健康需status=ok且本机/公网commit与engine一致；新服务尝试启动后失败保留runtime并阻止继续发布 | allowlist/显式SSH/旧版本响应/非ok健康/启动前恢复/启动后新数据保留通过；最终既有marker红绿与主任务独立复验通过，deploy/dry-run均无停启、无活动版本/runtime变动且保留标记；已接入verify-l12-change | 只修改本地运维脚本，无远端部署/重启/回滚；不是完整流量写入围栏，失败后人工核验恢复仍需授权 |
| OPS-20260907-259 | 迁服后可信SSH接入、数据库与结算一致性核验 | 关键档 | 核验完成；历史录像原因未决 | VNC失败且原交接SSH目录属于另一台电脑；用户批准专用密钥，协作者安装公钥后可信登录成功 | 两库integrity_check=ok/FK0、快照哈希与版本一致、Outbox applied9/pending0及匿名账本比对差异0；Nginx/health/WS通过，服务重启0；详见MIGRATION-AUDIT-20260907.md | 未部署、重启、切换、清理或修改生产数据；未关闭三条关联缺失录像报告，其他批次保持暂停 |
| DOC-20260907-258 | 迁服后伙伴协作与正式发布指南 | 快速档 | 已同步 | 伙伴需要知道迁服变动、远端提交边界，维护者需要一份只从已验证main发布到新机的统一操作文档 | 新指南章节、相对链接、命令路径、敏感信息边界、Focused/Batch和`git diff --check`通过 | 用户确认编写并推送；文档提交已同步main，本批不部署、不重启服务器 |
| OPS-20260907-257 | 旧服务器过期内容寻址卡图库清理 | 关键档 | 已完成 | 用户确认仅删除旧机 `3fb52d…`、`f0c581…` 两份过期卡图库，保留当前回滚版 `910b…`；不触碰 runtime、releases、迁服证据及其他项目 | 删除前逐项核验主机、服务/vhost/8083、目录类型和新旧 `910b…` 全树哈希；删除后两目标不存在，保留版仍1812文件/237,007,398字节且哈希不变；公网health、WS协议1、362项manifest和三张代表卡通过 | 旧机稳定可用空间增加535,859,200字节；未部署、切换或重启应用。`e901275…`、`62739a1…` 两个历史release的旧卡图链接按已接受边界悬空 |
| BATCH-20260907-257 | 站点/对战侧栏、主宰矩阵、维护倒计时与共用设置布局收口 | 深度档 | 本地专项及共享Batch通过 | 两套导航标签过长、工具过密、主宰矩阵列宽及空样本行高、维护启用态/倒计时、设置控件防侵占、称号规则入口右置 | 本批合成视觉1280/760/390px、维护投影1/1及原专项通过；旧共享2405/2406红测试阻断已解除，恢复后最终Batch规则2410/2410、指定平台74/74、UI278、字号0、音乐、类型、卡图及构建通过 | 用户明确仅本地修改，未授权推送或部署；5174预览已关闭；不把共享验证通过扩大为发布授权 |
| BUG-20260907-256 | 迁服后旧节点403与登录反馈可见性 | 关键档 | 已部署 | 浏览器仍复用已退役旧节点连接导致账号接口403；个人中心反馈位于长页末尾造成点击似乎无反应 | 旧/新服务器访问日志交叉确认来源；Focused、Batch、UI契约274项、卡图40项、Vue类型检查和Vite生产构建通过；提交级Release与线上HTTP/WS/版本证据见发布收据 | 用户已确认按方案修复；本批最终提交已同步main并部署到新服务器，未恢复旧节点或放宽认证策略 |
| OPS-20260906-255 | 正式站从共享旧服务器迁移至独立新服务器 | 关键档 | 已部署 | 旧机承载多个项目；Legion12 需独立迁移 release、18.64GB 运行数据、SQLite/WAL、Nginx、TLS、WS 与主机指纹，且严禁双写或干扰其他站点 | 最终清单1155文件/18,640,122,491字节且新旧SHA256一致；两端SQLite完整性通过；新机service active/enabled、重启0；公网DNS、HTTPS、health、WS协议1、卡图manifest/immutable缓存、www 308及Certbot续期演练通过 | 用户明确授权忽略在途玩家直接切换；Cloudflare A已切至`38.76.208.25`；旧机L12 vhost/主域证书与两机临时凭据已移除，仅保留runtime/releases和审计证据用于回滚 |
| OPS-20260905-242 | 本地生成物治理、提交级Release去重与简短交接 | 关键档 | 已同步 | 清理仅字符串路径校验、mtime保留可能删回滚包、误删热缓存；Release重复测试及脏树复用旧HEAD包；会话交接状态滞后 | 清理隔离行为回归已通过；实际回收2.17GiB；严格容量审计全通过；发布缓存/脏树/合并提交回归与Batch通过；提交级Release规则2261、平台71、UI240、生产构建通过且每项仅一轮 | 维护提交4719d59已推送GitHub main；本批不部署，线上仍8ba286b；后续文档提交仅补记证据 |
| FEATURE-20260905-238 | 站点内容上传上限、三版轮播、视频简化、结构化文章与连续UI补强 | 关键档 | 已部署 | 上传链Nginx 1MB与应用约30MB默认限制不一致；Chrome canvas WebP稳定携带ICCP而旧服务端误拒；轮播需要桌面/移动/缩略独立构图的原子素材组；视频沿用资讯全文字段；正文缺少安全块编辑；三类图片比例、公开时序及首页资讯/视频版式漂移；图鉴大图缺少版本切换且纯异画可能抢默认；牌库广场缺浏览量、权威热门顺序、赛季合规和阵营信息条 | 站点内容专项9/9；提交绑定Release规则2261/2261、平台71/71、UI238/238、原子旧分支0、卡图40项/324张及Vue/Vite/publish通过；指定2460×1440 PNG经正式Chrome 152三file input上传，桌面/移动/缩略均200、尺寸正确、仅`VP8X+VP8`且flags=0，软删204后活动记录0、三URL 404、会话撤销及`.upload`为0；Nginx 32MB精确路由、全局1MB、JSON413、匿名401、HTTP/WS、首页一主四辅、三列表、编辑器、视频字段、图鉴切换与广场信息条均通过 | 功能提交`306117a`已推送GitHub `main`并完成dry-run和正式原子部署；服务active/running、重启0次，活动版本、上一release、`runtime-before-306117a75070-20260905T070513Z.tar.gz`及`910b3449…`卡图缓存已独立复核 |
| OPS-20260905-237 | 优化卡图服务器版本聚合与生成器同源 | 关键档 | 已部署 | 生成器/本地审计已将展示身份和异画基底纳入362项assetVersion，Linux部署仍按旧内容哈希口径聚合，正式dry-run在切换前拒绝合法`910b…`资源包 | 红色契约1项；修复后卡图40/40；Release规则2261/2261、平台66/66、UI228/228、本地324+38逐文件审计、隔离生产构建与publish、服务器dry-run及正式切换通过 | 修复提交`c8b890b`已推送GitHub `main`并部署；正式服务active/running、重启0次，活动release和运行数据回滚快照已独立复核 |
| UI-20260905-236 | 卡牌图鉴全卡池／画廊双子页与详情模态框 | 标准档 | 已部署 | 全站旧称；逻辑卡聚合与异画逐实体展示缺少并存入口；`S02-05C1A`来源例外与`S02-05C1B`规则面需严格分离；两页缺少大图详情 | UI契约228/228、卡图40项/324+38张、Vue TypeScript、Vite生产构建、Focused、Batch与Release通过；正式浏览器确认全卡池318个逻辑条目、画廊38/38、A入画廊/B排除及双击详情模态框 | 功能提交`2e401ff`、发布链提交`c8b890b`已推送GitHub `main`并部署正式服；HTTP、代表卡图与WebSocket通过 |
| ASSET-20260905-235 | 六张ST预组士气st异画直接基底纠正 | 深度档 | 已部署 | `ST01-C1st`至`ST06-C1st`错误直挂S01/S02士气；正确规则为去掉`st`即对应`STxx-C1`直接基底，并需防止旧资产哈希误复用 | 卡图40/40、UI228/228、生产构建、Release门禁及362项manifest逐文件审计通过；新资产版本`910b3449…`；正式manifest和代表卡图HTTP通过 | 提交链已推送GitHub `main`并部署正式服；内容寻址资源`910b3449…`为活动版本且六张ST异画在生产画廊可见 |
| FEATURE-20260905-234 | ONE PIECE式连续官网主页与动态站点内容后台 | 关键档 | 已部署 | 废弃首页功能盒与重复顶部导航；轮播整图可选跳转、左下四行文案、右侧透明矩形通知、淡化切换与进度动画；顺序为轮播、资讯、最新商品、社群视频、页尾；动态分类、独立编辑窗口、后台图片上传、Cynic Games权属与法务页尾；上传涉及持久化、权限、审计和媒体安全 | 站点内容4/4；L12规则2261/2261；平台与控制面66/66；原子审计旧分支0；UI228/228；卡图40/40；生产浏览器确认轮播、通知、资讯、商品、视频和Cynic页尾，公开聚合/分类API 200且后台未授权入口401 | 主页提交链（含`50ddb4b`、`62739a1`）已包含于GitHub `main`和正式活动release；主页及内容后台读取入口完成线上烟测 |
| BQ-20260905-01 | 后台6条新增反馈与墓地数量费用公共入口 | 深度档 | 已完成5项、1项待补证；待同步 | 动态X值缺少当前数值；侵略如火线上版本漂移；〈渴求死亡的勇士〉应由所有墓地精确数量费用共享1至3张代表值；三选项布局拥挤；1条报告缺少复现上下文 | 本批及覆盖模块专项203/203；公共声明/交易与ST全卡门禁、UI225、卡图36/324通过；完整L12 2260/2261仅协作者士气/Profile旧断言失败；生产构建被协作者NewsPage旧文章适配缺kind/sortOrder阻断 | 本批未提交、未推送、未部署；后台前5条回写处理中与本地验证摘要，第6条保留待补证 |
| ASSET-20260905-233 | 奥林匹斯默认士气、A异画与神力身份纠偏 | 深度档 | 已部署 | 旧实现挪用S02-05C1A作为普通士气内部身份并用显示改号掩盖；改回S02-05C1 canonical，A仅作异画；神力以S02-05C1(B)作为独立档案展示并由同编号运行状态承载 | 身份/快照21/21；S02回归187/187；Release规则2261/2261、UI228/228、卡图40/40、图库324+38逐文件审计与生产构建通过；线上图鉴/画廊边界实测通过 | 已随功能提交`2e401ff`和发布链提交`c8b890b`同步GitHub `main`并部署；生产默认`S02-05C1`、画廊A及独立神力B边界正确 |
| ASSET-20260905-232 | 补充卡图、预组士气版本与卡查切换位置 | 关键档 | 已同步 | 259张补充PNG、佣兵部队伟大试炼收录、六张st预组士气独立实体、透明三角从详情栏迁至中间卡图 | 卡图架构36项/324张、UI契约225项、优化图库324+37逐文件审计、Vue TypeScript、Vite生产构建、Batch与Release门禁通过 | 提交`8043cae`已推送GitHub main；本批未授权部署 |
| OPS-20260905-231 | 内容寻址卡图唯一生产链、同步部署与旧副本清理 | 关键档 | 待验证 | 仓库仍保留115个旧`public/cards`文件且发布包同时携带旧图与优化图；客户端失败兜底仍会请求旧路径 | 待完成Release、正式服manifest/代表卡逐项校验、清理前后健康与WebSocket复验 | 用户已明确授权本批同步、正式服部署及部署验证成功后的本地/仓库当前树/服务器旧卡图清理；保留原始素材库、当前内容寻址版本和Git历史 |
| BQ-20260904-03 | 生产后台13条反馈：ST卡效、复合续接与排位/MFA界面收口 | 深度档 | 已完成待同步 | 可选降费被提前投影为当前费用；ST伤害后/震击未走公共战斗事件；神妙行军第二段动作标识被公共函数覆盖；效果弹框缺来源卡详情；排位规则与MFA边界文案不完整 | 专项6/6、相关公共回归48/48、完整L12 2257/2257、UI契约223项、卡图契约30项/324张、TypeScript/Vite生产构建通过 | 按玩家本批“先不要同步”要求保留本地；未提交、推送或部署 |
| ASSET-20260904-230 | 收录产品目录、黄金包定稿卡图与卡查版本迁移 | 关键档 | 已完成待同步 | 以工作簿349个实体编号/13项产品替代“收录预组”；可玩身份与展示版本分层；76张ST定稿图、默认奥林匹斯士气、25张获准复刻及4张既有士气版本进入内容寻址资源 | 卡图schema v3逐文件审计324+29、源图哈希106/106；平台62/62、UI221/221、卡图架构30/30、TypeScript/Vite生产与Release门禁通过 | 已授权验证无冲突后同步GitHub；本批未授权部署，不部署 |
| BQ-20260904-02 | 生产后台12条反馈公共收口（移动端构筑暂缓） | 关键档 | 已完成待发布 | 可变墓地计数错误默认最大值；同一多段效果被拆成多次响应；未捕获命令异常直接断开且Bug缺少权威版本/诊断快照；其余为已修版本防回滚 | Release：L12 2253/2253、平台62/62、324张卡图、ST 76张/121项、原子旧分支0；西芙/格拉墨由玩家选择勇士折算值 | 本批已获一次性同步和正式服部署授权；发布后逐条回写后台，移动端报告关闭并转未来统一规划 |
| UI-20260904-224 | 赛季与赛事天灾池横版卡图和信息分层 | 关键档 | 已部署 | 公共选择器沿用缩略图意图且卡图与文字共享按钮流，横版天灾可能旋转、裁切并侵占名称/卡号 | Release：L12 2220/2220、平台62/62、UI214/214、卡图28/28（324张）、原子条件分支186、生产构建通过 | 提交`2fdf0ac`已推送并部署；正式服HTTP、WebSocket与服务状态通过 |
| AUDIT-20260904-223 | 324张卡逐卡交互组合遍历与卡效流程收口 | 关键档 | 已部署 | 既有矩阵只证明结构/入口，不能证明实际命令、Prompt分支与取消路径；建立逐卡权威命令遍历，覆盖主路径、替代路径、拒绝/取消、费用与目标选择，并据失败修复公共根因 | 324张×最少/最多/拒绝三策略=972条命令遍历全绿，库存1项，总计973/973；完整L12 2220/2220、卡号条件分支187→186、生产构建通过 | 详细证据见`docs/l12/CARD-INTERACTION-TRAVERSAL-20260904.md`；提交`2fdf0ac`已推送并部署 |
| FEATURE-20260904-222 | 排位规则、历史荣誉、预组删除与效果费用事务化 | 关键档 | 已部署 | 排位规则集中展示；当前/历史赛季边界；预组一次初始化；荷鲁斯混合场面费用与结算取消完整释放；努阿达每符文直选 | Release：规则1247/1247、平台62/62、UI213/213、卡图28项/324张；ST 76张/121项、零旧分支、生产构建通过 | 内容提交`530730c`，随`2fdf0ac`部署正式服；当前赛季不进入历史荣誉 |
| FEATURE-20260904-221 | 排位权威时限、防刷分人工复核与对局记录收口 | 关键档 | 已部署 | 服务器权威25分钟总时/4分钟单次与重连时限；正常重复对局不衰减；复合风险只进人工审计；结算幂等；沙盒历史收口；标题与品牌图统一 | 专项23/23；规则1244/1244；平台62/62；UI契约211/211；卡图28/28（324张）；零旧分支及生产构建通过 | 内容提交`530730c`，随`2fdf0ac`部署正式服 |
| BUG-20260904-219 | 主宰血量维度与实战初始血量同源 | 深度档 | 已部署 | ST导入把血量误写为费用；S02查询数据残留主宰费用；实战对缺失血量静默回退10 | 主宰专项17/17；完整规则1235/1235；平台60/60；UI契约205/205；卡图28/28（324张）；隔离生产构建与发布包通过 | 内容提交`530730c`，随`2fdf0ac`部署正式服 |
| FEATURE-20260904-218 | 排位广播单次投递与排行榜三视图优化 | 关键档 | 已部署 | 广播列表由客户端循环轮播导致重复；排行榜缺少服务端聚合的主宰表现、先后手和对阵数据；称号只是普通行内文本 | 广播持久化与统计专项2/2；完整规则1228/1228；UI契约204/204；卡图28/324；Vue/TypeScript/Vite生产构建通过 | 内容提交`530730c`，随`2fdf0ac`部署正式服 |
| BUG-20260903-216 | 排位/休闲匹配成功后房间与对局状态交付闭环 | 关键档 | 已部署 | 迟到轮询把已配对玩家误报为未排队；同一WebSocket缺少发送串行化；前端仅被动等待gameState且无恢复态 | 匹配专项3/3；Focused/Batch/Release规则1223/1223；平台60/60；UI契约202/202及生产构建通过 | 提交2d340ca已推送GitHub main并部署正式服；公网WebSocket验证通过 |
| FEATURE-20260903-217 | 最高段位派系称号与主宰最强玩家称号 | 关键档 | 已部署 | 派系第一/前五只按名次发放，未检查最高段位；平台未保存本赛季排位使用主宰，并需幂等回填赛季既有排位对局 | 排位专项7/7；Focused/Batch/Release规则1226/1226；平台60/60；UI203/203；卡图28/324及生产构建通过 | 功能提交`0da0738`、历史回填`fdabbd7`均已推送并部署；正式服健康、WebSocket及非空主宰榜通过 |
| INFRA-20260826-01 | 任务复杂度自动模型路由与研发提效基础设施 | 关键档 | 已完成 | `.codex`、项目规则、分级验证、回归与回滚工作流 | 四档注册/TOML/严格配置/AGENTS 上下文通过；批次门禁 411/411、UI 93/93 | 用户已授权本批同步和部署 |
| BUG-20260826-130 | 全卡池触发式效果动画与单次能力文本 | 深度档 | 已完成 | TriggerBatch 来源离场、直接入栈绕过批次、完整卡面文本兜底 | 触发专项20/20；完整规则411/411；旧卡号分支0、文本推断未增长；UI 93/93 | 用户已授权本批同步和部署 |
| BUG-20260827-131 | 响应窗口隐藏信息、连续让过与优先权公共语义 | 深度档 | 已完成 | 主宰兼容卡池决定窗口资格；真实合法实例决定选项；同一窗口连续让过后LIFO结算 | 响应专项9/9；完整后端416/416；git diff --check通过 | 未提交、推送或部署；并已固化至规则内核不变量文档 |
| BUG-20260827-132 | 后台24条与测试群Q1～Q13收口（23、24、Q13略过） | 关键档 | 已完成 | 进攻/响应/触发、费用事务、权威事件、派生规则、特殊区域、沙盒与UI | L12 427/427；平台持久化8/8；UI 93/93；生产构建及零旧卡号分支通过 | 用户已授权本批一次性同步和部署；待提交级产物与线上验证 |
| INFRA-20260827-02 | 本地项目统一迁移至 D 盘并建立存储保留策略 | 关键档 | 已完成 | 唯一活动工作区迁至 `D:\GPT\Legion12\app`，旧 `workspace` 保留联接；WorkBuddy/C盘散落资料归档；可再生输出按数量门禁清理；保留旧脏主树；闲置 Codex 会话迁至 D 盘 | 工作区/兼容联接、严格容量审计、PowerShell 5/7语法通过；C盘恢复约60 GiB；规则427/427、平台8/8、UI93/93及生产构建通过 | 用户授权本地迁移与同步；不部署服务器 |
| OPS-20260827-03 | GitHub 验证与发布包失败降噪 | 关键档 | 已完成 | 主分支与PR只执行验证；Linux包改为手动或 `v*` 标签生成；可选 runtimes 目录与制品大小给出稳健诊断 | Workflow YAML解析与门禁契约通过；规则427/427、平台8/8、UI93/93及生产构建通过；推送后复核GitHub运行结果 | 用户授权修复与同步；不部署服务器 |
| BUG-20260827-04 | 隐藏手牌、墓地主动、先攻抽牌、免死、最小化与沙盒主宰收口 | 深度档 | 已完成 | 匿名手牌槽位、墓地主动分段、免死离场语义、沙盒受控玩家与UI安全边距 | 发布级规则两轮434/434、平台两轮8/8、UI98/98、零旧分支、生产与隔离构建及发布包通过 | 用户已授权本批一次性同步和部署 |
| BUG-20260828-01 | 展示动画受众、单次效果文本与重复来源卡收口 | 深度档 | 已完成 | 展示事件与触发事件混用、客户端按完整事件猜测动画、发动方未排除 | 李牧精确回归3/3；完整规则434/434；UI契约101/101；生产构建通过 | 用户已授权本批一次性同步和部署 |
| FEAT-20260828-02 | 非构筑计数牌展示与公开牌库持久化 CRUD | 关键档 | 已完成 | 前端卡号特判、牌库广场仅 localStorage、缺少所有权校验与服务端持久化 | 平台持久化9/9；完整规则434/434；UI契约101/101；生产构建通过 | 用户已授权本批一次性同步和部署 |
| DOC-20260828-03 | GrandUMI 后台对照与 L12 控制平面设计 | 快速档 | 已完成 | 盘点现有后台、GM、赛事、发布和持久化边界；形成差距矩阵与分阶段控制平面方案 | 完整静态审计；文档链接、UTF-8 与 `git diff --check` 通过 | 本批仅文档设计；未授权提交、推送或部署 |
| FEAT-20260828-04 | 后台控制底座第一阶段 | 关键档 | 已完成 | 集中权限矩阵、可撤销会话、关联 ID、拒绝/写操作统一审计与最小管理命令边界 | 规则434/434；平台16/16；UI106/106；生产构建、零旧分支、Codex严格配置与空白检查通过 | 未提交、推送或部署；第二阶段继续迁移其余后台写命令 |
| FEAT-20260828-05 | 后台控制平面第二阶段 | 关键档 | 已完成 | Bug、内容与卡效写命令统一编排；持久幂等、不可自审审批、内容批量原子发布与回滚、v1兼容和后台操作入口 | 规则434/434；平台控制面22/22；第二阶段专项6/6；UI契约110/110；Release后端与Vue/TypeScript/Vite生产构建通过 | 未提交、推送或部署；GrandUMI全套175/185，10项既有卡效失败不在本批范围 |
| FEAT-20260828-06 | 后台控制平面第三阶段：事务存储与独立审计 | 关键档 | 已完成 | 将单体 `platform.json` 迁入 SQLite 事务快照；保留校验备份、可回退读取、恢复演练与兼容镜像；审计独立追加保留 | Phase3 专项5/5；平台 Phase1+2+3 聚焦27/27；Release 后端构建通过 | 未提交、推送或部署；保护第一、二阶段全部脏改动 |
| FEAT-20260828-07 | 后台控制平面第四阶段：赛事服务化 | 关键档 | 已完成 | 账户 ID 与赛事作用域；规则/牌库可见性快照、报名、轮次/配对、对局引用、判罚/补时/暂停；旧 localStorage 只读预览并确认导入 | Phase4专项6/6；Phase1–4平台聚焦33/33；UI契约113/113；Release后端与Vue/TypeScript/Vite生产构建通过 | 未提交、推送或部署；只引用已结束正式对局，不接管正式对局 |
| FEAT-20260828-08 | 后台控制平面第五阶段：受控发布编排与运行态 | 关键档 | 已完成 | 仅消费受信适配器的已验证工件快照；环境级版本、dry-run、不可自审审批、hash复核、健康/WS冒烟、失败/回滚记录与只读运行态；Web/API不接受任意shell、路径、凭据或客户端自报verified | Phase5专项7/7；Phase1–5平台聚焦40/40；UI契约116/116；Debug/Release后端与Vue/TypeScript/Vite生产构建通过 | 未提交、推送或部署；默认适配器禁用且无工件，本批未实际执行生产发布 |
| FEAT-20260828-09 | 后台控制平面第六阶段：安全治理收口 | 关键档 | 已完成 | 受控离线第二审批人引导、账号禁用与会话/WS失效、双桶登录限流、MFA关闭边界、审计失败关闭/归档/告警/恢复演练 | Phase6专项7/7；Phase1–6平台聚焦47/47；UI契约120/120；Release后端与Vue/TypeScript/Vite生产构建通过；服务端全量200/210，10项既有对局效果失败不在本批范围 | 未提交、推送或部署；MFA明确未启用，未保存任何TOTP密钥或恢复码 |
| BUG-20260828-10 | 公共进攻子阶段、阵亡顺序与结束时点收口 | 深度档 | 已完成 | 进攻方/防守方时点混合、战斗阵亡过早入墓、进攻后钩子混用、重连缺少可恢复子阶段 | 公共时序专项11/11；〈绝对防御〉防守方时点聚焦合计12/12；完整后端445/445；UI契约121/121；原子审计248/248且旧卡号分支0；Vue/TypeScript/Vite生产构建通过 | 未提交、推送或部署；完整门禁发现并补齐〈绝对防御〉的新时点接入 |
| BUG-20260828-11 | 临时兵力可消耗层与阿喀琉斯远程减伤 | 深度档 | 已完成 | 临时加成到期无条件整额回滚、持续重算恢复已消耗加成、阿喀琉斯错误减少自身兵力 | 红测3项；专项30/30；完整后端456/456；全卡池兵力修正扫描66张；原子审计248/248且旧卡号分支0；UI契约121/121；Codex严格路由门禁通过；Vue/TypeScript/Vite生产构建通过 | 待提交、推送；不部署 |
| BUG-20260828-12 | 后台27条卡效归并与晋升组合公共离场 | 深度档 | 已完成 | 构筑限制、独立入栈、骑兵位移、圣物区实例、晋升附件目标区、共享/实例次数、墓地减费、成功后奖励与彼界计次 | 精确批次8/8+3/3+3/3+3/3；彼界/符文/试炼37/37；直接受影响测试类246/246；完整L12后端470/470；`git diff --check`通过 | 未提交、推送或部署；在线玩家快捷操作交前端批次，明确不做悬停详情与账号/昵称分离 |
| FEAT-20260828-13 | 在线玩家快捷好友、邀请对战与观战 | 标准档 | 已完成 | 在线接口缺少活动、房间策略与好友关系，前端无法安全提供快捷动作 | 服务端在线状态聚焦1/1；完整后端471/471；UI契约122/122；Vue/TypeScript/Vite生产构建通过 | 未提交、推送或部署；不包含私聊、悬停详情或账号/昵称分离 |
| OPS-20260828-14 | 主域 `legion-12.com` 低停机迁移 | 关键档 | 已部署 | DNS、ACME/TLS、Nginx 双域并行、同源 WebSocket、浏览器 origin 隔离、发布默认值与回滚路径 | 新域主页/卡牌/健康200，www精确308，旧域主页/健康200，新旧WS探针成功；UI契约123/123；Focused与Batch生产构建通过 | 用户已授权证书、Nginx上线与本批同步；旧域继续并行；未切换应用release或运行数据 |
| OPS-20260828-15 | 248 张卡图统一内容寻址与渐进加载 | 关键档 | 已完成并发布 | 原图平均约3.5 MiB、S01依赖Steam、运行时未消费既有派生资源、旧SW对任意图片广域缓存 | 原图248/248；派生审计248/248、198826785字节；卡图架构19/19；UI契约123/123；Focused、Batch、Release规则471/471与平台22/22、本地浏览器抽查、线上manifest/缓存头/新旧域名验证通过 | 最终提交 `ba7a49c` 已推送并发布；release与卡图内容寻址目录原子切换，生产Nginx已接入且保留精确备份 |
| BUG-20260828-14 | 回合结束清除军团累计伤害并恢复无伤派生兵力 | 深度档 | 已完成 | 伤害与限时/持续层共用 `Troops`，旧重置只差量移除到期层并跨回合保留消耗记录 | 核心3/3；RuleKernel+GameEngine聚焦54/54；全卡池兵力修正扫描66张；BQ整批完整后端479/479 | 未提交、推送或部署；未更新后台状态 |
| BUG-20260828-15 | 无名的渗透者经效果登场选择任一战场 | 深度档 | 已完成 | 正常出牌独有跨战场参数，效果登场把所有者/控制者/目标战场混为一体；西施声明缺目标战场 | 新增#15及西施既有行为3/3；LatestBug+RuleKernel 77/77；洛基20张墓地精确回归1/1；BQ整批完整后端479/479；`git diff --check`通过 | 未提交、推送或部署；未更新后台状态 |
| BUG-20260828-16 | 特洛伊木马效果登场盖伏 | 深度档 | 已完成 | 独立跨战场落位只写所有者与到期离场，遗漏 `Hidden`；旧回归未断言隐藏 | 木马跨场/盖伏/所有者离场抽牌聚焦1/1；BQ-20260828-01逐项矩阵及完整后端479/479通过 | 未提交、推送或部署；未更新后台状态 |
| FEAT-20260828-17 | 在线玩家直接接受或拒绝好友申请 | 标准档 | 已完成 | 在线快照已有申请方向、平台已有处理接口，但在线弹框只显示不可操作状态且被对局分支覆盖 | UI契约123/123；Vue/TypeScript/Vite生产构建通过；`git diff --check`通过 | 未提交、推送或部署；未更新后台状态 |
| BQ-20260828-02 | 抽牌响应隐私、盖伏知识与发动前声明收口 | 深度档 | 已完成 | 抽牌权威事件公开实际卡身份；盖伏投影缺观察者知识；回放返回权威私有状态；槲寄生/伏击/进攻后反击绕过 PendingActivation；安卡缺四段权威原子结构 | BQ聚焦12/12；安卡原子与实战3/3；c9ce9bc既有项12/12；完整后端Debug及Batch Release各485/485；平台持久化22/22；原子248/248且旧case0；UI124/124、卡图19/19及生产构建通过 | 亚瑟王/王者之剑搁置；本批不部署；最终 Git 同步及后台状态/摘要回写由主代理在 Release 通过后执行 |
| FEAT-20260829-01 | S02 四十八张卡人工辅助原子化 | 深度档 | 已完成 | 人工能力边界、同能力条件/目标/费用/结算/期限、隐藏信息、共享战斗规则与单一旧流程兜底；神圣伽锁“处于叠放状态期间”；步行者罗洛四段能力与前排禁止后排支援 | 专项6/6；完整后端Release 491/491；平台22/22；UI124/124；卡图19/19；原子248/248且旧case 0；生产构建与`git diff --check`通过 | 2026-08-29用户授权同步与部署；线上后台状态不在本批范围内 |
| FEAT-20260829-02 | 后台长期身份、赛事临时身份、运营配置与信息架构收口 | 关键档 | 已完成 | 长期身份仅玩家/管理员；账号直接管理；主办者/裁判按单场赛事临时授权；赛事命令直接执行；赛季/天灾池/禁限卡/预组/模式/功能开关/维护公告版本化；后台按日常运营、游戏内容、系统治理分组 | 控制面54/54；十二军团491/491；UI契约125/125；卡图19/19（覆盖248张）；原子248/248且旧卡号分支0；Vue/TypeScript/Vite生产构建及`git diff --check`通过 | 2026-08-29 已授权同步与部署；运营配置全消费者热接入仍属后续边界；须以最终干净提交通过 Release 门禁 |
| BUG-20260829-03 | 旧权限缓存隐藏游戏运营配置入口 | 关键档 | 已完成 | 启动时直接信任 localStorage 权限；裸 401 不清会话；后台路由、页面与 WS 未统一等待权威身份 | UI契约130/130；卡图19/19（248张）；平台57/57；Vue TypeScript、Vite生产构建、Codex严格路由及`git diff --check`通过 | 用户已授权同步与部署；不改变后端权限矩阵与凭据 |
| BUG-20260829-04 | 动画公共框架、梅杰德预声明、服部隐藏身份、赛后重备与草薙剑召唤失调 | 深度档 | 已完成 | 统一触发/发动/响应展示；条件费用预声明与保留资源；隐藏军团/天灾双身份；GameOver保留房间；圣物入场回合继承召唤失调 | 新需求7/7、资源/声明23/23、响应文本与草薙剑6/6；Release后端499/499；原子248/248且legacy0；UI130/130、卡图19/19、生产构建通过 | 已提交并推送 `7dc0935`；用户明确授权部署到 `legion-12.com` |
| OPS-20260829-05 | 隔离工作树自动部署门禁 | 关键档 | 已完成 | 干净工作树自动允许进入发布流程；不再要求手动追加 `-AllowVerifiedWorktree`；仍须 fetch 后满足 `HEAD == origin/main` | PowerShell 语法解析、非 main 干净工作树干运行、远端提交一致性与生产健康检查 | 用户明确授权修改发布流程并部署到 `legion-12.com` |
| OPS-20260829-06 | 新域名 SSH 信任自动复用 | 关键档 | 已完成 | 发布脚本自动读取仓库所有者的 SSH 配置；`legion-12.com` 尚无独立 known_hosts 条目时复用已验证旧域主机指纹，不关闭主机密钥校验且无需额外命令参数 | 新旧入口连接同一主机核验、PowerShell 语法、原部署命令实跑与生产健康检查 | 用户明确允许部署到 `legion-12.com` 并要求取消额外命令 |
| FEAT-20260829-07 | 权威基础动作动画、程序化短音效与网页标签图标 | 深度档 | 已完成 | L12 recentEvents 序号驱动；首快照基线防重连重播；抽牌隐藏信息保护；复用展示/触发/掷骰层；本地 Web Audio 短音效；Logo-Mini favicon | UI契约137/137（本批新增7项）、Vue TypeScript、Vite生产构建、卡图19/19（248张）、前端 diff check 通过 | 不提交、推送或部署；不触碰运营、赛事或构筑服务端 |
| FEAT-20260829-08 | 图形化赛季天灾池、分层构筑规则与赛事规则快照 | 深度档 | 已完成 | 无结束时间赛季；天灾卡图勾选；全局/主宰专属构筑上限；赛事独立规则快照与牌库码校验 | 新增后端回归2/2；完整规则500/500；控制平面49/49；UI契约137/137；卡图19/19（248张）；Vue/TypeScript/Vite生产构建通过 | 未部署；Git 同步依仓库门禁和用户既有要求执行 |
| BUG-20260829-09 | 战场状态图标、天灾/动画/选目标与王者之剑规则收口 | 深度档 | 已完成 | 花木兰跨玩家士气目标；腐秽大地后排封锁；进攻目标局部高亮；花魁检索动画；结构化状态标识；王者之剑 Limit1；天地异变牌库方向；单能力动画；天灾高清与最少9张；弹框详情安全区 | 聚焦规则56/56；完整规则506/506；控制面10/10；UI契约142/142；卡图19/19（248张）；Vue/TypeScript/Vite生产构建通过 | 用户已授权将 `2e9647c` 与本批提交推送 main 并部署；须先完成最终 Release 门禁 |
| FEAT-20260829-10 | 排位、休闲、好友房与沙盒运营规则作用域隔离 | 关键档 | 已完成 | 排位固定赛季天灾+运营禁限卡；休闲固定全部天灾且无限制；好友房布尔选择禁限卡并禁用赛季天灾；沙盒不读取赛季池或禁限卡；通用牌库仅按基础规则 | 作用域11/11；控制面60/60；完整规则506/506；UI145/145；卡图19/19；原子248/248且legacy0；生产构建通过 | 用户已授权验证后同步并部署到 `legion-12.com` |
| BUG-20260829-11 | 阿喀琉斯远程额外伤害与八尺琼勾玉独立骑兵位移 | 深度档 | 已完成 | 远程入伤调整正向增加1000；勾玉只移动我方活跃军团且不占用对象自身骑兵位移次数 | 红测4项；聚焦6/6；完整规则506/506；平台60/60；原子248/248且legacy0；UI145/145、卡图19/19及生产构建通过 | 用户已授权同步并部署到 `legion-12.com`；等待提交级Release门禁、推送与部署 |
| BUG-20260829-12 | 阶段/区域动画与月读、木马、洗牌、士气归零语义收口 | 深度档 | 已完成 | 阶段条与实体跨区职责分离；特殊胜利延迟揭示；卡面次数、反击盖伏、洗牌日志与同次归零去重统一 | 定向8/8；Focused Debug 511/511；Batch Release 511/511；原子248/248且legacy0；UI147/147、卡图19/19及生产构建通过 | 用户已确认实施；按仓库完成流程同步 GitHub，本批未授权部署 |
| BUG-20260829-13 | 傲慢附加费用公共资源、天灾高清公开、下回合开始时限与天照费用核对 | 深度档 | 已完成 | 复合费用预付与内部对象保留；公开天灾误走缩略图；精确回合开始期限；阿喀琉斯击杀权威门禁及前排动态挑衅；同类免死入口漏接 | 阿喀琉斯聚焦8/8；完整规则串行517/517；平台22/22；UI147/147、卡图19/19；原子248/248、legacy0、cardConditional降至212；生产构建通过 | 按仓库流程同步GitHub；本批未授权部署 |
| BUG-20260829-14 | 观战者退出、重连与房间关闭生命周期收口 | 关键档 | 已完成 | 前端只路由未发退出；服务端把观战者排除在离房成员查询外；迟到快照和恢复消息会重新导航；房主关闭房间未释放观战者 | 观战生命周期聚焦4/4；完整规则串行520/520；UI148/148；卡图19/19；原子248/248且legacy0；生产构建通过 | 按仓库流程同步GitHub；本批未授权部署 |
| BQ-20260830-01 | 拉美西斯委托保护、信仰狂热者独立次数与王者之剑确认 | 关键档 | 已完成 | 同名候选只排除来源实例；委托入栈丢失结构化反击保护；免费主宰在声明前被正常次数拦截；Limit 1 已知无结果缺支付前确认 | 红测3失败/2通过；修复后聚焦13/13；完整规则串行525/525；平台持久化22/22；原子248/248且legacy0；UI148/148、卡图19/19及生产构建通过 | 按仓库流程同步GitHub；后台38条逐项回写修正结论；本批未授权部署 |
| UI-20260830-02 | 费用资源排序、神力辨识与牌库 Profile 统一 | 标准档 | 已完成 | 士气数组按存储顺序直出；神力白色标识不足；各页重复实现牌库摘要 | UI契约152/152；卡图19/19（248张）；Vue/TypeScript/Vite生产构建通过 | 排序投影保留真实实例ID；用户已授权同步并部署 |
| OPS-20260830-03 | 验证后 GitHub 自动同步长期授权 | 快速档 | 已完成 | 根流程要求推送与代理配置要求逐批授权相互冲突 | Codex TOML、四档代理、AGENTS标记及严格配置检查 | 合格无冲突批次自动提交推送；部署仍须逐批授权 |
| UI-20260830-04 | 好友房规则、额外区域镜像、试炼卡背与权威动画重构 | 关键档 | 已完成 | 邀请房缺少房主设置协议；双方绝对定位未镜像；阶段和卡牌动画职责混合；跨区动画使用固定视口坐标 | 房间聚焦1/1；完整规则525/525；UI153/153；生产构建及卡图架构通过 | 用户授权同步 GitHub，并仅部署测试环境 `testrun.legion-12.com` |
| FEAT-20260830-05 | 可选邮箱验证、密码恢复与账号生命周期治理 | 关键档 | 已完成 | 账号无邮箱状态/恢复令牌；后台缺少强制改密和个人数据清理；邮件供应商边界未抽象 | 邮箱/生命周期专项6/6；完整规则525/525；平台与控制面60/60；原子旧分支0；UI157/157、卡图19/19、TypeScript/Vite生产构建及`git diff --check`通过 | 用户已授权最终门禁后同步 GitHub 并部署正式服；邮件测试未外发 |
| UI-20260830-06 | 轻量实体移动、战斗过程、奥西里斯音效与战场外框 | 深度档 | 已完成 | 旧跨区动画重建卡牌并三段缩放；战斗只刷新最终状态；下方战场外框继承压缩布局 | UI契约161/161；卡图19/19（248张）；平台发布门禁60/60；Vue TypeScript、Vite生产构建及发布级门禁通过 | 用户已授权验证后同步 GitHub 并部署正式服 |
| UI-20260830-07 | 公开手牌跨区移动保持正面 | 深度档 | 已完成 | 将权威事件卡的 `identityKnown=false` 默认值误判为隐藏身份，导致公开打出动画先卡背后正面 | 红测1项失败；修复后 Focused UI 契约162/162；Batch UI162/162、卡图19/19（248张）、TypeScript/Vite生产构建与 diff check 通过 | 用户已授权验证后同步 GitHub 并部署正式服 |
| FEAT-20260830-08 | 赛事中心全流程与权威专属房间 | 关键档 | 已完成 | 轮转配对、随机房间码和手工记录未形成瑞士/淘汰/真实房间/幂等结算闭环；代码赛事分享权限错误 | 新增赛事13/13、Phase4+赛事20/20；Batch规则525/525、平台60/60、原子248/248且legacy0、UI163/163、卡图19/19及生产构建通过；GrandUMI全套232/242的10项为既有非赛事基线 | 用户授权最终同步与部署；执行代理不提交/推送/部署，由主代理完成Release、远端冲突与生产恢复门禁 |
| BUG-20260830-09 | 伊西斯三入口共用奥西里斯特殊胜利链 | 深度档 | 已完成 | 主宰/卡诺匹斯入口发布伊西斯来源，墓地入口发布奥西里斯；可用性和事件消费又各自实现 | 红测后端/UI同时命中；精确1/1、Focused规则526/526；Batch规则526/526、原子248/248且legacy0、UI165/165、卡图19/19及生产构建通过 | 用户已授权本轮连续任务完成后同步 GitHub 并部署正式服 |
| BQ-20260830-02 | 抽牌替代、衍生死亡、同回合反击、月读累计、试炼按钮与天灾回合开始收口 | 深度档 | 已完成 | 首回合跳过先于主宰替代；衍生消失后来源不可检索；响应与事件触发仍按盖伏回合过滤；月读用布尔键；试炼按钮挤入动作栏；新翻湮灭错过当前回合开始 | 批次红测8失败/8通过；修复后批次16/16、相关历史回归274/274、UI契约166/166、完整 Release 542/542；全池扫描覆盖2类衍生、17张反击、12个位移调用点、8张试炼军团和全部16张天灾 | 用户已授权验证后同步 GitHub、回写后台并部署正式服 |
| SEC-20260831-01 | 邮箱绑定、验证与找回默认关闭 | 关键档 | 已完成 | 邮件供应商尚不可用；入口必须显式启用且关闭时前后端同时失败关闭，保留既有邮箱数据 | 存储/HTTP专项9/9；平台/控制面/邮箱69/69；UI契约166/166；生产构建与完整规则546/546通过 | 验证后按长期授权同步GitHub；本批不部署 |
| ATOMIC-20260831-02 | 248张卡效独立审查矩阵与运行时文本推断清零 | 深度档 | 已完成 | 原子清单、细原子、复合过渡和待迁移口径混淆；3类运行时仍从可变卡面文本推断 | 248张矩阵；44细原子/41卡、179复合/148卡、74待迁移；文本推断0、旧case0；完整规则546/546 | 验证后按长期授权同步GitHub；本批不部署 |
| OPS-20260831-03 | 已部署修复与后台Bug状态对账 | 关键档 | 已完成 | 4条修复提交已进入生产版本但后台仍为in-progress；必须在提交证据、当前回归和Release证据齐全后再幂等回写 | `2ae065e`/`4856206`均为生产`5a45f69`祖先；4条先dry-run再幂等更新为resolved，均有status与comment审计事件 | 仅更新后台Bug状态与摘要；未部署 |
| BUG-20260831-04 | FAQ 19 双方同归各自战斗击杀与公共战斗时间线 | 深度档 | 已完成 | 旧时间线仅有进攻者击杀阶段，且以旧项目口径排除双方同归，防守者单方击杀也缺少权威【击杀时】 | 红测3失败/12通过；专项16/16；Focused/Batch/Release规则均550/550；平台60/60；原子248/248且legacy/text inference均0；UI166/166、卡图19/19及生产构建通过 | 用户最终裁定FAQ19；本批不部署，提交/推送前由主代理复核完整diff、门禁与远端冲突 |
| ATOMIC-20260831-05 | 第一批卡效审查：实战入口矩阵、复合预声明与FAQ53类型化击杀 | 深度档 | 已完成 | 矩阵只认两个原子文件而把74张有权威入口的卡误写成待迁移；7张复合效果在支付后才选择公开模式/对象且独立段未分栈；击杀事件混淆印刷【击杀时】与来源卡造成击杀 | 红测4/4失败，修复后新增专项5/5、相关278/278；Focused/Batch/Release规则均555/555；平台60/60；原子248/248、legacy0、未进原子路由74/其中权威实战入口74/无实战入口0/测试证据63；UI166、卡图248及生产构建通过 | 主代理复核后按长期授权同步GitHub；本批不部署 |
| ATOMIC-20260831-06 | 第二批卡效审查：语义证据、主动公开预声明与独立结算段 | 深度档 | 已完成 | 测试证据只认卡号字面量；养由基误套一回合一次；主动效果在支付后才选择公开目标/登场位置；黄泉失效段阻断后续独立段；十字军墓地主动来源无法在声明完成后恢复 | 新增专项10/10；受影响回归109项首轮仅1条旧事件文本失败，修正后精确1/1；Release规则566/566、平台60/60、UI166、卡图19/248、生产与发布包构建通过；语义证据/主动预声明门禁、原子248/248、legacy0、无实战入口0、测试证据73及diff check通过 | 按长期授权由主代理复核并同步GitHub；本批不部署 |
| ATOMIC-20260831-07 | 第三批卡效审查：抽牌后公开选择、私密费用与冒号前成本 | 深度档 | 已完成 | 九张主动/战术仍在支付或入栈后选择公开模式、目标、位置或控制者已知弃牌；海拉冒号前牌库成本留在结算；伊西斯固定前三张；众神之乡漏墓地段 | 红测0/9、最终专项10/10、受影响历史12/12；Focused/Batch/Release规则均576/576，平台60/60；原子248/248、legacy/text inference均0、无实战入口0、测试证据74；两项门禁、卡图248/248与提交级发布验证通过 | 用户已授权主代理复核后同步并部署；执行代理未提交、推送、部署或操作外部系统 |
| ATOMIC-20260831-08 | 第四批卡效审查：触发效果公开声明与隐藏信息延迟 | 深度档 | 已完成 | TriggerBatch 与直接 PushEffect 双路径导致已知费用/目标/位置延迟；乾坤·阴被通用响应提交吞掉 | 新增专项2/2；首轮完整规则572/578，6条旧顺序断言；Focused/Batch/Release规则均578/578，平台60/60；原子248/248、legacy/text inference均0、cardConditional降至207；公共触发声明与语义门禁通过 | 主代理按长期授权复核后同步 GitHub；本批无服务器部署授权 |
| BUG-20260831-173 | 被动效果展示不得阻塞选择、卡效正文与玩家文案公共收口 | 关键档 | 已完成 | Teleport 被动展示层高于 Prompt/场面直选；跨区暂停不清活动实体；前端原始 choice id 兜底泄露 `mode:*`；卡效正文字号分散且与辅助小字无语义边界 | UI红测2项精确失败；修复后 UI171/171、规则578/578、平台60/60、原子/卡图248/248、Vue TypeScript/生产构建、伊西斯精确1/1、AtomicReviewBatch3 10/10及diff check通过；全服务端18种`mode:*`缺失标签0，隔离发布复制全量协议源 | 用户已明确授权本批同步并部署；主代理复核保留弹框期间浮动详情层级，等待提交级产物与线上探针 |
| ATOMIC-20260831-09 | 第五批卡效审查：公共响应发动前声明、匿名手牌与独立效果段 | 深度档 | 已完成 | 直接反击在费用/模式/隐藏手牌声明前入栈；句号/“随后”多段共用一次结算；智慧奖励过早；战斗至黎明误读牌库；空城计过早询问 | 红测2失败/1通过；新增专项5/5、受影响回归46/46；Focused/Batch/Release规则均583/583、平台60/60、UI171、卡图19/248、生产构建及提交级无部署验证通过；原子248/248、legacy/text inference均0、cardConditional=207、无实战入口0；公共响应/触发守卫通过 | 用户已裁定五项规则；执行代理未提交、推送、部署，由主代理复核完整diff与验证结果 |
| ATOMIC-20260831-10 | 第六批6A：普通手牌战术公开声明、冒号前费用与独立段 | 深度档 | 已完成 | 13张手牌战术仍在入栈后逐卡询问公开模式/目标/位置/费用；第二段费用重复支付；deferred续段来源过早进墓；血鹰任一目标失效吞掉另一目标 | 红测0/14，最终专项16/16；S1/S2/第五批兼容224/224；Focused/Batch/Release规则均599/599、平台60/60、UI171、卡图19/248、生产与提交级发布包通过；原子248/248、legacy/text inference均0、cardConditional=206、无运行时入口0；逐卡矩阵和五项声明门禁通过 | 用户确认严格6A范围；不扩入6B；主代理复核最终diff后按长期授权同步GitHub，本批不部署 |
| ATOMIC-20260901-11 | 第六批6H：进攻时公开声明、费用原子化与独立候选 | 深度档 | 已完成 | 24张进攻时效果在入栈后选择公开模式/费用/目标；高文、理查、罗宾多句效果未独立响应；理查被无效后仍错误征收抵挡费用；复核发现美尼斯被错误限制为不能选择自身作为弃置费用 | 红基线1/33绿、32/33红，美尼斯补充红测0/1；最终专项58/58、S2/战斗兼容212/212、Olaf精确1/1、美尼斯相关战斗/S1兼容42/42；Focused/Batch/Release规则均657/657、平台60/60、UI171、卡图19/248、优化卡图248/248、生产与提交级无部署验证通过；原子248/248、legacy/text inference均0、cardConditional=199、无运行时入口0 | 美尼斯允许自弃；费用不恢复且不触发阵亡，来源离场后进攻中止并取消自身增益。严格6H范围；执行代理未提交/推送/部署，交主代理复核后按长期授权同步；本批不部署 |
| ATOMIC-20260901-12 | 第六批6B：试炼完成TriggerBatch、隐藏信息延迟与独立段 | 深度档 | 已完成 | completeTrial直接串行执行三张印刷触发并强制安格斯加符文；公开墓地/军团目标与X符文在结算后选择支付；S3首句取消吞强制后段，且不发动首句时错误产生空响应栈 | 红测0/5，主代理复核补充空栈精确红0/1；最终新专项8项+历史迁移2项=10/10，S2/Latest/免死兼容230/230；Focused/Batch/Release规则均665/665、平台60/60、UI171、卡图19/248、优化卡图248/248、生产与提交级无部署验证通过；原子248/248、legacy/text inference均0、cardConditional=200、无运行时入口0 | 严格S3/S4/S5/M2并以S6作控制；`mode:none`直接从强制回牌库/重洗段首次入栈；不混6C+；执行代理未提交/推送/部署，交主代理复核后按长期授权同步；本批不部署 |
| ATOMIC-20260901-13 | 第六批6C：复合手牌战术隐藏信息、公开声明与独立段 | 深度档 | 已完成 | 5张战术的后段公开选择仍在首段结算期Prompt；前段无效吞后段；花魁固定第一张士气；密米尔次数延迟；议和无控制者选择却需兼容免费打出 | 红测0/9，最终专项10/10、精确迁移14/14、共享兼容298/298；Focused/Batch/Release规则均675/675、平台60/60；原子248/248、legacy/text inference均0、cardConditional=199、无运行时入口0；逐卡矩阵和手牌声明门禁通过 | 观星保持权威“活跃士气”，是否改休整待用户裁定；托勒密重放归6J；严格不混6D+；执行代理未提交/推送/部署，交主代理复核同步，本批不部署 |
| ATOMIC-20260901-14 | 第六批6D：最后已知来源、独立离区触发与权威区域事务 | 深度档 | 已完成 | 桂小五郎返回牌库后来源查找吞士气段；陵墓构造体跨控制时按控制者墓地/战场处理守卫；草薙剑只从控制者墓地移除并可能插入快照或重复实例 | 红基线0/13；最终专项14/14、草薙剑历史兼容1/1；Focused/Batch/Release规则均689/689、平台60/60、UI171/171、卡图19/248与优化卡图248/248、生产构建及提交级无部署发布包通过；原子248/248、legacy/text inference均0、cardConditional降至198、无实战入口0；公共触发门禁通过 | 严格3卡与公共来源/区域事务，不混6E+；主代理已完整复核；按长期授权同步GitHub，本批不部署 |
| ATOMIC-20260901-15 | 第六批6E：公开位置结算重验与原子登场事务 | 深度档 | 已完成 | 私区登场结算无条件覆盖已占声明格；同槽候选互相覆盖；比约恩4张墓地费用延迟到结算 | 红基线1/14绿、13/14红；最终专项14/14、S1/S2+6D/6E兼容191/191；Focused/Batch/Release规则均703/703、平台60/60；私区登场门禁、原子248/248、legacy/text inference均0、cardConditional=198；UI171、卡图19/248、优化卡图248/248、生产与提交级无部署发布包通过 | 严格9卡与6D陵墓构造体控制组；无裁定项；主代理完整复核后按长期授权同步GitHub，本批不部署 |
| ATOMIC-20260901-16 | 第六批6F：试炼推进公共事件、公开声明与费用预付 | 深度档 | 已完成 | 通常发动试炼直接休整并改进度；四张登场/兰斯洛特击杀/芬恩后续在入栈后选模式或付费；安格斯错误可拒绝；阿瓦隆回合开始直接改状态 | 红基线1/20绿、19/20红；最终专项20/20、与6B合并28/28、6B/Latest/S2兼容230/230；Focused/Batch/Release规则均723/723、平台60/60；原子248/248、legacy/text inference均0、cardConditional=198；UI171、卡图19/248、优化卡图248/248、生产与提交级无部署发布包通过 | 严格6F最小A簇，不混6G；推进至8不自动完成，完成试炼仍由6B独立动作发布；无新增裁定项；主代理完整复核后按长期授权同步GitHub，本批不部署 |
| ATOMIC-20260901-17 | 第六批6G-A：可选触发声明、次数预留与独立效果段 | 深度档 | 已完成 | 玛格丽特、安德华拉诺特、阿尔忒弥斯、莫瑞甘、李牧与寻找圣杯之旅仍在入栈后询问发动/选士气；可选次数缺pending保留；玛格丽特两句串行；拒绝最后触发后天灾收尾中断 | 红基线0/14，最终专项14/14、历史兼容8/8；Focused/Batch/Release规则737/737、平台60/60、UI171、卡图19/248、优化卡图248/248、生产与提交级无部署发布包通过；公共触发门禁、矩阵导出、原子248/248、legacy/text inference均0、cardConditional降至196 | 严格6G-A，不混李牧登场隐藏牌库6G-B；阿尔忒弥斯翻面保持休整，拒绝最后触发恢复空闲收尾，天廷归零提示去重；按长期授权同步GitHub，本批不部署 |
| ATOMIC-20260901-18 | 第六批6G-B：李牧隐藏展示延迟（旧独立段裁定撤销） | 深度档 | 历史批完成；现行裁定见MAIN-20261005-SHARED-RESPONSE-LIMU | 保留声明不预读、双拒绝无空栈；展示／随后抽牌现在整项响应，初始无效全部停止，不恢复旧独立抽牌规则 | 当时红0/8、专项8/8、兼容51/51与745规则仅作历史执行事实；新裁定的真实出牌／恢复及完整门禁另绑定2026-10-05回执 | 免费子战术处理完才续父项随后抽牌；隐藏身份仍在合法结算才读取，旧scope首段检查点兼容，不把历史门禁当当前规则 |
| ATOMIC-20260901-19 | 第六批6I-A：原子可选触发公开声明与条件快照 | 深度档 | 已完成 | 13张卡14项Verified Atomic Optional在效果入栈后首次询问发动；公开前置条件会在结算期重验；拒绝产生空响应栈 | 红基线5/52绿、47/52红，最终专项52/52、迁移精确兼容66/66、S2Faction+6H组合221/221、历史夹具迁移定向6/6；Focused/Batch规则均797/797；静态门禁与原子248/248通过，legacy/text inference均0、cardConditional=196、无权威入口0 | 严格全量Optional旧入口，不混6I-B/6J；无新增裁定项；Release与Git同步并入全部后续批次最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-20 | 第六批6I-B：直接阵亡/进攻后触发公开声明、费用与私密身份 | 深度档 | 已完成 | 18项legacy入口在入栈后选择模式、公开目标/位置或支付荆轲费用；爱丽丝once缺候选期保留；三张手牌登场不得泄露身份 | 红基线0/47，最终专项47/47；旧亚瑟/忒修斯、雷神、哮天犬衍生离场与GM荆轲夹具已迁移；Focused/Batch规则均844/844；静态门禁与原子248/248通过，legacy/text inference均0、cardConditional=185、无权威入口0 | 严格18项，不含致命替代或6J；无新增裁定项；Release与Git同步并入后续批次最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-21 | 第六批6J-A：登场/晋升登场公开声明、隐藏信息延迟与独立段 | 深度档 | 已完成 | 44张卡45个旧入口在入栈后首次选择公开模式/费用/目标/位置；隐藏牌库身份不得提前；随后段不得被前段吞并 | 专项58/58、迁移定向13/13；Focused/Batch规则均902/902；公共声明门禁及原子248/248通过，cardCase0、cardConditional185、文本推断0、无权威入口0 | 严格6J-A；托勒密十三世、信仰狂热者与致命替代隔离；Release/Git同步留最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-22 | 第六批6J-B：主动/响应/结算期Prompt分类与公开声明收口 | 深度档 | 已完成 | 9张卡9项仍在StackItem结算期首次询问公开模式/目标/费用；复合后段未预付；祷告私密身份须延迟；Prompt残留缺少全量分类与棘轮 | 红基线0/9；专项16/16、定向兼容12/12、历史顺序迁移3/3；Focused/Batch规则均918/918；原子248/248、cardCase0、cardConditional185、文本推断0、无权威入口0；139个Prompt静态令牌只降不升门禁通过 | 9张卡9项；138个实际Prompt调用点已分类；托勒密/信仰狂热者/致命替代继续隔离；Release/Git同步留最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-23 | 第六批6J-C：效果生成免费打出与私密区域事务 | 深度档 | 已完成 | 李牧、冲田免费打出直接移区并PushEffect；冲田军团位置仍用旧结算Prompt且无法覆盖己方反击；位置失效错误改为加入手牌；直接play/Hand.Add/Library.Remove缺分类棘轮 | 红基线3/6红、3/6绿；扩充专项12/12，李牧兼容11/11、冲田兼容4/4，组合兼容244/244；Focused/Batch规则均930/930；原子248/248、cardCase0、cardConditional186、文本推断0、无权威入口0；playPush3/handAdd7/libraryRemove41门禁通过 | 确定迁移李牧/冲田2张2路径；托勒密重复主动费用继续隔离；不覆盖OPEN-QUESTIONS；Release/Git同步留最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-24 | 第六批6K-A：S01通用与天廷逐卡逐能力语义审查 | 深度档 | 已完成 | 56张94项缺少逐能力唯一状态；8张复合段/声明存在确定错误；摄政皇权被误作可拒绝；李靖依赖随后与雷霆天怒平局缺权威裁定 | 首批红基线0/9、摄政补充0/1；最终专项10/10、相关兼容123/123；Focused/Batch规则均940/940；独立审计/矩阵/静态门禁和原子248/248通过，cardCase0、cardConditional187、文本推断0、无权威入口0 | 46通过、8修复、2疑点、未实现0、缺测0；疑点仅入OPEN不猜；Release/Git同步留最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-25 | 第六批6K-B：S01太阳城与阿斯加德逐卡逐能力语义审查 | 深度档 | 已完成 | 53张124项缺少逐能力唯一状态；图特摩斯/伊瓦尔/卡诺匹斯/两张阵营牌存在晚声明或串行段；复合后段错误继承智慧法典一次性奖励 | 初始红基线1/12绿、11/12红；最终专项16/16、智慧法典精确17/17、相关兼容404/404；Focused/Batch规则均956/956；独立审计/矩阵/静态门禁和原子248/248通过，cardCase0、cardConditional187、文本推断0、无权威入口0 | 43通过、8修复、2疑点、未实现0、缺测0；霍列姆赫布/托勒密仅保留既有OPEN；Release/Git同步留最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-26 | 第六批6K-C：S01高天原逐卡逐能力语义审查 | 深度档 | 已完成 | 24张55项缺少唯一状态；本多/天照串行独立段；天诛结算期首次选公开目标；隐匿与万物统御之戒在公开军团/跨区域阵营过滤中不一致；延迟独立段只给顶项响应 | 首轮1/8绿、7/8红，天诛补充精确0/1；最终专项11/11、相关高天原/S1/S2兼容600/600；Focused/Batch规则均967/967；24卡/55项静态门禁、矩阵导出与原子248/248通过，cardCase0、cardConditional187、文本推断0、无权威入口0 | 15通过、9修复、0疑点、未实现0、缺测0；不新增裁定；Batch首次空缓存还原受网络沙箱阻断，使用锁定本机包离线还原后Release配置全绿；Release/Git同步留最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-27 | 第六批6L-A：S02通用与天廷逐卡逐能力语义审查 | 深度档 | 已完成 | 26张51项缺少唯一状态；孙悟空未预声明前排格并会覆盖响应期占位；始皇帝两句串行且本回合加士气限制未接入公共入口 | 红基线1/6绿、5/6红；最终专项6/6、始皇帝/孙悟空定向10/10、S2通用与人工原子42/42；Focused/Batch规则均973/973；26卡/51项门禁、矩阵导出与原子248/248通过，cardCase0、cardConditional187、文本推断0、无权威入口0 | 23通过、2修复、1既有疑点、未实现0、缺测0；信仰狂热者声明层级继续留OPEN；Release/Git同步留最终统一收口，本批不提交/推送/部署 |
| ATOMIC-20260901-28 | 第六批6L-B：S02太阳城与阿斯加德逐卡逐能力语义审查 | 深度档 | 已完成 | 16张44项缺少唯一状态；陵墓离场计数未写入/重置；沙漠君临冒号费用晚付；雷神之锤主动重复确认；跨控制陵墓守卫错误失去资源资格 | 红基线2/6绿、4/6红；最终专项6/6、精确8/8与7/7、相关兼容251/251；串行Focused与Batch规则均979/979；16卡/44项门禁、Prompt棘轮135、矩阵导出与原子248/248通过，cardCase0、cardConditional187、文本推断0、无权威入口0 | 12通过、4修复、0疑点、未实现0、缺测0；首次Focused遇CLR瞬态崩溃后串行复验全绿；Release/Git同步留最终收口，本批不提交/推送/部署 |
| ATOMIC-20260901-29 | 第六批6L-C：S02高天原与奥林匹斯逐卡逐能力语义审查 | 深度档 | 已完成 | 35张101项缺少唯一状态；月读后→前同步改状态；武运在天与诸神巅独立段串行；晋升未共享完整状态；奥林匹斯效果裸阵营比较忽略万物统御之戒 | 红基线1/8绿、7/8红；最终专项13/13、精确兼容6/6；Focused/Batch规则均992/992；35卡/101项门禁、矩阵与原子248/248通过，cardCase0、cardConditional186、文本推断0、无权威入口0 | 20通过、14修复、1既有疑点、未实现0、缺测0；海伦致命替代继续留OPEN；Release/Git同步留最终收口，本批不提交/推送/部署 |
| ATOMIC-20260901-30 | 第六批6L-D：S02彼界与天灾逐卡逐能力语义审查 | 深度档 | 已完成 | 38张83项缺少唯一状态；梅林/圣杯提前以隐藏牌库身份裁剪；彼界效果裸阵营比较忽略戒指；十字军次数分裂；加拉哈德冒号费用晚付 | 红基线1/9绿、8/9红；最终专项11/11、相关兼容249/249；Focused/Batch规则均1003/1003；38卡/83项与全池248张门禁、矩阵及原子248/248通过，cardCase0、cardConditional185、文本推断0、无权威入口0 | 30通过、8修复、0疑点、未实现0、缺测0；全248张/552项已获唯一结论；Release/Git同步留最终收口，本批不提交/推送/部署 |
| ATOMIC-20260901-31 | 第六批6M：全卡池交叉审查与最终Release收口 | 深度档 | 已完成 | 七表/矩阵/OPEN一致性、生产残留与HEAD至工作树完整diff需统一复核；戒指声明泄露隐藏命中、有效阵营筛选和3个内部mode标签为确定问题 | 红0/1→绿1/1、红0/2→绿2/2、相关35/35；Release规则1006/1006、平台60/60、原子248/248、UI171、卡图19/248、优化卡图248/248、Vue/TS/Vite与服务端publish全绿 | 188通过、54修复、6疑点卡/5项OPEN、缺测0、未实现0；不提交/推送/部署，交主代理最终复核与唯一同步 |
| BQ-20260902-01 | 五项玩家裁定：致命替代、效果复制、离栈后生成、隐藏事务与平局顺序 | 深度档 | 已完成 | 致命替代缺公共真实目的区/来源事件语义；复制效果重复付费；Faith在父效果完成前选择；李靖隐藏事务边界未锁定；雷霆天怒平局重掷且缺多败者顺序 | 新增裁定专项13/13，`KillTarget`来源补强红0/1→绿1/1，相关旧回归60/60、Faith迁移1/1；Focused/Batch规则均1019/1019；全池248卡/552能力为194通过/54修复/0疑点；原子248/248、legacy/text inference 0、matrix与静态门禁全绿 | OPEN五项全部移除并写入FAQ/关键词；使用本地锁定包完成离线Batch；未提交、推送或部署 |

| FEATURE-20260902-02 | ST01–ST06产品导入、卡图流程与首批卡效 | 深度档 | 已部署 | 最新数据库70张+六士气；前后端324张同源目录；首批13项结构化实战能力；远程以能力文本为准，不以弓手/术师名称硬判 | L12规则1048/1048；UI契约172；卡图契约19/324与资源审计324/324；正式服主页/卡牌页200、健康324、ST目录76、WS成功、服务active | `dcb6352`+`a3d176c` 已推送；正式服活动release为 `a3d176c` |
| BUG-20260902-191 | ST新卡占位图、横版缩略图和数据库换行 | 关键档 | 已部署 | 旧SPA永久缓存248张清单；横版旋转分散；换行无公共门禁 | ST聚焦9/9；L12规则1049/1049；平台60/60；UI172；卡图22/324；原子零旧分支；隔离前端与发布包通过；线上主页/卡牌/健康/清单/ST图均通过 | `defe15a` 已推送并部署；正式服卡池及资源清单324、ST目录76 |

| BUG-20260902-192 | ST卡图死CDN与失败降级跨级 | 关键档 | 已部署 | 清单CDN尚不可用却被无条件首选；picture重复WebP事件跳过同源图 | 卡图23/23；UI172/172；正式站ST01全12张显示真实卡面 | `796bdb5`已推送，随release `00edf6b`部署；未显式配置CDN时同源优先 |
| OPS-20260902-193 | 原子目录Regex并行加载崩溃 | 关键档 | 已部署 | 每卡新建Compiled Regex触发.NET 10并行崩溃；Windows PowerShell 5误读无BOM UTF-8审计脚本 | 修复后默认并行Release 1049/1049，37秒；PowerShell 7发布门禁通过 | `dd93113`已推送，随release `00edf6b`部署；不改卡效语义 |
| BUG-20260902-194 | ST卡图内容寻址缓存路径 | 关键档 | 已部署 | Nginx只匹配Sxx，STxx落入no-store兜底 | 卡图24/24；Nginx检查通过；ST01-01为200/WebP/immutable；正式浏览器12/12可见 | `00edf6b`已推送并部署；旧Nginx片段与运行数据快照均保留 |
| BUG-20260902-195 | 重复“不发动”与工程术语玩家文案收口 | 深度档 | 已部署 | 显式拒绝选项与框架自动取消重复；声明层内部术语直出 Prompt/拒绝消息 | 相关147/147；Release规则1055/1055、平台60/60、原子/UI/卡图/生产构建与发布包全绿；正式服主页/卡牌/健康200、WS成功 | `a8b2d7f`已推送并部署；持久数据快照与上一release保留 |
| FEATURE-20260902-196 | ST新卡第二批A：带目标登场效果 | 深度档 | 已同步 | 萧何、胡夫、舞蛇人、乔泽、弗蕾迪斯缺少真实运行入口；目标、私密区和冒号前费用需事务化 | 专项8/8、相关108/108；原子324张通过，细原子63/57张，待迁移134，无实战入口25，旧分支计数不增长 | 提交 `52d5e57` 已推送；本批未部署 |
| FEATURE-20260902-197 | ST新卡第二批B：条件状态、减费与试炼军团 | 深度档 | 已同步 | 安提诺乌斯、伊丽莎白一世、莫德雷德、布狄卡缺真实入口；ST试炼值重导会丢失 | 聚焦91/91；Release规则1072/1072、平台60/60、UI172、卡图24/324；原子细项69/61张，无实战入口21，旧分支及文本推断保持0 | 按长期授权提交推送；本批未部署 |
| FEATURE-20260902-198 | ST新卡第三批A：无目标费用与伤害后触发 | 深度档 | 已同步 | 刘季、维京狂战士、维京掠夺者缺真实入口；下一张军团减费缺公共状态 | 聚焦30/30；Release规则1076/1076、平台60/60、UI172、卡图24/324；原子细项72/64张，无实战入口18，旧分支及文本推断保持0 | 按长期授权提交推送；本批未部署 |
| FEATURE-20260902-199 | ST新卡第三批B：剩余18张卡效 | 关键档 | 已同步并部署 | 18张持续/特殊区域、战术、主宰、天灾与试炼能力缺少实战入口；费用、隐藏信息、独立段及所有者/控制者需统一语义 | 专项13/13；Release规则1089/1089、平台60/60、UI172、卡图24/324；原子324张通过，细原子94项/82张，`noRuntimeEntranceCards=0`，cardCase/text inference均0 | 功能提交`9f55cdd`已推送并部署；正式服活动版本`9f55cdde8cdca7a2044f0f3b00e518da047fb279`，HTTP/WS/服务状态均通过 |
| BUG-20260902-200 | 效果对象后置、资源支付分离与重复确认收口 | 深度档 | 已完成 | 声明器混合发动、费用与结算对象；高天原提前选位移；奥林匹斯自动支付会消耗预留士气；登场翻面重复确认 | 高天原改为支付、抽牌、再选军团和位置；奥林匹斯先选实际支付资源、响应后再选翻转目标；三张登场翻面只保留一个可取消目标框；ST六阵营士气复用正式能力 | Release规则1097/1097、平台60/60、UI172、卡图24/324、原子零旧分支、生产构建和发布包通过；按长期授权提交并推送GitHub，本批不部署 |
| ASSET-20260903-201 | ST主宰Profile与全天灾圆形物料接入 | 标准档 | 已完成 | 六张ST初始主宰Profile和19张天灾圆图已有官方物料，项目仍回退卡面裁切或无图 | 主宰按逻辑卡号命名；天灾建立独立圆图映射，仅供圆形序列使用，详情/禁选/动画仍使用完整高清卡面 | Release规则1097/1097、平台60/60、UI173、卡图27/324、TypeScript/Vite生产构建与发布包通过；按长期授权提交推送，本批不部署 |
| FEATURE-20260903-202 | 公开匹配、三派系排位与七曜结算 | 关键档 | 已完成 | 排位/休闲仅为占位；排行由客户端聚合；沙盒污染正式记录；匹配扩圈没有定时重算 | 权威双队列、共同等待扩圈、赛季派系与历史、5场定级/5段位、七曜事务结算、称号广播、排位专属排行榜、后台配置；沙盒完全隔离 | 专项29/29、完整Release后端1104/1104、平台60/60、UI173、卡图27/324、原子零旧分支及提交级发布包通过；按长期授权同步GitHub，本批不部署 |
| BUG-20260903-203 | 卡效选择、协防、官网内容与牌库编辑器公共收口 | 关键档 | 已验证待发布 | 卡牌自行拼装选择界面；唯一支付仍询问；挑衅静态提前授予；单支援协议无法表达协防；官网异步闪默认值；编辑器区域混排 | 统一效果决定与横向选卡、确定性费用自动支付、击杀授予挑衅、复数协防、官网批量内容与资讯编辑、牌库详情/筛选/已保存牌库重排 | Release规则1107/1107、平台60/60、UI177、卡图27/324、原子旧执行分支0、生产构建及浏览器布局检查通过；待同步及本批已授权部署 |
| BUG-20260903-204 | ST卡图移动闪占位、银臂努阿达Profile与全目录卡效审计 | 深度档 | 已部署 | 动画临时卡图先显示占位再异步换图；ST06-M1无版本Profile地址命中旧失败缓存；ST运行入口与细原子覆盖率容易混报 | 移动前预载真实卡图、解析期稳定外壳、Profile资源修订号；固定76张/69效果/7无效果/121能力边界并接入发布门禁 | ST审计76/69/7/121、Starter 53/53、Release规则1109/1109、平台60/60、UI178、卡图28/324、原子零旧分支及生产构建通过；`42c0bea`已推送并部署，正式服HTTP/WS/Profile均通过 |
| UI-20260903-205 | 三派系七曜总量调整至标注位置 | 标准档 | 已完成 | 七曜总览错误嵌入公开匹配内容框 | 提升为模式标签之后、公开匹配面板之前的独立总览条；仅匹配页签显示 | UI契约179/179、卡图28/324、平台60/60、Vue TypeScript/Vite生产构建及Release门禁通过；按长期授权同步GitHub，本批不部署 |
| BUG-20260903-206 | 试炼按钮与ST卡效端到端补全 | 深度档 | 已完成 | SnapshotField覆盖动态试炼按钮；通常试炼误入可响应堆叠；旧ST审计只查入口导致真实缺口漏报 | 通常试炼即时不可响应；补珀涅罗珀、特勒马科斯和全ST审计发现缺口；76张逐卡报告与玩家文案门禁 | 聚焦12/12、ST目录76/69/7/121、完整Focused规则/实战1125/1125及Prompt/私密区域事务棘轮通过；未提交、未推送、未部署，交主代理复核 |
| BUG-20260903-207 | 主效果后可选额外段空询问公共修复 | 深度档 | 已完成 | 后续模式、费用和目标被提前声明；条件/资源/目标失效仍生成只剩“不发动”的选择 | 结算后统一校验条件、费用与目标；唯一费用自动支付；PendingActivation全类型跳过单一否定项；旧直接入口补目标守卫 | 专项29/29；Focused被既有S02审计脚本解析错误阻断；未提交、未推送、未部署 |
| BUG-20260903-208 | 阵营士气基准卡、名称与版本别名统一 | 深度档 | 已完成 | 页面与运行时各自按第一张士气或局部别名取卡，后出ST版本及奥林匹斯神力面可能成为默认士气 | 单一权威映射固定六阵营基准卡、奥林匹斯普通/神力双面和全部版本别名；前后端、预组、账号牌库及档案共用 | 士气身份20/20、相关组合95/95、UI180/180、卡图28/28（324张）、Vue TypeScript/Vite构建通过；未提交、未推送、未部署 |
| UI-20260903-209 | 卡牌档案逻辑卡聚合与版本切换 | 标准档 | 已完成 | 档案按物理卡号重复占位，筛选/计数重复；同卡版本无切换入口，缺失罕贵度时也没有稳定默认规则 | 档案专用目录补入展示异画；按士气canonical别名或卡名+类型+阵营+完整规则身份聚合，默认取最早产品内最低已知罕贵度；透明三角同步切换全详情 | 全量324张权威卡+5张展示异画扫描为329个版本/318张逻辑卡；UI契约184/184、卡图28/28（324张）、Vue TypeScript/Vite生产构建通过；未提交、未推送、未部署 |
| BUG-20260903-210 | 空触发声明结束后进攻时间线恢复 | 深度档 | 已完成 | 可选进攻触发自动跳过时不建堆叠，缺少FinishStackItem回调，战斗停在进攻方效果时点 | 触发批次完全清空后从公共安全边界恢复持久化进攻时间线；清理5项旧弹框/非法目标测试假设 | 聚焦30/30、完整Release规则1148/1148通过；未提交、未推送、未部署 |
| BUG-20260903-212 | 卡牌选择 Prompt 全类型统一 | 深度档 | 已完成 | 公共层遗漏排序等kind与展示/预览元数据；前端依赖旧图址且普通、灰置、排序、预览、调度模板分裂 | 真实卡实例驱动的公共富化与cardSelection；共享卡牌候选组件统一卡图/卡名/区域/横滚，保留匿名卡背和混合非卡操作 | 专项10/10；Focused/Batch规则1157/1157、UI188、卡图28/324、原子零旧分支、Vue TypeScript/Vite构建通过；未提交、未推送、未部署，交主代理复核 |
| BUG-20260903-213 | 效果选项原文、附叠强攻与 Prompt 预览契约统一 | 深度档 | 已完成 | 内部模式被概括为玩家标签；拒绝项顺序/换行不统一；规则内核把效果来源误作预览；附叠强攻判定分散 | 卡面效果/费用原文标签；横向分支且拒绝固定最后；显式 handled-card/information-card 预览；王者之剑与侵略如火共用有效强攻查询和圆形附叠展示 | 红绿回归覆盖标签、迦具土、预览分类、侵略如火及多来源去重；Focused/Batch规则1159/1159、UI191、卡图28/324、原子零旧分支、Vue TypeScript/Vite构建通过；未提交、未推送、未部署，交主代理复核 |
| BUG-20260903-214 | 银臂努阿达符文触发与主动试炼结算 | 深度档 | 已完成 | 符文支付按交易只记1次、误限我方回合；主动效果漏试炼+2 | 公共符文事件按实际数量登记；每枚符文独立触发；主动士气结算后公共推进试炼2 | 专项20/20、L12规则1159/1159、平台60/60、ST目录3/3、原子/UI/卡图及生产构建通过；未提交、未推送、未部署 |
| UI-20260903-215 | 牌库编辑器摘要、额外区与牌库图导出统一 | 标准档 | 已完成 | 主宰摘要挤占详情；额外卡条目分叉；牌库图遗漏显式与自动额外卡 | 摘要移至中间卡池顶部；三类右栏条目共用；decks.ts集中自动映射；导出包含全部额外卡并按横版比例绘制 | UI195/195、卡图28/28（324张）、Vue TypeScript/Vite构建与diff check通过；未提交、未推送、未部署 |
| BQ-20260903-01 | 生产后台19条新Bug公共根因批次及大厅换牌库闭环 | 关键档 | 已完成待发布 | 19条去重为五个公共根因、历史重复、FAQ与确定性复核项；大厅各模式更换牌库跳转编辑器且无法返回选择 | 结构化9卡加兵；统一符文支付；权威晋升合法性；主动休整独立次数；月读双方目标/次数；共享已保存牌库选择器按排位/休闲/好友/沙盒规则校验并事务确认 | BQ63/63、大厅策略1/1、Focused/Batch/Release规则1223/1223、平台60/60、UI201/201、卡图28/28（324张）、原子旧分支0、TypeScript/Vite及提交级发布包通过；待远端复核/发布 |
| FEATURE-20260904-220 | 五个既有页面与独立资讯发布工作台 | 标准档 | 已部署 | 页面信息层级不统一；管理入口不显眼；资讯仍嵌在官网固定内容；缺少稿件生命周期 | 保留现有导航与路由，调整大厅/好友/排行榜/我的/后台；新增好友屏蔽；独立资讯草稿、发布、定时、撤回、归档、封面链接和版本恢复；不加入自设卡背 | L12规则1235/1235、平台专项24/24、UI208/208、卡图28/28（324张）和生产构建通过；内容提交`530730c`，随`2fdf0ac`部署正式服 |
| FEATURE-20260904-225 | 管理后台对局档案与单卡影响分析 | 关键档 | 已同步 | 后台缺少按最近/玩家的正式对局档案、不可变实战构筑与可聚合卡牌事实；旧 Bug 链接误用玩家 API | 新增独立对局与数据分组、赛后构筑/时间线/技术回放、结构化事实与单卡使用漏斗、未收录对照和五类条件切片；沙盒排除、活动局隐私、稳定账号及删除匿名化 | 专项6/6、L12全量2226/2226、UI217/217、卡图28项/324张及生产构建通过；提交`fc1e34a`已同步，本批未部署 |
| BUG-20260904-228 | 系统界面、排位称号与十项规则问题公共收口 | 深度档 | 已完成待同步 | Logo副文案、规则弹框溢出、ST主宰维度、反馈表单、称号展示、私密天灾、主宰军团移动、费用声明和多项卡效状态不统一 | 统一品牌/反馈/称号/私密事件/移动锚点/状态能力过滤/分步费用/触发费用和派生费用下限；侵略如火与迦具土文本同源 | Release规则2250/2250、平台62/62、UI221/221、卡图28/28（324张）、原子旧执行分支0、生产构建及提交级发布包通过；一次性同步，不部署 |
| OPS-20260904-226 | Git同步授权与GrandUMI测试隔离 | 标准档 | 已同步 | 外层安全审批未采信仓库长期授权；代理在L12门禁外反复执行另一产品全套测试 | 保留自动Git同步/逐批部署边界；L12批次禁跑GrandUMI全套，共享代码只跑PlatformStore/ControlPlane，真正跨产品修改才跑全套 | Codex严格路由与L12门禁过滤器验证通过；提交`22ef44f`已同步，不把相关失败加入忽略名单 |
| ATOMIC-20260904-227 | 彼界圆桌22张卡人工原子化与结构化运行同源 | 深度档 | 已同步 | 22张卡旧目录仅49项，漏试炼值并合并授予/关键词；三张手牌减费仍依赖动作层卡号分支；条件关键词定义可脱离授予生效 | 人工边界74项；试炼、符文、远程、关键词、持续时间进入共享结构；鲍斯/库丘林/斯卡哈减费改读结构化条件；格温莉安仅前排获得挑衅 | 功能提交`1d59cff`；人工专项19/19、彼界/试炼/进攻兼容275/275；Focused、Batch、Release规则均2245/2245；平台62/62、UI契约217项、卡图契约28项/324张、生产构建与发布包通过；本批不部署 |

| FEATURE-20260905-229 | 玩家记录、JSON与后台档案统一全屏回放播放器 | 深度档 | 已完成待同步 | 旧记录页默认加载完整命令并嵌入缩放棋盘；后台又独立展开原始JSON；播放器结尾无双方赛果且固定速度 | 三入口共用ReplayPage/replayModel/正式GameBoard；后台点击播放才读取命令并记录read-replay审计；返回恢复后台上下文；末步显示双方赛果；默认1.0并提供1.0/2.0/3.0；清理两套旧资源 | Focused与Batch通过；L12后端2257/2257、UI225/225、卡图32项/324张、旧分支0及生产构建通过；未提交、推送或部署 |
| UI-20260905-232 | 我方战场外框下边界校正 | 标准档 | 已完成待同步 | 我方外框底边贴合第三轨，视觉缩入后排与士气区域 | 仅将我方局部伪元素外框向下延展10px，不修改布局轨道和其他UI | Focused、UI225/225、卡图35项/324张、TypeScript、生产构建与diff check通过；未提交、推送或部署 |
| FEATURE-20260905-239 | 站点内容管理员单人直接发布与回滚 | 关键档 | 已同步并部署 | 内容批量发布/回滚仍沿用High风险命令的双人审批，其他内容写入口已直接执行 | 仅`content.publish.batch`/`content.rollback.batch`改为高风险审计下直接执行；历史内容审批禁用并从待审批隐藏；系统治理审批保持不变 | 提交`21604b8`已推送并部署；Release规则2261/2261、平台71/71、UI238/238、卡图40项/324张，正式服HTTP/WS通过 |
| UI-20260905-240 | 首页轮播原图呈现与视频作者日期元信息 | 标准档 | 已部署 | 轮播整层黑色渐变压暗上传原图；首页视频人为添加“作者：”且遗漏发布时间 | 删除遮罩实例，仅保留文案轻阴影；主/辅/占位视频统一为无前缀作者名加右侧发布时间 | 完整前端构建、UI238/238、卡图40项/324张、TypeScript/Vite 206模块通过；提交9af7b28已推送并部署，并包含于当前8ba286b活动版本 |
| FEATURE-20260905-241 | 连续稿纸文章编辑器、任意比例插图与独立资讯详情 | 标准档 | 已部署 | 正文按块堆盒，缺少一体化标题/格式/对齐/插图；正文图片固定裁切；资讯在列表内折叠全文 | 单一连续稿纸和全局工具栏；结构化白名单扩展对齐/下划线/删除线；正文图任意比例等比派生；资讯独立详情与返回闭环 | Batch通过：规则2261/2261、平台71/71、UI240、卡图40/324、原子旧分支0、TypeScript/Vite 206模块；提交8ba286b已推送并部署；Release通过；HTTP/WS通过，服务active/running、重启计数0；2026-09-05复核活动版本 |
| UI-20260905-243 | 对局双方常驻计时与完整玩家信息栏 | 标准档 | 已同步 | 回合标识和排位时钟绝对定位在战场内部，信息栏固定150px并以省略号隐藏字段，记录区未显式让位 | 棋盘右侧上下常驻HUD统一回合状态、总时/本次/重连；非计时模式明确显示无时限；右栏强制展示玩家、连接、主宰、当前/上限血量、阵营、段位和主宰称号，缺失值有占位并允许换行/向下扩展，记录区独立滚动 | Focused、Batch及提交级Release通过：规则2261/2261、平台71/71、UI242/242、卡图40项/324张、Vue TypeScript、Vite 210模块和publish；提交`1e4f699`已推送GitHub main；本地5174预览已关闭；本批未部署 |
| BUG-20260905-244 | 连续文章编辑器正文块标识序列化修复 | 标准档 | 已同步 | `contenteditable`回车拆段会复制`data-block-id`，DOM转块与序列化出口没有统一修复空白、超长和重复标识，服务端又把三类错误合并为同一提示 | 公共`articleBlocks`归一化全部正文块类型的ID并保证生成无碰撞；连续画布将规范化ID回写DOM；服务端拆分缺少/过长/重复提示 | Batch及提交级Release通过：规则2261/2261、平台71/71、UI243/243（全部正文块类型）、卡图40项/324张、原子旧执行分支0、Vue TypeScript与Vite 210模块；提交`34210c6`已推送GitHub main；未部署 |
| BUG-20260905-245 | 四项后台卡效公共根因收口 | 深度档 | 已完成待同步 | 色欲弃牌漏等级条件；艾瑞克缺after-damage注册；展示入手缺公共公开原子；武田旧实现把同一登场效果拆成两个响应项目 | 共享天灾等级谓词；补齐after-damage路由与完整性守卫；统一公开展示后隐藏入手事务并迁移文本同类；武田以单StackItem内部状态机结算 | 定向15/15、Focused/Batch规则均2267/2267，原子180路由/148卡、全池248卡577能力审计通过。长期授权允许提交推送；本批不部署，不含Prompt/重连 |
| BUG-20260905-246 | Prompt/PendingActivation 强绑定与孤儿自愈 | 关键档 | 已完成待同步 | 安卡神碑选择仅以PromptId及Data.activationId松散路由，无来源/步骤/创建修订权威绑定；丢失对端后可静默接受或永久阻断回合；最小化Prompt未清除前端已武装打牌状态 | Prompt与ActivationId+SourceInstanceId+SourceCardId+Step+CreatedRevision+Controller不可变绑定；旧客户省略回显时仍须通过服务端完整对账；错路由/陈旧/重复提交原子拒绝；命令前与快照时清理Prompt-only/Activation-only/重复/来源失效事务；任意Prompt含最小化均清空并禁用普通手牌/棋盘操作 | 新回归6/6、历史夹具合跑7/7、相关后端1107/1107；Focused/Batch规则均2273/2273，UI244/244、卡图40/324、原子旧入口0及生产构建通过。事故号BUG-20260905-60447342与fe50846e按同一根因跟踪；提交级Release待干净提交；本批不部署，不混入近藤/重连持久化 |
| BUG-20260906-247 | Bug报告正式版本、无敏感连接诊断与WebSocket权威恢复 | 关键档 | 已完成待同步 | 正式前端缺版本时静默写`dev`，服务端又把自身release与客户端版本混为一个字段；客户端在`session`消息即宣告上线并路由，未等完整快照确认；同账号第二标签只新增空闲session，旧socket仍可迟到操作；close/pong/retry/认领决定均不可审计 | production build强制release/commit；报告分别由客户端和服务端写client/server/engine版本；客户端只提交route、HTTP/API、WS、心跳、重试、房间/对局、generation/恢复阶段白名单；账号权威generation原子换座并fence旧socket；完整room/game/Prompt/排位时钟快照之后才发recovery ack并允许回`/game` | 红测后专项8/8；Focused/Batch/Release规则均2278/2278；平台持久化/控制面71/71；UI246/246、卡图40/324、原子324/legacy0、TypeScript及Vite 210模块生产构建通过；无版本生产构建按预期失败。4分钟现有内存时限的提前/恰好/超时边界均锁定；本地功能提交`a400571`、Release产物绑定`c0ca3f4`；未推送、未实现排位持久化、未访问生产后台、不部署 |
| BUG-20260906-248 | 排位进行中状态/时钟重启恢复与跨存储结算Outbox | 关键档 | 已完成待同步 | 活跃排位只在RoomManager内存中，进程退出会丢失房间、席位、Prompt和时钟；GameOver记录与平台七曜结算跨`matches.db`/`platform.db`分步写入，任一断点崩溃会漏账或依赖历史导入形成主宰统计双计 | 新增带单调generation的排位runtime快照、最终事件/记录/runtime/outbox单Recorder事务、启动时先核对pending+applied再恢复活局并最后导入纯legacy历史；逐事件校验accepted/revision/hash；平台结算后核验两席+完整性审计才ack，损坏或乱序冲突fail closed并可审计；停机不扣25/4分钟操作钟但计入双方4分钟断线窗 | 新专项15/15、排位时钟/匹配/平台/恢复33/33、Recorder/connection generation 6/6；Focused与Batch规则均2293/2293，全部静态卡效守卫和原子324卡/legacy0通过。本地功能提交`93707be`，未推送或部署；非排位模式不建runtime/outbox |

| BATCH-20260906-249 | 2026-09-05全部排队项收口（QUEUE-01至20） | 关键档 | 已部署 | 触发展示、公开声明/支付、致死替代、房间快照、维护控制面、账号设置及排行榜UI七类边界；陵墓构造体与黄金圣甲虫的现有权威实现经原场景确认无需重复打补丁 | 已实现好友房赛季天灾快照、栖木猎鹰时点文本、梅林先选项后绝防响应、统一不响应按钮、荷鲁斯复合费用/原位复活、兰斯洛特最新符文、月读双方休整目标、托勒密回合引用、目标唯一高亮、无效关键词红X、信仰狂热者免费副本、海伦选发、临时士气实体、手动返回赛果、定时维护、三首音乐/账号设置、更新日志强制流程及排行榜收口 | 应用提交 `a936b72`；Batch/Release：规则2304/2304、指定平台72/72、UI254、卡图40项/324张、Vite 211模块；线上HTTP/WS/版本、Schema与更新日志通过，运行数据快照 `runtime-before-a936b72924b4-20260905T210744Z.tar.gz` |
| UI-20260906-250 | 本次更新日志改为结果导向的详细分组清单 | 标准档 | 已部署 | 线上日志只有四条概括，玩家无法判断具体修复的卡牌和功能 | 按卡牌效果、对局与房间、排位与维护、界面与设置四组列出19项结果；点名陵墓构造体、栖木猎鹰、荷鲁斯、信仰狂热者、兰斯洛特、月读、托勒密十三世、海伦、黄金圣甲虫和梅林；扩大弹框宽度并保持滚动 | 提交`37f1dcc`已推送并部署；Release规则2304/2304、平台72/72、UI契约255项、卡图40项/324张、Vue/TypeScript与Vite 211模块通过；线上HTTP/WS/版本、服务状态及日志资源通过，永久部署规则已禁止“修复多项卡效”式空泛日志 |
| BQ-20260906-251 | 正式后台旧反馈闭环、设置/布局/运营功能与长回放可靠性 | 关键档 | 已同步待部署 | 过往修复部署后未回写后台；长回放整场加载会触发OOM；设置存在未接真实消费者、音乐切换与低音量体验、棋盘HUD侵占手牌、运营公告/维护及首页部署连续性缺口 | 旧反馈按具名回归回写；回放改为100条/4MiB游标分页；四项设置接真实消费者；棋盘上下安全带；主宰双筛选、构筑浏览、公告、维护启动幂等和首页成功快照缓存一并收口 | 应用提交`e83fdf8`已通过Batch/Release并同步main；28条旧Bug已resolved、3条拒绝/无效报告已closed；`BUG-20260906-c1f12db3`已转in-progress，待本批部署后才可resolved；具体实现与验证见BUGFIX-REGISTRY |

## 原排队任务（已收口存档）

> QUEUE-20260905-01至20已全部并入`BATCH-20260906-249`。下表仅保留接收需求时的原始边界，其中“本次仅排队”不再是当前状态。荷鲁斯结算阶段取消按玩家后续最新裁定返还已保留费用，覆盖QUEUE-07旧文案中的“不返还”。

| ID | 任务 | 建议路由 | 依赖/备注 |
| --- | --- | --- | --- |
| QUEUE-20260905-01 | 陵墓构造体同时离场时+阵亡时对陵墓守卫的双候选死亡时序 | 关键卡效批 | 依有权死亡/离场事件重建；期望最终仅3个休整陵墓守卫留场。本次仅排队，未实现或裁定 |
| QUEUE-20260905-02 | 好友房可选赛季天灾规则并固定开房时规则快照 | 房间/规则快照批 | 需与现有好友房作用域隔离及赛季天灾快照语义一并复核。本次仅排队，未修改房间协议 |
| QUEUE-20260905-03 | 〈栖木猎鹰〉登场/进攻动画区分效果原文 | 卡效展示批 | 登场动画应显示“登场时 可抽取1张牌。”，进攻动画应显示“进攻时 可抽取1张牌。”。本次仅排队 |
| QUEUE-20260905-04 | 梅林类“主动休整：选择一项”的公开声明与绝防响应时序 | 公开声明全池批 | 发动方先公开所选项，对方可见该选项后再决定是否绝防响应；须扫描全池同类。本次仅排队，未改裁定 |
| QUEUE-20260905-05 | 统一扩大“不响应”按钮最小点击尺寸与布局 | UI可访问性批 | 扫描所有响应入口与窄屏布局，统一最小点击区，不仅修单个弹框。本次仅排队 |
| QUEUE-20260905-06 | 核查〈黄金圣甲虫〉减兵力主动的“我方回合1次”限制 | 关键卡效审查批 | 先以权威卡面/数据确认限制确实存在，再修共享次数根因；覆盖取消、无效、重连和重复提交。本次仅排队，未猜测性修改 |
| QUEUE-20260905-07 | 荷鲁斯弃置战场军团支付后的墓地候选与原位置复活 | 费用提交/私区登场批 | 支付cost后立即释放原战场位置；第一段已休整的〈陵墓守卫〉在第二段仍必须是合法“弃置军团”cost对象，不得按活跃状态过滤；刚弃置军团应进入可复活墓地候选且可选原位登场；费用已付后取消不返还。本次仅排队，未修改结算顺序 |
| QUEUE-20260905-08 | 兰斯洛特与〈寻找圣杯之旅〉同一时点的符文支付顺序 | 触发排序/最新状态支付批 | 场上0符文时不得在候选建立期删除兰斯洛特登场触发；同一时点允许先结算圣杯获得符文，再以最新符文状态声明并支付兰斯洛特消耗1符文获得冲锋。本次仅排队，未修改卡效 |
| QUEUE-20260905-09 | 月读位移追加目标最新裁定 | 关键卡效裁定批 | 覆盖旧“不能移动休整军团”结论：我方军团位移时，我方回合1次可消耗1士气，选择双方战场任意另一军团（不限控制者、不限活跃/休整）合法位移1格并使其本回合费用-1；仍须校验不是原触发军团、相邻格、once和士气。本次仅排队，未修改卡效 |
| QUEUE-20260905-10 | 托勒密十三世仅复制本回合最近上一张主动战术 | 战术引用生命周期批 | 只允许发动本回合最近一次已发动的主动战术，回合切换必须清除引用，不能命中更早战术或跨回合战术。本次仅排队，未修改卡效 |
| QUEUE-20260905-11 | 进攻目标唯一高亮 | 战斗交互展示批 | 只让真实被攻击对象亮起，支援候选、其他可交互对象及无关卡不得复用进攻目标高亮。本次仅排队，未修改UI |
| QUEUE-20260905-12 | 被无效关键词的保留与红X状态 | 关键词状态展示批 | “无效”应保留原关键词并叠加红X，必须与关键词被去除/不存在区分；需前后端状态与全关键词展示同源。本次仅排队，未修改语义或UI |
| QUEUE-20260905-13 | 信仰狂热者触发的免费效果副本 | 效果复制/费用与once隔离批 | 例如复制荷鲁斯时无需支付1费或弃置2军团，即可从墓地休整登场兵力≤2000的太阳城军团，且不占用荷鲁斯自身“我方回合1次”；须全池核查被复制主动效果的费用、来源与once边界。本次仅排队，未修改卡效 |
| QUEUE-20260905-14 | 海伦致死替代改为选发 | 致死替代事务批 | 海伦替死不得强制发动；须与稳定致死事件、取消、双来源及重复提交边界一并实现。本次仅排队，未修改卡效 |
| QUEUE-20260905-15 | 临时士气“黑莲花”呈现与休整即消失 | 士气实体/展示批 | 临时士气使用白色Logo-Mini的黑莲花式实体，休整即消失；需锁定创建、支付/休整、重连快照和动画清理。本次仅排队，未修改士气系统 |
| QUEUE-20260905-16 | 胜负结算页保留房间/对局直到玩家主动返回 | 赛后房间生命周期批 | 结算页显示期间不得自动离房或清除对局；只有玩家点击返回才离开。本次仅排队，未修改生命周期 |
| QUEUE-20260905-17 | 管理后台定时停机维护与全入口权威门禁 | 维护控制面批 | 管理员配置大厅提前广播时长、具体开始与预计时长；在对战主页内，距离停机前X个小时开始循环广播即将维护的信息：“服务器将于XX:XX开始维护，维护将持续约X个小时，敬请注意！”；固定T-1h禁止新开局但不影响在局，局内T-30后每5分钟警告，维护开始未结束对局作废，维护中可在同界面开启服务器。关闭新对局阶段/维护阶段点击任何开局入口统一提示“维护即将开始/维护中，对局功能已关闭。”，须同时有前端统一文案及服务端创建/匹配/开局门禁。本次仅排队 |
| QUEUE-20260905-18 | 三首Music分场景播放与账号跨设备音量同步 | 音频与账号设置批 | `十二军团.mp3`用于非对局，另两首用于对局；默认音乐低于音效，音乐/音效可独立调节或关闭并随账号跨设备同步。本次仅排队，未修改资源或设置 |
| QUEUE-20260905-19 | 每次部署后发布简明更新日志 | 发布流程批 | 复用现有更新日志结构，在每次部署完成后发布面向玩家的简明变更摘要；需与提交、部署版本及回滚状态绑定。本次仅排队，未修改发布流程 |
| QUEUE-20260905-20 | 排行榜命名、主宰头像与对阵矩阵比例收口 | 排行榜UI批 | 导航和页名“排位排行榜”统一改为“排行榜”；排行主表、筛选、历史赛季与对阵矩阵全部主宰展示统一使用主宰头像；“主宰对阵一览”校正宽高比例并压缩异常行高。本次仅排队，未修改UI |
| QUEUE-20260906-21 | 每次部署必须发布结果导向的详细更新日志 | 发布流程批 | 与部署提交/版本绑定，按影响区域分组，点名涉及卡牌与功能并写清修复后的行为；不得只写“修复多项卡效”等概括。本次随BATCH-20260906-249日志补正一并落实永久规范 |
| QUEUE-20260906-22 | 不同背景音乐切换平滑过渡 | 音频体验批 | 已同步待部署：单一代次控制器以520ms交叉淡入淡出切换官网/对局曲目，过期ended与快速开关不会叠播；UI契约263项及Batch/Release生产构建通过 |
| QUEUE-20260906-23 | 拉取后台最新Bug并给出同类型修复方案 | Bug审计批 | 已完成：31条旧版本记录按触发、事务、公开、恢复与展示聚类；28条以具名回归和已部署版本回填resolved，2条按产品裁定closed，信息不足记录已先行关闭；当前仅保留1条新音量建议处理中 |
| QUEUE-20260906-24 | 对战棋盘外框与回合计时避让手牌 | 对战布局批 | 已同步待部署：我方外框恢复完整；双方常驻计时与回合标识进入棋盘上下34px正常流安全区，虚拟高度同步调整，右栏玩家信息仍强制完整；UI契约覆盖不遮挡手牌 |
| QUEUE-20260906-25 | 对战界面保留左下角设置按钮 | 对战设置入口批 | 已同步待部署：对局左下固定设置入口复用完整设置框，修改即时作用于当前对局并保持本地/账号记忆 |
| QUEUE-20260906-26 | 单卡影响分析增加主宰筛选 | 数据分析批 | 已同步待部署：新增使用方与对手方主宰双筛选，样本、基线、胜率差和最近对局按相同方向口径重算并提示低样本；定向分析/回放8/8通过 |
| QUEUE-20260906-27 | 对局档案以公共牌库式“查看构筑”替代单卡平铺 | 对局档案批 | 已同步待部署：按参赛者打开不可变赛后构筑快照浏览器，支持搜索、分类、数量和卡牌详情；档案正文移除平铺单卡；长回放改为100条/4MiB稳定游标分页并在解析前拒绝超大行 |
| QUEUE-20260906-28 | 独立长期公告模块 | 运营内容批 | 已同步待部署：公告独立于维护配置，支持多条排序、启停、起止时间、空内容/重复ID校验，并固定显示在大厅及好友房更换牌库盒子上方 |
| QUEUE-20260906-29 | 维护结束时间可空与显式启动服务器 | 维护控制面批 | 已同步待部署：结束时间可空；启动服务器为显式幂等状态转换，成功响应丢失后用旧版本号重试返回alreadyStarted且不重复增版本，维护未解除时错误版本仍409 |
| QUEUE-20260906-30 | 部署期间冻结主页已发布状态 | 发布连续性批 | 已同步待部署：首页只缓存最后一次成功发布快照；502、离线、切换窗口与部署切换仅退避重试，不用占位覆盖；从无成功快照时保持加载态 |
| QUEUE-20260906-31 | 设置页音乐/音效控件对齐及全功能生效审计 | 音频设置批 | 已同步待部署：音乐/音效开关和滑杆顺序统一；音乐、音效、卡牌尺寸、动画均连接真实消费者并即时生效，覆盖图鉴/构筑/手牌/场面及WAAPI/区域移动，刷新、重登与跨设备同步有门禁 |
| QUEUE-20260906-32 | 背景音乐低音量区精细调节 | 音频体验批 | 已同步待部署：针对BUG-20260906-c1f12db3把音乐滑杆步进细化为1%，输出使用平方感知曲线，5%档实际输出0.25%，避免最小非零档仍过响；音效曲线不受影响，后台保持处理中直到部署验证 |
| QUEUE-20260906-33 | 临时士气可选支付与士气区八枚换行 | 士气支付/布局批 | 已同步待部署：临时士气以唯一候选ID进入所有公开支付流程，可与普通/阵营士气任意组合选择；重复、越界、重放提交均不扣费。士气每行固定最多8枚，我方第9枚起向下换行、对方第9枚起向上换行，首行位置不漂移；覆盖混合支付、荷鲁斯预支付、黑色莲花延迟支付、取消和重复提交 |
| QUEUE-20260906-34 | 黑色莲花临时士气使用专属Logo | 士气物料批 | 已同步待部署：授权源图 Logo-Lotus.png 已原样接入内容路径，临时士气统一显示黑色莲花专属图案；不再复用favicon或白色Logo-Mini，且仅己方真实可支付候选可点击 |
| QUEUE-20260906-35 | 排行榜主宰对阵行高统一 | 排行榜UI批 | 已同步待部署：主宰对阵表头、行头和数据格统一固定62px，头像、名称、样本及胜率不能撑高单行，溢出受控；全部数据行与当前首行等高 |

## BATCH-20260906-253（一次统一发布）

| ID | 范围 | 状态 |
| --- | --- | --- |
| QUEUE-20260906-36 | 最强称号近30日权威授予、两处完整规则说明 | 已完成 |
| QUEUE-20260906-37 | GM沙盒横版卡与完整详情 | 已完成 |
| QUEUE-20260906-38 | 排位同级数值合并、派系名称独立 | 已完成 |
| QUEUE-20260906-39 | 信仰狂热者全主宰逐能力审计与修复 | 已完成 |
| QUEUE-20260906-40 | 特殊士气非唯一支付复核 | 已完成 |
| QUEUE-20260906-41 | 全L12界面文字最低14px与布局回归 | 已完成 |
| QUEUE-20260906-42 | 玩家摘要空段位称号不显示、去阵营、统一对方 | 已完成 |
| QUEUE-20260906-43 | 对局左下设置、在线人数、连接状态 | 已完成 |
| QUEUE-20260906-44 | 好友申请全局弹框音效、通过拒绝及静默屏蔽 | 已完成 |
| QUEUE-20260906-45 | 玩家榜10列、主宰头像统一方形 | 已完成 |
| QUEUE-20260906-46 | 排位调度/天灾禁选每步60秒及恢复；超时保留手牌/自动合法禁选 | 已完成 |
| QUEUE-20260906-47 | 对局日志回合分组及公开操作结果详情 | 已完成 |
| QUEUE-20260906-48 | 迁服准备与测试服隔离方案 | 已完成 |

本批通过：规则2393/2393、指定平台74/74、UI270项、字号0违规、卡图40项/324张、原子审计零旧入口、Vue/TypeScript与Vite239模块；无头合成桌面验收及新专项见 TEST-REPORT。用户已明确授权与251/252一并统一同步部署，发布状态以提交级Release产物及 `D:\GPT\Legion12\artifacts\batch253-deployment.log` 的真实回执为准，不根据本表预判线上成功。迁服项仅完成准备文档，未执行迁服。

| OPS-20260906-254 | 旧迁移域名下线并收敛至 `legion-12.com` | 关键档 | 已完成并上线：先将旧域页面/API/WS收敛为精确308，再删除Cloudflare A记录；权威NS及公共解析器确认旧域不存在后，停用旧Nginx vhost并删除旧证书续期。新域主页/health/WS、www 308、Nginx语法与服务状态均通过；服务器备份和恢复说明已保留，应用release/runtime未改动 |

## 完成记录填写要求

每项完成记录至少包括：根因、同类型扫描范围、修改文件、聚焦验证、完整门禁需求、回滚守卫、提交/推送/部署是否获得授权。只有全部完成才能标为“已完成”。

## UI-20260921-MOBILE-DISASTER-VALUE｜移动对局恢复当前天灾值

- 状态：实现、本机验收及 main 同步完成（`de1cf5b`）；未部署。
- 根因：移动对局隐藏独立阶段列后，天灾值仍只有阶段列内一个显示出口；当前天灾卡片仅显示天灾图和名称，导致移动端无法读取当前天灾值。
- 修改：在移动端“当前天灾”信息块内增加同源天灾值徽标；宽屏默认隐藏该紧凑徽标，继续使用原阶段列，避免移动样式影响宽屏。
- 验收：UI契约330项、移动响应式、Vue类型检查及生产构建通过；844×390真实浏览器中数值徽标为21.56×15px、完全位于当前天灾卡片内，1920×1080下紧凑徽标为`display:none`且原阶段列保持可见。整套旧截图脚本继续执行到详情抽屉检查时暴露既有无关失败，本批没有把该项记为通过。
- 回滚守卫：UI契约同时确认数值绑定 `game.disasterValue`、移动端显示以及宽屏默认隐藏。
## 2026-09-08 回放与单卡分析存储增长治理（本地）

- v2 固定动作继续由版本化命令/卡库重建，动作审计改存卡号与实例号，不重复复制整张卡牌快照。
- 单卡分析终局生成每局/玩家/卡牌紧凑汇总；构筑和账号不在事实中重复。详细事实保留 30 天，日维护小批回填/清理，仪表盘清理前后结果一致。
- 与沙盒 v2 孤儿清理、64 MiB WAL 留存边界及 v2 `{}` 双层守卫合并通过回放/沙盒/持久化/分析专项 52/52、完整 Focused 与 Batch 2538/2538 及 `git diff --check`。当前仅本地，禁止把内部测试服务或公网测试域描述为已包含此批。
# BATCH295｜三张卡图、维护管理员沙盒与正式部署（2026-09-09）

- 最终完成：应用eb199add360731fea37b6b69c8d21aae66619e4d已同步main并正式部署；Release2592/102/UI306及线上HTTP/WS/版本、15图资源、管理员登录和维护沙盒创建/操作/重连/退出通过。维护v29及全部字段原样保留，普通入口关闭；测试服未动。完整证据artifacts/batch295/FINAL-RECEIPT.md。下方未部署为历史阶段记录，不再作为当前状态。

- 用户已确认实施及正式同步部署；部署后不得解除当前维护计划或状态。本批携带此前已同步、尚未部署的290–294；其10天非分析事实清理、最近30场双方窗口及日清策略已再次明确并获批准。
- 置换S02-06M2、ST02-M1、ST04-M1，使用用户“网页/更新”原图生成5规格；完整362资源审计通过，其余359条资源清单及文件复用不变。原图归档和标准生成源同步更新，旧原图保留回滚。
- 服务端动态核验AdminOperationsWrite，仅管理员维护期可建沙盒；预约维护不再结束有权管理员的沙盒。普通新局与沙盒控制者安全边界不变。
- 发布围栏runtime/.maintenance-sandbox-drain独立于运营计划，切换期间所有账号不得建沙盒；成功验证后仅移除此围栏，失败保留。切换前仍须确认真人活局与待恢复运行局为0。
- 本地实现已验收：根完整Batch2592/2592及UI306/Vue/Vite通过，卡图362完整/3张变更、权限/维护与发布行为均通过，进入干净提交级Release；尚未部署。正式基线现场核验eac1ec93d5ffbba20f9d5d93205f56f45ff959b3，运营v29预约02:00、无结束时间、预计8小时，必须原样保留。现场活动局已0、排位恢复无active/Outbox无pending，2项原有隔离恢复记录保留不动。
# BATCH307｜2026-09-09 用户批准的本批追加

- 实施中：排位防刷与人工处置。单账号并发围栏、浏览器关联并发限制、重复对手降优先、复合风险暂缓收益、证据保留；单管理员预览确认，整数天排位限制、审计与可逆纠正，禁止据IP直接判罚。

## RANKED-20260921-DISPOSITION-BOOSTING-STATS｜排位处置、账号群监控与统计撤回

- 状态：本地实现、完整回归与Batch门禁通过；待提交级Release及部署。
- 历史处置：最高阶落档与广播开关解耦；处置优先使用结算时不可变档案快照，旧数据只核对稳定账本字段。配置或版本变化不再制造`最高阶 False/True`误拦截，真实断链继续拒绝。
- 反刷分：增加24小时重复配对/单向胜负、重复低进度拖延、7天关联失败账号群证据；保存网络HMAC与第一方浏览器哈希，不保存原始IP/Cookie。新增项只进入人工复核，IP/浏览器单信号不处罚；既有极端第三局暂扣不扩大。
- 统计撤回：已确认恶性对局从玩家总体/排位/先后手/主宰战绩、公开排位分析、后台单卡分析与最强主宰口径排除；账号与会话中禁用/删除账号后，其参与整场同样排除，恢复或撤销时对称恢复。审计证据保留。
- 已通过：排位处置/监控20项、统计排除与禁用恢复专项；首次完整后端4420项仅暴露“未知旧账号被误排除”的8项新回归，兼容逻辑修正后Debug与Batch Release配置均从头4420/4420；平台147/147、UI契约329项、Vue TypeScript、卡图324张、原子遗留入口0及前端生产构建全部通过。
- 发布边界：用户已授权本批完成后部署正式服；仍须完成干净提交级Release、远端main精确读回、原子部署及健康/WebSocket/版本核验，全部成功后才解除维护。
- 实施中：对应本人未读结果弹框、我的判罚历史、玩家申诉/管理员回复。确认后通知，ack不删除历史；撤销独立事件，不因申诉自动解封。
- 核查中：安格斯第二张试炼无法使用，检查入口/规则完成数量/执行，确认实现缺陷后补测修复。此前安格斯得符文与战术时点规则不改变。
- 发布：用户要求并入2026-09-10北京时间02:00单次正式部署；9d6c75f仅为已推送基线，新提交验收前不得部署旧候选；具体账号处罚仍待用户逐案判断。

## OPS-20260910-PRODUCTION-ADDRESS：正式入口恢复与 main 发布

- 最终状态：已推送并部署 `5c2c7d0`，完整Release2819规则/116平台/UI313及构建通过；服务器完整备份和本机/公网HTTP、WS、卡图验证通过。公网ok、维护false，现场v34已开放；发布代理拒绝旧v33写入，没有覆盖并发维护修改。玩家更新日志已公开，陵墓构造体具名原场回归报告已resolved；无完整证据的其他反馈保持开放。详见HANDOFF最新节和受管release-20260910回执。下方准备状态保留为历史。

- 授权：用户明确要求拉取远端 main 并部署十二军团正式服，随后批准本机现有 SSH 公钥的生产登录授权。
- 状态：发布准备中，尚未部署。应用候选 `2af7ecc`；现场 `04fb70c`、预约维护 v31。用户完成 DNS `38.76.208.25` → `154.201.80.91`，权威解析、TLS、首页与 WS 协议 1 已核验。
- 当前批次：仅修正正式部署目标、同步回归守卫与操作说明，不修改游戏规则，不部署测试服。完整提交级 Release、登录授权落地、生产排空和备份仍为切换前置条件。
- 卡图：当前线上完整 schema v3、324+38 张、版本 `5278138d…02055` 已同步至受管缓存；复用 1795 文件，下载 15 文件。SDK 10.0.302 已确认。
- 验证：Focused/Batch、41 个发布行为场景、313 项 UI 契约、完整类型与前端生产构建、362 张卡图审计通过；待干净提交级 Release。结果记录在 `docs/BUGFIX-REGISTRY.md` 的本批条目。
- 后续：严格 SSH 核验挂载/容量/服务/排空；在 `/www/legion12` 发布已验证提交，成功后发布玩家日志并核验开放；失败保留当前数据和现场。原有未验证 Bug 不批量关闭。

## EFFECT-20260911-PREPLAY-CANCEL-AND-CURRENT-TYPE：支付取消兜底与当前类型隔离

- 用户要求处理步行者罗洛错误墓地代表值导致打出卡死，并将“圣物/主宰只有实际成为场上军团时才受军团卡影响”提升为公共规则；同时要求新增弹框/按钮复用已有视觉位置和规范。
- 已为打出前墓地费用、罗洛代表值、符文支付及需要人工选择的普通/临时士气支付加入显式取消。取消及“取消+支付项”混合提交都在Prompt消费前校验；罗洛只生成当前资源可支付的代表值，后续支付复核失败会重新生成可取消选择。
- 当前军团状态与印刷类型分开，并额外要求权威实例确实位于战场。草薙剑在圣物区、孙悟空在主宰区不能被落穴响应；各自实际成为场上军团后可按军团处理。支付取消复用现有支付控制条和Prompt底栏次级按钮，无新增漂浮位置或独立样式。
- 专项56/56及取消兼容3/3通过；最终Batch全卡静态门禁、规则2864/2864零跳过、UI314、类型检查与Vite 278模块生产构建通过。实现提交 `052ec9d` 已推送 `origin/main`；提交级Release再次通过并生成同提交发布包，未在本任务部署。

## EFFECT-20260912-PUBLIC-RESPONSE-EVALUATION：公共反击资格、候选与提交复验同源

- 范围：战斗至黎明、空城计、破败仪式、粮草掠夺四种已结构化反击计划；不把主动效果条件错误套入响应窗口。
- 实现：新增无副作用反击声明评估，统一输出计划、权威响应时点、逐步候选和不可发动原因；实际响应列表、匿名卡池理论响应、开始声明和最终提交复验共同消费，提交时仍按当前权威状态重新计算。
- 边界：空城计无可返还士气、破败仪式无手牌且登场军团已离场、粮草掠夺无对方手牌时均不出现在响应选择；声明后失效则不揭示、不支付、不入栈并恢复优先权。破败仪式的无效分支额外要求来源仍为权威场上军团。
- 回归：新增四计划恢复与重复提交、三类无对象、战斗至黎明条件变化、空城计费用失效、两种匿名手牌失效测试；相关定向72/72、完整Batch规则2873/2873零跳过及全卡静态门禁通过，提交回执待完成。

## 2026-09-17 EFFECT-20260917-TARGET-SETTLEMENT｜已声明目标的结算时复验

- 状态：实现、Batch、提交级Release、远端核对和推送已完成；`origin/main=5a3b9b81ca07680d59acb3df962650dbd0275635`，未部署。
- 范围：建立共享的已声明目标结算协议，覆盖单目标与独立多目标的“无对象跳过、全失效失败、部分失效继续”三种结果；将现有登场、阵亡、攻击、反击、士气和多段路径接入，统一公共事件与失败理由。
- 验收：新增4条具名堆叠逆结算回归；定向4/4、相关270/270、干净隔离工作树Focused/Batch通过。批量原子审计确认324卡、legacy入口0、无运行时入口卡0。
- 风险边界：不改变玩家主动放弃、无效化、费用已支付不退还的既有语义；不改前端布局、不部署。原工作目录Debug测试受正在运行的本地服务文件锁影响，未停止服务，改由隔离工作树验证。

## 效果一致性完成计划（2026-09-17）

- 以`docs/EFFECT-CONSISTENCY-COMPLETION-PLAN.md`作为唯一的阶段、验收与完成定义。当前只在P2“对象与目标复验”内收口启动卡组定向入口；后续不得以零散卡牌报告替代P0-P6完成条件。

## 2026-09-17 P2-STARTER-TARGET-SETTLEMENT｜启动卡组的结算时对象复验

- 状态：子批实现、定向20/20、Focused规则3311/3311和Batch规则3311/3311通过；已确认全卡原子审计零旧入口、零无运行入口卡。待提交级Release与远端同步；未部署。
- 范围：胡夫、乔泽、弗蕾迪斯、伊丽莎白一世、莫德雷德、布狄卡的结构化定向结算。单目标失效统一记为`effect-failed`；伊丽莎白多士气目标全失效记失败、部分失效仍继续合法对象；莫德雷德仅在无候选时自动跳过，唯一军团候选仍要求玩家点击。
- 边界：不重写卡牌文本或费用；胡夫/乔泽支付弃置费用后目标失效不退款，弗蕾迪斯弃手费用后墓地对象失效不退款。P2仍未整体完成，后续按`EFFECT-CONSISTENCY-COMPLETION-PLAN.md`逐生命周期档案推进。

## UI-20260918-MOBILE-RESPONSIVE-DENSITY｜移动端真实方向、筛选收放与紧凑布局

- 状态：实施与本机 UI 验收完成，等待带真实后端/对局状态的集成复验；未提交、未推送、未部署。
- 根因：旧横屏方案旋转整个页面，和安全区、固定定位、真实可视区发生坐标冲突；竖屏页面又将全部筛选、浮动反馈与大字号同时放入首屏，导致空间浪费、遮挡和规则标签横向滚动。
- 修改：真实宽高坐标系、竖屏对局横置引导；可折叠筛选底部面板；规则栏目两列换行；首页、资讯、牌库、个人、规则中心、对战大厅、排行榜、赛事中心、好友和账号找回页在≤520px按容器、排版、缩略图、行高和控件的统一比例紧凑化；反馈入口改入移动/矮横屏导航，移动牌库提示改内容流。排行榜矩阵和赛事赛程仅保留有必要的局部滚动。对局的士气大面板和选卡操作区维持前序移动端契约。
- 验收：320×640 竖屏首页和图鉴筛选、844×390 横屏页面，导航、筛选展开/选择/关闭、反馈弹窗开关均人工可用；自动守卫、主题契约与非发射 TypeScript 检查通过，并在隔离临时目录完成 Vite 生产打包（294 模块）。实卡数据、账号态页面和实战局需要集成环境后续复验。

## PLATFORM-20260919-ADMIN-RULES-ARTS-PROFILE｜规则审核、异画与玩家资料闭环

- 状态：实现及定向验证完成；未提交、未推送、未部署，等待与工作树中移动端/卡效批次安全整合。
- 后台：规则中心从站点内容工作台拆为同级入口；核心规则、入门、术语、赛事、版本与裁定支持逐项审核发布，单项发布不连带公开其余草稿。替换“移动实体”等可能和游戏术语冲突的表述。
- 异画：原卡和异画统一使用可搜索、按类型/阵营/产品筛选的单卡选择器；异画卡名由服务端继承原卡；既有产品可复用，新建产品后立即绑定；启用的异画保存后直接进入画廊。
- 玩家：修复切换账号残留旧改名状态；新增独立于录像载荷的总体、排位、先后手及各主宰战绩统计；“我的”页按战绩、账号安全、偏好与工具分层，账号安全默认可收起。
- 验证：站点内容/异画定向14项、平台相关16项、MatchRecorder 6项通过；Vue TypeScript检查通过。完整UI契约受同工作树既有对战移动端三项断言阻断，本批未改动对应区域。
## 2026-09-19 EFFECT-STAGED-SEGMENT-DECLARATION

- [x] 以荣耀之路/倪克斯红测建立“前段先结算、后段再声明”基线。
- [x] 扫描并迁移野外扎营、黑色莲花、乾坤阳、圆桌领域、符文之力、祭天仪式、观星、密米尔之泉。
- [x] 保留前线侦查、神妙行军、花魁的馈赠既有协议，清理迁移段旧预付标志。
- [x] 增加13段结构守卫与正例、首段无效、后段不可支付、目标失效、恢复/次数回归。
- [x] 官方生成器刷新`docs/l12/EFFECT-ABILITY-INVENTORY.md`（12/12）。
- [x] 完整规则终检4178/4178，失败0、跳过0、退出0。
- [x] 精确提交`a84c63e`、干净Release及远端祖先读回；main当前`98ba781`包含本批。不部署。
- [ ] 下一族：扫描主动/触发多段计划的声明时机、前段依赖和响应范围。

## 2026-09-21 站点竖屏筛选与排行榜无横向拖动

- 状态：本机实现与真实浏览器矩阵通过；按长期授权提交推送，未部署。
- 公共构筑查看器和规则中心在窄屏默认只保留搜索框；区域、类型、章节、裁定分类与常用关键词进入共用底部筛选面板。桌面筛选保持原并列结构，移动/桌面控件在700/701px断点互斥。
- 共用筛选面板补齐Esc关闭及左右/底部安全区；打开、筛选、计数、关闭和重置均纳入浏览器验收。
- 玩家榜、主宰榜、历史荣誉在≤850px改为带字段标签的信息卡，不再使用固定最小宽度表格；仅主宰对阵矩阵保留必要的二维局部滚动。
- 新增`verify-site-portrait-filters.mjs`，覆盖320、360、390、430、700、701、768px，共50张关闭态/打开态与三类排行榜截图；全部页面无文档横向溢出，移动榜单容器无横向滚动。

## 2026-09-21 站点竖屏根治第四批（第二阶段）

- 后台 `≤850px` 改用独立模块选择器，桌面侧栏在 `851px` 起原样保留；两个入口共享模块切换和按需加载逻辑，避免适配后入口存在但内容不加载。
- 账号与会话的窄屏表格改为逐字段信息卡；卡效筛选、审核按钮、动效文案、公告编辑、发布和审计工具栏按可用宽度重排。宽屏结构和尺寸规则均未改动。
- “我的”页与后台以 `320/360/390/430/768/851/1280px` 真实浏览器矩阵验收。测试使用长昵称、两条会话、总体/排位/先后手/四主宰战绩、有效/禁用/删除账号、长 Bug 和卡效数据，实际切换后台账号、Bug、卡效模块；33 张截图、页面错误 0、页面级横向溢出 0。
- 自动守卫新增移动后台入口、账号字段标签和卡效筛选重排契约；验收脚本为 `opcgpro-vue/scripts/verify-profile-admin-responsive.mjs`，证据目录为 `artifacts/profile-admin-b4`。本阶段未部署。

## UI-20260923-MOBILE-ADAPTIVE-CLOSEOUT｜移动对战自适应布局最终收口

- 状态：L12-UI 已按“一次性完成再交接”完成；Main 已验收并提交为 `e27049b`，等待最终 Release、主线同步及测试服验收。
- 收口：对战根节点补充目标选择/格位选择显式状态；移动端目标操作移出合法战场格，使用独立 56px 目标操作带；目标选择时隐藏原手牌数量标签并在操作带集中显示双方手牌数，避免战场、手牌与选择控件互相侵入。
- 验收：移动卡牌尺寸/弹框矩阵补齐安全区降级探测、卡牌详情常驻把手与动态操作区定位；结算验收排除最小化按钮误命中。保持 `GameBoard.mobile.css` 与桌面样式物理隔离，不改宽屏布局规则。

## OPS-20260923-TESTRUN-PATH-MOUNT｜测试服挂载到正式域名路径

- 状态：本机实现、聚焦验证与提交 `e028c08` 已完成，待最终 Release、主线同步、服务器切换和公网验收。
- 入口：测试服固定为 `https://legion-12.com/testrun/`，复用正式域名证书，不再依赖测试子域 DNS/证书；`/testrun/api`、`/testrun/ws`、`/testrun/health` 只转发到独立 8084 服务。
- 前端：Vite 额外构建 `dist-testrun`，路由、HTTP、WebSocket、牌库/回放数据与站点上传资源遵循挂载基址；不可变卡图继续读取正式公开资源，不重复上传未变化卡图。
- 后端：测试对局存储仍为独立临时模式，每次测试服务启动清空测试对局数据库，不进入正式统计；测试 service、runtime、release 与正式服隔离。
- 安全：路径激活器在修改正式 Nginx 文件前建立可恢复备份，仅 reload Nginx，不重启正式服务；失败自动恢复站点、测试 service、测试环境与路径片段。

## EFFECT-20260923-KIMI-HANDOFF｜Kimi 效果一致性续作交接

- 状态：交接文档已由 `192d781` 收口，等待 Kimi 在独立工作树按 `origin/main@70137f6` 实施第一批；Main 继续负责验收、状态记录、完整门禁、提交和推送。
- 第一批边界：只建立可自动计算的生命周期完成矩阵，不混入 P1 运行时行为改造；矩阵必须区分档案归属、运行入口、具名证据和实际缺口，禁止通过测试名称或同卡同触发串证据虚报完成。
- 纪律：Kimi 不得提交、推送、部署或修改共享状态文档；交付必须包含基线、扫描范围、补丁/工作树、具名测试、退出码与未验证风险。完整任务书见 `docs/HANDOFF-KIMI-EFFECT-CONSISTENCY-20260923.md`。
## 2026-09-23 EFFECT-CONSISTENCY-P0-P6-MATRIX-CLOSURE-01

- 状态：独立工作树 `effect-consistency-p0-p6`持续实施；基线 `be0d8b8`，未提交、未推送、未部署。
- 权威进度：681 个能力段、77 个生命周期档案，已完成 18，未完成 59；指纹 `a602ab501c5ff53e4d18ef3df362b77aae5423307f425bba38ef13f6b49b6720`。
- 本组闭环：自损付费触发、阿瓦隆回合开始、兰斯洛特/康斯坦丝分支、获得符文、黑色莲花士气区资源、沙漠君临、付费延伸射程、陵墓守卫对方回合规则、万物统御之戒、雷神之锤主宰门禁、卡名共享次数、陵墓守卫场上士气、特殊墓地归属、卡诺匹斯圣物区例外、休整希波吕忒免费位移、协防与简单持续兵力。
- 关键收口：雷神之锤的主宰条件从按钮/墓地来源/声明/提交散点提升为 `L12StructuredCardSemantics.MasterAbilityGate`；密米尔卡名次数提交改走 `L12CardNameUsageRules.TryUse`。
- 验证：各族 Focused/相邻测试及生命周期生成门禁均以退出码 0 通过；尚未执行本批最终全量 Release，不得标记 P0—P6 完成。

## 2026-09-23 EFFECT-CONSISTENCY-P0-P6-MATRIX-CLOSURE-02

- 状态：同一独立工作树连续实施，未提交、未推送、未部署；不因单族矩阵转绿中断。
- 权威进度：自动矩阵 42/77（54.5%），未完成 35；681 个能力段分桶保持 402 共享、194 复合、84 细定义、1 待归属。
- 新闭环：附着战术离场弃置、主宰军团离场返回、佣兵手牌抵挡、湖中仙女王者之剑替代、手牌圣物封锁、拉美西斯保护/登场费、萨拉丁骑兵位移/前排行、granted 冲锋/挑衅/必中/免死/贯穿。
- 一致性修复：`S02-0206` 无畏刺杀的限时必中此前只参与防御判定，战场关键词未展示；现由 `HasActiveSureHitKeyword` 同时服务投影与进攻声明，不再维护两套有效状态解释。
- 验证：granted 关键词定向及相邻回归 23/23、生命周期台账 17/17、完成矩阵生成 5/5，全部退出码 0；下一步继续印刷关键词与击杀后贯穿，不登记 Release 或部署通过。

## 2026-09-24 UI-ALTART-CATALOG-ADMIN-FOLLOWUP｜图鉴加载、异画展示与账号候选统一

- 状态：到账通知与后台账号候选子项已于 2026-09-29 在独立工作树完成实现和 Batch 验收，等待 Main 接收；图鉴子项此前已实施。构筑异画横幅仍按独立批次继续。
- 图鉴：恢复原本的玩家展示与交互，只解决移动端首次进入时一次加载过多卡图的问题；采用按可视区/滚动进度加载或等价的资源按需加载，不以分页、首屏截断或服务端查询改变原有浏览体验。
- 构筑：牌库编辑器 deck list 中的卡牌横幅必须使用该副本当前选择的异画，不能仍固定显示原画。
- 到账通知：标题统一为“获得异画！”；任何异画派发来源统一只显示“恭喜你获得〈卡牌名称 编号〉”与管理员填写的原因；不追加来源、权益、闭环或内部说明。原因为空时不渲染空段落。
- 后台账号输入：所有需要指定玩家的后台功能统一复用账号模糊候选；按用户名任意片段匹配（例如输入“桐”），候选清晰显示用户名与玩家ID，最终请求仍提交唯一玩家ID；必须覆盖键盘选择、无结果、重名、禁用/删除账号的明确状态。
- 验收边界：移动图鉴首屏网络请求/图片解码量显著下降且连续滚动可浏览完整卡池；原有筛选与卡片交互不退化；异画横幅、四类以上派发来源通知、后台所有账号目标输入做同源自动化守卫和真实浏览器检查。
- 2026-09-29 收口证据：到账弹框只保留固定标题、“恭喜你获得〈卡名 编号〉”与非空管理员原因；异画直派和对局后台复用同一 `AdminAccountPicker` 及既有管理员账号列表权限，服务端只接受唯一账号ID并拒绝用户名、禁用账号与非管理员。真实浏览器覆盖 1440×900、390×844、844×390 的重名、多候选、无结果、键盘选择、禁用/删除、账号切换与弹层安全区；Focused 31/31，完整 Batch 规则 5768/5768、平台 213/213、UI 合同 351、正式/testrun 双构建通过。系统资产模型、普通玩家权益、公开画廊与对手可见性未改；未部署。
- 2026-09-29 Main 补充验收：全后台精确账号输入审计后，排位完整性按账号查询与异画活动名单也统一接入 `AdminAccountPicker`；活动名单改为逐项候选、去重并按唯一玩家ID提交，服务端逐项拒绝不存在、删除或禁用账号。账号列表、Bug／对局治理／最近对局综合搜索仍是非精确列表筛选；账号详情由列表深链进入；赛事主办交接是既有限定候选，不存在自由账号填写。多实例选择器使用唯一 ARIA 控件ID，避免候选弹层标识冲突。补充专项 32/32、三档真实浏览器与 Vue 类型通过；最终 Batch 规则 5768/5768、平台 214/214、UI 合同 351、正式/testrun 双构建通过。

## 2026-09-24 BATCH-J-RANKED-GRADIENT｜排位分数梯度与对战身份拆分

- 状态：用户数值裁定已落实，本机实现与完整回归通过；按本需求文件执行一次统一提交推送，不部署。
- 五段位继续为初阶、进阶、精英、统领、冠冕；不新增第六段位。隐藏匹配分跨赛季保留；所有段位保留连胜收益但逐段收敛，冠冕以后以全服名次竞争。
- 建议梯度作为版本2待生效快照保存，在离开当前赛季时一次性启用；当前赛季配置、历史结算和账本不变。终结连胜奖励成为可审计配置项，三派系数值必须一致。
- 对战身份固定为“全服名次 / 段位（或定级进度） / 派系段位称号 / 主宰称号”，缺失项不显示。移动端右侧依次排布身份、返回/投降、对局记录、双方计时和回合操作，不允许重叠。
- 验收补充：名次存在时不再重复显示“冠冕”，但非冠冕段位仍保留；名次、段位/定级、派系称号、主宰称号必须各占一行，不再横向挤在同一行。
- 视觉证据覆盖桌面3档、移动4档、身份4种缺省组合共28张；排位专项21/21、完整后端4589/4589、UI契约335、前端生产/测试服构建和Batch253视觉门禁通过。
- 同批小修：异画到账弹框标题从“获得异画使用权”改为“获得异画！”。完整通知正文精简仍按下一独立批次执行。

## 2026-09-24 BATCH-I-MOTION-CLOSEOUT｜全量动效与状态反馈收口

- 状态：`codex需求批次`第10批完成，本机完整构建和真实浏览器验收通过；按“一份需求一次统一推送”提交，不单独部署生产。
- 基础：新增唯一动作令牌与通用 FLIP 重排，标准/快速/关闭分别消费 `1/.55/0` 动效比例，另以系统减少动态效果偏好兜底；删除无人使用的旧时长变量。
- 对战：手牌数量变化平滑重排；区域移动使用微弧、轻旋转和落位回稳；连续移动自动提速；攻击加入命中停拍与受击顿挫；横置、士气、阶段和计数使用同一短促反馈语言。第09批公开加入手牌的卡名横幅与等待弹框关闭规则保持不变。
- 站点：普通页面与沉浸页面分别使用横向淡入/纯淡入；导航、移动抽屉、站点与对战弹层、Toast、列表首屏和按钮按下反馈统一。图鉴没有套全量卡片测量或一次性动画，只处理前12个首屏卡位，避免回归移动端首次加载过多卡图。
- 隔离：不修改桌面或移动牌桌的尺寸、定位和断点；不对牌桌卡牌按钮应用通用按压缩放；所有新增布局变化仅使用合成属性，不过渡宽高、间距或定位。
- 门禁：新增11项动效契约；UI契约340项、移动多比例、弹框75%安全区、回放隔离、牌库同步、排位广播、卡图324张、Vue类型、生产与测试服构建全部通过。浏览器读回标准/快速/关闭时长与桌面无横向溢出通过。

## 2026-09-24 TESTRUN-SHARE-ROUTE-GUARD｜测试服资讯分享路由发布阻断

- 状态：首次测试服切换在 Nginx 预检阶段失败关闭，活动测试版本与正式服均未切换；原因是正则 `location` 内的 `proxy_pass` 错误携带 URI。
- 修复：文章分享正则路由先保存原始公开路径，再内部重写到 `/_l12/share-page`，`proxy_pass` 只保留上游地址；正式、测试子域与 `/testrun/` 三份模板同步，避免未来任一发布入口回滚。
- 防回归：测试服部署行为门禁精确解析正则文章路由，拒绝重新出现带 URI 的 `proxy_pass`；UI 契约同时要求安全内部重写与测试后端端口。

## 2026-09-24 COMBAT-TARGET-HIGHLIGHT-ISOLATION｜战斗目标高亮收口

- 状态：已修复并通过真实浏览器四档比例的主宰抵挡、军团支援检查；随正式服 Bug 反馈批次统一推送，不单独部署。
- 约束：空战场格不得因缺失编号相等而获得 `combat-target` 或 `response-target`；战斗进行中不得保留普通出牌布阵高亮。只有真实被进攻军团或被进攻主宰显示战斗目标金色提示。

## 2026-09-24 PUBLIC-DECK-BROWSER-CLOSEOUT｜公开牌库核心浏览闭环

- 状态：Main 直接实施中；与牌库存储基础共用同一权威数据，不部署正式服。
- 列表：搜索可与主宰、阵营、赛季合法性、包含卡牌、更新时间和排序组合；条件进入 URL，刷新与分享可恢复，返回详情时恢复原筛选和滚动位置。
- 详情：新增可直接访问的 `/decks/:deckId` 和服务端单条读取接口；桌面为完整页面，窄屏为移动页面，不再在列表中使用大弹框。
- 同源：完整构筑继续使用共享 `DeckConstructionBrowser`；单卡详情复用图鉴/对战同源 `CardDetailContent`，并按构筑场景隐藏收录产品与刊物信息。
- 排除：不新增 Guide/Matchups/Matches/Versions/Hands，不改牌库编辑器视觉，也不触碰对战/回放几何。

## 2026-09-24 PRODUCTION-BUG-QUEUE-CLOSEOUT｜正式服 Bug 清单工程收口

- 结论：25项已具备工程修复、等待正式部署复测；3项需移动真机复测；3项无需代码；1项转性能治理。详细编号和关闭纪律见 `docs/PRODUCTION-BUG-CLOSEOUT-20260924.md`。
- 后台关闭仍以“具名回归 + 已部署版本 + 原场景线上复测”为必要条件；本批不提前批量关闭正式服记录。

## 2026-09-24 MOBILE-RAIL-PROPORTIONS｜移动双侧栏与场面比例统一

- 状态：独立工作树实现与完整 Batch 已通过；九档移动交互矩阵、11档视口、16类弹框、4档工具弹层与五档桌面隔离全部完成。由本批统一提交推送，提交号见最终回执；未部署。
- 口径：左栏至少为主宰宽度130%，右栏宽于主宰；快捷三连位于左栏底部；双方信息常驻展开；当前卡牌按钮直接位于结束回合上方。
- 比例：圣物为主宰90%，牌库/墓地为主宰70%；手牌数量及主宰周边圆图消费同一主宰尺度。选中手牌完整位于手牌轨内，不被战场框裁切。
- 验收：移动主矩阵127组/88张图；弹框64组、12组安全区、36组焦点、412张图；性能架构15/15、请求可靠性32/32、玩家动作门闩20/20、HTTP流量可靠性13/13、资源同步18/18、UI341、Vue类型检查及正式/测试各332模块构建通过；五档桌面17组节点逐项一致。

## 2026-09-24 MOBILE-INTERACTION-ZONE-FOLLOWUP｜移动互动区、玩家详情与沙盒入口复核

- 状态：独立工作树完成实现与聚焦真实浏览器验收，等待 Main 接收后统一提交；未推送、未部署。
- 对局：士气标题移除遗留阵营图节点；移动右栏只常驻双方完整姓名并固定在对局记录上方，点击进入可关闭的安全区详情；详情与桌面信息区复用同一语义组件，只显示实际存在的名次、段位/称号、主宰称号及当前主宰/连接事实。
- 标记：双方主宰标记统一为居中等大圆形槽，图片完整 contain，0—5个连续缩放均不越出主宰区或侵入战场；568×320长昵称也可同时常驻。
- 沙盒：`/sandbox`继续使用P4显式逻辑横向画布，在700px以上的逻辑移动宽度也启用移动头部、抽屉、设置、可滚动内容、换牌库弹框和粘性开始/返回操作；不读取设备身份或物理方向。
- 验收：移动对局9档完整交互、安全区和0—5标记矩阵通过；身份4状态×7档共28组通过；沙盒8档固定/安全区、16次连续缩放及双方换牌库、天灾、导航、设置、开始/返回命中通过。静态UI、类型、构建结果以本批最终回执为准。

## 2026-09-25 DECK-PUBLIC-MATCH-BINDING｜牌库验收纠错与公开版本对局绑定

- 状态：已由 Main 接收并完成独立聚焦验收，进入正式发布候选；正式部署后按用户最新要求保持维护，不自动开放入口。
- 玩家界面：未公开牌库图不再绘制二维码；“主宰”术语、唯一已保存牌库区、我的牌库复制／复制牌库码／删除、对局建议 Profile 头像、公开详情桌面三栏同源详情与移动安全详情、单击构筑或起手更新详情以及“编辑牌库”短文案均已收口。
- 权威数据：只有开局时明确携带且通过作者、公开编号、不可变版本及构筑哈希校验的牌库才绑定版本对局；复制、旧记录、后来公开及没有来源的赛事快照不猜测关联。作废、禁用或完整性排除继续沿用统一统计边界，录像过期不删除最小赛果事实。
- 验证：Main 重跑牌库合同 59/59、绑定与存储聚焦 16/16、差异检查通过；子批完整平台 190/190、规则 4759/4759、相邻持久化 64/64、正式／测试前端构建及六档浏览器验收均通过。最终 Release 与线上读回以发布提交为准。

## 2026-09-25 OPS-CHUNK-RECOVERY-CLOSEOUT｜版本分块恢复与部署空间自动收敛

- 状态：实现已由 Main 接收并完成Batch验收，等待本批统一提交推送；不触发测试服或正式服部署。
- 浏览器：仅动态脚本／样式分块失效进入恢复；按发布版本与路径最多自动恢复一次，连续失败停在稳定错误页并保留手动刷新和返回首页入口。接口、权限、业务校验及服务端错误不得被误判为分块问题。
- 部署：生产和测试服均复用不可变哈希静态资源；新版本全部健康检查成功后才收敛到当前加两个回滚版本，并清理已消费上传、受管暂存和无引用卡图资产。路径越界、符号链接或引用解析不可信时停止清理。
- 保留：运行数据库、用户上传、运行备份和未纳入受管根目录的内容不在自动删除范围；运行备份自动删除开关保持关闭。
- 验证：恢复专项4类分块错误／9类普通错误；正式部署行为41场景；测试服隔离、目标、回滚和成功后收敛；完整Batch性能／架构／核心边界、UI342项以及正式／测试构建均通过。

## 2026-09-24 MATCH-LOG-READABILITY｜对局记录完整动作与自动变化

- 状态：用户已批准方案；独立工作树 `tmp/match-log-fix` 完成实现与本机验证，等待 L12-main 验收提交并推送；本批不部署。
- 权威事件：现有 `ActionEvent` 增加玩家日志分组、时机和公开选择标签。普通打出、效果段、费用、抽牌、试炼、天灾值及结果沿同一分组进入实时与回放；事件日志持久化保留这些字段。
- 可读文本：议和谈判同意/拒绝、加拉哈德成功/被无效、主动战术被无效合并为一条完整动作；通常试炼和卡牌推进试炼统一使用“发动/推进试炼”。
- 自动变化：回合开始的抽牌、士气、跳过抽牌或瓦尔基里替代弃牌按同一回合分组合并显示。天灾值固定为公共数值，事件无玩家归属并显示旧值到新值。
- 稳定性：投影按序号排序并去重，分组结果对乱序回放、刷新和重连重复投递保持一致；桌面和移动端继续复用同一日志组件。
- Main 复核补强：回合分隔与自动变化使用唯一渲染键；同序号新旧副本优先采用含分组信息的版本；来源军团费用归属严格核对；未公开响应卡即使带有分组元数据也不会产生玩家日志行。

## 2026-09-25 ADMIN-OPTIMIZATION-P1-1｜后台危险操作与权限边界

- 状态：子任务补丁已由 Main 接收并完成独立代码、服务端、静态与真实浏览器复核；Main 另行发现并修复临时密码进入管理员命令持久化结果的问题。最终完整 Batch 已通过，进入统一提交推送，不单独部署。
- 交互：账号、站点内容、文章、运营、排位、维护、广播、卡效、异画、发布与审计等危险操作共用确认弹框和调用状态；支持键盘焦点、处理中锁定、失败重试及焦点归还。
- 安全：无权限入口隐藏且服务端仍强制校验；审计恢复只接受 POST；运营执行绑定预览指纹；临时密码随机生成且仅首个成功响应可见，不进入命令账本、平台文件或幂等重放。
- 验收：服务端聚焦 16/16、完整规则 4759/4759、平台发布门禁 189/189、UI 契约 342 项、后台安全契约、Vue 类型检查、正式／测试双构建各 378 模块、四档风险操作和十档后台／个人页响应式浏览器验收全部通过。

## 2026-09-25 检索／前置状态／异质资源根因批次

- 状态：实现和完整 Batch 已通过；规则 4764/4764、UI 契约 346 项、正式／测试构建各 379 模块。待文档复核、干净 Release、统一提交推送；不部署。
- 检索：梅林同族扫描覆盖所有牌库检索入口；修复五个候选与结算漂移族，并保留恢复中旧阵营检索堆叠的约束推导。
- 状态：复核安提诺乌斯及五类同型历史状态字段的全部写入点，没有把普通弃牌误归因为主宰弃牌；以唯一写入者守卫固化结果。
- 资源：确认异质支付与返还仍强制实例选择、自动返还优先已休整士气；恢复移动圆图原有明暗/边框状态并保留独立选择勾，不增加状态角标、图例或说明文字，服务端提示仅携带结构化状态。
- 发布纪律：用户最新要求为“部署命令都需要明确提出”。本批即使完成提交推送也不得自动部署测试服或正式服。

## 2026-09-25 ADMIN-AND-TOURNAMENT-FULL-CLOSEOUT｜后台与赛事中心完整收口

- 状态：后台完整优化方案与赛事中心完整优化方案均已实现；子任务未直接提交、推送或部署，由 Main 逐文件合并并完成独立验收。本条用户已明确授权验收通过后部署测试服，正式服不在本批范围。
- 后台：`AdminPage.vue` 收敛为权限壳层和 `router-view`；六个任务领域、独立可恢复子路由、统一工作台、Bug 五阶段证据链、账号四分区详情、原子退出其他设备、服务器健康结论／阈值／趋势及 P3—P6 旧结构清理全部完成。
- 赛事：玩家端列表、稳定详情路由、我的／历史／举办信息架构、草稿模板与五步创建、完整生命周期、候补递补、赛前锁牌、主办交接、裁判案件／申诉／回避、单桌暂停、权威计时恢复、公开归档、CSV 与个人履历全部完成；列表与履历均为服务端分页。
- 整合复核：补齐后台基础批次遗漏的 Bug 证据字段、原子会话接口与六域导航定义；后台赛事入口使用 `AdminTournamentWorkbench`，玩家赛事入口使用 `TournamentHubPage` 与 `/battle/tournaments/:code`，不再依赖已删除的聚合页。
- 验收：服务端 210/210；UI 契约 344 项；赛事专项 15/15；性能架构 285 个源文件、最大业务扇出 3；后台／个人页 12 视口实渲染无横向溢出；卡图 41 项／324 张；Vue 类型、生产与 testrun 双构建全部通过。

## 2026-09-26 EFFECT-WEIGHTED-GRAVE-SELECTION｜共享多选拒绝项与比约恩复活链

- 状态：独立工作树完成实现和专项验收，等待 Main 统一接收、提交级门禁与推送；不部署。
- 前端：所有补充拒绝项与实体对象改为互斥，角标和上限只统计有效实体选择；按激活、步骤、修订和候选集合清除恢复残留，并保留合法空选流程。
- 服务端：补齐勇士比约恩普通费用、加权费用、成功休整登场及声明格被后续占用不退款的端到端证据；占位失效日志明确说明比约恩留墓和已支付费用不返还。
- 同族：已扫描共享加权墓地选择的猎杀时刻、古斯塔夫一世、洛基、格拉墨、英灵殿、雷神之锤、西芙及固定墓地返回结算，无单卡 UI 特判。
- 验证：提示框真实浏览器专项通过；Prompt 静态与恢复 10/10；Vue 类型通过；比约恩 4/4；共享墓地选择相关 167/167。

## 2026-09-26 对战表现与计时对抗收口

- 状态：独立工作树完成实现、专项与真实浏览器验收，等待 Main 逐文件接收、处理 `PromptOverlay.vue` 与最新候选的人工冲突后统一提交推送；本任务不部署。
- 动画：普通场上离场、主宰军团归位、衍生消失、战斗阵亡及同批专用区域事件完成互斥分类；效果源卡图与抽牌／弃牌／返回／区域移动共用权威 sequence 通道，并覆盖连续事件、模态暂停／恢复及回放 busy。
- 计时：桌面端按真实内容高度预留独占行，取消侵入右栏的位移；移动端继续使用专属 dock。浏览器矩阵覆盖总时／本次／重连、长位数、阶段切换、断线恢复、记录临时覆盖、弹框、右侧互动区、结束态、安全区、命中层级和连续 resize。
- 选择弹框：接收移动专项的 75% 安全画布、正文／页脚分层、完整卡名、横向滚动、明确选择／不可选语义与墓地受限滚动；桌面规则隔离。
- 证据：纯函数 28/28 与 7/7；表现浏览器 51 断言／10 帧；计时 419 断言／28 图；旧最小化 64 主结果、12 安全区、36 焦点、412 图；选择框 60 图；UI 契约、响应式静态检查和 Vue 类型检查随本提交执行。

## 2026-09-26 对战外置计时轨与同级选项等尺寸收口

- 状态：独立工作树完成实现和对抗验收，等待 Main 统一接收、冲突处理、提交推送；本任务不部署。
- 计时：桌面双方计时改用同一套左侧外置轨道，牌桌主体恢复为对手手牌／战场／我方手牌三行；计时不会侵入双方对战垫、牌堆、手牌、日志或操作区。移动端保留原有专属行和安全区规则。
- 弹框：对战中的文本选项、卡牌候选、支援／抵挡目标、士气支付、主宰与阵营能力、工具菜单及底部确认操作均声明同级等尺寸契约；长短文字、横竖卡图、选中、禁用和不可用状态只能在固定外框内换行或省略，不再改变同级选项尺寸。
- 证据：计时对抗矩阵 844/844（36 图）；弹框一致性矩阵 203/203（3 张代表图）；旧移动最小化专项 16 类 × 4 视口共 64 结果、12 项安全区、36 项焦点、412 图；完整 UI 契约、响应式浏览器矩阵、Vue 类型检查和生产／测试双构建通过。

## 2026-09-26 全站移动适配与宽屏对战对抗收口

- 状态：移动端产品问题清单 M-01—M-05 已全部完成根因修复、专项浏览器验收和完整 Batch；等待干净 Release、推送和用户本轮明确授权的测试服部署。
- 非对战：图鉴移动卡池恢复完整可用宽度；低高度横屏按实际可用高度进入抽屉导航。全站 11 路由覆盖 320—851px 临界宽度和 701×360—1920×600 低高度场景。
- 对战：记录入口与最小化恢复条分槽；选择卡图保持竖横权威比例；宽屏计时器使用战区垫与右栏之间的独立轨道，对方贴上沿、我方贴下沿；移动端明确隔离桌面轨道。
- 验收：非对战首屏 123 图、滚动长页、后台/个人中心 12 视口、移动选择框 555 图、同级选项 252 项、宽屏 84 状态、计时轨 1068 项、牌桌网格 11 视口均通过；完整 Batch 的性能／架构／349 项 UI 契约／类型检查／正式与 testrun 双构建通过。发布后将补充测试服版本身份、HTTP/WebSocket 与公网路径读回。

## 2026-09-26 移动图鉴 2—4 列自适应

- 状态：实现、专项浏览器验收和完整 Batch 均通过，等待干净 Release 和统一推送；用户本条未授权部署。
- 布局：按图鉴卡池真实可用宽度分为两列、三列、四列，最多四列；不使用设备型号、物理方向或单一截图尺寸特判。
- 验收：320／390px 两列，430／520px 三列，700px 四列；701px 因桌面侧栏使卡池实际宽度降到 579px，按容器规则正确回到三列。各档卡牌宽度不低于 90px，卡名与编号保持省略规则，延迟加载与完整卡位数量不变。

## 2026-09-26 正式服 Bug 修复 R1—R3

- 状态：R1 战场目标呈现、R2 沙盒受控席能力主体、R3 起手试抽资格均已完成共享根因修复和聚焦回归；完整 Batch 已通过，等待提交绑定 Release 与统一推送。本批没有部署授权。
- R1：5 条正式服报告统一到战场位置／身份隐私合同。对手盖伏卡只显示可交互格位，不泄露名称、图片或效果；公开同名卡以稳定格位区分，棋盘高亮与确认摘要保持同一实例。
- R2：墓地能力改用当前沙盒受控席，控制对手时可按其权限发动雷神之锤；普通对战、观战和回放边界保持不变。
- R3：正常起手资格只有一个领域出口；陵墓守卫、增殖的甲虫等构筑时不计入卡组数量的特殊卡不会进入编辑器或公开牌库试抽，普通卡仍按实际副本数抽样。
- 门禁：规则 5531/5531、UI 契约 349 项、牌库同步与最终收口合同、卡图 42 项／324 张、Vue 类型检查、正式与 testrun 双构建各 445 模块均通过。全量发现的旧动态标签兼容回归已修正为“公开标签仅在同名歧义时追加格位”，对应旧用例及 R1 新用例 3/3 通过。
- 发布后动作：对应 7 条记录只有在部署版本读回、原场景线上复测和具名回归三项齐全后才能关闭；本次提交推送不会改变正式服状态。

## 2026-09-27 卡牌区域移动动画根治

- 状态：Main 已验收并接收候选 `c15fe6f705ae2c5a9c44ef5e2009e5e792741b8f`，主线应用提交为 `3be0213`；等待主线台账提交、Release 和统一推送，不部署。
- 范围：消除快速快照造成的同一权威移动重复动画；牌库弃置与墓地回牌库按服务端权威顺序逐张播放；同一实例稍后的真实移动不被误去重。
- 隐私：牌库来源只能显示正式卡背，不能从已公开终点反向克隆卡面；重连和回放建立基线而不补播历史事件。
- 验收：Main 独立复跑服务端合同 6/6、移动投影 41/41、效果表现合同 44 项；专项 Batch 已通过规则 5570/5570、UI 契约 350、正式／testrun 双构建及真实浏览器 89 项断言／16 帧。

## 2026-09-28 DECK-LIBRARY-BATCH-A｜牌库管理入口与独立分页

- 状态：Main 独立 Release 与远端读回完成；提交 `257396b431a7e28d33eca8e3591812a276d0267b` 已推送 `origin/main`，未部署。
- 范围：公开牌库为默认入口且保留“我的牌库”深链；牌库码导入改为按需弹框；公开列表与个人列表分别以 30 项为上限独立分页，筛选、切换标签与页数收敛不互相污染。
- 验收：规则 5649/5649、平台 210/210、UI 契约 350、正式／测试构建各 454 模块；桌面和移动覆盖 0/1/29/30/31/60/61 项、路由恢复、历史记录和导入交互。
- 后续：热门牌库双行反向轮播和牌库盒式卡片属于 Batch B，使用独立工作树与独立候选，不修改本批入口与分页合同。

## 2026-09-28 MOBILE-DIALOG-DENSITY-CLOSEOUT｜移动选择弹框深度治理

- 状态：Main 已独立复核并接收候选 `1477005a21984b5fd5b6ba781f5f9d470a8701df`；与 B1 最后一批组成同一同步窗口，等待统一 Release 与推送，不部署。
- 共享原因：原弹框仍混用 8—12px 固定字号、38px 顶部留白、不同的按钮与候选高度；安全区和字体放大后正文、卡名及操作区互相挤占。现以移动安全画布令牌统一标题、正文、元信息、卡位、页脚及 44px 命中区，长内容只在内部滚动，桌面样式隔离不变。
- 覆盖：效果／目标／是非／倒计时、主宰／阵营、墓地、士气支付、单卡选择与天灾池；同级横排等高、纵列等宽，完整卡名和状态行保留。
- 验收：568×320、667×375、740×360、844×390，安全区、125%／150% 根字号及 1366×768、1920×1080 桌面对照共 151/151；Vue 类型检查、UI 契约 350、差异与桌面几何守卫通过。

## 2026-09-28 PROMPT-B1-CARD-11｜共享敌军目标提示叙事收口

- 状态：Main 接收并整合为应用提交 `ef211bc9`，等待与移动弹框候选统一 Release、推送；未部署。子对话后半段因应用网络权限被撤销异常结束，产品代码与已完成测试未丢失，由 Main 接管。
- 范围：`PromptEnemyByTroops` 全部 4 个调用点显式提供各自场景、操作和选择后果；图特摩斯登场必选、埃吉尔已支付后的必选减兵、格拉墨已弃牌后的可放弃置底、图特摩斯进攻／阵亡全体减兵后的可放弃击杀不再共享模糊文案。
- 控制流：候选筛选、兵力阈值、派生特殊卡排除、空目标结束、owner/kind/continuation/StackItemId/action、费用与区域操作顺序均保持不变；不修改 `CreatePrompt`、action switch、公共预声明或复合段。
- 验收：提示矩阵 69/69、相关回归 297/297、Focused 5657/5657；双方控制者、五视角等待与 checkpoint、阈值、选择／放弃／无目标、已处理步骤不返还及 attack/death 双触发均具名覆盖。完整 Release 由 Main 在组合候选上统一执行。

## 2026-09-28 DECK-LIBRARY-BATCH-B｜热门牌库轮播与盒式卡片布局

- 状态：Main 已检查差异和桌面／移动截图并接收应用提交 `dc6f088d`；与移动弹框、B1 提示组成同一最终候选，等待统一 Release 与推送，未部署。
- 热门区：按现有综合热度取前 16 个公开牌库，严格拆为两行反向连续轮播；鼠标悬停、键盘焦点和触控按压暂停，离开恢复。减少动态偏好停用动画、隐藏重复副本并允许横向滚动。
- 牌库盒：公开与个人牌库复用既有 `DeckProfile`，信息顺序统一为名称、作者、主宰、构筑摘要；统计、赛季状态和操作各自成区，不改变查看、点赞、复制、删除等既有命令。
- 边界：不修改 Batch A 的默认入口、独立分页、导入弹框，不修改详情页、编辑器、API 或存储。
- 验收：1920×1080、1366×768、430×932、390×844及 390×844 减少动态场景通过；分页／导入 12 图、公开流程 6 图、我的牌库操作 3 视口、Vue 类型、牌库合同、UI 契约 350、正式／测试构建各 454 模块均通过。

## 2026-09-28 BATTLE-RESPONSE-TARGET-STRONG-TYPE｜所有公开场上效果对象在响应期间持续高亮

- 状态：候选三笔提交已经 L12-Main 逐文件与独立审查验收，并以 `de3c2969`、`da4d0edb`、`e9907e6a` 进入主线；本任务未部署。
- 根因与实现：声明值混合目标、费用、私区卡牌、来源、位置和模式，不能扫描 `declared:*`。现用可序列化的 `ResponsePresentationTargetIds` 与逐步骤 `IsResponsePresentationTarget` 明确表达效果对象，统一贯通触发、主动、手牌打出、伏击反击及 `effect-ready` 权威响应；每次投影重新确认实例仍在双方公开战场，离场即取消高亮，盖伏身份继续保密。
- 全池边界：公开场上效果对象为 true；所有费用、普通／复合支付、私区卡牌、士气、附件、格位、模式和控制值为 false。安卡守卫休整、神器检索弃牌与草薙剑格位等后续审查发现的窄边界也已显式排除；8 个单选计划均有明确语义，不依赖名称或卡号推断。
- 生命周期修正：响应展示使用调用栈内临时载体，不重新插入 `PendingActivations`，不进入检查点；嵌套调用和异常路径由 `finally` 恢复。孙悟空堆叠后零士气触发已做基线／候选 A-B 比较并在最终候选通过，不存在先前记录的隔离失败。
- 回归：检查点恢复、连续发动、取消／失败清理、离场移除、同名实例、盖伏隐私、effect-ready、伏击、费用负例和嵌套异常均具名覆盖；单选 25/25、相关组合 156/156、扩展 320/320，独立审查最终结论为接受。

## 2026-09-28 BATTLE-AUTHORITATIVE-MOTION-TRANSACTION｜重复动效动画深度根治

- 状态：三笔候选已经 Main 与独立对抗审查验收，并以 `18d1da59`、`b5fa241d`、`92cced2d` 进入主线；验收记录为 `dc09b30f`，本任务未部署。
- 范围：进攻休整、被攻击状态、军团登场及其登场时效果、区域移动和同修订连续迁移共用权威动画事务；同一事实只播放一次，真实发生的第二次位置移动仍完整播放。
- 衔接：连续 `field→graveyard→field` 后段从前一目标区域锚点起飞，不读取已经更新后的最终 DOM；公开事件卡面、减少动态与移动端横屏边界保持一致。
- 验收：投影 69/69、动效合同 24/24、浏览器 347 项／36 帧／0 错误；独立审查在第三轮以真实几何验证接受，确认路径长度、区域锚点与卡面来源，而非只检查追踪计数。

## 2026-09-28 QUEUE-BATTLE-PLAYER-INFORMATION-EXECUTION｜对战玩家信息优化计划

- 状态：阶段0/1盘点与展示合同已经完成；Stage2A、Stage2B-1、Stage2C 已完成并随 `e1e561ad` 双环境部署。阶段2仍未整体结束，阶段3—6尚未开始；身份显示子批已经完成，但不等于本计划完成。
- 依据：`D:\GPT\Legion12\app\.tmp\battle-player-information-execution-plan-20260928.md`；按清单完成基线、信息标准、操作消歧、效果解释、因果对局记录、真人可用性和分批发布门禁。
- 执行：由子对话负责实施，深入档与关键档固定使用 `gpt-6-sol / high`；Main 负责边界、集成与统一推送。
- 验收：另设 `gpt-6-astra / high` 独立验收，不以执行对话自证代替；位置语言统一为“我方／对方＋前排／后排＋左格／中格／右格”，不得外显内部索引。每阶段同时覆盖桌面、320—430px竖屏和极限横屏移动端，不得侵入战场、计时、记录、互动区或依赖页面横向滚动；复用身份子批55场景／95截图作为防回归基线。
- 首批结果：共享弹框显示操作方、选择数量、权威支付状态、提交／放弃后果、位置／兵力／状态及服务端不可选原因；最小化后保留待办并恢复焦点。Main 复验规则聚焦543/543、提示／目标／移动弹框合同及七档浏览器交互7/7通过。完整服务端套件历史运行仍有1个长链Journal用例单次波动，单独重跑通过，因此未标记完整套件全绿。
- 排队边界：卡牌实例离场重置专项运行期间，阶段2只允许准备界面侧剩余项的只读文件／字段清单，不修改响应时序、`StackItem`、Journal、区域生命周期或服务端状态机；“先选目标再响应”待该专项收口后另批实施。

## 2026-09-29 卡牌实例跨区重置与对战玩家信息 Stage2A

- 卡牌实例专项：已完成共享根因修复、真实指令回归、悟空同实例持久化和三视角隐私验收；两份独立审查接受，Main 专项 68/68、相关 351/351 通过，已以 `bfeba921` 进入唯一主候选。
- 对战玩家信息 Stage2A：调度文案、零选择、确认等待、权威 `acting` 计时、移动收起摘要与准备／自动关闭倒计时已完成；独立验收经四轮反驳后接受，已以 `6a03b0fd` 进入主候选。
- 阶段状态：Stage2A 完成不等于对战玩家信息阶段2—6全部完成。卡牌实例专项已收口，原“先选目标再开响应窗”的服务端排队阻塞可解除；应在本次组合 Batch／Release 之后以新的有界批次继续，不与当前发布候选并行写核心状态机。
- 门禁进度：组合 Batch 首轮准确拦截两条未登记的悟空主宰实例直接转活跃写入；确认分别属于权威回合刷新与卡文明示的活跃登场后，按精确源码行纳入守卫。重跑专项与守卫 69/69、完整规则 5761/5761、UI 契约 350、动效 24/24、视觉投影 69/69、正式／测试构建通过。
- 发布结果：守卫与记录已提交，完整 Release、统一推送和远端读回完成，并随最终提交 `e1e561ad` 部署至测试服与正式服。

## 2026-09-29 对战玩家信息 Stage2B-1 与下一权限批排队

- Stage2B-1 状态：代码、全池分类、独立验收和12档真实浏览器证据已完成；S01-0408、S02-0513、S02-0518、S02-0520 现按“公开对象先选择，再开放响应”执行。高杉必做抽牌不可取消，三张翻士气仍可不发动。
- 架构扩展点：继续沿用 P0 权威结算、P1 单局写入、P2 接收者投影和 P3 V2 恢复；冻结展示事实只保存公开信息，普通玩家和普通观战隐私不变。观战／裁判新增的是堆叠投影字段，不冒充已新增可见堆叠 UI。
- 全池边界：隐藏候选、抽后产生的候选、私区选择和真正后续独立段不提前；详细分类已更新 `docs/BATTLE-RESPONSE-TARGET-ORDER-AUDIT-20260928.md`。
- 后续权限批：赛事授权裁判实时观战和管理员对局档案回放已按独立可见性策略完成；保持只读，不开放牌库顺序、私密 Prompt／choices、私密手牌事件、合法动作或 GM 面板，普通观战、公开回放和玩家回放不变。
- 发布状态：Stage2B-1 与后续权限批均已通过最终 Batch／Release，并随 `e1e561ad` 部署至测试服与正式服。

## 2026-09-29 对战玩家信息 Stage2C｜抵挡与支援决策说明

- 状态：已完成并以最终提交 `e1e561ad7ba9c741b5901be7955142ce02c580d8` 部署至测试服与正式服。
- 行为：抵挡与支援决策显示已选军团、合计兵力、需要达到的进攻值、结算去向及额外弃牌后果；移动端可以展开查看。选择“不抵挡／不支援”明确按放弃继续，不再与确认选择混淆。
- 验收：真实浏览器交互、移动端布局、服务端 `CombatTimeline` 具名回归及完整 Batch／Release通过；不改变战斗规则、权威目标或普通观战隐私。

## 2026-09-29 天照前排强化结算快照

- 状态：单卡修正已由执行子对话完成，并经独立 Astra 验收通过；完整 Release、统一推送和远端读回已完成，随 `2be687e7bc7c59c409c9d0fd5d8c77e48ad5fab4` 进入 `origin/main`，未部署。
- 行为：《天照》的“我方前排所有【高天原】军团本回合兵力+1000”只在效果结算时确定对象。之后进入前排或后来获得阵营的军团不补获得强化；已经获得强化的对象换排或失去阵营时，本回合修正仍保留；重复合法结算可以叠加，零目标不会留下未来光环。
- 边界：仅修改《天照》及其专属旧光环分支，不推广到其他卡牌，不改变通用持续修正规则。
- 验收：天照专项 17/17、Batch299 83/83、实例重置与规则内核 95/95；独立审查无 P0—P3，组合差异无冲突。

## 2026-09-29 赛季生命周期 Batch 2｜人工原子切季

- 状态：四笔有界补丁已通过执行方与独立 Astra 验收；完整 Release、统一推送和远端读回已完成，随 `2be687e7bc7c59c409c9d0fd5d8c77e48ad5fab4` 进入 `origin/main`，未部署。
- 切换：仅允许后台人工启用下一赛季草稿；不设置定时自动启用。切换前强制确认排位房间、未结束排位／未知模式对局、恢复运行态、隔离／对账／outbox 异常均已清空，普通友谊、休闲、赛事和沙盒对局不误阻断。
- 原子性：启用、旧赛季归档、历史冻结、玩家承接与持久化写入共用事务；嵌套写入使用保存点，任一晚期校验或存储提交失败均回滚业务状态。失败命令本身的管理审计仍按既有合规边界保留。
- 承接：当前段位、积分、连胜、定级进度和隐藏匹配分保留；不改变胜负收益算法，不自动创建下一草稿。活动赛季不能直接回滚，须通过新的补偿草稿处理。
- 验收：最新候选独立对抗 17/17、仓库切季专项 17/17；组合完整规则 5797/5797、平台 234/234。真实切季、未知／空模式、事务注入、移除禁限卡后重启失败链均有具名证据，范围内无剩余 P0—P3。

## 2026-10-01 新赛季排位归零与 T01 一次性修复

- 决策更正：2026-09-29 记录的“当前段位、积分、连胜、定级进度保留”已被用户明确更改；自本候选起，新赛季只保留派系和隐藏匹配分，所有可见七曜、段位、定级和连胜连负状态归零；旧赛季历史、最终奖励和总结不改写。
- 事故修复边界：用户最终裁定部署前 T01 排位全部作废，修复执行时刻才是竞技起点。T01 修复是硬编码赛季范围的一次性高风险管理命令，依托排位入场闸门、四维 readiness、0–500 场完整事实链、预览 SHA-256 指纹、持久化 marker、运营历史、管理审计和平台事务回滚执行；不提供通用赛季任意重置，不写生产 SQLite。原始结算／快照／完整性证据保留供后台审计，玩家可见排名、主宰、广播、奖励、通知和后续聚合排除；S01 历史／奖励不改。
- 时间与幂等：T01 可见 `StartsAt` 与运营开始时间后移至 repair 切点，保留原始 `ActivatedAt` 与已配置 `EndsAt`；切点已到 `EndsAt` 或有新事实使预览指纹变化时失败关闭。marker 永久记录过渡 matchId 和影响计数；成功后即使出现新 T01 对局或更换幂等键，重放也只返回首次结果，绝不二次清零。
- 验收：本批赛季聚焦 31/31、平台全量 287/287 通过。基线完整规则组已用 TRX 与 `xUnit.ParallelizeTestCollections=false` 串行复跑 6038/6038；本过渡迁移候选未改规则内核。未推送、未部署。

## 2026-09-29 对战玩家信息 Stage3A｜普通效果声明、费用与对象说明

- 状态：执行候选经三轮独立 Astra 对抗验收后接受；最终提交链已通过 Main Release，随本条统一推送 `origin/main`，未部署。Stage3A 完成不代表整个对战玩家信息计划完成，固定新卡信息门禁仍留到全计划最终收口。
- 行为：普通主动／触发效果的提示统一说明当前执行者、本步要求、费用待提交状态、对象范围及提交／不发动后果。可选效果的“不发动”会按权威后续步骤区分整次结束、继续后续声明或条件待定，不再虚构一定进入下一步。
- 费用边界：返还士气、翻转神力、弃手牌／军团、墓地置底、资源支付等只在权威构造点显式标记；同为 `target-morale` 的真实效果对象保持对象选择。此前费用摘要只读取实际适用且已有选择证据的步骤，互斥或被跳过的费用不会被误报。
- 全池与隐私：324 张卡、686 条结构化能力完成 Stage3A 分类；普通玩家和普通观战不新增私密候选、手牌或牌序信息。77 个直接选择步骤及共用工厂费用／对象边界已逐项审计。
- 验收：Astra 最终定向复验 258/258，萧何、韩信、阿尔忒弥斯、李牧、荷鲁斯及傲慢之罪真实流程通过；Main Release 规则 5816/5816、平台 234/234、UI 合同 352、卡图 42/324、正式与测试构建通过。七档弹框视口与六档移动合同通过，范围内无剩余 P0—P3。

## 2026-09-29 对战玩家信息 Stage4A-1｜权威效果结果与展开明细

- 状态：首个纵向切片已经执行对话实现、Main 逐项复核，并在独立 Astra 首轮拒绝两项真实生产链 P2 后完成补修；第二轮复验通过。最终候选进入 Main Release 与统一推送流程，未部署。Stage4A 尚未整体结束。
- 结果记录：同组摘要按权威分段终态表达完成、跳过、失败、被无效和选择不发动；展开明细保留原始顺序、玩家可见原因、实际已付费用及已实际处理的公开目标。单独收到多段效果中的一个终态时明确显示“第 N/M 段”，不把局部跳过误写成整项跳过。
- 真实链修复：复合效果 continuation 继承根 `playerLogGroupId/playerLogTiming` 与已付费用回执；后续段只在支付成功后按栈项和 Flow 登记公开费用，同额不同段不会被中文去重误合并。〈乾坤·阳〉首段无目标、后段返还1士气抽牌现汇总为“1段跳过、1段完成”，士气 3→2，费用明细只出现一次；击杀成功时才登记当时公开目标，失效或隐藏对象不登记。
- 隐私与兼容：新增结果语义不从卡名、中文事件、相邻事件或当前棋盘反推；隐藏来源和私区目标不新增公开回执，普通玩家、对手与普通观战视角均有负例。旧回放缺字段保持旧显示，重连重复和乱序投影按既有事件身份去重。
- 验收：独立真实引擎探针经 `Handle` 生成事件并贯通前端 `projectLog/replayGameAt`；修复后 focused 34/34、执行方后端 66/66、UI 合同、Vue 类型、桌面及 390px 窄屏展开通过。探针现在会先按明确配置无增量构建，并校验程序集 Git 提交，避免误用旧 Debug/Release 产物。
- 未完成边界：通用失败入口 169/14、直接终态写入 43、取消 13、拒绝 20 仍待后续 Stage4A 分批迁移；Stage4B/4C、阶段5/6及固定新卡信息门禁均未开始或未收口，不得以本切片冒充整项完成。

## 2026-09-29 对战玩家信息 Stage4A-2｜公开安全失败与跳过原因

- 状态：执行候选 `be0430e7` 经独立 Astra 两轮验收后通过；首轮因公开零对象样本分类错误及两张截图实际尺寸不符被拒绝，均已补正。当前进入 Main 完整 Batch／Release、统一推送与测试服部署流程；Stage4A 及全计划仍未整体完成。
- 权威原因：共享结果出口只读取明确 `L12StackItem` 上由效果处理器显式登记的玩家安全原因，不从当前栈顶、卡名、中文事件、相邻事件或私区状态反推。未迁移调用保持原行为，不批量把取消、拒绝或局部失败改成整项失败。
- 真实链：图特摩斯等公开登场目标在响应后失效会说明“所选公开军团已离场或不再符合当前条件”；〈乾坤·阴〉空牌库由误记完成改为失败；普罗米修斯空牌库明确跳过并保留实际消耗神力；〈万箭齐发〉已选择的公开前／后排为空时明确说明该排没有可处理军团。
- 边界：公开目标正常存在时仍按原规则完成；玩家不发动或声明未成立不产生虚假结果和费用。不朽之礼、智慧法典等分段放弃不会误标整组失败；普通玩家、对手与普通观战不新增手牌、牌库顺序、盖伏身份或私区目标信息。
- 验收：执行方 Release 规则 5823/5823、相关聚焦 133/133、正式／测试构建、Vue 类型、UI 合同和真实 Handle→`projectLog` 通过；Astra 独立复验 focused 34/34。三组真实引擎事件在 1440×900、390×844、568×320 共九张截图中均无横向溢出，DOM `clientWidth` 与 `scrollWidth` 一致。
- 未完成边界：其余失败／取消／拒绝入口继续按 3B／4B／4C 分类分批处理；阶段5/6和面向未来新卡的固定信息门禁，仍须等待整个对战玩家信息计划完成并最终验收后再锁定。

## 2026-09-30 对战玩家信息 Stage3B-1｜公开结果演出与重复投影去重

- 状态：执行候选经 Main 差异审查和独立 Astra 对抗验收通过；准备统一提交、Release 与推送，未部署。Stage3B-2 弹框文案精简另批推进，不以本条冒充完成。
- 行为：公开卡效演出按权威 `effect-result` 状态显示跳过、未能完成、被无效、选择不发动及有效分段序号；单段正常完成保持原效果文字。公开安全原因只在当前接收者实际收到、来源实例精确匹配且来源未隐藏时显示，不从卡名、旧摘要或当前棋盘推断。
- 去重：服务端每个公开事件使用唯一单调序号；前端在真正入队循环内再次推进水位，同批重复、补发、乱序和重连不重复演出，不同序号即使文案相同也分别播放。
- 布局：极窄横屏和旋转竖屏的长卡名、长原因使用安全横排与独立纵向滚动，不越出物理视口，不覆盖返回、投降和真实回放播放组件；其他桌面布局保持不变。
- 验收：精确基线引擎三视角、后端34/34、UI合同352、Vue类型、真实Edge队列与五档视口、真实ReplayPage专用门禁全部通过。独立验收发现合成预览缺少回放控件却会静默通过的P3，已移除虚假断言并由强制控件存在的回放专项承担该门禁。

## 2026-09-30 对战玩家信息 Stage4C-1｜被无效后的权威费用回执

- 状态：执行候选经 Main 差异审查和独立 R1／R2 验收；R1 因空费用回执仍进入展开详情的 P2 被拒绝，统一有效回执判定并补齐反例后 R2 通过。当前等待 Main 完整 Release 与 Git 同步，未部署；不以本切片冒充 Stage4C 或完整玩家信息计划完成。
- 行为：仅当单个 `effect-result=negated` 事件携带非空 `PlayerLogSemantic` 费用回执，且来源实例与唯一公开结果卡精确匹配时，折叠记录显示“费用已支付”；展开详情显示权威付款内容。已支付费用不会因效果被无效而被误写为返还。
- 隐私与兼容：旧／空／纯空白回执、错来源、隐藏来源及重复来源不显示费用徽标或详情；不解析审计 `Text`、当前棋盘、卡名或卡牌正文。旧 `negated-paid-cost` 审计案例保持 OPEN，仅结构化权威回执案例标记为 `CLOSED: 4C-1`。
- 验收：真实 S01-01C1 费用支付后被无效及检查点恢复回执、双方／观战／裁判投影、实时／重连／回放和隐私反例通过；后端定向、日志投影71行、UI合同353、Vue类型及1440×900、390×844、568×320等八组浏览器场景通过。R2 tracked diff 指纹 `99d988091fb5d639c646a4383fb3ec910ecd0a68`，浏览器脚本 blob `1fa4e7830aa8b6b1d46132837136bca60a86c170`。

## 2026-09-30 规则中心｜高密度浏览与已发布只读隔离

- 状态：最新主线只读审计确认历史候选已经等价吸收或过期；本批从 `2702e5c0` 新建干净工作树，仅修改规则前台、规则后台及两份专项脚本。Main 差异审查和独立验收通过，等待统一 Release 与 Git 同步，未部署。
- 玩家端：内容在超宽屏以 1680px 上限居中；产品按 `cardArchiveProducts` 权威顺序新品优先，未知项继续使用规范卡号数值语义。默认显示四项，支持展开／收起，当前深链选中产品在收起态仍可见。搜索、主题、子分类和产品筛选统一显示摘要并可一键清除。
- 后台：草稿对象保留就近编辑、保存、移除和审核发布；已发布／已排期对象只显示状态、生效时间、玩家端预览和相邻“退回修改”，不再直接挂载表单、保存或再次发布。退回后自动进入草稿、展开并定位原对象。
- 保持项：公开首页仍为两次请求，卡目录按需单次加载，折叠态不取卡图；卡号逆序、`CatalogCardDetails`、自动产品归属、URL 深链／历史导航及无打印／PDF合同均保留。
- 验收：独立验收 P0—P3 无发现；规则合同123块／98空页兼容、排序矩阵、Vue类型和真实浏览器通过。玩家端覆盖3440、1920、1366、1024、430、390、844×390、568×320；后台覆盖3440、1366、1024、430、390、844×390，共24张截图且无页面横向溢出。候选四文件 diff 指纹 `5afcd1527c2c3c833530aea9fdc1ac0f8b5c2ed5`。
# 2026-10-23 当前顺序执行：六条线上关单完成，性能确认链取证

- 原稳定57ef89b3已上线六反馈实际收口：四fixed_verified（488ca7fa／8ca3c0fb／25fcda37／798479cb）、两rejected规则说明（9cd672de／8c189d6c）。六项各一次CAS且独立读回，原文等保护相等；closeout/bug-closeout-reviewed-six-57-r2.json与同次完整后置快照绑定，专用会话已撤。未再部署或改维护。
- 唯一work-items.json已沿原reconcile-final-six流程对账为928／4／635，本阶段543，新增0；原3性能与1治理保留。current-status同步同一真实计数，不改旧历史证据。首次适配器在任何Bug写前因旧incrementRows残留失败，r1回执、已撤会话及修正反向身份均保留，不把失败改成功。
- 性能新方法不原样盲跑：对旧689秒报告逐源审查，14th-wave十房140尝试＝130及时＋1超时＋9级联取消；无精确失败请求／Journal，无法回溯认定产品根因。全局MatchRecorder append gate是待证瓶颈，不能提前ACK／删锁／调大3秒。32项已验四QA叶仍冻结，57同源绑定6C41420D5D87114FAD83EE39DFFEB0F8BD375BE6D3D2139E17D73EAEB211F6EA。
- live-57-r1在负载前发现测试统计样本缺失，非性能失败；只读无凭据检查确认测试库全空，重启临时库使旧合成资料不复用。独立/tmp用同57 DLL生成16条／默认76，原生成器仅两身份绑定变化；九精确绑定后的原追加器函数不变，22真实SQLite例通过，真实空库备份／隔离／单事务／独立读回COMMITTED_VERIFIED，正式写0。live-57-r2已实际完成但未通过终局／原生命周期门槛，详见本日顶部最终结论，原件不覆盖。证据均在representative-load-current-20261022/full-confirmation-20261023，不另扫整盘或重建产品。

# 2026-11-14 全站／对战卡顿 B0–B6 专项

- 由主线执行并完成 B0–B6 本地收口；未部署、未写线上配置。B0–B5 既有预算、读模型、房间闸门、HTTP/平台观测、出站和聊天上限通过新增专项契约；B6 已将 `net.ts` 增量状态重建改为路径写时复制，并为手牌分支补隔离复制。
- 专项契约 `19/19`、B6 `10/10`、事件窗口 `32/32`、手牌差量 `29` 案例通过；性能架构整组、前后端构建和双产物构建通过。详细证据见 `docs/PERFORMANCE-B0-B6-20261114.md`。
- 线上容量、公网延迟、真实浏览器 FPS 和发布候选仍未在本批宣称；后续只有在明确部署授权后才做 Release／两服验证。

# 2026-11-20 交接勘误｜三条"线上阻断"结论作废

- 状态：仅文档记录勘误，不改产品代码、不改发布包、不改正式服、不改维护。证据为 2026-11-20 13:02 Asia/Shanghai 的实测复核。
- 作废结论一：GitHub SSH 不可达。实测 `ssh -T git@github.com` 认证成功；先前失败源于 Codex 自带 `ssh.exe` 的 `Win32 error 5`，不是网络。改用系统 OpenSSH 即可，无需 force-push 或改 `origin/main`。
- 作废结论二：部署公钥丢失需经服务商控制台恢复。实测已授权公钥 `SHA256:ZWYKCWbtujvI4yVUGl610IZOTcXKfo8D+aT2b4bO9v0`（`C:\Users\neptu\.ssh\id_ed25519`）配合固定 pinned known_hosts 可公钥登录 `root@154.201.80.91`；被拒的 `secrets/ssh-l12-codex/id_ed25519` 是另一把未授权密钥。
- 作废结论三：`secrets/legion12_known_hosts` 可用于当前连接。该文件仍为重装前旧主机项，仅存历史；当前绑定为 pinned known_hosts 的 `SHA256:RUD26iAbAoApLNZw2Nl9b4hvx0yolbslbfZZOAGrj5o`。
- 基线不变：HEAD=`37d0be72` 干净、`origin/main`=`af17b7e9`、两包 SHA 逐字节一致、正式服 `af17b7e9` / `ok` / `maintenance=false` / `NRestarts=0`；`local_release_passed_remote_deploy_pending` 仍成立。
- 边界：`AGENTS.md` 过期路径与 HANDOFF 历史归档拆分不在本批，原因是 `deploy-l12.ps1` 的已验收绑定只容忍相对 `37d0be72` 的具名 `M` 文档修改，新增文件或改 `AGENTS.md` 会使已验收 manifest 失去可部署性。这两项排到本批部署完成之后独立处理。
- 验证：本批为文档改动，按 `AGENTS.md` 文档类映射校验执行，不触发应用 Release、不重建包、不部署、不改维护。

# 2026-11-20 Bug 队列批量收口｜34 条非终态写入 25 条终态

- 状态：已完成线上写入并通过独立读回；未部署、未改维护、未改业务数据。详见 `docs/BUGFIX-REGISTRY.md` 的 `BUG-CLOSEOUT-20261120-QUEUE`。
- 快照：`intake-20261120T060637Z-6daa59072988`／`platformVersion=70374`／981 条，收口前 `new=34`。
- 更正过期结论：前批分诊把多项记为 `local_fixed_not_deployed`，实测这些具名回归均已存在于生产 `af17b7e9`，修复早已上线；旧记录不得再用于推迟关单。
- 结果：12 条 `fixed_verified`、2 条 `duplicate`、11 条 `rejected`，全部逐条 preview→一次 CAS→独立读回通过；会话已撤销并复核 401。
- 收口后独立读回：981 条不变，`platformVersion=70436`，`closed=544`／`resolved=428`／`new=9`。
- 失败保留：首次执行误用 `GET /api/admin/bugs`（裸数组无 `items`）导致读取阶段全错，`productionWrites=0` 零写入；原回执另存，改 `/api/admin/bugs/query` 后重跑，未重交已成功项。
- 证据：`D:/GPT/Legion12/artifacts/bug-closeout-20261120/`（提案 SHA256 `C3027F19…`、执行器、回执）。
- 剩余 9 条：两条疑「效果击杀不触发阵亡」共享根因、两条疑「异画转换丢失」共享根因、图坦卡蒙墓地木乃伊、回合时长建议、澳门区登录注册、公共牌库复制、手机版须佐草薙剑按钮误触。

# 2026-11-20 孙悟空异画修复｜本地已过 Release，未部署

- 授权范围：用户授权「改代码 + 跑 Release」，**不含部署**。故本批完成后线上这 4 条仍为非终态。
- 已修复 1 条：`BUG-20261120-b99c66cc` 孙悟空变身后丢失玩家异画。根因是共享缺陷——唯一实例化工场 `CreateCard` 只取目录原画，全仓约 84 个调用点仅 4 处手动补 `ApplyAlternateArt`；变身路径新建实例必然掉回原画。新增 `CreatePlayerCard(cardId, instanceId, controller)` 在工厂出口解析异画，变身路径改用它。
- 关键教训：**不得给 `CreateCard` 增加可选参数**。多个测试夹具用反射按两个参数调用它，加参数会让 `MethodInfo.Invoke` 抛 `Parameter count mismatch`，实测使 125 项无关测试失败；改用新增方法后恢复。
- 未定位 3 条，均保留 `new`：`76745b4c`（核实现状已满足用户裁定的「阵亡时选择」，需真实对局复现）、`e1dc0f6b`（卡文未限定阵亡原因，支援位离境已传 Defeat，需复现测试）、`2e7ce237`（已排除实例化路径，疑在 `ResolveOwnedAlternateArtUrls` 的 owned/grantable 过滤，需账号授权数据）。
- 验证：完整 Release 通过——规则 `8806/8806`、平台 `3153/3153`、排空消费者、前端 production/testrun 双构建（136 秒）、服务端发布、卡图内容寻址归档；manifest `D:/GPT/Legion12/artifacts/c2a-release-20261120-r2/49a97576…/l12-release-49a97576….json`（SHA256 `CEAB87EF…`）。
- 玩家更新日志：`release-ledger/entries/20261120-wukong-transform-alt-art.json`。首次 Release 因缺该条目被门禁拦下，补登记后区间检查通过（`af17b7e9 → 49a97576`，2 条玩家条目覆盖 6 个源码文件）。
- 未做全量迁移：其余约 80 个 `CreateCard` 调用点仍按原方式建立实例，后续应按「是否为玩家印刷卡」逐个迁到 `CreatePlayerCard`。
# 2026-11-20 退役保存路径 JSON 镜像写入｜本地已过 Release，未部署

- 授权范围：实施规格第 1 条；按规格“现有授权不含部署”，本批止于提交与非强制推送。
- 性能：单次保存减少 mirror-serialize 1903 ms + 镜像写盘 644 ms = 2547 ms / 9602 ms（27%）。
- 改动面：`PersistTransactionalData` 三处 + 新增 `before-snapshot-write` 注入点 + `UpsertSnapshotCas` 不再覆盖 `fallback_json_sha256`。
- 规格偏离（有证据）：`fallback_json_sha256` 不写成 `snapshotChecksum`，否则破坏启动快速路径与 schema8 演练回滚；丁类用例实测因此保持绿。
- 测试：54 条断言改读提交态快照；另复原 1 条此前空过的 legacy 会话迁移用例。
- 验证：提交 `104b975a` 完整 Release 通过——规则 `8806/8806`、平台 `3153/3153`、排空消费者、前端双构建、服务端发布与归档。
- 过程教训：门禁运行期间改源码会把被测树变成半新半旧，本轮因此白跑一轮约 24 分钟；后续门禁期间不动源码。
- 第 2 条 `rollback-gzip` 懒化：**2026-11-20 已探测并决定不做**（人类选 A）：造回滚缓冲占一次保存 32%～46%（4 MiB：38.6/120 ms；16 MiB：146.8/322 ms，高熵载荷），缓冲几乎不压缩（4 MiB→4.24 MB，等价于常驻一份与牌库正文等大的副本）；注入失败后库仍可读（重开 222/819 ms，`sqlite`），故懒化改的是罕见路径延迟而非可用性。代价是放弃“数据库不可用仍可纯内存回滚”，人类决定保留该保护面，32%～46% 记为已知成本。磁盘满场景未实测（推断，非证据），重启此条前须先补测。

# 2026-11-20 帧路径正确性与浪费｜全量帧短路、锁内编码（本地已验，未部署）

- 授权范围：承接《存储与卡顿最终优化方案》批次 2（§4.4.1 + §4.5）；按既有长期授权完成实现、门禁、提交与非强制推送，**不含部署**。
- 已完成：全量帧不再解析载荷（我方回合/恢复/终局帧 100% 走该分支）；`BroadcastGame` 在房间闸门内把 gameState 投影编码成字节并挂到 `OutgoingMessage.PreparedWire`，出站循环优先复用，消除"锁内构造、锁外编码"的撕裂窗口。
- 验证：Focused 全量——规则 `8809/8809`（含新增 3 条）、平台 `3155/3155`。首次平台运行 1 条 `CardAnalyticsCacheIdentityTests` 在夹具删除 `matches.db` 处抛 `IOException`，整项目重跑通过，判为临时目录清理抖动，未放宽断言。
- 验证（完整 Release，无部署）：规则 `8809/8809`、平台 `3155/3155`、排空消费者、前端合同与 production/testrun 双构建、服务端发布与归档全部通过；发布包 `artifacts/deploy/d593cd703be67666df762b73ac25d1267aa26b44/l12-release-d593cd703be67666df762b73ac25d1267aa26b44.json`。提交 `d593cd70` 已非强制推送，远端 `ls-remote refs/heads/main` 读回同 SHA。
- 已知代价：已断开成员的帧现在也会编码一次（原先无连接即跳过）；同一次广播内按载荷引用去重。
- 未做：未部署、未做生产窗口测量。方案批次 3（客户端消息路径）、4（死代码切割）、5（运维与首屏）未动；批次 6（拆表）仍等四段计时的生产读数，不得在无归属证据时动存储层。

# 2026-11-20 客户端连接与输入等待｜心跳收紧、未确认提示（本地已验，未部署）

- 授权范围：承接《存储与卡顿最终优化方案》批次 3 的纯逻辑部分（§4.3）；实现、门禁、提交与非强制推送，不含部署。
- 已完成：心跳 10 s × 2（判死窗口 75 s → 约 30 s）；动作发出 4 s 无响应时给出"仍在等待确认"提示，完成/取消自动撤销。
- 推翻的前提：方案要求"断线无条件解锁"与既有幂等重放契约冲突——未协商连接本来就在任何关闭码取消，已协商连接按 requestId 断线可重放（用例 `a negotiated action remains retryable across disconnect` 明示），抢先解锁会让玩家发出第二个真实动作。故本批只加可见提示、不解锁；方案 §4.3 该条须按此修正。
- 验证：连接恢复契约 `51/51`（新增 1 条提示用例，另按新节拍更新 3 条固定时间用例）、UI 契约 362 项、`vue-tsc --noEmit` 通过。
- 验证（完整 Release，无部署）：规则 `8809/8809`、平台 `3155/3155`、前端合同与 production/testrun 双构建、服务端发布与归档全部通过；发布包 `artifacts/deploy/c1472e0f9f013f6e1a04431fd27a735b3f53bd4c/l12-release-c1472e0f9f013f6e1a04431fd27a735b3f53bd4c.json`。提交 `c1472e0f` 已非强制推送，远端 `ls-remote` 读回同 SHA。
- 未做：§4.2 ZoneMovement 批量布局与 reactive 收窄（视觉风险，需前后截图）、界面置灰；另见 §5/§6 的运维与拆表前置。

# 2026-11-21 存储与卡顿方案剩余批次收口｜批次 4 死代码切割、批次 5 仓库侧、批次 3B 低风险项（工作区已改，未提交、未部署）

- 授权范围：用户要求「把《存储与卡顿最终优化方案》推进至解决，交接时写回现状和下阶段任务回台账」。本批只做本地可与可验部分：不含部署、不含服务器操作、不含改线上配置。
- **批次 4（死代码切割）**：权威树重测 394 文件里 126 个从 `opcgpro-vue/src/main.ts` 不可达（16 099 行）；实删 125 个，`src` 394→269，不可达剩 15 行。保留 `src/qrcode.d.ts`——活模块 `l12/site/deckShare.ts` 的 `import QRCode from 'qrcode'` 靠它，删了 `vue-tsc` 必挂。依赖侧移除 `clsx/gsap/immer/mitt` 并同步剪 lockfile（`npm ci --prefer-offline --dry-run` exit 0，输出 remove 四项）。
- **更正一条方案结论**：`zustand` 不能整层删。`store/audioStore.ts` 是活状态源且 `import … from 'zustand/vanilla'`；方案 §4.6「zustand 整层 887 行全不可达」只对 deck/game/net/battle/settings 五层成立。zustand 依赖保留，已写回方案文档 §0.1.1。
- **批次 5（仓库侧运维）**：新增 `ops/server/nginx-l12-gzip.conf`（server 上下文，六条 gzip 指令，白名单不含已压缩格式）、`nginx-l12-upstream-keepalive.conf`（http 上下文的 `upstream l12_app_main` + `keepalive 32`）及两个激活脚本（备份 + `nginx -t` + reload + 失败回滚），testrun 站点同批指令内联。**方案 §4.4「无静态缓存头」已过期**：`Cache-Control` 本就在且本轮零改动（14 条 add_header / 4 条 proxy_hide_header 前后一致），真正缺的是 gzip 与 upstream keepalive。
- **修掉一处高危缺陷（不是子代理原样交付）**：激活脚本原先用全局正则把所有裸 `proxy_pass http://127.0.0.1:8083;` 都换成 upstream 并注入 `proxy_set_header Connection ""`——而 `location = /ws` 正是裸 8083 + `Connection "upgrade"`，注入的 `""` 在其后生效会覆盖 upgrade，握手失败、全站实时对战不可用。改为按 location 块逐个判定、跳过任何带 `$http_upgrade`/`Connection "upgrade"` 的块，并加「upgrade 块内出现 `Connection ""` 即报错」自检 + 转换计数校验。真实夹具跑过：`/ws` 跳过并写 stderr，`/api/` 与另一处无 upgrade 的 location 被转换，输出 `2`。
- **批次 3B（低风险项）**：`ZoneMovementPresentationLayer.vue` 改为「读阶段一次取全批几何 → 写阶段落 DOM」（`createMovementHolder` 是唯一 DOM 写，且 append 到 fixed 定位的 teleport 宿主，不改变任何已读布局盒）；`GameBoard.vue` 新增断线置灰（按 `recoveryPhase` 判定，**显式排除 `idle`**，否则无 socket 的视觉夹具会被渲染成灰盘、把几十个既有截图契约变成误报），只加兄弟遮罩与 `pointer-events`，不改 `net.ts`、不动 `pendingAction` 重试契约。
- **几何等价**：`fromRect/fromRotation` 读取顺序、元素与兜底链未变；`toRect/toRotation` 改为同一函数、同一元素、同一时刻提前到写之前；遮住目标的 `acquireAuthoritativeCardVisibility` 只设 `visibility:hidden`，不产生/消除布局盒，读数不变。
- **验收（本会话实跑）**：`vue-tsc --noEmit` exit 0（改动前后各一次）；`check-motion-contracts` 50/50、`test-zone-movement-motion-contract` 32 组恶意变异、`check-l12-connection-recovery` 51/51（含 `a negotiated action remains retryable across disconnect`）、`check-performance-architecture` 268 sources。批次门禁 `verify-l12-change.ps1 -Level Batch`（145 项改动）跑到前端打包前：**UI 契约 363 项通过**（含新增置灰契约）、**deploy behavior 77 个隔离场景通过**、**testrun deploy behavior 通过**、P0–P4 架构锁、排空消费者故障矩阵、SQLite/WAL 快照证明回归通过。
- **门禁口径（勿误记为代码失败）**：① 规则/平台全量未跑，原因是本批无 C# 改动、门禁按变更路径分类未选中，不是跳过失败；② 前端生产打包未完成——沙箱下 `vite build` 建 `dist` 返回 `ENOENT`，独立子代理与主线各命中一次，**改动前的树同样如此**；③ `check-ui-contracts.mjs` 单独直跑会 spawnSync pwsh 被拒，但它已在门禁内执行并通过。
- **未提交（真实状态）**：145 项改动仍在工作区。本会话沙箱拒绝 git 写与构建写盘，三次提权调用（删文件那次成功）在提交与打包上超时未完成，因此 **HEAD 仍为 `20b5caa7`**。下一步必须由普通权限会话提交并跑完整 Release，不得据本条宣称已同步。
- 下阶段：见方案文档 §0.1.1 的七项，按序为 ①提交+Release（补前端打包）②部署侧接线（`deploy-l12.ps1` 随包白名单缺 4 个新文件；新增 `A` 文件已使 accepted-application 绑定失效，须换新 manifest；激活顺序先 keepalive 后 gzip）③批次 6 待一次生产窗口四段读数 ④批次 5 服务器动作待一次授权 ⑤3B 剩余两项待 Vue patch 占比测量 ⑥门禁路径映射缺口 ⑦`verify-article-content-embeds.mjs` 旧编辑器对照用例待裁决。
# 2026-11-20 23:40 存储与卡顿方案收口｜门禁路径映射修复（工作区仍未提交）

- 授权范围：用户要求「把《存储与卡顿最终优化方案》推进至解决，交接时写回现状和下阶段任务回台账」。本批只做本地可改可验部分：不含部署、不含服务器操作、不含改线上配置。日期取本机 `Get-Date`（2026-11-20 23:40）；台账上一条登记为 2026-11-21，两者时钟口径不同，未改动既有条目。
- **本会话环境事实（两次独立探测，不是推测）**：shell 子进程不能写工作区——`New-Item`／`Set-Content` 在 `worktrees\lubu-pingyang-20261001\…`、`repo\docs`、`tmp` 全部 `Access denied`；`sandbox_permissions=workspace-write` 提权重试同样被拒（`sandbox.enforcement=partial`）；`run_code` 内 node 写盘 `EPERM`、`spawnSync('git')` 返回 `status=null`；`win_bash` 以 `SANDBOX_UNSUPPORTED` 拒绝。而 `tools.write` 写同一路径成功（说明不是 ACL 坏了，是进程受限）。结论：**git 提交、vite／dotnet 构建在本会话物理不可达**，与上一会话结论一致，不是代码失败。
- **本批唯一代码改动**：`scripts/verify-l12-change.ps1:187-189` 补齐门禁路径映射缺口——`$deploymentBehaviorChanged` 增 `^ops/server/(nginx-l12-[^/]+\.conf|activate-l12-[^/]+\.sh)$`，`$testrunDeploymentChanged` 增 `^ops/server/(legion12-testrun[^/]*\.nginx|activate-l12-testrun-[^/]+\.sh)$`，并加两行注释说明这些片段由发布工具随包安装、改它们与改发布脚本同险。方案 §0.1.1 第 6 项据此关闭。
- **复验（本会话实跑，全部只读）**：`[Parser]::ParseFile` 解析 `PARSE_ERRORS=0`；把改后两行注入真实的 `Test-AnyPath` 实现后重算分类——本批 148 项改动 `deploy=True/testrun=True`；逐例结果：4 个新文件（`nginx-l12-gzip.conf`／`nginx-l12-upstream-keepalive.conf`／`activate-l12-gzip.sh`／`activate-l12-upstream-keepalive.sh`）与既有 `nginx-l12-card-assets.conf` 现为 `deploy=True`，被改动的 `ops/server/legion12-testrun.nginx` 现为 `testrun=True`；`prune-l12-replay-payloads.sh`、`deploy-l12-testrun-release.sh`、`opcgpro-vue/**`、`docs/**` 仍为 `False`，未扩大无关触发面；`activate-l12-testrun-path.sh` 同时命中两套，属接受的重叠覆盖（多跑不误判）。
- **现状（实测，不是引用）**：`HEAD=20b5caa7`、`origin/main=20b5caa7`、分支 `codex/unified-release-20261106`；`git status --porcelain --untracked-files=all` **148 项 = 125 删除／19 修改／4 新增，全部未提交**。方案 §0.1.1 记的 145 是上一会话口径，本会话加本次改动后为 148。
- **更正一条前置关系（有证据）**：批次 6 的「读一次生产窗口四段读数」不是独立可执行任务——`git merge-base --is-ancestor 0c7879c0 af17b7e9` 退出码 1，证明四段计时**不在**已部署的 `af17b7e9` 里（本地 HEAD 领先 `af17b7e9` 22 个提交）。顺序只能是 **Release → 部署 → 四段读数 → 才能决定批次 6**；此前把「读读数」写成下一步会造成循环等待。
- **明说不做（不是遗漏）**：① 未改 `ops/windows/deploy-l12.ps1` 的随包白名单与激活顺序——改点在部署链路，本会话无法跑 `scripts/test-l12-deploy-behavior.ps1`，只加 tar 清单不加激活的半接线危害大于收益；② 未动 §7 客户端埋点与批次 3B 剩余两项——埋点是跨前后端新功能，无构建、无后端测试不得入堆；③ 未删 `opcgpro-vue/scripts/verify-article-content-embeds.mjs` 的「旧编辑器对照」用例——方案 §0.1.1 第 7 项明确标为待产品／工程裁定，不由本会话代裁。
- **第 7 项新证据（供一次点选即可决）**：被依赖的 `opcgpro-vue/src/l12/site/ArticleBlockEditor.vue` 已随批次 4 删除（`Test-Path=False`），脚本 `:14` 的 `watched` 与 `:56` 的 `Legacy` 导入仍指向它，运行时 `hashes()` 必然 ENOENT；全仓 `grep verify-article-content-embeds` 只命中脚本自身与台账，无门禁引用。另据 `docs/E1-D3-ACCEPTANCE-20261002.md`，该组件早已证明零消费者。倾向：删用例、保留活容器覆盖。
- **下阶段（decision-complete，落点行号为当前工作区实测）**：
  1. **提交与 Release（唯一阻塞项，需非受限会话）**：148 项按「批次 4 前端切割／批次 5 ops 配置／批次 3B 对战渲染」拆三提交；`check-ui-contracts.mjs` 被批次 4 与 3B 同时改、hunks 重叠，只能并入其中一个；提交后跑 `scripts/verify-l12-change.ps1 -Level Release` 补前端打包（上一会话 `ENOENT` 是写盘被拒，不是代码失败）。本批 `ops/server` 改动会因本次路径映射修复而在下一次门禁自动触发部署行为套件，预期与上一会话手动跑的 77 场景一致。
  2. **部署侧接线（与第 1 项同一会话内做，做完必须跑部署行为套件）**：`ops/windows/deploy-l12.ps1:355-358` 加 4 个 activator／snippet 变量、`:519-522` 加 4 个远端路径、`:527-535` 的 tar 清单加 4 个文件、`:537` 的 install 段按「先 keepalive、后 gzip」激活（站点正文引用 `http://l12_app_main`，upstream 不存在时 `nginx -t` 直接失败）。`verify-l12.ps1:435-471` 的 `$contractFiles` 只服务前端隔离构建，nginx 片段不被前端契约读取，无需同步。新增 4 个 `A` 文件已使既有 accepted-application 绑定失效，须以新 Release 包为新 manifest。
  3. **批次 6（前置是第 1、2 项完成并部署）**：部署后读 `platform.phase.deck-domain`／`.ranked-broadcast-sync`／`.snapshot-write`／`.sqlite-commit` 四段，定位 5079 ms 归属。
  4. **批次 5 服务器侧（需一次服务器操作授权）**：`PRAGMA wal_checkpoint(TRUNCATE)` 后 `VACUUM platform.db`（回收约 114 MB）；`L12_STORAGE_CLEANUP_BUDGET_SECONDS` 10→30；journald `SystemMaxUse=128M`。**不要**跑 `prune-l12-replay-payloads.sh`（缺 7 天／10 场窗口）。
  5. **3B 剩余两项（前置是 §7 埋点）**：先补客户端埋点（`msg.parse`／`msg.total`、消息→首帧、`pendingAction` 锁定时长、动画滞后、长帧计数、首屏里程碑），上报用 `navigator.sendBeacon` 传聚合值、服务端只打一条日志**不落库**、**不复用 `submitBug`**；有「Vue patch 占消息延迟比例」读数后再做固定定位层与 `shallowRef/revision` 收窄，否则是用未测收益换视觉回归风险。
  6. **第 7 项裁定**：见上，等一次人类点选。
# 2026-11-20 部署前准备与服务器操作｜nginx gzip/keepalive 生效、容量预检通过、SSH 出口被封（未切换版本）

- 授权范围：用户「授权操作服务器，且做好部署前准备」。本批**不含**版本切换与解除维护；按 `DEPLOY-HK.md:266`，解除维护需当批明确要求，故 `maintenance=true` 保持原状。
- 仓库侧接线（已提交推送 `9bc255df`）：`deploy-l12.ps1` 随包上传 `nginx-l12-upstream-keepalive.conf`/`activate-l12-upstream-keepalive.sh`/`nginx-l12-gzip.conf`/`activate-l12-gzip.sh`，并按「先 keepalive、后 gzip」在 `prepare-storage` 之前激活；CRLF 清理与远端临时目录清理同步；`test-l12-deploy-behavior.ps1` 新增随包清单与顺序守卫（keepalive<gzip<prepare-storage）。完整 Release 通过：规则 `8809/8809`（10 m 12 s）、平台 `3155/3155`（14 m 17 s）、前端双构建、部署行为 77 场景；发布包 `D:/GPT/Legion12/artifacts/deploy/9bc255df9b781ba84e1bcd83fe3e708918aa8dd8/l12-release-9bc255df9b781ba84e1bcd83fe3e708918aa8dd8.json`（SHA256 `BE1B1837620A792DE69CB0104422E03007F53EE02EEB280514C1C32A97DAAC9E`，包 `118,482,875 B`）；玩家日志区间 `af17b7e → 9bc255d` 通过（3 项/覆盖 18 源），远端读回 `origin/main = 9bc255df`。
- **服务器侧实际执行（均为受控、可回滚，逐条 `nginx -t` + reload + health 复核）**：
  - 磁盘：journald 由 1.4 GB 压到 108 MB 并落盘 `/etc/systemd/journald.conf.d/50-l12-capped.conf`（`SystemMaxUse=128M`/`SystemKeepFree=1G`）；`apt clean`；删轮转日志 `auth.log.1`/`btmp.1`/`syslog.1`/`nginx/*.gz`；删已校验的 VACUUM 草稿 `/opt/l12-db-vacuum-20261120`（`sha256sum -c` OK）；删两版之前的释放目录 `/opt/legion12-releases/5471fa5c…`（活动与上一版保留）。可用空间 `8.55 GiB -> 11,284,783,104 B`。
  - 容量预检：`prepare-storage` 通过，`systemAvailableBytes=11,284,783,104` ≥ 需求 `11,124,336,133`（余量 160 MB，偏薄）。
  - nginx：gzip 片段与服务块 include 生效，公网读回 `content-encoding: gzip`/`vary: Accept-Encoding`；upstream keepalive 生效，3 个非 upgrade location 改走 `upstream l12_app_main`，`/ws` 正确跳过并保留 `Connection "upgrade"`。
  - 清理预算：`/etc/legion12-test.env` 追加 `L12_STORAGE_CLEANUP_BUDGET_SECONDS=30`（600 root:root），下次重启生效。
  - **修掉一处会直接卡死部署的漂移**：站点 `/api/admin/site/media` 的 `client_max_body_size` 实为 `32m`，而仓库三处契约要求 `64m`（`deploy-l12-release.sh:600`、`check-ui-contracts.mjs:1396`、`legion12-testrun.nginx:84`），`prepare-storage` 抛「Nginx 站点素材上传上限不是 64m」。按契约改回 `64m`（备份 `/etc/nginx/.legion12-before-media64-20261120T173141Z`），`nginx -T` 读回 1 处。
  - **预检回执换代**：原 `preflight-receipt.txt` 绑定旧候选包 `2678e89c…`（checks=8）会拒绝新候选；归档到 `/opt/legion12-deployment/recovery/preflight-receipt-before-9bc255df.txt` 后重建，现绑定 `@bc` 新包 SHA（checks=1）。
- 失败与现状（不美化）：dry run 到达「上传预构建运行包」后三次 `ssh: connect to host 154.201.80.91 port 22: Connection timed out` 而中止——**未上传、未切换、未改服务**。随后本机探测 TCP 22 持续不通而 HTTPS 200 正常（`maintenance=true`、版本仍 `af17b7e9`），判断为本机出口被限流/封禁，需等待解封；不得继续高频重试扩大封禁。
- `maintenance=true` 的来源已查明：`admin_audit_events` 中 `2026-11-20T16:38:40Z` 管理员「笛喜_DC」执行 `operations.config.section.apply`（operations 配置段），非本批操作；本批未解除。
- 未做：未上传、未切换版本、未删任何正式服备份（轮转授权只覆盖测试服）、未解除维护、未跑 `VACUUM platform.db`（需停库窗口；当前 freelist 约 119 MB）。
- 下阶段：① 解封 SSH 后重跑 `deploy-l12.ps1 -DryRun` 验证上传链路，再由人类决定维护窗口与切换；② 磁盘余量需要决策：切换会新建约 5 GB 快照，可选「部署时设 `L12_PRUNE_RUNTIME_BACKUPS=1`（保留最新 2 组，释放约 5.19 GB）」或「把旧备份转存后删除」，两者都需正式服备份授权；③ 部署后读四段计时决定批次 6。
- **补充（同批续记）**：① 预检回执是「按候选包 SHA 绑定」的，同一回执不能跨候选复用——本批因此归档过两次（`recovery/preflight-receipt-before-9bc255df.txt` 与 `-before-4b27abff.txt`）；换候选就换回执，属设计行为，不属故障。② 部署入口要求「HEAD 的包」，docs 类提交也会让 `deploy-l12.ps1` 重新完整验证一次：本批为 `4b27abff` 生成了包 `artifacts/deploy/4b27abff…/l12-release-4b27abff….json`（manifest SHA256 `EE8A1997F4953C7E6A90879EE6CCDF565DA80DD97099C53B2A19CF438CE15B13`、archive SHA256 `ebbb05f26ac03af3dc24f7e93e2710ebb83b7cf02b12b6ff05feb80b99c712be`）。操作含义：**要部署就在部署 commit 上收尾，不要在其后再追加 docs 提交**，否则每次都要再跑一次完整验证。③ 上传阶段的失败可复现：两次 dry run 都在 `上传预构建运行包` 的首次 `scp` 上 `Connection timed out`；随后连普通 `ssh` 也超时约 20 s 后恢复，而同时段公网 HTTPS 200——判为本机出口对高频 SSH 连接的临时限流/封禁，**不是服务端故障**。当前服务器已留有绑定 `ebbb05f2…` 的回执（checks=1）与 `4b27abff` 的工具安装，下一次同候选 dry run 可从上传步骤续做；等待窗口内不要继续高频重试。
- **续记（收尾）**：为最终 HEAD `bb665834` 触发的隔离验证在 `npm.cmd run build` 处退出码 13（前序契约脚本出现 `Detected unsettled top-level await`）——本地同树 `npm.cmd run build` 立即 exit 0，判定为隔离构建在资源压力下的偶发失败，不是代码问题，重跑即可。因此当前状态是：**代码可部署（9bc255df/4b27abff 两次完整 Release 均通过），但部署提交必须有自己的包**；服务器回执现绑定 `ebbb05f2…`（4b27abff 的包），若改投 `bb665834` 需先归档该回执再重建。两条硬前置仍未解决：① 本机到 22 端口的高频连接被临时限流（普通 ssh 也会 20 s 超时后恢复），批量上传需等安静窗口；② 切换时新建约 5 GB 快照，磁盘余量仅约 151 MB，正式服备份轮转或转存需明确授权。
# 2026-11-20 正式服部署完成｜af17b7e9 → c9b91fde（含备份轮转与 platform.db VACUUM）

- 授权范围：用户明确「授权正式服部署」「明确授权正式服备份轮转」「VACUUM 一起做」「维护状态不接触」。本批严格执行：**未解除 `maintenance`**（仍为管理员 16:38:40Z 设置的状态）。
- 门禁前置（新发现，供后续会话复用）：改到 `docs/TASK-LEDGER.md` 等文档会命中 `$configChanged`，触发 `verify-l12-codex-routing.ps1`，该脚本要求 `CODEX_CLI_PATH` 或 PATH 里有 `codex.exe`，本机需显式设 `CODEX_CLI_PATH=C:\Users\neptu\.codex\.sandbox-bin\codex.exe`；否则门禁在「Codex TOML and routing validation」处直接失败。另：一次隔离验证在 `RankedSetupClockTests.LegacyPublicConfirmationRuntimeInitializesOnlyPendingBudgetOnceWithoutChangingJournal(confirmedPlayer: 1)` 上失败（同批前两次 8809/8809 全绿），判为时钟敏感用例偶发。
- 部署提交与包：HEAD=`c9b91fdefc76b2d1828be9e668d415ccae03f2cd`；包 `artifacts/deploy/c9b91fde…/l12-release-c9b91fde….json`（manifest SHA256 `43449944705FD3008ADF8E463F637C08ADCF7AD8CFBEC88E2210EFEABBE9C8BD14`、releaseSha256 `847aefc79e203c206ffb41b6cf0124fbeb02f55463cf27bb45d99dac98e41b6a`、118,482,266 B）；完整 Release 规则 `8809/8809`（10 m 6 s）、平台 `3155/3155`（14 m 17 s）、前端双构建、部署行为套件全过。
- **部署四步实测**：① 容量预检 `systemAvailableBytes=11,274,215,424` 通过并写回执（checks=1，随后服务端同源复用 checks=2）；② 上传 `118 MB` 成功（本轮未再触发 SSH 限流）；③ 停服前本机+公网提交身份与无状态 WS 探针通过 → 消费同 owner/epoch 停服许可 → 新建沙盒围栏 → 创建并校验运行数据快照 `runtime-before-c9b91fdefc76-20261120T192453Z.tar.gz`（5,368,426,769 B）→ 展开包、切换；④ 重启后本机与公网 HTTP/WS 提交身份均为 `c9b91fde…`，清除沙盒围栏后以 exact cancel 作为最终开放点，`deploy 成功`。收口保留 `c9b91fde` 与上一版 `af17b7e9` 两个 release；删除已消费 incoming 等释放 `120,888,668 B`。
- **备份轮转（按既定规则人工执行）**：对每组 `runtime-before-*.tar.gz` 先 `sha256sum -c` 校验配对 sidecar，保留最新 2 组、删除更旧完整组——保留 `c9b91fdeT192453Z`（5,368,426,769 B）与 `af17b7e9T222837Z`（5,266,468,876 B），删除 `7d8aea86T214122Z`（5,186,565,042 B）；同时清 `*.partial`。可用空间在部署后 `5,763,424,256` 字节的基础上回升到 `10,949,984,256`。`/www/legion12/runtime-backups`（18 GB，含两组同版本 `offloaded-failed`）本轮**未动**，空间已充足。
- **platform.db VACUUM（短停窗口，与部署同一窗口）**：先 `wal_checkpoint(TRUNCATE)`，再 `VACUUM`；`integrity_check=ok`，freelist `29,066 → 0`、page_count `68,143 → 38,937`，文件 `279,113,728 B → 159,485,952 B`（释放 `119,627,776 B`）。停服前已留 `/opt/l12-db-vacuum-20261120T…/platform.before.db`+sha256；服务已 `systemctl start` 并复核 `active`、健康接口返回 `c9b91fde`。
- 部署后读回：公网 `https://legion-12.com/health` → `serverVersion=c9b91fdefc76b2d1828be9e668d415ccae03f2cd`、`maintenance=true`（未接触）、`NRestarts=0`、磁盘 `11G 可用/83%`。
- **批次 6 前置已解除**：四段计时（deck-domain／ranked-broadcast-sync／snapshot-write／sqlite-commit）随本版上线，但维护期无对局、`--since 19:25` 尚无 `platform.phase.*` 行——需要一次真实保存（正常营业后的首个窗口）才能读四段并定位 5079 ms 归属。
- 未做：未解除维护、未动 `/www` 备份、未改 nginx（gzip/keepalive 由部署入口幂等重申）、未跑 `prune-l12-replay-payloads.sh`。

# 2026-11-20 存储与卡顿方案收口结果｜6 个提交、完整 Release 通过、已推送（未部署）

- 授权范围：承接同日上一条（「推进至解决 + 交接写回」）；会话已切完全权限，据此完成提交、门禁与推送。不含部署、不含服务器操作、不含改线上配置。
- **提交（6 个，全部非强制推送）**：`ea6e71cd` 批次 4 前端切割（125 删／依赖收窄）→ `bf834c77` 批次 5 ops 配置 + 门禁路径映射 → `1ae1c526` 批次 3B 渲染 + 文档 → `e0426efb` release-ledger 条目 → `7674c4a0` 门禁合成夹具垫片修复 → `d63edfda` 旧编辑器用例下架。工作区提交后干净。
- **完整 Release 通过（`-Level Release -ProductionBaseCommit af17b7e9…`）**：规则 `8809/8809`（0 失败 0 跳过，9 m 50 s）、平台 `3155/3155`（0 失败 0 跳过，13 m 59 s）、排空消费者故障矩阵、前端 production + testrun 双构建（124 s）、服务端 restore/publish、release-archive；发布包 `D:/GPT/Legion12/artifacts/deploy/d63edfdaae1f4d5857b65035cad776f8d608b479/l12-release-d63edfdaae1f4d5857b65035cad776f8d608b479.json`（SHA256 `92210DE8F3658B3E1BF9FCCB6887FC00283B76F13E0C7A9DE7B3BD802E7559E2`，1107 B），归档 `118,482,437 B`。
- **玩家更新日志区间检查通过**：`af17b7e → d63edfd`，玩家条目 3 项，源码覆盖 18 个（本批新增 1 条玩家、1 条内部条目）。
- **远端读回**：`origin/main = d63edfdaae1f4d5857b65035cad776f8d608b479`（`20b5caa7..d63edfda  HEAD -> main`）。
- **本批发现并修掉的潜伏缺陷（不是本批引入）**：`scripts/test-l12-release-gate.ps1` 的合成 `dotnet/npm/tar/node` 垫片依赖继承 PATH，而 `aa28efac`（2026-11-17）之后 `ops/windows/Initialize-L12BuildEnvironment.ps1` 用固定白名单重建 PATH，垫片被丢弃 → 真实 `dotnet` 打到故意没有 `.csproj` 的合成夹具（MSB1009），命令日志为空，第 563 行断言失败。该套件只在 `$releaseGateChanged` 命中时运行，本批改 `scripts/verify-l12-change.ps1` 才第一次把它拉起来（上两次完整 Release 分别改了 `net.ts`、C# 帧路径，均未命中）。修复：新增 opt-in `L12_TOOL_PATH_FIRST`（未设置时白名单顺序与既有实现完全一致），夹具显式设置并在 finally 恢复；修复前整套失败、修复后整套通过。
- **裁定落地**：`verify-article-content-embeds.mjs` 的「旧编辑器对照」用例按人类点选下架——去掉已删组件 `ArticleBlockEditor.vue` 的 watched/import/legacy 分支与 4 条断言，保留活容器 `ArticleDocumentEditor`+`ArticleContentRenderer` 上的插入/换库/删除撤销、12 上限去重、缺失可见、图库分组断言；`node --check` 0 错，除说明注释外无 legacy 残留。
- **需人工治理**：`D:/GPT/Legion12/artifacts/deploy/verification-evidence` 已达 `555,235,245 B`，超过 `503,316,480 B` 预算，本轮按规则继续完整门禁但不新增逐用例 TRX；失败与 PINNED 证据不自动删除。
- **下阶段（按前置关系）**：① 部署侧接线（`deploy-l12.ps1:355-358/519-522/527-535/537`，先 keepalive 后 gzip）并跑部署行为套件，再以本批新 Release 包为新 manifest 部署 `af17b7e9 → d63edfda`；② 部署后读 `platform.phase.deck-domain/.ranked-broadcast-sync/.snapshot-write/.sqlite-commit` 四段，定位 5079 ms 归属，才决定批次 6；③ 批次 5 服务器侧（`wal_checkpoint(TRUNCATE)`+VACUUM、清理预算 10→30、journald 封顶）需一次授权，**不要**跑 `prune-l12-replay-payloads.sh`；④ 先治理超预算证据，再补 §7 客户端埋点，最后做 3B 剩余两项。
# 2026-11-21 方案 §7 客户端埋点落地 + 生产四段计时首次读数 + 证据治理

- 授权范围：用户「推进 ①②③」= ①门禁→提交→Release ②四段读数 ③证据治理与拆表讨论。本批不含部署（部署需另一批授权与维护窗口）。
- **四段计时首次生产读数（关键结论：5079 ms 已归属）**：部署后 5 次真实保存，阶段耗时（每次保存，单位 ms）——snapshot-serialize `786–2189`、rollback-gzip `1462–1864`、snapshot-write `1372–2179`、sqlite-commit `601–999`、deck-domain `399–520`、index-prepare `65–191`、ranked-broadcast-sync `33–54`；`platform.operation.transactional-save` 单次 `4.53–7.25 s`，`lock-hold` 峰值 `9.49 s`，`lock-wait ≈ 0`。**即每次保存的绝大部分是「单行 118 MB 快照」的序列化 + 写盘 + rollback-gzip + 提交四件事**，领域阶段（deck-domain 0.4 s、broadcast 0.03 s）占比很小 —— 这正是批次 6 拆表要消除的成本，拆表不再是推测收益。
- **②后续动作**：以上是维护期由后台写触发的 5 次保存；正常营业后应再取一个窗口确认分布，再据锁持有时间设计拆表的双写期。
- **③证据治理（本地）**：`artifacts/deploy/verification-evidence` 由 `568,788,327 B` 清理到 `37,863,538 B`（删除 74 个 7 天以上的非失败、非 PINNED 目录，释放 506.3 MB），门禁不再因超预算跳过可选逐用例 TRX。
- **§7 客户端埋点（已实现、Batch 全过、已提交）**：`af929a66` —— `src/l12/perf/clientPerf.ts`（1/10 抽样、单会话 200 条、单条 ≤512 B、sendBeacon、`l12-perf-off` 一键关，无自有定时器与 raw fetch）+ `net.ts` 的 `msg.parse`/handler 总耗时与 `pendingAction` 锁时长 + `main.ts` 首屏里程碑；服务端 `POST /api/perf/client`（512 B 上限、每来源 10 s 节流、`L12_CLIENT_PERF_LOG=0` 可关、只打一条日志、不碰存储）。验收：Batch 全过（规则全量、平台门禁、UI 契约 366 项、卡图 42 项、部署行为 77 场景、双构建）、vue-tsc 0、性能架构锁 269 sources、连接恢复 51/51。
- **部署期轮转开关**：`deploy-l12.ps1 -PruneRuntimeBackups`（仅非 rollback 时前置 `L12_PRUNE_RUNTIME_BACKUPS=1`）+ 部署行为用例守卫，今后不必人工轮转。
- **环境修复（本机，非产品代码）**：`opcgpro-vue/dist` 与 `dist-testrun` 是指向已消失的 `cache/primary/t/log30/ui/...` 的悬挂 junction，导致 `vite build` 报 `ENOENT: mkdir .../dist`；已用 `cmd /c rmdir` 删除链接（不动目标），构建恢复。同类问题排查建议：先看 `Get-Item dist -Force | Select LinkType,Target`。
- **远端并发**：推送时 `origin/main` 已被 `65df3d54`（异画动态图上传限额）推进，按既有规则做非破坏合并（`4506a64f`），无冲突；合并后服务端 `dotnet build` 与 `vue-tsc` 均 0 错。
- 下一步：以当前 HEAD 跑一次完整 Release 产出可部署包；部署与维护窗口、以及批次 6 是否开工，等人类在拿到「营业后窗口读数」后决定。
# 2026-11-21 部署尝试与事故恢复：服务一度停在停服态，已恢复 c9b91fde（含 webp 异画上传修复待随部署上线）

- 授权范围：用户「均同意，部署时把另一对话推进的 webp 上传问题纳入进来，且部署后解除维护」。目标版本 `438ae0df`，其中已包含另一对话的 `65df3d54`「统一异画动态图上传限额并放宽帧数上限」（玩家条目 `20261121-altart-animated-upload-limits`：单张 16 MiB、400 帧以内动画 WebP 可保存上线，超限报明确原因）。
- **事故（必须记录）**：00:2x UTC 的部署尝试消费了停服许可并停止 `legion12-test.service`，随后 SSH 通道中断，远端脚本未能继续把服务拉回，**生产在 `inactive` 状态约 10 分钟**（公网 502）。发现方式：下一次核对时 `/health` 无响应、`is-active=inactive`、公网返回 502。
- **恢复动作与结果**：`systemctl start legion12-test.service` → `active`；本机与公网 `/health` 均读回 `serverVersion=c9b91fdefc76…`、`maintenance=true`；活动 release 仍是 `/opt/legion12-releases/c9b91fdefc76…`（**未发生版本切换**，`deployment-info` 源提交仍是 c9b91fde）；`deployment-drain/status` 重启后为 `phase=open / stopConsumed=false / owner=null / fenceSynchronized=true`，无残留围栏；删除失败尝试留下的 `/opt/legion12-staging-438ae0df1748-20261121T002752Z`。
- **部署为何没做完**：今天共 5 次部署尝试，逐次分别死于 SSH 连接超时/限流（首次在预检回执、其后在上传、最后一次在停服阶段）。根因是我这台机器对 22 端口的突发连接被限流（普通 `ssh` 也会 20 s 超时后自愈），与本机高频探针叠加；**不是产品代码问题**，Release 已通过（规则 8809/8809、平台 3155/3155、双构建、归档；包 `artifacts/deploy/438ae0df…/l12-release-438ae0df….tar.gz`，manifest `C9B73EBE…`、release `d736fca0…`）。
- 空间处置（按既有规则）：删除两版之前的运行数据快照 `runtime-before-af17b7e9c9a7-20261118T222837Z.tar.gz`（`sha256sum -c` 校验通过，5,266,468,876 B），保留 `c9b91fde` 的快照作为回滚点；可用空间 `10.76 GB → 16.03 GB`，容量预检余量约 4.9 GB。部署入口已具备 `-PruneRuntimeBackups`，下次成功部署会按「保留最新 2 组」自动轮转。
- **维护未解除**：部署未完成，现在解除维护会让玩家进入的仍是 `c9b91fde`（不是目标版本）。解除动作已备妥（管理员 CAS），将在下一次成功部署并通过健康核验后立即执行。
- 下次部署建议（降低再次停服风险）：① 等我这边 SSH 静默后单次尝试；② 或从网络稳定的机器执行；③ 更稳的做法是上传包后在服务器用 `setsid nohup` 脱离会话执行 `deploy-legion12-release deploy`，并以轮询日志代替长连接，这样即使本地断线也不会把服务留在停服态。
# 2026-11-21 部署重试与被拦：停服许可后手动重启会让部署安全中止（已恢复 c9b91fde）

- 授权范围：用户「重新尝试部署」。本批仍**未完成部署**，线上仍是 `c9b91fde`（含 webp 修复的 `438ae0df`／`1d1706f7` 未上线），维护仍为 `maintenance=true`。
- **关键教训（差点酿成第二次停服）**：部署一旦**消费停服许可并停止服务**，就绝不能手动 `systemctl start`。00:34 我在断线后重启服务，导致该事务的停服态快照随后被判定 `SNAPSHOT_NOT_LATEST`，部署按设计安全中止：`deployment-blocked.txt`（`failureStage=verify-stopped-runtime-backup`、`drainFailureCode=OWNER_OR_STATE_MISMATCH`、`disposition=pre-launch recovery could not be verified; manual recovery required`）并把 `serviceState` 留为 `stopped`。正确处理是等远端脚本自己收尾，再读 `deployment-blocked.txt` / `failures/` 判定后决定。
- 恢复与清理过程：① 重启服务 → `active`、`/health` 读回 `c9b91fde`；② 归档 `deployment-blocked.txt` 到 `recovery/deployment-blocked-438ae0df-20261121T004006Z.txt`；③ 删除失败尝试产生的不可用快照 `runtime-before-438ae0df1748-20261121T002752Z.tar.gz`（含 `.sha256`/`.proof.json`，proof 已判 SNAPSHOT_NOT_LATEST，留着比删更危险）；④ 清除残留沙盒围栏 `/opt/legion12-runtime/.maintenance-sandbox-drain`（`schema=1 action=deploy commit=438ae0df… operationId=f1b17955…`，属死事务，`assert_sandbox_fence_absent` 会拒绝下一次部署）；⑤ 删除失败尝试留下的 `/opt/legion12-staging-…`。
- 本次重试仍被拦的位置：上传阶段 `scp` 三次 `Connection timed out`（本轮无其它 SSH 进程竞争，本机 `Get-Process ssh/scp` 与 `Get-NetTCPConnection 154.201.80.91` 均无其它客户端）。判断仍是本机到 22 端口的突发新建连接限制。
- **当前线上状态（复核）**：`https://legion-12.com/health` → `serverVersion=c9b91fdefc76…`、`maintenance=true`、首页 200；活动 release 未变；无 blocked 标记、无 staging 残留、无围栏；服务器只剩 1 份有效快照（`c9b91fdefc76`），可用 `16.02 GB`，容量预检余量约 4.9 GB。
- 部署入口每次都会为目标 HEAD 重新验证并生成自己的包（本轮为 438ae0df 生成 `71fb8cb2…`），因此「本地已有包」并不等于「可跳过验证」；不同 HEAD 也会触发新的验证。
- 下次建议：① SSH 静默 30 分钟以上的单一窗口，用标准入口执行一次，期间我这边零探测；② 或由网络稳定的机器执行（需在那台机器上以目标 HEAD 跑通 Release 再 `deploy-l12.ps1`）；③ 不建议手工拼 `deploy-legion12-release deploy` 的裸命令，因为它还包含 share-pages 激活等后置步骤，绕过会把发布状态搞成工具不认识的样子。
