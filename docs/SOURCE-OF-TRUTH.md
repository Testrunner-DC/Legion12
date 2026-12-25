# 单一真相源

## 为什么需要这一页

2026-11-21 的一次评估中，分析在 `D:\GPT\Legion12\repo`（main @ `fd0d602e`，2026-09-22）上进行，
而当时的权威树已在其后约两个月。结果是：报告基线错误、一处分项被判「缺失」而实际早已修复、
并在非权威树上做了一次需要回滚的改动。

## 当前的真相

| 项 | 值 |
|---|---|
| 权威源码树 | 优先使用用户或当前批次指定的工作树。未指定时从已知仓库运行 `git worktree list`，按任务分支、现有差异和当前主线选择，不能按目录日期或名称猜测 |
| 基线冲突 | 旧树有独立修改时完整保留。新批次找不到合适工作树时从已核对的主线建立独立分支，未核实远端时注明只掌握本地跟踪版本 |
| 决策文档（仓外） | `D:\GPT\Legion12\docs\`：性能诊断、存储与卡顿最终优化方案、评估候选方案等 |
| 版本锚点 | 发布身份以产物 manifest 的 `commit` 字段为准 |

## 确认工作树和范围

```powershell
git -C <tree> log -1 --format='%h %ad %s' --date=short
git -C <tree> rev-list --left-right --count HEAD...origin/main   # 左领先 / 右落后
git -C <tree> merge-base --is-ancestor origin/main HEAD   # 0 表示包含已获取的主线
git -C <tree> status --short --branch
```

## 限量读取

进入所选工作树后用以下示例定位。摘要行数是首次读取的上限，截断时只展开相关条目。查不到编号时先搜同类关键词和旧别名，不能据此判定没有历史修复。

```powershell
Get-Content -LiteralPath docs/HANDOFF.md -TotalCount 12
# 把 TASK-ID 换成当前编号。先查标题和行号，再读匹配的正文。
rg -n -F -m 5 --max-columns 180 --max-columns-preview -- 'TASK-ID' docs/TASK-LEDGER.md docs/BUGFIX-REGISTRY.md
git diff --stat
```

## 决策文档为何没有复制进仓库

仓外那批文档含生产性能读数、部署与存储运维细节；本仓库是公开仓库，整篇复制等于公开内网运维信息。
落地方式改为：**路径与用途登记在本页**，需要归档时由批次单独评估可公开范围。
