<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { projectLog } from './logViewModel'
import type { ActionEvent, Card } from '../types'

export type LogReadingPosition = {
  anchor?: number
  offset: number
  combats: number[]
  actions: number[]
}
const props = defineProps<{ resume?: LogReadingPosition; events: ActionEvent[]; you: number; names: string[]; neutralView?: boolean; firstPlayer?: number; pendingCombatId?: string; isAlliedTurn?: (actor: number) => boolean }>()
const emit = defineEmits<{ focus: [card: Card] }>()
const list = ref<HTMLElement | null>(null)
const content = ref<HTMLElement | null>(null)
const followLatest = ref(props.resume?.anchor == null)
let disposed = false
let resizeObserver: ResizeObserver | undefined
let touchY: number | undefined
const expandedCombats = ref(new Set<number>(props.resume?.combats))
const expandedActions = ref(new Set<number>(props.resume?.actions))
// 展示层措辞映射（甲方案）：只改显示，不改投影数据，因此不动任何既有契约与回放文本。
function display(text: string) {
  return text
    // 打出事件自身的文案里夹着过程叙述，玩家只需要结果。
    .replace(/并发动[^，。；：]*[，。；]?/g, '')
    .replace(/推进试炼[，。；]?/g, '')
    .replace(/抽取\s*(\d+)\s*张牌(?![库])/g, '摸$1张')
    .replace(/[，、]\s*$/, '')
}
// A team turn belongs to the side. Individual actions keep their seat labels.
const teamTurns = computed(() => {
  if (!props.isAlliedTurn) return
  const labels = new Map<number, string>()
  for (const event of props.events) {
    if (event.type !== 'turn-start' || event.playerIndex == null) continue
    const allied = props.isAlliedTurn(event.playerIndex)
    labels.set(event.sequence, props.neutralView ? (allied ? '下方' : '上方') : (allied ? '我方' : '对方'))
  }
  return labels
})
const projected = computed(() => projectLog(props.events, props.you, props.names, props.neutralView ?? false, props.firstPlayer, props.pendingCombatId))
// Group the full event stream before windowing. Otherwise a combat or chain
// whose opening event is outside the window would lose its details.
// Most boards show fewer than ten rows. Start with a buffer, then grow
// for tall panels and small fonts without measuring every individual row.
const recentRows = ref(24)
let growingWindow = false
const revealBatch = 48
const firstWhileReading = ref<number | null>(null)
// Keep only sequence numbers and a logical pixel offset, never cards or event text.
// offsetTop stays in board coordinates even when the mobile canvas is rotated.
function readingPosition(): LogReadingPosition {
  const top = list.value?.scrollTop ?? 0
  const rows = content.value?.querySelectorAll<HTMLElement>('[data-event-sequence]')
  const first = !followLatest.value && rows
    ? Array.from(rows).find(row => row.offsetTop + row.offsetHeight > top) : undefined
  return {
    anchor: first ? Number(first.dataset.eventSequence) : undefined,
    offset: first ? Math.max(0, top - first.offsetTop) : 0,
    combats: [...expandedCombats.value], actions: [...expandedActions.value],
  }
}
defineExpose({ readingPosition })
const anchor = props.resume?.anchor
if (anchor != null) {
  const index = projected.value.findIndex(row => row.sequence === anchor)
  // If the history window advanced, resume from the oldest remaining event.
  firstWhileReading.value = projected.value[Math.max(0, index - recentRows.value)]?.sequence ?? null
}
const start = computed(() => {
  const rows = projected.value
  if (followLatest.value || firstWhileReading.value == null) return Math.max(0, rows.length - recentRows.value)
  // Appending should leave a reader's first row in place. When the server
  // rolls its history window forward, keep all remaining rows available.
  return Math.max(0, rows.findIndex(row => row.sequence === firstWhileReading.value))
})
const visible = computed(() => start.value ? projected.value.slice(start.value) : projected.value)

function pauseFollowing() {
  if (!followLatest.value) return
  firstWhileReading.value = visible.value[0]?.sequence ?? null
  followLatest.value = false
}
async function revealEarlier(node: HTMLElement, all = false) {
  if (!start.value || followLatest.value) return
  const height = node.scrollHeight
  const index = all ? 0 : Math.max(0, start.value - revealBatch)
  firstWhileReading.value = projected.value[index].sequence
  await nextTick()
  if (!disposed && list.value === node && !followLatest.value) {
    node.scrollTop = all ? 0 : node.scrollTop + node.scrollHeight - height
  }
}
const icons = { attack: '⚔', defense: '🛡', support: '✚', effect: '✦', disaster: '☄', dice: '⚀', 'hand-add': '✋', draw: '◇', play: '▶', info: '·', 'game-over': '★' } as const

function toggleCombat(sequence: number) {
  const next = new Set(expandedCombats.value)
  if (next.has(sequence)) next.delete(sequence)
  else next.add(sequence)
  expandedCombats.value = next
}
function toggleAction(sequence: number) {
  const next = new Set(expandedActions.value)
  if (next.has(sequence)) next.delete(sequence)
  else next.add(sequence)
  expandedActions.value = next
}
function onScroll() {
  const node = list.value
  // Layout/anchoring can also emit scroll events. Only user input pauses
  // following; reaching the bottom always resumes it.
  if (!node) return
  if (isAtBottom(node)) followLatest.value = true
  else if (!followLatest.value && node.scrollTop < node.clientHeight) void revealEarlier(node)
}
function isAtBottom(node: HTMLElement) {
  return node.scrollHeight - node.scrollTop - node.clientHeight <= 2
}
function onScrollIntent(delta: number) {
  const node = list.value
  if (!node || !delta) return
  if ((delta < 0 && (node.scrollTop > 0 || start.value > 0)) || (delta > 0 && !isAtBottom(node))) pauseFollowing()
  if (delta < 0 && node.scrollTop === 0) void revealEarlier(node)
}
function onWheel(event: WheelEvent) { onScrollIntent(event.deltaY) }
function onTouchStart(event: TouchEvent) { touchY = event.touches[0]?.clientY }
function onTouchMove(event: TouchEvent) {
  const next = event.touches[0]?.clientY
  if (next != null && touchY != null) onScrollIntent(touchY - next)
  touchY = next
}
function onKeydown(event: KeyboardEvent) {
  if (event.target !== list.value) return
  if (event.key === 'Home' && list.value && start.value > 0) {
    event.preventDefault()
    pauseFollowing()
    void revealEarlier(list.value, true)
    return
  }
  if (['ArrowUp', 'PageUp', 'Home'].includes(event.key) || (event.key === ' ' && event.shiftKey)) onScrollIntent(-1)
  if (['ArrowDown', 'PageDown', 'End'].includes(event.key) || (event.key === ' ' && !event.shiftKey)) onScrollIntent(1)
}
function onPointerDown(event: PointerEvent) {
  // Native scrollbar dragging has no wheel/touch event. Card/detail clicks
  // remain ordinary clicks and do not opt out of following.
  if (event.pointerType !== 'mouse' || event.target !== list.value) return
  const node = list.value
  if (!node) return
  const scrollbarWidth = node.offsetWidth - node.clientWidth
  if (scrollbarWidth > 0 && event.clientX >= node.getBoundingClientRect().right - scrollbarWidth
    && node.scrollHeight > node.clientHeight) pauseFollowing()
}
async function scrollLatestIfFollowing() {
  await nextTick()
  const node = list.value
  if (disposed || !followLatest.value || !node) return
  const viewport = node.clientHeight
  if (viewport <= 0) return
  let height = node.scrollHeight
  if (!growingWindow && start.value > 0 && height < viewport * 1.2) {
    // A nearly full window needs only a few older rows. Leave some slack for
    // variable row heights, then recheck the actual buffer after Vue patches.
    // When content fits, scrollHeight is clamped to the viewport and cannot
    // estimate row height reliably. Grow geometrically until it overflows.
    const nextRows = height > viewport ? Math.ceil(recentRows.value * viewport * 1.25 / height) : recentRows.value * 2
    growingWindow = true
    recentRows.value = Math.min(projected.value.length, nextRows)
    await nextTick()
    growingWindow = false
    if (disposed || !followLatest.value || node !== list.value) return
    height = node.scrollHeight
    if (start.value > 0 && height < node.clientHeight * 1.2)
      void scrollLatestIfFollowing()
  }
  node.scrollTop = height
}
function latest() {
  followLatest.value = true
  void scrollLatestIfFollowing()
}
// A combat/effect summary can grow without changing its first sequence.
// Once both boxes are being observed, an equal-height rolling window
// remains at the bottom (scroll anchoring is disabled on event-content).
// Let an actual size change scroll it before paint, without forcing layout
// from Vue's post-flush microtask on every append. Keep initial sizing,
// short histories, explicit jumps and browsers without observations eager.
let observedSize = false
watch(visible, () => {
  if (!observedSize || !start.value) void scrollLatestIfFollowing()
}, { flush: 'post' })
watch([expandedCombats, expandedActions], () => { void scrollLatestIfFollowing() }, { flush: 'post' })
onMounted(() => {
  if (anchor != null && list.value && content.value) {
    const row = content.value.querySelector<HTMLElement>(`[data-event-sequence="${anchor}"]`)
    list.value.scrollTop = row ? row.offsetTop + Math.min(props.resume?.offset ?? 0, row.offsetHeight - 1) : 0
    if (isAtBottom(list.value)) followLatest.value = true
  }
  void scrollLatestIfFollowing()
  if (typeof ResizeObserver === 'undefined') return
  resizeObserver = new ResizeObserver(() => {
    observedSize = true
    void scrollLatestIfFollowing()
  })
  if (list.value) resizeObserver.observe(list.value)
  if (content.value) resizeObserver.observe(content.value)
})
onBeforeUnmount(() => {
  disposed = true
  resizeObserver?.disconnect()
})
</script>

<template>
  <div class="battle-event-log" data-ui-contract="perspective-battle-log">
    <div ref="list" class="event-list" tabindex="0" @scroll="onScroll" @wheel.passive="onWheel"
      @touchstart.passive="onTouchStart" @touchmove.passive="onTouchMove" @keydown="onKeydown"
      @pointerdown="onPointerDown" @pointerup="onScroll">
      <div ref="content" class="event-content">
      <template v-for="row in visible" :key="`${row.kind}:${row.sequence}`">
        <h4 v-if="row.kind === 'turn'" class="turn-divider" :data-event-sequence="row.sequence">
          {{ row.round ? `第 ${row.round} 回合` : '回合开始' }} · {{ teamTurns?.get(row.sequence) ?? row.side }}回合
        </h4>
        <article v-else-if="row.kind === 'combat'" class="combat-summary" :data-event-sequence="row.sequence">
          <div class="combat-main">
            <span class="event-icon" aria-hidden="true">{{ icons.attack }}</span>
            <span class="combat-cards">
              <button class="log-card-link" @click="emit('focus', row.attacker)">〈{{ row.attacker.name }}〉</button>
              <b v-if="row.attackTroops != null">{{ row.attackTroops }}</b><span> vs </span>
              <span v-if="typeof row.defender === 'string'">{{ row.defender }}</span>
              <button v-else class="log-card-link" @click="emit('focus', row.defender)">〈{{ row.defender.name }}〉</button>
              <b v-if="row.defendTroops != null">{{ row.defendTroops }}</b>
              <span> · {{ row.result }}</span><span v-if="row.damage != null" class="event-badge neg">−{{ row.damage }}点</span>
            </span>
            <button class="combat-toggle" :aria-expanded="expandedCombats.has(row.sequence)" @click="toggleCombat(row.sequence)">
              {{ expandedCombats.has(row.sequence) ? '收起' : '明细' }} {{ expandedCombats.has(row.sequence) ? '▴' : '▾' }}
            </button>
          </div>
          <div v-if="expandedCombats.has(row.sequence)" class="combat-detail">
            <p v-for="(detail, detailIndex) in row.detail" :key="`${detail.sequence}:${detailIndex}`" :class="['battle-event', `event-${detail.icon}`]">
              <span class="event-icon" aria-hidden="true">{{ icons[detail.icon] }}</span>
              <span class="event-message"><strong v-if="detail.actor" class="event-side">{{ detail.actor }} </strong><template v-for="(part, index) in detail.parts" :key="index"><button v-if="part.card" class="log-card-link" @click="emit('focus', part.card)">{{ display(part.text) }}</button><span v-else>{{ display(part.text) }}</span></template><span v-for="item in detail.badges" :key="item.value" :class="['event-badge', item.tone]">{{ item.value }}</span><span v-if="detail.effectText" class="event-effect"><b>效果原文</b>{{ detail.effectText }}</span></span>
            </p>
          </div>
        </article>
        <div v-else :class="row.detail?.length ? 'action-summary' : row.effectText ? 'rule-summary' : ''" :data-event-sequence="row.sequence">
          <p :class="['battle-event', `event-${row.icon}`]">
            <span class="event-icon" aria-hidden="true">{{ icons[row.icon] }}</span>
            <span class="event-message"><strong v-if="row.actor" class="event-side">{{ row.actor }} </strong><template v-for="(part, index) in row.parts" :key="index"><button v-if="part.card" class="log-card-link" @click="emit('focus', part.card)">{{ display(part.text) }}</button><span v-else>{{ display(part.text) }}</span></template><span v-for="item in row.badges" :key="item.value" :class="['event-badge', item.tone]">{{ item.value }}</span></span>
          </p>
          <button v-if="row.detail?.length || row.effectText" class="action-toggle" :aria-expanded="expandedActions.has(row.sequence)" @click="toggleAction(row.sequence)">
            {{ expandedActions.has(row.sequence) ? '收起 ▴' : row.detail?.length ? '查看明细 ▾' : '原文 ▾' }}
          </button>
          <div v-if="expandedActions.has(row.sequence)" class="combat-detail">
            <p v-if="row.detail?.length" class="log-detail-label">事件明细</p>
            <p v-for="(detail, detailIndex) in row.detail" :key="`${detail.sequence}:${detailIndex}`" :class="['battle-event', `event-${detail.icon}`]">
              <span class="event-icon" aria-hidden="true">{{ icons[detail.icon] }}</span>
              <span class="event-message"><strong v-if="detail.actor" class="event-side">{{ detail.actor }} </strong><template v-for="(part, index) in detail.parts" :key="index"><button v-if="part.card" class="log-card-link" @click="emit('focus', part.card)">{{ display(part.text) }}</button><span v-else>{{ display(part.text) }}</span></template><span v-for="item in detail.badges" :key="item.value" :class="['event-badge', item.tone]">{{ item.value }}</span><span v-if="detail.effectText" class="event-effect"><b>效果原文</b>{{ detail.effectText }}</span></span>
            </p>
            <span v-if="row.effectText" class="event-effect"><b>效果原文</b>{{ row.effectText }}</span>
          </div>
        </div>
      </template>
      <p v-if="!visible.length">等待对局开始</p>
      </div>
    </div>
    <button v-if="!followLatest" class="jump-latest" @click="latest">回到最新记录 ↓</button>
  </div>
</template>

<style scoped>
.event-list>.event-content{overflow-anchor:none;display:flex;flex:none;flex-direction:column;gap:7px}
.battle-event-log{display:flex;min-height:0;flex:1;flex-direction:column;position:relative}.event-list{display:flex;flex:1;min-height:0;flex-direction:column;gap:7px;overflow-y:auto;overflow-x:hidden;overscroll-behavior:contain;padding-right:5px}.battle-event-log .battle-event{display:grid;grid-template-columns:1.6em minmax(0,1fr);gap:6px;margin:0;padding:7px 0;border:0;background:none;font-size:var(--l12-board-copy,13px);line-height:1.55}.event-icon{display:grid;width:1.6em;height:1.6em;place-items:center;color:#8addf3}.event-message{min-width:0;overflow-wrap:anywhere;color:#d7dfdf;font-size:calc(var(--l12-board-copy,13px) * var(--l12-font-scale,1));line-height:1.55}.event-side{font-weight:500;color:#9aa8b1}.battle-event-log .log-card-link{display:inline;padding:0;border:0;border-bottom:1px solid currentColor;background:none;color:#87d9ed;font-size:inherit;font-weight:700;line-height:inherit;text-align:left}.event-badge{display:inline-block;margin-left:5px;padding:0 5px;border:1px solid #687882;background:#182328;color:#d9e0e2;line-height:1.45}.event-badge.pos{border-color:#4d8d67;color:#91deb0}.event-badge.neg{border-color:#9d5661;color:#f0a1ad}.event-effect{display:block;margin-top:5px;color:#b9c4c8;white-space:pre-wrap}.turn-divider{margin:9px 0 2px;padding:7px 0;color:#e7c760;text-align:center;font-size:var(--l12-board-copy,13px);display:flex;align-items:center;gap:9px;justify-content:center}.turn-divider::before,.turn-divider::after{content:'';flex:1;max-width:24%;height:1px;background:#665829}.combat-summary{border:1px solid #485963;background:#111a1f}.combat-main{display:grid;grid-template-columns:1.6em minmax(0,1fr) auto;align-items:center;gap:6px;padding:8px;font-size:var(--l12-board-copy,13px);line-height:1.55}.combat-cards{min-width:0;overflow-wrap:anywhere;color:#d7dfdf;font-size:calc(var(--l12-board-copy,13px) * var(--l12-font-scale,1));line-height:1.55}.combat-cards b{margin-inline:3px;color:#f0d889}.combat-toggle{align-self:stretch;min-width:52px;border:0;border-left:1px solid #43535c;background:transparent;color:#a9cbd5;font:inherit}.combat-detail{margin:0 8px 5px;padding-left:8px;border-left:2px solid #354750}.combat-detail .battle-event:last-child{border-bottom:0}.jump-latest{min-height:34px;border:1px solid #586873;background:#172630;color:#e5d29b;font-size:var(--l12-board-copy,13px)}
.action-summary{border:1px solid #43535c;background:#111a1f}.action-summary>.battle-event{margin:0 8px;border-bottom:0}.action-toggle{display:block;width:100%;min-height:32px;border:0;border-top:1px solid #354750;background:transparent;color:#a9cbd5;font:inherit;text-align:right;padding:3px 10px}.action-summary .combat-detail{margin-top:5px}
.event-content{position:relative}
.rule-summary{display:grid;grid-template-columns:minmax(0,1fr) auto;align-items:center;gap:0 4px}
.rule-summary .action-toggle{border:0;padding:3px;min-width:44px;white-space:nowrap}
.rule-summary .combat-detail{grid-column:1/-1}
.rule-summary .battle-event{margin-inline:0}
.rule-summary .action-toggle:hover,.rule-summary .action-toggle:focus-visible{color:#fff;text-decoration:underline}
.action-toggle[aria-expanded=true]{color:#f1d491}
.log-detail-label,.event-effect b{display:block;margin:3px 0;color:#d9c795;font-size:inherit;font-weight:700}
/* Preserve row heights and the reading anchor when toggling details. */
.event-content :is(.combat-summary,.action-summary) {
  border-color:transparent; background:linear-gradient(90deg,#18303982,transparent);
  box-shadow:inset 2px 0 #548e96;
}
.event-content :is(.combat-summary,.action-summary):has([aria-expanded=true]) { box-shadow:inset 2px 0 #dabe79 }
.event-content :is(.combat-toggle,.action-toggle) { border-color:transparent }
.event-content .log-card-link { border-bottom-color:#87d9ed55 }
.event-content .log-card-link:is(:hover,:focus-visible) { text-decoration:underline;text-underline-offset:2px }
.event-content button:focus-visible { outline:2px solid #f4d28b;outline-offset:-2px }
</style>


