import { resolvePromptDock, promptDockPrototypeEnabled } from '../src/l12/game/promptDockAdmission.ts'
import { readFileSync } from 'node:fs'

const base = { kind: 'target', displaysManyCards: false, desktopLayout: true, hostWidth: 260, hostHeight: 320, scale: 0.756 }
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
check('窄于 170 屏幕 px 才回退（宽度跟随详情栏）', resolvePromptDock({ ...base, hostWidth: 200 }).dock
  && resolvePromptDock({ ...base, hostWidth: 160 }).reason === 'host-too-narrow')
check('高度不足回退', resolvePromptDock({ ...base, hostHeight: 200 }).reason === 'host-too-short')
check('移动布局一律不停靠', resolvePromptDock({ ...base, desktopLayout: false }).reason === 'not-desktop')
check('scale 非法不崩溃', resolvePromptDock({ ...base, scale: 0 }).reason === 'scale-invalid')
check('原型开关只认 URL 参数', promptDockPrototypeEnabled('?dockprompt=1') && !promptDockPrototypeEnabled(''))

// 回归：测量函数必须真的被调用（本次两版都只有定义没有调用，构建与纯函数检查都发现不了）。
const overlaySource = readFileSync(new URL('../src/l12/game/PromptOverlay.vue', import.meta.url), 'utf8')
check('measurePromptDock 必须有调用点（watch 触发）', overlaySource.includes('void nextTick(measurePromptDock)'))
check('窗口尺寸变化必须重测', overlaySource.includes("addEventListener('resize', measurePromptDock)"))
check('移动判定复用组件的 mobileLayout，不读 <html> 类名',
  overlaySource.includes('desktopLayout: !mobileLayout.value')
  && !overlaySource.includes("document.documentElement.classList.contains('mobile-landscape-board')"))
check('空 kind 不放行', resolvePromptDock({ ...base, kind: '' }).reason === 'unknown-kind')

const failed = results.filter(r => !r.passed)
console.log(JSON.stringify({ cases: results, failures: failed.map(f => f.name) }, null, 2))
if (failed.length) process.exit(1)
