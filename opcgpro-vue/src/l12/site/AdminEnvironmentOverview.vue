<script setup lang="ts">
import AnalyticsCard from './AnalyticsCard.vue'
import AnalyticsSort from './AnalyticsSort.vue'
import { rankRows } from './analyticsOrder'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { adminApi, type AdminMasterAnalyticsReport } from '../platform'
import type { DeckCard } from '../decks'
import AdminDrawer from './AdminDrawer.vue'
import AdminMasterStudy from './AdminMasterStudy.vue'
import { asDuration, change, comparisonBlock, previousWindow, share, studyQuery, type Previous, type StudyScope } from './environmentScope'

const props = defineProps<{ report: AdminMasterAnalyticsReport; scope: StudyScope; minimum: number; cards: DeckCard[] }>()
const emit = defineEmits<{ select: [id: string] }>()
const env = computed(() => props.report.environment)
const names = computed(() => new Map(props.cards.map(card => [card.id, card.nameZh])))
const earlier = computed(() => previousWindow(props.scope))
const previous = ref<Previous>()
const pending = ref(false)
const error = ref('')
const open = ref(false)
const old = computed(() => previous.value?.environment)
const reason = computed(() => previous.value && earlier.value
  ? comparisonBlock(props.report, previous.value, earlier.value.days, props.minimum) : '')
const comparable = computed(() => !!old.value && !reason.value)
const shareOrder = ref('')
const shares = computed(() => {
  const current = new Map(props.report.items.map(row => [row.masterId, row.participantSamples]))
  const before = new Map(previous.value?.shares.map(row => [row.masterId, row.participantSamples]))
  const rows = Array.from(new Set([...current.keys(), ...before.keys()])).map(id => ({
    id, name: names.value.get(id) || id, samples: current.get(id) || 0, prior: before.get(id) || 0,
  })).sort((a, b) => b.samples - a.samples || a.id.localeCompare(b.id))
  return rankRows(rows,shareOrder.value,{
    samples:x=>x.samples, prior:x=>x.prior,
    change:x=>comparable.value && env.value?.samples && old.value?.samples && Math.min(x.samples,x.prior)>=props.minimum
      ? x.samples/env.value.samples-x.prior/old.value.samples : null
  })
})
watch(comparable,()=>{ shareOrder.value='' })
function rate(wins: number, n: number) {
  return n >= props.minimum ? share(wins, n) : n ? '样本不足' : '—'
}
function points(a: number, n: number, b: number, m: number) {
  return comparable.value && Math.min(n, m) >= props.minimum ? change(100*a/n, 100*b/m, ' 个百分点') : ''
}
let request = 0
function clear() {
  request++
  open.value = pending.value = false
  previous.value = undefined
  error.value = ''
}
watch(() => [props.report, props.scope], clear, { flush: 'sync' })
onBeforeUnmount(clear)
async function compare() {
  if (!earlier.value || pending.value) return
  const id = ++request
  pending.value = true
  error.value = ''
  try {
    const { from, to } = earlier.value
    const data = await adminApi.masterProjection<Previous>('previous', { ...studyQuery(props.scope), from, to, masterId: '' })
    if (id !== request) return
    if (!data.environment || !Array.isArray(data.shares)) throw new Error('上期汇总不可用，请稍后重试')
    previous.value = data
  } catch (err) {
    if (id === request) error.value = err instanceof Error ? err.message : '上期读取失败'
  } finally {
    if (id === request) pending.value = false
  }
}
</script>

<template>
  <AdminMasterStudy v-if="scope.masterId" :scope="scope" :cards="cards" :minimum="minimum" :key="JSON.stringify(scope)" />
  <section v-else-if="env" class="environment" aria-label="排位环境总览">
    <div class="env-row">
      <h3>排位环境</h3>
      <span>{{ env.activeDays }} 个开局日 · {{ env.samples }} 份参赛方</span>
      <span v-if="scope.initiative || scope.opponentMasterId">已筛选 {{ scope.initiative === 'first' ? '先手' : scope.initiative === 'second' ? '后手' : '' }} {{ scope.opponentMasterId ? '对阵 ' + (names.get(scope.opponentMasterId) || scope.opponentMasterId) : '' }}</span>
      <button v-if="previous" @click="clear">收起对比</button>
      <button v-else-if="earlier" :disabled="pending" @click="compare">{{ pending ? '读取上期…' : '对比前 ' + earlier.days + ' 日' }}</button>
      <small v-else>选完整 7 日或 30 日并截至昨日可对比</small>
    </div>
    <p v-if="error" role="alert">{{ error }}</p>
    <p v-if="previous && earlier" role="status">上期 {{ earlier.from }} 至 {{ earlier.to }} {{ scope.beijing ? "北京时间" : "UTC" }} <strong v-if="reason"> · {{ reason }}，仅列原值</strong></p>
    <dl class="env-grid">
      <div><dt>有效对局</dt><dd>{{ env.matches.toLocaleString() }}</dd><small v-if="old">上期 {{ old.matches }} 局 {{ comparable ? change(env.matches, old.matches, ' 局') : '' }}</small></div>
      <div><dt>已知玩家</dt><dd>{{ env.distinctPlayers.toLocaleString() }}</dd><small>{{ env.samples - env.knownPlayerSamples }} 份身份未知</small><small v-if="old">上期 {{ old.distinctPlayers }} 人 {{ comparable ? change(env.distinctPlayers, old.distinctPlayers, ' 人') : '' }}</small></div>
      <div><dt>每局平均时长</dt><dd>{{ asDuration(env.averageSeconds) }}</dd><small>{{ env.timedMatches }} 局有时长</small><small v-if="old">上期 {{ asDuration(old.averageSeconds) }} {{ comparable && env.averageSeconds != null && old.averageSeconds != null ? change(env.averageSeconds, old.averageSeconds, ' 秒') : '' }}</small></div>
      <div v-for="side in (['first', 'second'] as const)" :key="side">
        <dt>{{ side === 'first' ? '先手' : '后手' }}胜率</dt>
        <dd>{{ rate(env[`${side}Wins`], env[`${side}Samples`]) }}</dd>
        <small>{{ env[`${side}Wins`] }} 胜 / {{ env[`${side}Samples`] }} 份</small>
        <small v-if="old">上期 {{ rate(old[`${side}Wins`], old[`${side}Samples`]) }} · {{ old[`${side}Wins`] }}/{{ old[`${side}Samples`] }} {{ points(env[`${side}Wins`], env[`${side}Samples`], old[`${side}Wins`], old[`${side}Samples`]) }}</small>
      </div>
    </dl>
    <div class="env-row">
      <strong v-if="report.outcomes">未纳入 {{ report.outcomes.visible - report.outcomes.selected }} 局</strong>
      <span>先后手未知 {{ env.samples - env.firstSamples - env.secondSamples }} 份 · 主宰未知 {{ env.samples - env.identifiedMasters }} 份</span>
      <button v-if="shares.length" @click="open = true">环境份额与口径</button>
    </div>
    <AdminDrawer v-if="open" title="主宰环境份额" @close="open = false">
      <div class="env-shares">
        <p>按{{ scope.beijing ? "北京" : " UTC " }}开局日，仅限有效排位。镜像算 1 局、2 份，每局只计一次时长。份额分母为全部有效参赛方。赛事参与在全局数据中单列。</p>
        <p>当前 {{ env.samples }} 份<span v-if="old"> · 上期 {{ old.samples }} 份</span>。单项任一期不足 {{ minimum }} 份时隐藏变化。</p>
        <strong v-if="reason">{{ reason }}</strong>
        <AnalyticsSort label="环境份额" v-model="shareOrder" :options="{samples:'使用份数',...(old?{prior:'上期份数'}:{}),...(comparable?{change:'份额变化'}:{})}"/>
        <button v-for="row in shares" :key="row.id" :disabled="!row.samples" @click="emit('select', row.id)">
          <b><AnalyticsCard :id="row.id" :name="row.name"/></b><span>{{ share(row.samples, env.samples) }} · {{ row.samples }} 份</span>
          <small v-if="old">上期 {{ share(row.prior, old.samples) }} · {{ row.prior }} 份 {{ Math.min(row.samples, row.prior) >= minimum ? points(row.samples, env.samples, row.prior, old.samples) : '' }}</small>
        </button>
      </div>
    </AdminDrawer>
  </section>
  <p v-else role="status">尚无可核对的环境汇总</p>
</template>

<style scoped>
.environment,.env-shares{display:grid;gap:12px;min-width:0;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
.environment{padding:16px;border:1px solid #395268;border-radius:12px;background:#122333;color:#eef5fc}
.environment :is(h3,dl,p,dd){margin:0}
.env-row{display:flex;gap:8px 14px;align-items:center;flex-wrap:wrap}
.env-row h3{font-size:17px}
.env-row span,.environment small,.env-shares small{color:#bcd0e1;font-size:13px;line-height:1.55}
.env-row button,.env-shares button{border:1px solid #527690;color:#d9edfa;background:#193449;border-radius:7px;padding:7px 12px;cursor:pointer}
.env-row button{margin-inline-start:auto}
.env-grid{display:grid;gap:12px;grid-template-columns:repeat(auto-fit,minmax(min(130px,100%),1fr))}
.env-grid dt{color:#bcd0e1;font-size:13px}
.env-grid dd{font-size:clamp(17px,2vw,22px);font-weight:700;margin:4px 0}
.environment small{display:block}
.environment strong{color:#f6d69b;font-size:13px}
.env-shares button{display:flex;justify-content:space-between;gap:6px;flex-wrap:wrap;align-items:center;text-align:left}
.env-shares small{flex-basis:100%}
.env-shares button:disabled{cursor:default;background:#1c2a36}
</style>
