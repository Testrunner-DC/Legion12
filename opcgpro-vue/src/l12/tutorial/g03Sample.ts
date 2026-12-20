import { computed, onBeforeUnmount, reactive, watch } from 'vue'
import { l12State } from '../net'
import { platformState } from '../platform'
import { canRun } from './g01Start'
import { runTarget } from './g01Session'
import { SampleLog, type SampleAction } from './g03Log'

// Loaded only by the two test-only G01 components. Survives the route handoff,
// never a change of identity, permission loss, page unload or browser refresh.
export const sampleLog = reactive(new SampleLog())
const clear = () => sampleLog.clear()
watch([() => platformState.account?.id, canRun, () => !!platformState.token], clear, { flush: 'sync' })
if (typeof window !== 'undefined') window.addEventListener('pagehide', clear)

export function toggleLog() {
  if (!canRun()) return clear()
  if (sampleLog.enabled) sampleLog.stop()
  else sampleLog.start()
}

export function downloadLog(format: 'csv' | 'json') {
  if (!canRun() || !sampleLog.rows.length) return
  const type = format === 'csv' ? 'text/csv;charset=utf-8' : 'application/json'
  const url = URL.createObjectURL(new Blob([sampleLog.serialize(format)], { type }))
  const link = document.createElement('a')
  link.href = url
  link.download = 'G03-sample.' + format
  link.click()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

// Only recognize sample board controls. Do not inspect text, labels, attributes
// carrying choices, instance ids, command data, or arbitrary application clicks.
function classify(e: Element): SampleAction | null {
  if (e.closest('.runner, input, textarea, [contenteditable], :disabled, [aria-disabled=true]')) return null
  if (e.closest('.battle-route-controls .balanced-copy-button')) return '返回'
  if (e.closest('.mobile-card-inspector header button, .mobile-card-inspector-handle.open')) return '收起详情'
  if (e.closest('.mobile-card-inspector-handle, .prompt-more')) return '展开详情'
  if (e.closest('.prompt-minimize, .board-control-minimize, .combat-decision-minimize, .payment-fold')) return '最小化'
  if (e.closest('.prompt-minimized-bar button, .board-control-restore, .mobile-morale-restore')) return '恢复'
  if (e.closest('.mobile-morale-header-actions button')) return e.closest('button:first-child') ? '最小化' : '返回'
  if (e.closest('.l12-hand .l12-scroll-next, .l12-hand .l12-scroll-previous, .prompt-panel .l12-scroll-next, .prompt-panel .l12-scroll-previous')) return '翻页'
  if (e.closest('.decline-action, [data-ui-contract="minimum-decline-action"]')) return '主动取消'
  if (e.closest('[data-tutorial-action="end-turn"]')) return '结束回合'
  if (e.closest('[data-tutorial-action="decline-defense"], [data-tutorial-action="confirm-defense"]')) return '防御决定'
  if (e.closest('.prompt-confirm-choice, [data-tutorial-action="confirm-payment"]')) return '确认'
  if (e.closest('.mobile-morale-stack-trigger')) return '打开士气'
  if (e.closest('.mobile-morale-choice.selected, .morale-orb.payable.selected')) return '取消选择'
  if (e.closest('.mobile-morale-choice, .morale-orb.payable')) return '士气'
  const candidate = e.closest('.prompt-card-candidate')
  if (candidate) {
    if (candidate.matches('.selected')) return '取消选择'
    if (candidate.closest('.prompt-choices')?.querySelector('.prompt-card-candidate.selected')) return '切换目标'
    return '候选'
  }
  if (e.closest('.prompt-panel button, .mobile-battle-dock [data-tutorial-choice]')) return '候选'
  if (e.closest('.prompt-action-footer, .prompt-card-strip')) return '面板空白'
  if (e.closest('.l12-hand .card-tile')) return '手牌'
  if (e.closest('.formation-slot.available')) return '站位'
  if (e.closest('.formation-slot, .felt-board .card-tile, .card-context-actions button, .l12-actions button')) return '场上操作'
  return null
}

const surfaces = '.l12-hand, .prompt-panel, .mobile-card-inspector, [data-tutorial-anchor="payment-panel"], .felt-board'

function listen() {
  const controller = new AbortController()
  const options = { capture: true, passive: true, signal: controller.signal }
  let start: { x: number; y: number } | null = null
  let wheelAt = -Infinity
  let suppressTapUntil = -Infinity
  let inputTurn = false
  let timer = 0
  const add = (action: SampleAction) => {
    const t = l12State.tutorial
    if (!t || !sampleLog.enabled || !canRun() || document.hidden) return
    const { l12Rotated, l12Mobile } = document.documentElement.dataset
    sampleLog.input(t.stepId, action, window.visualViewport?.width ?? innerWidth,
      window.visualViewport?.height ?? innerHeight, l12Rotated === 'true', l12Mobile === 'true')
  }
  document.addEventListener('click', event => {
    if (!event.isTrusted || !(event.target instanceof Element)
      || (event.detail && performance.now() < suppressTapUntil)) return
    const action = classify(event.target)
    if (!action) return
    const count = sampleLog.rows.length
    add(action)
    inputTurn = sampleLog.rows.length > count
    clearTimeout(timer)
    timer = window.setTimeout(() => { inputTurn = false }, 0)
  }, options)
  document.addEventListener('touchstart', e => {
    start = e.isTrusted && e.touches.length === 1 && e.target instanceof Element && e.target.closest(surfaces)
      ? { x: e.touches[0].clientX, y: e.touches[0].clientY } : null
    suppressTapUntil = -Infinity
  }, options)
  document.addEventListener('touchmove', e => {
    if (!e.isTrusted || !start || e.touches.length !== 1) return
    const point = e.touches[0]
    if (Math.hypot(point.clientX - start.x, point.clientY - start.y) < 12) return
    start = null
    suppressTapUntil = performance.now() + 450
    add('滑动')
  }, options)
  document.addEventListener('touchcancel', () => { start = null }, options)
  document.addEventListener('wheel', event => {
    if (!event.isTrusted || event.ctrlKey || !(event.target instanceof Element) || !event.target.closest(surfaces)) return
    const now = performance.now()
    if (now - wheelAt >= 180) add('滑动')
    wheelAt = now
  }, options)
  document.addEventListener('visibilitychange', () => { start = null; sampleLog.resetClock() }, options)
  const sent = watch(() => l12State.pendingAction, pending => {
    if (pending && inputTurn) sampleLog.submitted()
    if (!pending) sampleLog.settled(l12State.tutorial?.stepId ?? '')
  }, { flush: 'sync' })
  const phase = watch(() => l12State.tutorial?.stepId, () => sampleLog.resetClock())
  sampleLog.resetClock()
  return () => { controller.abort(); clearTimeout(timer); sent(); phase() }
}

export function useSampleLog(isManual: () => boolean, match: () => string) {
  const eligible = computed(() => {
    const t = l12State.tutorial
    return !!t && canRun() && runTarget(t) !== null && t.matchId === match()
      && l12State.game?.matchId === t.matchId && l12State.room?.roomCode === t.roomCode
      && l12State.accountId === t.accountId && t.accountId === platformState.account?.id
      && t.connectionGeneration === l12State.connectionGeneration && t.sessionId === l12State.sessionId
      && l12State.status === 'online' && !l12State.spectating && !l12State.gmEnabled && !l12State.leavingRoom
  })
  watch([eligible, isManual, () => sampleLog.enabled], ([allowed, manual, enabled], _, cleanup) => {
    if (!allowed) { sampleLog.stop(); return }
    if (manual && enabled) cleanup(listen())
  }, { immediate: true, flush: 'sync' })
  onBeforeUnmount(() => sampleLog.stop())
}
