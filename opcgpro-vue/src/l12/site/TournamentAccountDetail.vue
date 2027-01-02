<script setup lang="ts">
import TournamentReview from './TournamentReview.vue'
import TournamentSeatClock from './TournamentSeatClock.vue'
import { masterBackdrop } from '@/l12/masterBackdrop'
import { eventScene, localTime } from './tournamentReview'
import { useDirectorAccess } from "../directorAccess"
import { canStageMatch, canStartRelay, startDirectorTournament } from '../game/directorTournament'
const { canDirect, mayDirect, screenHint, wide: directorWide } = useDirectorAccess()
import TournamentReplays from './TournamentReplays.vue'
import TournamentSchedulePanel from './TournamentSchedulePanel.vue'
import TournamentPairingRules from './TournamentPairingRules.vue'
import TournamentProgressPanel from './TournamentProgressPanel.vue'
import TournamentRankingRules from './TournamentRankingRules.vue'
import TournamentRankingDetails from './TournamentRankingDetails.vue'
import TournamentResults from './TournamentResults.vue'
import TournamentReport from './TournamentReport.vue'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { loadDeckCatalog, type DeckCard, type PrivateDeckSummary, type SavedL12Deck } from '@/l12/decks'
import { connect, enterTournamentMatch, l12State, spectateTournamentMatch } from '@/l12/net'
import { hasPermission, platformState, tournamentApi, type Tournament, type TournamentMatch, type TournamentParticipant } from '@/l12/platform'
import { defaultSupplementMinutes, validSupplementMinutes, supplementDelay, tournamentEntry } from '@/l12/tournamentSupplement'
import { createVisibleResourceRead } from '../visibleResourceRead'
import { landscapeTeleportTarget } from '../mobileViewport'
import { tournamentDeckVisibilityText, tournamentDisasterModeText, tournamentMatchStatusText, tournamentPhaseText, tournamentResultText, tournamentRoundStatusText, tournamentStatusText } from '@/l12/tournamentLabels'
import { tournamentTimeControlLabel } from '@/l12/tournamentTime'
import { canManageParticipantRemovalWithoutSelfRuling, tournamentSelfRulingMessage } from '@/l12/tournamentRulingPolicy'
import TournamentJudgeDesk from './TournamentJudgeDesk.vue'
import TournamentManagementPanel from './TournamentManagementPanel.vue'
import TournamentDisasterSummary from './TournamentDisasterSummary.vue'
import SavedDeckSelector from '@/l12/SavedDeckSelector.vue'
import RulesCardSummary from './RulesCardSummary.vue'
import TournamentParticipantCounts from './TournamentParticipantCounts.vue'
import TournamentPlanSummary from './TournamentPlanSummary.vue'
import { updatePlanHistory, type PlanHistory } from '@/l12/tournamentPlan'
import TournamentAnnouncement from './TournamentAnnouncement.vue'
import TournamentReputationPanel from './TournamentReputationPanel.vue'

type Tab = 'replays'|'overview'|'schedule'|'standings'|'participants'|'rules'|'judge'|'manage'
const route = useRoute(); const router = useRouter(); const tournament = ref<Tournament | null>(null)
const planHistory = ref<PlanHistory>()
watch(tournament, value => {
  if (value) planHistory.value = updatePlanHistory(value, planHistory.value)
}, { flush: 'sync' })
watch([() => route.fullPath, () => platformState.token, () => platformState.account?.id, () => platformState.account?.permissionVersion],
  () => { planHistory.value = undefined }, { flush: 'sync' })
const tab = ref<Tab>(route.query?.replays === '1' ? 'replays' : route.query?.report === '1' ? 'standings' : 'overview'); const loading = ref(true); const busy = ref(false); const notice = ref('')
const readModelCurrent = ref(false)
const readModelOwner = ref(0)
const deckSelectorHost = ref<HTMLElement | null>(null)
const deckId = ref(''); const dropArmed = ref(false)
const catalog = ref<DeckCard[]>([]); const deckLoading = ref(false); const deckError = ref('')
const deckSelectorOpen = ref(false)
const selectedDeckMetadata = ref<PrivateDeckSummary | null>(null)
const selectedDeck = computed(() => selectedDeckMetadata.value?.id === deckId.value ? selectedDeckMetadata.value : null)
const participantReasons = reactive<Record<string,string>>({}); const matchReasons = reactive<Record<string,string>>({})
const accountId = computed(() => platformState.account?.id || '')
const me = computed(() => tournament.value?.participants.find(item => item.accountId === accountId.value))
const activeRegistration = computed(() => Boolean(me.value && !me.value.removed && !me.value.dropped))
const canPreCheckIn = computed(() => !!tournament.value && tournamentEntry(tournament.value).ready
  && activeRegistration.value && !me.value?.waitlisted && !me.value?.deck && !me.value?.tournamentCheckedInAt)
const canSelectDeck = computed(() => canPreCheckIn.value || (!!tournament.value && tournamentEntry(tournament.value).canJoin))
watch(canSelectDeck, active => {
  if (!active) { deckSelectorOpen.value = false; deckId.value = ''; selectedDeckMetadata.value = null; dropArmed.value = false }
}, { flush: 'sync' })
watch(activeRegistration, () => { dropArmed.value = false }, { flush: 'sync' })
// 赛前调整（用户 2026-11-26）：主办者在开赛前可改人数上限与瑞士轮数，并可采纳建议值。
const scheduleDraft = reactive({ maxPlayers: 0, swissRounds: 1, supplementMinutes: 0 })
const scheduleReason = ref('')
const scheduleNotice = ref('')
const scheduleBusy = ref(false)
const scheduleSuggestion = ref<Awaited<ReturnType<typeof tournamentApi.scheduleSuggestion>> | null>(null)
let suggestionEpoch = 0
const canEditSchedule = computed(() => {
  const value = tournament.value
  return !!value && (value.organizerAccountId === accountId.value || hasPermission('tournaments.manage'))
    && value.status === 'registration' && (value.rounds?.length ?? 0) === 0
    && value.supplement?.state !== 'open' && !(value.supplement?.state === 'closed' && value.format === 'single')
})
async function loadScheduleSuggestion() {
  const epoch = ++suggestionEpoch, actor = actorEpoch
  scheduleSuggestion.value = null
  const value = tournament.value
  if (!value || !canEditSchedule.value) return
  scheduleDraft.supplementMinutes = value.supplement?.minutes ?? defaultSupplementMinutes(value.operationMode)
  scheduleDraft.maxPlayers = value.maxPlayers
  scheduleDraft.swissRounds = value.swissRounds ?? 1
  if (value.format !== 'swiss' && value.format !== 'swiss-cut') return
  try {
    const suggestion = await tournamentApi.scheduleSuggestion(value.id)
    if (epoch === suggestionEpoch && actor === actorEpoch && tournament.value?.id === value.id
      && suggestion.tournamentVersion === tournament.value.version) scheduleSuggestion.value = suggestion
  } catch { /* A failed read must never restore an obsolete suggestion. */ }
}
async function saveSchedule() {
  const value = tournament.value
  if (!value || !canEditSchedule.value || scheduleBusy.value) return
  const ready = tournamentEntry(value).ready
  if (value.supplement?.state === 'open' || (!ready && value.format === 'single')) return
  if (ready && !validSupplementMinutes(scheduleDraft.supplementMinutes, value.operationMode)) {
    scheduleNotice.value = '请检查补录时长，最多 60 分钟，自动赛事至少 1 分钟'
    return
  }
  if (!scheduleReason.value.trim()) { scheduleNotice.value = '调整理由必填'; return }
  scheduleBusy.value = true; scheduleNotice.value = ''
  try {
    await tournamentApi.setSchedule(value.id, value.version, ready ? scheduleDraft.maxPlayers || null : null,
      value.format === 'single' ? null : (scheduleDraft.swissRounds || null), scheduleReason.value.trim(),
      ready ? scheduleDraft.supplementMinutes : undefined)
    scheduleNotice.value = '赛前调整已保存'
    scheduleReason.value = ''
    await load()
  } catch (error) { scheduleNotice.value = error instanceof Error ? error.message : '赛前调整保存失败' }
  finally { scheduleBusy.value = false }
}
watch([() => tournament.value?.id, () => tournament.value?.version, canEditSchedule], () => { void loadScheduleSuggestion() }, { flush: 'sync' })
const canOrganize = computed(() => !!tournament.value && (tournament.value.organizerAccountId === accountId.value || hasPermission('tournaments.manage')))
const canJudge = computed(() => !!tournament.value && (canOrganize.value || tournament.value.referees.some(item => item.accountId === accountId.value) || hasPermission('tournaments.rulings.write')))
const canViewManage = computed(() => canOrganize.value || tournament.value?.pendingOrganizerTransfer?.toAccountId === accountId.value)
const rounds = computed(() => tournament.value?.rounds || [])
const ownRecordings = computed(() => rounds.value.flatMap(round => round.matches.flatMap(match =>
  accountId.value && match.status === 'completed' && match.recordedMatchId &&
    [match.playerAAccountId, match.playerBAccountId].includes(accountId.value)
    ? [{ id: match.recordedMatchId, round: round.number, table: match.table }] : [])))
const standings = computed(() => tournament.value?.finalSwissStandings.length
  ? tournament.value.finalSwissStandings
  : [...rounds.value].reverse().find(round => round.stage === 'swiss' && round.status === 'completed' && round.standings.length)?.standings || [])
const hasResults = computed(() => tournament.value?.participants.some(p => p.finish))
const hasSwissStandings = computed(() => tournament.value?.format === 'swiss' || tournament.value?.format === 'swiss-cut')

let disposed = false
let actorEpoch = 0
let tournamentLoadEpoch = 0
let pendingNotice = true
let readStartedAt = 0
async function load() {
  const requestEpoch = ++tournamentLoadEpoch, account = platformState.account?.id, token = platformState.token
  const path = route.fullPath, code = String(route.params.code), actor = actorEpoch
  const current = () => !disposed && requestEpoch === tournamentLoadEpoch && actor === actorEpoch
    && account === platformState.account?.id && token === platformState.token && path === route.fullPath
  loading.value = true
  try {
    const started = performance.now()
    const value = await tournamentApi.getByCode(code)
    if (!current()) return
    readStartedAt = started
    const locate = route.query?.notice && (!readModelCurrent.value || !tournament.value || pendingNotice)
    tournament.value = value; readModelCurrent.value = true;
    if (locate) {
      pendingNotice = false
      tab.value = 'overview'
      const kind = route.query?.notice
      void Promise.resolve().then(() => {
        if (!current() || typeof document.querySelector !== 'function') return
        const selector = kind === 'announcement' ? '.tournament-announcement' :
          kind === 'postpone' ? '.plan-summary' : kind === 'cancel' ? '.alert' : '.next'
        const target = document.querySelector<HTMLElement>('.tournament-read-model ' + selector) || noticeTarget.value
        if (target) { target.tabIndex = -1; target.focus?.({ preventScroll: true }); target.scrollIntoView?.({ block: 'center' }) }
      })
    }
    document.title = `${value.name} · 赛事中心`
  } catch (error) { if (current()) { planHistory.value = undefined; notice.value = error instanceof Error ? error.message : '赛事不存在' } }
  finally { if (current()) loading.value = false }
}
function setAward(publish: boolean) {
  if (publish && !window.confirm('公开本场锁定的主宰、主牌、士气及试炼？任何人都能复制，撤回后无法收回已复制的内容。')) return
  void mutate(item => tournamentApi.award(item.id, item.version, publish), publish ? '已授权公开本场获奖牌库' : '已撤回获奖牌库')
}
async function mutate(work: (item: Tournament) => Promise<Tournament>, success: string, extraCurrent: () => boolean = () => true) {
  if (!readModelCurrent.value || !tournament.value || busy.value) return
  const readEpoch = tournamentLoadEpoch
  const item = tournament.value, account = platformState.account?.id, token = platformState.token, path = route.fullPath, actor = actorEpoch
  const current = () => !disposed && account === platformState.account?.id && token === platformState.token
    && path === route.fullPath && actor === actorEpoch && tournament.value?.id === item.id && extraCurrent()
  busy.value = true
  try {
    const result = await work(item)
    if (!current()) return
    if (readModelCurrent.value && readEpoch === tournamentLoadEpoch) {
      tournament.value = result
      // Command receipts omit derived results. Reload through the same permission-scoped detail view.
      if (result.status === 'running' || result.status === 'completed' || item.pairingPolicy || item.supplement) visibleTournamentRead.request()
    } else visibleTournamentRead.request()
    notice.value = success
  } catch (error) { if (current()) {
      notice.value = error instanceof Error ? error.message : '操作失败'
      if (item.status === 'running' || item.status === 'completed' || item.supplement?.state === 'open') visibleTournamentRead.request()
    } }
  finally { if (actor === actorEpoch) busy.value = false }
}
function register() {
  if (!tournament.value || me.value || !tournamentEntry(tournament.value).canRegister) return
  void mutate(item => tournamentApi.register(item.id, item.version), '报名成功；牌组将在赛前签到时锁定')
}
function withdrawAfterRound() {
  if (!readModelCurrent.value || tournament.value?.progress?.withdrawalCost == null || busy.value) return
  void mutate(item => tournamentApi.drop(item.id, item.version), '已退出后续轮次，已完成的赛果保留')
}
function drop() { if (!activeRegistration.value) { notice.value = '当前没有可退出的有效报名'; return }; if (!dropArmed.value) { dropArmed.value = true; notice.value = '再次点击确认退出赛事'; return } void mutate(item => tournamentApi.drop(item.id, item.version), '已退出赛事') }
function preCheckIn() { if (!canPreCheckIn.value) { notice.value = '当前报名状态不能签到'; return }; const deck = selectedDeck.value; if (!deck?.id) { notice.value = '请先从我的牌库选择'; return }; void mutate(item => tournamentApi.preCheckIn(item.id, item.version, deck.name, '', deck.id), '牌库快照已锁定，赛前签到完成', () => activeRegistration.value && deckId.value === deck.id) }
function joinSupplement() {
  const deck = selectedDeck.value
  if (!entry.value?.canJoin || !deck?.id) return
  void mutate(item => tournamentApi.joinSupplement(item.id, item.version, deck.id, deck.name, ''),
    '补录成功，已签到并锁定牌库', () => deckId.value === deck.id)
}
function remove(person: TournamentParticipant, ban: boolean) { const reason = participantReasons[person.accountId]?.trim(); if (!reason) { notice.value = '请先填写移出或限制理由'; return } void mutate(item => {
  if (!canManageParticipantRemovalWithoutSelfRuling(item, accountId.value, person.accountId)) throw new Error(tournamentSelfRulingMessage)
  return tournamentApi.removeParticipant(item.id, item.version, person.accountId, ban, reason)
}, ban ? '玩家已移出并禁止再次报名' : '玩家已移出') }
function unban(person: TournamentParticipant) { const reason = participantReasons[person.accountId]?.trim(); if (!reason) { notice.value = '请先填写解除禁报名理由'; return } void mutate(item => tournamentApi.setRegistrationBan(item.id, item.version, person.accountId, false, reason), '已解除禁报名') }
function nextRound() { void mutate(item => tournamentApi.nextRound(item.id, item.version, '上一轮赛果已复核'), '下一轮配对已生成') }
function startRound(number: number) { void mutate(item => tournamentApi.startRound(item.id, number, item.version, '本轮签到状态已确认'), `第 ${number} 轮已开始`) }
function pauseRound(number: number, paused: boolean) { void mutate(item => tournamentApi.pauseRound(item.id, number, item.version, !paused, '工作人员控制整轮状态'), !paused ? '本轮已暂停' : '本轮已恢复') }
function pauseMatch(match: TournamentMatch) { const reason = matchReasons[match.id]?.trim(); if (!reason) { notice.value = '请先填写暂停或恢复本桌的理由'; return } void mutate(item => tournamentApi.pauseMatch(item.id, match.id, item.version, !match.paused, reason), match.paused ? '本桌已恢复' : '本桌已暂停') }
function roundCheckIn(roundNumber: number, ready: boolean) { if (!activeRegistration.value) { notice.value = '当前报名状态不能签到'; return }; void mutate(item => tournamentApi.checkIn(item.id, roundNumber, item.version, undefined, ready), ready ? '本轮到场已确认' : '已取消本轮到场状态') }
async function room(match: TournamentMatch, spectate: boolean, director = false) {
  if (!readModelCurrent.value || !tournament.value) return
  const readEpoch = tournamentLoadEpoch
  const item = tournament.value, account = platformState.account?.id, token = platformState.token, path = route.fullPath, actor = actorEpoch
  const current = () => !disposed && actor === actorEpoch && account === platformState.account?.id
    && token === platformState.token && path === route.fullPath && tournament.value?.id === item.id
    && readModelCurrent.value && readEpoch === tournamentLoadEpoch
  try {
    await connect(); if (!current()) return
    if (director && !canDirect(item, match)) return
    spectate ? spectateTournamentMatch(item.id, match.id, director) : enterTournamentMatch(item.id, match.id)
    await new Promise<void>((resolve, reject) => { const started = Date.now(); const check = () => {
      if (!current()) return reject(new Error('页面已切换'))
      if (l12State.game?.tournamentMatchId === match.id || l12State.room?.roomCode === match.roomCode) return resolve()
      if (l12State.notice) return reject(new Error(l12State.notice))
      if (Date.now() - started > 8_000) return reject(new Error('进入赛事房间超时，请留在本页重试'))
      window.setTimeout(check, 80)
    }; check() })
    if (current()) await router.push('/game')
  } catch (error) { if (current()) notice.value = error instanceof Error ? error.message : '无法进入房间' }
}
async function copyLink() { const actor = actorEpoch, path = route.fullPath; await navigator.clipboard.writeText(location.href); if (!disposed && actor === actorEpoch && path === route.fullPath) notice.value = '稳定赛事链接已复制' }
async function exportCsv() { if (!readModelCurrent.value || !tournament.value) return; const item = tournament.value, actor = actorEpoch, path = route.fullPath, readEpoch = tournamentLoadEpoch; try { const blob = await tournamentApi.exportCsv(item.id); if (!readModelCurrent.value || readEpoch !== tournamentLoadEpoch || disposed || actor !== actorEpoch || path !== route.fullPath || tournament.value?.id !== item.id) return; const link = document.createElement('a'); link.href = URL.createObjectURL(blob); link.download = `tournament-${item.code}.csv`; link.click(); URL.revokeObjectURL(link.href) } catch (error) { if (!disposed && actor === actorEpoch && path === route.fullPath) notice.value = error instanceof Error ? error.message : '导出失败' } }
let catalogDemand = true
function invalidateTournamentRead() { ++tournamentLoadEpoch; readModelCurrent.value = false; loading.value = true; document.title = '赛事中心 · 十二军团' }
const visibleTournamentRead = createVisibleResourceRead({
  visible: () => document.visibilityState === 'visible', invalidate: invalidateTournamentRead,
  load: async () => {
    const readCatalog = catalogDemand; catalogDemand = false
    await Promise.all([load(), readCatalog && platformState.account?.id && platformState.token ? loadCatalog() : Promise.resolve()])
  },
})
const myDesk = computed(() => {
  const t = tournament.value, participant = me.value, round = rounds.value.at(-1)
  if (!readModelCurrent.value || !activeRegistration.value || participant?.waitlisted || participant?.eliminated
    || t?.status !== 'running' || !round || !['checkin', 'running'].includes(round.status)) return
  const match = round.matches.find(m => m.playerAAccountId === accountId.value || m.playerBAccountId === accountId.value)
  if (!match?.playerBAccountId || match.status === 'completed') return
  const sideA = match.playerAAccountId === accountId.value
  return { match, round, paused: round.paused || match.paused, ready: sideA ? match.readyA : match.readyB,
    otherReady: sideA ? match.readyB : match.readyA }
})
const liveRound = computed(() => tournament.value?.status === 'running' ? rounds.value.at(-1) : undefined)
const watchable = computed(() => liveRound.value?.matches.filter(m => m.status === 'running' && m.canSpectate) ?? [])
const currentSeat = computed(() => rounds.value.at(-1)?.matches.find(m =>
  m.playerAAccountId === accountId.value || m.playerBAccountId === accountId.value))
const noticeTarget = ref<HTMLElement>()
const remaining = ref(0)
const countdown = computed(() => [Math.floor(remaining.value / 60), remaining.value % 60]
  .map(part => String(part).padStart(2, '0')).join(':'))
watch(myDesk, (seat, _, cleanup) => {
  remaining.value = 0
  if (!seat || seat.paused || seat.round.status !== 'running' || seat.match.status !== 'waiting') return
  const delta = Date.parse(seat.match.graceDeadline || '') - Date.parse(tournament.value?.serverTime || '')
  if (!(delta > 0)) return
  // Anchor the server's remaining interval to monotonic time, including time since this read began.
  const end = readStartedAt + delta
  let timer: number | undefined
  function tick() {
    const left = end - performance.now()
    remaining.value = Math.max(0, Math.ceil(left / 1000))
    if (left > 0) timer = window.setTimeout(tick, left % 1000 || 1000)
    else visibleTournamentRead.request()
  }
  if (end > performance.now()) tick()
  cleanup(() => window.clearTimeout(timer))
})
const canSign = computed(() => {
  const seat = myDesk.value
  return seat && !seat.paused && !seat.ready && seat.match.status === 'waiting'
    && (seat.round.status === 'checkin' || remaining.value > 0)
})
const entry = computed(() => tournament.value && tournamentEntry(tournament.value))
const beforeOpening = computed(() => {
  const at = tournament.value?.registrationOpensAt
  return entry.value?.ready && !entry.value.canRegister && !!at && Date.parse(at) > Date.now()
})
let registrationBoundaryTimer: number | undefined
watch(tournament, value => {
  window.clearTimeout(registrationBoundaryTimer)
  if (!value || value.status !== 'registration') return
  const delay = supplementDelay(value.supplement)
  if (delay !== undefined && delay > 0) {
    registrationBoundaryTimer = window.setTimeout(() => visibleTournamentRead.request(), delay + 50)
    return
  }
  const now = Date.now()
  const next = [value.registrationOpensAt, value.registrationClosesAt]
    .filter((time): time is string => !!time)
    .map(time => new Date(time).getTime())
    .filter(time => Number.isFinite(time) && time > now)
    .sort((a, b) => a - b)[0]
  if (next !== undefined) registrationBoundaryTimer = window.setTimeout(() => visibleTournamentRead.request(), Math.min(next - now + 100, 2_147_000_000))
} )
const onResource = () => { visibleTournamentRead.request() }; const onVisibility = () => { visibleTournamentRead.request() }
let deckLoadEpoch = 0
async function loadCatalog() {
  const epoch = ++deckLoadEpoch, account = platformState.account?.id, token = platformState.token, path = route.fullPath
  const current = () => !disposed && epoch === deckLoadEpoch && account === platformState.account?.id
    && token === platformState.token && path === route.fullPath
  deckLoading.value = true; deckError.value = ''
  try {
    const cards = await loadDeckCatalog()
    if (current()) catalog.value = cards
  } catch (error) {
    if (current()) deckError.value = error instanceof Error ? error.message : '卡牌图鉴暂不可读取'
  } finally { if (current()) deckLoading.value = false }
}
function confirmDeckSelection(deck: PrivateDeckSummary | SavedL12Deck) {
  if (!readModelCurrent.value) return
  if (!canSelectDeck.value) { deckSelectorOpen.value = false; notice.value = '当前报名状态不能选择参赛牌库'; return }
  if (!('counts' in deck)) { deckSelectorOpen.value = false; notice.value = '登录状态已变化，请重新登录后选择牌库'; return }
  selectedDeckMetadata.value = deck; deckId.value = deck.id; deckSelectorOpen.value = false; deckError.value = ''
}
watch(() => JSON.stringify([platformState.account?.id, platformState.token, route.fullPath]), () => {
  pendingNotice = true
  actorEpoch++; tournamentLoadEpoch++; loading.value = false; busy.value = false
  deckLoadEpoch++
  catalog.value = []; deckId.value = ''; selectedDeckMetadata.value = null; deckError.value = ''; deckLoading.value = false; deckSelectorOpen.value = false
  readModelOwner.value++; catalogDemand = true
  visibleTournamentRead.request()
}, { flush: 'sync' })
watch(() => JSON.stringify([platformState.account?.role, platformState.account?.permissionVersion,
  platformState.account?.permissions ?? []]), () => visibleTournamentRead.request(), { flush: 'sync' })
onMounted(() => {
  window.addEventListener('l12-resource-tournaments', onResource)
  window.addEventListener('online', onResource)
  document.addEventListener('visibilitychange', onVisibility)
  visibleTournamentRead.request()
})
onBeforeUnmount(() => { visibleTournamentRead.dispose(); window.clearTimeout(registrationBoundaryTimer); disposed = true; actorEpoch++; tournamentLoadEpoch++; deckLoadEpoch++; window.removeEventListener('l12-resource-tournaments', onResource); window.removeEventListener('online', onResource); document.removeEventListener('visibilitychange', onVisibility) })
</script>

<template>
  <main class="detail-page" data-events :data-tab="tab" :data-scene="tournament && eventScene(tournament.code)">
    <div class="event-heading">
      <button class="back" @click="router.push('/battle/tournaments')">← 返回赛事中心</button>
      <div><small>{{ tab === 'manage' ? 'ORGANIZER' : tab === 'judge' ? 'JUDGE DESK' : 'TOURNAMENT' }}</small>
        <strong>{{ tab === 'manage' ? '主办管理' : tab === 'judge' ? '裁判台' : '赛事详情' }}</strong></div>
    </div>
    <p v-if="loading" class="state-panel" role="status">正在加载赛事…</p><p v-else-if="!tournament || !readModelCurrent" class="notice" role="alert">{{ notice }}</p>
    <div v-if="tournament" v-show="readModelCurrent" :key="readModelOwner" :inert="!readModelCurrent" class="tournament-read-model">
      <header ref="noticeTarget" class="detail-page-head"><div><span class="eyebrow"><small>{{ tournament.code }}</small><i>{{ tournamentStatusText(tournament.status) }}</i><i v-if="tournament.phase !== tournament.status">{{ tournament.status === 'registration' && !entry?.ready ? entry?.title : tournamentPhaseText(tournament.phase) }}</i></span><h1>{{ tournament.name }}</h1><div class="event-owner">主办者　{{ tournament.organizerName }}</div><p>{{ tournament.description || '暂无赛事简介' }}</p></div><div class="header-actions"><button @click="copyLink">复制链接</button><button @click="exportCsv">导出 CSV</button></div></header>
      <section v-if="tab === 'overview'" class="event-brief">
        <p><small>计划开赛</small><b>{{ localTime(tournament.startAt) }}</b></p>
        <p><small>参赛人数</small><TournamentParticipantCounts :settled="tournament.status === 'registration' && !entry?.ready" :counts="tournament.counts" :max-players="tournament.maxPlayers"/></p>
        <p><small>赛事阶段</small><b>{{ tournament.status === 'registration' && !entry?.ready ? entry?.title : tournamentPhaseText(tournament.phase) }}</b></p>
        <p><small>运行方式</small><b>{{ tournament.operationMode === 'automated' ? '自动运行' : '人工管理' }}</b></p>
      </section>
      <TournamentReview v-if="readModelCurrent && tab === 'overview' && tournament.status === 'completed' && tournament.registrationVisibility === 'public' && tournament.visibility === 'public'"
        :code="tournament.code" :version="tournament.version" authenticated />
      <aside v-if="tab === 'overview' && liveRound && (!me || me.eliminated || me.dropped || me.waitlisted)" class="next live-tables">
        <b>第 {{ liveRound.number }} 轮 · {{ liveRound.paused ? '已暂停' : tournamentRoundStatusText(liveRound.status) }}</b>
        <span v-if="!watchable.length">暂无可观战桌次</span>
        <button v-for="m in watchable" :key="m.id" :disabled="busy" @click="room(m,true)">观战 · 第 {{ m.table }} 桌　{{ m.playerAName }} 对 {{ m.playerBName }}{{ m.paused ? ' · 已暂停' : '' }}</button>
      </aside>
      <aside v-if="tournament.status === 'canceled'" class="alert" role="alert"><b>赛事已取消</b><span>{{ tournament.cancellationReason || '请联系主办者了解详情' }}</span></aside>
      <aside v-else-if="me && !(tab === 'overview' && (canPreCheckIn || (entry?.canJoin && !me.deck)))" class="next"><b class="next-label">你的下一步</b><span v-if="entry?.canJoin">可申请补录。{{ me.waitlisted && me.deck ? '请在下方选择原锁定牌库「' + me.deck.name + '」。' : '请从「我的牌库」选择，补录成功后锁定。' }}</span><span v-else-if="me.removed">已被移出赛事，不能签到或选择参赛牌库。</span><span v-else-if="me.dropped">已退出赛事，本次报名不再参与签到。{{ entry?.available ? '不能参加补录。' : '' }}</span><span v-else-if="me.waitlisted">历史候补记录，无正式席位。{{ entry?.ready ? '如开放补录，请主动申请。' : '' }}</span><span v-else-if="tournament.status === 'registration' && !entry?.ready && !me.deck && !me.tournamentCheckedInAt">赛前签到已结束，本次未签到，不能参加补录。</span><span v-else-if="tournament.status === 'registration' && !me.deck && !me.tournamentCheckedInAt">开赛前请完成签到并锁定牌组。</span><span v-else-if="tournament.status === 'registration'">赛前签到已完成，请等待主办者开赛。</span><span v-else-if="myDesk" class="arrival">
        <b>第 {{ myDesk.round.number }} 轮 · 第 {{ myDesk.match.table }} 桌</b>
        <strong>对手　{{ myDesk.match.playerAAccountId === accountId ? myDesk.match.playerBName : myDesk.match.playerAName }}</strong>
        <TournamentSeatClock v-if="myDesk.match.status === 'running'" :match="myDesk.match" :now="tournament.serverTime" :started="readStartedAt" :paused="myDesk.paused"/>
        <span>我方{{ myDesk.ready ? '已签到' : '未签到' }} · 对手{{ myDesk.otherReady ? '已签到' : '未签到' }}</span>
        <span v-if="myDesk.paused">{{ myDesk.round.paused ? '本轮已暂停' : '裁判已暂停本桌' }}，请等待恢复。</span>
        <template v-else-if="myDesk.match.status === 'waiting'">
          <template v-if="myDesk.round.status === 'running'">
            <span v-if="remaining" class="entry-deadline">补签截止 {{ new Date(myDesk.match.graceDeadline!).toLocaleTimeString('zh-CN', { hour12: false }) }} · 剩余 {{ countdown }}</span>
            <span v-else>{{ tournament.serverTime && myDesk.match.graceDeadline ? '补签已截止，请等待赛务处理。' : '等待同步本桌状态。' }}</span>
          </template>
          <span v-if="myDesk.ready && (remaining || myDesk.round.status === 'checkin')">{{ myDesk.otherReady ? '双方已签到，请等待开桌。' : '等待对手签到。' }}</span>
          <button v-if="canSign && tab !== 'schedule'" class="primary" :disabled="busy" @click="roundCheckIn(myDesk.round.number,true)">{{ myDesk.round.status === 'running' ? '补签' : '本轮签到' }}</button>
        </template>
        <button v-else-if="myDesk.match.canEnter && tab !== 'schedule'" class="primary" :disabled="busy" @click="room(myDesk.match,false)">{{ l12State.game?.tournamentMatchId === myDesk.match.id ? '返回对局' : '进入对局' }}</button>
      </span><button v-else-if="canPreCheckIn || entry?.canJoin" class="primary" @click="tab = 'overview'; deckSelectorOpen = true">从我的牌库选择</button>
        <button v-else-if="tournament.status === 'completed' || me.eliminated" class="primary" @click="tab = 'standings'">{{ me.eliminated ? '已淘汰 · 查看成绩' : '赛事结束 · 查看成绩' }}</button>
        <span v-else-if="currentSeat && !currentSeat.playerBAccountId">本轮轮空，无需进桌。</span>
        <span v-else-if="currentSeat?.status === 'completed'">本桌已结束，请等待本轮结果。</span>
        <span v-else>等待最新对阵。</span></aside>
      <TournamentProgressPanel v-if="tournament.progress" :progress="tournament.progress" :version="tournament.version"
        :status="tournament.status" :busy="busy" :standing-round="standings[0]?.roundNumber" :swiss="hasSwissStandings"
        :restricted="tournament.registrationVisibility === 'staff' && !canJudge" :started="readStartedAt"
        @expired="visibleTournamentRead.request()" @withdraw="withdrawAfterRound" />
      <TournamentPairingRules :policy="tournament.pairingPolicy" />
      <nav v-horizontal-scroll-arrows="'赛事详情分区'" class="tabs" aria-label="赛事详情"><button v-for="item in ([['overview','概览'],['schedule','赛程'],...(tournament.status === 'completed' ? [['replays','对局回放']] : []),['standings','排名'],['participants','参赛者'],['rules','规则'],['judge','裁判台'],...(canViewManage ? [['manage','主办管理']] : [])] as [Tab,string][] )" :key="item[0]" :class="{active: tab === item[0]}" :aria-current="tab === item[0] ? 'page' : undefined" @click="tab=item[0]">{{ item[0] === 'standings' && tournament.status === 'completed' && tournament.registrationVisibility === 'public' && tournament.visibility === 'public' ? '排名与战报' : item[1] }}</button></nav>
      <p v-if="notice" class="notice" role="status" aria-live="polite">{{ notice }}</p>
      <p v-if="tab === 'manage' && planHistory?.changes.length" class="notice plan-updates" role="status">
        赛前安排已调整 · {{ planHistory.changes.join(' · ') }}
      </p>
      <TournamentReplays v-if="tab === 'replays' && tournament.status === 'completed'" :tournament="tournament" />
      <section v-else-if="tab === 'overview' || tab === 'replays'" class="panel overview">
        <div v-if="tournament.status === 'registration' && entry && (!entry.ready || !me || activeRegistration)" class="wide personal">
          <header><small>{{ canPreCheckIn ? 'CHECK-IN' : 'REGISTRATION' }}</small><h2>{{ canPreCheckIn ? '赛前签到' : me && entry.ready ? '参赛操作' : beforeOpening ? '报名尚未开始' : entry.title }}</h2>
            <strong v-if="!me && entry.canRegister && tournament.registrationClosesAt" class="entry-deadline">报名截止 {{ localTime(tournament.registrationClosesAt) }}</strong>
            <p>站内赛事 · 开赛 {{ localTime(tournament.startAt) }}{{ tournament.registrationClosesAt && !entry.canRegister ? ' · 截止 ' + localTime(tournament.registrationClosesAt) : '' }}</p>
            <p v-if="beforeOpening">报名将于 {{ localTime(tournament.registrationOpensAt) }} 开放。</p>
            <p v-else-if="!me || !entry.ready">{{ entry.message }}</p>
            <p v-else-if="canPreCheckIn">{{ selectedDeck ? '点击已选牌库可更换。签到时按本场规则校验并锁定。' : '从「我的牌库」选择已保存的牌库，签到时锁定参赛版本。' }}</p>
            <p v-if="tournament.status === 'registration' && activeRegistration && !me?.waitlisted && me?.deck?.name && me.tournamentCheckedInAt">
              已锁定参赛牌库《{{ me.deck.name }}》。修改「我的牌库」不会改变本次参赛牌表。
            </p>
            <p v-if="entry.canJoin">从「我的牌库」选择已保存的牌库，补录成功后立即签到并锁定参赛版本。</p>
            <p v-else-if="entry.available && !me?.tournamentCheckedInAt && !me?.deck">当前账号不可申请补录。</p>
          </header>
          <div class="personal-actions">
            <button v-if="!me && entry.canRegister" class="primary" :disabled="busy" @click="register">报名（暂不提交牌库）</button>
            <template v-if="canSelectDeck">
              <button type="button" :class="{ 'event-deck': selectedDeck }"
                :style="selectedDeck ? { '--art': masterBackdrop(selectedDeck.masterId) } : undefined"
                :disabled="busy || deckLoading" @click="deckSelectorOpen = true">{{ selectedDeck ? `已选：${selectedDeck.name}` : '从我的牌库选择' }}</button>
              <span v-if="deckError" class="deck-error" role="alert">{{ deckError }}
                <button v-if="!catalog.length && !deckLoading" type="button" :disabled="busy" @click="loadCatalog">重试</button>
              </span>
              <button v-if="entry.canJoin" class="primary" :disabled="busy || deckLoading || !selectedDeck?.id" @click="joinSupplement">申请补录并锁定牌库</button>
              <button v-else class="primary" :disabled="busy || deckLoading || !selectedDeck?.id" @click="preCheckIn">签到并锁定牌库</button>
            </template>
            <button v-if="activeRegistration && !entry.canJoin" class="danger" :disabled="busy" @click="drop">{{ dropArmed ? '确认退出赛事' : '退出赛事' }}</button>
          </div>
        </div>
        <TournamentPlanSummary :source="tournament" :changes="planHistory?.changes" />
        <div v-if="tournament.postponements.length" class="wide timeline"><h2>时间变更</h2><p v-for="item in tournament.postponements" :key="item.id"><time>{{ new Date(item.newStartAt).toLocaleString('zh-CN') }}</time><span>{{ item.reason }}</span></p></div>
      </section>
      <section v-else-if="tab === 'schedule'" class="panel schedule"><p v-if="screenHint && rounds.some(round => round.matches.some(match => mayDirect(tournament!, match)))">{{ screenHint }}</p><div v-if="!rounds.length" class="empty-state"><b>赛程尚未生成</b><span>主办者完成开赛检查后，这里会显示轮次与桌次。</span></div><article v-for="round in rounds" :key="round.id" class="round"><header><div><small>ROUND {{ round.number }}</small><h2>第 {{ round.number }} 轮</h2><span>{{ tournamentRoundStatusText(round.status) }}<i v-if="round.paused">整轮已暂停</i></span></div><button v-if="canStartRelay(tournament,round.id,directorWide)" :disabled="busy || !readModelCurrent" @click="startDirectorTournament(tournament)">自动连播</button><div v-if="canJudge" class="round-actions"><button v-if="round.status !== 'running' && round.status !== 'completed'" @click="startRound(round.number)">开始本轮</button><button v-if="round.status === 'running'" @click="pauseRound(round.number, round.paused)">{{ round.paused ? '恢复整轮' : '暂停整轮' }}</button><button v-if="round.status === 'completed' && tournament.status === 'running'" class="primary" @click="nextRound">生成下一轮</button></div></header><div class="match-list"><article v-for="match in round.matches" :key="match.id" class="match"><div class="match-table"><small>TABLE</small><b>第 {{ match.table }} 桌</b></div><div class="match-players"><b>{{ match.playerAName }} <span>对</span> {{ match.playerBName }}</b><span>{{ match.result ? tournamentResultText(match.result) : tournamentMatchStatusText(match.status) }}<em v-if="match.paused">已暂停：{{ match.pauseReason }}</em></span></div><div class="match-actions"><button v-if="canSign && myDesk?.match.id === match.id" class="primary" :disabled="busy" @click="roundCheckIn(round.number,true)">{{ round.status === 'running' ? '补签' : '本轮签到' }}</button><button v-if="match.canEnter && !round.paused && !match.paused" class="primary" @click="room(match,false)">进入对局</button><button v-if="match.canSpectate" @click="room(match,true)">观战</button><button v-if="canDirect(tournament, match)" @click="room(match,true,true)">导播</button><button v-if="canStageMatch(tournament, match, directorWide)" :disabled="busy || !readModelCurrent" @click="startDirectorTournament(tournament, match)">{{ match.status === "waiting" ? "提前备播" : "赛事连播" }}</button><template v-if="canJudge && match.status === 'running'"><input v-model.trim="matchReasons[match.id]" aria-label="暂停或恢复理由" placeholder="暂停或恢复理由"><button @click="pauseMatch(match)">{{ match.paused ? '恢复本桌' : '暂停本桌' }}</button></template></div></article></div></article></section>
      <section v-else-if="tab === 'standings'" class="panel standings"><div class="section-title"><small>STANDINGS</small><h2>赛事排名</h2></div>
        <button v-if="me?.awardConsent != null" type="button" :disabled="busy || !readModelCurrent" @click="setAward(!me.awardConsent)">
          {{ me.awardConsent ? '撤回我的获奖牌库' : '授权公开我的获奖牌库' }}
        </button>
        <TournamentReport v-if="tournament.status === 'completed' && tournament.visibility === 'public' && tournament.registrationVisibility === 'public'"
          :code="tournament.code" :version="tournament.version" />
        <details v-if="tournament.status === 'completed' && ownRecordings.length">
          <summary>我的赛事回放 · 仅本人</summary>
          <p v-for="record in ownRecordings" :key="record.id">
            <router-link :to="{ name: 'match-replay', params: { matchId: record.id } }">第 {{ record.round }} 轮 · 第 {{ record.table }} 桌回放 →</router-link>
          </p>
        </details>
        <TournamentResults :participants="tournament.participants" />
        <TournamentRankingDetails v-if="hasSwissStandings" :key="accountId" :standings="standings" :code="tournament.code" />
        <div v-if="!hasResults && !standings.length" class="empty-state">
          <b>排名尚未产生</b><span>完成轮次后会在这里显示权威排名。</span>
        </div>
        <details v-if="hasSwissStandings || standings.length" :open="!hasResults">
          <summary>{{ hasSwissStandings ? '瑞士轮战绩与排名规则' : '分轮战绩' }}</summary>
          <div v-if="standings.length" class="standings-table"><div class="thead"><span>名次</span><span>玩家</span><span>胜-负-平</span><span>{{ tournament.progress?.officialRates ? '轮空' : '对手分' }}</span></div><article v-for="item in standings" :key="item.accountId" :class="{ personalRank: item.accountId === accountId }"><b data-label="名次">#{{ item.rank }}</b><strong data-label="玩家">{{ item.username }}</strong><span data-label="胜-负-平">{{ item.wins }}-{{ item.losses }}-{{ item.draws }}</span><span :data-label="tournament.progress?.officialRates ? '轮空' : '对手分'">{{ tournament.progress?.officialRates ? item.byes : item.opponentScore }}</span></article></div>
          <TournamentRankingRules v-if="hasSwissStandings" :official="tournament.progress?.officialRates" />
        </details>
      </section>
      <section v-else-if="tab === 'participants'" class="panel participants"><div class="section-title"><small>PARTICIPANTS</small><h2>参赛者</h2><p>主办者可在赛前和赛中移出玩家，并决定是否禁止其再次报名。</p></div><article v-for="person in tournament.participants" :key="person.accountId" class="person"><div class="person-info"><b>{{ person.username }}</b><span class="person-tags"><small v-if="person.waitlisted">历史候补</small><small v-else-if="person.deck">已锁定牌组</small><small v-if="person.removed">已移出</small><small v-if="person.registrationBanned">禁止再次报名</small></span></div><div v-if="canOrganize && person.accountId !== tournament.organizerAccountId" class="person-actions"><span v-if="!canManageParticipantRemovalWithoutSelfRuling(tournament,accountId,person.accountId)">{{ tournamentSelfRulingMessage }}</span><label><span>操作理由</span><input v-model.trim="participantReasons[person.accountId]" placeholder="仅工作人员可见"></label><button v-if="!person.removed" :disabled="busy||!canManageParticipantRemovalWithoutSelfRuling(tournament,accountId,person.accountId)" @click="remove(person,false)">移出</button><button v-if="!person.removed" class="danger" :disabled="busy||!canManageParticipantRemovalWithoutSelfRuling(tournament,accountId,person.accountId)" @click="remove(person,true)">移出并禁报名</button><button v-if="person.registrationBanned" @click="unban(person)">解除禁报名</button></div></article></section>
      <section v-else-if="tab === 'rules'" class="panel rules"><div class="rule-grid"><p><small>规则版本</small><b>{{ tournament.rules.ruleset }}</b></p><p><small>牌组公开</small><b>{{ tournamentDeckVisibilityText(tournament.rules.deckVisibility) }}</b></p><p><small>天灾范围</small><b>{{ tournamentDisasterModeText(tournament.rules.disasterMode) }}</b></p><p><small>运行方式</small><b>{{ tournament.operationMode === 'automated' ? `自动运行 · 轮间 ${tournament.intermissionMinutes} 分钟 · 迟到 ${tournament.lateGraceMinutes} 分钟` : '人工管理' }}</b></p><p><small>计时规范</small><b>{{ tournamentTimeControlLabel(tournament.timeControl) }}</b></p></div><TournamentRankingRules v-if="hasSwissStandings" :official="tournament.progress?.officialRates" /><RulesCardSummary :cards="catalog" :disaster-card-ids="tournament.rules.disasterCardIds" :card-restrictions="tournament.rules.cardRestrictions" :disaster-mode="tournament.rules.disasterMode"/><p v-if="tournament.rules.banList">补充规则：{{ tournament.rules.banList }}</p></section>
      <section v-else-if="tab === 'judge'" class="panel"><TournamentJudgeDesk :tournament="tournament" :can-judge="canJudge" @updated="visibleTournamentRead.request()" @notice="value => notice = value" /></section>
      <section v-else-if="tab === 'manage'" class="panel"><TournamentManagementPanel :tournament="tournament" :account-id="accountId" :can-organize="canOrganize" @updated="visibleTournamentRead.request()" @notice="value => notice = value" /></section>
      <TournamentAnnouncement :tournament-id="tournament.id" :version="tournament.version" :announcement="tournament.announcement" :can-edit="false" :busy="false" />
      <TournamentSchedulePanel v-if="canEditSchedule" class="panel" :tournament="tournament" :draft="scheduleDraft"
        v-model:reason="scheduleReason" :suggestion="scheduleSuggestion" :busy="scheduleBusy" :notice="scheduleNotice" @save="saveSchedule" />
    <TournamentReputationPanel v-if="tournament && tab === 'overview'" />
    <TournamentDisasterSummary v-if="tournament && tab === 'schedule'" :code="tournament.code" :rounds="tournament.rounds" />
    <SavedDeckSelector v-if="tournament && deckSelectorHost" :open="deckSelectorOpen" :teleport-target="deckSelectorHost" mode="tournament" :catalog="catalog"
      :current-deck-id="selectedDeck?.id" :current-deck-revision="selectedDeck?.revision"
      :current-deck-name="selectedDeck?.name" :restrictions="tournament.rules.cardRestrictions"
      uses-season-restrictions :loading="deckLoading" :disabled="busy || !readModelCurrent" :action-error="deckError"
      @cancel="deckSelectorOpen = false" @confirm="confirmDeckSelection"/>
    </div>
    <Teleport :to="landscapeTeleportTarget()"><div ref="deckSelectorHost" v-show="readModelCurrent" :inert="!readModelCurrent" class="tournament-read-model" /></Teleport>
  </main>
</template>

<style scoped>
.next .arrival{display:flex;flex-wrap:wrap;align-items:center;gap:6px 14px;font-variant-numeric:tabular-nums}
.next .arrival button{min-height:44px;min-width:84px}
.next>span.arrival:last-child{font-size:14px}
.tournament-read-model{display:contents}
.detail-page{box-sizing:border-box;max-width:1320px;margin:0 auto;padding:24px clamp(18px,3vw,42px) 64px;display:grid;gap:16px;font-family:'Microsoft YaHei','微软雅黑',sans-serif;color:var(--l12-ui-text)}.detail-page button{min-height:40px;padding:0 13px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-sm);background:var(--l12-ui-control);color:var(--l12-ui-text-soft);font-weight:800;cursor:pointer}.detail-page button:disabled{cursor:not-allowed;opacity:.45}.back{justify-self:start;border-color:transparent!important;background:transparent!important;color:var(--l12-ui-info)!important;padding-left:0!important}.detail-page-head{display:flex;align-items:flex-end;justify-content:space-between;gap:24px;padding-bottom:18px;border-bottom:1px solid var(--l12-ui-line)}.detail-page-head h1{margin:7px 0;font-size:clamp(26px,3vw,36px);line-height:1.18}.detail-page-head p{max-width:760px;margin:0;color:var(--l12-ui-text-muted);font-size:14px}.eyebrow{display:flex;align-items:center;flex-wrap:wrap;gap:7px}.eyebrow small,.section-title small,.round header small,.personal header small{color:var(--l12-ui-info);font:900 11px ui-monospace,monospace;letter-spacing:.14em}.eyebrow i{padding:4px 7px;border:1px solid var(--l12-ui-line-strong);border-radius:999px;background:var(--l12-ui-control);color:var(--l12-ui-text-soft);font-size:11px;font-style:normal;font-weight:800}.header-actions{display:flex;flex:0 0 auto;gap:8px}.alert,.next{padding:14px 16px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-sm)}.alert{display:grid;gap:4px;border-left:3px solid var(--l12-ui-danger);background:#281218}.alert span{color:#efb1b7;font-size:13px}.next{display:grid;grid-template-columns:auto 1fr;align-items:center;gap:4px 16px;border-left:3px solid var(--l12-ui-accent);background:linear-gradient(90deg,#25200f,var(--l12-ui-panel))}.next-label{grid-row:1/3;color:var(--l12-ui-accent);font:900 11px ui-monospace,monospace;letter-spacing:.12em}.next>b{font-size:14px}.next>span:last-child{color:var(--l12-ui-text-soft);font-size:13px}.tabs{display:flex;gap:4px;padding:5px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-md);overflow:auto;background:rgba(7,13,18,.86);scrollbar-width:thin}.tabs button{flex:1 0 auto;min-width:84px;border-color:transparent;background:transparent;white-space:nowrap}.tabs .active{border-color:var(--l12-ui-accent-line);background:#302713;color:#f2d779}.panel,.state-panel{padding:20px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-md);background:linear-gradient(145deg,var(--l12-ui-panel-raised),var(--l12-ui-panel));box-shadow:var(--l12-ui-shadow-panel)}.state-panel{min-height:180px;display:grid;place-items:center;color:var(--l12-ui-text-muted)}.notice{margin:0;padding:12px 14px;border-left:3px solid var(--l12-ui-info);background:#0b2025;color:var(--l12-ui-text-soft)}.overview{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:10px}.overview>p,.rule-grid>p{display:grid;align-content:start;gap:6px;margin:0;padding:14px;border:1px solid var(--l12-ui-line);background:var(--l12-ui-control)}.overview>p small,.rule-grid small{color:var(--l12-ui-text-muted);font-size:11px;font-weight:800}.overview>p b,.rule-grid b{overflow-wrap:anywhere;color:var(--l12-ui-text-soft);font-size:14px}.overview>p b span{display:block;margin-top:3px;color:var(--l12-ui-text-muted);font-size:11px}.wide{grid-column:1/-1}.timeline,.personal,.rule-details{padding-top:16px;border-top:1px solid var(--l12-ui-line)}.timeline h2,.personal h2,.section-title h2,.rule-details h2{margin:3px 0;font-size:17px}.timeline>p{display:grid;grid-template-columns:200px 1fr;gap:12px;margin:8px 0;color:var(--l12-ui-text-soft);font-size:13px}.timeline time{color:var(--l12-ui-accent)}.personal{display:grid;grid-template-columns:minmax(190px,.55fr) 1fr;align-items:end;gap:20px}.personal header p{margin:5px 0 0;color:var(--l12-ui-text-muted);font-size:12px}.personal-actions{display:flex;align-items:end;justify-content:flex-end;flex-wrap:wrap;gap:8px}.deck-directory{display:grid;min-width:min(100%,390px);max-width:100%;gap:7px}.deck-directory form,.deck-pages{display:flex;min-width:0;align-items:center;gap:7px}.deck-directory input,.deck-directory select{box-sizing:border-box;min-width:0;min-height:40px;padding:8px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-sm);background:var(--l12-ui-control);color:var(--l12-ui-text-soft)}.deck-directory form input{flex:1}.deck-directory select{width:100%}.deck-directory span{min-width:0;color:var(--l12-ui-text-muted);font-size:12px;overflow-wrap:anywhere}.deck-pages{justify-content:space-between}.deck-pages span{text-align:center}.deck-pages button{flex:0 0 auto}.deck-directory .deck-error{color:#efb1b7}.schedule{display:grid;gap:14px}.round{border:1px solid var(--l12-ui-line);background:rgba(7,13,18,.48)}.round>header{display:flex;align-items:center;justify-content:space-between;gap:16px;padding:14px;border-bottom:1px solid var(--l12-ui-line)}.round header h2{margin:3px 0;font-size:18px}.round header span{display:flex;align-items:center;gap:7px;color:var(--l12-ui-text-muted);font-size:12px}.round header i{padding:3px 6px;border:1px solid #8f4049;border-radius:999px;color:#efb1b7;font-style:normal}.round-actions{display:flex;flex-wrap:wrap;justify-content:flex-end;gap:7px}.match-list{display:grid}.match{display:grid;grid-template-columns:100px minmax(210px,1fr) minmax(260px,auto);align-items:center;gap:14px;padding:13px 14px;border-bottom:1px solid var(--l12-ui-line)}.match:last-child{border-bottom:0}.match-table,.match-players{display:grid;gap:3px}.match-table small{color:var(--l12-ui-text-muted);font:800 10px ui-monospace,monospace}.match-players>b{overflow-wrap:anywhere}.match-players>b span{padding:0 5px;color:var(--l12-ui-text-muted);font-size:11px;font-weight:700}.match-players>span{display:flex;flex-wrap:wrap;gap:7px;color:var(--l12-ui-text-muted);font-size:12px}.match em{padding:2px 6px;border:1px solid #8f4049;border-radius:999px;color:#efb1b7;font-style:normal}.match-actions{display:flex;min-width:0;justify-content:flex-end;flex-wrap:wrap;gap:7px}.match-actions input{min-width:160px;min-height:40px;padding:8px}.section-title{margin-bottom:16px}.section-title p{margin:5px 0 0;color:var(--l12-ui-text-muted);font-size:13px}.standings-table{border:1px solid var(--l12-ui-line)}.standings-table .thead,.standings-table>article{display:grid;grid-template-columns:90px minmax(160px,1fr) 130px 120px;align-items:center;gap:12px;min-height:48px;padding:0 14px;border-bottom:1px solid var(--l12-ui-line)}.standings-table .thead{min-height:38px;color:var(--l12-ui-text-muted);font-size:11px;font-weight:900}.standings-table>article:last-of-type{border-bottom:0}.standings-table>article>b{color:var(--l12-ui-accent)}.standings-table>article>span{color:var(--l12-ui-text-soft)}.participants{display:grid;gap:8px}.person{display:grid;grid-template-columns:minmax(180px,.45fr) 1fr;align-items:center;gap:16px;padding:13px;border:1px solid var(--l12-ui-line);background:rgba(7,13,18,.48)}.person-info{display:grid;gap:7px}.person-tags{display:flex;flex-wrap:wrap;gap:5px}.person-tags small{padding:3px 6px;border:1px solid var(--l12-ui-line-strong);border-radius:999px;color:var(--l12-ui-text-muted);font-size:11px}.person-actions{display:flex;min-width:0;align-items:end;justify-content:flex-end;flex-wrap:wrap;gap:7px}.person-actions label{display:grid;min-width:190px;flex:1;gap:4px}.person-actions label span{color:var(--l12-ui-text-muted);font-size:10px;font-weight:800}.person-actions input{width:100%;min-height:40px;padding:8px}.rules{display:grid;gap:18px}.rule-grid{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:10px}.rule-details{display:grid;grid-template-columns:1fr 1fr;gap:12px}.rule-details article{padding:14px;border:1px solid var(--l12-ui-line);background:var(--l12-ui-control)}.rule-details p{margin:7px 0;color:var(--l12-ui-text-soft);font-size:13px;overflow-wrap:anywhere}.empty-state{display:grid;min-height:150px;place-items:center;align-content:center;gap:6px;color:var(--l12-ui-text-muted);text-align:center}.empty-state b{color:var(--l12-ui-text-soft)}
.personal-actions>.deck-error{color:#efb1b7;font-size:12px}
@media(max-width:1000px){.overview{grid-template-columns:repeat(3,minmax(0,1fr))}.match{grid-template-columns:80px 1fr}.match-actions{grid-column:1/-1;justify-content:flex-start}.rule-grid{grid-template-columns:1fr 1fr}}
@media(max-width:700px){.detail-page{padding:16px 10px calc(42px + env(safe-area-inset-bottom));gap:12px}.detail-page button,.match-actions input,.person-actions input{min-height:44px}.deck-directory input,.deck-directory select{min-height:44px}.detail-page-head{align-items:flex-start;flex-direction:column}.detail-page-head h1{font-size:27px}.header-actions{display:grid;width:100%;grid-template-columns:1fr 1fr}.next{grid-template-columns:1fr;gap:5px}.next-label{grid-row:auto}.tabs{margin-inline:-10px;border-right:0;border-left:0;border-radius:0}.tabs button{min-width:92px}.panel{padding:14px;box-shadow:none}.overview{grid-template-columns:1fr 1fr}.timeline>p{grid-template-columns:1fr;gap:3px}.personal{grid-template-columns:1fr;align-items:start}.personal-actions{display:grid;grid-template-columns:1fr 1fr;justify-content:stretch}.deck-directory{grid-column:1/-1;width:100%;min-width:0}.round>header{align-items:flex-start;flex-direction:column}.round-actions{display:grid;width:100%;grid-template-columns:1fr 1fr}.match{grid-template-columns:72px 1fr;gap:10px;padding:12px}.match-actions{display:grid;grid-template-columns:1fr 1fr}.match-actions input{grid-column:1/-1;width:100%}.standings-table{border:0}.standings-table .thead{display:none}.standings-table>article{grid-template-columns:1fr 1fr;gap:10px;margin-bottom:8px;padding:12px;border:1px solid var(--l12-ui-line);background:var(--l12-ui-control)}.standings-table>article>*::before{content:attr(data-caption);display:block;margin-bottom:3px;color:var(--l12-ui-text-muted);font-size:10px}.person{grid-template-columns:1fr}.person-actions{display:grid;grid-template-columns:1fr 1fr;justify-content:stretch}.person-actions label{grid-column:1/-1}.rule-grid,.rule-details{grid-template-columns:1fr}.rule-grid{gap:7px}}
@media(max-width:390px){.overview{grid-template-columns:1fr}.wide{grid-column:auto}.personal-actions,.round-actions,.match-actions,.person-actions{grid-template-columns:1fr}.deck-directory,.match-actions input,.person-actions label{grid-column:auto}.deck-directory form,.deck-pages{display:grid;grid-template-columns:1fr}.deck-pages span{order:-1}.match{grid-template-columns:1fr}.match-actions{grid-column:auto}.header-actions{grid-template-columns:1fr}}
</style>
<style scoped src="./tournamentRead.css"></style>
