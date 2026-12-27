<script setup lang="ts">
import { computed, nextTick, onMounted, ref } from 'vue'
import { adminApi, hasPermission, type ContentBatch, type ContentEntry, type SiteMedia } from '@/l12/platform'
import CardImage from '@/l12/CardImage.vue'
import CatalogCardDetails from '@/l12/CatalogCardDetails.vue'
import SingleCardPicker, { type SingleCardPickerItem } from '@/l12/SingleCardPicker.vue'
import MediaUploadField from './MediaUploadField.vue'
import SiteMediaPicker from './SiteMediaPicker.vue'
import { loadSiteMediaReferences } from './siteMediaReferences'
import AdminDrawer from './AdminDrawer.vue'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import { useAdminRiskAction } from './useAdminRiskAction'
import { useActionGate } from '../useActionGate'
import { cardProductsForIds, displayCardNumber, loadDeckCatalog, type DeckCard } from '@/l12/decks'
import { LEGACY_FAQ_SOURCES, RULING_ENTRY_LIMIT, RULE_TOPIC_DEFINITIONS, coreRuleBlockId, createRuleCenterDraft, createRulingsDraft, mergedRulings, parsePublishedRuleCenter, parseRulingDocument, serializeRulingDocument, withPendingRulingSeeds, type RuleCenterDocument, type RuleRuling, type RuleTopicId } from '@/l12/data/ruleCenterData'

type Workspace = 'drafts' | 'sources' | 'published' | 'history'
type PublicationState = 'draft' | 'changed' | 'scheduled' | 'published' | 'superseded'

const emit = defineEmits<{ notice: [value: string] }>()
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction()
const { pending: mutationBusy, run: runMutation } = useActionGate()
const workspace = ref<Workspace | null>(null)
const documentType = ref<'center'|'ruling'>('center')
const reference = ref<'sources'|'history'|null>(null)
function selectWorkspace(area: Workspace) {
  if (area === 'sources' || area === 'history') {
    reference.value = area
    if (area === 'history') {
      supersededLimit.value = rulingPageSize
      void loadHistory()
    }
    return
  }
  rulingPage.value = 1
  rulingQuery.value = ''
  workspace.value = area
  reference.value = null
}
const comparison = ref<{ id: string; collection: string }>()
const fieldLabels: Record<string, string> = {
  id: '编号', question: '问题', answer: '裁定', status: '状态', cardIds: '关联卡牌',
  productIds: '收录产品', sourceIds: '来源', supersedes: '替代项', sourceKind: '来源类型',
  sourceRef: '来源说明', effectiveAt: '生效时间', recordedAt: '记录日期', scope: '内容类型',
  category: '分类', chapter: '板块', topic: '章节', title: '标题', text: '正文', body: '内容',
  summary: '摘要', mediaAssetId: '图片编号', tags: '标签', topics: '规则主题',
}
function fieldText(value: unknown): string {
  if (value === undefined || value === null || value === '') return '未填写'
  if (Array.isArray(value)) return value.map(fieldText).join('、') || '无'
  if (typeof value === 'object') return JSON.stringify(value)
  return String(value)
}
const difference = computed(() => {
  const target = comparison.value
  if (!target) return
  const { id, collection } = target
  const entry = collection === 'entries' ? entries.value.find(row => row.id === id) : undefined
  const draft = entry || centerItems.value.find(item => item.collection === collection && item.id === id)?.row
  if (!draft) return
  const live = entry ? findPublishedRuling(entry) : findPublishedCenter(collection, id)
  const field = (data: object | undefined, key: string) => (data as Record<string, unknown> | undefined)?.[key]
  const changes = [...new Set([...Object.keys(draft), ...Object.keys(live || {})])].flatMap(key => {
    const previous = field(live, key), next = field(draft, key)
    if (JSON.stringify(previous) === JSON.stringify(next)) return []
    return [{ key, label: fieldLabels[key] || key, before: fieldText(previous), after: fieldText(next) }]
  })
  return { changes, exists: !!live }
})
const entries = ref<RuleRuling[]>([])
const ruleCenterDocument = ref<RuleCenterDocument>(createRuleCenterDraft())
const ruleCenterDraft = computed(() => JSON.stringify(ruleCenterDocument.value, null, 2))
const publishedRulings = ref<RuleRuling[]>([])
const publishedCenter = ref<RuleCenterDocument>(parsePublishedRuleCenter('{}'))
const rulingVersion = ref(0)
const centerVersion = ref(0)
const history = ref<ContentBatch[]>([])
const pickerTarget = ref<RuleRuling | null>(null)
const cardCatalog = ref<DeckCard[]>([])
const detailCard = ref<DeckCard | null>(null)
const ruleMedia = ref<SiteMedia[]>([])
const openRulingEditors = ref<Set<string>>(new Set())
const busy = ref(false)
const pendingPublishTargets = ref(new Set<string>())
const publishPendingBusy = ref(false)
const centerReorderPending = ref(false)
let centerReorderTimer: ReturnType<typeof setTimeout> | null = null
let centerReorderInFlight = false
let centerReorderDirty = false
let centerReorderMessage = ''
let centerReorderWaiters: Array<{ resolve: () => void; reject: (error: unknown) => void }> = []
const selectedSource = ref('')
const sourceQuery = ref('')
const sourceStates = { 'pending-review': '待梳理', replaced: '已替代', 'conflict-flagged': '发现冲突' } as const
const workspaceLabels: Record<Workspace, string> = {
  drafts: '待审核 / 草稿', sources: '来源', published: '已发布', history: '历史与已替代',
}
const stateLabels: Record<PublicationState, string> = {
  draft: '待审核草稿', changed: '已发布后修改', scheduled: '已审核 · 定时生效',
  published: '已生效', superseded: '已替代',
}
const visibleSources = computed(() => LEGACY_FAQ_SOURCES.filter(source => !sourceQuery.value.trim()
  || [source.id, source.question, source.answer].join(' ').includes(sourceQuery.value.trim())))
const reviewedSources = computed(() => new Set(mergedRulings(entries.value).flatMap(item => [...item.sourceIds, ...item.supersedes])))
const reviewCount = computed(() => LEGACY_FAQ_SOURCES.filter(source => source.reviewState === 'replaced' || reviewedSources.value.has(source.id)).length)
const supersededIds = computed(() => new Set([...entries.value, ...publishedRulings.value].flatMap(item => item.supersedes)))
const ruleHistory = computed(() => history.value.filter(batch => batch.action === 'rule-item-publish'))
const canDraft = computed(() => hasPermission('admin.content.draft'))
const cardById = computed(() => new Map(cardCatalog.value.map(card => [card.id.toLocaleLowerCase(), card])))
const centerCollectionDefinitions = [
  { id: 'coreBlocks', label: '核心规则' }, { id: 'quickStart', label: '快速入门' },
  { id: 'terms', label: '术语' }, { id: 'tournament', label: '赛事规则' }, { id: 'versions', label: '版本记录' },
] as const
const activeCenterCollection = ref<(typeof centerCollectionDefinitions)[number]['id']>('coreBlocks')

const publishedById = computed(() => new Map(publishedRulings.value.map(row => [row.id.toLocaleLowerCase(), row])))
function findPublishedRuling(item: RuleRuling) {
  return publishedById.value.get(item.id.toLocaleLowerCase())
}
function rulingState(item: RuleRuling): PublicationState {
  if (item.status === 'superseded' || supersededIds.value.has(item.id)) return 'superseded'
  const live = findPublishedRuling(item)
  if (!live) return 'draft'
  if (JSON.stringify(live) !== JSON.stringify(item)) return 'changed'
  if (live.effectiveAt && new Date(live.effectiveAt).getTime() > Date.now()) return 'scheduled'
  return 'published'
}
function findPublishedCenter(collection: string, itemId: string) {
  const document = publishedCenter.value as unknown as Record<string, Array<Record<string, unknown> & { id?: string }>>
  return document[collection]?.find(item => item.id?.toLocaleLowerCase() === itemId.toLocaleLowerCase())
}
function centerState(collection: string, itemId: string, draft: Record<string, unknown>): PublicationState {
  if (draft.status === 'superseded') return 'superseded'
  const live = findPublishedCenter(collection, itemId)
  if (!live) return 'draft'
  if (draft.status === 'pending') return 'changed'
  const draftDocument = ruleCenterDocument.value as unknown as Record<string, Array<Record<string, unknown>>>
  const publishedDocument = publishedCenter.value as unknown as Record<string, Array<Record<string, unknown>>>
  const liveIds = new Set((publishedDocument[collection] || []).map(item => String(item.id || '').toLocaleLowerCase()))
  const draftOrder = (draftDocument[collection] || []).map(item => String(item.id || '').toLocaleLowerCase()).filter(id => liveIds.has(id))
  const publishedOrder = (publishedDocument[collection] || []).map(item => String(item.id || '').toLocaleLowerCase())
  if (draftOrder.indexOf(itemId.toLocaleLowerCase()) !== publishedOrder.indexOf(itemId.toLocaleLowerCase())) return 'changed'
  const comparable = (value: Record<string, unknown>) => { const copy = { ...value }; delete copy.status; return copy }
  if (JSON.stringify(comparable(live)) !== JSON.stringify(comparable(draft))) return 'changed'
  const effectiveAt = typeof live.effectiveAt === 'string' ? live.effectiveAt : ''
  if (effectiveAt && new Date(effectiveAt).getTime() > Date.now()) return 'scheduled'
  return 'published'
}
const centerItems = computed(() => {
  const document = ruleCenterDocument.value as unknown as Record<string, Array<Record<string, any>>>
  return ['coreBlocks', 'quickStart', 'terms', 'tournament', 'versions'].flatMap(collection =>
    (Array.isArray(document[collection]) ? document[collection] : []).filter(item => item.id).map((item, index) => ({
      collection, row: item, id: String(item.id), index,
      title: collection === 'coreBlocks'
        ? `${String(item.topic || '待填写章节')} / ${String(item.chapter || '待填写板块')}`
        : String(item.title || item.topic || item.chapter || item.id),
      state: centerState(collection, String(item.id), item),
    })))
})
// 编辑单个答案时，只重新比较对应条目的公开版本。
const rulingItems = computed(() => entries.value.map((item, index) => {
  const state = computed(() => rulingState(item))
  return { item, index, get state() { return state.value } }
}))
const activeCenterItems = computed(() => centerItems.value.filter(item => workspace.value === 'drafts'
  ? item.state === 'draft' || item.state === 'changed' : item.state === 'published' || item.state === 'scheduled'))
const visibleRulings = computed(() => rulingItems.value.filter(item => workspace.value === 'drafts'
  ? item.state === 'draft' || item.state === 'changed' : item.state === 'published' || item.state === 'scheduled'))
const supersededCenterItems = computed(() => centerItems.value.filter(item => item.state === 'superseded'))
const supersededRulingItems = computed(() => rulingItems.value.filter(item => item.state === 'superseded'))
const rulingPageSize = 40
const rulingPage = ref(1)
const rulingQuery = ref('')
const matchingRulings = computed(() => {
  if (documentType.value !== 'ruling') return []
  const query = rulingQuery.value.trim().toLocaleLowerCase()
  if (!query) return visibleRulings.value
  return visibleRulings.value.filter(({ item }) =>
    [item.id, item.question, item.answer, ...item.cardIds].some(value => value.toLocaleLowerCase().includes(query)))
})
const pageCount = computed(() => Math.max(1, Math.ceil(matchingRulings.value.length / rulingPageSize)))
const currentPage = computed(() => Math.min(rulingPage.value, pageCount.value))
const activeRulingItems = computed(() => {
  const start = (currentPage.value - 1) * rulingPageSize
  return matchingRulings.value.slice(start, start + rulingPageSize)
})
const supersededLimit = ref(rulingPageSize)
const visibleSuperseded = computed(() => supersededRulingItems.value.slice(0, supersededLimit.value))
const replacements = computed(() => {
  const byId = new Map<string, RuleRuling[]>()
  for (const entry of entries.value) for (const id of entry.supersedes) {
    const rows = byId.get(id)
    if (rows) rows.push(entry)
    else byId.set(id, [entry])
  }
  return byId
})
const activeCenterGroup = computed(() => {
  if (documentType.value !== 'center') return
  const group = centerCollectionDefinitions.find(item => item.id === activeCenterCollection.value)
  if (!group) return undefined
  return { ...group, items: activeCenterItems.value.filter(item => item.collection === group.id) }
})
const centerCollectionCounts = computed(() => Object.fromEntries(centerCollectionDefinitions.map(group => [
  group.id, activeCenterItems.value.filter(item => item.collection === group.id).length,
])))
const workspaceCounts = computed<Record<Workspace, number>>(() => ({
  drafts: centerItems.value.filter(item => item.state === 'draft' || item.state === 'changed').length
    + rulingItems.value.filter(item => item.state === 'draft' || item.state === 'changed').length,
  sources: LEGACY_FAQ_SOURCES.length,
  published: centerItems.value.filter(item => item.state === 'published' || item.state === 'scheduled').length
    + rulingItems.value.filter(item => item.state === 'published' || item.state === 'scheduled').length,
  history: supersededCenterItems.value.length + supersededRulingItems.value.length + ruleHistory.value.length,
}))
const pendingPublishCount = computed(() => pendingPublishTargets.value.size)

function notice(value: string) { emit('notice', value) }
function publishTargetKey(key: string, collection: string, itemId: string) {
  return key + '/' + collection + '/' + itemId
}
function isPublishQueued(key: string, collection: string, itemId: string) {
  return pendingPublishTargets.value.has(publishTargetKey(key, collection, itemId))
}
function togglePublishQueue(key: 'rules.rulings' | 'rules.center', collection: string, itemId: string) {
  const target = publishTargetKey(key, collection, itemId)
  const next = new Set(pendingPublishTargets.value)
  if (next.has(target)) next.delete(target)
  else if (next.size >= 500) return notice('单次最多发布 500 项，请先发布当前队列')
  else next.add(target)
  pendingPublishTargets.value = next
}
function dropPublishQueue(key: 'rules.rulings' | 'rules.center', collection: string, itemId: string) {
  const next = new Set(pendingPublishTargets.value)
  next.delete(publishTargetKey(key, collection, itemId))
  pendingPublishTargets.value = next
}
function split(value: string) { return value.split(',').map(item => item.trim()).filter(Boolean) }
function join(value: string[]) { return value.join(', ') }
function toggleTopic(item: RuleRuling, topic: RuleTopicId) {
  item.topics = item.topics.includes(topic) ? item.topics.filter(value => value !== topic) : [...item.topics, topic]
}
function effectiveInput(value?: string) { return value ? value.slice(0, 16) : '' }
function setEffective(item: RuleRuling, value: string) { item.effectiveAt = value ? `${value}:00+08:00` : undefined }
function setCenterEffective(item: Record<string, unknown>, value: string) { item.effectiveAt = value ? `${value}:00+08:00` : undefined }
function normalizeRulingProducts(item: RuleRuling) {
  if (item.scope === 'card' || item.scope === 'errata') item.productIds = cardProductsForIds(item.cardIds)
}
function normalizeAllRulingProducts() { entries.value.forEach(normalizeRulingProducts) }
function linkedCards(item: RuleRuling) {
  return [...new Set(item.cardIds)].map(id => ({ id, card: cardById.value.get(id.toLocaleLowerCase()) }))
    .sort((left, right) => (left.card ? displayCardNumber(left.card) : left.id)
      .localeCompare(right.card ? displayCardNumber(right.card) : right.id, 'zh-CN', { numeric: true }))
}
function rulingHeading(item: RuleRuling) {
  if (item.scope !== 'card' && item.scope !== 'errata') return item.category
  const cards = linkedCards(item)
  if (!cards.length) return '待补关联·裁定'
  return `${cards.map(({ id, card }) => card ? `${displayCardNumber(card)}·${card.nameZh}` : `${id}·待识别卡牌`).join(' / ')}·裁定`
}
function selectCard(card: SingleCardPickerItem) {
  if (pickerTarget.value && !pickerTarget.value.cardIds.includes(card.cardId)) pickerTarget.value.cardIds.push(card.cardId)
  if (pickerTarget.value) normalizeRulingProducts(pickerTarget.value)
  pickerTarget.value = null
}
function removeCard(item: RuleRuling, cardId: string) {
  item.cardIds = item.cardIds.filter(value => value !== cardId)
  normalizeRulingProducts(item)
}
function trackRulingEditor(itemId: string, event: Event) {
  const next = new Set(openRulingEditors.value)
  if ((event.currentTarget as HTMLDetailsElement).open) next.add(itemId)
  else next.delete(itemId)
  openRulingEditors.value = next
}
type HistoryDetail = { state: 'loading' | 'error' | 'loaded'; changes?: string; before?: string; after?: string }
const historyDetails = ref<Record<string, HistoryDetail>>({})
const historyLoading = ref(false)
const historyError = ref('')
let historyRevision = 0

async function loadHistory() {
  const revision = ++historyRevision
  historyLoading.value = true
  historyError.value = ''
  historyDetails.value = {}
  history.value = []
  try {
    const rows = await adminApi.contentBatches({ summaryOnly: true })
    if (revision === historyRevision) history.value = rows
  } catch (error) {
    if (revision === historyRevision) historyError.value = error instanceof Error ? error.message : '发布历史读取失败'
  } finally {
    if (revision === historyRevision) historyLoading.value = false
  }
}
async function showHistoryItem(batch: ContentBatch, event: Event) {
  if (!(event.currentTarget as HTMLDetailsElement).open) return
  const id = batch.id
  const details = historyDetails.value
  if (details[id] && details[id].state !== 'error') return
  details[id] = { state: 'loading' }
  try {
    const rows = await adminApi.contentBatches({ batchId: id })
    if (historyDetails.value !== details) return
    const item = rows.find(row => row.id === id)?.items[0]
    if (!item) throw new Error('找不到发布记录')
    const before = historyItem(batch, item.previousValue)
    const after = historyItem(batch, item.publishedValue)
    // 只缓存当前条目的差异和标题。前后两份完整文档在这里释放。
    details[id] = { state: 'loaded', changes: historyChanges(before, after), before: historyPreview(before), after: historyPreview(after) }
  } catch {
    details[id] = { state: 'error' }
  }
}
function historySummary(batch: ContentBatch) {
  return batch.sourceBatchId?.split('/').at(-1) || '规则条目'
}
function historyItem(batch: ContentBatch, value: string) {
  const [, collection, itemId] = (batch.sourceBatchId || '').split('/')
  const document = JSON.parse(value || '{}') as Record<string, Array<Record<string, unknown>>>
  return document[collection]?.find(item => String(item.id).toLocaleLowerCase() === itemId?.toLocaleLowerCase())
}
function historyChanges(before?: Record<string, unknown>, after?: Record<string, unknown>) {
  if (!before && !after) return '无可读差异'
  if (!before) return '首次发布'
  if (!after) return '条目已从公开快照移除'
  const fields = [...new Set([...Object.keys(before), ...Object.keys(after)])]
    .filter(key => JSON.stringify(before[key]) !== JSON.stringify(after[key]))
  return fields.length ? `变更字段：${fields.join('、')}` : '内容未变化'
}
function historyPreview(row?: Record<string, unknown>) {
  return row ? String(row.question || row.title || row.chapter || row.topic || row.id || '未命名条目') : '无公开版本'
}
function addRuling(sourceId = '') {
  if (entries.value.length >= RULING_ENTRY_LIMIT) return notice('裁定库已达 10000 条上限')
  const id = `RULING-${new Date().toISOString().slice(0, 10).replaceAll('-', '')}-${entries.value.length + 1}`
  entries.value.unshift({ id, scope: 'card', question: '', answer: '', category: '单卡裁定',
    sourceKind: 'user-ruling', sourceRef: '待补充确认来源', recordedAt: new Date().toISOString().slice(0, 10),
    status: 'pending', cardIds: [], productIds: [], tags: [], topics: ['effects-stack'],
    sourceIds: sourceId ? [sourceId] : [], supersedes: sourceId ? [sourceId] : [] })
  workspace.value = 'drafts'
  documentType.value = 'ruling'
  reference.value = null
  void revealDraftItem(id)
}
function startFromSource(sourceId: string) { selectedSource.value = sourceId; addRuling(sourceId) }
function removeRuling(index: number) {
  const item = entries.value[index]
  if (item) dropPublishQueue('rules.rulings', 'entries', item.id)
  entries.value.splice(index, 1)
}
function mediaFor(id: unknown) { return ruleMedia.value.find(item => item.id === id) }
function centerCollectionLength(collection: string) {
  const document = ruleCenterDocument.value as unknown as Record<string, unknown[]>
  return document[collection]?.length || 0
}
function ruleMediaUploaded(media: SiteMedia, row: Record<string, any>) {
  ruleMedia.value = [media, ...ruleMedia.value.filter(item => item.id !== media.id)]
  row.mediaAssetId = media.id
}
function applyCenterEntry(entry: ContentEntry) {
  centerVersion.value = entry.version
  ruleCenterDocument.value = JSON.parse(entry.draftValue) as RuleCenterDocument
  publishedCenter.value = parsePublishedRuleCenter(entry.publishedValue)
}
async function addCenterItem(collection: string = activeCenterCollection.value) {
  if (!canDraft.value || centerReorderPending.value) return
  try {
    const saved = await saveCenter('', false)
    if (!saved) return
    const created = await adminApi.createRuleItem(collection, saved.version)
    applyCenterEntry(created)
    const document = ruleCenterDocument.value as unknown as Record<string, Array<Record<string, unknown>>>
    const itemId = String(document[collection]?.at(-1)?.id || '')
    workspace.value = 'drafts'
    activeCenterCollection.value = centerCollectionDefinitions.find(item => item.id === collection)?.id ?? activeCenterCollection.value
    notice('已新建规则资料子板块；稳定编号由系统自动分配')
    if (itemId) await revealDraftItem(itemId)
  } catch (error) { notice(error instanceof Error ? error.message : '规则资料子板块新建失败') }
}
function settleCenterReorderWaiters(error?: unknown) {
  const waiters = centerReorderWaiters
  centerReorderWaiters = []
  waiters.forEach(({ resolve, reject }) => error ? reject(error) : resolve())
}
function scheduleCenterReorderFlush() {
  if (centerReorderTimer || centerReorderInFlight) return
  centerReorderTimer = setTimeout(() => {
    centerReorderTimer = null
    void flushCenterReorderSave()
  }, 220)
}
function scheduleCenterReorderSave(message: string): Promise<void> {
  centerReorderPending.value = true
  centerReorderDirty = true
  centerReorderMessage = message
  const promise = new Promise<void>((resolve, reject) => centerReorderWaiters.push({ resolve, reject }))
  scheduleCenterReorderFlush()
  return promise
}
async function flushCenterReorderSave() {
  if (centerReorderInFlight || !centerReorderDirty) return
  centerReorderInFlight = true
  centerReorderDirty = false
  const message = centerReorderMessage
  try {
    await saveCenter('', false)
    if (!centerReorderDirty) {
      centerReorderPending.value = false
      settleCenterReorderWaiters()
      notice(message)
    }
  } catch (error) {
    centerReorderPending.value = false
    centerReorderDirty = false
    settleCenterReorderWaiters(error)
    notice(error instanceof Error ? error.message : '规则资料调序保存失败')
  } finally {
    centerReorderInFlight = false
    if (centerReorderDirty) scheduleCenterReorderFlush()
  }
}
async function moveCenterItem(item: { collection: string; id: string; row: Record<string, any> }, direction: -1 | 1) {
  const document = ruleCenterDocument.value as unknown as Record<string, Array<Record<string, any>>>
  const items = document[item.collection] || []
  const index = items.findIndex(row => String(row.id) === item.id)
  const target = index + direction
  if (index < 0 || target < 0 || target >= items.length) return
  if (workspace.value === 'published') item.row.status = 'pending'
  const [moved] = items.splice(index, 1)
  items.splice(target, 0, moved)
  try {
    await scheduleCenterReorderSave(`规则资料顺序已保存为草稿；稳定编号 ${item.id} 未改变`)
    await revealDraftItem(item.id)
  } catch { /* flushCenterReorderSave emits one shared error for the coalesced batch */ }
}
function deleteCenterItem(item: { collection: string; id: string; title: string; state: PublicationState }) {
  if (centerReorderPending.value) {
    notice('规则资料调序正在合并保存，请稍候')
    return
  }
  const published = item.state !== 'draft'
  requestRiskAction({
    review: { id: item.collection + ' / ' + item.id }, allowed: () => canDraft.value && !centerReorderPending.value,
    inputs: () => [centerVersion.value, item.id, item.state, item.title],
    title: published ? '删除已发布规则资料' : '删除规则资料草稿',
    target: item.title,
    impact: published ? '此项会从玩家端公开规则中移除；审计历史保留。' : '此草稿将删除；编号不会复用。',
    confirmLabel: published ? '删除并取消公开' : '删除草稿',
    severity: 'danger',
    run: async () => {
      const deleted = await adminApi.deleteRuleItem(item.collection, item.id, centerVersion.value)
      applyCenterEntry(deleted)
      dropPublishQueue('rules.center', item.collection, item.id)
      history.value = []
      notice(published ? '规则资料已删除并同步从玩家端移除；审计历史已保留' : '规则资料草稿已删除；稳定编号不会复用')
    },
  })
}
function normalizeList(item: RuleRuling, key: 'tags' | 'sourceIds' | 'supersedes', value: string) { item[key] = split(value) }
async function revealDraftItem(itemId: string) {
  workspace.value = 'drafts'
  if (documentType.value === 'ruling') {
    rulingQuery.value = ''
    const index = visibleRulings.value.findIndex(row => row.item.id === itemId)
    rulingPage.value = index < 0 ? 1 : Math.floor(index / rulingPageSize) + 1
  }
  await nextTick()
  const editor = document.getElementById(`admin-rule-item-${itemId}`) as HTMLDetailsElement | null
  if (!editor) return
  editor.open = true
  editor.scrollIntoView({ block: 'center' })
}
const readPending = ref(false)
const readFailure = ref('')

async function load() {
  if (readPending.value) return
  if (centerReorderPending.value) {
    notice('规则资料调序正在合并保存，请稍候')
    return
  }
  busy.value = true
  readFailure.value = ''
  readPending.value = true
  try {
    const [rulings, center] = await Promise.all([
      adminApi.getContent('rules.rulings'), adminApi.getContent('rules.center'),
    ])
    cardCatalog.value = await loadDeckCatalog().catch(() => [] as DeckCard[])
    const parsedRulings = parseRulingDocument(rulings.draftValue)
    entries.value = !parsedRulings.length && !rulings.draftValue.trim() ? createRulingsDraft() : withPendingRulingSeeds(parsedRulings)
    normalizeAllRulingProducts()
    publishedRulings.value = parseRulingDocument(rulings.publishedValue)
    publishedCenter.value = parsePublishedRuleCenter(center.publishedValue)
    rulingVersion.value = rulings.version
    if (reference.value === 'history') void loadHistory()
    else history.value = []
    const centerDocument = JSON.parse(center.draftValue.trim() || JSON.stringify(createRuleCenterDraft())) as Record<string, unknown>
    centerDocument.schemaVersion = 2
    const collections = centerDocument as Record<string, Array<Record<string, unknown>>>
    collections.coreBlocks = (collections.coreBlocks || []).map((block, index) => ({ ...block,
      id: typeof block.id === 'string' && block.id ? block.id : coreRuleBlockId(index),
      status: typeof block.status === 'string' ? block.status : 'pending' }))
    for (const collection of ['quickStart', 'terms', 'tournament', 'versions'])
      collections[collection] = (collections[collection] || []).map(item => ({ ...item,
        status: typeof item.status === 'string' ? item.status : 'pending' }))
    ruleCenterDocument.value = centerDocument as unknown as RuleCenterDocument
    centerVersion.value = center.version
    ruleMedia.value = await loadSiteMediaReferences((collections.coreBlocks || [])
      .flatMap(block => typeof block.mediaAssetId === 'string' && block.mediaAssetId ? [block.mediaAssetId] : []))
    pendingPublishTargets.value = new Set()
    workspace.value ??= 'drafts'
  } catch (error) { readFailure.value = error instanceof Error ? error.message : '请重试' }
  finally { readPending.value = false; busy.value = false }
}
async function saveRulings(message = '裁定草稿已保存') {
  normalizeAllRulingProducts()
  const saved = await adminApi.saveContentDraft('rules.rulings', serializeRulingDocument(entries.value), rulingVersion.value)
  rulingVersion.value = saved.version
  notice(message)
}
async function saveCenter(message = '规则资料草稿已保存', show = true) {
  const saved = await adminApi.saveContentDraft('rules.center', ruleCenterDraft.value, centerVersion.value)
  centerVersion.value = saved.version
  if (show && message) notice(message)
  return saved
}
async function save(show = true) {
  if (centerReorderPending.value) {
    notice('规则资料调序正在合并保存，请稍候')
    return false
  }
  const result = await runMutation('rule-center:save', async () => {
    try {
      normalizeAllRulingProducts()
      const saved = await adminApi.saveContentDraftBatch([
        { key: 'rules.rulings', value: serializeRulingDocument(entries.value), expectedVersion: rulingVersion.value },
        { key: 'rules.center', value: ruleCenterDraft.value, expectedVersion: centerVersion.value },
      ])
      const rulings = saved.find(item => item.key === 'rules.rulings')
      const center = saved.find(item => item.key === 'rules.center')
      if (!rulings || !center) throw new Error('规则草稿批次返回不完整')
      rulingVersion.value = rulings.version
      centerVersion.value = center.version
      if (show) notice('规则中心与裁定草稿已保存；玩家只会看到审核后正式发布的快照')
      return true
    } catch (error) { notice(error instanceof Error ? error.message : '规则草稿保存失败'); return false }
  }, 350)
  return result ?? false
}
async function saveRulingItem(item: RuleRuling) {
  try { await saveRulings(`裁定 ${item.id} 已保存为草稿；公开版本未改变`) }
  catch (error) { notice(error instanceof Error ? error.message : '裁定草稿保存失败') }
}
async function saveCenterItem(itemId: string) {
  if (centerReorderPending.value) {
    notice('规则资料调序正在合并保存，请稍候')
    return
  }
  try { await saveCenter(`规则资料 ${itemId} 已保存为草稿；公开版本未改变`) }
  catch (error) { notice(error instanceof Error ? error.message : '规则资料草稿保存失败') }
}
async function returnRuling(item: RuleRuling) { item.status = 'pending'; await saveRulingItem(item); await revealDraftItem(item.id) }
async function returnCenter(item: Record<string, unknown>, itemId: string) { item.status = 'pending'; await saveCenterItem(itemId); await revealDraftItem(itemId) }
async function preview() {
  if (await save(false)) try {
    const result = await adminApi.previewContent(['rules.center', 'rules.rulings'])
    notice(`发布预览完成：${result.items.filter(item => item.wouldChange).length} 项将更新；未写入玩家端`)
  } catch (error) { notice(error instanceof Error ? error.message : '发布预览失败') }
}
async function publishPending() {
  if (!pendingPublishCount.value || centerReorderPending.value || publishPendingBusy.value) return
  publishPendingBusy.value = true
  try {
    // Persist the current editor state once, then publish the queued targets against
    // the two returned versions in one server transaction.
    if (!await save(false)) return
    const targets = [...pendingPublishTargets.value].map(value => {
      const [key, collection, ...idParts] = value.split('/')
      return { key: key as 'rules.rulings' | 'rules.center', collection, itemId: idParts.join('/') }
    })
    const result = await adminApi.publishRuleItemsBatch(targets, rulingVersion.value, centerVersion.value)
    for (const entry of result.entries) {
      if (entry.key === 'rules.rulings') {
        rulingVersion.value = entry.version
        entries.value = parseRulingDocument(entry.draftValue)
        publishedRulings.value = parseRulingDocument(entry.publishedValue)
      } else if (entry.key === 'rules.center') {
        centerVersion.value = entry.version
        ruleCenterDocument.value = JSON.parse(entry.draftValue) as RuleCenterDocument
        publishedCenter.value = parsePublishedRuleCenter(entry.publishedValue)
      }
    }
    history.value = []
    pendingPublishTargets.value = new Set()
    notice('已一次性发布 ' + result.publishedCount + ' 项待审核内容；未列入队列的草稿保持不公开')
  } catch (error) {
    notice(error instanceof Error ? error.message : '待审核内容批量发布失败')
  } finally {
    publishPendingBusy.value = false
  }
}
onMounted(load)
</script>

<template>
  <section class="ruling-admin">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction" />
    <header><div><small>RULE CENTER REVIEW</small><h3>规则中心与 FAQ 裁定库</h3><p>每条内容的预览、草稿保存和审核发布集中在同一工作区。玩家只读取已发布快照。</p></div><div class="actions"><button :disabled="busy || centerReorderPending || mutationBusy || publishPendingBusy" @click="load">{{ busy ? '读取中…' : readFailure ? '重试' : '刷新' }}</button><template v-if="workspace"><button v-if="canDraft" :disabled="mutationBusy || publishPendingBusy" @click="addRuling()">＋ 新建裁定</button><button v-if="canDraft" :disabled="centerReorderPending || mutationBusy || publishPendingBusy" @click="save()">保存全部草稿</button><button v-if="canDraft" :disabled="centerReorderPending || mutationBusy || publishPendingBusy" @click="preview">预览全部差异</button><button v-if="hasPermission('admin.content.publish')" class="publish batch-publish" :disabled="!pendingPublishCount || centerReorderPending || mutationBusy || publishPendingBusy" @click="publishPending">{{ publishPendingBusy ? '发布中…' : `发布待审核项（${pendingPublishCount}）` }}</button></template></div></header>
    <p v-if="readPending" role="status" data-read-state="loading">正在读取规则资料…</p>
    <p v-else-if="readFailure" role="alert" data-read-state="error">规则资料读取失败 · {{ readFailure }}<span v-if="workspace">以下内容未完整刷新，请核对后再操作。</span></p>
    <template v-if="workspace">
    <nav class="workspace-tabs" aria-label="规则审核工作区"><button v-for="(_, id) in workspaceLabels" :key="id" :class="{ active: workspace === id }" @click="selectWorkspace(id)"><b>{{ workspaceLabels[id] }}</b><span>{{ workspaceCounts[id] }}</span></button></nav>
    <div class="review-summary"><b>规则中心 {{ centerVersion }} · 裁定库 {{ rulingVersion }}</b><span>状态由草稿、已发布快照、生效时间、字段差异和替代关系自动派生。</span></div>
    </template>

    <section v-if="workspace === 'drafts' || workspace === 'published'" class="workspace-panel">
      <header><div><small>{{ workspace === 'drafts' ? 'DRAFT REVIEW' : 'PUBLISHED' }}</small><h4>{{ workspaceLabels[workspace] }}</h4></div><p>{{ workspace === 'drafts' ? '待审核和已发布后修改的对象在这里处理。' : '当前已生效和已审核待生效的对象在这里查看。' }}</p></header>
      <nav class="document-type" aria-label="内容类型">
        <button :aria-pressed="documentType === 'center'" @click="documentType='center'">规则正文 · {{ activeCenterItems.length }}</button>
        <button :aria-pressed="documentType === 'ruling'" @click="documentType='ruling'">裁定问答 · {{ visibleRulings.length }}</button>
      </nav>
      <template v-if="documentType === 'center'">
      <nav class="center-collection-tabs" aria-label="规则资料板块"><button v-for="group in centerCollectionDefinitions" :key="group.id" type="button" :class="{ active: activeCenterCollection === group.id }" @click="activeCenterCollection = group.id"><span>{{ group.label }}</span><b>{{ centerCollectionCounts[group.id] || 0 }}</b></button></nav>
      <section v-if="canDraft && workspace === 'drafts'" class="center-create-bar"><span>新建规则资料子板块</span><div><button v-for="group in centerCollectionDefinitions" :key="group.id" type="button" @click="addCenterItem(group.id)">＋ {{ group.label }}</button></div></section>
      </template>
      <section v-if="activeCenterGroup" class="item-group"><header class="center-group-heading"><div><h4>{{ activeCenterGroup.label }} · {{ activeCenterGroup.items.length }} 项</h4><p>当前只显示这个板块的内容。</p></div><button v-if="canDraft && workspace === 'drafts'" type="button" @click="addCenterItem()">＋ 新增</button></header>
        <details v-for="item in activeCenterGroup.items" :id="`admin-rule-item-${item.id}`" :key="`${item.collection}-${item.id}`" class="admin-item-card center-editor">
          <summary><span><b>{{ item.title }}</b><small>{{ stateLabels[item.state] }}</small></span><em>{{ workspace === 'published' ? '查看已发布内容' : '查看与操作' }}</em></summary>
          <button v-if="workspace === 'drafts'" class="compare" @click="comparison={id:item.id,collection:item.collection}">核对公开版本</button>
          <template v-if="workspace === 'published'"><div class="admin-item-preview published-preview"><small>玩家端预览 · {{ stateLabels[item.state] }}</small><b>{{ item.title }}</b><p>{{ item.row.text || item.row.body || item.row.summary }}</p><span>{{ item.row.effectiveAt ? `${item.state === 'scheduled' ? '计划生效' : '生效时间'}：${new Date(String(item.row.effectiveAt)).toLocaleString('zh-CN')}` : '当前已生效' }}</span></div><div class="item-actions published-actions"><button v-if="canDraft" @click="returnCenter(item.row, item.id)">退回修改</button></div></template>
          <template v-else><div class="admin-item-preview"><small>玩家端预览</small><b>{{ item.title }}</b><p>{{ item.row.text || item.row.body || item.row.summary }}</p><span v-if="item.row.effectiveAt">计划生效：{{ new Date(item.row.effectiveAt).toLocaleString('zh-CN') }}</span></div>
          <fieldset :disabled="!canDraft"><div class="form-grid">
            <template v-if="item.collection === 'coreBlocks'"><label>一级章节<input v-model.trim="item.row.topic" maxlength="100" placeholder="例如：核心概念"></label><label>二级板块名<input v-model.trim="item.row.chapter" maxlength="100" placeholder="例如：黄金规则"></label></template><label v-else class="wide">标题<input v-model.trim="item.row.title" maxlength="300"></label>
            <label v-if="item.collection === 'coreBlocks'" class="wide">规则正文<textarea v-model.trim="item.row.text" rows="5" maxlength="12000"></textarea></label><label v-else-if="item.collection === 'versions'" class="wide">版本摘要<textarea v-model.trim="item.row.summary" rows="5" maxlength="12000"></textarea></label><label v-else class="wide">正文<textarea v-model.trim="item.row.body" rows="5" maxlength="12000"></textarea></label>
            <div v-if="item.collection === 'coreBlocks'" class="wide rule-media-editor"><span>子板块图片（可选）</span><SiteMediaPicker v-model="item.row.mediaAssetId" kind="rule" :selected-media="mediaFor(item.row.mediaAssetId)" @selected="ruleMediaUploaded($event, item.row)"/><img v-if="mediaFor(item.row.mediaAssetId)" :src="mediaFor(item.row.mediaAssetId)?.thumbnailUrl" :alt="mediaFor(item.row.mediaAssetId)?.altText"><details><summary>上传新的规则图片</summary><MediaUploadField kind="rule" :initial-alt="item.row.chapter || '规则示意图'" @uploaded="ruleMediaUploaded($event, item.row)" @notice="notice"/></details></div>
            <label v-if="item.collection !== 'coreBlocks'">来源说明<input v-model.trim="item.row.sourceRef" maxlength="300"></label><label>生效时间（北京时间，可留空）<input :value="effectiveInput(String(item.row.effectiveAt || ''))" type="datetime-local" @input="setCenterEffective(item.row, ($event.target as HTMLInputElement).value)"></label>
          </div></fieldset>
          <div class="item-actions"><button v-if="canDraft" :disabled="item.index === 0" @click="moveCenterItem(item, -1)">上移</button><button v-if="canDraft" :disabled="item.index === centerCollectionLength(item.collection) - 1" @click="moveCenterItem(item, 1)">下移</button><button v-if="canDraft" :disabled="centerReorderPending" @click="saveCenterItem(item.id)">保存此项</button><button v-if="canDraft" class="danger" :disabled="centerReorderPending" @click="deleteCenterItem(item)">删除</button><button v-if="hasPermission('admin.content.publish')" class="publish-toggle" :aria-checked="isPublishQueued('rules.center', item.collection, item.id)" @click="togglePublishQueue('rules.center', item.collection, item.id)">{{ isPublishQueued('rules.center', item.collection, item.id) ? '已列入待发布' : '待审核 / 发布' }}</button></div></template>
          <div v-if="workspace === 'published'" class="item-actions published-order-actions"><button v-if="canDraft" :disabled="item.index === 0" @click="moveCenterItem(item, -1)">退回并上移</button><button v-if="canDraft" :disabled="item.index === centerCollectionLength(item.collection) - 1" @click="moveCenterItem(item, 1)">退回并下移</button><button v-if="canDraft" class="danger" @click="deleteCenterItem(item)">删除并取消公开</button></div>
        </details>
      </section>
      <nav v-if="documentType === 'ruling' && visibleRulings.length" class="ruling-pages" aria-label="裁定问答分页">
        <input v-model="rulingQuery" type="search" aria-label="搜索裁定" placeholder="编号、问题、答案或卡号" @input="rulingPage = 1">
        <span aria-live="polite">{{ matchingRulings.length }} 条 · 第 {{ currentPage }} / {{ pageCount }} 页</span>
        <button type="button" :disabled="currentPage <= 1" @click="rulingPage = currentPage - 1">上一页</button>
        <button type="button" :disabled="currentPage >= pageCount" @click="rulingPage = currentPage + 1">下一页</button>
      </nav>
      <section v-if="activeRulingItems.length" class="item-group"><h4>裁定问答</h4>
        <details v-for="row in activeRulingItems" :id="`admin-rule-item-${row.item.id}`" :key="row.item.id" class="admin-item-card ruling-editor" @toggle="trackRulingEditor(row.item.id, $event)">
          <summary><span><b>{{ row.item.question || row.item.id }}</b><small>{{ rulingHeading(row.item) }} · {{ row.item.id }} · {{ stateLabels[row.state] }}</small></span><em>{{ workspace === 'published' ? '查看已发布内容' : '查看与操作' }}</em></summary>
          <button v-if="workspace === 'drafts'" class="compare" @click="comparison={id:row.item.id,collection:'entries'}">核对公开版本</button>
          <template v-if="openRulingEditors.has(row.item.id)"><template v-if="workspace === 'published'"><div class="admin-item-preview published-preview"><small>玩家端预览 · {{ stateLabels[row.state] }}</small><b>问：{{ row.item.question || '尚未填写问题' }}</b><p>答：{{ row.item.answer || '尚未填写裁定' }}</p><span>{{ row.item.effectiveAt ? `${row.state === 'scheduled' ? '计划生效' : '生效时间'}：${new Date(row.item.effectiveAt).toLocaleString('zh-CN')}` : '当前已生效' }}</span></div><div class="item-actions published-actions"><button v-if="canDraft" @click="returnRuling(row.item)">退回修改</button></div></template><template v-else><div class="admin-item-preview"><small>玩家端预览 · {{ rulingHeading(row.item) }}</small><b>问：{{ row.item.question || '尚未填写问题' }}</b><p>答：{{ row.item.answer || '尚未填写裁定' }}</p><span>{{ row.item.category }}<template v-if="row.item.effectiveAt"> · 计划生效：{{ new Date(row.item.effectiveAt).toLocaleString('zh-CN') }}</template></span></div>
          <fieldset :disabled="!canDraft"><div class="form-grid">
            <label>稳定 ID<input v-model.trim="row.item.id" maxlength="100"></label><label>草稿状态<select v-model="row.item.status"><option value="pending">待复核</option><option value="published">已有发布版本</option><option value="superseded">已替代</option></select></label>
            <label>内容类型<select v-model="row.item.scope" @change="normalizeRulingProducts(row.item)"><option value="general">通用规则</option><option value="card">单卡裁定</option><option value="errata">勘误</option><option value="construction">构筑与限制</option><option value="tournament">赛事规则</option></select></label><label>来源类型<select v-model="row.item.sourceKind"><option value="rulebook">规则书</option><option value="official-faq">官方 FAQ</option><option value="user-ruling">用户确认裁定</option><option value="designer-ruling">设计者确认裁定</option></select></label>
            <label>展示分类<input v-model.trim="row.item.category" maxlength="100"></label><label>记录日期<input v-model="row.item.recordedAt" type="date"></label><label>生效时间（北京时间，可留空）<input :value="effectiveInput(row.item.effectiveAt)" type="datetime-local" @input="setEffective(row.item, ($event.target as HTMLInputElement).value)"></label><label>来源说明<input v-model.trim="row.item.sourceRef" maxlength="300"></label>
            <fieldset class="wide topic-selector"><legend>规则主题</legend><button v-for="topic in RULE_TOPIC_DEFINITIONS" :key="topic.id" type="button" :class="{ active: row.item.topics.includes(topic.id) }" :aria-pressed="row.item.topics.includes(topic.id)" @click="toggleTopic(row.item, topic.id)">{{ topic.label }}</button></fieldset>
            <label class="wide">问题<input v-model.trim="row.item.question" maxlength="500"></label><label class="wide">规范裁定<textarea v-model.trim="row.item.answer" rows="5" maxlength="8000"></textarea></label>
            <div class="wide linked-cards"><span>关联卡牌</span><div class="linked-card-grid"><article v-for="linked in linkedCards(row.item)" :key="linked.id"><button v-if="linked.card" type="button" class="linked-card-image" :aria-label="`查看${linked.card.nameZh}卡牌详情`" @click="detailCard = linked.card"><CardImage :card-id="linked.card.id" :legacy-url="linked.card.imageUrl" :alt="linked.card.nameZh" intent="thumb"/></button><div><b>{{ linked.card?.nameZh || '待识别卡牌' }}</b><small>{{ linked.card ? displayCardNumber(linked.card) : linked.id }}</small><button type="button" class="card-chip" @click="removeCard(row.item, linked.id)">移除关联</button></div></article><p v-if="!row.item.cardIds.length && (row.item.scope === 'card' || row.item.scope === 'errata')" class="missing-link">待补关联：单卡裁定必须选择规范卡牌，不会从问题正文猜测。</p></div><button type="button" @click="pickerTarget = row.item">＋ 从卡牌图鉴选择</button></div>
            <div class="derived-products"><span>自动归属产品</span><div><b v-for="product in row.item.productIds" :key="product">{{ product }}</b><em v-if="!row.item.productIds.length">选择关联卡牌后自动生成</em></div><small>保存与发布时按规范卡牌目录重新计算，不可手工修改。</small></div>
            <label>搜索标签（逗号分隔）<input :value="join(row.item.tags)" @change="normalizeList(row.item, 'tags', ($event.target as HTMLInputElement).value)"></label><label>原始来源 ID（逗号分隔）<input :value="join(row.item.sourceIds)" @change="normalizeList(row.item, 'sourceIds', ($event.target as HTMLInputElement).value)"></label><label class="wide">替代的旧条目 ID（逗号分隔）<input :value="join(row.item.supersedes)" @change="normalizeList(row.item, 'supersedes', ($event.target as HTMLInputElement).value)"></label>
          </div></fieldset>
          <div class="item-actions"><button v-if="canDraft" @click="saveRulingItem(row.item)">保存此项</button><button v-if="canDraft && row.state === 'draft'" class="danger" @click="removeRuling(row.index)">移除草稿</button><button v-if="hasPermission('admin.content.publish')" class="publish-toggle" :aria-checked="isPublishQueued('rules.rulings', 'entries', row.item.id)" @click="togglePublishQueue('rules.rulings', 'entries', row.item.id)">{{ isPublishQueued('rules.rulings', 'entries', row.item.id) ? '已列入待发布' : '待审核 / 发布' }}</button></div></template></template>
        </details>
      </section>
      <p v-if="documentType === 'center' ? !activeCenterGroup?.items.length : !activeRulingItems.length" class="empty">当前分组暂无条目</p>
    </section>

    <AdminDrawer v-if="comparison && difference" title="草稿与公开内容" @close="comparison=undefined">
      <h4>{{ comparison.id }}</h4>
      <p v-if="!difference.exists">当前没有公开版本</p>
      <p v-if="!difference.changes.length">内容字段一致。排序变化请在板块中核对。</p>
      <dl class="field-diff">
        <template v-for="change in difference.changes" :key="change.key">
          <dt>{{ change.label }}</dt>
          <dd v-if="difference.exists"><b>公开</b> {{ change.before }}</dd>
          <dd><b>草稿</b> {{ change.after }}</dd>
        </template>
      </dl>
    </AdminDrawer>
    <AdminDrawer v-if="reference" :title="workspaceLabels[reference]" @close="reference=null">
    <section v-if="reference === 'sources'" class="workspace-panel source-workspace"><header><div><small>SOURCES</small><h4>来源</h4></div><p>原始资料只供复核，不会直接成为公开答案。</p></header>
      <div class="review-summary"><b>原始来源复核：{{ reviewCount }} / {{ LEGACY_FAQ_SOURCES.length }}</b><span>发现冲突时先标记、再改写；不能从卡效实现或其他游戏术语反推答案。</span></div>
      <input v-model="sourceQuery" class="source-search" placeholder="搜索原始问题或关键词">
      <div class="source-list"><article v-for="source in visibleSources" :key="source.id" :data-state="source.reviewState"><div><small>{{ source.id }} · {{ source.type }} · {{ sourceStates[source.reviewState] }}</small><b>{{ source.question }}</b><p>{{ source.answer }}</p><em v-if="source.note">{{ source.note }}</em></div><button v-if="canDraft && (source.reviewState === 'pending-review' || source.reviewState === 'conflict-flagged')" @click="startFromSource(source.id)">据此新建草稿</button></article></div>
      <p v-if="selectedSource" class="selected-source">最近选用来源：{{ selectedSource }}</p>
    </section>

    <section v-else-if="reference === 'history'" class="workspace-panel history-workspace"><header><div><small>HISTORY</small><h4>历史与已替代</h4></div><p>已替代对象与逐项发布记录集中核对，历史不会一键覆盖当前草稿。</p></header>
      <section v-if="supersededCenterItems.length || supersededRulingItems.length" class="superseded-list"><h4>已替代对象</h4><article v-for="item in supersededCenterItems" :key="item.id"><b>{{ item.title }}</b><span>{{ item.id }} · 规则资料</span></article><article v-for="row in visibleSuperseded" :key="row.item.id"><b>{{ row.item.question || row.item.id }}</b><span>{{ row.item.id }} · 裁定问答</span><p v-for="next in replacements.get(row.item.id)" :key="next.id">替代项 · {{ next.id }} {{ next.question }}</p></article>
        <button v-if="visibleSuperseded.length < supersededRulingItems.length" type="button" @click="supersededLimit += rulingPageSize">显示更多已替代裁定</button>
      </section>
      <section class="rule-history"><h4>规则发布历史</h4>
        <p v-if="historyLoading" role="status">正在读取发布历史…</p>
        <p v-else-if="historyError" role="alert">{{ historyError }} <button type="button" @click="loadHistory">重试</button></p>
        <p v-else-if="!ruleHistory.length" class="empty">尚无逐项发布历史</p>
        <details v-for="batch in ruleHistory" :key="batch.id" @toggle="showHistoryItem(batch, $event)">
          <summary><span><b>{{ historySummary(batch) }}</b><small>{{ batch.actorName }} · {{ new Date(batch.createdAt).toLocaleString('zh-CN') }}</small></span><code>{{ batch.sourceBatchId }}</code></summary>
          <div class="history-diff">
            <p v-if="historyDetails[batch.id]?.state === 'error'" role="alert">读取失败，请收起后重试</p>
            <p v-else-if="historyDetails[batch.id]?.state !== 'loaded'" role="status">正在读取变更…</p>
            <template v-else><p>{{ historyDetails[batch.id].changes }}</p><p><b>发布前</b>{{ historyDetails[batch.id].before }}</p><p><b>发布后</b>{{ historyDetails[batch.id].after }}</p></template>
          </div>
        </details>
      </section>
      <details class="raw-rule-document"><summary>高级：查看原始结构（只读）</summary><pre>{{ ruleCenterDraft }}</pre></details>
    </section>
    </AdminDrawer>
    <SingleCardPicker v-if="pickerTarget" title="选择关联规则的卡牌" @select="selectCard" @close="pickerTarget = null" />
    <CatalogCardDetails v-if="detailCard" :card="detailCard" @close="detailCard = null"/>
  </section>
</template>

<style scoped>
.document-type{display:flex;gap:6px;flex-wrap:wrap;margin:12px 0}
.document-type button[aria-pressed=true]{color:#f4d48d;border-color:#c59859;background:#362912}
.compare{margin:8px 0}.field-diff dt{margin:10px 0;color:#e8c47c}
.field-diff dd{margin:0 0 6px;line-height:1.65;white-space:pre-wrap;overflow-wrap:anywhere}.field-diff b{color:#aabecb}
.ruling-admin :deep(dialog) .workspace-panel{padding:0;max-width:100%;overflow-wrap:anywhere}
.ruling-admin :deep(dialog) :is(.workspace-panel>header,.source-list article,.rule-history summary,.superseded-list article){display:flex;flex-direction:column;align-items:stretch;gap:8px}
.ruling-admin :deep(dialog) :is(.source-list,.history-diff){display:grid;grid-template-columns:minmax(0,1fr)}

.ruling-admin{box-sizing:border-box;width:min(100%,1680px);margin:0 auto;padding:22px;border:1px solid #35424a;background:#0e161d;font-family:'Microsoft YaHei','微软雅黑',sans-serif}.ruling-admin>header{display:flex;align-items:center;justify-content:space-between;gap:20px;margin:-22px -22px 18px;padding:22px;border-bottom:1px solid #35424a;background:#101821}.ruling-admin small{color:#55c6cd;font-size:12px;font-weight:900;letter-spacing:.12em}.ruling-admin h3{margin:6px 0}.ruling-admin p{color:#98a4a9;font-size:14px;line-height:1.65}.actions{display:flex;flex-wrap:wrap;justify-content:flex-end;gap:8px}.ruling-admin button,.ruling-admin input,.ruling-admin textarea,.ruling-admin select{box-sizing:border-box;min-height:40px;padding:9px 11px;border:1px solid #4a5860;background:#070d12;color:#fff;font:14px 'Microsoft YaHei','微软雅黑',sans-serif}.workspace-tabs{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:7px;margin-bottom:12px}.workspace-tabs button{display:flex;align-items:center;justify-content:space-between;gap:8px;text-align:left}.workspace-tabs button.active{border-color:#d1ad54;background:#2b2515;color:#f0d47b}.workspace-tabs span{display:grid;min-width:24px;height:24px;place-items:center;border-radius:12px;background:#15242a;color:#9adadd;font-size:12px}.review-summary{display:flex;gap:14px;padding:14px;border-left:3px solid #d1ad54;background:#171811;color:#c9c4b6;font-size:14px;line-height:1.7}.review-summary b{flex:0 0 auto;color:#efd170}.workspace-panel{margin-top:14px;padding:16px;border:1px solid #3d4a52;background:#091016}.workspace-panel>header{display:flex;align-items:flex-end;justify-content:space-between;gap:18px;margin-bottom:12px}.workspace-panel>header h4{margin:4px 0 0;font-size:18px}.workspace-panel>header p{margin:0}.item-group{display:grid;gap:8px;margin-top:14px}.item-group>h4,.rule-history>h4,.superseded-list>h4{margin:0 0 4px;color:#d8bc69}.admin-item-card{border:1px solid #344149;background:#0d151b}.admin-item-card>summary{display:flex;align-items:center;justify-content:space-between;gap:14px;padding:12px;cursor:pointer}.admin-item-card>summary span{display:grid;gap:4px}.admin-item-card>summary small{letter-spacing:0}.admin-item-card>summary em{color:#8f9ba0;font-size:12px;font-style:normal}.admin-item-preview{display:grid;gap:7px;margin:0 12px;padding:12px;border-left:3px solid #47747a;background:#091116}.admin-item-preview small{letter-spacing:0}.admin-item-preview b{color:#e7eceb}.admin-item-preview p{margin:0;white-space:pre-line}.admin-item-preview span{color:#87969c;font-size:12px}.published-preview{border-left-color:#b09147;background:#11150f}.admin-item-card fieldset{margin:0;padding:0;border:0}.form-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px;padding:12px}.form-grid label{display:grid;gap:6px;color:#c0c8ca;font-size:13px;font-weight:800}.form-grid input,.form-grid textarea,.form-grid select{width:100%}.form-grid textarea{resize:vertical}.form-grid .wide{grid-column:1/-1}.item-actions{display:flex;flex-wrap:wrap;justify-content:flex-end;gap:8px;padding:12px;border-top:1px solid #303c43}.published-actions{border-top:0}.item-actions .publish{border-color:#2f785e;background:#0d251c;color:#7fe0b9}.danger{border-color:#81434c!important;background:#281117!important;color:#eea6ae!important}.topic-selector{display:flex;flex-wrap:wrap;gap:7px;padding:10px;border:1px solid #35424a}.topic-selector legend,.linked-cards>span{color:#c0c8ca;font-size:13px;font-weight:800}.topic-selector button.active{border-color:#d1ad54;background:#2b2515;color:#efd170}.linked-cards{display:grid;gap:7px}.linked-cards>div{display:flex;flex-wrap:wrap;gap:7px}.card-chip{border-color:#427278!important;background:#10272a!important;color:#9ee4e8!important}.source-search{width:100%;margin:12px 0}.source-list{display:grid;gap:8px}.source-list article{display:flex;justify-content:space-between;gap:14px;padding:13px;border:1px solid #35424a;background:#0d151b}.source-list article[data-state="conflict-flagged"]{border-color:#a46145;background:#241713}.source-list article[data-state="replaced"]{opacity:.65}.source-list article div{display:grid;gap:6px}.source-list article small{color:#d7bc69;letter-spacing:0}.source-list article p{margin:0;white-space:pre-line}.source-list article em{color:#e2b37e;font-size:13px;font-style:normal}.source-list article button{height:max-content;flex:0 0 auto}.selected-source{color:#d8bc69!important}.superseded-list,.rule-history{display:grid;gap:8px}.superseded-list article,.rule-history>details{padding:10px;border:1px solid #344149;background:#0d151b}.superseded-list article{display:grid;gap:4px}.superseded-list span{color:#8d999f;font-size:12px}.rule-history{margin-top:18px}.rule-history>details>summary{display:flex;align-items:center;justify-content:space-between;gap:12px}.rule-history>details>summary span{display:grid;gap:3px}.history-diff{display:grid;gap:5px;margin-top:10px;padding:10px;background:#081016}.history-diff p{display:grid;grid-template-columns:72px 1fr;gap:8px;color:#c6ced0}.history-diff p:first-child{display:block;color:#e2c878}.rule-history code{color:#d8bc69;font-size:12px;overflow-wrap:anywhere}.raw-rule-document{margin-top:16px}.raw-rule-document summary{cursor:pointer;color:#d8bc69;font-weight:900}.raw-rule-document pre{max-height:360px;overflow:auto;padding:12px;background:#05090c;color:#aeb9bd;font:12px/1.55 Consolas,'Courier New',monospace;white-space:pre-wrap}.empty{padding:32px;text-align:center}
.linked-cards{align-content:start}.linked-card-grid{display:grid!important;grid-template-columns:repeat(auto-fill,minmax(220px,1fr));gap:9px!important}.linked-card-grid article{display:grid;grid-template-columns:80px minmax(0,1fr);gap:10px;padding:8px;border:1px solid #35424a;background:#091116}.linked-card-image{width:80px;min-height:112px!important;padding:0!important;overflow:hidden}.linked-card-image :deep(.l12-card-image),.linked-card-image :deep(img){width:100%;height:100%;object-fit:contain}.linked-card-grid article>div{display:flex!important;min-width:0;flex-direction:column;align-items:flex-start;gap:5px!important}.linked-card-grid article b{overflow-wrap:anywhere}.linked-card-grid article small{color:#91a0a5;letter-spacing:0}.linked-card-grid .card-chip{margin-top:auto}.missing-link{grid-column:1/-1;margin:0;padding:10px;border:1px dashed #765e34;color:#d8bc69;font-size:12px}.derived-products{display:grid;align-content:start;gap:7px}.derived-products>span{color:#c0c8ca;font-size:13px;font-weight:800}.derived-products>div{display:flex;min-height:40px;flex-wrap:wrap;align-items:center;gap:6px;padding:7px;border:1px solid #35424a;background:#070d12}.derived-products b{padding:4px 7px;background:#16242a;color:#8ad5d8;font-size:12px}.derived-products em,.derived-products small{color:#849197;font-size:12px;font-style:normal;line-height:1.5}
.center-create-bar{display:flex;align-items:center;justify-content:space-between;gap:12px;margin-top:14px;padding:12px;border:1px solid #3d4a52;background:#0d151b}.center-create-bar>span,.rule-media-editor>span{color:#d8bc69;font-size:13px;font-weight:900}.center-create-bar>div{display:flex;flex-wrap:wrap;justify-content:flex-end;gap:7px}.center-collection-tabs{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:7px;margin-top:14px}.center-collection-tabs button{display:flex;align-items:center;justify-content:space-between;gap:8px;text-align:left}.center-collection-tabs button.active{border-color:#d1ad54;background:#2b2515;color:#f0d47b}.center-collection-tabs b{display:grid;min-width:24px;height:24px;place-items:center;border-radius:12px;background:#15242a;color:#9adadd;font-size:12px}.center-group-heading{display:flex;align-items:center;justify-content:space-between;gap:12px}.center-group-heading h4{margin:0}.center-group-heading p{margin:4px 0 0;color:#87969c;font-size:12px}.rule-media-editor{display:grid;gap:9px;padding:12px;border:1px solid #35424a;background:#091116}.rule-media-editor>select{width:100%}.rule-media-editor>img{display:block;max-width:min(100%,520px);max-height:300px;object-fit:contain;border:1px solid #45535b;background:#04080b}.rule-media-editor>details{border:1px solid #35424a}.rule-media-editor>details>summary{padding:10px;cursor:pointer;color:#8ad5d8;font-weight:900}.rule-media-editor>details :deep(.media-upload-field){margin:10px}.published-order-actions{border-top:1px solid #303c43}
.ruling-admin,.ruling-admin>*,.workspace-panel,.workspace-panel>*,.item-group,.admin-item-card,.admin-item-card>*,.form-grid,.form-grid>*,.admin-item-card fieldset{box-sizing:border-box;min-width:0;max-width:100%}.ruling-admin input,.ruling-admin textarea,.ruling-admin select{min-width:0;max-width:100%}
@media(max-width:900px){.workspace-tabs{grid-template-columns:repeat(2,minmax(0,1fr))}}
@media(max-width:760px){.ruling-admin>header,.workspace-panel>header,.source-list article,.center-create-bar,.center-group-heading{align-items:flex-start;flex-direction:column}.actions,.center-create-bar>div{justify-content:flex-start}.form-grid{grid-template-columns:1fr}.workspace-tabs{grid-template-columns:1fr}.center-collection-tabs{grid-template-columns:repeat(2,minmax(0,1fr))}.review-summary{flex-direction:column}.item-actions{justify-content:flex-start}.rule-media-editor>details :deep(.media-upload-field){margin:6px}}
@media(max-width:380px){.ruling-admin{padding:14px}.ruling-admin>header{margin:-14px -14px 14px;padding:14px}.workspace-panel{padding:10px}.form-grid{padding:8px}.admin-item-preview{margin:0 8px;padding:8px}}
.publish-toggle{border-color:#66734c!important;background:#202819!important;color:#d5e98e!important}.publish-toggle[aria-checked="true"]{border-color:#2f785e!important;background:#0d251c!important;color:#7fe0b9!important}.batch-publish{border-color:#2f785e!important;background:#0d251c!important;color:#7fe0b9!important}
.ruling-pages{display:flex;align-items:center;gap:8px;flex-wrap:wrap;margin-bottom:12px}
.ruling-pages input{flex:1 1 220px;min-width:0}
.ruling-pages span{color:#b8c9d1;font-size:13px}
</style>
