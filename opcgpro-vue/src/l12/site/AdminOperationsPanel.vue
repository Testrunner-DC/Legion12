<script setup lang="ts">
import PagedCollection from './PagedCollection.vue'
import { computed, onMounted, reactive, ref, shallowRef, toRaw, watch } from 'vue'
import AdminDrawer from './AdminDrawer.vue'
import { loadDeckCatalog, type DeckCard } from '@/l12/decks'
import ImmediateMaintenancePanel from './ImmediateMaintenancePanel.vue'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import SeasonConfigurationEditor from './SeasonConfigurationEditor.vue'
import SeasonActivationManagement from './SeasonActivationManagement.vue'
import { useAdminRiskAction } from './useAdminRiskAction'
import {
  freezeOperationsSectionPreview,
  mergeOperationsSection,
  operationsSectionChangedFields,
  operationsSectionPreviewMatches,
  operationsSectionPreviewRequest,
  operationsSectionPreviewSubmission,
  type FrozenOperationsSectionPreview,
} from './operationsConfigPreview'
import {
  freezeSeasonDefinitionPreview,
  seasonDefinitionFingerprint,
  seasonDefinitionPreviewMatches,
  seasonDefinitionPreviewSubmission,
  type FrozenSeasonDefinitionPreview,
} from './seasonDefinitionPreview'
import {
  adminApi,
  hasPermission,
  rankedApi,
  type OperationsConfigPayload,
  type OperationsConfigSection,
  type OperationsSectionPayload,
  type OperationsSectionPreview,
  type OperationsSectionVersion,

  type RankedBroadcast,
  PlatformRequestError,
  type SeasonCatalog,
  type SeasonDefinitionDraft,
  type SeasonDefinitionPreview,
  type SeasonDefinitionView,
} from '@/l12/platform'

const emit = defineEmits<{ notice: [message: string] }>()
const loading = ref(false)
const version = ref(0)
const versionId = ref('')
const updatedBy = ref('')
const updatedAt = ref('')
const preview = ref<OperationsSectionPreview | null>(null)
const previewGuard = shallowRef<FrozenOperationsSectionPreview | null>(null)
const history = ref<OperationsSectionVersion[]>([])
const sectionRevisions = ref<Record<string, number>>({})
const fieldRevisions = ref<Record<string, number>>({})
const baseline = ref<OperationsConfigPayload | null>(null)
const historyError = ref('')
const historyLoading = ref(false)
const historyReason = ref('')
const historyTarget = ref<OperationsSectionVersion>()
let historyGeneration = 0
const announcementId = ref('')
const announcement = computed(() => form.announcements.find(item => item.id === announcementId.value))
const asOf = ref(Date.now())
function announcementState(item: OperationsConfigPayload['announcements'][number]) {
  if (!item.enabled) return '停用'
  const from = item.startsAt ? Date.parse(item.startsAt) : -Infinity
  const until = item.endsAt ? Date.parse(item.endsAt) : Infinity
  if (!item.content.trim() || !(from < until)) return '内容或时段有误'
  return until <= asOf.value ? '已过期' : from > asOf.value ? '定时' : '生效时段内'
}
const reason = ref('')
const catalog = ref<DeckCard[]>([])
const presetDecks = ref('')
const featureFlags = ref('')
type OperationsSection = 'season' | 'ranked' | 'construction' | 'room' | 'features' | 'announcements' | 'maintenance' | 'versions'
const editableOperationsSections: OperationsConfigSection[] = ['room', 'features', 'announcements', 'maintenance']
const activeSection = ref<OperationsSection>('season')
const historySection = ref<OperationsConfigSection>('room')
const loadError = ref('')
const sections: Array<{ id: OperationsSection; title: string; summary: string }> = [
  { id: 'season', title: '赛季与天灾', summary: '赛季周期、赛季天灾池与湮灭锁定' },
  { id: 'ranked', title: '排位与七曜', summary: '派系、五段位、七曜结算、称号与广播' },
  { id: 'construction', title: '构筑规则', summary: '禁限卡与新账号默认预组' },
  { id: 'room', title: '对战与房间', summary: '模式开关与默认房间规则' },
  { id: 'features', title: '功能开关', summary: '公开牌库、赛事等模块' },
  { id: 'announcements', title: '长期公告', summary: '大厅固定公告、顺序与生效时间' },
  { id: 'maintenance', title: '维护与启服', summary: '维护窗口、结束时间与显式启服' },
  { id: 'versions', title: '配置版本', summary: '分区历史、字段差异与恢复' },
]
const currentSection = computed(() => sections.find(item => item.id === activeSection.value) ?? sections[0])
const form = reactive<OperationsConfigPayload>({
  season: { id: '', name: '', status: 'upcoming' },
  disasterPool: { cardIds: [], annihilationLocked: true },
  cardRestrictions: [],
  defaultPresetDeckIds: [],
  matchModes: [],
  defaultRoomConfig: { matchModeId: 'casual', spectating: 'public', handVisibility: 'request', disasterMode: 'all' },
  featureFlags: {},
  maintenance: { enabled: false, message: '', advanceBroadcastHours: 2, expectedDurationHours: 2 },
  announcements: [],
})
type SeasonSlot = 'current' | 'next'
type SeasonSection = 'season' | 'ranked' | 'construction'
interface SeasonSubmitIntent { fingerprint: string; key: string }
interface SeasonSlotState {
  definition: SeasonDefinitionView
  draft: SeasonDefinitionDraft
  baselineFingerprint: string
  operationsVersion: number
  rawStartsAt?: string | null
  rawEndsAt?: string | null
  displayedStartsAt?: string | null
  displayedEndsAt?: string | null
  reason: string
  preview: SeasonDefinitionPreview | null
  guard: FrozenSeasonDefinitionPreview | null
  error: string
  remote: SeasonDefinitionView | null
  remoteMissing: boolean
  submitIntent?: SeasonSubmitIntent
}
const seasonCatalog = ref<SeasonCatalog | null>(null)
const currentSeason = ref<SeasonSlotState | null>(null)
const nextSeason = ref<SeasonSlotState | null>(null)
const selectedSeasonSlot = ref<SeasonSlot>('current')
const createDraftReason = ref('')
let draftLifecycleIntent: SeasonSubmitIntent | undefined
const rankedBroadcasts = ref<RankedBroadcast[]>([])
const startingServer = ref(false)
const loadedMaintenanceEnabled = ref(false)
// Clearing an end date while editing must not silently enable an indefinite plan.
const useMaintenanceEnd = ref(false)
const fixedMaintenanceWindow = computed(() => useMaintenanceEnd.value && !!form.maintenance.startsAt)
function validMaintenanceHours(value: number) {
  return Number.isInteger(value) && value >= 1 && value <= 168
}
function maintenanceDuration(plan: OperationsConfigPayload['maintenance']) {
  if (!plan.startsAt || !plan.endsAt) return ''
  const minutes = Math.ceil((Date.parse(plan.endsAt) - Date.parse(plan.startsAt)) / 60_000)
  if (!Number.isFinite(minutes) || minutes <= 0) return ''
  const hours = Math.floor(minutes / 60)
  return [hours && `${hours} 小时`, minutes % 60 && `${minutes % 60} 分钟`].filter(Boolean).join(' ')
}
const maintenanceErrors = computed(() => {
  const plan = form.maintenance
  return {
    end: useMaintenanceEnd.value && !plan.endsAt ? '请填写结束时间，或勾选“不设置结束时间”'
      : fixedMaintenanceWindow.value && !maintenanceDuration(plan) ? '结束时间必须晚于开始时间' : '',
    lead: validMaintenanceHours(plan.advanceBroadcastHours) ? '' : '提前广播请填写 1 至 168 的整数小时',
    duration: fixedMaintenanceWindow.value || validMaintenanceHours(plan.expectedDurationHours)
      ? '' : '预计维护时长请填写 1 至 168 的整数小时',
  }
})
const maintenanceError = computed(() => Object.values(maintenanceErrors.value).find(Boolean))
const canWrite = computed(() => hasPermission('admin.operations.write'))
let previewGeneration = 0
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction(() => {
  previewGeneration++
  preview.value = null
  previewGuard.value = null
  for (const slot of [currentSeason.value, nextSeason.value]) {
    if (slot) { slot.preview = null; slot.guard = null; slot.submitIntent = undefined }
  }
})

const roomPolicy = computed(() => {
  const room = form.defaultRoomConfig
  const spectator = { public: '所有玩家', friends: '仅好友', disabled: '禁止观战' }
  const disaster = { all: '全部天灾', random: '随机天灾', season: '赛季天灾', none: '不使用天灾' }
  return [
    ['排位对战', '所有玩家', '申请查看', '赛季天灾', '固定'],
    ['休闲对战', '所有玩家', '申请查看', '全部天灾', '固定'],
    ['好友房间', spectator[room.spectating], room.spectating === 'disabled' ? '不适用' : room.handVisibility === 'public' ? '默认公开' : '申请查看', disaster[room.disasterMode], '默认值，房主可调'],
    ['赛事', '禁止普通观战', '不适用', '赛事规则', '裁判权限独立'],
  ]
})
const previewMatchesForm = computed(() => {
  if (!preview.value?.valid || !previewGuard.value) return false
  try { return operationsSectionPreviewMatches(previewGuard.value,
    currentOperationsSectionAggregate(previewGuard.value.section)) }
  catch { return false }
})
const isSeasonSection = computed(() => ['season', 'ranked', 'construction'].includes(activeSection.value))
const editableOperationsSection = computed<OperationsConfigSection | null>(() =>
  editableOperationsSections.includes(activeSection.value as OperationsConfigSection)
    ? activeSection.value as OperationsConfigSection : null)
const selectedSeasonState = computed(() => selectedSeasonSlot.value === 'current' ? currentSeason.value : nextSeason.value)
const selectedSeasonPreviewMatches = computed(() => {
  const state = selectedSeasonState.value
  return Boolean(state?.guard && state.preview?.valid
    && seasonDefinitionPreviewMatches(state.guard, serializeSeasonDraft(state)))
})

function lines(value: string) {
  return value.split(/\r?\n/).map(item => item.trim()).filter(Boolean)
}
function parseFlags(value: string) {
  const seen = new Set<string>()
  return Object.fromEntries(lines(value).map((line, index) => {
    const [key, raw = '', ...extra] = line.split('=').map(item => item.trim())
    if (!key || extra.length || !['true', 'false'].includes(raw.toLowerCase()))
      throw new Error(`功能开关第 ${index + 1} 行应为 key=true/false`)
    if (seen.has(key.toLowerCase())) throw new Error(`第 ${index + 1} 行开关名称重复`)
    seen.add(key.toLowerCase())
    return [key, raw.toLowerCase() === 'true']
  })) as Record<string,boolean>
}
const flags = computed(() => {
  try { return { values: parseFlags(featureFlags.value), error: '' } }
  catch (cause) { return { values: {} as Record<string,boolean>, error: String(cause) } }
})
const flagItems = computed(() => Object.entries(flags.value.values).map(([key, enabled]) => {
  const known = new Map([
    ['publicdecks', ['公开牌库','公开牌库访问']],
    ['tournaments', ['赛事','公开赛事与赛事功能']],
  ]).get(key.toLowerCase())
  return { key, enabled, name: known?.[0] ?? key, scope: known?.[1] ?? '自定义开关，作用范围待核对' }
}))
function setFlag(key: string, enabled: boolean) {
  if (!canWrite.value || flags.value.error) return
  featureFlags.value = Object.entries({ ...flags.value.values, [key]: enabled })
    .map(([name, value]) => `${name}=${value}`).join('\n')
}
function toLocalDateTimeInput(value?: string | null) {
  if (!value) return undefined
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return undefined
  const local = new Date(date.getTime() - date.getTimezoneOffset() * 60_000)
  return local.toISOString().slice(0, 16)
}
function toIsoDateTime(value?: string | null) {
  if (!value) return undefined
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) throw new Error(`时间格式无效：${value}`)
  return date.toISOString()
}
function syncTextFields() {
  presetDecks.value = form.defaultPresetDeckIds.join('\n')
  featureFlags.value = Object.entries(form.featureFlags).map(([key, enabled]) => `${key}=${enabled}`).join('\n')
}
function hydrate(payload: OperationsConfigPayload) {
  const copy = structuredClone(payload)
  copy.announcements ??= []
  copy.season.startsAt = toLocalDateTimeInput(copy.season.startsAt)
  copy.season.endsAt = toLocalDateTimeInput(copy.season.endsAt)
  copy.maintenance.startsAt = toLocalDateTimeInput(copy.maintenance.startsAt)
  copy.maintenance.endsAt = toLocalDateTimeInput(copy.maintenance.endsAt)
  copy.announcements = (copy.announcements ?? []).map(item => ({ ...item,
    startsAt: toLocalDateTimeInput(item.startsAt), endsAt: toLocalDateTimeInput(item.endsAt),
  }))
  Object.assign(form.season, copy.season)
  Object.assign(form.disasterPool, copy.disasterPool)
  form.cardRestrictions.splice(0, form.cardRestrictions.length, ...copy.cardRestrictions)
  form.defaultPresetDeckIds.splice(0, form.defaultPresetDeckIds.length, ...copy.defaultPresetDeckIds)
  form.matchModes.splice(0, form.matchModes.length, ...copy.matchModes)
  Object.assign(form.defaultRoomConfig, copy.defaultRoomConfig)
  form.featureFlags = copy.featureFlags
  Object.assign(form.maintenance, copy.maintenance)
  useMaintenanceEnd.value = !!copy.maintenance.endsAt
  form.announcements.splice(0, form.announcements.length, ...copy.announcements)
  syncTextFields()
}
function serializeOperationsSection(section: OperationsConfigSection): OperationsSectionPayload {
  if (section === 'room') return {
    matchModes: form.matchModes.map(item => ({ ...item })),
    defaultRoomConfig: { ...form.defaultRoomConfig },
  }
  if (section === 'features') return { featureFlags: parseFlags(featureFlags.value) }
  if (section === 'announcements') return {
    announcements: form.announcements.map((item, index) => ({ ...item, sortOrder: index,
      startsAt: toIsoDateTime(item.startsAt), endsAt: toIsoDateTime(item.endsAt) })),
  }
  if (maintenanceError.value) throw new Error(maintenanceError.value)
  if (!baseline.value) throw new Error('运营配置尚未加载')
  // A fixed window needs no estimate change. Keep the last saved whole-hour fallback,
  // even if an unfinished manual value is still in the local draft.
  return { maintenance: { ...form.maintenance,
    expectedDurationHours: fixedMaintenanceWindow.value
      ? baseline.value.maintenance.expectedDurationHours : form.maintenance.expectedDurationHours,
    startsAt: toIsoDateTime(form.maintenance.startsAt),
    endsAt: useMaintenanceEnd.value ? toIsoDateTime(form.maintenance.endsAt) : undefined } }
}
function currentOperationsSectionAggregate(section: OperationsConfigSection) {
  if (!baseline.value) throw new Error('运营配置尚未加载')
  return mergeOperationsSection(baseline.value, section, serializeOperationsSection(section))
}
function hydrateOperationsSection(section: OperationsConfigSection, payload: OperationsSectionPayload) {
  if (section === 'room') {
    if (payload.matchModes) form.matchModes.splice(0, form.matchModes.length,
      ...structuredClone(payload.matchModes))
    if (payload.defaultRoomConfig) Object.assign(form.defaultRoomConfig,
      structuredClone(payload.defaultRoomConfig))
  } else if (section === 'features' && payload.featureFlags) {
    form.featureFlags = structuredClone(payload.featureFlags)
    featureFlags.value = Object.entries(form.featureFlags)
      .map(([key, enabled]) => `${key}=${enabled}`).join('\n')
  } else if (section === 'announcements' && payload.announcements) {
    form.announcements.splice(0, form.announcements.length,
      ...payload.announcements.map(item => ({ ...item,
        startsAt: toLocalDateTimeInput(item.startsAt),
        endsAt: toLocalDateTimeInput(item.endsAt),
      })))
  } else if (section === 'maintenance' && payload.maintenance) {
    Object.assign(form.maintenance, { ...payload.maintenance,
      startsAt: toLocalDateTimeInput(payload.maintenance.startsAt),
      endsAt: toLocalDateTimeInput(payload.maintenance.endsAt) })
    useMaintenanceEnd.value = !!payload.maintenance.endsAt
    loadedMaintenanceEnabled.value = payload.maintenance.enabled
  }
}
function displaySeasonDraft(source: SeasonDefinitionView | SeasonDefinitionDraft): SeasonDefinitionDraft {
  return {
    seasonId: source.seasonId,
    name: source.name,
    startsAt: toLocalDateTimeInput(source.startsAt),
    endsAt: toLocalDateTimeInput(source.endsAt),
    configuration: JSON.parse(JSON.stringify(source.configuration)),
  }
}
function setSeasonAuthority(state: SeasonSlotState, source: SeasonDefinitionView | SeasonDefinitionDraft) {
  const draft = displaySeasonDraft(source)
  state.draft = draft
  state.rawStartsAt = source.startsAt
  state.rawEndsAt = source.endsAt
  state.displayedStartsAt = draft.startsAt
  state.displayedEndsAt = draft.endsAt
}
function serializeSeasonDraft(state: SeasonSlotState): SeasonDefinitionDraft {
  const current = state.definition.lifecycleStatus === 'active'
  const startsAt = current || state.draft.startsAt === state.displayedStartsAt
    ? state.rawStartsAt : toIsoDateTime(state.draft.startsAt)
  const endsAt = state.draft.endsAt === state.displayedEndsAt
    ? state.rawEndsAt : toIsoDateTime(state.draft.endsAt)
  return {
    seasonId: current ? state.definition.seasonId : state.draft.seasonId,
    name: state.draft.name,
    startsAt,
    endsAt,
    configuration: JSON.parse(JSON.stringify(state.draft.configuration)),
  }
}
function makeSeasonState(definition: SeasonDefinitionView, operationsVersion: number): SeasonSlotState {
  const draft = displaySeasonDraft(definition)
  const state: SeasonSlotState = {
    definition, draft, baselineFingerprint: '', operationsVersion,
    rawStartsAt: definition.startsAt, rawEndsAt: definition.endsAt,
    displayedStartsAt: draft.startsAt, displayedEndsAt: draft.endsAt,
    reason: '', preview: null, guard: null, error: '', remote: null, remoteMissing: false,
  }
  state.baselineFingerprint = seasonDefinitionFingerprint(serializeSeasonDraft(state))
  return state
}
function seasonStateDirty(state: SeasonSlotState) {
  return Boolean(state.reason.trim())
    || state.baselineFingerprint !== seasonDefinitionFingerprint(serializeSeasonDraft(state))
}
function reconcileSeasonSlot(slot: SeasonSlot, incoming: SeasonDefinitionView | undefined,
  operationsVersion: number, discard = false) {
  const target = slot === 'current' ? currentSeason : nextSeason
  const existing = target.value
  if (!incoming) {
    if (discard || !existing || !seasonStateDirty(existing)) target.value = null
    else {
      existing.remote = null
      existing.remoteMissing = true
      existing.error = '服务器已删除下赛季草稿，本地编辑已保留（含未保存内容与理由）。'
      existing.preview = null
      existing.guard = null
    }
    return
  }
  if (!existing || discard || !seasonStateDirty(existing)) {
    target.value = makeSeasonState(incoming, operationsVersion)
    return
  }
  const identityChanged = existing.definition.definitionId !== incoming.definitionId
  if (identityChanged || existing.definition.revision !== incoming.revision
      || existing.operationsVersion !== operationsVersion) {
    existing.remote = incoming
    existing.remoteMissing = false
    existing.error = identityChanged
      ? `服务器已用新定义 ${incoming.definitionId} 替换此槽位，本地编辑仍属于旧定义 ${existing.definition.definitionId}，已保留并停止提交。`
      : `服务器版本已变化（定义 r${incoming.revision} / 运营 v${operationsVersion}），本地编辑已保留（含未保存内容与理由）。`
    existing.preview = null
    existing.guard = null
  }
}
function invalidateSeasonPreview(state: SeasonSlotState | null) {
  if (state?.guard && !seasonDefinitionPreviewMatches(state.guard, serializeSeasonDraft(state))) {
    state.preview = null
    state.guard = null
    state.submitIntent = undefined
  }
}
watch(() => currentSeason.value?.draft, () => invalidateSeasonPreview(currentSeason.value), { deep: true })
watch(() => nextSeason.value?.draft, () => invalidateSeasonPreview(nextSeason.value), { deep: true })
function newIdempotencyKey() {
  return globalThis.crypto?.randomUUID?.() ?? `season-${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`
}
function seasonIntentKey(state: SeasonSlotState, fingerprint: string) {
  if (state.submitIntent?.fingerprint !== fingerprint)
    state.submitIntent = { fingerprint, key: newIdempotencyKey() }
  return state.submitIntent.key
}
function lifecycleIntentKey(fingerprint: string) {
  if (draftLifecycleIntent?.fingerprint !== fingerprint)
    draftLifecycleIntent = { fingerprint, key: newIdempotencyKey() }
  return draftLifecycleIntent.key
}
function seasonError(error: unknown, fallback: string) {
  return error instanceof PlatformRequestError && error.status === 409
    ? `${error.message}。本地编辑已保留（含未保存内容与理由），系统正在读取冲突版本；继续编辑后可重新提交。`
    : error instanceof Error ? error.message : fallback
}
async function captureSeasonConflict(state: SeasonSlotState, error: unknown) {
  state.error = seasonError(error, '赛季定义冲突')
  state.preview = null
  state.guard = null
  if (error instanceof PlatformRequestError && error.status === 409) {
    try {
      const fresh = await adminApi.seasonCatalog()
      seasonCatalog.value = fresh
      const incoming = state.definition.lifecycleStatus === 'active' ? fresh.current : fresh.next
      state.remote = incoming ?? null
      state.remoteMissing = !incoming
    } catch {
      state.remote = state.definition
    }
  }
}
async function refreshSeasonAuthority() {
  try {
    const fresh = await adminApi.seasonCatalog()
    seasonCatalog.value = fresh
    reconcileSeasonSlot('current', fresh.current, fresh.operationsVersion)
    reconcileSeasonSlot('next', fresh.next, fresh.operationsVersion)
  } catch (error) {
    loadError.value = error instanceof Error ? error.message : '赛季权威状态刷新失败'
  }
}
async function previewSeasonDefinition() {
  const generation = ++previewGeneration
  const state = selectedSeasonState.value
  if (!canWrite.value || !state) return
  const draft = serializeSeasonDraft(state)
  const requestFingerprint = seasonDefinitionFingerprint(draft)
  state.preview = null
  state.guard = null
  state.error = ''
  // Only a byte-equivalent re-preview with the same token and reason may reuse the prior key.
  try {
    const result = await adminApi.previewSeasonDefinition(state.definition.definitionId, draft,
      state.definition.revision, state.operationsVersion)
    if (generation !== previewGeneration || !canWrite.value || state !== selectedSeasonState.value) return
    if (seasonDefinitionFingerprint(serializeSeasonDraft(state)) !== requestFingerprint) {
      state.error = '预览返回前草稿已继续编辑，本次迟到响应已忽略，请重新预览。'
      return
    }
    state.preview = result
    if (result.valid) {
      state.guard = freezeSeasonDefinitionPreview(result)
      setSeasonAuthority(state, result.normalized)
    }
    emit('notice', result.valid ? `预览通过：${result.changes.length} 项赛季定义变更` : '赛季定义预览未通过')
  } catch (error) { await captureSeasonConflict(state, error) }
}
function applySeasonDefinition() {
  const state = selectedSeasonState.value
  if (!canWrite.value || !state) return
  const applyReason = state.reason.trim()
  if (!applyReason) { emit('notice', '保存赛季定义前请填写变更理由'); return }
  if (!state.guard || !state.preview?.valid || !selectedSeasonPreviewMatches.value) {
    emit('notice', '赛季定义已变化或尚未通过预览，请重新预览'); return
  }
  const submission = seasonDefinitionPreviewSubmission(state.guard)
  const key = seasonIntentKey(state, `${state.guard.fingerprint}|${state.guard.previewToken}|${applyReason}`)
  requestRiskAction({
    review: { id: state.definition.definitionId, reason: applyReason, preview: true }, allowed: () => canWrite.value && selectedSeasonPreviewMatches.value,
    inputs: () => [activeSection.value, selectedSeasonSlot.value, selectedSeasonState.value, state.guard, state.preview, state.reason, state.definition.revision, state.operationsVersion],
    title: selectedSeasonSlot.value === 'current' ? '应用当前赛季配置' : '保存下赛季草稿',
    target: `${state.definition.seasonId} · ${selectedSeasonSlot.value} · r${state.definition.revision}/v${state.operationsVersion}`,
    targetLabel: '目标 / 槽位 / 版本',
    impact: `提交冻结预览；${selectedSeasonSlot.value === 'current' ? '立即影响之后创建的对局' : '仅保存草稿，不切换赛季'}。理由：${applyReason}`,
    confirmLabel: '确认保存', severity: 'warning', run: async () => {
      try {
        const result = await adminApi.applySeasonDefinition(state.definition.definitionId, submission.draft,
          submission.expectedRevision, submission.expectedVersion, submission.previewToken, applyReason, key)
        state.submitIntent = undefined
        emit('notice', `${result.slot === 'current' ? '当前赛季' : '下赛季草稿'} r${result.definition.revision} 已保存`)
        await load(result.slot)
      } catch (error) { await captureSeasonConflict(state, error); throw new Error(state.error) }
    },
  })
}
// Match CreateSeasonDraft: use the saved definition, never the editable current slot.
function templateFromCurrent(current: SeasonDefinitionView): SeasonDefinitionDraft {
  const { name, configuration } = displaySeasonDraft(current)
  delete configuration.ranked.pendingGradient
  return { seasonId: '', name, configuration }
}
const creationPreview = computed(() => {
  const current = seasonCatalog.value?.current
  return current && !nextSeason.value && selectedSeasonSlot.value === 'next'
    ? templateFromCurrent(current) : null
})
const seasonCopyLabels = {
  season: '赛季名称、天灾池',
  ranked: '定级、段位与七曜、用时、派系、称号和广播规则',
  construction: '全局与主宰禁限、新账号默认预组',
}
const canCopySeasonSection = computed(() => {
  const next = nextSeason.value
  const catalog = seasonCatalog.value
  return canWrite.value && isSeasonSection.value && selectedSeasonSlot.value === 'next'
    && !loading.value && !!next && !next.remote && !next.remoteMissing && !!catalog?.next
    && next.definition.definitionId === catalog.next.definitionId
    && next.definition.revision === catalog.next.revision && next.operationsVersion === catalog.operationsVersion
})
function copySeasonSection() {
  const state = nextSeason.value
  const source = seasonCatalog.value?.current
  if (!state || !source || !canCopySeasonSection.value) return
  const section = activeSection.value as SeasonSection
  const template = templateFromCurrent(source)
  requestRiskAction({
    title: `带入本赛季 · ${currentSection.value.title}`,
    target: `${source.seasonId} r${source.revision} → ${state.draft.seasonId || '下赛季草稿'}`,
    targetLabel: '已保存来源与目标',
    impact: `将替换草稿中的${seasonCopyLabels[section]}，包括这些字段的未保存编辑。赛季 ID、起止时间和其他分区保持原样。仅修改本地草稿，仍需预览并保存。`,
    review: { id: state.definition.definitionId },
    confirmLabel: '确认带入', severity: 'warning',
    allowed: () => canCopySeasonSection.value && nextSeason.value === state && activeSection.value === section,
    inputs: () => [seasonCatalog.value, selectedSeasonSlot.value, activeSection.value, JSON.stringify(state.draft)],
    run: async () => {
      const target = state.draft.configuration
      if (section === 'season') {
        state.draft.name = template.name
        target.disasterPool = template.configuration.disasterPool
      } else if (section === 'ranked') {
        target.ranked = template.configuration.ranked
      } else {
        target.cardRestrictions = template.configuration.cardRestrictions
        target.defaultPresetDeckIds = template.configuration.defaultPresetDeckIds
      }
      previewGeneration++
      state.preview = null
      state.guard = null
      state.submitIntent = undefined
      state.error = ''
      emit('notice', `已带入本赛季的${seasonCopyLabels[section]}，请核对后预览并保存草稿`)
    },
  })
}
function createNextSeasonDraft() {
  const current = seasonCatalog.value?.current
  const expectedVersion = seasonCatalog.value?.operationsVersion
  const applyReason = createDraftReason.value.trim()
  if (!current || expectedVersion === undefined || !applyReason) { emit('notice', '创建草稿前请填写理由'); return }
  const key = lifecycleIntentKey(`create|${current.revision}|${expectedVersion}|${applyReason}`)
  requestRiskAction({
    review: { id: current.definitionId, reason: applyReason }, allowed: () => canWrite.value,
    inputs: () => [seasonCatalog.value, current.revision, seasonCatalog.value?.operationsVersion, selectedSeasonSlot.value, createDraftReason.value],
    title: '创建下赛季草稿',
    target: `${current.seasonId} · next · r${current.revision}/v${expectedVersion}`,
    targetLabel: '来源 / 槽位 / 版本', impact: `沿用本赛季已保存的名称、天灾池、排位和构筑配置。赛季 ID 独立，起止时间留空。理由：${applyReason}`,
    confirmLabel: '确认创建草稿', severity: 'warning', run: async () => {
      await adminApi.createSeasonDraft(current.revision, expectedVersion, applyReason, key)
      draftLifecycleIntent = undefined
      createDraftReason.value = ''
      await load('next')
    },
  })
}
function deleteNextSeasonDraft() {
  const state = nextSeason.value
  const applyReason = state?.reason.trim()
  if (!state || !applyReason) { emit('notice', '删除草稿前请填写理由'); return }
  const key = lifecycleIntentKey(`delete|${state.definition.definitionId}|${state.definition.revision}|${state.operationsVersion}|${applyReason}`)
  requestRiskAction({
    review: { id: state.definition.definitionId, reason: applyReason }, allowed: () => canWrite.value,
    inputs: () => [nextSeason.value, selectedSeasonSlot.value, state.definition.revision, state.operationsVersion, state.reason],
    title: '删除下赛季草稿',
    target: `${state.definition.seasonId} · next · r${state.definition.revision}/v${state.operationsVersion}`,
    targetLabel: '目标 / 槽位 / 版本', impact: `只删除草稿，当前赛季不受影响。理由：${applyReason}`,
    confirmLabel: '确认删除', run: async () => {
      await adminApi.deleteSeasonDraft(state.definition.definitionId, state.definition.revision,
        state.operationsVersion, applyReason, key)
      draftLifecycleIntent = undefined
      await load('next')
    },
  })
}
async function load(discardSlot?: SeasonSlot) {
  loading.value = true
  loadError.value = ''
  preview.value = null
  previewGuard.value = null
  try {
    const current = await adminApi.operationsConfig()
    const [cards, broadcasts] = await Promise.all([
      loadDeckCatalog(), rankedApi.broadcasts(30),
    ])
    version.value = current.version
    versionId.value = current.versionId
    updatedBy.value = current.updatedBy
    updatedAt.value = current.updatedAt
    sectionRevisions.value = { ...(current.sectionRevisions ?? {}) }
    fieldRevisions.value = { ...(current.fieldRevisions ?? {}) }
    if (activeSection.value === 'versions') void readHistory()
    catalog.value = cards
    rankedBroadcasts.value = broadcasts
    baseline.value = structuredClone(current.config)
    hydrate(current.config)
    loadedMaintenanceEnabled.value = current.config.maintenance.enabled
    try {
      const seasons = await adminApi.seasonCatalog()
      seasonCatalog.value = seasons
      reconcileSeasonSlot('current', seasons.current, seasons.operationsVersion, discardSlot === 'current')
      reconcileSeasonSlot('next', seasons.next, seasons.operationsVersion, discardSlot === 'next')
    } catch (error) {
      loadError.value = error instanceof Error ? error.message : '赛季定义加载失败'
    }
  } catch (error) {
    loadError.value = error instanceof Error ? error.message : '运营配置加载失败'
    emit('notice', loadError.value)
  }
  finally { loading.value = false }
}
function toggleSeasonEnd(event: Event) {
  form.season.endsAt = (event.target as HTMLInputElement).checked
    ? undefined
    : toLocalDateTimeInput(new Date(Date.now() + 90 * 24 * 60 * 60 * 1000).toISOString())
}
function toggleMaintenanceEnd(event: Event) {
  useMaintenanceEnd.value = !(event.target as HTMLInputElement).checked
  const plan = form.maintenance
  if (!useMaintenanceEnd.value) {
    plan.endsAt = undefined
    return
  }
  const start = plan.startsAt ? Date.parse(plan.startsAt) : Date.now()
  const hours = validMaintenanceHours(plan.expectedDurationHours) ? plan.expectedDurationHours : 1
  plan.endsAt = toLocalDateTimeInput(new Date(start + hours * 3_600_000).toISOString())
}
function addAnnouncement() {
  const id = globalThis.crypto?.randomUUID?.() ?? `announcement-${Date.now().toString(36)}`
  form.announcements.push({ id, content: '', enabled: false, sortOrder: form.announcements.length })
  announcementId.value = id
}
function moveAnnouncement(index: number, direction: -1 | 1) {
  const target = index + direction
  if (target < 0 || target >= form.announcements.length) return
  const [item] = form.announcements.splice(index, 1)
  if (item) form.announcements.splice(target, 0, item)
}
function removeAnnouncement(index: number) { form.announcements.splice(index, 1) }
async function performStartServer() {
  if (!canWrite.value) return
  if (!reason.value.trim()) { emit('notice', '启服前请填写变更理由'); return }
  startingServer.value = true
  try {
    const result = await adminApi.startServer(reason.value.trim(), version.value)
    emit('notice', result.current.immediateMaintenance?.enabled
      ? '预约维护已解除；即时维护仍在生效，新对局尚未开放。请在上方结束即时维护。'
      : result.alreadyStarted ? '预约维护未开启，未重复变更配置' : '预约维护已解除，新对局门禁已开放')
    reason.value = ''
    await load()
  } catch (error) { emit('notice', error instanceof Error ? error.message : '启服失败'); throw error }
  finally { startingServer.value = false }
}
function startServer() {
  if (!canWrite.value) return
  if (!reason.value.trim()) { emit('notice', '启服前请填写变更理由'); return }
  requestRiskAction({
    review: { id: 'maintenance / v' + version.value, reason: reason.value.trim() }, allowed: () => canWrite.value,
    inputs: () => [activeSection.value, version.value, loadedMaintenanceEnabled.value, reason.value],
    title: '解除预约维护', target: `运营配置 v${version.value}`, targetLabel: '当前版本', impact: '预约维护门禁会被解除；若即时维护未开启，新对局入口将立即恢复。', confirmLabel: '确认启动服务器', severity: 'warning', run: performStartServer })
}
async function previewChanges() {
  const generation = ++previewGeneration
  if (!canWrite.value) return
  const section = editableOperationsSection.value
  if (!section || !baseline.value) return
  preview.value = null
  previewGuard.value = null
  try {
    const request = operationsSectionPreviewRequest(section, baseline.value,
      currentOperationsSectionAggregate(section), sectionRevisions.value[section] ?? 1,
      fieldRevisions.value)
    if (!request.changes.length) { emit('notice', '当前分区没有待保存变更'); return }
    const result = await adminApi.previewOperationsSection(section, request.config,
      request.expectedRevision, request.expectedFieldRevisions)
    if (generation !== previewGeneration || !canWrite.value || section !== editableOperationsSection.value) return
    preview.value = result
    if (result.valid) previewGuard.value = freezeOperationsSectionPreview(result)
    emit('notice', result.valid ? `预览通过：${result.changes.length} 项变更` : '预览未通过，请检查警告')
  } catch (error) { emit('notice', error instanceof Error ? error.message : '运营配置预览失败') }
}
function acceptOperationsSection(section: OperationsConfigSection, current: {
  revision: number; operationsVersion: number; versionId: string; config: OperationsSectionPayload
  fieldRevisions: Record<string, number>; updatedBy: string; updatedAt: string
}) {
  hydrateOperationsSection(section, current.config)
  if (baseline.value) baseline.value = mergeOperationsSection(baseline.value, section, current.config)
  sectionRevisions.value = { ...sectionRevisions.value, [section]: current.revision }
  fieldRevisions.value = Object.fromEntries(Object.entries(fieldRevisions.value)
    .filter(([field]) => !field.toLocaleLowerCase('en-US').startsWith(`${section}/`)))
  Object.assign(fieldRevisions.value, current.fieldRevisions)
  version.value = current.operationsVersion
  versionId.value = current.versionId
  updatedBy.value = current.updatedBy
  updatedAt.value = current.updatedAt
}
async function performApplyChanges(section: OperationsConfigSection, config: OperationsSectionPayload,
  applyReason: string, expectedRevision: number, expectedFieldVersions: Record<string, number>) {
  if (!canWrite.value) return
  try {
    const result = await adminApi.applyOperationsSection(section, config, expectedRevision,
      expectedFieldVersions, applyReason)
    acceptOperationsSection(section, result.current)
    emit('notice', result.applied
      ? `${section} 分区 r${result.current.revision} 已保存并写入审计` : '当前分区未发生变更')
    reason.value = ''
    preview.value = null
    previewGuard.value = null
    if (historySection.value === section) history.value = []
  } catch (error) { emit('notice', error instanceof Error ? error.message : '运营配置应用失败'); throw error }
}
function applyChanges() {
  if (!canWrite.value) return
  if (editableOperationsSection.value === 'maintenance' && maintenanceError.value) {
    emit('notice', maintenanceError.value)
    return
  }
  const applyReason = reason.value.trim()
  if (!applyReason) { emit('notice', '应用配置前请填写变更理由'); return }
  const guard = previewGuard.value
  if (!preview.value?.valid || !guard || !previewMatchesForm.value) {
    emit('notice', '配置已变化或尚未通过预览，请重新预览后再应用'); return
  }
  const submission = operationsSectionPreviewSubmission(guard)
  requestRiskAction({
    review: { id: guard.section + ' / r' + guard.currentRevision, reason: applyReason, preview: true }, allowed: () => canWrite.value && previewMatchesForm.value,
    inputs: () => [activeSection.value, previewGuard.value, preview.value, reason.value, sectionRevisions.value[guard.section]],
    title: '应用运营配置分区', target: `${guard.section} · r${guard.currentRevision} → r${guard.nextRevision}`, targetLabel: '分区 / 修订', impact: `${preview.value.changes.length} 个字段或条目已冻结预览；仅合并该分区已编辑字段，其它运营分区与赛季定义保持不变。`, confirmLabel: '确认保存分区', run: () => performApplyChanges(guard.section, submission.config, applyReason, submission.expectedRevision, submission.expectedFieldRevisions) })
}
function historyFields(target: OperationsSectionVersion) {
  if (!baseline.value || target.section !== historySection.value) return []
  const next = mergeOperationsSection(baseline.value, target.section, toRaw(target.config))
  return operationsSectionChangedFields(target.section, baseline.value, next)
}
function openHistory(section: OperationsConfigSection) {
  historySection.value = section
  activeSection.value = 'versions'
}
async function readHistory() {
  const section = historySection.value
  const id = ++historyGeneration
  history.value = []
  historyTarget.value = undefined
  historyLoading.value = true
  historyError.value = ''
  try {
    const result = await adminApi.operationsSectionHistory(section)
    if (id !== historyGeneration || historySection.value !== section) return
    if (!result.every(item => item.section === section)) throw new Error('分区历史与选择不一致，请重新读取')
    history.value = result
  } catch (cause) {
    if (id === historyGeneration) historyError.value = cause instanceof Error ? cause.message : '分区历史读取失败'
  } finally { if (id === historyGeneration) historyLoading.value = false }
}
async function performRollback(target: OperationsSectionVersion) {
  if (!canWrite.value) return
  if (!historyReason.value.trim()) { emit('notice', '回滚配置前请填写变更理由'); return }
  const section = target.section
  try {
    const result = await adminApi.rollbackOperationsSection(section, target.id,
      sectionRevisions.value[section] ?? 1, historyReason.value.trim())
    acceptOperationsSection(section, result.current)
    emit('notice', result.applied ? `已将 ${section} 分区回滚至历史 r${target.revision}` : '该分区已是目标状态')
    historyReason.value = ''
    preview.value = null
    previewGuard.value = null
    await readHistory()
  } catch (error) { emit('notice', error instanceof Error ? error.message : '运营配置回滚失败'); throw error }
}
function rollback(target: OperationsSectionVersion) {
  if (!canWrite.value) return
  if (!historyReason.value.trim()) { emit('notice', '回滚配置前请填写变更理由'); return }
  if (target.section !== historySection.value || !history.value.includes(target)) return
  const changed = historyFields(target)
  if (!changed.length) return
  historyTarget.value = undefined
  requestRiskAction({
    review: { id: target.id, reason: historyReason.value.trim() }, allowed: () => canWrite.value,
    inputs: () => [historySection.value, history.value, sectionRevisions.value[target.section], target.id, historyReason.value],
    title: '回滚运营配置分区', target: `${target.section} · r${target.revision} · ${target.id}`, targetLabel: '分区 / 目标修订', impact: `覆盖本分区的本地编辑，恢复字段 ${changed.join('、')}。其他分区、当前赛季、下赛季草稿和即时维护保持原状。`, confirmLabel: '确认回滚分区', run: () => performRollback(target) })
}
function deleteBroadcast(id: string) {
  if (!canWrite.value) return
  const broadcast = rankedBroadcasts.value.find(item => item.id === id)
  requestRiskAction({
    review: { id: id }, allowed: () => canWrite.value,
    inputs: () => [rankedBroadcasts.value, broadcast?.message],
    title: '删除排位快讯', target: broadcast?.message || id, targetLabel: '快讯', impact: '该快讯会从待播放与历史展示中删除，不能在后台恢复。', confirmLabel: '确认删除', run: async () => { await adminApi.deleteRankedBroadcast(id); rankedBroadcasts.value = rankedBroadcasts.value.filter(item => item.id !== id) } })
}

watch([activeSection, selectedSeasonSlot], () => {
  previewGeneration++
  preview.value = null
  previewGuard.value = null
}, { flush: 'sync' })
watch([historySection, activeSection], () => {
  historyReason.value = ''
  historyTarget.value = undefined
  announcementId.value = ''
  asOf.value = Date.now()
  if (activeSection.value === 'versions') void readHistory()
  else { historyGeneration++; historyLoading.value = false }
})
onMounted(load)
</script>

<template>
  <div class="operations-workbench">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :target-label="riskAction.targetLabel" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <header class="operations-header">
      <div><small>GAME OPERATIONS</small><h2>游戏运营</h2><p>配置保存后由构筑、房间与对战服务按版本读取。进行中的对局保持创建时规则。</p></div>
      <div class="operations-version"><span>当前生效</span><b>v{{ version }}</b><small>{{ versionId || '等待加载' }}</small><button :disabled="loading" @click="load()">{{ loading ? '加载中' : '刷新' }}</button></div>
    </header>
    <p v-if="loading" role="status" data-read-state="loading">正在读取运营配置…</p>
    <p v-else-if="loadError" role="alert" class="load-error"><b>运营配置加载失败</b><span>{{ loadError }}</span><button @click="load()">重新加载</button></p>
    <nav class="operations-nav" aria-label="运营配置分组">
      <button v-for="item in sections" :key="item.id" :class="{ active: activeSection === item.id }" @click="activeSection = item.id"><b>{{ item.title }}</b><small>{{ item.summary }}</small></button>
    </nav>

    <section v-if="activeSection !== 'versions'" class="panel config-panel">
      <header><div><h2>{{ currentSection.title }}</h2><p>{{ currentSection.summary }}</p></div><button v-if="editableOperationsSection" type="button" @click="openHistory(editableOperationsSection)">分区历史 · r{{ sectionRevisions[editableOperationsSection] ?? '—' }}</button><span v-else class="version-badge">配置 v{{ version }}</span></header>
      <nav v-if="isSeasonSection" class="season-slot-switcher" aria-label="赛季配置槽位">
        <button type="button" :class="{ active: selectedSeasonSlot === 'current' }" @click="selectedSeasonSlot = 'current'"><b>当前赛季</b><small>{{ currentSeason?.definition.seasonId || '未加载' }} · 立即生效</small><small v-if="currentSeason">{{ currentSeason.definition.name }} · r{{ currentSeason.definition.revision }} · {{ seasonStateDirty(currentSeason) ? '有编辑' : '已保存' }}</small></button>
        <button type="button" :class="{ active: selectedSeasonSlot === 'next' }" @click="selectedSeasonSlot = 'next'"><b>下赛季草稿</b><small>{{ nextSeason?.definition.seasonId || '空槽' }} · 不立即生效</small><small v-if="nextSeason">{{ nextSeason.definition.name }} · r{{ nextSeason.definition.revision }} · {{ seasonStateDirty(nextSeason) ? '有编辑' : '已保存' }}</small></button>
      </nav>
      <div v-if="isSeasonSection && selectedSeasonState" class="season-slot-meta">
        <span class="slot-badge">{{ selectedSeasonSlot === 'current' ? '当前生效槽' : '下赛季草稿槽' }}</span>
        <b>{{ selectedSeasonState.definition.seasonId }} · {{ selectedSeasonState.definition.name }}</b>
        <small>定义 r{{ selectedSeasonState.definition.revision }} · 运营 v{{ selectedSeasonState.operationsVersion }} · {{ seasonStateDirty(selectedSeasonState) ? '本地有未保存内容' : '已同步' }}</small>
        <button v-if="selectedSeasonState.remote || selectedSeasonState.remoteMissing" type="button" @click="load(selectedSeasonSlot)">刷新并丢弃本地编辑</button>
        <button v-if="canWrite && selectedSeasonSlot === 'next'" type="button" :disabled="!canCopySeasonSection" @click="copySeasonSection">从本赛季带入本分区</button>
        <button v-if="canWrite && selectedSeasonSlot === 'next'" type="button" :disabled="!canWrite" @click="deleteNextSeasonDraft">删除下赛季草稿</button>
      </div>
      <p v-if="isSeasonSection && selectedSeasonState?.error" class="slot-error" role="alert">{{ selectedSeasonState.error }}</p>
      <SeasonActivationManagement v-if="activeSection === 'season'" :catalog="seasonCatalog"
        :can-write="canWrite" :configuration-dirty="nextSeason ? seasonStateDirty(nextSeason) : false"
        @notice="emit('notice', $event)" @authority-conflict="refreshSeasonAuthority"
        @changed="refreshSeasonAuthority"/>
      <div :key="version"><ImmediateMaintenancePanel v-if="activeSection === 'maintenance'"/></div>
      <fieldset class="operations-write-scope" :disabled="!canWrite">
      <div class="config-grid section-grid">
        <SeasonConfigurationEditor v-if="isSeasonSection && selectedSeasonState" v-model="selectedSeasonState.draft" class="wide"
          :slot="selectedSeasonSlot" :section="activeSection as SeasonSection" :cards="catalog" :broadcasts="rankedBroadcasts"
          :original="selectedSeasonState.definition" :can-write="canWrite"
          @delete-broadcast="deleteBroadcast"/>
        <div v-else-if="isSeasonSection && selectedSeasonSlot === 'next'" class="wide empty-next" data-ui-contract="empty-next-season">
          <b>尚未创建下赛季草稿</b>
          <p>预览取自 {{ seasonCatalog?.current.seasonId }} 已保存的配置（r{{ seasonCatalog?.current.revision }}）。创建后可编辑，赛季 ID 独立，起止时间留空。</p>
          <input v-if="canWrite" v-model="createDraftReason" aria-label="创建草稿理由" placeholder="创建草稿理由（必填）"/>
          <button v-if="canWrite" class="confirm" type="button" @click="createNextSeasonDraft">创建下赛季草稿</button>
          <fieldset v-if="creationPreview" class="season-template" disabled>
            <legend>将带入的配置 · {{ currentSection.title }}</legend>
            <SeasonConfigurationEditor :model-value="creationPreview" class="wide" slot="next"
              :section="activeSection as SeasonSection" :cards="catalog" :broadcasts="[]"
              :original="creationPreview" :can-write="false"/>
          </fieldset>
        </div>
        <template v-else-if="activeSection === 'room'">
          <div class="wide room-compare" tabindex="0" aria-label="模式规则对照">
            <table><thead><tr><th>模式</th><th>观战</th><th>手牌</th><th>天灾</th><th>调整范围</th></tr></thead>
              <tbody><tr v-for="row in roomPolicy" :key="row[0]"><td v-for="(cell,i) in row" :key="i">{{ cell }}</td></tr></tbody>
            </table>
          </div>
          <fieldset><legend>允许的对战模式</legend><article v-for="mode in form.matchModes" :key="mode.id" class="toggle-row"><span><b>{{ mode.name }}</b><small>{{ mode.id }}</small></span><input v-model="mode.enabled" type="checkbox"/></article><span v-if="!form.matchModes.length">暂无服务端定义的模式</span></fieldset>
          <fieldset class="room-defaults"><legend>默认房间配置</legend><label>默认模式<select v-model="form.defaultRoomConfig.matchModeId"><option v-for="mode in form.matchModes" :key="mode.id" :value="mode.id">{{ mode.name }} · {{ mode.enabled ? '启用' : '停用' }}</option></select></label><label>观战权限<select v-model="form.defaultRoomConfig.spectating"><option value="public">允许所有玩家观战</option><option value="friends">仅好友观战</option><option value="disabled">禁止观战</option></select></label><label>观战手牌<select v-model="form.defaultRoomConfig.handVisibility"><option value="request">查看前申请</option><option value="public">默认公开</option></select></label><label>天灾模式<select v-model="form.defaultRoomConfig.disasterMode"><option value="all">全部天灾</option><option value="random">随机天灾</option><option value="season">赛季天灾</option><option value="none">不使用天灾</option></select></label><p class="wide contract-note">这里定义新房间的初始值；房主修改后的配置仍须通过当前模式和维护策略校验。</p></fieldset>
        </template>
        <fieldset v-else-if="activeSection === 'announcements'" class="wide announcement-editor" data-ui-contract="independent-long-term-announcements"><legend>大厅长期公告</legend><p class="wide field-help">独立于维护提示。启用且处于有效时间的公告按顺序固定显示在大厅“更换牌库”区域上方；不设置时间表示长期有效。</p><button class="wide" type="button" @click="addAnnouncement">＋ 新增公告</button>
          <p class="wide">按本地时间 {{ new Date(asOf).toLocaleString() }} 预览草稿状态，保存后生效。<button type="button" @click="asOf = Date.now()">更新时点</button></p>
          <article v-for="(item,index) in form.announcements" :key="item.id" class="wide announcement-row">
            <header><b>{{ index + 1 }} · {{ announcementState(item) }}</b><span>
              <button type="button" :disabled="index === 0" @click="moveAnnouncement(index,-1)">上移</button>
              <button type="button" :disabled="index === form.announcements.length - 1" @click="moveAnnouncement(index,1)">下移</button>
              <button type="button" @click="announcementId = item.id">查看与编辑</button>
            </span></header>
            <span class="excerpt">{{ item.content || '未填写正文' }}</span>
            <small>{{ item.startsAt?.replace('T',' ') || '不限开始' }} 至 {{ item.endsAt?.replace('T',' ') || '长期' }}</small>
          </article>
          <AdminDrawer v-if="announcement" title="大厅公告" @close="announcementId = ''">
            <div class="announcement-row">
              <label class="wide">内容<textarea v-model="announcement.content" rows="5"/></label>
              <label>开始时间（可选）<input v-model="announcement.startsAt" type="datetime-local"/></label>
              <label>结束时间（可选）<input v-model="announcement.endsAt" type="datetime-local"/></label>
              <label class="toggle-row wide">启用此公告<input v-model="announcement.enabled" type="checkbox"/></label>
              <section class="wide"><b>正文预览 · {{ announcementState(announcement) }}</b><p class="preview-copy">{{ announcement.content || '未填写正文' }}</p></section>
              <p class="wide">关闭后保留草稿，需在列表预览并保存分区。</p>
              <button type="button" @click="removeAnnouncement(form.announcements.indexOf(announcement))">从草稿移除</button>
            </div>
          </AdminDrawer>
          <span v-if="!form.announcements.length" class="wide">暂无长期公告。</span></fieldset>
        <fieldset v-else-if="activeSection === 'features'" class="wide"><legend>模块功能开关</legend>
          <p v-if="flags.error" role="alert">{{ flags.error }}</p>
          <label v-for="item in flagItems" :key="item.key" class="toggle-row">
            <span><b>{{ item.name }} · {{ item.enabled ? '已启用' : '已停用' }}</b><small>{{ item.scope }}</small></span>
            <input type="checkbox" :checked="item.enabled" @change="setFlag(item.key, !item.enabled)"/>
          </label>
          <p v-if="!flags.error && !flagItems.length">当前未配置开关。</p>
          <details class="wide"><summary>高级 · 原始配置</summary>
            <label>每行一个 key=true/false，保留未识别项<textarea v-model="featureFlags" rows="6"/></label>
          </details>
        </fieldset>
        <fieldset v-else-if="activeSection === 'maintenance'" class="wide maintenance-plan">
          <legend>预约维护计划</legend>
          <label class="toggle-row"><span><b>启用维护计划</b><small>到达开始前1小时自动关闭所有新开局入口。</small></span><input v-model="form.maintenance.enabled" type="checkbox"/></label>
          <label class="wide">维护提示<textarea v-model="form.maintenance.message" rows="4" placeholder="启用维护时必填"/></label>
          <label>开始时间<input v-model="form.maintenance.startsAt" type="datetime-local"/></label>
          <label>结束时间（可选）
            <input v-model="form.maintenance.endsAt" type="datetime-local" :disabled="!useMaintenanceEnd"
              :aria-invalid="Boolean(maintenanceErrors.end)" :aria-describedby="maintenanceErrors.end ? 'maintenance-end-error' : undefined"/>
            <small v-if="maintenanceErrors.end" id="maintenance-end-error" role="alert">{{ maintenanceErrors.end }}</small>
          </label>
          <label class="toggle-row wide"><span><b>不设置结束时间</b><small>预约维护持续到管理员点击下方解除按钮。</small></span><input type="checkbox" :checked="!useMaintenanceEnd" @change="toggleMaintenanceEnd"/></label>
          <label>提前广播（小时）
            <input v-model.number="form.maintenance.advanceBroadcastHours" type="number" min="1" max="168" step="1" placeholder="1 至 168 的整数"
              :aria-invalid="Boolean(maintenanceErrors.lead)" :aria-describedby="maintenanceErrors.lead ? 'maintenance-lead-error' : undefined"/>
            <small v-if="maintenanceErrors.lead" id="maintenance-lead-error" role="alert">{{ maintenanceErrors.lead }}</small>
          </label>
          <label v-if="fixedMaintenanceWindow">计划时长（自动计算）
            <input readonly :value="maintenanceDuration(form.maintenance) || '请检查起止时间'"/>
          </label>
          <label v-else>预计维护时长（小时）
            <input v-model.number="form.maintenance.expectedDurationHours" type="number" min="1" max="168" step="1" placeholder="1 至 168 的整数"
              :aria-invalid="Boolean(maintenanceErrors.duration)" :aria-describedby="maintenanceErrors.duration ? 'maintenance-duration-error' : undefined"/>
            <small v-if="maintenanceErrors.duration" id="maintenance-duration-error" role="alert">{{ maintenanceErrors.duration }}</small>
          </label>
          <p class="wide contract-note">下方按钮只解除预约维护，不会结束上方即时维护，也不提交本页其他未保存编辑；重复点击不会再次增加配置版本。两种维护均解除后才开放新对局。</p><button v-if="canWrite" class="confirm wide" type="button" :disabled="startingServer || !loadedMaintenanceEnabled" data-ui-contract="idempotent-server-start" @click="startServer">{{ startingServer ? '正在解除…' : loadedMaintenanceEnabled ? '启动服务器（解除预约维护）' : '预约维护未开启' }}</button></fieldset>
      </div>
      <footer v-if="canWrite && isSeasonSection && selectedSeasonState" class="config-actions"><input v-model="selectedSeasonState.reason" placeholder="此槽位的变更理由（必填）"/><button @click="previewSeasonDefinition">预览赛季定义</button><button class="confirm" @click="applySeasonDefinition">{{ selectedSeasonSlot === 'current' ? '保存当前配置' : '保存下赛季草稿' }}</button></footer>
      <footer v-else-if="canWrite && editableOperationsSection" class="config-actions"><input v-model="reason" placeholder="此分区的变更理由（必填）"/><button @click="previewChanges">预览分区差异</button><button class="confirm" @click="applyChanges">保存当前分区</button></footer>
      <div v-if="isSeasonSection && selectedSeasonState?.preview" class="preview-box"><b>{{ selectedSeasonState.preview.valid ? (selectedSeasonPreviewMatches ? '预览通过' : '配置已编辑，请重新预览') : '预览未通过' }} · {{ selectedSeasonState.preview.slot }} r{{ selectedSeasonState.preview.currentRevision }} → r{{ selectedSeasonState.preview.nextRevision }} · v{{ selectedSeasonState.preview.operationsVersion }}</b><ul><li v-for="item in selectedSeasonState.preview.changes" :key="item">{{ item }}</li></ul><p v-for="item in selectedSeasonState.preview.warnings" :key="item">警告：{{ item }}</p></div>
      <div v-else-if="editableOperationsSection && preview" class="preview-box"><b>{{ preview.valid ? (previewMatchesForm ? '预览通过' : '配置已编辑，请重新预览') : '预览未通过' }} · {{ preview.section }} r{{ preview.currentRevision }} → r{{ preview.nextRevision }}</b>
        <p v-if="preview.section === 'maintenance' && preview.normalized?.maintenance && maintenanceDuration(preview.normalized.maintenance)">
          预览计划时长 · {{ maintenanceDuration(preview.normalized.maintenance) }}
        </p>
        <ul><li v-for="item in preview.changes" :key="item">{{ item }}</li></ul><p v-for="item in preview.warnings" :key="item">警告：{{ item }}</p></div>
      </fieldset>
    </section>

    <template v-else>

      <section class="panel history-panel">
        <header><div><h2>分区版本历史</h2><p>每次只恢复所选分区，不改写其它运营预设、赛季定义或即时维护状态。</p></div><label>分区<select v-model="historySection"><option value="room">对战与房间</option><option value="features">功能开关</option><option value="announcements">长期公告</option><option value="maintenance">预约维护</option></select></label></header>
        <p v-if="historyLoading" role="status">正在读取分区历史…</p>
        <p v-else-if="historyError" role="alert">{{ historyError }} <button type="button" @click="readHistory">重试</button></p>
        <PagedCollection v-else :items="history" v-slot="{ items }">
          <article v-for="item in items" :key="item.id" class="version-item">
            <span><b>r{{ item.revision }} · {{ item.action }}</b><small>全局 v{{ item.operationsVersion }} · {{ item.actorName }} · {{ new Date(item.createdAt).toLocaleString() }}</small></span>
            <span class="excerpt">{{ item.reason || '无备注' }}</span>
            <button type="button" @click="historyTarget = item">核对差异</button>
          </article>
        </PagedCollection>
        <span v-if="!historyLoading && !historyError && !history.length">暂无分区历史</span>
        <AdminDrawer v-if="historyTarget" title="分区版本差异" @close="historyTarget = undefined">
          <h3>{{ currentSection.title }} · {{ historySection }} r{{ sectionRevisions[historySection] ?? '—' }} → r{{ historyTarget.revision }}</h3>
          <p>{{ historyTarget.actorName }} · {{ historyTarget.reason || '无备注' }}</p>
          <p>与已读取版本相比，将恢复 {{ historyFields(historyTarget).length }} 项字段。</p>
          <ul><li v-for="field in historyFields(historyTarget)" :key="field">{{ field }}</li></ul>
          <details><summary>历史分区内容</summary><pre class="preview-copy">{{ JSON.stringify(historyTarget.config,null,2) }}</pre></details>
          <template v-if="canWrite && historyFields(historyTarget).length">
            <label class="history-reason">回滚理由（必填）<input v-model="historyReason" placeholder="说明为何恢复该分区"/></label>
            <button class="confirm" type="button" :disabled="!historyReason.trim() || loading" @click="rollback(historyTarget)">仅回滚此分区</button>
          </template>
        </AdminDrawer>
      </section>
    </template>
  </div>
</template>

<style scoped>
.empty-next{display:grid;grid-template-columns:minmax(0,1fr) auto;align-items:center;gap:10px;min-width:0;padding:12px;overflow-wrap:anywhere;border:1px solid #374a54;background:#101a22;color:#c8d5dc}
.empty-next>b,.empty-next>p,.empty-next .season-template{grid-column:1/-1;margin:0}
.empty-next>b{color:#dfc789}
@media(max-width:650px){.empty-next{grid-template-columns:minmax(0,1fr)}}
.empty-next .season-template{margin:14px 0 0;min-width:0;width:100%;padding:10px}
.season-template :deep(input:disabled),.season-template :deep(textarea:disabled){opacity:1;color:#c8d5dc}
.maintenance-plan input[readonly]{color:#dfc789;background:#121c22}
.maintenance-plan input[aria-invalid=true]{border-color:#e69482}
.maintenance-plan small[role=alert]{color:#ffb3a3;line-height:1.5}
.version-item{display:grid;gap:8px;grid-template-columns:minmax(0,1fr) minmax(0,1fr) auto;padding:10px 0;border-bottom:1px solid #36464f}
.version-item span{display:grid}.panel summary{cursor:pointer;color:#dfc789;padding:8px 0}
.excerpt{white-space:nowrap;overflow:hidden;text-overflow:ellipsis;min-width:0}
.preview-copy{white-space:pre-wrap;overflow-wrap:anywhere;font-family:inherit}
.room-compare{min-width:0;max-width:100%;overflow:auto}.room-compare table{width:100%;min-width:580px;text-align:left;border-collapse:collapse}
.room-compare th,.room-compare td{padding:10px;border-bottom:1px solid #3d4a50}
@media(max-width:700px){.version-item{grid-template-columns:1fr}.announcement-row header{flex-wrap:wrap}}
.operations-write-scope{min-width:0;max-width:100%;margin:0;padding:0;border:0}.operations-write-scope:disabled{opacity:.72}
.season-slot-switcher{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px;margin-top:14px}.season-slot-switcher button{display:flex;min-width:0;min-height:52px;flex-direction:column;align-items:flex-start;gap:4px;white-space:normal;overflow-wrap:anywhere}.season-slot-switcher button.active{border-color:#c29c3d;background:#2c2512;color:#f5d775}.season-slot-switcher small{color:#7f8b91}.season-slot-meta{display:flex;min-width:0;align-items:center;flex-wrap:wrap;gap:10px;margin-top:10px;padding:10px;border:1px solid #35424a;overflow-wrap:anywhere}.season-slot-meta small{margin-right:auto}.slot-badge{padding:5px 8px;border:1px solid #b7953f;color:#e6ca77!important}.slot-error{margin-top:10px;padding:12px;border:1px solid #9c3e47;background:#2a1014;color:#ffc8ce;overflow-wrap:anywhere}
.ranked-shared-tiers{display:grid;grid-template-columns:1fr;gap:16px}.ranked-shared-tiers article{min-width:0;padding:18px;border:1px solid #44515b;background:#0a1117}.ranked-shared-tiers h3{margin:0 0 14px;font-size:18px}.tier-name-fields,.tier-number-fields{display:grid;grid-template-columns:repeat(auto-fit,minmax(160px,1fr));gap:12px;margin-top:12px}.ranked-shared-tiers input{width:100%;min-width:0}
.operations-workbench{box-sizing:border-box;display:grid;min-width:0;max-width:100%;grid-template-columns:minmax(0,1fr);gap:14px}.operations-header,.operations-header>div,.operations-version,.operations-nav,.panel,.config-grid,.config-grid fieldset,.runtime-grid,.config-actions{min-width:0;max-width:100%}.operations-header{box-sizing:border-box;display:flex;align-items:flex-end;justify-content:space-between;border:1px solid #4a4030;background:linear-gradient(110deg,#14130f,#171b1f);padding:20px}.operations-header h2{margin:3px 0;font-size:24px}.operations-header p{margin:0;color:#8d989e;font-size:14px;overflow-wrap:anywhere}.operations-header>div>small{color:#c8a84f;letter-spacing:.16em}.operations-version{display:grid;grid-template-columns:auto auto;gap:3px 10px;align-items:center;text-align:right}.operations-version span,.operations-version small{color:#89959a;font-size:14px}.operations-version b{color:#efd16f;font-size:20px}.operations-version button{grid-column:1/-1}.load-error{display:grid;min-width:0;grid-template-columns:auto minmax(0,1fr) auto;gap:12px;align-items:center;margin:0;border:1px solid #9c3e47;background:#2a1014;padding:12px;color:#ffc8ce}.load-error span{font-size:14px}.operations-nav{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px}.operations-nav button{display:flex;min-width:0;min-height:66px;flex-direction:column;gap:5px;align-items:flex-start;border:1px solid #354249;background:#0c1318;padding:12px;color:#d8e0e2;text-align:left;white-space:normal;overflow-wrap:anywhere}.operations-nav button small{color:#77858b;font-size:14px}.operations-nav button.active{border-color:#c29c3d;background:linear-gradient(120deg,#2c2512,#13191d);color:#f5d775}.panel{box-sizing:border-box;border:1px solid #35424a;background:#101821;padding:20px}.panel>header{display:flex;min-width:0;align-items:center;justify-content:space-between;border-bottom:1px solid #36434a;padding-bottom:13px}.panel h2{margin:0}.panel p,.panel span{color:#87949a;font-size:14px}.panel button,.panel select,.panel input,.panel textarea,.operations-header button,.load-error button{box-sizing:border-box;max-width:100%;border:1px solid #4c5961;background:#080e13;color:#fff;font:700 14px 'Microsoft YaHei';padding:9px}.config-grid input,.config-grid select,.config-grid textarea{width:100%;min-width:0}.runtime-grid{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:9px;margin-top:14px}.runtime-grid article{display:flex;min-width:0;flex-direction:column;gap:5px;padding:13px;border:1px solid #34424a;background:#0b1218}.runtime-grid small{color:#8c999f}.runtime-grid b{font-size:18px;overflow-wrap:anywhere}.version-badge{padding:6px 9px;border:1px solid #b7953f;color:#e6ca77!important}.config-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px;margin-top:14px}.config-grid fieldset{box-sizing:border-box;display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;align-content:start;border:1px solid #334049;padding:14px}.config-grid legend{max-width:100%;padding:0 6px;color:#e0c36e;font-weight:900;white-space:normal}.config-grid label{display:flex;min-width:0;flex-direction:column;gap:6px;color:#b5bfc3;font-size:14px}.config-grid .wide{grid-column:1/-1}.locked-note{color:#e3c76e!important}.field-help,.contract-note{margin:0;color:#8f9da3!important}.toggle-row{display:flex!important;min-width:0;flex-direction:row!important;align-items:center;justify-content:space-between;padding:8px;border:1px solid #2f3b42}.toggle-row span{display:flex;min-width:0;flex-direction:column}.toggle-row input{width:auto}.config-actions{display:grid;grid-template-columns:minmax(0,1fr) auto auto;gap:8px;margin-top:14px}.config-actions button{min-height:44px}.confirm{border-color:#b9953f!important;background:#2c2411!important;color:#f0d582!important}.preview-box{margin-top:12px;padding:12px;border:1px solid #866f35;background:#1f1a0d}.preview-box li,.preview-box p{font-size:14px}.history-panel>article{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:8px;padding:12px 0;border-bottom:1px solid #303c43}.history-panel>article span{display:flex;min-width:0;flex-direction:column}.history-panel>article p{grid-column:1/-1;margin:0}.history-panel button{grid-row:1;grid-column:2}.history-panel small{color:#748087}.panel button:disabled{cursor:not-allowed;opacity:.45}
@media(max-width:1100px){.operations-nav,.config-grid{grid-template-columns:1fr 1fr}.runtime-grid{grid-template-columns:repeat(2,1fr)}}@media(max-width:650px){.operations-header{align-items:flex-start;flex-direction:column;gap:12px}.operations-version{text-align:left}.operations-nav,.runtime-grid,.config-grid,.config-grid fieldset,.config-actions{grid-template-columns:1fr}.config-grid .wide{grid-column:auto}.load-error{grid-template-columns:1fr}.operations-nav button{min-height:56px}}
.ranked-tier-grid{display:grid;grid-template-columns:repeat(5,1fr);gap:8px}.ranked-tier-grid article{display:flex;flex-direction:column;gap:6px;padding:10px;border:1px solid #303c43;background:#0a1117}.ranked-tier-grid article>b{color:#e1c36d}.ranked-master-title-grid{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px}.ranked-master-title-grid label{display:grid;grid-template-columns:minmax(0,1fr) minmax(150px,1fr);align-items:center;gap:8px;padding:9px;border:1px solid #303c43;background:#0a1117}.ranked-master-title-grid label span,.ranked-master-title-grid label small{display:block}.ranked-master-title-grid label small{margin-top:2px;color:#69777d;font:700 14px monospace}.broadcast-row{display:grid;grid-template-columns:1fr auto;align-items:center;gap:8px;padding:8px;border-bottom:1px solid #303c43}.broadcast-row span,.broadcast-row small{display:block}.broadcast-row small{margin-top:4px;color:#69777d}@media(max-width:1200px){.ranked-master-title-grid{grid-template-columns:1fr 1fr}}@media(max-width:1000px){.ranked-tier-grid{grid-template-columns:1fr 1fr}}@media(max-width:760px){.ranked-master-title-grid{grid-template-columns:1fr}.ranked-master-title-grid label{grid-template-columns:1fr}}
.ranked-time-control label{min-width:0}.ranked-time-control label small{color:#78868c;line-height:1.45}.ranked-time-control input{min-width:0;width:100%}
.announcement-editor>button{border-style:dashed!important}.announcement-row{display:grid;grid-template-columns:1fr 1fr;gap:9px;padding:12px;border:1px solid #35424a;background:#0a1117}.announcement-row>header{grid-column:1/-1;display:flex;align-items:center;justify-content:space-between}.announcement-row>header span{display:flex;gap:5px}.announcement-row>header button{padding:6px}.announcement-row .wide{grid-column:1/-1}
.runtime-grid .http-budget{border-color:#59633d}.runtime-grid .http-budget.failed{border-color:#9c3e47;background:#2a1014}
@media(max-width:1100px){.config-grid{grid-template-columns:1fr}.config-grid fieldset{min-width:0}.config-grid .wide{grid-column:1/-1}}
@media(max-width:650px){.panel{padding:14px}.config-grid fieldset{grid-template-columns:1fr;padding:10px}.config-grid .wide{grid-column:auto}.config-actions button{width:100%}.announcement-row{grid-template-columns:1fr}.announcement-row>header,.announcement-row .wide{grid-column:auto}.announcement-row>header{align-items:flex-start;flex-direction:column;gap:8px}.announcement-row>header span{width:100%;flex-wrap:wrap}.announcement-row>header button{flex:1}.toggle-row{align-items:flex-start;gap:8px}.operations-version{grid-template-columns:minmax(0,1fr) auto}.operations-version button{width:100%}}
@media(max-width:650px){.season-slot-switcher{grid-template-columns:1fr}.season-slot-meta{align-items:stretch;flex-direction:column}.season-slot-meta button{width:100%}}
@container (max-width:650px){.config-grid :deep(.pool-picker){min-width:0;max-width:100%}.config-grid :deep(.pool-picker > header){min-width:0;flex-wrap:wrap}.config-grid :deep(.pool-picker > header input){width:100%;min-width:0;flex-basis:100%}.config-grid :deep(.pool-picker > header span){max-width:100%;white-space:normal;overflow-wrap:anywhere}.config-grid :deep(.pool-grid){min-width:0;max-width:100%;grid-template-columns:repeat(auto-fill,minmax(min(100%,132px),1fr))}}
</style>
