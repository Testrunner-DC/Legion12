<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import type { ActionEvent } from '../types'

const props = defineProps<{ events: ActionEvent[]; matchId: string }>()

interface Roll { key: string; instanceId: string; from: number; to: number; startedAt: number }
const rolls = ref<Roll[]>([])
const seen = new Set<string>()
let raf = 0

function cardRect(instanceId: string) {
  const el = document.querySelector(`[data-card-instance-id="${instanceId}"]`)
  return el instanceof HTMLElement ? el.getBoundingClientRect() : null
}

function accept(event: ActionEvent) {
  const fact = event.playerTroopsModifier
  const id = fact?.targetInstanceId
  const delta = fact?.troopsDelta
  if (!id || !delta) return
  const key = `${props.matchId}:${event.sequence}:${id}`
  if (seen.has(key)) return
  seen.add(key)
  const el = document.querySelector(`[data-card-instance-id="${id}"]`)
  const current = Number((el as HTMLElement | null)?.dataset?.troops)
  const from = Number.isFinite(current) ? current : 0
  rolls.value = [...rolls.value, { key, instanceId: id, from, to: from + delta, startedAt: performance.now() }]
  if (!raf) raf = requestAnimationFrame(tick)
}

// 只做数字滚动：从变化前数值滚到变化后数值，不做高亮、闪光或缩放。
function tick() {
  const now = performance.now()
  const DURATION = 420
  rolls.value = rolls.value
    .map(roll => ({ ...roll }))
    .filter(roll => now - roll.startedAt < DURATION + 320)
  if (rolls.value.length) raf = requestAnimationFrame(tick)
  else raf = 0
}

function label(roll: Roll) {
  const progress = Math.min(1, (performance.now() - roll.startedAt) / 420)
  const value = Math.round(roll.from + (roll.to - roll.from) * progress)
  return value.toLocaleString()
}

watch(() => props.events, events => { for (const event of events) accept(event) }, { immediate: true })
onBeforeUnmount(() => { if (raf) cancelAnimationFrame(raf) })
</script>

<template>
  <Teleport to="body">
    <div v-for="roll in rolls" :key="roll.key" class="l12-troops-roll"
      :style="(() => { const r = cardRect(roll.instanceId); return r
        ? { left: Math.round(r.x + r.width / 2) + 'px', top: Math.round(r.y - 8) + 'px' }
        : { display: 'none' } })()">{{ label(roll) }}</div>
  </Teleport>
</template>

<style scoped>
.l12-troops-roll{position:fixed;transform:translate(-50%,-100%);z-index:var(--l12-battle-vfx-layer,5060);
  font-variant-numeric:tabular-nums;font-weight:700;font-size:15px;line-height:1;
  color:#f3e9d8;text-shadow:0 1px 2px rgba(0,0,0,.9);pointer-events:none;white-space:nowrap}
</style>
