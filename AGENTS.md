# Legion12 项目执行规则

## 开工和收尾

- 准确性与完整性优先。先按 `docs/SOURCE-OF-TRUTH.md` 核对本批工作树、HEAD、与 origin/main 的关系、状态和相关差异。保留已有修改，禁止重置或用远端覆盖。只读 `docs/HANDOFF.md` 当前摘要和相关记录，按需展开历史。每个独立任务先读 `docs/ARCHITECTURE-LOCK.md`，标明受影响的 P0—P4 invariant，架构变动需明确批准、迁移与退出条件。
- 一个批次解决一个共同根因。小改动写目标和验收条件即可。跨模块或高风险变更先写假设、影响面、反证和回滚点。新增需求入队，除非用户明确调整优先级。普通变更只更新 `docs/TASK-LEDGER.md` 一处，缺陷另记技术证据，接续状态变化才更新交接摘要。纯咨询免登记。
- 执行 `docs/PROJECT-OPERATING-STANDARD.md` 的验证矩阵。Focused 用于修改中，Batch 覆盖受影响范围，Release 用于发布资格或部署。同步源码不强制打包。按同一源码、环境、参数和范围复用有效证据，变更或失败使其失效时复测。Batch/Release 需要 D 盘缓存权限时直接使用匹配的范围。流程见 `docs/CHANGE-BATCH-WORKFLOW.md`。
- 每次诊断先明确问题。先查数量、位置和必要片段，长输出只回传关键失败、摘要和证据位置，避免重复扫描、轮询及全量对话复制。性能收益须在授权隔离环境测量实际候选及有界工作负载。普通答复直接说明结果与限制。只有影响正确性、决策或交付的未知项需要编号和处理计划。
- Bug 裁决、发布和高风险结论按 `docs/EVIDENCE-PROTOCOL.md` 做四问四段。结论须有对应真实证据，推断不可关单。反复修同一区域先重读全链路并解释遗漏。保护凭据、玩家身份、私有手牌、回放及运行数据。

## Bug 与卡牌

- 先查 `docs/BUGFIX-REGISTRY.md` 对应条目、卡效状态和本地差异。玩家反馈须先提供证据与方案，获用户批准再修，既有批准可复用。添加能复现问题的回归，用真实指令路径或组件验证，合成状态不替代原对局。见 `docs/REGRESSION-FIXTURES.md`。
- 卡牌问题扫描完整卡池（含 S01/S02）和共享处理器，记录查询与受影响卡。先修公共根因、迁移所有同型入口，更新 `docs/EFFECT-LIFECYCLE-ROADMAP.md` 中的相关进度。非卡牌问题沿受影响路径核查。修复登记必须包含根因、同型扫描、文件、回归、验证与防回退措施。

- Bug closure uses the existing dedicated queue workflow: original scenario/ruling, named evidence, exact deployed version and one preview/apply/readback sequence. User update 2026-10-17: old reports need current-version correctness, not mandatory historical replay or report-to-fix DAG reconstruction; reuse valid current evidence and close independently as fixed, rule-correct or checked-unreproduced with truthful scope, as specified in `docs/BUG-MANAGEMENT-WORKFLOW.md`. Do not reopen the same work without new evidence, repeatedly ask the user to remember a player's report, or equate a merely related topic with an exact duplicate.
- User update 2026-10-23: unresolved card-rule meaning, category membership or effect-order interactions must be asked of the human before choosing an expected test result, implementing a change or closing a report. Existing explicit rulings remain reusable; this does not require repeated permission for routine technical steps. God power (神力) itself counts as morale (士气) and may be affected by morale-related effects, subject to their other conditions. Never assume it must be excluded merely because it is god power. Hang only the ambiguous item and continue independent work.

## Single-primary execution and optional delegation

主责承担实施、裁决提请、集成、独立验收、记录、Git 与部署。Default to zero subagents. Subagents must not recursively delegate. 任务可并行或独立审查有实质价值时，按风险和可用能力选用 l12_fast、l12_standard、l12_deep 或 l12_critical，不固定主责模型。子任务通常一个，最多两个，含主责跨任务最多两名写入者，文件范围不重叠，共享构建串行。按 `docs/WORKSTREAM-COORDINATION.md` 执行。

**DSH (DeepSeek Harness)** — At planning or when scope grows, proactively suggest DSH if an independently verifiable task is likely to save tokens and time after handoff, review and rework. State the split, expected benefit and data scope briefly. A suggestion grants no access. Reuse matching user authorization only, minimize shared context and keep integration and acceptance with the primary. See `docs/HARNESS-HANDOVER.md`.

## 授权与源码同步

- 复用同目标、同数据范围和同风险的有效授权，普通参数、工具修正和安全重试不重复请示。新增信任、权限、外发、费用或破坏性操作先集中确认。尊重撤销与截止时间，不绕过安全审查。

Human reaffirmation (2026-10-31): after being asked explicitly about publishing the five accepted Gallery, tournament-draft, multi-mill-terminal, opening-clock and title-exclusion batches to the **public** `Testrunner-DC/Legion12` repository, the human replied “持续允许同类权限需求”. This directly authorizes that publication and future same-kind verified source/QA/documentation commits and non-force pushes to this existing `origin/main`; do not ask again merely because the batch, commit or file list changed. Keep review, proportional tests, ownership/destination and remote-conflict checks. This is not authority to publish credentials, runtime configuration, databases, private player/replay data, or to deploy, restart, purchase, force-push or use a different destination; materially new boundaries still require a decision. Supply this direct human authorization if safety review requests evidence; never bypass a rejection.

核对 origin 和协作者提交，在保留现有改动的前提下集成，冲突停下核对。复查差异并验证后用中文提交，非强推后读回，区分本地、远端和线上版本。失败或未解决冲突不得发布。按一个完整批次同步，避免为单个回执单独提交。

## 部署与恢复

正式部署必须有当批明确授权，先读 `docs/DEPLOY-HK.md` 的授权与恢复约束和“四步完成”。保留完整 Release、真实活跃对局及最新备份保护、玩家更新日志和上线后 Bug 核验。禁止让正式服停服收尾，失败自动回退并恢复服务。核对计划及即时维护均关闭、首页和版本正确、/health 返回 status=ok。已完成部署不重放。

## 构建、验收与存储

- 生成物不得物理落在 C。构建及依赖用 D:/GPT/Legion12/cache/primary，证据用 D:/GPT/Legion12/artifacts。自定义构建、浏览器配置、导出、采集、验收和打包前加载 `ops/windows/L12GeneratedStorage.ps1`，创建前对真实输出根调用 Assert-L12GeneratedPath，逐级解析链接。共享初始化器负责依赖和 TEMP/TMP/TMPDIR。未经核实的旧数据、原始卡图、会话、源历史、唯一备份和活库不得动。
- 自定义 dotnet test 必须用 Invoke-L12TestRun，显式绑定校验后的 --artifacts-path，或使用已确认的程序集配合 --no-build --no-restore。SQLite 临时根保持短路径。独立构建和发布包收尾按 `docs/STORAGE-GOVERNANCE.md` STORE-02 先预览再按规则淘汰过期可再生副本，保留当前热构建、必要证据和恢复点。L12_ARCHIVE_ROOT 仅供本地暂存。

- Cold archives belong only to the NAS cold root `\\SmartStorage\我的文档-2405002358\Legion12-ColdStorage` (mapped `Z:`), governed by `artifacts/nas-storage/active-policy.json` (keep the two latest groups; 90 days for unpinned ones).
- The `E:` cold roots are retired (2026-11-10: entry `e-coldstorage`, `enabled: false`, "NAS verified; source retired per user authorization"). Never recreate `E:\Legion12-ColdStorage`; older receipts that still name it are stale.
- Before writing a cold copy, read the active policy and target the NAS root; a historical receipt's `coldRoot` is not evidence of the current cold root.

## Terminology is never re-translated (user rule 2026-12-03)

- Every player-facing name must use the term the project already uses: the card data, `officialRules.ts`, `officialFaq.ts` and the faction labels in `DeckLibraryPage.vue` are the source of truth. Never invent your own rendering of a faction, master, card, phase or zone name.
- Before publishing any player-facing text (update log entry, banner, tutorial copy, tooltip), look the term up in `docs/l12/术语表.json` and in the source; when a new term is needed, register it there with its evidence in `basis`.
- Do not invent glossary entries from intuition: an unverified "suspected variant" can flag the official text itself as wrong. Only variants with a concrete source are recorded, and the official text files are excluded from the scan for that reason.

## Permanent visual baseline

- Unless the user explicitly requests a typography exception, all rendered interface text uses the shared Chinese sans-serif (黑体) font stack; distinguish hierarchy with font weight and existing size, not decorative, serif, or monospace families. Text baked into card images and logos is not restyled.
- Typography must be assigned by information role and usable space: card-effect prose, controls, metadata, and micro-labels may use separate responsive sizes and line heights. Do not restore a project-wide 14px minimum or mechanically wrap every declaration in one minimum-size token; validate legibility together with containment, wrapping, and the exact supported viewports.
- Select controls and their expanded options must follow the dark site palette, including dialogs, Teleport content, disabled states, and light operating-system themes. Never introduce a pure-white native dropdown. Preserve native keyboard interaction and visible focus.
- After typography/control changes, check narrow-screen containment, clipping, overlap and readability; keep the shared theme guard in the normal frontend verification chain.

## Product test isolation

1. Legion12 rules and gameplay regressions live in `TwelveLegions.Tests`; platform, account, administration, tournament, persistence and control-plane regressions live in `TwelveLegions.Platform.Tests`.
2. The retired GrandUMI gameplay/effect/runtime suite is not a Legion12 verification dependency and must not be recreated or added to the release gate.
3. Run the platform project in full when shared platform or control-plane code changes; do not use name filters to hide failures inside that dedicated project.
4. `NU1900` caused solely by an unavailable NuGet vulnerability feed is recorded as an environment warning; compilation or test failures remain blocking.
