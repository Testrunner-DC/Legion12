import { resolvePromptDock, promptDockPrototypeEnabled } from '../src/l12/game/promptDockAdmission.ts'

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

const failed = results.filter(r => !r.passed)
console.log(JSON.stringify({ cases: results, failures: failed.map(f => f.name) }, null, 2))
if (failed.length) process.exit(1)
