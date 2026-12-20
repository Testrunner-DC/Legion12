<script setup lang="ts">
import AnalyticsCard from './AnalyticsCard.vue'
import AnalyticsSort from './AnalyticsSort.vue'
import { rankRows, sortParams } from './analyticsOrder'
import CardChoiceField from '../CardChoiceField.vue'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import AdminEnvironmentOverview from './AdminEnvironmentOverview.vue'
import AdminDrawer from './AdminDrawer.vue'
import AdminDisasterObservation from './AdminDisasterObservation.vue'
import CardHandScope from './CardHandScope.vue'
import { directionMinimum, queryMinimum, sampledRate, hasHandGroups, handRate, handCoverage, handDifference } from './cardHandMetrics'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import ScopedDisasterAnalytics from './ScopedDisasterAnalytics.vue'
import MasterDisasterStrategyPanel from './MasterDisasterStrategyPanel.vue'
import CardImage from '@/l12/CardImage.vue'
import { loadDeckCatalog, type DeckCard } from '@/l12/decks'
import { masterProfileUrl } from '@/l12/specialAssets'
import { adminApi, adminStudyDate, adminSample, authState, platformState, getEffectiveOperationsPolicy, type AdminMasterAnalyticsReport } from '@/l12/platform'
import DeckSnapshotViewer from './DeckSnapshotViewer.vue'
import MasterMatchupMatrix, { type MasterMatchupMatrixCell, type MasterMatchupMatrixMaster } from './MasterMatchupMatrix.vue'
import AnalyticsVersionScope from './AnalyticsVersionScope.vue'
import AnalyticsOutcomes from './AnalyticsOutcomes.vue'
import StatisticsScope from './StatisticsScope.vue'

const emit = defineEmits<{ notice: [message: string] }>()
const cards = ref<DeckCard[]>([])
const props = defineProps<{ initial?: import('./balanceOverview').BalanceTarget }>()
const report = ref<AdminMasterAnalyticsReport | null>(null)
const selectedMasterId = ref('')
const popularDeck = ref<AdminMasterAnalyticsReport['popularDecks'][number] | null>(null)
const loading = ref(false)
const errorText = ref('')
const minimumSample = ref(1)
const minimum = computed(() => directionMinimum(minimumSample.value))
const masterOrder = ref('')
const deckOrder = ref('')
const cardOrder = ref('')
const appendix = ref<AdminMasterAnalyticsReport['cards']>()
const cardPage = ref(1)
const cardBusy = ref(false)
const cardError = ref('')
let cardRequest = 0
const range = ref<'7d'|'30d'|'season'|'custom'>('30d')
const effectVersion = ref('current')
const opponentMasterId = ref('')
const initiative = ref('')
const excludeOutcomes = ref('')
const currentSeason = ref<{ id: string; name: string } | null>(null)
type MasterAppliedScope = {
  beijing: boolean
  from: string
  to: string
  masterId: string
  range: typeof range.value
  minimumSample: number
  seasonId: string
  seasonName: string
  effectVersion: typeof effectVersion.value
  opponentMasterId: string
  initiative: string
  excludeOutcomes: string
  accountKey: string
}
const appliedScope = ref<MasterAppliedScope | null>(null)
const today = adminStudyDate()
const beijing = props.initial?.scope.beijing === true
function dateText(value: Date) {
  if (beijing) value = new Date(value.getTime() + 8 * 3600000)
  return value.toISOString().slice(0, 10)
}
const from = ref(dateText(new Date(today.getTime() - 29 * 86400000)))
const to = ref(dateText(today))
const cardById = computed(() => new Map(cards.value.map(card => [card.id, card])))
const selected = computed(() => appliedScope.value?.masterId === selectedMasterId.value
  && report.value?.selectedMasterId === selectedMasterId.value
  ? report.value.items.find(item => item.masterId === selectedMasterId.value) : undefined)
const maximumTrend = computed(() => Math.max(1, ...(report.value?.trend.map(item => item.samples) || [1])))
const masterScopeSummary = computed(() => appliedScope.value?.seasonId
  ? `本赛季 · ${appliedScope.value.seasonName || appliedScope.value.seasonId}`
  : appliedScope.value ? `${appliedScope.value.from || '未设置开始日'} 至 ${appliedScope.value.to || '未设置结束日'}${appliedScope.value.to === dateText(new Date()) ? ' · 今日未结束' : ''}` : '')
const masterScopeSample = computed(() => report.value
  ? `${report.value.items.reduce((total, item) => total + item.participantSamples, 0)} 份参赛方样本 · ${appliedScope.value?.effectVersion === 'all' ? '全部已记录卡效版本' : appliedScope.value?.effectVersion === 'current' ? '查询时当前卡效版本' : appliedScope.value?.effectVersion === 'environment' ? '当前平衡环境' : appliedScope.value?.effectVersion.startsWith('env:') ? '平衡环境 ' + appliedScope.value.effectVersion.slice(4) : '指定卡效版本'}` : '')
const masterScopeItems = computed(() => [
  '统计单位为参赛方 × 对局；只计入已结束、胜负明确、卡效版本有效且有精确赛后构筑快照的排位。',
  appliedScope.value?.effectVersion === 'all'
    ? '卡效版本按引擎构建＋卡池标识；全部版本为跨版本描述性观察，主宰总览未按版本分层，不能据此判断平衡变化。'
    : appliedScope.value?.effectVersion.startsWith('env:') || appliedScope.value?.effectVersion === 'environment'
      ? '仅合并已核准属于同一平衡环境的构建，未归组的构建只看自身。'
      : '卡效版本按引擎构建＋卡池标识。仅匹配查询的卡效版本，不合并旧版本事实。',
  '作废／暂扣对局及禁用／删除账号参与的对局不计；日期范围按对局开始时间筛选。',
  `先手与后手各用本组份数。各项胜率需满 ${minimum.value} 份，低样本保留数量且不参与胜率排名。附表只列携带不少于 ${queryMinimum(minimumSample.value)} 份的卡牌。`,
  '无样本或低样本不代表记录丢失；切换版本会改变纳入范围。版本分布按实际开局时间计算。',
])
const pane = ref<'overview' | 'matrix' | 'disaster'>('overview')
const inspected = ref('')
const studyHeading = ref<HTMLElement>()
function enterStudy() {
  dismiss()
  if (!selected.value) { viewPane('overview'); return }
  void nextTick(() => studyHeading.value?.focus())
}
const throughYesterday = ref(!!adminSample.revision)
const initial = props.initial
if (initial) {
  from.value = initial.scope.from
  to.value = initial.scope.to
  range.value = initial.scope.seasonId ? 'season' : 'custom'
  effectVersion.value = initial.scope.effectVersion
  minimumSample.value = initial.scope.minimumSample
  excludeOutcomes.value = initial.scope.excludeOutcomes
  if (initial.view === 'master') selectedMasterId.value = inspected.value = initial.id || ''
  if (initial.view === 'matrix') {
    pane.value = 'matrix'
    opponentMasterId.value = initial.opponent || ''
  }
  if (initial.view === 'disaster') pane.value = 'disaster'
}
const overview = computed(() => {
  const opponents = new Map<string, { samples: number; wins: number }>()
  for (const cell of report.value?.matchups || []) {
    if (!cell.opponentMasterId || cell.opponentMasterId === cell.masterId) continue
    const group = opponents.get(cell.masterId) || { samples: 0, wins: 0 }
    group.samples += cell.samples
    group.wins += cell.wins
    opponents.set(cell.masterId, group)
  }
  const rows = (report.value?.items || []).map(item => {
    const group = opponents.get(item.masterId)
    const samples = group?.samples ?? 0
    const rate = samples && group ? group.wins / samples : null
    const concentration = item.knownPlayerSamples && item.topPlayerSamples != null
      ? item.topPlayerSamples / item.knownPlayerSamples : null
    return { ...item, concentration, nonMirrorSamples: samples, nonMirrorRate: rate,
      interval: rate == null || samples < minimum.value ? '—' : wilson(rate, samples) }
  })
  return rankRows(rows, masterOrder.value,{
    usage:r=>r.participantSamples, win:r=>r.participantSamples>=minimum.value ? r.winRate : null,
    nonMirror:r=>r.nonMirrorSamples>=minimum.value ? r.nonMirrorRate : null,
    first:r=>r.firstSamples>=minimum.value ? r.firstWinRate : null,
    second:r=>r.secondSamples>=minimum.value ? r.secondWinRate : null,
    players:r=>r.distinctPlayers, concentration:r=>r.concentration
  })
})
const popular = computed(()=>rankRows(report.value?.popularDecks || [],deckOrder.value,{
  samples:d=>d.samples, win:d=>d.samples>=minimum.value ? d.winRate : null
}))
function wilson(rate: number, n: number) {
  const z = 1.96
  const center = (rate + z ** 2 / (2 * n)) / (1 + z ** 2 / n)
  const margin = z * Math.sqrt((rate * (1 - rate) + z ** 2 / (4 * n)) / n) / (1 + z ** 2 / n)
  return percent(Math.max(0, center - margin)) + '–' + percent(Math.min(1, center + margin))
}
function dismiss() {
  inspected.value = ''
  popularDeck.value = null
}
let baseReport: { scope: MasterAppliedScope; data: AdminMasterAnalyticsReport } | null = null
function viewPane(next: typeof pane.value) {
  dismiss()
  pane.value = next
  if (next === 'disaster' || !selectedMasterId.value) return
  selectedMasterId.value = ''
  if (baseReport && JSON.stringify(baseReport.scope) === JSON.stringify(currentScope())) {
    report.value = baseReport.data
    appliedScope.value = baseReport.scope
  } else void load()
}
function inspectItem(index: number) {
  const item = overview.value[index]
  if (item) chooseMaster(item.masterId)
}
const selectedIndex = computed(() => overview.value.findIndex(item => item.masterId === inspected.value))
const matrixRows = computed<MasterMatchupMatrixMaster[]>(() => {
  const rows: MasterMatchupMatrixMaster[] = overview.value.map((item, index) => ({
    id: item.masterId, name: masterName(item.masterId), imageUrl: masterProfileUrl(item.masterId),
    rank: (masterOrder.value.startsWith('win:') && item.participantSamples < minimum.value)
       || (masterOrder.value.startsWith('nonMirror:') && item.nonMirrorSamples < minimum.value)
       || (masterOrder.value.startsWith('first:') && item.firstSamples < minimum.value)
       || (masterOrder.value.startsWith('second:') && item.secondSamples < minimum.value) ? null : index + 1,
    winRate: item.participantSamples >= minimum.value ? item.winRate : null,
  }))
  const seen = new Set(rows.map(row => row.id))
  for (const { opponentMasterId: id } of report.value?.matchups || []) {
    if (!id || seen.has(id)) continue
    rows.push({ id, name: masterName(id), imageUrl: masterProfileUrl(id), rank: null, winRate: null })
    seen.add(id)
  }
  return rows
})
const matrixCells = computed<MasterMatchupMatrixCell[]>(() => (report.value?.matchups ?? []).map(item => ({
  masterId: item.masterId, opponentMasterId: item.opponentMasterId, samples: item.samples, winRate: item.winRate,
  firstSamples: item.firstSamples ?? undefined, firstWins: item.firstWins ?? undefined,
  secondSamples: item.secondSamples ?? undefined, secondWins: item.secondWins ?? undefined,
})))
function percent(value?: number | null) { return typeof value === 'number' ? `${(value * 100).toFixed(1)}%` : '—' }
function masterName(id: string) { return cardById.value.get(id)?.nameZh || id }
function setRange(next: typeof range.value) {
  range.value = next
  const days = next === '7d' ? 7 : 30
  const now = new Date(adminStudyDate().getTime() - (throughYesterday.value && !adminSample.revision && next !== 'season' ? 86400000 : 0))
  from.value = next === 'season' ? '' : dateText(new Date(now.getTime() - (days - 1) * 86400000))
  to.value = next === 'season' ? '' : dateText(now)
  void load()
}
let loadRequest = 0
let disposed = false
function currentScope(): MasterAppliedScope {
  const seasonId = range.value === 'season' ? currentSeason.value?.id || '' : ''
  return { beijing, from: from.value, to: to.value, masterId: selectedMasterId.value, range: range.value,
    minimumSample: queryMinimum(minimumSample.value), seasonId, seasonName: seasonId === currentSeason.value?.id ? currentSeason.value?.name || '' : '',
    effectVersion: effectVersion.value, opponentMasterId: opponentMasterId.value, initiative: initiative.value,
    excludeOutcomes: excludeOutcomes.value,
    accountKey: `${platformState.account?.id || ''}:${platformState.account?.permissionVersion || ''}:${authState.verified}` }
}
async function loadCardPage(page:number, order=cardOrder.value) {
  const scope = appliedScope.value
  const initial = report.value?.cards
  if(!scope?.masterId || !initial || disposed) return
  const ticket = ++cardRequest
  cardOrder.value = order
  cardPage.value = page
  cardError.value = ''
  cardBusy.value = false
  if(!order && page===1) {
    appendix.value = initial
    return
  }
  appendix.value = null
  cardBusy.value = true
  const {beijing,from,to,masterId,seasonId,effectVersion,minimumSample,excludeOutcomes,opponentMasterId,initiative}=scope
  const {sort,direction} = sortParams(order)
  try {
    const next = await adminApi.cardAnalytics({
      beijing,from,to,masterId,seasonId,effectVersion,minimumSample,excludeOutcomes,opponentMasterId,initiative,
      page,limit:20,sort:sort || 'iwd',direction:direction==='asc'?'asc':'desc'
    })
    if(ticket!==cardRequest) return
    if(next.page!==page || next.total!==initial.total || next.items.length>20 ||
       next.summary?.sampleSize!==initial.summary?.sampleSize ||
       (next.summary?.outcomes?.excluded || '')!==excludeOutcomes ||
       next.summary?.versionScope?.appliedEffectVersion!==initial.summary?.versionScope?.appliedEffectVersion)
      throw Error('单卡统计范围已变化，请刷新主宰数据')
    appendix.value = next
  } catch(error) {
    if(ticket===cardRequest) cardError.value=error instanceof Error ? error.message : '单卡数据读取失败'
  } finally {
    if(ticket===cardRequest) cardBusy.value=false
  }
}
function invalidateRequest() {
  ++cardRequest
  cardBusy.value = false
  cardPage.value = 1
  cardError.value = ''
  cardOrder.value = ''
  appendix.value = undefined
  ++loadRequest
  report.value = null
  appliedScope.value = null
  popularDeck.value = null
  errorText.value = ''
  loading.value = false
}
watch([from, to, selectedMasterId, range, minimumSample, effectVersion, opponentMasterId, initiative, excludeOutcomes,
  () => currentSeason.value?.id, () => currentSeason.value?.name], invalidateRequest, { flush: 'sync' })
watch([() => platformState.account?.id, () => platformState.account?.permissionVersion,
  () => platformState.token, () => authState.verified], () => {
  dismiss()
  baseReport = null
  invalidateRequest()
}, { flush: 'sync' })
async function load() {
  if (disposed) return
  invalidateRequest()
  const request = loadRequest
  const nextScope = currentScope()
  const scopeKey = JSON.stringify(nextScope)
  const isCurrent = () => !disposed && request === loadRequest && scopeKey === JSON.stringify(currentScope())
  const query = { beijing: nextScope.beijing, from: nextScope.from, to: nextScope.to, masterId: nextScope.masterId,
    seasonId: nextScope.seasonId, effectVersion: nextScope.effectVersion, minimumSample: nextScope.minimumSample, sort: 'usage-rate',
    excludeOutcomes: nextScope.excludeOutcomes, opponentMasterId: nextScope.opponentMasterId, initiative: nextScope.initiative }
  loading.value = true
  try {
    const next = await adminApi.masterAnalytics(query)
    if (!isCurrent()) return
    if ((next.selectedMasterId || '') !== nextScope.masterId) throw new Error('主宰数据响应与当前查询不一致，请刷新重试')
    if ((next.outcomes?.excluded || '') !== nextScope.excludeOutcomes
      || (next.cards && (next.cards.summary?.outcomes?.excluded || '') !== nextScope.excludeOutcomes))
      throw new Error('结束原因筛选与返回范围不一致，请重新查询')
    const applied = (nextScope.masterId ? next.cards?.summary?.versionScope : next.versionScope)?.appliedEffectVersion
    const requested = nextScope.effectVersion
    if (requested === 'all' ? applied != null
      : requested === 'environment' ? !applied || ['all', 'environment', 'current'].includes(applied)
      : requested === 'current' ? applied?.startsWith('env:') : applied !== requested)
      throw new Error('主宰卡效版本与请求不一致，请重新查询')
    if (!nextScope.masterId) baseReport = { scope: nextScope, data: next }
    report.value = next
    appendix.value = next.cards
    appliedScope.value = nextScope
  } catch (error) {
    if (!isCurrent()) return
    errorText.value = error instanceof Error ? error.message : '主宰数据加载失败'
    emit('notice', errorText.value)
  } finally { if (isCurrent()) loading.value = false }
}
function chooseMaster(id: string, open = true) {
  inspected.value = open ? id : ''
  selectedMasterId.value = id
  void load()
}
function choosePopularDeck(deck: AdminMasterAnalyticsReport['popularDecks'][number]) {
  if (!disposed && !loading.value && selected.value && appliedScope.value
    && JSON.stringify(appliedScope.value) === JSON.stringify(currentScope())
    && report.value?.popularDecks.includes(deck)) popularDeck.value = deck
}
onBeforeUnmount(() => { disposed = true; invalidateRequest() })
onMounted(async () => {
  const [catalog, policy] = await Promise.allSettled([loadDeckCatalog(), adminSample.info
    ? Promise.resolve({ season: { id: adminSample.info.season, name: '验收赛季' } }) : getEffectiveOperationsPolicy()])
  if (disposed) return
  if (catalog.status === 'fulfilled') cards.value = catalog.value
  if (policy.status === 'fulfilled') currentSeason.value = { id: policy.value.season.id, name: policy.value.season.name }
  if (initial?.scope.seasonId && initial.scope.seasonId !== currentSeason.value?.id) {
    errorText.value = '赛季已变更，请返回总览重新查询'
    return
  }
  await load()
})
</script>

<template>
  <section class="master-analytics">
    <div class="master-tools"><fieldset><legend>{{ beijing ? '北京开局日' : 'UTC 开局日' }}</legend><button :class="{ active: range === '7d' }" @click="setRange('7d')">近 7 天</button><button :class="{ active: range === '30d' }" @click="setRange('30d')">近 30 天</button><button :class="{ active: range === 'season' }" :disabled="!currentSeason" @click="setRange('season')">本赛季</button></fieldset><label class="until"><input type="checkbox" v-model="throughYesterday" :disabled="range === 'season' || range === 'custom'" @change="setRange(range)">截至昨日</label><label>卡效版本<select v-model="effectVersion" aria-label="卡效版本" @change="load()"><option value="current">当前构建</option><option value="environment">当前平衡环境</option><option value="all">全部已记录版本</option><option v-if="effectVersion !== 'all' && effectVersion !== 'current' && effectVersion !== 'environment'" :value="effectVersion">{{ effectVersion.startsWith('env:') ? '平衡环境 ' + effectVersion.slice(4) : '指定卡效版本' }}</option></select></label><label>最低样本<input v-model.number="minimumSample" type="number" min="1" max="1000" @change="load()" /></label><button class="refresh" :disabled="loading" @click="load()">{{ loading ? '读取中…' : '刷新' }}</button></div>
    <AnalyticsSort v-if="pane!=='disaster'" label="主宰列表和矩阵" v-model="masterOrder"
      :options="{usage:'使用率 / 样本数',win:'整体胜率',nonMirror:'非镜像胜率',first:'先手胜率',second:'后手胜率',players:'已知玩家',concentration:'集中度'}"/>
    <AnalyticsVersionScope v-if="report && appliedScope"
      :scope="appliedScope.masterId ? report.cards?.summary?.versionScope : report.versionScope"
      :beijing="beijing" :mode="appliedScope.effectVersion" :subject="appliedScope.masterId ? masterName(appliedScope.masterId) : '全部主宰'"
      @select="effectVersion = $event; load()" />
    <div class="master-tools scope-tools"><CardChoiceField v-model="opponentMasterId" label="对方主宰" hint="对方主宰" placeholder="全部主宰" :cards="cards" master-only @change="load()"/><label>先后手<select v-model="initiative" aria-label="先后手" @change="load()"><option value="">全部</option><option value="first">先手</option><option value="second">后手</option></select></label></div>
    <p v-if="errorText" role="alert">{{ errorText }}</p>
    <StatisticsScope v-if="report && appliedScope" :summary="masterScopeSummary" :sample="masterScopeSample" :items="masterScopeItems"/>
    <AnalyticsOutcomes v-if="report || excludeOutcomes"
      :data="selectedMasterId ? report?.cards?.summary?.outcomes : report?.outcomes"
      :population="selectedMasterId ? masterName(selectedMasterId) : '全部主宰'"
      :comparison="selectedMasterId ? masterName(selectedMasterId) : '当前参赛方'" :excluded="excludeOutcomes" :minimum="minimum"
      @apply="excludeOutcomes = $event; load()" />
    <nav aria-label="主宰观察视图" class="observation-nav">
      <button :aria-pressed="pane === 'overview'" @click="viewPane('overview')">环境与主宰</button>
      <button :aria-pressed="pane === 'matrix'" @click="viewPane('matrix')">对阵矩阵</button>
      <button :aria-pressed="pane === 'disaster'" @click="viewPane('disaster')">天灾观察</button>
    </nav>
    <p v-if="loading && !inspected" role="status" class="empty">正在读取主宰数据…</p>
    <template v-if="pane === 'overview'">
      <div v-if="selected && !inspected" class="observation-nav">
        <strong tabindex="-1" ref="studyHeading">深度观察 · {{ masterName(selected.masterId) }}</strong>
        <button type="button" @click="viewPane('overview')">返回全环境</button>
      </div>
      <AdminEnvironmentOverview v-if="report && appliedScope && !inspected" :report="report" :scope="appliedScope" :cards="cards" :minimum="minimum" @select="chooseMaster" />
      <section class="master-list panel">
        <header><div><h3>主宰总览</h3>
          <p>胜率按各组至少 {{ minimum }} 份展示。集中度为可识别样本中单人最高占比。非镜像列附 95% Wilson 区间，重复玩家会影响区间精度。</p>
        </div></header>
        <div class="master-head">
          <span>主宰</span><span>参赛方 / 使用率</span><span>已知玩家 / 集中度</span><span>整体胜率</span><span>非镜像胜率 / 份数</span><span>先手 / 后手</span>
        </div>
        <button v-for="item in overview" :key="item.masterId" :class="{ selected: selectedMasterId === item.masterId, low: item.participantSamples < minimum }" @click="chooseMaster(item.masterId)">
          <CardImage :card-id="item.masterId" :legacy-url="cardById.get(item.masterId)?.imageUrl" :alt="masterName(item.masterId)" intent="thumb"/>
          <b>{{ masterName(item.masterId) }}</b>
          <span><small>参赛方 / 使用率</small><em>{{ item.participantSamples }} · {{ percent(item.usageRate) }}</em><i>{{ item.distinctMatches }} 场</i></span>
          <span><small>已知玩家 / 集中度</small><em>{{ item.distinctPlayers ?? '—' }} 人 · {{ percent(item.concentration) }}</em><i>已识别 {{ item.knownPlayerSamples ?? '—' }} 份</i></span>
          <span><small>整体胜率</small><em>{{ sampledRate(item.winRate, item.participantSamples, minimum) }}</em><i>{{ item.participantSamples < minimum ? '样本不足' : '含镜像' }}</i></span>
          <span><small>非镜像胜率 / 份数</small><em>{{ sampledRate(item.nonMirrorRate, item.nonMirrorSamples, minimum) }} · {{ item.nonMirrorSamples }} 份</em><i>{{ item.interval }}</i></span>
          <span><small>先手 / 后手</small><em>{{ sampledRate(item.firstWinRate, item.firstSamples, minimum) }} / {{ sampledRate(item.secondWinRate, item.secondSamples, minimum) }}</em><i>{{ item.firstSamples }} / {{ item.secondSamples }} 份</i></span>
        </button>
        <p v-if="report && !report.items.length" class="empty">所选时段及卡效版本暂无符合口径的排位样本。旧版本记录可另查。</p>
      </section>
    </template>
    <template v-else-if="pane === 'matrix'">
      <section class="panel"><header><h3>主宰对阵矩阵</h3><p>与主宰列表同步排序。每格为行主宰对列主宰的胜率，镜像不比较。少于 {{ minimum }} 份显示“—”。横向滚动可查看全部对阵。</p></header><div v-horizontal-scroll-arrows="'主宰对阵矩阵'" class="matrix-scroll-access" tabindex="0" aria-label="主宰对阵矩阵，可横向滚动"><MasterMatchupMatrix :masters="matrixRows" :cells="matrixCells" :minimum-sample="minimum"/></div></section>
    </template>
    <template v-else>
      <div class="master-tools">
        <CardChoiceField label="观察主宰" hint="天灾观察主宰" placeholder="全环境覆盖" :cards="cards" master-only
          :model-value="selectedMasterId" @update:model-value="chooseMaster($event, false)"/>
      </div>
      <AdminDisasterObservation v-if="report && appliedScope" :data="report.disasters" :cards="cards" :master-id="appliedScope.masterId" :minimum="minimum" />
      <MasterDisasterStrategyPanel v-if="selected && appliedScope" :scope="{ beijing, from: appliedScope.from, to: appliedScope.to, masterId: appliedScope.masterId, seasonId: appliedScope.seasonId, effectVersion: appliedScope.effectVersion, excludeOutcomes: appliedScope.excludeOutcomes }" :cards="cards" :initial-opponent="appliedScope.opponentMasterId" :initial-initiative="appliedScope.initiative" />
    </template>
    <AdminDrawer v-if="inspected && !popularDeck" class="master-drawer" :title="masterName(inspected)" :index="selectedIndex" :count="overview.length" @step="inspectItem" @close="enterStudy">
      <p v-if="loading" role="status">正在读取主宰详情…</p>
      <p v-else-if="errorText" role="alert">{{ errorText }} <button @click="chooseMaster(inspected)">重试</button></p>
      <p v-else-if="!selected">当前范围暂无主宰样本。</p>
      <template v-if="selected">
        <p>构筑占比 {{ percent(selected.deckShare) }} · 每份平均时长 {{ Math.round(selected.averageDurationSeconds / 60) }} 分钟</p>
        <div class="observation-nav"><button @click="enterStudy">进入深度观察</button><button @click="viewPane('matrix')">全宽查看对阵矩阵</button><button @click="viewPane('disaster')">该主宰的天灾观察</button></div>
      <section class="selected-summary"><article><small>当前主宰</small><b><AnalyticsCard :id="selected.masterId" :name="masterName(selected.masterId)"/></b><span>以 {{ sampledRate(selected.winRate, selected.participantSamples, minimum) }} 整体胜率作为主宰内单卡比较基准</span></article><article><small>参赛方 / 去重构筑</small><b>{{ selected.participantSamples }} / {{ selected.distinctDecks }}</b><span>统计单位与卡牌数据一致</span></article><article><small>先手 / 后手胜率</small><b>{{ sampledRate(selected.firstWinRate, selected.firstSamples, minimum) }} / {{ sampledRate(selected.secondWinRate, selected.secondSamples, minimum) }}</b><span>{{ selected.firstSamples }} / {{ selected.secondSamples }} 份样本</span></article></section>
      <section class="panel trend"><header><h3>胜率与使用趋势</h3><p>按{{ beijing && appliedScope?.from && appliedScope?.to ? "北京" : " UTC " }}开局日统计，柱高为样本量，标签为胜率。</p></header><div v-horizontal-scroll-arrows="'主宰逐日趋势'" class="trend-bars"><article v-for="day in report?.trend || []" :key="day.date"><i :style="{ height: `${Math.max(3, day.samples / maximumTrend * 100)}%` }"></i><b>{{ sampledRate(day.winRate, day.samples, minimum) }}</b><small>{{ day.date.slice(5) }} · {{ day.samples }}</small></article></div></section>
      <section class="panel master-cards">
        <header><div><h3>主宰内单卡表现</h3><p>默认两组各满 {{ minimum }} 份时按上手胜率差降序排列，其余按携带份数排列。</p></div><CardHandScope :minimum="minimum" /></header>
        <AnalyticsSort label="主宰内单卡" :model-value="cardOrder" @update:model-value="loadCardPage(1,$event)"
          :options="{'inclusion-rate':'收录率 / 样本数','win-rate':'携带胜率',coverage:'有效覆盖率',gih:'上手胜率',iwd:'上手差'}"/>
        <p v-if="cardBusy" role="status">读取单卡…</p>
        <p v-else-if="cardError" role="alert">{{ cardError }} <button @click="loadCardPage(cardPage)">重试</button></p>
        <p v-else-if="!appendix?.total">暂无达标单卡</p>
        <article v-for="item in appendix?.items || []" :key="item.cardId">
          <CardImage :card-id="item.cardId" :legacy-url="cardById.get(item.cardId)?.imageUrl" :alt="cardById.get(item.cardId)?.nameZh || item.cardId" intent="thumb"/><b>{{ cardById.get(item.cardId)?.nameZh || item.cardId }}</b>
          <span>入构 {{ percent(item.inclusionRate) }}<small>携带 {{ item.sampleSize }} 份</small></span>
          <span>携带胜率 {{ sampledRate(item.winRate, item.sampleSize, minimum) }}<small>有效覆盖率 {{ handCoverage(item) }}</small></span>
          <span>上手胜率 {{ handRate(item, 'gih', minimum) }}<small v-if="hasHandGroups(item)">上手 {{ item.gihSamples }} · 未知 {{ item.unknownHandSamples }}</small></span>
          <span>确认未上手胜率 {{ handRate(item, 'gns', minimum) }}<small v-if="hasHandGroups(item)">确认未上手 {{ item.gnsSamples }} · 未开打 {{ item.notStartedSamples }}</small></span>
          <strong>上手胜率差 {{ handDifference(item, minimum) }}<small>百分点</small></strong>
        </article>
        <div v-if="appendix && appendix.total>20" class="observation-nav">
          <button :disabled="cardPage<=1" @click="loadCardPage(cardPage-1)">上一页</button>
          <span>共 {{ appendix.total }} 张 · {{ cardPage }} / {{ Math.ceil(appendix.total/20) }}</span>
          <button :disabled="cardPage*20>=appendix.total" @click="loadCardPage(cardPage+1)">下一页</button>
        </div>
      </section>
      <section class="panel popular"><header><h3>热门构筑</h3><p>仅在使用量前 10 的构筑中排序。全部牌表请进入深度观察。</p></header>
        <AnalyticsSort label="热门构筑" v-model="deckOrder" :options="{samples:'使用量',win:'胜率'}"/>
        <article v-for="deck in popular" :key="deck.signature"><span><b><AnalyticsCard :id="selected.masterId" :name="masterName(selected.masterId)"/> · 构筑 {{ (report?.popularDecks.indexOf(deck) ?? 0) + 1 }}</b><small>{{ deck.samples }} 份 · 胜率 {{ sampledRate(deck.winRate, deck.samples, minimum) }}</small></span><button type="button" @click="choosePopularDeck(deck)">查看构筑</button></article><p v-if="!report?.popularDecks.length" class="empty compact">暂无符合当前范围的构筑快照</p></section>
      </template>
    </AdminDrawer>
    <DeckSnapshotViewer v-if="popularDeck && selected" :entries="popularDeck.cards" :catalog="cards" :master-id="selected.masterId" :title="`${masterName(selected.masterId)} · 热门构筑`" :deck-name="`${masterName(selected.masterId)} 热门构筑`" eyebrow="统计构筑快照" @close="popularDeck = null" @notice="emit('notice', $event)">
      <ScopedDisasterAnalytics v-if="appliedScope" :key="popularDeck.signature" :scope="{ beijing, from: appliedScope.from, to: appliedScope.to, masterId: appliedScope.masterId, opponentMasterId: appliedScope.opponentMasterId, initiative: appliedScope.initiative, seasonId: appliedScope.seasonId, effectVersion: appliedScope.effectVersion, excludeOutcomes: appliedScope.excludeOutcomes }" :deck-signature="popularDeck.signature" :cards="cards" title="所选热门构筑的天灾禁选分析" />
    </DeckSnapshotViewer>
  </section>
</template>

<style scoped>

.master-analytics{--line:#33434d;display:grid;min-width:0;max-width:100%;gap:12px}.master-analytics>*,.panel,.master-tools,.selected-summary article{box-sizing:border-box;min-width:0;max-width:100%;border:1px solid var(--line);background:#0e171f}.master-tools input{width:84px;box-sizing:border-box}.master-tools{display:flex;flex-wrap:wrap;align-items:end;gap:10px;padding:12px}.master-tools fieldset{display:flex;min-width:0;gap:5px;margin:0;padding:5px 7px 7px;border:1px solid #485963}.master-tools legend,.master-tools label{color:#95a2a6;font-size:12px;font-weight:900}.master-tools label{display:grid;min-width:0;gap:5px}.master-tools button,.master-tools input,.master-tools select{max-width:100%;min-height:35px;border:1px solid #53636d;background:#071016;color:#fff;padding:6px 10px;font-weight:900}.master-tools button.active{border-color:#ddc36e;color:#ddc36e}.master-tools .refresh{margin-left:auto;color:#ddc36e}.panel{padding:14px}.panel>header{min-width:0;padding-bottom:10px;border-bottom:1px solid #2b3942}.panel h3{margin:0}.panel p{margin:4px 0 0;color:#849298;font-size:12px;overflow-wrap:anywhere}.master-head,.master-list>button{display:grid;grid-template-columns:48px minmax(130px,1fr) repeat(5,minmax(100px,.8fr));align-items:center;gap:8px}.master-head{padding:9px 10px;color:#819097;font-size:11px}.master-head span:first-child{grid-column:1/3}.master-list>button{width:100%;padding:8px 10px;border:0;border-top:1px solid #293840;background:transparent;color:#fff;text-align:left}.master-list>button:hover,.master-list>button.selected{background:#17242d}.master-list>button.selected{box-shadow:inset 3px 0 #ddc36e}.master-list>button.low{opacity:.72}.master-list>button>span>small{display:none}.master-list>button>span>em{font-style:normal}.master-list :deep(.l12-card-image){width:42px;height:58px}.selected-summary{display:grid;min-width:0;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px}.selected-summary article{display:grid;gap:4px;padding:13px}.selected-summary small,.selected-summary span{color:#829096;font-size:12px}.selected-summary b{font-size:18px}.trend-bars{display:grid;height:180px;max-width:100%;grid-auto-flow:column;grid-auto-columns:56px;justify-content:start;align-items:end;gap:8px;padding-top:15px;overflow-x:auto;overflow-y:hidden}.trend-bars article{display:grid;width:56px;height:100%;grid-template-rows:1fr auto auto;align-items:end;text-align:center}.trend-bars i{min-height:3px;background:linear-gradient(#53b8c0,#d5b85e)}.trend-bars b{font-size:11px}.trend-bars small{color:#7f8d92;font-size:10px}.master-cards article{display:grid;grid-template-columns:42px minmax(140px,1fr) repeat(5,minmax(80px,.7fr));align-items:center;gap:8px;padding:8px;border-top:1px solid #293840;font-size:12px}.master-cards :deep(.l12-card-image){width:38px;height:53px}.master-cards strong{color:#dfc46e}.popular>article{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:11px;border-bottom:1px solid #293840}.popular>article>span{display:grid;min-width:0;gap:3px}.popular>article small{color:#7f8d92}.popular>article button{min-height:40px;padding:8px 12px;border:1px solid #7e6b36;background:#231e10;color:#f0d276;font-weight:900}.empty{padding:24px;color:#809097;text-align:center}.empty.compact{min-height:72px}@media(max-width:900px){.master-head{display:none}.master-list>button{grid-template-columns:42px minmax(0,1fr)}.master-list>button>span{grid-column:2;display:flex;flex-direction:column;align-items:flex-start;gap:1px;min-width:0;color:#dce1de}.master-list>button>span>small{display:block;color:#829096}.master-list>button>span>em{display:block;white-space:normal;color:#fff}.selected-summary{grid-template-columns:1fr}.master-cards article{grid-template-columns:38px minmax(0,1fr) minmax(0,1fr)}.master-cards article span,.master-cards article strong{grid-column:2/-1}.master-tools{flex-wrap:wrap}.master-tools .refresh{margin-left:0}.popular>article{align-items:stretch;flex-direction:column}.popular>article button{width:100%}}
.matrix-scroll-access{box-sizing:border-box;width:100%;min-width:0;max-width:100%;max-height:68vh;overflow:auto;overscroll-behavior-inline:contain;scrollbar-gutter:stable}.matrix-scroll-access:focus-visible{outline:2px solid #64c8ce;outline-offset:2px}.matrix-scroll-access :deep(.master-matchup-matrix){max-height:none;overflow:visible}
.master-cards article small{display:block;margin-top:4px;font-size:12px;color:#aebfc8}
.master-cards article span,.master-cards article strong{min-width:0;line-height:1.5;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
.master-cards article{font-size:13px}
@media(max-width:960px){.master-cards article{grid-template-columns:38px minmax(0,1fr) minmax(0,1fr)}.master-cards article span,.master-cards article strong{grid-column:2/-1}}
.observation-nav{display:flex;gap:6px;flex-wrap:wrap;padding:8px}.observation-nav button,.master-drawer button{border:1px solid #4b606d;background:#14242f;color:#dbe6ed;padding:8px 12px;cursor:pointer;font:inherit}
.observation-nav button[aria-pressed=true]{color:#ffe3a4;background:#332a19;border-color:#af9057}.master-analytics>.master-drawer{width:min(880px,100%)}.master-drawer .panel,.master-drawer .selected-summary{margin-top:12px}
.master-list .master-head{color:#bccbd2;font-size:13px}.master-list>button>span{min-width:0;font-size:14px;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
.master-list>button>span i{display:block;color:#afc2ce;font-size:12px;font-style:normal;margin-top:4px}.master-list>button.low{opacity:1}.master-list>button.low i{color:#e4c489}
.master-tools label.until{display:flex;align-items:center;gap:6px;padding:10px 0}.master-tools .until input{width:auto}
@media(min-width:901px){.master-list .master-head,.master-list>button{grid-template-columns:42px minmax(90px,.9fr) 1fr 1.1fr .75fr 1.25fr 1.15fr}}
@media(max-width:900px){.master-list>button{grid-template-columns:42px 1fr 1fr}.master-list>button>b{grid-column:2/-1}.master-list>button>span{grid-column:auto}.master-list>button>span:nth-child(odd){grid-column:2}.master-list>button>span>small{color:#b5c6cd}}
@media(max-width:460px){.master-list>button{grid-template-columns:42px 1fr}.master-list>button>span{grid-column:2;display:block}.master-list>button>span small{display:block}.master-tools fieldset{flex-wrap:wrap}}
</style>
