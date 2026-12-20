<script setup lang="ts">
import AnalyticsCard from './AnalyticsCard.vue'
import AnalyticsSort from './AnalyticsSort.vue'
import { rankRows, sortParams } from './analyticsOrder'
import CardChoiceField from '../CardChoiceField.vue'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { adminApi, type AdminMasterAnalyticsReport } from '../platform'
import type { DeckCard } from '../decks'
import { sampledRate } from './cardHandMetrics'
import { asDuration, share, studyQuery, type StudyScope } from './environmentScope'
import AdminDrawer from './AdminDrawer.vue'

type Deck = AdminMasterAnalyticsReport['popularDecks'][number]
type Group = {
  key: string; samples: number; wins: number; known: number; players: number; peak: number
  playerRate?: number | null; timed: number; averageSeconds?: number | null; plays: number
  firstPlayTurn?: number | null; firstPlayRound?: number | null; roundSamples: number; firstSamples: number; firstWins: number; secondSamples: number; secondWins: number
}
type Study = {
  masterId: string; variants: Deck[]; deckCount: number; focus?: string; companion?: string
  all: Group; opponents: Group[]; tiers: Group[]; versions: Group[]; days: Group[]; combinations: Group[]
}
const props = defineProps<{ scope: StudyScope; cards: DeckCard[]; minimum: number }>()
const views = { decks: '构筑体系', tiers: '分层与趋势', pairs: '组合与节奏' }
const ranges = { opponents: '镜像', tiers: '赛前段位', versions: '卡效 · 赛季 · 规则', days: 'UTC 开局日' }
const view = ref<keyof typeof views>()
const range = ref<keyof typeof ranges>('opponents')
const page = ref(1)
const deckOrder = ref('')
const groupOrder = ref('')
function reorder(value:string) {
  deckOrder.value=value
  void load(1)
}
const data = ref<Study>()
const loading = ref(false)
const error = ref('')
const detail = ref<Deck>()
const label = ref('')
const marked = ref(new Map<string, string>())
const candidates = ref(['', ''])
const cardsById = computed(() => new Map(props.cards.map(c => [c.id, c])))
const name = (id: string) => cardsById.value.get(id)?.nameZh || id
const groups = computed(() => {
  const result = new Map<string, { variants: number; samples: number; wins: number }>()
  for (const deck of data.value?.variants || []) {
    const key = marked.value.get(deck.signature) || ''
    const row = result.get(key) || { variants: 0, samples: 0, wins: 0 }
    row.variants++
    row.samples += deck.samples
    row.wins += deck.wins
    result.set(key, row)
  }
  return Array.from(result, ([key, value]) => ({ key, ...value }))
})
const combinations = { AB: '同时携带', A: '仅携带 A', B: '仅携带 B', none: '均未携带' }
const rows = computed(() => {
  const study = data.value
  if (!study) return []
  if (view.value !== 'pairs') return study[range.value]
  if (!study.focus || study.focus !== candidates.value[0] || study.companion !== candidates.value[1]) return []
  return Object.entries(combinations).map(([key, title]) => {
    const row = study.combinations.find(g => g.key === key)
    return row && { ...row, key: title }
  }).filter((g): g is Group => !!g)
})
const groupedRows = computed(()=>view.value!=='pairs' && range.value==='days' ? rows.value :
  rankRows(rows.value,groupOrder.value,{
    n:x=>x.samples, wins:x=>x.wins, win:x=>x.samples>=props.minimum ? x.wins/x.samples : null,
    equal:x=>x.players>=props.minimum ? x.playerRate : null, players:x=>x.players,
    peak:x=>x.known ? x.peak/x.known : null, seconds:x=>x.averageSeconds
  }))
function rate(w: number, n: number) { return sampledRate(n ? w / n : null, n, props.minimum) }
function inspect(deck: Deck) {
  detail.value = deck
  label.value = marked.value.get(deck.signature) || ''
}
function assign() {
  if (!detail.value) return
  if (label.value.trim()) marked.value.set(detail.value.signature, label.value.trim())
  else marked.value.delete(detail.value.signature)
  detail.value = undefined
}
let serial = 0
watch(() => props.scope, () => {
  serial++
  loading.value = false
  data.value = detail.value = undefined
  marked.value.clear()
  candidates.value = ['', '']
  view.value = undefined
  page.value = 1
}, { flush: 'sync' })
onBeforeUnmount(() => { serial++ })
async function load(target = 1, pair = false) {
  if (loading.value) return
  const [focusCard, companion] = pair ? candidates.value : ['', '']
  if (pair && (!focusCard || !companion || focusCard === companion)) return
  const id = ++serial
  loading.value = true
  error.value = ''
  try {
    const result = await adminApi.masterProjection<Study>('study',
      { ...studyQuery(props.scope), focusCard, companion, page: target, ...sortParams(deckOrder.value) })
    if (id !== serial) return
    if (!result.all || result.masterId !== props.scope.masterId
      || (result.focus || '') !== focusCard || (result.companion || '') !== companion)
      throw new Error('观察范围已变化，请重新读取')
    data.value = result
    page.value = target
  } catch (err) {
    if (id !== serial) return
    data.value = undefined
    error.value = err instanceof Error ? err.message : '观察数据读取失败'
  } finally {
    if (id === serial) loading.value = false
  }
}
function switchView(key: keyof typeof views) {
  view.value = view.value === key ? undefined : key
  if (view.value && !data.value && view.value !== 'pairs') void load()
}
</script>

<template>
  <section class="study" aria-label="主宰深度观察">
    <div class="study-bar">
      <h3><AnalyticsCard :id="scope.masterId" :name="name(scope.masterId)"/></h3>
      <button v-for="(item, key) in views" :key="key" :aria-pressed="view === key" @click="switchView(key)">{{ item }}</button>
    </div>
    <template v-if="view">
      <div v-if="view === 'pairs'" class="study-bar">
        <CardChoiceField v-for="i in [0, 1]" :key="i" v-model="candidates[i]" :label="i ? '卡牌 B' : '卡牌 A'"
          :cards="cards" :exclude-id="candidates[1-i]" :disabled="loading" placeholder="请选择"/>
        <button :disabled="loading || !candidates[0] || !candidates[1] || candidates[0] === candidates[1]" @click="load(1, true)">比较携带组合</button>
      </div>
      <div v-if="error" role="alert">{{ error }} <button v-if="view !== 'pairs'" @click="load()">重试</button></div>
      <p v-else-if="loading" role="status">读取当前主宰样本…</p>
      <p v-else-if="data && !data.all.samples">此范围暂无有效参赛方。</p>
      <template v-else-if="data && (view !== 'pairs' || rows.length)">
        <p>{{ data.all.samples }} 份 · {{ data.all.players }} 名已知玩家 · {{ data.all.samples - data.all.known }} 份身份未知 · 少于 {{ minimum }} 份隐藏胜率</p>
        <template v-if="view === 'decks'">
          <p>共 {{ data.deckCount }} 种完整牌表。按分区、卡牌及张数区分变体。体系由设计人员逐份牌表确认，标注仅在本次观察有效。</p>
          <div class="study-bar"><b>本页汇总</b>
            <span v-for="g in groups" :key="g.key">{{ g.key ? '体系 · ' + g.key : '未确认' }} · {{ g.variants }} 种 · {{ g.samples }} 份 · {{ rate(g.wins, g.samples) }}</span>
          </div>
          <AnalyticsSort label="主宰构筑" :model-value="deckOrder" @update:model-value="reorder"
            :options="{'sample-size':'使用量','win-rate':'胜率'}"/>
          <button v-for="(deck,i) in data.variants" :key="deck.signature" class="variant" @click="inspect(deck)">
            <b><AnalyticsCard :id="scope.masterId" :name="name(scope.masterId)"/> · 牌表 {{ (page - 1)*10 + i + 1 }} · {{ marked.get(deck.signature) || '未确认' }}</b>
            <span>{{ deck.cards.length }} 种 · {{ deck.cards.reduce((sum, c) => sum + c.quantity, 0) }} 张</span>
            <span>{{ deck.wins }} 胜 / {{ deck.samples }} 份 · {{ rate(deck.wins,deck.samples) }}</span>
            <span>核对牌表 ›</span>
          </button>
          <div class="study-bar">
            <button :disabled="page <= 1" @click="load(page - 1)">上一页</button>
            <span>{{ page }} / {{ Math.ceil(data.deckCount / 10) }}</span>
            <button :disabled="page*10 >= data.deckCount" @click="load(page + 1)">下一页</button>
          </div>
        </template>
        <template v-else>
          <div v-if="view === 'tiers'" class="study-bar">
            <button v-for="(title, key) in ranges" :key="key" :aria-pressed="range === key" @click="range = key">{{ title }}</button>
          </div>
          <p v-if="view === 'pairs'">A 为 <AnalyticsCard :id="candidates[0]" :name="name(candidates[0])"/>，B 为 <AnalyticsCard :id="candidates[1]" :name="name(candidates[1])"/>。按完整构筑分组，仅列有样本的组。首次打出 A 仅计有精确记录的参赛方，压实后的历史记录只有回合，轮次仅取保留的原始明细。未打出或缺记录均不补零。</p>
          <p v-else-if="range === 'versions'">每行单列卡效、赛季和规则。{{ scope.effectVersion.startsWith('env:') ? '当前仅展示同一已核准平衡环境内的构建。' : '跨版本仅供描述性对照。' }}</p>
          <p v-else-if="range === 'days'">仅列存在样本的日期。缺日不补零，跨版本日期不推断平衡变化。</p>
          <p v-else-if="range === 'tiers'">取该局结算前的段位。定级中与无匹配记录的样本单列。</p>
          <AnalyticsSort v-if="view==='pairs' || range!=='days'" label="样本分组" v-model="groupOrder"
            :options="{n:'样本数',wins:'胜场',win:'原始胜率',equal:'玩家等权胜率',players:'已知玩家',peak:'最高个人占比',seconds:'平均时长'}"/>
          <small class="narrow-note">左右滑动查看其余指标，首列固定。</small>
          <div class="study-table" tabindex="0" role="region" aria-label="观察样本对照">
            <table>
              <thead><tr><th scope="col">分组</th><th>胜 / 份</th><th>原始胜率</th><th>玩家等权</th><th>玩家 / 已知份</th><th>最高个人占比</th><th>先手胜 / 份</th><th>后手胜 / 份</th><th>均时 / 份</th><th v-if="view === 'pairs'">A 首次打出 · 平均轮次 / 份</th><th v-if="view === 'pairs'">平均回合 / 份</th></tr></thead>
              <tbody><tr v-for="row in [data.all, ...groupedRows]" :key="row.key">
                <th scope="row">{{ row.key }}</th><td>{{ row.wins }} / {{ row.samples }}</td>
                <td>{{ rate(row.wins, row.samples) }}</td>
                <td>{{ sampledRate(row.playerRate, row.players, minimum) }}</td>
                <td>{{ row.players }} / {{ row.known }}</td><td>{{ share(row.peak, row.known) }}</td>
                <td>{{ row.firstWins }} / {{ row.firstSamples }}</td><td>{{ row.secondWins }} / {{ row.secondSamples }}</td>
                <td>{{ asDuration(row.averageSeconds) }} / {{ row.timed }}</td>
                <td v-if="view === 'pairs'">{{ row.firstPlayRound?.toFixed(1) ?? '—' }} / {{ row.roundSamples ?? 0 }}</td>
                <td v-if="view === 'pairs'">{{ row.firstPlayTurn?.toFixed(1) ?? '—' }} / {{ row.plays }}</td>
              </tr></tbody>
            </table>
          </div>
          <small>玩家等权按组内各已知玩家胜率的均值计算，至少 {{ minimum }} 人才展示。最高个人占比分母为已知参赛方。均时按参赛方计，镜像可能计两份。构筑、对手与先后手不同，差值不能直接归因于卡牌。</small>
        </template>
      </template>
      <p v-else-if="view === 'pairs'">选择两张不同的卡牌，比较同一主宰、同一筛选范围内的四类构筑。</p>
    </template>
    <AdminDrawer v-if="detail" title="完整构筑与体系确认" @close="detail = undefined">
      <div class="study">
        <b><AnalyticsCard :id="scope.masterId" :name="name(scope.masterId)"/> · {{ detail.samples }} 份</b>
        <label>体系名称<input v-model="label" maxlength="40" placeholder="留空归入未确认" /></label>
        <button @click="assign">{{ label.trim() ? '确认本次归类' : '保留为未确认' }}</button>
        <p v-for="entry in detail.cards" :key="entry.section + entry.cardId">
          {{ entry.section === 'main' ? '主牌' : entry.section }} · <AnalyticsCard :id="entry.cardId" :name="name(entry.cardId)"/> × {{ entry.quantity }} · {{ entry.cardId }}
        </p>
      </div>
    </AdminDrawer>
  </section>
</template>

<style scoped>
.study{display:grid;gap:10px;grid-template-columns:minmax(0,1fr);border:1px solid #3c546a;border-radius:12px;padding:14px;background:#132332;color:#edf3fa;overflow-wrap:anywhere;min-width:0;font-variant-numeric:tabular-nums}
.study h3,.study p{margin:0}
.study p,.study small{font-size:13px;line-height:1.6;color:#bfd0dc}
.study-bar,.variant{display:flex;flex-wrap:wrap;gap:8px 12px;align-items:center}
.study-bar span{font-size:13px;color:#bed6e9}
.study label{display:grid;gap:4px;max-width:100%;min-width:0;font-size:13px}
.study :is(button,select,input){min-width:0;max-width:100%;padding:8px 10px;border:1px solid #50677a;border-radius:7px;color:#e3f0fa;background:#1a3042}
.study option{color:#e3f0fa;background:#1a3042}
.study button{cursor:pointer}
.study button:disabled{opacity:.55;cursor:default}
.study button:hover,.study [aria-pressed="true"]{background:#284c62;border-color:#75c8ef}
.study .variant{justify-content:space-between;text-align:left}
.study .narrow-note{display:none}
@media(max-width:1000px){.study .narrow-note{display:block}}
.study-table{max-height:440px;overflow:auto;isolation:isolate}
.study table{min-width:100%;border-collapse:separate;border-spacing:0;font-size:13px;white-space:nowrap}
.study th,.study td{background:#152937;text-align:right;border-bottom:1px solid #35505f;padding:10px}
.study th:first-child{position:sticky;left:0;text-align:left;white-space:normal;min-width:110px;max-width:180px}
.study thead th{position:sticky;top:0;z-index:1;background:#223e50}
.study thead th:first-child{z-index:2}
</style>
