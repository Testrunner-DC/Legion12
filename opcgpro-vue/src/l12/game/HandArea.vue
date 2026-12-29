<script setup lang="ts">
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import BattleDockPortal from './BattleDockPortal.vue'
import { computed, nextTick, onBeforeUnmount, onMounted, onUpdated, ref, watch } from 'vue'
import CardTile from '../CardTile.vue'
import type { Card } from '../types'
import { landscapeTeleportTarget } from '../mobileViewport'
import { useHandGesture } from './useHandGesture'
import { useFlip } from '../useFlip'

const props = defineProps<{
  shortCards?: boolean
  cards?: Card[]
  count?: number
  hidden?: boolean
  handThumbnail?: boolean
  selectedIds?: string[]
  selectionBadge?: string
  playableIds?: string[]
  showPlayAction?: boolean
  confirmAllPlayable?: boolean
  mobileLayout?: boolean
  revision?: number
  placementId?: string
  dimUnplayable?: boolean
  playerIndex?: number
}>()
const emit = defineEmits<{ select: [card: Card]; focus: [card: Card]; play: [card: Card]; inspect: [id: string, tile: HTMLElement]; place: [id: string, slot: HTMLElement] }>()
// Keep the native hover listener stable while the same projected card survives.
// An updated projection (even with the same instanceId) owns a new listener.
const focusHandlers = new WeakMap<Card, () => void>()
function focusHandler(card: Card) {
  let handler = focusHandlers.get(card)
  if (!handler) {
    handler = () => emit('focus', card)
    focusHandlers.set(card, handler)
  }
  return handler
}
const handElement = ref<HTMLElement | null>(null)
const flip = useFlip()
const handWidth = ref(900)
const moreAtStart = ref(false)
const moreAtEnd = ref(false)
let resizeObserver: ResizeObserver | null = null
const gesture = useHandGesture(handElement, props,
  (id, tile) => emit('inspect', id, tile),
  (id, slot) => emit('place', id, slot))
const cardCount = computed(() => props.hidden ? (props.count ?? 0) : (props.cards?.length ?? 0))
// Confirmed batch-299 layout: hand cards match battlefield legion dimensions.
const cardWidth = computed(() => 114.4)
const minimumStep = computed(() => 30)
const maximumStep = computed(() => 90)
const fanStep = computed(() => {
  if (cardCount.value <= 1) return 0
  return Math.max(minimumStep.value, Math.min(maximumStep.value, (handWidth.value - cardWidth.value) / (cardCount.value - 1)))
})
// Keep the power on the exposed edge only when the next card would cover the centre.
const denseFan = computed(() => !props.hidden && !props.mobileLayout && cardCount.value > 6 && fanStep.value < cardWidth.value * .75)
const fanTotalWidth = computed(() => cardCount.value <= 1 ? cardWidth.value : cardWidth.value + fanStep.value * (cardCount.value - 1))
const isOverflowing = computed(() => fanTotalWidth.value > handWidth.value + 1)
function updateOverflowEdges() {
  const element = handElement.value
  if (!element || !props.mobileLayout) {
    moreAtStart.value = false
    moreAtEnd.value = false
    return
  }
  const overflowing = element.scrollWidth > element.clientWidth + 2
  moreAtStart.value = overflowing && element.scrollLeft > 2
  moreAtEnd.value = overflowing && element.scrollLeft + element.clientWidth < element.scrollWidth - 2
}
function onHandWheel(event: WheelEvent) {
  const element = handElement.value
  if (!props.mobileLayout || !element || element.scrollWidth <= element.clientWidth + 2) return
  const delta = Math.abs(event.deltaX) > Math.abs(event.deltaY) ? event.deltaX : event.deltaY
  if (!delta) return
  event.preventDefault()
  element.scrollLeft += delta
  updateOverflowEdges()
}
// Dynamic key selects Vue's changed-prop comparison instead of the
// unconditional :style patch. Keep transforms applied by FLIP independent.
const fanStyleKey = 'style'
const fanStyles = computed(() => Array.from({ length: cardCount.value }, (_, index) =>
  fanStyle(index, cardCount.value)))
function fanStyle(index: number, count: number) {
  const offset = index - (count - 1) / 2
  const radius = Math.max(0.5, (count - 1) / 2)
  const centerLift = Math.max(0, radius - Math.abs(offset))
  const angleLimit = count >= 12 ? 4 : 7
  return {
    ...(props.hidden ? { '--back-steps': Math.max(1, count - 1) } : { '--fan-step': `${fanStep.value}px` }),
    '--fan-angle': `${Math.max(-angleLimit, Math.min(angleLimit, offset * 1.35))}deg`,
    '--fan-lift': `${Math.min(8, centerLift * 2.2)}px`,
    '--fan-shift': `${index === 0 ? 0 : fanStep.value - cardWidth.value}px`,
  }
}
onMounted(() => {
  if (!handElement.value) return
  resizeObserver = new ResizeObserver(entries => {
    handWidth.value = entries[0]?.contentRect.width ?? handWidth.value
    updateOverflowEdges()
  })
  resizeObserver.observe(handElement.value)
  nextTick(updateOverflowEdges)
})
// Only geometry changes need the old rectangles. Playability and focus
// repaint the same fan while a command is pending or being released.
watch([
  handWidth, () => props.mobileLayout, () => props.playerIndex,
  () => props.hidden ? props.count : JSON.stringify(props.cards?.map(card => card.instanceId)),
  () => props.hidden ? undefined : JSON.stringify(props.selectedIds),
], () => flip.capture(handElement.value))
onUpdated(() => { void flip.play(handElement.value) })
watch(() => `${props.mobileLayout}:${cardCount.value}`, () => nextTick(updateOverflowEdges))
onBeforeUnmount(() => resizeObserver?.disconnect())
</script>

<template>
  <div ref="handElement" v-horizontal-scroll-arrows="'手牌'" class="l12-hand" data-l12-zone="hand" data-ui-contract="field-sized-safe-hand" data-tutorial-anchor="hand"
    :data-player-index="playerIndex" :data-tutorial-player-index="playerIndex"
    :data-more-start="moreAtStart" :data-more-end="moreAtEnd" :class="{ hidden, 'dense-fan': denseFan, 'playability-active': dimUnplayable, overflowing: isOverflowing, 'mobile-layout': mobileLayout }"
    @scroll="updateOverflowEdges" @wheel="onHandWheel" @pointerdown="gesture.down" @pointermove="gesture.move"
    @pointerup="gesture.up" @pointercancel="gesture.cancel" @lostpointercapture="gesture.cancel"
    @dragstart="mobileLayout && $event.preventDefault()" @contextmenu="mobileLayout && $event.preventDefault()"
    @click.capture="gesture.captureClick">
    <template v-if="hidden">
      <div v-for="index in count || 0" :key="index" class="card-back" :class="{ 'short-card': shortCards }" :data-flip-id="`back-${index}`" :[fanStyleKey]="fanStyles[index - 1]"><i>XII</i></div>
    </template>
    <div v-for="(card, index) in cards" v-else :key="card.instanceId" class="hand-card-wrap" :data-flip-id="card.instanceId"
      :data-tutorial-card-instance="card.instanceId" :[fanStyleKey]="fanStyles[index]"
      :class="{ choosing: selectionBadge, placing: placementId === card.instanceId, playable: playableIds?.includes(card.instanceId), selected: selectedIds?.includes(card.instanceId) }">
      <template v-if="showPlayAction && (confirmAllPlayable || card.cardType !== 'legion') && selectedIds?.includes(card.instanceId) && playableIds?.includes(card.instanceId)">
        <BattleDockPortal lane="context">
          <div class="card-context-actions hand-actions" :class="{ 'mobile-action-dock': mobileLayout }">
            <template v-if="placementId === card.instanceId">
              <span class="placement-guide">{{ card.cardType === 'legion' ? '选择登场位置' : '选择覆盖位置' }}</span>
              <button type="button" @click.stop="emit('select', card)">取消</button>
            </template>
            <button v-else data-tutorial-action="play-card" :data-tutorial-card-instance="card.instanceId" @pointerdown="gesture.beginPlay" @pointercancel="gesture.cancelPlay"
              @click.stop="gesture.allowPlay($event) && emit('play', card)">打出</button>
          </div>
        </BattleDockPortal>
      </template>
      <span v-if="selectionBadge && selectedIds?.includes(card.instanceId)" class="hand-choice" :class="{ 'hand-check': selectionBadge === '✓' }">{{ selectionBadge }}</span>
      <CardTile :card="card" :short="shortCards" :hand-thumbnail="handThumbnail" :selected="selectedIds?.includes(card.instanceId)"
        @select="emit('select', card)" :onMouseenter="focusHandler(card)" />
    </div>
  </div>
</template>

<style scoped>
/* Reserve real layout space for the selected card's action, fan lift and tilt.
   The clock is in the adjacent normal-flow lane, not an overlay to out-z-index. */
.l12-hand{box-sizing:border-box;padding-inline:8px}.l12-hand:not(.hidden){height:160px;padding-top:18px;box-sizing:border-box}.l12-hand.opponent-hand:not(.hidden){padding-top:0;padding-bottom:18px;align-items:flex-start}
.l12-hand .choosing.playable::before {
  content:'';position:absolute;inset:0;z-index:14;pointer-events:none;
  border:2px solid #71dbda;box-shadow:0 0 6px #71dbda77;
}
.l12-hand .choosing.playable::after {display:none}
.l12-hand .choosing.selected {--fan-angle:0deg!important;z-index:12}
.l12-hand .choosing.selected::before {border-color:#ffda83;box-shadow:0 0 8px #ffda8388}
.l12-hand:not(.mobile-layout) .choosing.selected .hand-choice {font-size:18px}
.l12-hand:not(.mobile-layout) .choosing.selected::after {
  content:'✓';position:absolute;display:grid;place-items:center;z-index:16;
  left:auto;bottom:auto;right:0;top:0;transform:translate(15%,-15%);width:25px;height:25px;
  color:#261905;background:#ffda83;box-shadow:0 1px 4px #000a;border-radius:50%;font:bold 18px/1 sans-serif;
}
.l12-hand:not(.mobile-layout) .choosing.selected:has(+ .choosing.selected)::after {
  left:30%;right:auto;transform:translate(-50%,-15%);
}
.l12-hand:not(.mobile-layout) .hand-check {display:none}
.l12-hand.mobile-layout .hand-check {
  top:0;left:auto;right:0;transform:none;display:grid;place-items:center;
  border-radius:50%;background:#ffda83;color:#261905;width:16px;height:16px;padding:0
}
.hand-choice {
  position:absolute;z-index:15;top:50%;left:50%;transform:translate(-50%,-50%);
  color:#ffdc91;background:#2b1c10f5;border:1px solid #f0c67d;box-shadow:0 2px 8px #000b;
  padding:.2em .48em;white-space:nowrap;font-size:clamp(11px,1vw,17px);font-weight:bold;pointer-events:none;
}
.l12-hand>.hand-card-wrap,.l12-hand>.card-back{margin-left:var(--fan-shift,0)}
.l12-hand>.hand-card-wrap:not(:first-child),.l12-hand>.card-back:not(:first-child){margin-left:calc(var(--fan-shift,0px) - 7px)}
.l12-hand.overflowing{justify-content:flex-start;overflow-x:auto;overflow-y:hidden;scrollbar-color:#5f6866 #111516;scrollbar-width:thin}
.l12-hand.overflowing>.hand-card-wrap,.l12-hand.overflowing>.card-back{flex:none}
.l12-hand.overflowing .hand-actions{top:auto;bottom:calc(100% + 4px)}
.l12-hand.overflowing.opponent-hand .hand-actions{top:calc(100% + 4px);bottom:auto}
.l12-hand .hand-card-wrap{width:114.4px;height:160.6px;flex-basis:114.4px}.l12-hand .hand-card-wrap .card-tile{width:114.4px;height:160.6px;flex-basis:114.4px;border:1px solid transparent;border-radius:0;box-shadow:none}.l12-hand .hand-card-wrap .card-tile:hover{border-color:transparent;box-shadow:none}.l12-hand .hand-card-wrap.playable::after{content:'';position:absolute;z-index:14;left:50%;bottom:2px;width:22px;height:3px;background:#62c5cc;box-shadow:0 0 6px rgba(70,185,195,.72);transform:translateX(-50%);pointer-events:none}.l12-hand .hand-card-wrap.selected .card-tile,.l12-hand .hand-card-wrap .card-tile:focus-visible{border-color:transparent;box-shadow:none;outline:2px solid #f4f0df;outline-offset:1px}.l12-hand.hidden .card-back{box-sizing:border-box;width:114.4px;height:160.6px}
.l12-hand :deep(.card-power) {
  box-sizing:border-box;width:max-content;white-space:nowrap;font-variant-numeric:tabular-nums;
}
/* Lift the face inside a stationary hit area. Raising the whole wrapper would
   intercept the following card's cost and cause alternating hover misses. */
.l12-hand.dense-fan .hand-card-wrap:hover:not(.selected) {
  z-index:auto;
  transform:translateY(calc(-1 * var(--fan-lift,0px))) rotate(var(--fan-angle,0deg));
}
.l12-hand.dense-fan .hand-card-wrap:hover:not(.selected) .card-tile {
  translate:0 -8px;outline:2px solid #8cdbd9;outline-offset:-2px;
}
.l12-hand.dense-fan :deep(.card-power) {
  left:var(--l12-card-edge,3px); transform:none; padding-inline:1px !important;
}
.l12-hand.mobile-layout{scrollbar-width:none;touch-action:pan-x;overscroll-behavior-inline:contain}
.l12-hand.mobile-layout::-webkit-scrollbar{display:none}
.l12-hand.mobile-layout[data-more-start="false"][data-more-end="true"]{box-shadow:inset -14px 0 12px -12px #75d5de}
.l12-hand.mobile-layout[data-more-start="true"][data-more-end="false"]{box-shadow:inset 14px 0 12px -12px #75d5de}
.l12-hand.mobile-layout[data-more-start="true"][data-more-end="true"]{box-shadow:inset 14px 0 12px -12px #75d5de,inset -14px 0 12px -12px #75d5de}
.l12-hand>.hand-card-wrap,.l12-hand>.card-back{animation:l12-hand-enter var(--l12-dur-3) var(--l12-ease-standard) both;transition:transform var(--l12-dur-1) var(--l12-ease-standard),filter var(--l12-dur-1),opacity var(--l12-dur-1)}
/* Cold mounting a full bottom hand must never place its numeric badges below the
   visual viewport. Keep the entrance cue local to the final card rectangle. */
@keyframes l12-hand-enter{from{opacity:0;translate:0 4px}to{opacity:1;translate:0 0}}
</style>
