# Harness 交接说明（2026-11-21）

## 现状

2026-11-21 的交接记录以 DSH（DeepSeek Harness）为主执行。每批以用户指定和实际会话为准，主责只有一位。两者读取规则的方式如下。

| 机制 | Codex | DSH |
|---|---|---|
| 项目规则 | `AGENTS.md` | 直接读取并注入 `AGENTS.md`（同一份文件，无需额外配置） |
| 子 agent 路由 | `.codex/agents/*.toml`（模型 + 推理强度） | 运行期授权列表（`list_subagent_models` / `subagent` 的 provider/model） |
| 会话配置 | `.codex/config.toml` | 无对应物 |

结论：**`AGENTS.md` 是两种 harness 共同的契约**，`.codex/*.toml` 仍然为 Codex 协作者保留。

## `verify-l12-codex-routing.ps1` 的校验分级

| 断言 | 是否依赖 Codex CLI | 何时执行 |
|---|---|---|
| `.codex/config.toml` 的 `max_concurrent_threads_per_session = 2` | 否 | 只要触发即执行 |
| 四个 agent TOML 的 model/effort 组合 | 否 | 只要触发即执行 |
| `AGENTS.md` 的 11 条路由与测试隔离 marker | 否 | 只要触发即执行 |
| TOML 语法解析（有 python 时） | 否 | 只要触发即执行 |
| `codex --strict-config --help` 退出码 0 | **是** | 仅当 `.codex/` 变更，或设置 `L12_REQUIRE_CODEX_CLI=1` |

CLI 缺失时脚本打印警告并以 0 退出，**输出明确说明"跳过不等于通过"**；
一旦 `.codex/` 本身被改动，缺失 CLI 仍然是硬失败。

## 给 Codex 协作者

在装有 Codex CLI 的机器上不需要任何额外动作；若 CLI 不在 PATH，设置：

```powershell
$env:CODEX_CLI_PATH = "C:\path\to\codex.exe"
```

要强制在任何机器上执行严格配置校验：

```powershell
$env:L12_REQUIRE_CODEX_CLI = "1"
pwsh -File .\scripts\verify-l12-change.ps1 -Level Batch
```

## 何时主动建议 DSH

- 开工或范围扩大时比较主责直做与协作。可独立验收的批量核对、测试补齐、独立模块或二次审阅，计入上下文准备、等待、复核及返工后仍预计省 token 且缩短交付时间，就主动用一句话说清分工、预计收益、数据范围与验收方法。短改动、脚本就能算清的统计、需要复制长上下文的紧耦合问题由主责处理。无收益时不增加固定汇报。
- 例如“建议让 DSH 仅按公开接口补表驱动用例，我并行处理接入并复跑测试，预计可少读一轮实现并缩短等待。” 只在用户点名或已同意该范围后调用，复用有效授权。新增外发范围先确认。主责已经是 DSH 时不再转派给自己。
- 调用前确认本机路由可用。仅给获准的最小材料、文件范围、交付物和验收条件，写入用隔离目录并计入原有并发上限。禁止传递密钥、私有对局、玩家资料和未获准的源码。主责保留规则裁决的提请、差异审查、独立复验、合并和发布职责。失败时说明原因，继续可独立完成的部分，不循环重试。
- 实际调用后，在现有批次记录中用一行注明分工、端到端耗时、退回次数和验收结果。双方用量只在本地统计 token 数，区分缓存输入、未缓存输入和输出，缺数写未知。与同范围直做样本比较，缺少可比基线只报观察结果，不能将主责 token 下降直接算作总节省。

## 给 DSH 主执行

`AGENTS.md` 与本文档共同构成当前执行契约；子 agent 路由由 DSH 的授权路由决定，
不得因为 `.codex/*.toml` 里写着某个模型就假定 DSH 也用它。参见 `docs/SOURCE-OF-TRUTH.md`。
