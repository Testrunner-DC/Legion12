<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import type { Card } from '../types'
import CardImage from '../CardImage.vue'
import { landscapeTeleportTarget } from '../mobileViewport'
import { focusDialog, handleDialogKeydown } from '../site/bugFeedbackEntry'
import { canShowCardFace } from './battlefieldTargetPresentation'

const props = defineProps<{
  cards: Card[]
  selected: string[]
  playable: string[]
  unavailable: string
  reading: boolean
}>()
const emit = defineEmits<{ select: [card: Card]; inspect: [card: Card]; restoreCard: [id: string] }>()
const trigger = ref<HTMLButtonElement | null>(null)
const sheet = ref<HTMLElement | null>(null)
const strip = ref<HTMLElement | null>(null)
const open = ref(false)
const first = ref(0)
const last = ref(0)
let savedScroll = 0
let returnTarget: HTMLElement | null = null

function measure() {
  const row = strip.value
  if (!row || !row.clientWidth) return
  const left = row.scrollLeft
  const visible = Array.from(row.children).filter((child): child is HTMLElement =>
    child instanceof HTMLElement && child.offsetLeft >= left - 1
    && child.offsetLeft + child.offsetWidth <= left + row.clientWidth + 1)
  const items = Array.from(row.children)
  first.value = items.indexOf(visible[0]) + 1
  last.value = items.indexOf(visible[visible.length - 1]) + 1
}
watch(strip, (row, _, cleanup) => {
  if (!row) return
  const observer = new ResizeObserver(measure)
  observer.observe(row)
  cleanup(() => observer.disconnect())
}, { flush: 'post' })
watch(() => props.cards.length, measure, { flush: 'post' })

async function expand() {
  open.value = true
  await nextTick()
  const row = strip.value
  if (!row) return
  row.scrollLeft = savedScroll
  const index = props.cards.findIndex(card => props.selected.includes(card.instanceId))
  const item = row.children[index] as HTMLElement | undefined
  if (item) row.scrollLeft = item.offsetLeft - (row.clientWidth - item.offsetWidth) / 2
  measure()
  focusDialog(sheet.value)
}
function dismiss() {
  if (!open.value || props.reading) return false
  close()
  return true
}
defineExpose({ dismiss })
function close() {
  savedScroll = strip.value?.scrollLeft ?? 0
  open.value = false
  const selected = props.selected[0]
  void nextTick(() => {
    if (open.value || !trigger.value?.isConnected) return
    trigger.value.focus({ preventScroll: true })
    if (selected && props.selected.includes(selected)) emit('restoreCard', selected)
  })
}
function reason(card: Card) {
  if (props.unavailable) return props.unavailable
  if (props.playable.includes(card.instanceId)) return ''
  return card.playBlockedReason || '当前不可选用'
}
function choose(id: string) {
  const card = props.cards.find(c => c.instanceId === id)
  if (!card || !canShowCardFace(card) || reason(card) || props.reading) return
  close()
  emit('select', card)
}
function inspect(id: string, event: MouseEvent) {
  const card = props.cards.find(c => c.instanceId === id)
  if (!card || !canShowCardFace(card) || props.reading) return
  returnTarget = event.currentTarget as HTMLElement
  emit('inspect', card)
}
watch(() => props.reading, async reading => {
  if (reading || !open.value) return
  await nextTick()
  if (!open.value || props.reading) return
  if (returnTarget?.isConnected) returnTarget.focus({ preventScroll: true })
  else focusDialog(sheet.value)
})
function scroll(direction: number) {
  const row = strip.value
  if (!row) return
  const item = row.children[Math.max(0, first.value - 1 + direction)] as HTMLElement | undefined
  if (item) row.scrollLeft = item.offsetLeft - 10
}
</script>

<template>
  <button ref="trigger" type="button" class="hand-expand" aria-label="展开手牌" aria-haspopup="dialog"
    :aria-expanded="open" @click="expand">
    <svg width="18" height="18" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true">
      <path d="M3 11v6h6M3 17l6-6m8-2V3h-6m6 0-6 6"/>
    </svg>
    <span>展开</span>
  </button>
  <Teleport :to="landscapeTeleportTarget()">
    <div v-if="open" class="hand-shade" @click.self="!reading && close()">
      <section ref="sheet" class="hand-drawer" role="dialog" aria-modal="true" aria-label="我的手牌"
        :inert="reading" tabindex="-1" @keydown="handleDialogKeydown($event, sheet, close)">
        <header>
          <h2>我的手牌 <span>{{ cards.length }}</span></h2>
          <div v-if="first && (first > 1 || last < cards.length)" class="hand-range">
            <button type="button" aria-label="上一张" :disabled="first === 1" @click="scroll(-1)">‹</button>
            <span>{{ first }}–{{ last }}</span>
            <button type="button" aria-label="下一张" :disabled="last === cards.length" @click="scroll(1)">›</button>
          </div>
          <button type="button" class="hand-close" aria-label="收起手牌" @click="close">收起 <span aria-hidden="true">⌄</span></button>
        </header>
        <div ref="strip" class="hand-strip" @scroll.passive="measure"
          @keydown.left.prevent="scroll(-1)" @keydown.right.prevent="scroll(1)">
          <article v-for="card in cards" :key="card.instanceId" :class="{ chosen: selected.includes(card.instanceId) }">
            <template v-if="canShowCardFace(card)">
              <button class="hand-face" type="button" :aria-label="'查看完整卡图，' + card.name" @click="inspect(card.instanceId, $event)">
                <CardImage :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" intent="board" />
              </button>
              <div class="hand-name"><b>{{ card.name }}</b><span v-if="card.hasPrintedCost !== false">费 {{ Math.max(0, card.playCost ?? card.currentCost ?? card.cost) }}</span></div>
              <div class="hand-actions">
                <button type="button" class="hand-use" :disabled="!!reason(card)" :aria-pressed="selected.includes(card.instanceId)"
                  @click="choose(card.instanceId)">{{ selected.includes(card.instanceId) ? '取消' : '选用' }}</button>
                <button type="button" @click="inspect(card.instanceId, $event)">查看</button>
              </div>
              <small v-if="reason(card)">{{ reason(card) }}</small>
            </template>
            <span v-else>未公开卡牌</span>
          </article>
        </div>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.hand-expand,.hand-drawer button {
  display:flex;align-items:center;justify-content:center;gap:4px;
  min-height:36px;min-width:36px;padding:0 8px;
  border:1px solid #436069;border-radius:0;
  color:#e4eeed;background:#11272e;font-family:inherit;font-size:13px;line-height:1.2;font-weight:700;
  cursor:pointer;touch-action:manipulation;
}
.hand-expand {
  grid-area:5 / 1;align-self:center;justify-self:end;
  flex-direction:column;width:50px;height:calc(var(--l12-mobile-hand-h) - 8px);
  margin-right:3px;position:relative;z-index:4;
  background:#123035;border-color:#437679;color:#cff9ee;
}
html[data-l12-battle-portrait] .hand-expand { grid-row:2 }
.hand-shade {
  position:absolute;inset:0;z-index:2147483636;display:flex;align-items:flex-end;
  color:#ecf5f2;background:#01090e80;overscroll-behavior:contain;
  --hand-width:clamp(104px,min(calc((var(--l12-viewport-width) - 114px) / 5),calc((var(--l12-viewport-height,100dvh) - 155px) * .7)),200px);
}
.hand-drawer {
  width:100%;box-sizing:border-box;max-height:100%;overflow-y:auto;overscroll-behavior:contain;
  border:1px solid #416167;border-bottom:0;border-radius:0;
  background:#0c191c;box-shadow:0 -8px 28px #0007;
  font-family:inherit;font-size:14px;line-height:1.4;
}
.hand-drawer header { display:flex;align-items:center;gap:12px;padding:6px 12px;position:sticky;top:0;background:#10252b;z-index:1 }
h2 { font-size:16px;margin:0;display:flex;align-items:center;gap:8px }
h2 span { color:#8adbc9;font-size:14px }
.hand-range { display:flex;align-items:center;gap:4px;color:#b4ced0;font-size:12px;font-variant-numeric:tabular-nums }
.hand-range button { font-size:22px }
.hand-close { margin-left:auto }
@media(max-width:360px) {
  .hand-drawer header { padding-inline:6px;gap:4px }
  .hand-range { gap:2px }
}
.hand-strip {
  position:relative;display:flex;gap:8px;overflow-x:auto;padding:0 10px 10px;
  overscroll-behavior-x:contain;scroll-snap-type:x proximity;scroll-padding-inline:10px;
  scrollbar-color:#547779 #0c1c22;scrollbar-width:thin;
}
article {
  flex:0 0 calc(var(--hand-width) + 12px);box-sizing:border-box;min-width:0;
  background:#102327;border:1px solid #2c4b54;border-radius:0;padding:5px;
  display:flex;flex-direction:column;scroll-snap-align:start;
}
.hand-drawer[inert] { filter:brightness(.55) }
article.chosen { border-color:#84ddc3;box-shadow:inset 0 0 0 1px #84ddc3 }
.hand-drawer .hand-face { width:100%;aspect-ratio:1240/1732;padding:0;border:none;background:transparent;overflow:hidden;display:block }
.hand-name { display:flex;gap:4px;align-items:center;margin:5px 1px;font-size:13px;min-height:19px }
.hand-name b { overflow:hidden;text-overflow:ellipsis;white-space:nowrap;text-align:left }
.hand-name span { flex:none;margin-left:auto;color:#f4dca0;font-size:12px }
.hand-actions { display:grid;grid-template-columns:1fr 1fr;gap:4px }
.hand-actions button { padding:0 3px }
.hand-actions .hand-use { background:#1a5955;border-color:#387c70;color:#d6fff1 }
.hand-drawer button:disabled { color:#97a9ae;background:#14262c;border-color:#33484d;cursor:default }
small { color:#c2cfd1;margin:4px 2px 0;font-size:12px;overflow-wrap:anywhere }
.hand-expand:focus-visible,.hand-drawer button:focus-visible { outline:2px solid #ffdc90;outline-offset:-2px }
html[data-l12-battle-portrait] .hand-shade {
  --hand-width:clamp(123px,min(calc((var(--l12-viewport-width) - 54px) / 2),var(--l12-viewport-height) * .32),210px);
}
</style>
