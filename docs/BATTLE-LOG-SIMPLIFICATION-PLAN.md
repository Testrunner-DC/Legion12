# 对局记录简化方案（信息降噪 · 去重复）

- 目标：降低玩家在对局记录里获得的信息量，消除与牌面重复的条目；保留可追溯性。
- 现状锚点：`opcgpro-vue/src/l12/game/BattleEventLog.vue`（41 条词表 / 31 项黑名单 / 3 条中文正则折叠）＋ `服务端WebSocket/TwelveLegions/L12GameEngine.cs:2183-2223`（唯一事件写入口）。
- 事件面：服务端 104 种事件类型、555 处 `AddEvent` 调用点；其中约七成是结算过程与状态变化，UMI 从不记录。

## 一、问题定义

| 症状 | 现状机制 | 后果 |
| --- | --- | --- |
| 一条操作拆成多行 | 每次引擎结算各记一条（`effect` 122 处、`cost` 40 处、`return` 11 处…） | 一次进攻在记录里占 3–6 行 |
| 与牌面重复 | `put/leave/grave/attach/draw/discard` 等直接照记 | 玩家在牌桌上已看到的事实又被复述 |
| 靠中文正则压噪 | `onlyZeroChange`、`compactDraw`、`compactMove`（`:18-68`） | 服务端改一句文案就静默失效；脆弱且难测 |
| 无法折叠 | 每条事件独立渲染 | 想精简只能"整条不显示"，细节不可追溯 |

## 二、候选方案

| # | 做法 | 改动面 | 降噪 | 可追溯 | 主要风险 |
| --- | --- | --- | --- | --- | --- |
| 1 | 客户端白名单直通：结果类事件直接 `omitted` | 1 文件 + 契约 | 高（约 −65%） | 无（细节彻底消失） | 复盘/卡效排查失去依据 |
| 2 | **服务端加 `CauseSequence` ＋ 客户端「一行一操作 + 展开」** | 2 文件 + 契约 | 高（约 −60~70%） | 有（展开即见细节） | 需改协议字段（带兼容兜底） |
| 3 | 客户端启发式分组（类型表 + 相邻判断） | 1 文件 | 高 | 有 | 异步 trigger 插入时分组会错，仍是启发式 |

**推荐方案 2。** 理由：分组键由服务端确定性给出，把"哪些行属于同一次操作"从中文正则猜词变成事实字段；同时保留全部数据，只是默认不展示——既满足"简化"，又不破坏你们做卡效审计/回放的既有能力。

## 三、方案 2 的实施设计

### 3.1 服务端：一个字段，一处赋值

1. `Models.cs:801` `L12ActionEvent` 增加：
   ```
   [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
   public long? CauseSequence { get; init; }
   ```
2. `L12GameEngine.cs:2183` `AddEventCoreWithEffectMetadata`（唯一写入口）内：
   - 维护 `State.CurrentIntentSequence`
   - 若 `type` ∈ 意图类型集合 → `CurrentIntentSequence = State.EventSequence`，`CauseSequence = 自身`
   - 否则 `CauseSequence = State.CurrentIntentSequence`（无前序意图时为 `null`）
3. 意图类型集合放**一个常量表**（与客户端白名单同源，勿散落），初版取：
   `play / attack / defense / support / response / counter-set / activation-declare / prompt-resolved / initiative-choice / mulligan / disaster-selected / disaster-banned / dice / end-turn / game-over`

### 3.2 客户端：分组渲染（替换正则折叠）

- `visible` → 按 `causeSequence ?? sequence` 分组成 `groups`，组内首条为意图行
- 意图行 = 现有 tag + 侧别 + 文案；组内其余事件压成**结果摘要后缀**：
  `打出〈上杉谦信〉 · 支付1 · 抽2`（同动词合并：抽2+抽1 → 抽3）
- 行尾 `+N` 按钮展开该组全部原始事件（复用现有 `event-effect` 区块样式，不新增视觉语言）
- **删除** `onlyZeroChange` / `compactDraw` / `compactMove` 及 `omitted` 黑名单（改由分组默认折叠承担）
- 保留：卡名可点、无卡号、回合分割行、`回到最新记录`、词表（进攻/抵挡/响应/发动）

### 3.3 兼容

- 旧回放 / 旧本地存档无 `CauseSequence` → 回落 `sequence`，退化为"一事件一行"，可正常观看
- 服务端快照仅多一个可空数字字段，128 条上限下体积影响可忽略

## 四、验收口径

| 指标 | 目标 |
| --- | --- |
| 单场对局记录行数 | 以改动前同场景为基线，下降 ≥ 50% |
| 同动词重复条目 | 0（组内合并） |
| 中文正则折叠 | 0 处（全部删除） |
| 细节可追溯 | 每组 `+N` 展开后与改动前逐条一致 |
| 兼容 | 旧回放可播放，行数退化为逐条 |
| 契约 | 新断言：意图白名单、组内合并、`+N` 展开、隐藏卡不出现、无卡号 |
| 检查 | `npx vue-tsc --noEmit`、`node scripts/check-ui-contracts.mjs`、服务端 `TwelveLegions.Tests` |

## 五、分批落地

| 批次 | 内容 | 可独立验证 |
| --- | --- | --- |
| B1 | 服务端 `CauseSequence` + 单测（意图行 inherits 自身、结果行继承前序意图、无意图时为 null） | 服务端测试 |
| B2 | 客户端分组渲染 + 展开 + 删除三条正则折叠 | 契约脚本 + 单场对比 |
| B3 | 契约脚本改写 + 文档同步 | 全量检查 |

B1 与 B2 之间靠字段可空解耦：B1 单独上线时界面不变（客户端尚不读该字段）。

## 六、暂不做

- 不引入 UMI 的事件白名单服务端投影（会丢 L12 的卡效分段与失败原因）
- 不改词表、不改卡牌引用格式（沿用既有裁定：L12 动词、无卡号）
- 不动布局、栏位、滚动交互

## 七、需要拍板

1. 是否接受在快照协议里新增 `CauseSequence`（方案 2 的前提）；不接受则退方案 3（纯客户端启发式）。
2. 意图白名单初版 15 类是否合适（少一个 → 整组被折叠；多一个 → 多一行）。
## 八、落地结果（已实施）

- 方案 2 获批（快照协议新增字段已授权）。
- 意图集合最终取 **13 类**（与本文第七节相比删去 `end-turn`、`dice`）：
  `play / attack / defense / support / response / counter-set / activation-declare / prompt-resolved / initiative-choice / mulligan / disaster-selected / disaster-banned / game-over`
  —— 回合切换已有分割行，`end-turn` 再成行等于重复；`dice` 是结算随机结果，归入所属操作的折叠摘要。
- 服务端：`Models.cs` `L12ActionEvent.CauseSequence`（可空，空值不序列化）；`L12GameEngine.cs` 新增 `IntentEventTypes` 与 `LastIntentSequence()`，在唯一写入口 `AddEventCoreWithEffectMetadata` 赋值。无新增可变状态，进程重启/状态恢复后按事件窗口回扫，天然兼容。
- 客户端：`BattleEventLog.vue` 改为 `groups → rows` 两层派生，行种类 `divider / operation / detail`；`+N` 展开后逐条还原。删除 `onlyZeroChange`、`compactDraw`、`compactMove` 及配套正则。
- 契约：`check-ui-contracts.mjs` 战报断言改写为锁定新机制，并显式禁止上述三条正则回归。
- 实测（harness，`build/harness`）：`play#4` 为意图自身（cause=4），其后 `effect-activation/stack-push/priority-pass×2/prompt` 五条结算事件全部 cause=4；准备期 `shuffle/match-created` 为 null。
- 旧数据兼容：`causeSequence` 缺失时按自身 `sequence` 成行，等同改动前逐条显示。
