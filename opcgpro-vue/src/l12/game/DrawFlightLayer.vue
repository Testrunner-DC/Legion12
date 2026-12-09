<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import type { ActionEvent } from '../types'

// 抽牌演出从"单 active 槽的位移层"里独立出来（EFF-03 + EFF-11 折中）：
// 位移层同一时刻只播一个位移，连抽 5 张会变成 5 段串行；抽牌本身只是"卡背从牌库飞到手上"，
// 不需要位移层那套可见性租约，因此这里用独立图层并行播、按 70 ms 错开。
// 只画卡背、不画牌面：抽到的牌身份对对方不可见（与服务端 isMovementCardConcealed 的口径一致）。
const props = defineProps<{ events: ActionEvent[]; matchId?: string | null; paused?: boolean }>()

type Flight = {
  key: string
  x: number
  y: number
  width: number
  height: number
  dx: number
  dy: number
  duration: number
  delay: number
}

const flights = ref<Flight[]>([])
const timers = new Set<ReturnType<typeof setTimeout>>()
// 同上：-1 = 未建立基线，避免中途挂载时把历史抽牌一次性补播。
let cursor = -1
let serial = 0

function scale() {
  const raw = Number.parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--l12-animation-scale'))
  return Number.isFinite(raw) && raw > 0 ? raw : 1
}

// 回合开始的抽牌被服务端合并成一条 turn-begin（不再单独发 draw 事件），
// 只认 draw 会让"摸牌牌背飞行"整体消失；这里同时从 turn-begin 的文案里取张数。
function drawCountOf(event: ActionEvent): number {
  if (event.type === 'draw') return 1
  if (event.type !== 'turn-begin') return 0
  const match = (event.text ?? '').match(/(?:抽取|摸)\s*(\d+)\s*张/)
  return match ? Math.max(0, Math.min(5, Number(match[1]))) : 0
}

function rectOf(selector: string) {
  const element = document.querySelector(selector)
  return element instanceof HTMLElement ? element.getBoundingClientRect() : null
}

function clearFlights() {
  for (const timer of timers) clearTimeout(timer)
  timers.clear()
  flights.value = []
}

watch(() => props.matchId, () => {
  cursor = -1
  clearFlights()
})

// 解除暂停时重跑一次：把暂停期间被扣住的抽牌补播。
watch(() => props.paused, paused => { if (!paused) processDrawEvents() })

watch(() => props.events, () => processDrawEvents())

function processDrawEvents() {
  const events = props.events
  if (!events?.length) return
  if (cursor < 0) {
    cursor = Math.max(...events.map(event => event.sequence))
    return
  }
  const fresh = events
    .filter(event => event.sequence > cursor)
    .sort((left, right) => left.sequence - right.sequence)
  let stagger = 0
  for (const event of fresh) {
    const drawn = drawCountOf(event)
    // 弹窗期间不推进游标：抽牌事件必须先留着，解除暂停后再补播。
    // 旧顺序（先推游标再看 paused）会让暂停期间的每次抽牌都被永久吞掉。
    if (props.paused && drawn > 0) return
    cursor = Math.max(cursor, event.sequence)
    // 抽牌由本图层处理：draw 之外，turn-begin 里的“摸N张”也算一次抽牌（见 drawCountOf）。
    if (event.type !== 'draw' && drawn <= 0) continue
    const playerIndex = event.playerIndex ?? 0
    const from = rectOf(`[data-l12-zone="library"][data-tutorial-player-index="${playerIndex}"]`)
    const to = rectOf(`[data-l12-zone="hand"][data-player-index="${playerIndex}"]`)
    // 锚点缺失时宁可不播，也不要猜一个位置。
    if (!from || !to || !from.height || !to.height) continue
    // Match the real hand card so the flying back reads as "this card", not a token. The hand
    // zone rect is only a fallback because it is the row's box, not a card's.
    const handCard = rectOf(`[data-l12-zone="hand"][data-player-index="${playerIndex}"] .card-tile`)
      ?? rectOf('.l12-hand .card-tile')
    const height = handCard && handCard.height > 0
      ? Math.round(handCard.height)
      : Math.max(30, Math.min(56, Math.round(to.height * 0.52)))
    const width = handCard && handCard.width > 0 ? Math.round(handCard.width) : Math.round(height / 1.42)
    const duration = Math.max(160, Math.round(420 * scale()))
    // turn-begin 可能一次报“摸N张”：按张数播放，每张错开 70ms。
    for (let copy = 0; copy < drawn; copy++) {
      const delay = stagger
      stagger = Math.min(210, stagger + 70)
      const key = `${event.sequence}:${++serial}`
      flights.value = [...flights.value, {
        key,
        x: from.left + from.width / 2 - width / 2,
        y: from.top + from.height / 2 - height / 2,
        width,
        height,
      dx: to.left + to.width / 2 - width / 2 - (from.left + from.width / 2 - width / 2),
        dy: to.top + to.height / 2 - height / 2 - (from.top + from.height / 2 - height / 2),
        duration,
        delay,
      }]
      const timer = setTimeout(() => {
        flights.value = flights.value.filter(item => item.key !== key)
        timers.delete(timer)
      }, duration + delay + 140)
      timers.add(timer)
    }
  }
}

processDrawEvents()

onBeforeUnmount(clearFlights)
</script>

<template>
  <Teleport to="body">
    <span v-for="flight in flights" :key="flight.key" class="draw-flight-back" aria-hidden="true"
      data-ui-contract="draw-flight-back"
      :style="{
        left: `${flight.x}px`,
        top: `${flight.y}px`,
        width: `${flight.width}px`,
        height: `${flight.height}px`,
        '--draw-dx': `${flight.dx}px`,
        '--draw-dy': `${flight.dy}px`,
        animationDuration: `${flight.duration}ms`,
        animationDelay: `${flight.delay}ms`,
      }" />
  </Teleport>
</template>

<style scoped>
.draw-flight-back{position:fixed;z-index:var(--l12-battle-vfx-layer,5060);border:1px solid rgba(202,170,96,.85);border-radius:4px;background:linear-gradient(160deg,#1b2330,#0b1017 62%,#161d27);background-image:url('/assets/l12/card-back-official-v3.webp');background-size:cover;background-position:center;box-shadow:0 6px 16px rgba(0,0,0,.55);pointer-events:none;opacity:0;animation-name:draw-flight-move;animation-timing-function:cubic-bezier(.3,.6,.35,1);animation-fill-mode:both}
@keyframes draw-flight-move{0%{opacity:0;transform:translate(0,0) scale(.86)}14%{opacity:1}100%{opacity:1;transform:translate(var(--draw-dx),var(--draw-dy)) scale(1)}}
:global(html[data-l12-animation="off"] .draw-flight-back){display:none}
</style>
