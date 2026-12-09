# Agent 评估申请：战报与战斗动画剩余问题

> 申请方：Lead agent（本批工作树 `D:\GPT\Legion12\worktrees\battle-ui-audit-20261123`）
> 目的：请评估方**给出可执行方案**（含改哪个文件、哪一行、判据），不需要评估方改代码。

---

## 0. 环境与版本事实（请以此为准，勿用旧报告）

| 项 | 值 |
|---|---|
| 工作树 | `D:\GPT\Legion12\worktrees\battle-ui-audit-20261123` |
| 分支 | `batch306-battle-log-fold`（本地与 origin/main 同步，ahead=0） |
| HEAD | `22973de4` |
| 测试服 | `22973de41eba17ee036be074c119b0ddd82d4dfb`，`/testrun/health` = `status:ok` |
| 正式服 | `0a855de5`（未动，不得擅动） |
| 构建门禁 | `npm run build`（84 条 UI 契约 + vue-tsc + 双前端）；`ops/windows/verify-l12.ps1`（含 platform 3270 用例） |
| 部署命令 | `ops/windows/deploy-l12-testrun.ps1`，**必须**设 `L12_TESTRUN_DEPLOY_HEALTH_ATTEMPTS=90`、`L12_TESTRUN_DEPLOY_HEALTH_DELAY_SECONDS=3` |

---

## 1. 已完成并通过验证的修复（不要回退）

| 提交 | 内容 | 验证方式 |
|---|---|---|
| `c77da7a3` + `ae8d261e` | 战报"回合开始"独立成行：`projectLog` 里 `turn-start` 分隔行与其同组的 `turn-begin` 分开投影 | 离线投影探针 4/4 回合；浏览器实测 9 回合 → 9 条宣告；用户人工确认通过 |
| `3ca61572` | 效果行 `发动效果：发动效果：` 去重（拼接事件原文前剥标签） | 投影探针 |
| `0bca7d85` + `0dc8b488` | 摸牌牌背飞行：暂停不推进游标；从 `turn-begin` 的"摸N张"解析张数按张播放 | 浏览器采样 94 帧、尺寸 76×106（= 手牌尺寸） |
| `2ec959d1` | 活跃/休整切换被弹窗打断后按原起止状态重放 | 契约 + 构建通过；真实弹窗场景待评估方确认判据 |

---

## 2. 待解决问题（请评估方给方案）

### 问题 A：我方登场 / 区域间位移"看不到动画"

**用户观察**：对手军团登场有动画；我方登场没有；区域间位移（如罗宾汉从牌库拉侍从骑士）没有。

**已有证据（真实出牌，非 GM 假通道）**：
- 唯一有效测试通道：**GM「我方手牌」列表 + 「按引擎规则出牌」**；GM「打出所选卡片」只产生 `gm/effect-trigger/stack-push/prompt` 事件，**没有 `play`**，不能用于验证。
- 面板（`?movedebug=1`）曾完整打印通过链路：
  `CLAIM claim=1 → DRAFT hand>field legion=1 → holder hand>field 70x99 → START hand>field ghost=1 → play hand>field`
- 但也多次出现：`batch=ok fresh=N` 后**没有任何 DRAFT**，或 `blocked a=1 p=0 q=0`。
- MutationObserver 实测：出牌后约 **579–596ms** 飞行体才挂到 DOM。

**已排除**：协调器整体卡死（加兜底无变化）、克隆被 visibility/clipPath 隐藏、卡面未解码、缺 holder 分支、`movement` 被置空、批次/事务否决、`paused` 门（多轮改动均无效）。

**关键代码事实**：
- `ZoneMovementPresentationLayer.vue` 的 `watch(props.events)` 为 `flush:'pre'`（DOM 更新前运行）；
- 权威卡面隐藏用**引用计数租约**（`authoritativeCardVisibility.ts:31`，`surface.style.visibility='hidden'`，只在 release 时恢复）；
- `showNext()` 门禁：`if (active.value || props.paused || props.synchronizing || queue.length === 0) return`；
- `finish()` 的归属判定曾被改为按 key（`1a1a50c7`），但仍存在"排队但永不开播"的路径。

### 问题 B：对手登场"先闪后飞"

**用户观察**：对方军团登场时，卡先在战场闪一下，然后才播飞行动画。

**已有证据**：
- 飞行体创建时间 ≈ 出牌后 580ms；权威卡面在此之前已完成首帧绘制；
- 根因链：pre-flush 时目标节点不存在 → nextTick 后才可遮盖 → 权威卡已画过一帧。

**两次失败尝试（务必不要重复）**：
1. `e72e1d26`：用 `coverTarget()` 取租约提前遮盖 → 租约未释放，**战场卡永久 hidden**；
2. `acb9aa70` / `7e44782a`：改内联 `visibility:hidden` + 700ms 硬上限恢复 → 观察器在恢复后仍存活（900ms 才断开），**二次隐藏且无恢复计时器**，同样永久 hidden；
3. `fea7fc0d` 的 1.2s 租约看门狗也没能解决；
4. 最终 `22973de4` 删除整段门禁，**恢复渲染**（实测 8/8 帧可见），但闪烁问题回到未修复状态。

---

## 3. 请评估方回答的问题

1. **问题 A 的最大不确定点**：链路日志全通、飞行体进 DOM（579ms）、但玩家看不到。请判断最可能是：
   (a) 飞行体在视口外/零尺寸；
   (b) 被其它层遮挡（z-index/overlay）；
   (c) 动画时长过短（320–520ms）或位移过小；
   (d) 队列被前一条未结束的位移占住，日志里的 START 属于旧事件。
   并给出**一次可判定**的采集方法（要能在我方真实出牌时执行）。

2. **问题 B 的正确做法**：既然"遮住权威卡面"会带来永久的可见性泄漏，请给出**不依赖手动释放租约**的方案，例如：
   - 在快照应用阶段延后该实例的可见性提交一拍；
   - 或由协调器统一以"动画结束"为唯一释放点并在层内做兜底；
   - 或其他你认为更稳妥的方式。
   请说明它为何不会重蹈"卡不渲染"。

3. **契约约束**：以下既有契约必须保留（改动前请确认方案不违反）：
   - `zone movement never hides authority before its exact face is decoded`（`check-motion-contracts.mjs`）
   - `blocking prompt cancels only started presentation while preparation retains sequence`（要求源码保留 `if (paused && active.value && animation) cancelActive()` 字面量）
   - `抽牌必须由专用并行图层处理`（`DrawFlightLayer.vue` 需保留 `event.type !== 'draw'` 字面量）

4. **验收判据**：请给出可量化的通过标准（例如"我方军团登场：0–900ms 内 ≥3 个不同位置的可见轨迹帧"），我会按此自测。

---

## 4. 环境坑（避免重复踩）

1. 测试服 assets 带 `max-age=31536000, immutable`，**已打开的标签页会一直跑旧包**；必须禁用缓存或强制刷新，并核对实际加载的 `GameBoard-*.js` 哈希。
2. 部署脚本有两道存储预算（program 1.5 GiB / data 512 MiB）；`/opt/legion12-testrun-deployment/incoming` 残留会撑爆并在 `verify` 阶段回滚。清理旧 release 与 incoming 后可正常部署。
3. platform 套件高负载下会随机挂 1–2 条（本轮见过 `OldNonCompetitiveHistoryIsRetainedWithoutBlocking`、`MergedBreakdownsReproduceEveryPreMergeBucket`），单独复跑均通过；不是代码缺陷。
4. GM 沙盒中 `props.paused` 常为 true（GM 面板本身触发模态），会掩盖动画；测动画需关闭 GM 面板或用真实对局。
