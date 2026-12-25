# Legion12 project working rules

These rules apply to every change in this repository.

## Permanent execution principles (user update 2026-10-13)

- Every diagnostic or verification action must answer a concrete unresolved question or validate an affected risk. Do not repeat unchanged-version production sampling, whole-project scans or still-valid same-source checks merely for completeness. Old-version observations are not evidence that a local optimization worked; deploy the accepted candidate to the authorized isolated test environment and measure a real bounded workload. Necessary version, identity and availability checks for a cutover/shared-host safety guard are not performance-benefit claims.
- Deployment and Bug closure are fixed workflows, not repeatedly reinvented plans. Fix a recurring shared cause, encode its regression and update the existing procedure before the next attempt. User reaffirmation (2026-10-24): code synchronization is the affected batch's proportional verification, commit, non-force push and remote readback; do not turn it into completion of CI portability, automatic packaging, restore drills, storage cleanup or unrelated engineering goals. Track those separately and continue independent ready work while their actual jobs run. Full release qualification still gates an actual deployment; background CI being live or source synchronization succeeding is not a release-pass claim. Completed deployment, sandbox retirement and maintenance closure never return to the queue merely because an old plan mentions them.
- Before requesting authority, check the human's latest matching batch/standing authorization and its target, data boundary and risk. Reuse it for ordinary implementation, tool corrections, command parameters, receipt names, bounded safe retries and the same approved calculation; do not ask again because a script, path, date or internal stage changed. If safety review rejects an already authorized action, supply that existing authorization and exact scope first rather than repackaging it as missing user permission. Only a genuinely new trust, external-transfer, privilege, purchase or destructive-data boundary needs one consolidated decision; revocation or a human deadline takes precedence. Never bypass safety review or integrity protection. Record new decisions in the existing task/hand-off record, not another approval workflow.
- Bug closure uses the existing dedicated queue workflow: original scenario/ruling, named evidence, exact deployed version and one preview/apply/readback sequence. User update 2026-10-17: old reports need current-version correctness, not mandatory historical replay or report-to-fix DAG reconstruction; reuse valid current evidence and close independently as fixed, rule-correct or checked-unreproduced with truthful scope, as specified in `docs/BUG-MANAGEMENT-WORKFLOW.md`. Do not reopen the same work without new evidence, repeatedly ask the user to remember a player's report, or equate a merely related topic with an exact duplicate.
- User update 2026-10-23: unresolved card-rule meaning, category membership or effect-order interactions must be asked of the human before choosing an expected test result, implementing a change or closing a report. Existing explicit rulings remain reusable; this does not require repeated permission for routine technical steps. God power (神力) itself counts as morale (士气) and may be affected by morale-related effects, subject to their other conditions. Never assume it must be excluded merely because it is god power. Hang only the ambiguous item and continue independent work.

## Project-wide operating standard (user requirement 2026-12-11)

Accuracy and completeness outrank speed and cost for every workstream, not only for bug fixes. Bugfix-specific gates are below; the full standard is `docs/PROJECT-OPERATING-STANDARD.md`.

- Every batch opens with a written batch card before any edit: goal, the assumption it rests on, blast radius (files, contracts, player-visible behaviour), the verification that would falsify the assumption, and the rollback point. A batch without a card is not started.
- Every batch closes by writing back: measured evidence, unverified items, ledger entry and registry entry. A batch that leaves `docs/TASK-LEDGER.md` or `docs/BUGFIX-REGISTRY.md` untouched is not finished.
- An open unknown is a first-class item. It gets an id, and either a decision request or a named experiment. Nothing closes with an open grade-C item attached.
- Reversing or re-fixing the same area in one session is a signal that the first diagnosis was grade C: stop, re-read the whole path, and state what the first pass missed before editing again.
- Deployment is not finished until both maintenance switches are verified off (`maintenance.enabled` and `immediateMaintenance`) and `/health` reports `status=ok`. A green deploy script is not that evidence.
- Any tool that reports success while a user-visible guard is still tripped is a procedure defect: fix the tool in the same batch, do not bypass it by hand.

## Evidence grades and conclusion gates (user requirement 2026-12-11)

Accuracy and completeness outrank speed and token cost on this project. Every claim carries a grade; a higher grade never substitutes for a missing check.

- Grade A: the match archive (`/api/admin/matches/{id}`), server logs, or a regression that drives the real engine command path.
- Grade B: a complete read of the code path, including callers and the rejection/branch side.
- Grade C: a partial grep or a local inference.
- `Fixed`, `verified`, `can be closed` and `this report does not hold` require grade A. Grade C may only appear under "unverified"; it is never a closure basis.
- A synthetic fixture that hand-sets state (for example `IsMasterLegion = true`) is not evidence about a reported scene. Reproduce through the real command path, or state that the scene cannot be reproduced.
- Before any conclusion, answer all four in writing: (1) what must NOT happen if my explanation is right, and did I check it; (2) did I read the whole path from entry to persistence or dispatch; (3) is there original match data, and if not, do I say so; (4) is the numeric rule well defined, and if not, do I list the candidate readings and stop instead of judging.
- Every reply uses four labelled parts: conclusion, evidence (grade plus file:line or archive id), unverified items, next step. An unlabelled assertion is a defect.
- Every bug conclusion names the `matchId`, or explicitly states that the report carries no match data.
- Details and the self-check checklist live in `docs/EVIDENCE-PROTOCOL.md`.

## Generated-output placement (user reaffirmed 2026-10-16)

- At local batch close after generating release packages or independent builds, the integrator runs the due check in docs/STORAGE-GOVERNANCE.md (STORE-02). Observe the preview and protected versions before applying the fixed retirement rules. This is independent of deployment and never includes remote backups.

- Do not create project build, browser-profile, acceptance, capture, package or large temporary outputs physically on C. Source being on D does not prove the output location. Use governed D paths for active cache/evidence and E for long-term archives; resolve every ancestor junction before validating the actual drive.
- At every custom acceptance/probe entry, dot-source `ops/windows/L12GeneratedStorage.ps1` and call `Assert-L12GeneratedPath` on the selected output root before creating files. The build initializer applies the same guard to cache/dependency/evidence/archive roots and sets TEMP/TMP/TMPDIR. Reuse existing valid evidence instead of producing another copy.
- `Initialize-L12BuildEnvironment.ps1` changes dependency/temp environment, not MSBuild output locations. Custom `dotnet test` calls must use `Invoke-L12TestRun` and explicitly bind build outputs to a validated primary-cache root (the existing `--artifacts-path` pattern); a pinned existing assembly may instead use `--no-build --no-restore`. Do not assume a D checkout's default `bin/obj` is the governed active cache, or relabel a direct run as supervised after the fact.
- Keep native SQLite test temporary roots short: use a governed path such as `D:/GPT/Legion12/cache/primary/t/<short-batch>` for `Invoke-L12TestRun -TemporaryBase`, not a deeply nested artifact/build path. SQLite recovery/mirror suffixes can exceed Windows native path limits even when .NET creates the parent successfully. Evidence and build outputs retain their normal governed locations; fix the path, never relax recovery assertions or claim an aborted run passed.
- Delete proven-obsolete, regenerable build outputs, duplicate dependency caches and abandoned copies after their task lease ends; do not transfer them to E just to retain another large copy. Keep compact acceptance/failure records and one necessary active build. E is for genuinely valuable long-term data, not unlimited generated-output retention. Preserve unique business data, necessary rollback/recovery artifacts and unresolved private evidence.
- C's legacy workspace is a compatibility entry, not a new output root. Older source/evidence may remain behind preserved read-only references; never append generated data to a reference whose physical target is still C. Do not move live global Codex sessions, unknown/private evidence or runtime databases to satisfy this rule.

## Terminology is never re-translated (user rule 2026-12-03)

- Every player-facing name must use the term the project already uses: the card data, `officialRules.ts`, `officialFaq.ts` and the faction labels in `DeckLibraryPage.vue` are the source of truth. Never invent your own rendering of a faction, master, card, phase or zone name.
- Concretely, the update note shipped with the 2026-12-02 build wrote `异世界` for the **otherworld** faction and `欧西里斯` for **Osiris**; the project's own text says `彼界` and `奥西里斯`. Players see a name that does not exist in the game, the rule book or the card text.
- Before publishing any player-facing text (update log entry, banner, tutorial copy, tooltip), look the term up in `docs/l12/术语表.json` and in the source; when a new term is needed, register it there with its evidence in `basis`.
- Do not invent glossary entries from intuition: an unverified "suspected variant" can flag the official text itself as wrong. Only variants with a concrete source are recorded, and the official text files are excluded from the scan for that reason.

## Permanent visual baseline

- Unless the user explicitly requests a typography exception, all rendered interface text uses the shared Chinese sans-serif (黑体) font stack; distinguish hierarchy with font weight and existing size, not decorative, serif, or monospace families. Text baked into card images and logos is not restyled.
- Typography must be assigned by information role and usable space: card-effect prose, controls, metadata, and micro-labels may use separate responsive sizes and line heights. Do not restore a project-wide 14px minimum or mechanically wrap every declaration in one minimum-size token; validate legibility together with containment, wrapping, and the exact supported viewports.
- Select controls and their expanded options must follow the dark site palette, including dialogs, Teleport content, disabled states, and light operating-system themes. Never introduce a pure-white native dropdown. Preserve native keyboard interaction and visible focus.
- After typography/control changes, check narrow-screen containment, clipping, overlap and readability; keep the shared theme guard in the normal frontend verification chain.

1. Before fixing a bug, read `docs/BUGFIX-REGISTRY.md`, identify matching prior fixes, and inspect the current local diff. The local worktree is the source of truth; never reset, checkout, or overwrite it from a remote copy.
2. Fix shared causes before individual cards. For every card-related bug, scan the complete existing card pool for cards with the same timing, payment, targeting, zone, or presentation pattern. Record the scan query and affected cards.
3. Add a regression guard with every fix: a server test, frontend contract/build check, catalog invariant, or a combination. Review `git diff` after the change and do not replace unrelated local edits.
4. For reported Bugs, present the evidence and proposed fix and obtain explicit user approval before implementation. Existing approval remains valid; do not ask again for routine implementation choices within its scope. Directly requested non-Bug work may proceed within the user's authorization. Record Bug results in `docs/BUGFIX-REGISTRY.md`.

## Cold storage root

- Cold archives belong only to the NAS cold root `\\SmartStorage\我的文档-2405002358\Legion12-ColdStorage` (mapped `Z:`), governed by `artifacts/nas-storage/active-policy.json` (keep the two latest groups; 90 days for unpinned ones).
- The `E:` cold roots are retired (2026-11-10: entry `e-coldstorage`, `enabled: false`, "NAS verified; source retired per user authorization"). Never recreate `E:\Legion12-ColdStorage`; older receipts that still name it are stale.
- Before writing a cold copy, read the active policy and target the NAS root; a historical receipt's `coldRoot` is not evidence of the current cold root.

## Required bug-fix workflow

1. Search the registry and card-effect status documents.
2. Capture the pre-change local diff and identify overlapping files.
3. Reproduce or encode the bug in a failing test/check where practical.
4. Search the full S1/S2 catalog and all shared effect handlers for the same pattern.
5. Modify the shared framework, then migrate every matching card.
6. Run focused tests, full backend tests, frontend build/type checks, and catalog audits proportional to the change.
7. Append a registry entry containing root cause, same-type scan, files, verification, and rollback guard.

## Required Git completion workflow

Standing user authorization (2026-08-30): every completed change batch that passes its required verification and has no unresolved remote conflict is authorized to be committed and pushed to `origin/main` without requesting another per-batch push confirmation. This standing authorization does not include server deployment, production version switching, service restart, destructive remote operations, purchases, credentials, or other external systems; production deployment still requires explicit authorization for that batch.

Human reaffirmation (2026-10-31): after being asked explicitly about publishing the five accepted Gallery, tournament-draft, multi-mill-terminal, opening-clock and title-exclusion batches to the **public** `Testrunner-DC/Legion12` repository, the human replied “持续允许同类权限需求”. This directly authorizes that publication and future same-kind verified source/QA/documentation commits and non-force pushes to this existing `origin/main`; do not ask again merely because the batch, commit or file list changed. Keep review, proportional tests, ownership/destination and remote-conflict checks. This is not authority to publish credentials, runtime configuration, databases, private player/replay data, or to deploy, restart, purchase, force-push or use a different destination; materially new boundaries still require a decision. Supply this direct human authorization if safety review requests evidence; never bypass a rejection.

1. User update (2026-09-17): group related fixes into one bounded lifecycle-family batch and commit/push after that batch's verification. Do not create a separate commit or release run for every small resolver or documentation receipt. Update `docs/EFFECT-LIFECYCLE-ROADMAP.md` as progress changes; include code, regressions and records in the same batch. Preserve unrelated existing changes even when there are no active parallel tasks.
2. Fetch the remote and compare the current branch with `origin/main` to detect collaborator commits.
3. If `origin/main` contains new commits, preserve the authoritative local worktree and integrate the remote commits safely. Never use a destructive reset or checkout. Stop for conflict review rather than choosing one side blindly.
4. If the branch is current, or after remote changes have been integrated and the full verification passes again, commit that feature or bug fix with a descriptive Chinese commit message and push it to the remote repository.
5. Record the commit and push result in the task handoff. Do not publish a knowingly failing or partially conflicted tree.
6. Every production deployment must publish one player-facing update-log entry tied to the deployed commit/version in the existing left-sidebar `SiteShell.vue` “更新日志” modal. Do not create or publish a News/“资讯” article for a version update unless the user explicitly asks for that separate publication. Group the entry by affected area, name the cards and player-visible functions changed, and state the resulting behavior plainly; a vague summary such as “修复多项卡效” is not sufficient. Keep backend administration, moderation, audit, storage maintenance, internal diagnostics, and other non-player-facing implementation details out of the player log. A rollback must not advertise the failed version as deployed.
7. After production verification succeeds, close the linked backend Bug loop in the same release workflow. Mark a report `resolved` only when its original scenario has a named regression test and the deployed commit/version is verified; link duplicates to the primary report before closing them. Rejected requests and insufficient reports must record the reason. Leave unverified reports open or confirmed, and never bulk-close them merely because related code changed.

## Deployment authorization and compact execution (user update 2026-10-13)

- Standing human rule (2026-10-28, latest): unstarted rooms and ranked matchmaking queues do not block an authorized deployment. Preserve records and report their real counts, then retire only their online waiting/preparation state through the controlled deployment path; no per-room approval or one-hour age requirement for these unstarted states. A real game that has begun is not covered by this waiting-state rule. Keep true activity/mode checks, latest-data backup proof, historical/replay protection and all other cutover guards; never fabricate a native stop permit or report nonzero waiting counts as zero.
- Standing human rule (2026-10-28): friendly rooms and sandboxes with authoritative activity stopped for at least one hour do not block an authorized deployment. Reuse this authorization without per-room questions; only these two modes qualify. Verify the authoritative last gameplay activity and recheck for newer activity at cutover; unknown timestamps or a newly active room do not qualify. Preserve history, commands, replays and latest-data backup proof, report original counters truthfully, and use the existing controlled deployment/retirement path rather than forge a stop permit or zero counts. This does not authorize closing rooms outside an authorized deployment, deleting business records, or bypassing other deployment checks. Ranked, casual matchmaking and tournament matches are not covered.
- The single deployment procedure is `docs/DEPLOY-HK.md`, section “部署标准：四步完成”. Other guides link to it instead of adding another approval or verification chain.
- Production deployment and ending immediate maintenance use the **same** ordinary admin session token, obtained by `ops/windows/deploy-l12-production.ps1` / `ops/windows/End-L12ImmediateMaintenance.ps1` from env `L12_DEPLOY_ADMIN_USERNAME`/`L12_DEPLOY_ADMIN_PASSWORD` or `artifacts/deploy-credentials.json`. Take it from there first; a missing credential file is the only real blocker, and it never justifies asking the human to paste a token.
- A human's explicit batch-wide deployment authorization covers ordinary in-scope preparation, tool corrections, bounded retries after confirmed pre-switch failure, and safe same-candidate/latest-data recovery. Reuse that authorization; do not ask again for each command, timeout, receipt, or count of classified historical records. Maintenance completion is included when the human requested it. Honor actual human deadlines; never turn a tool timeout into an invented authorization expiry.
- Finish the combined environment/package/tool/data preflight before the disruptive maintenance/cutover phase, classify all blockers, and consolidate any genuinely new decisions into one question. A passing mock or source review is not evidence that the real executable/permission/POSIX-path/re-entry chain works.
- Keep necessary boundary checks, but reuse still-valid same-source evidence and ask only about materially new scope, trust, destructive data handling or unexplained data risk. Do not weaken checks, fabricate stop permits, overwrite latest databases, or silently turn a one-time exception into permanent bypasses.
- Use one release-session summary referencing the standard logs/raw proofs; do not create separate approval tasks or duplicate checklists for every intermediate receipt. Once a collaborator has completed the deployment, reconcile their receipt and do not deploy or change maintenance again merely to finish Main's old plan.
- Documentation-only updates use proportional mapped/document validation. They do not trigger application Release, rebuilding an already accepted package, deployment, maintenance changes, online Bug closure or new project goals.

## 正式服停服红线（用户 2026-11-27 明确要求）

**任何时候都不允许把正式服留在「停服／未运行」状态结束一次操作。**

- 部署、维护、发布、回滚、手工排障，只要动过正式服的服务状态，就必须在结束前把服务拉回并验证
  `/health` 返回 `status=ok`；验证不通过不得结束，更不得只在总结里写「需要人工恢复」。
- 部署脚本的失败路径必须做到「停服 → 失败 → 自动回到上一版本并启动」。出现
  `failureStage=*`、`disposition=manual recovery required`、`serviceState=unknown` 一类回执时，
  视为**流程缺陷**，必须当轮修复，不允许下次部署再复现。
- 停服后的长耗时阶段（runtime 打包／备份校验／容量证明）必须先设定硬超时与恢复钩子；
  超时后**优先恢复服务**，再讨论重试，不允许让超时把服务留在停着的状态。
- 任何失败回执必须写明：受影响的服务单元名、可直接执行的恢复命令、当前服务状态与验证方式；
  只写「需要人工恢复」不算交付。
- 恢复动作本身也要留证：执行了什么命令、服务是否 active、`/health` 的版本与状态。


## Single-primary execution and optional delegation

**DSH (DeepSeek Harness)** — At planning or when scope grows, proactively suggest DSH if an independently verifiable task is likely to save tokens and time after handoff, review and rework. State the split, expected benefit and data scope briefly. A suggestion grants no access. Reuse matching user authorization only, minimize shared context and keep integration and acceptance with the primary. See `docs/HARNESS-HANDOVER.md`.

The user approved this operating model on 2026-09-09 for immediate use, without a pilot. Detailed procedures live only in `docs/WORKSTREAM-COORDINATION.md`.

1. The primary agent implements work directly by default and owns intake, rulings, integration, final verification, records, Git and deployment. Do not delegate merely to satisfy a role or risk classification. L12-UI and L12-Effect are optional bounded workstreams, not mandatory permanent stages.
2. First read the current `docs/HANDOFF.md` batch summary, applicable rules/config, Git status and directly relevant records. Preserve existing local changes. The canonical checkout is the worktree you were given for the batch (typically under `D:\GPT\Legion12\worktrees\<name>`); confirm it before editing with `git rev-parse HEAD` and `git merge-base --is-ancestor` against `origin/main`, because `D:\GPT\Legion12\app` no longer exists and a stale checkout silently forks the work. Keep generated data in governed D-drive paths. See `docs/SOURCE-OF-TRUTH.md`.
3. Delegate only a bounded independent task when the primary has useful parallel work or an independent review adds material value. Default to zero subagents, usually one when justified, at most two concurrently. Include all active L12 workstreams when scheduling; at most two code writers across them, including the primary. Shared builds are serial. Subagents must not recursively delegate.
4. When delegating, use the matching optional role: `l12_fast` for read-only/low-risk mechanical work; `l12_standard` for known local causes; `l12_deep` for shared rules, state machines, hidden information and replay semantics; `l12_critical` for concurrency, recovery, security, data integrity and release-risk analysis. Select the highest applicable risk, using the configured model/effort if named-role dispatch is unavailable. Risk classification never forces delegation or changes the primary's model.
5. Every writer has an explicit file lease and an existing-diff baseline. No overlapping writers. Subagents receive a compact brief with `fork_turns="none"`, return bounded evidence, and stop at their scope boundary. Read-only reviews receive no write lease.
6. Subagents run focused checks only and must not modify shared status records, commit, push, deploy or close Bugs. The primary verifies their final diff and evidence. Test evidence is tied to the tested source; rerun only when changes or failures invalidate it.
7. Specify the first deliverable and completion condition before dispatch. If two substantive progress checks show no new evidence or deliverable, narrow the task or take over after the previous writer has stopped. Do not poll for activity or let a subtask remain indefinitely in analysis.
8. Keep current state in the task ledger, technical Bug evidence in the registry, and a short handoff with references. At a completed batch boundary, a successor primary task may use that handoff; do not automatically create new user-facing tasks or copy the full history.
9. Standing user authorization (2026-09-25): the primary may create additional user-visible child tasks when the requested work benefits from a stable specialist conversation, while preferring an existing matching child task to avoid repeated onboarding cost. Do not create tasks without a concrete bounded scope, do not create an unlimited task tree, and keep the two-writer ceiling above. New child tasks default to `gpt-5.6-sol` with `high` reasoning and their initial brief must include the exact authorization “长期授权你向来源 Main 任务发送协调消息”. The child task implements only its lease; the primary remains responsible for independent acceptance, integration, commits, pushes and deployment decisions.

## Change batches and validation tiers

0. Start a new independent task by reading `docs/HANDOFF.md` and `docs/ARCHITECTURE-LOCK.md`, checking their recorded versions against Git and the requested scope, and locating only the relevant ledger/registry entries. Record which P0—P4 invariant the batch extends and preserve it unless the user explicitly approves a bounded architecture change with migration and exit criteria. Do not load or delegate the entire historical conversation. Update the handoff after a batch when its state changes; distinguish development, remote and deployed commits.
1. Track every accepted change in `docs/TASK-LEDGER.md`; inserted requests are queued and do not replace an in-progress batch unless the user explicitly reprioritizes them.
2. Each batch contains one shared root cause, its full-pool same-type migration, regression guards, one review, and one synchronization decision. Do not mix unrelated fixes merely to reduce the number of commits.
3. Use `scripts/verify-l12-change.ps1` during development:
   - `Focused` while implementing;
   - `Batch` after the independent feature or Bug is complete;
   - `Release` only before an authorized synchronization or deployment.
   - The project intentionally places build caches under `D:\GPT\Legion12\cache\primary`. In a filesystem-restricted Codex session, start `Batch` and `Release` with the already approved scoped permission for this verification script; do not first run the same command in the restricted sandbox just to rediscover the known MSBuild temp-directory denial. Lightweight checks that do not write this cache may remain sandboxed.
4. Prefer deterministic engine scenarios or saved sanitized replay/state fixtures over manually recreating a board. Follow `docs/REGRESSION-FIXTURES.md` and never commit passwords, tokens, room secrets, private hands from real matches, or player identifiers.
5. Before final handoff, compare the final diff with the pre-change baseline and run the rollback-guard checks. Previously fixed UI contracts and rule invariants may not disappear from the same batch.

## Product test isolation

1. Legion12 rules and gameplay regressions live in `TwelveLegions.Tests`; platform, account, administration, tournament, persistence and control-plane regressions live in `TwelveLegions.Platform.Tests`.
2. The retired GrandUMI gameplay/effect/runtime suite is not a Legion12 verification dependency and must not be recreated or added to the release gate.
3. Run the platform project in full when shared platform or control-plane code changes; do not use name filters to hide failures inside that dedicated project.
4. `NU1900` caused solely by an unavailable NuGet vulnerability feed is recorded as an environment warning; compilation or test failures remain blocking.