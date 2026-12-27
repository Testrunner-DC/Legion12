<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref } from 'vue'
import CardImage from '../CardImage.vue'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import type { LibrarySelection, SearchCard } from './librarySearch'

const props = defineProps<{
  search: LibrarySelection
  selected: string[]
  busy: boolean
  ready: boolean
}>()
const emit = defineEmits<{ pick: [id: string]; confirm: []; skip: []; minimize: [] }>()
const expanded = ref(false)
const rail = ref<HTMLElement>()
// Moving the overlay into the phone's context lane resets native scroll offsets.
let savedOffset = 0
let pending: ResizeObserver | undefined
onBeforeUnmount(() => pending?.disconnect())
defineExpose({
  remember() {
    pending?.disconnect()
    if (rail.value?.clientWidth) savedOffset = rail.value.scrollLeft
  },
  restore() {
    const row = rail.value
    if (!row) return
    if (row.clientWidth) { row.scrollLeft = savedOffset; return }
    // Teleport may finish before the mobile viewport has a layout box.
    pending = new ResizeObserver(() => {
      if (!row.clientWidth) return
      row.scrollLeft = savedOffset
      pending?.disconnect()
    })
    pending.observe(row)
  },
})
const cards = computed(() => expanded.value ? props.search.all : props.search.cards)
const hasCopies = computed(() => props.search.cards.length !== props.search.all.length)
const current = (card: SearchCard) => card.copies.find(id => props.selected.includes(id))
function pick(card: SearchCard) {
  if (!props.busy && !card.reason) emit('pick', current(card) ?? card.id)
}
async function switchCopies() {
  expanded.value = !expanded.value
  await nextTick()
  const chosen = rail.value?.querySelector<HTMLElement>('[aria-pressed="true"]')
  if (chosen) chosen.scrollIntoView({ block:'nearest', inline:'center' })
  else if (rail.value) rail.value.scrollLeft = 0
}
function wheel(event: WheelEvent) {
  const row = rail.value
  if (!row || row.scrollWidth <= row.clientWidth || Math.abs(event.deltaX) >= Math.abs(event.deltaY)) return
  event.preventDefault()
  row.scrollLeft += event.deltaY * (event.deltaMode === 1 ? 16 : 1)
}
</script>

<template>
  <section class="library-stage" tabindex="-1" role="dialog" :aria-label="search.title"
    @keydown.esc.stop.prevent="emit('minimize')">
    <div class="library-layout">
      <div class="library-header">
        <div class="library-source">{{ search.source ? search.source + ' · 牌库' : '牌库' }}</div>
        <h2>{{ search.title }}</h2>
        <button type="button" class="library-fold" aria-label="最小化查看战场" @click="emit('minimize')">最小化</button>
      </div>
      <div ref="rail" v-horizontal-scroll-arrows="'牌库候选'" class="library-rail" @wheel="wheel">
        <button v-for="(card, index) in cards" :key="card.id" type="button" class="library-card"
          :aria-label="card.name + (card.copies.length > 1 ? '，共' + card.copies.length + '张' : '') + (card.reason ? '，' + card.reason : '')"
          :data-tutorial-choice="current(card) ?? card.id"
          :aria-pressed="!!current(card)" :disabled="busy || !!card.reason" :title="card.reason || card.name"
          @click="pick(card)">
          <CardImage :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" intent="detail" :eager="index < 5"/>
          <span v-if="card.reason" class="unavailable">不可选</span>
          <span v-if="current(card)" aria-hidden="true" class="check">✓</span>
          <span v-if="card.copies.length > 1" class="count">× {{ card.copies.length }}</span>
        </button>
      </div>
      <div class="library-footer">
        <div v-if="search.note" class="library-note">{{ search.note }}</div>
        <div class="library-actions">
          <button v-if="search.skip" type="button" :disabled="busy" @click="emit('skip')">{{ search.skip }}</button>
          <button type="button" class="library-confirm" data-tutorial-action="confirm-prompt" :disabled="busy || !ready"
            @click="emit('confirm')">{{ ready && !selected.length ? '不' + search.action : search.action }}<span v-if="search.max > 1"> · {{ selected.length }}/{{ search.max }}</span></button>
        </div>
        <div class="library-meta">
          <span>仅你可选</span>
          <button v-if="hasCopies" type="button" :disabled="busy" @click="switchCopies">{{ expanded ? '合并相同卡牌' : '展开全部 ' + search.all.length + ' 张' }}</button>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.library-stage {
  container-type:size;position:relative;width:100%;height:100%;max-width:100%;color:#f5eedf;
  text-align:center;outline:none;isolation:isolate;
}
.library-layout {
  --gold:#f4ce87;--aqua:#6dced0;--gap:clamp(4px,1.4cqh,16px);
  height:100%;display:grid;grid-template-rows:auto minmax(0,1fr) auto;
  padding:clamp(12px,8cqh,100px) 0 clamp(12px,7cqh,84px);box-sizing:border-box;
}
.library-stage button {
  font:inherit;color:inherit;cursor:pointer;background:none;box-shadow:none;min-width:0;
  padding:0;border:none;line-height:1.3;box-sizing:border-box;
}
.library-stage button:focus-visible {outline:3px solid white;outline-offset:3px}
.library-stage button:disabled {cursor:default}
.library-header,.library-footer {display:grid;justify-items:center;gap:var(--gap)}
.library-source {
  display:flex;align-items:center;gap:.85em;max-width:70%;color:var(--gold);
  font-size:clamp(14px,2.2cqh,23px);letter-spacing:.12em;line-height:1.3;
}
.library-source::before,.library-source::after {
  content:'';width:min(8cqw,100px);height:1px;background:linear-gradient(90deg,transparent,#dfb878);
}
.library-source::after {transform:rotate(180deg)}
.library-header h2 {margin:0;font-weight:800;line-height:1.25;font-size:clamp(20px,4.6cqh,46px)}
.library-header .library-fold {
  position:absolute;left:2cqw;right:auto;top:auto;bottom:3cqh;width:max-content;height:auto;padding:0 1em;min-height:44px;
  color:#e1edec;border:1px solid #557373;background:#101d22bd;font-size:clamp(14px,2cqh,18px);
}
.library-rail {
  display:flex;align-items:center;gap:clamp(16px,3.4cqw,60px);min-height:0;min-width:0;
  box-sizing:border-box;overflow-x:auto;overflow-y:hidden;padding:0 5cqw;scrollbar-width:thin;
  scrollbar-color:#53878b transparent;overscroll-behavior:contain;touch-action:pan-x;
}
.library-rail .library-card {
  flex:none;position:relative;height:80%;max-height:min(49cqh,54cqw);aspect-ratio:5/7;
  border:2px solid var(--aqua);border-radius:6% / 4%;background:#101e22;
  box-shadow:0 8px 20px #0009;transition:transform .16s,border-color .16s,box-shadow .16s;
}
.library-card:first-child {margin-inline-start:auto}
.library-card:last-child {margin-inline-end:auto}
.library-card :deep(.l12-card-image),.library-card :deep(img) {
  display:block;width:100%;height:100%;border-radius:inherit;object-fit:contain;pointer-events:none;
}
.library-actions:has(> :nth-child(2)) {
  display:grid;
  grid-template-columns:repeat(2,minmax(0,1fr));
  width:min(96cqw,24em);
}
.library-actions:has(> :nth-child(2)) button {min-width:0;padding-inline:.45em}
.library-card[aria-pressed=true] {
  transform:translateY(-3%);border-color:var(--gold);box-shadow:0 0 20px #e8b14c75;
}
.library-card:has(.unavailable) {border-color:#636868}
.library-card:has(.unavailable) :deep(.l12-card-image) {opacity:.48;filter:grayscale(.65)}
.library-card span {
  position:absolute;z-index:1;display:grid;place-items:center;background:#101a20;
  color:#ffe3ab;font-size:clamp(13px,2.5cqh,24px);border:1px solid #e0b978;
}
.library-card .count {bottom:-3%;right:-4%;padding:.12em .6em;border-radius:.55em}
.library-card .check {
  right:-3%;top:-3%;border-radius:50%;width:1.5em;height:1.5em;
  background:#ffdf91;color:#231e12;font-weight:800;
}
.library-card .unavailable {top:50%;left:50%;transform:translate(-50%,-50%);padding:.2em .4em;white-space:nowrap}
.library-actions,.library-meta {display:flex;align-items:center;justify-content:center;gap:1em}
.library-actions button {
  min-height:clamp(44px,6.2cqh,64px);padding:0 1.5em;background:#102027;border:1px solid #5a7c80;
  font-size:clamp(16px,2.6cqh,24px);font-weight:700;min-width:8.4em;
}
.library-actions .library-confirm {color:#092126;background:linear-gradient(#8ee4df,#59bfc2);border-color:#8ce1e3}
.library-actions button:disabled {opacity:.52}
.library-meta,.library-note {font-size:clamp(13px,1.8cqh,18px);color:#a2b9bc;line-height:1.4}
.library-note {color:#f1ce90;max-width:90%;max-height:3em;overflow:auto}
.library-meta button {min-height:32px;color:var(--aqua);text-decoration:underline;text-underline-offset:3px}
@media (hover:hover) {
  .library-stage button:hover:enabled {filter:brightness(1.15)}
}
@container (max-height:550px) {
  .library-layout {--gap:3px;padding:6px 0 4px}
  .library-meta {position:absolute;bottom:0;right:1.5cqw;display:grid;gap:0;font-size:12px}
  .library-meta button {min-height:32px}
  .library-actions button {padding:0 .6em;min-width:7.5em;font-size:15px}
  .library-rail .library-card {height:83%}
  .library-header .library-fold {bottom:4px}
  .library-source {max-width:60%}
  .library-note {font-size:12px;max-height:2.85em}
}
/* Two actions and the copies toggle must not compete with the fold button. */
@container (max-width:620px) {
  .library-layout {grid-template-columns:minmax(0,1fr)}
  .library-header,.library-footer {min-width:0}
  .library-actions {max-width:96cqw;gap:6px}
  .library-actions button {font-size:clamp(14px,4.4cqw,18px);min-width:0;padding-inline:.55em;min-height:44px}
  .library-actions .library-confirm:only-child {min-width:7.5em}
  .library-meta {font-size:12px;gap:6px}
  .library-header .library-fold {font-size:14px;padding-inline:.6em}
}
@container (max-width:620px) and ((min-height:551px) or (orientation:portrait)) {
  .library-layout {padding-top:max(54px,8cqh);padding-bottom:12px}
  .library-footer {padding-bottom:52px}
  .library-meta {position:static;display:flex;gap:6px}
  .library-header .library-fold {bottom:8px;left:50%;transform:translateX(-50%)}
}
@container (max-width:620px) and (max-height:550px) and (orientation:landscape) {
  .library-meta {gap:0}
  .library-actions {max-width:calc(100cqw - 184px)}
  .library-actions button {font-size:14px}
}
@media (prefers-reduced-motion:reduce) {.library-stage .library-card {transition:none}}
:global(html[data-l12-animation="off"] .library-stage .library-card) {transition:none}
</style>
