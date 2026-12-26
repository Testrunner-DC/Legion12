<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue'
import type { ActionEvent, GameState } from '../types'
import { landscapeTeleportTarget, viewportRect, visibleViewport } from '../mobileViewport'
import {
  attackConnectionGeometry,
  attackConnectionSourceColor,
  claimAttackConnection,
  createAttackConnectionClaimState,
  type AttackConnectionGeometry,
} from './attackConnectionPresentation'

const props = withDefaults(defineProps<{
  boardScale?: number
  defenseChoice?: boolean
  supportIds?: string[]
  pendingDefense?: GameState['pendingDefense']
  players?: GameState['players']
  events: ActionEvent[]
  matchId: string
  revision: number
  viewerPlayerIndex: number
  synchronizing?: boolean
  paused?: boolean
}>(), { synchronizing: false, paused: false })

type Presentation = AttackConnectionGeometry & {
  key: string
  supports: { id: string; path: string }[]
  intro: boolean
  resolving: boolean
  sourceColor: string
  canvasWidth: number
  canvasHeight: number
  occluder: { x: number; y: number; width: number; height: number } | null
}

const presentation = ref<Presentation | null>(null)
const claimState = createAttackConnectionClaimState()
const definitionId = useId().replace(/[^a-zA-Z0-9_-]/g, '')
const gradientId = `l12-attack-connection-gradient-${definitionId}`
const markerId = `l12-attack-connection-arrow-${definitionId}`
const supportMarkerId = `l12-support-arrow-${definitionId}`
const occlusionMaskId = `l12-attack-connection-occlusion-${definitionId}`
let frame = 0
let introTimer: ReturnType<typeof setTimeout> | null = null
let introKey: string | null = null

function setIntro(key: string) {
  if (introTimer) clearTimeout(introTimer)
  introKey = key
  introTimer = setTimeout(() => {
    introTimer = null
    introKey = null
    if (presentation.value?.key === key) presentation.value = { ...presentation.value, intro: false }
  }, 480)
}

function cardElement(instanceId: string) {
  return document.querySelector(`[data-l12-game-stage] [data-card-instance-id="${CSS.escape(instanceId)}"]`)
}

function targetElement(pending: NonNullable<GameState['pendingDefense']>) {
  if (pending.target.type !== 'master' && pending.target.instanceId) return cardElement(pending.target.instanceId)
  const targetPlayerIndex = 1 - pending.attackerPlayer
  return document.querySelector(`[data-l12-game-stage] [data-player-index="${targetPlayerIndex}"] [data-card-instance-id="master-${targetPlayerIndex}"]`)
}

function combatInformationOccluder() {
  const information = Array.from(document.querySelectorAll('.combat-versus,.defense-versus'))
    .find(element => element instanceof HTMLElement && element.getClientRects().length > 0)
  if (!(information instanceof HTMLElement)) return null
  const rect = viewportRect(information)
  const padding = 5
  return {
    x: rect.left - padding,
    y: rect.top - padding,
    width: rect.width + padding * 2,
    height: rect.height + padding * 2,
  }
}

function measure(key: string, intro: boolean) {
  if (intro) setIntro(key)
  cancelAnimationFrame(frame)
  frame = requestAnimationFrame(() => {
    const pending = props.pendingDefense
    if (!pending) { presentation.value = null; return }
    const attachment = props.players?.find(p => p.playerIndex === pending.attackerPlayer)?.specialZones?.nezha
    const spearAttack = attachment?.revealed && attachment.cardId === 'S03-01S1'
      && attachment.instanceId === pending.attackerInstanceId
    const source = cardElement(spearAttack ? 'master-' + pending.attackerPlayer : pending.attackerInstanceId)
    const target = targetElement(pending)
    if (!(source instanceof HTMLElement) || !(target instanceof HTMLElement)) {
      presentation.value = null
      return
    }
    const viewport = visibleViewport()
    const geometry = attackConnectionGeometry(viewportRect(source), viewportRect(target), viewport.width)
    if (!geometry) { presentation.value = null; return }
    const supports: Presentation['supports'] = []
    if (props.defenseChoice && pending.stage === 'DefenseChoice' && pending.target.type === 'legion') {
      const targetRect = viewportRect(target)
      for (const id of props.supportIds ?? []) {
        const card = cardElement(id)
        if (!(card instanceof HTMLElement)) continue
        const line = attackConnectionGeometry(viewportRect(card), targetRect, viewport.width)
        if (line) supports.push({ id, path: line.path })
      }
    }
    presentation.value = {
      ...geometry,
      supports,
      key,
      intro: introKey === key,
      resolving: !['AttackerAttackTiming', 'DefenderAttackTiming', 'DefenseChoice'].includes(pending.stage),
      sourceColor: attackConnectionSourceColor(pending.attackerPlayer, props.viewerPlayerIndex),
      canvasWidth: viewport.width,
      canvasHeight: viewport.height,
      occluder: combatInformationOccluder(),
    }
  })
}

function update() {
  const claim = claimAttackConnection(claimState, {
    matchId: props.matchId,
    revision: props.revision,
    synchronizing: props.synchronizing,
    events: props.events,
    pending: props.pendingDefense,
  })
  if (claim.kind === 'none') {
    cancelAnimationFrame(frame)
    if (introTimer) clearTimeout(introTimer)
    introTimer = null
    introKey = null
    presentation.value = null
    return
  }
  const pending = props.pendingDefense!
  const targetKey = pending.target.type === 'master' ? 'master' : pending.target.instanceId
  const key = claim.kind === 'intro'
    ? `${props.matchId}:${claim.sequence}`
    : presentation.value?.key ?? `${props.matchId}:baseline:${pending.attackerInstanceId}:${targetKey}`
  void nextTick().then(() => measure(key, claim.kind === 'intro'))
}

// Measure painted edges, including a quarter-turn on a rested legion.
function cardSettled(event: TransitionEvent) {
  if (!presentation.value || event.propertyName !== 'transform') return
  if (event.target instanceof HTMLElement && event.target.matches('[data-card-instance-id]')) refreshGeometry()
}

function refreshGeometry() {
  if (!presentation.value) return
  measure(presentation.value.key, false)
}

// The layout can settle one frame after the viewport changes. Re-anchor without replaying the declaration.
watch([() => props.boardScale, () => props.supportIds?.slice()], refreshGeometry, { flush: 'post' })
watch(() => [
  props.matchId,
  props.revision,
  props.synchronizing,
  props.events.map(event => event.sequence).join(','),
  props.pendingDefense?.attackerInstanceId,
  props.pendingDefense?.target.type,
  props.pendingDefense?.target.instanceId,
  props.pendingDefense?.stage,
] as const, update, { flush: 'post', immediate: true })

onMounted(() => {
  document.addEventListener('transitionend', cardSettled)
  window.addEventListener('resize', refreshGeometry)
  window.addEventListener('l12-viewport-change', refreshGeometry)
})
onBeforeUnmount(() => {
  cancelAnimationFrame(frame)
  if (introTimer) clearTimeout(introTimer)
  document.removeEventListener('transitionend', cardSettled)
  window.removeEventListener('resize', refreshGeometry)
  window.removeEventListener('l12-viewport-change', refreshGeometry)
})
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()">
    <svg v-if="presentation" :key="presentation.key" class="attack-connection-layer"
      :class="{ 'defense-choice': defenseChoice, 'is-intro': presentation.intro, 'is-resolving': presentation.resolving, 'is-paused': paused }"
      data-ui-contract="authoritative-attack-connection" :data-attack-presentation-key="presentation.key"
      aria-hidden="true">
      <defs>
        <linearGradient :id="gradientId" gradientUnits="userSpaceOnUse"
          :x1="presentation.startX" :y1="presentation.startY" :x2="presentation.endX" :y2="presentation.endY">
          <stop offset="0" :stop-color="presentation.sourceColor" />
          <stop offset=".58" :stop-color="defenseChoice ? '#ff9384' : '#f9e9bb'" />
          <stop offset="1" :stop-color="defenseChoice ? '#ff7068' : '#f2bd68'" />
        </linearGradient>
        <marker :id="markerId" viewBox="0 0 8 8" refX="8" refY="4" markerWidth="4" markerHeight="4" orient="auto">
          <path d="M 0 0 L 8 4 L 0 8 L 2.6 4 z" :fill="defenseChoice ? '#ff7068' : '#f2bd68'" />
        </marker>
        <marker :id="supportMarkerId" viewBox="0 0 8 8" refX="8" refY="4" markerWidth="3.5" markerHeight="3.5" orient="auto">
          <path d="M 0 0 L 8 4 L 0 8 L 2.6 4 z" fill="#73fff1" />
        </marker>
        <mask :id="occlusionMaskId" maskUnits="userSpaceOnUse" x="0" y="0"
          :width="presentation.canvasWidth" :height="presentation.canvasHeight">
          <rect x="0" y="0" :width="presentation.canvasWidth" :height="presentation.canvasHeight" fill="white" />
          <rect v-if="presentation.occluder" class="attack-connection-occluder"
            :x="presentation.occluder.x" :y="presentation.occluder.y"
            :width="presentation.occluder.width" :height="presentation.occluder.height" fill="black" />
        </mask>
      </defs>
      <path class="attack-connection-glow" :d="presentation.path" pathLength="1"
        :stroke="`url(#${gradientId})`" :mask="`url(#${occlusionMaskId})`" />
      <path class="attack-connection-core" :d="presentation.path" pathLength="1"
        :stroke="`url(#${gradientId})`" :marker-end="`url(#${markerId})`" :mask="`url(#${occlusionMaskId})`" />
      <path v-for="line in presentation.supports" :key="line.id" class="support-connection"
        :d="line.path" :marker-end="`url(#${supportMarkerId})`" :mask="`url(#${occlusionMaskId})`" />
      <circle class="attack-connection-source" :cx="presentation.startX" :cy="presentation.startY" r="3"
        :style="{ color: presentation.sourceColor }" />
      <circle class="attack-connection-target" :cx="presentation.endX" :cy="presentation.endY" r="2" />
      <circle v-if="presentation.intro" class="attack-connection-orb" r="4" :mask="`url(#${occlusionMaskId})`">
        <animateMotion :path="presentation.path" dur="260ms" fill="freeze" />
      </circle>
    </svg>
  </Teleport>
</template>

<style scoped>
.attack-connection-layer{position:fixed;z-index:700;inset:0;width:var(--l12-viewport-width,100vw);height:var(--l12-viewport-height,100vh);overflow:visible;pointer-events:none!important;opacity:1;transition:opacity .18s ease}
.attack-connection-core,.attack-connection-glow{fill:none;stroke-linecap:round;stroke-linejoin:round;stroke-dasharray:1;stroke-dashoffset:0;vector-effect:non-scaling-stroke}
.attack-connection-core{stroke-width:4;opacity:.4}
.attack-connection-layer.defense-choice .attack-connection-core{opacity:.9}
.attack-connection-glow{stroke-width:12;opacity:.07;filter:blur(2px)}
.attack-connection-source{fill:#0b171bea;stroke:currentColor;stroke-width:2;filter:drop-shadow(0 0 3px currentColor);transform-box:fill-box;transform-origin:center}
.attack-connection-target{fill:#f3c772;filter:drop-shadow(0 0 3px #f3bc6180);transform-box:fill-box;transform-origin:center}
.attack-connection-orb{fill:#fff4d0;filter:drop-shadow(0 0 5px #f2bd68);opacity:0;animation:l12-attack-orb .34s linear forwards}
.attack-connection-layer.is-intro .attack-connection-core{animation:l12-attack-connection-draw .46s var(--l12-ease-standard) both}
.attack-connection-layer.is-intro .attack-connection-glow{animation:l12-attack-connection-glow .46s ease-out both}
.attack-connection-layer.is-intro .attack-connection-source{animation:l12-attack-source-pulse .38s ease-out both}
.attack-connection-layer.is-intro .attack-connection-target{animation:l12-attack-target-pulse .46s ease-out both}
.attack-connection-layer.is-resolving{opacity:0}
.attack-connection-layer.is-paused *{animation-play-state:paused!important}
.attack-connection-layer.is-paused .attack-connection-orb{visibility:hidden}
@keyframes l12-attack-connection-draw{0%{stroke-dashoffset:1;opacity:0}38%{stroke-dashoffset:0;opacity:.95}100%{stroke-dashoffset:0;opacity:.4}}
@keyframes l12-attack-connection-glow{0%{stroke-dashoffset:1;opacity:0}42%{stroke-dashoffset:0;opacity:.34}100%{stroke-dashoffset:0;opacity:.07}}
@keyframes l12-attack-source-pulse{0%{opacity:0;transform:scale(.45)}42%{opacity:1;transform:scale(1.23)}100%{opacity:1;transform:scale(1)}}
@keyframes l12-attack-target-pulse{0%,30%{opacity:0;transform:scale(.55)}62%{opacity:1;transform:scale(1.28)}100%{opacity:1;transform:scale(1)}}
@keyframes l12-attack-orb{0%,8%{opacity:0}20%,72%{opacity:1}100%{opacity:0}}
:global(html[data-l12-animation="off"] .attack-connection-layer.is-intro :is(.attack-connection-core,.attack-connection-source,.attack-connection-target)){animation:none}
:global(html[data-l12-animation="off"] .attack-connection-glow),:global(html[data-l12-animation="off"] .attack-connection-orb){display:none}
.support-connection{fill:none;stroke:#73fff1;stroke-width:clamp(2px,.22vw,3.5px);filter:drop-shadow(0 0 3px #1da6a5)}
</style>
