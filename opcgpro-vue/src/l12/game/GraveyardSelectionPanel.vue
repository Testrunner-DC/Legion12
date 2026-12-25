<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import CardImage from '../CardImage.vue'
import type { Prompt } from '../types'
import type { GraveyardSelection } from './graveyardSelection'

const props = defineProps<{
  zone: GraveyardSelection
  prompt: Prompt
  selected: string[]
  mobile: boolean
  busy: boolean
  ready: boolean
  disabledReason: (id: string) => string
  label: (id: string) => string
}>()
const emit = defineEmits<{ pick: [id: string]; confirm: []; decline: []; minimize: [] }>()
const size = computed(() => props.mobile ? 8 : 10)
const onlyLegal = ref(false)
const page = ref(0)
const selectedCards = computed(() => props.selected.filter(id => id !== 'skip' && id !== 'cancel'))
const alternatives = computed(() => props.prompt.validChoices.filter(id => id === 'skip' || id === 'cancel'))
const alternate = computed(() => alternatives.value.find(id => props.selected.includes(id)))
const rows = computed(() => props.zone.cards.map(({ card, position, legal }) => {
  const id = card.instanceId
  const order = selectedCards.value.indexOf(id) + 1
  const reason = order ? '' : props.disabledReason(id) || (legal ? '' : '不可选择')
  return { card, position, id, order, reason }
}))
const list = computed(() => onlyLegal.value ? rows.value.filter(row => !row.reason) : rows.value)
const count = computed(() => Math.ceil(list.value.length / size.value))
const start = computed(() => page.value * size.value)
const visible = computed(() => list.value.slice(start.value, start.value + size.value))
const pages = computed(() => {
  const first = Math.max(0, Math.min(count.value - 5, page.value - 2))
  return Array.from({ length: Math.min(count.value, 5) }, (_, i) => first + i)
})
const chosen = computed(() => rows.value.find(row => row.id === selectedCards.value.at(-1)))
const preview = computed(() => chosen.value ?? visible.value.find(row => !row.reason) ?? visible.value[0])
const instruction = computed(() => props.prompt.text || props.prompt.presentation?.instruction || '选择卡牌')
const action = computed(() => {
  if (alternate.value) return '确认'
  if (!props.prompt.minChoose && !selectedCards.value.length) return '不发动'
  return '确认选择'
})
function showPage(index: number) {
  page.value = Math.max(0, Math.min(count.value - 1, index))
}
function locate(id = chosen.value?.id) {
  const index = list.value.findIndex(row => id ? row.id === id : !row.reason)
  showPage(Math.floor(index / size.value))
}
locate()
watch(size, (_, old) => locate(list.value[page.value * old]?.id))
watch(count, () => showPage(page.value))
watch(onlyLegal, () => locate())
watch(() => props.prompt.validChoices.slice(), (next, previous) => {
  if (next.length !== previous.length || next.some((id, i) => id !== previous[i])) locate()
})
function move(delta: number) { showPage(page.value + delta) }
let lastWheel = -Infinity
function wheel(event: WheelEvent) {
  const now = performance.now()
  const delta = Math.abs(event.deltaY) > Math.abs(event.deltaX) ? event.deltaY : event.deltaX
  if (now - lastWheel < 300 || !delta) return
  lastWheel = now
  move(Math.sign(delta))
}
let swipe: { x: number; y: number } | undefined
let swiped = false
function begin(event: PointerEvent) {
  swiped = false
  if (event.pointerType === 'touch' && event.target instanceof Element)
    event.target.setPointerCapture(event.pointerId)
  swipe = { x: event.clientX, y: event.clientY }
}
function end(event: PointerEvent) {
  if (!swipe) return
  const rotated = document.documentElement.dataset.l12Rotated === 'true'
  const dx = event.clientX - swipe.x
  const dy = event.clientY - swipe.y
  swipe = undefined
  const distance = rotated ? dy : dx
  if (Math.abs(distance) < 32 || Math.abs(distance) <= Math.abs(rotated ? dx : dy)) return
  swiped = true
  move(distance < 0 ? 1 : -1)
}
function pick(event: MouseEvent, id: string) {
  if (!props.busy && !(swiped && event.detail)) emit('pick', id)
}
</script>

<template>
  <section class="grave-stage" role="dialog" tabindex="-1" :aria-label="instruction"
    @keydown.esc.stop.prevent="emit('minimize')" @keydown.left.stop.prevent="move(-1)" @keydown.right.stop.prevent="move(1)">
    <div class="grave-layout" :class="{ phone: mobile }">
      <div class="grave-heading">
        <div>{{ zone.title }}　·　{{ rows.length }} 张</div>
        <h2 :class="{ long: instruction.length > 19 }">{{ instruction }}</h2>
      </div>
      <div v-if="preview" class="grave-preview">
        <CardImage :key="preview.id" :card-id="preview.card.cardId" :legacy-url="preview.card.imageUrl"
          :alt="preview.card.name" intent="detail" eager />
        <div class="grave-location">
          <template v-if="chosen">
            <span>已选第 {{ chosen.position }} 张</span>
            <button type="button" @click="locate()">定位已选</button>
          </template>
          <span v-else>{{ preview.card.name }}</span>
        </div>
      </div>
      <div class="grave-browser" @wheel.prevent="wheel">
        <div class="grave-tools">
          <span aria-live="polite">{{ onlyLegal ? '可选　' : '' }}{{ start + 1 }} – {{ start + visible.length }} / {{ list.length }}</span>
          <button type="button" :aria-pressed="onlyLegal" @click="onlyLegal = !onlyLegal">只看可选</button>
        </div>
        <div class="grave-grid" @pointerdown="begin" @pointerup="end" @pointercancel="swipe = undefined">
          <button v-for="item in visible" :key="item.id" type="button"
            :aria-label="'第' + item.position + '张，' + item.card.name + (item.reason ? '，' + item.reason : '')"
            :title="item.reason || item.card.name" :aria-pressed="!!item.order"
            :data-tutorial-choice="item.id" :disabled="busy || !!item.reason" @click="pick($event, item.id)">
            <CardImage :card-id="item.card.cardId" :legacy-url="item.card.imageUrl" :alt="item.card.name" intent="thumb" eager />
            <span v-if="item.order">{{ prompt.maxChoose > 1 ? item.order : '✓' }}</span>
          </button>
        </div>
        <div v-if="count > 1" class="grave-pages">
          <button type="button" aria-label="上一页" :disabled="!page" @click="move(-1)">‹</button>
          <button v-for="index in pages" :key="index" type="button" :aria-current="index === page ? 'page' : undefined"
            @click="showPage(index)">{{ index + 1 }}</button>
          <button type="button" aria-label="下一页" :disabled="page + 1 >= count" @click="move(1)">›</button>
        </div>
      </div>
      <div class="grave-actions">
        <button v-for="id in alternatives" :key="id" type="button" :disabled="busy" :aria-pressed="alternate === id"
          :data-tutorial-choice="id" @click="emit('pick', id)">{{ label(id) }}</button>
        <button v-if="!prompt.minChoose && selectedCards.length" type="button" :disabled="busy" @click="emit('decline')">不发动</button>
        <button type="button" class="grave-confirm" :disabled="busy || !ready"
          data-tutorial-action="confirm-prompt" @click="emit('confirm')">{{ action }}<template v-if="prompt.maxChoose > 1 && !alternate"> · {{ selectedCards.length }}/{{ prompt.maxChoose }}</template></button>
      </div>
      <button type="button" class="grave-fold" aria-label="最小化查看战场" @click="emit('minimize')">最小化</button>
    </div>
  </section>
</template>
<style scoped>
.grave-stage {
  container-type:size;position:relative;width:100%;height:100%;outline:none;
  color:#f6f1e7;--gold:#f6d396;--aqua:#77d0d1;
}
.grave-layout {
  display:grid;grid-template-columns:30% 65%;column-gap:5%;grid-template-rows:18% 63% 19%;
  width:min(87cqw,147cqh);height:100%;margin:auto;text-align:center;
}
.grave-stage button {
  cursor:pointer;border:none;box-shadow:none;padding:0;min-width:0;background:none;font:inherit;color:inherit;
  line-height:1.25;box-sizing:border-box;touch-action:manipulation;
}
.grave-stage button:disabled {cursor:default;opacity:.44}
.grave-stage button:focus-visible {outline:2px solid #fff;outline-offset:3px}
.grave-heading {grid-column:1/-1;align-self:center;display:grid;justify-items:center;gap:1.3cqh}
.grave-heading div {
  display:flex;align-items:center;gap:1em;color:var(--gold);font-size:clamp(14px,2.3cqh,23px);letter-spacing:.08em;
}
.grave-heading div::before,.grave-heading div::after {
  content:'';width:6cqw;height:1px;background:linear-gradient(90deg,transparent,#d8ad63);
}
.grave-heading div::after {transform:rotate(180deg)}
.grave-heading h2 {margin:0;font:inherit;font-weight:800;font-size:clamp(20px,4.3cqh,46px);line-height:1.25}
.grave-heading h2.long {font-size:clamp(15px,2.75cqh,30px);max-height:2.55em;overflow:auto}
.grave-preview {
  display:flex;align-items:center;justify-content:center;flex-direction:column;gap:2cqh;
  padding-right:14%;min-height:0;position:relative;
}
.grave-preview::after {
  content:'';position:absolute;right:0;height:93%;width:1px;background:linear-gradient(transparent,#426361,transparent);
}
.grave-stage :deep(.l12-card-image),.grave-stage :deep(img) {
  display:block;width:100%;height:100%;border-radius:5% / 3.6%;object-fit:contain;pointer-events:none;
}
.grave-preview :deep(.l12-card-image) {
  width:min(100%,36cqh);height:auto;aspect-ratio:5/7;box-shadow:0 6px 20px #000a;
}
.grave-location {display:flex;align-items:center;gap:.9em;color:var(--gold);font-size:clamp(13px,2.1cqh,21px)}
.grave-location button {color:var(--aqua);min-height:32px;text-decoration:underline;text-underline-offset:3px}
.grave-browser {
  display:grid;grid-template-rows:11% 78% 11%;min-height:0;min-width:0;container-type:size;
}
.grave-tools,.grave-pages {display:flex;align-items:center;font-size:clamp(14px,min(2.4cqw,3.3cqh),21px);color:#baced2;font-variant-numeric:tabular-nums}
.grave-tools {justify-content:space-between}
.grave-tools button {display:flex;min-height:34px;align-items:center;gap:.55em}
.grave-tools button::before {content:'';border:1px solid #85b0b1;width:.9em;height:.9em;display:grid;place-items:center;line-height:1}
.grave-tools button[aria-pressed=true] {color:var(--aqua)}
.grave-tools button[aria-pressed=true]::before {content:'✓';background:var(--aqua);color:#08181c}
.grave-grid {
  display:grid;grid-template-columns:repeat(5,min(17.55cqw,26cqh));grid-auto-rows:min(24.57cqw,36.4cqh);
  justify-content:space-between;row-gap:min(3cqw,4.8cqh);align-content:center;touch-action:none;
}
.grave-grid button {position:relative;border-radius:5% / 3.6%;box-shadow:0 4px 14px #0009;touch-action:none}
.grave-grid button:disabled {filter:grayscale(.9)}
.grave-grid button[aria-pressed=true] {outline:2px solid var(--gold);box-shadow:0 0 17px #ffc86688;transform:translateY(-2%)}
.grave-grid button[aria-pressed=true]:focus-visible {outline-offset:4px}
.grave-grid span {
  position:absolute;top:-4%;right:-5%;display:grid;place-items:center;border-radius:50%;background:#ffe09e;
  color:#251a12;font-size:clamp(13px,3.6cqh,22px);width:1.45em;height:1.45em;box-shadow:0 2px 5px #0009;font-weight:800;
}
.grave-pages {justify-content:center;gap:6px;grid-row:3}
.grave-pages button {width:clamp(32px,6cqw,49px);height:min(100%,44px)}
.grave-pages button[aria-label] {color:var(--aqua);font-size:1.65em}
.grave-pages button[aria-current] {color:var(--gold);background:#d3ab5514;border-bottom:2px solid var(--gold);font-weight:bold}
.grave-actions {grid-column:1/-1;display:flex;align-items:center;justify-content:center;gap:12px;padding-bottom:4cqh}
.grave-actions button,.grave-layout .grave-fold {
  color:#e3edea;background:#122328;border:1px solid #567679;padding:0 1em;font-size:clamp(15px,2.25cqh,24px);
  min-height:clamp(44px,6.2cqh,62px);font-weight:700;
}
.grave-actions button[aria-pressed=true] {border-color:var(--gold);color:var(--gold)}
.grave-actions .grave-confirm {min-width:9em;background:linear-gradient(#8de3e1,#59bcc2);color:#081a1f;border-color:var(--aqua)}
.grave-layout .grave-fold {position:absolute;left:2cqw;bottom:3cqh;min-height:44px;font-size:clamp(14px,2cqh,18px)}
.phone {grid-template-columns:32% 64%;column-gap:4%;grid-template-rows:16% 69% 15%;width:min(91cqw,188cqh)}
.phone .grave-heading {gap:0;width:min(65%,100cqw - 245px);justify-self:center}
.phone .grave-heading div {font-size:clamp(12px,3.5cqh,17px)}
.phone .grave-heading h2 {font-size:clamp(16px,5.3cqh,26px)}
.phone .grave-heading h2.long {font-size:clamp(12px,3.55cqh,18px)}
.phone .grave-preview {gap:0;padding-right:8%}
.phone .grave-preview :deep(.l12-card-image) {width:min(100%,41cqh)}
.phone .grave-location {gap:.5em;font-size:clamp(12px,3.6cqh,16px)}
.phone .grave-browser {grid-row:2/4;grid-column:2;grid-template-rows:11% 73% 16%}
.phone .grave-tools,.phone .grave-pages {font-size:clamp(13px,4.3cqh,18px)}
.phone .grave-grid {
  grid-template-columns:repeat(4,min(22cqw,24cqh));grid-auto-rows:min(30.8cqw,33.6cqh);row-gap:4cqh;
}
.phone .grave-pages {margin-bottom:3px}
.phone .grave-pages button {width:min(12cqw,48px)}
.phone .grave-actions {grid-column:1;grid-row:3;gap:4px;padding:0 8% 0 0}
.phone .grave-actions button {font-size:clamp(12px,3.6cqh,16px);flex:1;min-width:0;padding:0 2px;min-height:min(44px,13cqh)}
.phone .grave-actions .grave-confirm {flex:1.3}
.phone .grave-fold {bottom:auto;top:1cqh;left:1cqw;min-height:min(44px,13cqh)}
@media (hover:hover) {.grave-stage button:hover:enabled {filter:brightness(1.18)}}
</style>
