<script setup lang="ts">
import BattleDockPortal from './game/BattleDockPortal.vue'
import BattleOverlayPortal from './game/BattleOverlayPortal.vue'
import { provideMobileBattleDock } from './game/mobileBattleDock'
const mobileBattleDock = provideMobileBattleDock()
import { computed, defineAsyncComponent, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import GameBoard from './game/GameBoard.vue'
import VariantViewport from './game/VariantViewport.vue'
import { sideOf, opposingSeat } from './variantAccess'
import BattleResult from './game/BattleResult.vue'
import BattleSessionDialog from './game/BattleSessionDialog.vue'
import { battlePlayerConnection } from './game/battlePlayerConnection'
import { gameOverTitle } from './game/logViewModel'
import { runTarget } from './tutorial/g01Session'
import { startRun } from './tutorial/g01Start'
import TutorialTrial from './tutorial/TutorialTrial.vue'

import TutorialGuidanceOverlay from './tutorial/TutorialGuidanceOverlay.vue'
import { isMobileViewportExperience, landscapeTeleportTarget } from './mobileViewport'
import OsirisVictorySequence from './game/OsirisVictorySequence.vue'
import RankedBroadcastTicker from './site/RankedBroadcastTicker.vue'
import L12SettingsModal from './site/L12SettingsModal.vue'
import { closeSettingsAndRestore, openBugFeedbackFromSettings, rememberSettingsOpener } from './site/bugFeedbackEntry'
import { stageLabTrial } from './labTrial'
import { gameAction, l12State, leaveRoom, visitBattleLobby } from './net'
import { completedMatchPractice, connect, createTutorial, send } from './net'
import { tournamentRoomLoadingState } from './tournamentRoomLoadingState'
import { authState, platformState } from './platform'
import { tutorialSceneSequence, setTutorialDismissed, guidedTutorialPersistenceState, loadGuidedTutorialProgress, recordGuidedSceneReview, retryGuidedTutorialProgress } from './tutorial/tutorialProgress'
import SoloResult from './tutorial/SoloResult.vue'
import { challengeId, currentPractice, practiceCreated, practiceFrom, type Practice } from './tutorial/tutorialPractice'
import { tutorialHandoffDecision, isTutorialTrial, type TutorialHandoffBinding } from './tutorial/tutorialCourse'
import type { TutorialLessonId } from './types'

// These tools are only mounted for authorized seats. Keep the catalog and
// command controls out of the ordinary game route and its preload list.
const GmPanel = defineAsyncComponent(() => import('./game/GmPanel.vue'))
const TournamentRefereePanel = defineAsyncComponent(() => import('./game/TournamentRefereePanel.vue'))
const DirectorBoard = defineAsyncComponent(() => import('./game/DirectorStage.vue'))
const router = useRouter()
const MatchmakingPanel = defineAsyncComponent(() => import('./site/BattleHubPage.vue'))
const game = computed(() => l12State.game)
const settlement = computed(() => l12State.rankedSettlement)
const inPlacement = computed(() => {
  const result = settlement.value
  return result?.placement && result.placementPlayed < result.placementRequired
})
const rewardWithheld = computed(() => ['held', 'voided'].includes(settlement.value?.rewardStatus || ''))
const tutorial = computed(() => {
  const current = l12State.tutorial
  return current && game.value?.matchId === current.matchId && l12State.room?.roomCode === current.roomCode
    && platformState.account?.id === current.accountId && l12State.accountId === current.accountId
    && l12State.sessionId === current.sessionId && l12State.connectionGeneration === current.connectionGeneration
    && !l12State.gmEnabled && !l12State.spectating ? current : null
})
const SampleControls = import.meta.env.MODE === 'testrun'
  ? defineAsyncComponent(() => import('./tutorial/G01Controls.vue')) : null
const sample = computed(() => import.meta.env.MODE === 'testrun' ? runTarget(tutorial.value) : null)
const practice = computed(() => currentPractice(tutorial.value))
const soloResult = computed(() => tutorial.value?.solo?.status !== 'pending' ? tutorial.value?.solo : undefined)
function viewRelated(id: string) {
  const related = practiceFrom({ from: 'solo', entry: id })
  if (related && beginTutorialHandoff(null) && tutorialTransition.value) tutorialTransition.value.practice = related
}
const standalone = computed(() => isTutorialTrial(tutorial.value?.lessonId))
const campaign = computed(() => !sample.value && !!tutorial.value && tutorialSceneSequence.includes(tutorial.value.lessonId))
const campaignResult = computed(() => campaign.value && tutorial.value?.status === 'completed')
const lateralMove = computed(() => tutorial.value?.lessonId === 'move' && campaignResult.value
  && !game.value?.players[game.value.you]?.field[0]?.some(c => c?.cardId === 'ST01-05'))
const receiptReady = computed(() => !!tutorial.value && acceptedTutorialHandoffIdentity.value === tutorialCompletionIdentity(tutorial.value))
const tutorialTransition = ref<{ binding: TutorialHandoffBinding; target: TutorialLessonId | null; sample?: boolean; quitCourse?: boolean; practice: Practice | null; phase: 'leaving' | 'creating' } | null>(null)
const tutorialPresentationBusy = ref(false)
const tutorialProgressUnsaved = ref(false)
const tutorialProgressRetryIdentity = ref('')
const acceptedTutorialHandoffIdentity = ref('')
const tutorialTransitionSlow = ref(false)
let tutorialTransitionTimer: ReturnType<typeof setTimeout> | null = null
function clearTutorialTransition() {
  if (tutorialTransitionTimer) clearTimeout(tutorialTransitionTimer)
  tutorialTransitionTimer = null; tutorialTransition.value = null; tutorialTransitionSlow.value = false
}
function clearExpectedTutorialExitNotice() {
  // Called only after this owned handoff receives its real roomLeft. Preserve
  // unexpected errors; the normal closure message is not a teaching failure.
  if (l12State.notice === '房间已关闭' || l12State.notice === '已离开结算并返回大厅') l12State.notice = ''
}
function beginTutorialHandoff(target: TutorialLessonId | null, quitCourse = false) {
  const current = tutorial.value
  if (!current || tutorialTransition.value || l12State.pendingAction) return false
  tutorialTransition.value = { target, quitCourse, practice: practice.value, phase: 'leaving', binding: {
    accountId: current.accountId, token: platformState.token || '', sessionId: current.sessionId,
    connectionGeneration: current.connectionGeneration, roomCode: current.roomCode, matchId: current.matchId,
  } }
  tutorialTransitionTimer = setTimeout(() => { tutorialTransitionSlow.value = true }, 15_000)
  leaveRoom()
  return true
}
function tutorialCompletionIdentity(current: NonNullable<typeof tutorial.value>) {
  return [current.accountId, current.sessionId, current.connectionGeneration, current.roomCode,
    current.matchId, current.lessonId, current.version, current.recipeId || '', current.stepId].join(':')
}
const tutorialProgressRetryRequired = computed(() => Boolean(tutorial.value
  && tutorialProgressRetryIdentity.value === tutorialCompletionIdentity(tutorial.value)))
const tutorialFinaleExitBlocked = computed(() => Boolean(tutorial.value?.lessonId === 'finale'
  && tutorial.value.status === 'completed' && (tutorialPresentationBusy.value || l12State.pendingAction
    || tutorialTransition.value || acceptedTutorialHandoffIdentity.value !== tutorialCompletionIdentity(tutorial.value))))
function continueTutorialMainline() {
  const current = tutorial.value
  if (practice.value || !campaign.value || lateralMove.value) return
  if (current?.status !== 'completed' || current.stepId !== 'completed' || tutorialTransition.value
    || l12State.pendingAction || l12State.status !== 'online' || tutorialPresentationBusy.value) return
  const identity = tutorialCompletionIdentity(current)
  if (acceptedTutorialHandoffIdentity.value === identity) return
  // Called only when the exact connected tutorial projection reports the committed step complete.
  // Clicks, command sends and timers never record learning completion.
  recordGuidedSceneReview(current, {
    accountId: platformState.account?.id || '', sessionId: l12State.sessionId,
    connectionGeneration: l12State.connectionGeneration, matchId: game.value?.matchId || '',
  })
  const progress = loadGuidedTutorialProgress(current.accountId)
  tutorialProgressUnsaved.value = guidedTutorialPersistenceState(current.accountId).unsaved
  const learned = progress.done > tutorialSceneSequence.indexOf(current.lessonId)
  if (!learned) {
    tutorialProgressRetryIdentity.value = identity
    l12State.notice = '学习进度暂时无法确认，请重试。'
    return
  }
  acceptedTutorialHandoffIdentity.value = identity
  tutorialProgressRetryIdentity.value = ''
}
function createGameOverPresentationHandoff() {
  const presentationState = ref({ matchId: '', busy: false })
  const armedMatchId = ref('')
  const readyMatchId = ref('')
  let generation = 0

  function updatePresentationBusy(matchId: string, busy: boolean) {
    if (!matchId || game.value?.matchId !== matchId) return
    presentationState.value = { matchId, busy }
    tutorialPresentationBusy.value = Boolean(tutorial.value && busy)
  }
  const presentationListener = computed(() => {
    const matchId = game.value?.matchId ?? ''
    return (busy: boolean) => updatePresentationBusy(matchId, busy)
  })
  const resultReady = computed(() => Boolean(game.value?.phase === 'GameOver'
    && readyMatchId.value === game.value.matchId))

  watch([() => game.value?.matchId ?? '', () => game.value?.phase ?? ''], async ([matchId, phase]) => {
    gameOverMinimized.value = false
    const transitionGeneration = ++generation
    armedMatchId.value = ''
    readyMatchId.value = ''
    if (presentationState.value.matchId !== matchId)
      presentationState.value = { matchId, busy: false }
    if (!matchId || phase !== 'GameOver') return
    // Let GameBoard reserve every presentation from the same authoritative
    // snapshot before deciding whether the result may take over the viewport.
    await nextTick()
    if (transitionGeneration !== generation || game.value?.matchId !== matchId
      || game.value?.phase !== 'GameOver') return
    armedMatchId.value = matchId
  }, { immediate: true })

  watch(() => [
    game.value?.matchId ?? '',
    game.value?.phase ?? '',
    armedMatchId.value,
    presentationState.value.matchId,
    presentationState.value.busy,
  ] as const, ([matchId, phase, armed, presentedMatchId, busy]) => {
    if (!matchId || phase !== 'GameOver' || readyMatchId.value === matchId) return
    // Latch once. A later unrelated busy signal must not make an accepted result
    // disappear, while a new match/phase invalidates the latch above.
    if (armed === matchId && presentedMatchId === matchId && !busy)
      readyMatchId.value = matchId
  }, { immediate: true, flush: 'post' })

  const presentationBusy = computed(() => presentationState.value.busy
    && presentationState.value.matchId === game.value?.matchId)
  return { presentationListener, resultReady, presentationBusy }
}
function retryTutorialProgressSave() {
  const current = tutorial.value
  if (!current || practice.value || current.accountId !== platformState.account?.id) return
  if (tutorialProgressRetryIdentity.value === tutorialCompletionIdentity(current)) {
    continueTutorialMainline()
    return
  }
  const accountId = platformState.account?.id || ''
  if (!accountId) return
  retryGuidedTutorialProgress(accountId)
  tutorialProgressUnsaved.value = guidedTutorialPersistenceState(accountId).unsaved
}
watch(() => [platformState.account?.id || '', platformState.token] as const, () => {
  tutorialProgressRetryIdentity.value = ''
  tutorialProgressUnsaved.value = guidedTutorialPersistenceState(platformState.account?.id || '').unsaved
}, { immediate: true, flush: 'sync' })
function leaveSample(restart = false) {
  if (sample.value && beginTutorialHandoff(restart ? 'response' : null) && tutorialTransition.value)
    tutorialTransition.value.sample = true
}
function restartTutorialScene() { if (tutorial.value) beginTutorialHandoff(tutorial.value.lessonId) }
function returnFromCourse(owner: string) {
  setTutorialDismissed(owner, true)
  void router.replace('/battle')
}
function exitTutorialMainline(action: 'return' | 'quit' = 'return') {
  const quitOwner = action === 'quit' && campaign.value && !practice.value && !tutorial.value?.solo
    ? tutorial.value?.accountId : undefined
  // Wait for our own roomLeft so only this normal exit can clear its closure notice.
  if (!tutorialTransition.value && tutorial.value && l12State.status === 'online'
    && l12State.tutorialAvailable && beginTutorialHandoff(null, Boolean(quitOwner))) return
  const transition = tutorialTransition.value
  const ownTransition = transition && platformState.account?.id === transition.binding.accountId
    && platformState.token === transition.binding.token && l12State.sessionId === transition.binding.sessionId
    && l12State.connectionGeneration === transition.binding.connectionGeneration
  const source = ownTransition ? transition.practice : practice.value
  clearTutorialTransition()
  if (tutorial.value || ownTransition && (!l12State.room || l12State.room.tutorial?.lessonId === transition?.target)) leaveRoom()
  if (quitOwner) return returnFromCourse(quitOwner)
  void router.push(transition?.sample ? '/sandbox' : source?.destination ?? '/battle/tutorial')
}
watch(() => [tutorialTransition.value?.phase, platformState.account?.id, platformState.token,
  l12State.accountId, l12State.sessionId, l12State.connectionGeneration, l12State.status,
  l12State.tutorialAvailable, l12State.room?.roomCode, l12State.game?.matchId,
  l12State.leavingRoom, l12State.pendingAction, tutorial.value?.matchId] as const, () => {
  const transition = tutorialTransition.value
  if (!transition) return
  const snapshot = {
    accountId: platformState.account?.id || '', token: platformState.token || '',
    connectedAccountId: l12State.accountId, sessionId: l12State.sessionId,
    connectionGeneration: l12State.connectionGeneration, online: l12State.status === 'online',
    available: l12State.tutorialAvailable, roomCode: l12State.room?.roomCode || null,
    matchId: game.value?.matchId || null, leaving: l12State.leavingRoom, pending: l12State.pendingAction,
  }
  if (transition.phase === 'creating') {
    // The new roomState legitimately precedes its gameState. Do not mistake
    // that expected new room for an unrelated-room takeover while loading.
    const identity = tutorialHandoffDecision(transition.binding, { ...snapshot,
      roomCode: null, matchId: null, leaving: false, pending: false })
    if (identity === 'cancelled') { clearTutorialTransition(); l12State.notice = '账号或连接已变化，请回到教学主线继续。'; return }
    if (tutorial.value?.lessonId === transition.target && tutorial.value.matchId !== transition.binding.matchId) {
      clearTutorialTransition(); return
    }
    if (l12State.room && l12State.room.tutorial?.lessonId !== transition.target) {
      clearTutorialTransition(); l12State.notice = '当前房间已变化，请先处理当前对局。'; return
    }
    if (!l12State.pendingAction && !l12State.room && !game.value) {
      clearTutorialTransition(); l12State.notice ||= '下一段练习未能建立，请回到主线重试。'
    }
    return
  }
  const decision = tutorialHandoffDecision(transition.binding, snapshot)
  if (decision === 'cancelled') {
    clearTutorialTransition(); l12State.notice = '账号、连接或场面已变化，请回到教学主线继续。'; return
  }
  if (decision !== 'ready') return
  if (!transition.target) {
    clearExpectedTutorialExitNotice()
    clearTutorialTransition()
    if (transition.quitCourse) returnFromCourse(transition.binding.accountId)
    else void router.push(transition.sample ? '/sandbox' : transition.practice?.destination ?? '/battle/tutorial')
    return
  }
  transition.phase = 'creating'
  if (import.meta.env.MODE === 'testrun' && transition.sample) {
    if (!startRun('manual')) { clearTutorialTransition(); void router.push('/sandbox') }
  } else if (!createTutorial(transition.target, practiceCreated(transition.practice, transition.binding.accountId, transition.target), challengeId(transition.practice))) clearTutorialTransition()
}, { flush: 'post' })
onBeforeUnmount(clearTutorialTransition)
const agreedDraw = computed(() => game.value?.phase === 'GameOver' && game.value.winner == null
  && (game.value.matchGovernance?.drawRequest?.status === 'accepted'
    || game.value.recentEvents?.some(event => event.type === 'game-draw')))
const playerFacingWinnerReason = computed(() => {
  const raw = game.value?.winnerReason?.trim() ?? ''
  const filtered = raw.split(/(?<=[。！？；])|\n+/)
    .map(part => part.trim())
    .filter(part => part && !/(双方.*离开.*关闭房间|最长.*30\s*分钟|点击返回.*离开本局|返回后才离开|服务器.*保留|结果将保留在此处)/.test(part))
    .join('')
  return filtered || '对局已结束'
})
const settingsOpen = ref(false)
const settingsOpener = ref<HTMLElement | null>(null)
const spectatorMatchmakingOpen = ref(false)
const gamePageRoot = ref<HTMLElement | null>(null)
const spectatorMatchmakingDialog = ref<HTMLElement | null>(null)
const canMatchWhileSpectating = computed(() => l12State.spectating
  && l12State.observerView !== 'referee' && Boolean(l12State.room) && !l12State.room?.tournamentId)
async function openSpectatorMatchmaking() {
  if (!canMatchWhileSpectating.value) return
  settingsOpen.value = false
  spectatorMatchmakingOpen.value = true
  await nextTick()
  spectatorMatchmakingDialog.value?.querySelector<HTMLElement>('button')?.focus()
}
function closeSpectatorMatchmaking() {
  void closeSettingsAndRestore(() => { spectatorMatchmakingOpen.value = false }, settingsOpener.value)
}
function onSpectatorMatchmakingKeydown(event: KeyboardEvent) {
  if ((event.target as HTMLElement).closest('[role="dialog"]') !== spectatorMatchmakingDialog.value) return
  if (event.key === 'Escape') { event.stopPropagation(); closeSpectatorMatchmaking(); return }
  if (event.key !== 'Tab' || !spectatorMatchmakingDialog.value) return
  const actions = Array.from(spectatorMatchmakingDialog.value.querySelectorAll<HTMLElement>('button:not(:disabled),select:not(:disabled),input:not(:disabled),a[href]'))
    .filter(element => element.tabIndex >= 0 && element.getClientRects().length > 0)
  const first = actions[0], last = actions[actions.length - 1]
  if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus() }
  else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus() }
}
watch(() => canMatchWhileSpectating.value && !l12State.matchFound, eligible => {
  if (!eligible && spectatorMatchmakingOpen.value) {
    spectatorMatchmakingOpen.value = false
    void nextTick(() => gamePageRoot.value?.focus())
  }
})
const loadRetrying = ref(false)
const gmPanelInitiallyOpen = ref(false)
const gmPanelOpen = ref(false)
watch(() => [l12State.gmEnabled, l12State.refereeControlsEnabled, l12State.room?.sandbox === true], ([enabled, , sandbox]) => {
  gmPanelInitiallyOpen.value = (enabled || sandbox) && !isMobileViewportExperience()
  gmPanelOpen.value = gmPanelInitiallyOpen.value
}, { immediate: true, flush: 'sync' })
const reportEnabled = computed(() => !tutorial.value && !l12State.spectating)
const gameOverMinimized = ref(false)
const minimizedReportId = ref<string>()
watch(gameOverMinimized, minimized => {
  if (minimized) minimizedReportId.value = game.value?.matchId
})
const opponentConnected = computed(() => game.value ? battlePlayerConnection(l12State, opposingSeat(game.value, game.value.you)) : null)
function openBattleSettings(event?: Event) {
  settingsOpener.value = rememberSettingsOpener(event)
  settingsOpen.value = true
}
function closeBattleSettings() {
  void closeSettingsAndRestore(() => { settingsOpen.value = false }, settingsOpener.value)
}
function openBattleFeedback() {
  void openBugFeedbackFromSettings(() => { settingsOpen.value = false }, settingsOpener.value)
}
const missingGameState = computed(() => tournamentRoomLoadingState({
  status: l12State.status,
  recoveryPhase: l12State.recoveryPhase,
  connectionIssue: l12State.connectionIssue,
  notice: l12State.notice,
  room: l12State.room,
}))
const completedOsirisSequence = ref('')
const osirisSequenceKey = ref('')
let osirisSequenceMatchId = ''
let lastOsirisVictorySequence = 0
watch(() => [game.value?.matchId ?? '', game.value?.recentEvents?.map(event => event.sequence).join(',') ?? ''], () => {
  const matchId = game.value?.matchId ?? ''
  const events = (game.value?.recentEvents ?? [])
    .filter(item => item.type === 'special-victory'
      && item.cards?.some(card => card.cardId === 'S01-02M2'))
    .sort((left, right) => left.sequence - right.sequence)
  const highest = Math.max(0, ...events.map(event => event.sequence))
  if (matchId !== osirisSequenceMatchId) {
    osirisSequenceMatchId = matchId
    lastOsirisVictorySequence = highest
    osirisSequenceKey.value = ''
    completedOsirisSequence.value = ''
    return
  }
  const event = events.find(event => event.sequence > lastOsirisVictorySequence)
  lastOsirisVictorySequence = Math.max(lastOsirisVictorySequence, highest)
  if (!event || !matchId) return
  const key = `${matchId}:${event.sequence}`
  if (key === completedOsirisSequence.value || key === osirisSequenceKey.value) return
  osirisSequenceKey.value = key
}, { immediate: true })
const osirisSequencePlaying = computed(() => Boolean(osirisSequenceKey.value
  && completedOsirisSequence.value !== osirisSequenceKey.value))
const { presentationListener: battlePresentationListener,
  resultReady: gameOverPresentationReady, presentationBusy: battlePresentationBusy } = createGameOverPresentationHandoff()
const deferRankedTicker = computed(() => Boolean(l12State.pendingAction || battlePresentationBusy.value
  || game.value?.phase === 'Initiative' || game.value?.phase === 'DisasterPreparation' || game.value?.phase === 'Mulligan'
  || osirisSequencePlaying.value || l12State.leavingRoom || l12State.status !== 'online'
  || l12State.recoveryPhase !== 'snapshot-acknowledged'))
const actionStatus = computed(() => {
  if (!game.value || l12State.status !== 'online' || l12State.leavingRoom
    || l12State.recoveryPhase !== 'snapshot-acknowledged'
    || (l12State.spectating && !l12State.refereeControlsEnabled)
    || gameOverPresentationReady.value || tutorialTransition.value) return ''
  if (!l12State.pendingAction) return ''
  return l12State.pendingActionWaiting ? '等待服务器确认…' : '操作已发送'
})
// A win waits for the normal result barrier. For nonterminal lessons, wait
// until the board has reserved the presentations for this exact projection.
watch(() => [tutorial.value, game.value?.matchId, tutorialPresentationBusy.value,
  gameOverPresentationReady.value, l12State.status, l12State.pendingAction, tutorialTransition.value] as const,
async ([current]) => {
  if (!current || current.status !== 'completed' || !campaign.value || lateralMove.value) return
  await nextTick()
  if (tutorial.value !== current || (game.value?.phase === 'GameOver' && !gameOverPresentationReady.value)) return
  continueTutorialMainline()
}, { immediate: true, flush: 'post' })
function completeOsirisSequence() {
  completedOsirisSequence.value = osirisSequenceKey.value
  osirisSequenceKey.value = ''
}
const gmPlacement = ref<{
  type: 'placeCard' | 'playHandCard'
  targetPlayer: number
  cardId?: string
  cardInstanceId?: string
  cardName: string
  cardType: string
  triggerEffects: boolean
} | null>(null)
type RouteDecision = 'leave' | 'surrender'
const routeDecision = ref<RouteDecision | null>(null)
const team = computed(() => game.value?.variant && l12State.teamFrame?.matchId === game.value.matchId
  ? l12State.teamFrame : null)
const surrenderDisabled = computed(() => l12State.pendingAction || l12State.leavingRoom
  || l12State.status !== 'online' || !['idle', 'snapshot-acknowledged'].includes(l12State.recoveryPhase)
  || team.value?.state.offerBy != null)
const exitLabel = computed(() => tutorial.value || l12State.room?.tutorial ? '返回教学主线'
  : l12State.room?.sandbox ? '返回测试沙盒' : l12State.room?.tournamentCode ? '返回赛事' : '返回大厅')
const confirmation = computed(() => {
  if (routeDecision.value === 'surrender') return team.value
    ? { title: '发起投降？', detail: '需要队友同意', cancel: '继续对局', accept: '发起投降', danger: true }
    : { title: '确定投降？', detail: '本局将判负', cancel: '继续对局', accept: '确认投降', danger: true }
  if (routeDecision.value === 'leave') return l12State.spectating
    ? { title: '结束观战？', detail: '本场比赛仍在进行', cancel: '继续观战', accept: exitLabel.value }
    : { title: exitLabel.value + '？', detail: '对局仍在进行', cancel: '继续对局', accept: exitLabel.value }
  return null
})
function requestExit() {
  // Completed games, lessons and practice tools have their own navigation.
  if (!game.value || game.value.phase === 'GameOver' || tutorial.value || tutorialTransition.value
    || l12State.room?.tutorial || l12State.room?.sandbox) return returnToLobby()
  routeDecision.value = 'leave'
}
function confirmRouteDecision() {
  const action = routeDecision.value
  routeDecision.value = null
  if (!game.value || game.value.phase === 'GameOver') return
  if (action === 'leave') return returnToLobby()
  if (action === 'surrender' && !l12State.spectating && !sample.value && !surrenderDisabled.value)
    gameAction({ type: 'surrender' })
}
// Do not apply a stale confirmation to a successor room, seat, offer or session.
watch([() => game.value?.matchId, () => game.value?.you, () => game.value?.phase === 'GameOver',
  () => l12State.connectionGeneration, () => l12State.room?.roomCode, () => l12State.spectating,
  () => l12State.director, () => l12State.leavingRoom, exitLabel, () => team.value?.me,
  () => team.value?.state.offerBy], () => { routeDecision.value = null }, { flush: 'sync' })
watch(surrenderDisabled, disabled => {
  if (disabled && routeDecision.value === 'surrender') routeDecision.value = null
}, { flush: 'sync' })
const practiceSnapshot = computed(() => {
  const account = platformState.account
  if (!authState.verified || !platformState.token || !account || account.disabled || account.deleted
    || account.mustChangePassword || account.mustChangeUsername || !reportEnabled.value || sample.value) return
  return completedMatchPractice(account.id)
})
function practiceMatchDeck() {
  const account = platformState.account
  if (!practiceSnapshot.value || !account || l12State.leavingRoom) return
  const deck = completedMatchPractice(account.id)
  if (!deck) return
  const lab = stageLabTrial(account.id, platformState.token, deck)
  leaveRoom()
  void router.push({name:'sandbox',query:{lab}})
}
function returnToLobby() {
  if (sample.value) { leaveSample(); return }
  if (tutorial.value?.lessonId === 'finale' && tutorial.value.status === 'completed') {
    if (tutorialFinaleExitBlocked.value) return
    beginTutorialHandoff(null)
    return
  }
  if (tutorial.value || tutorialTransition.value) { exitTutorialMainline(); return }
  const tournamentCode = l12State.room?.tournamentCode
  const tutorialRoom = Boolean(tutorial.value || l12State.room?.tutorial)
  const sandboxRoom = l12State.room?.sandbox === true
  const destination = tutorialRoom ? '/battle/tutorial'
    : sandboxRoom ? '/sandbox'
    : tournamentCode ? `/battle/tournaments/${encodeURIComponent(tournamentCode)}` : '/lobby'
  if (game.value?.phase === 'GameOver') {
    leaveRoom()
    router.push(destination)
    return
  }
  if (tutorialRoom || l12State.spectating || l12State.room?.sandbox || tournamentCode) leaveRoom()
  else if (game.value?.matchId) visitBattleLobby(game.value.matchId)
  router.push(destination)
}
async function retryGameLoad() {
  if (loadRetrying.value) return
  loadRetrying.value = true
  const canRequestExistingState = l12State.socket?.readyState === WebSocket.OPEN
    && l12State.status === 'online' && l12State.recoveryPhase === 'snapshot-acknowledged'
  try {
    await connect()
    if (canRequestExistingState) send({ type: 'syncState' })
  }
  catch { /* 连接层会提供可读失败和自动重连状态。 */ }
  finally { loadRetrying.value = false }
}
</script>

<template>
  <DirectorBoard v-if="game && l12State.director && l12State.spectating"
    :game="game" :online="l12State.status === 'online' && l12State.connectionIssue === 'none' && !l12State.leavingRoom"
    @exit="returnToLobby" />
  <div v-else-if="game && l12State.connectionIssue !== 'superseded'" ref="gamePageRoot" tabindex="-1" class="game-page">
    <Teleport :to="landscapeTeleportTarget()">
      <div class="battle-action-status" role="status" aria-live="polite" aria-atomic="true"
        :class="{ waiting: l12State.pendingActionWaiting }">{{ actionStatus }}</div>
    </Teleport>
    <RankedBroadcastTicker v-if="!tutorial && !mobileBattleDock.route" v-show="!actionStatus"
      :defer-polling="deferRankedTicker" class="battle-ranked-ticker" />
    <BattleDockPortal lane="route"><div v-if="game.phase !== 'GameOver' || !gameOverPresentationReady || gameOverMinimized || osirisSequencePlaying" :inert="spectatorMatchmakingOpen" class="battle-route-controls">
      <span v-if="opponentConnected !== null" :class="{ online: opponentConnected }"><i/>对方{{ opponentConnected ? '在线' : '已断开' }}</span>
      <button v-if="l12State.spectating" type="button" @click="openBattleSettings">设置</button>
      <button v-if="sample" class="balanced-copy-button" aria-label="返回测试沙盒" @click="leaveSample()">
        <span class="route-label" aria-hidden="true"><span>返回</span><span>沙盒</span></span>
      </button>
      <button v-else-if="practice" class="balanced-copy-button" :aria-label="practice.label" @click="returnToLobby">
        <span class="route-label"><span>返回</span><span>{{ practice.origin === 'solo' ? '挑战' : practice.source === '快速入门' ? '入门' : practice.source }}</span></span>
      </button>
      <button v-else-if="exitLabel === '返回赛事'" class="balanced-copy-button" :aria-label="exitLabel" @click="requestExit">
        <span class="route-label" aria-hidden="true"><span>返回</span><span>赛事</span></span>
      </button>
      <button v-else class="balanced-copy-button" :aria-label="tutorial ? '返回教学主线' : l12State.room?.sandbox ? '返回测试沙盒' : '返回大厅'" @click="requestExit"><span class="route-label" aria-hidden="true"><span>返回</span><span>{{ tutorial ? '教学' : l12State.room?.sandbox ? '沙盒' : '大厅' }}</span></span></button>
      <button v-if="!sample && !l12State.spectating && game.phase !== 'GameOver'" class="surrender"
        :disabled="surrenderDisabled" @click="routeDecision = 'surrender'">投降</button>
    </div></BattleDockPortal>
    <BattleSessionDialog v-if="confirmation" v-bind="confirmation" @cancel="routeDecision = null" @accept="confirmRouteDecision" />
    <VariantViewport :variant="!!game.variant">
      <GameBoard :key="game.matchId" :game="game" :read-only="l12State.spectating" :spectator-live-view="l12State.spectating" :referee-live-view="l12State.spectating && l12State.observerView === 'referee'" :gm-placement="gmPlacement" :gm-panel-open="gmPanelOpen"
        @gm-placement-resolved="gmPlacement = null" @settings="openBattleSettings"
        @presentation-change="battlePresentationListener" />
      <BattleOverlayPortal v-if="SampleControls && sample && tutorial" force>
        <SampleControls :key="game.matchId" :game="game" :tutorial="tutorial" :target="sample"
          :busy="Boolean(tutorialTransition || settingsOpen)" :presenting="tutorialPresentationBusy"
          @restart="leaveSample(true)" @exit="leaveSample()" />
      </BattleOverlayPortal>
      <SoloResult v-if="soloResult && tutorial" :result="soloResult" :key="game.matchId"
        :busy="Boolean(tutorialTransition || l12State.pendingAction || l12State.status !== 'online')"
        @exit="exitTutorialMainline" @related="viewRelated" @retry="beginTutorialHandoff(tutorial.lessonId)" />
      <TutorialTrial :solo="practice?.origin === 'solo'" :practice-label="practice?.label" v-if="!soloResult && !sample && tutorial && game.phase !== 'GameOver' && (standalone || tutorial.lessonId === 'command' || campaignResult || tutorial.stepId === 'response-retry')" :key="game.matchId"
        :tutorial="tutorial" :game="game"
        :busy="Boolean(tutorialTransition || l12State.pendingAction || tutorialPresentationBusy || l12State.status !== 'online')"
        :recorded="receiptReady" :wrong-row="lateralMove" :unsaved="tutorialProgressUnsaved" :retry="tutorialProgressRetryRequired"
        @save="retryTutorialProgressSave" @play="beginTutorialHandoff" @exit="exitTutorialMainline" />
      <TutorialGuidanceOverlay v-if="!soloResult && !sample && tutorial && !standalone && tutorial.lessonId !== 'command' && !campaignResult && tutorial.stepId !== 'response-retry'" :tutorial="tutorial" :game="game"
        :busy="Boolean(tutorialTransition || l12State.pendingAction)" :presentation-busy="tutorialPresentationBusy"
        :unsaved-progress="tutorialProgressUnsaved" @retry-progress-save="retryTutorialProgressSave"
        :progress-retry-required="tutorialProgressRetryRequired"
        :accepted-handoff-identity="acceptedTutorialHandoffIdentity"
        :connected="l12State.status === 'online' && (tutorial.lessonId !== 'response' || l12State.recoveryPhase === 'snapshot-acknowledged')"
        @continue-mainline="continueTutorialMainline" @restart-scene="restartTutorialScene" @exit-tutorial="exitTutorialMainline('quit')" />
      <!-- A sandbox match always exposes the panel: sandboxAction validates permission itself,
           and without an entry the creator had no way to drive either side. -->
      <GmPanel v-if="l12State.gmEnabled || l12State.room?.sandbox === true" :game="game"
        :sandbox-mode="l12State.room?.sandbox === true" :initially-open="gmPanelInitiallyOpen"
        @arm-placement="gmPlacement = $event" @open-change="gmPanelOpen = $event" />
      <TournamentRefereePanel v-else-if="l12State.refereeControlsEnabled && l12State.spectating && l12State.observerView === 'referee' && game.phase !== 'GameOver'"
        :game="game" @open-change="gmPanelOpen = $event" />
    </VariantViewport>
    <OsirisVictorySequence v-if="osirisSequencePlaying" :key="osirisSequenceKey"
      @complete="completeOsirisSequence" />
    <BattleOverlayPortal>    <div v-if="settingsOpen" class="battle-settings-mask" @click.self="closeBattleSettings">
      <L12SettingsModal @close="closeBattleSettings" @feedback="openBattleFeedback">
        <template #actions><div v-if="canMatchWhileSpectating" class="spectator-matchmaking-entry"><b>匹配</b><button type="button" @click="openSpectatorMatchmaking">{{ l12State.matchmaking?.queued ? '管理匹配' : '排队匹配' }}</button></div></template>
      </L12SettingsModal>
    </div></BattleOverlayPortal>
    <BattleOverlayPortal><div v-if="spectatorMatchmakingOpen && canMatchWhileSpectating" class="battle-settings-mask" :style="{ zIndex: 2147483647 }" @click.self="closeSpectatorMatchmaking">
      <section ref="spectatorMatchmakingDialog" class="spectator-matchmaking-dialog" role="dialog" aria-modal="true" aria-labelledby="spectator-matchmaking-title" @keydown="onSpectatorMatchmakingKeydown">
        <header><h2 id="spectator-matchmaking-title">边观战边匹配</h2><button type="button" aria-label="返回观战" @click="closeSpectatorMatchmaking">返回观战</button></header>
        <div class="spectator-matchmaking-scroll"><MatchmakingPanel matchmaking-only :overlay-target="spectatorMatchmakingDialog || undefined" /></div>
      </section>
    </div></BattleOverlayPortal>

    <Transition name="fade">
      <button v-if="l12State.notice" class="toast" @click="l12State.notice = ''">{{ l12State.notice }}</button>
    </Transition>

    <BattleOverlayPortal>    <Transition name="fade">
      <button v-if="!soloResult && game.phase === 'GameOver' && gameOverPresentationReady && !osirisSequencePlaying && gameOverMinimized" class="game-over-restore" type="button" @click="gameOverMinimized = false">恢复对局结果</button>
    </Transition>
    <Transition name="fade">
      <div v-if="!soloResult && game.phase === 'GameOver' && gameOverPresentationReady && !osirisSequencePlaying && !gameOverMinimized" class="game-over"
        :class="{ 'with-report': reportEnabled, neutral: game.winner == null || l12State.spectating, loss: !l12State.spectating && game.winner != null && sideOf(game, game.winner) !== sideOf(game, game.you) }"
        data-ui-contract="manual-game-over-exit" role="dialog" aria-modal="true" aria-label="对局结果">
        <button class="game-over-minimize" type="button" aria-label="最小化对局结果" @click="gameOverMinimized = true">—</button>
        <BattleResult v-if="reportEnabled" :key="game.matchId" :game="game" :reason="playerFacingWinnerReason"
          :can-practice="!!practiceSnapshot" @practice="practiceMatchDeck"
          :skip-intro="minimizedReportId === game.matchId"
          :title="gameOverTitle(game, false, Boolean(agreedDraw))"
          :mode="settlement || l12State.room?.options?.matchModeId === 'ranked' ? '排位匹配' : game.tournamentId ? '赛事对局' : l12State.room?.sandbox ? '测试沙盒' : '对局结算'">
          <template #rank>
            <section v-if="settlement" class="ranked-result" :class="{ withheld: rewardWithheld }">
              <b>{{ settlement.faction }}{{ inPlacement ? '' : ' · ' + (rewardWithheld ? settlement.tierBefore : settlement.tierAfter) }}</b>
              <strong v-if="settlement.rewardStatus === 'held'">排位收益待审核，暂未计分或计入战绩。可在处置通知中申诉。</strong>
              <strong v-else-if="settlement.rewardStatus === 'voided'">本局排位收益已作废，请查看处置通知及判罚历史。</strong>
              <strong v-else-if="inPlacement">定级 {{ settlement.placementPlayed }}/{{ settlement.placementRequired }}</strong>
              <template v-else>
                <strong class="result-score">七曜值<i :class="{ positive: settlement.delta > 0, negative: settlement.delta < 0 }">{{ settlement.delta > 0 ? '+' : '' }}{{ settlement.delta.toLocaleString() }}</i></strong>
                <details v-if="settlement.components.length && !inPlacement && !rewardWithheld" @keydown.esc="($event.currentTarget as HTMLDetailsElement).open = false">
                  <summary>结算明细</summary>
                  <div tabindex="0">
                    <span>{{ settlement.before.toLocaleString() }} → {{ settlement.after.toLocaleString() }}</span>
                    <span v-for="item in settlement.components" :key="item.kind">{{ item.label }} <i :class="{ positive: item.value > 0, negative: item.value < 0 }">{{ item.value > 0 ? '+' : '' }}{{ item.value.toLocaleString() }}</i></span>
                  </div>
                </details>
                <span v-else>{{ settlement.after.toLocaleString() }}</span>
              </template>
            </section>
          </template>
          <button class="result-return" type="button" @click="returnToLobby">{{ l12State.room?.sandbox ? '返回测试沙盒' : game.tournamentCode ? '返回赛事' : '返回大厅' }}</button>
        </BattleResult>
        <template v-else>
          <p>{{ gameOverTitle(game, l12State.spectating, Boolean(agreedDraw)) }}</p>
          <strong v-if="tutorial?.lessonId === 'breach' && game.winner === game.you">两张食铁兽各进攻了一次。迦具土的血量归零了。</strong>
          <strong v-else-if="tutorial?.lessonId === 'last-stand' && game.players[game.you]?.master.hp === 0">最后 1 点血耗尽了。反击要等到进攻后，救不了这一击。</strong>
          <strong v-else>{{ playerFacingWinnerReason }}</strong>

          <button v-if="!practice && tutorial?.lessonId === 'breach' && game.winner === game.you"
            :disabled="Boolean(!receiptReady || tutorialTransition || l12State.pendingAction)" @click="beginTutorialHandoff('deploy')">第二幕 · 赶到前排</button>
          <template v-if="!practice && campaignResult && (tutorialProgressUnsaved || tutorialProgressRetryRequired)">
            <p role="status">{{ tutorialProgressRetryRequired ? '尚未确认本段进度。' : '进度仅保留在当前页面，刷新后可能丢失。' }}</p>
            <button @click="retryTutorialProgressSave">{{ tutorialProgressRetryRequired ? '重新核对进度' : '重试保存' }}</button>
          </template>
          <button v-if="campaign" :disabled="Boolean(tutorialTransition || l12State.pendingAction)"
            @click="restartTutorialScene">重试这一幕</button>
          <p v-if="practice?.origin === 'solo'">自由练习 · 不计挑战成绩</p>
          <button v-if="practice" class="result-return" :disabled="Boolean(tutorialTransition || l12State.pendingAction)" @click="returnToLobby">{{ practice.label }}</button>
          <button v-else class="result-return" :disabled="tutorialFinaleExitBlocked" @click="returnToLobby">{{ tutorial?.lessonId === 'finale' && tutorial.status === 'completed' ? '完成教学' : tutorial ? '返回教学' : l12State.room?.sandbox ? '返回测试沙盒' : '返回大厅' }}</button>
        </template>
      </div>
    </Transition>
</BattleOverlayPortal>
  </div>
  <main v-else-if="tutorialTransition" class="missing-game" data-tutorial-handoff="true" role="status" aria-live="polite"><h1 class="l12-waiting">正在进入下一步</h1><p>{{ tutorialTransitionSlow ? '场面衔接尚未完成，正在等待服务器确认。' : '向导正在为下一段练习准备新的场面…' }}</p><button type="button" @click="exitTutorialMainline()">{{ tutorialTransition.sample ? '返回沙盒' : tutorialTransition.practice?.label ?? '退出到教学页' }}</button></main>
  <main v-else-if="l12State.matchFound" ref="gamePageRoot" tabindex="-1" class="missing-game" data-state="matching" role="status" aria-live="polite"><h1 class="l12-waiting">匹配成功</h1><p>正在同步对局，请稍候……</p></main>
  <main v-else ref="gamePageRoot" tabindex="-1" class="missing-game" :data-state="missingGameState.kind" role="status" aria-live="polite">
    <small>{{ missingGameState.kind === 'waiting' ? 'TOURNAMENT ROOM' : missingGameState.kind === 'loading' ? 'LOADING' : 'LOAD FAILED' }}</small>
    <h1 :class="{ 'l12-waiting': missingGameState.kind === 'loading' }">{{ missingGameState.title }}</h1>
    <p>{{ missingGameState.detail }}</p>
    <div>
      <button v-if="missingGameState.kind !== 'waiting'" :disabled="loadRetrying" @click="retryGameLoad">{{ loadRetrying ? '正在同步…' : '重新同步' }}</button>
      <button @click="returnToLobby">返回赛事/大厅</button>
    </div>
  </main>
</template>

<style scoped>
.battle-action-status {
  position: fixed;
  top: max(10px, env(safe-area-inset-top));
  left: 50%;
  transform: translateX(-50%);
  z-index: var(--l12-battle-fixed-controls-z, 5100);
  pointer-events: none;
  user-select: none;
  white-space: nowrap;
  font-size: clamp(12px, 1.25vw, 14px);
  font-weight: 700;
  line-height: 1.4;
  color: #bcf2db;
  border-radius: 0;
}
/* The inline status is already in the decision area, next to the locked
   action. Do not cover the mobile clock with a second copy. */
html[data-l12-mobile=true] #l12-landscape-teleports:has(.inline-prompt-controls) > .battle-action-status {
  display:none;
}
/* The landscape host enables pointer events on direct children. Never intercept a press. */
#l12-landscape-teleports > .battle-action-status { pointer-events: none; }
.battle-action-status:not(:empty) { background: #0a191bee; padding: 4px 10px; box-shadow: inset 0 0 0 1px #427664; }
.battle-action-status.waiting:not(:empty) { color: #ffe7ac; box-shadow: inset 0 0 0 1px #ad884b; }
@media (max-width: 900px) {
  .game-page:not(:has(.mobile-landscape-board)) .battle-action-status { top: 54px; }
}

:global(html:has(.variant-width-note) .battle-route-controls) {gap:12px;flex-wrap:wrap;max-width:calc(100vw - 24px)}
:global(html:has(.variant-width-note) .battle-route-controls button) {min-height:44px;min-width:68px;padding:6px 9px!important;font-size:14px!important}
.battle-route-controls{position:fixed;z-index:var(--l12-battle-fixed-controls-z,5100);top:12px;right:14px;display:flex;align-items:center;gap:7px;padding:6px;border:1px solid #445057;background:#080d11e8;box-shadow:0 8px 24px #000}.battle-route-controls>span{display:flex;align-items:center;gap:6px;padding:0 7px;color:#b76570;font-size:14px;font-weight:900}.battle-route-controls>span.online{color:#58c99a}.battle-route-controls i{width:7px;height:7px;border-radius:50%;background:currentColor;box-shadow:0 0 7px currentColor}.battle-route-controls button{padding:7px 10px;border:1px solid #57636a;background:#121a20;color:#fff;font-size:14px;font-weight:900;text-align:center;text-wrap:balance;word-break:break-all}.battle-route-controls .surrender{border-color:#7f343e;background:#321219;color:#f2b6bc}.battle-route-controls .route-label,.battle-route-controls .route-label>span{display:inline;padding:0;color:inherit;font:inherit;line-height:inherit}
.battle-settings-button{position:fixed;z-index:1600;left:12px;bottom:12px;display:grid;width:48px;height:48px;place-items:center;border:1px solid #59666b;background:#080d11ed;box-shadow:0 8px 24px #000;color:#e8d183;font-size:19px}.battle-settings-button span{position:absolute;left:100%;bottom:0;padding:4px 7px;border:1px solid #38454b;background:#080d11ed;color:#9da8a8;font-size:14px;letter-spacing:.12em}.battle-settings-mask{position:fixed;z-index:4000;inset:0;display:grid;place-items:center;padding:18px;background:var(--l12-scrim-modal,rgba(1,4,7,.86));backdrop-filter:blur(8px)}
.battle-ranked-ticker{position:fixed;z-index:1500;top:8px;left:50%;width:min(760px,calc(100vw - 430px));transform:translateX(-50%)}
.game-over {
  /* The result covers the entire viewport. Keep its edges fixed during entry. */
  animation-name:l12-fade-in;
  --result-color:#f1d08a;
  --result-glow:rgb(158 114 49 / .17);
  box-sizing:border-box;
  padding:20px;
  grid-template-columns:minmax(0,min(94%,580px));
  place-content:safe center;
  justify-items:center;
  overflow:auto;
  background:radial-gradient(ellipse at 50% 43%,var(--result-glow),transparent 56%),linear-gradient(#03090dd9,#040b10f2);
  font-variant-numeric:tabular-nums;
}
.game-over.loss { --result-color:#eeb3a3; --result-glow:rgb(150 61 56 / .2) }
.game-over.neutral { --result-color:#b9dddf; --result-glow:rgb(55 126 141 / .19) }
.game-over > p {
  display:flex;align-items:center;justify-content:center;gap:.3em;
  width:100%;font-family:inherit;font-size:clamp(36px,5vw,68px);font-weight:800;
  line-height:1.15;letter-spacing:.12em;color:var(--result-color);
  overflow-wrap:anywhere;text-shadow:0 2px 12px #040809;
}
.game-over > p::before,.game-over > p::after {
  content:'';flex:1;min-width:12px;max-width:115px;height:1px;
  background:linear-gradient(90deg,transparent,currentColor);opacity:.7;
}
.game-over > p::after { transform:rotate(180deg) }
.game-over > strong { max-width:100%;font-size:17px;line-height:1.5;color:#d3dad9;overflow-wrap:anywhere }
.game-over > button:not(.game-over-minimize) {
  min-width:168px;min-height:44px;margin:0;
  border:1px solid #81939469;background:#182b33;color:#e5eded;
  font-size:16px;font-weight:800;
}
.game-over > .result-return:nth-of-type(2) {
  border-color:#f6d9948c;background:linear-gradient(160deg,#ffe5a0,#c29a50);
  color:#211b10;box-shadow:inset 0 1px #fff4c688,0 2px 5px #0007;
}
.game-over :is(button,summary):focus-visible { outline:2px solid #86e1dc;outline-offset:2px }
.game-over button:enabled:hover { filter:brightness(1.09) }
.game-over button:disabled { opacity:.55 }

.game-over.with-report {
  display:block; container-type:size; padding:0!important; background:#040e1599;
  overflow:auto; backdrop-filter:none; animation:none;
}
.game-over.with-report .result-return {
  margin:0; min-height:clamp(42px,6.5cqh,72px); padding:0 3px;
  color:#d7e3e4; background:linear-gradient(#263c4699,#14293355); border:1px solid #728c8f90; font-size:1.05em;
}
@container (max-height:500px) and (orientation:landscape) { .game-over.with-report .result-return { min-height:34px } }
.game-over.with-report .game-over-minimize {
  display:block; position:absolute; top:6px; right:8px; z-index:4; margin:0;
  min-width:36px; min-height:32px; padding:0 6px; color:#d9e5e4; background:#142329aa;
}
.ranked-result {
  display:flex; flex-wrap:wrap; align-items:center; gap:.3em 1em; text-align:left;
  font-size:.91em; color:#b8cacc; overflow-wrap:anywhere;
}
.ranked-result.withheld{font-size:max(12px,.86em);line-height:1.32;max-height:14cqh;overflow:auto;gap:.15em .6em}
@container (max-height:500px) and (orientation:landscape) {
  .ranked-result.withheld b { display:none }
}
.ranked-result>details { margin-inline-start:auto }
.ranked-result .result-score { font-variant-numeric:tabular-nums }
.ranked-result .result-score i { margin-left:6px }
.ranked-result i { color:#d5d9db;font-style:normal;white-space:nowrap }
.ranked-result i.positive { color:#7adaba }
.ranked-result i.negative { color:#ffa899 }
.ranked-result details span{display:block;color:#bfced0;font-size:14px;text-align:center;line-height:1.6}
.ranked-result details i { display:inline-block;min-width:4.5em;text-align:right;font-weight:700 }
.ranked-result summary { cursor:pointer;color:#e1c285; padding:3px 0 }
.ranked-result details>div {
  position:absolute; z-index:3; bottom:100%; left:0; width:100%; max-height:48cqh; overflow:auto;
  padding:12px; border-top:1px solid #dac083; background:#10232c; box-shadow:0 -6px 18px #0005
}
@media(max-width:900px){.battle-ranked-ticker{top:52px;width:calc(100vw - 20px)}}
.game-over.fade-leave-active, .game-over.fade-leave-active :deep(*) { pointer-events:none !important }
.game-over-minimize{display:none}
.game-over-restore{position:fixed;z-index:var(--l12-z-result,200001);right:20px;bottom:20px;min-height:40px;padding:6px 14px;background:#12242c;color:#f0d188;border:1px solid #ad915c}
.missing-game{box-sizing:border-box;min-height:60vh;display:grid;place-content:center;justify-items:center;gap:12px;padding:32px;text-align:center}.missing-game small{color:var(--muted);font-weight:900;letter-spacing:.14em}.missing-game h1,.missing-game p{margin:0}
.missing-game h1{font-size:clamp(18px,2.2vw,24px);line-height:1.45;text-wrap:balance}
.missing-game p{font-size:14px;line-height:1.65;text-wrap:balance}
.missing-game button{min-height:44px}
@media(max-height:420px){.missing-game{padding:12px;gap:8px}}
.missing-game p{max-width:560px;color:var(--muted)}.missing-game>div{display:flex;gap:10px;justify-content:center;flex-wrap:wrap}.missing-game[data-state="waiting"]{border-top:3px solid var(--accent)}.missing-game[data-state="failed"]{border-top:3px solid var(--danger)}
/* Mobile route geometry lives with the dedicated dock; desktop stays above. */
.battle-settings-mask>.spectator-matchmaking-dialog{width:min(760px,calc(var(--l12-viewport-width,100vw) - 32px));max-height:calc(var(--l12-viewport-height,100vh) - 32px)}
.spectator-matchmaking-dialog :deep(.saved-deck-selector){width:min(760px,calc(var(--l12-viewport-width,100vw) - 32px));max-height:calc(var(--l12-viewport-height,100vh) - 32px)}
.spectator-matchmaking-dialog :deep(.ranked-rules-modal){width:min(760px,calc(var(--l12-viewport-width,100vw) - 32px));height:min(820px,calc(var(--l12-viewport-height,100vh) - 32px));max-height:calc(var(--l12-viewport-height,100vh) - 32px)}
.spectator-matchmaking-entry{display:flex;align-items:center;justify-content:space-between;gap:18px;padding:18px 0;border-bottom:1px solid #ebE6d81a}.spectator-matchmaking-entry button,.spectator-matchmaking-dialog>header button{min-height:44px;padding:10px 16px;border:1px solid #d2b861;background:#221c0d;color:#f6df91;font-weight:900}.spectator-matchmaking-dialog{display:grid;grid-template-rows:auto minmax(0,1fr);width:min(760px,94vw);max-height:90vh;min-height:0;border:1px solid #52606a;background:#101821;color:#f2f0e9}.spectator-matchmaking-dialog>header{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:12px 16px;border-bottom:1px solid #52606a}.spectator-matchmaking-dialog h2{margin:0;font-size:20px}.spectator-matchmaking-scroll{min-height:0;overflow:auto;overscroll-behavior:contain}
.game-page:has(.mobile-landscape-board){inset:0!important;width:100%!important;height:100%!important}
.game-page:has(.mobile-landscape-board) .battle-ranked-ticker{display:none}
</style>
