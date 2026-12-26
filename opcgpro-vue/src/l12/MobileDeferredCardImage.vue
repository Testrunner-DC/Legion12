<script lang="ts">
const callbacks = new WeakMap<Element, () => void>()
const observers = new Map<boolean, IntersectionObserver>()

function observer(desktop: boolean) {
  let shared = observers.get(desktop)
  if (!shared) {
    shared = new IntersectionObserver((entries, current) => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue
        callbacks.get(entry.target)?.()
        callbacks.delete(entry.target)
        current.unobserve(entry.target)
      }
    }, {
      root: null,
      rootMargin: '640px 0px',
      // On desktop the grid has its own scrollport. Keep one row ahead
      // where supported, without warming the browser's multi-screen margin.
      scrollMargin: desktop ? '220px 0px' : '0px',
    })
    observers.set(desktop, shared)
  }
  return shared
}
</script>

<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import CardImage from './CardImage.vue'

const props = defineProps<{
  cardId?: string
  legacyUrl?: string
  alt: string
}>()

const root = ref<HTMLElement | null>(null)
const visible = ref(false)
const mountedOnDesktop = ref(false)
let stopObserving: (() => void) | null = null

onMounted(() => {
  const deferOnThisDevice = window.matchMedia('(max-width: 900px), (pointer: coarse)').matches
  // Desktop keeps the full card grid and image nodes, including alt text.
  // Avoid the browser's large lazy-load window until the tile is nearby.
  mountedOnDesktop.value = !deferOnThisDevice
  if (!root.value || typeof IntersectionObserver === 'undefined') {
    visible.value = true
    return
  }
  const target = root.value
  callbacks.set(target, () => { visible.value = true })
  const current = observer(mountedOnDesktop.value)
  current.observe(target)
  stopObserving = () => {
    callbacks.delete(target)
    current.unobserve(target)
  }
})

onBeforeUnmount(() => stopObserving?.())
</script>

<template>
  <span ref="root" class="mobile-deferred-card-image">
    <CardImage v-if="visible || mountedOnDesktop" :defer-source="!visible" :card-id="props.cardId" :legacy-url="props.legacyUrl" :alt="props.alt" intent="thumb"/>
  </span>
</template>

<style scoped>
.mobile-deferred-card-image{display:block;width:100%;height:100%;background:#090d0e}
.mobile-deferred-card-image :deep(.l12-card-image){width:100%;height:100%}
.mobile-deferred-card-image :deep(img:not([src])){opacity:0}
</style>
