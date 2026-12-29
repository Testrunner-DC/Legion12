<script setup lang="ts">
import { onBeforeUnmount, type ComponentPublicInstance } from 'vue'
import { landscapeTeleportTarget } from '../mobileViewport'
import { useMobileBattleDock, type BattleDockLane } from './mobileBattleDock'
defineProps<{ suspended: boolean; fullTable: boolean; replay: boolean }>()
const dock = useMobileBattleDock()!
function bind(lane: BattleDockLane, element: Element | ComponentPublicInstance | null) {
  dock[lane] = element instanceof HTMLElement ? element : null
}
onBeforeUnmount(() => { for (const lane of ['route', 'tools', 'context', 'primary', 'utility'] as const) dock[lane] = null })
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()">
    <div :ref="element => bind('route', element)" class="mobile-battle-dock__route" aria-label="对局返回与投降" />
    <aside class="mobile-battle-dock" aria-label="对战操作停靠区" data-ui-contract="mobile-battle-dock"
      :data-full-table="fullTable || undefined" :data-replay="replay || undefined">
      <div :ref="element => bind('tools', element)" class="mobile-battle-dock__tools" aria-label="对局辅助功能" />
      <div :ref="element => bind('context', element)" class="mobile-battle-dock__context" :inert="suspended" aria-label="当前操作" aria-live="polite" />
      <div :ref="element => bind('primary', element)" class="mobile-battle-dock__primary" :inert="suspended" />
    </aside>
    <div :ref="element => bind('utility', element)" class="mobile-battle-dock__utility" aria-label="对局通用功能" />
  </Teleport>
</template>

<style src="./MobileBattleDock.css"></style>
