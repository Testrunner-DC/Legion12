# 无人值守定时部署复盘与修理台账（2026-12-18）

本批编号 **UA-01 至 UA-08** 对应协作者 2026-12-18 复盘建议的 DEP-01 至 DEP-08。
（2026-12-17 的发布工具批次已使用过 DEP-01 至 DEP-12，编号含义不同，不能混用。）
范围：发布工具、看门狗脚本、文档与离线验收；不改产品代码、不动线上状态、不删除任何现有快照。

## 一、事实与时间线（2026-12-18 正式部署）

| 事件 | 北京时间 |
| --- | --- |
| 开启维护 | 04:01（`maintenance-0400.json` 记录 04:01:20，配置版本 202） |
| Windows 开始更新 Codex，要求关闭目标应用 | 05:03:53 |
| Codex 停止传输，桌面应用容器销毁，更新失败 | 05:03:54 |
| 计划开始部署，客户端已退出 | 05:30 |
| Windows 重新启动 Codex 进程 | 10:22:36 |
| 实际收到部署调度 | 10:23（约 4 小时 53 分钟延迟） |
| 整合并开始验证 | 10:28 |
| 完整验证结束 | 11:10 |
| 正式切换开始 | 11:24 |
| 恢复开放 | 11:37（`publish.log`：`maintenance/end 202 -> 203`） |

- 总维护时长 7 小时 36 分 08 秒，其中约 4 小时 53 分来自部署任务未按时启动（宿主机调度层，见 UA-01）。
- 本批 4 次额外授权申请：3 次公开推送（ec6e7589、3d4e5f7a、89650c4e）与 1 次正式服历史快照清理；最后仍产生第 4 个提交 6c774a58 并由自动审批放行。
- 容量：10:32 前系统盘可用 13.74 GiB，发布最低需求 15.54 GiB；退役一组（9ddda1cf5cd0-20261210T230237Z，4.44 GB）后 17.87 GiB。部署后快照 6 组（本次新增 4.49 GiB）。
- 自动删除开关：正式服 `L12_PRUNE_RUNTIME_BACKUPS` 默认 0（部署仅统计快照）；测试服和 NAS 冷存的退役授权不自动覆盖正式服。

证据目录：`D:/GPT/Legion12/artifacts/prod-1218-0530/`（STATUS.md、maintenance-0400.json、publish.log、prepare.log、cold-verified.json、retired.json）。

## 二、修理台账

| 编号 | 协作者编号 | 优先级 | 目标 | 修复与现状 |
| --- | --- | --- | --- | --- |
| UA-01 | DEP-01 | P0 | 定时任务延迟根因调查；未启动时有独立发现机制 | 已确认 05:30 本机 Codex 客户端未运行。Windows 更新请求关闭应用，更新失败后，直到 10:22:36 才重新启动，约 70 秒后收到任务。独立告警能力待验。 |
| UA-02 | DEP-02 | P0 | 发布前完整本地验证；发现的问题全部修完再发起推送 | `Invoke-L12ReleaseSession.ps1`：`Prepare` 只要求本地候选干净（`Assert-LocalCandidate`），不再要求 `origin/main==HEAD`；候选尚未推送时以 `-LocalCandidate` 调 dry-run；票据记录 `published`。`Publish` 仍强制远端主线等于候选（`Assert-Candidate`）。`deploy-l12.ps1` 新增 `-LocalCandidate`（仅 `-DryRun` 允许），`deploy-l12-production.ps1` 透传。 |
| UA-03 | DEP-03 | P0 | 整批授权继承；同批不重复询问 | `docs/DEPLOY-HK.md` 新增「无人值守定时部署」固化顺序：冻结候选后只推送一次；平台自动审批拒绝时只提交一次汇总申请，不按单个提交多次申请；复用既有整批授权与 `AGENTS.md` 的长期推送授权。 |
| UA-04 | DEP-04 | P0 | 正式服快照自动退役：最近两组及受保护项保留，其余按规则处理 | `ops/server/deploy-l12-release.sh` 的 `prune_runtime_backups` 改为规则化退役：保留最近 `runtime_backup_keep_groups`（2—20，默认 2）组完整可校验快照、当前快照、`PINNED`（含 `<archive>.pinned`/`.PINNED`）与失败/恢复回执（`runtimeBackup=`）引用的快照；其余仅在服务器存在 `<archive>.cold-verified.json`（`schema=1, verified=true`，绑定同名归档与 SHA256）时才退役；每次部署最多一份；只删压缩包本体，`.sha256`、`.proof.json` 与 `<archive>.retired.json` 回执保留；未知/不完整/链接文件一律保留；15 秒硬时限。`Invoke-L12ReleaseSession.ps1` 的 Publish 默认传 `-PruneRuntimeBackups`（授权批次内启用，回退不启用）。新增 `ops/windows/Invoke-L12RuntimeBackupColdCopy.ps1`（Inventory/Reclaim：下载→核 SHA256 与归档可读→复制 NAS 冷存→复核 SHA→写服务器回执→退役归档）。 |
| UA-05 | DEP-05 | P0 | 维护超时保护：部署任务失联/失败时告警并执行已授权恢复 | 新增 `ops/windows/Invoke-L12DeploymentWatchdog.ps1` 与 `Register-L12DeploymentWatchdogTask.ps1`：宽限期后检查维护开关、`/health`、部署锁与 blocked 标记；部署锁被占用或存在 blocked 标记时只告警不处置；`plan.recoverAuthorized=true` 且 `-Recover` 时只做「结束本次维护恢复开放」或「systemctl start 后核健康」，绝不切换版本、不删数据。 |
| UA-06 | DEP-06 | P1 | 容量提前预检（维护前发现磁盘不足） | `Invoke-L12ReleaseSession.ps1` 新增只读 `-Phase Preflight`：不改维护、不建会话目录，计算 before-build 预算并核对推送状态；`Prepare` 的 before-build 容量门禁在缺口时自动调用冷存转存+退役（最多两份）并重读，仍不足则在维护前失败。 |
| UA-07 | DEP-07 | P1 | 发布候选提前准备 | 同 UA-02：完整 Release 验证与 dry-run 可在维护窗口之前对未推送候选完成；`docs/DEPLOY-HK.md` 固化「先 Preflight/Prepare，再开维护，窗口内只 Publish」。 |
| UA-08 | DEP-08 | P1 | 无人值守部署验收（审批拒绝、网络异常、磁盘不足、执行中断） | `scripts/test-l12-release-session.ps1` 新增用例：未推送候选 Prepare 成功、票据 `published=false`、Publish 仍被拒（`本地/远端` 门禁）；既有 24 组场景保持。其余场景以下表验收项交给协作者在 pwsh 7 + Linux 上复核。 |

## 三、验收标准（协作者复核用）

- 常规定时部署额外人工确认 0 次；平台自动审批无法通过时最多 1 次汇总申请。
- 容量与可预见的发布问题在维护前发现：Preflight / Prepare 在开维护前跑完，缺口自动按规则转存退役，仍不足则提前失败。
- 维护期间不做非必要开发与反复修复：Prepare 完成并冻结后才推送，Publish 只消费已冻结候选。
- 定时任务未启动有独立发现：看门狗在宽限期后告警；授权时可恢复开放。
- 全程保留数据安全检查和回退能力：退役只处理已完整校验并有冷存回执的旧压缩包，保留校验文件与回执；看门狗不切换版本。
- 新增静态/行为核对：
  1. `pwsh -File scripts/test-l12-release-session.ps1 -OutputRoot <D盘目录>`（PowerShell 7.7 模拟通过，见 ua1218/session.log）。
  2. `pwsh -File scripts/test-l12-deploy-behavior.ps1`（PowerShell 7.7 与 Git 自带 shell，78 个隔离服务器场景通过，见 ua1218/behavior.log）。
  3. `bash scripts/test-l12-production-runtime-backup-retirement.sh ops/server/deploy-l12-release.sh <D盘或Linux的临时目录>`（8 组：默认关闭、无冷存回执、合法回执退役一份并保留 sidecar/回执、SHA 不匹配、逐份 PINNED、全局 PINNED、失败引用、最近两组保留；专项未运行）。
  4. `Invoke-L12RuntimeBackupColdCopy.ps1 -Mode Inventory` 只读清单（需要生产 SSH 与凭据，未在本次执行）。
  5. `Invoke-L12DeploymentWatchdog.ps1 -PlanPath <计划>`（未到宽限期应直接返回）。

## 四、未验证 / 待办

- UA-01 已定位到客户端离线。AppXDeploymentServer 事件 603 带 ForceTargetApplicationShutdownOption，9650 记录应用服务终止，419 记录关闭应用要求。桌面日志于 05:03:54.045 停止传输。AppModel-Runtime 217 与 201 分别记录容器销毁和进程重启。WindowsUpdateClient 20 记录安装失败 0x800700E9。未发现同期 Windows 睡眠或重启事件。更新失败的底层原因、未立即重启原因及平台补发机制未定。脱敏记录见私有验收目录 ua1218/host-timeline-1218.json。应以客户端退出为独立告警演练场景。
- 平台自动审批不继承长期授权属平台限制；已通过执行顺序把申请压缩到 0 或 1 次，无法从仓库保证自动审批一定放行。
- 未验证真实 SSH、NAS 和任务计划。UA-05 注册和恢复授权边界待修复，禁止启用。
- 78 个隔离部署场景不覆盖新增快照退役专项。UA-04 按完整文件名排序会受提交号影响，且普通发布默认启用删除，与既有授权范围不符。修复和专项验收前不启用。

## 五、复核后修复（2026-12-18 晚，待复核）

- **UA-04 排序**：`prune_runtime_backups` 与 `Invoke-L12RuntimeBackupColdCopy.ps1` 的候选都只按归档名里的 UTC 时间戳排序，提交号不参与先后判断。合成夹具把提交号与时间戳反向，旧的名排序会失败；`scripts/test-l12-production-runtime-backup-retirement.sh` 在 Git Bash 下 8 组通过（需要 python3；Git Bash 的 sha256sum 会写「*name」，夹具固定为生产格式「  name」）。
- **UA-04 授权**：快照删除默认关闭。`Invoke-L12ReleaseSession.ps1 -Phase Publish ... -PruneRuntimeBackups` 必须由操作者按本批授权显式传入才透传到部署；未传时 Publish 不删除任何快照。`cutover` 事件记录该开关。会话测试新增「默认 Publish 未传 prune」「显式开关透传」两处断言。
- **UA-05 边界**：看门狗只处置当前配置版本等于计划 `maintenanceVersion` 的本批维护（不一致只告警）；计划必须带 `expiresUtc`，过期不再处置；`-Recover` 还需 `recoverAuthorized=true` 且 `authorizationRef` 非空；状态回读以 `/health` 当前版本作 ExpectedCommit（切换后仍可读）；服务不可达时仅在 systemd 单元为 `inactive`/`failed` 才 `systemctl start`；注册脚本校验计划、必须带 `expiresUtc`、触发时长到到期为止、未授权拒绝 `-Recover`。
- 仍待协作者复核：真实 SSH/NAS、任务计划注册与演练；复核前看门狗与快照退役不启用。
