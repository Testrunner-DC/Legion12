<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import type { ActionEvent } from '../types'

// 洗切 / 重排牌库此前完全没有反馈（台账 EFF-01/EFF-02 的"牌库类"缺口）：
// 玩家看到牌库数量没变、盘面没动，实际上顺序已经变了。
// 这里只在牌库堆上叠一圈脉冲，不读取任何牌面身份，也不改真实 DOM 结构。
const props = defineProps<{ events: ActionEvent[]; matchId?: string | null; paused?: boolean }>()

type Pulse = { key: string; x: number; y: number; size: number; label: string }

const pulses = ref<Pulse[]>([])
const timers = new Set<ReturnType<typeof setTimeout>>()
// 同上：-1 = 未建立基线，避免中途挂载时把历史洗切一次性补播。
let cursor = -1
let serial = 0

function scale() {
  const raw = Number.parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--l12-animation-scale'))
  return Number.isFinite(raw) && raw > 0 ? raw : 1
}

function pileRect(playerIndex: number | null) {
  const selector = playerIndex === null
    ? '[data-l12-zone="library"][data-tutorial-player-index]'
    : `[data-l12-zone="library"][data-tutorial-player-index="${playerIndex}"]`
  const element = document.querySelector(selector)
  return element instanceof HTMLElement ? element.getBoundingClientRect() : null
}

function clearPulses() {
  for (const timer of timers) clearTimeout(timer)
  timers.clear()
  pulses.value = []
}

watch(() => props.matchId, () => {
  cursor = -1
  clearPulses()
})

watch(() => props.events, events => {
  if (!events?.length) return
  if (cursor < 0) {
    cursor = Math.max(...events.map(event => event.sequence))
    return
  }
  const fresh = events
    .filter(event => event.sequence > cursor)
    .sort((left, right) => left.sequence - right.sequence)
  for (const event of fresh) {
    cursor = Math.max(cursor, event.sequence)
    if (props.paused) continue
    if (event.type !== 'shuffle' && event.type !== 'reorder') continue
    const playerIndex = typeof event.playerIndex === 'number' ? event.playerIndex : null
    const rect = pileRect(playerIndex)
    if (!rect || !rect.width) continue
    const duration = Math.max(360, Math.round(620 * scale()))
    const key = `${event.sequence}:${++serial}`
    pulses.value = [...pulses.value, {
      key,
      x: rect.left + rect.width / 2,
      y: rect.top + rect.height / 2,
      size: Math.max(rect.width, rect.height) * 1.35,
      label: event.type === 'shuffle' ? '洗切牌库' : '重新排序',
    }]
    const timer = setTimeout(() => {
      pulses.value = pulses.value.filter(item => item.key !== key)
      timers.delete(timer)
    }, duration + 60)
    timers.add(timer)
  }
}, { immediate: true })

onBeforeUnmount(clearPulses)
</script>

<template>
  <Teleport to="body">
    <span v-for="pulse in pulses" :key="pulse.key" class="deck-pulse" aria-hidden="true"
      data-ui-contract="deck-order-pulse"
      :style="{ left: `${pulse.x}px`, top: `${pulse.y}px`, width: `${pulse.size}px`, height: `${pulse.size}px` }">
      <i>{{ pulse.label }}</i>
    </span>
  </Teleport>
</template>

<style scoped>
.deck-pulse{position:fixed;z-index:var(--l12-battle-vfx-layer,5060);display:grid;place-items:center;transform:translate(-50%,-50%);border:2px solid rgba(120,190,255,.85);border-radius:50%;pointer-events:none;animation:deck-pulse-ring ease-out both;animation-duration:calc(620ms * var(--l12-animation-scale,1))}
.deck-pulse i{font-style:normal;font-weight:900;font-size:var(--l12-board-copy,13px);color:#c8e6ff;text-shadow:0 1px 4px rgba(0,0,0,.9);white-space:nowrap}
@keyframes deck-pulse-ring{0%{opacity:0;transform:translate(-50%,-50%) scale(.72)}30%{opacity:1}100%{opacity:0;transform:translate(-50%,-50%) scale(1.08)}}
:global(html[data-l12-animation="off"] .deck-pulse){display:none}
</style>
