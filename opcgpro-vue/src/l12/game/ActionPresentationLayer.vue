<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import TurnHandoff, { type TurnCue } from './TurnHandoff.vue'
import { l12AnimationDuration } from '../audioPreferences'
import type { ActionEvent } from '../types'
import {
  actionPresentationDurations,
  actionPresentationFromEvent,
  type ActionPresentation,
} from './actionPresentation'
import { playL12ActionSound, primeL12ActionAudio, scheduleL12ActionAudio } from './useL12ActionAudio'
import { landscapeTeleportTarget } from '../mobileViewport'

const props = withDefaults(defineProps<{
  events: ActionEvent[]
  matchId: string
  playerNames?: string[]
  paused?: boolean
  synchronizing?: boolean
  turn?: TurnCue
  turnBlocked?: boolean
}>(), { playerNames: () => [], paused: false })

type Cue = ActionPresentation & { turn?: TurnCue }
const active = ref<Cue | null>(null)
const queue: Cue[] = []
const bannerDuration = computed(() => l12AnimationDuration(1280, 700))
let lastSequence = 0
let initialized = false
let timer: ReturnType<typeof setTimeout> | null = null

function resetPresentation() {
  if (timer) clearTimeout(timer)
  timer = null
  active.value = null
  queue.length = 0
  lastSequence = 0
  initialized = false
}

const sideLabel = computed(() => {
  if (active.value?.playerIndex === undefined || active.value.playerIndex === null) return ''
  if (props.playerNames[active.value.playerIndex]) return props.playerNames[active.value.playerIndex]
  if (active.value.playerIndex === 0) return '玩家 A'
  if (active.value.playerIndex === 1) return '玩家 B'
  return ''
})
const actionSymbol = computed(() => active.value?.kind === 'turn-start' ? '启'
  : active.value?.kind === 'turn-end' ? '终'
    : active.value?.kind === 'cavalry-move' ? '骑' : '主')

function currentTurn(turn: TurnCue) {
  return !props.turnBlocked && props.turn?.player === turn.player
    && props.turn.round === turn.round && props.turn.serial === turn.serial
}
function showNext() {
  if (active.value || props.paused || !queue.length) return
  while (queue[0]?.turn && !currentTurn(queue[0].turn)) queue.shift()
  active.value = queue.shift() ?? null
  if (!active.value) return
  playL12ActionSound(active.value.kind)
  if (timer) clearTimeout(timer)
  timer = setTimeout(() => {
    active.value = null
    timer = null
    showNext()
  }, active.value.turn ? bannerDuration.value : actionPresentationDurations[active.value.kind])
}

// Reconnecting and changing tables give us a baseline, never a new cue.
watch([() => props.matchId, () => props.synchronizing], () => {
  resetPresentation()
  lastSequence = Math.max(0, ...props.events.map(event => event.sequence))
  initialized = true
})

watch(() => props.events.map(event => event.sequence).join(','), () => {
  const highest = Math.max(0, ...props.events.map(event => event.sequence))
  if (!initialized || props.synchronizing) {
    lastSequence = highest
    initialized = true
    return
  }
  for (const event of props.events.filter(item => item.sequence > lastSequence).sort((left, right) => left.sequence - right.sequence)) {
    if (event.sequence <= lastSequence) continue
    const presentation = actionPresentationFromEvent(event)
    // 一次性排查开关：localStorage['l12-move-debug']='1' 后刷新，记录每个新事件的演出判定。
    if (typeof localStorage !== 'undefined' && localStorage.getItem('l12-move-debug') === '1')
      console.debug('[l12-action] claim', { type: event.type, seq: event.sequence, ok: Boolean(presentation),
        paused: props.paused })
    // A single packet can include several automatic turns. Only the current
    // public turn may cross the board, never a queued or hidden decision.
    if (presentation?.kind === 'turn-start' && props.turn) {
      const turn = props.turn
      if (!props.turnBlocked && !props.paused && turn.player === presentation.playerIndex
        && (!event.playerLogGroupId || turn.serial == null || event.playerLogGroupId === 'turn:' + turn.serial))
        queue.push({ ...presentation, turn })
    } else if (presentation) queue.push(presentation)
    lastSequence = event.sequence
  }
  showNext()
}, { immediate: true })

watch(() => props.paused, paused => {
  if (paused && active.value) {
    if (timer) clearTimeout(timer)
    timer = null
    active.value = null
  }
  if (!paused) showNext()
})

watch([() => props.turnBlocked, () => props.turn, () => props.paused], () => {
  if (props.paused || props.turnBlocked) {
    for (let i = queue.length - 1; i >= 0; i--) if (queue[i]?.turn) queue.splice(i, 1)
  }
  if (active.value?.turn && !currentTurn(active.value.turn)) {
    if (timer) clearTimeout(timer)
    timer = null
    active.value = null
    showNext()
  }
})
let cancelAudioPreparation: (() => void) | undefined
onMounted(() => {
  cancelAudioPreparation = scheduleL12ActionAudio()
  window.addEventListener('pointerdown', primeL12ActionAudio, { once: true })
  window.addEventListener('keydown', primeL12ActionAudio, { once: true })
})

onBeforeUnmount(() => {
  cancelAudioPreparation?.()
  window.removeEventListener('pointerdown', primeL12ActionAudio)
  window.removeEventListener('keydown', primeL12ActionAudio)
  resetPresentation()
})
</script>

<template>
  <TurnHandoff v-if="active?.turn" :key="active.sequence" :cue="active.turn" :duration="bannerDuration" />
  <Teleport :to="landscapeTeleportTarget()">
    <Transition name="l12-action-presentation" mode="out-in">
      <div v-if="active && !active.turn" :key="active.sequence" class="l12-action-presentation" :class="`kind-${active.kind}`"
        data-ui-contract="authoritative-action-presentation" aria-live="polite">
        <i class="action-flare" aria-hidden="true" />
        <div class="action-symbol" aria-hidden="true"><span>{{ actionSymbol }}</span></div>
        <div class="action-copy">
          <small>{{ sideLabel }}<template v-if="sideLabel"> · </template>{{ active.label }}</small>
          <strong>{{ active.text }}</strong>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.l12-action-presentation{--action-color:#d5bc70;position:fixed;z-index:2147482990;left:50%;top:15%;display:flex;max-width:min(620px,calc(100vw - 28px));align-items:center;gap:10px;padding:8px 13px;border:1px solid color-mix(in srgb,var(--action-color) 72%,#fff 10%);background:linear-gradient(100deg,rgba(5,8,10,.97),rgba(17,20,22,.92));box-shadow:0 12px 34px rgba(0,0,0,.78),0 0 20px color-mix(in srgb,var(--action-color) 30%,transparent);transform:translateX(-50%);color:#fff;pointer-events:none;isolation:isolate;overflow:hidden}.action-flare{position:absolute;z-index:-1;inset:-80% 55% -80% -20%;background:linear-gradient(90deg,transparent,color-mix(in srgb,var(--action-color) 26%,transparent),transparent);transform:skewX(-18deg);animation:l12-action-flare .72s ease-out}.action-symbol{display:grid;width:43px;height:43px;flex:0 0 43px;place-items:center;border:1px solid color-mix(in srgb,var(--action-color) 76%,#fff 10%);border-radius:50%;background:radial-gradient(circle,color-mix(in srgb,var(--action-color) 30%,#121719),#06090b 70%);box-shadow:inset 0 0 12px color-mix(in srgb,var(--action-color) 24%,transparent);color:color-mix(in srgb,var(--action-color) 85%,#fff 25%);font-size:max(19px,var(--l12-board-copy,13px));font-weight:900}.action-copy{display:grid;min-width:0;gap:2px}.action-copy small{color:var(--action-color);font:900 var(--l12-board-copy,13px)/1.2 monospace;letter-spacing:.14em}.action-copy strong{display:block;overflow:hidden;color:#f4f2eb;font-size:var(--l12-board-copy,13px);line-height:1.4;text-overflow:ellipsis;white-space:nowrap}.l12-action-presentation-enter-active{animation:l12-action-in .2s ease-out}.l12-action-presentation-leave-active{transition:opacity .16s ease,transform .16s ease,filter .16s ease}.l12-action-presentation-leave-to{opacity:0;filter:blur(3px);transform:translate(-50%,-8px)}
@keyframes l12-action-in{from{opacity:0;filter:blur(4px);transform:translate(-50%,-14px) scale(.94)}to{opacity:1;filter:none;transform:translateX(-50%) scale(1)}}
.l12-action-presentation .action-copy strong{white-space:pre-wrap;overflow-wrap:anywhere;word-break:break-word;text-overflow:clip}
@keyframes l12-action-flare{from{transform:translateX(-40%) skewX(-18deg)}to{transform:translateX(260%) skewX(-18deg)}}
@media(max-width:700px){.l12-action-presentation{top:10%;max-width:calc(100vw - 16px);padding:6px 9px}.action-copy strong{max-width:72vw;font-size:var(--l12-board-copy,13px)}.action-symbol{width:37px;height:37px;flex-basis:37px;font-size:max(16px,var(--l12-board-copy,13px))}}
:global(html[data-l12-animation="off"] .l12-action-presentation-enter-active),:global(html[data-l12-animation="off"] .action-flare){animation:none}
:global(html[data-l12-animation="off"] .l12-action-presentation-leave-active){transition:opacity .01s linear}
.l12-action-presentation{z-index:900}
</style>
