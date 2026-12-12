<script setup lang="ts">
import { computed } from 'vue'
import type { TournamentFinish } from '@/l12/platform'
import { finishExit, finishPlace, swissPlace } from './tournamentResults'

const props = defineProps<{
  participants: ReadonlyArray<{ name?: string; username?: string; finish?: TournamentFinish | null }>
}>()

// Group by confirmed result. The order within one elimination stage does not award extra places.
function group(f: TournamentFinish) {
  if (f.finalRank) return f.finalRank
  if (f.stage === 'pending' && f.round) return 3
  if (f.stage === 'eliminated') return f.fieldSize || 500
  return 1000
}
const rows = computed(() => props.participants.flatMap((p, index) => p.finish
  ? [{ index, name: p.username || p.name || '未命名玩家', finish: p.finish }] : [])
  .sort((a, b) => group(a.finish) - group(b.finish)
    || (a.finish.swissRank ?? Infinity) - (b.finish.swissRank ?? Infinity)))
</script>

<template>
  <section v-if="rows.length" class="tournament-results" aria-label="赛事成绩">
    <h3>赛事成绩</h3>
    <ul>
      <li v-for="{ index, name, finish } in rows" :key="index" :class="{ champion: finish.stage === 'final' && finish.finalRank === 1 }">
        <strong>{{ name }}</strong>
        <span v-if="finish.swissRank" class="swiss">{{ swissPlace(finish) }}</span>
        <span class="outcome"><b v-if="finishPlace(finish)">{{ finishPlace(finish) }}</b><span v-if="finish.exit">{{ finishExit(finish) }}</span></span>
      </li>
    </ul>
  </section>
</template>

<style scoped>
.tournament-results{min-width:0;margin-block:12px 20px;container-type:inline-size}
.tournament-results h3{margin:0 0 10px;font-size:16px}
.tournament-results ul{list-style:none;margin:0;padding:0;border-block:1px solid currentColor;border-color:color-mix(in srgb,currentColor 19%,transparent)}
.tournament-results li{display:grid;grid-template-columns:minmax(0,1fr) auto minmax(32%,auto);align-items:center;gap:6px 18px;padding:12px 14px;line-height:1.55;font-size:14px;overflow-wrap:anywhere}
.tournament-results li+li{border-top:1px solid color-mix(in srgb,currentColor 12%,transparent)}
.champion{background:rgba(207,157,64,.13);box-shadow:inset 3px 0 #c39748}
.swiss{opacity:.86}
.outcome{grid-column:3;display:flex;flex-wrap:wrap;justify-content:flex-end;gap:4px 10px}
@container (max-width:530px){
  .tournament-results li{grid-template-columns:minmax(0,1fr) auto;padding:10px 12px;column-gap:10px}
  .swiss{grid-column:1/-1;grid-row:2}
  .outcome{grid-column:2;grid-row:1;max-width:12em}
}
</style>
