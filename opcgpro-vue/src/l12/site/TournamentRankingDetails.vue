<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { compareRankings, directReason, displayName, metrics, officialBasis, unavailable,
  type Comparison, type Standing } from '@/l12/tournamentRanking'

const props = defineProps<{ standings: Standing[]; code: string; anonymous?: boolean }>()
const open = ref(false)
const ranks = ref<number[]>([])
const retry = ref(0)
const detail = ref<Comparison>()
const busy = ref(false)
const failed = ref(false)
const selected = computed(() => ranks.value.map(n => props.standings.find(s => s.rank === n)))
watch(() => [props.code, props.standings, props.anonymous], () => {
  ranks.value = props.standings.slice(0, 2).map(s => s.rank)
  open.value = false
}, { immediate: true })

watch([open, selected, retry], async (_, __, onCleanup) => {
  detail.value = undefined
  failed.value = false
  busy.value = false
  const [a, b] = selected.value
  if (!open.value || !a || !b || a.rank === b.rank) return
  const controller = new AbortController()
  onCleanup(() => controller.abort())
  busy.value = true
  try {
    const data = await compareRankings(props.code, !!props.anonymous, a.rank < b.rank ? a : b,
      a.rank < b.rank ? b : a, controller.signal)
    if (!controller.signal.aborted) detail.value = data
  } catch {
    if (!controller.signal.aborted) failed.value = true
  } finally {
    if (!controller.signal.aborted) busy.value = false
  }
})

const trial = computed(() => {
  if (!detail.value) return
  const { first, second, trial: t } = detail.value
  if (t.basis in unavailable) return unavailable[t.basis as keyof typeof unavailable]
  const reason = metrics.find(([key]) => key === t.basis)?.[1]
  const winner = [first, second].find(player => player.rank === t.higherRank)
  if (!winner || !reason) return '暂时无法区分。'
  return `按${reason}，${winner.name} 在前。`
})

function value(which: 'first' | 'second', key: typeof metrics[number][0]) {
  const data = detail.value!
  const t = data.trial
  const stats = t[which]
  if (!stats) return '待核实'
  switch (key) {
    case 'wins': return data[which].wins
    case 'opponent-rate': return stats.opponentRate
    case 'second-rate': return stats.opponentsOpponentRate
    case 'loss-squares': return stats.lossSquares
    case 'direct': return t.basis === key ? (t.higherRank === data[which].rank ? '胜' : '负') : '跳过'
    case 'draw-order':
      if (t.basis === key) return t.higherRank === data[which].rank ? '在前' : '在后'
      return t.higherRank ? '未使用' : '未确定'
  }
}
</script>

<template>
  <section v-if="standings.length >= 2" class="rank-detail" aria-label="排名明细">
    <button class="expand" type="button" :aria-expanded="open" @click="open = !open">
      <span>排名明细</span><span>瑞士第 {{ standings[0].roundNumber }} 轮 · {{ open ? '收起' : '比较两名选手' }}</span>
    </button>
    <div v-if="open" class="contents">
      <div class="selectors">
        <label v-for="index in [0, 1]" :key="index">
          <span>{{ index === 0 ? '选手一' : '选手二' }}</span>
          <select v-model.number="ranks[index]">
            <option v-for="s in standings" :key="s.rank" :value="s.rank" :disabled="s.rank === ranks[1-index]">
              第 {{ s.rank }} 名 · {{ displayName(s) }}
            </option>
          </select>
        </label>
      </div>
      <span v-if="busy" role="status">正在读取排名明细…</span>
      <div v-else-if="failed" role="alert">无法核对最新排名，请刷新赛事或重试。<button type="button" @click="retry++">重试</button></div>
      <template v-else-if="detail">
        <div class="official" aria-live="polite">
          <h3>{{ detail.finalSwiss ? '瑞士最终排名' : '瑞士轮暂列名次' }}</h3>
          <p v-if="detail.officialBasis === 'multi' || detail.officialBasis === 'review'">{{ officialBasis[detail.officialBasis] }}</p>
          <p v-else>{{ detail.first.name }} 排在 {{ detail.second.name }} 前，依据为{{ officialBasis[detail.officialBasis] }}。</p>
        </div>
        <div class="pair">
          <div v-for="s in [detail.first, detail.second]" :key="s.rank">
            <strong>第 {{ s.rank }} 名 · {{ s.name }}</strong>
            <span>胜场 {{ s.wins }}<template v-if="s.byes">（含轮空 {{ s.byes }} 次）</template></span><span v-if="!detail.officialRates">对手胜场和 {{ s.opponentScore }}</span>
            <span v-if="!detail.officialRates">对手的对手胜场和 {{ s.opponentsOpponentScore }}</span>
          </div>
        </div>
        <details class="trial" :open="detail.officialRates">
          <summary>{{ detail.officialRates ? '正式排名明细' : '六项试算 · 不影响正式排名和晋级' }}</summary>
          <p>{{ trial }}</p>
          <template v-if="detail.trial.first && detail.trial.second">
            <p>{{ directReason(detail.trial) }}</p>
            <p v-if="detail.trial.basis === 'loss-squares'">把各负场的轮号平方后相加，数值较大者在前。</p>
            <table>
              <thead><tr><th scope="col">{{ detail.officialRates ? '排名指标' : '试算指标' }}</th><th scope="col">{{ detail.first.name }}</th><th scope="col">{{ detail.second.name }}</th></tr></thead>
              <tbody><tr v-for="[key, label] in metrics" :key="key" :class="{ deciding: detail.trial.basis === key }">
                <th scope="row">{{ label }}<small v-if="detail.trial.basis === key">决定项</small></th>
                <td>{{ value('first', key) }}</td><td>{{ value('second', key) }}</td>
              </tr></tbody>
            </table>
            <p class="caption">胜率用分数表示，比较前不舍入。前一项分出高低后，其余数值仅供查看。</p>
          </template>
        </details>
      </template>
    </div>
  </section>
</template>

<style scoped>
.rank-detail{min-width:0;container-type:inline-size;border:1px solid var(--l12-ui-accent-line);background:var(--l12-ui-control);color:var(--l12-ui-text);font-size:14px;line-height:1.6;overflow-wrap:anywhere}
.rank-detail .expand{width:100%;display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:4px 12px;color:var(--l12-ui-accent);background:transparent;border:none;padding:12px 16px;min-height:48px;cursor:pointer;font-size:14px;font-weight:700}
.expand span:first-child{font-size:16px}
.contents{display:grid;gap:14px;padding:4px 16px 16px;min-width:0}
.selectors,.pair{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px}
.selectors label,.pair>div{display:grid;min-width:0;gap:4px;align-content:start}
.selectors label,.pair span,.caption{color:var(--l12-ui-text-soft)}
.rank-detail select{box-sizing:border-box;display:block;width:100%;min-width:0;max-width:100%;min-height:44px;white-space:nowrap;text-overflow:ellipsis;padding:6px 10px;background:var(--l12-ui-control);color:var(--l12-ui-text);border:1px solid var(--l12-ui-line-strong);font:inherit;color-scheme:dark}
.rank-detail :is(button,select,summary):focus-visible{outline:2px solid var(--l12-ui-accent);outline-offset:2px}
.rank-detail h3,.rank-detail p{margin:0;line-height:1.65;font-size:14px}
.official h3,.pair strong{color:var(--l12-ui-accent)}
.pair>div{padding:10px 12px;border:1px solid var(--l12-ui-line)}
.trial{min-width:0;border-top:1px solid var(--l12-ui-line)}
.trial summary{padding:12px 0;cursor:pointer;color:var(--l12-ui-accent);font-weight:700}
.trial table{table-layout:fixed;width:100%;border-collapse:collapse;margin:10px 0;font-variant-numeric:tabular-nums}
.trial th,.trial td{padding:9px 6px;border-bottom:1px solid var(--l12-ui-line);text-align:center;vertical-align:middle;overflow-wrap:anywhere}
.trial th:first-child{width:40%;text-align:left}
.deciding{color:var(--l12-ui-accent);background:rgba(224,194,107,.09);font-weight:800}
.deciding small{display:block;font-size:12px}
@container(max-width:490px){.selectors{grid-template-columns:minmax(0,1fr);gap:6px}.contents{gap:10px;padding:4px 10px 12px}.pair{gap:6px}.pair>div{padding:8px}.trial th,.trial td{padding:8px 3px}}
</style>
