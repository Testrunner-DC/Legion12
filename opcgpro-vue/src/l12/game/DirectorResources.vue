<script setup lang="ts">
import { computed } from 'vue'
import type { PlayerView } from '../types'
import RoundCardImage from '../RoundCardImage.vue'

const props = defineProps<{ player: PlayerView; compact: boolean; motion: string }>()
const zones = computed(() => props.player.specialZones)
const track = computed(() => zones.value?.canopicTrack ?? [])
const placed = computed(() => track.value.filter(card => card.completed).length)
const trials = computed(() => zones.value?.trials ?? [])
// A trial at 8 is not completed until the player turns it over. Never send its
// unrevealed face, name or order to the programme, even on a privileged feed.
const progress = computed(() => trials.value.find(card => !card.trialCompleted && (card.trialProgress ?? 0) < 8)?.trialProgress
  ?? zones.value?.trialLevel ?? 0)
const completed = computed(() => trials.value.filter(card => card.trialCompleted).length)
</script>

<template>
  <div class="resources" :class="{compact}" :data-motion="motion">
    <div v-if="track.length" class="director-canopic" :class="{full:placed===track.length}">
      <div v-for="card in track" :key="card.cardId" class="orb" :class="{lit:card.completed}"
        role="img" :aria-label="card.name+(card.completed?' 已置入':' 未完成')">
        <RoundCardImage :card-id="card.cardId" :legacy-url="card.imageUrl" />
      </div>
      <strong>{{ placed }}/{{ track.length }}</strong>
    </div>
    <div v-if="player.faction==='otherworld'" class="director-runes" role="img" :aria-label="'符文 '+(zones?.runes ?? 0)">
      <div v-for="i in 3" :key="i" class="orb" :class="{lit:i<=(zones?.runes ?? 0)}">
        <RoundCardImage card-id="S02-06S1" />
      </div>
    </div>
    <div v-if="trials.length" class="director-trials">
      <div class="trial-line">
        <span>试炼</span>
        <strong v-if="completed===trials.length">完成</strong>
        <strong v-else :key="progress">{{ progress }}/8</strong>
      </div>
      <div class="trial-track" :aria-label="'完成试炼 '+completed+'/'+trials.length">
        <i v-for="(trial,i) in trials" :key="i" :class="{done:trial.trialCompleted}"
          :style="{'--progress': trial.trialCompleted ? 1 : (trial.trialProgress ?? (i===completed?progress:0))/8}"></i>
      </div>
    </div>
  </div>
</template>

<style scoped>
.resources {
  display:flex;
  flex-wrap:wrap;
  gap:.35cqw;
  align-items:center;
  justify-content:center;
  font-weight:750;
  font-size:1.04cqw;
  line-height:1.13;
  font-variant-numeric:tabular-nums;
  direction:ltr;
  color:var(--gold);
}
.director-canopic,.director-runes {display:flex;align-items:center;gap:.17cqw}
.orb {box-sizing:border-box;border-radius:50%;width:1.56cqw;height:1.56cqw;border:1px solid #768384;filter:grayscale(1) brightness(.56)}
.lit {border-color:#f3d17c;filter:none;box-shadow:0 0 .45cqw #edbf5954}
.full .lit {box-shadow:0 0 .65cqw #ffc339a6;border-color:#fff7bf}
.director-canopic strong {margin-left:.12cqw}
.compact .director-canopic {display:grid;grid-template-columns:repeat(3,1.49cqw);justify-items:center}
.compact .director-canopic strong {margin:0;font-size:.9cqw}
.compact .orb {width:1.49cqw;height:1.49cqw}
.director-trials {min-width:4.7cqw}
.trial-line,.trial-track {display:flex;align-items:center;justify-content:space-between;gap:.16cqw}
.trial-line span {color:#eee8d4;font-size:.97cqw}
.trial-track {margin-top:.15cqw}
.trial-track i {flex:1;background:#ffffff33;height:.23cqw}
.trial-track i::before {content:"";display:block;background:var(--c);height:100%;transform-origin:left;transform:scaleX(var(--progress))}
.trial-track .done::before {background:var(--gold)}
@media (prefers-reduced-motion:no-preference) {
  .resources:not([data-motion="off"]) .orb {transition:filter var(--slide),border-color var(--slide),box-shadow var(--slide)}
  .resources:not([data-motion="off"]) .lit,.resources:not([data-motion="off"]) strong {animation:illuminate calc(var(--slide)*2.1) ease-out}
  .resources:not([data-motion="off"]) .trial-track i::before {transition:transform var(--slide)}
}
@keyframes illuminate {40%{filter:brightness(1.7);transform:scale(1.09)}}
</style>
