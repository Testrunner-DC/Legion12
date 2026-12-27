<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import type { DeckCard } from './decks'
import CardDetailContent from './CardDetailContent.vue'
import { landscapeTeleportTarget } from './mobileViewport'

const props = withDefaults(defineProps<{ card: DeckCard; showCatalogOnly?: boolean; withinPicker?: boolean }>(), { showCatalogOnly: true, withinPicker: false })
const emit = defineEmits<{ close: [] }>()
const closeButton = ref<HTMLButtonElement>()
const detailBody = ref<HTMLElement>()
function tabWithinPicker(event: KeyboardEvent) {
  if (!props.withinPicker) return
  event.preventDefault()
  const body = detailBody.value
  if (body && body.scrollHeight > body.clientHeight && document.activeElement !== body) body.focus({ preventScroll: true })
  else closeButton.value?.focus({ preventScroll: true })
}
let returnFocus: HTMLElement | null = null
function keydown(event: KeyboardEvent) {
  // Clicking a non-focusable part of the dialog can return focus to body.
  if (event.key === 'Tab' && props.withinPicker && !event.defaultPrevented) tabWithinPicker(event)
  if (event.key === 'Escape') {
    event.preventDefault()
    event.stopPropagation()
    emit('close')
  }
}
onMounted(() => {
  if (props.withinPicker) {
    returnFocus = (typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null)
    closeButton.value?.focus()
  }
  window.addEventListener('keydown', keydown)
})
onBeforeUnmount(() => {
  window.removeEventListener('keydown', keydown)
  if (props.withinPicker && returnFocus?.isConnected) returnFocus.focus()
})
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()"><div class="catalog-detail-mask" :class="{ 'within-picker': withinPicker }" @click.self="emit('close')">
    <section class="catalog-detail-dialog" @keydown.esc="keydown" @keydown.tab.stop="tabWithinPicker" role="dialog" aria-modal="true" :aria-label="card.nameZh">
      <!-- User decision 2026-12-03: a dialog's title row costs a whole line of board
           space, so the heading stays for screen readers only and the close control
           joins the action row at the bottom. -->
      <h2 class="visually-hidden">卡牌详情</h2>
      <div ref="detailBody" class="catalog-detail-body" :tabindex="withinPicker ? -1 : undefined"><CardDetailContent :card="card" layout="modal" :show-catalog-only="showCatalogOnly"/></div>
      <footer class="catalog-detail-actions"><button ref="closeButton" aria-label="关闭卡牌详情" autofocus @click="emit('close')">关闭</button></footer>
    </section>
  </div></Teleport>
</template>

<style scoped>
.catalog-detail-mask.within-picker{z-index:5300}
.catalog-detail-mask{position:fixed;inset:0;z-index:4500;display:grid;place-items:center;padding:24px;background:var(--l12-scrim-modal,rgba(1,4,7,.86))}.catalog-detail-dialog{box-sizing:border-box;width:min(960px,100%);max-height:90dvh;overflow:auto;border:1px solid #526066;background:#101821;color:#eef1ed;padding:24px;font-size:14px}
.catalog-detail-actions{display:flex;justify-content:flex-end;gap:10px;margin-top:8px}.catalog-detail-dialog h2{margin:0 0 20px;font-size:24px;overflow-wrap:anywhere}.catalog-detail-dialog button{background:transparent;border:1px solid #53616a;color:white;font-size:24px;min-width:40px;min-height:40px}.catalog-detail-body{display:grid;grid-template-columns:minmax(0,360px) minmax(0,1fr);gap:28px}.catalog-detail-body :deep(.archive-modal-image){width:100%}.catalog-detail-dialog p{line-height:1.75}@media(max-width:680px){.catalog-detail-mask{padding:max(10px,env(safe-area-inset-top)) max(10px,env(safe-area-inset-right)) max(10px,env(safe-area-inset-bottom)) max(10px,env(safe-area-inset-left))}.catalog-detail-dialog{max-height:100%;padding:14px}.catalog-detail-body{grid-template-columns:1fr}.catalog-detail-body :deep(.archive-modal-image){max-width:340px;margin:auto}}
/* Short landscape (phones in battle): one card plus its text must fit without
   scrolling.  These rules must stay after the base declarations - a media query does
   not raise specificity, so an earlier block would be overridden by them. */
@media(max-height:560px){.catalog-detail-dialog{max-height:calc(100dvh - 8px);padding:10px 14px}.catalog-detail-dialog h2{margin:0 0 6px;font-size:17px}.catalog-detail-dialog button{min-width:34px;min-height:34px;font-size:20px}.catalog-detail-body{grid-template-columns:minmax(0,min(26vw,190px)) minmax(0,1fr);gap:14px}.catalog-detail-body :deep(.archive-modal-image){max-height:calc(100dvh - 96px);overflow:hidden}}
@media(max-height:560px){.catalog-detail-actions{margin-top:6px}.catalog-detail-actions button{min-height:32px;padding:4px 14px;font-size:13px}}
@media(max-height:380px){.catalog-detail-dialog{padding:8px 12px}.catalog-detail-dialog h2{font-size:15px;margin:0 0 4px}.catalog-detail-body{grid-template-columns:minmax(0,min(18vw,124px)) minmax(0,1fr);gap:10px;align-items:start}.catalog-detail-body :deep(.archive-modal-image){max-height:calc(100dvh - 92px)}.catalog-detail-dialog p{font-size:13px;line-height:1.4}}
</style>
