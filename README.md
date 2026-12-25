<p align="center">
  <img src="opcgpro-vue/public/assets/l12/special/logo/main.png" alt="十二军团" width="128" />
</p>

<h1 align="center">十二军团 Web</h1>

<p align="center">
  查卡、组牌、学习规则，在线匹配或参加赛事。
</p>

<p align="center">
  <a href="https://legion-12.com/">官网</a> ·
  <a href="https://legion-12.com/rules">规则中心</a> ·
  <a href="https://legion-12.com/cards">卡牌图鉴</a> ·
  <a href="https://legion-12.com/decks">牌库</a> ·
  <a href="https://legion-12.com/battle">对战大厅</a> ·
  <a href="https://legion-12.com/battle/tournaments">赛事中心</a>
</p>

## 第一次玩

1. 登录后进入[对战教学](https://legion-12.com/battle/tutorial)，跟着提示走完出牌、进攻和响应流程。想单独练习时，可以进入[挑战](https://legion-12.com/battle/challenges)。
2. 在[牌库](https://legion-12.com/decks)选一套官方预组。想换牌时，先在图鉴里查卡文，再用构筑检查确认牌库合法。也可以用牌库码分享构筑。
3. 在[对战大厅](https://legion-12.com/battle)选择好友房、休闲匹配或排位匹配。对局结束后，前往[对局记录](https://legion-12.com/battle/records)查看回放或导出 JSON。

遇到结算疑问，先查[规则中心](https://legion-12.com/rules)里的 FAQ 和单卡裁定。提交反馈时，请尽量附上回合、阶段、相关卡牌、操作顺序和预期结果。涉及对局编号或截图时请使用站内反馈，避免在公开仓库暴露账号、房间信息或私密手牌。

## 卡牌与预组

以下按仓库中的[服务端卡表](服务端WebSocket/TwelveLegions/Data/)统计。主线可能先于正式服更新，线上可用内容以站内图鉴、已发布裁定和「更新日志」为准。

| 数据文件 | 卡牌记录 | 内容 |
| --- | ---: | --- |
| [S1](服务端WebSocket/TwelveLegions/Data/cards.s1.json) | 133 | 第一季 |
| [S2](服务端WebSocket/TwelveLegions/Data/cards.s2.json) | 115 | 第二季 |
| [ST](服务端WebSocket/TwelveLegions/Data/cards.st.json) | 76 | 预组系列 |
| [EX02](服务端WebSocket/TwelveLegions/Data/cards.ex02.json) | 1 | 宝藏猎人 |
| [S3](服务端WebSocket/TwelveLegions/Data/cards.s3.json) | 4 | 哪吒及专属衍生卡火尖枪、混天绫、乾坤圈 |
| **合计** | **329** | 含衍生卡，部分记录不能直接加入主牌库 |

- **官方预组**共 6 套，覆盖天廷、太阳城、阿斯加德、高天原、奥林匹斯和彼界。牌表见 [S1 预组](服务端WebSocket/TwelveLegions/Data/preset-decks.s1.json)和 [S2 预组](服务端WebSocket/TwelveLegions/Data/preset-decks.s2.json)。
- **异画**另有 [42 条展示记录](服务端WebSocket/TwelveLegions/Data/card-archive-assets.json)。每条通过 `baseCardId` 关联原卡，沿用原卡规则，不重复计入上表。

## 平台功能

| 场景 | 功能 |
| --- | --- |
| 对战 | 桌面和手机横竖屏布局、双方计时、费用与目标选择、响应堆叠、断线重连 |
| 赛季与社交 | [排行榜](https://legion-12.com/battle/rankings)、七曜值、主宰战绩、好友邀请、屏蔽与隐私设置 |
| 赛事与观战 | 报名、牌库快照、配对与轮次、裁判操作、观战大厅、导播解说、赛后回顾 |
| 回放 | 播放、暂停、逐步查看公开事件，支持导入本地 JSON。历史文件的兼容性受版本限制 |
| 站点管理 | 内容与规则审核、异画权益、反馈处理、对局治理、统计分析与操作审计 |

## 本地运行

以下示例使用 Windows 和 PowerShell 7.4 或更高版本。准备 Git、Node.js 22.12 或更高版本、npm 10 或更高版本，以及符合 [global.json](global.json) 的 .NET 10 SDK。请使用完整检出，在非系统盘为开发环境准备可写目录。

### 1. 初始化两个终端

在两个 PowerShell 终端分别进入仓库根目录，各执行一次下面的命令。构建、依赖缓存和临时目录由[初始化脚本](ops/windows/Initialize-L12BuildEnvironment.ps1)统一设置。路径按项目的 Windows 存储约定举例。

```powershell
$ErrorActionPreference = 'Stop'
. ./ops/windows/L12GeneratedStorage.ps1
$cache = Assert-L12GeneratedPath -Path 'D:/GPT/Legion12/cache/primary'
& ./ops/windows/Initialize-L12BuildEnvironment.ps1 -CacheRoot $cache
```

### 2. 启动服务端

在第一个终端执行。示例把服务端限制在本机，并为开发运行使用独立的构建目录。

```powershell
$env:L12_LISTEN_HOST = '127.0.0.1'
$out = Assert-L12GeneratedPath -Path (Join-Path $cache 'dev/server')
dotnet run --project './服务端WebSocket/GrandUMIServer.csproj' --artifacts-path $out --no-launch-profile
```

打开 [本地健康检查](http://127.0.0.1:8080/health)，确认 `status` 为 `ok`。服务端会在程序输出目录下的 `runtime` 子目录保存本地数据，清理构建目录前请先确认需要保留的数据。

### 3. 启动前端

在第二个终端执行。首次安装或锁文件变化时运行 `npm ci`，它会重建当前项目的依赖目录。

```powershell
$env:L12_VITE_CACHE_DIR = Assert-L12GeneratedPath -Path (Join-Path $cache 'dev/vite')
Set-Location ./opcgpro-vue
npm ci
npm run dev -- --host 127.0.0.1
```

打开 Vite 打印的地址，通常为 [http://127.0.0.1:5173](http://127.0.0.1:5173)。用两个独立浏览器会话登录不同账号，即可测试好友房。

**页面能打开但连不上对战服务？** 先检查 `/health`。本地 HTTP 页面默认连接同一主机的 8080 端口，本例为 `ws://127.0.0.1:8080/ws`。如果改过服务地址，请检查浏览器保存的连接设置和启动前指定的 `VITE_WS_URL`，详见[连接配置](opcgpro-vue/src/l12/net.ts)。

## 代码结构

```mermaid
flowchart LR
    UI["Vue 3 + TypeScript"] -->|HTTP| API["账号、牌库、赛事与内容"]
    UI <-->|WebSocket| Room["房间与对局"]
    Room -->|玩家操作| Engine["L12GameEngine"]
    Engine -->|按接收者生成可见状态| Room
    API --> Platform[("平台数据")]
    Engine --> Journal[("对局事件与检查点")]
```

浏览器提交操作意图，服务端校验阶段、费用、目标和响应顺序。玩家、观战者与裁判分别获得权限范围内的状态。遇到「为什么不能选这个目标」一类问题，可以从客户端提示追到服务端合法性判定，再用真实指令回归验证。

| 要做的事 | 从这里开始 |
| --- | --- |
| 修改页面、构筑或战场交互 | [前端源码](opcgpro-vue/src/l12/) · [路由表](opcgpro-vue/src/router/index.ts) · [UI 架构](docs/UI-ARCHITECTURE.md) |
| 排查结算、响应和恢复 | [服务端入口](服务端WebSocket/Program.cs) · [规则内核](服务端WebSocket/TwelveLegions/L12GameEngine.cs) · [协议](docs/PROTOCOL.md) |
| 新增卡效或查同类能力 | [卡效原子化](docs/l12/ATOMIC-EFFECTS.md) · [能力清单](docs/l12/EFFECT-ABILITY-INVENTORY.md) · [架构边界](docs/ARCHITECTURE-LOCK.md) |
| 补充回归 | [规则测试](TwelveLegions.Tests/) · [平台测试](TwelveLegions.Platform.Tests/) · [夹具与验证边界](docs/REGRESSION-FIXTURES.md) |

## 验证与贡献

从仓库根目录按改动范围选择[统一验证入口](scripts/verify-l12-change.ps1)。下表各行对应不同用途，无需每次依次运行全部层级。

| 场景 | PowerShell 命令 |
| --- | --- |
| 开发中检查相关路径 | `./scripts/verify-l12-change.ps1 -Level Focused` |
| 完成一个功能或缺陷修复，验证受影响模块 | `./scripts/verify-l12-change.ps1 -Level Batch` |
| 对干净提交做完整发布验证并生成制品 | `./scripts/verify-l12-change.ps1 -Level Release` |

- 文档改动按[验证矩阵](docs/PROJECT-OPERATING-STANDARD.md)检查链接、术语及受影响的脚本。修复卡牌问题时查找全卡池同型情况，优先修正共享逻辑，并补充防回退测试。
- 独立构建前端时需设置 `VITE_APP_VERSION`。完整发布验证还需要匹配卡表的卡图资源目录，可通过 `L12_CARD_ASSET_ROOT` 指定。
- [GitHub Actions](https://github.com/Testrunner-DC/Legion12/actions/workflows/verify-release.yml) 按[工作流配置](.github/workflows/verify-release.yml)执行检查和条件打包。同步源码与正式部署分开，部署需要当批授权。维护者请阅读[协作规则](AGENTS.md)与[部署手册](docs/DEPLOY-HK.md)。

## 来源与使用边界

项目早期参考了 [GrandUMI](https://github.com/corazon1999/GrandUMI) 的部分网页组织与工程思路。当前对战、卡图和测试使用《十二军团》自己的实现与资料。

规则与卡牌资料依据项目内规则书、FAQ 和已审核裁定整理。游戏名称、卡牌文字、图片和标识可能涉及各自权利人的知识产权。仓库未声明可用于商业分发的许可证，公开再分发或商业使用前请分别确认程序代码与游戏素材的授权。
