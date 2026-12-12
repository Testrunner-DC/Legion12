<script setup lang="ts">
import type { TournamentPairingPolicy } from '@/l12/platform'
defineProps<{ policy?: TournamentPairingPolicy; creating?: boolean }>()
</script>

<template>
  <aside v-if="creating || policy?.swissPairingVersion === 1" class="pairing-rules">
    <b>瑞士轮配对</b>
    <span>不重复交手。优先安排胜场数相差不超过 1 的对手。无法配齐时逐级放宽到能配齐的最小胜差上限，仍无解则由主办方复核。</span>
    <span v-for="item in policy?.relaxedRounds" :key="item.round">第 {{ item.round }} 轮的胜差上限放宽至 {{ item.winGap }}。</span>
    <b v-if="policy?.closedAfterRound">瑞士阶段已在第 {{ policy.closedAfterRound }} 轮后提前结束。</b>
  </aside>
</template>

<style scoped>
.pairing-rules{display:grid;gap:4px;line-height:1.55;font-size:14px;color:var(--l12-ui-text-soft);padding:12px 0;overflow-wrap:anywhere}
.pairing-rules b{color:var(--l12-ui-text)}
</style>
