<script setup lang="ts">
import AnalyticsCard from './AnalyticsCard.vue'
import AnalyticsSort from './AnalyticsSort.vue'
import { rankRows } from './analyticsOrder'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import CardHandScope from './CardHandScope.vue'
import CardEffectEvidence from './CardEffectEvidence.vue'
import { directionMinimum, queryMinimum, sampledRate, hasHandGroups, handRate, handCoverage, handDifference, canCompareHand } from './cardHandMetrics'
import CardImage from '@/l12/CardImage.vue'
import { loadDeckCatalog, type DeckCard } from '@/l12/decks'
import SingleCardPicker, { type SingleCardPickerItem } from '@/l12/SingleCardPicker.vue'
import PagedCollection from './PagedCollection.vue'
import AdminMasterAnalyticsPanel from './AdminMasterAnalyticsPanel.vue'
import AnalyticsVersionScope from './AnalyticsVersionScope.vue'
import AnalyticsOutcomes, { outcomeLabel } from './AnalyticsOutcomes.vue'
import StatisticsScope from './StatisticsScope.vue'
import ScopedDisasterAnalytics from './ScopedDisasterAnalytics.vue'
import {
  adminApi, adminStudyDate, adminSample, authState, platformState, hasPermission,
  getEffectiveOperationsPolicy,
  type AdminAnalyticsConfidenceInterval,
  type AdminCardAnalyticsBreakdown,
  type AdminCardAnalyticsDetail,
  type AdminCardAnalyticsItem,
  type AdminCardAnalyticsPage,
  type AdminMatchSummary,
} from '@/l12/platform'

type AnalyticsTab = 'single' | 'list' | 'master'
type AnalyticsRange = 'all' | '7d' | '30d' | 'season' | 'custom'
type CardSortKey = 'name' | 'sampleSize' | 'inclusionRate' | 'winRate' | 'gih' | 'iwd' | 'coverage'

const emit = defineEmits<{ notice: [message: string]; openMatch: [matchId: string] }>()
const page = ref<AdminCardAnalyticsPage>({ items: [], total: 0 })
const detail = ref<AdminCardAnalyticsDetail | null>(null)
const cards = ref<DeckCard[]>([])
const props = defineProps<{ initial?: import('./balanceOverview').BalanceTarget }>()
const activeTab = ref<AnalyticsTab>('list')
if (props.initial) activeTab.value = props.initial.view === 'single' ? 'single' : props.initial.view === 'list' ? 'list' : 'master'
const detailSections = ['表现', '使用', '构筑', '对阵', '历史', '证据'] as const
const detailSection = ref<typeof detailSections[number]>('表现')
let disposed = false
const range = ref<AnalyticsRange>('30d')
const currentSeason = ref<{ id: string; name: string } | null>(null)
const pickerOpen = ref(false)
type MasterFilter = 'masterId' | 'opponentMasterId'
const masterPickerTarget = ref<MasterFilter | null>(null)
const selectedCardId = ref('')
const listSearch = ref('')
const listPage = ref(1)
const listPageSize = 20
const sortKey = ref<CardSortKey>('sampleSize')
const sortDirection = ref<'asc' | 'desc'>('desc')
const loading = ref(false)
const detailLoading = ref(false)
const listLoaded = ref(false)
const detailLoaded = ref(false)
const localError = ref('')
// ⑧-b：样本不足是"有卡但样本不够"，与"没有这张卡"是两件事，不能共用一条 404 文案。
const detailReason = computed(() => {
  if (detail.value?.reason !== 'insufficient-sample') return ''
  const observed = detail.value.summary?.sampleSize ?? 0
  const threshold = queryMinimum(filters.value.minimumSample)
  return `样本不足：当前筛选下仅收录 ${observed} 份，未达到门槛 ${threshold} 份；下方切片与对局列表按约定留空。`
})
function factsLabel(item: AdminCardAnalyticsItem) {
  if (!hasHandGroups(item)) return item.factsLoaded === false ? '分组未加载' : '分组不可用'
  return canCompareHand(item, minimum.value) ? '两组达标' : '上手对照不足'
}
const exporting = ref(false)
const beijing = props.initial?.scope.beijing === true
function utcDateInput(value: Date) {
  if (beijing) value = new Date(value.getTime() + 8 * 3600000)
  return value.toISOString().slice(0, 10)
}
const today = adminStudyDate()
const thirtyDayStart = new Date(today.getTime() - 29 * 86400000)
const filters = ref({
  beijing, mode: 'ranked', from: utcDateInput(thirtyDayStart), to: utcDateInput(today), masterId: '', opponentMasterId: '',
  excludeOutcomes: '', initiative: '', rulesVersion: '', effectVersion: 'current', seasonId: '', minimumSample: 10,
})
if (props.initial) {
  Object.assign(filters.value, props.initial.scope)
  if (props.initial.masterId) filters.value.masterId = props.initial.masterId
  range.value = props.initial.scope.seasonId ? 'season' : 'custom'
  if (activeTab.value === 'single') selectedCardId.value = props.initial.id || ''
}
type CardAppliedScope = {
  range: AnalyticsRange
  seasonName: string
  search: string
  query: {
    beijing: boolean
    mode: string
    from: string
    to: string
    masterId: string
    opponentMasterId: string
    initiative: string
    rulesVersion: string
    effectVersion: string
    seasonId: string
    minimumSample: number
    excludeOutcomes: string
  }
}
const listAppliedScope = ref<CardAppliedScope | null>(null)
const detailAppliedScope = ref<CardAppliedScope | null>(null)

const cardById = computed(() => new Map(cards.value.map(card => [card.id, card])))
const masterOptions = computed(() => cards.value
  .filter(card => card.cardType === 'master')
  .sort((left, right) => left.nameZh.localeCompare(right.nameZh, 'zh-CN')))
const masterPickerItems = computed<SingleCardPickerItem[]>(() => masterOptions.value.map(card => ({
  id: card.id, cardId: card.id, cardImageId: card.id, number: card.number, name: card.nameZh, nameZh: card.nameZh,
  cardType: card.cardType, faction: card.faction, product: card.product, imageUrl: card.imageUrl, detailCard: card,
})))
const selectedCatalogCard = computed(() => cardById.value.get(selectedCardId.value || detail.value?.summary.cardId || ''))
const summaryMetrics = computed<NonNullable<AdminCardAnalyticsPage['summary']>>(() => page.value.summary || {})
const activeCardScope = computed(() => activeTab.value === 'single' ? detailAppliedScope.value : listAppliedScope.value)
const minimum = computed(() => directionMinimum(activeCardScope.value?.query.minimumSample ?? filters.value.minimumSample))
const cardScopeSummary = computed(() => {
  const scope = activeCardScope.value
  if (!scope) return ''
  if (scope.range === 'season') return `本赛季 · ${scope.seasonName || scope.query.seasonId || '赛季名称未返回'}`
  if (scope.range === 'all') return '全部已记录时间（无日期限制）'
  const dates = `${scope.query.from || '未设置开始日'} 至 ${scope.query.to || '未设置结束日'}`
  const current = utcDateInput(new Date())
  const open = (!scope.query.from || scope.query.from <= current) && (!scope.query.to || scope.query.to >= current)
  return (scope.range === 'custom' ? '自定义区间 · ' : '') + dates + (open ? ' · 今日未结束' : '')
})
const cardScopeSample = computed(() => activeTab.value === 'single' && detail.value
  ? `${detail.value.summary.sampleSize} 份携带参赛方 · ${detail.value.summary.includedMatches} 场`
  : typeof summaryMetrics.value.sampleSize === 'number' && typeof summaryMetrics.value.eligibleMatches === 'number'
    ? `${summaryMetrics.value.sampleSize} 份参赛方 · ${summaryMetrics.value.eligibleMatches} 场有效排位`
    : listAppliedScope.value ? `已返回 ${page.value.total} 张卡牌 · 服务端未返回样本汇总` : '')
const cardScopeItems = computed(() => {
  const query = activeCardScope.value?.query
  if (!query) return []
  return [
    '统计单位为参赛方 × 对局；只计入已结束、胜负明确、卡效版本有效且有精确赛后构筑快照的排位。',
    query.effectVersion.startsWith('env:') ? '按已核准的平衡环境汇总，携带对照仍按具体卡效版本分层。'
      : query.effectVersion === 'environment' ? '使用查询时的当前平衡环境，未归组的构建只看自身。'
      : query.effectVersion === 'current' ? '仅纳入当前构建的卡效版本。'
      : query.effectVersion === 'all' ? '全部已记录版本仅供跨版本描述性观察。' : '仅纳入指定卡效版本。',
    `运营规则版本为 ${query.rulesVersion || '全部已记录版本'}，先后手：${query.initiative === 'first' ? '先手' : query.initiative === 'second' ? '后手' : '全部，切片分别展示'}。`,
    '无样本或低样本不代表记录丢失；切换版本会改变纳入范围。版本分布按实际开局计算。跨版本汇总不作平衡变化结论。',
    `作废、暂扣及禁用或删除账号的对局不计。清单至少携带 ${query.minimumSample} 份。各项胜率至少 ${minimum.value} 份，对照组也须达标。方向判断还需区间支持，不把低样本相关性写成因果。`,
  ]
})
const maximumTiming = computed(() => Math.max(1, ...(detail.value?.turnDistribution || [])
  .flatMap(bucket => [bucket.firstDrawSamples, bucket.firstPlaySamples])))
const maximumQuantity = computed(() => Math.max(1, ...(detail.value?.quantityDistribution || [])
  .map(bucket => bucket.sampleSize)))
const axisOrder = ref('')
const splitOrder = ref('')
const splits = computed(()=>rankRows(detail.value?.breakdowns || [],splitOrder.value,{
  samples:x=>x.sampleSize, eligible:x=>x.eligibleSampleSize, wins:x=>x.wins,
  win:x=>x.sampleSize>=minimum.value ? x.winRate : null
}))
const axes = computed(()=>{
  const rows = new Set<string>(), columns = new Set<string>()
  const totals = new Map<string,{samples:number; wins:number}>()
  for(const cell of detail.value?.matchups || []){
    rows.add(cell.masterId)
    columns.add(cell.opponentMasterId)
    const t=totals.get(cell.masterId) ?? {samples:0,wins:0}
    totals.set(cell.masterId,{samples:t.samples+cell.sampleSize,wins:t.wins+cell.wins})
  }
  // Opponent-only masters have no carrier rate. Retain the rectangular grid.
  const ids=rankRows([...new Set([...rows,...columns])],axisOrder.value,{
    samples:id=>totals.get(id)?.samples,
    win:id=>{const t=totals.get(id); return t && t.samples>=minimum.value ? t.wins/t.samples : null}
  })
  return {rows:ids.filter(id=>rows.has(id)), columns:axisOrder.value ? ids.filter(id=>columns.has(id)) : [...columns]}
})
const matchupRows = computed(()=>axes.value.rows)
const matchupColumns = computed(()=>axes.value.columns)

function percent(value?: number | null) {
  if (typeof value !== 'number' || !Number.isFinite(value)) return '—'
  return `${(value * 100).toFixed(1)}%`
}
function signedPercent(value?: number | null) {
  if (typeof value !== 'number' || !Number.isFinite(value)) return '—'
  return `${value >= 0 ? '+' : ''}${(value * 100).toFixed(1)}`
}
function confidenceLabel(value?: AdminAnalyticsConfidenceInterval | null, signed = false) {
  if (!value) return '—'
  return `${signed ? signedPercent(value.low) : percent(value.low)} – ${signed ? signedPercent(value.high) : percent(value.high)}`
}
function ratio(value: number, total: number) { return total > 0 ? Math.min(1, Math.max(0, value / total)) : 0 }
function coverageLabel(value: AdminCardAnalyticsItem['coverage'] | AdminCardAnalyticsDetail['coverage']) {
  if (!value) return '暂无覆盖说明'
  if (value.inferredFacts || value.inferredDeckSnapshots) return '含历史推断数据'
  if (value.partialFacts) return '含部分记录'
  return value.exactFacts ? '有精确记录' : '缺少事实记录'
}
function metricLabel(metric: string) {
  return ({ inclusion: '构筑收录', draw: '首次抽到', play: '从手牌打出', activation: '效果发动', settlement: '结算状态', 'all-card-facts': '全部卡牌事实' } as Record<string, string>)[metric] || metric
}
function observedLabel(metric: string, count: number) {
  const coverage = detail.value?.summary.usage?.metrics.find(item => item.metric === metric)
  return count > 0 ? `${count} 份已记录` : coverage?.coverageStatus === 'complete' ? '0 份' : '未记录／未知'
}
function observedPercent(metric: string, count: number, total: number) {
  const coverage = detail.value?.summary.usage?.metrics.find(item => item.metric === metric)
  return count > 0 || coverage?.coverageStatus === 'complete' ? percent(ratio(count, total)) : '—'
}
function modeLabel(mode: string) {
  return ({ '': '全部模式', ranked: '排位', casual: '休闲', friendly: '好友房', tournament: '赛事' } as Record<string, string>)[mode] || mode
}
function masterLabel(masterId?: string | null) {
  if (!masterId || masterId === 'unknown') return '未知主宰'
  return cardById.value.get(masterId)?.nameZh || masterId
}
function dateLabel(value?: string | null) {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString('zh-CN',
    { hour12: false, timeZone: beijing ? 'Asia/Shanghai' : 'UTC' }) + (beijing ? ' 北京时间' : ' UTC')
}
function resultText(item: AdminCardAnalyticsItem) {
  if (isLowSample(item)) return `携带不足 ${minimum.value} 份，暂不展示胜率`
  if (!hasHandGroups(item)) return factsLabel(item)
  if (!item.gnsSamples) return '暂无确认未上手样本，无法比较胜率'
  if (!canCompareHand(item, minimum.value)) return `两组各需 ${minimum.value} 份样本，暂不比较`
  const interval = item.inHandWinRateDeltaConfidence
  if (!interval) return '缺少差值区间，暂不判断方向'
  if (interval.low > 0) return '上手组胜率较高，仅描述关联'
  if (interval.high < 0) return '上手组胜率较低，仅描述关联'
  return '上手胜率差区间跨零，方向未确定'
}
function isLowSample(item: AdminCardAnalyticsItem) {
  return item.sampleSize < minimum.value
}
function resultTone(item: AdminCardAnalyticsItem) {
  if (isLowSample(item) || !canCompareHand(item, minimum.value) || !item.inHandWinRateDeltaConfidence) return 'neutral'
  return deltaTone(item.inHandWinRateDeltaConfidence)
}
function comparable(item: AdminCardAnalyticsItem) {
  const groups = item.comparison
  return !!groups && groups.carriedSamples >= minimum.value && groups.comparisonSamples >= minimum.value
}
function comparisonTone(item: AdminCardAnalyticsItem) {
  if (!comparable(item) || item.comparison?.delta == null) return 'neutral'
  const interval = item.comparison?.uncertainty
  if (interval?.status !== 'available' || interval.low == null || interval.high == null) return 'neutral'
  return deltaTone({ low: interval.low, high: interval.high })
}
function deltaTone(value?: AdminAnalyticsConfidenceInterval | null) {
  if (!value) return 'unavailable'
  return value.low > 0 ? 'positive' : value.high < 0 ? 'negative' : 'neutral'
}
function dimensionLabel(value: string) {
  return ({ mode: '模式', master: '使用方主宰', 'opponent-master': '对方主宰', initiative: '先后手', 'rules-version': '运营规则版本', 'effect-version': '卡效版本', season: '赛季' } as Record<string, string>)[value] || value
}
function dimensionValue(row: AdminCardAnalyticsBreakdown) {
  if (row.dimension === 'mode') return modeLabel(row.value)
  if (row.dimension === 'master' || row.dimension === 'opponent-master') return masterLabel(row.value)
  if (row.dimension === 'initiative') return row.value === 'first' ? '先手' : row.value === 'second' ? '后手' : '未知'
  if (row.dimension === 'season' && row.value === 'unassigned') return '未记录赛季'
  return row.value
}
function matchupCell(masterId: string, opponentMasterId: string) {
  return detail.value?.matchups.find(row => row.masterId === masterId && row.opponentMasterId === opponentMasterId)
}
function recentMatchup(match: AdminMatchSummary) {
  return match.players.map(player => masterLabel(player.masterId)).join(' 对阵 ')
}
function recentResult(match: AdminMatchSummary) {
  const owner = match.players.find(player => player.result === 'win')
  if (owner) return `${masterLabel(owner.masterId)}获胜`
  return match.players.every(player => player.result === 'draw') ? '平局' : '已结算'
}

let listRequest = 0
let detailRequest = 0
function analyticsQuery() { return { ...filters.value, minimumSample: queryMinimum(filters.value.minimumSample) } }
function verifyCardVersion(requested: string, applied?: string | null) {
  if (requested === 'all' ? applied != null
    : requested === 'environment' ? !applied || ['all', 'environment', 'current'].includes(applied)
    : requested === 'current' ? applied?.startsWith('env:') : applied !== requested)
    throw new Error('卡效版本与返回范围不一致，请重新查询')
}
function verifyOutcomeScope(requested: string, applied?: string) {
  if ((applied || '') !== requested) throw new Error('结束原因筛选与返回范围不一致，请重新查询')
}
function serverSort() {
  return ({ name: 'card', sampleSize: 'sample-size', inclusionRate: 'inclusion-rate', winRate: 'win-rate', gih: 'gih', iwd: 'iwd', coverage: 'coverage' } as Record<CardSortKey, string>)[sortKey.value]
}
function applyRange(next: AnalyticsRange) {
  range.value = next
  filters.value.seasonId = ''
  filters.value.from = ''
  filters.value.to = ''
  const now = adminStudyDate()
  if (next === 'season') {
    filters.value.seasonId = currentSeason.value?.id || ''
    return
  }
  if (next === 'all') return
  const days = next === '7d' ? 7 : 30
  filters.value.from = utcDateInput(new Date(now.getTime() - (days - 1) * 86400000))
  filters.value.to = utcDateInput(now)
}
function applyCustomDates() {
  range.value = 'custom'
  filters.value.seasonId = ''
}
function chooseCard(card: SingleCardPickerItem) {
  pickerOpen.value = false
  detailSection.value = '表现'
  selectedCardId.value = card.id
  detail.value = null
  detailAppliedScope.value = null
  void selectCard(card.id)
}
function chooseMasterFilter(card: SingleCardPickerItem) {
  const target = masterPickerTarget.value
  if (!target || card.cardType !== 'master' || cardById.value.get(card.id)?.cardType !== 'master') return
  filters.value[target] = card.id
  masterPickerTarget.value = null
}
function clearMasterFilter(target: MasterFilter) { filters.value[target] = '' }
function setSort(next: CardSortKey) {
  if (sortKey.value === next) sortDirection.value = sortDirection.value === 'asc' ? 'desc' : 'asc'
  else {
    sortKey.value = next
    sortDirection.value = next === 'name' ? 'asc' : 'desc'
  }
  listPage.value = 1
  void loadAnalytics()
}
function sortMarker(key: CardSortKey) { return sortKey.value === key ? (sortDirection.value === 'asc' ? ' ↑' : ' ↓') : '' }
function ariaSort(key: CardSortKey) {
  if (sortKey.value !== key) return 'none'
  return sortDirection.value === 'asc' ? 'ascending' : 'descending'
}
function switchTab(next: AnalyticsTab) {
  clearFiltersReload()
  localError.value = ''
  activeTab.value = next
  if (next === 'list' && !listLoaded.value && !loading.value) void loadAnalytics()
  if (next === 'single' && selectedCardId.value && !detailLoaded.value && !detailLoading.value) void selectCard()
}
function openCard(cardId: string) {
  clearFiltersReload()
  activeTab.value = 'single'
  detailSection.value = '表现'
  void selectCard(cardId)
}
function changeListPage(next: number) { listPage.value = next; void loadAnalytics() }
async function loadAnalytics() {
  const request = ++listRequest
  const query = analyticsQuery()
  const search = listSearch.value.trim()
  const nextScope: CardAppliedScope = { query, range: range.value, search,
    seasonName: query.seasonId === currentSeason.value?.id ? currentSeason.value?.name || '' : '' }
  page.value = { items: [], total: 0 }
  listAppliedScope.value = null
  listLoaded.value = false
  loading.value = true
  try {
    const next = await adminApi.cardAnalytics({ ...query, search, page: listPage.value,
      limit: listPageSize, sort: serverSort(), direction: sortDirection.value })
    if (request !== listRequest) return
    verifyOutcomeScope(query.excludeOutcomes, next.summary?.outcomes?.excluded)
    verifyCardVersion(query.effectVersion, next.summary?.versionScope?.appliedEffectVersion)
    page.value = next
    listAppliedScope.value = nextScope
    listLoaded.value = true
  } catch (error) {
    if (request === listRequest) {
      listLoaded.value = false
      localError.value = error instanceof Error ? error.message : '卡牌数据加载失败'
    }
  } finally { if (request === listRequest) loading.value = false }
}
async function selectCard(cardId = selectedCardId.value) {
  if (!cardId) return
  localError.value = ''
  selectedCardId.value = cardId
  const request = ++detailRequest
  const query = analyticsQuery()
  const nextScope: CardAppliedScope = { query, range: range.value, search: listSearch.value.trim(),
    seasonName: query.seasonId === currentSeason.value?.id ? currentSeason.value?.name || '' : '' }
  detail.value = null
  detailAppliedScope.value = null
  detailLoaded.value = false
  detailLoading.value = true
  try {
    const next = await adminApi.cardAnalyticsDetail(cardId, query)
    if (request === detailRequest) {
      if (next.summary?.cardId !== cardId) throw new Error('单卡数据与查询对象不匹配，请重新读取')
      verifyOutcomeScope(query.excludeOutcomes, next.outcomes?.excluded)
      verifyCardVersion(query.effectVersion, next.versionScope?.appliedEffectVersion)
      detail.value = next
      detailAppliedScope.value = nextScope
      detailLoaded.value = true
    }
  }
  catch (error) {
    if (request === detailRequest) {
      detail.value = null
      detailLoaded.value = false
      localError.value = error instanceof Error ? error.message : '卡牌数据详情加载失败'
    }
  } finally { if (request === detailRequest) detailLoading.value = false }
}
function reloadList() { clearFiltersReload(); listPage.value = 1; void loadAnalytics() }

const filtersReloadDelay = 300
const csvMaxPages = 50
let filtersReloadTimer: ReturnType<typeof setTimeout> | undefined
function clearFiltersReload() {
  if (filtersReloadTimer === undefined) return
  if (typeof globalThis.clearTimeout === 'function') globalThis.clearTimeout(filtersReloadTimer)
  filtersReloadTimer = undefined
}
function discardInFlight() {
  ++listRequest
  ++detailRequest
  listAppliedScope.value = null
  detailAppliedScope.value = null
  detail.value = null
  page.value = { items: [], total: 0 }
  listPage.value = 1
  loading.value = false
  detailLoading.value = false
  listLoaded.value = false
  detailLoaded.value = false
  localError.value = ''
}
function reloadActive() {
  clearFiltersReload()
  localError.value = ''
  if (activeTab.value === 'master') return
  if (activeTab.value === 'single') { if (selectedCardId.value) void selectCard(); return }
  reloadList()
}
function scheduleFiltersReload() {
  clearFiltersReload()
  // 无计时器的脚本宿主直接跳过调度，避免防抖抛出而掩盖其余断言。
  if (typeof globalThis.setTimeout !== 'function') return
  filtersReloadTimer = globalThis.setTimeout(() => { filtersReloadTimer = undefined; reloadActive() }, filtersReloadDelay)
}
watch(filters, () => { discardInFlight(); scheduleFiltersReload() }, { deep: true, flush: 'post' })
watch(listSearch, () => {
  if (activeTab.value !== 'list') return
  discardInFlight()
  scheduleFiltersReload()
}, { flush: 'post' })
watch([() => platformState.account?.id, () => platformState.account?.permissionVersion, () => platformState.token, () => authState.verified], () => {
  clearFiltersReload()
  discardInFlight()
  pickerOpen.value = false
  masterPickerTarget.value = null
}, { flush: 'sync' })
onBeforeUnmount(() => { disposed = true; clearFiltersReload(); discardInFlight() })

function csvCell(value: string) { return /[",\r\n]/.test(value) ? `"${value.replace(/"/g, '""')}"` : value }
function downloadCsv(filename: string, rows: string[][]) {
  const content = rows.map(row => row.map(csvCell).join(',')).join('\r\n')
  const link = document.createElement('a')
  link.href = URL.createObjectURL(new Blob([`\ufeff${content}`], { type: 'text/csv;charset=utf-8' }))
  link.download = adminSample.revision ? '验收样本-' + filename : filename
  link.click()
  URL.revokeObjectURL(link.href)
}
async function exportListCsv() {
  const scope = listAppliedScope.value
  if (!scope || exporting.value) return
  exporting.value = true
  localError.value = ''
  try {
    const rows: AdminCardAnalyticsItem[] = []
    const versions = summaryMetrics.value.versionScope
    const versionName = scope.query.effectVersion === 'all' ? '全部版本'
      : scope.query.effectVersion === 'current' ? '当前构建'
      : scope.query.effectVersion === 'environment' ? '当前平衡环境'
      : scope.query.effectVersion.startsWith('env:') ? '已核准平衡环境' : '指定版本'
    let reportedTotal = 0
    for (let pageNumber = 1; pageNumber <= csvMaxPages; pageNumber++) {
      const next = await adminApi.cardAnalytics({ ...scope.query, search: scope.search, page: pageNumber,
        limit: listPageSize, sort: serverSort(), direction: sortDirection.value })
      if (listAppliedScope.value !== scope) return
      verifyOutcomeScope(scope.query.excludeOutcomes, next.summary?.outcomes?.excluded)
      if (JSON.stringify(next.summary?.versionScope) !== JSON.stringify(versions))
        throw new Error('导出期间版本覆盖变化，请刷新清单后重新导出')
      if (next.summary?.eligibleMatches !== summaryMetrics.value.eligibleMatches)
        throw new Error('导出期间样本量变化，请刷新清单后重新导出')
      rows.push(...next.items)
      reportedTotal = next.total
      if (!next.items.length || rows.length >= reportedTotal) break
    }
    const start = scope.query.from || (scope.query.seasonId ? '赛季' : '不限')
    const end = scope.query.to || (scope.query.seasonId ? '赛季' : '不限')
    downloadCsv(`卡牌数据清单-${beijing ? '北京' : 'UTC'}开局日-${start}-${end}.csv`, [
      ['卡牌ID', '卡牌名称', '收录率', '携带胜率', '上手胜率', '确认未上手胜率', '上手胜率差（百分点）',
        '携带样本', '已上手', '确认未上手', '状态未知', '未正式开打', '有效覆盖率', '样本提示', '结论',
        '归日口径', '查询起日', '查询止日', '版本范围', '实际卡效版本数', '环境最早开局 UTC', '环境最晚开局 UTC', '对局资格', '纳入排位局数'],
      ...rows.map(item => [
        item.cardId, cardById.value.get(item.cardId)?.nameZh || item.cardId,
        percent(item.inclusionRate), sampledRate(item.winRate, item.sampleSize, minimum.value), handRate(item, 'gih', minimum.value), handRate(item, 'gns', minimum.value),
        handDifference(item, minimum.value), String(item.sampleSize),
        ...[item.gihSamples, item.gnsSamples, item.unknownHandSamples, item.notStartedSamples]
          .map(n => hasHandGroups(item) ? String(n) : '—'),
        handCoverage(item), factsLabel(item), resultText(item),
        beijing ? '北京开局日' : 'UTC 开局日', start, end,
        versions?.appliedEffectVersion ? versionName + ' ' + versions.appliedEffectVersion : versionName,
        String(versions?.environment.versions ?? '—'), versions?.environment.firstUtc ?? '—', versions?.environment.lastUtc ?? '—',
        outcomeLabel(scope.query.excludeOutcomes), String(summaryMetrics.value.eligibleMatches ?? '—'),
      ]),
    ])
    if (reportedTotal > rows.length) emit('notice', `导出达到 ${rows.length} 行上限（共 ${reportedTotal} 行），请缩小筛选范围后再导出`)
  } catch (error) {
    localError.value = error instanceof Error ? error.message : '卡牌清单导出失败'
  } finally { exporting.value = false }
}

onMounted(async () => {
  const initial = listRequest
  const [catalogResult, policyResult] = await Promise.allSettled([loadDeckCatalog(), adminSample.info
    ? Promise.resolve({ season: { id: adminSample.info.season, name: '验收赛季' } }) : getEffectiveOperationsPolicy()])
  if (disposed) return
  if (catalogResult.status === 'fulfilled') cards.value = catalogResult.value
  else emit('notice', catalogResult.reason instanceof Error ? catalogResult.reason.message : '卡牌图鉴加载失败')
  if (policyResult.status === 'fulfilled') {
    currentSeason.value = { id: policyResult.value.season.id, name: policyResult.value.season.name }
  } else emit('notice', '当前赛季读取失败；其余时间范围仍可使用')
  if (activeTab.value === 'list' && initial === listRequest) void loadAnalytics()
  if (activeTab.value === 'single' && initial === listRequest && !detailLoaded.value && !detailLoading.value) void selectCard()
})
</script>

<template>
  <section class="card-analytics">
    <header class="module-header">
      <div><small>排位卡牌仪表盘</small><h2>卡牌数据</h2><p>查看卡牌收录、胜率和实际使用表现。</p></div>
      <div v-if="activeTab !== 'master'" class="hand-actions">
        <CardHandScope :minimum="minimum" :sources="activeTab === 'single' ? detail?.handSources : null" />
        <button :disabled="loading || detailLoading" @click="reloadActive()">{{ loading || detailLoading ? '刷新中…' : '刷新数据' }}</button>
      </div>
    </header>

    <p v-if="detailReason" class="panel-note" role="status">{{ detailReason }}</p>
    <p v-if="localError" class="panel-error" role="alert" data-read-state="error"><span>{{ localError }}</span><button type="button" @click="localError = ''">关闭</button></p>

    <nav class="module-tabs" aria-label="卡牌数据视图">
      <button :class="{ active: activeTab === 'list' }" @click="switchTab('list')">卡牌数据清单</button>
      <button :class="{ active: activeTab === 'single' }" @click="switchTab('single')">单卡仪表盘</button>
      <button :class="{ active: activeTab === 'master' }" @click="switchTab('master')">主宰</button>
    </nav>

    <AdminMasterAnalyticsPanel v-if="activeTab === 'master'" :initial="props.initial" @notice="emit('notice', $event)"/>
    <section v-else class="filter-panel" aria-label="卡牌数据筛选">
      <label v-if="activeTab === 'list'" class="search">清单搜索<input v-model="listSearch" type="search" placeholder="卡名、编号或 ID" @keyup.enter="reloadList()"/></label>
      <div class="master-filter master-picker-filter"><span>使用方主宰</span><div><button type="button" aria-label="选择使用方主宰" @click="masterPickerTarget = 'masterId'"><CardImage v-if="filters.masterId" :card-id="filters.masterId" :legacy-url="cardById.get(filters.masterId)?.imageUrl" :alt="masterLabel(filters.masterId)" intent="thumb"/><span>{{ filters.masterId ? `${masterLabel(filters.masterId)} · ${filters.masterId}` : '全部主宰' }}</span></button><button v-if="filters.masterId" type="button" aria-label="清除使用方主宰筛选" @click="clearMasterFilter('masterId')">清除</button></div></div>
      <button v-if="activeTab === 'single'" class="card-choice" type="button" @click="pickerOpen = true">
        分析卡牌
      </button>
      <fieldset class="range-filter"><legend>{{ beijing ? '北京开局日' : 'UTC 开局日' }}</legend><button type="button" :class="{ active: range === 'all' }" @click="applyRange('all')">全部</button><button type="button" :class="{ active: range === '7d' }" @click="applyRange('7d')">近 7 天</button><button type="button" :class="{ active: range === '30d' }" @click="applyRange('30d')">近 30 天</button><button type="button" :class="{ active: range === 'season' }" :disabled="!currentSeason" @click="applyRange('season')">{{ currentSeason ? `本赛季 · ${currentSeason.name}` : '本赛季读取中' }}</button></fieldset>
      <label>卡效版本<select v-model="filters.effectVersion" aria-label="卡效版本"><option value="current">当前构建</option><option value="environment">当前平衡环境</option><option value="all">全部已记录版本</option><option v-if="filters.effectVersion !== 'all' && filters.effectVersion !== 'current' && filters.effectVersion !== 'environment'" :value="filters.effectVersion">{{ filters.effectVersion.startsWith('env:') ? '平衡环境 ' + filters.effectVersion.slice(4) : '指定卡效版本' }}</option></select></label>
      <div class="master-picker-filter"><span>对方主宰</span><div><button type="button" aria-label="选择对方主宰" @click="masterPickerTarget = 'opponentMasterId'"><CardImage v-if="filters.opponentMasterId" :card-id="filters.opponentMasterId" :legacy-url="cardById.get(filters.opponentMasterId)?.imageUrl" :alt="masterLabel(filters.opponentMasterId)" intent="thumb"/><span>{{ filters.opponentMasterId ? `${masterLabel(filters.opponentMasterId)} · ${filters.opponentMasterId}` : '全部主宰' }}</span></button><button v-if="filters.opponentMasterId" type="button" aria-label="清除对方主宰筛选" @click="clearMasterFilter('opponentMasterId')">清除</button></div></div>
      <label>先后手<select v-model="filters.initiative"><option value="">全部</option><option value="first">先手</option><option value="second">后手</option></select></label>
      <label>运营规则版本<input v-model.trim="filters.rulesVersion" placeholder="全部运营规则"/></label>
      <label>最小参赛方样本<input v-model.number="filters.minimumSample" type="number" min="1" max="1000"/></label>
      <label>自定义开始日期<input v-model="filters.from" type="date" aria-label="自定义开始日期" @change="applyCustomDates()"/></label>
      <label>自定义结束日期<input v-model="filters.to" type="date" aria-label="自定义结束日期" @change="applyCustomDates()"/></label>
    </section>
    <AnalyticsVersionScope v-if="activeTab !== 'master' && activeCardScope"
      :scope="activeTab === 'single' ? detail?.versionScope : summaryMetrics.versionScope"
      :beijing="beijing" :mode="activeCardScope.query.effectVersion" :subject="activeTab === 'single' ? '携带该卡' : '排位环境'"
      @select="filters.effectVersion = $event" />
    <StatisticsScope v-if="activeTab !== 'master' && activeCardScope" :summary="cardScopeSummary" :sample="cardScopeSample" :items="cardScopeItems"/>
    <AnalyticsOutcomes v-if="activeTab !== 'master' && (activeCardScope || filters.excludeOutcomes)"
      :data="activeTab === 'single' ? detail?.outcomes : summaryMetrics.outcomes" :excluded="filters.excludeOutcomes"
      :comparison="activeTab === 'single' ? '携带该卡' : '当前参赛方'" :minimum="minimum"
      @apply="filters.excludeOutcomes = $event" />
    <div v-if="activeTab === 'list' && listAppliedScope" class="scope-summary">
      <article><small>有效已结束排位</small><b>{{ summaryMetrics.eligibleMatches ?? 0 }}</b><span>已排除无效、错误与无明确胜者的记录</span></article>
      <article><small>参赛方样本</small><b>{{ summaryMetrics.sampleSize ?? 0 }}</b><span>统计单位：参赛方 × 对局</span></article>
      <article><small>达到门槛的卡牌</small><b>{{ page.total }}</b><span>符合当前筛选范围</span></article>
      <article><small>胜率门槛</small><b>每组 {{ minimum }} 份</b><span>不足时保留样本量</span></article>
    </div>

    <section v-if="activeTab === 'list'" class="card-list panel-shell">
      <header><div><b>卡牌数据清单</b><span>当前筛选结果</span></div><button type="button" class="export" :disabled="!listLoaded || exporting" @click="exportListCsv()">{{ exporting ? '正在导出…' : '导出 CSV' }}</button></header>
      <p class="scroll-hint card-list-hint">窄屏可横向滚动表格查看全部列</p>
      <PagedCollection :items="page.items" :page-size="listPageSize" :server-page="listPage" :server-total="page.total" :busy="loading" label="卡牌数据清单" @page="changeListPage">
        <template #default="{ items }">
          <div class="card-table-scroll" tabindex="0" aria-label="卡牌数据清单表格，可横向滚动">
            <table class="card-table">
              <caption>卡牌数据清单：当前筛选与排序下的收录率、胜率、上手胜率差、有效覆盖率与样本</caption>
              <thead><tr>
                <th scope="col" :aria-sort="ariaSort('name')"><button type="button" @click="setSort('name')">卡牌{{ sortMarker('name') }}</button></th>
                <th scope="col" :aria-sort="ariaSort('inclusionRate')"><button type="button" @click="setSort('inclusionRate')">收录率{{ sortMarker('inclusionRate') }}</button></th>
                <th scope="col" :aria-sort="ariaSort('winRate')"><button type="button" @click="setSort('winRate')">携带胜率{{ sortMarker('winRate') }}</button></th>
                <th scope="col" :aria-sort="ariaSort('gih')"><button type="button" @click="setSort('gih')">上手胜率{{ sortMarker('gih') }}</button></th>
                <th scope="col" :aria-sort="ariaSort('iwd')"><button type="button" @click="setSort('iwd')">上手胜率差{{ sortMarker('iwd') }}<small>百分点</small></button></th>
                <th scope="col" class="coverage-col" :aria-sort="ariaSort('coverage')"><button type="button" @click="setSort('coverage')">有效覆盖率{{ sortMarker('coverage') }}</button></th>
                <th scope="col" :aria-sort="ariaSort('sampleSize')"><button type="button" @click="setSort('sampleSize')">参赛方样本{{ sortMarker('sampleSize') }}</button></th>
              </tr></thead>
              <tbody>
                <tr v-for="item in items" :key="item.cardId" class="card-row" :data-low-sample="isLowSample(item)" @click="openCard(item.cardId)">
                  <th scope="row"><button class="card-cell" type="button" @click.stop="openCard(item.cardId)"><CardImage :card-id="item.cardId" :legacy-url="cardById.get(item.cardId)?.imageUrl" :alt="cardById.get(item.cardId)?.nameZh || item.cardId" intent="thumb"/><span><b>{{ cardById.get(item.cardId)?.nameZh || item.cardId }}</b><small>{{ item.cardId }}</small><small v-if="isLowSample(item)" class="low-sample-tag">样本不足</small></span></button></th>
                  <td>{{ percent(item.inclusionRate) }}</td><td>{{ sampledRate(item.winRate, item.sampleSize, minimum) }}</td>
                  <td>{{ handRate(item, 'gih', minimum) }}<small v-if="hasHandGroups(item)">上手 {{ item.gihSamples }}</small></td>
                  <td :data-tone="resultTone(item)">{{ handDifference(item, minimum) }}<small v-if="hasHandGroups(item)">确认未上手 {{ item.gnsSamples }}</small></td>
                  <td>{{ handCoverage(item) }}<small v-if="hasHandGroups(item)">未知 {{ item.unknownHandSamples }}</small></td>
                  <td>{{ item.sampleSize }}<small v-if="hasHandGroups(item)">未开打 {{ item.notStartedSamples }}</small></td>
                </tr>
              </tbody>
            </table>
          </div>
        </template>
      </PagedCollection>
      <p v-if="loading" class="empty" role="status" data-read-state="loading">正在读取卡牌清单…</p>
      <p v-else-if="!page.items.length && listLoaded" class="empty">已加载完成：当前筛选下没有卡牌达到样本门槛</p>
      <p v-else-if="!page.items.length && localError" class="empty">清单加载失败，已在上方提示；可点击“刷新数据”重试</p>
      <p v-else-if="!page.items.length" class="empty">尚未加载卡牌清单：修改任一筛选会在 300 毫秒后自动加载，也可点击“刷新数据”</p>
    </section>

      <main v-else-if="activeTab === 'single'" class="analysis-detail panel-shell">
        <div v-if="detailLoading" class="empty" role="status">正在读取卡牌数据…</div>
        <template v-else-if="detail">
          <header class="card-heading">
            <CardImage :card-id="detail.summary.cardId" :legacy-url="selectedCatalogCard?.imageUrl" :alt="selectedCatalogCard?.nameZh || detail.summary.cardId" intent="detail" eager/>
            <div><small>{{ detail.summary.cardId }} · {{ selectedCatalogCard?.faction || '未知阵营' }}</small><h3>{{ selectedCatalogCard?.nameZh || detail.summary.cardId }}</h3><p>{{ detail.summary.sampleSize }} 份参赛方样本 / {{ detail.summary.includedMatches }} 场</p><em class="conclusion-strip" :data-tone="resultTone(detail.summary)">{{ resultText(detail.summary) }}</em></div>
          </header>
          <nav class="detail-sections" aria-label="单卡分析分组">
            <button v-for="section in detailSections" :key="section" type="button" :aria-pressed="section === detailSection" @click="detailSection = section">{{ section }}</button>
            <button type="button" @click="switchTab('list')">返回清单</button>
          </nav>
          <section v-if="detailSection === '表现'" class="key-metrics" aria-label="核心指标">
            <article><small>构筑收录率</small><b>{{ percent(detail.summary.inclusionRate) }}</b><span>{{ detail.summary.sampleSize }} / {{ detail.summary.eligibleSampleSize }} 份参赛方</span></article>
            <article><small>携带胜率（GP WR）</small><b>{{ sampledRate(detail.summary.winRate, detail.summary.sampleSize, minimum) }}</b><span>{{ detail.summary.wins }} 胜 / {{ detail.summary.sampleSize }} 份</span></article>
            <article><small>上手胜率</small><b>{{ handRate(detail.summary, 'gih', minimum) }}</b><span v-if="hasHandGroups(detail.summary)">{{ detail.summary.gihWins }} 胜 / 已上手 {{ detail.summary.gihSamples }} 份</span></article>
            <article><small>上手胜率差（百分点）</small><b :data-tone="resultTone(detail.summary)">{{ handDifference(detail.summary, minimum) }}</b><span v-if="hasHandGroups(detail.summary)">确认未上手胜率 {{ handRate(detail.summary, 'gns', minimum) }} · {{ detail.summary.gnsWins }} 胜 / {{ detail.summary.gnsSamples }} 份</span></article>
          </section>
          <div class="hand-status" v-if="hasHandGroups(detail.summary)">
            <b>有效覆盖率 {{ handCoverage(detail.summary) }}</b>
            <span>可判定 {{ detail.summary.handCoverageSamples }} / {{ detail.summary.sampleSize }} 份</span>
            <span>状态未知 {{ detail.summary.unknownHandSamples }} 份</span>
            <span>未正式开打 {{ detail.summary.notStartedSamples }} 份</span>
            <button @click="detailSection = '证据'">核查样本与关联对局</button>
          </div>

          <section v-if="detailSection === '使用'" class="behavior-metrics" aria-label="真实使用指标">
            <article title="只统计收录该卡的赛后构筑快照"><small>平均携带数量ⓘ</small><b>{{ detail.summary.averageQuantity.toFixed(2) }}</b><span>收录构筑中的平均张数</span></article>
            <article title="同主宰、同卡效版本、同对方主宰、同先后手的未携带参赛方"><small>同条件未携带基线</small><b>{{ comparable(detail.summary) ? percent(detail.summary.baselineWinRate) : '—' }}</b><span v-if="comparable(detail.summary) && detail.summary.winRateDelta != null" :data-tone="comparisonTone(detail.summary)">调整差 {{ signedPercent(detail.summary.winRateDelta) }} 个百分点 · 不代表因果</span><span v-else>{{ detail.summary.comparison ? '对照样本不足' : '无可核对的对照组' }}</span></article>
            <article><small>记录到抽取</small><b>{{ observedPercent('draw', detail.summary.drawnSamples, detail.summary.sampleSize) }}</b><span>{{ observedLabel('draw', detail.summary.drawnSamples) }} / 收录样本</span></article>
            <article><small>记录到手牌打出</small><b>{{ observedPercent('play', detail.summary.playedSamples, detail.summary.sampleSize) }}</b><span>{{ observedLabel('play', detail.summary.playedSamples) }} / 收录样本</span></article>
          </section>
          <CardEffectEvidence v-if="detailSection === '使用'" :key="detail.summary.cardId" :item="detail.summary" :name="selectedCatalogCard?.nameZh" />

          <details v-if="detailSection === '表现'" open class="dashboard-panel diagnostic-fold" aria-label="样本可靠性">
            <summary><b>样本可靠性</b><span>展开查看玩家集中度与可比较样本</span></summary>
            <div class="coverage-grid">
              <article><b>独立对局</b><span>{{ detail.summary.sampleStructure?.distinctMatches ?? '—' }} 场</span></article>
              <article><b>可识别独立玩家</b><span>{{ detail.summary.sampleStructure?.distinctPlayers ?? '—' }} 人</span><small>身份缺失样本 {{ detail.summary.sampleStructure?.anonymousPlayerSamples ?? '—' }} 份</small></article>
              <article><b>最大单人样本占比</b><span>{{ percent(detail.summary.sampleStructure?.maximumPlayerContributionRate) }}</span></article>
              <article><b>可比较样本</b><span>携带 {{ detail.summary.comparison?.carriedSamples ?? '—' }} / 未携带 {{ detail.summary.comparison?.comparisonSamples ?? '—' }} 份</span><small>对照不足排除 {{ detail.summary.comparison?.excludedIncludedSamples ?? '—' }} 份携带样本</small></article>
            </div>
          </details>

          <div v-if="detailSection === '构筑' || detailSection === '使用'" class="dashboard-pair distributions">
            <section v-if="detailSection === '构筑'" class="dashboard-panel">
              <header><div><h3>携带数量分布</h3><p>按赛后构筑记录统计。</p></div></header>
              <div v-if="detail.quantityDistribution.length" class="quantity-bars">
                <article v-for="bucket in detail.quantityDistribution" :key="bucket.quantity"><b>{{ bucket.quantity }} 张</b><i><span :style="{ width: `${ratio(bucket.sampleSize, maximumQuantity) * 100}%` }"/></i><em>{{ bucket.sampleSize }} 份 · 胜率 {{ sampledRate(bucket.winRate, bucket.sampleSize, minimum) }}</em></article>
              </div>
              <div v-else class="empty compact">没有精确携带数量</div>
            </section>
            <section v-else class="dashboard-panel">
              <header><div><h3>首次抽到／打出回合</h3><p>只显示完整记录的首次时点。</p></div><div class="legend"><span class="draw">抽到</span><span class="play">打出</span></div></header>
              <div v-if="detail.turnDistribution.length" class="turn-chart">
                <article v-for="bucket in detail.turnDistribution" :key="bucket.turn"><b>回合 {{ bucket.turn }}</b><div><i class="draw" :style="{ width: `${ratio(bucket.firstDrawSamples, maximumTiming) * 100}%` }"/><span>{{ bucket.firstDrawSamples }}</span></div><div><i class="play" :style="{ width: `${ratio(bucket.firstPlaySamples, maximumTiming) * 100}%` }"/><span>{{ bucket.firstPlaySamples }}</span></div></article>
              </div>
              <div v-else class="empty compact">没有精确首次抽到／打出事实</div>
            </section>
          </div>
          <ScopedDisasterAnalytics v-if="detailSection === '构筑' && detailAppliedScope" :key="detail.summary.cardId" :scope="detailAppliedScope.query" :card-id="detail.summary.cardId" :cards="cards" />
          <details v-if="detailSection === '对阵'" open class="dashboard-panel matchup-panel diagnostic-fold">
            <summary><b>主宰对阵热图</b><span>展开查看使用方与对方主宰切片</span></summary>
            <p v-if="detail.matchups.length" class="scroll-hint">横向滚动查看全部对阵列</p>
            <AnalyticsSort v-if="detail.matchups.length" label="携带方对阵双轴" v-model="axisOrder" :options="{samples:'携带方样本数',win:'携带方胜率'}"/>
            <div v-if="detail.matchups.length" class="heat-scroll" tabindex="0" aria-label="主宰对阵热图，可横向滚动">
              <table><thead><tr><th>使用方 ＼ 对方</th><th v-for="opponent in matchupColumns" :key="opponent"><AnalyticsCard :id="opponent" :name="masterLabel(opponent)"/></th></tr></thead><tbody><tr v-for="master in matchupRows" :key="master"><th><AnalyticsCard :id="master" :name="masterLabel(master)"/></th><td v-for="opponent in matchupColumns" :key="`${master}-${opponent}`"><template v-if="matchupCell(master, opponent)"><b>{{ sampledRate(matchupCell(master, opponent)?.winRate, matchupCell(master, opponent)?.sampleSize, minimum) }}</b><span>{{ matchupCell(master, opponent)?.sampleSize }} 份</span><small v-if="(matchupCell(master, opponent)?.sampleSize ?? 0) >= minimum">95% 区间 {{ confidenceLabel(matchupCell(master, opponent)?.winRateConfidence) }}</small></template><span v-else>—</span></td></tr></tbody></table>
            </div>
            <div v-else class="empty compact">当前样本不足以形成对阵格</div>
          </details>

          <details v-if="detailSection === '历史'" open class="dashboard-panel breakdowns diagnostic-fold" tabindex="0" aria-label="条件切片与版本趋势，可横向滚动">
            <summary><b>条件切片与版本趋势</b><span>展开后可横向滚动查看全部维度</span></summary>
            <AnalyticsSort label="条件切片" v-model="splitOrder" :options="{samples:'收录样本',eligible:'层内总样本',win:'胜率',wins:'胜场'}"/>
            <div class="breakdown-head"><span>维度</span><span>条件</span><span>收录样本</span><span>层内总样本</span><span>胜率</span><span>胜场</span><span>95% 区间</span></div>
            <PagedCollection :key="splitOrder" :items="splits" :page-size="10" label="条件切片"><template #default="{ items }"><article v-for="row in items" :key="`${row.dimension}-${row.value}`"><small>{{ dimensionLabel(row.dimension) }}</small><b><AnalyticsCard v-if="['master','opponent-master'].includes(row.dimension) && row.value" :id="row.value" :name="dimensionValue(row)"/><template v-else>{{ dimensionValue(row) }}</template></b><span>{{ row.sampleSize }}</span><span>{{ row.eligibleSampleSize }}</span><span>{{ sampledRate(row.winRate, row.sampleSize, minimum) }}</span><span>{{ row.wins }}</span><strong>{{ row.sampleSize >= minimum ? confidenceLabel(row.winRateConfidence) : '—' }}</strong></article></template></PagedCollection>
            <div v-if="!detail.breakdowns.length" class="empty compact">样本尚不足以形成条件切片</div>
          </details>

          <details v-if="detailSection === '证据'" open class="dashboard-panel quality-panel diagnostic-fold">
            <summary><b>数据质量与覆盖</b><span>{{ coverageLabel(detail.coverage) }} · 展开查看覆盖范围</span></summary>
            <p>观察量按携带参赛方统计，精确、部分与推断按记录条数统计。缺少记录时不能判定未使用。</p>
            <div class="coverage-grid">
              <article v-for="metric in detail.coverage.metrics" :key="metric.metric"><b>{{ metricLabel(metric.metric) }}</b><span>观察 {{ metric.observedSamples }} / 可用 {{ metric.eligibleSamples }} 份</span><small v-if="metric.eligibleSamples > 0 && metric.observedSamples < metric.eligibleSamples">未观察到 {{ metric.eligibleSamples - metric.observedSamples }} 份</small><small>精确 {{ metric.exactFacts }} · 部分 {{ metric.partialFacts }} · 推断 {{ metric.inferredFacts }}</small></article>
            </div>
            <p v-if="detail.summary.usage?.metrics.some(metric => metric.eligibleSamples == null)">部分指标的完整可观测样本数未知；这里只展示已记录事实，不计算缺乏可靠分母的成功率。</p>
            <details><summary>已知限制（{{ detail.coverage.limitations.length }}）</summary><ul><li v-for="limitation in detail.coverage.limitations" :key="limitation">{{ limitation }}</li></ul></details>
          </details>

          <details v-if="detailSection === '证据'" open class="dashboard-panel recent-matches diagnostic-fold">
            <summary><b>最近已结束对局</b><span>展开下钻对局档案</span></summary>
            <p v-if="!hasPermission('admin.matches.read')">当前账号没有对局档案查看权限。</p>
            <template v-else>
            <button v-for="match in detail.recentMatches" :key="match.matchId" @click="emit('openMatch', match.matchId)"><span><b :aria-label="recentMatchup(match)"><template v-for="(p,i) in match.players" :key="i"><template v-if="i"> 对阵 </template><AnalyticsCard v-if="p.masterId" :id="p.masterId" :name="masterLabel(p.masterId)"/><template v-else>未记录</template></template></b><small>{{ modeLabel(match.modeId) }} · {{ dateLabel(match.endedUtc || match.startedUtc) }} · {{ recentResult(match) }}</small></span><span class="match-id">{{ match.matchId.slice(0, 12) }}</span><em>查看档案 →</em></button>
            <div v-if="!detail.recentMatches.length" class="empty compact">暂无符合当前切片的已结束对局</div>
            </template>
          </details>
        </template>
        <div v-else-if="localError" class="empty">单卡数据加载失败，已在上方提示；可点击“刷新数据”重试</div>
        <div v-else-if="detailLoaded" class="empty">已加载完成 · 这张卡在当前筛选下没有可展示的样本</div>
        <div v-else class="empty">尚未选择卡牌 · 选择一张卡查看事实仪表盘</div>
      </main>
    <SingleCardPicker v-if="pickerOpen" title="选择要分析的卡牌" @select="chooseCard" @close="pickerOpen = false"/>
    <SingleCardPicker v-if="masterPickerTarget" :title="masterPickerTarget === 'masterId' ? '选择使用方主宰' : '选择对方主宰'" :items="masterPickerItems" :allowed-types="['master']" @select="chooseMasterFilter" @close="masterPickerTarget = null"/>
  </section>
</template>

<style scoped>
.panel-note{margin:10px 0;padding:8px 12px;border:1px solid #8a6b25;background:rgba(48,34,10,.55);color:#f1d77e;font-size:13px}
.master-picker-filter{display:grid;min-width:0;gap:6px;color:#aab4b7;font-size:13px;font-weight:900}.master-picker-filter>div{display:flex;min-width:0;gap:5px}.master-picker-filter>div>button:first-child{display:flex;flex:1;min-width:0;align-items:center;gap:7px;text-align:left}.master-picker-filter button span{min-width:0;overflow-wrap:anywhere}.master-picker-filter :deep(.l12-card-image){flex:none;width:23px;height:32px}
.card-analytics,.card-analytics :deep(*){font-family:'Microsoft YaHei','微软雅黑',system-ui,sans-serif}.card-analytics{--line:#33434d;--panel:#0e171f;--panel-2:#091117;--muted:#839198;--gold:#e0c46f;--cyan:#64c8ce;display:grid;gap:12px;color:#f1f3ef;color-scheme:dark}.module-header,.filter-panel,.scope-summary,.panel-shell{border:1px solid var(--line);background:var(--panel)}.module-header{display:flex;align-items:center;justify-content:space-between;gap:18px;padding:19px 21px;background:linear-gradient(115deg,#101b24,#15160f)}.module-header small,.card-heading small{color:var(--gold);font-size:13px;font-weight:900;letter-spacing:.12em}.module-header h2{margin:4px 0;font-size:clamp(23px,2.2vw,30px)}.module-header p{max-width:850px;margin:0;color:#99a5a8;line-height:1.65}.module-header button,.filter-panel input,.filter-panel select,.filter-panel button{box-sizing:border-box;min-height:40px;border:1px solid #53636d;background:#060d12;color:#f4f3ed;padding:9px 10px;font-size:14px;font-weight:800}.module-header button{flex:none;color:var(--gold)}.filter-panel{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));align-items:end;gap:9px;padding:13px}.filter-panel .search{grid-column:span 2}.filter-panel label{display:flex;min-width:0;flex-direction:column;gap:6px;color:#aab4b7;font-size:13px;font-weight:900}.filter-panel input,.filter-panel select{width:100%;min-width:0}.filter-panel select option{background:#071016;color:#fff}.filter-panel input:focus,.filter-panel select:focus,.filter-panel button:focus-visible{border-color:var(--cyan);outline:2px solid #64c8ce55;outline-offset:1px}.filter-panel .query{border-color:#9a7c30;background:#31270e;color:#f4d77b}.scope-summary{display:grid;grid-template-columns:repeat(4,1fr);gap:1px;background:var(--line)}.scope-summary article{display:flex;min-height:92px;flex-direction:column;justify-content:flex-end;gap:4px;padding:14px;background:#0a131a}.scope-summary small{color:#8f9da2;font-size:13px;font-weight:900}.scope-summary b{font-size:23px}.scope-summary span{color:#74838a;font-size:13px;line-height:1.45}.analytics-workspace{display:grid;grid-template-columns:minmax(300px,.58fr) minmax(640px,1.42fr);align-items:start;gap:12px}.panel-shell{min-width:0}.card-list{max-height:calc(100vh - 160px);overflow:auto}.card-list>header{position:sticky;z-index:2;top:0;display:flex;align-items:center;justify-content:space-between;padding:13px;background:#081118;border-bottom:1px solid var(--line)}.card-list>header div{display:grid;gap:3px}.card-list>header span,.card-list>header em{color:#77878e;font-size:13px;font-style:normal}.card-table{width:100%;min-width:640px;border-collapse:collapse;table-layout:fixed;font-size:13px}.card-table thead th:first-child{width:32%}.card-table thead th:nth-child(n+2){width:13.6%}.card-table caption{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%);white-space:nowrap}.card-table thead th{padding:0;border-bottom:1px solid var(--line);background:#101c24;text-align:left}.card-table thead button{display:flex;box-sizing:border-box;width:100%;min-height:44px;align-items:center;gap:4px;padding:8px 10px;border:0;background:transparent;color:#aeb9bc;font-size:12px;font-weight:900;text-align:left;cursor:pointer}.card-table thead button:focus-visible{outline:2px solid var(--cyan);outline-offset:-2px}.card-table thead th:nth-child(n+2) button{justify-content:flex-end;text-align:right}.card-table thead th[aria-sort="ascending"] button,.card-table thead th[aria-sort="descending"] button{color:var(--gold)}.card-row{cursor:pointer;color:#fff}.card-row:hover,.card-row:focus-visible,.card-row.selected{background:#17242d}.card-row.selected{box-shadow:inset 3px 0 var(--gold)}.card-row[data-low-sample="true"]{box-shadow:inset 3px 0 #91772f}.card-row th,.card-row td{padding:9px 10px;border-bottom:1px solid #283740;text-align:right;font-size:13px;font-weight:900}.card-row th{text-align:left}.card-cell{display:flex;min-width:190px;align-items:center;gap:10px}.card-cell>span{display:flex;min-width:0;flex-direction:column;gap:3px}.card-cell>.l12-card-image{flex:none;width:38px;height:53px}.card-cell b{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.card-cell small{color:#718189;font-size:12px;letter-spacing:.03em}.low-sample-tag{display:inline-block;width:fit-content;padding:1px 6px;border:1px solid #91772f;background:#241d0b;color:#e1c56e!important;font-size:11px;font-weight:900}.row-numbers{text-align:right}.row-numbers b{font-size:16px}.row-numbers small[data-tone="positive"],[data-tone="positive"]{color:#73ddb0!important}.row-numbers small[data-tone="negative"],[data-tone="negative"]{color:#ef8994!important}[data-tone="neutral"]{color:#e1c56e!important}[data-tone="unavailable"]{color:#73838a!important}.load-more{width:100%;padding:13px;border:0;background:#15222a;color:var(--gold);font-weight:900}.analysis-detail{padding:17px}.card-heading{display:grid;grid-template-columns:112px minmax(0,1fr);align-items:center;gap:17px;padding-bottom:16px;border-bottom:1px solid var(--line)}.card-heading>.l12-card-image{width:112px;height:156px}.card-heading h3{margin:6px 0;font-size:clamp(22px,2vw,28px)}.card-heading p{margin:0;color:#8d9a9f;line-height:1.55}.card-heading em{display:inline-block;margin-top:10px;padding:6px 9px;border:1px solid currentColor;background:#071016;font-size:13px;font-style:normal;font-weight:900}.key-metrics{display:grid;grid-template-columns:repeat(4,1fr);gap:8px;margin-top:12px}.key-metrics article{display:flex;min-height:98px;flex-direction:column;justify-content:flex-end;gap:4px;padding:13px;border:1px solid var(--line);background:#071016}.key-metrics small{color:#84939a;font-size:13px;font-weight:900}.key-metrics b{font-size:22px}.key-metrics span{color:#77868c;font-size:12px;line-height:1.5}.dashboard-pair{display:grid;grid-template-columns:1fr 1fr;gap:12px;margin-top:12px}.dashboard-panel{min-width:0;margin-top:12px;padding:14px;border:1px solid var(--line);background:#071016}.dashboard-pair .dashboard-panel{margin-top:0}.dashboard-panel>header{display:flex;align-items:flex-start;justify-content:space-between;gap:12px;padding-bottom:10px;border-bottom:1px solid #2b3942}.dashboard-panel h3{margin:0;font-size:17px}.dashboard-panel p{margin:4px 0 0;color:#7d8c92;font-size:13px;line-height:1.55}.quantity-bars i{display:block;height:8px;overflow:hidden;background:#18262e}.quantity-bars i span{display:block;height:100%;min-width:2px;background:linear-gradient(90deg,#32878e,var(--gold))}.quantity-bars,.turn-chart{display:grid;gap:9px;margin-top:13px}.quantity-bars article{display:grid;grid-template-columns:48px minmax(80px,1fr) minmax(120px,auto);align-items:center;gap:9px;font-size:12px}.quantity-bars em{color:#89979c;font-style:normal;text-align:right}.turn-chart{max-height:320px;overflow:auto}.turn-chart article{display:grid;grid-template-columns:68px 1fr 1fr;align-items:center;gap:8px;font-size:12px}.turn-chart article>div{position:relative;display:flex;height:18px;align-items:center;background:#14222a}.turn-chart i{height:100%;min-width:1px}.turn-chart i.draw{background:#47aeb5}.turn-chart i.play{background:#d4b354}.turn-chart article span{position:absolute;right:5px;color:#fff;font-size:11px;font-weight:900}.legend{display:flex;gap:10px;color:#8d999e;font-size:12px}.legend span::before{content:'';display:inline-block;width:8px;height:8px;margin-right:5px}.legend .draw::before{background:#47aeb5}.legend .play::before{background:#d4b354}.heat-scroll{margin-top:12px;overflow:auto}.heat-scroll table{width:100%;min-width:620px;border-collapse:collapse;font-size:12px}.heat-scroll th,.heat-scroll td{min-width:100px;padding:9px;border:1px solid #2c3b44;text-align:center}.heat-scroll th{background:#101c24;color:#b9c3c5}.heat-scroll td{background:#0c171e}.heat-scroll td[data-tone="positive"]{background:#0d342c}.heat-scroll td[data-tone="negative"]{background:#35141c}.heat-scroll td[data-tone="neutral"]{background:#302c17}.heat-scroll td b,.heat-scroll td span,.heat-scroll td small{display:block}.heat-scroll td b{font-size:15px}.heat-scroll td span{margin-top:3px;color:#90a0a5}.heat-scroll td small{margin-top:3px;color:currentColor}.breakdown-head,.breakdowns>article{display:grid;grid-template-columns:105px minmax(150px,1.3fr) 80px 80px 70px 70px 75px;align-items:center;gap:8px;padding:9px}.breakdown-head{margin-top:8px;color:#74838a;font-size:12px;font-weight:900}.breakdowns>article{border-top:1px solid #293840;font-size:12px}.breakdowns>article small{color:#70c1c6;font-weight:900}.breakdowns>article strong{text-align:right}.quality-panel>header>strong{color:var(--gold);font-size:13px}.coverage-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:8px;margin-top:12px}.coverage-grid article{display:grid;gap:5px;padding:11px;border:1px solid #2d3c44;background:#0c171e}.coverage-grid b{font-size:13px}.coverage-grid span,.coverage-grid small{color:#829198;font-size:12px;line-height:1.45}.quality-panel details{margin-top:11px;border:1px solid #2c3b43;background:#0a141a}.quality-panel summary{padding:10px;color:#c6b777;font-size:13px;cursor:pointer}.quality-panel ul{margin:0;padding:0 28px 12px;color:#87969b;font-size:12px;line-height:1.65}.recent-matches>button{display:grid;width:100%;grid-template-columns:minmax(0,1fr) 108px auto;align-items:center;gap:9px;padding:10px;border:0;border-bottom:1px solid #293840;background:transparent;color:#fff;text-align:left}.recent-matches>button:hover,.recent-matches>button:focus-visible{background:#15232b;outline:1px solid var(--cyan);outline-offset:-1px}.recent-matches>button span:first-child{display:flex;min-width:0;flex-direction:column;gap:4px}.recent-matches>button small{color:#74858b;font-size:12px}.recent-matches .match-id{overflow:hidden;color:#75909b;font-size:12px;text-overflow:ellipsis}.recent-matches em{color:var(--gold);font-size:12px;font-style:normal}.empty{display:grid;min-height:170px;place-items:center;color:#718189;text-align:center}.empty.compact{min-height:80px}button:disabled{cursor:not-allowed;opacity:.5}
.key-metrics{grid-template-columns:repeat(4,1fr)}
.key-metrics article,.coverage-grid article{min-width:0;overflow-wrap:anywhere}
.breakdowns>article>b{min-width:0;overflow-wrap:anywhere}
.breakdown-head,.breakdowns>article{grid-template-columns:105px minmax(150px,1.3fr) 80px 80px 70px 70px 105px}
.breakdowns>article strong{display:grid;gap:2px}.breakdowns>article strong small{font-size:10px;font-weight:700}
.module-tabs{display:grid;grid-template-columns:repeat(3,1fr);border:1px solid var(--line);background:#081118}.module-tabs button{min-height:44px;border:0;border-right:1px solid var(--line);background:transparent;color:#85949a;font-size:14px;font-weight:900}.module-tabs button:last-child{border-right:0}.module-tabs button.active{background:#1b2a32;color:var(--gold);box-shadow:inset 0 -3px var(--gold)}.module-tabs button:focus-visible,.list-sort button:focus-visible,.pagination button:focus-visible{outline:2px solid var(--cyan);outline-offset:-2px}.module-tabs button,.range-filter button,.list-sort button,.pagination button{display:flex;box-sizing:border-box;width:100%;height:100%;min-height:44px;align-items:center;justify-content:center;line-height:1.25;text-align:center;white-space:normal;overflow-wrap:anywhere}.filter-panel .query,.module-header>button{display:flex;min-height:44px;align-items:center;justify-content:center;text-align:center;white-space:normal}
.diagnostic-fold>summary{display:flex;justify-content:space-between;gap:12px;padding:2px 0;cursor:pointer;list-style:none}.diagnostic-fold>summary::-webkit-details-marker{display:none}.diagnostic-fold>summary::after{content:'＋';color:var(--gold)}.diagnostic-fold[open]>summary{padding-bottom:10px;border-bottom:1px solid #2b3942}.diagnostic-fold[open]>summary::after{content:'－'}.diagnostic-fold>summary span{color:#7d8c92;font-size:12px}.diagnostic-fold>.coverage-grid,.diagnostic-fold>.heat-scroll,.diagnostic-fold>.breakdown-head,.diagnostic-fold>button,.diagnostic-fold>.empty,.diagnostic-fold>p,.diagnostic-fold>details{margin-top:10px}
.filter-panel .master-filter{grid-column:span 2}.filter-panel .card-choice{display:flex;grid-column:span 2;height:44px;min-height:44px;align-items:center;justify-content:center;padding:7px 12px;text-align:center;white-space:normal}.range-filter{display:grid;grid-column:span 3;grid-template-columns:repeat(4,minmax(92px,1fr));align-items:stretch;gap:5px;min-width:0;margin:0;padding:6px 8px 8px;border:1px solid #40515b}.range-filter legend{padding:0 5px;color:#aab4b7;font-size:13px;font-weight:900}.range-filter button{padding:7px}.range-filter button.active{border-color:var(--gold);background:#302710;color:#f2d77f}.behavior-metrics{display:grid;grid-template-columns:repeat(4,1fr);gap:8px;margin-top:8px}.behavior-metrics article{display:grid;min-width:0;gap:4px;padding:12px;border:1px solid #2c3c45;background:#0b1820}.behavior-metrics small,.behavior-metrics span{color:#829198;font-size:12px}.behavior-metrics b{font-size:19px}
.card-list{max-height:none;overflow:auto}.card-list>header{position:static}.card-list>header .export{padding:7px 12px;border:1px solid #53636d;background:#111d24;color:#e1c56e;font-size:13px;font-weight:900}.card-table-scroll{max-width:100%;overflow-x:auto;overscroll-behavior-inline:contain;scrollbar-gutter:stable}.card-table-scroll:focus-visible{outline:2px solid var(--cyan);outline-offset:2px}.card-list-hint{display:none}.panel-error{display:flex;align-items:center;justify-content:space-between;gap:12px;margin:0;padding:10px 12px;border:1px solid #7a4a3a;border-left:3px solid #d98b6a;background:#2a1712;color:#f3d3c4;font-size:13px;line-height:1.6}.panel-error span{min-width:0;overflow-wrap:anywhere}.panel-error button{flex:none;padding:6px 10px;border:1px solid #7a4a3a;background:#160c09;color:#f3d3c4;font-size:12px;font-weight:900;cursor:pointer}.pagination{display:flex;align-items:stretch;justify-content:center;gap:14px;padding:10px;border-top:1px solid var(--line);background:#091218}.pagination button{flex:0 1 110px;padding:7px 14px;border:1px solid #53636d;background:#111d24;color:#e6e8e4;font-weight:900}.pagination span{display:flex;align-items:center;color:#829198;font-size:13px}
@media(max-width:1500px){.analytics-workspace{grid-template-columns:minmax(290px,.52fr) minmax(600px,1.48fr)}.filter-panel{grid-template-columns:repeat(4,minmax(140px,1fr))}.filter-panel .search{grid-column:span 2}}
@media(max-width:1120px){.analytics-workspace{grid-template-columns:1fr}.key-metrics,.behavior-metrics{grid-template-columns:1fr 1fr}.scope-summary{grid-template-columns:1fr 1fr}.range-filter{grid-column:span 2}}
@media(max-width:820px){.dashboard-pair{grid-template-columns:1fr}.breakdowns{overflow:auto}.breakdown-head,.breakdowns>article{min-width:720px}.module-header{align-items:flex-start}.module-header button{margin-top:3px}}
@media(max-width:650px){.filter-panel{grid-template-columns:1fr 1fr}.filter-panel .search,.filter-panel .master-filter,.filter-panel .card-choice,.range-filter{grid-column:1/-1}.range-filter{grid-template-columns:1fr 1fr}.scope-summary,.key-metrics,.behavior-metrics{grid-template-columns:1fr 1fr}.analysis-detail{padding:12px}.card-heading{grid-template-columns:84px minmax(0,1fr)}.card-heading>.l12-card-image{width:84px;height:117px}.quantity-bars article{grid-template-columns:44px 1fr}.quantity-bars em{grid-column:1/-1;text-align:left}.recent-matches>button{grid-template-columns:1fr auto}.recent-matches .match-id{display:none}}
@media(max-width:650px){.card-table{min-width:560px}.card-cell{min-width:150px}.card-list-hint{display:block}.pagination{gap:8px}.pagination button{flex:1}.filter-panel{grid-template-columns:1fr 1fr}.filter-panel .search,.filter-panel .master-filter,.filter-panel .card-choice,.range-filter{grid-column:1/-1}.range-filter{grid-template-columns:1fr 1fr}.scope-summary,.key-metrics,.behavior-metrics{grid-template-columns:1fr 1fr}.analysis-detail{padding:12px}.card-heading{grid-template-columns:84px minmax(0,1fr)}.card-heading>.l12-card-image{width:84px;height:117px}.quantity-bars article{grid-template-columns:44px 1fr}.quantity-bars em{grid-column:1/-1;text-align:left}.recent-matches>button{grid-template-columns:1fr auto}.recent-matches .match-id{display:none}}
@media(max-width:430px){.filter-panel,.scope-summary,.key-metrics,.behavior-metrics{grid-template-columns:1fr}.module-header{display:grid}.module-header button{width:100%}.turn-chart article{grid-template-columns:62px 1fr}.turn-chart article>div:last-child{grid-column:2}.card-heading{grid-template-columns:72px minmax(0,1fr)}.card-heading>.l12-card-image{width:72px;height:100px}}
.heat-scroll{max-height:520px}.heat-scroll th{position:sticky;top:0;z-index:1}.breakdowns :deep(article){display:grid;grid-template-columns:105px minmax(150px,1.3fr) 80px 80px 70px 70px 105px;align-items:center;gap:8px;padding:9px;border-top:1px solid #293840;font-size:12px}.breakdowns :deep(article>b){min-width:0;overflow-wrap:anywhere}.breakdowns :deep(article small){color:#70c1c6;font-weight:900}.breakdowns :deep(article strong){display:grid;gap:2px;text-align:right}.breakdowns :deep(article strong small){font-size:10px;font-weight:700}@media(max-width:820px){.breakdowns :deep(article){min-width:720px}}
.card-analytics,.card-analytics>*,.module-header>*,.filter-panel,.scope-summary,.analytics-workspace{box-sizing:border-box;min-width:0;max-width:100%}.scroll-hint{margin:10px 0 0;color:#d8c16f!important;font-size:12px}.heat-scroll,.breakdowns{max-width:100%;overscroll-behavior-inline:contain;scrollbar-gutter:stable}.heat-scroll:focus-visible,.breakdowns:focus-visible{outline:2px solid var(--cyan);outline-offset:2px}@container (max-width:820px){.filter-panel .range-filter{grid-column:1/-1;grid-template-columns:1fr 1fr}.dashboard-pair{grid-template-columns:1fr}.breakdowns{overflow-x:auto}.breakdown-head,.breakdowns :deep(article){min-width:720px}}@container (max-width:650px){.module-header{display:grid;align-items:start}.module-header button{width:100%}.filter-panel{grid-template-columns:1fr 1fr}.filter-panel .search,.filter-panel .master-filter,.filter-panel .card-choice,.range-filter{grid-column:1/-1}.range-filter{grid-template-columns:1fr 1fr}.scope-summary,.key-metrics,.behavior-metrics{grid-template-columns:1fr 1fr}.analysis-detail{padding:12px}.card-heading{grid-template-columns:84px minmax(0,1fr)}.dashboard-pair{grid-template-columns:1fr}.breakdowns{overflow-x:auto}.breakdown-head,.breakdowns :deep(article){min-width:720px}}
@container (max-width:430px){.filter-panel,.scope-summary,.key-metrics,.behavior-metrics{grid-template-columns:1fr}.card-heading{grid-template-columns:72px minmax(0,1fr)}.range-filter{grid-template-columns:1fr}.pagination{gap:8px}.pagination button{min-width:0;flex:1}}
.hand-actions{display:grid;grid-template-columns:auto auto;gap:10px;align-items:center;min-width:0}
.hand-actions>button,.hand-actions :deep(.hand-help){box-sizing:border-box;min-width:0;width:100%;min-height:44px;margin:0}
.hand-status{display:flex;align-items:center}
.hand-status{flex-wrap:wrap;gap:6px 18px;padding:12px 0 0;color:#bdcdd4;font-size:13px;font-variant-numeric:tabular-nums}
.hand-status b{color:#8de0dc}
.card-table{min-width:856px;font-variant-numeric:tabular-nums}
.card-table thead th:first-child{width:25%}
.card-table thead th:nth-child(n+2){width:12.5%}
.card-table thead th.coverage-col{text-align:right;padding-right:10px;color:#c5d3d9}
.card-table thead button:disabled{opacity:1;color:#b7c5cc;cursor:default}
.card-table thead button:has(small){flex-direction:column;align-items:flex-end;justify-content:center;gap:0}
.card-row td small,.card-table thead small{display:block;margin-top:3px;font-size:12px;line-height:1.4;font-weight:400;color:#a9bdc7}
.key-metrics small,.key-metrics span{color:#abbfc8}
@container (max-width:650px){.hand-actions{grid-template-columns:repeat(2,minmax(0,1fr))}}
@media(max-width:650px){.hand-actions{grid-template-columns:repeat(2,minmax(0,1fr))}}
.detail-sections{display:flex;flex-wrap:wrap;gap:6px;margin-block:10px}
.detail-sections button,.hand-status button{font:inherit;background:#14242d;border:1px solid #485d68;padding:7px 12px;color:#daeaef;cursor:pointer}
.detail-sections button[aria-pressed=true]{color:#f4daa0;border-color:#cab477;background:#393323}
.detail-sections button:last-child{margin-left:auto}.card-table .card-cell{width:100%;text-align:left;font:inherit;border:0;background:none;color:inherit;cursor:pointer;padding:0}
.analysis-detail .dashboard-pair.distributions{grid-template-columns:minmax(0,1fr)}.analysis-detail .hand-status{align-items:center}
.card-table tbody th:first-child{position:sticky;left:0;z-index:1;background:#101b25}.card-table thead th:first-child{position:sticky;left:0;z-index:2;background:#0d1720}
@media(max-width:650px){.card-table tbody th:first-child,.card-table thead th:first-child{max-width:135px}.card-table .card-cell{min-width:0;max-width:130px;white-space:normal;overflow-wrap:anywhere}.card-table .card-cell small{white-space:normal;overflow-wrap:anywhere}}
</style>
