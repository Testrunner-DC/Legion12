<script setup lang="ts">
import { computed, ref, nextTick } from 'vue'
import CardImage from '../CardImage.vue'

const props = defineProps<{
  cards: { id: string; name: string; cardId?: string; image?: string; horizontal: boolean }[]
  source: string
  bottomOnly: boolean
  selected: string | null
  busy: boolean
}>()
const emit = defineEmits<{
  inspect: [id: string]
  swap: [id: string]
  move: [from: string, to: string]
  place: [side: 'top' | 'bottom']
  minimize: []
}>()

const row = ref<HTMLElement>()
const current = computed(() => props.cards.find(c => c.id === props.selected))
const moving = ref('')
const destination = ref('')
let press: { pointer: number; from: string; x: number; y: number } | undefined
function start(e: PointerEvent, id: string) {
  if (props.busy || e.button !== 0 || !e.isPrimary) return
  press = { pointer: e.pointerId, from:id, x:e.clientX, y:e.clientY }
  const element = e.currentTarget as HTMLElement
  element.setPointerCapture(e.pointerId)
}
function move(e: PointerEvent) {
  if (!press || press.pointer !== e.pointerId || props.busy) return
  if (!moving.value && Math.hypot(e.clientX - press.x, e.clientY - press.y) < 8) return
  moving.value = press.from
  const hit = document.elementFromPoint(e.clientX,e.clientY)?.closest<HTMLElement>('[data-order-id]')
  destination.value = hit && row.value?.contains(hit) ? hit.dataset.orderId ?? '' : ''
}
function clear() {
  press = undefined
  moving.value = ''
  destination.value = ''
}
async function finish(e: PointerEvent) {
  if (press?.pointer !== e.pointerId) return
  move(e)
  const id = press.from
  const drag = moving.value
  const target = destination.value
  clear()
  if (props.busy) return
  if (!drag) emit('swap',id)
  else if (target && id !== target) {
    emit('move',id,target)
    await nextTick()
    const match = Array.from(row.value?.querySelectorAll<HTMLElement>('[data-order-id]') ?? [])
      .find(el => el.dataset.orderId === id)
    match?.focus({preventScroll:true})
    match?.scrollIntoView({block:'nearest',inline:'nearest'})
  }
}
// Large groups scroll with the side controls and wheel. Card gestures stay
// independent of the physical orientation of the battlefield.
function scroll(direction: number) {
  if (row.value) row.value.scrollBy({left:direction*row.value.clientWidth*.75,behavior:'instant'})
}
</script>

<template>
  <section class="order-stage" role="dialog" aria-label="调整牌序" tabindex="-1"
    @keydown.esc.stop.prevent="clear(); emit('minimize')">
    <div class="order-layout">
      <header>
        <div class="source">{{ source || '牌库' }}</div>
        <h2>{{ bottomOnly ? '调整牌库底顺序' : '调整牌序' }}</h2>
      </header>
      <button type="button" class="fold prompt-minimize" aria-label="最小化弹框" @click="emit('minimize')">−</button>
      <div class="all-placement-workspace">
        <button v-if="cards.length > 5" class="prev" type="button" aria-label="向前查看" @click="scroll(-1)">‹</button>
        <div ref="row" class="all-placement-row" tabindex="0" aria-label="从左到右为抽取顺序"
          @wheel="e=>{ if (row && row.scrollWidth > row.clientWidth && Math.abs(e.deltaY)>Math.abs(e.deltaX)) { e.preventDefault();row.scrollLeft+=e.deltaY } }">
          <button v-for="(card,i) in cards" :key="card.id" type="button"
            class="prompt-card-candidate" :class="{ moving:moving===card.id, over:destination===card.id && moving!==card.id }"
            :data-order-id="card.id" :data-tutorial-choice="card.id" :aria-label="card.name+'，第 '+(i+1)+' 张'"
            :aria-pressed="selected===card.id" :disabled="busy" :title="card.name"
            @focus="emit('inspect',card.id)" @mouseenter="!moving && emit('inspect',card.id)"
            @pointerdown="start($event,card.id)" @pointermove="move" @pointerup="finish"
            @pointercancel="clear" @lostpointercapture="clear" @dragstart.prevent
            @click="!$event.detail && emit('swap',card.id)">
            <b class="prompt-card-candidate__order">{{ i+1 }}</b>
            <span class="face" :class="{ horizontal:card.horizontal }">
              <CardImage v-if="card.cardId || card.image" :card-id="card.cardId" :legacy-url="card.image"
                :alt="card.name" intent="detail" eager />
              <span class="prompt-card-candidate__name" :class="{ fallback:!card.cardId && !card.image }">{{ card.name }}</span>
            </span>
          </button>
        </div>
        <button v-if="cards.length > 5" class="next" type="button" aria-label="向后查看" @click="scroll(1)">›</button>
      </div>
      <div class="placement-direction-hint" aria-live="polite">
        <template v-if="cards.length>1"><b>左侧先抽</b>{{ current ? '已选'+current.name+'，点另一张交换位置' : '拖动排序，或点两张牌交换位置' }}</template>
      </div>
      <footer class="prompt-action-footer">
        <button type="button" :disabled="busy" :class="{ primary:bottomOnly }"
          data-tutorial-action="place-all-bottom" @click="emit('place','bottom')">{{ bottomOnly ? '放回牌库底' : '全部放回牌库底' }}</button>
        <button v-if="!bottomOnly" type="button" :disabled="busy" class="primary"
          data-tutorial-action="place-all-top" @click="emit('place','top')">全部放回牌库顶</button>
      </footer>
    </div>
  </section>
</template>

<style scoped>
.order-stage {position:relative;width:100%;height:100%;container:order / size;outline:none;min-width:0;min-height:0;color:#f6f3e9}
.order-layout {position:absolute;inset:0;display:grid;grid-template-rows:auto minmax(0,1fr) auto auto;padding:9cqh 5cqw;gap:3cqh;align-items:center;text-align:center;--gold:#f3d094;--num:min(4.2cqh,3cqw);--gap:min(1.7cqw,3cqh);font-size:clamp(15px,1.3cqw,26px)}
.order-layout * {box-sizing:border-box}
button {font:inherit;font-weight:700;color:inherit;border:1px solid #8eb5b574;background:#152126;cursor:pointer;padding:0}
button:focus-visible {outline:2px solid #85ebe2;outline-offset:2px}
button:enabled:hover {filter:brightness(1.12)}
button:disabled {cursor:default}
.source {color:var(--gold);display:flex;justify-content:center;align-items:center;gap:1em;font-weight:700;letter-spacing:.1em}
.source::before,.source::after {content:'';width:6em;height:1px;background:linear-gradient(90deg,transparent,var(--gold))}
.source::after {transform:rotate(180deg)}
header h2 {margin:1cqh 0 0;font-size:min(5cqh,3.2cqw);line-height:1.25;font-weight:800}
.fold.prompt-minimize {position:absolute;right:max(25cqw,265px);top:4cqh;width:clamp(44px,3.4cqw,64px);aspect-ratio:1;font-size:1.4em;line-height:1}
.all-placement-workspace {position:relative;min-width:0;min-height:0;height:100%;display:grid;align-items:center;grid-template-columns:minmax(0,1fr)}
.all-placement-row {display:flex;align-items:center;gap:var(--gap);overflow:auto hidden;scrollbar-width:thin;scrollbar-color:#498688 #0b1516;min-width:0;max-height:100%;padding:1.7cqh .65cqw;outline-offset:2px}
.all-placement-row>:first-child {margin-inline-start:auto}
.all-placement-row>:last-child {margin-inline-end:auto}
.prev,.next {position:absolute;top:50%;transform:translateY(-50%);width:4cqw;min-height:48px;z-index:2;font-size:1.5em}
.prev {right:100%}.next {left:100%}
.order-stage .prompt-card-candidate {position:relative;display:flex;flex-direction:column;align-items:center;justify-content:center;flex:none;gap:2.1cqh;touch-action:none;cursor:grab;background:transparent;border:none;min-width:0;width:min(15.5cqw,29.5cqh);user-select:none;box-shadow:none;transition:opacity .15s}
.prompt-card-candidate>* {pointer-events:none}
.prompt-card-candidate__order {display:grid;place-items:center;background:#171812;color:var(--gold);font-weight:800;border:1px solid #e8bf79;width:var(--num);aspect-ratio:1;border-radius:50%;font-size:calc(var(--num)*.56);line-height:1}
.prompt-card-candidate+.prompt-card-candidate::before {content:'';position:absolute;top:calc(var(--num)/2);right:calc(50% + var(--num)*.8);width:calc(100% + var(--gap) - var(--num)*1.6);height:1px;background:#e2c08570}
.face {position:relative;display:grid;place-items:center;width:100%;aspect-ratio:1240/1732;box-shadow:0 6px 14px #0006;border-radius:5%;background:#10181d;transition:transform .16s}
.face :deep(.l12-card-image),.face :deep(img) {display:block;position:absolute;inset:0;width:100%;height:100%;object-fit:contain;border-radius:5%}
.face.horizontal {box-shadow:none;background:none}
.prompt-card-candidate__name {position:absolute;inset:0;display:grid;place-items:center;text-shadow:0 1px 3px black;z-index:0;overflow-wrap:anywhere}
.face :deep(.l12-card-image) {z-index:1;transform:translateZ(0)}
.prompt-card-candidate__name:not(.fallback){clip-path:inset(100%)}
[aria-pressed=true] .face,.over .face {outline:2px solid var(--gold);outline-offset:2px;transform:translateY(-.6cqh)}
[aria-pressed=true] .prompt-card-candidate__order {background:var(--gold);color:#19201a}
[aria-pressed=true] .face::after {content:'✓';position:absolute;bottom:.45em;right:.45em;width:1.55em;line-height:1.55;text-align:center;border-radius:50%;background:var(--gold);color:#161d15;font-weight:900;z-index:2}
.moving {opacity:.66}.over .face{outline-color:#7de1da}
.placement-direction-hint {line-height:1.3;color:#c3d1d0;font-size:.96em}
.placement-direction-hint b {color:var(--gold);margin-right:1em}
.order-stage .prompt-action-footer {display:flex;justify-content:center;align-items:center;gap:1em;padding:0;background:none;border:none}
.order-stage footer button {min-width:11.5em;min-height:clamp(48px,6.4cqh,86px);padding:.3em .85em;background:linear-gradient(#1e2b30,#0e1a1e)}
.order-stage footer button.primary {border-color:#9febe6;color:#0c292c;background:linear-gradient(#92e5df,#66c8c7)}
@container order (max-width:960px) or (max-height:580px){
  .order-layout {padding:4cqh 4.9cqw;gap:2.2cqh;--num:clamp(20px,6cqh,30px);--gap:1.55cqw;font-size:clamp(13px,1.65cqw,17px)}
  .order-stage .prompt-card-candidate {width:min(16cqw,31cqh);gap:2.1cqh}
  .fold.prompt-minimize {right:128px;top:2.5cqh;width:42px}
  header h2 {font-size:clamp(18px,5.5cqh,26px);margin-top:.4cqh}
  .order-stage footer button {min-width:10em;min-height:42px}
  .source {font-size:.94em}
  .all-placement-row {scrollbar-width:none}
}
@container order (max-height:355px){.order-stage .prompt-card-candidate{width:min(15.9cqw,29cqh)}.order-layout{padding-block:2.8cqh;gap:1.6cqh}}
@container order (min-aspect-ratio: 24/10){.order-stage .prompt-card-candidate{width:28cqh}}
/* Keep the fold control in the top action lane. Reserve touch targets
   outside the draggable row, including in a rotated logical viewport. */
@container order (max-width:560px) and (min-height:356px) {
  .order-layout {padding-top:54px}
  .fold.prompt-minimize {top:4px}
  .order-stage footer button {min-width:0;flex:0 1 10em;min-height:44px;padding-inline:4px}
  .order-stage .prompt-action-footer {gap:6px}
}
@container order (max-width:560px) and (max-height:355px) {
  .fold.prompt-minimize {left:18cqw;right:auto;top:4px}
}
@container order (max-width:960px) {
  .all-placement-workspace:has(.next) {margin-inline:max(0px,calc(44px - 4.9cqw))}
  .prev,.next {width:44px}
}
@container order (orientation:portrait) {
  .order-stage .prompt-card-candidate {width: min(16cqw,29cqh)}
  .all-placement-row:has(> :nth-child(4):last-child) .prompt-card-candidate {width:20.5cqw}
  .all-placement-row:not(:has(> :nth-child(4))) .prompt-card-candidate {width:28cqw}
  .all-placement-row:has(> :nth-child(6)) .prompt-card-candidate {width:29cqw}
}
@media (prefers-reduced-motion:reduce){.face{transition:none}}
</style>
