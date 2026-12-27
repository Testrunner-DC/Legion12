import { expandedPromptDrawer, paymentDockInstruction, resolvePromptDock, promptDockPrototypeEnabled, promptDrawerRect } from '../src/l12/game/promptDockAdmission.ts'
import { readFileSync } from 'node:fs'

// 桌面提示共用对局记录的可见矩形，保留缩放后的亚像素。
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
check('记录面板只有 136px 也能原位覆盖', resolvePromptDock({ ...base, hostWidth: 136 }).dock)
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
check('直接以对局记录为锚点，保留左侧详情与右侧操作', boardSource.includes('ref="recordPanel" class="grand-panel log-panel record-log')
  && boardSource.includes(':dock-host="recordPanel"') && overlaySource.includes('host.getBoundingClientRect()'))
check('挂载、宿主变化和窗口变化均重测', overlaySource.includes('onMounted(measurePromptDock)')
  && overlaySource.includes('new ResizeObserver(schedulePromptDock)')
  && overlaySource.includes('frame = requestAnimationFrame(')
  && overlaySource.includes('if (host === props.dockHost && host?.isConnected) measurePromptDock()')
  && overlaySource.includes('cancelAnimationFrame(frame)')
  && boardSource.includes('nextTick(() => promptOverlayRef.value?.measurePromptDock())'))
check('全屏避让及全屏尺寸不作用于停靠的卡效框', overlaySource.includes('.inspector-active:not(.dock-left)')
  && viewportCss.includes('.l12-prompt-overlay:not(.minimized):not(.passive-waiting):not(.dock-left)'))
check('最小化释放记录区域，长文不能挤掉底部操作', overlaySource.includes('!minimized.value && Boolean(dockRect.value)')
  && /\.dock-left \.prompt-panel \.prompt-action-footer\s*\{[^}]*flex:0 0 auto/.test(overlaySource))
check('保留单个标准最小化入口，Esc 使用同一路径', !overlaySource.includes('prompt-dock-frame')
  && overlaySource.includes('handleDialogKeydown(event, panel, minimizePrompt)') && overlaySource.includes('class="prompt-dock-tools"'))
check('高清卡图使用当前提示来源，隐藏牌不展示', overlaySource.includes(':card-id="dockSource.cardId"')
  && overlaySource.includes('if (source?.hidden) return null'))
check('移动判定复用组件的 mobileLayout，不读 <html> 类名',
  overlaySource.includes('desktopLayout: !props.mobileLayout')
  && !overlaySource.includes("document.documentElement.classList.contains('mobile-landscape-board')"))
check('空 kind 不放行', resolvePromptDock({ ...base, kind: '' }).reason === 'unknown-kind')

for (const host of [{left: 944, top: 320, width: 140, height: 165}, {left: 0, top: 20, width: 128, height: 130}]) {
  const box = expandedPromptDrawer(host, 1100, 540)
  check('长选项展开不超出视口 ' + host.left, box.width >= 360 && box.height >= 380
    && box.left >= 8 && box.left + box.width <= 1092 && box.top >= 8 && box.top + box.height <= 532)
}
check('可滚正文和固定文字选项只保留一组可提交按钮',
  overlaySource.indexOf('ref="dockOptions"') > overlaySource.indexOf('</main>')
  && overlaySource.includes(':disabled="!pinTextChoices || !dockOptions"')
  && overlaySource.match(/v-for="choice in primaryChoices"/g)?.length === 1)
check('独立费用选择支持收起和还原', boardSource.includes('class="payment-fold"')
  && boardSource.includes('class="payment-dock-restore"') && boardSource.includes('!mobileLandscapeViewport.value && (resourceSelectionPrompt.value || defenseChoice.value || fieldDecision.value || handPrompt.value)')
  && boardSource.includes('const dock = rect && fits ?')
  && boardSource.includes('paymentDock.value = resourceSelectionPrompt.value ? dock : undefined'))
check('手牌选择使用同一记录栏并保留移动操作栏',
  boardSource.includes('handDock.value = handPrompt.value ? dock : undefined')
  && boardSource.includes('to="body" :disabled="!handDock"')
  && boardSource.includes('class="board-target-controls inline-prompt-controls hand-decision"'))
check('普通目标和伤害分配使用记录栏，保留移动操作栏和复合费用面板',
  boardSource.includes('targetDock.value = fieldDecision.value ? dock : undefined')
  && boardSource.includes('to="body" :disabled="!targetDock"')
  && boardSource.includes("if (!p || props.readOnly || p.data?.choiceMode === 'mixed-board-payment') return null")
  && boardSource.includes('v-if="distribution" class="distribution-summary"')
  && boardSource.includes('v-if="mobileLandscapeViewport || distribution" class="board-control-minimize"')
  && boardSource.includes('v-if="distribution && boardControlMinimized && !mobileLandscapeViewport"'))
check('防守和费用不重叠，抵挡与支援保留独立收起与恢复', boardSource.includes('defenseDock.value = !!fits && defenseChoice.value && !resourceSelectionPrompt.value')
  && boardSource.includes('class="defense-dock-fold"') && boardSource.includes('class="defense-dock-restore"')
  && !boardSource.includes('combat-decision-info-trigger'))

check('合并重复说明和常规数量，保留限制条件',
  !paymentDockInstruction('返还士气', '', '返还士气')
  && !paymentDockInstruction('请从费用选项中选择2至8项并确认。', '返还士气')
  && paymentDockInstruction('只能选择普通士气。', '返还士气') === '只能选择普通士气。')

check('即时选项不重复说明，不额外生成确认按钮或空白栏',
  !overlaySource.includes('点击即确认')
  && overlaySource.includes(`<template v-else-if="prompt.data?.choiceMode !== 'instant'">`)
  && overlaySource.includes('.prompt-action-footer:not(:has(> button)) {display:none}'))

const failed = results.filter(r => !r.passed)
console.log(JSON.stringify({ cases: results, failures: failed.map(f => f.name) }, null, 2))
if (failed.length) process.exit(1)
