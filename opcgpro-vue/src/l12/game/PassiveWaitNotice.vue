<script setup lang="ts">
import { computed } from 'vue'
import type { GameState } from '../types'
import { opposingSeat, sideOf } from '../variantAccess'
import { canShowCardFace } from './battlefieldTargetPresentation'
import { usePassiveWaitClock } from './board/passiveWaitClock'
import { publicResponseTiming } from './board/responseDecision'

const props = defineProps<{
  game: GameState
  title: string
  defense: boolean
}>()

// The waiting projection has no source ID. Only label an opposing response
// window when the top effect still has an exact, face-up battlefield source.
const source = computed(() => {
  if (props.defense) return { name: '进攻结算' }
  const { waitingPrompt: waiting, effectStack, players } = props.game
  if (waiting?.kind !== 'response' || !players[waiting.playerIndex]) return
  const top = effectStack?.at(-1)
  if (!top?.stackItemId || top.negated || !top.sourceInstanceId || !top.sourceCardId
    || !players[top.controller] || sideOf(props.game, top.controller) === sideOf(props.game, waiting.playerIndex)) return
  const face = players[top.controller].field.flat().find(c => c && !c.hidden
    && c.instanceId === top.sourceInstanceId && c.cardId === top.sourceCardId && canShowCardFace(c))
  const timing = publicResponseTiming(top.trigger)
  if (face?.name && timing) return { name: face.name, timing }
})

const clock = usePassiveWaitClock()
const remaining = computed(() => {
  const { game, defense } = props
  const actor = defense && game.pendingDefense
    ? opposingSeat(game, game.pendingDefense.attackerPlayer)
    : game.waitingPrompt?.playerIndex
  if (actor != null) return clock?.value?.operationFor(actor)
})
</script>

<template>
  <div class="passive-wait-notice">
    <div v-if="source" class="passive-wait-source">
      <span>{{ source.name }}</span><span v-if="source.timing">{{ source.timing }}</span>
    </div>
    <strong class="passive-wait-title">{{ title }}</strong>
    <div class="passive-wait-progress" aria-hidden="true">
      <span/><span/><span/>
      <time v-if="remaining">{{ remaining }}</time>
    </div>
  </div>
</template>

<style scoped>
.passive-wait-notice{box-sizing:border-box;display:grid;gap:8px;padding:14px 16px;border:1px solid #806841;border-top:3px solid #d8b56b;background:linear-gradient(115deg,#25231e,#111617 78%);text-align:left;color:#f6f1df;line-height:1.25}
.passive-wait-source{display:flex;min-width:0;white-space:pre;color:#e4c588;font-size:19px}
.passive-wait-source span:first-child{overflow:hidden;text-overflow:ellipsis}
.passive-wait-source span+span::before{content:" · "}
.passive-wait-title{font-size:25px;white-space:normal;overflow-wrap:anywhere}
.passive-wait-progress{display:flex;align-items:center;gap:8px;min-height:14px;padding:8px 1px 0;border-top:1px solid #554b37;color:#e4c588}
.passive-wait-progress time{margin-left:auto;font-size:20px;font-weight:700;font-variant-numeric:tabular-nums;line-height:1}
.passive-wait-progress span{width:6px;height:6px;transform:rotate(45deg);background:currentColor}
@media (prefers-reduced-motion:no-preference){
  :global(html:not([data-l12-animation="off"]) .passive-wait-progress span){animation:waitPulse 1.8s ease-in-out infinite}
  :global(html:not([data-l12-animation="off"]) .passive-wait-progress span:nth-child(2)){animation-delay:.2s}
  :global(html:not([data-l12-animation="off"]) .passive-wait-progress span:nth-child(3)){animation-delay:.4s}
}
@keyframes waitPulse{0%,100%{opacity:.38}50%{opacity:1}}
</style>
<style scoped src="./PassiveWaitNotice.mobile.css"></style>
