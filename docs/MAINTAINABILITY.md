# 功能修改入口与回归清单

从下表找到要改的行为，先确认谁拥有状态，再从最后一列选择能证明行为的用例。合并批次按 [项目执行规范](PROJECT-OPERATING-STANDARD.md) 跑所有受影响类别的 Batch。架构边界见 [架构锁](ARCHITECTURE-LOCK.md)。

前端路径相对于 `opcgpro-vue/src/l12`，脚本相对于 `opcgpro-vue/scripts`。服务端入口在 `服务端WebSocket/TwelveLegions`。下列检查都使用合成数据。

| 编号及改动 | 首先查看 | 应保留的边界 | 最小反例或检查 |
| --- | --- | --- | --- |
| MA-01 功能测试 | `check-test-reads.mjs`、`test-source-reads.json` | 业务结果优先经导入或组件验证。读取源码的结构检查逐文件记录 | `test-library-placement-recovery.mjs` 用真实 Vue 监听器检查首次挂载、重连、换人和非法排序 |
| MA-02 选牌及回答 | `game/board/inlineDecision.ts`、`promptDraft.ts` | 棋盘、弹框和教程由同一个函数组装回答。选项与座位路由仍由调用处负责 | `test-prompt-command-behavior.mjs` 检查过期步骤、控制者、来源、待确认和只读状态 |
| MA-03 操作面板 | `game/PromptBoundary.vue`、`PromptOverlay.vue` | 只隔离出错的子树。相同快照不能触发重试循环，恢复不自动回答 | `check-site-languages.mjs` 注入渲染异常，检查焦点、反馈、重试和新询问恢复 |
| MA-04 翻译 | `playerLanguage.ts`、`i18n/interface.json` | 组件文字属性逐项声明。回调、命令值和动态属性不做文案替换 | `test-prompt-translation.mjs` 编译并点击，验证函数仍可调用且选择值不变 |
| MA-05 模块引用 | `module-graph.mjs`、`check-module-graph.mjs` | 翻译不引用业务页，棋盘辅助模块不引用页面和网络，独立选牌组件不引用传输层，平台接口不引用界面 | 反例覆盖重导出、动态引入及另建回答对象。静态和动态引用不得成环 |
| MA-06 账号与关系 | `L12PlatformStore.AccountWrites.cs` | 好友与屏蔽原子保存，改密与撤销会话同事务。复合事务和待清理账号走完整保存 | `RelationshipWriteBoundaryTests` 检查无牌库同步、异常回滚、重新打开及单次版本进位 |
| MA-07 访客入口 | `site/DeckLibraryPage.vue`、`decks.ts`、`check-guest-cost.mjs` | 一次挂载共享策略读取，不跨页面、账号缓存。访客不应加载对战棋盘 | 对构建版检查首页、对战登录跳转、图鉴、牌库四条路径，牌库只读一次策略 |
| MA-08 新功能定位 | 本表、[效果进度](EFFECT-LIFECYCLE-ROADMAP.md)、[修复登记](BUGFIX-REGISTRY.md) | 入口变更与对应反例一起更新 | 按实际修改路径核对受影响的行和检查命令 |
| MA-09 卡效复用 | `L12CompositeEffectPlans.cs`、`L12S1FactionEffects.cs` | 〈女武神的召唤〉每阶段重算费用和有效阵营。区域、类型、空位、登场结果仍按各阶段判断 | `ValkyrieChecksEffectiveFactionAndKeepsInfiltratorBattlefield` 及原子效果全池审计 |
| MA-10 视角与回放 | `MatchRecorder.cs` 的 `RedactRecordedStack` 及引擎投影 | 对手看不到尚未公开的回库选择。权威记录、玩家投影与旁观投影分别检查 | `PrivateReturnReplayBoundaryTests` 覆盖双座位、两次选择之间的帧、完整回放、分页及无权账号 |
| MA-11 历史耦合 | `report-maintainability.mjs` | 共改频率用于确定复核顺序，不能推导为运行时依赖 | 在完整历史上比较固定文件对和自动发现的高频文件对，核对合并提交及样本大小 |
| MA-12 兼容入口 | `platform.ts`、`site/articleBlocks.ts` | 仅退役无消费者的前端导出。保留历史内容解析、服务端接口和持久化格式 | 对库内调用、动态使用和历史迁移做检索，再跑类型检查和双构建 |

## 如何复核

- 按项目存储规程初始化 D 盘缓存、临时目录与验收输出，使用 `scripts/verify-l12-change.ps1 -Level Batch`，向 `-ChangedPaths` 提供全部变更路径。前端构建已包含模块图、源码读取清单和回答命令检查。
- 浏览器补验在 `opcgpro-vue` 执行 `npm run verify:languages` 和 `npm run verify:guest-cost`。前者使用隔离的本地开发服务，后者读取刚构建的 `dist`，需要 Playwright 与 Edge。使用独立浏览器上下文以及模拟接口，不向线上发请求。
- 访客预算按每条路径首次加载的唯一脚本、样式的 gzip 字节和数据请求数计。对中文默认入口检查基础预算。英文、日文各用新访客上下文核对页面语言，脚本额外开销分别与同构建同路径的中文版本比较，上限 450000 字节。阈值写在 `check-guest-cost.mjs`。不计图片字节和服务端耗时。调整阈值前保留同环境的前后数据。
- `node scripts/check-test-reads.mjs --report` 只报告以字面路径访问源码的读取点。动态路径、辅助函数和数据文件另行核查。迁移成功后同步下调该文件的清单值，禁止用其他测试的减少抵消新增读取。
- `node scripts/report-maintainability.mjs <基线提交>` 同时报告当前检出版本的引用图及两个版本的历史。各取最近 150 个触及产品目录的非合并提交，仅在触及不超过 10 个产品文件的样本中选取至少共改 3 次的前 10 对。浅克隆需明确标注。

## 2026-12-30 基线与退出条件

以 `756fd71b` 为历史基线，126 个小范围提交中，棋盘与玩家区域共改 13 次，棋盘与操作面板共改 6 次，两份平台快照实现共改 5 次。下一次涉及这些文件时，先检查是否重复持有相同状态或判断。相邻文件为同一需求同步更新并不构成拆分理由。

账号写入仍保留主体校验和关系集合比较。全池审计仍有目录登记待完善的卡牌，按原计划跟进。遇到兼容性或回滚验证失败时，按受影响的功能退回原路径，并保留权限过滤、原始数据和反例测试。
