<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, useId } from 'vue'
import { landscapeTeleportTarget, viewportRect, visibleViewport } from '../mobileViewport'
import { attackConnectionGeometry } from './attackConnectionPresentation'

const props = defineProps<{ source: string; target: string }>()
const marker = 'target-' + useId()
const path = ref('')
const anchor = ref<HTMLElement>()
let frame = 0
let observer: ResizeObserver | undefined

function refresh() {
  if (frame) return
  frame = requestAnimationFrame(() => {
    frame = 0
    const stage = anchor.value?.closest('[data-l12-game-stage]')
    const card = (id: string) => stage?.querySelector<HTMLElement>(
      `:is(.formation-slot,.l12-hand:not(.hidden),.relic-zone) [data-card-instance-id="${CSS.escape(id)}"], .mini-master[data-card-instance-id="${CSS.escape(id)}"]`)
    const source = card(props.source)
    const target = card(props.target)
    if (!source?.getClientRects().length || !target?.getClientRects().length) {
      path.value = ''
      return
    }
    const from = viewportRect(source)
    const hand = source.closest('.l12-hand')
    const bounds = hand && viewportRect(hand)
    // A scrolled-out card has no visible anchor. Never draw from the hand rail.
    const clipped = bounds && (from.left + from.width / 2 < bounds.left || from.left + from.width / 2 > bounds.right)
    path.value = clipped ? '' : attackConnectionGeometry(from, viewportRect(target), visibleViewport().width)?.path ?? ''
    if (source.getAnimations().concat(target.getAnimations(), source.parentElement?.getAnimations() ?? [])
      .some(animation => animation.playState === 'running' && animation.effect?.getComputedTiming().iterations !== Infinity)) refresh()
  })
}

onMounted(() => {
  const stage = anchor.value?.closest('[data-l12-game-stage]')
  if (!stage) return
  observer = new ResizeObserver(refresh)
  observer.observe(stage)
  stage.addEventListener('transitionrun', refresh)
  stage.addEventListener('transitionend', refresh)
  stage.addEventListener('scroll', refresh, true)
  window.addEventListener('l12-viewport-change', refresh)
  refresh()
})
onBeforeUnmount(() => {
  const stage = anchor.value?.closest('[data-l12-game-stage]')
  stage?.removeEventListener('transitionrun', refresh)
  stage?.removeEventListener('transitionend', refresh)
  stage?.removeEventListener('scroll', refresh, true)
  window.removeEventListener('l12-viewport-change', refresh)
  observer?.disconnect()
  cancelAnimationFrame(frame)
})
</script>

<template>
  <i ref="anchor" hidden />
  <Teleport :to="landscapeTeleportTarget()">
    <svg v-if="path" class="board-target-line" aria-hidden="true">
      <defs>
        <marker :id="marker" viewBox="0 0 8 8" refX="8" refY="4" markerWidth="5" markerHeight="5" orient="auto">
          <path d="M0 0 L8 4 L0 8 L2.4 4 Z" fill="#ffdb82" />
        </marker>
      </defs>
      <path class="trail" :d="path" fill="none" stroke="#ffdb82" stroke-width="3" :marker-end="`url(#${marker})`" />
    </svg>
  </Teleport>
</template>

<style scoped>
.board-target-line {position:fixed;inset:0;width:var(--l12-viewport-width,100vw);height:var(--l12-viewport-height,100vh);z-index:710;pointer-events:none!important}
.trail {filter:drop-shadow(0 1px 2px #221300) drop-shadow(0 0 4px #ffbd4677);animation:trace-in .15s ease-out}
@keyframes trace-in {from {opacity:0}}
:global(html[data-l12-animation="off"] .board-target-line .trail) {animation:none}
</style>
