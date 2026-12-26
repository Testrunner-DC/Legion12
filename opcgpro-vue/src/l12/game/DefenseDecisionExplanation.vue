<script setup lang="ts">
import { computed } from 'vue'
import type { GameState, PlayerView } from '../types'

const props = defineProps<{
  game: GameState; me: PlayerView; defenseIds: string[]; supportIds: string[]; defenseTargetType: string | null; canSupport?: boolean
}>()
const selectedBlockers = computed(() => (props.me.hand ?? []).filter(card => props.defenseIds.includes(card.instanceId)))
const selectedBlockTroops = computed(() => selectedBlockers.value.reduce((total, card) => total + card.troops, 0))
const selectedSupporters = computed(() => props.me.field[1].filter(card => card && props.supportIds.includes(card.instanceId)))
const selectedSupportTroops = computed(() => selectedSupporters.value.reduce((total, card) => total + (card?.troops ?? 0), 0))
const targetTroops = computed(() => props.me.field.flat().find(card => card?.instanceId === props.game.pendingDefense?.target.instanceId)?.troops ?? 0)
const attackValue = computed(() => props.game.pendingDefense?.attackValue ?? 0)
const attackValueLabel = computed(() => attackValue.value > 0 ? String(attackValue.value) : '待服务器确认')
const isSupport = computed(() => props.defenseTargetType === 'legion')
const selectedCount = computed(() => isSupport.value ? selectedSupporters.value.length : selectedBlockers.value.length)
const troops = computed(() => isSupport.value ? targetTroops.value + selectedSupportTroops.value : selectedBlockTroops.value)
const sacrifice = computed(() => selectedCount.value === 1
  ? selectedSupporters.value[0]?.name : `所选 ${selectedCount.value} 个军团`)
</script>

<template>
  <div class="defense-decision-explanation">
    <div class="defense-explanation guard-tally" aria-live="polite" aria-atomic="true">
      <strong>{{ isSupport ? '支援' : '选择抵挡手牌' }}</strong>
      <span>进攻值<b>{{ attackValueLabel }}</b></span>
      <span>{{ isSupport ? '合计兵力' : '抵挡兵力' }}<b>{{ troops }}</b></span>
      <small v-if="isSupport && !canSupport">没有可支援的军团</small>
      <small v-else-if="isSupport && !selectedCount">选择后排军团<template v-if="attackValue > troops"> · 还差 {{ attackValue - troops }}</template></small>
      <small v-else-if="isSupport && attackValue > troops">已选 {{ selectedCount }} 个 · 还差 {{ attackValue - troops }}</small>
      <small v-else-if="isSupport" class="sacrifice">{{ sacrifice }}将阵亡</small>
      <small v-else>已选 {{ selectedCount }} 张<template v-if="attackValue > troops"> · 还差 {{ attackValue - troops }}</template></small>
    </div>
    <p v-if="game.pendingDefense?.richardDefenseTaxActive" class="defense-extra-cost">另弃1张手牌</p>
  </div>
</template>

<style scoped>
.defense-decision-explanation{display:grid;gap:6px;max-width:100%}
.defense-decision-explanation p{margin:0;max-width:100%;overflow-wrap:anywhere;font-size:var(--l12-board-copy,13px);line-height:1.4}
.defense-explanation{color:#f5e7c5;font-weight:800}
.defense-extra-cost{color:#f4c983}
.guard-tally {display:grid;gap:.45em;line-height:1.35;font-size:var(--l12-board-copy,14px);font-variant-numeric:tabular-nums}
.guard-tally strong {font-size:1.42em;color:#f7f2e9;margin:.12em 0}
.guard-tally span {display:flex;justify-content:space-between;align-items:baseline;gap:4px;font-weight:500;color:#d5e0e3}
.guard-tally b {font-size:1.45em;color:#ffda95;font-weight:800}
.guard-tally span+span b {color:#79d9db}
.guard-tally small {color:#c1cdcd;font-size:1em;font-weight:500}
.guard-tally .sacrifice {color:#ffda95;overflow-wrap:anywhere;text-wrap:balance}
</style>
