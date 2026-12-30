<script setup lang="ts">
import { rankedText } from '../i18n/ranked'
import { ui } from '../i18n/language'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { computed, onMounted, onBeforeUnmount, ref, watch } from 'vue'
import { masterProfileUrl } from '@/l12/specialAssets'
import RankedIdentityBadge from '@/l12/RankedIdentityBadge.vue'
import RankedMasterTitleRulesModal from './RankedMasterTitleRulesModal.vue'
import MasterMatchupMatrix, { type MasterMatchupMatrixCell, type MasterMatchupMatrixMaster } from './MasterMatchupMatrix.vue'
import StatisticsScope from './StatisticsScope.vue'
import {
  platformState,
  rankedApi,
  type RankedAnalytics,
  type RankedLeaderboardEntry,
  type RankedMasterStats,
  type RankedSeasonHistory,
  type RankedSeasonHonorHistory,
} from '@/l12/platform'

type RankingTab = 'players' | 'masters' | 'matchups' | 'history'
type RankingRange = '7d' | '30d' | 'season'
type HistoryView = 'season' | 'honor'
type MasterSort = 'games' | 'winRate' | 'firstWinRate' | 'secondWinRate' | 'usageRate'
type PlayerLeaderboardEntry = RankedLeaderboardEntry & {
  favoriteMasterId?: string | null
  favoriteMasterName?: string | null
}

const faction = ref('')
const range = ref<RankingRange>('season')
const tab = ref<RankingTab>('players')
const search = ref('')
const masterSort = ref<MasterSort>('games')
const historyView = ref<HistoryView>('season')
const players = ref<PlayerLeaderboardEntry[]>([])
const history = ref<RankedSeasonHistory>({ honors: [], factionTotals: [] })
const analytics = ref<RankedAnalytics>({
  range: 'season',
  summary: { matches: 0, placedPlayers: 0, activeMasters: 0 },
  masters: [],
  matchups: [],
})
const loading = ref(false)
const error = ref('')
const showStats = ref(false)
const rangeLimited = ref(false)
const hasAnalytics = ref(false)
const masterTitleRulesOpen = ref(false)
const statisticsDialog = ref<HTMLDialogElement | null>(null)
const publicMasterSampleMinimum = 30
const filters = [{ id: '', name: '全服' }, { id: 'order', name: '秩序' }, { id: 'chaos', name: '混沌' }, { id: 'fate', name: '命运' }]
const ranges: Array<{ id: RankingRange; name: string }> = [{ id: '7d', name: '近7天' }, { id: '30d', name: '近30天' }, { id: 'season', name: '本赛季' }]
const filterDialog = ref<HTMLDialogElement | null>(null)
const sortOptions: { id: MasterSort, name: string }[] = [
  { id: 'games', name: '总场次' }, { id: 'winRate', name: '总胜率' },
  { id: 'firstWinRate', name: '先手胜率' }, { id: 'secondWinRate', name: '后手胜率' },
  { id: 'usageRate', name: '使用率' },
]
const pendingRange = ref(range.value)
const pendingFaction = ref(faction.value)
const pendingSort = ref(masterSort.value)
const filterSummary = computed(() => {
  if (tab.value === 'players') return filters.find(item => item.id === faction.value)?.name
  if (tab.value === 'masters') return sortOptions.find(item => item.id === masterSort.value)?.name
  return ''
})
function openFilters() {
  pendingRange.value = range.value
  pendingFaction.value = faction.value
  pendingSort.value = masterSort.value
  filterDialog.value?.showModal()
}
function applyFilters() {
  range.value = pendingRange.value
  if (tab.value === 'players') faction.value = pendingFaction.value
  if (tab.value === 'masters') masterSort.value = pendingSort.value
  filterDialog.value?.close()
}
const headingScope = computed(() => tab.value === 'history' ? '已结算赛季'
  : range.value === '7d' ? '近7天' : range.value === '30d' ? '近30天' : '本赛季')

let disposed = false
let reloadPending = false
let loadGeneration = 0
async function load() {
  if (disposed) return
  const generation = ++loadGeneration
  if (loading.value) { reloadPending = true; return }
  const requestedFaction = faction.value
  const requestedRange = range.value
  const requestedTab = tab.value
  loading.value = true
  error.value = ''
  try {
    const [response, historyResponse] = await Promise.all([
      rankedApi.leaderboard(requestedFaction, requestedRange),
      requestedTab === 'history' ? rankedApi.history() : Promise.resolve(null),
    ])
    if (disposed || generation !== loadGeneration || requestedFaction !== faction.value || requestedRange !== range.value) return
    players.value = response.players as PlayerLeaderboardEntry[]
    analytics.value = response.analytics
    rangeLimited.value = Boolean(response.rangeLimited)
    hasAnalytics.value = true
    if (historyResponse) history.value = historyResponse
  } catch (cause) {
    if (!disposed && generation === loadGeneration && requestedFaction === faction.value && requestedRange === range.value)
      error.value = cause instanceof Error ? cause.message : '排行榜加载失败'
  } finally {
    loading.value = false
    if (reloadPending && !disposed) { reloadPending = false; void load() }
  }
}

const query = computed(() => search.value.trim().toLocaleLowerCase())
const visiblePlayers = computed(() => query.value
  ? players.value.filter(row => `${row.username} ${row.faction} ${row.tier} ${row.titles.join(' ')} ${row.favoriteMasterName ?? ''} ${rankedText(row.faction)} ${rankedText(row.tier)} ${row.titles.map(rankedText).join(' ')} ${ui(row.favoriteMasterName)}`.toLocaleLowerCase().includes(query.value))
  : players.value)
const visibleMasters = computed(() => {
  const rows = query.value
    ? analytics.value.masters.filter(row => `${row.masterName} ${row.masterId} ${row.strongestPlayer ?? ''} ${row.title ?? ''} ${ui(row.masterName)} ${rankedText(row.title)}`.toLocaleLowerCase().includes(query.value))
    : analytics.value.masters
  return [...rows].sort((left, right) => {
    const sort = masterSort.value
    const leftSamples = masterSortSamples(left, sort)
    const rightSamples = masterSortSamples(right, sort)
    const rateSort = sort === 'winRate' || sort === 'firstWinRate' || sort === 'secondWinRate'
    const leftHasRate = leftSamples > 0 && Number.isFinite(left[sort])
    const rightHasRate = rightSamples > 0 && Number.isFinite(right[sort])
    const availability = Number(rightHasRate) - Number(leftHasRate)
    return (rateSort ? availability : 0)
      || (!rateSort || (leftHasRate && rightHasRate) ? right[sort] - left[sort] : 0)
      || right.games - left.games
      || (!rateSort ? right.winRate - left.winRate : 0)
      || left.masterName.localeCompare(right.masterName, 'zh-CN')
  })
})
function masterSortSamples(row: RankedMasterStats, sort: MasterSort) {
  if (sort === 'firstWinRate') return row.firstGames
  if (sort === 'secondWinRate') return row.secondGames
  return row.games
}
const currentMasterTitles = computed(() => new Set(analytics.value.masters.flatMap(row => row.title ? [row.title] : [])))
const titleVariant = (title: string) => title.startsWith('最强') || currentMasterTitles.value.has(title) ? 'master-title' as const : 'faction-title' as const
const matrixMasters = computed(() => visibleMasters.value)
const matrixRows = computed<MasterMatchupMatrixMaster[]>(() => matrixMasters.value.map(row => ({
  id: row.masterId, name: row.masterName, imageUrl: masterProfileUrl(row.masterId), rank: row.rank,
  winRate: row.games > 0 ? row.winRate / 100 : null,
})))
const matrixCells = computed<MasterMatchupMatrixCell[]>(() => analytics.value.matchups.map(row => ({
  masterId: row.masterId, opponentMasterId: row.opponentMasterId, samples: row.games, winRate: row.winRate / 100,
  firstWins: row.firstWins, firstSamples: row.firstGames, secondWins: row.secondWins, secondSamples: row.secondGames,
})))
const visibleHonors = computed(() => query.value
  ? history.value.honors.filter(row => `${row.seasonName} ${row.title} ${rankedText(row.title)} ${row.winners.map(winner => `${winner.username} ${winner.faction} ${rankedText(winner.faction)}`).join(' ')}`.toLocaleLowerCase().includes(query.value))
  : history.value.honors)
const factionHonorOrder = ['统御者', '始乱者', '织命者', '代行主君', '混沌领主', '守望天士']
const factionForHonor = (title: string) => ({ 统御者: 'order', 始乱者: 'chaos', 织命者: 'fate', 代行主君: 'order', 混沌领主: 'chaos', 守望天士: 'fate' } as Record<string, string>)[title]
const cardNumberOrder = new Intl.Collator('zh-CN', { numeric: true })
const honorGroups = computed(() => {
  const groups = new Map<string, RankedSeasonHonorHistory[]>()
  for (const row of visibleHonors.value) groups.set(row.title, [...(groups.get(row.title) ?? []), row])
  return [...groups].map(([title, seasons]) => ({
    title, seasons, masterId: seasons.find(row => row.masterId)?.masterId,
    faction: factionForHonor(title) || seasons[0]?.winners[0]?.faction,
  })).sort((left, right) => {
    const leftOrder = factionHonorOrder.indexOf(left.title)
    const rightOrder = factionHonorOrder.indexOf(right.title)
    if (leftOrder >= 0 || rightOrder >= 0) return (leftOrder < 0 ? 99 : leftOrder) - (rightOrder < 0 ? 99 : rightOrder)
    if (left.masterId || right.masterId) return left.masterId && right.masterId
      ? cardNumberOrder.compare(left.masterId, right.masterId) : left.masterId ? -1 : 1
    return cardNumberOrder.compare(left.title, right.title)
  })
})
const visibleFactionTotals = computed(() => query.value
  ? history.value.factionTotals.filter(row => `${row.seasonName} ${row.factions.map(factionRow => `${factionRow.faction} ${factionRow.displayValue} ${rankedText(factionRow.faction)} ${rankedText(factionRow.displayValue)}`).join(' ')}`.toLocaleLowerCase().includes(query.value))
  : history.value.factionTotals)
const historySeasons = computed(() => {
  const bySeason = new Map<string, { seasonName: string; honors: RankedSeasonHonorHistory[]; factions: RankedSeasonHistory['factionTotals'][number]['factions'] }>()
  for (const row of visibleHonors.value) {
    const item = bySeason.get(row.seasonName) ?? { seasonName: row.seasonName, honors: [], factions: [] }
    item.honors.push(row)
    bySeason.set(row.seasonName, item)
  }
  for (const row of visibleFactionTotals.value) {
    const item = bySeason.get(row.seasonName) ?? { seasonName: row.seasonName, honors: [], factions: [] }
    item.factions = row.factions
    bySeason.set(row.seasonName, item)
  }
  const order = new Map<string, number>()
  for (const row of [...history.value.factionTotals, ...history.value.honors]) {
    if (!order.has(row.seasonName)) order.set(row.seasonName, order.size)
  }
  return [...bySeason.values()].sort((left, right) => (order.get(left.seasonName) ?? 9999) - (order.get(right.seasonName) ?? 9999))
})
const historySeasonCount = computed(() => new Set(historySeasons.value.map(row => row.seasonName)).size)
const historyHonorCount = computed(() => visibleHonors.value.length)
const historyWinnerCount = computed(() => visibleHonors.value.reduce((total, row) => total + row.winners.length, 0))
const latestHistorySeason = computed(() => history.value.latestSeasonName
  || history.value.factionTotals[0]?.seasonName || history.value.honors[0]?.seasonName)
const expandedHistorySeason = (seasonName: string) => Boolean(query.value) || seasonName === latestHistorySeason.value
const updatedAt = computed(() => analytics.value.summary.updatedAt
  ? new Date(analytics.value.summary.updatedAt).toLocaleString() : '暂无数据')
const statisticsWindow = computed(() => {
  const from = parseScopeDate(analytics.value.fromUtc)
  const until = parseScopeDate(analytics.value.untilUtc)
  const season = analytics.value.seasonName?.trim()
  if (from && until) return `${season ? `${season} · ` : ''}${scopeDate(from)} 至 ${scopeDate(until)}（UTC+8）`
  if (until) return `${season || '本赛季'} · 起始时间未记录 · 截至 ${scopeDate(until)}（UTC+8）`
  const fallback = analytics.value.range === '7d' ? '近 7 天滚动窗口' : analytics.value.range === '30d' ? '近 30 天滚动窗口' : season || '本赛季'
  return `${fallback}（服务端未返回精确起止时间）`
})
const statisticsSample = computed(() => {
  if (rangeLimited.value) return '当前窗口无法证明完整，未展示残缺结果'
  const base = `${analytics.value.summary.matches} 场有效排位 · ${analytics.value.summary.activeMasters} 位活跃主宰`
  if (analytics.value.range === range.value) return base
  const requested = range.value === '7d' ? '近 7 天' : range.value === '30d' ? '近 30 天' : '本赛季'
  return `${base} · ${loading.value ? `正在读取${requested}` : error.value ? `${requested}读取失败，仍显示已加载范围` : `已选择${requested}，等待刷新`}`
})
const statisticsScopeItems = computed(() => [
  analytics.value.range === 'season'
    ? `只统计${analytics.value.seasonName ? `〈${analytics.value.seasonName}〉` : '当前赛季'}；玩家派系、段位和称号均为当前身份。`
    : `${analytics.value.range === '7d' ? '近 7 天' : '近 30 天'}按对局开始时间滚动取数并可跨赛季；玩家派系、段位和称号仍为当前赛季身份。`,
  '仅计入胜负、双方主宰与时间完整的有效排位；暂扣、作废、系统异常及禁用／删除账号参与的对局不计，来源上限无法证明完整时整窗不展示。',
  '排行榜未按运营规则版本或卡效版本拆分；窗口跨越版本时会合并显示，不从缺失记录推断版本。',
  `主宰胜率与对阵有样本即显示百分比；少于 ${publicMasterSampleMinimum} 场时使用较浅强弱色提醒样本偏少。${publicMasterSampleMinimum} 场不是结算门槛。最强玩家称号另按近 30 日独立口径产生。`,
])

function percent(value: number) { return `${value.toFixed(1)}%` }
function sampledPercent(value: number, samples: number) {
  return samples > 0 ? percent(value) : '—'
}
function parseScopeDate(value?: string | null) {
  if (!value) return null
  const date = new Date(value)
  return Number.isFinite(date.valueOf()) && date.getUTCFullYear() >= 2000 ? date : null
}
function scopeDate(value: Date) {
  return value.toLocaleString('zh-CN', { timeZone: 'Asia/Shanghai', hour12: false, year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit' })
}

watch([faction, range, tab], load)
onMounted(() => {
  void load()
})
onBeforeUnmount(() => {
  disposed = true
  loadGeneration++
})
</script>

<template>
  <div class="ranking-page" :data-board="tab">
    <header class="page-head">
      <div><small>RANKED · {{ headingScope }}</small><small class="rank-word">RANKINGS</small><h1>排行榜</h1><p>{{ tab === 'players' ? range === 'season' ? '玩家榜依据当前赛季的七曜值排名。' : '场次、战绩、擅长主宰与七曜净变化按所选时段；派系、段位、称号为当前赛季。' : tab === 'history' ? '历史荣誉只显示已正式结算赛季。' : '主宰与对阵按所选范围统计；近7天和近30天可跨赛季。' }}</p></div>
      <div class="page-actions"><button v-if="tab !== 'history' && hasAnalytics" type="button" aria-haspopup="dialog" @click="statisticsDialog?.showModal()" aria-label="统计口径"><svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 7v.5"/></svg><span>统计口径</span></button><button :disabled="loading" :aria-busy="loading || undefined" @click="load" :aria-label="loading ? '读取中…' : '刷新数据'"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20 11a8 8 0 1 0-2.3 6.7M20 4v7h-7"/></svg><span>{{ loading ? '读取中…' : '刷新数据' }}</span></button></div>
    </header>

    <p v-if="rangeLimited && tab !== 'history'" class="error" role="alert">本时间范围对局过多，暂无法显示完整排行。请切换本赛季。</p>
    <section v-if="hasAnalytics && !rangeLimited" class="summary-strip" :class="{ expanded: showStats }">
      <article><small>有效排位</small><strong>{{ analytics.summary.matches }}</strong></article>
      <article><small>本赛季已定级玩家</small><small class="rank-short">已定级</small><strong>{{ analytics.summary.placedPlayers }}</strong></article>
      <button type="button" class="expand-stats" :aria-expanded="showStats" @click="showStats = !showStats">{{ showStats ? '收起' : '更多' }} <span aria-hidden="true">{{ showStats ? '−' : '+' }}</span></button>
      <article><small>活跃主宰</small><strong>{{ analytics.summary.activeMasters }}</strong></article>
      <article><small>最近计入对局</small><strong class="updated">{{ updatedAt }}</strong></article>
    </section>

    <section class="toolbar">
      <div class="tabs"><button :class="{ active: tab === 'players' }" :aria-pressed="tab === 'players'" @click="tab = 'players'">玩家榜</button><button :class="{ active: tab === 'masters' }" :aria-pressed="tab === 'masters'" @click="tab = 'masters'">主宰榜</button><button :class="{ active: tab === 'matchups' }" :aria-pressed="tab === 'matchups'" @click="tab = 'matchups'">对阵一览</button><button :class="{ active: tab === 'history' }" :aria-pressed="tab === 'history'" @click="tab = 'history'">历史荣誉</button></div>
      <div class="ranges"><button v-for="item in ranges" :key="item.id" :class="{ active: range === item.id }" :aria-pressed="range === item.id" :disabled="tab === 'history'" @click="range = item.id">{{ item.name }}</button></div>
      <button class="master-title-rules-button" type="button" @click="masterTitleRulesOpen = true">最强称号规则</button>
      <label v-if="tab === 'masters'" class="master-sort">主宰排序
        <select v-model="masterSort">
          <option v-for="item in sortOptions" :key="item.id" :value="item.id">{{ item.name }}</option>
        </select>
      </label>
      <input v-model="search" class="ranking-search" type="search" aria-label="搜索当前榜单" :placeholder="tab === 'players' ? '搜索玩家、段位或称号' : tab === 'history' ? '搜索赛季、玩家或称号' : '搜索主宰或最强玩家'">
      <button v-if="tab !== 'history'" type="button" class="rank-filter-open" aria-haspopup="dialog" @click="openFilters">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M3 6h9m4 0h5M3 17h4m4 0h10"/><circle cx="14" cy="6" r="2"/><circle cx="9" cy="17" r="2"/></svg>
        {{ headingScope }}<template v-if="filterSummary"> · {{ filterSummary }}</template> <span aria-hidden="true">⌄</span>
      </button>
      <div v-else class="rank-short-history" role="group" aria-label="查看历史荣誉">
        <button type="button" :aria-pressed="historyView === 'season'" @click="historyView = 'season'">按赛季</button>
        <button type="button" :aria-pressed="historyView === 'honor'" @click="historyView = 'honor'">按称号</button>
      </div>
    </section>
    <dialog ref="statisticsDialog" class="ranking-statistics-dialog" aria-labelledby="ranking-statistics-heading" @click.self="statisticsDialog?.close()">
      <header><h2 id="ranking-statistics-heading">统计口径</h2><button type="button" autofocus aria-label="关闭统计口径" @click="statisticsDialog?.close()">关闭</button></header>
      <div class="ranking-statistics-body"><StatisticsScope :summary="statisticsWindow" :sample="statisticsSample"/><ul><li v-for="item in statisticsScopeItems" :key="item">{{ item }}</li></ul></div>
    </dialog>

    <nav v-if="tab === 'players'" class="faction-filter"><button v-for="item in filters" :key="item.id" :class="{ active: faction === item.id }" :aria-pressed="faction === item.id" @click="faction = item.id">{{ item.name }}</button></nav>
    <dialog ref="filterDialog" class="rank-filter-dialog" aria-labelledby="rank-filters-title" @click.self="filterDialog?.close()">
      <form @submit.prevent="applyFilters">
        <header><h2 id="rank-filters-title">榜单筛选</h2><button type="button" aria-label="关闭筛选" @click="filterDialog?.close()">×</button></header>
        <fieldset><legend>统计范围</legend>
          <button v-for="item in ranges" :key="item.id" type="button" :aria-pressed="pendingRange === item.id" @click="pendingRange = item.id">{{ item.name }}</button>
        </fieldset>
        <fieldset v-if="tab === 'players'"><legend>派系</legend>
          <button v-for="item in filters" :key="item.id" type="button" :aria-pressed="pendingFaction === item.id" @click="pendingFaction = item.id">{{ item.name }}</button>
        </fieldset>
        <fieldset v-if="tab === 'masters'"><legend>主宰排序</legend>
          <button v-for="item in sortOptions" :key="item.id" type="button" :aria-pressed="pendingSort === item.id" @click="pendingSort = item.id">{{ item.name }}</button>
        </fieldset>
        <p v-if="hasAnalytics && !rangeLimited">活跃主宰 {{ analytics.summary.activeMasters }}　最近计入对局 {{ updatedAt }}</p>
        <footer>
          <button type="button" @click="filterDialog?.close(); masterTitleRulesOpen = true">最强称号规则　›</button>
          <button type="button" @click="pendingRange = 'season'; pendingFaction = ''; pendingSort = 'games'">重置</button>
          <button type="submit">查看榜单</button>
        </footer>
      </form>
    </dialog>
    <p v-if="error" class="error" role="alert" aria-live="assertive">{{ error }}</p>

    <section v-if="rangeLimited && tab !== 'history'" class="rank-panel empty">当前范围无法提供完整排行</section>
    <section v-else-if="tab === 'players'" v-horizontal-scroll-arrows="'玩家排行'" class="rank-panel player-table">
      <div class="thead"><span>排名</span><span>昵称</span><span>派系</span><span>段位</span><span>称号</span><span>最擅长主宰</span><span>{{ range === 'season' ? '七曜值' : '七曜净变化' }}</span><span>场次</span><span>战绩</span><span>胜率</span></div>
      <div v-for="row in visiblePlayers" :key="`${row.rank}-${row.username}-${row.faction}`" class="tr" :data-side="row.faction" :class="[`rank-${Math.min(row.rank, 4)}`, { 'is-me': row.username === platformState.account?.username }]">
        <b data-label="排名">#{{ row.rank }}</b>
        <strong class="player-name" data-label="昵称"><span class="username">{{ row.username }} <i v-if="row.username === platformState.account?.username" class="me-badge">我</i></span></strong>
        <span data-label="派系">{{ row.faction }}</span><span data-label="段位"><RankedIdentityBadge variant="tier" :faction="row.faction" :label="row.tier"/></span>
        <span class="title-list player-title-cell" data-label="称号"><RankedIdentityBadge v-for="title in row.titles" :key="title" :variant="titleVariant(title)" :faction="row.faction" :label="title"/><span v-if="!row.titles?.length">—</span></span>
        <span v-if="row.favoriteMasterId" class="player-master" data-label="最擅长主宰"><img class="player-master-avatar" data-ui-contract="ranking-master-avatar" :src="masterProfileUrl(row.favoriteMasterId)" loading="lazy" decoding="async" :alt="`${row.favoriteMasterName || row.favoriteMasterId}头像`"/><b>{{ row.favoriteMasterName || row.favoriteMasterId }}</b></span><span v-else data-label="最擅长主宰">—</span>
        <strong :data-label="range === 'season' ? '七曜值' : '七曜净变化'">{{ rankedText(row.displayValue) }}</strong><span data-label="场次">{{ row.wins + row.losses }}</span>
        <span data-label="战绩"><i>{{ row.wins }}</i>胜 <em>{{ row.losses }}</em>负</span><strong data-label="胜率">{{ percent((row.wins + row.losses) ? row.wins * 100 / (row.wins + row.losses) : 0) }}</strong>
        <span class="player-mobile-meta"><span>{{ row.faction }}</span><span>{{ row.wins + row.losses }} 场</span><span>{{ row.wins }}胜 {{ row.losses }}负</span><b>{{ percent((row.wins + row.losses) ? row.wins * 100 / (row.wins + row.losses) : 0) }}</b></span>
        <span v-if="row.titles.length || row.favoriteMasterId" class="player-mobile-extras">
          <span v-horizontal-scroll-arrows="'玩家称号'" class="mobile-title-strip"><RankedIdentityBadge v-for="title in row.titles" :key="title" :variant="titleVariant(title)" :faction="row.faction" :label="title"/><i v-if="!row.titles.length">暂无称号</i></span>
          <span v-if="row.favoriteMasterId" class="mobile-favorite-master"><img :src="masterProfileUrl(row.favoriteMasterId)" loading="lazy" decoding="async" :alt="`${row.favoriteMasterName || row.favoriteMasterId}头像`"/><b>{{ row.favoriteMasterName || row.favoriteMasterId }}</b></span>
        </span>
      </div>
      <div v-if="!visiblePlayers.length" class="empty" role="status"><span :class="{ 'l12-waiting': loading }">{{ loading ? '正在读取排位数据…' : '当前筛选下暂无完成定级的玩家' }}</span></div>
    </section>

    <section v-else-if="tab === 'masters'" v-horizontal-scroll-arrows="'主宰排行'" class="rank-panel master-table">
      <div class="thead"><span>排名</span><span>主宰</span><span title="近 30 日独立称号口径">最强玩家<small>近30日</small></span><span>场次</span><span>战绩</span><span>胜率</span><span>使用率</span><span>先手</span><span>后手</span></div>
      <div v-for="(row, index) in visibleMasters" :key="row.masterId" class="tr" :class="`rank-${Math.min(index + 1, 4)}`">
        <b data-label="排名">#{{ index + 1 }}</b>
        <span class="master-card" data-label="主宰"><img class="master-avatar" data-ui-contract="ranking-master-avatar" :src="masterProfileUrl(row.masterId)" loading="lazy" decoding="async" :alt="`${row.masterName}头像`"/><strong>{{ row.masterName }}<small>{{ row.masterId }}</small></strong></span>
        <span class="champion" data-label="最强玩家"><RankedIdentityBadge v-if="row.title" variant="master-title" :label="row.title"/><strong>{{ row.strongestPlayer || ui('尚未产生') }}</strong></span>
        <strong data-label="场次">{{ row.games }}</strong><span data-label="战绩"><i>{{ row.wins }}</i>胜 <em>{{ row.losses }}</em>负</span><b class="rate" data-label="胜率">{{ sampledPercent(row.winRate, row.games) }}</b><span data-label="使用率">{{ percent(row.usageRate) }}</span>
        <span data-label="先手">{{ sampledPercent(row.firstWinRate, row.firstGames) }}<small>{{ row.firstWins }}/{{ row.firstGames }}</small></span><span data-label="后手">{{ sampledPercent(row.secondWinRate, row.secondGames) }}<small>{{ row.secondWins }}/{{ row.secondGames }}</small></span>
      </div>
      <div v-if="!visibleMasters.length" class="empty" role="status"><span :class="{ 'l12-waiting': loading }">{{ loading ? '正在聚合主宰数据…' : '当前范围暂无主宰数据' }}</span></div>
    </section>

    <section v-else-if="tab === 'history'" class="history-panel">
      <button type="button" class="rank-history-rule" @click="masterTitleRulesOpen = true">最强称号规则</button>
      <header class="history-hero">
        <div><small>HONOR ARCHIVE</small><h2>历史荣誉</h2><p>按已结算赛季保存称号与派系最终值，历史名称和数值不会随当前配置变化。</p></div>
        <div class="history-view-switch" role="group" aria-label="历史荣誉视图">
          <button type="button" :class="{ active: historyView === 'season' }" :aria-pressed="historyView === 'season'" @click="historyView = 'season'">按赛季</button>
          <button type="button" :class="{ active: historyView === 'honor' }" :aria-pressed="historyView === 'honor'" @click="historyView = 'honor'">按称号</button>
        </div>
      </header>
      <div v-if="historySeasons.length" class="history-metrics" aria-label="历史荣誉摘要">
        <article><small>已结算赛季</small><strong>{{ historySeasonCount }}</strong></article>
        <article><small>历史称号记录</small><strong>{{ historyHonorCount }}</strong></article>
        <article><small>称号获得者</small><strong>{{ historyWinnerCount }}</strong></article>
        <article><small>最近结算</small><strong>{{ latestHistorySeason || '—' }}</strong></article>
      </div>
      <section v-if="historyView === 'season' && historySeasons.length" class="history-timeline" aria-label="按赛季查看历史荣誉">
        <article v-for="(season, seasonIndex) in historySeasons" :key="`${season.seasonName}-${seasonIndex}`" class="history-season-card" :class="{ latest: season.seasonName === latestHistorySeason }">
          <div class="history-season-marker"><b>{{ seasonIndex + 1 }}</b></div>
          <div class="history-season-content">
            <header><div><small>{{ season.seasonName === latestHistorySeason ? 'LATEST SETTLEMENT' : `SETTLEMENT ${String(historySeasons.length - seasonIndex).padStart(2, '0')}` }}</small><h3>{{ season.seasonName }}</h3></div><span>{{ season.honors.length }} 项荣誉</span></header>
            <div v-if="season.factions.length" class="history-faction-values"><span v-for="factionRow in season.factions" :key="factionRow.faction"><small>{{ rankedText(factionRow.faction) }}</small><b>{{ rankedText(factionRow.displayValue) }}</b></span></div>
            <div v-if="season.honors.length" class="history-season-honors">
              <article v-for="honor in season.honors" :key="`${honor.title}-${honor.seasonName}`" class="honor-card">
                <header><div class="honor-card-title"><img v-if="honor.masterId" class="honor-master-profile" :src="masterProfileUrl(honor.masterId)" loading="lazy" decoding="async" :alt="`${honor.title}主宰头像`"/><RankedIdentityBadge :variant="titleVariant(honor.title)" :faction="factionForHonor(honor.title) || honor.winners[0]?.faction" :label="honor.title"/></div><span>{{ honor.winners.length }} 位获得者</span></header>
                <div class="honor-winners"><span v-for="winner in honor.winners" :key="`${winner.username}-${winner.faction}`"><b>{{ winner.username }}</b><em>{{ rankedText(winner.faction) }}</em></span></div>
              </article>
            </div>
            <p v-else class="history-no-honor">本赛季暂无称号记录</p>
          </div>
        </article>
      </section>
      <section v-else-if="historyView === 'honor' && honorGroups.length" class="honor-groups" aria-label="按称号查看历史荣誉">
        <article v-for="group in honorGroups" :key="group.title" class="honor-group">
          <header><img v-if="group.masterId" class="honor-master-profile" :src="masterProfileUrl(group.masterId)" loading="lazy" decoding="async" :alt="`${group.title}主宰头像`"/><RankedIdentityBadge :variant="titleVariant(group.title)" :faction="group.faction" :label="group.title"/><span>{{ group.seasons.length }} 个赛季</span></header>
          <details v-for="(season, seasonIndex) in group.seasons" :key="`${group.title}-${season.seasonName}-${seasonIndex}`" class="honor-season history-season-details" :open="expandedHistorySeason(season.seasonName)">
            <summary>{{ season.seasonName }}<small>{{ season.winners.length }} 位获得者</small></summary>
            <div class="honor-winners"><span v-for="winner in season.winners" :key="`${winner.username}-${winner.faction}`"><b>{{ winner.username }}</b><em>{{ rankedText(winner.faction) }}</em></span></div>
          </details>
        </article>
      </section>
      <div v-if="!historySeasons.length" class="rank-panel empty">{{ query ? '没有符合搜索条件的历史荣誉或派系结算数值' : '尚无已结算的历史赛季荣誉' }}</div>
    </section>

    <section v-else class="matrix-panel">
      <header><div><small>MASTER MATCHUPS</small><h2>主宰对阵一览</h2><p>纵轴为我方、横轴为对方；有对局即显示胜率，少于 30 场使用较浅强弱色提醒样本偏少。先后手详情可悬停或点按查看。</p></div><span>当前 {{ matrixMasters.length }} 位主宰</span></header>
      <MasterMatchupMatrix :masters="matrixRows" :cells="matrixCells" compact-paging :minimum-sample="publicMasterSampleMinimum" low-sample-display="muted" :empty-text="loading ? '正在生成对阵矩阵…' : '当前范围暂无对阵数据'"/>
    </section>
    <RankedMasterTitleRulesModal v-model="masterTitleRulesOpen"/>
  </div>
</template>

<style scoped>
.ranking-page{min-height:100%;padding:28px clamp(16px,3vw,44px) 56px;font-family:'Microsoft YaHei','微软雅黑',sans-serif;color:#eef1ed}.page-head{display:flex;align-items:flex-end;justify-content:space-between;gap:20px}.page-head small,.matrix-panel header small{color:#53c3ca;font:900 14px monospace;letter-spacing:.18em}.page-head h1{margin:5px 0;font-size:30px}.page-head p,.matrix-panel header p{margin:0;color:#77858b;font-size:14px}.page-head button,.toolbar button,.faction-filter button{padding:10px 14px;border:1px solid #36434c;background:#091016;color:#879399;font-weight:900}.page-head button:disabled{opacity:.45}.summary-strip{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:8px;margin:20px 0 12px}.summary-strip article{display:grid;gap:4px;min-height:86px;padding:14px;border:1px solid #303e48;background:linear-gradient(135deg,#101a23,#0a1016)}.summary-strip small{color:#72828b;font:800 14px monospace}.summary-strip strong{color:#efd375;font-size:24px}.summary-strip strong.updated{font-size:14px}.summary-strip span{color:#697880;font-size:14px}.toolbar{display:grid;grid-template-columns:auto auto minmax(190px,1fr);align-items:center;gap:10px;padding:10px;border:1px solid #2f3b45;background:#0c141d}.tabs,.ranges,.faction-filter{display:flex}.toolbar button.active,.faction-filter button.active{border-color:#c7a64b;background:#392e13;color:#f6d978}.toolbar input{min-width:0;padding:10px 12px;border:1px solid #36434c;background:#070c11;color:#e7ecea}.faction-filter{width:max-content;margin:12px 0}.rank-panel{overflow:hidden;border:1px solid #35424a;background:#0a1118}.thead,.tr{display:grid;align-items:center;min-height:58px;padding:6px 18px;border-bottom:1px solid rgba(235,230,216,.09)}.player-table .thead,.player-table .tr{grid-template-columns:64px 1.6fr .65fr .8fr 1fr .8fr .65fr .45fr}.master-table .thead,.master-table .tr{grid-template-columns:58px 1.35fr 1.25fr .45fr .75fr .55fr .55fr .65fr .65fr}.thead{min-height:42px;padding-top:0;padding-bottom:0;color:#66757c;font-size:14px;font-weight:900}.tr{position:relative;font-size:14px}.tr:hover{background:#111c26}.tr>b:first-child{color:#d9dde1;font-size:15px}.tr.rank-1>b:first-child{color:#ffb239;text-shadow:0 0 12px #ff9f2c99}.tr.rank-2>b:first-child{color:#e1e8ef}.tr.rank-3>b:first-child{color:#c98d63}.tr i{font-style:normal}.tr em{color:#ee6c78;font-style:normal}.player-name{display:grid;justify-items:start;gap:7px}.username{font-size:14px}.title-list{display:flex;flex-direction:column;align-items:flex-start;gap:6px}.title-badge,.champion-title{position:relative;display:inline-flex!important;align-items:center;width:max-content;margin:0!important;border:1px solid #f1bd4a!important;border-radius:5px;background:linear-gradient(135deg,#b47716 0%,#6f3d08 48%,#3a1d02 100%)!important;color:#fff4b5!important;font-weight:900;letter-spacing:.04em;box-shadow:0 0 0 1px #5b3208,0 0 16px #e8a12f78,inset 0 1px #fff1a477;text-shadow:0 1px 2px #000}.title-badge{gap:5px;padding:5px 10px;font-size:14px!important}.title-badge i,.champion-title i{color:#fff0a0;filter:drop-shadow(0 0 4px #ffd047)}.master-card{display:flex;align-items:center;gap:9px}.master-avatar{width:40px;height:40px;border:1px solid #66747b;border-radius:50%;background:#080d11;object-fit:cover}.master-card strong,.master-card small,.champion strong,.master-table .tr>span>small{display:block}.master-card small,.master-table .tr>span>small{margin-top:3px;color:#687880;font:700 14px monospace}.champion{display:grid;justify-items:start;gap:6px}.champion-title{gap:7px;padding:6px 11px;font-size:14px!important}.champion-title i{font-size:14px}.champion>strong{padding-left:2px;color:#f8e4a2}.rate{color:#f0c86a}.matrix-panel{border:1px solid #35424a;background:#091018}.matrix-panel>header{display:flex;align-items:flex-end;justify-content:space-between;padding:16px;border-bottom:1px solid #35424a}.matrix-panel h2{margin:4px 0;font-size:18px}.matrix-panel header>span{color:#809098;font-size:14px}.empty{display:grid;min-height:280px;place-items:center;color:#738088}.error{padding:10px;border-left:3px solid #b83240;background:#251017;color:#e69aa1}
.master-table .thead small{display:block;color:#8b7a46;font-size:10px}
@media(max-width:1050px){.summary-strip{grid-template-columns:1fr 1fr}.toolbar{grid-template-columns:1fr}.tabs,.ranges{width:100%}.tabs button,.ranges button{flex:1}.player-table,.master-table{overflow:auto}.player-table .thead,.player-table .tr{min-width:880px}.master-table .thead,.master-table .tr{min-width:980px}}
@media(max-width:700px){.ranking-page{padding:18px 10px 40px}.page-head{align-items:flex-start;flex-direction:column}.summary-strip{grid-template-columns:1fr 1fr}.summary-strip strong{font-size:19px}.player-name{align-items:flex-start;flex-direction:column}}
.tr.is-me{background:linear-gradient(90deg,#122c32,#111824);box-shadow:inset 3px 0 #55c7ce}.me-badge{display:inline-grid;min-width:18px;height:18px;place-items:center;margin-left:5px;border-radius:50%;background:#55c7ce;color:#061012;font-size:14px;font-style:normal}
.history-panel{display:grid;gap:14px}.faction-final-totals,.honor-group{overflow:hidden;border:1px solid #35424a;background:#0a1118}.faction-final-totals>header,.honor-group>header{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:14px 16px;border-bottom:1px solid rgba(235,230,216,.09)}.faction-final-totals>header small{color:#53c3ca;font:900 12px monospace;letter-spacing:.14em}.faction-final-totals h2,.faction-final-totals h3,.honor-season h3{margin:0}.faction-final-totals h2{margin-top:3px;font-size:18px}.faction-final-totals>header>span,.honor-group>header>span{color:#77858b;font-size:13px}.faction-total-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,480px),1fr));gap:1px;background:#0a1118}.faction-total-grid article{min-width:0;padding:14px 16px;background:#0a1118}.faction-total-grid article>div{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;margin-top:12px}.faction-total-grid article span{display:grid;min-width:0;gap:4px;padding:10px;border:1px solid #2b3841;background:#0d1720}.faction-total-grid article small{color:#7d8b92}.faction-total-grid article b{overflow-wrap:anywhere;color:#efd375;font-size:17px}.honor-groups{display:grid;gap:12px}.honor-group>header{justify-content:flex-start}.honor-group>header>span{margin-left:auto}.honor-season{display:grid;grid-template-columns:minmax(120px,.35fr) minmax(0,1fr);gap:16px;padding:14px 16px;border-bottom:1px solid rgba(235,230,216,.09)}.honor-season:last-child{border-bottom:0}.honor-season h3{font-size:15px}.honor-winners{display:flex;min-width:0;flex-wrap:wrap;gap:8px}.honor-winners>span{display:flex;min-width:0;align-items:center;gap:7px;padding:7px 9px;border:1px solid #2f3d45;background:#0d1720}.honor-winners b{overflow-wrap:anywhere}.honor-winners em{color:#8e9ba0;font-size:12px;font-style:normal}
.page-actions{display:flex;gap:8px}.page-actions button:first-child{border-color:#a98d3f;color:#efd477}
.ranking-statistics-dialog{box-sizing:border-box;width:min(720px,calc(100vw - 32px));max-height:calc(100dvh - 32px);padding:0;border:1px solid #a98d3f;background:#0d151d;color:#eef1ed}.ranking-statistics-dialog[open]{display:flex;flex-direction:column}.ranking-statistics-dialog::backdrop{background:rgba(0,0,0,.76);backdrop-filter:blur(4px)}.ranking-statistics-dialog>header{display:flex;flex:none;align-items:center;justify-content:space-between;gap:12px;padding:16px;border-bottom:1px solid #35454e}.ranking-statistics-dialog h2{margin:0;font-size:20px}.ranking-statistics-body{min-height:0;overflow-y:auto;padding:16px;overflow-wrap:anywhere}.ranking-statistics-body ul{margin:16px 0 0;padding-left:22px;line-height:1.7}.ranking-statistics-body li+li{margin-top:10px}
.player-table .thead,.player-table .tr{grid-template-columns:56px minmax(110px,.9fr) .55fr .65fr minmax(150px,1.25fr) minmax(130px,1fr) .8fr .45fr .68fr .58fr}
.master-avatar{border-radius:0}
.player-table{overflow-x:auto}.player-title-cell{align-content:center}.player-title-cell>span{color:#697880}.player-master{display:flex;align-items:center;gap:8px;min-width:0}.player-master-avatar{width:34px;height:34px;flex:0 0 34px;border:1px solid #66747b;border-radius:0;background:#080d11;object-fit:cover}.player-master b{overflow:hidden;font-size:14px;text-overflow:ellipsis;white-space:nowrap}
@media(max-width:1050px){.player-table .thead,.player-table .tr{min-width:1180px}}
.toolbar{display:flex;flex-wrap:wrap}.toolbar .tabs,.toolbar .ranges{flex:none}.toolbar .ranking-search{flex:0 1 360px;width:clamp(220px,24vw,380px);margin-left:auto}.toolbar .master-title-rules-button{flex:none}

.ranking-page{--ranking-master-avatar:44px}.player-table .tr,.master-table .tr{min-height:68px;padding-block:7px}.master-avatar,.player-master-avatar{box-sizing:border-box;width:var(--ranking-master-avatar);height:var(--ranking-master-avatar);min-width:var(--ranking-master-avatar);max-width:var(--ranking-master-avatar);flex:0 0 var(--ranking-master-avatar);border-radius:0;object-fit:cover}
@media(max-width:520px){.ranking-page{--ranking-master-avatar:28px;padding:14px 10px 32px}.page-head{gap:6px}.page-head small,.matrix-panel header small{font-size:10.5px;letter-spacing:.13em}.page-head h1{margin:3px 0;font-size:24px}.page-head p,.matrix-panel header p{font-size:12px}.page-head button,.toolbar button,.faction-filter button{min-height:44px;padding:7px 9px;font-size:12px}.summary-strip{gap:6px;margin:13px 0 9px}.summary-strip article{min-height:68px;gap:2px;padding:9px}.summary-strip small,.summary-strip span{font-size:11px}.summary-strip strong{font-size:17px}.summary-strip strong.updated{font-size:11px}.toolbar{gap:7px;padding:8px}.toolbar input{min-height:44px;padding:7px 9px;font-size:12px}.toolbar .ranking-search{flex-basis:100%;width:100%;margin-left:0}.faction-filter{max-width:100%;margin:8px 0;overflow-x:auto}.faction-filter button{flex:0 0 auto}.thead,.tr{min-height:45px;padding:5px 10px;font-size:12px}.thead{min-height:34px;font-size:11px}.tr>b:first-child,.username,.title-badge,.champion-title{font-size:12px!important}.title-badge{gap:3px;padding:3px 6px}.master-card small,.master-table .tr>span>small,.player-master b{font-size:11px}.matrix-panel>header{gap:8px;padding:10px}.matrix-panel h2{margin:2px 0;font-size:15px}.matrix-panel header>span{font-size:11px}.player-table .thead,.player-table .tr{min-width:920px}.master-table .thead,.master-table .tr{min-width:820px}.empty{min-height:190px;font-size:12px}.error{padding:8px;font-size:12px}}
@media(max-width:700px){.toolbar .tabs{display:grid;grid-template-columns:1fr 1fr;width:100%}.toolbar .ranges{display:grid;grid-template-columns:repeat(3,1fr);width:100%}.toolbar .master-title-rules-button,.toolbar .ranking-search{width:100%;flex-basis:100%;margin-left:0}.faction-filter{display:grid;width:100%;grid-template-columns:repeat(4,minmax(0,1fr));gap:5px;overflow:visible}.faction-filter button{min-width:0;padding-inline:5px}.player-table,.master-table,.honor-table{overflow:visible;border:0;background:transparent}.player-table .thead,.master-table .thead,.honor-table .thead{display:none}.player-table .tr,.master-table .tr,.honor-table .tr{box-sizing:border-box;display:grid;min-width:0!important;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px 12px;margin-bottom:8px;padding:12px;border:1px solid #35424a;background:#0a1118}.player-table .tr>*,.master-table .tr>*,.honor-table .tr>*{min-width:0;overflow-wrap:anywhere}.player-table .tr>[data-label],.master-table .tr>[data-label],.honor-table .tr>[data-label]{display:block}.player-table .tr>.title-list[data-label],.honor-table .tr>.title-list[data-label]{display:flex;flex-direction:column;align-items:flex-start;gap:6px}.player-table .tr>[data-label]::before,.master-table .tr>[data-label]::before,.honor-table .tr>[data-label]::before{content:attr(data-caption);display:block;margin-bottom:4px;color:#65757d;font-size:10px;font-weight:900}.player-table .tr>[data-label="称号"],.player-table .tr>[data-label="最擅长主宰"],.master-table .tr>[data-label="最强玩家"],.honor-table .tr>[data-label="获得称号"]{grid-column:1/-1}.player-table .title-list,.master-table .champion,.honor-table .title-list{align-items:flex-start}.player-table .player-master b{white-space:normal;text-overflow:clip}.player-table .ranked-identity-badge,.master-table .ranked-identity-badge,.honor-table .ranked-identity-badge{max-width:100%}}
.player-mobile-meta,.player-mobile-extras{display:none}
@media(max-width:700px){
  .summary-strip{display:flex;overflow-x:auto;scroll-snap-type:x proximity}.summary-strip article{min-width:118px;min-height:66px;scroll-snap-align:start}
  .toolbar button,.faction-filter button,.toolbar input,.page-head button{min-height:var(--l12-site-hit,44px)}
  .player-table .tr{display:grid;min-height:112px!important;grid-template-columns:36px minmax(0,1fr) auto auto!important;grid-template-rows:32px 20px 34px;gap:3px 7px;margin-bottom:6px;padding:8px!important}
  .player-table .tr> :nth-child(1){grid-area:1/1/3/2;align-self:center;font-size:14px!important}
  .player-table .tr> :nth-child(2){grid-area:1/2/2/3;align-self:center}
  .player-table .tr> :nth-child(4){grid-area:1/3/2/4;align-self:center}
  .player-table .tr> :nth-child(7){grid-area:1/4/2/5;align-self:center;color:#efd375;font-size:12px;text-align:right;white-space:nowrap}
  .player-table .tr> :nth-child(3),.player-table .tr> :nth-child(5),.player-table .tr> :nth-child(6),.player-table .tr> :nth-child(8),.player-table .tr> :nth-child(9),.player-table .tr> :nth-child(10){display:none!important}
  .player-table .tr>[data-label]::before{display:none!important}
  .player-table .tr> :nth-child(7)::before{display:block!important;margin-bottom:2px;font-size:10px;white-space:nowrap}
  .player-mobile-meta{display:block!important;grid-area:2/2/3/5;color:#7f8c92;font-size:11px;white-space:nowrap}
  .player-mobile-extras{display:flex!important;grid-area:3/1/4/5;min-width:0;align-items:center;justify-content:space-between;gap:7px;overflow:hidden}
  .mobile-title-strip{display:flex;min-width:0;align-items:center;gap:4px;overflow-x:auto;scrollbar-width:none}.mobile-title-strip :deep(.ranked-identity-badge){flex:0 0 auto;max-height:28px;font-size:11px}.mobile-title-strip>b,.mobile-title-strip>i{flex:0 0 auto;color:#76848a;font-size:11px;font-style:normal}
  .mobile-favorite-master{display:flex;max-width:38%;flex:0 0 auto;align-items:center;gap:4px}.mobile-favorite-master img{width:26px;height:26px;object-fit:cover}.mobile-favorite-master b{overflow:hidden;font-size:11px;text-overflow:ellipsis;white-space:nowrap}
  .master-table .tr,.honor-table .tr{gap:5px 9px;padding:9px}.master-table .tr>[data-label]::before,.honor-table .tr>[data-label]::before{font-size:11px}
}
@media(max-width:700px){.faction-total-grid{grid-template-columns:1fr}.faction-final-totals>header,.honor-group>header{align-items:flex-start;padding:11px 12px}.faction-total-grid article{padding:12px}.faction-total-grid article>div{gap:5px}.faction-total-grid article span{padding:8px}.faction-total-grid article b{font-size:14px}.honor-season{grid-template-columns:1fr;gap:8px;padding:11px 12px}.honor-winners{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:6px}.honor-winners>span{justify-content:space-between}}
@media(max-width:420px){.faction-total-grid article>div,.honor-winners{grid-template-columns:1fr}.faction-final-totals>header>span,.honor-group>header>span{font-size:11px}}
.faction-total-grid .history-season-details{min-width:0;padding:0;background:#0a1118}.history-season-details>summary{cursor:pointer;list-style:none;font-size:15px;font-weight:900}.history-season-details>summary::-webkit-details-marker{display:none}.history-season-details>summary::after{content:'▾';float:right;color:#8e9ba0}.history-season-details:not([open])>summary::after{content:'▸'}.faction-total-grid .history-season-details>summary{padding:14px 16px}.faction-total-values{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;padding:0 16px 14px}.faction-total-values span{display:grid;min-width:0;gap:4px;padding:10px;border:1px solid #2b3841;background:#0d1720}.faction-total-values small{color:#7d8b92}.faction-total-values b{overflow-wrap:anywhere;color:#efd375;font-size:17px}.honor-season.history-season-details{display:block}.honor-season>summary{padding:0}.honor-season .honor-winners{margin-top:10px}.honor-master-profile{width:42px;height:42px;flex:0 0 42px;border:1px solid #66747b;object-fit:cover}.honor-group>header>:deep(.ranked-identity-badge){min-width:0}.honor-group>header>span{white-space:nowrap}
@media(max-width:700px){.faction-total-values{gap:5px;padding:0 12px 12px}.faction-total-values span{padding:8px}.faction-total-values b{font-size:14px}.honor-master-profile{width:34px;height:34px;flex-basis:34px}}
@media(max-width:420px){.faction-total-values{grid-template-columns:repeat(3,minmax(0,1fr))}}
.history-hero{display:flex;align-items:flex-end;justify-content:space-between;gap:18px;padding:18px 20px;border:1px solid #35424a;background:linear-gradient(120deg,#111d27,#0a1118 70%)}
.history-hero small{color:#53c3ca;font:900 12px monospace;letter-spacing:.16em}.history-hero h2{margin:4px 0;font-size:22px}.history-hero p{margin:0;color:#819098;font-size:13px}.history-view-switch{display:flex;flex:none;gap:6px}.history-view-switch button{min-height:40px;padding:8px 13px;border:1px solid #36434c;background:#091016;color:#89979c;font-weight:900}.history-view-switch button.active{border-color:#d1ae55;background:#3a2d12;color:#f6d978}
.history-metrics{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:8px}.history-metrics article{display:grid;gap:5px;min-height:70px;padding:12px 14px;border:1px solid #2b3943;background:#0b151e}.history-metrics small{color:#75858c;font-size:12px}.history-metrics strong{overflow-wrap:anywhere;color:#efd375;font-size:19px}
.history-timeline{position:relative;display:grid;gap:14px;padding-left:28px}.history-timeline::before{position:absolute;top:10px;bottom:10px;left:10px;width:1px;background:linear-gradient(#d2ab4c,#34444d 45%,#1d2a32);content:''}.history-season-card{position:relative;min-width:0;border:1px solid #35424a;background:#0a1118}.history-season-card.latest{border-color:#a98d3f;box-shadow:0 0 0 1px #6c5525,0 10px 30px #0003}.history-season-marker{position:absolute;top:18px;left:-28px;display:grid;width:20px;height:20px;place-items:center;border:1px solid #586872;border-radius:50%;background:#0a1118;color:#aebbc0;font-size:10px}.history-season-card.latest .history-season-marker{border-color:#efd375;background:#5b4313;color:#fff1b1}.history-season-content{min-width:0;padding:16px 18px}.history-season-content>header{display:flex;align-items:flex-start;justify-content:space-between;gap:14px}.history-season-content>header small{color:#778b92;font:900 11px monospace;letter-spacing:.12em}.history-season-card.latest .history-season-content>header small{color:#e5bf5c}.history-season-content h3{margin:4px 0 0;font-size:20px}.history-season-content>header>span{color:#829198;font-size:12px;white-space:nowrap}.history-faction-values{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;margin-top:14px}.history-faction-values span{display:grid;gap:4px;min-width:0;padding:9px 10px;border:1px solid #2b3841;background:#0d1720}.history-faction-values small{color:#7c8b91}.history-faction-values b{overflow-wrap:anywhere;color:#efd375;font-size:16px}.history-season-honors{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:8px;margin-top:12px}.honor-card{min-width:0;padding:11px 12px;border:1px solid #303f48;background:#0d1720}.honor-card>header{display:flex;align-items:flex-start;justify-content:space-between;gap:8px}.honor-card>header>span{color:#849399;font-size:11px;white-space:nowrap}.honor-card .honor-winners{margin-top:9px}.history-no-honor{margin:12px 0 0;color:#718087;font-size:13px}.honor-groups{grid-template-columns:repeat(auto-fit,minmax(300px,1fr));align-items:start}.honor-group>header{min-height:56px}.honor-group>header>span{white-space:nowrap}.honor-season summary{display:flex;justify-content:space-between;gap:8px;color:#dfe7e7;font-weight:900;cursor:pointer}.honor-season summary small{color:#7d8d93;font-size:11px;font-weight:600;white-space:nowrap}.honor-season[open] summary{color:#f0d27b}.honor-season .honor-winners{grid-column:1/-1;margin-top:10px}
@media(max-width:700px){.history-hero{display:grid;gap:12px;padding:14px}.history-hero h2{font-size:19px}.history-hero p{font-size:12px;line-height:1.55}.history-view-switch{width:100%}.history-view-switch button{flex:1;min-height:44px}.history-metrics{grid-template-columns:repeat(2,minmax(0,1fr));gap:6px}.history-metrics article{min-height:60px;padding:9px}.history-metrics small{font-size:11px}.history-metrics strong{font-size:16px}.history-timeline{gap:8px;padding-left:18px}.history-timeline::before{left:6px}.history-season-marker{left:-18px;width:14px;height:14px;font-size:8px}.history-season-content{padding:12px}.history-season-content h3{font-size:16px}.history-season-content>header>span{font-size:11px}.history-faction-values{gap:4px;margin-top:10px}.history-faction-values span{padding:7px 6px}.history-faction-values small{font-size:10px}.history-faction-values b{font-size:13px}.history-season-honors{grid-template-columns:1fr;gap:6px;margin-top:8px}.honor-card{padding:9px}.honor-groups{grid-template-columns:1fr;gap:8px}.honor-group>header{padding:11px 12px}.honor-season{display:block;padding:11px 12px}.honor-season .honor-winners{margin-top:9px}.honor-winners>span{padding:6px 7px}.honor-winners b{font-size:12px}.honor-winners em{font-size:11px}}
.honor-card-title{display:flex;min-width:0;align-items:center;gap:8px}.honor-card-title .honor-master-profile{width:30px;height:30px;flex-basis:30px}

.ranking-page .summary-strip{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:0;overflow:visible;margin:16px 0 8px;background:linear-gradient(105deg,#19333eeb,#102029b0);border-block:1px solid #7bcacc24}
.summary-strip article{min-width:0;min-height:0;gap:3px;border:0;background:none;padding:12px 18px}
.summary-strip article+article,.summary-strip button+article{border-left:1px solid #8bbec425}
.summary-strip small,.page-head p,.thead,.ranking-page .player-mobile-meta{color:#a8bdc6}
.summary-strip strong{font-size:21px;font-variant-numeric:tabular-nums}
.summary-strip .updated{align-self:center}
.expand-stats{display:none}
.ranking-page .toolbar{border:0;background:#101d25a8;padding:0;gap:8px}
.ranking-page :is(.toolbar,.faction-filter,.page-head) button{border:0;background:transparent;color:#b3c7cd;font-size:14px;min-height:44px;margin:0}
.ranking-page :is(.toolbar,.faction-filter) button.active{color:#eaf9f9;box-shadow:inset 0 -2px #60d1d5;background:linear-gradient(transparent,#36979f30)}
.ranking-page :is(.toolbar,.faction-filter,.page-head) button:enabled:hover{background-color:#73c9cb15;color:white}
.ranking-page .toolbar input{flex:1 1 195px;max-width:320px;border:0;border-bottom:1px solid #69939c91;background:#07121680}
.ranking-page .toolbar .ranges{border-inline-start:1px solid #8ac0cd33}
.ranking-page .master-title-rules-button,.ranking-page .page-actions button:first-child{color:#e1c88e}
.ranking-page .faction-filter{margin-block:5px;gap:0}
.ranking-page .rank-panel{border:0}
.ranking-page .player-table .tr{font-variant-numeric:tabular-nums}
.player-table .tr.rank-1>b:first-child{color:#f5d58d;text-shadow:none}
@media(min-width:701px){
 .player-table :is(.tr,.thead)>:nth-child(n+7):nth-child(-n+10){text-align:right;justify-self:end;font-variant-numeric:tabular-nums}
}
@media(max-width:700px){
 .ranking-page .page-head{display:grid;grid-template-columns:1fr auto;align-items:center;gap:4px}
 .ranking-page .page-head>div:first-child{display:contents}
 .page-head small{grid-column:1/-1}
 .page-head p{grid-column:1/-1;grid-row:3;line-height:1.5}
 .ranking-page .page-actions{grid-column:2;grid-row:2;display:flex;width:auto;gap:2px}
 .ranking-page .page-actions button{padding-inline:7px;font-size:13px;width:auto}
 .ranking-page .summary-strip{grid-template-columns:minmax(0,1fr) minmax(0,1.25fr) 60px;margin:9px 0 5px}
 .ranking-page .summary-strip article{padding:8px 10px;min-height:0;gap:1px}
 .summary-strip small{font-size:12px}
 .summary-strip strong{font-size:18px}
 .summary-strip .expand-stats{display:block;border:0;background:transparent;color:#98d9dc;font-size:13px;min-height:44px}
 .summary-strip:not(.expanded) article:nth-of-type(n+3){display:none}
 .summary-strip article:nth-of-type(3){border-left:0}
 .summary-strip article:last-child{grid-column:2/-1}
 .ranking-page .toolbar{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:2px 6px;background:transparent}
 .ranking-page .toolbar .tabs{grid-column:1/-1;grid-template-columns:repeat(4,minmax(0,1fr));gap:0}
 .ranking-page .toolbar .ranges{border:0;gap:0}
 .ranking-page :is(.toolbar,.faction-filter) button{font-size:13px;padding:6px 3px;min-width:0}
 .ranking-page .toolbar .master-title-rules-button{width:auto;padding-inline:8px}
 .ranking-page .toolbar :is(.ranking-search,.master-sort){grid-column:1/-1;max-width:none;width:100%;margin:0}
 .ranking-page .player-table .tr{border:0;border-bottom:1px solid #aac7cd26;margin:0;background:#101e27b8}
 .ranking-page .player-table .tr.is-me{background:linear-gradient(90deg,#20434aab,#14232ada);box-shadow:inset 3px 0 #67ccce}
 .ranking-page .player-mobile-meta{font-size:12px;white-space:normal}
}
@media(max-width:700px){
 .ranking-page .player-table .tr:not(:has(.player-mobile-extras)){min-height:78px!important;grid-template-rows:auto auto!important;row-gap:3px}
}
</style>
<style src="./rankings.css"></style>
<style src="./rankings.mobile.css"></style>
