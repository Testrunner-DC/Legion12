import { resolvePromptDock, promptDockPrototypeEnabled } from '../src/l12/game/promptDockAdmission.ts'
import { readFileSync } from 'node:fs'

// 抽屉口径：宽度固定 320，放不放得下由可视区决定（实测详情列仅 136 CSS px）。
const base = { kind: 'target', displaysManyCards: false, desktopLayout: true, hostWidth: 136, hostHeight: 432, viewportWidth: 1264, viewportHeight: 805, scale: 0.756 }
const results = []
const check = (name, cond) => results.push({ name, passed: Boolean(cond) })

check('选目标这类卡效提示在大屏停靠', resolvePromptDock(base).dock)
check('是否发动/响应类同样停靠', resolvePromptDock({ ...base, kind: 'pending-activation' }).dock)
check('主宰技能停靠', resolvePromptDock({ ...base, kind: 'master-ability' }).dock)
check('阵营效果停靠', resolvePromptDock({ ...base, kind: 'faction-ability' }).dock)
check('天灾选择停靠', resolvePromptDock({ ...base, kind: 'disaster-select' }).dock)
check('检索类（多卡面）一律停靠被拒', resolvePromptDock({ ...base, kind: 'search' }).reason === 'multi-card-browse')
check('墓地选卡保持原形态', resolvePromptDock({ ...base, kind: 'grave-card' }).reason === 'multi-card-browse')
check('显式标记展示多张卡面时也回退', resolvePromptDock({ ...base, displaysManyCards: true }).reason === 'multi-card-browse')
check('详情列只有 136px 也能停靠（抽屉不受列宽限制）', resolvePromptDock({ ...base, hostWidth: 136 }).dock)
check('可视区太窄时回退（<440）', resolvePromptDock({ ...base, viewportWidth: 420 }).reason === 'viewport-too-narrow')
check('可视区太矮时回退（<420）', resolvePromptDock({ ...base, viewportHeight: 380 }).reason === 'viewport-too-short')
check('移动布局一律不停靠', resolvePromptDock({ ...base, desktopLayout: false }).reason === 'not-desktop')
check('scale 非法不崩溃', resolvePromptDock({ ...base, scale: 0 }).reason === 'scale-invalid')
check('停靠默认开启（无需参数）', promptDockPrototypeEnabled(''))
check('?dockprompt=1 仍开启', promptDockPrototypeEnabled('?dockprompt=1'))
check('?dockprompt=0 才关闭（回退开关）', promptDockPrototypeEnabled('?dockprompt=0') === false)

// 回归：测量函数必须真的被调用（本次两版都只有定义没有调用，构建与纯函数检查都发现不了）。
const overlaySource = readFileSync(new URL('../src/l12/game/PromptOverlay.vue', import.meta.url), 'utf8')
check('measurePromptDock 必须有调用点（watch 触发）', overlaySource.includes('void nextTick(measurePromptDock)'))
check('刷新后已存在的提示必须挂载即测（watch immediate）',
  overlaySource.includes('immediate: true') && overlaySource.includes('void nextTick(measurePromptDock); window.addEventListener'))
check('窗口尺寸变化必须重测', overlaySource.includes("addEventListener('resize', measurePromptDock)"))
check('移动判定复用组件的 mobileLayout，不读 <html> 类名',
  overlaySource.includes('desktopLayout: !props.mobileLayout')
  && !overlaySource.includes("document.documentElement.classList.contains('mobile-landscape-board')"))
check('空 kind 不放行', resolvePromptDock({ ...base, kind: '' }).reason === 'unknown-kind')

const failed = results.filter(r => !r.passed)
console.log(JSON.stringify({ cases: results, failures: failed.map(f => f.name) }, null, 2))
if (failed.length) process.exit(1)
