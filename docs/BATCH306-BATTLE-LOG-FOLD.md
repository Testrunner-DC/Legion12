# BATCH306 对局记录按操作折叠（交接台账）

2026-12-06。用户批准在快照协议新增分组字段；本批只改"对战界面内对局记录"的呈现口径，不动布局、样式体系、词表与卡牌引用。
**未提交、未推送、未部署**（当前分支 `codex/battle-ui-fixes-20260922`，非 `main`，按仓库规则停止自动提交）。

## 一、逐文件修改台账

| # | 文件 | 位置 | 改动 | 理由 |
| --- | --- | --- | --- | --- |
| 1 | `服务端WebSocket/TwelveLegions/Models.cs` | `:693-695` | `L12ActionEvent` 新增 `public long? CauseSequence { get; init; }`，`WhenWritingNull` 不序列化 | 分组键来源；空值时不进 JSON，旧客户端/旧回放不受影响 |
| 2 | `服务端WebSocket/TwelveLegions/L12GameEngine.cs` | `:13-18` | 新增 `IntentEventTypes`（13 类意图） | 白名单集中一处，避免散落 |
| 3 | 同上 | `:20-27` | 新增 `LastIntentSequence()`：在 `State.Events`（≤128）内反向回扫最近意图序号 | 无新增可变状态，进程重启/状态恢复后仍成立 |
| 4 | 同上 | `:2204` | `var causeSequence = IntentEventTypes.Contains(type) ? State.EventSequence : LastIntentSequence();` | 意图事件指向自身，结算事件继承最近意图 |
| 5 | 同上 | `:2221` | 事件初始化器写入 `CauseSequence = causeSequence` | 唯一写入口赋值，无遗漏路径 |
| 6 | `opcgpro-vue/src/l12/types.ts` | `:6-7` | `ActionEvent` 新增可选 `causeSequence` | 前端类型契约 |
| 7 | `opcgpro-vue/src/l12/replayModel.ts` | `:267` | 回放解析补 `causeSequence`（`CauseSequence`/`causeSequence`） | 旧回放无此字段 → undefined → 逐条显示 |
| 8 | `opcgpro-vue/src/l12/game/BattleEventLog.vue` | 全文重写（131 行变动） | `groups`(`:57`) → `summaryOf`(`:72`) → `rows`(`:81-106`)，行种类 `divider/operation/detail`；`toggle`(`:107`) 控制 `+N` 展开；`internalOnly`(`:10`) 保留 31 项内部事件黑名单 | 一行一次操作，结算细节默认折叠 |
| 9 | 同上 | 删除 | `onlyZeroChange`、`outcomeChange`、`meaningfulFailure`、`compoundOutcome`、`compactDraw`、`compactMove`、`sourceNameFor` | 降噪改由确定性分组承担，不再依赖中文正则猜词 |
| 10 | 同上 | 保留 | 隐藏卡脱敏、可点卡名、无卡号、L12 词表、`—— 第 N 回合 ——` 分割行、`回到最新记录`、`.event-message` 可换行、标签 `width:2.8em` 两字换行 | 既有裁定（D1/D2）与既有契约不回归 |
| 11 | `opcgpro-vue/scripts/check-ui-contracts.mjs` | `:806-813` | 战报断言改写：锁定 `internalOnly`、`event.causeSequence ?? event.sequence`、`summaryOf`、`log-expand`、`log-summary`、`battle-event-detail`；显式禁止 `onlyZeroChange`/`compactDraw`/`compactMove` 回归 | 契约跟随机制变化，防止正则复活 |
| 12 | `TwelveLegions.Tests/BattleLogCauseSequenceTests.cs` | 新增（116 行） | 用例1：意图事件 `CauseSequence == Sequence`、结算事件指向更早的意图、出牌后结算全部折叠到该次出牌；用例2：无前序意图时留空 | 回归护栏 |
| 13 | `docs/BATTLE-LOG-SIMPLIFICATION-PLAN.md` | 新增 | 方案与落地结果（含意图集合最终 13 类的原因） | 决策留痕 |
| 14 | `docs/BATTLE-LOG-PRESENTATION.md` | 新增/更新 | L12↔UMI 表述对照 + 决策 D1–D5 | 决策留痕 |
| 15 | `docs/TASK-LEDGER.md` | 追加 9 行 | 本批台账条目 | 仓库规则 |

## 二、意图集合（13 类）

`play / attack / defense / support / response / counter-set / activation-declare / prompt-resolved / initiative-choice / mulligan / disaster-selected / disaster-banned / game-over`

相对方案初稿删去两项：`end-turn`（已有回合分割行，再成行即重复）、`dice`（结算随机结果，归入所属操作的折叠摘要）。
若实盘发现某类操作被整组折叠掉，只需在 `IntentEventTypes` 增加一行。

## 三、契约变更对照

| 项 | 旧断言 | 新断言 |
| --- | --- | --- |
| 降噪机制 | 必须包含 `onlyZeroChange`/`meaningfulFailure`/`compoundOutcome`/`compactDraw`/`compactMove` | 必须**不含**上述五项 |
| 分组 | 无 | 必须含 `event.causeSequence ?? event.sequence`、`summaryOf` |
| 展开 | 无 | 必须含 `log-expand`、`log-summary`、`battle-event-detail` |
| 保留项 | 天灾禁选/调度标签、内部事件、隐藏卡脱敏、可点卡名、无卡号、两字换行 | 同左，全部保留 |

## 四、验证

- `npx vue-tsc --noEmit` → **exit 0**
- `node scripts/check-ui-contracts.mjs` → **331 项通过**（代码定稿后执行）
- 服务端编译：`dotnet build 服务端WebSocket/GrandUMIServer.csproj --no-restore -p:IntermediateOutputPath=... -p:OutputPath=...` → **0 错误**
- 分组行为实测（`build/harness`，直接调用已编译程序集）：
  ```
   4 play                 cause=4     甲 打出 观星
   5 effect-activation    cause=4     ...
   6 stack-push           cause=4
   7 priority-pass        cause=4
   8 priority-pass        cause=4
   9 prompt               cause=4
   1 shuffle              cause=null
   3 match-created        cause=null
  RESULT: PASS
  ```
- **未执行**：`dotnet test`。本机 `repo/**/obj` 与 `repo/.git` 写入被 Windows 权限拒绝，testhost 启动即因"打开父进程句柄被拒"中止。`BattleLogCauseSequenceTests` 需在正常环境或 CI 执行。

## 五、兼容与回滚

- 兼容：`causeSequence` 为空 → 客户端按自身 `sequence` 成行，等同改动前逐条显示；旧回放、旧本地存档全部可看。
- 回滚顺序：先回滚客户端（此时服务端多发的字段被忽略，界面回到逐条），再回滚服务端；两步都不涉及数据迁移。
- 回滚后需同步恢复 `check-ui-contracts.mjs` 的旧断言，否则契约检查会红。

## 六、已知环境缺陷（与本批代码无关）

`repo/**/obj`、`repo/.git`、`D:\GPT\Legion12\tmp` 等路径对普通进程写入被拒（DSH 后端写入正常）。影响：本机无法正常 `dotnet build/test`、无法 `git add/commit`。可用 `diagnose-windows-sandbox-acl` 技能脚本修复权限后再提交。

## 七、决策记录

- D1 卡牌引用不带卡号，只保留可点卡名（用户裁定）。
- D2 分类词表完全保留 L12（出牌/进攻/抵挡/响应/发动…），不引入 UMI 用词（用户裁定）。
- D3 双方称谓对齐 UMI：我方 / 对手。
- D4 回合分割行对齐 UMI：`—— 第 N 回合 · 我方回合 ——`。
- D5 战报按玩家操作折叠，结算细节进 `+N` 展开；快照协议新增 `CauseSequence`（用户批准）。
