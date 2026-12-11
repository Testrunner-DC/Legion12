// 停靠准入门槛契约（方案 3.4）：用实测屏幕几何判定，不看 CSS 字面值。
import { resolveDockAdmission } from '../src/l12/game/battleDockAdmission.ts'
import { readFileSync } from 'node:fs'

const results = []
const check = (name, condition) => results.push({ name, passed: Boolean(condition) })

// 详情余量取 230 屏幕 px：在 scale .756 下约 304 设计 px，满足 ≥280 设计 px 且 ≥180 屏幕 px。
const base = { desktopLayout: true, hostWidth: 260, hostHeight: 320, inspectorResidualHeight: 230, scale: 0.756 }

check('1920x1080 档（scale .756）主宰可停靠', resolveDockAdmission({ ...base, kind: 'master' }).dock)
check('1440x900 档（scale .614，宿主约 174 屏幕 px）主宰必须回退',
  !resolveDockAdmission({ ...base, kind: 'master', hostWidth: 174 }).dock)
check('窄于门槛时给出 host-too-narrow',
  resolveDockAdmission({ ...base, kind: 'master', hostWidth: 174 }).reason === 'host-too-narrow')
check('高度不足时回退', !resolveDockAdmission({ ...base, kind: 'master', hostHeight: 200 }).dock)
check('设置比主宰门槛更高：同一几何下设置回退、主宰通过',
  resolveDockAdmission({ ...base, kind: 'settings', hostHeight: 280 }).dock === false
  && resolveDockAdmission({ ...base, kind: 'master', hostHeight: 280 }).dock === true)
check('工具面板宽度跟随详情栏：160 屏幕 px 即可停靠',
  resolveDockAdmission({ ...base, kind: 'tools', hostWidth: 170, hostHeight: 220, inspectorResidualHeight: 120 }).dock)
check('工具面板不要求详情留出空间',
  resolveDockAdmission({ ...base, kind: 'tools', hostWidth: 200, hostHeight: 260, inspectorResidualHeight: 60 }).dock)
check('卡牌详情被挤压时回退（屏幕 <180）',
  resolveDockAdmission({ ...base, kind: 'master', inspectorResidualHeight: 150 }).reason === 'inspector-squeezed')
check('卡牌详情按设计像素换算后不足 280 也要回退',
  resolveDockAdmission({ ...base, kind: 'master', inspectorResidualHeight: 190, scale: 0.9 }).reason === 'inspector-squeezed')
check('移动布局一律不停靠', resolveDockAdmission({ ...base, kind: 'master', desktopLayout: false }).reason === 'not-desktop')
check('scale 非法时不崩溃且回退', resolveDockAdmission({ ...base, kind: 'master', scale: 0 }).reason === 'scale-invalid')

// §3.7 停靠态语义：非模态区域、可聚焦标题、关闭后恢复焦点；浮窗保留 dialog + aria-modal。
const dockSource = readFileSync(new URL('../src/l12/game/BattleUtilityDock.vue', import.meta.url), 'utf8')
check('停靠态不再是模态 dialog（role=region 且不给 aria-modal）',
  dockSource.includes("toolsDocked ? 'region' : 'dialog'") && dockSource.includes("toolsDocked ? undefined : 'true'"))
check('停靠态打开时把焦点送到面板（tabindex -1 + nextTick focus）',
  dockSource.includes('toolsPanel.value?.focus()') && dockSource.includes("toolsDocked ? -1 : undefined"))
check('关闭后恢复打开入口的焦点，入口消失时有回落',
  dockSource.includes('dockOpener') && dockSource.includes('opener.focus()')
  && dockSource.includes("data-ui-contract=\"battle-utility-dock\"") && dockSource.includes('fallback?.focus()'))
check('停靠面板不注册全局 Tab 圈定', !/handleDialogKeydown/.test(dockSource))

const failed = results.filter(r => !r.passed)
console.log(JSON.stringify({ cases: results, failures: failed.map(r => r.name) }, null, 2))
if (failed.length) process.exit(1)
