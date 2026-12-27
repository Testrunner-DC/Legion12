<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import CardImage from '../CardImage.vue'
import { isHorizontalCardType } from '../cardPresentation'
import type { DeckCard } from '../decks'

defineProps<{ card: Pick<DeckCard, 'id' | 'nameZh' | 'imageUrl' | 'cardType'> }>()
const emit = defineEmits<{ close: [] }>()
const dialog = ref<HTMLDialogElement>()
onMounted(() => dialog.value?.showModal())
onBeforeUnmount(() => dialog.value?.close())
</script>

<template>
  <Teleport to="body">
    <dialog ref="dialog" class="inspector-art-dialog" :class="{ horizontal: isHorizontalCardType(card.cardType) }"
      :aria-label="card.nameZh + ' · 大图'" @keydown.stop @cancel.prevent="emit('close')" @click.self="emit('close')">
      <button type="button" aria-label="关闭大图" autofocus @click="emit('close')">关闭</button>
      <CardImage :card-id="card.id" :legacy-url="card.imageUrl" :alt="card.nameZh" intent="detail" eager />
    </dialog>
  </Teleport>
</template>

<style scoped>
.inspector-art-dialog {
  position:fixed;inset:0;margin:auto;padding:0;border:0;width:min(88vw,58vh,580px);
  color:#f5e1b7;background:transparent;overflow:visible
}
.inspector-art-dialog::backdrop {background:#030a12db}
.inspector-art-dialog button {
  display:block;margin:0 0 8px auto;min-height:44px;padding:0 20px;border:1px solid #c6ad79;
  background:#101e2a;color:inherit;font-size:16px;font-weight:700
}
.inspector-art-dialog button:is(:hover,:focus-visible) {outline:2px solid #efcc8a}
.inspector-art-dialog .l12-card-image {height:auto;aspect-ratio:5/7}
.inspector-art-dialog.horizontal {width:min(90vw,128vh,920px)}
.inspector-art-dialog.horizontal .l12-card-image {aspect-ratio:8/5}
</style>
