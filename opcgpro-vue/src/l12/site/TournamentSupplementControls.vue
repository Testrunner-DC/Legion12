<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { Tournament } from '@/l12/platform'
import { tournamentEntry, validSupplementMinutes, type SupplementChange } from '@/l12/tournamentSupplement'

const props = defineProps<{ tournament: Tournament; disabled: boolean }>()
const emit = defineEmits<{ change: [input: SupplementChange] }>()
const minutes = ref(0)
const reason = ref('')
const entry = computed(() => tournamentEntry(props.tournament))
watch(() => [props.tournament.id, props.tournament.supplement?.state, props.tournament.supplement?.minutes].join(':'),
  () => { minutes.value = props.tournament.supplement?.minutes ?? 0; reason.value = '' }, { immediate: true })
const canOpen = computed(() => props.tournament.operationMode === 'managed' && entry.value.ready
  && props.tournament.phase === 'pre-check-in' && (props.tournament.supplement?.vacancies ?? 0) > 0)
const canClose = computed(() => props.tournament.operationMode === 'managed' && entry.value.available)
const valid = computed(() => !props.disabled && !!reason.value.trim() && (canClose.value
  || canOpen.value && validSupplementMinutes(minutes.value)))
function submit() {
  if (!valid.value) return
  emit('change', { id: props.tournament.id, version: props.tournament.version, reason: reason.value.trim(),
    minutes: canOpen.value ? minutes.value : undefined })
}
</script>

<template>
  <section v-if="tournament.status === 'registration' && tournament.supplement" class="supplement" aria-label="签到后补录">
    <b>{{ entry.ready ? '签到后补录' : entry.title }}</b>
    <p v-if="entry.open">{{ entry.message }} 补录结束后才能开赛。</p>
    <p v-else-if="entry.ready && tournament.operationMode === 'automated'">签到结束后如有空位，系统将开放 {{ tournament.supplement.minutes }} 分钟补录，满额即止。</p>
    <p v-else-if="canOpen">仍有 {{ tournament.supplement.vacancies }} 名正式选手未签到。开放后未签到者失去席位，不能再签到或补录。满额即止。</p>
    <p v-else-if="entry.ready">{{ tournament.phase === 'pre-check-in' ? '暂无待释放的名额。' : '进入赛前签到后，如有空位可开放补录。' }}</p>
    <p v-else>不能重新开放报名或补录，可继续开赛检查。</p>
    <div v-if="canOpen || canClose" class="supplement-actions">
      <label v-if="canOpen">补录时长（分钟，0 表示手动结束）<input v-model.number="minutes" type="number" min="0" max="60" step="1" required :disabled="disabled"></label>
      <label>补录操作理由（必填）<input v-model.trim="reason" maxlength="200" required :disabled="disabled"></label>
      <button type="button" :disabled="!valid" @click="submit">{{ canOpen ? '结束签到并开放补录' : '结束补录' }}</button>
    </div>
  </section>
</template>

<style scoped>
.supplement{display:grid;gap:10px;min-width:0;padding:16px;border:1px solid var(--l12-ui-accent-line);border-radius:var(--l12-ui-radius-md);background:var(--l12-ui-panel);color:var(--l12-ui-text)}
.supplement p{margin:0;color:var(--l12-ui-text-soft);line-height:1.6}
.supplement-actions{display:flex;flex-wrap:wrap;gap:12px;align-items:end}
.supplement-actions label{display:grid;flex:1 1 220px;gap:6px;min-width:0;font-size:14px}
.supplement-actions input,.supplement-actions button{box-sizing:border-box;min-width:0;min-height:44px;padding:8px 12px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-sm);background:var(--l12-ui-control);color:var(--l12-ui-text);font:inherit}
.supplement-actions button{color:var(--l12-ui-accent);font-weight:700;cursor:pointer}
.supplement-actions button:disabled{opacity:.55;cursor:not-allowed}
@media(max-width:700px){.supplement-actions label,.supplement-actions button{flex-basis:100%;width:100%}}
</style>
