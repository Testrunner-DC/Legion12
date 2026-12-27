<script setup lang="ts">
import { useDirectorAccess } from "../directorAccess"
import { canStageMatch, canStartRelay, startDirectorTournament } from '../game/directorTournament'
const { canDirect, mayDirect, screenHint, wide: directorWide } = useDirectorAccess()
import AdminDrawer from './AdminDrawer.vue'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import { useAdminRiskAction } from './useAdminRiskAction'
import TournamentSchedulePanel from './TournamentSchedulePanel.vue'
import TournamentPairingRules from './TournamentPairingRules.vue'
import TournamentSupplementControls from './TournamentSupplementControls.vue'
import { applySupplementChange, defaultSupplementMinutes, supplementDelay, tournamentEntry, validSupplementMinutes, type SupplementChange } from '@/l12/tournamentSupplement'
import TournamentSwissClosure from './TournamentSwissClosure.vue'
import TournamentResults from './TournamentResults.vue'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { deckErrorBelongsToCurrentAccount, loadDeckCatalog, loadPrivateDeckSummaryPage,
  type DeckCard, type PrivateDeckSummary, type PrivateDeckSummaryPage } from '@/l12/decks'
import { connect, enterTournamentMatch, l12State, spectateTournamentMatch } from '@/l12/net'
import ConstructionRuleEditor from './ConstructionRuleEditor.vue'
import DisasterPoolPicker from './DisasterPoolPicker.vue'
import RulesCardSummary from './RulesCardSummary.vue'
import TournamentParticipantCounts from './TournamentParticipantCounts.vue'
import { useActionGate } from '@/l12/useActionGate'
import { mergeTournamentSnapshot } from '@/l12/tournamentSnapshotMerge'
import { canDirectlyRuleTournamentMatch, canManageParticipantRemovalWithoutSelfRuling, tournamentSelfRulingMessage } from '@/l12/tournamentRulingPolicy'
import { tournamentTimeControlLabel, tournamentTimeControlMinutes, tournamentTimeControlSeconds } from '@/l12/tournamentTime'
import { createTournamentWithCurrentContext } from '@/l12/tournamentCreateFlow'
import { tournamentEligibilityApi, type TournamentEligibility } from '@/l12/platform'

// 赛事资质（用户 2026-11-26）：创建赛事需要资质；普通账号自助申请，管理员在后台或账号页授予。
const eligibility = ref<TournamentEligibility | null>(null)
const eligibilityReason = ref('')
const eligibilityBusy = ref(false)
const pendingEligibility = ref<TournamentEligibility[]>([])
const eligibilityLabel = computed(() => {
  const status = eligibility.value?.status
  if (eligibility.value?.effective) return '已具备'
  if (status === 'pending') return '审核中'
  if (status === 'rejected') return '已被驳回，可重新申请'
  return '尚未申请'
})
const canApplyEligibility = computed(() => !!platformState.account
  && !eligibility.value?.effective && eligibility.value?.status !== 'pending')
async function refreshEligibility() {
  if (!platformState.account || props.adminMode) return
  try { eligibility.value = await tournamentEligibilityApi.self() } catch { eligibility.value = null }
}
async function submitEligibility() {
  if (eligibilityBusy.value) return
  eligibilityBusy.value = true
  try {
    eligibility.value = await tournamentEligibilityApi.apply(eligibilityReason.value.trim())
    eligibilityReason.value = ''
    notice.value = '赛事资质申请已提交，等待管理员审核'
  } catch (error) {
    notice.value = error instanceof Error ? error.message : '赛事资质申请提交失败'
  } finally { eligibilityBusy.value = false }
}
const eligibilityOpen = ref(false)
const eligibilityError = ref('')
const eligibilityLoading = ref(false)
let eligibilitySequence = 0
async function refreshPendingEligibility() {
  const request = ++eligibilitySequence
  eligibilityLoading.value = false
  eligibilityError.value = ''
  pendingEligibility.value = []
  if (!props.adminMode || !canGloballyManage.value) { eligibilityOpen.value = false; return }
  eligibilityLoading.value = true
  try {
    const next = await tournamentEligibilityApi.pending()
    if (request === eligibilitySequence) pendingEligibility.value = next
  } catch (cause) {
    if (request === eligibilitySequence) eligibilityError.value = cause instanceof Error ? cause.message : '待审资质读取失败'
  } finally { if (request === eligibilitySequence) eligibilityLoading.value = false }
}
// 赛前调整（用户 2026-11-26）：开赛前可改人数上限与瑞士轮数，并按实际人数采纳建议值。
const scheduleDraft = reactive({ maxPlayers: 0, swissRounds: 1, supplementMinutes: 0 })
const scheduleReason = ref('')
const scheduleSuggestion = ref<Awaited<ReturnType<typeof tournamentApi.scheduleSuggestion>> | null>(null)
let suggestionEpoch = 0
function canEditSchedule(tournament: Tournament): boolean {
  return tournament.status === 'registration' && (tournament.rounds?.length ?? 0) === 0
    && (isOrganizer(tournament) || canGloballyManage.value)
    && tournament.supplement?.state !== 'open' && !(tournament.supplement?.state === 'closed' && tournament.format === 'single')
}
async function loadScheduleSuggestion() {
  const epoch = ++suggestionEpoch, actor = actorEpoch
  scheduleSuggestion.value = null
  const target = detail.value
  if (!target || !canEditSchedule(target)) return
  scheduleDraft.supplementMinutes = target.supplement?.minutes ?? defaultSupplementMinutes(target.operationMode)
  scheduleDraft.maxPlayers = target.maxPlayers
  scheduleDraft.swissRounds = target.swissRounds ?? 1
  if (target.format !== 'swiss' && target.format !== 'swiss-cut') return
  try {
    const suggestion = await tournamentApi.scheduleSuggestion(target.id)
    if (epoch === suggestionEpoch && actor === actorEpoch && detail.value?.id === target.id
      && suggestion.tournamentVersion === detail.value.version) scheduleSuggestion.value = suggestion
  } catch { /* A failed read must never restore an obsolete suggestion. */ }
}
async function saveSchedule(tournament: Tournament) {
  if (!readModelCurrent.value || !canEditSchedule(tournament) || busy.value) return
  const ready = tournamentEntry(tournament).ready
  if (tournament.supplement?.state === 'open' || (!ready && tournament.format === 'single')) return
  if (ready && !validSupplementMinutes(scheduleDraft.supplementMinutes, tournament.operationMode)) {
    notice.value = '请检查补录时长，最多 60 分钟，自动赛事至少 1 分钟'
    return
  }
  if (!scheduleReason.value.trim()) { notice.value = '调整赛程需要填写理由'; return }
  try {
    await tournamentApi.setSchedule(tournament.id, tournament.version, ready ? scheduleDraft.maxPlayers || null : null,
      tournament.format === 'single' ? null : (scheduleDraft.swissRounds || null), scheduleReason.value.trim(),
      ready ? scheduleDraft.supplementMinutes : undefined)
    notice.value = '赛前调整已保存'
    scheduleReason.value = ''
    await refreshTournaments()
  } catch (error) {
    notice.value = error instanceof Error ? error.message : '赛前调整保存失败'
  }
}
function reviewEligibility(item: TournamentEligibility, approve: boolean) {
  if (eligibilityBusy.value || !canGloballyManage.value) return
  const reason = approve ? '管理员审核通过' : '管理员驳回'
  requestRiskAction({
    title: approve ? '通过赛事资质申请' : '驳回赛事资质申请', target: item.username,
    review: { id: item.accountId, reason }, allowed: () => canGloballyManage.value && !eligibilityBusy.value,
    inputs: () => [pendingEligibility.value, item.accountId, item.status],
    impact: approve ? '账号将获得赛事资质。' : '结束本次申请，不授予资质。',
    run: async () => {
      eligibilityBusy.value = true
      try {
        await tournamentEligibilityApi.review(item.accountId, approve, reason)
        if (!riskAction.value) return
        notice.value = approve ? `已批准 ${item.username} 的赛事资质` : `已驳回 ${item.username} 的赛事资质申请`
        await refreshPendingEligibility()
      } finally { eligibilityBusy.value = false }
    },
  })
}
import {
  friendApi, getEffectiveOperationsPolicy, hasPermission, platformState, tournamentApi,
  type LegacyTournamentInput, type PlatformFriend,
  type OperationsCardRestriction,
  type Tournament, type TournamentCreateInput, type TournamentDeckVisibility, type TournamentDisasterMode,
  type TournamentLegacyImport, type TournamentMatch, type TournamentParticipant, type TournamentRound,
  type TournamentStatus,
} from '@/l12/platform'
import { createVisibleResourceRead } from '../visibleResourceRead'

const props = withDefaults(defineProps<{ adminMode?: boolean; embedded?: boolean }>(), {
  adminMode: false,
  embedded: false,
})
const legacyStorageKeys = ['l12-tournaments-v2', 'l12-tournaments-v1'] as const
const route = useRoute()
const router = useRouter()
const tab = ref<'current' | 'completed' | 'mine' | 'create'>('current')
const search = ref('')
const detailId = ref<string | null>(null)
const notice = ref('')
const { pending: actionBusy, isPending: actionPending, run: runGatedAction } = useActionGate()
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction()
const loading = ref(false)
const readModelCurrent = ref(false)
const readModelOwner = ref(0)
let initialResourcesPending = true
const platformVersion = ref(0)
const tournaments = ref<Tournament[]>([])
const friends = ref<PlatformFriend[]>([])
const catalog = ref<DeckCard[]>([])
const savedDecks = ref<PrivateDeckSummary[]>([])
const savedDeckIds = computed(() => new Set(savedDecks.value.map(deck => deck.id)))
const deckDirectory = ref<PrivateDeckSummaryPage | null>(null)
const deckPage = ref(1)
const deckSearchInput = ref('')
const deckSearch = ref('')
const deckLoading = ref(false)
const deckError = ref('')
const legacyCandidates = ref<LegacyTournamentInput[]>([])
const legacyPreview = ref<TournamentLegacyImport | null>(null)
const deckDrafts = reactive<Record<string, { id: string }>>({})
const selectedDeckMetadata = reactive<Record<string, PrivateDeckSummary | undefined>>({})
const rulingReasons = reactive<Record<string, string>>({})
const participantReasons = reactive<Record<string, string>>({})
const staffDraft = ref<string[]>([])
const staffReason = ref('')
const roundReason = ref('')
const transferAccountId = ref('')
const transferReason = ref('')
const form = reactive({
  name: '', format: 'swiss' as Tournament['format'], visibility: 'public' as Tournament['visibility'], maxPlayers: 16,
  startAt: '', ruleset: '现行规则', description: '', deckVisibility: 'after' as TournamentDeckVisibility,
  disasterMode: 'season' as TournamentDisasterMode, banList: '', roundMinutes: 50, checkInMinutes: 5,
  timeControl: { totalTimeSeconds: 1500, operationTimeSeconds: 240, reconnectGraceSeconds: 240,
    disasterDecisionSeconds: 60, mulliganDecisionSeconds: 60 },
  swissRounds: 3, cutSize: 8, registrationVisibility: 'public' as 'public' | 'staff', lateGraceMinutes: 5,
  disasterCardIds: [] as string[], cardRestrictions: [] as OperationsCardRestriction[],
  referees: [] as string[], supplementMinutes: 0,
})
const timeControlMinutes = reactive(tournamentTimeControlMinutes(form.timeControl))

const accountId = computed(() => platformState.account?.id ?? '')
const deckPageCount = computed(() => Math.max(1, Math.ceil((deckDirectory.value?.total ?? 0) / 30)))
const detail = computed(() => tournaments.value.find(item => item.id === detailId.value) ?? null)
// 赛前调整草稿随打开的赛事同步（这里在 detailId 声明之后，避免 TDZ）。
watch([detailId, () => detail.value?.version], () => { void loadScheduleSuggestion() }, { flush: 'sync' })
const currentRound = computed(() => detail.value?.rounds.at(-1) ?? null)
const executionView = ref<'round'|'setup'|'players'|'standings'>('setup')
const tableId = ref('')
function tableAlert(match: TournamentMatch) {
  if (match.status === 'completed') return ''
  if (match.paused) return '已暂停'
  if (match.status === 'waiting' && match.graceDeadline) return '宽限中'
  if (match.status === 'waiting' && match.playerBAccountId && (!match.readyA || !match.readyB)) return '未到齐'
  if (match.replayNumber > 0) return '重赛'
  return ''
}
const executionTables = computed(() => {
  const tables = currentRound.value?.matches ?? []
  return props.adminMode ? [...tables].sort((a, b) => Number(!!tableAlert(b)) - Number(!!tableAlert(a)) || a.table - b.table) : tables
})
watch([() => detail.value?.id, () => currentRound.value?.number], () => {
  tableId.value = ''
  executionView.value = currentRound.value ? 'round' : 'setup'
})
const canImportLegacy = computed(() => hasPermission('tournaments.import-legacy'))
const canGloballyManage = computed(() => props.adminMode && hasPermission('tournaments.manage'))
const canGloballyRule = computed(() => props.adminMode && hasPermission('tournaments.rulings.write'))
const eligibilityVersion = computed(() => platformState.account?.permissionVersion)
watch([canGloballyManage, accountId, () => platformState.token, eligibilityVersion], () => {
  eligibilityOpen.value = false
  tableId.value = ''
  for (const id of Object.keys(rulingReasons)) delete rulingReasons[id]
  void refreshPendingEligibility()
}, { flush: 'sync' })
// Use the permission-filtered snapshot already on screen. A rematch can have a different result.
const recorded = computed(() => props.adminMode ? String(route.query.matchId ?? '').trim() : '')
const linkedTable = computed(() => {
  const id = recorded.value
  if (!id || !readModelCurrent.value || !(canGloballyManage.value || canGloballyRule.value)) return
  let found
  for (const tournament of tournaments.value) for (const round of tournament.rounds) for (const match of round.matches) {
    const previous = match.events?.find(event => event.recordedMatchId === id)
    if (match.recordedMatchId !== id && !previous) continue
    if (found) return null
    found = { tournament, round: round.number, table: match.table, first: match.playerAName,
      second: match.playerBName, result: match.recordedMatchId === id ? match.result : previous?.result }
  }
  return found
})
const visibleTournaments = computed(() => tournaments.value.filter(item => {
  if (tab.value === 'current' && item.status === 'completed') return false
  if (tab.value === 'completed' && item.status !== 'completed') return false
  if (tab.value === 'mine' && !isStaff(item) && !item.participants.some(person => person.accountId === accountId.value)) return false
  const query = search.value.trim().toLowerCase()
  return !query || [item.name, item.code, item.organizerName].some(value => value.toLowerCase().includes(query))
}))

const isStaff = (item: Tournament) => item.organizerAccountId === accountId.value
  || item.referees.some(person => person.accountId === accountId.value)
const isOrganizer = (item: Tournament) => item.organizerAccountId === accountId.value
const canManageTournament = (item: Tournament) => isStaff(item) || canGloballyManage.value
const canRuleTournament = (item: Tournament) => isStaff(item) || canGloballyRule.value
const canRegisterFor = (item: Tournament) => !props.adminMode && tournamentEntry(item).canRegister
  && !item.participants.some(person => person.accountId === accountId.value)
const isParticipant = (item: Tournament) => item.participants.some(person => person.accountId === accountId.value && !person.dropped && !person.removed)
const statusText = (status: TournamentStatus) => ({ registration: '赛前阶段', running: '进行中', completed: '已结束', canceled: '已取消' }[status])
const formatText = (format: Tournament['format']) => ({ single: '单败淘汰', swiss: '纯瑞士轮', 'swiss-cut': '瑞士后 Cut 淘汰', league: '旧版循环赛' }[format])
const disasterText = (mode: TournamentDisasterMode) => ({ all: '全部天灾', random: '随机天灾', season: '赛季天灾', none: '不使用天灾' }[mode])
const deckVisibilityText = (mode: TournamentDeckVisibility) => ({ always: '全程公开牌库', after: '赛后公开牌库', private: '不公开牌库' }[mode])
const resultText = (result?: string) => ({
  'player-a': 'A 方获胜', 'player-b': 'B 方获胜', draw: '平局', 'no-show-a': 'A 方未入场判负',
  'no-show-b': 'B 方未入场判负', bye: '轮空胜',
}[result ?? ''] ?? result ?? '')
const standingSnapshots = computed(() => detail.value?.rounds.filter(round => round.standings.length) ?? [])
const canCreateNextRound = (item: Tournament, round: TournamentRound) => {
  if (round.stage === 'elimination') return round.matches.length > 1
  if (item.format === 'swiss-cut') return round.number <= item.swissRounds
  if (item.format === 'swiss') return round.number < item.swissRounds
  return true
}

function errorText(error: unknown) { return error instanceof Error ? error.message : '赛事请求失败，请稍后重试' }
let componentAlive = true
let actorEpoch = 0
let tournamentLoadEpoch = 0
let deckLoadEpoch = 0
function actorIsCurrent(account: string | undefined, token: string | null | undefined, path: string, epoch: number) {
  return componentAlive && account === platformState.account?.id && token === platformState.token
    && path === route.fullPath && epoch === actorEpoch
}
function selectedDeckFor(tournamentId: string) {
  const id = deckDrafts[tournamentId]?.id
  if (!id) return undefined
  const remembered = selectedDeckMetadata[tournamentId]
  return remembered?.id === id ? remembered : savedDecks.value.find(deck => deck.id === id)
}
function selectDeckDraft(tournamentId: string) {
  const selected = savedDecks.value.find(deck => deck.id === deckDrafts[tournamentId]?.id)
  if (selected) selectedDeckMetadata[tournamentId] = selected
}
function hydrateDrafts(items: Tournament[], preserveDrafts = false) {
  for (const item of items) {
    const own = item.participants.find(person => person.accountId === accountId.value)
    if (own?.deck) {
      if (preserveDrafts && deckDrafts[item.id]?.id) continue
      deckDrafts[item.id] = { id: '' }
      delete selectedDeckMetadata[item.id]
    } else if (!deckDrafts[item.id]) deckDrafts[item.id] = { id: '' }
  }
}
async function readTournamentSnapshot(extraCurrent: () => boolean = () => true, preserveDrafts = false, unlock = true) {
  if (!platformState.account) return
  const requestEpoch = ++tournamentLoadEpoch, account = platformState.account.id, token = platformState.token
  const path = route.fullPath, actor = actorEpoch
  const baseCurrent = () => actorIsCurrent(account, token, path, actor) && requestEpoch === tournamentLoadEpoch
  const current = () => baseCurrent() && extraCurrent()
  const baselineVersions = new Map(tournaments.value.map(item => [item.id, item.version]))
  loading.value = true
  try {
    const result = await tournamentApi.list({ finishId: detailId.value ?? undefined })
    if (!current()) return
    platformVersion.value = Math.max(platformVersion.value, result.platformVersion)
    tournaments.value = mergeTournamentSnapshot(result.items, tournaments.value, baselineVersions)
    hydrateDrafts(tournaments.value, preserveDrafts)
    if (detailId.value && !tournaments.value.some(item => item.id === detailId.value)) detailId.value = null
    if (unlock) readModelCurrent.value = true
  } finally { if (baseCurrent()) loading.value = false }
}
async function refreshTournaments(extraCurrent: () => boolean = () => true) {
  const account = platformState.account?.id, token = platformState.token, path = route.fullPath, actor = actorEpoch
  const current = () => actorIsCurrent(account, token, path, actor) && extraCurrent()
  const refreshed = await visibleTournamentRead.refresh(current)
  if (refreshed && current() && readModelCurrent.value) hydrateDrafts(tournaments.value)
}
async function syncAfterWrite(result: Tournament, success: string, current: () => boolean = () => true) {
  if (!current()) return
  // A successful write is not authority to redisplay a possibly revoked read model.
  invalidateTournamentRead()
  const index = tournaments.value.findIndex(item => item.id === result.id)
  if (index >= 0) tournaments.value[index] = result
  else tournaments.value.push(result)
  hydrateDrafts([result])
  await refreshTournaments(current)
  if (current()) notice.value = success
}
const tournamentActionKey = (item: Tournament) => `tournament:${item.id}`
const busy = computed(() => detail.value ? actionPending(tournamentActionKey(detail.value)) : actionBusy.value)
const transferCandidates = computed(() => {
  const candidates = new Map<string, string>()
  for (const friend of friends.value) candidates.set(friend.accountId, friend.username)
  for (const referee of detail.value?.referees ?? []) candidates.set(referee.accountId, referee.username)
  candidates.delete(accountId.value)
  return [...candidates].map(([accountId, username]) => ({ accountId, username }))
})
async function runAction(key: string, work: (isCurrent: () => boolean) => Promise<void>, reportFailure = false) {
  if (!readModelCurrent.value) return
  const account = platformState.account?.id, token = platformState.token, path = route.fullPath, actor = actorEpoch
  const current = () => actorIsCurrent(account, token, path, actor)
  await runGatedAction(key, async () => {
    try { await work(current) } catch (error) { if (current()) notice.value = errorText(error); if (reportFailure) throw error }
  })
}
async function loadFriends() {
  if (!platformState.account) return
  const account = platformState.account.id, token = platformState.token, path = route.fullPath, actor = actorEpoch
  const current = () => actorIsCurrent(account, token, path, actor)
  try { const result = await friendApi.friends(); if (current()) friends.value = result }
  catch (error) { if (current()) notice.value = errorText(error) }
}
async function openDetail(item: Tournament) {
  if (!readModelCurrent.value) return
  const readEpoch = tournamentLoadEpoch
  detailId.value = item.id
  staffDraft.value = item.referees.map(person => person.accountId)
  staffReason.value = ''
  roundReason.value = ''
  const account = platformState.account?.id, token = platformState.token, path = route.fullPath, actor = actorEpoch
  const currentView = () => actorIsCurrent(account, token, path, actor) && detailId.value === item.id
    && readModelCurrent.value && readEpoch === tournamentLoadEpoch
  try {
    const current = await tournamentApi.getByCode(item.code)
    if (!currentView()) return
    const index = tournaments.value.findIndex(candidate => candidate.id === current.id)
    if (index >= 0) tournaments.value[index] = current
    hydrateDrafts([current])
    staffDraft.value = current.referees.map(person => person.accountId)
  } catch (error) { if (currentView()) notice.value = errorText(error) }
}
async function loadDeckDirectory(requestedPage = deckPage.value) {
  const requestEpoch = ++deckLoadEpoch, account = platformState.account?.id, token = platformState.token
  const path = route.fullPath, actor = actorEpoch
  if (props.adminMode || !account || !token) {
    savedDecks.value = []; deckDirectory.value = null; deckError.value = ''; deckLoading.value = false
    return
  }
  const current = () => actorIsCurrent(account, token, path, actor) && requestEpoch === deckLoadEpoch
  deckLoading.value = true; deckError.value = ''
  try {
    const page = await loadPrivateDeckSummaryPage({ page: requestedPage, pageSize: 30,
      keyword: deckSearch.value || undefined, sort: 'latest' })
    if (!current()) return
    deckDirectory.value = page; deckPage.value = page.page; savedDecks.value = page.items
    for (const [tournamentId, draft] of Object.entries(deckDrafts)) {
      const refreshedSelection = page.items.find(deck => deck.id === draft.id)
      if (refreshedSelection) selectedDeckMetadata[tournamentId] = refreshedSelection
    }
  } catch (error) {
    if (current() && deckErrorBelongsToCurrentAccount(error))
      deckError.value = errorText(error)
  } finally { if (current()) deckLoading.value = false }
}
function applyDeckSearch() {
  deckSearch.value = deckSearchInput.value.trim(); deckPage.value = 1
  void loadDeckDirectory(1)
}
function changeDeckPage(change: number) {
  const next = Math.max(1, Math.min(deckPageCount.value, deckPage.value + change))
  if (next !== deckPage.value) void loadDeckDirectory(next)
}
function toggleReferee(account: PlatformFriend) {
  const index = form.referees.indexOf(account.accountId)
  if (index >= 0) form.referees.splice(index, 1); else form.referees.push(account.accountId)
}
function toggleStaffDraft(account: PlatformFriend) {
  const index = staffDraft.value.indexOf(account.accountId)
  if (index >= 0) staffDraft.value.splice(index, 1); else staffDraft.value.push(account.accountId)
}

function createTournament() { void runAction('tournament:create', async current => {
  if (!form.name.trim()) throw new Error('请输入赛事名称')
  if (!validSupplementMinutes(form.supplementMinutes)) throw new Error('补录时长请填 0 至 60 的整数')
  const tournament: TournamentCreateInput = {
    supplementMinutes: form.supplementMinutes,
    name: form.name.trim(), format: form.format, visibility: form.visibility,
    maxPlayers: Math.max(2, Math.min(256, Number(form.maxPlayers) || 16)),
    startAt: form.startAt ? new Date(form.startAt).toISOString() : undefined,
    ruleset: form.ruleset.trim() || '现行规则', description: form.description.trim(),
    deckVisibility: form.deckVisibility, disasterMode: form.disasterMode, banList: form.banList.trim(),
    disasterCardIds: form.disasterMode === 'none' ? [] : [...form.disasterCardIds],
    cardRestrictions: form.cardRestrictions.map(item => ({ ...item })),
    roundMinutes: Math.max(5, Number(form.roundMinutes) || 50),
    timeControl: tournamentTimeControlSeconds(timeControlMinutes),
    checkInMinutes: Math.max(1, Number(form.checkInMinutes) || 5), refereeAccountIds: [...form.referees],
    swissRounds: form.format === 'single' ? 0 : Math.max(1, Math.min(20, Number(form.swissRounds) || 3)),
    cutSize: form.format === 'swiss-cut' ? Math.max(2, Number(form.cutSize) || 8) : undefined,
    registrationVisibility: form.registrationVisibility,
    lateGraceMinutes: Math.max(0, Math.min(60, Number(form.lateGraceMinutes) || 0)),
  }
  const created = await createTournamentWithCurrentContext(() => tournament, { isCurrent: current })
  if (!current()) return
  detailId.value = created.id
  tab.value = 'mine'
  await syncAfterWrite(created, `赛事 ${created.code} 已建立，如需参赛请先报名`, current)
}) }
function join(item: Tournament) { void runAction(tournamentActionKey(item), async () => {
  if (!tournamentEntry(item).canRegister || item.participants.some(person => person.accountId === accountId.value)) return
  const updated = await tournamentApi.register(item.id, item.version)
  await syncAfterWrite(updated, `已报名「${item.name}」，牌库将在赛前签到时校验并锁定`)
}) }
function saveDeck(item: Tournament, person: TournamentParticipant) { void runAction(tournamentActionKey(item), async () => {
  if (person.accountId !== accountId.value) throw new Error('只能为自己的报名完成赛前签到')
  if (!tournamentEntry(item).ready || person.waitlisted || person.dropped || person.removed || person.tournamentCheckedInAt || person.deck) return
  const selected = selectedDeckFor(item.id)
  if (!selected?.id) throw new Error('请从账号牌库选择牌库')
  const account = platformState.account?.id, token = platformState.token, path = route.fullPath, actor = actorEpoch
  const actorCurrent = () => actorIsCurrent(account, token, path, actor)
  const selectionCurrent = () => actorCurrent() && deckDrafts[item.id]?.id === selected.id
  const updated = await tournamentApi.preCheckIn(item.id, item.version, selected.name, '', selected.id)
  if (!selectionCurrent()) return
  await syncAfterWrite(updated, '赛前签到完成，牌库已校验并锁定', actorCurrent)
}) }
function dropRegistration(item: Tournament) { void runAction(tournamentActionKey(item), async () => {
  await syncAfterWrite(await tournamentApi.drop(item.id, item.version), '已退出该赛事')
}) }
function confirmTournamentAction(item: Tournament, title: string, impact: string, reason: () => string,
  work: (current: () => boolean) => Promise<void>, participant?: TournamentParticipant) {
  if (!props.adminMode) { void runAction(tournamentActionKey(item), work); return }
  const comment = reason().trim()
  if (!comment) { notice.value = '请先填写操作理由'; return }
  const version = item.version
  const canAct = () => readModelCurrent.value && !busy.value && detail.value?.id === item.id
    && detail.value.version === version && (participant ? canManageTournament(item) : isOrganizer(item) || canGloballyManage.value)
  requestRiskAction({
    title, target: participant ? item.name + ' · ' + participant.username : item.name,
    review: { id: participant ? item.id + ' / ' + participant.accountId : item.id, reason: comment },
    impact, allowed: canAct,
    inputs: () => [reason(), detail.value?.version, item.status, participant?.removed, participant?.registrationBanned,
      item.supplement?.state, ...staffDraft.value],
    run: () => runAction(tournamentActionKey(item), work, true),
  })
}
function saveStaff(item: Tournament) {
  confirmTournamentAction(item, '变更赛事工作人员', '更新裁判名单，保存后有权处理本赛事。新名单 ' + (staffDraft.value.join('、') || '无'), () => staffReason.value, async current => {
    if (!staffReason.value.trim()) throw new Error('请填写工作人员变更理由')
    await syncAfterWrite(await tournamentApi.setStaff(item.id, item.version, staffDraft.value, staffReason.value.trim()), '工作人员已更新', current)
  })
}
function removeParticipant(item: Tournament, person: TournamentParticipant, banRegistration: boolean) {
  confirmTournamentAction(item, '移出参赛者', banRegistration ? '移出本场并禁止再次报名。' : '移出本场赛事。', () => participantReasons[person.accountId] || '', async current => {
    if (!canManageParticipantRemovalWithoutSelfRuling(item, accountId.value, person.accountId)) throw new Error(tournamentSelfRulingMessage)
    const reason = participantReasons[person.accountId]?.trim()
    if (!reason) throw new Error('移除玩家必须填写理由')
    const result = await tournamentApi.removeParticipant(item.id, item.version, person.accountId, banRegistration, reason)
    await syncAfterWrite(result, banRegistration ? '玩家已移出，并禁止再次报名本场赛事' : '玩家已移出赛事', current)
  }, person)
}
function unbanParticipant(item: Tournament, person: TournamentParticipant) {
  confirmTournamentAction(item, '解除报名限制', '将允许该账号再次报名本场赛事。', () => participantReasons[person.accountId] || '', async current => {
    const reason = participantReasons[person.accountId]?.trim()
    if (!reason) throw new Error('解除限制必须填写理由')
    await syncAfterWrite(await tournamentApi.setRegistrationBan(item.id, item.version, person.accountId, false, reason), '已解除本场禁报名限制', current)
  }, person)
}
function requestOrganizerTransfer(item: Tournament) { void runAction(tournamentActionKey(item), async () => {
  if (!transferAccountId.value) throw new Error('请选择接任账号')
  if (!transferReason.value.trim()) throw new Error('请填写交接说明')
  await syncAfterWrite(await tournamentApi.requestOrganizerTransfer(item.id, item.version,
    transferAccountId.value, transferReason.value.trim()), '主办交接请求已发出，等待接任者确认')
}) }
function decideOrganizerTransfer(item: Tournament, accept: boolean) { void runAction(tournamentActionKey(item), async () => {
  if (!item.pendingOrganizerTransfer) return
  await syncAfterWrite(await tournamentApi.decideOrganizerTransfer(item.id, item.version,
    item.pendingOrganizerTransfer.id, accept), accept ? '已接任赛事主办身份' : '已拒绝主办交接')
}) }
function changeSupplement(input: SupplementChange) {
  const target = detail.value
  if (!target || !(isOrganizer(target) || canGloballyManage.value)) return
  void runAction(tournamentActionKey(target), async current => {
    const result = await applySupplementChange(tournamentApi, target, input)
    await syncAfterWrite(result, input.minutes === undefined ? '补录已结束' : '签到已结束，补录已开放', current)
  })
}
function startTournament(item: Tournament) {
  confirmTournamentAction(item, '开启赛事', '确认已核对本场参赛名单，正式开赛。', () => '主办者请求正式开启赛事', async current => {
    if (item.supplement?.state === 'open') return
    await syncAfterWrite(await tournamentApi.start(item.id, item.version, '主办者请求正式开启赛事'), '赛事已开启', current)
  })
}
function toggleReady(item: Tournament, round: TournamentRound, match: TournamentMatch, side: 'A' | 'B') { void runAction(tournamentActionKey(item), async () => {
  const targetId = side === 'A' ? match.playerAAccountId : match.playerBAccountId
  const ready = side === 'A' ? match.readyA : match.readyB
  if (!targetId) return
  if (targetId !== accountId.value && !canManageTournament(item)) throw new Error('只能为自己签到')
  const updated = await tournamentApi.checkIn(item.id, round.number, item.version,
    targetId === accountId.value ? undefined : targetId, !ready)
  await syncAfterWrite(updated, !ready ? '已完成本轮签到' : '已取消本轮签到')
}) }
function startRound(item: Tournament, round: TournamentRound) { void runAction(tournamentActionKey(item), async () => {
  const reason = roundReason.value.trim() || `第 ${round.number} 轮已核对签到与房间准备`
  await syncAfterWrite(await tournamentApi.startRound(item.id, round.number, item.version, reason), `第 ${round.number} 轮已开始`)
}) }
function pauseRound(item: Tournament, round: TournamentRound) { void runAction(tournamentActionKey(item), async () => {
  if (!roundReason.value.trim()) throw new Error('暂停或恢复赛事推进必须填写理由')
  const updated = await tournamentApi.pauseRound(item.id, round.number, item.version, !round.paused, roundReason.value.trim())
  await syncAfterWrite(updated, round.paused ? '赛事推进已恢复；已开始对局继续按权威计时' : '赛事推进已暂停；已开始对局仍继续计时')
}) }
function nextRound(item: Tournament) { void runAction(tournamentActionKey(item), async () => {
  await syncAfterWrite(await tournamentApi.nextRound(item.id, item.version, roundReason.value.trim() || '上一轮结果已复核'), '下一轮配对已建立')
}) }
function confirmTableAction(item: Tournament, match: TournamentMatch, title: string, impact: string,
  work: (current: () => boolean) => Promise<void>, rule: 'ruling' | 'rematch' | 'manage' = 'manage') {
  if (!props.adminMode) { void runAction(tournamentActionKey(item), work); return }
  const reason = rulingReasons[match.id]?.trim()
  if (!reason) { notice.value = '请先填写裁判理由'; return }
  if (rule === 'ruling' && !canDirectlyRuleTournamentMatch(accountId.value, match)) { notice.value = tournamentSelfRulingMessage; return }
  const version = item.version
  const allowed = () => readModelCurrent.value && !busy.value && detail.value?.id === item.id
    && detail.value.version === version && !!currentRound.value?.matches.some(row => row.id === match.id)
    && (rule === 'manage' ? canManageTournament(item) : canRuleTournament(item)
      && (rule === 'rematch' || canDirectlyRuleTournamentMatch(accountId.value, match)))
  requestRiskAction({
    title, target: item.name + ' · 第 ' + currentRound.value?.number + ' 轮 · 桌 ' + match.table,
    review: { id: item.id + ' / ' + match.id, reason }, impact, allowed,
    inputs: () => [rulingReasons[match.id], detail.value?.version, match.status, match.readyA, match.readyB,
      match.playerAAccountId, match.playerBAccountId, match.replayNumber, match.recordedMatchId],
    run: () => runAction(tournamentActionKey(item), work, true),
  })
}
function addTime(item: Tournament, match: TournamentMatch, minutes: number) {
  confirmTableAction(item, match, '确认补时', '本桌延长 ' + minutes + ' 分钟。', async current => {
    const reason = rulingReasons[match.id]?.trim()
    if (!reason) throw new Error('补时必须填写裁判理由')
    await syncAfterWrite(await tournamentApi.extendMatch(item.id, match.id, item.version, minutes, reason), `本桌已补时 ${minutes} 分钟`, current)
  })
}
function ruleMatch(item: Tournament, match: TournamentMatch, kind: 'result' | 'penalty' | 'no-show', decision: string, targetAccountId?: string) {
  const target = targetAccountId === match.playerAAccountId ? match.playerAName : match.playerBName
  const outcome = decision === 'player-a' ? match.playerAName + ' 胜' : decision === 'player-b' ? match.playerBName + ' 胜'
    : decision === 'draw' ? '平局' : (kind === 'penalty' ? '警告 ' : '未入场判负 ') + target + ' · ' + targetAccountId
  confirmTableAction(item, match, '确认赛事裁定', '将记录本桌裁定，' + outcome + '。', async current => {
    if (!canDirectlyRuleTournamentMatch(accountId.value, match)) throw new Error(tournamentSelfRulingMessage)
    const reason = rulingReasons[match.id]?.trim()
    if (!reason) throw new Error('赛果与判罚必须填写裁判理由')
    const result = await tournamentApi.ruleMatch(item.id, match.id, item.version, { kind, decision, targetAccountId, reason })
    await syncAfterWrite(result, '裁判决定已记录', current)
  }, 'ruling')
}
function noShowLoss(item: Tournament, match: TournamentMatch) {
  if (!canDirectlyRuleTournamentMatch(accountId.value, match)) { notice.value = tournamentSelfRulingMessage; return }
  if (!match.readyA && match.readyB) ruleMatch(item, match, 'no-show', 'no-show-a', match.playerAAccountId)
  else if (match.readyA && !match.readyB && match.playerBAccountId) ruleMatch(item, match, 'no-show', 'no-show-b', match.playerBAccountId)
  else notice.value = '仅有一方未准备时才可提交未入场判负'
}
function requestRematch(item: Tournament, match: TournamentMatch) {
  confirmTableAction(item, match, '确认重赛', '将记录本桌重赛，双方需重新签到。', async current => {
    const reason = rulingReasons[match.id]?.trim()
    if (!reason) throw new Error('重赛必须填写裁判理由')
    await syncAfterWrite(await tournamentApi.rematch(item.id, match.id, item.version, reason), '重赛已记录，本桌需重新签到', current)
  }, 'rematch')
}
function finishTournament(item: Tournament) {
  confirmTournamentAction(item, '结束并归档赛事', '赛事结束后归档，不能继续推进入围轮次。', () => '全部轮次与赛果已复核，结束并归档', async current => {
    await syncAfterWrite(await tournamentApi.complete(item.id, item.version, '全部轮次与赛果已复核，结束并归档'), '赛事已结束并归档', current)
  })
}

function readLegacyCandidates(): LegacyTournamentInput[] {
  for (const key of legacyStorageKeys) {
    try {
      const parsed: unknown = JSON.parse(localStorage.getItem(key) || '[]')
      if (!Array.isArray(parsed) || parsed.length === 0) continue
      return parsed.filter(entry => entry && typeof entry === 'object').map((entry, index) => {
        const source = entry as Partial<LegacyTournamentInput>
        const fallbackId = `local-${index}-${source.code || source.createdAt || source.name || 'tournament'}`
        return {
          ...source, id: String(source.id || fallbackId).slice(0, 128), name: String(source.name || '未命名赛事').slice(0, 100),
          maxPlayers: Number(source.maxPlayers) || 16, roundMinutes: Number(source.roundMinutes) || 50,
          checkInMinutes: Number(source.checkInMinutes) || 5,
        } as LegacyTournamentInput
      })
    } catch { /* 损坏的本机旧数据不影响服务端赛事 */ }
  }
  return []
}
function previewLegacyImport() { void runAction('tournament:legacy-import', async () => {
  if (legacyCandidates.value.length > 20) throw new Error('一次最多导入 20 个旧赛事，请先在本机整理旧数据')
  legacyPreview.value = await tournamentApi.importLegacy(legacyCandidates.value, platformVersion.value, undefined, true)
  await refreshTournaments()
  notice.value = `预览完成：服务端可接收 ${legacyPreview.value.tournaments.length} 个赛事，尚未写入`
}) }
function confirmLegacyImport() { void runAction('tournament:legacy-import', async () => {
  if (!legacyPreview.value) throw new Error('请先生成导入预览')
  const imported = await tournamentApi.importLegacy(legacyCandidates.value, platformVersion.value, legacyPreview.value.previewHash, false)
  if (!imported.applied) throw new Error('服务端未确认导入')
  for (const key of legacyStorageKeys) localStorage.removeItem(key)
  legacyCandidates.value = []
  legacyPreview.value = null
  await refreshTournaments()
  notice.value = `已确认导入 ${imported.tournaments.length} 个旧赛事，本机旧副本已清理`
}) }
async function copyShareLink(item: Tournament) {
  const link = new URL('/battle/tournaments', location.origin)
  link.searchParams.set('code', item.code)
  await navigator.clipboard.writeText(link.toString())
  notice.value = '赛事分享链接已复制；登录后会自动打开该赛事'
}
function enterMatch(item: Tournament, match: TournamentMatch, spectate = false, director = false) { void runAction(tournamentActionKey(item), async current => {
  const readEpoch = tournamentLoadEpoch
  await connect()
  if (!current() || !readModelCurrent.value || readEpoch !== tournamentLoadEpoch) return
  if (director && !canDirect(item, match)) return
  if (spectate) spectateTournamentMatch(item.id, match.id, director)
  else enterTournamentMatch(item.id, match.id)
  await new Promise<void>((resolve, reject) => {
    const started = Date.now()
    const check = () => {
      if (!current() || !readModelCurrent.value || readEpoch !== tournamentLoadEpoch) return reject(new Error('赛事状态已失效，请重新核验'))
      if (l12State.game?.tournamentMatchId === match.id || l12State.room?.roomCode === match.roomCode)
        return resolve()
      if (l12State.notice) return reject(new Error(l12State.notice))
      if (Date.now() - started >= 8_000) return reject(new Error('进入赛事房间超时，请留在赛事详情中重试'))
      window.setTimeout(check, 80)
    }
    check()
  })
  if (current() && readModelCurrent.value && readEpoch === tournamentLoadEpoch) await router.push('/game')
}) }

watch(() => l12State.notice, value => { if (value) notice.value = value })
watch(() => JSON.stringify([platformState.account?.id, platformState.token]), () => {
  actorEpoch++; tournamentLoadEpoch++; deckLoadEpoch++
  loading.value = false; deckLoading.value = false; savedDecks.value = []; deckDirectory.value = null
  deckPage.value = 1; deckSearch.value = ''; deckSearchInput.value = ''; deckError.value = ''
  for (const key of Object.keys(deckDrafts)) delete deckDrafts[key]
  for (const key of Object.keys(selectedDeckMetadata)) delete selectedDeckMetadata[key]
  readModelOwner.value++; initialResourcesPending = true
  tournaments.value = []; friends.value = []
  visibleTournamentRead.request()
}, { flush: 'sync' })
watch(() => route.fullPath, () => {
  if (props.adminMode) detailId.value = null
  actorEpoch++; tournamentLoadEpoch++; deckLoadEpoch++
  loading.value = false; deckLoading.value = false
  readModelOwner.value++; visibleTournamentRead.request()
}, { flush: 'sync' })
function invalidateTournamentRead() { ++tournamentLoadEpoch; readModelCurrent.value = false; loading.value = true }
const visibleTournamentRead = createVisibleResourceRead({
  visible: () => document.visibilityState === 'visible', invalidate: invalidateTournamentRead,
  load: loadVisibleTournamentResources,
})
watch(tournaments, (items, _, cleanup) => {
  const delays = items.map(item => supplementDelay(item.supplement)).filter((n): n is number => n !== undefined && n > 0)
  if (!delays.length) return
  const timer = window.setTimeout(() => visibleTournamentRead.request(), Math.min(...delays) + 50)
  cleanup(() => window.clearTimeout(timer))
})
const onTournamentResource = () => { visibleTournamentRead.request() }
const onVisibility = () => { visibleTournamentRead.request() }
watch(() => JSON.stringify([platformState.account?.role, platformState.account?.permissionVersion,
  platformState.account?.permissions ?? []]), () => visibleTournamentRead.request(), { flush: 'sync' })

async function loadVisibleTournamentResources() {
  if (!platformState.account) { notice.value = '请先登录账号后使用赛事中心'; return }
  const account = platformState.account.id, token = platformState.token, path = route.fullPath, actor = actorEpoch
  const expectedReadEpoch = tournamentLoadEpoch + 1
  const current = () => actorIsCurrent(account, token, path, actor) && expectedReadEpoch === tournamentLoadEpoch
  if (!initialResourcesPending) {
    try { await readTournamentSnapshot(current, true) }
    catch (error) { if (current()) notice.value = errorText(error); throw error }
    return
  }
  if (props.adminMode) {
    try { await readTournamentSnapshot(current, true, false); if (current()) { initialResourcesPending = false; readModelCurrent.value = true } }
    catch (error) { if (current()) notice.value = errorText(error); throw error }
    return
  }
  legacyCandidates.value = readLegacyCandidates()
  try {
    const [, cards] = await Promise.all([readTournamentSnapshot(current, true, false), loadDeckCatalog(), loadDeckDirectory(1)])
    if (!current()) return
    const [, policy] = await Promise.all([loadFriends(), getEffectiveOperationsPolicy()])
    if (!current()) return
    catalog.value = cards
    hydrateDrafts(tournaments.value, true)
    form.disasterCardIds = [...policy.disasterCardIds]
    form.cardRestrictions = policy.cardRestrictions.map(item => ({ ...item }))
    initialResourcesPending = false
    readModelCurrent.value = true
    const sharedCode = typeof route.query.code === 'string' ? route.query.code.trim() : ''
    if (sharedCode) {
      const shared = await tournamentApi.getByCode(sharedCode)
      if (!current()) return
      const index = tournaments.value.findIndex(item => item.id === shared.id)
      if (index >= 0) tournaments.value[index] = shared; else tournaments.value.unshift(shared)
      await openDetail(shared)
    }
  } catch (error) { if (current()) notice.value = errorText(error); throw error }
}
onMounted(() => {
  window.addEventListener('l12-resource-tournaments', onTournamentResource)
  document.addEventListener('visibilitychange', onVisibility)
  visibleTournamentRead.request()
  void refreshEligibility()
  void refreshPendingEligibility()
})
onBeforeUnmount(() => {
  visibleTournamentRead.dispose()
  componentAlive = false; actorEpoch++; tournamentLoadEpoch++; deckLoadEpoch++
  window.removeEventListener('l12-resource-tournaments', onTournamentResource)
  document.removeEventListener('visibilitychange', onVisibility)
})
</script>

<template>
  <div class="tournament-page" :class="{ embedded: props.embedded }" :aria-busy="actionBusy">
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target"
      :impact="riskAction.impact" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <p v-if="!readModelCurrent" role="status">{{ notice || '正在重新核验赛事…' }}</p>
    <div v-show="readModelCurrent" :key="readModelOwner" :inert="!readModelCurrent" class="tournament-read-model">
    <div v-if="props.adminMode && !detail" role="status">
      <button v-if="notice" class="admin-notice-button" type="button" @click="notice=''">{{ notice }}</button>
    </div>
    <header class="page-head"><div><small>TOURNAMENT OPERATIONS</small><h1>{{ props.adminMode ? '赛事管理' : '赛事中心' }}</h1><p>{{ props.adminMode ? '查看并管理玩家创建的全部赛事；全局管理操作保留版本校验、理由与审计记录。' : '在这里报名、完成赛前签到、查看配对并进入比赛；参赛牌库会在赛前签到时锁定。' }}</p></div><button v-if="!props.adminMode && hasPermission('tournaments.create') && (eligibility?.effective ?? false)" class="gold" @click="tab = 'create'">举办赛事</button></header>
    <section v-if="recorded" class="eligibility-panel linked-table" aria-label="指定赛事桌次">
      <small>指定对局 · {{ recorded }}</small>
      <p v-if="!canGloballyManage && !canGloballyRule" role="alert">当前账号无权读取赛事桌次。</p>
      <template v-else-if="linkedTable">
        <h2>{{ linkedTable.tournament.name }} · 第 {{ linkedTable.round }} 轮 · 桌 {{ linkedTable.table }}</h2>
        <p>{{ linkedTable.first }} 对 {{ linkedTable.second || '轮空' }} · {{ linkedTable.result ? resultText(linkedTable.result) : '未记录赛果' }}</p>
        <button type="button" @click="openDetail(linkedTable.tournament)">查看该赛事</button>
      </template>
      <p v-else role="status">{{ linkedTable === null ? '同一编号关联多桌，需人工核实。' : '可见赛事中未找到关联桌次。' }}</p>
      <router-link to="/admin/matches/tournaments">查看全部赛事</router-link>
    </section>
    <section v-if="!props.adminMode" class="eligibility-panel" data-tournament-eligibility>
      <div><small>TOURNAMENT ELIGIBILITY</small><b>赛事资质：{{ eligibilityLabel }}</b>
        <p v-if="eligibility?.effective">已具备赛事资质，可以举办赛事。</p>
        <p v-else-if="eligibility?.status === 'pending'">申请已提交，等待管理员审核。</p>
        <p v-else>举办赛事需要赛事资质：说明你的办赛计划后提交，管理员审核通过即可举办。</p>
      </div>
      <template v-if="canApplyEligibility">
        <textarea v-model="eligibilityReason" maxlength="500" placeholder="申请原因（不少于 10 字，例如赛制、场次与预计人数）"></textarea>
        <button class="gold" :disabled="eligibilityBusy || eligibilityReason.trim().length < 10" @click="submitEligibility">申请赛事资格</button>
      </template>
    </section>
    <nav v-if="canGloballyManage && !recorded" class="operation-tabs" aria-label="赛事工作区">
      <button :aria-pressed="!eligibilityOpen" @click="eligibilityOpen=false">赛事列表</button>
      <button :aria-pressed="eligibilityOpen" @click="eligibilityOpen=true">资质待审 · {{ eligibilityLoading ? '读取中' : eligibilityError ? '读取失败' : pendingEligibility.length }}</button>
    </nav>
    <section v-if="canGloballyManage && !recorded && eligibilityOpen" class="eligibility-panel" data-tournament-eligibility-review>
      <button :disabled="eligibilityBusy || eligibilityLoading" @click="refreshPendingEligibility">刷新资质</button>
      <p v-if="eligibilityError" role="alert">{{ eligibilityError }}</p>
      <p v-else-if="eligibilityLoading" role="status">正在读取申请…</p>
      <p v-else-if="!pendingEligibility.length">暂无待审申请</p>
      <template v-else>
      <div><small>TOURNAMENT ELIGIBILITY</small><b>待审赛事资质（{{ pendingEligibility.length }}）</b></div>
      <ul>
        <li v-for="item in pendingEligibility" :key="item.accountId">
          <span>{{ item.username }} · {{ item.reason }}</span>
          <button :disabled="eligibilityBusy" @click="reviewEligibility(item, true)">通过</button>
          <button :disabled="eligibilityBusy" @click="reviewEligibility(item, false)">驳回</button>
        </li>
      </ul>
      </template>
    </section>
    <section v-if="!props.adminMode && legacyCandidates.length" class="migration"><div><b>检测到 {{ legacyCandidates.length }} 个本机旧赛事</b><p>旧 localStorage 仅作为待导入来源，不再参与赛事展示或写入。必须先预览，再明确确认导入。</p></div><button v-if="canImportLegacy" :disabled="actionPending('tournament:legacy-import')" @click="previewLegacyImport">预览导入（dry-run）</button><button v-if="legacyPreview" class="gold" :disabled="actionPending('tournament:legacy-import')" @click="confirmLegacyImport">确认导入 {{ legacyPreview.tournaments.length }} 个赛事</button><span v-else-if="!canImportLegacy">当前账号没有旧赛事导入权限</span></section>
    <section v-if="!props.adminMode && legacyPreview" class="migration-preview"><b>导入预览未写入</b><span>摘要 {{ legacyPreview.previewHash }}</span><span v-for="item in legacyPreview.tournaments" :key="item.id">{{ item.code }} · {{ item.name }} · {{ item.participants.length }} 人</span></section>
    <template v-if="!recorded && !eligibilityOpen">
    <nav class="tabs" :class="{ 'admin-tabs': props.adminMode }"><button :class="{active:tab==='current'}" @click="tab='current'">当前赛事</button><button :class="{active:tab==='completed'}" @click="tab='completed'">结束赛事</button><button v-if="!props.adminMode" :class="{active:tab==='mine'}" @click="tab='mine'">我的赛程</button><button v-if="!props.adminMode" :class="{active:tab==='create'}" @click="tab='create'">创建向导</button></nav>

    <section v-if="tab !== 'create'" class="registry">
      <input v-model="search" placeholder="搜索赛事名称、主办者或赛事代码"/>
      <div v-if="loading" class="empty">正在从服务端读取赛事…</div>
      <article v-for="item in visibleTournaments" v-else :key="item.id"><div><small>{{ item.code }}</small><h2>{{ item.name }}</h2><p>{{ item.description || '赛事方尚未发布说明。' }}</p></div><dl><div><dt>状态</dt><dd>{{ item.status === 'registration' ? tournamentEntry(item).title : statusText(item.status) }}</dd></div><div><dt>赛制</dt><dd>{{ formatText(item.format) }}</dd></div><div><dt>参赛人数</dt><dd><TournamentParticipantCounts :settled="item.status === 'registration' && !tournamentEntry(item).ready" :counts="item.counts" :max-players="item.maxPlayers"/></dd></div><div><dt>主办者</dt><dd>{{ item.organizerName }}</dd></div></dl><div class="actions"><button @click="openDetail(item)">赛事详情</button><button v-if="canRegisterFor(item)" class="gold" :disabled="actionPending(tournamentActionKey(item))" @click="join(item)">报名参赛</button><button v-if="!props.adminMode && tournamentEntry(item).canJoin" class="gold" @click="router.push('/battle/tournaments/' + encodeURIComponent(item.code))">前往补录</button><button @click="copyShareLink(item)">复制分享链接</button></div></article>
      <div v-if="!loading&&!visibleTournaments.length" class="empty">暂无符合条件的服务端赛事</div>
    </section>

    <section v-else class="create-panel">
      <header><small>ORGANIZER WORKFLOW</small><h2>创建赛事</h2><p>创建者自动成为本场主办者；裁判只能从自己的好友中指定，两种身份均随赛事结束失效。</p></header>
      <div class="form-grid">
        <TournamentPairingRules v-if="form.format === 'swiss' || form.format === 'swiss-cut'" creating />
        <label class="wide">赛事名称<input v-model="form.name" maxlength="40"/></label><label>赛制<select v-model="form.format"><option value="swiss">纯瑞士轮</option><option value="single">纯单败淘汰</option><option value="swiss-cut">瑞士后 Cut 淘汰</option></select></label><label>人数上限<input v-model.number="form.maxPlayers" type="number" min="2" max="256"/></label><label v-if="form.format!=='single'">瑞士轮数<input v-model.number="form.swissRounds" type="number" min="1" max="20"/></label><label v-if="form.format==='swiss-cut'">Cut 人数<input v-model.number="form.cutSize" type="number" min="2" :max="form.maxPlayers"/></label><label>加入方式<select v-model="form.visibility"><option value="public">公开发现或分享链接</option><option value="code">仅分享链接</option></select></label><label>报名名单<select v-model="form.registrationVisibility"><option value="public">公开报名名单</option><option value="staff">仅工作人员与本人</option></select></label><label>计划时间<input v-model="form.startAt" type="datetime-local"/></label><label>补录时长（分钟，0 表示手动结束）<input v-model.number="form.supplementMinutes" type="number" min="0" max="60" step="1" required/></label><label>每轮签到窗口（分钟）<input v-model.number="form.checkInMinutes" type="number" min="1" max="60"/></label><label>迟到宽限（分钟）<input v-model.number="form.lateGraceMinutes" type="number" min="0" max="60"/></label><fieldset class="wide time-control"><legend>对局计时（单位：分钟；创建后冻结）</legend><label>每人累计操作<input v-model.number="timeControlMinutes.total" type="number" min="5" max="120" step="0.25"/></label><label>单次操作<input v-model.number="timeControlMinutes.operation" type="number" min="0.25" max="15" step="0.25"/></label><label>断线重连<input v-model.number="timeControlMinutes.reconnect" type="number" min="0.25" max="15" step="0.25"/></label><label>天灾选择<input v-model.number="timeControlMinutes.disaster" type="number" min="0.25" max="5" step="0.25"/></label><label>手牌调度<input v-model.number="timeControlMinutes.mulligan" type="number" min="0.25" max="5" step="0.25"/></label></fieldset><label>天灾模式<select v-model="form.disasterMode"><option value="all">全部天灾</option><option value="random">随机天灾</option><option value="season">赛季天灾</option><option value="none">不使用天灾</option></select></label><label>牌库公开<select v-model="form.deckVisibility"><option value="always">全程公开牌库</option><option value="after">赛后公开牌库</option><option value="private">不公开牌库</option></select></label><label class="wide">规则版本<input v-model="form.ruleset"/></label><fieldset v-if="form.disasterMode !== 'none'" class="wide"><legend>本场天灾池</legend><DisasterPoolPicker v-model="form.disasterCardIds" :cards="catalog" locked-id="S01-DS10"/></fieldset><fieldset class="wide"><legend>本场构筑规则</legend><ConstructionRuleEditor v-model="form.cardRestrictions" :cards="catalog"/></fieldset><label class="wide">补充规则说明<textarea v-model="form.banList" rows="2" placeholder="结构化规则以外的说明（可留空）"/></label>
        <fieldset class="wide"><legend>从好友中选择本场裁判</legend><button v-for="friend in friends" :key="friend.accountId" type="button" :class="{selected:form.referees.includes(friend.accountId)}" @click="toggleReferee(friend)">{{ friend.username }}</button><span v-if="!friends.length">暂无可选好友；可先到好友页面添加裁判。</span></fieldset><label class="wide">赛事说明<textarea v-model="form.description" rows="4"/></label>
      </div><button class="gold create-action" :disabled="actionPending('tournament:create')||!hasPermission('tournaments.create')" @click="createTournament">{{ actionPending('tournament:create') ? '建立中…' : '建立服务端赛事' }}</button>
    </section>

    </template>
    <div v-if="detail" class="mask" :class="{ 'with-notice': props.adminMode && notice }" @click.self="detailId=null"><section class="detail" :class="{ wide: props.adminMode && executionView === 'standings' }">
      <header><div><small>{{ detail.code }} · v{{ detail.version }}</small><h2>{{ detail.name }}</h2></div><button aria-label="关闭" @click="detailId=null">×</button></header>
      <nav v-if="props.adminMode" class="operation-tabs" aria-label="赛事执行">
        <button v-if="currentRound" :aria-pressed="executionView==='round'" @click="executionView='round'">第 {{ currentRound.number }} 轮 · 关注 {{ executionTables.filter(tableAlert).length }} 桌</button>
        <button :aria-pressed="executionView==='setup'" @click="executionView='setup'">赛程与规则</button>
        <button :aria-pressed="executionView==='players'" @click="executionView='players'">人员与牌库</button>
        <button :aria-pressed="executionView==='standings'" @click="executionView='standings'">排名与淘汰树</button>
      </nav>
      <div class="execution-pane" v-show="!props.adminMode || executionView==='setup'">
      <TournamentSupplementControls v-if="isOrganizer(detail) || canGloballyManage" :key="detail.id" :tournament="detail" :disabled="busy" @change="changeSupplement" />
      <TournamentSchedulePanel v-if="canEditSchedule(detail)" :tournament="detail" :draft="scheduleDraft" v-model:reason="scheduleReason"
        :suggestion="scheduleSuggestion" :busy="busy" @save="saveSchedule(detail)" />
      <div class="summary"><span>{{ detail.status === 'registration' ? tournamentEntry(detail).title : statusText(detail.status) }}</span><span>{{ formatText(detail.format) }}</span><span v-if="detail.swissRounds">计划 {{ detail.swissRounds }} 轮瑞士</span><span v-if="detail.cutSize">Cut {{ detail.cutSize }}</span><span>{{ disasterText(detail.rules.disasterMode) }}</span><span>{{ deckVisibilityText(detail.rules.deckVisibility) }}</span><span>{{ detail.registrationVisibility==='public'?'报名公开':'报名名单限定' }}</span><TournamentParticipantCounts :settled="detail.status === 'registration' && !tournamentEntry(detail).ready" :counts="detail.counts" :max-players="detail.maxPlayers"/><span>已移除 {{ detail.counts.removed }}</span><span>{{ tournamentTimeControlLabel(detail.timeControl) }}</span><span>每轮签到 {{ detail.checkInMinutes }} 分钟 · 迟到宽限 {{ detail.lateGraceMinutes }} 分钟</span><span v-if="detail.usesLegacyRoundClock">旧赛事沿用原桌次截止时间</span><span v-if="detail.legacyImported">已导入旧赛事</span></div><p>{{ detail.description || '赛事方尚未发布说明。' }}</p><section class="rules"><b>规则快照：{{ detail.rules.ruleset }}</b><RulesCardSummary :disaster-card-ids="detail.rules.disasterCardIds" :card-restrictions="detail.rules.cardRestrictions" :disaster-mode="detail.rules.disasterMode"/><span>补充说明：{{ detail.rules.banList || '无' }}</span><span>快照 {{ detail.rules.hash.slice(0,12) }}</span><span>计划开始：{{ detail.startAt ? new Date(detail.startAt).toLocaleString() : '由主办者通知' }}</span></section>
      <TournamentPairingRules :policy="detail.pairingPolicy" />
      <TournamentSwissClosure v-if="isOrganizer(detail) || canGloballyManage" :tournament="detail" :disabled="busy"
        @updated="result => syncAfterWrite(result, '瑞士阶段已提前结束')" />
      </div>
      <div class="execution-pane" v-show="!props.adminMode || executionView==='players'">
      <h3>本场工作人员</h3><div class="chips"><span>主办者 · {{ detail.organizerName }}</span><span v-for="person in detail.referees" :key="person.accountId">裁判 · {{ person.username }}</span></div><section v-if="detail.status !== 'completed' && isOrganizer(detail)" class="staff-editor"><button v-for="friend in friends" :key="friend.accountId" type="button" :class="{selected:staffDraft.includes(friend.accountId)}" :aria-pressed="staffDraft.includes(friend.accountId)" @click="toggleStaffDraft(friend)">{{ friend.username }}</button><input v-model="staffReason" placeholder="本场裁判变更理由（写入审计）"/><button :disabled="actionPending(tournamentActionKey(detail))" @click="saveStaff(detail)">保存本场裁判</button><select v-model="transferAccountId"><option value="">选择接任主办者</option><option v-for="candidate in transferCandidates" :key="candidate.accountId" :value="candidate.accountId">{{ candidate.username }}</option></select><input v-model="transferReason" placeholder="主办交接说明"/><button :disabled="busy" @click="requestOrganizerTransfer(detail)">发起主办交接</button></section><section v-if="detail.pendingOrganizerTransfer" class="pending"><b>主办交接：{{ detail.pendingOrganizerTransfer.fromUsername }} → {{ detail.pendingOrganizerTransfer.toUsername }}</b><p>{{ detail.pendingOrganizerTransfer.reason }} · {{ new Date(detail.pendingOrganizerTransfer.expiresAt).toLocaleString() }} 前有效</p><footer v-if="detail.pendingOrganizerTransfer.toAccountId===accountId"><button class="gold" :disabled="busy" @click="decideOrganizerTransfer(detail,true)">确认接任</button><button :disabled="busy" @click="decideOrganizerTransfer(detail,false)">拒绝</button></footer></section>
      <h3>参赛人员与牌库快照</h3><div class="participants"><div v-for="person in detail.participants" :key="person.accountId"><b>#{{ person.seed || '—' }} · {{ person.username }}<em v-if="person.removed"> · 已移除</em><em v-else-if="person.dropped"> · 已退赛</em><em v-else-if="person.eliminated"> · 已淘汰</em></b><span v-if="person.waitlisted">历史候补</span><span v-else-if="!person.dropped && !person.removed">{{ person.tournamentCheckedInAt ? '赛前已签到锁牌' : '待赛前签到' }}</span><template v-if="!props.adminMode && person.accountId === accountId && tournamentEntry(detail).ready && !person.waitlisted && !person.removed && !person.dropped && !person.deck && !person.tournamentCheckedInAt && deckDrafts[detail.id]"><div class="deck-picker"><form @submit.prevent="applyDeckSearch"><input v-model="deckSearchInput" aria-label="搜索账号牌库" placeholder="按牌库名称搜索" :disabled="deckLoading || actionPending(tournamentActionKey(detail))"><button type="submit" :disabled="deckLoading || actionPending(tournamentActionKey(detail))">搜索</button></form><select v-model="deckDrafts[detail.id].id" aria-label="选择账号牌库" :disabled="deckLoading || actionPending(tournamentActionKey(detail))" @change="selectDeckDraft(detail.id)"><option disabled value="">选择账号牌库</option><option v-if="selectedDeckFor(detail.id) && !savedDeckIds.has(selectedDeckFor(detail.id)?.id || '')" :value="selectedDeckFor(detail.id)?.id">{{ selectedDeckFor(detail.id)?.name }}（当前选择）</option><option v-for="deck in savedDecks" :key="deck.id" :value="deck.id">{{ deck.name }}</option></select><div class="deck-pages"><button type="button" :disabled="deckLoading || deckPage <= 1" @click="changeDeckPage(-1)">上一页</button><span>第 {{ deckPage }} / {{ deckPageCount }} 页 · 共 {{ deckDirectory?.total ?? 0 }} 副</span><button type="button" :disabled="deckLoading || deckPage >= deckPageCount" @click="changeDeckPage(1)">下一页</button></div><em v-if="deckLoading">正在读取牌库目录…</em><em v-else-if="deckError" class="deck-error" role="alert">{{ deckError }}</em><em v-else-if="deckDirectory && !deckDirectory.total">没有找到牌库，请调整搜索词或先到牌库保存。</em></div><button class="gold" :disabled="deckLoading||actionPending(tournamentActionKey(detail))||!selectedDeckFor(detail.id)?.id" @click="saveDeck(detail,person)">签到并锁定牌库</button></template><template v-else-if="person.deck"><span>{{ person.deck.name }}</span><code>{{ person.deck.masterId }} · {{ person.deck.hash.slice(0,12) }}</code></template><em v-else>尚未签到锁牌或牌库不可见</em><template v-if="(isOrganizer(detail)||canGloballyManage)&&detail.status!=='completed'&&person.accountId!==detail.organizerAccountId"><span v-if="!canManageParticipantRemovalWithoutSelfRuling(detail,accountId,person.accountId)">{{ tournamentSelfRulingMessage }}</span><input v-model="participantReasons[person.accountId]" placeholder="移除或解除限制理由"/><button v-if="!person.removed" class="danger" :disabled="busy||!canManageParticipantRemovalWithoutSelfRuling(detail,accountId,person.accountId)" @click="removeParticipant(detail,person,false)">移出赛事</button><button v-if="!person.removed" class="danger" :disabled="busy||!canManageParticipantRemovalWithoutSelfRuling(detail,accountId,person.accountId)" @click="removeParticipant(detail,person,true)">移出并禁报名</button><button v-if="person.registrationBanned" :disabled="busy" @click="unbanParticipant(detail,person)">解除禁报名</button></template></div></div>
      </div>
      <div class="execution-pane" v-show="!props.adminMode || executionView==='standings'">
      <TournamentResults :participants="detail.participants" />
      <template v-if="standingSnapshots.length"><h3>瑞士排名快照</h3><details v-for="snapshotRound in standingSnapshots" :key="snapshotRound.id" class="standing-snapshot" :open="snapshotRound.number===standingSnapshots.at(-1)?.number"><summary>第 {{ snapshotRound.number }} 轮排名 · {{ snapshotRound.standingsCapturedAt ? new Date(snapshotRound.standingsCapturedAt).toLocaleString() : '已存档' }}<b v-if="detail.finalSwissStandings.length&&snapshotRound.number===standingSnapshots.at(-1)?.number"> · 最终瑞士排名</b></summary><div class="standings"><div class="standing-head"><b>名次</b><b>玩家</b><b>胜-负-和</b><b>对手分</b><b>对手的对手分</b><b>种子</b></div><div v-for="entry in snapshotRound.standings" :key="entry.accountId"><b>#{{ entry.rank }}</b><span>{{ entry.username }}</span><span>{{ entry.wins }}-{{ entry.losses }}-{{ entry.draws }}<small v-if="entry.byes"> · 轮空 {{ entry.byes }}</small></span><span>{{ entry.opponentScore }}</span><span>{{ entry.opponentsOpponentScore }}</span><span>{{ entry.seed }}</span></div></div></details></template>
      <template v-if="detail.eliminationBracket.length"><h3>淘汰树</h3><p class="scroll-hint">横向滚动查看后续轮次</p><div v-horizontal-scroll-arrows="'赛事淘汰树'" class="bracket" tabindex="0" aria-label="淘汰树，可横向滚动"><section v-for="round in detail.eliminationBracket" :key="round.number"><b>淘汰第 {{ round.number }} 轮</b><article v-for="match in round.matches" :key="match.id"><span>{{ match.playerAName }}</span><i>VS</i><span>{{ match.playerBName }}</span><em>{{ resultText(match.result) || '待定' }}</em></article></section></div></template>
      </div>
      <template v-if="currentRound && (!props.adminMode || executionView==='round')"><h3>第 {{ currentRound.number }} 轮 · {{ currentRound.stage==='elimination'?'淘汰赛':'瑞士轮' }} · {{ currentRound.status==='checkin'?'签到/准备':currentRound.status==='running'?'对局中':'已完成' }}</h3><button v-if="canStartRelay(detail,currentRound.id,directorWide)" :disabled="busy || !readModelCurrent" @click="startDirectorTournament(detail)">自动连播</button><div class="round-controls" v-if="canManageTournament(detail)&&detail.status!=='completed'"><input v-model="roundReason" placeholder="开轮、暂停或下一轮的操作理由（写入审计）"/><button v-if="currentRound.status==='checkin'" class="gold" :disabled="busy" @click="startRound(detail,currentRound)">开始本轮（已准备桌启动）</button><button v-if="currentRound.status==='running'" :disabled="busy" @click="pauseRound(detail,currentRound)">{{ currentRound.paused?'恢复赛事推进':'暂停赛事推进' }}</button><button v-if="currentRound.status==='completed'&&canCreateNextRound(detail,currentRound)" :disabled="busy" @click="nextRound(detail)">生成下一轮配对</button></div>
        <p v-if="screenHint && executionTables.some(match => mayDirect(detail!, match))">{{ screenHint }}</p>
        <div class="matches"><article v-for="match in executionTables" :key="match.id"><header>
          <strong v-if="props.adminMode && tableAlert(match)">{{ tableAlert(match) }}</strong><b>桌 {{ match.table }}</b><span>规则 {{ match.rulesHash.slice(0,10) }} · 重赛 {{ match.replayNumber }}</span><button v-if="match.canEnter" class="gold" :disabled="busy" @click="enterMatch(detail,match)">进入我的对局</button><button v-if="match.canSpectate" :disabled="busy" @click="enterMatch(detail,match,true)">工作人员观战</button><button v-if="canDirect(detail, match)" :disabled="busy" @click="enterMatch(detail,match,true,true)">导播</button><button v-if="canStageMatch(detail, match, directorWide)" :disabled="busy || !readModelCurrent" @click="startDirectorTournament(detail, match)">{{ match.status === "waiting" ? "提前备播" : "赛事连播" }}</button></header><div><button :class="{ready:match.readyA}" :disabled="busy||currentRound.status!=='checkin'&&(match.status!=='waiting')||(match.playerAAccountId!==accountId&&!canManageTournament(detail))" @click="toggleReady(detail,currentRound,match,'A')">{{ match.playerAName }} · {{ match.readyA?'已准备':'准备' }}</button><i>VS</i><button :class="{ready:match.readyB}" :disabled="busy||!match.playerBAccountId||currentRound.status!=='checkin'&&(match.status!=='waiting')||(match.playerBAccountId!==accountId&&!canManageTournament(detail))" @click="toggleReady(detail,currentRound,match,'B')">{{ match.playerBName }} · {{ match.readyB?'已准备':'准备' }}</button></div><p v-if="match.deadline">本桌截止 {{ new Date(match.deadline).toLocaleTimeString() }} · 补时 {{ match.timeExtensionMinutes }} 分钟</p><p v-else-if="match.graceDeadline">未到齐；宽限至 {{ new Date(match.graceDeadline).toLocaleTimeString() }}，不阻塞其他桌</p><p v-if="match.result">{{ resultText(match.result) }}<span v-if="match.recordedMatchId"> · 权威记录 {{ match.recordedMatchId.slice(0,12) }}</span></p>
          <button v-if="props.adminMode" type="button" @click="tableId=match.id; notice=''">裁判与记录 · {{ match.rulings.length }} 次裁定</button>
          <component :is="props.adminMode ? AdminDrawer : 'section'" v-if="!props.adminMode || (tableId === match.id && readModelCurrent)"
            :title="'桌 ' + match.table + ' · 裁判与记录'" :busy="busy || riskBusy" @close="tableId=''">
            <template v-if="props.adminMode">
              <h3>{{ match.playerAName }} · {{ match.playerBName || '轮空' }}</h3>
              <p>第 {{ currentRound.number }} 轮 · {{ match.id }} · 重赛 {{ match.replayNumber }}</p>
              <p v-if="match.paused">暂停原因 · {{ match.pauseReason || '未记录' }}</p>
              <p v-if="notice" role="status">{{ notice }}</p>
              <p v-if="!match.rulings.length && !match.events.length">暂无裁判与事件记录</p>
            </template>
            <ul v-if="match.rulings.length"><li v-for="ruling in match.rulings" :key="ruling.id">{{ ruling.actorName }}：{{ ruling.reason }}（{{ ruling.decision }}）</li></ul><ul v-if="match.events.length"><li v-for="event in match.events" :key="event.id">{{ new Date(event.createdAt).toLocaleTimeString() }} · {{ event.detail }}</li></ul><template v-if="(canManageTournament(detail)||canRuleTournament(detail))&&detail.status!=='completed'"><p v-if="!canDirectlyRuleTournamentMatch(accountId,match)" role="status">{{ tournamentSelfRulingMessage }}补时和重赛仍按原权限提供。</p><textarea v-model="rulingReasons[match.id]" placeholder="裁判理由（补时、赛果、判罚或重赛必填）"/><footer v-if="match.status!=='completed'"><button v-if="canManageTournament(detail)" :disabled="busy" @click="addTime(detail,match,5)">补时 5 分钟</button><button v-if="canRuleTournament(detail)" :disabled="busy||!canDirectlyRuleTournamentMatch(accountId,match)" @click="noShowLoss(detail,match)">宽限期后未入场判负</button><button v-if="canRuleTournament(detail)" :disabled="busy||!canDirectlyRuleTournamentMatch(accountId,match)" @click="ruleMatch(detail,match,'result','player-a')">A 胜</button><button v-if="canRuleTournament(detail)" :disabled="busy||!canDirectlyRuleTournamentMatch(accountId,match)||!match.playerBAccountId" @click="ruleMatch(detail,match,'result','player-b')">B 胜</button><button v-if="canRuleTournament(detail)&&currentRound.stage==='swiss'" :disabled="busy||!canDirectlyRuleTournamentMatch(accountId,match)||!match.playerBAccountId" @click="ruleMatch(detail,match,'result','draw')">平局</button><button v-if="canRuleTournament(detail)" :disabled="busy||!canDirectlyRuleTournamentMatch(accountId,match)" @click="ruleMatch(detail,match,'penalty','warning',match.playerAAccountId)">警告 A</button><button v-if="canRuleTournament(detail)" :disabled="busy||!canDirectlyRuleTournamentMatch(accountId,match)||!match.playerBAccountId" @click="ruleMatch(detail,match,'penalty','warning',match.playerBAccountId)">警告 B</button></footer><footer v-else-if="match.playerBAccountId&&canRuleTournament(detail)"><button :disabled="busy" @click="requestRematch(detail,match)">裁判发起重赛</button></footer></template>
          </component>
        </article></div>
      </template><footer class="detail-actions"><button v-if="!props.adminMode && tournamentEntry(detail).canJoin" class="gold" @click="router.push('/battle/tournaments/' + encodeURIComponent(detail.code))">前往补录</button><button v-if="canRegisterFor(detail)" class="gold" :disabled="busy" @click="join(detail)">报名参赛（暂不提交牌库）</button><button @click="copyShareLink(detail)">复制稳定分享链接</button><button v-if="!props.adminMode&&detail.status!=='completed'&&isParticipant(detail)&&!isOrganizer(detail)" class="danger" :disabled="busy" @click="dropRegistration(detail)">{{ detail.status==='running'?'退赛':'退出赛事' }}</button><button v-if="(isOrganizer(detail)||canGloballyManage)&&detail.status==='registration'" class="gold" :disabled="busy || detail.supplement?.state === 'open' || detail.counts.checkedIn < 2" @click="startTournament(detail)">正式开启赛事</button><button v-if="(isOrganizer(detail)||canGloballyManage)&&detail.status==='running'" class="danger" :disabled="busy" @click="finishTournament(detail)">结束并归档赛事</button></footer>
    </section>
      <button v-if="props.adminMode && notice" type="button" class="detail-notice" @click="notice=''">{{ notice }}</button>
    </div>
    <button v-if="notice && !props.adminMode" class="site-toast" @click="notice=''">{{ notice }}</button>
    </div>
  </div>
</template>

<style scoped>
.operation-tabs{display:flex;flex-wrap:wrap;gap:6px;padding:12px 0}
.operation-tabs button{max-width:100%;padding:10px;border:1px solid #5c635e;background:#131c21;color:#cbdae1}
.operation-tabs button[aria-pressed=true]{border-color:#b1985f;background:#2a241a;color:#ffe3a0}
.detail .operation-tabs{padding-inline:16px}
.detail.wide{width:min(1500px,96vw)}
.execution-pane{display:contents}
.matches header strong{color:#f7c581}
.matches article :deep(dialog){text-align:left}
.matches article :deep(dialog footer){display:flex;gap:8px;flex-wrap:wrap}
.matches article :deep(dialog textarea){min-height:86px}
.matches article :deep(dialog li){overflow-wrap:anywhere}

.linked-table{overflow-wrap:anywhere;padding:16px;border:1px solid #655933;background:#101a21}
.linked-table h2{font-size:20px;margin:10px 0}.linked-table small{color:#bdcbd0}
.linked-table button,.linked-table a{display:inline-block;box-sizing:border-box;margin:8px 12px 0 0;min-height:40px;padding:9px 12px;color:#ecd389;border:1px solid #6c603c;background:#201e15;font:inherit;text-decoration:none;cursor:pointer}
.tournament-read-model{display:contents}
.tournament-page.embedded{box-sizing:border-box;width:100%;margin:0;padding:0}
.tabs.admin-tabs{grid-template-columns:repeat(2,1fr)}
.tournament-page{width:min(1320px,calc(100% - 40px));min-height:100%;margin:auto;padding:32px 0 70px;font-family:'Microsoft YaHei',sans-serif}.page-head{display:flex;justify-content:space-between;gap:20px;padding-bottom:20px;border-bottom:1px solid #54482b}.page-head small,.create-panel small,.registry small,.detail small{color:#d6b55e;font:900 14px monospace;letter-spacing:.16em}.page-head h1{margin:5px 0;font-size:31px}.page-head p,.create-panel p,.migration p,.pending p{margin:0;color:#85877f;font-size:14px}.gold{border-color:#d0ad54!important;background:#d0ad54!important;color:#0c0c0a!important}.page-head button,.create-action{padding:12px 22px}.migration,.migration-preview{display:flex;align-items:center;gap:10px;margin-top:14px;padding:14px;border:1px solid #8a743e;background:#211b0d}.migration>div{margin-right:auto}.migration button{padding:9px;border:1px solid #66552c;background:#11120f;color:#ead69b}.migration-preview{align-items:flex-start;flex-direction:column;font-size:14px}.migration-preview>span:first-of-type{font-family:monospace;color:#8d856f}.tabs{display:grid;grid-template-columns:repeat(4,1fr);margin-top:14px;border:1px solid #3d392d}.tabs button{padding:13px;border:0;background:#0e100f;color:#817c70;font-weight:900}.tabs button.active{background:#292315;color:#f2dda2}.registry,.create-panel{margin-top:14px;border:1px solid #3d392d;background:#11120f}.registry>input{box-sizing:border-box;width:calc(100% - 24px);margin:12px;padding:12px;border:1px solid #4b483d;background:#090b0b;color:#fff}.registry>article{display:grid;grid-template-columns:1.3fr 1fr auto;align-items:center;gap:20px;padding:17px;border-top:1px solid #302e26}.registry h2{margin:4px 0}.registry p{margin:0;color:#777;font-size:14px}.registry dl{display:grid;grid-template-columns:repeat(4,1fr);gap:8px}.registry dt{color:#777;font-size:14px}.registry dd{margin:4px 0;font-size:14px;font-weight:900}.actions{display:flex;align-items:center;gap:6px}.actions select,.participants select{padding:9px;border:1px solid #4b483d;background:#080a0a;color:#fff}.actions button,.detail button,.round-controls button,.staff-editor button,.pending button{padding:9px 11px;border:1px solid #585342;background:#181913;color:#f1ead8;font-weight:900}.empty{display:grid;min-height:250px;place-items:center;color:#777}.create-panel{padding:24px}.create-panel>header{padding-bottom:16px;border-bottom:1px solid #353229}.form-grid{display:grid;grid-template-columns:repeat(2,1fr);gap:13px;margin-top:18px}.form-grid label{font-size:14px;font-weight:900;color:#b2aa98}.form-grid input,.form-grid select,.form-grid textarea,.participants input,.matches textarea,.round-controls input,.staff-editor input,.pending input,.reference input{box-sizing:border-box;width:100%;margin-top:6px;padding:10px;border:1px solid #4b483d;background:#080a0a;color:#fff}.wide{grid-column:1/-1}.form-grid fieldset{display:flex;flex-wrap:wrap;gap:7px;border:1px solid #4b483d}.form-grid fieldset button,.staff-editor button{padding:8px;border:1px solid #514b3b;background:#12130f;color:#aaa}.form-grid fieldset button.selected,.staff-editor button.selected{border-color:#d1af55;color:#efd888}.form-grid fieldset span{color:#777;font-size:14px}.create-action{display:block;margin:18px 0 0 auto;border:1px solid;font-weight:900}.mask{position:fixed;z-index:100;inset:0;display:grid;place-items:center;padding:18px;background:rgba(1,2,2,.84);backdrop-filter:blur(7px)}.detail{width:min(1040px,96vw);max-height:92vh;overflow:auto;border:1px solid #8a743e;background:#11120f;box-shadow:0 20px 80px #000}.detail>header{display:flex;align-items:center;justify-content:space-between;padding:18px;border-bottom:1px solid #3d392d}.detail h2{margin:4px 0}.detail>header button{font-size:20px}.summary,.chips{display:flex;flex-wrap:wrap;gap:7px;padding:14px 18px}.summary span,.chips span{padding:6px 9px;border:1px solid #494436;color:#ddca96;font-size:14px}.detail>p,.detail>h3,.rules,.participants,.round-controls,.matches,.staff-editor,.pending,.standing-snapshot,.bracket{margin-right:18px;margin-left:18px}.detail>p{color:#999;font-size:14px}.detail>h3{margin-top:22px}.rules{display:flex;flex-wrap:wrap;gap:10px;padding:11px;background:#1a1912;font-size:14px}.rules span{color:#aaa}.staff-editor{display:flex;flex-wrap:wrap;gap:7px;padding:10px;border:1px solid #343229}.staff-editor input{flex:1 1 260px;margin:0}.pending{margin-top:16px;padding:12px;border:1px solid #5a4b29;background:#18150d}.pending h3{margin:0}.pending article{display:grid;grid-template-columns:1.4fr 1fr auto auto;align-items:center;gap:7px;margin-top:8px}.pending input{margin:0}.participants{display:grid;gap:6px}.participants>div{display:grid;grid-template-columns:170px 70px 1fr 1fr auto;align-items:center;gap:8px;padding:8px;border:1px solid #343229}.participants span{color:#68c9a3;font-size:14px}.participants input{margin:0}.participants em{color:#777;font-size:14px}.participants>div>em{grid-column:3/6}.participants code{overflow:hidden;color:#aaa;text-overflow:ellipsis}.standing-snapshot{margin-top:7px;border:1px solid #3a372e}.standing-snapshot summary{padding:9px;color:#d5b55d;cursor:pointer}.standing-snapshot .standings{margin:0;border-width:1px 0 0}.standings>div{display:grid;grid-template-columns:60px 1.4fr repeat(4,1fr);gap:8px;padding:8px;border-top:1px solid #2d2b24;font-size:14px}.standings>div:first-child{border-top:0;background:#1b1912;color:#d5b55d}.standings small{color:#8e846c}.bracket{display:flex;gap:10px;overflow-x:auto;padding-bottom:8px}.bracket>section{min-width:230px;padding:10px;border:1px solid #3a372e;background:#0c0e0d}.bracket article{display:grid;grid-template-columns:1fr auto 1fr;gap:6px;margin-top:8px;padding:7px;border:1px solid #2c2b25;font-size:14px}.bracket article em{grid-column:1/-1;color:#d5b55d}.round-controls{display:flex;gap:7px;margin-bottom:10px}.round-controls input{flex:1;margin:0}.matches{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px}.matches>article{padding:11px;border:1px solid #3a372e;background:#0c0e0d}.matches article>header{display:flex;align-items:center;flex-wrap:wrap;gap:8px}.matches article>header span{margin-left:auto;color:#d5b55d;font-size:14px}.matches article>div{display:grid;grid-template-columns:1fr auto 1fr;align-items:center;gap:8px;margin-top:10px}.matches article>div button{min-width:0}.matches button.ready{border-color:#4fbc91;background:#123325;color:#8de0bd}.matches i{color:#8d7540;font-style:normal}.matches p,.matches li{color:#b8ae91;font-size:14px}.matches textarea{min-height:54px;resize:vertical}.matches footer{display:flex;flex-wrap:wrap;gap:5px;margin-top:8px}.reference{display:flex!important;grid-template-columns:none!important;gap:6px!important}.reference input{margin:0}.detail-actions{display:flex;justify-content:flex-end;gap:8px;margin-top:22px;padding:15px 18px;border-top:1px solid #3d392d}.detail-actions .danger{border-color:#8e343d;background:#321319;color:#f3b3ba}.site-toast{position:fixed;z-index:130;top:auto;right:22px;bottom:22px;left:auto;transform:none;max-width:min(560px,calc(100vw - 44px));padding:11px 16px;border:1px solid #d1ad54;background:#251e0e;color:#f2d98b;font-weight:900}button:disabled{cursor:not-allowed;opacity:.45}
@media(max-width:900px){.registry>article{grid-template-columns:1fr}.matches{grid-template-columns:1fr}.participants>div{grid-template-columns:1fr 1fr}.participants input,.participants em,.participants code,.participants button{grid-column:1/-1}.pending article{grid-template-columns:1fr}.migration{align-items:flex-start;flex-direction:column}.migration>div{margin:0}.time-control{grid-template-columns:1fr 1fr!important}}@media(max-width:700px){.tournament-page{width:auto;padding:20px 12px 50px}.page-head{align-items:flex-start}.tabs{grid-template-columns:1fr 1fr}.form-grid{grid-template-columns:1fr}.wide{grid-column:auto}.registry dl{grid-template-columns:1fr 1fr}.detail-actions,.round-controls{flex-direction:column}.detail-actions button{width:100%}.time-control{grid-template-columns:1fr!important}}
.detail-actions select{padding:9px;border:1px solid #4b483d;background:#080a0a;color:#fff}
.time-control{display:grid!important;grid-template-columns:repeat(5,minmax(0,1fr));align-items:end}.time-control label{min-width:0}.staff-editor select{min-height:40px;padding:8px;border:1px solid #4b483d;background:#080a0a;color:#fff}.participants .danger{border-color:#8e343d;background:#321319;color:#f3b3ba}
.scroll-hint{margin:0 18px 6px;color:#d5b55d!important;font-size:12px!important}.bracket{max-width:calc(100% - 36px);overscroll-behavior-inline:contain;scrollbar-gutter:stable}.bracket:focus-visible{outline:2px solid #d5b55d;outline-offset:2px}
@media(max-width:520px){.tournament-page{padding:14px 10px 34px}.page-head{gap:8px;padding-bottom:12px}.page-head small,.create-panel small,.registry small,.detail small{font-size:10px;letter-spacing:.13em}.page-head h1{margin:3px 0;font-size:24px}.page-head p,.create-panel p,.migration p,.pending p,.registry p,.migration-preview,.registry dt,.registry dd,.form-grid label,.form-grid fieldset span,.summary span,.chips span,.detail>p,.rules,.participants span,.participants em,.standings>div,.bracket article,.matches article>header span,.matches p,.matches li{font-size:12px}.page-head button,.create-action{min-height:44px;padding:8px 11px;font-size:12px}.migration{gap:7px;margin-top:10px;padding:10px}.migration button{min-height:44px;padding:6px 8px;font-size:12px}.tabs{margin-top:10px}.tabs button{min-height:44px;padding:8px;font-size:12px}.registry,.create-panel{margin-top:10px}.registry>input{min-height:44px;width:calc(100% - 20px);margin:10px;padding:8px;font-size:12px}.registry>article{gap:10px;padding:11px}.registry h2{margin:2px 0;font-size:16px}.registry dl{gap:5px}.actions{flex-wrap:wrap}.actions select,.participants select{min-height:44px;padding:6px;font-size:12px}.actions button,.detail button,.round-controls button,.staff-editor button,.pending button,.detail-actions select{min-height:44px;padding:6px 8px;font-size:12px}.create-panel{padding:14px}.create-panel>header{padding-bottom:10px}.form-grid{gap:9px;margin-top:12px}.form-grid input,.form-grid select,.form-grid textarea,.participants input,.matches textarea,.round-controls input,.staff-editor input,.pending input,.reference input{min-height:44px;margin-top:5px;padding:8px;font-size:12px}.form-grid fieldset{gap:5px;padding:5px}.form-grid fieldset button{min-height:44px;padding:6px;font-size:12px}.create-action{min-height:44px;margin-top:13px}.mask{padding:8px}.detail{width:calc(100vw - 16px);max-height:calc(100vh - 16px)}.detail>header{padding:11px}.detail h2{font-size:18px}.summary,.chips{gap:5px;padding:9px 11px}.summary span,.chips span{padding:4px 6px}.detail>p,.detail>h3,.rules,.participants,.round-controls,.matches,.staff-editor,.pending,.standing-snapshot,.bracket{margin-right:11px;margin-left:11px}.detail>p{margin-top:11px;margin-bottom:11px}.detail>h3{margin-top:15px;font-size:15px}.rules{gap:7px;padding:8px}.staff-editor{gap:5px;padding:8px}.staff-editor input{min-height:44px}.pending{margin-top:11px;padding:9px}.participants{gap:5px}.participants>div{gap:6px;padding:7px}.standing-snapshot summary{padding:7px;font-size:12px}.standings>div{gap:5px;padding:7px}.bracket{gap:7px}.bracket>section{min-width:190px;padding:8px}.bracket article{gap:4px;margin-top:6px;padding:6px}.round-controls{gap:5px;margin-bottom:7px}.matches{gap:6px}.matches>article{padding:8px}.matches article>header{gap:5px}.matches article>div{gap:5px;margin-top:7px}.matches textarea{min-height:46px}.matches footer{gap:4px;margin-top:6px}.detail-actions{gap:6px;margin-top:14px;padding:10px 11px}.site-toast{top:auto;right:auto;bottom:max(12px,env(safe-area-inset-bottom,0px));left:50%;max-width:calc(100vw - 24px);padding:10px 12px;font-size:12px;transform:translateX(-50%)}}
.deck-picker{display:grid;grid-column:3/5;min-width:0;gap:6px}.deck-picker form,.deck-pages{display:flex;min-width:0;align-items:center;gap:6px}.deck-picker input,.deck-picker select{box-sizing:border-box;min-width:0;width:100%;margin:0;padding:9px;border:1px solid #4b483d;background:#080a0a;color:#fff}.deck-picker form input{flex:1}.deck-picker form button,.deck-pages button{flex:0 0 auto}.deck-pages{justify-content:space-between}.deck-pages span{min-width:0;color:#aaa;text-align:center;overflow-wrap:anywhere}.deck-picker .deck-error{color:#f3b3ba}@media(max-width:900px){.deck-picker{grid-column:1/-1}}@media(max-width:390px){.deck-picker form,.deck-pages{display:grid;grid-template-columns:1fr}.deck-pages span{order:-1}.deck-picker form button,.deck-pages button{width:100%}}
</style>
