<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import CardImage from '../CardImage.vue'
import type { CardAssetSource } from '../cardAssets'
import type { OpeningPair, OpeningPlayer } from '../openingChannel'
import { acquireAuthoritativeCardVisibility } from './authoritativeCardVisibility'
import { openingDiceLayout } from './openingDiceLayout'

import { masterBackdrop } from '../masterBackdrop'
import { battleScene } from '../battleScene'
import { audioPreferences } from '../audioPreferences'
import openingSound from '../../assets/l12/opening.wav'

const props = defineProps<{
  game: OpeningPair
  settled: boolean
  skipped: boolean
  offset: number
  readOnly?: boolean
  loading?: boolean
}>()
const emit = defineEmits<{ ready: [value: boolean] }>()
const initiativePlayers = computed(() => [
  ...props.game.players.filter(player => player.playerIndex !== props.game.you),
  ...props.game.players.filter(player => player.playerIndex === props.game.you),
])
const identity = (player: OpeningPlayer) => [player.playerIndex, player.master.masterId, player.master.masterImageUrl ?? ''].join('|')
const loaded = ref(new Set<string>())
function markImage(player: OpeningPlayer, valid: boolean) {
  if (valid) loaded.value.add(identity(player))
  else loaded.value.delete(identity(player))
}
function imageLoaded(player: OpeningPlayer, source: CardAssetSource) {
  markImage(player, source.kind !== 'placeholder')
}
const ready = computed(() => initiativePlayers.value.length === 2
  && initiativePlayers.value.every(player => !!player.master.masterId && loaded.value.has(identity(player))))
watch(ready, ok => emit('ready', ok), { flush: 'sync' })
function openingPlayerIdentity(player: OpeningPlayer) {
  if (props.readOnly) return player.name || `玩家 ${player.playerIndex + 1}`
  return player.playerIndex === props.game.you ? '你' : player.name || '对方'
}
const openingStage = ref<HTMLElement | null>(null)
const openingLayout = ref(openingDiceLayout(1280, 720))
let openingResizeObserver: ResizeObserver | undefined
function measureOpeningLayout() {
  const stage = openingStage.value
  if (stage && stage.clientWidth > 0 && stage.clientHeight > 0)
    openingLayout.value = openingDiceLayout(stage.clientWidth, stage.clientHeight, window.innerWidth)
}
watch(openingStage, stage => {
  openingResizeObserver?.disconnect()
  if (!stage) return
  measureOpeningLayout()
  openingResizeObserver = new ResizeObserver(() => { measureOpeningLayout(); syncMasterTargets() })
  openingResizeObserver.observe(stage)
}, { flush: 'post' })
const masterTargetOffsets = ref<Record<number, { x: number; y: number; scale: number }>>({})
function syncMasterTargets() {
  nextTick(() => {
    const stage = openingStage.value
    if (!stage) return
    const stageRect = stage.getBoundingClientRect()
    const next: Record<number, { x: number; y: number; scale: number }> = {}
    initiativePlayers.value.forEach(player => {
      if (player.master.deployedAsLegion) return
      const card = stage.querySelector<HTMLElement>(`[data-opening-player="${player.playerIndex}"]`)
      const target = document.querySelector<HTMLElement>(`[data-tutorial-anchor="master"][data-tutorial-player-index="${player.playerIndex}"]`)
      if (!card || !target) return
      const targetRect = (target.querySelector('.master-art') ?? target).getBoundingClientRect()
      const rotated = document.documentElement.dataset.l12Rotated === 'true'
      const dx = targetRect.left + targetRect.width / 2 - stageRect.left
      const dy = targetRect.top + targetRect.height / 2 - stageRect.top
      const scaleX = (rotated ? stageRect.height : stageRect.width) / stage.clientWidth || 1
      const scaleY = (rotated ? stageRect.width : stageRect.height) / stage.clientHeight || 1
      if (!card.offsetWidth || !card.offsetHeight || !targetRect.width || !targetRect.height) return
      next[player.playerIndex] = {
        x: (rotated ? dy : dx) / scaleX - stage.clientWidth / 2,
        y: (rotated ? stageRect.width - dx : dy) / scaleY - stage.clientHeight * .47,
        scale: Math.min((rotated ? targetRect.height : targetRect.width) / scaleX / card.offsetWidth,
          (rotated ? targetRect.width : targetRect.height) / scaleY / card.offsetHeight),
      }
    })
    masterTargetOffsets.value = next
  })
}
function initiativeCardStyle(player: OpeningPlayer) {
  const target = masterTargetOffsets.value[player.playerIndex]
  return {
    width: openingLayout.value.masterWidth + 'px',
    '--master-target-x': (target?.x ?? 0) + 'px',
    '--master-target-y': (target?.y ?? 0) + 'px',
    '--master-target-scale': String(target?.scale ?? 0),
  }
}
onMounted(() => {
  window.addEventListener('resize', syncMasterTargets)
  window.addEventListener('resize', measureOpeningLayout)
  syncMasterTargets()
})
onBeforeUnmount(() => {
  openingResizeObserver?.disconnect()
  window.removeEventListener('resize', syncMasterTargets)
  window.removeEventListener('resize', measureOpeningLayout)
})
watch(() => props.loading, () => {
  measureOpeningLayout()
  syncMasterTargets()
  // Moving a Teleport can restart CSS animations. Seek every face and
  // label to the same beat even on browsers that preserve animation time.
  if (!props.loading && ready.value) {
    for (const animation of openingStage.value?.getAnimations({ subtree: true }) ?? []) {
      if (animation instanceof CSSAnimation && animation.animationName.startsWith('opening-'))
        animation.currentTime = props.offset
    }
  }
}, { flush: 'post' })
// Keep the real target mounted for measurement. The two flights are staggered,
// and a route transfer can seek them, so use each animation's own timeline.
// Direct entry can have only one portrait decoded. Reserve both targets
// from the start of the flights; late images never extend the dice clock.
watch([openingStage, masterTargetOffsets, () => props.loading, () => props.skipped,
  () => props.settled, () => audioPreferences.animation], ([stage, offsets, loading, skipped, settled, motion], _, cleanup) => {
  if (!stage || loading || skipped || settled || motion === 'off') return
  const flights = new Map<HTMLElement, { flight: Animation; release: () => void }>()
  for (const id of Object.keys(offsets)) {
    const face = stage.querySelector<HTMLElement>(`[data-opening-player="${id}"]`)
    const target = document.querySelector<HTMLElement>(
      `[data-tutorial-anchor="master"][data-tutorial-player-index="${id}"] .master-art`)
    const flight = face?.getAnimations?.().find(a => typeof CSSAnimation !== 'undefined' && a instanceof CSSAnimation &&
      a.animationName.startsWith('opening-master-sequence') && !a.animationName.includes('hold'))
    const surface = target?.closest<HTMLElement>('[data-l12-authoritative-card-visibility-surface]')
    if (surface && flight) flights.set(surface, { flight, release: acquireAuthoritativeCardVisibility(surface) })
  }
  let frame = 0
  function handoff() {
    for (const [target, { flight, release }] of flights) {
      // The face reaches its destination at 68.2% and fades out by 68.4%.
      const progress = flight.effect?.getComputedTiming().progress
      if (!target.isConnected || flight.playState === 'idle' || progress == null || progress >= .683) {
        release()
        flights.delete(target)
      }
    }
    if (flights.size) frame = requestAnimationFrame(handoff)
  }
  cleanup(() => {
    cancelAnimationFrame(frame)
    for (const { release } of flights.values()) release()
  })
  handoff()
}, { flush: 'post' })

// Keep the music controller playing its existing track. This short stem
// contains no BGM and follows only the effects and animation settings.
let stem: HTMLAudioElement | undefined
let hold: ReturnType<typeof setTimeout> | undefined
function releaseStem() {
  if (hold) clearTimeout(hold)
  if (!stem) return
  stem.pause()
  stem.removeAttribute('src')
  stem.load()
  stem = undefined
}
watch(() => [ready.value, props.loading, props.skipped, props.settled, props.readOnly,
  audioPreferences.animation, audioPreferences.sfxEnabled, audioPreferences.sfxVolume] as const, () => {
  if (!ready.value || props.skipped || props.readOnly || !audioPreferences.sfxEnabled ||
      !audioPreferences.sfxVolume || audioPreferences.animation === 'off') {
    releaseStem()
    return
  }
  if (props.settled) {
    if (stem) stem.volume = audioPreferences.sfxVolume * .21
    return
  }
  const rate = audioPreferences.animation === 'fast' ? 1 / .55 : 1
  const delayed = props.loading
  const directTime = openingStage.value?.querySelector('.opening-landscape')?.getAnimations?.()[0]?.currentTime
  const elapsed = !delayed && typeof directTime === 'number' ? directTime : 0
  const start = Math.max(props.offset || 0, elapsed) * rate / 1000
  const sound = stem ?? (stem = new Audio(openingSound))
  sound.volume = audioPreferences.sfxVolume * .21
  sound.playbackRate = rate
  if (hold) clearTimeout(hold)
  if (!delayed && start > 0 && sound.currentTime < start - .15) sound.currentTime = start
  if (delayed) hold = setTimeout(() => sound.pause(), 1800 / rate)
  if (sound.paused) void sound.play().catch(() => undefined)
}, { flush: 'post' })
onBeforeUnmount(releaseStem)
</script>

<template>
  <div ref="openingStage" class="opening-faceoff" :class="{ loading, settled, skipped, ready }">
    <div class="opening-landscape" aria-hidden="true">
      <i v-for="player in initiativePlayers" :key="player.playerIndex" :style="{ '--art': battleScene(player.faction), '--portrait': masterBackdrop(player.master.masterId) }" />
    </div>
    <article v-for="player in initiativePlayers" :key="identity(player)" class="opening-master-card"
      :class="{ mine: player.playerIndex === game.you, opponent: player.playerIndex !== game.you }"
      :data-opening-player="player.playerIndex" :style="initiativeCardStyle(player)">
      <CardImage :card-id="player.master.masterId" :legacy-url="player.master.masterImageUrl"
        :alt="player.master.masterName" intent="detail" eager
        @load="imageLoaded(player, $event)" @fallback="markImage(player, false)" />
    </article>
    <div v-for="player in initiativePlayers" :key="`identity-${player.playerIndex}`" class="opening-versus-player"
      :class="{ mine: player.playerIndex === game.you, opponent: player.playerIndex !== game.you }">
      <template v-if="player.playerIndex !== game.you">
        <strong>{{ player.master.masterName }}</strong><small>{{ openingPlayerIdentity(player) }}</small>
      </template>
      <template v-else>
        <small>{{ openingPlayerIdentity(player) }}</small><strong>{{ player.master.masterName }}</strong>
      </template>
    </div>
    <strong class="opening-versus" aria-hidden="true">对阵</strong>
  </div>
</template>

<style scoped>
.opening-faceoff{position:absolute;inset:0;color:white;pointer-events:none;container-type:size;--time:calc(var(--opening-duration) * var(--l12-animation-scale,1));isolation:isolate}
.opening-faceoff:not(.ready),.opening-faceoff:has([data-source="placeholder"]){visibility:hidden}
/* Only the route bridge can wait. On a direct entry the dice clock already
   runs, so late art joins the current frame instead of restarting a flight. */
.opening-faceoff:not(.ready,.loading,.settled,.skipped) .opening-landscape{visibility:visible}
.opening-faceoff.loading:not(.ready) *{animation-play-state:paused!important}
.opening-landscape,.opening-landscape i,.opening-landscape:after{position:absolute;inset:-24px;pointer-events:none}
.opening-landscape{background:#132635;overflow:hidden;animation:opening-sky var(--time) linear both}
.opening-landscape i{background:var(--art) center 38% / cover;animation:opening-cloud var(--time) ease-out both}
.opening-landscape i:first-child{mask-image:linear-gradient(110deg,black 29%,transparent 69%)}
.opening-landscape i:nth-child(2){mask-image:linear-gradient(110deg,transparent 29%,black 69%)}
.opening-landscape:after{content:'';background:radial-gradient(ellipse at 51% 53%,#fce9c182,transparent 37%),linear-gradient(#08172688,transparent 42%,#05101cef 94%),url('../../assets/l12/scenes/vault.svg') center / cover}
.opening-master-card{position:absolute;z-index:4;left:50%;top:47%;width:clamp(220px,24vw,340px);aspect-ratio:5/7;
  --s:-1;--offset:0ms;--side-x:calc(var(--s) * 24cqw);--side-y:calc(var(--s) * 2.6cqh);
  animation:opening-master-sequence var(--time) linear both;pointer-events:none}
.opening-master-card.mine{--s:1;--offset:calc(210ms * var(--l12-animation-scale,1));animation-delay:var(--offset)}
.opening-master-card :deep(.l12-card-image){width:100%;height:auto;aspect-ratio:5/7;display:block;overflow:hidden;border-radius:5% / 3.6%;box-shadow:0 16px 28px #020914a6;backface-visibility:hidden}
.opening-master-card :deep(.l12-card-image__img){object-fit:contain}
.opening-master-card:before{content:'';position:absolute;inset:0;background:url('/assets/l12/card-back-official-v3.webp') center / cover;border-radius:5% / 3.6%;transform:rotateY(180deg);backface-visibility:hidden}
.opening-master-card{transform-style:preserve-3d}
.opening-versus-player,.opening-versus{position:absolute;z-index:7;left:50%;top:44%;text-align:center;translate:-50% -50%;text-shadow:0 3px 8px #060917;animation:opening-versus-sequence var(--time) linear both}
.opening-versus-player{max-width:34%;color:#fff9e9;display:grid;justify-items:center;gap:.35em}
.opening-versus-player.opponent{top:23%}
.opening-versus-player.mine{top:67%}
.opening-versus-player strong,.opening-versus-player small{max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.opening-versus-player small{color:#a4ede4;font-size:clamp(12px,2.2cqh,22px)}
.opening-versus-player.opponent small{color:#ffd0bc}
.opening-versus-player strong{font-size:clamp(16px,3.4cqh,39px)}
.opening-versus{color:#fff2cc;font-size:clamp(34px,8.6cqh,92px);letter-spacing:.14em}
.opening-versus:after{display:block;content:'FACE OFF';font-weight:600;font-size:.21em;letter-spacing:.43em;padding-top:.4em;border-top:1px solid #f4dc98bf}
.opening-faceoff.loading .opening-master-card{animation-name:opening-master-sequence-hold}
.opening-faceoff.loading .opening-landscape,.opening-faceoff.loading .opening-versus,.opening-faceoff.loading .opening-versus-player{animation-duration:var(--time);animation-iteration-count:1}
.opening-faceoff.loading .opening-landscape{animation:none}
.opening-faceoff.loading .opening-versus,.opening-faceoff.loading .opening-versus-player{animation-name:opening-versus-hold}
.opening-faceoff.settled,.opening-faceoff.skipped{visibility:hidden}
.opening-faceoff:is(.settled,.skipped) *{animation:none}
:global(html[data-l12-animation="off"] .opening-faceoff){display:none}
@keyframes opening-cloud{from{transform:scale(1.12)}to{transform:scale(1)}}
@keyframes opening-sky{0%,51%{opacity:1}63%,100%{opacity:0}}
@keyframes opening-versus-hold{0%,14%{opacity:0}26%,100%{opacity:1}}
@keyframes opening-versus-sequence{0%,14%{opacity:0;scale:.87}26%,46%{opacity:1;scale:1}53%,100%{opacity:0;scale:1.08}}
@media(max-width:900px) and (max-height:500px){.opening-master-card{width:clamp(112px,17vw,164px)}}
@container (orientation:portrait){
 .opening-master-card{--side-x:calc(var(--s) * 27cqw);--side-y:calc(var(--s) * 14cqh)}
 .opening-versus{font-size:9cqw}
 .opening-versus-player{width:76%;max-width:76%}
 .opening-versus-player strong{font-size:min(8cqw,3.4cqh,39px)}
 .opening-versus-player.opponent{top:10%}
 .opening-versus-player.mine{top:84%}
}
@keyframes opening-master-sequence-hold{
 0%{opacity:0;transform:translate3d(calc(-50% + var(--s) * 70cqw),calc(-50% + var(--s) * 28cqh),0) perspective(1500px) rotateZ(calc(var(--s) * 32deg)) rotateY(calc(var(--s) * 152deg)) scale(.61);animation-timing-function:cubic-bezier(.17,.72,.29,1)}
 19%{opacity:1;transform:translate3d(calc(-50% + var(--side-x)),calc(-50% + var(--side-y)),0) perspective(1500px) rotateZ(calc(var(--s) * -6deg)) rotateY(calc(var(--s) * -15deg)) scale(1.03);animation-timing-function:ease-out}
 25%,100%{opacity:1;transform:translate3d(calc(-50% + var(--side-x)),calc(-50% + var(--side-y)),0) perspective(1500px) rotateZ(calc(var(--s) * 3deg)) rotateY(calc(var(--s) * -3deg)) scale(1)}
}
@keyframes opening-master-sequence{
 0%{opacity:0;transform:translate3d(calc(-50% + var(--s) * 70cqw),calc(-50% + var(--s) * 28cqh),0) perspective(1500px) rotateZ(calc(var(--s) * 32deg)) rotateY(calc(var(--s) * 152deg)) scale(.61);animation-timing-function:cubic-bezier(.17,.72,.29,1)}
 19%{opacity:1;transform:translate3d(calc(-50% + var(--side-x)),calc(-50% + var(--side-y)),0) perspective(1500px) rotateZ(calc(var(--s) * -6deg)) rotateY(calc(var(--s) * -15deg)) scale(1.03);animation-timing-function:ease-out}
 25%,32%{opacity:1;transform:translate3d(calc(-50% + var(--side-x)),calc(-50% + var(--side-y)),0) perspective(1500px) rotateZ(calc(var(--s) * 3deg)) rotateY(calc(var(--s) * -3deg)) scale(1)}
 50%{opacity:1;transform:translate3d(calc(-50% + var(--side-x)),calc(-50% + var(--side-y) - 1.5cqh),0) perspective(1500px) rotateZ(calc(var(--s) * 5deg)) rotateY(0deg) scale(1.02);animation-timing-function:ease-in}
 59%{opacity:1;transform:translate3d(calc(-50% + var(--side-x) * .55 + var(--master-target-x) * .45 + 3cqw),calc(-50% + var(--side-y) * .55 + var(--master-target-y) * .45 - var(--s) * 5cqh),0) perspective(1500px) rotateZ(calc(var(--s) * -12deg)) rotateY(calc(var(--s) * 25deg)) scale(calc(.62 + var(--master-target-scale) * .45));animation-timing-function:ease-out}
 68.2%,100%{opacity:1;transform:translate3d(calc(-50% + var(--master-target-x)),calc(-50% + var(--master-target-y)),0) scale(var(--master-target-scale))}
 68.4%,100%{opacity:0}
}
/* The two backdrops share the card-flight clock and the existing skip state. */
.opening-landscape i::after {
  content:'';position:absolute;inset:0;
  background:var(--portrait) left 32%/cover no-repeat;mix-blend-mode:luminosity;opacity:.39;
  mask-image:linear-gradient(to right,#000 12%,transparent 54%);
}
.opening-landscape i:nth-child(2)::after {transform:scaleX(-1)}
.opening-landscape::before {
  content:'';position:absolute;inset:0;z-index:1;
  background:radial-gradient(ellipse at 52% 48%,#ffe5bb5c,transparent 45%),
    linear-gradient(170deg,#0711228a,transparent 37%,#e2e5f512 53%,#06142391 88%);
}
</style>
