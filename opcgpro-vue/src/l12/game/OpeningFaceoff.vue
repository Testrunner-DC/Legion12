<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import CardImage from '../CardImage.vue'
import type { CardAssetSource } from '../cardAssets'
import type { OpeningPair, OpeningPlayer } from '../openingChannel'
import { getFactionPresentation } from '../factionPresentation'
import { openingDiceLayout } from './openingDiceLayout'

const props = defineProps<{
  game: OpeningPair
  settled: boolean
  skipped: boolean
  offset: number
  readOnly?: boolean
  loading?: boolean
}>()
const emit = defineEmits<{ ready: [value: boolean] }>()
const diceSettled = computed(() => props.settled)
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
  openingResizeObserver = new ResizeObserver(measureOpeningLayout)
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
      const targetRect = target.getBoundingClientRect()
      if (!card.offsetWidth || !card.offsetHeight || !targetRect.width || !targetRect.height) return
      next[player.playerIndex] = {
        x: targetRect.left + targetRect.width / 2 - (stageRect.left + stageRect.width / 2),
        y: targetRect.top + targetRect.height / 2 - (stageRect.top + stageRect.height * .47),
        scale: Math.min(targetRect.width / card.offsetWidth, targetRect.height / card.offsetHeight),
      }
    })
    masterTargetOffsets.value = next
  })
}
function initiativeCardStyle(player: OpeningPlayer) {
  const mine = player.playerIndex === props.game.you
  const target = masterTargetOffsets.value[player.playerIndex]
  return {
    width: !diceSettled.value ? `${openingLayout.value.masterWidth}px` : undefined,
    translate: !diceSettled.value ? `${(mine ? 1 : -1) * openingLayout.value.shift}px 0` : undefined,
    '--opening-start-x': mine ? '140px' : '-140px',
    '--opening-side-x': mine ? 'clamp(150px, 22vw, 360px)' : 'clamp(-360px, -22vw, -150px)',
    '--opening-side-y': mine ? 'clamp(40px, 5vh, 64px)' : 'clamp(-64px, -5vh, -40px)',
    '--opening-rotation': '0deg',
    '--opening-faction-color': getFactionPresentation(player.faction).color,
    '--master-target-x': target ? `${target.x}px` : mine ? 'clamp(150px, 22vw, 360px)' : 'clamp(-360px, -22vw, -150px)',
    '--master-target-y': target ? `${target.y}px` : '0px',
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
</script>

<template>
  <div ref="openingStage" class="opening-faceoff" :class="{ loading, settled, skipped, ready }">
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
.opening-faceoff{position:absolute;inset:0;color:#fff;pointer-events:none}
.opening-faceoff:not(.ready),.opening-faceoff:has([data-source="placeholder"]){visibility:hidden}
.opening-faceoff:not(.ready) :is(.opening-master-card,.opening-versus-player,.opening-versus){animation-play-state:paused}
.opening-faceoff .opening-master-card{transition:translate calc(280ms * var(--l12-animation-scale,1)) ease,width calc(280ms * var(--l12-animation-scale,1)) ease}
.opening-faceoff:not(.loading):not(.settled):not(.skipped) .opening-versus,.opening-faceoff:not(.loading):not(.settled):not(.skipped) .opening-versus-player{animation-name:opening-versus-dice-clear}
@keyframes opening-versus-dice-clear{0%,30%{opacity:0;transform:translate(-50%,-50%) scale(.72)}42%,52%{opacity:1;transform:translate(-50%,-50%) scale(1)}65%,100%{opacity:0;transform:translate(-50%,-50%) scale(1)}}
.opening-master-card{position:absolute;z-index:4;left:50%;top:47%;display:grid;width:clamp(220px,24vw,340px);justify-items:center;filter:drop-shadow(0 24px 25px rgba(0,0,0,.82)) drop-shadow(0 0 24px var(--opening-faction-color,#76dce3));transform-origin:center;animation:opening-master-sequence calc(var(--opening-duration) * var(--l12-animation-scale,1)) cubic-bezier(.2,.75,.2,1) both;pointer-events:none}
.opening-master-card::before{position:absolute;z-index:0;inset:8% -13%;background:radial-gradient(ellipse at center,var(--opening-faction-color,#76dce3) 0%,transparent 68%);content:"";filter:blur(22px);opacity:.42}.opening-master-card :deep(.l12-card-image){position:relative;z-index:1;width:100%;height:auto;aspect-ratio:5/7}.opening-master-card :deep(.l12-card-image__img){object-fit:contain}.opening-versus-player{position:absolute;z-index:8;left:50%;display:grid;max-width:min(360px,38vw);justify-items:center;padding:3px 16px;background:linear-gradient(90deg,transparent,rgba(3,7,8,.88) 18%,rgba(3,7,8,.88) 82%,transparent);text-align:center;text-shadow:0 3px 9px #000;transform:translate(-50%,-50%);animation:opening-versus-sequence calc(var(--opening-duration) * var(--l12-animation-scale,1)) ease both;pointer-events:none}.opening-versus-player.opponent{top:calc(43% - clamp(88px,9vw,126px))}.opening-versus-player.mine{top:calc(43% + clamp(92px,10vw,138px))}.opening-versus-player small{color:#76dce3;font-size:max(15px,var(--l12-board-copy,13px));font-weight:900;letter-spacing:.16em}.opening-versus-player strong{max-width:100%;overflow:hidden;color:#fff;font-size:max(18px,var(--l12-board-copy,13px));text-overflow:ellipsis;white-space:nowrap}
.opening-versus{position:absolute;z-index:7;left:50%;top:43%;color:#fff2c7;font-size:clamp(48px,6.4vw,92px);font-weight:900;letter-spacing:.2em;text-shadow:0 3px 0 #201707,0 0 22px rgba(228,189,88,.78),0 12px 28px #000;transform:translate(-50%,-50%);animation:opening-versus-sequence calc(var(--opening-duration) * var(--l12-animation-scale,1)) ease both;pointer-events:none}
.opening-faceoff.settled .opening-master-card,.opening-faceoff.skipped .opening-master-card{opacity:1;transform:translate3d(calc(-50% + var(--opening-side-x)),calc(-50% + var(--opening-side-y)),0) rotateZ(0) scale(1);animation:none}.opening-faceoff.settled .opening-versus,.opening-faceoff.settled .opening-versus-player,.opening-faceoff.skipped .opening-versus,.opening-faceoff.skipped .opening-versus-player{opacity:1;animation:none}
@keyframes opening-master-sequence{0%{opacity:0;transform:translate3d(calc(-50% + var(--opening-start-x)),-82vh,0) rotateZ(var(--opening-rotation)) scale(.7)}22%{opacity:1;transform:translate3d(calc(-50% + var(--opening-start-x)),-50%,0) rotateZ(var(--opening-rotation)) scale(1.08)}45%,100%{opacity:1;transform:translate3d(calc(-50% + var(--opening-side-x)),calc(-50% + var(--opening-side-y)),0) rotateZ(0) scale(1)}}@keyframes opening-versus-sequence{0%,30%{opacity:0;transform:translate(-50%,-50%) scale(.72)}42%,100%{opacity:1;transform:translate(-50%,-50%) scale(1)}}
:global(html[data-l12-animation="off"] .opening-master-card),:global(html[data-l12-animation="off"] .opening-master-card .l12-card-image),:global(html[data-l12-animation="off"] .opening-versus),:global(html[data-l12-animation="off"] .opening-versus-player){animation:none!important}
:global(html[data-l12-animation="off"] .opening-master-card){opacity:1;transform:translate3d(calc(-50% + var(--opening-side-x)),calc(-50% + var(--opening-side-y)),0)!important}:global(html[data-l12-animation="off"] .opening-versus),:global(html[data-l12-animation="off"] .opening-versus-player){opacity:1}
@media(max-width:900px) and (max-height:500px){.opening-master-card{width:clamp(112px,17vw,164px)}.opening-versus-player{max-width:34vw;padding:2px 7px}.opening-versus-player.opponent{top:calc(43% - 62px)}.opening-versus-player.mine{top:calc(43% + 66px)}.opening-versus-player small,.opening-versus-player strong{font-size:var(--l12-board-micro,9px)}.opening-versus{font-size:clamp(34px,8vw,54px)}}
:global(html[data-l12-mobile="true"][data-l12-viewport][data-l12-rotated="true"] .l12-prompt-overlay.mobile-safe-overlay .opening-master-card){width:164px}
</style>
