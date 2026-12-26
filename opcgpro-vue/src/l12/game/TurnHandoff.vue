<script setup lang="ts">
import { computed } from 'vue'
import { deploymentPath } from '../deploymentBase'
import { getFactionPresentation } from '../factionPresentation'

export interface TurnCue {
  player: number
  round: number
  serial?: number
  faction: string
  side: 'mine' | 'opponent' | 'neutral'
  label: string
}

const props = defineProps<{ cue: TurnCue; duration: number }>()
const crest = computed(() => {
  const asset = getFactionPresentation(props.cue.faction).icon
  return asset ? deploymentPath(asset) : undefined
})
</script>

<template>
  <div class="turn-handoff" :class="cue.side" role="status" aria-atomic="true"
    :style="{ '--handoff-ms': duration + 'ms' }">
    <div class="band">
      <img v-if="crest" :src="crest" alt="" draggable="false" />
      <div class="caption">
        <span>第 {{ cue.round }} 回合</span>
        <strong>{{ cue.label }}回合</strong>
      </div>
      <img v-if="crest" :src="crest" alt="" draggable="false" />
    </div>
  </div>
</template>

<style scoped>
/* Anchor to the logical play surface, including rotated and scaled boards.
   Render underneath decision controls and card motion. Never capture input. */
.turn-handoff {
  --light: #91e8e1;
  --shade: #071617f7;
  position: absolute;
  inset: 0;
  z-index: 24;
  display: grid;
  place-items: center;
  container-type: size;
  pointer-events: none;
  user-select: none;
}
.opponent { --light: #ffaca4; --shade: #230f15f7 }
.neutral { --light: #f4d494; --shade: #181510f7 }
.band {
  width: 100%;
  display: flex;
  position: relative;
  align-items: center;
  justify-content: center;
  gap: 6cqw;
  color: var(--light);
  padding: min(2.1cqw, 3.4cqh) 0;
  background: linear-gradient(90deg, transparent, var(--shade) 20% 80%, transparent);
  animation: handoff-band var(--handoff-ms) ease both;
}
.band::before, .band::after {
  content: '';
  position: absolute;
  inset-inline: 4%;
  height: 1px;
  background: linear-gradient(90deg, transparent, currentColor 50%, transparent);
}
.band::before { top: 0 }
.band::after { bottom: 0 }
.band img { width: min(10cqw, 16cqh); aspect-ratio: 1; object-fit: contain; opacity: .5 }
.band img:last-child { transform: scaleX(-1) }
.caption { min-width: 30%; max-width: 54%; text-align: center; line-height: 1.3 }
.caption span {
  display: flex;
  gap: 1.6cqw;
  align-items: center;
  justify-content: center;
  font-size: clamp(12px, 2.5cqw, 30px);
  font-weight: 700;
  letter-spacing: .14em;
}
.caption span::before, .caption span::after {
  content: '';
  width: 8cqw;
  height: 1px;
  background: linear-gradient(90deg, transparent, currentColor);
}
.caption span::after { transform: rotate(180deg) }
.caption strong {
  display: block;
  color: #fffcf2;
  font-size: clamp(20px, min(5.2cqw, 9.4cqh), 68px);
  font-weight: 900;
  letter-spacing: .13em;
  text-indent: .13em;
  text-shadow: 0 1px 18px color-mix(in srgb, var(--light), transparent 65%);
}
.neutral strong {
  font-size: clamp(15px, 3.7cqw, 43px);
  overflow-wrap: anywhere;
  letter-spacing: .03em;
}
@keyframes handoff-band {
  from { opacity: 0; clip-path: inset(0 48%) }
  28%, 74% { opacity: 1; clip-path: inset(0); transform: translateY(0) }
  to { opacity: 0; clip-path: inset(0); transform: translateY(-.75cqh) }
}
@container (height < 360px) {
  .band { width: 76%; gap: 4cqw; padding-block: min(1.5cqw, 2.4cqh) }
  .band img { width: min(8cqw, 14cqh) }
}
:global(html[data-l12-animation="off"] .turn-handoff .band) { animation: none }
</style>
