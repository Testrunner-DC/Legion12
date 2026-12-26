<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import CardImage from '../CardImage.vue'
import { disasterRoundUrl, destructionRoundBackUrl } from '../specialAssets'
import type { DraftCard } from './disasterDraft'

const props = defineProps<{ card?: DraftCard; hiddenFace?: boolean }>()
const failed = ref(false)
const art = computed(() => props.hiddenFace ? destructionRoundBackUrl : disasterRoundUrl(props.card?.cardId))
watch(art, () => { failed.value = false })
</script>

<template>
  <span class="draft-face" aria-hidden="true">
    <img v-if="art && !failed" :src="art" alt="" draggable="false" @error="failed = true" />
    <CardImage v-else-if="!hiddenFace && card && (card.cardId || card.imageUrl)"
      :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" intent="detail" eager />
    <span v-else>{{ hiddenFace ? '？' : card?.name.slice(0, 1) }}</span>
  </span>
</template>

<style scoped>
.draft-face {display:grid;place-items:center;aspect-ratio:1;flex:none;position:relative;border:1px solid #98afb2a8;border-radius:50%;box-shadow:0 5px 9px #0008;background:#061216;color:#efd292}
.draft-face img,.draft-face :deep(.l12-card-image) {position:absolute;inset:0;width:100%;height:100%;border-radius:50%;object-fit:cover;overflow:hidden;pointer-events:none}
.draft-face :deep(.l12-card-image__img) {object-fit:cover!important}
</style>
