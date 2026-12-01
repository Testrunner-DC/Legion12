<script setup lang="ts">
import { onBeforeUnmount, ref, watch } from 'vue'
import type { ActionEvent } from '../types'

// 战力变化此前只写进战报文字（台账 EFF-04）：以权威 playerTroopsModifier 为唯一数据源，
// 在被改动的那张卡上方浮一次 +/-N，让反击置换、贯穿、贴附等改动当场可见。
// 不解析文本、不推断原因；找不到目标元素的条目直接跳过，不做兜底猜测。
const props = defineProps<{ events: ActionEvent[]; matchId?: string | null; paused?: boolean }>()

type FloatItem = { key: string; x: number; y: number; delta: number }
const floats = ref<FloatItem[]>([])
const timers = new Set<ReturnType<typeof setTimeout>>()
// -1 表示"还没建立基线"：首次挂载（例如中途刷新）时 recentEvents 里带着历史事件，
// 若把 cursor 当作 0 就会把 128 条历史一次性补播成一片浮标。首次先取最大序号当基线。
let cursor = -1
let serial = 0

// 同 PlayerMat：跟随全局动画缩放，只读 CSS 变量，不 import 设置模块。
function floatDuration() {
  const raw = Number.parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--l12-animation-scale'))
  return Number.isFinite(raw) && raw > 0 ? Math.round(1100 * raw) : 1100
}

function clearFloats() {
  for (const timer of timers) clearTimeout(timer)
  timers.clear()
  floats.value = []
}

function targetElement(instanceId: string) {
  const scoped = document.querySelector(`[data-l12-game-board] [data-card-instance-id="${instanceId}"]`)
  if (scoped instanceof HTMLElement) return scoped
  const any = document.querySelector(`[data-card-instance-id="${instanceId}"]`)
  return any instanceof HTMLElement ? any : null
}

watch(() => props.matchId, () => {
  cursor = -1
  clearFloats()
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
    const fact = event.playerTroopsModifier
    const delta = fact?.troopsDelta
    if (!fact?.targetInstanceId || !delta) continue
    const element = targetElement(fact.targetInstanceId)
    if (!element) continue
    const rect = element.getBoundingClientRect()
    if (!rect.width || !rect.height) continue
    const key = `${event.sequence}:${++serial}`
    floats.value = [...floats.value, {
      key,
      x: rect.left + rect.width / 2,
      y: rect.top + Math.min(28, rect.height / 2),
      delta,
    }]
    const timer = setTimeout(() => {
      floats.value = floats.value.filter(item => item.key !== key)
      timers.delete(timer)
    }, floatDuration())
    timers.add(timer)
  }
}, { immediate: true })

onBeforeUnmount(clearFloats)
</script>

<template>
  <Teleport to="body">
    <span v-for="item in floats" :key="item.key" class="troops-delta-float" :class="{ gain: item.delta > 0 }"
      :style="{ left: `${item.x}px`, top: `${item.y}px` }" data-ui-contract="troops-delta-float" aria-hidden="true">{{
        item.delta > 0 ? `+${item.delta}` : item.delta }}</span>
  </Teleport>
</template>

<style scoped>
.troops-delta-float{position:fixed;z-index:var(--l12-battle-vfx-layer,5060);transform:translate(-50%,-50%);font-weight:900;font-size:var(--l12-board-copy,13px);color:#e26a6a;text-shadow:0 1px 6px rgba(0,0,0,.95);pointer-events:none;animation:troops-delta-rise ease-out both;animation-duration:calc(1100ms * var(--l12-animation-scale,1))}
.troops-delta-float.gain{color:#6fcf97}
@keyframes troops-delta-rise{0%{opacity:0;transform:translate(-50%,-30%) scale(.9)}18%{opacity:1;transform:translate(-50%,-50%) scale(1.05)}100%{opacity:0;transform:translate(-50%,-120%) scale(1)}}
:global(html[data-l12-animation="off"] .troops-delta-float){animation:none}
</style>
