# 对战界面审计与修复台账

> 建立日期：2026-11-23 · 基线：`main@fd0d602e`（含工作区 19 个未提交改动，未被本台账触碰）
> 取证方式：只读静态审计（前端 `opcgpro-vue/src`、服务端 `服务端WebSocket/**`、验证脚本 `opcgpro-vue/scripts`）。未做真机/浏览器渲染。
> 审批策略：本会话为"不询问"（审批提示自动拒绝）。因此 §1 的 D1–D4 按各条**建议口径**推进；如需改变，请在 A 批合并前提出。
> 关联文档：`docs/BATTLE-UI-NAMES.md`（A01–E07 分区编号）、`docs/UI-ARCHITECTURE.md`、`docs/ADAPTIVE-LAYOUT-TARGET.md`（不可回退约束 7）、`docs/BUGFIX-REGISTRY.md`（修复后条目落此）。

## 0. 状态图例

| 状态 | 含义 |
|---|---|
| `待决策` | 需要用户拍板后才可执行 |
| `待修复` | 已确认，等待排期 |
| `修复中` | 已有文件租约与改动在进行 |
| `待验收` | 已改完，等待门禁与视觉证据 |
| `已验收` | 门禁 + 视觉证据通过，注册表已登记 |
| `已归档` | 不修或转为设计约束 |

优先级：**P0** 卡死/错位/信息错误；**P1** 可用性与一致性显著缺陷；**P2** 打磨项。

---

## 1. 阻塞项：待拍板决策

| ID | 决策 | 建议口径 | 备选 | 影响批次 | 状态 |
|---|---|---|---|---|---|
| D1 | 浮层层级刻度 | 宿主 `#l12-landscape-teleports` 从 100000 降到战场层 2600；`style.css` 引入 `--l12-z-*`（board 0–1000 / 战场浮层 2000–2900 / toast 3000 / GM 3100 / 设置 4000） | 全量 Teleport 同栈；或维持现状只提 toast | A | `待决策` |
| D2 | 手机抽屉形态 | 两个抽屉保持"居中卡片"（560/420px 上限），从 `mobileViewport.css:96` 通用全屏规则中排除 | 改为全屏抽屉（需重做 header/滚动） | A | `待决策` |
| D3 | 场面确认条坐标 | D04/D05/D06 移出 `.board-stage`，改用逻辑视口坐标 | 保留画布内，改用反向补偿字号 | A | `待决策` |
| D4 | 文案口径 | 放弃类统一「不发动」（对齐 `L12PromptsAndSetup.cs:315`）；支付阶段保留「取消打出」特例 | 全面改「取消」 | A、B | `待决策` |

---

## 2. 缺陷台账

### 2.1 P0

| ID | 区域 | 问题 | 证据 | 批次 | 守卫 | 状态 |
|---|---|---|---|---|---|---|
| BUI-001 | D-C02/D06 手机抽屉 | 「对局记录」「士气选择」在手机横屏下被拉成全屏后仍带 `translate(-50%,-50%)`，标题与关闭按钮出屏；且无 Esc、无点遮罩关闭 → 无法退出 | `mobileViewport.css:96-100`（`inset:0!important;width/height:100%!important`）vs `GameBoard.vue:1780`（transform 无人覆盖）、`:2268-2269`（覆盖无 `!important`）、`:1316-1319`（仅按钮） | A1 | GRD-01/03/05 | `待修复` |
| BUI-002 | 全局层级 | Teleport 宿主 `z-index:100000` 恒压设置(4000)/GM(2100)/结算(40)/toast(30)；提示进行中打开设置 → 弹框被盖、点击被吞、设置无 Esc → 死锁 | `mobileViewport.css:25-26`（不受横屏门控，桌面同样生效）；`GamePage.vue:136`；`GmPanel.vue:145`；`style.css:59` | A2 | GRD-02 | `待修复` |
| BUI-003 | D04/D05/D06 | 四块 `board-target-controls` 位于带 `transform:scale()` 的 `.board-stage` 内，1366×768 下按钮物理字号约 9.3px | `GameBoard.vue:1368-1399`（stage 至 `:1402` 才关闭）、`:1453`（`position:fixed;z-index:2147483500`）、`:1463`（同元素再写 `z-index:3000`）、`:1066`（inline scale） | A3 | GRD-06 | `待修复` |
| BUI-004 | D01–D08 标题 | `kindLabel()` 只翻译 5 类，其余直接把英文枚举写上屏（`OPTION`、`active-target`、`hand-card`、`field-legion`、`target-morale`…），仅 `option` 一类被 `uiPattern='effect-decision'` 遮蔽 | `PromptOverlay.vue:579`、`:584`、`:601`；服务端 kind 统计见 §6 | A4 | GRD-04 | `待修复` |
| BUI-005 | D04/D05/D06 + D01 | 同一 `skip` 三种叫法：「不发动」「取消」「不选择」；主按钮在「确认发动/确认选择/确认费用」间混杂 | `GameBoard.vue:1376`、`:1385`、`:1377`、`:1394-1397`；`PromptOverlay.vue:735`、`:749` | A5 | GRD-05 | `待修复` |
| BUI-026 | 测试基建 | 预览夹具失真三处：① 无 `#l12-landscape-teleports` 宿主（浮层 Teleport 到 body）；② 未调用 `useLandscapeViewport`（`App.vue:18` 才有），`data-l12-viewport` 从不置位；③ 未引入 `mobileViewport.css`（仅 `App.vue:13` 引）。后果：`html[data-l12-viewport]` 全部分支零覆盖 —— 这正是 BUI-001/002/013 未被 555 张截图发现的原因 | `scripts/preview-l12-battle-layout.mjs:266`（原始 HTML）、`:243`（原始挂载）；`App.vue:13/18/84` | A0 | GRD-01 | `已修复（见 §9）` |

### 2.2 P1

| ID | 区域 | 问题 | 证据 | 批次 | 守卫 | 状态 |
|---|---|---|---|---|---|---|
| BUI-006 | 全部浮层 | Esc 关闭仅 2/17；关闭手段（×/遮罩/最小化/Esc）组合出 6 种不同子集；无焦点陷阱、无关闭后焦点恢复 | `grep Escape` → 战场仅 `BattleUtilityDock.vue:80`、`CatalogCardDetails.vue:9` | A（抽屉）+ B（其余） | GRD-01 | `待修复` |
| BUI-007 | C02 对局记录 | 31 条 `omitted` 中 30 条是真实事件，`effect-noop/effect-rejected/ability-rejected/initiative/end-turn` 全部不可见 → 玩家点「发动」没反应时查不到原因 | `BattleEventLog.vue:8-13`、`:18-22` | B1 | GRD-07 | `待修复` |
| BUI-008 | C02 标签 | labels 仅 41 个 key，其余事件类型统一显示「记录」 | `BattleEventLog.vue:14` | B1 | GRD-07 | `待修复` |
| BUI-009 | A03/D01/C02 | 无「摘要 + 展开」分层；同一段卡效全文三处并存 | `GameBoard.vue:421`、`PromptOverlay.vue:602`、`BattleEventLog.vue:107` | B2 | — | `待修复` |
| BUI-010 | 最小化态 | 最小化后只剩「展开」按钮 + 倒计时，无"谁在决策/剩多久/几个候选" | `PromptOverlay.vue:593-597`、`:848` | B3 | — | `待修复` |
| BUI-011 | D01 页脚 | `选择 ${minChoose}–${maxChoose} 项` 在 1/1 时输出「选择 1–1 项」；「已选择 0/1」不含下限 | `PromptOverlay.vue:748`；`GameBoard.vue:1374`、`:1389` | B4 | — | `待修复` |
| BUI-012 | 触摸目标 | 7 处 <32px（`.prompt-minimize` 32×27、`.master-minimize/.master-close`、`.faction-close/.faction-minimize`、`.mobile-card-inspector header button`、`.mobile-record-overlay button`、`.mobile-card-inspector-handle`、`.board-control-minimize`） | `PromptOverlay.vue:811`；`MasterOverlay.vue:35/65`；`PlayerMat.vue:477/505/569`；`GameBoard.vue:1784/2052/2170/2639` | B5 | GRD-06 | `待修复` |
| BUI-013 | 4 个浮层 | 完全无逻辑视口分支，横屏旋转时 `100vw/100vh` 取物理值 → 溢出/被裁：`.card-picker`（且不在 `mobileViewport.css:82` 白名单）、`.catalog-detail-dialog`、`.battle-dialog`、`.toast`（连 media query 都没有） | `SandboxCardPicker.vue:88`；`mobileViewport.css:82` | B7 | GRD-01 | `待修复` |
| BUI-014 | D07 调度 | 无「不调度」出口与说明，只能确认调度 | `PromptOverlay.vue:764-770` | B8 | — | `待修复` |
| BUI-015 | 视角词 | 「对手」与「对方」并存（战斗条写「对手」，日志统一替换成「对方」） | `GameBoard.vue:1224`、`:1227` vs `BattleEventLog.vue:77` | B6 | GRD-05 | `待修复` |
| BUI-016 | 浮层基座 | 遮罩 7 组取值（blur 0/2/3/5/7/8px 六档）；边框圆角不统一；标题栏非 sticky；z-index 4 个数量级 | 见 §2.4 对照表 | C0 | GRD-02 | `待决策` |
| BUI-027 | 验收脚本 | `capture-current-battle-acceptance.mjs` 在纯净树上即红：`:113` 用 `.left-rail > .mobile-card-inspector-handle` 取把手，但把手已被 Teleport 到宿主，选择器永不命中 → `:126` 断言必失败 | 实测：`railHandle: []`、`globalHandle: {x:4,w:88}`、面板 `w:736` | A0 | GRD-03 | `已修复（见 §9）` |
| BUI-028 | 验收脚本 | 两个手机抽屉（`.mobile-record-overlay`、`.mobile-morale-overlay`）只截图、不断言边界 | `capture-current-battle-acceptance.mjs:147-154` | A1 | GRD-03 | `待实现` |
| BUI-029 | 验收脚本 | `openAbilityDialog` 在夹具下等不到「发动」按钮（8s 超时），验收矩阵后段无法跑完 | `capture-current-battle-acceptance.mjs:39-42`、`:167` | A0 | GRD-03 | `待排查` |
| BUI-017 | 响应断点 | 三套并行机制互相打架：固定 1600×760 画布 scale、`data-l12-*` 逻辑视口、物理 `@media(max-width:700/760/800)`；`data-l12-compact` 被设置但**前端 0 处消费**（死属性）；两套 compact 阈值互不引用 | `mobileViewport.ts:157-166`；`GameBoard.vue:700`；`mobileViewport.ts:23-34` | C0 | GRD-01 | `待决策` |

### 2.3 P2

| ID | 区域 | 问题 | 证据 | 批次 | 状态 |
|---|---|---|---|---|---|
| BUI-018 | C02 | `冻结进攻值 → 进攻值` 是死代码（服务端无此串，全仓仅脚本/文档出现） | `BattleEventLog.vue:74` | B6 | `待修复` |
| BUI-019 | 战斗层 | 使用 `⚔` 字符，与项目"文字替代 emoji"约定冲突 | `GameBoard.vue:1226` | B6 | `待修复` |
| BUI-020 | E04 | `PhasePlayback` 不渲染任何文字，名不副实 | `PhasePlayback.vue:59` | B6 | `待修复` |
| BUI-021 | C02 | labels 中 `effect-response/effect-activation/search` 无对应服务端事件（死条目） | `BattleEventLog.vue:14` | B1 | `待修复` |
| BUI-022 | toast | 无 `role="alert"`、不会自动消失、z-index 30 低于所有浮层 | `GamePage.vue:103`；`style.css:59` | A2 | `待修复` |
| BUI-023 | D17 结算 | 最小化按钮桌面 `display:none`，仅手机可用 → 跨端能力不对等 | `GamePage.vue:138`、`:153` | B9 | `待修复` |
| BUI-024 | 浮层动效 | 浮层内仍有 `dice-shake`/`waiting-pulse`，无 `prefers-reduced-motion` 兜底 | `PromptOverlay.vue:807`、`:822` | B5 | `待修复` |
| BUI-025 | 恢复入口 | `--l12-mobile-hand-h`/`--l12-mobile-action-w` 只在 `.mobile-landscape-board` 定义，Teleport 出去的恢复条取不到 → 恒回落 64px；且两套锚点公式并存 | `GameBoard.vue:2405`、`:2427`、`:2633-2636`；`PromptOverlay.vue:848` | B3 | `待修复` |

### 2.4 浮层一致性对照（17 个层的现状快照）

| 维度 | 现状 | 结论 |
|---|---|---|
| Teleport 到宿主 | 11/17 | 两套坐标体系 |
| Esc 关闭 | 2/17 | 不统一 |
| z-index | 100000 / 4000 / 4500 / 4700 / 3000 / 2147483600 / 2147483640 / 40 / 30 | 无刻度 |
| 遮罩 | 7 组色值 + blur 六档；手机抽屉用 `box-shadow:0 0 0 100vmax` | 无统一 |
| `role="dialog" aria-modal` | 15/17（`GraveyardOverlay` 缺） | 基本齐 |
| 焦点陷阱/焦点恢复 | 0/17 | 缺失 |
| 标题栏 sticky | 2/17 | 缺失 |

---

## 3. 能力缺口（非缺陷，属形态升级）

| ID | 缺口 | 现状证据 | 对标 | 批次 | 状态 |
|---|---|---|---|---|---|
| GAP-01 | 无「自动通过/偏好」通道 | `Prompt` 类型无偏好字段（`types.ts:175`）；`suppressedPromptId` 为死路径（仅 `PromptOverlay.vue:16-17,32-36` 读取、`GameBoard.vue:1400` 单点喂入） | MTGA Auto Tap/Auto Order；Master Duel Activation Confirmation | C2 | `待决策` |
| GAP-02 | 结算顺序不可视 | `StackItem` 数据齐全（`types.ts:193`）但 `stack-*` 只进文本日志（`BattleEventLog.vue:9`） | LoR Spell Stack | C3 | `待决策` |
| GAP-03 | 无目标连线层 | `l12/game` 内 SVG 仅 `OsirisVictorySequence.vue:28-29` | Hearthstone beam | C5 | `待决策` |
| GAP-04 | 二元发动仍走全屏模态 | `PromptOverlay.vue:808`（`inset:0` + blur + `aria-modal`）；`sourceInstanceId` 已就位但只用于跳详情（`:301-306`） | 战场内确认条 + 来源卡 callout | C1 | `待决策` |

---

## 4. 待验证项（结论前不得引用）

| ID | 问题 | 验证方式 | 状态 |
|---|---|---|---|
| VQ-01 | `optional-target` 提交空 `cardInstanceIds: []` 是否等价 `skip`（`GameBoard.vue:1377` 在 `minChoose=0` 时允许 0 选择点「确认发动」） | 引擎确定性场景：提交空列表观察分支语义 | `待验证` |
| VQ-02 | 超时自动选择的实际行为（用于给按钮补「超时默认：…」） | 服务端 prompt 超时处理代码 + 场景 | `待验证` |
| VQ-03 | OPTCG Sim / Pokémon TCG Live 的游戏内浮层形态 | 实操录屏或 MOOgiwara `client/` 源码 | `待验证` |

---

## 5. 守卫台账

| ID | 守卫 | 类型 | 断言要点 | 接线 | 状态 |
|---|---|---|---|---|---|
| GRD-01 | `scripts/check-mobile-overlay-contracts.mjs`（新） | 静态 | ① 每个 `mobile-safe-overlay` 命中非全屏分支；② 宿主 z-index 低于设置弹框；③ `translate(-50%,-50%)` 不得与宿主 `inset:0!important` 共存；④ `role="dialog"` 文件须含 Escape 或显式例外；⑤ 浮层小按钮 `min-height ≥ 32px`；⑥ 浮层内禁用 `vh/vw` 尺寸 | `npm run check:ui-contracts` → `verify-l12-change.ps1` | `待实现` |
| GRD-02 | 同上，层级断言 | 静态 | `#l12-landscape-teleports` 与 `--l12-z-*` 变量的相对顺序 | 同上 | `待实现` |
| GRD-03 | `capture-current-battle-acceptance.mjs` 扩展 | 浏览器（人工） | 夹具保真（宿主/逻辑画布/mobileViewport.css）**已完成**；失效选择器**已修**；待补：对 `.mobile-record-overlay`/`.mobile-morale-overlay` 调用 `assertSafeDialog` | 人工执行 | `部分完成` |
| GRD-04 | `scripts/check-l12-prompt-labels.mjs`（新） | 静态/跨仓 | 服务端 `Kind = "…"` 全集 ⊆ `kindLabels` 键集 | `check:ui-contracts` | `待实现` |
| GRD-05 | 用词字典断言 | 静态 | `game/*.vue` 中禁止 `取消`/`不选择` 作为 skip 标签；禁止「对手」在战场文案中出现 | `check:ui-contracts.mjs` | `待实现` |
| GRD-06 | 可读性断言 | 静态 | 浮层正文 ≥11px、可点区域 ≥32px | `check-l12-readable-fonts.mjs` | `待实现` |
| GRD-07 | 日志覆盖断言 | 静态 | 事件白名单与标签字典齐备；`effect-*` 前缀兜底存在 | `check-ui-contracts.mjs` | `待实现` |
| GRD-08 | 回滚守卫（既有） | 静态 | `data-ui-contract` 契约属性不得消失：`perspective-battle-log`、`selected-card-inspector`、`persistent-board-safe-layout`、`phase-safe-track`、`minimum-decline-action`、`trigger-order-lifo-hint`、`manual-game-over-exit`、`opponent-status-safe-lane`、`player-status-safe-lane` | `check-ui-contracts.mjs` | `已存在` |

---

## 6. 批次台账

| 批次 | 范围（缺陷 ID） | 文件租约 | 估时 | 依赖 | 验收 |
|---|---|---|---|---|---|
| **A0** | BUI-026/027/029、GRD-03 断言 | `scripts/preview-l12-battle-layout.mjs`、`scripts/capture-current-battle-acceptance.mjs` | 0.5 天（026/027 已完成） | 无 | 预览夹具与生产壳等价；验收脚本在纯净树上跑完并输出 Before 矩阵 |
| A | BUI-001/002/003/004/005/006(抽屉) + GRD-01..04 | `mobileViewport.css`、`GameBoard.vue`、`GamePage.vue`、`style.css`、`GmPanel.vue`、`PromptOverlay.vue`、`capture-current-battle-acceptance.mjs` | 0.5–1 天 | D1–D4 | 844×390 / 932×430：抽屉四边在视口内、标题与关闭可点、Esc 可关；提示中开设置可用；确认条物理字号 ≥12px；所有 Prompt 小标题为中文 |
| B | BUI-007..015、018..025 + GRD-05/06/07 | `BattleEventLog.vue`、`PromptOverlay.vue`、`GameBoard.vue`、`MasterOverlay.vue`、`PlayerMat.vue`、`GamePage.vue`、`PhasePlayback.vue`、`SandboxCardPicker.vue`、`check-ui-contracts.mjs` | 0.5 天 | A 已合并且全绿 | Focused + Batch 全绿；日志可见失败原因；触摸目标 ≥32px |
| C | BUI-016/017、GAP-01..04 | 待定（涉及新建 `OverlayHost`/偏好层/栈条/连线层） | 2 天+ | 逐项产品决策 | 每项独立评审 + 前后截图 |

**执行纪律**：每批一次提交；共享构建串行；行号随工作区漂移，执行前以 `git diff` 复核；不部署（部署时另行写 `SiteShell.vue` 更新日志）。

---

## 7. 视觉证据矩阵（A 批必交）

| 场景 | 视口 | Before | After |
|---|---|---|---|
| 打开「对局记录」 | 844×390、932×430 | **已补**：`shots-before/A2-match-record-844x390.png` + 几何 JSON（§9.3） | 待补 |
| 打开「士气选择」 | 844×390 | **已补**：`shots-before/A3-morale-844x390.png` + 几何 JSON | 待补 |
| 提示进行中打开设置 | 844×390、1366×768 | 待补 | 待补 |
| 场面目标确认条 | 1366×768、1280×720 | 待补 | 待补 |

采集方式：`node scripts/preview-l12-battle-layout.mjs --port 5175` → `node scripts/capture-current-battle-acceptance.mjs`（需 `L12_PLAYWRIGHT`，非门禁链）。

---

## 8. 取证局限（不得越过的边界）

1. 未做真机/浏览器渲染：仓库 `node_modules` 未安装；`docs/ui-preview-p-board.png` 是 GrandUMI 旧界面（DON/LEADER），不可当当前基线。
2. 服务端 kind 统计来自 `Kind = "…"` 字面量扫描，变量传入的 kind 可能未覆盖。
3. `BattleEventLog` 的 omitted 统计基于字面量事件类型扫描，以变量传入的 `AddEvent` 可能遗漏。
4. 所有结论均可回溯到 `file:line`；标 `待验证` 的三项未作为结论使用。
---

## 9. 前置工作记录（2026-11-23 本次执行）

### 9.1 环境与基线

| 项 | 结果 | 产物 |
|---|---|---|
| 基线快照 | `git status` 20 行；已跟踪改动仅 `docs/EFFECT-CONSISTENCY-COMPLETION-PLAN.md`（+1 行），其余 19 项为未跟踪文档/预览图 | `D:\GPT\Legion12\tmp\battle-ui-pre\pre-status.txt`、`pre-tracked-diff.patch` |
| 租约冲突检查 | **零重叠**：A 批租约（`mobileViewport.css`、`GameBoard.vue`、`GamePage.vue`、`style.css`、`GmPanel.vue`、`PromptOverlay.vue`）均无本地改动 | 同上 |
| 依赖安装 | `npm ci` 走受管缓存 `D:\GPT\Legion12\cache\primary\npm`，116 包 / 1s；`node_modules/` 已被 `.gitignore` 覆盖 | — |
| 门禁基线 | `npm run check:ui-contracts` **exit 0**（UI 契约 331 项 + 全套子检查绿） | 终端输出 |
| 构建基线 | `npx vite build` **exit 0**，但必须显式给 `VITE_APP_VERSION`（如 `fd0d602e`）；缺省时报 *Production build requires VITE_APP_VERSION…dev is forbidden* —— 记为环境约定，不是缺陷 | — |
| 证据锚点复核 | 台账 §2 引用的 17 个 `file:line` 逐条比对内容：**17/17 OK** | 终端输出 |

### 9.2 关键发现：视觉验收夹具从未加载移动版分支（BUI-026）

预览夹具 `scripts/preview-l12-battle-layout.mjs` 与生产壳相比缺三样东西，导致 `mobileViewport.css` 中所有 `html[data-l12-viewport] …` 规则在截图矩阵里**一次都没生效**：

| 缺失 | 生产位置 | 后果 |
|---|---|---|
| `<div id="l12-landscape-teleports">` 宿主 | `App.vue:84` | 浮层 Teleport 到 `body`，宿主专属规则（含 `z-index:100000` 与 `.mobile-safe-overlay` 全屏化）不参与 |
| `useLandscapeViewport` 激活 | `App.vue:18`（依赖路由 `meta.landscapeCanvas`） | `data-l12-viewport` / `--l12-viewport-*` 从不写入，逻辑画布不存在 |
| `mobileViewport.css` | `App.vue:13` | 整张移动端样式表未加载 |

已修复并验证：三处补齐后，探测结果由 `hostZ: auto / logical: ["",""] / dataViewport: undefined` 变为 `hostZ: 100000 / logical: ["844px","390px"] / dataViewport: landscape`。

### 9.3 BUI-001 实测复现（Before 证据）

夹具保真后，844×390 手机横屏实测（`tmp/battle-ui-pre/probe-overlays.mjs`）：

| 对象 | 结果 | 判定 |
|---|---|---|
| `.mobile-record-overlay` | `rect x=-422, y=-187, w=844, h=374`，`inset: 0px`，`transform: matrix(1,0,0,1,-422,-187)` | `insideViewport: false` |
| 其 `header` | 顶部在视口外 | `headerInside: false` |
| 「最小化」/「关闭」按钮 | `y=-148`（`inside: false` ×2） | **无法关闭** |
| Esc 键 | 按下后抽屉仍在 | `closedByEscape: false` |
| `.mobile-morale-overlay` | 同几何；17 个按钮 **0 个**在视口内 | `buttonsInside: 0/17` |

截图：`tmp/battle-ui-pre/shots-before/A2-match-record-844x390.png`（画面仅左上角残留抽屉的右下四分之一，标题与关闭按钮全部缺失）。

### 9.4 验收脚本状态

| 脚本 | 现状 | 处理 |
|---|---|---|
| `capture-current-battle-acceptance.mjs` | 修复夹具后前进到抽屉断言；`:113` 选择器失效（BUI-027）已修；随后在 `openAbilityDialog` 超时（BUI-029） | 选择器已修；BUI-029 待排查；两抽屉断言（BUI-028/GRD-03）待补 |
| `verify-mobile-*.mjs`（13 个） | 同样依赖预览夹具，**因此同样从未覆盖逻辑画布分支** | 修复夹具后需全量重跑，结果才能作为基线 |

### 9.5 结论

1. A 批的文件租约干净、门禁与构建基线全绿，可以开工。
2. BUI-001 已从"静态推断"升级为"实测复现 + 截图"，Before 证据成立。
3. **测试基建必须先于 UI 修复落地**（A0）：夹具保真 + 两抽屉断言，否则修完也无法证明修好了。
---

## 10. 版本发现（2026-11-23 收尾时发现，推翻部分结论的适用范围）

### 10.1 事实

| 项 | 值 |
|---|---|
| 本次审计工作树 | `repo` @ `fd0d602e`（2026-09-22） |
| 远端 `origin/main` | `d0c6b199`（2026-12-03） |
| 关系 | 本地 **落后 1530 个提交**，0 个领先 |
| 现存当前代码工作树 | `worktrees\lubu-pingyang-20261001`（= origin/main，干净）；本次另建 `worktrees\battle-ui-audit-20261123`（分支 `codex/battle-ui-overlay-fixes`） |

**结论：台账 §2 的缺陷清单是 `fd0d602e` 的版本快照，不等于当前线上代码。**

### 10.2 上游已修（本台账条目在 `d0c6b199` 上不复现）

| ID | 上游证据 |
|---|---|
| BUI-001 | `mobileViewport.css` 已有独立块 `html[data-l12-mobile=true][data-l12-viewport] #l12-landscape-teleports :is(.mobile-record-overlay,…).mobile-safe-overlay:not(.minimized){inset:auto!important}` 并单独给抽屉算居中 `left` |
| BUI-004 | `kindLabel()` 已改为 `效果确认` / `legacyPromptTitle()` / `操作确认`，不再回显原始 kind |
| BUI-005（部分） | 槽位 skip 已不叫「取消」 |
| BUI-007 | `BattleEventLog` 已不再把 `effect-noop` 列入 omitted |
| BUI-018 | `冻结进攻值` 替换已删除 |
| BUI-027 | 验收脚本选择器已改为 `.mobile-card-inspector-handle-global, .left-rail > …` |

### 10.3 上游仍然存在（值得继续做）

| ID | 现状证据（`d0c6b199`） |
|---|---|
| BUI-002 | `#l12-landscape-teleports{z-index:100000}`（css:31）与 `.toast{z-index:30}` 均未变 |
| BUI-003 | `board-target-controls` 仍用 `z-index:2147483500` 字面量 |
| BUI-005（部分） | `>不选择<`、`>不加入手牌<` 仍在 |
| BUI-012 | `.prompt-minimize{width:32px;height:27px}` 仍在 |
| BUI-019 | `⚔` 仍在 |
| BUI-026 | 预览夹具**仍无 `#l12-landscape-teleports` 宿主**（已有 `useLandscapeViewport` 与 `mobileViewport.css` 引入，仅缺宿主）→ 宿主作用域规则仍零覆盖 |
| BUI-028（部分） | `.mobile-morale-overlay` 已有 `assertSafeDialog`；`.mobile-record-overlay` 仍只 `waitFor` 不断言 |
| BUI-029 | `side-my .field-actions` 作用域仍在 |

### 10.4 环境前置

当前代码树的 `npm run check:ui-contracts` 在本机报错退出：
`Initialize L12 generated storage, or select explicit tutorial output and cache roots`（`scripts/test-tutorial-contract.mjs:21`）。属环境前置，需按 `ops/windows` 的初始化流程准备生成目录后才能作为门禁基线。

### 10.5 已产出的可移植资产

1. `scripts/preview-l12-battle-layout.mjs`：补 `#l12-landscape-teleports` 宿主（上游仍缺）。
2. `scripts/capture-current-battle-acceptance.mjs`：两个抽屉补 `assertSafeDialog`、修正 `side-my` 作用域选择器。
3. `scripts/check-mobile-overlay-contracts.mjs`（新）、`scripts/check-l12-prompt-labels.mjs`（新）：静态守卫，含 `--l12-z-*` 刻度与文案字典断言。
4. `src/l12/game/promptVocabulary.ts`（新）+ `--l12-z-*` 刻度：可作为压缩后的上游改动。

以上 1–4 已在 `fd0d602e` 树上验证（门禁绿、构建绿、验收脚本由红转绿、Before/After 截图与几何数据齐备），可直接移植到当前代码树。

---

## 11. 处置结果（2026-11-23）

| 目标 | 处置 | 位置 |
|---|---|---|
| 当前代码（`origin/main d0c6b199`） | 已修并推送 | 分支 `codex/battle-ui-overlay-fixes`：`ef45f485`（代码+守卫+登记表）、`26c8a23f`（补回登记表全文，上一提交误用截断内容重写） |
| 2026-09 基线树（`fd0d602e`） | 已归档为历史快照，未推送 | 本地分支 `codex/battle-ui-fixes-20260922`：`247c2941`（14 个文件，仅含本次改动） |

### 11.1 当前代码已修（`ef45f485`）

| ID | 内容 |
|---|---|
| BUI-006（抽屉） | 对局记录 / 士气选择 / 内联提示三个紧凑抽屉共用一条关闭路径，支持 Esc 与外点关闭，卸载释放监听 |
| BUI-005（部分） | `PromptOverlay` 的 skip 用词统一为「不发动」（2 处） |
| BUI-012（部分） | `.prompt-minimize` 32×27 → 36×32 |
| BUI-028（部分） | 验收 target 补 `canvas=1`（此前 `html[data-l12-viewport]` 层规则从未被视觉验收覆盖）；`.mobile-record-overlay` 补 `assertSafeDialog` |
| 新守卫 | `scripts/check-battle-compact-drawers.mjs`（5 组断言，接入 `check:ui-contracts`） |

验证：`check:ui-contracts`=0、`vue-tsc -b`=0、`vite build`=0；浏览器实测 844×390（`canvas=1`）：记录抽屉 `insideViewport/headerInside/closedByEscape` 全为 true，士气抽屉 17/17 按钮在视口内。

### 11.2 仍然未做（当前代码）

| ID | 说明 |
|---|---|
| BUI-002 | 宿主 `z-index:100000` 与 `.toast(30)/.game-over(40)` 的相对层级。与 `--l12-battle-fixed-controls-z`、`BattleOverlayPortal` 停靠机制耦合，需独立层级专项 + 截图矩阵，不在本批 |
| BUI-013 | `.card-picker` 等仍用物理 `vh/vw`（上游已把 `.single-card-picker` 纳入白名单，仍有组件未覆盖） |
| BUI-015/016/017 | 浮层基座统一（`OverlayHost`）、三套断点收敛、`data-l12-compact` 死属性 |
| BUI-019 | `⚔` 字形（本批未改，需先确认术语口径） |
| GAP-01..04 | 自动通过偏好、栈条、连线层、二元发动降级为战场内确认条 |

### 11.3 结论

审计结论对 2026-09 基线成立、对当前代码部分失效；当前代码上可确证的仍是"抽屉退出路径缺失 + 验收盲区 + 用词分叉 + 触控下限"，已修复并推送。层级与形态类问题需要独立批次。

### 11.4 层级批次（`1233cce5`，已并入 main）

| 项 | 结果 |
|---|---|
| 已修 | `--l12-z-battle-host/toast/result` 三个 token；`.toast` 30→200000、`.game-over` 40→200001，宿主改引 token（值不变） |
| 新守卫 | `scripts/check-battle-z-layers.mjs`（host < toast < result，均走 token，并禁止回落到 30/40） |
| 实测 | 浏览器计算值 host=100000 / toast=200000 / result=200001；chain/tsc/build 均 0 |
| 仍待办 | 移动端 `2147483xxx` 家族整体重排（`GameBoard.mobile.css` 12 处、`MobileBattleDock.css` 3 处、`PromptOverlay` 的 `3000!important` 覆盖与 `2147483650`、`GameBoard.vue` 的动画双写 903/904）——需六场景截图矩阵，另立批次 |

### 11.5 移动端层级取证（B-2 第一步，结论：不做盲改）

对当前 main（`2b5595bd`）在 844×390、`canvas=1` 下取三种夹具状态做命中测试（`elementFromPoint` 判定"焦点元素是否被覆盖"），证据脚本 `tmp/battle-ui-pre/probe-occlusion.mjs`：

| 状态 | 观测 | 判定 |
|---|---|---|
| 普通战场 | 卡牌详情把手 `z=2147483646`、命中自身；无提示层 | 无遮挡 |
| `effect=cost2`（真实效果提示） | `.l12-prompt-overlay` 计算值 `z=3000`（`PromptOverlay` 的 `z-index:3000!important` 覆盖了同文件 `2147483600!important`），位于宿主内，实际层级 = 宿主 100000；卡牌详情把手 `2147483646` **在提示之上且可点** | **无硬遮挡**，但"模态提示不排他" |
| `slot=1`（登场位置提示） | `.board-target-controls` 计算值 `z=2`（`GameBoard.vue` 里写的 `2147483500` 与实际生效值不符），命中自身子按钮 | 声明与生效值不一致 |

**结论**：B-2 假设的"移动端家族遮挡"在三个可复现状态下均未出现，因此**不执行**对 `2147483xxx` 家族的整批重排——没有证据支持的行为改写只会放大风险。

### 11.6 由此产生的两条待办（不属机械修复，需先定口径）

| ID | 事项 | 两种口径 |
|---|---|---|
| BUI-030 | 提示框 `aria-modal="true"`，但卡牌详情把手（`2147483646`）仍叠在它上面且可交互 | ①保留把手、去掉 `aria-modal`（承认"非排他"）；②提示期间隐藏把手（承认"排他"）。取决于产品对"选卡时能否看牌"的要求 |
| BUI-031 | 同一选择器在两处声明不同层级（`.board-target-controls`：`2147483500` vs 实际 `2`；`.public-reveal-animation`：`2147483000` vs `903`；`.dice-reveal-animation`：`2147483001` vs `904`） | 需要先判定每条"哪个是意图"，再删死声明；在此之前加"重复声明"守卫会直接红，故未加 |

### 11.7 真实渲染自审核（ego 浏览器，844×390 / 828×427）

用代理浏览器直接打开预览夹具并逐屏截图，验证本批改动，同时记录只有真实渲染才能看到的问题：

| 场景 | 结果 |
|---|---|
| 战场初始 | 正常：双方半场、手牌、右侧信息栏、工具栏齐全 |
| 打开「对局记录」 | 抽屉居中、标题与「最小化/关闭」可见，背后战场仍可见 |
| 按 Esc | 抽屉关闭、出现「恢复对局记录」入口（最小化语义正确） |
| 效果提示 | 标题「效果确认」、卡效原文两行、两个选项、底部「不发动 / 确认选择(禁用)」 |
| 按 Esc | 提示最小化、战场恢复、最小化条回到右栏，**提示未被代替作答** |

**由此新发现（静态读码看不出来的）**：

| ID | 现象 | 证据 |
|---|---|---|
| BUI-032 | 提示面板顶部小字与 h2 标题同文案「效果确认」，同一信息重复两遍并占 22px 高度 | 面板截图 + DOM：`small`≈"效果确认"、`h2`="效果确认" |
| BUI-033 | 面板右上角出现竖直滚动条箭头（内容 318/318 未溢出仍显示），与最小化按钮相邻形成两个控件并排的错觉 | 面板截图；`scrollH 318 == clientH 318` |
| BUI-034 | 选项行与页脚之间约 45px 预留空白（为卡牌详情预留，但本提示没有卡牌候选） | 面板截图；选项底 ≈230、页脚顶 ≈275 |
| BUI-035 | 最小化条任务文案在 828 宽下疑似被截断为「选择 项」（应含数量） | 截图；待复验（ego_js 读取返回空，未取到文本） |

---

## 12. 形态与排版的决策记录（2026-11-23，用户口径）

| 编号 | 决策 | 口径 | 对实现的约束 |
|---|---|---|---|
| D1 | 二元「发动/不发动」降级为战场内确认条 | **选 C（有条件降级）** | 回落条件写死三条：①来源卡已离场 ②来源被移区动画占用 ③效果文本超过 2 行 → 命中任一条即回落全屏面板 |
| D2 | 自动通过 / 偏好过滤 | **选 A：不做** | 理由：直接跳过会让玩家误判为"无效果"而不是"无合法目标"。因此**不得**在客户端过滤 `validChoices`，也**不改**服务端 prompt 生成 |
| D3 | 结算栈条 D18 | **选 B，仅桌面/平板** | 手机横屏继续用对局记录，不新增栈条；栈条为只读，不做拖拽 |
| D4 | 目标连线层 | **选 A：不做** | 维持现有"合法目标高亮"；曾讨论的"连线不得覆盖卡牌数值"随之作废 |
| TS-1 | 移动端字号阶梯 | **采纳** | 正文 13px / 元信息 11px / 小节标题 15px / 按钮 13px；**禁止 <10px**（现存 8px 已在本轮前的批次提到 10px 下限） |
| TS-2 | BUI-034 面板空置 | **同意单独立批** | 立"提示面板排版重构"批次，先出 cqh 尺寸推导表（gap/字号/卡图高），再逐条替换并逐条读几何指标 |

### 12.1 由上述决策产生的待办

| 序 | 批次 | 内容 | 验收 |
|---|---|---|---|
| 1 | 提示面板排版重构 | 按 TS-1 阶梯 + TS-2 推导表重写 `.prompt-choice-body` 的 cqh 尺寸与字号；消掉 50px 余量 | 手机 844×390：正文字号 13px、页脚与选项间距 ≤12px、面板内容不塌陷 |
| 2 | D1 有条件降级 | 二元决策在三条回落条件之外走战场内确认条（复用 D04 的 `.board-target-controls` 形态） | 三条回落条件各有一个可复现场景；确认条状态下玩家仍能查看卡牌 |
| 3 | D3 只读栈条 | 桌面/平板在做牌库堆旁渲染纵向栈，`stack-push/resolve` 驱动；手机不渲染 | 桌面可见栈顺序；844×390 下无栈条且日志栏未被挤压 |
| 4 | 16px 字号来源定位 | 浏览器逐条禁用规则二分，定位后并入批次 1 | 定位结论写入登记表 |

### 12.2 明确不再执行

- 客户端过滤 `validChoices`（D2-A）
- 目标连线层（D4-A）
- 手机端栈条（D3 限定桌面/平板）

---

## 13. 台账最终处置（2026-11-23 收口）

### 13.1 已修复并有证据

| ID | 内容 | 证据 |
|---|---|---|
| BUI-001 | 手机抽屉出屏/无法关闭 | 逻辑视口居中 + Esc/外点关闭；验收脚本双抽屉断言 |
| BUI-002 | 页面级层被宿主压制 | 三 token 实测 100000 < 200000 < 200001 |
| BUI-003 | 确认条随画布缩小 | 移出 .board-stage，字号固定 13px |
| BUI-004 | 英文枚举上屏 | promptVocabulary.ts 33 种全映射 + 契约脚本 |
| BUI-005 | skip 三种叫法 | 统一「不发动」+ 断言 |
| BUI-006 | 弹框缺 Esc | 六个弹框 + GM 面板接入，守卫断言 |
| BUI-012 | 触控 <32px | 最小化 36x32、抽屉按钮 32px |
| BUI-032 | 提示标题重复 | 小字与标题同文案时不渲染 |
| BUI-033 | 头部 15px 滚动条 | header overflow auto→hidden，实测 15→0 |
| TS-1 | 移动端字号阶梯 | 弹框 13/15/13，元信息 9-10px→11px |
| D1 | 二元决策战场内确认 | 规则 + 发布 + 底部条 560x150 + 三场景实测 |
| D3 | 桌面只读栈条 | 1600x900 显示 196x232 两条；844x390 不渲染 |

### 13.2 查证后判定不是缺陷

| ID | 结论 | 依据 |
|---|---|---|
| BUI-034 | 面板 50px 余量属设计 | check-mobile-responsive-layouts.mjs:78-81 强制 container-type:size + 100cqh 卡高 |
| 卡面 6px 徽章 | 属设计 | 同一契约固定 --l12-card-stat-font:clamp(6px,11cqw,18px) |
| BUI-024 | 无需 prefers-reduced-motion | 项目用 html[data-l12-animation=off] 玩家设置统一关闭动画 |
| BUI-011 | 计数文案已细化 | PromptOverlay.vue:913-915 已区分三种情形 |

### 13.3 仍开放

| ID | 阻塞 |
|---|---|
| BUI-031 | 三条重复层级声明：桌面三态读数均为 0，无法构造详情浮起态，按口径暂不判死 |
| D3 工具 | ego_cdp 视口覆盖在 reuse:none 导航后失效，桌面态验证改用 Playwright 探针 |
| D2/D4 | 用户已裁定不做 |

### 13.4 方法沉淀

1. 先查契约再改样式：Select-String 扫 scripts/*.mjs 能一分钟判断是缺陷还是设计（BUI-034、卡面徽章、BUI-024 三次都靠它收口）。
2. 门禁红必须 bisect：逐脚本点名失败者，避免凭单次红灯误判（曾两次归因错误）。
3. 几何与字号改动必须真机读数：静态契约与 vue-tsc 全绿也拦不住 flex 塌陷、滚动条、字号被变量放大。
4. 预览夹具 entry 启动时生成，改夹具必须重启；ego_cdp 覆盖在导航后失效，桌面态用 Playwright。

## 轴一验收报告：效果提示与展示的「准确」与「简洁」（2026-12-03）

### 结论

原始审计的准确性问题中已修复并有证据 10 项；简洁性方面删除弹框标题行等 7 处冗余行，并把二元决策从整屏弹框降级为战场内底部条。仍开放 1 项（AI 对手不存在时的提示语，缺可复现场景）。

### A. 准确性

| 问题 | 根因 | 处置 | 证据 |
|---|---|---|---|
| 英文枚举直接上屏 | PromptOverlay 只映射部分 kind，未命中回落到原始值 | 建立 promptVocabulary.ts 覆盖 33 种 kind + 契约守卫 | 守卫脚本、截图 ego-09-prompt-final.png |
| 跳过按钮三种叫法 | 各分支各自写文案 | 统一「不发动」并加断言 | check-l12-prompt-labels.mjs |
| 提示标题与来源小字重复 | 标题与来源取同一值 | 同文案时不渲染小字 | PromptOverlay.vue small v-if |
| 对手/对方混用 | 组件内两种写法并存 | 全对战界面统一「对方」（用户裁定） | 844x390 全屏 innerText 中「对手」计数 0 |
| 战斗分隔符 emoji 渲染异常 | 使用 emoji | 改文字箭头并补 aria-label | GameBoard.vue:1875 |
| 「选择 1-1 项」机械句式 | 直接拼接 min/max | 上游已细分为选择 N 项 / 至多 N 项 / 选择 M-N 项 | PromptOverlay.vue:913-915 |
| 提示面板字号被变量放大到 16-17px | clamp 上限过高 | 收到 13/15px 并加契约上限 | 实测 13/15/13 |
| 提示头部 15px 横向滚动条吞掉一行 | header overflow auto | 改 hidden | 实测滚动条 15 到 0px |
| 二元决策要开整屏弹框看不到场面 | 所有 prompt 同一形态 | D1：三条回落条件之外改用战场内底部确认条 | 560x150、按钮 266x44，三场景实测 |
| 堆叠结算顺序不可见（桌面） | 只有手机有对局记录 | D3：桌面只读栈条 | 1600x900 显示 196x232 两条；844x390 不渲染 |
| AI 对手不存在时的提示语 | 缺可复现场景 | 未处理 | — |

### B. 简洁性

| 改动 | 效果 |
|---|---|
| 7 个弹框删除顶部标题行 | 每个弹框省一整行；标题转 visually-hidden 供读屏 |
| 最小化/关闭并入底部操作行，最小化固定右下角 | 顶部不再被两个悬浮按钮占位 |
| 多卡弹框 6 张一行、只允许左右滑动、整卡含卡名可见 | 消除需上下滑才能看全卡；三档纵向溢出 0 |
| 手机端双方信息盒只显示对方 ID/段位/在线 | 状态条从两块身份块降为一块 113x63 |
| 资源栏 7.83 到 9.21-11px；主宰名 8.29 到 11px；额外区 8 到 11px | 同屏可读性提升，未改版面配额 |

### C. 明确不做的

- D2 自动通过/偏好过滤：会让玩家误以为没有效果而不是没有合法目标，用户裁定不做；
- D4 目标连线：用户裁定不做；
- 需放大盒子的字号项：用户 2026-12-03 裁定都不改。
