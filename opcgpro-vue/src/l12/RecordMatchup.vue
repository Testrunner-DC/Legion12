<script setup lang="ts">
import { computed, onMounted, shallowRef } from 'vue'
import { battleScene } from './battleScene'
import { loadDeckCatalog, type DeckCard } from './decks'
import { masterBackdrop } from './masterBackdrop'
import type { MatchSummary } from './replayModel'

const props = defineProps<{ match: MatchSummary }>()
const masters = shallowRef<DeckCard[]>([])
onMounted(async () => {
  try {
    masters.value = (await loadDeckCatalog()).filter(card => card.cardType === 'master')
  } catch {
    // Archived names remain readable without a current catalog.
  }
})

// Historical summaries can carry an ID, a printed name or neither.
// Never infer an identity from the player's deck or from another match.
function side(player: string, recorded?: string | null) {
  const key = recorded?.trim()
  const byId = key && masters.value.find(card => card.id === key)
  const names = key && !byId ? masters.value.filter(card => card.nameZh === key) : []
  const master = byId || (names.length === 1 ? names[0] : undefined)
  return {
    player,
    label: master?.nameZh || key || '主宰未记录',
    style: { '--area': battleScene(master?.faction), '--figure': masterBackdrop(master?.id) },
  }
}
const sides = computed(() => [
  side(props.match.player0, props.match.master0),
  side(props.match.player1, props.match.master1),
])
</script>

<template>
  <div class="versus-art" aria-hidden="true">
    <div v-for="(seat, index) in sides" :key="index" :style="seat.style">
      <b>{{ seat.player }}</b><span>{{ seat.label }}</span>
    </div>
    <em>VS</em>
  </div>
</template>
