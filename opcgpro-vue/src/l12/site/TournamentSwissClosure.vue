<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { platformState, tournamentApi, type SwissClosurePreview, type Tournament } from '@/l12/platform'

const props = defineProps<{ tournament: Tournament; disabled?: boolean }>()
const emit = defineEmits<{ updated: [result: Tournament] }>()
const route = useRoute()
const reason = ref('')
const busy = ref(false)
const notice = ref('')
const preview = ref<SwissClosurePreview | null>(null)
const applicable = computed(() => {
  const t = props.tournament, last = t.rounds?.at(-1)
  return t.status === 'running' && t.pairingPolicy?.swissPairingVersion === 1 && !t.pairingPolicy.closedAfterRound
    && last?.stage === 'swiss' && last.status === 'completed' && last.number < t.swissRounds
})
const hasOpenCase = computed(() => props.tournament.judgeCases.some(c => !['closed', 'rejected'].includes(c.status)))
let epoch = 0
function reset() {
  ++epoch
  reason.value = ''
  preview.value = null
  notice.value = ''
  busy.value = false
}
watch([() => props.tournament.id, () => props.tournament.version, () => platformState.token,
  () => platformState.account?.id, () => platformState.account?.permissionVersion, () => route.fullPath], reset, { flush: 'sync' })
onBeforeUnmount(reset)
async function submit(confirm: boolean) {
  const text = reason.value.trim(), snapshot = preview.value, { id, version } = props.tournament
  if (!applicable.value || hasOpenCase.value || !text || busy.value || props.disabled
    || (confirm && (!snapshot || snapshot.version !== version))) return
  const request = ++epoch
  busy.value = true
  notice.value = ''
  try {
    if (confirm && snapshot) {
      const result = await tournamentApi.closeSwiss(id, version, text, snapshot.proof)
      if (request !== epoch) return
      reset()
      emit('updated', result)
    } else {
      const result = await tournamentApi.previewSwissClosure(id, version, text)
      if (request === epoch && result.version === version) preview.value = result
    }
  } catch (error) {
    if (request !== epoch) return
    preview.value = null
    notice.value = error instanceof Error ? error.message : '请刷新赛事后重新复核'
  } finally {
    if (request === epoch) busy.value = false
  }
}
</script>

<template>
  <details v-if="applicable" class="swiss-closure" @toggle="!($event.target as HTMLDetailsElement).open && reset()">
    <summary>无法生成下一轮？复核瑞士阶段</summary>
    <p v-if="hasOpenCase">请先处理尚未关闭的裁判事项。</p>
    <div v-else class="review">
      <span>请先重试生成下一轮。服务器仅在确认无法避免重复交手时允许提前结束。</span>
      <label>提前结束理由
        <input v-model="reason" maxlength="200" :disabled="!!preview || busy" placeholder="填写已核实的原因">
      </label>
      <button v-if="!preview" type="button" :disabled="!reason.trim() || busy || disabled" @click="submit(false)">重新配对检查并预览</button>
      <template v-else>
        <b>已完成 {{ preview.completedRounds }} 轮，原计划 {{ preview.plannedRounds }} 轮</b>
        <span v-if="preview.cutSize">下列 {{ preview.cutSize }} 人将按原名额晋级淘汰赛，冠军由淘汰赛决定。</span>
        <span v-else>将按最后一轮确认的排名结束赛事并归档。</span>
        <ol>
          <li v-for="row in preview.standings" :key="row.accountId">第 {{ row.rank }} 名 · {{ row.username }} · {{ row.wins }} 胜 {{ row.draws }} 平 {{ row.losses }} 负</li>
        </ol>
        <span>确认后不能继续瑞士轮，理由将记入审计。</span>
        <div class="confirm-actions">
          <button type="button" :disabled="busy" @click="reset">取消</button>
          <button type="button" :disabled="busy || disabled" @click="submit(true)">{{ preview.cutSize ? '确认进入淘汰赛' : '确认结束并归档' }}</button>
        </div>
      </template>
      <p v-if="notice" role="alert">{{ notice }}</p>
    </div>
  </details>
</template>

<style scoped>
.swiss-closure{margin:12px 0;font-size:14px;line-height:1.55;overflow-wrap:anywhere;color:var(--l12-ui-text)}
summary{cursor:pointer;color:var(--l12-ui-accent);padding:10px 0}
.review,.review label{display:grid;gap:8px;min-width:0}
.review input,.review button{font:inherit;color:inherit;min-height:44px;background:var(--l12-ui-panel);padding:8px 12px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-sm)}
.review input{box-sizing:border-box;width:100%}
.review button:disabled{opacity:.55}
.review ol{max-height:15rem;overflow:auto;list-style:none;margin:0;padding:0}
.confirm-actions{display:flex;gap:8px;flex-wrap:wrap}
</style>
