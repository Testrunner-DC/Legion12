<script setup lang="ts">
import { computed } from 'vue'
import type { Card } from '../types'
import RoundCardImage from '../RoundCardImage.vue'

const props = defineProps<{ host: Card; reverse: boolean; relic?: boolean }>()
defineEmits<{ inspect: [card: Card] }>()

// Use the same component on every public host. Counter-rotate only the overlay.
// The movement layer needs each instance ID, including grouped and excess cards.
const groups = computed(() => {
  const byId = new Map<string, { card: Card; ids: string[] }>()
  if (props.host.hidden || props.host.cardId === 'hidden-card') return []
  for (const card of props.host.attachedCards ?? []) {
    if (!card.cardId || card.hidden || card.cardId === 'hidden-card') continue
    const group = byId.get(card.cardId)
    if (group) group.ids.push(card.instanceId)
    else byId.set(card.cardId, { card, ids: [card.instanceId] })
  }
  return [...byId.values()]
})
// Reserve room for two single-digit counts, or one wide count plus a summary.
const shown = computed(() => {
  const all = groups.value
  if (all.length < 2) return all
  const wide = props.relic ? 1 : 9
  return all.length > 2 || all.some(group => group.ids.length > wide) ? all.slice(0, 1) : all
})
const rest = computed(() => groups.value.slice(shown.value.length).flatMap(group => group.ids))
function label(name:string, count:number) {
  return count > 1 ? name + ' ×' + count : name
}
</script>

<template>
  <span v-if="groups.length" class="director-attachments" role="group" aria-label="叠放卡牌"
    :class="{ reverse, multiple: groups.length > 1, rested: host.tapped && !relic, compact: relic }">
    <span v-for="{card,ids} in shown" :key="card.cardId" class="attached-card-orb" role="button" tabindex="0"
      :data-attached-card-instance-ids="ids.join(' ')" :aria-label="label(card.name,ids.length)"
      :title="label(card.name,ids.length)" @click.stop="$emit('inspect',card)"
      @keydown.enter.stop.prevent="$emit('inspect',card)" @keydown.space.stop.prevent="$emit('inspect',card)">
      <RoundCardImage :card-id="card.cardId" :legacy-url="card.imageUrl" />
      <b v-if="ids.length > 1" :key="ids.length">{{ ids.length }}</b>
    </span>
    <span v-if="rest.length" class="more" :data-attached-card-instance-ids="rest.join(' ')"
      :aria-label="'另有 '+rest.length+' 张叠放卡牌'">+{{ rest.length }}</span>
  </span>
</template>

<style scoped>
/* The host is the query container. One em corresponds to 12px on a 720p board. */
.director-attachments {
  position: absolute;
  z-index: 9;
  display: flex;
  align-items: center;
  gap: .4em;
  font-size: 12cqw;
  font-weight: 800;
  line-height: 1;
  color: #fff3cf;
  left: 4cqw;
  bottom: 31cqw;
  pointer-events: none;
}
.reverse { left: auto; right: 4cqw }
.reverse, .reverse .attached-card-orb { flex-direction: row-reverse }
.rested {
  inset: calc(100% - 4cqw) auto auto calc(100% - 30cqw);
  transform-origin: top left;
  transform: rotate(-90deg) translateY(-100%);
}
.rested.reverse {
  top: 4cqw;
  transform: rotate(-90deg) translate(-100%,-100%);
}
.compact {
  inset: .45em auto auto 50%;
  transform: translateX(-50%);
  font-size: .94cqw;
}
.attached-card-orb, .more {
  display: flex;
  align-items: center;
  flex: none;
  gap: .44em;
  background: #0a1014ed;
  border-radius: 2em;
  box-shadow: 0 0 0 .08em #ceb57c, 0 .12em .24em #0009;
  font-variant-numeric: tabular-nums;
}
.attached-card-orb { pointer-events: auto; cursor: inherit }
.attached-card-orb:focus-visible { outline: .16em solid #76dce5 }
.attached-card-orb .l12-round-card-image {
  position: relative;
  overflow: hidden;
  border-radius: 50%;
  flex: none;
  width: 2em;
  height: 2em;
  border: .08em solid #d8bc83;
}
.attached-card-orb b {
  padding-right: .4em;
  color: #fff0c9;
  font-size: 1.16em;
  font-weight: 850;
}
.reverse b { padding: 0 0 0 .4em }
.compact.multiple { font-size: .78cqw }
.multiple .l12-round-card-image { width: 1.7em; height: 1.7em }
.multiple .attached-card-orb { gap: .36em }
.multiple b { font-size: 1em }
.more { height: 1.7em; padding: 0 .38em }
</style>
