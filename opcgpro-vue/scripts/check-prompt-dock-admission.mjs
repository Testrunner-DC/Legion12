import { resolvePromptDock, promptDockPrototypeEnabled, promptDrawerRect } from '../src/l12/game/promptDockAdmission.ts'
import { readFileSync } from 'node:fs'

// 桌面提示共用卡牌详情的可见矩形，保留缩放后的亚像素。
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
check('详情面板只有 136px 也能原位覆盖', resolvePromptDock({ ...base, hostWidth: 136 }).dock)
check('可视区太窄时回退（<440）', resolvePromptDock({ ...base, viewportWidth: 420 }).reason === 'viewport-too-narrow')
check('可视区太矮时回退（<420）', resolvePromptDock({ ...base, viewportHeight: 380 }).reason === 'viewport-too-short')
check('移动布局一律不停靠', resolvePromptDock({ ...base, desktopLayout: false }).reason === 'not-desktop')
check('scale 非法不崩溃', resolvePromptDock({ ...base, scale: 0 }).reason === 'scale-invalid')
check('停靠默认开启（无需参数）', promptDockPrototypeEnabled(''))
check('?dockprompt=1 仍开启', promptDockPrototypeEnabled('?dockprompt=1'))
check('?dockprompt=0 才关闭（回退开关）', promptDockPrototypeEnabled('?dockprompt=0') === false)

for (const width of [135.8, 250.8, 282, 350]) {
  const host = { left: 4.8, top: 250.4, width, height: 402.75 }
  const rect = promptDrawerRect(host)
  check(`详情宽 ${width} 时四边完全重合`, Object.keys(host).every(k => rect[k] === host[k]))
}
check('不可见详情框不能吞掉决策', !resolvePromptDock({ ...base, hostHeight: 0 }).dock)
check('无效宽度不能吞掉决策', !resolvePromptDock({ ...base, hostWidth: NaN }).dock)

const viewportCss = readFileSync(new URL('../src/l12/mobileViewport.css', import.meta.url), 'utf8')
const overlaySource = readFileSync(new URL('../src/l12/game/PromptOverlay.vue', import.meta.url), 'utf8')
const boardSource = readFileSync(new URL('../src/l12/game/GameBoard.vue', import.meta.url), 'utf8')
check('直接以详情面板为锚点，不把观战者和工具栏算入', boardSource.includes('ref="inspectorPanel" class="grand-panel card-inspector')
  && boardSource.includes(':dock-host="inspectorPanel"') && overlaySource.includes('host.getBoundingClientRect()'))
check('挂载、宿主变化和窗口变化均重测', overlaySource.includes('onMounted(measurePromptDock)')
  && overlaySource.includes('new ResizeObserver(measurePromptDock)') && boardSource.includes('nextTick(() => promptOverlayRef.value?.measurePromptDock())'))
check('全屏避让及全屏尺寸不作用于停靠的卡效框', overlaySource.includes('.inspector-active:not(.dock-left)')
  && viewportCss.includes('.l12-prompt-overlay:not(.minimized):not(.passive-waiting):not(.dock-left)'))
check('最小化释放详情区域，长文不能挤掉底部操作', overlaySource.includes('!minimized.value && Boolean(dockRect.value)')
  && /\.dock-left \.prompt-panel \.prompt-action-footer\s*\{[^}]*flex:0 0 auto/.test(overlaySource))
check('保留单个标准最小化入口，Esc 使用同一路径', !overlaySource.includes('prompt-dock-frame')
  && overlaySource.includes('handleDialogKeydown(event, panel, minimizePrompt)') && overlaySource.includes('class="prompt-dock-tools"'))
check('高清卡图使用当前提示来源，隐藏牌不展示', overlaySource.includes(':card-id="dockSource.cardId"')
  && overlaySource.includes('if (source?.hidden) return null'))
check('移动判定复用组件的 mobileLayout，不读 <html> 类名',
  overlaySource.includes('desktopLayout: !props.mobileLayout')
  && !overlaySource.includes("document.documentElement.classList.contains('mobile-landscape-board')"))
check('空 kind 不放行', resolvePromptDock({ ...base, kind: '' }).reason === 'unknown-kind')

const failed = results.filter(r => !r.passed)
console.log(JSON.stringify({ cases: results, failures: failed.map(f => f.name) }, null, 2))
if (failed.length) process.exit(1)
