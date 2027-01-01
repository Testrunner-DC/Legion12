# Legion12 正式服快速部署

## 当批授权与恢复约束

以下约束与本文“四步完成”流程一并执行。历史版本回执不表示当前线上状态。

1. Every production deployment must publish one player-facing update-log entry tied to the deployed commit/version in the existing left-sidebar `SiteShell.vue` “更新日志” modal. Do not create or publish a News/“资讯” article for a version update unless the user explicitly asks for that separate publication. Group the entry by affected area, name the cards and player-visible functions changed, and state the resulting behavior plainly; a vague summary such as “修复多项卡效” is not sufficient. Keep backend administration, moderation, audit, storage maintenance, internal diagnostics, and other non-player-facing implementation details out of the player log. A rollback must not advertise the failed version as deployed.
2. After production verification succeeds, close the linked backend Bug loop in the same release workflow. Mark a report `resolved` only when its original scenario has a named regression test and the deployed commit/version is verified; link duplicates to the primary report before closing them. Rejected requests and insufficient reports must record the reason. Leave unverified reports open or confirmed, and never bulk-close them merely because related code changed.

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

> **2026-10-26最新终态**：正式及TEST同一稳定97a7a71b0f84ac83b4bbcd9a90e95c08d54d88bf完整发布、独立核验完成，PID774133/788923、重启0。按人类随后“部署好了就解除维护”，19:58:55Z当前即时维护CAS133→134结束，health ok、权威entryBlocked=false/v1 open、三围栏缺席、原进程及未来预约/其他配置保留，临时会话401撤销；两服maintenance=false。正式最新两库/WAL与3.154GB备份持久raw proof、TEST363磁盘/12公网SHA及88项备份通过，正式零合成统计。唯一D盘full-deployment-20261026/release-session-summary.json引用maintenance-completion.json；不重放本次切包、开服或旧87b窄发布。

> **2026-10-23最新终态**：最终57ef89b3726f96c06ff1a44d1c073f525669ec6b／包4b5778c7完整8286规则、2230平台、九阶段通过；正式PID577290、测试594892同包独立核验。正式当前维护CAS129→130结束、入口开放，未来计划及其他配置保留；正式零合成统计。唯一D盘return-library-release-20261023/release-session-summary.json。正式首缺incoming与测试首超数据预算均在停服前，原件保留；分别补同SHA与两组最旧测试快照核验转E后续办成功，不重放本次事务或解除维护。

> **2026-10-22 15:36 UTC实际读回**：测试服独立切到4ddd51b6217b0c7829579b5368d5873e990ca7a9/PID568859，规则8200/平台2172及9阶段、38测试静态资源/News同进程分享页/HTTP/匿名WS/新备份独立核验成功；正式仍546187bc/PID534086、本轮无正式启停或维护变更、无业务写。唯一D盘stable-content-release-20261022/release-session-summary.json。本次仅测试发布，不重放正式切换或旧解除维护；后续本地HR摘要/教学完成页/备份预览不在4ddd包内。

> **2026-10-22最新终态**：两服同一最终应用546187bcc0034580d53fbe814f5b32939249b08a/包4f52fa56，完整规则8199/平台2161和实际9阶段通过。正式495333、测试513271/重启均0，教学与聊天已启用；独立静态27/26、HTTP/匿名WS/DLL/最新数据库WAL原proof及精确历史通过，当前维护CAS126→128结束、entryBlocked=false/v1 Open/围栏无，未造正式统计数据。唯一D盘formal-release-20261022/release-session-summary.json；下方旧终态均是历史，不重放已成功切换或维护操作。

本次旧d7的关闭桥仅在真实双seal39/完整历史夹验和零业务之后：临时正式专属入口gate、旧Nginx无监听及前后端传输配对，按内核cookie精确退休4空闲连接；短期SendSIGKILL=no护栏下6秒正常stop/exit0，原配置有效还原。不是无限延时、忽略failed或永久绕过v1；新版本共享关闭修复也不能追认旧进程。原正式r1缺包/测试r1预算失败均在切换前，分别补同SHA、两组最旧测试备份核验转E后删4服务器副本，最新2组/当前数据/失败证据保持，预算与自动清理开关未改。

> **2026-10-21 06:34 UTC静态最新终态**：a94c5bb0修复App“对局动画关闭”误伤热门滚动与封面hover，完整最终包三档/实际鼠标及加载App全样式原七组均过；独立6路由/184磁盘/42公网/新日志/同匿名WS核验。正式d7/PID468393、测试872d/PID451870、maintenance=false保持，无后台重启/DB或维护写/业务统计测试。唯一site-motion-scope-hotfix-20261021/release-session-summary.json；整包部署仍取消，下方b113及更早条目为历史。

> **2026-10-21 05:55 UTC静态热修终态**：前端b113e286补齐最终封面/大厅和热门上下两行独立滚动、无拖动条；6路由/184落盘/42公网文件及同匿名WS独验通过。正式后台仍d7/PID468393，测试872d/PID451870、maintenance=false不变，无后台重启/维护写/DB操作/业务统计测试。唯一D盘static-final-layout-hotfix-20261021/release-session-summary.json；完整后台部署已由用户取消，不按旧记录重停或开维护。

> **2026-10-19 07:49最新实际终态**：正式d7f59725/PID371661/重启0，完整7932规则/1980平台/八阶段及独立HTTP/WS/DLL/静态/玩家日志/封面核验成功；即时维护119→120结束、权威新局入口开放，未来计划与测试e028/PID366039保留。教学和沙盒行为变动排除，原公共沙盒保留。最新两库/WAL/备份原proof已持久，唯一D盘formal-deploy-20261019-deck-cover/release-session-summary.json。不重放切换或开服。

> **2026-10-18 04:30最新实际终态**：正式4325d338/PID296786/重启0，聊天实际true，独立HTTP/WS/DLL/静态/玩家日志/control全部通过，当前即时维护115→116已结束、权威新局入口开放，未来计划保留；测试仍3b7/PID221120。唯一D盘formal-release-20261018/release-session-summary.json。初始f22e切换后的失败与原备份保留，成功来自forward-recovery-r2同候选/最新数据恢复，不把原production-release失败改为成功，不重跑切换或解除维护。

> **2026-10-17 07:08最新实际终态**：正式a3558ebe/PID259138/重启0，聊天独立环境文件及真实认证WS均true，主页四按钮桌面/移动公网仅图标且可命中；最新两库/WAL/备份完整证明通过，无旧库回写。当前即时维护113→114已结束、权威新局入口开放、未来计划与其余配置保留、三会话撤销；测试3b7/PID221120不变。当前唯一汇总D盘 `artifacts/chat-formal-release-20261017/release-session-summary.json`，不得重放成功事务或再解维护。源码复核明确：“聊天必须关闭”仅由旧冻结历史渲染器注入，标准发布源码没有该断言；下一次不得再沿用旧关闭模板，也不因此新增部署门槛。本批精确历史适配不等于通用兼容能力。

> **2026-10-17 05:50历史终态**：正式70e1986c/PID242333/重启0已独立核准，最新两库/WAL与备份dca2183d完整证明通过，无旧库回写。05:50当前即时维护111→112解除；原D盘 `artifacts/formal-release-20261017/release-session-summary-retry2.json`（DED5A771）及失败历史保留，由上条最新发布取代，不再据其推定当前聊天或版本状态。

> **2026-10-17较早失败记录，已由上述重试取代**：70e第一次actual-seal在停服前拒绝，未停服/切换/回写旧库；当时正式cce8/PID184743，03:43:11结束旧即时维护109→110。旧D盘 `artifacts/formal-release-20261017/release-session-summary.json` 仍保留，不重跑原事务，也不能当当前版本。

> **2026-10-15实际终态**：正式应用19ea6cba42d3be6f42d8ef2d62dc5fa190ffc3e4/PID131988/重启0已独立HTTP/WS/DLL/静态/玩家日志核验，最新两库/WAL原proof持久通过；本次即时维护105→106结束，entryBlocked=false、v1 Open/围栏无。测试仍7c90/PID106958，没有测试部署。唯一C盘artifacts/formal-release-20261015/release-session-summary.json引用r4原始日志、独立与开服回执，不再部署成功环境或重解维护。
>
> 本次固定e2→19仅按整批授权退出一个已确认无Game/Match/命令/赛事的断线单人大厅，并保全完全同指纹的既有历史；没有消费/伪造v1许可或安装永久绕过。失败记录均保留，精确owned取消后才对账失败别名。受管临时脚本的实际执行位/自flock路径需在准备阶段核对，不只看bash-n；失败收尾可能消费删除incoming，复用先核存在与SHA，缺失时重新上传同包到独立路径不覆盖冲突。旧0e49程序清理但当前/前两版本及runtime快照保留。共享消费者覆盖原始错误码、普通大厅/readiness历史兼容仍是后续工具问题，不冒称已永久修复。

> **2026-10-14 最新测试终态**：测试应用7c90f4e/PID106958独立版本/静态/HTTP/WS核验通过；正式仍e2/PID88174/维护false，没有再部署正式。测试取证/负载收口见C盘transport-diagnostics-test/release-session-summary.json A5C94FA7；9终局+1离房3s迟到，不能把发布成功冒称性能已治愈。

> **2026-10-14 07:48实际终态**：两服应用e2cda3e5074a87558a2c695d08185ab2804ed24c；正式PID88174/重启0，独立HTTP/WS/DLL/静态/玩家日志通过，即时维护103→104结束，entryBlocked=false、v1 Open/围栏无。唯一汇总C盘artifacts/formal-release-20261014/release-session-summary.json引用原始发布/备份proof/独立验收/维护回执，不重复发布/解维护；下方cda/c4当前描述是历史。

本次共因并入四阶段、不另增审批：邀请按产品10分钟有效期而非过期原始总数；原生输入显式UTF-8/LF，中文配置/时间保留服务端原始表示，以完整快照SHA承接CAS，不跨Windows重序列化比字节；有界等待就绪，重复来源合并为真实屏障内唯一快照，不重复全堆扫描。最新备份proof/控制/独立核验不减少，不伪造许可，本次三旧房退休不转永久停止豁免。


> **2026-10-14当前**：本批仅测试服cda118d5已标准发布、独立核验并通过2/4/8轻量压力；正式仍c4f7499/PID30347/maintenance=false，未改正式业务或维护。单一回执C盘`artifacts/read-isolation-testrun-pressure-20261013/final-acceptance.json`（SHA780A621B），当前A2及总表已更新；本轮不触发正式发布或线上Bug关闭。以下10-13发布及旧状态仅历史，纯记录同步不重建/部署。
>
> **2026-10-13历史收口**：当时正式与测试应用均为`c4f7499ae0a5a50e45b37f0e075e3b60147da166`；正式即时维护CAS101→102已结束，独立开服及未开局房间入口验收通过。该次现场回执为`D:\GPT\Legion12\artifacts\deploy-authorized-20261013\deploy-closure.json`；其“本次未找到旧A2”只描述当时工作目录，不代表当前状态索引缺失。
>
> 本轮用户明确批准完整保留13条历史记录和7条具名旧孤儿日志、关闭1个未开局等待房间。仅本次固定旧0e49→目标c4f7499、包SHA735f0019、操作50fedc33d5f549c28bebcf780c43208f采用精确历史保留停止例外；没有消费或伪造v1 StopPermit，没有永久放宽标准门禁。最新快照SHA9a366cc0及两数据库/WAL原始证明通过，历史指纹不变，没有旧库回写。标准入口在监听前立即调用重启观察，失败现场保留后只恢复同一目标程序；实际应用和原消费者确认新进程/同owner/递增epoch，才精确取消本次围栏。旧10月6日发布记录完整另存，不能用陈旧deployment-info推断活跃版本。后续发布仍按当前标准工具及当批授权，不复用本次单次执行器。

## 部署标准：四步完成

### 已办结 · RULE-CAPACITY-1221

2026-12-22 已随 a7025e48 上线。正式服 228 条，版本 66，清单 17 条全部核对，剩余 0 条。以下为历史操作记录，后续部署无需重复执行。

- 按本节既有授权和部署流程上线扩容版本及相应卡效修复。切换时核验现有激活脚本的 `nginx -t`、`nginx -T` 与四条草稿路径。上线后先对 `rules.rulings` 做大于旧限的保存预检，校验 8 MiB 紧凑 UTF-8、10,000 条的新版约束和读取。预检用的合成内容不得写入。
- 只补录 [本次确认的裁定清单](l12/RULE-RULINGS-20261221.json)。01、02 已于 2026-12-21 独立公开，03 至 17 共 15 条已补（含同时阵亡、免死及多份持续加成裁定）。重新读取管理员接口的当前版本、草稿与公开快照，使用 PowerShell 7.4+ 在仓库根目录点入 `. ./scripts/New-L12RulingPlan20261221.ps1`，在内存执行 `$plan = New-L12RulingPlan20261221 -State $state`。遇到同题、同 ID 内容变化、缺失已公开项或版本冲突，保留现场并核对，禁止覆盖。不要输出令牌或草稿。
- 当 `Added` 大于零时，用 `ExpectedVersion` 和 `DraftValue` 预检并保存单份草稿。重新读取并逐项验证仅追加清单项、公开快照未变。若草稿已存在则跳过保存。仅向 `/api/admin/rule-items/publish-batch` 提交清单中的 `Items` 和复核后的 `rulingsVersion`，集合为空时跳过。禁止整库发布，禁止连带其他草稿。
- 回读管理员草稿、公开快照和匿名 `/api/content/rules.rulings`。核对 17 条问答、关联卡牌及来源，原有条目不变，额外待审内容不可见。再次生成清单应为零项，记录版本、差异与回执后勾销台账。213 → 228 是无并发变更时的参考数，不能代替逐项核对。

### public/ 非哈希资源的部署约束（2026-12-02 实测）

- 构建产物里 `public/` 下的固定路径资源（例如 `/assets/l12/trial-back.png`）**不能原地改内容**：部署脚本会把上一版 dist 资源并入新版以兼容旧页面，并校验「同路径必须同字节」。改了内容会在**切换之前**报「相同哈希资源路径出现不同内容」并中止（服务不受影响，但整批部署失败）。
- 想替换这类资源必须**换文件名**（例如 `trial-back-20261202.png`）并同步改引用，然后才能随包发布。
- 2026-12-02 实测：把两张卡背换成无损优化版（像素相同、字节不同）即触发该拒绝，已回退。

### 正式服部署的凭据与解除维护（2026-12-02 固化，不要再因同一原因停摆）

- **唯一入口**：`ops/windows/deploy-l12-production.ps1`。直接调用 `deploy-l12.ps1` 会被参数校验拒绝（要求 `DeploymentControlSessionToken` 仅经标准输入传输）。
- **凭据来源顺序**（两个脚本一致）：env `L12_DEPLOY_ADMIN_USERNAME` / `L12_DEPLOY_ADMIN_PASSWORD` → `-CredentialFile`（默认 `D:\GPT\Legion12\artifacts\deploy-credentials.json`，JSON 含 `username`+`password`，或已铸造的 64 位 `token`）。仓库内不得出现任何凭据，令牌从不回显。
- **令牌语义**：正式服**普通管理员会话令牌**（64 位小写十六进制）。`role=admin` 即具备 `ReleasesRead`/`ReleasesExecute`（部署）与 `AdminOperationsWrite`（解除维护）；不需要第二审批人，也不需要额外审批链。
- **解除维护**：`ops/windows/End-L12ImmediateMaintenance.ps1 [-DryRun]`，复用同一凭据；脚本自行读取 `expectedVersion`、带幂等键调用 `POST /api/admin/operations/server/maintenance/end`，并复核 `/health` 的 `maintenance=false`。
- **纪律**：需要管理员令牌时**先按上面的来源顺序取**，不要因为"我手上没有 token"而停下询问。只有三种来源都不存在（文件缺失且环境变量为空）才是真阻塞，此时只需报告"凭据文件不存在"，不要重新索要凭据内容。


**长期规则补充（2026-10-28，人类最新明确）：未开局房间与排位排队不阻止已授权部署。** 这两类仅等待/准备状态无需再等满1小时、无需逐房询问；记录真实非零计数，沿受控部署路径保全并退出在线等待状态，不删除房间历史、账号牌库、录像或统计，不伪造原生停服许可或零计数。已经实际开局的对局不适用这条等待状态规则，仍核真实活动；其他身份、模式、最新数据备份及恢复保护不减。此补充覆盖下方较早将所有pregame_rooms/queued_matchmaking一律作为阻断的旧记录。
**长期规则（2026-10-28，人类明确授权）：停止活动满1小时的好友房和沙盒不阻止部署。** 仅限好友房与沙盒，以权威最近有效游戏活动判断，达到3600秒即可纳入本批保全分类；连接存续或重复心跳本身不代表仍在进行游戏。准备与切换前复用既有两次核对，若出现更新的有效活动则重新计时；时间未知或模式无法确认的项不冒称符合。授权部署内如需放弃这些房间的在线续玩，走既有受控退出／保全路径，不再逐房询问；房间、指令、录像、历史和最新数据库/WAL备份证明必须保留，不伪造胜负、结算、StopPermit或零计数。原始活动计数与符合本规则的房间分别如实记录。不符合本条的真实活动、排位／休闲匹配／赛事，以及其他未解释的数据／部署风险仍按原标准处理。这不是平时自动关房、删库或改卡效的授权，也不触发本次立即部署。下方旧单次房间授权仅保留其历史范围，未来同类满1小时房间按本条长期规则执行。

2026-10-27具名活局退场并入原准备／切换，不新增通用旁路：用户明确批准结束当时一方断线的那一场137命令好友局，实际公开观战绑定match／房码哈希与断线状态；固定一次性执行器、维护owner及flock，仅允许该局对应unfinished/unrecorded各1，其他room／platform／双lease严格0。两次原生work_remaining的durability为null，必须如实保留，独立完整历史夹验和停服后137命令指纹承担证明，不冒称原生39查询或v1许可。正常stop、最新两库/WAL原始备份proof通过后切同一合格包，启动后房间／活动0；只放弃在线续玩，历史行和录像不改、不伪造胜负。该次完整回执见formal-release-20261027-0600/resumed-release-session-summary.json；已完成退场、TEST和两次各自维护不得重放。此授权不扩展至其他真实活局；复用时冻结当前PID、版本、schema与全部具名常量，不能沿用旧PID或不实“房间全零”文案。

2026-10-22现场修正并入既有阶段，不新增审批链：多份远端备份下载用同一SFTP批连接；scp的多个远端来源会逐项开SSH，可能触及既有连接限流，失败只续缺失项、不覆盖已核SHA副本。独立静态核验必须从包内dist-testrun与testrun-shared-files.txt生成测试可达资源集合，不能混入正式专属chunk；News沿既有share-page动态SEO，核同测试进程/路径与入口资源，不要求和index字节全同。原失败保留，只续失败的读回，不重新切包。完整Release、现场数据保护及主机信任规则均不减少。

2026-10-22标准入口落实既有停服契约：正式与测试正常/恢复路径复用实际stop helper，保留systemctl stop非零退出，并严格核inactive/dead/PID0/Result=success/ExecMainStatus=0；failed/timeout不再被“非active”冒充成功。原生排空拒绝的六字段有界合同JSON存入原日志及既有阻断记录，未知/含secret字段不回显。两行为套件实际通过（正式76合成场景、各13个stop helper反例及测试服隔离/恢复/容量边界）；不是旧d7真实停服已成功的证据。Windows原生tar夹具使用短D路径避免260字符展开失败，完整短工具PATH包含OpenSSH、旧powershell及rg，不在长回归后才发现缺工具；原失败记录保留。

2026-10-21现场补充：维护时间原生API使用UTC，而Windows JSON读取可自动显示本地偏移。冻结当前计划时将已捕获的aware时间转换为原生UTC表示再精确比较全部字段，不把同一时刻误判成变更；真正偏移、无时区和版本漂移仍拒绝。停止检查的真实JSON拒绝码必须持久保存，不能丢到空输出后笼统报历史变化。systemctl非active＋PID0并不证明inactive，failed/timeout仍拒绝。当前实例20秒及120秒均因应用关闭链等待而被强制结束；120秒配置不是修复证明，不得再靠无限增时、reset-failed或忽略关闭失败来放行，先本地修共享关闭链。

2026-10-13用户要求合并重复步骤、停止琐碎审批。本节是唯一执行标准；其他指南引用本节，下方日期记录只供查历史，不再形成第二套流程。应用版本、文档提交和实际发布回执分开记录；更新文档绝不触发部署。

2026-10-24执行复盘：普通代码同步止于本批受影响验证、提交、非强制推送及远端读回；自动出包、CI跨系统适配、恢复演练和存储整理独立排期，不得追加成同步或每次部署的前置条件。仍有效的同源证据复用，后台任务不阻塞其他已就绪工作；已经完成的部署／沙盒退出／维护解除不重复执行。实际发布仍须本节要求的完整候选验收，不能把“同步完成”或“构建正在跑”说成“可以发布”。

2026-11-06部署复盘固化：容量预检必须把“新运行快照＋发布包／解包临时空间＋安全余量”作为一次切换的总需求，不能只看当前目录大小。预检先枚举全部 `runtime-before-*.tar.gz` 及其 `.sha256`、`.proof.json`，按以下顺序分类：当前运行／待回滚所需、最近两组完整可校验快照、仍被失败标记或恢复证据引用的快照必须留在服务器；其余已完整校验且不再被任何活动版本、未决失败或恢复任务引用的快照，全部进入冷存转存候选，不限于“最旧一组”。每个候选先完整转存到已绑定的 E／云冷存，逐字节 SHA、大小、proof 和归档回执核对成功后，才允许移除服务器压缩包；服务器端 `.sha256`、`.proof.json`、清理回执和失败证据保留。转存失败、引用关系不明、校验不一致或容量仍不足时，发布在准备阶段停止，不等切换后才暴露。

同一复盘还固化启动竞态处理：停服许可消费、原子切换和 `systemctl start` 后，先对新提交执行本机健康接口的有界重试，再让排空消费者读取重启后的 owner／epoch／围栏；服务刚启动时的连接拒绝不得直接生成人工对账阻断。健康等待仍绑定提交、PID／服务状态和截止时间，超时或身份不匹配才按真实失败处理。在线 WebSocket／后台活动不改变这条顺序，只有真实对局、准入、待恢复、结算或命令继续阻塞。

### 无人值守定时部署（2026-12-18 复盘固化）

定时部署的目标是无人值守：常规批次不产生额外人工确认；平台自动审批仍拒绝时，最多汇总为 1 次申请。复盘证据在 `D:/GPT/Legion12/artifacts/prod-1218-0530/STATUS.md`，逐项修理台账见 `docs/DEPLOY-UNATTENDED-20261218.md`（UA-01 至 UA-08）。

固定顺序（不得在本地完整验证与冻结之前推送）：

1. **Preflight（只读，开维护前）**：`ops/windows/Invoke-L12ReleaseSession.ps1 -Phase Preflight -Base <正式服当前提交>` 检查 before-build 容量预算与推送状态；不改维护、不建会话。无论是否缺空间，均先按下方规则完成例行转存并复测容量。仍不足不得开启维护。
2. **Prepare（可提前，无需先推送）**：`-Phase Prepare -Base <基线> -ProductionAuthorized` 对已提交的本地候选完成完整 Release 验证与服务器 dry-run（未推送时传 `-LocalCandidate` 给 dry-run，票据记录 `published=false`）。定时部署应在维护窗口之前完成 Prepare。
3. **冻结并只推送一次**：整批授权只推送一次冻结候选（`origin/main` 等于候选提交）。验证完成前不得推送；推送后不得继续改代码再推送。平台自动审批拒绝时，只提交**一次**汇总申请，写明整批目标、提交区间与文件范围，不按单个提交反复申请；先引用既有整批授权与 `AGENTS.md` 的长期推送授权，不把自动审批失败转嫁为用户补批。
4. **维护窗口只做 Publish**：`-Phase Publish -Base <基线> -ProductionAuthorized` 消费已冻结候选；窗口内不做新的开发或修复。窗口内仍出现必须修复的问题时，保持原版本与现场，回到本地修复并重新完整验证与冻结后再决定。
5. **验收与开放**：按原四步程序核验公网入口、WebSocket、双维护关闭与准入开放；随后按规则退役旧快照。
6. **看门狗**由独立的 Windows 任务运行。先用 `Register-L12DeploymentWatchdogTask.ps1 -PlanPath <计划>` 预览。只有加 `-Apply` 才注册，注销需同时传 `-Remove -Apply` 并提供原计划。先验证当前用户的 S4U 任务能访问本机文件、SSH 密钥和 HTTPS。仅在登录期间运行可指定 `-InteractiveOnly`。默认每 5 分钟检查一次，任务绑定计划文件 SHA-256，变更后旧任务拒绝执行。不要覆盖同名任务。
7. **恢复条件**见 [无人值守台账](DEPLOY-UNATTENDED-20261218.md)。缺省只记录告警。须在本批授权内使用 `-Recover`，计划须有布尔真值和授权引用。旧版在核实维护归属及零对局后按版本开放。新版仅经持有本次票据的 Resume 完成公网入口和 WebSocket 核验后开放。服务不可达、锁占用、存在阻断、版本不符或凭据无效时保留现场，不自动启动服务或切换版本。

### 正式服快照例行转存与退役

- 保留：最近 `L12_RUNTIME_BACKUP_KEEP_GROUPS`（2—20，默认 2）组完整可校验快照、当前快照、`PINNED`（含 `<archive>.pinned`/`.PINNED`）及被失败/恢复回执（`runtimeBackup=`）引用的快照；未知、不完整、链接文件一律保留。
- 2026-12-31 用户明确将全部符合规则的正式服 runtime 旧快照纳入例行工作。维护前、验收开服后各清点一次，容量充足也处理，不限一组，无须逐组或逐批追加授权。测试服仍按独立策略轮转。不得扩大到活库、其他历史数据、删除 NAS 副本或取消固定。
- 使用 `ops/windows/Invoke-L12RuntimeBackupColdCopy.ps1 -Mode Reclaim -AllEligible` 只读预览，核对最新清单、实际保留组数与恢复点。使用同一参数追加 `-Apply` 才执行。只使用 active-policy.json 指定的 NAS。每组经 D 盘暂存，校验可读性、三件套摘要及 NAS 固定清单，锁内重读候选和保护、复算摘要后，仅移除服务器上已核验的压缩本体和当次冗余暂存。保留校验、证明、冷存及退役回执。逐组确认，结束后重读清单、回执和容量。
- 若发现新固定、验证失败、回执不确定或锁占用，保留未确认原件，核实后重新预览剩余组。已标记但仍在服务器的压缩包须先对账，不得直接删除。不得为转存延迟开服。回退及部署切换期间不并行执行。
- 旧入口 `Prepare -ReclaimGroups` 仅应对缺口，`Publish -PruneRuntimeBackups` 只识别已有冷存证明且有短时限制。两者均不能替代例行全量转存。独立工具的 `-MaxGroups` 仅用于显式分批，不能和 `-AllEligible` 混用。

### 整批授权，不逐项再问

用户已明确授权本批完整部署时，正常的准备、受管工具修正、校验、上传、切换、经现场证实安全的有限重试和同候选／最新数据恢复，均在原授权内推进；用户同时要求成功后解除维护的，解除当前维护也一并执行。不得因参数、工具超时、回执文件名、内部阶段或同类历史记录数量变化重新索要授权。工具每次执行仍有界并留恢复余量，但工具预算不是人工授权到期时间；用户真正指定的发布／开服截止必须遵守。

询问前先在现有台账／交接查人类最新的匹配授权，核对象、数据范围及风险是否实质变化；同边界批准直接沿用，不因脚本、路径或日期不同再问。若工具审批误认缺少权限，先提供原授权与精确范围，不把内部审批失败反复转嫁为用户补批。真正新增边界仍按下一段一次汇总决定，禁止绕过审批或将单次例外扩大为通用豁免。

只在实际超出原范围时询问：例如服务器／身份信任边界改变，未授权的删除或覆盖玩家数据、重装、扩权、采购，以及取证后仍无法解释且影响数据安全的新风险。先汇总完整事实和选项，一次提出必要决定；不把正常技术选择转交用户。既有明确批准的实例／指纹／原密钥绑定不反复确认，不将例外伪称为已完成独立身份核验。

2026-10-13用户针对部署资源重复计量修正明确“永久批准部署过程中的这个权限要求，不要重复询问”：已存在且大小／SHA完全相同的资源不再次计作新增，缺失目标仍逐路径计逻辑字节；冲突、链接、路径逃逸、四项预算上限及包与提交绑定全部保持。此类同边界计算修正由Main实现、补冷热／坏内容回归并验包后推进，不重复请求同类授权；不能把它扩大为预算上限增加、删除保护或任意门禁绕过。

### 四个阶段

#### DEP-1217　联合发布入口（PowerShell 7.4 及以上）

在干净的 main 候选上运行 `ops/windows/Invoke-L12ReleaseSession.ps1`，基线为本次发布前正式服实际运行的完整提交。Plan 只读本地。其余阶段只在用户授权的正式发布批次内带 `-ProductionAuthorized` 执行。部署授权不跨批次。合规旧快照按上文长期规则独立转存。原有入口继续兼容。

| 阶段 | 使用方式及核对 |
|---|---|
| Plan | `-Phase Plan -Base $base` 读取从基线到 HEAD 的所有变化。文档和测试无需发布。工具及日志独立复核。纯前端进入下方静态兼容核对，只有确认需要完整发布时才显式传 `-RequireFull`。持久化、后端和混合变更保留完整门禁。 |
| Prepare | 提前执行 `-Phase Prepare -Base $base -ProductionAuthorized`。先只读检查系统盘最低预留，再完成验证、玩家日志、出包和正式环境演练。服务器只保留约一个运行压缩包的额外空间，展开目录仍清理。此时不开放切换权限、不改维护。服务端缓存缺失时使用 `-RefreshCandidate` 重新演练。 |
| Publish | 到授权窗口执行 `-Phase Publish -Base $base -ProductionAuthorized`。核对远端、应用基线、候选包、活动和维护归属。开启或接管即时维护前再次核算系统盘。同包无需重传，服务端仍重新解包、验摘要、核活动、申请停服许可、证明最新快照并验证程序。存在真实对局时先保留候选，按原有活动分类约束处理。 |
| Resume | 中断后只运行 `-Phase Resume -Base $base -ProductionAuthorized` 做状态核对。已切换时验证公网入口和匿名协议，仅在版本与本批回执一致时结束即时维护。不会再次调用切换。若留在旧版，先核对部署锁、阻塞标记、程序和维护归属，确认恢复后可重新演练。回执缺失、版本变化或不能确认开放时按本页恢复流程处理，不凭猜测重复调用。 |

若操作人已手动开启即时维护排空，并明确指定本次发布接续且成功后立即开放，Prepare 和 Publish 都传入同一参数 `-AdoptImmediateVersion <实测配置版本>`。计划维护必须关闭，确认即时维护生效、准入已阻断、活动对局为零，配置版本与预演回执一致。发布不会重复开启维护。验证新版公网入口和 WebSocket 后立即结束该版本的维护，不等预计时长。切换未完成时保留手动维护，先核实现场。Resume 依据原回执核验，不重发切换。默认不接管其他维护。不得凭预计结束时间或上次的版本号推断归属。

### 需要业务验收的发布

若本次明确要求等待业务验收，接管既有维护时在 Publish 加入 `-HoldForAcceptance`。发布会话在切换前把这项选择和随机会话编号写入 `owned.json`。客户端退出、探针失败或看门狗接手后仍需同一份验收结果。普通发布维持既有流程。

由执行实际业务检查的程序在同一会话目录生成 `business-acceptance.json`。从 `owned.json` 原样传递 `base`、`commit`、`manifest`、整数 `version`、`maintenanceStartedAt` 和 `acceptanceId`，追加布尔 `passed` 和非空的 `checks` 数组。每项提供非空 `name` 和布尔 `passed`，全部通过后才可开放。文件使用 UTF-8，最多 64 KiB。先写临时文件再原子放置，验收原始证据单独留存，禁止从技术探针状态推填业务结果。

Resume 会比对当前版本、即时维护起点与本批身份、分项结果及文件摘要。缺失、失败、换手或最终检查时变化均保持维护。若切季引起配置进位，须按维护交接规程复核完整配置历史，不能用旧版本回执开放。旧手动维护没有验收约定时保留现场，禁止补写通过值或再次切换。

季前离线验证可在独立 PowerShell 进程执行 `pwsh -NoProfile -File ops/qa/Test-L12SeasonRehearsal.ps1`。它使用合成平台库，覆盖 11032 场历史、两阶段各一次七分钟模拟超时与重新领取，最终重开核实唯一归档。线上验收仍须核对实际赛季、奖励、禁限、新卡准入及存量页面。

独立核验入口为 `python -B scripts/l12_season_review.py --previous <原季> --target <目标季> --scheduled <带时区的预约时间> --generation <预约代次> --max-age-seconds <采样时效>`。参数取自事前计划。由授权观察端通过标准输入传入含 `observedAt` 与 `catalog` 的单个 JSON，分别为带时区的读取时间和 `GET /api/admin/seasons` 结果。不要保存完整管理响应。只有新鲜观测与计划、当前季、完成时间、唯一归档一致时返回成功。此结果只用于赛季交接分项。观察端故障、数据过期、错代次、缺归档或仍在执行均不能当作通过。

成功的发布须同时满足计划和即时维护关闭、准入开放及健康 ok。既有计划维护由其所有者处理。新入口保留按基线与目标绑定的 `events.jsonl`、候选摘要和执行记录。解除后复用同一次运维登录，重新 GET 配置、健康、排空、活动和公开准入，逐一核对配置版本、应用版本、两种维护及准入。不以写入响应代替上述读回。核验失败不写开放事件，先用 Resume 检查，禁止重发切换。

执行 `python -B ops/qa/release_trends.py` 读取会话时间线，也可指定既有正式服回执目录。服务端开始时间到首次确认开放为维护观察区间，包括手动提前排空。`beforeCutoverSeconds` 是切换前等待，`cutoverSeconds` 是开始切换至切换命令返回，`switchToPublicSeconds` 和 `publicToOpenSeconds` 分别记录公网核验和后续确认阶段。这些时间不能代表进程停止时长。中断、恢复旧版和正常开放分列。旧事件缺少起点时只给 `observedSeconds`，不拿首次采样或预计时间补齐。已保存手动维护起点的旧批次可以传入该批 `summary.json`，仅当基线、目标、所属维护版本、会话目录及最终事件均吻合时使用该起点。

**系统盘空间不足时**，在同一个会话的 `events.jsonl` 查看 `system-capacity`，也可用上面的趋势命令读取 `lastCapacityCheck`。`shortfall` 表示有缺口，`unavailable` 表示本次没有可信读数，`observed` 仅表示此次测量未发现缺口。以本次检查为准。旧会话没有该字段时没有实时证据。

- `before-build` 在完整构建前读取正式服系统盘可用字节。先保留 10 GiB 底线和 256 MiB 暂存。有运行目录及已有快照时，另按最大单份压缩包加 20% 预留，余数向下取整。此时未知新包大小，空间达到下限仍须走原上传预检。
- `before-hold` 复用同一次 SSH 候选包摘要校验连接，重新读取磁盘、备份大小及本次卡图缓存。已上传的运行包已体现在可用量中，服务端仍会检查等于包大小的额外余量。若缺卡图，比较上传前所需的整包空间及上传后净增长加运行包余量，取较大值。原上传、解包、锁内复检、最新数据备份和停服许可保持不变。
- `deficitBytes` 是这次下限与可用量的差额。异常或不足时保留原维护状态和已预演候选。处理容量原因后重试原阶段。若已经开始切换，则继续按 Resume 规则处理。只读统计 `archiveCount`、`archiveBytes`、`sidecarSets`、`pinnedMarkers` 和 `partialFiles`。三件套齐全仅表示文件存在，不能据此认定归档完整、可恢复或可删除。仍须核对在用、回退和故障引用。

系统盘预算预警见 `nextSystemBudget`。按下一次全新上传同等运行包、卡图已缓存估算。设 P 为上一份运行包字节数，S 为历史与本次较大快照加 20% 预算。

- 上传之前，服务端首道检查需要 10 GiB + 256 MiB + S + P，记为 `beforeUploadRequiredBytes`。上传后包已占用 P，锁内再次要求保留 P 大小的余量。因此从上传前算，`requiredBytes` 为 10 GiB + 256 MiB + S + 2P。只上传一份，Publish 复用时不再叠加。实际 `before-hold` 使用上传后的现场读数。
- `deficitBytes` 使用绑定的发布后可用空间计算。缺少读回时，保守地从上次锁内可用量减去本次快照，不预计旧包清理收益。外置备份、证据不足、自动删除开启或预算公式不匹配时不估算。新卡图、解包和增量写入等仍按现场复核。预警不授权发布或回收数据。

数据库和 WAL 快检及快照内容核对全部结束后，最终数据库与备份的两路全量 SHA-256 并行复读。两路共用原有硬时限，按既有顺序记录阶段。核对两路前后文件身份、字节数及修改时间，任一路失败或其间文件被替换均拒绝切换。仍保留独立归档完整性检查。

- 验证默认串行。独占构建机有足够余量时，Prepare 可加 `-ParallelQualification`。规则与平台使用不同进程、临时目录和 MSBuild 输出，套件内部仍然串行。两份成功回执齐全后才能组包。共享构建机有其他任务时保留串行。
- 备份保持 gzip 兼容与完整校验。默认压缩不变，预演选项 `-SnapshotCodec fast` 使用 gzip 一级，`parallel` 要求现场已有 pigz。正式切换沿用已演练选项。按实际可用空间和上次快照估计复核预算，拒绝突破保留底线。任何性能结论须先在同源、相同负载下验证。
- `ops/windows/Invoke-L12ReleaseStorage.ps1 -Mode Inventory` 只读检查已在 D 盘隔离的归档组。使用 `-SourceDirectory` 指定目录，`-ProtectedNames` 列出所有在用、回退及失败绑定。保护清单未对账前不安排转存。以活动 NAS 策略保留至少两组，额外保护固定项。PrepareCold 加 `-SelectedArchive` 仅在 D 盘准备选定三件套和禁止删除源的策略。实际 NAS 拷贝与复核继续使用现有 NAS 管线，未核清的组原处保留。保留边界同秒的所有有效组一起保留，时间不合法、证明字段错误或不完整的组不得入选。每组 `groupBytes` 是归档、摘要和证明文件的总字节数。`groupSha256` 绑定三份文件的 SHA-256。副本必须与所选组同名、同总字节、同组三件套摘要，才能生成禁止退役源的计划。D 盘要容纳离线来源和一组三件套暂存，NAS 成功副本另计。单独转存不释放服务器空间。
- `-Mode Trial` 要求独立的离线 `-PreviewDirectory`、`-SourceDirectory` 和带时区 `-Cutoff`。先按块预复制，在最终副本上重扫全部字节，重建到新目录并对照文件集合、摘要及 SQLite 快检。历史分层仅输出按 match_id 关联的热冷查询副本。未知、异常及未结束记录留热。它不迁移权威数据、索引、权限或回放依赖。产物含离线源数据，须按源数据权限保管。尚未接入线上读写或取代全量备份。

正式验收必须遵守人类当批的数据边界。2026-10-21明确要求不产生影响业务统计的测试数据：只核身份、包/备份、服务/协议/静态及不会写业务统计的读取；不创建合成账号、房间/对局、赛果、教学进度、浏览或统计事件，不以事后删除或回滚统计代替隔离。部署会话和必要运维记录不冒玩家数据；需实际写入的操作验收与压力负载放测试服。先正式后测试的授权按该顺序执行，正式成功核验后才结束当前维护，未来计划保留。

前端有改动时，先在当前源码完成低成本的性能架构链、完整UI契约链及类型/相关原生界面检查，再冻结候选进入耗时完整Release。不能只验359项汇总合同或聚焦组件，就把其余前端门禁留到后端长回归之后才第一次执行；2026-10-20画廊初始化Promise.all从3扩到5的拦截已据此收口。隔离构建仍保留原性能守卫，用于验证实际打包副本，不能调高预算或删除断言。现有 Release 支持同提交成功包的缓存，以及规则和平台成功阶段在所有绑定及原始回执一致时的复用；不得手填manifest或把旧TRX冒作新执行。如需跨提交复用已通过后端阶段，须另建精确输入/版本/原始证据绑定且对抗验收的续办入口，当前未提供该能力。

热修先区分静态前端和后端事务。用户明确要求不停服时，可由前端兼容解决的读取错误不得默认开启维护或走后端全包切换；复用未变后端证据，完成受影响前端合同/类型/构建后，只新增内容哈希资源、原子替换入口，保留全部旧资源。不要求排空正在进行的对局，不操作数据库、维护、后台进程或服务链接。真实详情点击是必验消费者，目录摘要正常不能代替详情正常。

兼容选源须对照已接受最终实现与其依赖，不因旧后台兼容就退回中间视觉；合并回既有生命周期，保留自动滚动等原有交互并实测受影响动态行为，而非只看截图。动态验证须包含真实App入口的全局样式与相关设置各档；只有组件夹具通过不能排除应用级规则误伤，2026-10-21已实际重现并修正对局动画off压制站点滚动/hover。同轮纠正408中间版并保留原牌库初始化合同；均并入原准备/验证，不另起审批链。

2026-10-19首次静态热修已实际验证：分享页后端永久缓存模板，单换index不能覆盖首页/资讯；可在既有4分享location精确映射已核对的旧/新入口引用，保留动态SEO，验证HTML/压缩/条件缓存，配置测试后仅平滑reload。逐文件哈希同时落在当前release和共享池，持部署锁/身份/CAS并保留原入口，验证同一连接跨reload不断。此具名映射只服务该次旧模板，下一标准activate替换它；清理其目标资源前先退出映射。独立记前端SHA和未变后端SHA，不伪称整个应用版本已切换。

2026-10-21静态续更补充：已有具名映射时，把旧模板→旧前端与旧前端→新前端合成一份精确映射，原四include替换而非叠加重复代理header；保留原snippet和HTML用于owned-CAS回滚。新增不可变资产以无覆盖晋升，竞争只接受同字节；入口/config保持原SHA比较。执行器超时信号须转受控异常，给回滚独立宽限并防重复信号，不能以默认TERM跳过finally/失败证明。纯读取验收旧HTML用原始字节，不让通用read_text规范换行而误判非资源变化；验收助手失败仅续办只读，不重发已完成热修。维护当前实际状态原样保持，不要求必须false或强行改配置。

准备阶段承接本轮重复问题的统一修正：冻结执行器前核齐其全部会话/负载/收集助手与Windows OpenSSH（ssh/ssh-keygen/scp），不要切换后才发现本地缺依赖。Windows传远端源码使用显式UTF-8无BOM/LF且不追加CRLF的原生stdin写入，先以只读实际命令检查，不用PowerShell管道的隐式文本结尾。Bundled Git SSH仅DNS前失败时可在原授权内限定该次core.sshCommand为系统OpenSSH并精确读回，不改全局配置或信任。已成功测试切换/核验后，本地助手失败只续办未开始的测量/清理，不重部署成功环境。后台同源结果的本轮复用限2291→7c90两具名前端验证脚本差异和完整SHA证据，不提供通用跳过门禁；原失败与实际执行提交必须明示。

Windows子进程预检使用本次进程的有界工具PATH，不能在17KB继承PATH上反复追加；CMD会丢弃过长PATH，PowerShell能找到node并不证明npm内层也能找到。先以真实CMD子进程验证node与npm，并明确同时包含实际Node、npm、PowerShell、Git和System32目录；不改系统全局环境，也不因本地记录校验失败重新部署已成功环境。

标准入口还显式要求旧名powershell，故短PATH同时纳入System32/WindowsPowerShell/v1.0，不只放pwsh。若旧服原生readiness因5秒query_budget未完成，绝不能把缺失计数补0或把verified改真；可在本次同维护/owner/epoch内先以固定同源SQL完整只读检查12表结构/14计数及已分类历史作预热，随后原生seal仍必须39查询/verified=true/none且双观测、历史revision与严格0租约一致。10月19日实链已证明这条最小路径；仍超时就保留失败，不启用未批准的失败放行。此项并入原准备阶段，不新增审批链或重跑已通过Release。派生模板必须实际完整渲染并Bash语法核验，不能只编译helper；本地后补层各自冻结SHA，实际已完成切换以持久JSON/现场为准，不以包装显示null重放。

**2026-11-07部署前耐久性收口（永久流程）**：seal 前不再直接把历史耐久性计数当作“部署阻碍”反复重试。标准入口按固定顺序执行一次同源只读预热，然后执行一次受部署 owner/epoch 绑定的非活跃残项收口：

1. 先重放现有可靠 outbox（排位结算、响应设置、赛事赛果），只允许原有幂等消费者处理；成功、已应用或有完整终态证明的条目写入收口审计，不能直接补零或删除。
2. 对 `unfinished_matches`、`journal_orphans` 等历史残项，按当前房间/运行态、最后权威活动、父对局/回放引用和完整指纹分类。没有活跃房间、没有运行态、没有待结算/待命令且证据完整的条目，进入保全后的历史归档分类；保留原记录和回放，不伪造结束、胜负或统计。缺任一条件的条目进入 `unknown`，不得自动放行。
3. 收口后重新执行完整 39 项只读 readiness，并要求双次结果、平台 revision 不变、所有 lease 为 0。只有真实活跃对局／准入、未知持久化状态、重放失败或收口后仍存在未解释 blocker 才阻止部署。

本流程不得把历史行改写成“已结束”、把孤儿计数填 0、删除业务数据或绕过 `verified=true`。收口失败只产生一份带精确指纹的阻塞回执，下一次部署直接复用该回执并从收口步骤继续，不再重新经历容量、query_budget 或同一历史记录的重复询问。

远端工具哈希按标准安装器实际生成的字节绑定，不混用Windows源码原字节和LF归一化字节：可执行排空消费者经既有`sed`去CR后核精确LF哈希；由Python调用且原样安装的备份校验器核源码原字节。两种表示均保留源码SHA及精确转换证明，专项保护安装合同，不能见到差异就降低哈希校验或改服务器未知文件。2026-10-19首次准备已在停服前据此拒绝，确认两服原进程/版本未变后，只重做准备；旧失败保留，同一已验包与成功预演不重跑。

PowerShell验收脚本以其异常/完成结果判断成败；`LASTEXITCODE`只代表最后一次原生命令，故障矩阵最后一个预期失败夹具可能留下非零值。不要把该陈旧值当整个PowerShell套件失败，再重复实际已通过的全部用例；原外层错误保留，用脚本真实完成标记、断言及对应日志对账。原生命令仍必须核自己的实际退出码，不能混用这两层语义。

| 阶段 | 合并完成的工作 | 完成依据 |
| --- | --- | --- |
| 1. 准备（维护切换前） | 冻结已授权应用候选，核Git及完整Release／同包证据；一次汇总SSH身份、两服版本、容量／权限、全模式活动与待处理元数据、历史分类和已有回执。提前验证真实启动命令、可执行位、POSIX路径、配置输入是否被消费、重入／失败恢复及解除维护流程；问题先修正并做相称专项。 | 一份准备结果：可执行，或一次列清剩余阻碍；不得以模拟测试或源码审查代替整条工具链预演。 |
| 2. 切换 | 只有用户选了两服时才先测试、再正式；已成功的环境不重复部署。保持封新局，在部署锁内对易变化的版本／锁／当前对局及待恢复、待结算、待命令、lease做最后核对；使用真实排空许可，正常停服，验证最新DB／非空WAL／镜像与备份原始proof，再原子切换已验收包。 | 当前候选和最新数据保护均通过，服务启动；失败保留现场，不盲目再发切换。 |
| 3. 独立核验 | 一次验收会话合并本机／公网HTTP、服务／PID、WS、提交／静态资源／玩家更新日志、控制面／围栏及当批关键功能。进程已启动不代表HTTP就绪：先在同一PID／提交／DLL绑定下有界等待健康入口，仅重试明确的连接拒绝；跳转、身份漂移、鉴权或数据错误立即失败。就绪后才执行一次认证，不用固定睡眠或重复登录掩盖启动竞态。 | 实际线上证据与已验收包一致；发布工具返回成功不是独立核验。 |
| 4. 收口 | 已授权成功开服时立即结束当前维护，不等无必要的约定最晚时刻；持锁CAS保留未来计划及其他配置，一并核入口／围栏／版本，撤销本次专用会话。保存一个发布汇总，引用原始日志／备份proof／独立验收，更新唯一状态索引；只关闭满足原场景、具名回归、线上版本和终态读回条件的Bug。 | 已上线／已开放／保留维护或失败状态明确，不把记录提交当成新应用版本。 |

**玩家更新日志（LOG-10）**　按实际线上基线核对整个发布区间的源码覆盖，逐条确认玩家能看到的功能、卡名和结果。维护操作、工程实现、存储、诊断和测试数据只登记为内部变更。测试服和正式服的玩家日志只描述《十二军团》中的实际变化。标题、分组和正文均不得出现参考产品的名称、简称、别名或可识别的对标描述。不要在公开仓库列出参考产品清单。发布前逐条复核候选注入的全部可见内容，上线后打开更新日志与审核稿逐项核对。禁词检查不能代替人工复核。侧栏按账本日期倒序展示最近 10 份。同日多次发布合并为一份，同一分类下相同结果只出现一次。没有玩家更新的日期不计数。第 11 份及更早记录保留在项目中。对照候选注入的日期、最新和末份内容，回退时只显示回退版本已有的记录。不得追加旧版手写日志或转发为资讯。

**开放复核（OPS-OPEN-1214）**　执行获批的开放操作时，使用 `ops/windows/End-L12ImmediateMaintenance.ps1`。即时维护取运营响应顶层 `immediateMaintenance.enabled`，计划维护取 `config.maintenance.enabled`。公开策略的 `maintenance.enabled` 合并了两者。两项同时开启时按版本先结束即时维护，再关闭计划维护。即使无需写入也必须复核两项均关闭、健康为 ok、公开策略未拦截。若回读不符，核对当前版本与开关，保留回执，勿重新部署应用。回归见 `scripts/test-l12-maintenance-open.ps1`。

### 哪些复用，哪些必须现场重核

- **临时包的消费语义在同一准备阶段闭合**：标准`dry-run`也会在退出清理incoming；受控单次工具只接受固定deploy元组，不支持通用self-test。优先一次上传，由实际事务自身的切换前校验承接，避免另跑dry-run再假定包仍存在；确已dry-run时，只在确认未停服／未切换后补同SHA并读回，不能据缺包重跑不确定切换。临时Python消费者必须与其原生`-x`合同一致设可执行权限；先核精确文件哈希、真实入口拒绝非授权模式及原生flock，不能为“自检”放宽固定元组。这些在原准备步骤合并解决，不新增审批、第二套发布或产品Release。
- **启动后台任务不是新对局**：Draining按设计允许Activity。标准消费者在observe-restart及cancel-open前，对同进程/owner/epoch/commit/围栏且严格0 admission的正Activity最多等60秒；任一身份或安全状态漂移立即拒绝，必须实际等到0，开放POST仍最多一次。超时沿既有失败码，不把短暂任务占用误当版本错误，也不吞鉴权/协议错误。此为本地工具修正，34反例已过，不以修正文档宣称远端工具已安装。
- **原proof先落盘，再切换**：标准入口将停服校验器实际stdout独占写入本次`${runtime_backup}.proof.json`，保留原字节/换行并fsync文件与Linux父目录，原完整合同及310秒不变；失败同样留存并在现场记录指向原文件。原内联metadata合同继续保留。新包已启动后不应再为缺失证明重建“原发布前”事实：只能保留原失败并新建最新停服快照，明确恢复时点后前滚，不能旧库回写。
- **容量不重复计量**：外置盘原4GiB是本次单份新快照上限，不是所有历史备份的目录总量；已有文件已反映在当前available中。只恢复同候选且不上传/解包时，本次release/card增量为0，仍需4GiB快照＋8GiB余量、单份硬限/完整性及系统盘10GiB守卫，不删旧备份凑空间。普通发布的上传/解包预算仍原样执行，不把本次恢复口径扩为全局豁免。

- **复用**：提交、源码、包和验证器没有变化且哈希绑定仍有效的完整门禁、同包专项、包预检及工具审查。只重验修改或实际失败影响的部分；纯文档同步不重跑应用Release、不重新构建或部署。测试服已验收同包时，不再为正式部署重复测试服切换。
- **必要的边界核对保留**：上传前的本地包与上传后的远端字节校验、切换前的易变现场状态、停服后的最新数据库／备份证明、启动后的独立线上核验，目的与时点不同，不能相互替代。它们由上述四阶段内部完成，不另拆手工清单或审批。
- **先诊断，再重试**：确定尚未停服／切换时，在原授权内修正常规准备问题并继续；SSH返回不确定、已有partial或新服务曾启动时，先查现场和最新数据，不能自动重复事务。新服务启动后的恢复保护最新数据，不回写旧DB、不自动撤销F2。重大新风险才集中询问。
- **拒绝原因一次留清**：准备阶段核对全部合法控制面拒绝分支；实际seal返回后、校验前持久保存白名单原因码/阶段/身份匹配布尔/严格lease与readiness汇总，不记录令牌、许可内容或玩家载荷。不能假定所有409都是历史durability_not_clear；合法的其他拒绝仍须拒绝，留证器不授予停服许可。10月17日重试已真实接入并查明唯一pending_invitations=1，原首次未落盘字段仍如实未知。过期邀请仅按真实10分钟语义、同进程/持续维护/零admission时间上界证明；本次具名一次兼容仍要求双真实seal、全部其他room为0、完整历史及平台revision前后夹验，不把durability=null当clear或转永久豁免。后续产品层应修正过期项移除，不再盲试同一拒绝。
- **读取真实证明，不假设不存在的文件**：本次标准脚本把校验器实际stdout原值持久化在deployment-info唯一内联行，并非独立.proof.json。独立核验按实际合同读取，原字节下载SHA须与远端一致，记录整文件/原物理行/原JSON payload SHA，保留实际备份流式SHA、两库/WAL/零mutation/8阶段及提交/进程断言。不得重序列化后冒充原字节、补造证明或因解析兼容重新部署；原失败保留，仅续办未完成的只读验收和开服。
- **历史不是当前活动**：在线人数、WS连接、未开局大厅房间、时区或维护时长不作为停服阻碍；真正运行中对局及未完成恢复／结算／命令仍阻止切换。先完整检查schema、引用和历史来源；已确认无当前业务关联且原样保留的同类历史事实，在现有保全授权内更新精确指纹，不按每新增几条重新审批。未知或损坏事实不可悄悄忽略，也不得删除历史、伪造v1许可或永久放宽标准门禁；工具不兼容时先做受控兼容验收。
- **一个汇总，不层层造文件**：直接引用标准工具已有日志和原始proof；失败记录不可覆盖，重试留原记录并新增尝试，但不为每次GET、哈希读回或审查创建一套新的批准任务。HANDOFF／台账／候选总表简短引用唯一状态与发布回执，不各写互相冲突的“当前候选”。协作者已发布时，接入其回执和记录，不为完成Main旧计划再次发布或改变维护。

### 固定入口与历史授权绑定

2026-10-19 用户明确批准“本次空大厅退出及替代核对”，并补充“未来同样情况也长期批准”。已确认没有 Game、没有实际进行对局的未开局大厅，可在本批发布中放弃其续用，不再为同类大厅数量或会暂停进程的旧 CLR 检查器重复询问。以同进程／owner／epoch／维护与围栏下两次真实 v1 readiness 观测承接：完整 blocker 字段集合不变，未开局项按当批实际数量固定，所有其他 blocker 和 admission/activity 租约必须为严格整数0；平台待命令0、revision夹住中间只读历史核对，停服后及启动后再核历史。必须保留最新两库／WAL、原始备份proof和全部历史，不伪造 v1 StopPermit，不把 Draining 或 readiness 拒绝表述为 sealed。真实对局、未知持久化风险、身份／围栏漂移或任何未解释的变化仍拒绝发布。该授权不含删除记录、旧库回写、重装或扩大服务器权限。

聊天开放的正式接线使用已有 `L12_CHAT_ENABLED=true`，不要把“包内有聊天代码”当成“线上已开启”。本次用户已明确开放，标准准备阶段在同一部署锁内独占创建 `/etc/legion12-chat.env`（0600，仅该变量）及正式服务的 `zzzzzz-chat.conf`，内容分别来自 `ops/server/legion12-chat.env.example` 和 `legion12-chat-enabled.conf`；有同名未知文件则停止，不覆盖。保留原 `/etc/legion12-test.env` 全部内容，通过最后的附加EnvironmentFile提供明确开关，daemon-reload不单独重启。与已验候选同一次切换启动，独立核新进程开关及认证WS的chatV1协商、主页消息入口和四个无可见文字的按钮；没有实际成功证据前仍记未开启。聊天配置不改变其他开关、测试服或未来维护计划。

正式部署推荐入口是 `ops/windows/deploy-l12-production.ps1`（一条命令跑完：登录取管理员会话令牌 → 以 SecureString 经标准输入交给 `deploy-l12.ps1` → 其余参数原样透传）；凭据只从环境变量 `L12_DEPLOY_ADMIN_USERNAME`/`L12_DEPLOY_ADMIN_PASSWORD` 或 `-CredentialFile` 指向的本地文件读取，**凭据文件不得进入仓库**，令牌任何片段都不会回显；`-DryRun` 不取令牌、不接触正式服，可直接用于干跑。

正式使用 `ops/windows/deploy-l12.ps1`，服务 `legion12-test.service`／8083／`/opt/legion12-runtime`；测试使用 `ops/windows/deploy-l12-testrun.ps1`，服务 `legion12-testrun.service`／8084／独立runtime／`/testrun/`。`-ValidateArtifactOnly`为本地验包，`-DryRun`可能上传；不能以名称test误认环境。目录参数、哈希／归档／链接拒绝和容量保护保持，具体命令见下文及[测试服参数](DEPLOY-TESTRUN.md)。不在服务器拉源码或构建，不使用旧日期单次执行器；既有工具不符合本标准的，在原任务授权范围内先修正验收，本文不冒称脚本已经全部改好。

2026-10-13已批准的访问绑定为服务商85751／154.201.80.91／ser550468033481、隔离指纹 `SHA256:RUD26iAbAoApLNZw2Nl9b4hvx0yolbslbfZZOAGrj5o` 和原公钥 `SHA256:ZWYKCWbtujvI4yVUGl610IZOTcXKfo8D+aT2b4bO9v0`。原authorized_keys完整备份后只恢复原公钥，公钥登录实际通过；用户接受当次控制台未独立核验的残余风险。不改全局known_hosts、不新建密钥或改密码，不输出凭据，不自动扩展到变化后的身份。见D盘 `deploy-traffic-20261013/access-restoration-closeout-r8.json`。其他具名历史例外只保留为该次记录，不复制成永久豁免。

> **2026-10-07 08:01开服实际核验**：预约维护08:00自然结束，08:00:54工具和08:01:26独立fresh读回正式`2da4344ee3d776cc8396fcf5a0466cc9da1270f4`、health ok、策略92 open、maintenance/entryBlocked/immediate均false；同PID、重启0、三发布围栏missing、匿名WS正常。没有追加发布、没有维护配置CAS，专用会话已撤销。实际D盘`maintenance-open-20261007/maintenance-open-receipt.json`及`independent-opening-readback.json`优先于下方待开服历史；一次回访已删除。未完本地方案继续，不能再使用今日截止前的追加部署授权。

> **2026-10-07实际读回优先于下方历史资料**：正式已部署并独立核验`2da4344ee3d776cc8396fcf5a0466cc9da1270f4`，测试独立运行`428fff25`；真实收口为D盘`release-20261007-approved/retry-2/release-closure.json`。当前标准Windows工具默认制品根`/www/legion12`，正式不可变release、已消费incoming和备份在该根下，稳定入口/活跃数据库仍`/opt/legion12-test`及`/opt/legion12-runtime`，不把目录名test误认测试服。下方09月“测试服尚未启用/当前根opt”仅历史，不作为当前配置。外部原子排空consumer正在本地实现，开关仍未启用，未知/历史未结束记录不豁免；未通过新批完整验收不可发布。今日新部署仅在完整牌库存储A/B/C和正式对局保障同时完成且07:30前有足够安全余量时授权；否则不追加发布，08:00仍开服。不得执行旧日期发布/维护入口，不进行测试服部署，不恢复旧数据库。

> **迁移后正式服提醒（2026-09）**：本文件中的发布路径当前服务于正式服 `legion-12.com`；`legion12-test.service` 只是历史名称，不能据此认定为测试服。伙伴提交与维护者正式发布的角色边界、Git 门禁、上线验收及停止条件，请先阅读[《伙伴提交与正式服发布指南》](CONTRIBUTION-AND-PRODUCTION-RELEASE.md)。独立测试服尚未启用，旧服务器不得重新启用或形成双写。

发布流程采用“开发电脑或 CI 完整验证一次、服务器只校验并切换预构建产物”的模型。服务器不再保存源码、`node_modules` 或执行第二轮完整测试；账号、牌库、Bug、官网内容和对局记录独立保存在共享运行目录。

## 停服红线（2026-11-27 事故后新增，用户明确要求）

**任何部署都不得以「正式服处于停服状态」结束。**

2026-11-27 的实际事故：正式服部署在停服后的 runtime 备份校验阶段超时
（`failureStage=verify-stopped-runtime-backup`、`runtimeProofFailureCode=TIME_BUDGET_EXCEEDED`、
`disposition=pre-launch recovery could not be verified; manual recovery required`），
版本未切换（`activeTarget` 仍是旧提交），但**服务没有被重新拉起**，站点 502 直到人工执行
`systemctl daemon-reload && systemctl start legion12-test.service` 才恢复。

因此固定以下要求：

1. **停服前先备好恢复钩子**：任何会停服的长耗时阶段（runtime 打包、备份校验、容量证明）
   必须先设硬超时，并把「恢复上一版本并启动」注册为超时/异常的处理动作。
2. **失败即恢复**：脚本失败退出前必须启动上一版本服务；如果启动也失败，必须把
   「服务未启动」当作最高级失败继续上报，而不是只写一条回执。
3. **失败回执必须可执行**：写明服务单元名、可直接粘贴的恢复命令、当前服务状态和验证方式。
   只写 `manual recovery required` 不算交付。
4. **中断也要恢复**：人工中断（Ctrl-C、终端断开、SSH 超时）同样适用——恢复动作要么已经由脚本
   的 trap 完成，要么在中断后第一时间手工执行并在记录里留证。
5. **结束前必须验证**：`/health` 必须返回 `status=ok` 且版本符合预期（成功=新版本，失败=旧版本），
   验证不通过不得结束本次操作。

## 目录模型

```text
/opt/legion12-test -> /opt/legion12-releases/<commit>-<time> # 稳定入口
/opt/legion12-releases/                                      # 当前不可变版本
/opt/legion12-runtime/                                      # 持久化运行数据
/opt/legion12-static/card-assets/<tree-hash>/                # 内容寻址卡图缓存
/opt/legion12-deployment/runtime-backups/                    # 切换前运行数据快照
/opt/legion12-deployment/incoming/                           # 待校验发布包
```

Nginx 和 systemd 继续访问 `/opt/legion12-test`，版本切换只原子替换该符号链接。首次使用新流程时，旧版 `publish/runtime` 会在服务停止后通过同文件系统移动到共享目录，不复制约 1GB 的数据库和平台数据。

## 当前正式服固定资料（2026-10-18 读回）

- 服务商实例：Tisula 服务编号 `85751`，实例 `server-85751`，主机名 `ser550468033481`。
- SSH：`root@154.201.80.91:22`；部署时仍以 `root@legion-12.com` 连接并固定 `HostKeyAlias=154.201.80.91`。
- 本机部署私钥：`C:\Users\neptu\.ssh\id_ed25519`；公钥指纹 `SHA256:ZWYKCWbtujvI4yVUGl610IZOTcXKfo8D+aT2b4bO9v0`。
- 已授权部署公钥：`ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIFPzOIcDTQh/UWWdwQQGqsksGMHHDiz153ecQOtRxHhE neptu@hero-rush`。
- 当前重装后主机指纹：`SHA256:RUD26iAbAoApLNZw2Nl9b4hvx0yolbslbfZZOAGrj5o`，沿上文2026-10-13用户批准的隔离绑定，不能冒称已完成控制台独立核验。
- 日常入口必须显式传`-KnownHostsFile D:\GPT\Legion12\artifacts\security-reinstall-prep-20261009\ssh-reinstall-pinned-20261011.known_hosts`和上述原私钥；独立记录SHA256为`8D0F71B88C9488400B7157CC84B77774D68BFA4E15F79E259656C81C6C2FC0C9`。全局C盘known_hosts含旧项时不修改、不降级校验、不重复询问已批准绑定；新身份变化仍须另行核验。
- 重装前历史主机公钥`ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIK7zDzJDfZJI1gyqTg8/QL7ALF8wYzXhvnenVp+Czbd2`与指纹`SHA256:8GSTnRZ46ArgsRj+G5c1aiZI/0GuyEx0DJyipV5i1Lg`仅保留历史，不用于当前连接。
- systemd 服务：`legion12-test.service`（仅为历史名称，实际承载正式服）。稳定入口 `/opt/legion12-test`，运行数据 `/opt/legion12-runtime`，当前发布根目录 `/opt`。`/www/legion12` 仅保留历史制品和受保护备份，不在日常部署中自动迁移或删除。
- 健康接口 `https://legion-12.com/health`，WebSocket `wss://legion-12.com/ws`。部署完成必须同时核验本机和公网 HTTP、WebSocket、提交版本、服务重启次数与发布围栏。

仓库只记录公钥和具名授权的主机绑定，独立核验状态以对应收据为准。服务商密码、SSH 私钥、登录令牌、临时控制台直连地址不得进入仓库或部署日志。若服务器因重装丢失部署公钥，只能从已登录的服务商控制台将上述公钥幂等加入 `/root/.ssh/authorized_keys`，并恢复 `.ssh` 为 `700`、文件为 `600`，随后先执行严格指纹 SSH 探针。

## 公网域名

- 主站为 `https://legion-12.com`，生产 WebSocket 为 `wss://legion-12.com/ws`；`https://www.legion-12.com/*` 以 308 保留路径和查询参数跳转主站。
- 旧迁移域名已停止提供静态站、API 和 WebSocket；生产配置、发布探针及运维脚本不得再依赖旧域名。
- 生产前端不显式设置 `VITE_WS_URL`，由浏览器按当前 HTTPS 主机选择同源 `wss://legion-12.com/ws`。发布探针和运维脚本以新主域为唯一权威目标。
- 登录令牌、离线牌库和界面偏好保存在浏览器 `localStorage`，不会跨域复制。旧域用户转到新主域后可能需要重新登录；服务端账号、牌库、对局和回放数据仍在共享运行目录，不受域名下线影响。禁止通过 URL、重定向参数或日志传递 bearer token。

## 首次准备

开发电脑需要 Git、PowerShell、Node.js、npm、tar、仓库 `global.json` 指定的 .NET SDK，以及服务器 SSH 权限。建议把构建缓存放在 D 盘：

```powershell
$env:TEMP = "D:\GPT\Legion12\artifacts\temp"
$env:TMP = $env:TEMP
$env:npm_config_cache = "D:\GPT\Legion12\artifacts\temp\npm-cache"
$env:L12_DEPLOY_CACHE = "D:\GPT\Legion12\artifacts\deploy"
```

SSH 公钥加入新服务器且已人工核验 `154.201.80.91` 的主机指纹后验证：

```powershell
ssh -o StrictHostKeyChecking=yes -o HostKeyAlias=154.201.80.91 -o UserKnownHostsFile=D:/GPT/Legion12/artifacts/security-reinstall-prep-20261009/ssh-reinstall-pinned-20261011.known_hosts -o GlobalKnownHostsFile=NUL -i C:/Users/neptu/.ssh/id_ed25519 root@legion-12.com "echo SSH连接成功"
```

不要复制其他电脑的 SSH 私钥，也不要用 `ssh-keyscan` 的未核验结果直接建立信任。部署脚本会自动读取仓库所有者的用户 SSH 配置；只要新服务器 IP 已存在于所选 `known_hosts`，主域就固定使用该可信 IP 作为 `HostKeyAlias`，不会读取可能残留的旧域名主机项。若可信 IP 条目不存在，脚本保持 `StrictHostKeyChecking=yes` 并失败关闭，不自动接受新指纹。

## 完整验证与构建

单独执行完整验证：

```powershell
powershell -ExecutionPolicy Bypass -File .\ops\windows\verify-l12.ps1
```

它会执行 L12 规则测试、平台持久化测试、前端 UI 契约与生产构建，并生成 Linux 后端运行包。产物默认保存在 `D:\GPT\Legion12\artifacts\deploy\<commit>`；同一提交重试会校验并复用该产物。需要强制重测时使用 `-Force`。

### 失败重试的阶段复用

完整 Release 失败后再次执行同一提交时，验证器会复用已经成功且仍满足绑定条件的 `rules`／`platform` 阶段回执；绑定包括提交、正式服基线、卡图哈希、玩家更新日志哈希和验证器自身哈希。缺少回执、回执失败、工作树/绑定变化或显式使用 `-Force` 时，该阶段会重新运行；前端隔离构建、服务器发布包生成和后续打包不会被跳过。这样不会降低任何门禁，只避免在前端或打包阶段失败后重复支付前面已经通过的长回归。需要诊断阶段复跑时使用 `-NoReuseSuccessfulStages`。

卡图独立按 Git tree hash 打包。服务器已经存在相同卡图版本时，不会再次上传约 388MB 的卡图。

## 正式部署

```powershell
powershell -ExecutionPolicy Bypass -File .\ops\windows\deploy-l12.ps1
```

脚本默认制品根为当前正式服使用的 `/opt`。`/www/legion12` 仍是受支持的外置制品根，但只有部署前只读审计确认独立挂载、持久化、权限及至少 14 GiB 可用空间时才可显式选择；空间不足时停止，不通过删除受保护快照强行达标。2026-09-29 的 `e1e561ad` 发布已使用 `/opt`，`/www` 旧制品保留未删除。

该入口在四阶段内完成Git／已验包复用、传输和归档校验、目录／账号权限、最新快照、原子切换、健康及失败保护；这些内部检查不是第二份人工执行清单。服务器不重复完整测试，同哈希卡图不重复上传。默认仅统计快照，不自动删除；首次数据迁移、受管清理或回滚仍需在实际授权和兼容性边界内执行。

### 2026-11 部署耗时收口改进

- Windows 正式入口默认制品根固定为 `/opt`；`/www/legion12` 只能显式选择，并且在上传前通过独立挂载、权限、容量和持久化检查。两次容量预检绑定同一发布包 SHA，服务器在 `deployment-info` 之外保存一份原子更新的 `preflight-receipt.txt`，最终切换只复用同源回执，不重复做无关的整套门禁。
- 失败尝试产生的 `deployment-blocked.txt` 不再一律让下一次同候选重试人工停线：只有阻断标记 schema、候选提交、运行包 SHA 和部署动作全部相同，且最新本机状态确认服务 active、房间/对局/准入租约为 0、围栏 open 且无未知状态时，才自动归档到 `reconciled-failures/` 并删除服务器阻断副本。旧格式、不同候选、未知状态或任何计数不为 0 仍 fail-closed，不能靠重试掩盖未对账现场。
- 上传前的 `prepare-storage` 现在接收本次运行包大小和 256 MiB 暂存余量，按“10 GiB 切换底线 + 待上传包 + 暂存余量”一次性预检；内容寻址卡图未命中缓存时，第二次上传前再做同样的剩余空间预检。空间不足在上传前拒绝，不再出现先通过容量检查、上传中才跌破底线的长失败。
- 正式服启动健康窗口从固定 30 次提升为有界 90 次（`L12_DEPLOY_HEALTH_ATTEMPTS` 可在运维需要时下调或调整），测试服仍保持原有短窗口。窗口延长不跳过版本、PID、HTTP、WS、维护和围栏核验。
- 正式部署默认采用已批准的长期边界：在线 WebSocket 连接不阻塞；真实对局、准入租约、持久化／待恢复／结算／命令状态及未知围栏仍由服务器强制阻塞。rollback 仍使用严格排空消费者，不继承该放行分支。

隔离工作区会被自动识别；只要工作区干净且 `HEAD` 与最新 `origin/main` 完全一致，就使用同一条正式部署命令。旧参数 `-AllowVerifiedWorktree` 仅为兼容历史调用保留，已无需手动追加。

## 快速干运行

```powershell
powershell -ExecutionPolicy Bypass -File .\ops\windows\deploy-l12.ps1 `