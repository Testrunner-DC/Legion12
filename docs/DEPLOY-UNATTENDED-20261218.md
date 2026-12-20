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
| UA-04 | DEP-04 | P0 | 快照退役 | 按 UTC 时间维护保留窗口。缺失引用目录、证据不全、重复时间戳、受保护或存在退役回执时停止或跳过。先独占写入待完成回执，再删除已验证冷存的归档，保留校验文件。 |
| UA-05 | DEP-05 | P0 | 维护超时保护 | 计划摘要绑定，默认预览。旧版按版本结束本批维护，新版必须由 Resume 核验。失联只告警，不自动拉起。 |
| UA-06 | DEP-06 | P1 | 容量预检 | Preflight 只读。Prepare 默认在缺口时停止，只有本批明确授权才可使用 -ReclaimGroups 1 或 2。Publish 另需 -PruneRuntimeBackups。 |
| UA-07 | DEP-07 | P1 | 发布候选提前准备 | 同 UA-02：完整 Release 验证与 dry-run 可在维护窗口之前对未推送候选完成；`docs/DEPLOY-HK.md` 固化「先 Preflight/Prepare，再开维护，窗口内只 Publish」。 |
| UA-08 | DEP-08 | P1 | 无人值守验收 | 本地脚本与隔离故障测试见下文。尚未在真实任务计划、服务器和 NAS 上联合演练。 |

## 三、验收标准（协作者复核用）

- 常规定时部署额外人工确认 0 次；平台自动审批无法通过时最多 1 次汇总申请。
- 容量与可预见的发布问题在维护前发现：Preflight / Prepare 在开维护前跑完，有独立授权时按缺口转存退役，仍不足则提前失败。
- 维护期间不做非必要开发与反复修复：Prepare 完成并冻结后才推送，Publish 只消费已冻结候选。
- 定时任务未启动有独立发现：看门狗在宽限期后告警；授权时可恢复开放。
- 全程保留数据安全检查和回退能力：退役只处理已完整校验并有冷存回执的旧压缩包，保留校验文件与回执；看门狗不切换版本。
## 四、未验证 / 待办

- UA-01 已定位到客户端离线。AppXDeploymentServer 事件 603 带 ForceTargetApplicationShutdownOption，9650 记录应用服务终止，419 记录关闭应用要求。桌面日志于 05:03:54.045 停止传输。AppModel-Runtime 217 与 201 分别记录容器销毁和进程重启。WindowsUpdateClient 20 记录安装失败 0x800700E9。未发现同期 Windows 睡眠或重启事件。更新失败的底层原因、未立即重启原因及平台补发机制未定。脱敏记录见私有验收目录 ua1218/host-timeline-1218.json。应以客户端退出为独立告警演练场景。
- 平台自动审批可能仍要求补充确认。冻结候选后集中申请，不能保证实际次数。
- 本批没有启用注册、真实 SSH、NAS 写入或服务器部署。客户端退出、用户注销、凭据访问及大快照耗时仍需受控实机验收。电脑关机时本机任务无法执行。告警保存在本地回执和任务退出码，不向外部发送通知。

## 五、2026-12-20 复核与使用边界

- 上轮时间排序和 Publish 默认关闭已经合入。本轮补上 Prepare 与直接转存的保护。详见 [部署规程](DEPLOY-HK.md)。快照退役前同时核对 failures 和 reconciled-failures。新服务器从未产生这些目录时，先查明原因，缺少证据时不自动删除。服务器收口只在 15 秒预算内检查一组候选，超时不视作成功，需核对归档与待完成回执。
- 每批计划使用 JSON，schema 为数字 1，base 和 target 为两个不同的完整小写提交号，maintenanceVersion 为本批正整数版本。plannedDeployUtc、expiresUtc 必须带 Z 或偏移量。graceMinutes 为 1 到 120 的整数，默认 20。到期必须晚于宽限期结束。
- recoverAuthorized 必须是 JSON 布尔值。恢复还要求非空字符串 authorizationRef 和显式 -Recover。注册使用原计划文件摘要。计划变更、过期、维护版本漂移、仍有对局、部署锁占用或状态无法确认均禁止开服。服务已切换时要求对应检出、会话和持有凭证。旧版已有切换凭证时保留现场。回执目录为 artifacts/deploy-watchdog。
- 默认 S4U 以当前用户有限权限运行，不能假定继承交互登录的网络凭据。应在值守时先验证本地密钥、SSH 信任和凭据读取，不能以提升权限补救。看门狗不依赖 Codex 进程，但不覆盖整机失联。

### 隔离复核记录

| 脚本 | 结果 |
| --- | --- |
| test-l12-release-session.ps1 | 未推送候选、远端异常、容量缺口、独立授权、Resume 写前拒绝与不重复切换通过 |
| test-l12-deployment-watchdog.ps1 | 计划类型与摘要、无副作用预览、模拟注册、过期、失联、双重锁检查、版本漂移和开服验证通过 |
| test-l12-production-runtime-backup-retirement.sh | 20 项通过，Windows 上 Git Bash 与本地兼容工具，未实测 Linux 超时及目录刷盘 |
| test-l12-runtime-backup-cold-copy.ps1 | 19 项通过，模拟 SSH、SCP、NAS |
| test-l12-runtime-backup.py 与 test-l12-deployment-drain-consumer.py | 各 34 项通过 |
| test-l12-deploy-behavior.ps1 | 78 个隔离部署场景通过 |
| test-l12-maintenance-open.ps1 | 维护与准入模拟通过 |

本地证据保存在 D 盘项目 artifacts/ua1220。未将凭据、真实回执和运行数据写入仓库。
