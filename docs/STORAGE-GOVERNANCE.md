# Legion12 本地存储治理

## 2026-12-29 ST-04、ST-09　构建与验收资料

**成功的独立构建**保留最近两个有效版本。其余在正常容量下至少保留 72 小时，严格低于 10 GiB 时至少 24 小时，容量不可信时至少 168 小时。执行途中只会收紧门槛。仍需手动或批次收尾调用 `Invoke-L12LocalRetention.ps1`，默认预览。发布包仍按 7 天及版本保护集执行。

**原生依赖与整组构建的衔接**。仅当移除前完整签名与原构建登记一致，且原生工作器完整结束，才在原构建索引旁新增 `.native` 旁证。它记录被移除文件的内容摘要、原时间戳及直接父目录的变更前后时间戳。整组预览从逐文件日志与旁证重建原签名，检查仍在场的所有内容，并仅计入剩余文件的大小。复用、补回、失配、日志缺失、中途失败或旧版没有旁证仍保留。原记录和 NuGet 母本的保护义务不变。增加一份小型清单，每个依赖路径约数百字节，不写业务库。

**证据分级**。已证明成功的临时测试目录沿用监督进程退出即回收。旧混合验收目录中的成功摘要至少保留 90 天和最近两份。单独退役入口为 `scripts/Invoke-L12EvidenceRetention.ps1`，按一份已结案清单逐组处理。没有清单的旧目录、唯一复现、私有数据、原始素材、活库、失败未结案和归属不清的资料不可进入此入口。未设置后台任务。

| kind | 用途 | 最少保留 |
|---|---|---|
| browser | 独立可再生浏览器缓存，不含会话 | 24 小时 |
| capture | 普通验收截图、录屏 | 7 天 |
| synthetic | 已结案且独立重现的合成失败库副本 | 7 天 |
| acceptance | 正式验收截图、录屏 | 30 天 |
| reproduction | 已结案的重复复现样本 | 30 天 |
| summary | 小型结果、日志、摘要及验证记录 | 90 天 |

输出方在 D 盘 `artifacts/evidence-retention/manifests/group-<32位小写十六进制>.json` 建立清单，文件在同级 `groups/<group>` 下。下列示例中摘要必须换为真实大写 SHA-256。相对路径使用 Windows 分隔符。整个目录所有文件必须逐一登记。时长从结案和目录树最近写入两者较晚者算起。

```json
{"schema":1,"group":"group-0123456789abcdef0123456789abcdef","owner":"qa-batch","status":"closed","kind":"capture","disposable":true,"protected":false,"closedUtc":"2026-12-29T00:00:00Z","files":[{"path":"example.png","sha256":"<SHA256>"}]}
```

合成失败库仅接受 `cache/primary/test-temp/<testRun>` 及直接对应的 `test-evidence/<testRun>/receipt.json`，保留完整监督回执。额外要求 testRun、syntheticOnly 和 reproduced 均明确、receiptSha256 与 proofSha256 匹配。后者绑定 `preserved/<group>.json`，其中保留 runId、commit、issue 和 reproduction，必须事前核实最小复现脱离原目录可用。复核人仍须确认未决事项、首份与最后必要样本、租约和来源，脚本不能自行推断结案。历史目录使用 `scripts/l12_test_residue.py` 只读分级，启动未结束、无回执、跨根歧义继续保护。

```powershell
$plan = ./scripts/Invoke-L12EvidenceRetention.ps1 -Manifest $manifest
$plan
# 人工核对清单、来源、保护项及预览摘要后，独立传入已审核的 digest
./scripts/Invoke-L12EvidenceRetention.ps1 -Manifest $manifest -Apply -ExpectedDigest $reviewedDigest
```

实际执行使用单独互斥文件、进程检查、独占读取与摘要复验。每组最多 2 GiB、2,048 个文件。移除前持久记录意图，保留原清单与小型回执，不递归删目录。中断或重复申请会被原回执阻止，需要人工核对。回退可停止调用，已移除的副本只能从保留的复现材料或独立来源重建。回归入口为 `test-l12-build-retirement.ps1`、`test-l12-native-copies.ps1`、`test-l12-evidence-retention.ps1` 与 `test-l12-cleanup.ps1`。

## 2026-12-28 STORE-02H　第三方非 Windows 原生副本

用户在逐文件提案审阅后批准执行并长期沿用。仅退役能从保留 NuGet 母本精确恢复的非 Windows RID 原生依赖副本；固定 24 小时，不随 D 盘达到 10 GiB 延长。每轮冻结索引最多 10,000 文件、20 GiB 逻辑量。Windows RID、输出根原生文件、第一方 DLL/PDB、所有 obj、源码、数据和验收/失败资料不处理。P0—P4 不变；不是部署或构建验收。

使用独立入口；`Invoke-L12LocalRetention.ps1 -Scope All` 没有加入 NativeCopies。两入口共用 local-retirement/run.lock 串行执行。先做既有整 bin 预览/收尾；已整 bin 退休的索引排除。原生副本退出后，整 bin 原始指纹以 ST-04 旁证重建。无旁证时仍保守保留。

```powershell
# 默认 Preview。显式三个完整提交允许离线预览。
./scripts/Invoke-L12NativeCopies.ps1 -Mode Preview `
  -ProductionCommit $production -TestCommit $test -RollbackCommit $rollback -PendingCommits $pending
# 使用预览返回的原始字节索引及 SHA，Apply 另核对现场版本。
./scripts/Invoke-L12NativeCopies.ps1 -Mode Apply -IndexPath $index -ExpectedSha256 $sha `
  -ProductionCommit $production -TestCommit $test -RollbackCommit $rollback -PendingCommits $pending
# 恢复可以只选一个旧宿主，不要求恢复整份索引。
./scripts/Invoke-L12NativeCopies.ps1 -Mode Restore -IndexPath $index -ExpectedSha256 $sha -OnlyBins $bin
```

- Apply 要求主责验收后独立安装 `D:/GPT/Legion12/artifacts/local-retirement/native-copies/active-policy.json`，结构为 `schema:1, rule:"STORE-02H", enabled:true, minimumAgeHours:24, maxRoundBytes:21474836480, includeWindows:false`。工具和测试不生成真实授权。关闭 enabled 停止新退役；显式 Restore 不要求重新启用删除，恢复义务继续存在。
- 默认发现仅消费 `artifacts/build-retirement/test-*.json`，可含复用构建。无效/失败/不完整回执保护。保留最近两个不同的成功构建、两服、回退及基线、待发、未结会话与全部工作树 HEAD。每组重算保护、核对 DLL 完整提交及来源进程；未知归属、活动/租约、未知布局、Linux 专用输出或链接均保护。所有 bin 条目须满 24 小时。进程判断保守：有 .NET 构建/测试时暂不退役。
- 补充发现仅来自状态目录受管 `legacy-candidates.json`，不遍历历史缓存。格式 `schema:1,candidates:[{bin,sourceOwner,receipt,receiptSha256}]` 可绑定真实成功回执。缺旧成功回执时，可登记 `{bin,sourceOwner,nativeIndex,nativeIndexSha256,reviewedNoKnownFailures:true,failureEvidencePaths:[]}`，绑定原冻结原生副本索引、完整提交及失败资料复核。failureEvidencePaths 是整合人完成归属复核后登记的结构化回执列表；失败、缺失或未知即保护，空列表仅表示复核后无已知失败资料，不表示测试通过。该分支不参与最近两组成功构建排序；与无效旧索引冲突的条目仍保留。
- 旧复核布尔和固定回执列表不能替代当前失败检查。每次保护计算均只从已知 owner 根、owner/test-evidence 及已登记 receipt/failureEvidencePaths 的证据父目录，枚举一层 test-*/receipt.json；不扫全 cache、不读数据库或 TRX 正文。单 owner 最多 32 根、每根 512 组、每次最多读取 4096 个 64 KiB 以内回执；超界、链接或不可读时保护所属 owner。新增失败/未完成回执按 independentBuild 绑定 bin，失败优先于旧成功；无法绑定时保护该证据所属 owner，能绑定到另一已知 owner 时只保护对应对象。没有成功回执的 native legacy 仍检查 owner 根 test-evidence。
- legacy sourceOwner 必须是 cache 内 bin 的实际祖先；失败发现及进程保护还统一观察 cache/primary 第一层 owner 根，不能用 build 子目录漏掉根下的新证据或 Python/pythonw 启动器。无法确认至少两个有效构建时整轮保护，不以空登记表放行 legacy。
- 逐文件仅允许 `runtimes/{linux*,osx*,android*,maccatalyst*}/native` 下的明确第三方名称；路径含 obj、数据、证据或缓存旁路均拒绝。只读四个受管 NuGet 包族，完整 SHA 相等才入计划。没有常驻扫描或新调度。
- Preview 生成 `indexes/native-*.json`。Apply 先保留原字节 SHA 命名索引及 `.masters.json` 恢复义务，再生成每组 120 秒 guard。worker 锁定目标、母本和日志祖先，核对卷/文件身份、创建时间、长度、修改时间、单链接和完整 SHA，全部通过后才首次删除。句柄创建时间统一 stat/fstat 差异；用原句柄删除。每文件 intent/removed 均持久化。母本不共享写入/删除。中断留下本组 `.l12-native-retirement.lock`，据意向、完成记录和实物核对，不盲重放。
- `.masters.json` 与原索引是共享母本的持久保护义务。其他缓存治理在存在未释放义务时不得移除、换版或覆盖这些母本；这里不增加母本淘汰器。被阻断 Apply 的已登记义务也保守保留，释放须显式核验。
- Restore 兼容本轮 schema 1 files/masters 原索引，不要求缺失目标提供旧身份。原生大小必须为非负整数，不能用 bool/负数或小报长度绕过预算，须与目标/母本句柄长度闭环。只选缺失文件，CreateNew 竞争时也不覆盖；复制后核原长度/SHA并持久化 restore-intent/restored。先核对产品完整提交，再按选中缺失量核验容量，保留 256 MiB 余量，每组再次核验。母本改变即停止。部分恢复可重选缺失目标；已有文件不覆盖，也不据此称恢复验证通过。仅同 index/bin 的中断 lease 可在无活动进程时恢复，外来 lease 保留。恢复后母本、索引、日志仍保留。旧 bin 使用前须恢复或重建，原成功回执不等于缺依赖目录可直接运行。
- 原 F025 顶层 bytes 为 Measure-Object 输出的 `16355793600.0`。仅总量兼容有限、精确整数且在 0..20 GiB 内的 float 表示，并严格等于各行整数长度之和；行、母本及身份长度仍要求 int，非整数、NaN/Inf、bool 和超额总量拒绝，不改原索引字节或 SHA。
- 验证入口 `scripts/test-l12-native-copies.ps1` 先加载 StorageGuard/构建环境，只在 D 盘隔离小夹具操作，证据落 artifacts。覆盖真实 Win32 删除/恢复、拒覆盖、变更、硬链接、占用、Windows RID、obj/路径逃逸、新近文件、过期 guard、中断/外来租约，以及回执、最近两组/工作树、容量与子集选择。`verify-l12-change.ps1` 对精准 NativeCopies 路径自动选择该入口；非 Windows 仅执行 PowerShell/Python AST 和便携策略检查，明确不算真实 NTFS 行为通过。没有安装真实授权、运行产品构建或执行真实清理。

## 2026-12-27 STORE-02G　共享卡图的历史程序包冷迁

独立于 STORE-02 的直接退役。整合人按需在本地空闲窗口依次执行三步。每次均带上相同的待发布提交。可用 -OnlyCommits 进一步收窄到预览中的完整提交，无需提交或部署服务器。

~~~powershell
$plan = @(./scripts/Invoke-L12HistoricalProgram.ps1 -Mode Preview -PendingCommits $pending)
if ($plan.Count -gt 0) {
    ./scripts/Invoke-L12HistoricalProgram.ps1 -Mode Copy -OnlyCommits $plan.commit -PendingCommits $pending
    # 复核本轮 verified 记录和 NAS 索引后再单独执行最后一步
    ./scripts/Invoke-L12HistoricalProgram.ps1 -Mode Retire -OnlyCommits $plan.commit -PendingCommits $pending
}
~~~

- 仅处理 artifacts/deploy 下超过 30 天、采用共享卡图、缺旧验收目录的 schema 3 程序包。只认可同时属于主线和正式服历史的提交。预览与退役重新核对两服、回退、基线、主线与工作树版本、未结发布会话及待发布列表。额外保留该布局按日期最新两份及最近两份程序和卡图都通过校验的版本。重复引用、失败、链接、额外文件、繁忙和不确定项保留。不能用这条规则认定历史版本验收通过。
- 只向生效 NAS 根下 pinned-historical-programs 写入。保留 PINNED，固定保护唯一副本。程序包、恢复索引和标记合计上限 8 GiB。满额停止新增，禁止自动淘汰。清单、共享卡图、源码、证据与其他恢复点不移动。旧协议包只能作历史资料，恢复不能代替当前发布检查。
- Copy 不覆盖已有归档。写完回读全量 SHA-256 和 tar 目录，生成同提交 JSON 恢复索引。Retire 要求索引逐字段一致，再次校验 NAS 原件并持有只读句柄。每份删除前检查占用、现场版本、受保护项、源包和清单。只删除本地该份程序包。记录在 artifacts/local-retirement/history-*.jsonl。中断后核对 verified、intent、retired 和两端实物。残缺归档或索引冲突停下排查，不覆盖或强删。重试时排除已完成提交。
- 恢复时按完整提交定位 NAS 中的 .json 与 .tar.gz。从本地保留的原始清单独立核对提交、原路径、程序和卡图 SHA-256，并与索引和实物交叉验证。对 D 盘目标调用 Assert-L12GeneratedPath 并核对祖先、容量和空闲状态，只复制到不存在的原始程序路径，复核哈希及 tar 可读性。保留 NAS 副本与回执。停用本规则只需停止调用该入口。

## 2026-12-27 STORE-02F　D 盘低空间下的独立构建保留期

- 仅在 STORE-02 批次收尾入口处理。D 盘可用空间严格低于 10 GiB 时，独立构建的保留期缩短为 24 小时。可用空间达到 10 GiB 时按三天，容量读取不可信时按七天。40 GiB 仍为治理目标和检查触发线。发布包、服务器备份与冷存规则不变。
- 先保留最近两个不同的有效构建，其他按成功时间从旧到新检查。登记、全项成功和 bin 内所有条目的最后写入均须早于本轮截止点。逐组复核进程、占用、路径、保护标记、测试回执、文件清单和内容指纹。复用、变动、失败、跳过、在用或无法确认时均保留。只退役可再生 bin，保留 obj、源码、登记和原回执。
- 低空间模式下每组移除前重读容量，恢复时按三天、读数异常时按七天重新判断。本轮不再缩短。预览与执行分别计算，完成后复查实际目录、退役回执与可用空间。逻辑字节数单列。

## 2026-12-27 STORE-02E　旧版单提交发布目录

- 沿用 STORE-02 的预览与执行入口。仅增加 cache/primary/release 下 test-或 formal-后接提交前八位的独立目录。程序包在四十位提交目录内，卡包直接存于本批根下。两个目录和发布清单必须精确匹配，验收目录只能有该提交，批根只能有该卡包、提交目录、verification-evidence、dotnet-home 和 temp。共享母本所在的 artifacts/deploy 不适用。
- 同时保护完整目录布局原有的最近两个有效版本和合并索引的最近两个有效版本。两种布局继续遵守七天、线上、回退、会话、租约、成功凭据和祖先检查。所有已索引清单中的文件引用计数均须为一，跨批复用、链接、证据冲突和未知条目均保留。旧布局必须同时满足程序和卡包条件才整体列入计划。
- 逐组重读索引及保护集，旧卡包处理前再核验母本和归属，写入意向及 gzip 头后才移除卡包。再检查保护集及清单后处理程序包。中断时保留现场并按回执核实。若要复用，卡包可按保留头和公共母本重建并校验原摘要，程序包按原提交重新构建。

## 2026-12-20 STORE-02　D 盘本地生成件固定退役

本地独立构建或发布制品批次收尾时，由整合人统一执行。没有常驻进程。首次执行、距最近一次完整应用满七天、D 盘可用空间低于 40 GiB 任一条件触发检查。只在下次批次收尾触发，不依赖每天有人登录，也不在发布切换、维护、回退、测试或 CI 进程里删除。普通构建只登记。并行发布及未完工作先保留，未进入会话的候选用 PINNED 文件或 -PendingCommits 保护。先读取清单，再由同一入口按固定规则应用。已有授权覆盖日常符合条件的两类本地冗余，不拓展到其他目录。

```powershell
./scripts/Invoke-L12LocalRetention.ps1 -IfDue
./scripts/Invoke-L12LocalRetention.ps1 -IfDue -Apply
```

- 默认只预览。-Scope Builds 仅核对登记的独立构建。-Scope Packages 仅处理发布压缩包。单项回执不推迟整体验收。旧 clean-l12-generated.ps1 的预览与删除边界保持原样。
- 发布包只在 artifacts/deploy 或 cache/primary/release 的单批根下查找。按正式服、测试服公开健康回读识别版本，由正式版本唯一的 releaseBaseCommit 识别回退。可传入完整的 -ProductionCommit、-TestCommit、-RollbackCommit 在离线环境预览。应用前仍核对两服与维护状态。保护当前主线检出、两服、回退及这些版本的基线、待发版、未正常结束的会话两端、最近两个通过摘要验证的版本和七天内的包。正式服 Git 祖先以外的版本不处理。
- 只移除受支持的 schema 3 运行包和已核对公共母本的独立卡图副本。压缩时间戳不同的副本在回执中保留文件头。保留共享硬链接、原始卡图、清单、验收与失败证据。缺失协议字段、跨组引用、未知文件、校验不符、失败、活动进程或路径不确定时，保护相关对象或终止。被退役版本若需复用，必须重建发布包。
- 独立测试首次新建 cache/primary 下合规的 --artifacts-path 并全部通过时，按受监督回执、MSBuild 文件清单与完整内容指纹登记。新登记会多读一遍 bin。已有构建不补登记。共享缓存、发布 q 目录、obj、复用、污染、活动或失败目录全部保留。登记时间与成功时间通常须满三天，低空间例外见 STORE-02F，保留最近两个不同的有效构建。逐文件删除可再生 bin，迟到文件保留并停止，不递归强删。
- 应用记录在 artifacts/local-retirement，构建索引在 artifacts/build-retirement。中断时核对 intent、removed、retired 与实际文件，未出现完整完成记录不计成功。回滚时停用本入口及测试登记，保留既有回执。数据库、服务器快照、冷存、源文件和原测试记录不在本流程范围。

## 2026-10-31 盘点后直接执行：有资格旧档与可再生缓存

人类要求“盘点完就执行 我要休息了”，本轮沿已批同类转存/核验后退精确副本规则执行，不再逐文件请求同一授权。原11组proof/sidecar绑定旧E备份21302660716B依次完整核验、加密上传、独立回取与原key解密；同源原冷库证明及取回全SHA同时通过才退休旧源。protected/PINNED源继续保留，未知24组没有可删结论，逐项挂起不阻合格队列。原证明与可信外清单不删，恢复索引D/E双存；新索引仍需与独立key分开保存，未宣称物理新机已恢复。队列唯一状态`cloud-storage/storage-execute-20261031/execution-status.json`，只有最终`execution-summary.json`记录全部结果，不按本段进度重放。

六个具名E旧证据cache/packages/bin/obj已实际删除2806979713逻辑字节（1615文件），必要源/验收/失败/数据库与两份具名保留DLL未变；原脚本freeBefore/freeAfter误为D盘读数，原receipt保留并以`legacy-cache-independent-readback.json`限定解释，不把D读数冒E净释放。新生成后立即回收的cipher/下载/解密/合成夹具仅列周转回收，绝不与原有空间收益重复计算。

显式`l12-baidu-transport-volumes-v1`只把原不可变age密文按序分卷，不更改原V2或加密格式；准备无网络，恢复须同时固定外分卷清单SHA及原V2清单SHA，全卷/顺序/长度/整个cipher均核验后才交回原VerifyReturned。旧V2单文件4GiB guard保留。101纯合成、实际4GiB+65536字节本地重组、另263342B真实age组的9云文件全新恢复/原解密均过；已正常同步a0ddea26，证据`transport-volumes-20261031/main-acceptance.json`。仍非实际>4GiB云运输或业务库恢复，最新367两个快照在线未上云，不能据工具合格退出最近两组。实际旧档队列使用冻结原V2，不受新源变动影响。本轮不改服务器服务/维护/活库，不新增计划任务或正式自动轮转。

## 2026-10-31 正式发布后云管线续办与条件性策略

正式367独立验收和保留维护读回完成后才执行本轮存储动作；不重放发布，不部署TEST、不改维护。唯一续办根为`server-health-20261029/cloud-storage/storage-followup-20261031`，最终以`storage-session-summary.json`、`independent-final-readback.json`及两组具名退休回执为准。

- 本轮不是再次上传af/d557：复用原可信清单与同归档冷恢复证明，分别通过官方接口重新取回私有E、原密钥解密、全SHA验证后，持两部署锁只移除两份具名服务器tar副本，共6624556276逻辑字节。最新两个不同内容的367快照、原sidecar/raw proof、全部失败记录与活库保留；最后系统盘可用10595561472B（约9.87GiB），正式PID152024/TEST122400不变、公网维护仍true。没有把同inode的恢复快照双名称算作两个额外恢复点或重复占用。
- 私有E留下两份完整原归档及恢复证据；本轮14个下载周转密文/返回清单6626192139B已精确退出，不能将这项新产生后回收的周转量冒作原有净空间收益。D另清掉结束r31/785的六处可再生构建叶939969842逻辑字节，D实余约4.87GB；源码/Git、规则Fixtures、数据库、失败证据、当前r31b与r30发布包不动，不把垃圾复制上云。
- 新的非秘密`recovery-index-20261031.json`已经D/E双存、SHA一致，明确af/d557服务器原件已退休、E原档及原云manifest/SHA位置。原密钥与人类“已独立保存”的确认复用，没有再生成钥匙、刷新未到期授权或提取网页登录信息。新索引尚未宣称已由人类另存到独立设备，物理新机恢复仍未验；实际恢复需要原独立密钥、可信外清单/SHA和本人正常网盘访问。

| 内容 | 条件性转存方式 | 仍须保留/禁止项 |
| --- | --- | --- |
| 已完成旧备份 | 整体不可变、完整SHA及原证明绑定，先加密上传、独立回取/解密与同源冷恢复验证；若退出服务器副本，先确认私有E原件完整 | 最新两组不同快照、PINNED、原失败与原证明保留；未知/残缺不能按年龄删除 |
| 独有验收资料、封存日志 | 先提取必要日志/报告/证明，隐私与事故引用核对后分批加密；日志必须已经轮转关闭 | 不整树上传bin/obj/依赖缓存，不移动当前日志，不无条件归档玩家正文或凭据 |
| 旧重建/取证目录 | 逐组辨别唯一数据与可重建程序，原清单不符继续保护；历史受侵内容只隔离保全，不执行或直接恢复到现网 | 10/30盘点约21.68GB混合恢复树并非已证冗余；独有DB/未知私密资料不能整根清 |
| 本地旧归档与证据 | 10/30盘点仍有35组约28.62GB未完成云恢复，其中11组21.30GB仅具原proof/sidecar元数据资格；两证据树约28.14GB先剔除约2.81GB可再生候选 | 元数据资格不是整字节验收或删除许可；E上已有8ec及两组完成交易不重做 |
| 热数据/在线资源 | 不直接迁网盘；只从合格静态快照建立冷副本 | 活库/WAL、在线图库/卡图/site-media、当前与必要回滚程序继续在线 |

建议节奏是“完成即入候选队列、每日低峰增量核资格、每周归类封存证据”，按可信manifest SHA跳过已完成项。每次单组串行、600秒有界传输，断线只续原已验证前缀；不重复全盘扫描/活库采样。系统盘低于12GiB、D低于15GiB仅作为优先处理队列的建议，不替换发布门槛、数据保留或删除授权。本轮**未新建调度、未启用正式服自动轮转/自动删除**。

当前真实缺口：新367两份归档4296859567B/4296826709B均已略超现有4GiB单密文合同，尚未上传。下一片应做具名版本化分卷、每卷及整体cipher/plaintext SHA、完整顺序/长度/缺卷/损坏/重复拒绝和原DB/WAL恢复验收，并保留旧v2恢复；不能只抬高guard或改压缩率临时过关。新生成的独有一致DB诊断副本也应先核证明/引用再归类，不因命名preparation/temp而删除。云能力补齐不倒过来变成本次已完成发布的门槛。

另有本批`/www/legion12/preparation-proofs/maintained-20261031-b3e985667394442d8525e9b5645b0b1e/matches-before-readiness-index.sqlite`一致副本最后实测7108521984B，已含测试索引，不能伪称未修改的“建索引前原件”。这是下一组条件性冷归档候选，不是可再生缓存；须先核原证据/引用、实际归档大小与完整哈希再决定源退出，本轮不重哈希该7GB数据或盲删。

## 2026-10-30 午后按序执行：冗余直接退出，最近备份增添云副本

人类已在本轮评估后明确“按序持续推进”。唯一执行根为 `artifacts/server-health-20261029/cloud-storage/storage-execution-20261030`；`storage-session-summary.json`引用真实原回执，不能据本段把接收、上传或单纯下载冒作恢复完成。

**最终两组均完成**：af/d557共6624556276B旧停服归档分别7云件；独立Restore、原业务钥匙解密、固定FC3746验证器的两库/WAL指纹、结构和quick_check均通过（持久字节6966697984/6819610624）。使用既有DPAPI同钥工作副本，短暂私有E明文钥匙finally清除，不依赖已由人类独立保存而不再本机保留的导出文件；不生成新key。大下载改用工具既有300秒单请求上限，仍600秒轮预算，原已验证前缀Range续接；原60秒失败及第二组末尾续接全部保留。两组新建周转副本共40287927042B已精确退出（20+20件），包括本轮E接收spool，服务器两原件/原sidecar仍在，原8ec本地完整归档也在；小型原proof/清单/回执留存。不是把40.29GB计为原有空间净清理。最终D余11457134592B/E余182123765760B，盘面波动不冒逐文件分配；服务器根余13272420352B，服务器本轮删除0。非秘密`recovery-index.json`已双存D/E，SHA `bc4fe8914cb1ce8b7cbb59038fb7b04b41af35e8cd80cc87fefb3119c825e186`；须随独立密钥另留，未冒人类已另存新索引或物理新机实测。

- 第一批只删除24个10月24日前已被新版本替代的bin/obj，逐文件SHA/时间、无联接、无进程占用和排除数据库/日志/归档通过；逻辑9761247409B。独立读回24目标不存在，D实际余约11.46GB。源码/Git、mm30/log30/r30当前构建及发布包、共享依赖、所有相邻原TRX/日志/失败与测试数据库继续保留。可从保留源码重建，不向E或网盘保存另一套垃圾。
- 8ec不重新上传或重做已有效的完整恢复。绑定原完整恢复回执、保留原tar/原proof，再用官方API核8件仍是原fsId/长度/分片；仅退出本地7件重复age载荷3201493120B，原可信外清单与独立SHA保留。其历史completion-summary关于“当时保留outbox”的事实不改写；最新退出回执为本根`8ec-local-cipher-retirement.json`。以后用既有Restore按清单取回，无需旧cipher/transfer状态。
- 最近af/d557两组约6.62GB仅增加独立云副本，服务器两原组保留，不读活库/不改服务维护。接收器只复用原固定SSH和已验复制链；首个空接收目录的继承权限被正常拒绝，已改为由原私有目录工具创建，未削弱ACL。有限传输超时保原前缀续接；各组完整核SHA/原proof及tar后可独立进入既有Prepare→Upload→Restore→VerifyReturned→原DB/WAL冷核验，不等另一组，也不另造备份或恢复体系。最终完成状态以具名云回读/解密/冷核验为准。
- 后续旧36归档、26.21GiB旧验收资料及服务器混合恢复树仍逐组分类；先移除已证可再生部分，不整树上传、按年龄删或改权限强读。活数据库/WAL、在线卡图及当前媒体不迁网盘。云转存不是部署门槛，未新建定时任务或启用正式服自动轮转。

## 2026-10-30 首组真实云备份闭环完成

`real-backup-8ec-20261030/completion-summary.json` completed=true：8ec历史归档3200689159B经本人应用后台上传8件、manifest-only独立云下载、业务钥匙解密及真实两库/WAL指纹/SQLite完整性与结构验证通过。可信外清单SHA仍`505f6760811f4d57d654dcea3d39b461b2ee862fc7c7d18d26cb17b277d23e97`，原钥匙独立保存声明不冒物理新机实测；API凭据不作为跨机钥匙。

复核最新两组/失败与PINNED后，持两部署锁仅移除服务器同内容旧tar；原SHA/raw proof、af/d557、失败日志和当前运行库均保留，服务/维护变化0。Linux unlink后的原空间收据在文件句柄关闭前读取，另只读post-close收据证明系统实际余13583400960B，不重放删除。原私有E完整tar与唯一密文outbox保留；派生下载密文/解密副本/冷验证DB与SHM共20件13068545832B已退出，原清单和全部收据保留，今后Restore用新目录，不在已清派生文件的旧验证目录原地续跑。下方旧未完成描述仅历史过程，不再传输或退休同源。

## 2026-10-30 首组真实业务冷归档（上传中，未退休源）

8ec历史正式停服快照3200689159B已完整转私有E，原归档/原SHA/原raw proof均保，真实冷拷贝与归档流通过；非当前最新数据。业务key由人类确认已独立保存，不重复生成。7密文＋外清单共8件已Prepare一次并开始后台上传，原外清单可信SHA为`505f6760811f4d57d654dcea3d39b461b2ee862fc7c7d18d26cb17b277d23e97`；这是网盘之外的独立校验锚，恢复仍需原manifest、业务key及本人正常网盘访问。

工具补齐真实多GiB长度计算（分块哈希/上传/下载前缀均显式long）及短效上传地址重获，69/69与正常Focused整链通过；location-r3保原本地溢出失败。当前尚未完成云独立回读/业务解密/历史SQLite-WAL冷核验，不删除服务器源，最新af/d557及失败日志保持。执行与最终状态只读`artifacts/server-health-20261029/cloud-storage/real-backup-8ec-20261030`，不重跑Prepare或把旧合成结果冒业务恢复。

## 2026-10-30 脱离原电脑的恢复入口与真实旧档接收

`-Action Restore`只消费可信原外清单及其独立保留SHA、正常网盘访问授权、新E私有目录；不需要原cipher、原机器DPAPI传输状态或旧outbox。目录必须新建/空，已有目录仅可续跑自身restore.dpapi。按固定manifest SHA应用路径查询并锁云fsId/长度，复用严格HTTPS/持久前缀/Range/全SHA；不依赖清单未提供的MD5.parts，但原Upload/Download强校验不变。原manifest也真实下载，不复制本地清单冒云来源；成功后仍须原VerifyReturned加业务钥匙解密，receipt不会单凭下载冒数据库恢复成功。原外清单SHA必须在网盘之外独立记录，不能拿同网盘当前文件自报SHA作为信任来源；新机仍需本人正常网盘授权，本机oauth.dpapi不是跨机访问凭据。

原49＋17新例=66/66通过，Main独审及现有8MB云组合成manifest-only实际下载/解密通过，未重传/换授权，结果`artifacts/server-health-20261029/cloud-storage/baidu-restore-20261030`。人类已确认业务恢复文件独立保存，原key定位仍在business-recovery-key.json，不能再生成另把旧档钥匙丢失。真实8ec组接收只进私有E；完成原SHA/原proof/独立云下载及历史冷恢复验证、再核最新两份/引用/保护之前，服务器同内容副本不退休。当前原拷贝工具单元素名单误判空failure已纠正（显式JSON数组），私有ACL只核不重复重设，部分文件用同源reget续接；失败状态不丢弃。

## 2026-10-30 后台分片传输固定入口

`ops/windows/L12BaiduNetdisk.ps1`消费原`L12CloudArchive.ps1 Prepare`输出，不生成新备份、不上传活库、不删源。固定本应用/本人凭据，源/状态/返回目录物理E且私有、拒绝联接/同步目录；原清单SHA及全部密文长度/SHA先核，source句柄全程禁止写入。分片4MiB、单文件保守≤4GiB；MD5只满足协议分片校验，最终可信原清单SHA256决定内容完整性。

1. `-Action Status`只显示范围/到期与恢复标记，不输出令牌。确需刷新时显式`-Action Refresh`；发送前落in-flight、成功响应先DPAPI耐久pending再原子提升，先清attempt最后清pending。未知响应不重试一次性旧token，待重新授权；已有pending可无网络恢复。不为检查完备性提前消费真实refresh。
2. `-Action Upload -ManifestPath <原清单> -ExpectedManifestSha256 <原SHA> -TransferDirectory <新E私有进度目录>`。每次恢复始终使用同一组三参数；固定应用目录/原始uploadid/片索引及MD5，确认一片才记账。create发出前持久不确定标记；重入先查确定路径，已有文件严核长度/分片/身份，只有官方确定不存在才以原任务和rtype=0继续，不盲覆盖。真实precreate可不回显path；若回显存在必须精确吻合，之后所有请求仍绑定原path/size/parts。
3. `-Action Download`沿同组三参数，独立取元数据及下载；禁自动跨域重定向，只允许受信HTTPS百度PCS主机。中断保存实际已收前缀；重入先核前缀SHA，仅回截本次未提交尾部，严格206/Content-Range。未经本工具记录的已有文件/partial不能当云来源，最终全SHA吻合才定名。
4. 再用原`VerifyReturned`解密/核原归档、完成清单和raw proof；其offline回执不改，由独立`cloud-receipt.json`组合证明。传输器本身永不删除服务器/本地源、建计划任务、生成业务key或把下载成功冒数据库恢复完成。总预算默认300秒、单请求默认120秒且均显式可调；超时保进度，不把工具超时当授权截止。

验收：`scripts/test-l12-baidu-netdisk.ps1`49项纯合成/无真实网络，成功后精确删除自有可再生夹具。独立审查与原失败结果保留；实际4文件8,396,257B/3片、独立下载、人工2MiB已验证前缀的真实Range及解密tar成员SHA通过，非多GiB/自发断网/真实refresh实测。唯一`artifacts/server-health-20261029/cloud-storage/baidu-resume-20261030/acceptance.json`；仍先完成业务恢复钥匙独立托管，再实际转存旧8ec组并按原保护条件另处置服务器同内容副本。业务上传、服务器删除和空间释放仍0，先前暂不部署不变。

业务钥匙：人类已明确选择由Main生成、由本人独立保存。唯一`baidu-resume-20261030/business-recovery-key.json`记录E私有恢复文件与DPAPI工作副本/熵标签、公开recipient和自测结果；私钥正文不得写日志/Git/同步盘/备份网盘。恢复文件须由人类另存密码管理器或离线介质并确认，之后才开始真实转存；本机DPAPI绑定机器/用户，不是独立灾备。待交付明文文件不可提前删除或重复生成新钥匙，后续只复用此状态。

## 2026-10-30 官方接口小文件链已接通，生产大备份边界不变

- 应用124583157“十二军团私有备份”个人用途已创建并上线。人类明确批准basic/netdisk、E盘本机加密凭据保存及5KB合成往返，现有令牌在`E:/Legion12-ColdStorage/private-baidu-api-124583157/oauth.dpapi`，Windows DPAPI CurrentUser保护，目录仅本人/SYSTEM/管理员；不在源码、普通日志或同步盘保存令牌，不提取网页登录cookie。DPAPI绑定当前Windows用户与机器，不是跨机业务恢复钥匙备份。
- 4个合成文件共5192B已真实上传至`/apps/十二军团私有备份/l12-pilot-4f6b887713d7452bb72d8d8cdd6f3138`，再由独立文件信息与下载请求回到E新目录。4件密文字节/SHA及原始清单SHA均一致，原校验器完整解密归档/完成清单/raw证据通过。独立云来源与内容验证分别留证，旧离线回执不改成云通过。唯一`D:/GPT/Legion12/artifacts/legacy-c-entry-20261016/artifacts/baidu-api-20261030/acceptance.json`；截图/中间件实际D，返回/解密和凭据实际E。
- 仅小文件资格，不代表多GiB稳定续传、刷新令牌更新、业务恢复钥匙托管或真实数据库恢复已通过。当前两个接入/试验脚本保artifact，不是通用已验收生产搬运工具；不新增定时任务、不公开共享、不上传真实备份、不删除服务器副本，实际释放0。临时RSA转交钥匙、公钥和加密中转件已在最终DPAPI读回后精确清理，正式访问凭据保留。
- 后续按下方既定冷热顺序：先完成大文件续传和业务钥匙托管，再处理8ec完整备份及其原proof；保最新两组/失败关联/唯一恢复资料。人类暂不部署仍有效，不能借转存重启服务或变更维护。旧“API未通”段落为10月29日过程状态，以本节为准。

## 2026-10-29 服务器冷热分层与百度网盘归档

人类指定百度网盘，要求不影响本机正常使用；桌面输入暂停。后续以官方开放平台授权后的非桌面传输为主，不能将“客户端已登录”当作API授权，不读取客户端cookie/token。官方入口为 https://yun.baidu.com/union/home 。当前只完成离线加密/回读工具及20项真实age合成测试，未接通网盘API、未上传/下载真实数据，不能宣称云链完成。

### 本次容量依据与优先级

有界只读观测在`artifacts/server-health-20261029/cloud-storage`：系统盘62.24GB总量、可用10,445,492,224B（9.728GiB），距既有10GiB发布要求差约278MiB；`/www`可用11,756,662,784B。分批元数据时间不同、目录父子重叠，下面不作精确df恒等式或双重累计。

| 分类 | 本次规模 | 处置方向 |
| --- | ---: | --- |
| 正式运行目录 | 9.13GB，含matches.db逻辑6.89GB、上传媒体分配1.80GB | 运行库/WAL、当前媒体和索引留本机；不迁网盘、不复制活库冒一致备份 |
| 已完成运行备份 | 17归档合计19.09GB，分布系统盘及/www | 保留最新af/d557两归档约6.62GB及失败关联；先验证旧8ec归档3.20GB的冷转存 |
| `/var/backups`两棵历史恢复组 | 21.68GB，非上行17归档的重复统计 | 19.38GB login-memory组混合程序/探针/真实恢复库，2.30GB restore组含原归档/清单；先对齐原清单再分类，不能整树按缓存删或盲上传 |
| 系统、日志和兼容资产 | /usr2.80GB、/var/lib0.77GB、/var/log1.07GB等 | 系统依赖保留；日志/旧静态仅按已有引用和保留策略另验，不为凑空间清业务 |

根直接文件与目录元数据另有约2.15GB未分类，不能擅称swap；并非已解释所有系统占用。两棵展开恢复副本此前与旧清单不符的事实继续保留，不能凭名字判冗余。

建议顺序：①先用合成小组完成官方API上传/独立下载；②用已有持久raw proof的旧8ec组打通真实备份，保留E私有副本并做全SHA/归档恢复核验；③仅在最新两份/失败关联/恢复依赖复核后，沿既有长期授权独立处理服务器同内容副本；④逐组对齐两棵历史恢复树，唯一恢复资料转冷、已证明可再生的程序副本才删除，不无限归档垃圾。8ec单组退役潜在增加约2.98GiB、系统盘约到12.71GiB，当前释放量仍为0。建议运维目标15GiB以容纳下一份约3.3GB备份，不修改现有10GiB发布门槛。

### 已完成的离线管线与未完成边界

- `ops/windows/L12CloudArchive.ps1`要求PowerShell7及明确固定SHA的age便携工具。`Prepare`只接已完成的本地不可变归档与显式原证据清单，主归档、输入清单和全部raw proof分别加密；内容哈希命名、同内容去重、原字节/SHA/长度前后保持，不重新压缩主归档。
- 新outbox和明文还原目录只能物理E，创建后先设置仅当前用户/SYSTEM/管理员三主体的私有权限，不改父目录或源权限；拒绝覆盖、链接、已知/声明同步目录和路径逃逸。私钥不得进入F盘同步目录或密文组，生产工具不生成或输出私钥。
- `VerifyReturned`用本地保留的原清单SHA，对独立返回目录逐件密文核验、解密和明文SHA/长度核验；证据少一件就整组失败。它只证明内容，不证明文件真从云端下载，真实云传输回执需另有接口/客户端下载证据；不能据本地复制测试删除源。
- `scripts/test-l12-cloud-archive.ps1`实际官方age通过20组，含缺proof、篡改、错钥匙、覆盖、清单、去重、ACL、源不变及路径拒绝。原8组后QA误用自动变量的失败保留，不算产品RED。Main独审/AST/最终SHA记录在`cloud-storage/pipeline/main-acceptance.json`；这是字节运输资格，不是正式SQLite恢复演练。
- age1.3.2 ZIP由[官方发布清单](https://github.com/FiloSottile/age/releases/expanded_assets/v1.3.2)固定SHA `F48D8F8F9EBE903AB5027ED067652F2CC1DB94BC206976430133B905DCD8E8C7`，只提取两个便携程序到D。已核整包SHA和实际版本，未宣称额外Sigsum验证。PowerShell直接原生调用重复argv0的本机问题保留；工具统一显式ProcessStartInfo参数。
- 真实业务恢复密钥及第二份离线托管尚未建立，禁止用合成测试key做业务备份。网盘当前显示约6.7T/14.0T，仅作容量观察，不新增付费资源、自动任务或共享链接。

### 云管线自动化编排（2026-11-06）

- `ops/windows/Invoke-L12CloudStoragePipeline.ps1`把策略预检、源文件字节/SHA绑定、官方API上传、独立下载回读和收据写入串成一个有界流程。默认`Plan`只生成D盘计划收据；`Apply`必须拿到云端`cloudProvenanceVerified=true`及完整回读状态，才能进入源文件退役判断。
- 源文件只有在策略条目声明`retireSourceAfterCloudProof=true`且调用者额外传入`-AllowSourceRetirement`时才会删除；删除前再次核对字节数和SHA，删除后确认路径消失。任何失败、超时、锁冲突或云端证明不完整都写入`*.failure.json`并保留源文件。
- `ops/windows/Register-L12CloudStorageTask.ps1`提供显式的Windows任务登记器，默认只登记每日`Plan`任务；`Apply`任务同时要求`-AllowSourceRetirement`。本批没有登记真实任务，也没有发起在线上传、下载或删除。
- `ops/windows/cloud-storage-policy.example.json`只是一份禁用示例，真实策略必须放在D/E受管路径并填入独立核验的manifest SHA、源SHA和字节数。凭据继续只读E盘私有路径，不自动刷新OAuth，也不把C盘或同步目录当作输出。
- `scripts/test-l12-cloud-storage-pipeline.ps1`覆盖计划收据、源文件保留和Apply退役开关拒绝；测试只使用D盘合成源及既有E盘清单，不写入E盘。

已尝试正常客户端：许可先超时，后可读登录文本，但两次画面捕获超时、点击geometry不可用、Tab焦点不前进；不绕过安全软件。用户询问后台运行后，按Windows官方前台限制暂停桌面交互，转向官方API接入；本轮服务器/维护/删除/云上传下载均为0。

## 2026-10-22 稳定测试发布后的单次生成缓存收尾

4ddd稳定包与独立测试部署已验收后，只删除本轮已结束租约的`cache/primary/stable-content-release-20261022/dotnet`：513文件、958,493,229B逻辑量（约0.89GiB），未测分配量，不与下方20.60GiB重计。精确物理D/零联接/零数据证据风险后重验发布包SHA，删除后原目标不存在；原始源码、包/卡图归档、TRX/失败证据、history-summary热宿主及在途教学QA均保留。可重新构建，不搬E再留一套。回执stable-content-release-20261022/closed-build-cache-cleanup.json。

## 2026-10-22 重复原生符号清理与历史归档转存

收尾又按两份精确清单清除当前源码目录的18个同类原生PDB、716个额外Vite前端产物，以及三份未使用Debug配置的437文件；Release配置、已验收热前端和818441热宿主全保留。四批合计1399文件、22,122,629,836字节逻辑量（约20.60GiB）；前三批962文件测得分配21,194,591,728字节，最后Debug437文件未测NTFS分配，不能把其逻辑量冒充物理量。D最终约25GiB可用；下面18.10GiB为前两批小计，不另加到20.60GiB。

门禁暴露审计脚本的重复工作：旧实现即使Scope=Active，也先算全部9项历史app/cache/artifacts盘点，再丢弃该结果。现仅Inventory运行原9项，Active直接测原18项活动预算，所有阈值/Strict/路径/联接和兼容保护不变。原11项及真实路径拦截/负控通过，不能再为普通源码检查重复扫描未变历史树。最终总回执为 `audit-20261022/cleanup-batch-final.json`；原 `cleanup-main-verification.json` 仍原样保留为前两批及线上转存读回，不改旧回执数字。

用户在只读盘点后明确要求按计划推进。本轮两份冻结清单只删除228个可恢复的第三方 `libSkiaSharp.pdb` 副本：生成区126个、旧工作树Git忽略输出102个，逻辑量与已测分配量均为19,432,132,608字节（约18.10GiB）。不与10月19日等历史批次相加冒充本轮释放；两份意图→删除日志、逐文件SHA/身份/单链接/修改时间及无占用检查均保留。主NuGet三架构原件和包、818441/39A26DED热宿主、源码/Git、失败记录、真实数据库、原始卡图和全局Codex会话不动。删除副本可从保留原包恢复，不另存一套大副本。

线上仅把10月11日三份历史恢复压缩归档及10份原清单/回执转存至 `E:/Legion12-ColdStorage/server-backups/old-recovery-20261011-offload-20261022`。13项逐SHA校验、私密权限（本人/SYSTEM/管理员）读回后，仅移除三个精确服务器归档，合计4,199,822,358字节（约3.91GiB）；未解包或执行旧资料。服务器系统盘最终约12.89GiB可用，D约22.49GiB可用，盘面有其他进程波动，不能把整段盘面变化都归因于本次操作。最新两组正式备份、当前运行库和恢复原清单/脚本继续保留。

两组展开恢复副本未能与旧清单一致：初始组内容不符、容量组成员不符；全部展开树仍保留，不能称已证冗余。此前传输中的0字节目录显示并不能证明停滞；关闭后实际有1,167,949,824字节片段，已保留纠正记录并续传，最终整SHA通过才转为完整归档。远端删除后缺回执时先只读核对，不盲重放。

防复发：根 `Directory.Build.targets` 对本仓库.NET项目的未来build/publish（含NoBuild与Store分支）仅排除 `SkiaSharp.NativeAssets.Win32` 的原生 `libSkiaSharp.pdb`，每份输出约244MiB；DLL、自有PDB和其他资产保留，主依赖包不改。需调试原生Skia时显式设 `L12IncludeSkiaSharpNativeSymbols=true`。外部生成的独立宿主须显式导入该策略，不宣称所有旧输出或所有外部宿主已覆盖。185断言/30项（微型实际复制＋三项目真实SDK资产解析）通过；不是完整产品编译/发布验收。

旧 `ops/windows/maintain-l12-storage.ps1` 的年龄/份数删除实现已停用，8项否定用例确认默认与Apply均在扫描前拒绝。统一使用受保护入口，不能继续推荐旧策略。证据在既有 `artifacts/storage-output-routing-20261016/audit-20261022`：`cleanup-main-verification.json`绑定两批原回执、E转存和最终线上读回；本轮不部署、不改维护、不写业务统计。最终读回另发现两服于06:42:16 UTC正常停启（非主机重启，发起方未确定），版本/DLL仍546187bc/818441；保留首次PID不匹配记录，不伪称整个观察期间PID连续。

## 2026-10-19 Git引用恢复与响应验收临时副本收尾

后续Git只读检查发现当前分支的松散ref为41字节NUL。先独立备份ref、HEAD、index、reflog与packed-refs，核对822提交对象及reflog；隔离坏ref后显露旧packed值c598，首次create-if-absent正确拒绝，随后以该精确旧值CAS恢复822。索引SHA完全未变，没有reset、检出、源码覆盖或远端写；损坏成因未知，不归因于磁盘、攻击或前轮清理。回执git-ref-recovery-20261019/receipt.json与原坏字节均保留。

响应教学本轮四份独立QA缓存均已确认浏览器与本地host退出；逐项物理路径、无联接/保护标记、无精确路径进程引用后，只删除tutorial-response-ui-r1至r4。共2514文件、逻辑2448455205字节（约2.28GiB），可重新生成；成功与失败报告、截图、transport和来源SHA继续留在artifacts。没有删除共享热构建、未解决平台测试目录、真实业务数据库或E盘归档。唯一response-qa-cleanup-20261019.json为本次新增清理，不与下文25.30GiB重复计量。

最后r5/r6及单独设置画面QA共1747文件、逻辑1819171796字节（约1.69GiB）在同样预检后精确删除，notification-response-final-qa-cleanup-20261019.json独立绑定三份原报告SHA。两轮合计4267627001字节（约3.97GiB），不是逐文件NTFS分配量；原失败、成功截图和报告均保留，不向E盘搬运冗余。

## 2026-10-19 本地可再生编译副本清理

本轮仅处理缓存和C盘历史资料中具名的旧bin/obj，不迁移或清空历史父目录。实际删除179目录、11478文件，逻辑27165566337字节（约25.30GiB）：C盘64目录3560926922字节，D盘115目录23604639415字节。清理期间盘面空闲C增加3565477888字节、D增加23623622656字节，E不变；盘面变化含其他进程波动，不冒称逐文件NTFS分配量。删除的是可重建产物，回执不是文件备份。

预览以SHA冻结，逐目标复核物理祖先/后代无联接、旧构建签名、文件集合/时间/大小、独占读取与SHA；检查无构建/运行进程后删除。四处失败/恢复场景编译目录额外保留，20处不符合条件或无权读取的目录不处理。首次预览遇赛事.private拒绝读取即停止，零删除；后续仅跳过该目录，不改权限、不绕过访问限制。当前源码、Git、热构建、数据库、完整日志/截图/失败TRX、12条教学证据及未解决测试临时树均保留，四个C盘兼容入口未变。

清理与独立读回见既有流程目录D:/GPT/Legion12/artifacts/storage-output-routing-20261016/local-tidy-20261019-result.json及local-tidy-20261019-verification.json。最新盘面约C13.8GiB、D39.1GiB可用。约46.6GiB的primary/temp含大量未逐项证成冗余的历史测试数据，本轮不以年龄或“temp”名称为由删除；E不接收新的冗余副本。本次无应用代码、部署、服务器、维护或Bug终态变更。

## 2026-10-16：E 盘长期冷资料安排

用户最新明确：冗余内容直接删除，不靠无限搬往E盘延续膨胀。任务结束先区分可再生输出与独有资料：已过期的bin/obj、重复下载缓存、废弃复制副本按精确清单删除，只留必要的精简验收记录和当前热构建；E只接收确有长期价值的冷资料。源码、业务数据、必要回退/恢复包和未解释的私密证据不按年龄推定冗余。

本轮因此停止D:/CodexWork/test-output整包迁移，保留原始文件哈希清单；直接删除14个9月bin/obj及1个旧NuGet缓存，逻辑8.982GiB，清除E上未完成副本4.224GiB。分别观测D空闲增加约8.99GiB、E约4.23GiB，盘面波动不冒称精确文件分配量；原目录的日志和测试数据库未删。回执redundant-legacy-deletion.json completed，删除的构建可重建/依赖可重取，废弃副本不再保留。

新增输出的防复发入口是 `ops/windows/L12GeneratedStorage.ps1`：自建验收在创建前调用 `Assert-L12GeneratedPath`，解析所有祖先联接后拒绝物理C；扩展DOS路径先规范化，设备/UNC别名失败关闭，不能借前缀绕过。构建初始化对任务缓存、共享依赖、验收和归档根同样检查，统一TEMP/TMP/TMPDIR。只读源文件不受限制。17项限定对抗检查接入原存储生命周期回归，不能只看路径字母声称已迁移。

旧C父目录已于2026-10-16 16:33在用户退出Codex后完成离线改向：artifacts/tmp/.tmp指D，outputs指E。真实回执 `offline-entry-routing-20261016T083347-3ba0a8169c2d4c46a886ac1910ff6fbc.json` SHA ADFAE72D，Main独立读回88根文件SHA、189历史联接及四个新任务的真实落点。历史子目录仍经联接引用C上的 `.c-preserved-20261016`，不能把这些原件当重复副本删除；旧子目录不是追加产物根，新任务用新目录并先过物理守卫。此次仅改入口、不整包复制、不额外声明释放容量。证据根 `D:\GPT\Legion12\artifacts\storage-output-routing-20261016` 的combined-acceptance.json另绑定同源17守卫/7508规则/1771平台零失败跳过；首次在线重命名、预算、缺python及拆分执行器的失败回执均保留，不反复运行已完成切换或全套测试。

用户明确允许大容量长期文件放到 E 盘，并批准将 C 盘 `admin-f8-next-20261014`、`formal-release-20261015` 两批验收资料完整迁移、保留原路径。冷资料物理目标为 `E:\Legion12-ColdStorage\20261016`；此安排是下文旧“全部物理文件统一 D 盘”规则的明确例外，不改变活动源码、热依赖、最新发布资料或运行数据库的位置。

迁移必须先完整复制，再逐文件验证 SHA-256、文件集合、源稳定性和实际访问规则，建立原路径兼容联接并读回后，才移除已验证的原盘同内容副本。文件由目标本地创建账户持有，不要求转移所有者或系统审计权限；每项原始访问规则仍逐项核对。链接、特殊子目录权限、正在使用或无法确认的内容单独保留，不整根跟随联接、清空或重跑失败删除。

本次盘点、逐文件清单、失败与完成回执在 `C:\Users\neptu\Documents\ChatGPT\Legion12\artifacts\disk-cleanup-20261016`；只有对应 `status=completed` 回执可视为已迁移。保留原回执，不把复制中或失败记录改写成成功。E 盘归档及其兼容联接不加入普通缓存自动删除范围，今后清理仍需核对真实物理目标。

全局 Codex 会话不是冗余，应用运行中不迁移或删除；唯一备份、私密业务证据、原始卡图、当前源码/依赖、近期发布与失败证据继续保护。旧构建仅在具名白名单、无源码/数据库/日志/证据、旧日期、无进程占用和独占读检查通过后，按可重建输出清理；文件逻辑量与实际盘面空闲变化分开报告。

## 2026-10-03 15:14：当前候选额外Debug输出清理

完整Release首轮活动预算阻断，服务端bin约1059.7MiB、平台测试bin约1070.9MiB超过各600MiB预算；规则bin540.6MiB未超。未调整阈值，逐项验证无运行构建、Git忽略且无源文件/数据库/失败证据、普通路径无联接后，仅删除服务端及平台测试的两份bin/Debug，Release保留。260文件逻辑1117721221B，D空闲57010913280→58129289216B，约增加1.04GiB；本项未独立采NTFS分配量，盘面差额可能含其他进程，不能冒称精确物理释放。candidate-extra-debug-cleanup.json完成、源码不变；同8fbd候选随后完整Release通过。与旧18目录3.34GiB不重复，合计盘面约4.38GiB；源码/旧脏树/分支/私有副本/正式与回退制品继续保护。

## 2026-10-03 15:00：旧后台脏树归档后清理可重建输出

两棵旧树`admin-optimization-p1-1`与`admin-optimization-p1-1-final`各22项未提交文件独立归档。保留各自HEAD/分支/暂存和未暂存补丁、工作文件SHA与压缩源文件；解包22/22哈希核对，并用独立临时Git索引验证补丁可恢复当前内容。两棵仅18/22文件相同，不能视为同一冗余副本。归档在`D:\GPT\Legion12\archives\storage-20261003-admin-diffs-v3`，原源码、索引、Git及分支不移除、不重置。两次归档工具错误均发生在源文件变更前，原过程目录保留，只有v3 completed=true是成功证据。

Main逐项复核18个旧树`bin/obj/dist`及Vite测试临时输出：Git忽略且无受跟踪文件、无数据库/PINNED/凭据、全路径及后代无reparse、无指向旧树的进程、所有文件可独占读。当前候选和正式/回退/测试包不在白名单；node_modules联接不遍历、不删除。实际清理18目录、1620文件，逻辑3579049769字节，独立去硬链接/读取NTFS分配量3582333400字节；清理期间D空闲增加3582545920字节，约3.34GiB，C无变化。盘面差额可能含其他进程变化，分配量才是所删文件口径；归档产生的额外占用单列不抵消或重复此前清理。

清理后两棵HEAD、索引/状态及44个源码哈希再次与归档相等。源码差异可从归档恢复，删除的输出可重新构建，不保留另一套大构建副本。证据`artifacts/rules-backend-closure-20261003/old-admin-generated-before.json`与`old-admin-generated-cleanup.json`（completed/sourcesPreserved=true）。旧失败测试根、F2私有副本、事故证据、最近两份UI报告、未知目录及公共运行库继续保留；没有清空工作树或全局Codex数据。

## 2026-10-03发布后实际盘点与有界优化

本次正式发布和维护解除实际完成后，Main按物理根目录遍历，跳过每个reparse目录/文件，使用卷序号+文件索引去重硬链接，并读取文件实际分配量（压缩/稀疏文件使用GetCompressedFileSize）。两次扫描错误0、重复硬链接0；目录联接只记录目标、不重复遍历。此口径不包含NTFS元数据，也不能推断项目根之外的硬链接归属。

| 项目目录 | 优化前逻辑/分配 GiB | 优化后逻辑/分配 GiB |
| --- | --- | --- |
| C盘旧项目根 | 23.253 / 23.539 | 22.356 / 22.640 |
| D盘项目物理根 | 149.197 / 149.530 | 142.098 / 132.444 |

分步实际空闲变化：9处旧NuGet packages与保留的cache/primary/nuget/packages逐文件SHA256一致，清理后C盘+0.90GiB、D盘+7.13GiB；197个旧query-bounds合成夹具文件采用可逆NTFS压缩，197/197内容哈希保持、删除0，D盘另+9.97GiB。以上不重复计入此前10个bin释放的C2.61/D10.44GiB。最后实际空闲约C18.07、D55.51GiB；外部进程占用会造成少量波动，不把盘面全部变化归因于本次清理。恢复旧依赖可按清单从主缓存复制或重新restore，压缩夹具可逐文件compact /u还原；不可回写运行数据库。

证据均在D盘artifacts：storage-audit-20261003.json、storage-temp-audit-20261003.json、storage-audit-after-20261003.json、cleanup-duplicate-packages-20261003.json（逐文件恢复SHA256）及compress-closed-query-fixtures-20261003.json（逐文件前后SHA256）。具体操作脚本同目录；没有修改通用治理脚本、业务代码或热缓存默认策略。

实际膨胀来源及仍保护的范围：

- 优化前D盘cache约87.02GiB，primary/temp约46.13GiB，其中match analytics约20.36GiB、lc02约5.61、lc01约5.11。MatchAnalyticsTests.TestDirectory每次生成独立目录，query-bounds用5万行合成数据但没有目录清理；长链夹具有finally删除，却可能因SQLite池/句柄失败而残留。上述是源码和目录相互核对，不把所有目录视作可删成功证据。本次只压缩闲置旧查询库，最新和失败内容均保留。
- D盘app约24.85GiB、worktrees约20.38GiB；C盘tmp约13.33GiB，多套历史验证树和各自构建/依赖副本叠加。规范app脏树、公共Git、.runtime、未收口及未知工作树全部保留；未删除分支或重置规范工作树。应先按提交归属归档未提交差异，再另定逐树白名单，不执行整根清空。
- 历史NuGet副本是实际复制，不是硬链接虚计。只删了与主缓存同哈希的9个packages子目录，父目录、源码、HTTP日志、报告、备份仍保留。当前主缓存、最新编译、运行库和Codex/Adobe进程未终止或压缩。
- 正式45b65e47、回退d1659fa3、测试934a68c6发布包、卡图依赖、校验备份、F2真实隔离副本及损坏拒绝/失败证据全部保护。全局Codex会话和跨项目运行文件没有处理。
- 现有旧容量预算将热运行库/历史事故数据与可重建缓存混计，不能因OVER就直接删。后续建议分别预算源码、当前运行、依赖、成功证据、事故保留及隔离副本；逐测试补清理责任、SQLite池释放与有界重试，失败夹具保留最小复现和哈希。此段只是建议，不自动立项、改测试或削弱门禁。

## 2026-10-03第二步执行及防复发边界

两棵已关闭、无脏差异且提交已进入主线的C盘验证树已归档，归档哈希、Git恢复引用和非强制移除回执在 `D:\GPT\Legion12\archives\storage-20261003\closure.json`：C盘实际释放约0.213GiB，D盘归档成本约0.171GiB。第三棵后台验证树实际仍有22项暂存差异，未删除。

旧 `server-backups` 和 `.cache` 已逐文件核对后迁至D盘，在原精确路径保留兼容联接；两次操作合计C盘空闲增加约3.561GiB、D盘占用增加约3.633GiB。这是转移而非总容量释放。第二项曾因复制原目录所有者权限失败，在确认目标为空、来源完整之后，仅恢复有效访问权限并完成全部内容哈希核验；未盲目重跑删除。回执为 `artifacts/relocate-c-legacy-storage-20261003.json`。

当前候选三个项目的可重建 `bin/Debug` 已逐文件记录后删除，同项目 `bin/Release` 和源码保留，D盘实际释放约1.57GiB；证据 `artifacts/clean-candidate-debug-builds-20261003.json`。恢复方式是从保留源码重新构建Debug，不是旧文件备份。

测试入口开始使用单次自有临时根：只有实际测试进程退出，且本次TRX证明总数大于0、全部执行通过、失败和跳过均为0，才可删除该根。失败、空运行、丢失证据、目录联接或锁定情况均保留；TEMP/TMP/TMPDIR一致，规则与平台真实测试宿主核对隔离。CI保持完整两个测试项目，不削减门禁。成功记录小型计数回执；Release原有完整TRX按原预算保留。本地合成生命周期8场景、容量审计11项、清理及发布门禁专项已通过；完整Batch与干净Release以最终回执为准，不能据此宣称已发布。

## 活动项目物理根与冷归档例外

活动项目文件位于 `D:\GPT\Legion12`，具体工作树以 AGENTS 当前指派为准。获明确授权的长期冷归档可依上文迁至 E 盘并保留兼容路径；下表是既有 D 盘逻辑布局，不要求已迁移的冷资料再复制回 D。迁移完成后的结构为：

| 目录 | 用途 | 保留策略 |
| --- | --- | --- |
| `app` | 唯一可修改 Git 工作区 | 永久；不得复制为新的开发仓库 |
| `workspace` | 兼容旧工具的目录联接，目标为 `app` | 仅联接 |
| `source-library` | 原始卡图、表格、规则资料、TTS 脚本 | 永久；按来源归档 |
| `references` | GrandUMI、HeroRush 等只读参考 | 仅保留当前参考版本 |
| `tools` | .NET、NuGet、迁移辅助工具 | 同版本只保留一份 |
| `cache` | 当前依赖、任务临时目录及历史夹具 | 超预算只触发审查；未知、失败、仍使用内容不能删除 |
| `temp` | 有明确归属的临时文件 | 必须有成功关闭证据、足够保留期且未被进程使用；仅年龄不构成清理授权 |
| `artifacts` | 测试、网络计量、部署制品 | 成功测试至少2份；失败/未知/PINNED保留；部署保护正式、回退、测试、待发布和最近2份并集 |
| `archives` | 旧脏工作树的必要恢复资料 | 保存补丁、清单、哈希，不保存完整依赖/构建物 |

## 容量门禁

运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\audit-l12-storage.ps1 -Strict
```

默认预算重点限制：活动工作区 2.2 GiB、卡图 650 MiB、`node_modules` 220 MiB、测试产物 500 MiB、部署产物 700 MiB、缓存 1.2 GiB。保留当前开发工作区的一份 `dist/bin/obj` 热构建，以支持增量编译和正在运行的预览；不批量删除它们。`dist` 上限100 MiB，包含约60 MiB从public复制的官方桌垫、卡背等素材，原5 MiB上限不适用于完整产物。

以上为默认Inventory总量盘点；历史总量仍可能超标，不能删除保护数据来刷绿。开发门禁另用 `-Scope Active -CandidateRoot <精确候选>`：源码、候选前端依赖（共享联接按唯一真实目标计量）、共享包及HTTP/npm/corepack缓存、任务temp/dotnet-home、三个项目bin/obj、两个前端dist、自有测试临时与回执分别预算。每个项目bin600MiB基于单一热配置约530–541MiB实测；同时保留Debug+Release超限。普通源码和清理输入拒绝联接，依赖联接的只读计量不构成目标清理授权。

卡图只保留两类永久数据：`source-library`中的原始归档，以及`D:\L12-assets\published\current`当前完整内容寻址版本。Git当前树、前端`public/cards`、发布包和服务器运行目录均不得再保存旧PNG副本；Git历史不做破坏性改写。服务器只在新版本线上校验通过后清理非活动内容哈希版本和旧`/cards`目录。

清理先预览，确认后执行：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\clean-l12-generated.ps1
# 核对服务器 deployment-info.txt 后，填写完整40位哈希；不能沿用上次发布值。
.\scripts\clean-l12-generated.ps1 -ProductionCommit <线上提交> -RollbackCommit <上一回滚提交> -TestCommit <测试服提交>
# 审查本次精确列表后，同样参数加 -Apply。待发布版本通过 -PendingCommits 显式保护。
```

脚本只处理 `D:\GPT\Legion12` 内明确的可再生目录：拒绝任意祖先/子孙目录联接；无法读取进程信息时停止；活跃文件跳过；应用前再次核验。没有完整正式/回退/测试哈希即跳过部署包清理，保护包及卡图依赖必须先验证清单和哈希。只删除已被完整合法旧清单引用、且不再受保护的卡图包；孤立未知包、残缺暂存目录不删。成功证据要求非空阶段全部显式通过，未知/失败/PINNED仍保护。每次删除在 `artifacts/cleanup` 保存文件路径、大小、SHA256和执行状态；这些日志用于核对，不是文件备份，旧二进制需从对应提交与原素材重新生成。

旧独立验证目录只接受显式 `-ObsoleteVerificationDirectory verify-日期-名称`，必须已人工确认过期、超过24小时且只包含JSON和归档包。不自动删除源码、运行数据库、secrets、会话文件、原始卡图、其他工作区、依赖和热缓存。根目录严格使用实际物理目录，不能传入兼容联接。

2026-09-05维护已清理12个旧发布目录、2份不再引用的旧卡图压缩包和 `verify-20260903-prompt`，合计约2.17 GiB。保留 `8ba286b` 线上版本与 `9af7b28` 回滚版本及 `910b3449…` 卡图包。详情见 `docs/HANDOFF.md`；后续维护必须重新获取版本。

## Codex 与 VPN

本项目的长会话 JSONL 曾达到十余 GiB；完整历史派发给多个子任务，会重复上传大量上下文。项目规则因此禁止 `fork_turns="all"`，只允许无历史或最小窗口。

Codex 会话属于全局应用数据，其中同时包含 Legion12、HeroRush 和其他任务，不能归入任何单一项目目录。关闭 Codex 后，将全局 `sessions` 目录统一迁至中立位置 `D:\GPT\CodexData\sessions`，并在原位置建立目录联接。这样既释放 C 盘空间、保持 Codex 原路径可用，也不会把其他项目数据混入 `D:\GPT\Legion12`。

本次迁移已把完全闲置的日期目录搬到 D 盘；当前正在写入的主任务必须等 Codex 关闭后再收口。关闭应用后从普通 PowerShell 运行：

```powershell
powershell -ExecutionPolicy Bypass -File D:\GPT\Legion12\app\ops\windows\finalize-l12-codex-session-move.ps1
```

Codex 仍在运行时可加 `-PlanOnly` 只读预览。正式执行会先拒绝正在运行的 Codex，保留 HeroRush 等已有外部目录联接，验证冲突文件哈希后才删除重复副本，兼容迁移早期误放在 `D:\GPT\Legion12\codex-session` 的会话，最后把整个全局 `sessions` 路径替换为指向中立目录的联接。目录联接创建完成后不需要持续管理员权限。

网络计量：

```powershell
powershell -ExecutionPolicy Bypass -File .\ops\windows\watch-l12-network.ps1
```

日志写入 `artifacts\network`，分别记录上传与下载增量，便于识别下一次突发流量方向。脚本不记录访问内容，也不会自动断开 VPN。

## GitHub Actions

推送与拉取请求只执行规则测试、平台持久化测试及前端构建。Linux 发布包仅在手动运行工作流或推送 `v*` 标签时生成；发布脚本对可选 `runtimes` 目录作存在性检查，并输出明确的制品大小错误。
