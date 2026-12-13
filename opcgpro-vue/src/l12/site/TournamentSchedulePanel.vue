<script setup lang="ts">
import { computed } from 'vue'
import type { Tournament, TournamentScheduleSuggestion } from '@/l12/platform'
import { planDifferences, planOf, scheduleError } from '@/l12/tournamentPlan'
import { validSupplementMinutes } from '@/l12/tournamentSupplement'

const props = defineProps<{
  tournament: Tournament
  draft: { maxPlayers: number; swissRounds: number; supplementMinutes: number }
  suggestion: TournamentScheduleSuggestion | null
  busy: boolean
  notice?: string
}>()
const reason = defineModel<string>('reason', { required: true })
defineEmits<{ save: [] }>()
const ready = computed(() => !props.tournament.supplement || props.tournament.supplement.state === 'ready')
const swiss = computed(() => ['swiss', 'swiss-cut'].includes(props.tournament.format))
const automated = computed(() => props.tournament.operationMode === 'automated')
const validMinutes = computed(() => !ready.value || validSupplementMinutes(props.draft.supplementMinutes, props.tournament.operationMode))
const scheduleIssue = computed(() => scheduleError({ ...props.tournament, ...props.draft }))
const changes = computed(() => {
  if (!validMinutes.value || scheduleIssue.value) return []
  const before = planOf(props.tournament)
  return planDifferences(before, { ...before, ...props.draft })
})
</script>

<template>
  <section class="schedule-panel" data-tournament-schedule>
    <header>
      <h2>赛前调整</h2>
      <p v-if="swiss">瑞士轮数按已签到并锁定牌库的选手计算，实际人数以开赛检查为准。</p>
    </header>
    <div class="draft-fields">
      <label v-if="ready">人数上限<input v-model.number="draft.maxPlayers" type="number" min="2" max="256"></label>
      <label v-if="swiss">瑞士轮数<input v-model.number="draft.swissRounds" type="number" min="1" max="20"></label>
      <label v-if="ready">补录时长（分钟）<input v-model.number="draft.supplementMinutes" type="number" :min="automated ? 1 : 0" max="60" step="1" required :aria-invalid="!validMinutes"></label>
    </div>
    <p v-if="ready" :class="{ invalid: !validMinutes }">{{ automated ? '自动补录可设 1 至 60 分钟。' : '补录可设 1 至 60 分钟，填 0 表示由主办者手动结束。' }}</p>
    <div v-if="suggestion && suggestion.tournamentVersion === tournament.version" class="attendance-summary">
      <p>已签到 {{ suggestion.eligiblePlayers }} 人 · 已退赛 {{ suggestion.droppedPlayers }}</p>
      <p v-if="suggestion.suggestedSwissRounds">建议 {{ suggestion.suggestedSwissRounds }} 轮 · 理论上限 {{ suggestion.maxSwissRounds }} 轮
        <button type="button" @click="draft.swissRounds = suggestion.suggestedSwissRounds">采纳</button></p>
      <p v-else>预计出席不足 2 人，暂不建议轮数。</p>
      <p v-for="issue in [...suggestion.blockers, ...suggestion.warnings]" :key="issue">{{ issue }}</p>
    </div>
    <p v-if="scheduleIssue" class="invalid" role="alert">{{ scheduleIssue }}</p>
    <div v-else-if="changes.length" class="draft-changes" role="status">
      <strong>待保存的调整</strong>
      <span v-for="change in changes" :key="change">{{ change }}</span>
    </div>
    <div class="draft-actions">
      <input v-model="reason" aria-label="赛前调整理由" placeholder="调整理由（必填）" maxlength="200">
      <button type="button" :disabled="!reason.trim() || !validMinutes || !!scheduleIssue || busy" @click="$emit('save')">保存赛前调整</button>
    </div>
    <p v-if="notice" role="status">{{ notice }}</p>
  </section>
</template>

<style scoped>
.schedule-panel{display:grid;gap:12px;min-width:0;padding:16px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-md);background:var(--l12-ui-panel);color:var(--l12-ui-text)}
.schedule-panel h2{margin:0;font-size:18px}.schedule-panel p{margin:4px 0 0;color:var(--l12-ui-text-soft);line-height:1.55;overflow-wrap:anywhere}
.schedule-panel .draft-changes{display:grid;gap:4px;padding:10px 12px;border-left:3px solid var(--l12-ui-accent);background:var(--l12-ui-control);color:var(--l12-ui-accent);overflow-wrap:anywhere}
.schedule-panel .invalid{color:#ffb8b8}.draft-fields,.draft-actions{display:flex;flex-wrap:wrap;gap:12px}
.draft-fields label,.draft-actions input{display:grid;flex:1 1 165px;gap:6px;min-width:0;font-size:14px}
.schedule-panel input,.schedule-panel button{box-sizing:border-box;min-width:0;min-height:44px;padding:8px 12px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-sm);background:var(--l12-ui-control);color:var(--l12-ui-text);font:inherit}
.schedule-panel button{color:var(--l12-ui-accent);font-weight:700;cursor:pointer}.schedule-panel button:disabled{opacity:.55;cursor:not-allowed}
@media(max-width:700px){.draft-fields label,.draft-actions>*{flex-basis:100%;width:100%}}
</style>
