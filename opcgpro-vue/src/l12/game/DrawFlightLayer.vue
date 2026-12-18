<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { ActionEvent } from '../types'
import { landscapeTeleportTarget, viewportLayoutRect, viewportRect } from '../mobileViewport'
import { acquireAuthoritativeCardVisibility } from './authoritativeCardVisibility'

// Draws fly in parallel. Only the newly rendered hand positions participate,
// including anonymous backs. Do not read face data to infer private identities.
const props = defineProps<{
  events: ActionEvent[]
  matchId?: string | null
  revision: number
  paused?: boolean
  synchronizing?: boolean
}>()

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
const landings = new Map<string, { target: HTMLElement; finish: () => void }>()
let hands = new Map<number, HTMLElement[]>()
let lastRevision = -1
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
  return element instanceof HTMLElement ? viewportRect(element) : null
}

function clearFlights() {
  for (const landing of landings.values()) landing.finish()
}

function handSlots() {
  const result = new Map<number, HTMLElement[]>()
  for (const row of document.querySelectorAll<HTMLElement>('[data-l12-game-stage] .l12-hand[data-player-index]')) {
    const slots = row.querySelectorAll<HTMLElement>(':scope > .hand-card-wrap, :scope > .card-back')
    result.set(Number(row.dataset.playerIndex), [...slots])
  }
  return result
}

function processDrawEvents() {
  const events = props.events
  const previous = hands
  hands = handSlots()
  for (const landing of landings.values()) if (!landing.target.isConnected) landing.finish()
  if (props.synchronizing || props.revision < lastRevision) {
    cursor = -1
    clearFlights()
  }
  lastRevision = props.revision
  if (cursor < 0) {
    cursor = Math.max(0, ...events.map(event => event.sequence))
    return
  }
  const fresh = events.filter(event => event.sequence > cursor).sort((a,b) => a.sequence - b.sequence)
  const draws = new Map<number, number[]>()
  for (const event of fresh) {
    cursor = event.sequence
    const drawn = drawCountOf(event)
    if (event.type !== 'draw' && drawn <= 0) continue
    const seat = event.playerIndex
    if (seat == null) continue
    const batch = draws.get(seat) ?? []
    for (let i = 0; i < drawn; i++) batch.push(event.sequence)
    draws.set(seat, batch)
  }
  // Once the hand is visible behind a decision, never replay an old draw over it.
  if (props.paused || document.documentElement.dataset.l12Animation === 'off') return
  let stagger = 0
  for (const [playerIndex, sequences] of draws) {
    const before = previous.get(playerIndex)
    const after = hands.get(playerIndex)
    if (!before || !after || after.length - before.length !== sequences.length) continue
    const targets = after.filter(node => !before.includes(node))
    // Mixed/replaced hands are ambiguous. Leave their slots visible.
    if (targets.length !== sequences.length) continue
    const from = rectOf(`[data-l12-zone="library"][data-tutorial-player-index="${playerIndex}"]`)
    const to = rectOf(`[data-l12-zone="hand"][data-player-index="${playerIndex}"]`)
    // 锚点缺失时宁可不播，也不要猜一个位置。
    if (!from || !to || !from.height || !to.height) continue
    // Measure the untransformed slot, not the fan's rotated bounding box.
    // The teleport host applies the same viewport rotation as the board.
    const slot = targets[0]!
    const handCard = viewportLayoutRect(slot.querySelector<HTMLElement>('.card-tile') ?? slot)
    const height = handCard.height > 0 && handCard.width > 0
      ? Math.min(handCard.height, handCard.width * 7 / 5)
      : Math.max(30, Math.min(56, to.height * .52))
    const width = height * 5 / 7
    const duration = Math.max(160, Math.round(420 * scale()))
    // turn-begin 可能一次报“摸N张”：按张数播放，每张错开 70ms。
    for (const [copy, target] of targets.entries()) {
      const delay = stagger
      stagger = Math.min(210, stagger + 70)
      const key = `${sequences[copy]}:${++serial}`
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
      const release = acquireAuthoritativeCardVisibility(target)
      const finish = () => {
        if (!landings.delete(key)) return
        clearTimeout(timer)
        flights.value = flights.value.filter(item => item.key !== key)
        release()
      }
      const timer = setTimeout(finish, duration + delay + 140)
      landings.set(key, { target, finish })
    }
  }
}

onMounted(processDrawEvents)
watch(() => props.matchId, () => { cursor = -1; clearFlights() })
watch(() => [props.matchId, props.revision, props.synchronizing, props.events], processDrawEvents, { flush:'post' })
onBeforeUnmount(clearFlights)
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()">
    <span v-for="flight in flights" :key="flight.key" class="draw-flight-back" aria-hidden="true"
      data-ui-contract="draw-flight-back"
      @animationend.self="landings.get(flight.key)?.finish()"
      @animationcancel.self="landings.get(flight.key)?.finish()"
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
.draw-flight-back{position:fixed;z-index:var(--l12-battle-vfx-layer,5060);border:1px solid rgba(202,170,96,.85);border-radius:4px;background:linear-gradient(160deg,#1b2330,#0b1017 62%,#161d27);background-image:url('/assets/l12/card-back-official-v3.webp');background-size:cover;background-position:center;box-shadow:0 6px 16px rgba(0,0,0,.55);pointer-events:none!important;opacity:0;animation-name:draw-flight-move;animation-timing-function:cubic-bezier(.3,.6,.35,1);animation-fill-mode:both}
@keyframes draw-flight-move{0%{opacity:1;transform:translate(0,0) scale(.86)}100%{opacity:1;transform:translate(var(--draw-dx),var(--draw-dy)) scale(1)}}
:global(html[data-l12-animation="off"] .draw-flight-back){display:none}
</style>
