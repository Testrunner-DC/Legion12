<script setup lang="ts">
import { sideOf, opposingSeat } from '../variantAccess'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { expandedPromptDrawer, promptDockPrototypeEnabled, promptDrawerRect, resolvePromptDock } from './promptDockAdmission'
import { useMobileBattleDock } from './mobileBattleDock'
const mobileDock = useMobileBattleDock()
import { computed, inject, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { Card, DisasterCardView, GameState, Prompt } from '../types'
import { isHorizontalCardType } from '../cardPresentation'
import NoTargetDock from './NoTargetDock.vue'
import LibraryOrder from './LibraryOrder.vue'
import DisasterDraft from './DisasterDraft.vue'
import OpeningFaceoff from './OpeningFaceoff.vue'
import { openingKey, openingIntroDurationMs, openingProgress } from '../openingChannel'
import { captureDialogOpener, handleDialogKeydown, restoreDialogOpener } from '../site/bugFeedbackEntry'
import { canInlineConfirm } from './effectDecisionInline'
import { l12AnimationDuration } from '../audioPreferences'
import { gameAction, l12State, sandboxAction } from '../net'
import CardImage from '../CardImage.vue'
import CounterDock from './CounterDock.vue'
import { passResponse, responseDecision } from './board/responseDecision'
import LibrarySearch from './LibrarySearch.vue'
import GraveyardSelectionPanel from './GraveyardSelectionPanel.vue'
import { graveyardSelection } from './graveyardSelection'
import { librarySelection } from './librarySearch'
import TopCardReveal from './TopCardReveal.vue'
import { decisionKey } from './board/inlineDecision'
import PromptCardCandidate from './PromptCardCandidate.vue'
import PassiveWaitNotice from './PassiveWaitNotice.vue'
import SetupDecisionClock from './SetupDecisionClock.vue'
import { openingDiceLayout } from './openingDiceLayout'
import { landscapeTeleportTarget } from '../mobileViewport'
import { battlefieldTargetIds, battlefieldTargetLabel, canShowCardFace, findBattlefieldTarget } from './battlefieldTargetPresentation'
import { mulliganCopy, promptConsequenceCopy, promptInstructionCopy, promptPaymentCopy, promptSituationCopy, promptSubmissionCopy, responseLayerCopy, responsePassOnly, responseTargetGroups } from './promptPlayerCopy'
import { battleActionActorPresentation, battleActionSelectionRange, battleActionSelectionStatus } from './battleActionPresentation'

const props = withDefaults(defineProps<{
  game: GameState
  mulliganSelectedIds?: string[]
  busy?: boolean
  suppressedPromptId?: string | null
  suppressedPromptIds?: string[]
  suppressDefenseWait?: boolean
  readOnly?: boolean
  inspectorVisible?: boolean
  dockHost?: HTMLElement | null
  dockScale?: number
  mobileLayout?: boolean
  sourceBusy?: boolean
  passiveWaitTarget?: HTMLElement | null
}>(), { mulliganSelectedIds: () => [], busy: false, suppressDefenseWait: false, readOnly: false, inspectorVisible: false, sourceBusy: false })
const emit = defineEmits<{
  mulliganToggle: [id: string]
  mulliganConfirm: []
  mulliganKeepAll: []
  focusCard: [card: Card]
  inspectResponse: [card: Card]
  autoFocusCard: [card: Card | null]
  minimizedChange: [minimized: boolean]
  responseTargetsChange: [ids: string[]]
}>()

const prompt = computed(() => {
  const suppressed = new Set([
    ...(props.suppressedPromptIds ?? []),
    ...(props.suppressedPromptId ? [props.suppressedPromptId] : []),
  ])
  return props.game.prompts?.find(item => !suppressed.has(item.promptId)) ?? null
})
// An owner choice delegated to the board still takes priority over opponent waiting.
const waitingPrompt = computed(() => (props.game.prompts?.length ?? 0) > 0 ? null : props.game.waitingPrompt ?? null)
const sandboxActorIndex = computed(() => {
  if (props.game.variant || !l12State.gmEnabled) return props.game.you
  if (prompt.value) return prompt.value.playerIndex
  if (props.game.phase === 'Mulligan')
    return props.game.players.find(player => !player.mulliganDone)?.playerIndex ?? props.game.activePlayer
  if (props.game.phase === 'Defense' && props.game.pendingDefense)
    return opposingSeat(props.game, props.game.pendingDefense.attackerPlayer)
  return props.game.activePlayer
})
const me = computed(() => props.game.players[sandboxActorIndex.value] ?? props.game.players[props.game.you] ?? props.game.players[0])
const initiativeViewer = computed(() => props.game.players.find(player => player.playerIndex === props.game.you) ?? me.value)
const initiativePlayers = computed(() => props.game.variant ? [
  props.game.players[opposingSeat(props.game, props.game.you)], initiativeViewer.value,
] : [
  ...props.game.players.filter(player => player.playerIndex !== initiativeViewer.value.playerIndex),
  initiativeViewer.value,
])
function openingPlayerIdentity(player: GameState['players'][number]) {
  if (props.readOnly) return player.name || `玩家 ${player.playerIndex + 1}`
  return player.playerIndex === props.game.you ? '你' : player.name || '对方'
}
const isMulliganPhase = computed(() => props.game.phase === 'Mulligan')
const isMulligan = computed(() => !props.readOnly && isMulliganPhase.value && !me.value.mulliganDone)
const waitingDefense = computed(() => !l12State.gmEnabled && !props.suppressDefenseWait && props.game.phase === 'Defense' && props.game.pendingDefense != null && sideOf(props.game, props.game.pendingDefense.attackerPlayer) === sideOf(props.game, props.game.you))
const displayKind = computed(() => prompt.value?.kind ?? waitingPrompt.value?.kind
  ?? (waitingDefense.value ? 'defense-wait' : isMulliganPhase.value ? 'mulligan' : props.game.phase === 'Initiative' ? 'initiative' : ''))
const isDisasterPreparation = computed(() => props.game.phase === 'DisasterPreparation')
const passiveWaiting = computed(() => Boolean(!prompt.value && !isDisasterPreparation.value && !isMulliganPhase.value
  && waitingPrompt.value?.kind !== 'initiative'
  && (waitingPrompt.value || waitingDefense.value)))
const isPreparation = computed(() => isDisasterPreparation.value || ['initiative', 'disaster-ban', 'disaster-pick', 'disaster-reveal', 'mulligan'].includes(displayKind.value))
const isInitiative = computed(() => displayKind.value === 'initiative')
const isDraft = computed(() => isDisasterPreparation.value
  && ['disaster-ban', 'disaster-pick', 'disaster-reveal'].includes(displayKind.value))
const isDisasterChoice = computed(() => ['disaster-ban', 'disaster-pick'].includes(prompt.value?.kind ?? ''))
// D1 step 2a: publish the inline-confirm verdict so the rendering switch can be
// validated against real game state before it takes over the layout.
const inlineConfirmFacts = computed(() => {
  const current = prompt.value
  const sourceId = current?.sourceInstanceId || current?.data?.sourceInstanceId || ''
  const sourceOnField = Boolean(sourceId) && props.game.players.some(player =>
    player.field.some(row => row.some(card => card?.instanceId === sourceId && !card.hidden)))
  const text = current?.data?.effectText?.trim() || current?.text || ''
  return {
    binary: isPureEffectDecision.value,
    sourceOnField,
    sourceBusy: Boolean(props.sourceBusy),
    estimatedLines: Math.max(1, Math.ceil(text.length / 42)),
  }
})
const inlineConfirm = computed(() => canInlineConfirm(inlineConfirmFacts.value))

const visible = computed(() => Boolean(prompt.value || waitingPrompt.value || waitingDefense.value
  || props.game.phase === 'Initiative' || isMulliganPhase.value || isDisasterPreparation.value))
// The overlay stays mounted between prompts, so focus is handed back when it hides.
let promptOpener: HTMLElement | null = null
watch(() => visible.value, (open, wasOpen) => {
  if (open && !wasOpen) { promptOpener = captureDialogOpener(); return }
  if (!open && wasOpen) { void restoreDialogOpener(promptOpener); promptOpener = null }
})
const selected = ref<string[]>([])
function currentValidSelection(values = selected.value) {
  const valid = new Set(prompt.value?.validChoices ?? [])
  return values.filter((choice, index) => valid.has(choice) && values.indexOf(choice) === index)
}
const activeSelected = computed(() => currentValidSelection())
const counterHost = computed(() => props.mobileLayout ? mobileDock?.context : props.dockHost)
// Only shorten an explicit, forced no-target continuation. Optional declines,
// zero legal response timers and prompts with another real option stay intact.
const noTarget = computed(() => {
  const p = prompt.value
  if (!counterHost.value || !visible.value || props.readOnly || !p || p.playerIndex !== sandboxActorIndex.value
    || !['option','active-target'].includes(p.kind) || p.minChoose !== 1 || p.maxChoose !== 1
    || !p.validChoices.includes('mode:none') || p.validChoices.some(id => id !== 'mode:none' && id !== 'skip')
    || p.autoClose || p.data?.placementMode) return
  const text = p.choiceLabels?.['mode:none'] || p.data?.['mode:none'] || ''
  if (!['没有合法目标，继续结算', '没有其他合法目标，继续结算', '没有费用为0的合法军团，继续结算'].includes(text)) return
  const situation = p.presentation?.situation || p.text || ''
  const troops = situation.match(/兵力不高于(\d+)/)?.[1]
  const constraint = troops ? '敌方兵力≤' + troops : text.includes('费用为0') ? '敌方费用为 0' : ''
  return {
    constraint, payment:p.presentation?.paymentStatus === 'pending' ? '费用待支付' : p.presentation?.paymentStatus === 'paid' ? '费用已支付' : '',
    source:p.data?.sourceName || p.presentation?.title || '效果结算',
    cancelLabel:p.validChoices.includes('skip') ? (p.choiceLabels?.skip || p.data?.skip || '取消发动') : '',
  }
})
function resolveNoTarget(id:'mode:none'|'skip') {
  if (noTarget.value && !props.busy && !l12State.pendingAction) resolveChoice(id)
}
const passOnly = computed(() => {
  const p = prompt.value
  if (counterHost.value && visible.value && p && !props.readOnly && p.playerIndex === sandboxActorIndex.value)
    return passResponse(props.game, p)
})
function passResponseWindow() {
  if (passOnly.value && !minimized.value && !props.busy && !l12State.pendingAction) resolveChoice('pass')
}
const counter = computed(() => {
  const p = prompt.value
  if (!counterHost.value || !visible.value || !p || props.readOnly || p.playerIndex !== sandboxActorIndex.value
    || (p.kind !== 'response' && p.kind !== 'response-target')) return
  return responseDecision(props.game, p, activeSelected.value[0])
})
function pickCounter(id: string) {
  const model = counter.value
  if (!model || minimized.value || props.busy || l12State.pendingAction) return false
  if (model.targeting ? !model.layers.some(row => row.id === id) : !model.cards.some(item => item.card.instanceId === id)) return false
  selected.value = [id]
  return true
}
function submitCounter(id: string) {
  const model = counter.value
  if (!model || minimized.value || props.busy || l12State.pendingAction || (id !== model.exit && id !== model.choice)) return
  resolveChoice(id)
}
const hoveredChoice = ref<string | null>(null)
const minimized = ref(false)
const libraryView = ref<InstanceType<typeof LibrarySearch>>()
watch(minimized, folded => {
  if (folded) libraryView.value?.remember()
}, { flush:'sync' })
watch(minimized, folded => {
  if (!folded) libraryView.value?.restore()
}, { flush:'post' })
// Escape never answers a prompt for the player: it only gets the overlay out of
// the way, exactly like the minimise control.  The listener lives on the document
// because the template is also mounted by the visibility contract harness, which
// builds its own binding context and would not define a new template handler.
const PROMPT_FOCUSABLE = 'button:not(:disabled),summary,a[href],input:not(:disabled),select:not(:disabled),textarea:not(:disabled),[tabindex]:not([tabindex="-1"])'
// A replacement prompt can arrive while the player is answering a draw or
// inspecting a card. No background focus, Tab trap or Escape handling then.
function promptCovered() {
  return Boolean(document.querySelector('dialog[open],.battle-modal-mask,.mobile-card-inspector,.mobile-record-overlay,.mobile-trial-ability-dialog,.master-overlay:not(.minimized),.graveyard-overlay:not(.minimized),.faction-effect-overlay:not(.minimized)'))
}
function onPromptKeydown(event: KeyboardEvent) {
  if (event.defaultPrevented || !visible.value || minimized.value || promptCovered()) return
  const panel = document.querySelector<HTMLElement>('.l12-prompt-overlay :is(.prompt-panel,.order-stage,.library-stage,.grave-stage,.reveal-stage,.mulligan-stage,.disaster-stage)')
  if (event.key === 'Tab' && panel) {
    // Deliberately non-modal: card inspection stays available while deciding, so
    // the dialog only keeps Tab from escaping to the page behind it.
    const targets = Array.from(panel.querySelectorAll<HTMLElement>(PROMPT_FOCUSABLE))
      .filter(element => element.getClientRects().length > 0 && getComputedStyle(element).visibility !== 'hidden')
    if (targets.length) {
      const first = targets[0], last = targets[targets.length - 1]
      const active = document.activeElement as HTMLElement | null
      if (!event.shiftKey && (active === last || !panel.contains(active))) { event.preventDefault(); first.focus() }
      else if (event.shiftKey && (active === first || !panel.contains(active))) { event.preventDefault(); last.focus() }
    }
    return
  }
  handleDialogKeydown(event, panel, minimizePrompt)
}
const expandButton = ref<HTMLElement | null>(null)
let focusBeforePrompt: HTMLElement | null = null
async function minimizePrompt() {
  minimized.value = true
  await nextTick()
  if (promptCovered()) return
  if (counter.value || passOnly.value || noTarget.value) counterHost.value?.querySelector<HTMLElement>('.counter-restore,.no-target .resume')?.focus()
  else expandButton.value?.focus()
}
async function expandPrompt() {
  minimized.value = false
  await nextTick()
  if (promptCovered()) return
  if (counter.value || passOnly.value || noTarget.value) counterHost.value?.querySelector<HTMLElement>('.counter-fold,.no-target header button')?.focus()
  document.querySelector<HTMLElement>('.l12-prompt-overlay :is(.prompt-minimize,.library-fold,.grave-fold,.reveal-fold)')?.focus()
}
// Give the dialog a neutral starting point. Focusing an option here would preview it.
watch([() => prompt.value?.promptId, visible, minimized, isMulligan], async () => {
  if (!visible.value || minimized.value || (!prompt.value && !isMulligan.value && !isDraft.value) || typeof document === 'undefined') return
  await nextTick()
  const panel = document.querySelector<HTMLElement>('.l12-prompt-overlay :is(.prompt-choice-panel,.order-stage,.library-stage,.grave-stage,.reveal-stage,.mulligan-stage,.disaster-stage)')
  if (panel && !panel.contains(document.activeElement) && !promptCovered())
    panel.focus({ preventScroll: true })
}, { immediate: true })
watch(visible, async (open, wasOpen) => {
  if (open && !wasOpen)
    focusBeforePrompt = (typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null)
  else if (!open && wasOpen) {
    await nextTick()
    if (focusBeforePrompt?.isConnected && !promptCovered()) focusBeforePrompt.focus()
    focusBeforePrompt = null
  }
})
const placementTop = ref<string[]>([])
const placementBottom = ref<string[]>([])
const placementSelected = ref<string | null>(null)
const draggedChoice = ref<string | null>(null)
const placementOrder = ref<string[]>([])
const animatedRolls = ref([1, 1])
const diceSettled = ref(false)
const diceAnimationReadyToSettle = ref(false)
const openingIntroSkipped = ref(false)
const initiativeResolutionMessage = ref('')
const openingStage = ref<HTMLElement | null>(null)
const openingLayout = ref(openingDiceLayout(1280, 720))
let openingResizeObserver: ResizeObserver | undefined
function measureOpeningLayout() {
  const stage = openingStage.value
  if (stage && stage.clientWidth > 0 && stage.clientHeight > 0)
    openingLayout.value = openingDiceLayout(stage.clientWidth, stage.clientHeight, window.innerWidth)
}
watch(openingStage, stage => {
  openingResizeObserver?.disconnect()
  if (!stage) return
  measureOpeningLayout()
  openingResizeObserver = new ResizeObserver(measureOpeningLayout)
  openingResizeObserver.observe(stage)
}, { flush: 'post' })
const openingChannel = inject(openingKey, null)
const arrival = computed(() => {
  const run = openingChannel?.run
  return !props.readOnly && run?.matchId === props.game.matchId && props.game.phase === 'Initiative' ? run : null
})
const entryOffset = ref(0)
watch([openingStage, arrival, diceSettled, openingIntroSkipped], ([stage, run, settled, skipped], _, onCleanup) => {
  if (!run || !stage) return
  run.settled = settled
  run.skipped = skipped
  run.stage = stage
  onCleanup(() => { if (run.stage === stage) run.stage = null })
}, { flush: 'post' })
let diceTimer: ReturnType<typeof setInterval> | null = null
let diceSettleTimer: ReturnType<typeof setTimeout> | null = null
const autoCloseRemainingMs = ref(0)
let autoCloseTimer: ReturnType<typeof setTimeout> | null = null
let autoCloseBaselineAt = 0
let autoCloseBaselineMs = 0
const autoCloseSeconds = computed(() => Math.max(0, Math.ceil(autoCloseRemainingMs.value / 1000)))
const autoCloseMessage = computed(() => prompt.value?.autoClose
  ? `当前没有有效响应，将在 ${autoCloseSeconds.value} 秒后自动关闭` : '')
function updateAutoCloseCountdown() {
  autoCloseRemainingMs.value = Math.max(0,
    autoCloseBaselineMs - (performance.now() - autoCloseBaselineAt))
  if (autoCloseRemainingMs.value > 0)
    autoCloseTimer = setTimeout(updateAutoCloseCountdown, 100)
  else autoCloseTimer = null
}
watch(() => prompt.value?.autoClose
  ? `${prompt.value.promptId}:${prompt.value.autoClose.deadlineUtc}:${prompt.value.autoClose.serverNowUtc}` : '', key => {
  if (autoCloseTimer) clearTimeout(autoCloseTimer)
  autoCloseTimer = null
  if (!key || !prompt.value?.autoClose) { autoCloseRemainingMs.value = 0; return }
  autoCloseBaselineMs = Math.max(0, Date.parse(prompt.value.autoClose.deadlineUtc)
    - Date.parse(prompt.value.autoClose.serverNowUtc))
  autoCloseBaselineAt = performance.now()
  updateAutoCloseCountdown()
}, { immediate: true })
const dieFaces = ['⚀', '⚁', '⚂', '⚃', '⚄', '⚅']
function dieFace(value: number) { return dieFaces[Math.max(1, Math.min(6, value)) - 1] }
function startInitiativeDice(elapsed = 0, skipped = false) {
  if (diceTimer) clearInterval(diceTimer)
  if (diceSettleTimer) clearTimeout(diceSettleTimer)
  diceSettled.value = false
  diceAnimationReadyToSettle.value = false
  openingIntroSkipped.value = false
  const duration = l12AnimationDuration(openingIntroDurationMs)
  if (skipped || duration <= 0) {
    openingIntroSkipped.value = true
    diceAnimationReadyToSettle.value = true
    settleInitiativeDice()
    return
  }
  diceTimer = setInterval(() => { animatedRolls.value = [1 + Math.floor(Math.random() * 6), 1 + Math.floor(Math.random() * 6)] }, 90)
  diceSettleTimer = setTimeout(() => {
    diceSettleTimer = null
    diceAnimationReadyToSettle.value = true
    settleInitiativeDice()
  }, duration - elapsed)
}

function hasAuthoritativeInitiativeRolls() {
  return props.game.players.length > 0 && props.game.players.every(player => {
    const value = props.game.initiativeRolls[player.playerIndex]
    return Number.isInteger(value) && value >= 1 && value <= 6
  })
}
function settleInitiativeDice() {
  if (!hasAuthoritativeInitiativeRolls()) return false
  if (diceTimer) clearInterval(diceTimer)
  if (diceSettleTimer) clearTimeout(diceSettleTimer)
  diceTimer = null
  diceSettleTimer = null
  animatedRolls.value = [...props.game.initiativeRolls]
  diceSettled.value = true
  return true
}
function skipOpeningIntro() {
  openingIntroSkipped.value = true
  diceAnimationReadyToSettle.value = true
  settleInitiativeDice()
}
function initiativeWinnerText() {
  if (!diceSettled.value) return '双方掷骰中'
  const winner = props.game.players.find(player => player.playerIndex === props.game.diceWinner)
  if (props.game.variant && props.game.diceWinner !== props.game.you)
    return (winner?.name || '对方') + '取得先后攻选择权'
  if (props.game.diceWinner === props.game.you) return '你取得先后攻选择权'
  return `${props.readOnly ? (winner?.name || `玩家 ${props.game.diceWinner + 1}`) : '对方'}取得先后攻选择权`
}
function initiativeResultText() {
  const chooser = props.game.players.find(player => player.playerIndex === props.game.diceWinner)
  const role = props.game.firstPlayer === props.game.diceWinner ? '先攻' : '后攻'
  if (!props.readOnly) return sideOf(props.game, props.game.firstPlayer) === sideOf(props.game, props.game.you) ? '你是先手' : '你是后手'
  const actor = props.readOnly ? (chooser?.name || `玩家 ${props.game.diceWinner + 1}`)
    : props.game.diceWinner === props.game.you ? '你' : '对方'
  return `${actor}选择${role}`
}

type InitiativeLifecycleSnapshot = { matchId: string; phase: GameState['phase'] }
type InitiativeLifecycleCallbacks = {
  clearResult: () => void
  showResult: () => void
  stopDice: () => void
  startEntry: () => void
}
type InitiativeLifecycleTimers = {
  set: (callback: () => void, delay: number) => unknown
  clear: (handle: unknown) => void
}
function createInitiativeLifecycle(callbacks: InitiativeLifecycleCallbacks, timers: InitiativeLifecycleTimers) {
  let resultTimer: unknown = null
  function clearResult() {
    if (resultTimer !== null) timers.clear(resultTimer)
    resultTimer = null
    callbacks.clearResult()
  }
  function transition(next: InitiativeLifecycleSnapshot, previous?: InitiativeLifecycleSnapshot) {
    const matchChanged = Boolean(previous && next.matchId !== previous.matchId)
    if (!previous || matchChanged) {
      clearResult()
      callbacks.stopDice()
      if (next.phase === 'Initiative') callbacks.startEntry()
      return
    }
    if (previous.phase === 'Initiative' && next.phase !== 'Initiative') {
      callbacks.stopDice()
      callbacks.showResult()
      resultTimer = timers.set(() => {
        resultTimer = null
        callbacks.clearResult()
      }, 650)
      return
    }
    if (next.phase !== 'Initiative') callbacks.stopDice()
    else if (previous.phase !== 'Initiative') callbacks.startEntry()
  }
  function dispose() {
    if (resultTimer !== null) timers.clear(resultTimer)
    resultTimer = null
  }
  return { transition, dispose }
}
function stopInitiativeDice() {
  if (diceTimer) clearInterval(diceTimer)
  if (diceSettleTimer) clearTimeout(diceSettleTimer)
  diceTimer = null
  diceSettleTimer = null
}
const initiativeLifecycle = createInitiativeLifecycle({
  clearResult: () => { initiativeResolutionMessage.value = '' },
  showResult: () => { initiativeResolutionMessage.value = initiativeResultText() },
  stopDice: stopInitiativeDice,
  startEntry: () => {
    const run = arrival.value
    entryOffset.value = openingProgress(run, l12AnimationDuration(openingIntroDurationMs))
    if (run) run.offset = entryOffset.value
    startInitiativeDice(entryOffset.value, run?.skipped)
  },
}, {
  set: (callback, delay) => setTimeout(callback, delay),
  clear: handle => clearTimeout(handle as ReturnType<typeof setTimeout>),
})
watch(() => [props.game.matchId, props.game.phase] as const, ([matchId, phase], previous) => {
  initiativeLifecycle.transition({ matchId, phase }, previous
    ? { matchId: previous[0], phase: previous[1] } : undefined)
}, { immediate: true })
// A reconnect can return inside the same short final countdown shown by
// SetupDecisionClock. Do not spend those seconds replaying the entrance.
watch([() => props.game.phase, () => l12State.rankedClock, () => props.game.matchId], ([phase, clock]) => {
  if (phase !== 'Initiative' || props.readOnly || !clock || clock.paused || clock.operationLimitMs <= 0 || diceSettled.value) return
  const me = clock.players.find(entry => entry.acting && entry.playerIndex === props.game.you)
  if (me && me.operationRemainingMs - Math.max(0, Date.now() - clock.receivedAtMs) <= 10000) skipOpeningIntro()
}, { immediate: true })
watch(() => props.game.initiativeRolls.join(','), () => {
  if (diceAnimationReadyToSettle.value) settleInitiativeDice()
  else if (diceSettled.value && hasAuthoritativeInitiativeRolls()) animatedRolls.value = [...props.game.initiativeRolls]
})
onBeforeUnmount(() => {
  openingResizeObserver?.disconnect()
  emit('autoFocusCard', null)
  stopInitiativeDice()
  initiativeLifecycle.dispose()
  if (autoCloseTimer) clearTimeout(autoCloseTimer)
  window.removeEventListener('resize', measureOpeningLayout)
  document.removeEventListener('keydown', onPromptKeydown)
})
onMounted(() => {
  window.addEventListener('resize', measureOpeningLayout)
  document.addEventListener('keydown', onPromptKeydown)
})

watch(() => JSON.stringify([
  props.game.phase === 'DisasterPreparation'
    ? [props.game.matchId, props.game.you, prompt.value?.kind, prompt.value?.playerIndex,
      props.game.waitingPrompt?.kind, props.game.waitingPrompt?.playerIndex, props.readOnly] : null,
  prompt.value?.promptId ?? '',
  prompt.value?.activationId ?? '',
  prompt.value?.step ?? -1,
  prompt.value?.createdRevision ?? -1,
  prompt.value?.validChoices ?? [],
  props.game.phase,
  me.value.mulliganDone,
]), () => {
  selected.value = []
  hoveredChoice.value = null
  minimized.value = false
  placementTop.value = []
  placementBottom.value = []
  placementSelected.value = null
  draggedChoice.value = null
  placementOrder.value = (prompt.value?.validChoices ?? []).filter(id => id !== 'skip')
}, { immediate: true })
watch(minimized, value => emit('minimizedChange', value), { immediate: true })
const responseTargetIds = computed(() => {
  if (!visible.value || !prompt.value) return []
  const data = prompt.value.data
  const keys = prompt.value.kind === 'response-target'
    ? (activeSelected.value.length ? activeSelected.value : prompt.value.validChoices).map(id => `${id}:responseTargetIds`)
    : ['responseTargetIds']
  const ids = new Set<string>()
  for (const key of keys) {
    try {
      const parsed: unknown = JSON.parse(data?.[key] ?? '[]')
      if (Array.isArray(parsed)) for (const id of parsed) if (typeof id === 'string') ids.add(id)
    } catch { /* Malformed optional presentation metadata grants no highlight. */ }
  }
  // Only currently public battlefield cards and morale resources may be highlighted.
  // IDs are supplied by the server's response presentation, never inferred here.
  for (const id of activeSelected.value) ids.add(id)
  const field = battlefieldTargetIds(props.game, ids)
  const morale = props.game.players.flatMap(player => player.morale)
    .filter(resource => ids.has(resource.instanceId)).map(resource => resource.instanceId)
  return [...new Set([...field, ...morale])]
})
watch(responseTargetIds, ids => emit('responseTargetsChange', ids), { immediate: true })
onBeforeUnmount(() => emit('responseTargetsChange', []))

function sendAction(command: Record<string, unknown>, actingPlayerIndex = prompt.value?.playerIndex ?? sandboxActorIndex.value) {
  if (props.busy) return
  if (l12State.gmEnabled) sandboxAction(actingPlayerIndex, command)
  else gameAction(command)
}

function allCards(): Card[] {
  const zoneCards = props.game.players.flatMap(player => [
    ...(player.hand ?? []), ...player.field.flat().filter(Boolean) as Card[], ...(player.graveyard ?? []),
    ...(player.relic ? [player.relic] : []), ...(player.resolving ?? []),
  ])
  return [
    ...zoneCards,
    ...(props.game.activeDisaster ? [props.game.activeDisaster] : []),
    ...(props.game.bannedDisasters ?? []),
    ...(props.game.removedDisasters ?? []),
    ...(props.game.revealedDisasters ?? []),
    ...(props.game.chosenDisasters ?? []).filter(isVisibleDisasterCard),
  ]
}
function disasterEventOwner(card: Card, type: string, fallback: string) {
  const event = props.game.recentEvents?.find(item => item.type === type && item.cards?.some(entry => entry.instanceId === card.instanceId))
  return event?.playerIndex === undefined || event.playerIndex === null
    ? fallback
    : `${event.playerIndex === props.game.you ? '你' : '对方'}选用`
}
function isVisibleDisasterCard(card: DisasterCardView): card is Card {
  return !card.hidden && Boolean(card.cardId && card.name && card.cardType)
}
function disasterOwnerLabel(card: DisasterCardView) {
  if (card.ownerIndex === undefined || card.ownerIndex < 0) return '玩家已选用'
  return `${card.ownerIndex === props.game.you ? '你' : '对方'}选用`
}
const disasterHistory = computed(() => [
  {
    key: 'banned', label: '已禁用', entries: (props.game.bannedDisasters ?? []).map(card => ({
      card, note: disasterEventOwner(card, 'disaster-banned', '已禁用').replace('选用', '禁用'),
    })),
  },
  {
    key: 'chosen', label: '已选用', entries: [
      ...(props.game.revealedDisasters ?? []).map(card => ({ card, note: '随机公开' })),
      ...(props.game.chosenDisasters ?? []).map(card => ({
        card,
        note: card.hidden ? disasterOwnerLabel(card) : disasterEventOwner(card as Card, 'disaster-selected', disasterOwnerLabel(card)),
      })),
    ],
  },
])
function cardFor(id: string) { return allCards().find(card => card.instanceId === id) }
function isInternalChoiceValue(value: string) {
  const normalized = value.trim().toLowerCase()
  return /^(mode|continuation|action|prompt|activation|stack|effect)(:|[-_])/.test(normalized)
    || /^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/.test(normalized)
}

function withPromptBinding(p: Prompt, command: Record<string, unknown> = {}) {
  return {
    ...command,
    type: 'resolvePrompt',
    promptId: p.promptId,
    activationId: p.activationId,
    sourceInstanceId: p.sourceInstanceId,
    sourceCardId: p.sourceCardId,
    step: p.step,
    createdRevision: p.createdRevision,
    controller: p.controller,
  }
}
function safeChoiceFallback(id: string) {
  if (id === 'skip' || id === 'mode:none' || id === 'no') return '不发动'
  if (id === 'cancel') return '取消'
  if (id === 'pass') return '不响应'
  if (id === 'yes') return '发动'
  const position = prompt.value?.validChoices.indexOf(id) ?? -1
  return position >= 0 ? `效果选项 ${position + 1}` : '效果选项'
}
function naturalChoiceLabel(value: string | undefined, id: string) {
  const normalized = value?.trim()
  return normalized && normalized !== id && !isInternalChoiceValue(normalized) ? normalized : null
}
// Never reconstruct a concealed candidate from cached prompt metadata.
function concealedChoice(id: string) {
  const card = cardFor(id)
  return (card && !canShowCardFace(card)) || prompt.value?.data?.[`${id}:cardId`] === 'hidden-card'
}
function label(id: string) {
  if (concealedChoice(id)) return positionFor(id) || '未公开卡牌'
  if (prompt.value?.kind === 'response-target') return naturalChoiceLabel(prompt.value.data?.[id], id)
    ?? naturalChoiceLabel(prompt.value.choiceLabels?.[id], id) ?? safeChoiceFallback(id)
  const base = naturalChoiceLabel(prompt.value?.choiceLabels?.[id], id)
    ?? cardFor(id)?.name
    ?? naturalChoiceLabel(prompt.value?.data?.[`${id}:name`], id)
    ?? naturalChoiceLabel(prompt.value?.data?.[id], id)
    ?? safeChoiceFallback(id)
  const zone = naturalChoiceLabel(prompt.value?.data?.[`${id}:zone`], id)
  const location = findBattlefieldTarget(props.game, sandboxActorIndex.value, id)
  if (location) return battlefieldTargetLabel(props.game, sandboxActorIndex.value, id, base)
  return zone ? `${base} · ${zone}` : base
}
function choiceConsequence(id: string) {
  return prompt.value && !concealedChoice(id) ? promptConsequenceCopy(prompt.value, id, label(id)) : ''
}
function imageFor(id: string) { return concealedChoice(id) ? undefined : prompt.value?.data?.[`${id}:image`] ?? cardFor(id)?.imageUrl }
function cardIdFor(id: string) {
  if (concealedChoice(id)) return ''
  return cardFor(id)?.cardId ?? prompt.value?.data?.[`${id}:cardId`] ?? (/^(?:S\d{2}|ST\d{2}|ST|EX02)-/.test(id) ? id : '')
}
function cardName(id: string) {
  if (concealedChoice(id)) return positionFor(id) || '未公开卡牌'
  return naturalChoiceLabel(prompt.value?.data?.[`${id}:name`], id)
    ?? cardFor(id)?.name
    ?? label(id)
}
function sashQuotaFull(p: Prompt, choices: readonly string[], id: string) {
  if (p.data?.selectionConstraint !== 'one-legion-two-tactics' || id === 'skip') return false
  const typeOf = (key: string) => p.data?.[key + ':cardType'] ?? cardFor(key)?.cardType
  const type = typeOf(id)
  const quota = type === 'legion' ? 1 : type === 'tactic' ? 2 : 0
  return choices.filter(other => other !== id && typeOf(other) === type).length >= quota
}
function selectionHint(id: string) {
  if (prompt.value && sashQuotaFull(prompt.value, activeSelected.value, id)) return '已选满'
  if (concealedChoice(id)) return ''
  if (prompt.value && conflictsWithSelectedName(prompt.value, activeSelected.value, id)) return '同名'
  const orderHint = triggerOrderHint(id)
  if (orderHint) return orderHint
  const value = naturalChoiceLabel(prompt.value?.choiceLabels?.[id], id)
  return value?.startsWith('当前') ? value : ''
}
const isTriggerOrder = computed(() => prompt.value?.kind === 'trigger-order'
  && prompt.value?.data?.choiceMode === 'ordered')
function triggerOrderHint(id: string) {
  if (!isTriggerOrder.value) return ''
  const declarationIndex = activeSelected.value.indexOf(id)
  if (declarationIndex < 0) return ''
  const resolutionOrder = (prompt.value?.maxChoose ?? activeSelected.value.length) - declarationIndex
  return `第${declarationIndex + 1}个发动 · 第${resolutionOrder}个结算`
}
const triggerResolutionPreview = computed(() => isTriggerOrder.value
  && activeSelected.value.length === prompt.value?.maxChoose
  ? [...activeSelected.value].reverse() : [])
function positionFor(id: string) {
  return findBattlefieldTarget(props.game, sandboxActorIndex.value, id)?.label ?? ''
}
function cardMeta(id: string) {
  if (concealedChoice(id)) return positionFor(id)
  const location = findBattlefieldTarget(props.game, sandboxActorIndex.value, id)
  if (location) {
    const troops = Number.isFinite(location.card.troops) ? `兵力 ${location.card.troops}` : ''
    return [location.label, troops, location.card.tapped ? '休整' : '活跃'].filter(Boolean).join(' · ')
  }
  const zone = naturalChoiceLabel(prompt.value?.data?.[`${id}:zone`], id)
    ?? (prompt.value?.kind === 'opponent-hand-card' && !cardIdFor(id) ? '匿名手牌' : '')
  const cost = numberData(id, 'cost')
  return [zone, cost === undefined ? '' : `费用 ${cost}`].filter(Boolean).join(' · ')
}
function numberData(id: string, key: string) {
  const value = prompt.value?.data?.[`${id}:${key}`]
  return value === undefined || value === '' ? undefined : Number(value)
}
function booleanData(id: string, key: string) {
  const value = prompt.value?.data?.[`${id}:${key}`]
  return value === undefined ? undefined : value === 'true'
}
function detailFor(id: string | null) {
  if (!id || concealedChoice(id)) return null
  const card = cardFor(id)
  const imageUrl = imageFor(id)
  const cardId = cardIdFor(id)
  if (!card && !imageUrl && !cardId) return null
  return {
    id,
    cardId,
    name: cardName(id),
    imageUrl,
    effectText: card?.effectText ?? prompt.value?.data?.[`${id}:effect`] ?? '',
    cardType: card?.cardType ?? prompt.value?.data?.[`${id}:cardType`] ?? '',
    isCounterTactic: card?.isCounterTactic ?? booleanData(id, 'isCounterTactic') ?? false,
    traits: card?.traits ?? prompt.value?.data?.[`${id}:traits`]?.split('|').filter(Boolean) ?? [],
    profession: (card?.profession ?? prompt.value?.data?.[`${id}:profession`]) || undefined,
    hasPrintedCost: card?.hasPrintedCost ?? booleanData(id, 'hasPrintedCost'),
    cost: (card?.hasPrintedCost ?? booleanData(id, 'hasPrintedCost')) === false
      ? undefined
      : Math.max(0, card?.playCost ?? card?.currentCost ?? card?.cost ?? numberData(id, 'cost') ?? 0),
    troops: Math.max(0, card?.troops ?? numberData(id, 'troops') ?? 0),
    baseTroops: Math.max(0, card?.baseTroops ?? numberData(id, 'baseTroops') ?? 0),
    disasterLevel: card?.disasterLevel ?? numberData(id, 'disasterLevel'),
  }
}
function cardObjectFor(id: string): Card | null {
  if (concealedChoice(id)) return null
  const existing = cardFor(id)
  if (existing) return existing
  const detail = detailFor(id)
  if (!detail) return null
  return {
    instanceId: id,
    cardId: detail.cardId,
    name: detail.name,
    cardType: detail.cardType,
    isCounterTactic: detail.isCounterTactic,
    faction: prompt.value?.data?.[`${id}:faction`] ?? '',
    traits: detail.traits,
    profession: detail.profession,
    imageUrl: detail.imageUrl,
    effectText: detail.effectText,
    cost: detail.cost ?? 0,
    hasPrintedCost: detail.hasPrintedCost ?? detail.cost !== undefined,
    baseTroops: Math.max(0, detail.baseTroops ?? detail.troops ?? 0),
    troops: Math.max(0, detail.troops ?? detail.baseTroops ?? 0),
    disasterLevel: detail.disasterLevel ?? 0,
    tapped: false,
    summonRound: 0,
  }
}
watch(() => `${prompt.value?.promptId ?? ''}:${prompt.value?.sourceInstanceId ?? ''}:${prompt.value?.data?.sourceInstanceId ?? ''}:${props.game.revision}`, () => {
  const p = prompt.value
  let sourceInstanceId = p?.data?.sourceInstanceId
  if (p?.data?.uiPattern === 'effect-decision') {
    const id = p.sourceInstanceId || p.data.sourceInstanceId
    const source = id && cardFor(id)
    sourceInstanceId = source && !source.hidden && (!p.sourceCardId || p.sourceCardId === source.cardId) ? id : undefined
  }
  emit('autoFocusCard', sourceInstanceId ? cardObjectFor(sourceInstanceId) ?? null : null)
}, { immediate: true })
function keepCandidateVisible(event: FocusEvent) {
  const card = event.target
  if (card instanceof HTMLElement && card.matches('.prompt-card-candidate:focus-visible')
    && card.parentElement?.hasAttribute('data-l12-native-scroll-arrows')) {
    card.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'instant' })
  }
}
function focusChoice(id: string) {
  hoveredChoice.value = id
  const card = cardObjectFor(id)
  if (card) emit('focusCard', card)
}
function focusHistoryCard(card: DisasterCardView) {
  if (!isVisibleDisasterCard(card)) return
  focusChoice(card.instanceId)
}

const currentChoices = computed(() => isMulligan.value ? (me.value.hand ?? []).map(card => card.instanceId) : (prompt.value?.validChoices ?? []))
const isEffectDecision = computed(() => prompt.value?.data?.uiPattern === 'effect-decision')
const previewCardId = computed(() => prompt.value?.data?.previewCardId ?? null)
const previewPresentation = computed(() => prompt.value?.data?.previewPresentation ?? '')
const showPreviewCard = computed(() => Boolean(previewCardId.value)
  && ['handled-card', 'information-card'].includes(previewPresentation.value))
const declineChoices = new Set(['no', 'mode:none', 'skip', 'pass', 'decline', 'cancel'])
declineChoices.add('refuse')
function isDeclineChoiceForPrompt(p: Prompt | null | undefined, choice: string) {
  const explicitLabel = naturalChoiceLabel(p?.choiceLabels?.[choice], choice)?.trim()
  return declineChoices.has(choice.trim().toLowerCase()) || explicitLabel === '不响应' || explicitLabel === '不发动'
}
function isDeclineChoice(choice: string) {
  return isDeclineChoiceForPrompt(prompt.value, choice)
}
function isActivationCancellationSelection(p: Prompt | null | undefined, choices: readonly string[]) {
  return Boolean(p?.activationId && p.validChoices.includes('skip')
    && choices.length === 1 && choices[0] === 'skip')
}
function conflictsWithSelectedName(p: Prompt, choices: readonly string[], id: string) {
  if (p.data?.selectionConstraint !== 'distinct-card-names') return false
  const name = p.data[`${id}:name`]
  return Boolean(name && choices.some(other => other !== id && p.data?.[`${other}:name`] === name))
}
function isPromptSelectionSubmittable(p: Prompt | null | undefined, choices: readonly string[]) {
  if (!p || choices.length !== new Set(choices).size
      || choices.some(choice => !p.validChoices.includes(choice) || conflictsWithSelectedName(p, choices, choice))) return false
  if (isActivationCancellationSelection(p, choices)) return true
  if (p.data?.selectionConstraint === 'one-legion-two-tactics') {
    if (choices.length === 1 && choices[0] === 'skip') return true
    if (choices.length !== 3 || choices.some(id => sashQuotaFull(p, choices, id))) return false
  }
  return choices.length >= p.minChoose && choices.length <= p.maxChoose
    && !(choices.some(choice => isDeclineChoiceForPrompt(p, choice)) && choices.length > 1)
}
const directActivationChoices = new Set(['yes', 'mode:use', 'activate', 'use'])
function isDirectActivationChoice(choice: string) {
  const explicitLabel = naturalChoiceLabel(prompt.value?.choiceLabels?.[choice], choice)?.trim()
  return directActivationChoices.has(choice.trim().toLowerCase()) || explicitLabel === '发动'
}
const selectedActionChoices = computed(() => activeSelected.value.filter(choice => !isDeclineChoice(choice)))
const orderedEffectChoices = computed(() => [
  ...currentChoices.value.filter(choice => !isDeclineChoice(choice)),
  ...currentChoices.value.filter(isDeclineChoice),
])
const isPureEffectDecision = computed(() => Boolean(isEffectDecision.value
  && prompt.value?.minChoose === 1 && prompt.value?.maxChoose === 1
  && currentChoices.value.length === 2
  && currentChoices.value.some(choice => isDeclineChoice(choice))
  && currentChoices.value.some(choice => isDirectActivationChoice(choice))
  && currentChoices.value.every(choice => isDeclineChoice(choice) || isDirectActivationChoice(choice))))
const displayCardIds = computed(() => prompt.value?.data?.displayCardIds?.split('|').filter(Boolean) ?? [])
const displayChoiceIds = computed(() => prompt.value?.data?.displayChoiceIds?.split('|').filter(Boolean) ?? [])
const displayedChoices = computed(() => {
  if (displayCardIds.value.length) return displayCardIds.value
  if (displayChoiceIds.value.length) return displayChoiceIds.value
  if (prompt.value?.kind === 'option') return orderedEffectChoices.value
  if (showPreviewCard.value && previewCardId.value && !currentChoices.value.length) return [previewCardId.value]
  return currentChoices.value
})
const focusedCandidate = computed(() => {
  const id = hoveredChoice.value ?? activeSelected.value[0]
  return id && displayedChoices.value.includes(id) && detailFor(id) ? id : null
})
const focusedCandidateDetail = computed(() => {
  const id = focusedCandidate.value
  if (!id) return null
  const consequence = choiceConsequence(id)
  // The strip already identifies a legal discard. Keep notices for unavailable cards.
  if (props.mobileLayout && prompt.value?.kind === 'discard-or-decline' && prompt.value.minChoose > 1
    && prompt.value.validChoices.includes(id) && !consequence) return null
  return {
    name: cardName(id),
    meta: cardMeta(id),
    consequence,
    unavailable: Boolean(prompt.value && ((prompt.value.data?.cardSelection === 'true' && !prompt.value.validChoices.includes(id))
      || conflictsWithSelectedName(prompt.value, activeSelected.value, id))),
    unavailableReason: disabledChoiceReason(id),
  }
})
function disabledChoiceReason(choice: string) {
  if (concealedChoice(choice)) return prompt.value?.data?.[`disabledChoice:${choice}`] ? '当前不可选择' : ''
  if (prompt.value && sashQuotaFull(prompt.value, activeSelected.value, choice)) return '请先撤选同类型卡牌'
  if (prompt.value && conflictsWithSelectedName(prompt.value, activeSelected.value, choice)) return '已选择同名卡牌，请先撤选。'
  return prompt.value?.data?.[`disabledChoice:${choice}`] ?? ''
}
function updateCardStripEdges(element: HTMLElement) {
  const overflow = element.scrollWidth > element.clientWidth + 2
  element.dataset.overflow = overflow ? 'true' : 'false'
  element.dataset.moreStart = overflow && element.scrollLeft > 2 ? 'true' : 'false'
  element.dataset.moreEnd = overflow && element.scrollLeft + element.clientWidth < element.scrollWidth - 2 ? 'true' : 'false'
}
function cardStripEventTarget(event: Event) {
  const target = event.target instanceof HTMLElement ? event.target.closest<HTMLElement>('.prompt-card-strip') : null
  return target
}
function onCardStripScroll(event: Event) {
  const element = cardStripEventTarget(event)
  if (element) updateCardStripEdges(element)
}
function onCardStripWheel(event: WheelEvent) {
  const element = cardStripEventTarget(event)
  if (!element || element.scrollWidth <= element.clientWidth + 2) return
  const delta = Math.abs(event.deltaX) > Math.abs(event.deltaY) ? event.deltaX : event.deltaY
  if (!delta) return
  event.preventDefault()
  element.scrollLeft += delta
  updateCardStripEdges(element)
}
function refreshCardStrips() {
  nextTick(() => document.querySelectorAll<HTMLElement>('.l12-prompt-overlay.mobile-safe-overlay .prompt-card-strip').forEach(updateCardStripEdges))
}
let cardStripDrag: { element: HTMLElement; pointerId: number; startX: number; startScroll: number; moved: boolean } | null = null
function onCardStripPointerDown(event: PointerEvent) {
  // Touch is owned by native scrolling in landscape, or by the rotated
  // choice-body gesture below. Pointer dragging remains mouse/pen-only.
  if (!props.mobileLayout || event.button !== 0 || event.pointerType === 'touch'
    || event.target instanceof Element && event.target.closest('[draggable="true"]')) return
  const element = cardStripEventTarget(event)
  if (!element || element.scrollWidth <= element.clientWidth + 2) return
  // Do not capture a simple tap: pointer capture retargets the eventual click
  // to the strip and makes the card itself impossible to select. Capture only
  // after the gesture has crossed the drag threshold.
  cardStripDrag = { element, pointerId:event.pointerId,
    startX: document.documentElement.dataset.l12Rotated === 'true' ? event.clientY : event.clientX,
    startScroll:element.scrollLeft, moved:false }
}
function onCardStripPointerMove(event: PointerEvent) {
  if (!cardStripDrag || cardStripDrag.pointerId !== event.pointerId) return
  const position = document.documentElement.dataset.l12Rotated === 'true' ? event.clientY : event.clientX
  if (!cardStripDrag.moved && Math.abs(position - cardStripDrag.startX) < 5) return
  if (!cardStripDrag.moved) {
    cardStripDrag.moved = true
    cardStripDrag.element.setPointerCapture?.(event.pointerId)
  }
  event.preventDefault()
  cardStripDrag.element.scrollLeft = cardStripDrag.startScroll - (position - cardStripDrag.startX)
  updateCardStripEdges(cardStripDrag.element)
}
function endCardStripPointer(event: PointerEvent) {
  if (!cardStripDrag || cardStripDrag.pointerId !== event.pointerId) return
  if (cardStripDrag.element.hasPointerCapture?.(event.pointerId)) cardStripDrag.element.releasePointerCapture?.(event.pointerId)
  updateCardStripEdges(cardStripDrag.element)
  cardStripDrag = null
}
let rotatedBodyTouch: {
  identifier: number; startX: number; startY: number; bodyScroll: number; body: HTMLElement
  horizontal: HTMLElement | null; horizontalScroll: number; axis: 'vertical' | 'horizontal' | null
} | null = null
function onChoiceBodyTouchStart(event: TouchEvent) {
  if (!props.mobileLayout || document.documentElement.dataset.l12Rotated !== 'true'
    || event.target instanceof Element && event.target.closest(
      '.placement-workspace,.all-placement-workspace,.response-target-list')) return
  const touch = event.changedTouches[0]
  const body = event.currentTarget
  if (!touch || !(body instanceof HTMLElement) || event.touches.length !== 1) return
  const target = event.target instanceof Element ? event.target : null
  const horizontal = target?.closest<HTMLElement>('.prompt-card-strip:not(.placement-row):not(.all-placement-row),.disaster-preparation-history > section > div') ?? null
  rotatedBodyTouch = {
    identifier: touch.identifier, startX: touch.clientX, startY: touch.clientY,
    bodyScroll: body.scrollTop, body,
    horizontal: horizontal && horizontal.scrollWidth > horizontal.clientWidth + 2 ? horizontal : null,
    horizontalScroll: horizontal?.scrollLeft ?? 0, axis: null,
  }
}
function onChoiceBodyTouchMove(event: TouchEvent) {
  if (!rotatedBodyTouch || event.touches.length !== 1) return
  const touch = Array.from(event.touches).find(candidate => candidate.identifier === rotatedBodyTouch?.identifier)
  if (!touch) return
  // The canvas is rotated 90 degrees: physical X is logical vertical,
  // physical Y is logical horizontal. Lock one owner after a real drag so a
  // diagonal swipe cannot scroll both the body and its nested card row.
  const vertical = touch.clientX - rotatedBodyTouch.startX
  const horizontal = touch.clientY - rotatedBodyTouch.startY
  if (!rotatedBodyTouch.axis) {
    if (Math.max(Math.abs(vertical), Math.abs(horizontal)) < 6) return
    if (Math.abs(vertical) < 12 && Math.abs(vertical) * 1.15 < Math.abs(horizontal)) {
      if (!rotatedBodyTouch.horizontal) return
      rotatedBodyTouch.axis = 'horizontal'
    } else if (Math.abs(horizontal) < 12 || Math.abs(vertical) >= Math.abs(horizontal) * 1.15) {
      rotatedBodyTouch.axis = 'vertical'
    } else if (Math.max(Math.abs(vertical), Math.abs(horizontal)) >= 12) {
      rotatedBodyTouch.axis = rotatedBodyTouch.horizontal && Math.abs(horizontal) > Math.abs(vertical)
        ? 'horizontal' : 'vertical'
    } else return
  }
  if (event.cancelable) event.preventDefault()
  if (rotatedBodyTouch.axis === 'vertical')
    rotatedBodyTouch.body.scrollTop = rotatedBodyTouch.bodyScroll + vertical
  else if (rotatedBodyTouch.horizontal) {
    rotatedBodyTouch.horizontal.scrollLeft = rotatedBodyTouch.horizontalScroll - horizontal
    updateCardStripEdges(rotatedBodyTouch.horizontal)
  }
}
function onChoiceBodyTouchEnd(event: TouchEvent) {
  if (rotatedBodyTouch && Array.from(event.changedTouches).some(touch => touch.identifier === rotatedBodyTouch?.identifier))
    rotatedBodyTouch = null
}
watch(() => `${prompt.value?.promptId ?? ''}:${visible.value}:${minimized.value}:${displayedChoices.value.length}`, () => {
  rotatedBodyTouch = null
  cardStripDrag = null
  refreshCardStrips()
}, { immediate: true })
onBeforeUnmount(() => { rotatedBodyTouch = null; cardStripDrag = null })
const primaryChoices = computed(() => (hasCardChoices.value || (prompt.value && responsePassOnly(prompt.value))
    || (isEffectDecision.value && !isPureEffectDecision.value))
  ? displayedChoices.value.filter(id => !isDeclineChoice(id)) : displayedChoices.value)
const graveSearch = computed(() => {
  const p = prompt.value
  if (!p || props.readOnly || p.playerIndex !== sandboxActorIndex.value || isPreparation.value
    || isInitiative.value || isMulliganPhase.value) return null
  return graveyardSelection(p, props.game, primaryChoices.value)
})
const librarySearch = computed(() => {
  const p = prompt.value
  if (!p || props.readOnly || p.playerIndex !== sandboxActorIndex.value || isPreparation.value
      || isInitiative.value || isMulliganPhase.value) return null
  return librarySelection(p, primaryChoices.value, detailFor)
})
// One exposed library card with a choice of destinations. Slot prompts, information
// cards and mixed/unknown choices must retain the full prompt, including its footer.
const topReveal = computed(() => {
  const p = prompt.value
  const id = previewCardId.value
  if (!p || props.readOnly || p.playerIndex !== sandboxActorIndex.value || isPreparation.value
    || p.kind !== 'option' || p.minChoose !== 1 || p.maxChoose !== 1 || p.autoClose
    || !id || previewPresentation.value !== 'handled-card' || p.data[id + ':zone'] !== '牌库'
    || p.data.placementMode || p.data.selectionConstraint || p.data.lockedChoices || p.data.allowCancel
    || (p.data.choiceMode && p.data.choiceMode !== 'instant') || displayCardIds.value.length
    || displayChoiceIds.value.length || isEffectDecision.value) return null
  const face = detailFor(id)
  if (!face || !canShowCardFace(face) || face.cardId !== p.data[id + ':cardId']) return null
  const options = new Set(p.validChoices)
  if (options.size !== p.validChoices.length) return null
  const placement = options.has('top') && options.has('bottom')
    && (options.size === 2 || (options.size === 3 && (options.has('recruit') || options.has('hand'))))
  const play = options.has('play') && options.size === 2 && (options.has('bottom') || options.has('hand'))
  if (!placement && !play) return null
  const actions = [
    { id:'bottom', text:'放回牌库底' },
    { id:'top', text:'放回牌库顶' },
    { id:'hand', text:'加入手牌' },
    { id:'play', text:p.choiceLabels?.play || p.data.play || '打出' },
    { id:'recruit', text:'返还 1 张士气，活跃登场' },
  ].filter(action => options.has(action.id))
  if (actions.some(action => disabledChoiceReason(action.id))) return null
  return { face, actions, source:p.data.sourceName || '' }
})
function submitReveal(choice: string) {
  const p = prompt.value
  if (!p || minimized.value || props.busy || l12State.pendingAction
    || !topReveal.value?.actions.some(action => action.id === choice)
    || !isPromptSelectionSubmittable(p, [choice])) return
  resolveChoice(choice)
}
const supplementalChoices = computed(() => currentChoices.value
  .filter(id => !primaryChoices.value.includes(id)))
const isCardSelectionPrompt = computed(() => prompt.value?.data?.cardSelection === 'true')
const placementMode = computed(() => prompt.value?.data?.placementMode ?? '')
const orderModel = computed(() => {
  const p = prompt.value
  if (!p || !['all-top-bottom', 'all-bottom'].includes(placementMode.value)) return
  const source = p.data?.sourceName || cardFor(p.sourceInstanceId || p.data?.sourceInstanceId || '')?.name
    || props.game.effectStack?.find(item => item.sourceInstanceId === p.sourceInstanceId)?.sourceName
  return {
    source: source || p.presentation?.title || '牌库',
    cards: placementOrder.value.map(id => ({ id, name:cardName(id), cardId:cardIdFor(id), image:imageFor(id),
      horizontal:isHorizontalCardType(detailFor(id)?.cardType) })),
  }
})
const reservePlacementDetailSpace = computed(() => !props.mobileLayout
  && placementMode.value === 'split-top-bottom')
const reserveMulliganDetailSpace = computed(() => !props.mobileLayout && isMulliganPhase.value)
const currentSelected = computed(() => isMulligan.value ? props.mulliganSelectedIds : ['split-top-bottom', 'all-top-bottom', 'all-bottom'].includes(placementMode.value) ? (placementSelected.value ? [placementSelected.value] : []) : activeSelected.value)
const hasCardChoices = computed(() => displayCardIds.value.length > 0 || (!isEffectDecision.value
  && (showPreviewCard.value || displayedChoices.value.some(id => Boolean(detailFor(id)))))
)
const isEffectOptionList = computed(() => (isEffectDecision.value || prompt.value?.kind === 'option')
  && !hasCardChoices.value && !isInitiative.value)
const isUniformTextOptionList = computed(() => !hasCardChoices.value && !isInitiative.value
  && prompt.value?.kind !== 'response-target')
const displayedCardsAreAllFromHand = computed(() => {
  const handIds = new Set(props.game.players.flatMap(player => (player.hand ?? []).map(card => card.instanceId)))
  const cards = displayedChoices.value.filter(id => Boolean(detailFor(id)))
  return cards.length > 0 && cards.every(id => handIds.has(id))
})
const isSingleCardRow = computed(() => prompt.value?.data?.layout === 'single-row'
  || prompt.value?.data?.sourceZone === 'hand'
  || displayedCardsAreAllFromHand.value
  || placementMode.value === 'single-top-bottom')
const unassignedChoices = computed(() => currentChoices.value.filter(id => !placementTop.value.includes(id) && !placementBottom.value.includes(id)))
function legacyPromptTitle(p: Prompt) {
  const sourceName = p.data?.sourceName?.trim()
  if (sourceName) return sourceName
  const separator = p.text.indexOf('：')
  if (separator > 0) return p.text.slice(0, separator).trim()
  if (p.kind.includes('disaster')) return '天灾准备'
  if (p.kind.includes('trial')) return '试炼安排'
  if (p.kind.includes('slot')) return '选择战场位置'
  if (p.kind.includes('resource') || p.kind.includes('cost') || p.kind.includes('morale')) return '选择支付方式'
  if (p.kind.includes('target')) return '选择效果对象'
  if (p.kind.includes('card') || ['discard', 'search', 'order'].includes(p.kind)) return '选择卡牌'
  if (p.kind === 'initiative') return '决定先后攻'
  if (p.kind === 'response') return '响应确认'
  if (['optional', 'option'].includes(p.kind)) return '效果确认'
  return '操作确认'
}
function legacyPromptInstruction(p: Prompt) {
  if (p.data?.uiPattern === 'effect-decision' || ['optional', 'option'].includes(p.kind)) return '请决定是否执行本次效果。'
  if (p.kind === 'response') return '请决定是否响应当前效果。'
  if (p.kind.includes('slot')) return '请选择一个合法的战场位置。'
  if (p.kind.includes('target')) return '请选择本次效果的合法对象。'
  if (p.kind.includes('resource') || p.kind.includes('cost') || p.kind.includes('morale')) return '请选择本次操作要支付或返还的资源。'
  return `请选择 ${p.minChoose} 至 ${p.maxChoose} 项并确认。`
}
const promptTitle = computed(() => prompt.value?.presentation?.title?.trim()
  || (prompt.value ? legacyPromptTitle(prompt.value) : ''))
const targetGroups = computed(() => prompt.value ? responseTargetGroups(prompt.value, props.game.effectStack) : [])
const responseLayers = computed(() => prompt.value ? responseLayerCopy(prompt.value, props.game.effectStack) : undefined)
const promptSituation = computed(() => responseLayers.value?.headline ?? (prompt.value ? promptSituationCopy(prompt.value) : ''))
const promptInstruction = computed(() => prompt.value
  ? promptInstructionCopy(prompt.value, legacyPromptInstruction(prompt.value)) : '')
const promptActor = computed(() => {
  return battleActionActorPresentation(prompt.value?.playerIndex, sandboxActorIndex.value, props.readOnly)
})
const promptSelectionRange = computed(() => {
  const current = prompt.value
  if (!current) return ''
  return battleActionSelectionRange(current.minChoose, current.maxChoose)
})
const promptPendingSelection = computed(() => prompt.value
  ? battleActionSelectionStatus(activeSelected.value.length, prompt.value.maxChoose) : '')
const compactPass = computed(() => {
  const p = prompt.value
  return props.mobileLayout && p && responsePassOnly(p) && p.data?.choiceMode === 'instant'
    && p.minChoose === 1 && p.maxChoose === 1 && !hasCardChoices.value && !previewCardId.value
    && !isCardSelectionPrompt.value && !displayChoiceIds.value.length && !p.data?.allowCancel && !primaryChoices.value.length
    && !p.autoClose && !disabledChoiceReason('pass') && !responseLayers.value && promptSituation.value.length <= 40
    && !promptInstruction.value && !p.presentation?.paymentStatus && !promptSubmissionCopy(p) && !choiceConsequence('pass')
})
const instantStatus = computed(() => {
  if (l12State.pendingAction) return '提交中…'
  const p = prompt.value
  if (!p || !responsePassOnly(p)) return '选定即提交'
  return p.autoClose ? '可提前确认' : '确认不响应'
})
const showSituation = ref(false)
watch(() => prompt.value?.promptId, () => { showSituation.value = false })
const foldSituation = computed(() => (props.mobileLayout || targetGroups.value.length > 0)
  && hasCardChoices.value && promptInstruction.value
  && promptSituation.value.length > 45 && !isEffectDecision.value && !responseLayers.value
  && !isInitiative.value && !isPreparation.value && !placementMode.value && !stackedDefenseDiscard.value)
// Only the routine confirmation summary may fold with the long narrative.
const selectionSummary = computed(() => prompt.value && /^确认后锁定所选对象并继续结算[。；]?$/.test(promptSubmissionCopy(prompt.value)))
const selectionProgress = computed(() => {
  const p = prompt.value
  if (!p || !p.maxChoose || placementMode.value || p.data?.choiceMode === 'optional-add' || isTriggerOrder.value)
    return promptPendingSelection.value
  const choices = activeSelected.value
  if (l12State.pendingAction) return '提交中…'
  if (isPromptSelectionSubmittable(p, choices)) {
    if (choices.length === 1 && isDeclineChoice(choices[0])) return `已选${label(choices[0])} · 可确认`
    return promptPendingSelection.value + ' · 可确认'
  }
  const missing = p.minChoose - choices.length
  return promptPendingSelection.value + (missing > 0 ? ` · 还差 ${missing} 项` : ' · 请改选')
})
const promptDockPrototype = promptDockPrototypeEnabled(typeof location === 'undefined' ? '' : location.search)
// 卡图仅取当前提示的来源。悬停、预览目标、上一次选择都不能替代来源。
const dockSource = computed(() => {
  const p = prompt.value
  if (!p) return null
  const id = p.sourceInstanceId || p.data?.sourceInstanceId
  const source = id ? cardFor(id) : undefined
  if (source?.hidden) return null
  if (id && concealedChoice(id)) return null
  const cardId = p.sourceCardId || p.data?.sourceCardId || source?.cardId || (id && p.data?.[`${id}:cardId`])
  if (!cardId || cardId === 'hidden-card') return null
  const card = source?.cardId === cardId ? source : undefined
  const master = props.game.players.find(player => player.master.masterId === cardId)?.master
  return {
    cardId,
    name: card?.name || master?.masterName || p.data?.sourceName || cardId,
    imageUrl: card?.imageUrl || master?.masterImageUrl,
    horizontal: isHorizontalCardType(card?.cardType || p.data?.sourceCardType),
  }
})

// Keep a single copy of the controls inside the dialog, outside the scrolling text.
const choicePanel = ref<HTMLElement | null>(null)
const dockOptions = ref<HTMLElement | null>(null)
const dockNeedsSpace = ref(false)
watch(() => prompt.value?.promptId, () => { dockNeedsSpace.value = false })
const dockRect = ref<ReturnType<typeof promptDrawerRect> | null>(null)
const dockReason = ref('not-measured')
// 收起时完全交还给原有展开条，避免旧宽高残留。
const dockActive = computed(() => !minimized.value && Boolean(dockRect.value))
const pinTextChoices = computed(() => !hasCardChoices.value && !isPreparation.value && !isInitiative.value
  && displayedChoices.value.length <= 4 && (dockActive.value || props.mobileLayout))
const dockStyle = computed(() => {
  const rect = dockRect.value
  if (!rect) return
  const box = dockNeedsSpace.value ? expandedPromptDrawer(rect, window.innerWidth, window.innerHeight) : rect
  const scale = props.dockScale || 1
  // 仅缩小停靠来源图，按钮和正文使用屏幕像素。
  return {
    left: `${box.left}px`, top: `${box.top}px`,
    width: `${box.width}px`, height: `${box.height}px`,
    '--dock-image-width': `${(dockSource.value?.horizontal ? 250 : 207) * scale * 0.8}px`,
    '--dock-inset': `${Math.min(10, Math.max(5, 10 * scale))}px`,
  }
})
function measurePromptDock() {
  const host = props.dockHost
  dockRect.value = null
  if (counter.value || passOnly.value) { dockReason.value = 'response'; return }
  if (graveSearch.value) { dockReason.value = 'grave-card'; return }
  if (librarySearch.value) { dockReason.value = 'library-search'; return }
  if (topReveal.value) { dockReason.value = 'top-card'; return }
  if (!promptDockPrototype) { dockReason.value = 'prototype-off'; return }
  if (isPreparation.value || isMulligan.value || isInitiative.value) { dockReason.value = 'opening-form'; return }
  if (!visible.value || !prompt.value || !host?.isConnected) { dockReason.value = 'no-host'; return }
  const rect = host.getBoundingClientRect()
  const decision = resolvePromptDock({
    kind: prompt.value.kind,
    displaysManyCards: displayedChoices.value.length > 4 || reservePlacementDetailSpace.value
      || (hasCardChoices.value && (primaryChoices.value.length > 1
        || Boolean(responseLayers.value && dockSource.value))),
    desktopLayout: !props.mobileLayout,
    hostWidth: rect.width,
    hostHeight: rect.height,
    viewportWidth: window.innerWidth,
    viewportHeight: window.innerHeight,
    scale: props.dockScale ?? 1,
  })
  dockReason.value = decision.reason
  if (decision.dock) dockRect.value = promptDrawerRect(rect)
}

// 结算顺序及计时会改变记录区高度。缩放只改变 transform，由棋盘布局回调同步。
// Only grow during the current decision. Shrinking again as text reflows
// would cause a resize loop and move a button underneath the pointer.
watch([dockActive, choicePanel, dockOptions, () => prompt.value?.promptId], (_, __, cleanup) => {
  if (!dockActive.value || typeof ResizeObserver === 'undefined') return
  const panel = choicePanel.value
  const body = panel?.querySelector<HTMLElement>('.prompt-choice-body')
  if (!panel || !body) return
  const observer = new ResizeObserver(() => {
    if (!dockNeedsSpace.value && panel.isConnected && (body.clientHeight < 64 || panel.scrollHeight > panel.clientHeight + 1
      || panel.scrollWidth > panel.clientWidth + 1)) {
      observer.disconnect()
      dockNeedsSpace.value = true
    }
  })
  observer.observe(body)
  observer.observe(panel)
  cleanup(() => observer.disconnect())
}, { flush:'post' })
const libraryVisible = computed(() => !!librarySearch.value && !minimized.value)
defineExpose({ measurePromptDock, counter, pickCounter, libraryVisible })
watch([prompt, topReveal, visible, minimized, () => props.mobileLayout, () => props.inspectorVisible, () => props.dockHost],
  measurePromptDock, { flush: 'post', immediate: true })
watch(() => props.dockHost, (host, _, cleanup) => {
  if (!host || !promptDockPrototype || typeof ResizeObserver === 'undefined') return
  // Moving a response between the modal and the log changes the measured
  // host. Coalesce resize notifications outside the current layout pass.
  let frame: number | undefined
  function schedulePromptDock() {
    if (frame !== undefined) return
    frame = requestAnimationFrame(() => {
      frame = undefined
      if (host === props.dockHost && host?.isConnected) measurePromptDock()
    })
  }
  const observer = new ResizeObserver(schedulePromptDock)
  observer.observe(host)
  cleanup(() => {
    observer.disconnect()
    if (frame !== undefined) cancelAnimationFrame(frame)
  })
}, { immediate: true, flush: 'post' })
onMounted(measurePromptDock)
const minimizedTask = computed(() => {
  if (orderModel.value) return '调整牌序'
  if (isDraft.value) return !prompt.value ? waitingText() : prompt.value.kind === 'disaster-reveal'
    ? '随机公开天灾' : (prompt.value.kind === 'disaster-ban' ? '禁用' : '选用') + ' · 已选 ' + activeSelected.value.length + '/' + prompt.value.maxChoose
  if (!prompt.value) return isMulligan.value
    ? props.mulliganSelectedIds.length ? `调度：已选 ${props.mulliganSelectedIds.length} 张待换` : '调度：尚未选牌'
    : overlayTitle.value
  return [promptActor.value.label, promptSelectionRange.value,
    prompt.value.presentation?.paymentStatus === 'paid' ? '费用已支付' : prompt.value.presentation?.paymentStatus === 'pending' ? '费用待支付' : '',
    promptInstruction.value,
    prompt.value.presentation?.paymentSummary?.trim()].filter(Boolean).join('；')
})
const minimizedMobileLabel = computed(() => {
  if (isDraft.value) return '天灾\n禁选'
  if (isMulligan.value)
    return props.mulliganSelectedIds.length ? `已选\n${props.mulliganSelectedIds.length}张` : '展开\n调度'
  const current = prompt.value
  if (!current) return '当前\n待办'
  if (current.presentation?.paymentStatus === 'pending') return '支付\n费用'
  if (current.maxChoose === 0) return '确认\n信息'
  if (current.minChoose === current.maxChoose) return `选择\n${current.maxChoose}项`
  if (current.minChoose === 0) return `至多\n${current.maxChoose}项`
  return `选择\n${current.minChoose}-${current.maxChoose}项`
})
const minimizedButtonText = computed(() => orderModel.value ? '继续排序' : topReveal.value
  ? '展开牌库顶' : graveSearch.value
  ? `展开墓地 · ${selectedActionChoices.value.length}/${prompt.value?.maxChoose}`
  : librarySearch.value
  ? `展开牌库 · ${activeSelected.value.length}/${librarySearch.value.max}` : props.mobileLayout ? minimizedMobileLabel.value : isMulligan.value
  ? props.mulliganSelectedIds.length ? `继续调度 · 已选 ${props.mulliganSelectedIds.length} 张待换` : '继续调度'
  : '展开')
const overlayTitle = computed(() => {
  if (topReveal.value) return '牌库顶'
  if (prompt.value) return promptTitle.value
  if (isMulligan.value) return '选择要换掉的起始手牌'
  if (isMulliganPhase.value) return props.readOnly ? '等待玩家完成调度' : '已确认调度，等待对方'
  return waitingText()
})
const mulliganInstruction = computed(() => mulliganCopy(props.mulliganSelectedIds.length, (l12State.rankedClock?.operationLimitMs ?? 0) > 0))
function keepAllMulligan() {
  if (!props.busy) emit('mulliganKeepAll')
}
const setupClockPlayerIndex = computed(() => {
  if (isInitiative.value) return prompt.value?.playerIndex ?? waitingPrompt.value?.playerIndex
    ?? l12State.rankedClock?.players.find(player => player.acting)?.playerIndex ?? null
  if (isMulliganPhase.value)
    return isMulligan.value ? me.value.playerIndex : props.game.players.find(player => !player.mulliganDone)?.playerIndex ?? null
  if (isDisasterChoice.value || prompt.value?.kind === 'disaster-reveal') return prompt.value?.playerIndex ?? null
  if (['disaster-ban', 'disaster-pick', 'disaster-reveal'].includes(waitingPrompt.value?.kind ?? ''))
    return waitingPrompt.value?.playerIndex ?? null
  return null
})
function setupRoleLabel(playerIndex: number | null) {
  if (playerIndex == null) return '准备步骤'
  if (isInitiative.value) return !diceSettled.value ? '先后手选择' : playerIndex === props.game.you ? '你正在选择先后手' : '对方正在选择先后手'
  return `${sideOf(props.game, props.game.firstPlayer) === sideOf(props.game, playerIndex) ? '先攻' : '后攻'}玩家准备`
}
const draftClockLabels = computed(() => Object.fromEntries(props.game.players.map(player =>
  [player.playerIndex, sideOf(props.game, player.playerIndex) === sideOf(props.game, sandboxActorIndex.value) ? '我方' : '对方'])))
const setupRoleLabels = computed(() => Object.fromEntries(props.game.players.map(player => [player.playerIndex, setupRoleLabel(player.playerIndex)])))
const decisionEffectText = computed(() => {
  return prompt.value ? promptSituationCopy(prompt.value) : ''
})

function toggle(id: string) {
  const p = prompt.value
  if (!p || !p.validChoices.includes(id)) return
  if (sashQuotaFull(p, selected.value, id) && !selected.value.includes(id)) return
  if (conflictsWithSelectedName(p, selected.value, id) && !selected.value.includes(id)) return
  if (id === 'cancel' && p.data?.allowCancel === 'true') { resolveChoice(id); return }
  if (p.kind === 'discard-or-decline' && id === 'decline') { resolveChoice(id); return }
  if (p.data?.choiceMode === 'instant' || isPureEffectDecision.value) { resolveChoice(id); return }
  selected.value = currentValidSelection()
  const index = selected.value.indexOf(id)
  if (index >= 0) { selected.value.splice(index, 1); return }
  if (isDeclineChoice(id) || p.maxChoose === 1) {
    selected.value = [id]
    return
  }
  selected.value = selected.value.filter(choice => !isDeclineChoice(choice))
  if (selected.value.length < p.maxChoose) selected.value.push(id)
}
function resolveChoice(choice: string) {
  const p = prompt.value
  if (!p || !p.validChoices.includes(choice)) return
  sendAction(withPromptBinding(p, { cardInstanceIds: [choice] }), p.playerIndex)
}
function confirm() {
  const p = prompt.value
  if (!p) return
  const choices = currentValidSelection()
  if (!isPromptSelectionSubmittable(p, choices)) return
  sendAction(withPromptBinding(p, { cardInstanceIds: choices }), p.playerIndex)
}
function resolveSinglePlacement(destination: 'top' | 'bottom') {
  const p = prompt.value
  if (!p || activeSelected.value.length !== 1) return
  sendAction(withPromptBinding(p, { cardInstanceIds: [...activeSelected.value], destination }), p.playerIndex)
}
function removePlacement(id: string) {
  placementTop.value = placementTop.value.filter(choice => choice !== id)
  placementBottom.value = placementBottom.value.filter(choice => choice !== id)
}
function returnToUnassigned(id: string) {
  removePlacement(id)
  placementSelected.value = id
}
function assignPlacement(destination: 'top' | 'bottom', id = placementSelected.value) {
  if (!id) return
  removePlacement(id)
  const target = destination === 'top' ? placementTop.value : placementBottom.value
  target.push(id)
  placementSelected.value = id
}
function selectSplitSwap(id: string) {
  focusChoice(id)
  if (!placementSelected.value) { placementSelected.value = id; return }
  if (placementSelected.value === id) { placementSelected.value = null; return }
  const locate = (choice: string) => placementTop.value.includes(choice) ? placementTop.value : placementBottom.value.includes(choice) ? placementBottom.value : null
  const firstList = locate(placementSelected.value)
  const secondList = locate(id)
  if (firstList && secondList) {
    const first = firstList.indexOf(placementSelected.value)
    const second = secondList.indexOf(id)
    ;[firstList[first], secondList[second]] = [secondList[second], firstList[first]]
  }
  placementSelected.value = null
}
function dropPlacement(destination: 'top' | 'bottom', beforeId?: string) {
  const id = draggedChoice.value
  if (!id) return
  removePlacement(id)
  const target = destination === 'top' ? placementTop.value : placementBottom.value
  const index = beforeId ? target.indexOf(beforeId) : -1
  if (index >= 0) target.splice(index, 0, id); else target.push(id)
  placementSelected.value = id
  draggedChoice.value = null
}
function confirmSplitPlacement() {
  const p = prompt.value
  if (!p || unassignedChoices.value.length) return
  sendAction(withPromptBinding(p, {
    topCardInstanceIds: [...placementTop.value], bottomCardInstanceIds: [...placementBottom.value],
  }), p.playerIndex)
}
function reorderAll(id: string, target: string) {
  const next = [...placementOrder.value]
  const from = next.indexOf(id), to = next.indexOf(target)
  if (from < 0 || to < 0 || from === to || props.busy || l12State.pendingAction) return
  next.splice(from,1)
  next.splice(to,0,id)
  placementOrder.value = next
  placementSelected.value = null
  focusChoice(id)
}
function selectSwapChoice(id: string) {
  if (props.busy || l12State.pendingAction || !placementOrder.value.includes(id)) return
  focusChoice(id)
  if (!placementSelected.value) { placementSelected.value = id; return }
  if (placementSelected.value === id) { placementSelected.value = null; return }
  const first = placementOrder.value.indexOf(placementSelected.value)
  const second = placementOrder.value.indexOf(id)
  if (first >= 0 && second >= 0) {
    const next = [...placementOrder.value]
    ;[next[first], next[second]] = [next[second], next[first]]
    placementOrder.value = next
  }
  placementSelected.value = null
}
function confirmAllPlacement(destination: 'top' | 'bottom') {
  const p = prompt.value
  if (!p || !placementOrder.value.length || placementOrder.value.length !== p.validChoices.length
    || new Set(placementOrder.value).size !== p.validChoices.length
    || !placementOrder.value.every(id => p.validChoices.includes(id))
    || (destination === 'top' && p.data.placementMode !== 'all-top-bottom')) return
  sendAction(withPromptBinding(p, {
    topCardInstanceIds: destination === 'top' ? [...placementOrder.value] : [],
    bottomCardInstanceIds: destination === 'bottom' ? [...placementOrder.value] : [],
  }), p.playerIndex)
}
const isInfoConfirm = computed(() => ['disaster-reveal', 'disaster-trigger'].includes(prompt.value?.kind ?? ''))
const stackedDefenseDiscard = computed(() =>
  prompt.value?.kind === 'discard-or-decline' && prompt.value.minChoose > 1)
const promptConfirmLabel = computed(() => {
  if (stackedDefenseDiscard.value) return '确认弃置'
  const kind = prompt.value?.kind ?? ''
  if (isInfoConfirm.value) return '确认信息'
  if (kind === 'resource-return' || prompt.value?.data?.choiceMode === 'resource-return') return '确认返还'
  if (kind.includes('resource') || kind.includes('cost') || kind.includes('morale')) return '确认支付'
  if (kind.includes('target')) return '确认目标'
  if (kind.includes('slot')) return '确认位置'
  if (kind.includes('card') || ['discard', 'search'].includes(kind)) return '确认卡牌'
  return '确认选择'
})
const usesDetailCardImages = computed(() => isDisasterChoice.value || isInfoConfirm.value)
function retireDecision(el: Element) {
  if (el instanceof HTMLElement) {
    el.inert = true
    // A follow-up prompt already has the same slot. Never paint both.
    if (props.game.prompts?.length) el.hidden = true
  }
}
function waitingText() {
  if (waitingDefense.value) return '对方正在选择是否支援或抵挡'
  const waiting = waitingPrompt.value
  if (!waiting) return ''
  const authoritativeSummary = waitingPrompt.value?.waitingSummary?.trim()
  // Older in-flight setup prompts called every preparation step an optional opening effect.
  if (authoritativeSummary === '对方正在决定是否执行开局效果'
    && ['disaster-ban', 'disaster-pick', 'disaster-reveal', 'trial-order'].includes(waiting.kind))
    return legacyWaitingSummary(waiting)
  if (authoritativeSummary === '对方正在选择是否响应') return '等待对方响应'
  if (authoritativeSummary) {
    const action = authoritativeSummary.slice(authoritativeSummary.lastIndexOf('正在'))
    return authoritativeSummary.includes('正在') ? `对方${action}` : legacyWaitingSummary(waiting)
  }
  return legacyWaitingSummary(waiting)
}
function legacyWaitingSummary(waiting: NonNullable<GameState['waitingPrompt']>) {
  const action: Record<string, string> = {
    initiative: '正在选择先攻或后攻',
    'disaster-ban': '正在禁用天灾',
    'disaster-pick': '正在选择天灾',
    'disaster-reveal': '正在确认随机公开天灾',
    'disaster-trigger': '正在确认触发的天灾',
    'trial-order': '正在安排试炼顺序',
    response: '正在选择是否响应',
    'discard-cost': '正在支付响应费用',
    target: '正在选择效果目标', targets: '正在选择效果目标',
    'optional-target': '正在决定是否发动并选择目标', 'optional-targets': '正在决定是否发动并选择目标',
    'active-target': '正在选择主动效果目标',
    option: '正在选择效果', optional: '正在决定是否发动效果',
    card: '正在选择卡牌', cards: '正在选择卡牌', search: '正在查看并选择卡牌',
    discard: '正在选择弃置卡牌', order: '正在排列卡牌', slot: '正在选择战场位置',
  }
  return `对方${action[waiting.kind] ?? '正在完成当前操作'}`
}
function kindLabel() {
  if (isEffectDecision.value) return '效果确认'
  if (isInitiative.value) return '先后攻决定'
  if (isDisasterChoice.value) return prompt.value?.kind === 'disaster-ban' ? '天灾禁用' : '天灾选择'
  if (prompt.value?.kind === 'disaster-reveal') return '随机公开天灾'
  if (prompt.value?.kind === 'disaster-trigger') return '天灾触发'
  return prompt.value ? legacyPromptTitle(prompt.value) : '操作确认'
}
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()">
    <Transition name="initiative-result">
      <div v-if="initiativeResolutionMessage" class="initiative-resolution-message" role="status" aria-live="polite">{{ initiativeResolutionMessage }}</div>
    </Transition>
  </Teleport>
  <Teleport v-if="noTarget && counterHost && prompt" :to="counterHost">
    <NoTargetDock :key="decisionKey(prompt)" v-bind="noTarget" :mobile="!!mobileLayout"
      :folded="minimized" @fold="minimizePrompt" @restore="expandPrompt"
      :busy="busy || l12State.pendingAction" @choose="resolveNoTarget" />
  </Teleport>
  <Teleport v-if="passOnly && counterHost && prompt" :to="counterHost">
    <CounterDock :key="decisionKey(prompt)" :pass-only="passOnly" :prompt="prompt" :mobile="!!mobileLayout"
      :timer="autoCloseMessage ? autoCloseSeconds + '秒' : undefined" :folded="minimized"
      :busy="busy || l12State.pendingAction" @fold="minimizePrompt" @restore="expandPrompt" @submit="passResponseWindow" />
  </Teleport>
  <Teleport v-if="counter && counterHost && prompt" :to="counterHost">
    <CounterDock :key="decisionKey(prompt)" :model="counter" :prompt="prompt" :mobile="!!mobileLayout"
      :folded="minimized" :busy="busy || l12State.pendingAction" @fold="minimizePrompt" @restore="expandPrompt"
      @pick="pickCounter" @submit="submitCounter" @inspect="emit('inspectResponse', counter.card)" />
  </Teleport>
  <Teleport :to="mobileLayout && minimized && mobileDock?.context && !passiveWaiting ? mobileDock.context : passiveWaiting && passiveWaitTarget ? passiveWaitTarget : landscapeTeleportTarget()">
    <Transition name="decision" @before-leave="retireDecision">
    <div v-if="visible && !counter && !passOnly && !noTarget" class="l12-prompt-overlay" :data-tutorial-prompt-id="prompt?.promptId" :data-inline-confirm="inlineConfirm ? 'true' : 'false'" :data-tutorial-prompt-kind="prompt?.kind"
      :style="dockActive ? dockStyle : undefined" @scroll.capture="onCardStripScroll" @wheel="onCardStripWheel"
      @pointerdown="onCardStripPointerDown" @pointermove="onCardStripPointerMove" @pointerup="endCardStripPointer" @pointercancel="endCardStripPointer"
      :data-prompt-dock-reason="dockReason" :class="{ 'collection-overlay': orderModel || librarySearch || graveSearch || topReveal, 'dock-left': dockActive, 'brief-decision': inlineConfirm && (dockActive || mobileLayout), 'inline-confirm': inlineConfirm, preparation: isPreparation, 'draft-open': isDraft && !minimized, 'mulligan-open': isMulligan && !minimized, 'mulligan-folded': isMulligan && minimized && !mobileLayout, initiative: isInitiative, 'disaster-choice': isDisasterChoice, 'information-confirm': isInfoConfirm, waiting: !isInitiative && (waitingPrompt || (isMulliganPhase && !isMulligan)), 'passive-waiting': passiveWaiting, minimized: minimized && !passiveWaiting, 'inspector-active': inspectorVisible || reservePlacementDetailSpace || reserveMulliganDetailSpace, 'mobile-safe-overlay': mobileLayout && !passiveWaiting }">
      <template v-if="isDraft || orderModel || librarySearch || graveSearch || topReveal || (minimized && !passiveWaiting)">
        <LibraryOrder v-if="orderModel && prompt" v-show="!minimized" :key="decisionKey(prompt)"
          :cards="orderModel.cards" :source="orderModel.source" :bottom-only="placementMode === 'all-bottom'"
          :busy="!!readOnly || busy || l12State.pendingAction || prompt.playerIndex !== sandboxActorIndex"
          :selected="placementSelected" @minimize="minimizePrompt" @inspect="focusChoice"
          @swap="selectSwapChoice" @move="reorderAll" @place="confirmAllPlacement" />
        <DisasterDraft v-if="isDraft" v-show="!minimized"
          :key="JSON.stringify([game.matchId, sandboxActorIndex, decisionKey(prompt), displayKind, waitingPrompt?.playerIndex, readOnly])"
          :game="game" :viewer="sandboxActorIndex" :kind="displayKind" :prompt="prompt" :selected="activeSelected"
          :busy="busy || l12State.pendingAction" :read-only="readOnly" :ready="isPromptSelectionSubmittable(prompt, activeSelected)"
          @minimize="minimizePrompt" @toggle="toggle" @confirm="confirm">
          <SetupDecisionClock v-if="!minimized" :player-index="setupClockPlayerIndex" :phase="game.phase" :ranked-clock="l12State.rankedClock"
            :role-label="setupRoleLabel(setupClockPlayerIndex)" show-all-acting compact-draft :player-labels="draftClockLabels" />
        </DisasterDraft>
        <TopCardReveal v-if="topReveal && prompt && !minimized" :key="decisionKey(prompt)"
          :face="topReveal.face" :source="topReveal.source" :actions="topReveal.actions"
          :busy="busy || l12State.pendingAction" :mobile="!!mobileLayout"
          @minimize="minimizePrompt" @choose="submitReveal" />
        <GraveyardSelectionPanel v-if="graveSearch && prompt" v-show="!minimized" :key="decisionKey(prompt)"
          :zone="graveSearch" :prompt="prompt" :selected="activeSelected" :mobile="!!mobileLayout"
          :busy="busy || l12State.pendingAction" :ready="isPromptSelectionSubmittable(prompt, activeSelected)"
          :disabled-reason="disabledChoiceReason" :label="label"
          @minimize="minimizePrompt" @pick="toggle" @confirm="confirm" @decline="selected = []; confirm()" />
        <LibrarySearch v-if="librarySearch && prompt" v-show="!minimized" :key="decisionKey(prompt)"
          ref="libraryView" :search="librarySearch" :selected="activeSelected" :busy="busy || l12State.pendingAction"
          :ready="isPromptSelectionSubmittable(prompt, activeSelected)"
          @minimize="minimizePrompt" @pick="id => { if (mobileLayout) focusChoice(id); toggle(id) }" @confirm="confirm" @skip="resolveChoice('skip')" />
        <section v-if="minimized && !passiveWaiting" class="prompt-minimized-bar" role="status">
          <button :aria-label="`展开：${overlayTitle}`" ref="expandButton" aria-describedby="prompt-minimized-task" :title="minimizedTask" @click="expandPrompt">{{ minimizedButtonText }}</button>
          <span id="prompt-minimized-task" class="prompt-minimized-task">{{ minimizedTask }}</span>
          <span v-if="autoCloseMessage" class="prompt-auto-close" role="timer" :aria-label="autoCloseMessage" :title="autoCloseMessage">{{ mobileLayout ? `${autoCloseSeconds}秒` : autoCloseMessage }}</span>
          <SetupDecisionClock :player-index="setupClockPlayerIndex" :phase="game.phase" :ranked-clock="l12State.rankedClock"
            :role-label="setupRoleLabel(setupClockPlayerIndex)" :show-all-acting="isDisasterPreparation"
            :compact-draft="isDraft" :class="{ 'folded-draft-clock': isDraft }" :player-labels="isDraft ? draftClockLabels : setupRoleLabels" />
        </section>
      </template>

      <section v-else-if="isInitiative" ref="openingStage" class="opening-presentation" data-ui-contract="match-opening-stage"
        :style="{ '--opening-duration': `${openingIntroDurationMs}ms`, '--opening-dice-width': `${openingLayout.diceRowWidth}px`, '--opening-dice-font': `${openingLayout.diceFont}px`, '--opening-dice-gap': `${openingLayout.gap}px`, '--opening-dice-padding': `${openingLayout.dicePadding}px` }"
        :class="{ settled: diceSettled, skipped: openingIntroSkipped, 'compact-opening': openingLayout.compact }" role="region" aria-label="对局开场">
        <OpeningFaceoff v-if="!arrival" :game="{ you: game.you, players: initiativePlayers }" :read-only="readOnly" :skipped="openingIntroSkipped"
          :settled="diceSettled" :offset="0" />
        <div class="opening-dice-row" :style="{ animationDelay: (-entryOffset) + 'ms' }" aria-label="先后手掷骰结果">
          <div v-for="player in initiativePlayers" :key="`die-${player.playerIndex}`" class="opening-die"
            :aria-label="`${openingPlayerIdentity(player)}掷出${animatedRolls[player.playerIndex] ?? 1}点`"
            :class="{ winner: diceSettled && sideOf(game, game.diceWinner) === sideOf(game, player.playerIndex) }">
            <b>{{ dieFace(animatedRolls[player.playerIndex] ?? 1) }}</b>
            <em :title="openingPlayerIdentity(player)">{{ animatedRolls[player.playerIndex] ?? 1 }} 点 · {{ openingPlayerIdentity(player) }}</em>
          </div>
        </div>
        <div class="opening-action" :style="{ animationDelay: (-entryOffset) + 'ms' }" role="status" aria-live="polite">
          <SetupDecisionClock :player-index="setupClockPlayerIndex" :phase="game.phase" :ranked-clock="l12State.rankedClock"
            :role-label="setupRoleLabel(setupClockPlayerIndex)" />
          <template v-if="!readOnly && prompt && diceSettled">
            <strong>你取得先后手选择权</strong>
            <span>请选择本局的行动顺序</span>
            <div>
              <button v-for="choice in prompt.validChoices" :key="choice" :disabled="l12State.pendingAction"
                :data-tutorial-choice="choice" @click="resolveChoice(choice)">{{ label(choice) }}</button>
            </div>
          </template>
          <template v-else>
            <strong>{{ initiativeWinnerText() }}</strong>
            <span v-if="waitingPrompt && diceSettled">{{ waitingText() }}</span>
          </template>
        </div>
        <button v-if="!diceSettled && !openingIntroSkipped" type="button" class="initiative-skip" @click="skipOpeningIntro">跳过演出</button>
      </section>

      <section v-else-if="prompt" ref="choicePanel" tabindex="-1" class="prompt-panel prompt-choice-panel" :class="{ 'prompt-information-panel': true, 'compact-pass': compactPass, 'task-first': foldSituation, 'details-open': showSituation, 'has-card-choices': hasCardChoices, 'single-card-row': isSingleCardRow, 'effect-decision': isEffectDecision }" role="dialog" :aria-label="promptTitle">
        <!-- User decision 2026-12-03: the dialog's title row cost a full line of board
             space, so the prompt states itself in the body and the minimize control
             moved next to the confirm buttons. -->
        <header :class="{ 'effect-decision-header': isEffectDecision }">
          <h2 class="visually-hidden">{{ promptTitle }}</h2>
        </header>
        <SetupDecisionClock :player-index="setupClockPlayerIndex" :phase="game.phase" :ranked-clock="l12State.rankedClock"
          :role-label="setupRoleLabel(setupClockPlayerIndex)" :show-all-acting="isDisasterPreparation" :player-labels="setupRoleLabels" />
        <div v-if="targetGroups.length" :key="prompt.promptId" class="response-targets" role="region"
          aria-label="已选目标" tabindex="0">
          <div v-for="group in targetGroups" :key="group.id" class="response-target-group">
            <strong>{{ group.heading }} <span aria-hidden="true">→</span></strong>
            <span v-for="(label, index) in group.labels" :key="index">{{ label }}</span>
          </div>
        </div>
        <main class="prompt-choice-body" data-ui-contract="mobile-choice-scroll-body"
          @touchstart.passive="onChoiceBodyTouchStart" @touchmove="onChoiceBodyTouchMove" @touchend="onChoiceBodyTouchEnd" @touchcancel="onChoiceBodyTouchEnd">
        <div v-if="dockActive && dockSource && !inlineConfirm && (!targetGroups.length || !foldSituation || showSituation)" class="archive-detail-image prompt-source-image" :class="{ horizontal: dockSource.horizontal }">
          <CardImage :key="dockSource.cardId" :card-id="dockSource.cardId" :legacy-url="dockSource.imageUrl"
            :alt="dockSource.name" intent="detail" eager />
        </div>
        <div v-if="inlineConfirm && (dockActive || mobileLayout)" :key="prompt.promptId" class="decision-lead">
          <span v-if="dockSource && dockSource.name !== dockSource.cardId">{{ dockSource.name }}</span>
          <strong>发动效果？</strong>
        </div>
        <p v-if="promptSituation && !isInitiative" class="prompt-situation effect-decision-text l12-effect-body">{{ isEffectDecision ? decisionEffectText : promptSituation }}</p>
        <div v-if="!isInitiative" class="prompt-task-context" :class="{ 'visually-hidden': inlineConfirm && promptActor.state === 'self' && !responseLayers && !foldSituation }" :data-actor-state="promptActor.state">
          <span class="prompt-actor">{{ promptActor.label }}</span>
          <details v-if="responseLayers" :key="prompt.promptId" class="response-layers">
            <summary>查看响应顺序（{{ responseLayers.layers.length }} 层）</summary>
            <p v-for="(layer, index) in responseLayers.layers" :key="index">第{{ index + 1 }}层 · {{ layer }}</p>
          </details>
          <template v-else-if="stackedDefenseDiscard">
            <span class="prompt-selection-range" role="status">{{ promptPendingSelection }}</span>
            <details v-if="prompt.presentation?.title" :key="prompt.promptId" class="defense-cost-sources">
              <summary tabindex="0">费用来源</summary>
              {{ prompt.presentation.title }}
            </details>
          </template>
          <span v-else-if="!isPureEffectDecision && prompt.data?.choiceMode !== 'instant'" class="prompt-selection-range" role="status">
            <template v-if="!foldSituation || prompt.minChoose !== prompt.maxChoose">{{ promptSelectionRange }} · </template>{{ selectionProgress }}
          </span>
          <span v-else class="prompt-selection-range">{{ instantStatus }}</span>
          <button v-if="foldSituation" type="button" class="prompt-more" :aria-expanded="showSituation" @click="showSituation = !showSituation">
            {{ showSituation ? '收起详情' : '效果详情' }}
          </button>
        </div>
        <p v-if="promptInstruction && !isInitiative && !((responseLayers || (foldSituation && targetGroups.length && !showSituation)) && promptInstruction === '请选择1张可响应的卡牌，或选择“不响应”。')" class="prompt-instruction">{{ promptInstruction }}</p>
        <p v-if="prompt.presentation?.paymentStatus && prompt.presentation?.paymentSummary" class="prompt-payment-state"
          :data-payment-status="prompt.presentation.paymentStatus">{{ promptPaymentCopy(prompt) }}</p>
        <p v-if="promptSubmissionCopy(prompt)" class="prompt-submit-consequence"
          :class="{ 'selection-summary': foldSituation && selectionSummary }">{{ promptSubmissionCopy(prompt) }}</p>
        <p v-for="choice in supplementalChoices.filter(item => choiceConsequence(item))" :key="`exit-${choice}`" class="prompt-exit-consequence">
          {{ label(choice) }}{{ choice === 'cancel' && prompt.data?.allowCancel === 'true' ? '（立即）' : '' }}：{{ choiceConsequence(choice) }}
        </p>
        <p v-if="autoCloseMessage" class="prompt-auto-close" role="timer" aria-live="polite">{{ autoCloseMessage }}</p>
        <div v-if="isDisasterPreparation" class="disaster-preparation-history" aria-label="天灾准备进度">
          <section v-for="group in disasterHistory" :key="group.key" :class="group.key">
            <header><b>{{ group.label }}</b><span>{{ group.entries.length }}</span></header>
            <div v-horizontal-scroll-arrows="'天灾准备历史'"><button v-for="entry in group.entries" :key="entry.card.instanceId" :class="{ hidden: entry.card.hidden }"
              :aria-label="`${entry.card.name || '未揭示天灾'}，${group.label}，${entry.note}`"
              @click="focusHistoryCard(entry.card)" @mouseenter="focusHistoryCard(entry.card)">
              <img v-if="entry.card.hidden" src="/assets/l12/card-back-disaster-v3.webp" alt="未揭示天灾"/>
               <CardImage v-else :card-id="entry.card.cardId || ''" :legacy-url="entry.card.imageUrl" :alt="entry.card.name || '天灾'" intent="detail" eager/><em>{{ group.label }}</em><span>{{ entry.card.name || '未揭示天灾' }}</span><small>{{ entry.note }}</small>
            </button><p v-if="!group.entries.length">等待本阶段结果</p></div>
          </section>
        </div>
        <div v-if="showPreviewCard && previewCardId && !displayedChoices.includes(previewCardId)" v-horizontal-scroll-arrows="'预览卡牌'" class="prompt-card-strip featured-card-strip">
          <PromptCardCandidate :card-id="cardIdFor(previewCardId)" :legacy-url="imageFor(previewCardId)"
            :name="cardName(previewCardId)" :meta="cardMeta(previewCardId)" :horizontal="isHorizontalCardType(detailFor(previewCardId)?.cardType)"
            intent="detail" size="featured" @focus="focusChoice(previewCardId)" @select="focusChoice(previewCardId)"/>
        </div>
        <div v-if="placementMode === 'split-top-bottom'" class="placement-workspace">
          <section class="placement-destination top" @dragover.prevent @drop="dropPlacement('top')">
            <header><strong>放回顶部</strong><small>从左到右：左侧最靠顶，也最先抽到</small></header>
            <div v-horizontal-scroll-arrows="'牌库放置卡牌'" class="prompt-card-strip placement-row">
              <PromptCardCandidate v-for="(choice, index) in placementTop" :key="choice" size="compact"
                :card-id="cardIdFor(choice)" :legacy-url="imageFor(choice)" :name="cardName(choice)" :meta="cardMeta(choice)"
                :horizontal="isHorizontalCardType(detailFor(choice)?.cardType)" :selected="placementSelected === choice"
                :selection-order="index + 1"
                removable draggable="true"
                @dragstart="draggedChoice = choice" @dragover.prevent @drop.stop.prevent="dropPlacement('top', choice)"
                @focus="focusChoice(choice)" @select="selectSplitSwap(choice)" @remove="returnToUnassigned(choice)"/>
              <p v-if="!placementTop.length">拖到这里，或选中后点击“放回顶部”</p>
            </div>
          </section>

          <section class="placement-candidates">
            <header><strong>待安排</strong><small>拖动卡牌决定归属和顺序</small></header>
            <div v-horizontal-scroll-arrows="'牌库放置卡牌'" class="prompt-card-strip placement-row">
              <PromptCardCandidate v-for="choice in unassignedChoices" :key="choice" size="compact"
                :card-id="cardIdFor(choice)" :legacy-url="imageFor(choice)" :name="cardName(choice)" :meta="cardMeta(choice)"
                :horizontal="isHorizontalCardType(detailFor(choice)?.cardType)" :selected="placementSelected === choice"
                draggable="true" @dragstart="draggedChoice = choice" @focus="focusChoice(choice)"
                @select="placementSelected = choice; focusChoice(choice)"/>
              <p v-if="!unassignedChoices.length">全部卡牌均已安排</p>
            </div>
            <div class="placement-buttons" data-ui-contract="equal-option-group">
              <button :disabled="!placementSelected" @click="assignPlacement('top')">放回顶部</button>
              <button :disabled="!placementSelected" @click="assignPlacement('bottom')">放回底部</button>
            </div>
          </section>

          <section class="placement-destination bottom" @dragover.prevent @drop="dropPlacement('bottom')">
            <header><strong>放回底部</strong><small>其他牌抽完后，从左到右依次抽到；右侧最靠底</small></header>
            <div v-horizontal-scroll-arrows="'牌库放置卡牌'" class="prompt-card-strip placement-row">
              <PromptCardCandidate v-for="(choice, index) in placementBottom" :key="choice" size="compact"
                :card-id="cardIdFor(choice)" :legacy-url="imageFor(choice)" :name="cardName(choice)" :meta="cardMeta(choice)"
                :horizontal="isHorizontalCardType(detailFor(choice)?.cardType)" :selected="placementSelected === choice"
                :selection-order="index + 1"
                removable draggable="true"
                @dragstart="draggedChoice = choice" @dragover.prevent @drop.stop.prevent="dropPlacement('bottom', choice)"
                @focus="focusChoice(choice)" @select="selectSplitSwap(choice)" @remove="returnToUnassigned(choice)"/>
              <p v-if="!placementBottom.length">拖到这里，或选中后点击“放回底部”</p>
            </div>
          </section>
        </div>
        <Teleport v-else :to="dockOptions || 'body'" :disabled="!pinTextChoices || !dockOptions">
        <div v-horizontal-scroll-arrows="'候选卡牌'" class="prompt-choices" @focusin="keepCandidateVisible" :class="{ 'prompt-card-strip': hasCardChoices, 'effect-option-list': isEffectOptionList, 'uniform-text-option-list': isUniformTextOptionList, 'response-target-list': prompt.kind === 'response-target' }"
          :data-ui-contract="hasCardChoices ? 'equal-card-option-group' : 'equal-option-group'">
          <template v-for="choice in primaryChoices" :key="choice">
            <article v-if="prompt.kind === 'response-target'" class="response-target-row" :class="{ selected: activeSelected.includes(choice) }">
              <button class="response-target-select l12-effect-body" :aria-pressed="activeSelected.includes(choice)" :disabled="l12State.pendingAction" @click="focusChoice(choice); toggle(choice)">{{ label(choice) }}</button>
            </article>
            <PromptCardCandidate v-else-if="detailFor(choice)"
              :data-tutorial-choice="choice"
              :card-id="cardIdFor(choice)" :legacy-url="imageFor(choice)" :name="cardName(choice)" :meta="cardMeta(choice)"
              :badge="selectionHint(choice)" :position-label="positionFor(choice)"
              :consequence="choiceConsequence(choice)" :unavailable-reason="disabledChoiceReason(choice)"
              :horizontal="isHorizontalCardType(detailFor(choice)?.cardType)" :selected="activeSelected.includes(choice)"
              :unavailable="(isCardSelectionPrompt && !prompt.validChoices.includes(choice)) || conflictsWithSelectedName(prompt, activeSelected, choice) || sashQuotaFull(prompt, activeSelected, choice)"
              :intent="usesDetailCardImages ? 'detail' : 'thumb'" :size="isInfoConfirm ? 'featured' : 'standard'"
              :selection-order="!isTriggerOrder && selectedActionChoices.includes(choice) && prompt.maxChoose > 1 ? selectedActionChoices.indexOf(choice) + 1 : undefined"
              @focus="focusChoice(choice)" @select="toggle(choice)"/>
            <button v-else :class="{ selected: activeSelected.includes(choice), 'decline-action': isDeclineChoice(choice), 'unavailable-choice': Boolean(disabledChoiceReason(choice)) }"
              :data-tutorial-choice="choice"
              :disabled="l12State.pendingAction || Boolean(disabledChoiceReason(choice))" :title="disabledChoiceReason(choice)"
              :data-ui-contract="isDeclineChoice(choice) ? 'minimum-decline-action' : undefined" @click="toggle(choice)">
              <span :class="{ 'l12-effect-body': isEffectOptionList, 'l12-effect-body--compact': isEffectOptionList }">{{ label(choice) }}</span>
              <small v-if="choiceConsequence(choice)" class="choice-consequence">{{ choiceConsequence(choice) }}</small>
              <small v-if="triggerOrderHint(choice)" class="trigger-order-hint">{{ triggerOrderHint(choice) }}</small>
              <small v-if="disabledChoiceReason(choice)">{{ disabledChoiceReason(choice) }}</small>
            </button>
          </template>
        </div>
        </Teleport>
        <section v-if="triggerResolutionPreview.length" class="trigger-resolution-preview" aria-label="确认前的实际结算顺序">
          <strong>结算顺序（先 → 后）</strong>
          <ol><li v-for="choice in triggerResolutionPreview" :key="choice">{{ label(choice) }}</li></ol>
        </section>
        <section v-if="focusedCandidateDetail || reservePlacementDetailSpace" class="prompt-choice-detail"
          :class="{ 'placement-detail-reserved': reservePlacementDetailSpace, 'is-empty': !focusedCandidateDetail }"
          aria-live="polite" :aria-hidden="!focusedCandidateDetail">
          <template v-if="focusedCandidateDetail">
            <strong>{{ focusedCandidateDetail.name }}</strong>
            <span v-if="focusedCandidateDetail.meta">{{ focusedCandidateDetail.meta }}</span>
            <span v-if="focusedCandidateDetail.consequence">选择后：{{ focusedCandidateDetail.consequence }}</span>
            <span v-if="focusedCandidateDetail.unavailable" class="unavailable-reason">当前不可选择<span v-if="focusedCandidateDetail.unavailableReason">：{{ focusedCandidateDetail.unavailableReason }}</span></span>
          </template>
        </section>
        </main>
        <div v-if="pinTextChoices" ref="dockOptions" class="prompt-dock-options"></div>
        <footer v-if="!isPureEffectDecision" class="prompt-action-footer" data-ui-contract="equal-action-group">
          <button v-if="!dockActive" type="button" class="prompt-minimize prompt-minimize--footer" aria-label="最小化弹框" title="最小化"
            :disabled="l12State.pendingAction" @click="minimizePrompt">—</button>
          <template v-if="prompt.data?.choiceMode !== 'optional-add'">
            <button v-for="choice in supplementalChoices" :key="choice" class="prompt-footer-choice"
              :data-tutorial-choice="choice"
              :class="{ selected: activeSelected.includes(choice), 'decline-action': isDeclineChoice(choice) }"
              :disabled="l12State.pendingAction"
              :data-ui-contract="isDeclineChoice(choice) ? 'minimum-decline-action' : undefined"
              @click="toggle(choice)">{{ label(choice) }}</button>
          </template>
          <template v-if="placementMode === 'single-top-bottom'">
            <span>先选择 1 张手牌，再决定放回位置</span>
            <button :disabled="l12State.pendingAction || activeSelected.length !== 1" @click="resolveSinglePlacement('top')">放回顶部</button>
            <button class="primary" :disabled="l12State.pendingAction || activeSelected.length !== 1" @click="resolveSinglePlacement('bottom')">放回底部</button>
          </template>
          <template v-else-if="placementMode === 'split-top-bottom'">
            <span class="order-final-preview">顶部先抽到：{{ placementTop.map(cardName).join(' → ') || '无' }}；底部待其他牌抽完后：{{ placementBottom.map(cardName).join(' → ') || '无' }}。待安排 {{ unassignedChoices.length }} 张；每组均按左到右的顺序。</span>
            <button class="primary" :disabled="l12State.pendingAction || unassignedChoices.length > 0" @click="confirmSplitPlacement">
              {{ l12State.pendingAction ? '处理中…' : '确认排列' }}
            </button>
          </template>
          <template v-else-if="prompt.data?.choiceMode === 'optional-add'">
            <span>选择后，将在下一步排列其余展示牌返回牌库底部的顺序</span>
            <button :disabled="l12State.pendingAction" @click="resolveChoice('skip')">不发动</button>
            <button class="primary" :disabled="l12State.pendingAction || activeSelected.length !== 1" @click="resolveChoice(activeSelected[0])">加入手牌</button>
          </template>
          <template v-else-if="prompt.data?.choiceMode !== 'instant'">
            <template v-if="isTriggerOrder">
              <span class="order-final-preview" data-ui-contract="trigger-order-lifo-hint">{{ triggerResolutionPreview.length ? `确认后实际结算（先 → 后）：${triggerResolutionPreview.map(label).join(' → ')}` : '后选择的效果先结算；每个选项角标显示实际结算顺序。' }}</span>
              <button class="primary prompt-confirm-choice" data-tutorial-action="confirm-prompt" :disabled="l12State.pendingAction || activeSelected.length !== prompt.maxChoose" @click="confirm">
                {{ l12State.pendingAction ? '处理中…' : '确认发动顺序' }}
              </button>
            </template>
            <template v-else>
              <span v-if="isInfoConfirm">双方均确认后继续</span>
              <button v-if="prompt.minChoose === 0 && !isInfoConfirm" :disabled="l12State.pendingAction" @click="selected = []; confirm()">不发动</button>
              <button class="primary prompt-confirm-choice" data-tutorial-action="confirm-prompt" :disabled="l12State.pendingAction || !isPromptSelectionSubmittable(prompt, activeSelected)" @click="confirm">
                {{ l12State.pendingAction ? '处理中…' : promptConfirmLabel }}
              </button>
            </template>
          </template>
        </footer>
        <div v-if="dockActive || isPureEffectDecision" class="prompt-dock-tools">
          <button type="button" class="prompt-minimize prompt-minimize--footer" aria-label="最小化弹框" title="最小化"
            :disabled="l12State.pendingAction" @click="minimizePrompt">—</button>
        </div>
      </section>

      <section v-else-if="isMulligan" class="mulligan-stage" role="region" aria-label="起始手牌调度" tabindex="-1"
        :style="{ '--deal-count': Math.max(5, me.hand?.length ?? 0) }">
        <header>
          <small>起手调度 <i>·</i> {{ sideOf(game, game.firstPlayer) === sideOf(game, me.playerIndex) ? '我方先手' : '我方后手' }}</small>
          <h2>选择要换掉的手牌</h2>
          <button type="button" class="prompt-minimize" aria-label="最小化弹框" title="最小化" @click="minimizePrompt">−</button>
        </header>
        <div v-horizontal-scroll-arrows="'换牌候选'" class="mulligan-card-row prompt-card-strip" data-ui-contract="mobile-choice-scroll-body"
          role="group" :aria-label="mulliganInstruction">
          <PromptCardCandidate v-for="card in me.hand" :key="card.instanceId" class="mulligan-card"
            :data-tutorial-mulligan-card="card.instanceId" intent="detail"
            :card-id="card.cardId" :legacy-url="card.imageUrl" :name="card.name"
            :horizontal="isHorizontalCardType(card.cardType)" :selected="mulliganSelectedIds.includes(card.instanceId)"
            :badge="mulliganSelectedIds.includes(card.instanceId) ? '换掉' : ''" :unavailable="busy || l12State.pendingAction"
            @focus="focusChoice(card.instanceId)" @select="emit('mulliganToggle', card.instanceId)"/>
        </div>
        <footer data-ui-contract="equal-action-group">
          <button :disabled="busy || l12State.pendingAction" data-tutorial-action="keep-all-mulligan" @click="keepAllMulligan">全部保留</button>
          <button class="primary" data-tutorial-action="confirm-mulligan" :disabled="busy || l12State.pendingAction || !mulliganSelectedIds.length"
            @click="emit('mulliganConfirm')">{{ busy ? '处理中…' : mulliganSelectedIds.length ? '换掉 ' + mulliganSelectedIds.length + ' 张' : '换掉所选' }}</button>
        </footer>
        <SetupDecisionClock mulligan :player-index="setupClockPlayerIndex" :phase="game.phase" :ranked-clock="l12State.rankedClock" />
      </section>

      <section v-else class="prompt-panel waiting-panel" :class="{ 'passive-wait-panel': passiveWaiting }" role="status">
        <button v-if="!passiveWaiting" class="prompt-minimize" aria-label="最小化弹框" title="最小化" @click="minimizePrompt">—</button>
        <div v-if="isDisasterPreparation" class="disaster-preparation-history" aria-label="天灾准备进度">
          <section v-for="group in disasterHistory" :key="group.key" :class="group.key">
            <header><b>{{ group.label }}</b><span>{{ group.entries.length }}</span></header>
            <div v-horizontal-scroll-arrows="'天灾准备历史'"><button v-for="entry in group.entries" :key="entry.card.instanceId" :class="{ hidden: entry.card.hidden }"
              @click="focusHistoryCard(entry.card)" @mouseenter="focusHistoryCard(entry.card)">
              <img v-if="entry.card.hidden" src="/assets/l12/card-back-disaster-v3.webp" alt="未揭示天灾"/>
               <CardImage v-else :card-id="entry.card.cardId || ''" :legacy-url="entry.card.imageUrl" :alt="entry.card.name || '天灾'" intent="detail" eager/><span>{{ entry.card.name || '未揭示天灾' }}</span><small>{{ entry.note }}</small>
            </button><p v-if="!group.entries.length">等待本阶段结果</p></div>
          </section>
        </div>
        <PassiveWaitNotice v-if="passiveWaiting" :game="game" :title="waitingText()" :defense="waitingDefense" />
        <template v-else>
          <small>{{ isMulliganPhase ? '调度' : waitingDefense ? '进攻结算' : '对方操作' }}</small>
          <h2>{{ isMulliganPhase ? overlayTitle : waitingText() }}</h2>
          <SetupDecisionClock :player-index="setupClockPlayerIndex" :phase="game.phase" :ranked-clock="l12State.rankedClock"
            :role-label="setupRoleLabel(setupClockPlayerIndex)" :show-all-acting="isDisasterPreparation" :player-labels="setupRoleLabels" />
          <i aria-hidden="true"/><i aria-hidden="true"/><i aria-hidden="true"/>
        </template>
      </section>
    </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.opening-presentation .opening-dice-row{width:var(--opening-dice-width,360px);grid-template-columns:repeat(2,minmax(0,1fr));gap:var(--opening-dice-gap,20px)}
.opening-presentation .opening-die{min-width:0;padding:5px var(--opening-dice-padding,8px)}
.opening-presentation .opening-die b{font-size:var(--opening-dice-font,120px)}
.opening-presentation .opening-die em{box-sizing:border-box;max-width:100%;padding:4px 5px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.opening-presentation.settled .opening-dice-row,.opening-presentation.skipped .opening-dice-row{top:12%;width:min(240px,46%);gap:12px}
.opening-presentation.settled .opening-die b,.opening-presentation.skipped .opening-die b{font-size:clamp(28px,3.6vw,48px)}
.opening-action>.setup-decision-clock{display:flex;width:auto;max-width:100%;grid-template-columns:none;margin:4px 0}
.opening-presentation.compact-opening .opening-action{bottom:8px;gap:2px}
.opening-presentation.compact-opening .opening-action>strong{font-size:17px}
.opening-presentation.compact-opening .opening-action>.setup-decision-clock{padding:4px 8px;margin:0}
@media(max-width:900px){.opening-presentation.settled .opening-dice-row,.opening-presentation.skipped .opening-dice-row{width:72px;gap:8px}.opening-presentation.settled .opening-die,.opening-presentation.skipped .opening-die{padding:0}.opening-presentation.settled .opening-die b,.opening-presentation.skipped .opening-die b{font-size:28px}.opening-presentation.settled .opening-die em,.opening-presentation.skipped .opening-die em{font-size:9px;padding:2px}}
@media(max-height:500px){.opening-presentation .opening-action{gap:2px}.opening-action>.setup-decision-clock{padding:4px 8px;margin:0}.opening-presentation.settled .opening-dice-row,.opening-presentation.skipped .opening-dice-row{top:10%}}
.l12-prompt-overlay.decision-leave-active[hidden] {display:none!important}
/* One short decision at the foot of the record. Detailed prompts retain
   their scroll body and pinned actions. */
.l12-prompt-overlay.brief-decision:not(.minimized) {
  align-items:flex-end!important;justify-content:flex-end!important;pointer-events:none;
}
.l12-prompt-overlay.brief-decision .prompt-panel.prompt-choice-panel {
  position:relative;pointer-events:auto;box-sizing:border-box;height:auto!important;min-height:0!important;
  padding:14px!important;border:1px solid #53868a!important;border-top:2px solid #70d7df!important;
  background:linear-gradient(135deg,#132b30,#090e10)!important;text-align:left;
}
.brief-decision .prompt-choice-body {container-type:normal;flex:0 1 auto;gap:7px}
.brief-decision .decision-lead {display:grid;gap:7px;padding-right:40px;color:#79dce1;font-weight:700;overflow-wrap:anywhere}
.brief-decision .decision-lead strong {color:#fff7e7;font-size:1.35em;line-height:1.25}
.brief-decision .prompt-choice-body .prompt-situation {margin:0;padding:0;border:0;background:none;line-height:1.5;color:#f5dfa6;text-align:left}
.brief-decision .prompt-dock-tools {position:absolute;top:5px;right:6px;padding:0}
.brief-decision .prompt-dock-options .prompt-choices:not(.prompt-card-strip) {
  display:grid!important;grid-template-columns:minmax(0,2fr) minmax(0,3fr);gap:8px;margin:12px 0 0;padding:0;
}
.brief-decision .prompt-dock-options .prompt-choices:not(.prompt-card-strip)>button {
  min-width:0;width:100%;min-height:42px;border:1px solid #71c7cb;background:linear-gradient(#84e0dc,#61c5c8);color:#071515;font-weight:800;
}
.brief-decision .prompt-dock-options .prompt-choices:not(.prompt-card-strip)>button.decline-action {
  order:-1;background:#0c1619;color:#fff7e7;border-color:#688183;font-weight:500;
}
.brief-decision .prompt-choices>button:hover:not(:disabled) {filter:brightness(1.14)}
.brief-decision:not([hidden]).decision-leave-active {transition:opacity .18s ease-in}
.brief-decision.decision-leave-to {opacity:0}
.brief-decision .prompt-choice-panel {animation:decision-in .2s ease-out}
.brief-decision .decision-lead {animation:decision-in .15s ease-out}
@keyframes decision-in {from {opacity:0;translate:0 6px}}
:global(html[data-l12-animation="off"] .brief-decision :is(.prompt-choice-panel,.decision-lead)) {animation:none}
:global(html[data-l12-animation="off"] .brief-decision.decision-leave-active) {transition:none}
.l12-prompt-overlay.collection-overlay:not(.minimized) {
  padding:0!important;background:radial-gradient(ellipse at center,#10282bd9,#03080ef5 78%)!important;
  backdrop-filter:blur(5px);
}
.l12-prompt-overlay.collection-overlay:not(.mobile-safe-overlay):has(.reveal-stage,.order-stage) {z-index:3150!important}
.collection-overlay.minimized .prompt-minimized-task {display:none}
.collection-overlay.minimized .prompt-minimized-bar button {white-space:normal}
</style>

<style scoped>
.prompt-choices.response-target-list{display:flex;flex-direction:column;align-items:stretch;gap:8px;overflow:auto}
.response-target-row{display:flex;box-sizing:border-box;height:70px;min-height:70px;max-height:70px;flex:none;align-items:stretch;gap:8px;border:1px solid #52615d;background:#10191a;overflow:hidden}
.response-target-row.selected{border-color:#79d2ce;box-shadow:inset 0 0 0 1px #79d2ce}
.response-target-select{flex:1;min-width:0;padding:12px;border:0;background:transparent;color:#eee;text-align:left;white-space:pre-wrap;overflow:hidden;overflow-wrap:anywhere}
@keyframes dice-shake{from{transform:rotate(-9deg) scale(.94)}to{transform:rotate(9deg) scale(1.05)}}@keyframes dice-land{0%{transform:scale(1.35) rotate(18deg)}100%{transform:scale(1) rotate(0)}}
.l12-prompt-overlay{position:fixed!important;z-index:2147483600!important;inset:0;box-sizing:border-box;display:flex!important;width:100vw;height:100vh;align-items:center!important;justify-content:center!important;padding:18px;background:rgba(2,4,5,.48)!important;backdrop-filter:blur(3px)}
.l12-prompt-overlay.inspector-active:not(.dock-left):not(.minimized){--inspector-safe-lane:clamp(118px,19vw,258px);padding-left:var(--inspector-safe-lane)}.l12-prompt-overlay.inspector-active:not(.dock-left):not(.minimized) .prompt-panel{max-width:calc(100vw - var(--inspector-safe-lane) - 18px)}
.prompt-panel{position:relative;width:min(760px,calc(100vw - 36px));max-height:calc(100vh - 36px);margin:auto;padding:16px;overflow-x:hidden;overflow-y:auto}
.prompt-panel header{position:relative;padding-right:44px}.prompt-minimize{position:absolute;right:0;top:0;box-sizing:border-box;width:36px;height:32px;border:1px solid #8b918d;background:#111718;color:#fff;font-size:max(18px,var(--l12-board-copy,13px));line-height:18px}.prompt-minimize:hover{border-color:#70d7df;background:#174e54}
@media(min-width:761px){.prompt-panel>header{padding-left:44px;padding-right:0}.prompt-panel>header .prompt-minimize{left:0;right:auto}}
.l12-prompt-overlay.initiative .prompt-panel{width:min(480px,calc(100vw - 32px));padding:24px}.l12-prompt-overlay.initiative .prompt-choices{display:grid;grid-template-columns:1fr 1fr;min-height:112px;align-items:stretch}.l12-prompt-overlay.initiative .prompt-choices>button{width:100%;max-width:none;min-height:92px;border:2px solid #eeeadf;background:#121718;color:#fff;font-size:max(18px,var(--l12-board-copy,13px))}.l12-prompt-overlay.initiative .prompt-choices>button:hover,.l12-prompt-overlay.initiative .prompt-choices>button.selected{border-color:#7de1e7;background:#1b6f77;color:#fff}
.prompt-panel.has-card-choices{width:min(920px,calc(100vw - 36px))}.prompt-card-strip{display:flex;min-width:0;max-width:100%;flex-wrap:nowrap;align-items:flex-start;justify-content:flex-start;gap:8px;padding:10px 3px;overflow-x:auto;overflow-y:hidden;scrollbar-color:#65706d #111516;scrollbar-width:thin}
/* User decision 2026-12-03: a multi-card dialog (e.g. 花魁的馈赠) must show six cards
   in one row without sideways scrolling; the card art may shrink to make that fit.
   Above six the strip wraps to a second row instead of scrolling. */
/* The candidate width is driven by --l12-dialog-card-w through a contract-owned
   !important rule, so six-per-row is achieved by resizing the variable rather than by
   fighting that rule: the strip divides its own width into six equal tracks. */
@container (max-height: 340px) {
.prompt-choice-body > .prompt-choices.prompt-card-strip{
  /* User decision 2026-12-03: five candidates per row on a phone; six made the art
     too small to identify.  Four 8px gaps sit between five tracks. */
  --l12-dialog-card-w:max(76px,calc((100% - 32px) / 5));
  --l12-dialog-copy:11px;
  /* The candidate height is --l12-contained-card-h, derived from --l12-dialog-card-h and
     the body height (100cqh).  The body also carries the instruction lines, so the card
     has to leave that room: otherwise the whole dialog scrolls vertically. */
  --l12-dialog-card-h:calc(100cqh - 104px);
}
}
/* Five tracks only when they fit. Keep the existing sideways paging and
   allow short choice bodies to show art beside the name, above the footer. */
@container (max-height: 178px) {
  .prompt-choice-body > .prompt-choices.prompt-card-strip:not(.placement-row):not(.all-placement-row) {
    --l12-dialog-card-w:132px;
  }
  :global(html[data-l12-mobile=true][data-l12-viewport=landscape] .l12-prompt-overlay.mobile-safe-overlay .prompt-panel.prompt-choice-panel .prompt-choices.prompt-card-strip:not(.placement-row):not(.all-placement-row) > .prompt-card-candidate:not(.size-featured):not(.has-battlefield-position)) {
    --l12-contained-card-h:clamp(54px,calc(100cqh - 84px),98px);
    grid-template-columns: minmax(0, 43%) minmax(0, 1fr) !important;
    grid-template-rows: minmax(0,1fr) !important;
    align-items:center;
  }
}
/* The title row is gone (its heading stays for screen readers only), so the panel's
   first row is the prompt body and the minimize sits at the end of the action row. */
.prompt-choice-panel > header{display:none}
:is(.prompt-action-footer,.prompt-dock-tools) .prompt-minimize--footer{order:1;position:static!important;inset:auto!important;flex:0 0 auto;box-sizing:border-box;width:44px!important;min-width:44px!important;max-width:44px!important;height:44px!important;min-height:44px!important;max-height:44px!important;margin:0 0 0 auto;padding:0;border:1px solid #4a5552;background:#141a1b;color:#d9d8cf;font-size:17px;font-weight:900;line-height:1}
/* The whole card — art, name and state — must fit the dialog without vertical
   scrolling; only sideways scrolling is allowed.  The art is therefore sized from the
   viewport height so the card column always ends above the footer. */
@container (max-height: 340px) {
.prompt-choices.prompt-card-strip :deep(.prompt-card-candidate){height:auto!important;min-height:0!important;max-height:none!important;grid-template-rows:minmax(0,1fr) auto!important}
.prompt-card-strip :deep(.prompt-card-candidate .l12-card-image){width:calc(100% - 6px)!important;height:auto!important;aspect-ratio:5 / 7}
}
/* User decision 2026-12-03: below the art only the card name is needed; the meta and
   state lines (费用/牌库/已选择/当前不可选择) are redundant inside a candidate card. */
.prompt-card-strip :deep(.prompt-card-candidate__meta),
.prompt-card-strip :deep(.prompt-card-candidate__state){display:none!important}
/* Six cards across leaves each card about 70-80px wide.  The panel-level contract rule
   pins the name to --l12-dialog-copy with height:100%!important, so the only workable
   lever is the font size, forced here; at 11px a long name fits the box in two lines. */
.prompt-card-strip :deep(.prompt-card-candidate__name){line-height:1.2}
.prompt-card-strip :deep(.prompt-card-candidate__state){font-size:11px}.prompt-choices.prompt-card-strip{max-height:none}.featured-card-strip{justify-content:center;margin:2px auto}
.prompt-choices.effect-option-list{display:grid;max-width:100%;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));align-items:stretch;gap:8px;margin:10px auto 4px;padding:2px 1px 2px;overflow:visible}.prompt-choices.effect-option-list>button{width:100%;min-width:0;max-width:none;min-height:54px;padding:10px 16px;border:2px solid #d9d8cf;background:#101516;color:#fff;font-size:var(--l12-board-copy,13px);font-weight:900;line-height:1.55;text-align:left;white-space:normal}.prompt-choices.effect-option-list>button:hover,.prompt-choices.effect-option-list>button.selected{border-color:#70d7df;background:#174e54;color:#fff}
.prompt-choices.effect-option-list>button{position:relative}.trigger-order-hint{position:absolute;left:4px;top:4px;display:block;margin:0;padding:2px 5px;border:1px solid #f2d56d;background:#241b07;color:#ffe78d;font-size:var(--l12-board-micro,9px);font-weight:900;line-height:1.2}
.prompt-choices>button.decline-action,.prompt-action-footer>button.decline-action{box-sizing:border-box;min-width:112px!important;min-height:44px!important;padding:9px 16px!important;font-size:var(--l12-board-copy,13px)!important;line-height:1.35}
.effect-decision-header h2{margin-bottom:8px}.effect-decision-text{margin:0;padding:11px 13px;border:1px solid #3b4542;background:#0b1011;color:#eef0eb;font-size:var(--l12-board-copy,13px);line-height:1.75;white-space:pre-wrap}.prompt-panel.effect-decision .prompt-choices.effect-option-list{max-width:520px}.prompt-panel.effect-decision .prompt-choices.effect-option-list>button{text-align:center;font-size:var(--l12-board-copy,13px)}
.prompt-instruction,.prompt-payment-state,.prompt-submit-consequence{margin:6px 3px;padding:5px 8px;border-left:3px solid #425551;background:#0b1112;color:#cfd8d3;font-size:var(--l12-board-copy,13px);font-weight:800;line-height:1.45}.choice-consequence{display:block;margin-top:4px;color:#9fb8b4;font-size:var(--l12-board-micro,9px);line-height:1.3}
.prompt-exit-consequence{margin:6px 3px;color:#d3ded8;font-size:var(--l12-board-copy,13px);line-height:1.45}.prompt-payment-state[data-payment-status="paid"]{border-left-color:#f4d994;color:#f4d994}.prompt-payment-state[data-payment-status="pending"]{border-left-color:#d69b58}.prompt-minimized-task{min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.prompt-auto-close{margin:8px 3px;padding:8px 10px;border-left:3px solid #d5b85e;background:#211c0f;color:#f1d77d;font-size:var(--l12-board-copy,13px);font-weight:900;line-height:1.45}.prompt-minimized-bar .prompt-auto-close{max-width:min(360px,calc(100vw - 32px));margin:0;box-shadow:0 12px 35px #000}
.prompt-panel.single-card-row{width:min(920px,calc(100vw - 36px))}.l12-prompt-overlay.information-confirm .prompt-panel{width:min(850px,calc(100vw - 36px));overflow-y:auto}.l12-prompt-overlay.information-confirm .prompt-card-strip{justify-content:center}.mulligan-panel{width:min(920px,calc(100vw - 36px))!important}.l12-prompt-overlay.disaster-choice .prompt-panel{width:min(980px,calc(100vw - 36px))}
.placement-workspace{display:grid;grid-template-columns:1fr 1.1fr 1fr;gap:8px;min-height:166px;margin:9px 3px;padding:8px;border:1px solid rgba(238,238,228,.28);background:#090d0e}.placement-workspace>section{min-width:0;padding:7px;border:1px solid #39413f;background:#101516}.placement-workspace>section>header{display:block;min-height:32px;padding:0 0 5px;border-bottom:1px solid #323a38}.placement-workspace>section>header strong{display:block;color:#fff;font-size:var(--l12-board-copy,13px)}.placement-workspace>section>header small{display:block;margin-top:2px;color:#7f8884;font-size:var(--l12-board-copy,13px);line-height:1.35}.placement-destination.top{border-color:#3b9da5}.placement-destination.bottom{border-color:#9c3f46}.placement-row{min-height:124px;align-items:center;gap:4px;padding:5px 1px}.placement-row>p{margin:auto;color:#626b68;font-size:var(--l12-board-copy,13px);line-height:1.5;text-align:center}.placement-buttons{display:grid;grid-template-columns:1fr 1fr;gap:5px}.placement-buttons button{box-sizing:border-box;height:44px;min-height:44px;max-height:44px;padding:5px 3px;border:1px solid #dcd8cc;background:#1a2020;color:#fff;font-size:var(--l12-board-copy,13px);font-weight:900;line-height:1.25;text-align:center;white-space:normal;overflow:hidden;text-wrap:balance}.placement-buttons button:first-child{border-color:#5cbac1}.placement-buttons button:last-child{border-color:#ba555c}.placement-buttons button:disabled{opacity:.38}
.all-placement-workspace{display:grid;grid-template-columns:62px minmax(0,1fr) 62px;align-items:center;gap:8px;margin:10px 3px;padding:10px;border:1px solid rgba(238,238,228,.28);background:#090d0e}.all-placement-row{min-width:0;padding:5px}.all-placement-row>:first-child{margin-inline-start:auto}.all-placement-row>:last-child{margin-inline-end:auto}.placement-edge{color:#fff;font-size:max(18px,var(--l12-board-copy,13px));font-weight:900;letter-spacing:.28em;text-align:center;writing-mode:vertical-rl}.top-edge{color:#70d7df}.bottom-edge{color:#d76069}
.prompt-card-detail{display:grid;min-height:112px;grid-template-columns:130px 1fr;gap:14px;margin:0 3px 10px;padding:10px;border:1px solid rgba(238,238,228,.32);background:#090d0e}.prompt-card-detail>.l12-card-image{width:130px;height:108px;background:#050708}.prompt-card-detail small{color:#70d7df;font-size:var(--l12-board-copy,13px);letter-spacing:.12em}.prompt-card-detail h3{margin:3px 0 5px;color:#fff;font-size:max(16px,var(--l12-board-copy,13px))}.prompt-card-detail dl{display:flex;gap:12px;margin:0}.prompt-card-detail dl div{display:flex;gap:4px}.prompt-card-detail dt{color:#777f7c;font-size:var(--l12-board-copy,13px)}.prompt-card-detail dd{margin:0;color:#fff;font-size:var(--l12-board-copy,13px);font-weight:900}.prompt-card-detail p{max-height:48px;margin:5px 0 0;overflow:auto;color:#c9cdc7;font-size:var(--l12-board-copy,13px);font-weight:800;line-height:1.55;white-space:pre-wrap}
.prompt-panel footer button.primary{border:2px solid var(--battle-gold)!important;background:var(--battle-primary)!important;color:#30200e!important}.prompt-panel footer button.primary:disabled{border-color:#646966!important;background:#2a2e2d!important;color:#929792!important}.l12-prompt-overlay.waiting{background:rgba(2,4,5,.3)!important;backdrop-filter:blur(2px)}.waiting-panel{position:relative;width:min(430px,calc(100vw - 32px));padding:25px;text-align:center}.waiting-panel>.prompt-minimize{right:10px;top:10px}.waiting-panel small{color:#73d7de;font-size:var(--l12-board-copy,13px);letter-spacing:.16em}.waiting-panel h2{margin:10px 0;color:#fff;font-size:max(21px,var(--l12-board-copy,13px))}.waiting-panel p{color:#c0c5bf;font-size:var(--l12-board-copy,13px)}.waiting-panel i{display:inline-block;width:7px;height:7px;margin:10px 5px 0;transform:rotate(45deg);background:linear-gradient(135deg,#bbeeed,#58bdbf);animation:waiting-pulse calc(1.4s * var(--l12-animation-scale,1)) ease-in-out infinite}.waiting-panel i:nth-of-type(2){animation-delay:.2s}.waiting-panel i:nth-of-type(3){animation-delay:.4s}@keyframes waiting-pulse{0%,70%,100%{opacity:.36}35%{opacity:1}}
:global(html[data-l12-animation="off"] .waiting-panel i){animation:none}
.l12-prompt-overlay.minimized{z-index:2147483600;inset:auto 16px 66px auto;width:auto;height:auto;padding:0;background:transparent!important;backdrop-filter:none;pointer-events:none}.prompt-minimized-bar{display:grid;grid-template-columns:minmax(0,1fr);min-width:0;gap:6px;pointer-events:auto}.prompt-minimized-bar button{box-sizing:border-box;width:100%;padding:7px 12px;border:1px solid #70d7df;background:#174e54;color:#fff;font-size:var(--l12-board-copy,13px);font-weight:900;box-shadow:0 12px 35px #000}
@media(max-width:760px){.l12-prompt-overlay.minimized{right:10px;bottom:60px}}
@media(max-width:520px){.l12-prompt-overlay.inspector-active:not(.dock-left):not(.minimized){--inspector-safe-lane:92px;padding:8px 8px 8px var(--inspector-safe-lane)}.l12-prompt-overlay.inspector-active:not(.dock-left):not(.minimized) .prompt-panel{max-width:calc(100vw - var(--inspector-safe-lane) - 8px);padding:10px}}
/* 天灾卡是横版；所有天灾准备、公开、触发与详情场景共用同一比例。 */
.prompt-card-detail.disaster{grid-template-columns:minmax(220px,320px) 1fr}
.prompt-card-detail.disaster>.l12-card-image{width:100%;height:auto;aspect-ratio:8/5}
@media(max-width:700px){.placement-workspace{grid-template-columns:1fr;max-height:430px;overflow:auto}.all-placement-workspace{grid-template-columns:44px minmax(0,1fr) 44px}.placement-edge{font-size:var(--l12-board-copy,13px)}}
.l12-prompt-overlay.preparation .prompt-panel{width:min(1100px,calc(100vw - 36px))}
.disaster-preparation-history{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;margin:10px 0 12px;padding:9px;border:1px solid #3c4646;background:#080c0d;text-align:left}.disaster-preparation-history>section{min-width:0;border:1px solid #394240;background:#101516}.disaster-preparation-history>section>header{display:flex;align-items:center;justify-content:space-between;padding:6px 8px;border-bottom:1px solid #333c3a}.disaster-preparation-history>section>header b{font-size:var(--l12-board-copy,13px)}.disaster-preparation-history>section>header span{display:grid;width:19px;height:19px;place-items:center;background:#232a28;color:#fff;font:900 var(--l12-board-copy,13px) monospace}.disaster-preparation-history>section>div{display:flex;min-height:78px;align-items:center;gap:5px;overflow-x:auto;padding:6px}.disaster-preparation-history button{display:flex;width:112px;min-width:112px;flex-direction:column;gap:3px;padding:3px;border:2px solid #68706d;background:#080b0c;color:#fff}.disaster-preparation-history img,.disaster-preparation-history .l12-card-image{width:102px;height:auto;aspect-ratio:8/5}.disaster-preparation-history button span{overflow:hidden;font-size:var(--l12-board-copy,13px);font-weight:900;text-overflow:ellipsis;white-space:nowrap}.disaster-preparation-history p{margin:auto;color:#626b68;font-size:var(--l12-board-copy,13px)}.disaster-preparation-history .banned button{border-color:#a83c46;box-shadow:0 0 8px rgba(168,60,70,.22)}.disaster-preparation-history .banned>header b{color:#ef7780}.disaster-preparation-history .revealed button{border-color:#d1b76c;box-shadow:0 0 8px rgba(209,183,108,.2)}.disaster-preparation-history .revealed>header b{color:#e8cf83}.disaster-preparation-history .chosen button{border-color:#3f9d73;box-shadow:0 0 8px rgba(63,157,115,.24)}.disaster-preparation-history .chosen>header b{color:#79d2a7}.l12-prompt-overlay.preparation .waiting-panel{width:min(1100px,calc(100vw - 36px));padding:16px 20px 22px}.l12-prompt-overlay.preparation .waiting-panel>small{display:block;margin-top:12px}
.disaster-preparation-history{grid-template-columns:minmax(260px,.8fr) minmax(420px,1.2fr)}.disaster-preparation-history button small{display:block;width:100%;overflow:hidden;color:#9ca6a1;font-size:var(--l12-board-copy,13px);font-weight:900;text-align:center;text-overflow:ellipsis;white-space:nowrap}.disaster-preparation-history .chosen button small{color:#78d1a6}
@media(max-width:700px){.disaster-preparation-history{grid-template-columns:1fr;max-height:260px;overflow:auto}.disaster-preparation-history>section>div{min-height:68px}.disaster-preparation-history button{width:96px;min-width:96px}.disaster-preparation-history img,.disaster-preparation-history .l12-card-image{width:86px}}
.opening-presentation{position:relative;width:100%;height:100%;isolation:isolate;overflow:hidden;color:#fff;pointer-events:none}
.opening-dice-row{position:absolute;z-index:8;left:50%;top:41%;display:grid;width:min(820px,86vw);grid-template-columns:1fr 1fr;gap:clamp(180px,31vw,470px);transform:translate(-50%,-50%);animation:opening-dice-enter calc(var(--opening-duration) * var(--l12-animation-scale,1)) ease both}.opening-die{display:grid;justify-items:center;padding:14px 18px;color:#fff;text-shadow:0 5px 18px #000}.opening-die b{font-size:clamp(88px,12vw,156px);line-height:.88;filter:drop-shadow(0 10px 18px rgba(0,0,0,.72));animation:dice-shake calc(180ms * var(--l12-animation-scale,1)) infinite alternate}.opening-die em{margin-top:7px;padding:4px 11px;border:1px solid #8c7650;background:rgba(7,10,11,.9);color:#f4d778;font-size:max(15px,var(--l12-board-copy,13px));font-style:normal;font-weight:900}.opening-die.winner b{color:#fff2c7;filter:drop-shadow(0 0 18px rgba(228,189,88,.78)) drop-shadow(0 10px 18px rgba(0,0,0,.72))}.opening-presentation.settled .opening-die b{animation:dice-land calc(320ms * var(--l12-animation-scale,1)) ease-out}
.opening-action{position:absolute;z-index:10;left:50%;bottom:clamp(18px,8vh,72px);display:grid;min-width:min(420px,calc(100vw - 32px));justify-items:center;gap:5px;text-align:center;text-shadow:0 3px 9px #000;transform:translateX(-50%);pointer-events:auto}.opening-action>strong{color:#fff2c7;font-size:max(20px,var(--l12-board-copy,13px));font-weight:900}.opening-action>span{color:#d5ddd8;font-size:var(--l12-board-copy,13px);font-weight:800}.opening-action>div{display:grid;width:min(420px,calc(100vw - 32px));grid-template-columns:1fr 1fr;gap:10px;margin-top:8px}.opening-action button{box-sizing:border-box;min-height:48px;padding:9px 18px;border:2px solid #eeeadf;background:#121718;color:#fff;font-size:max(16px,var(--l12-board-copy,13px));font-weight:900}.opening-action button:hover,.opening-action button:focus-visible{border-color:#70d7df;background:#174e54}.opening-action button:disabled{opacity:.48}
.initiative-skip{position:absolute;z-index:12;right:14px;bottom:14px;box-sizing:border-box;min-width:96px;min-height:44px;padding:7px 12px;border:1px solid #7e8985;background:#111718;color:#fff;font-size:var(--l12-board-copy,13px);font-weight:900;pointer-events:auto}.initiative-skip:hover,.initiative-skip:focus-visible{border-color:#70d7df;background:#174e54}
.opening-presentation.settled .opening-dice-row,.opening-presentation.skipped .opening-dice-row{opacity:1;animation:none}
.initiative-resolution-message{position:fixed;z-index:2147483650;left:50%;top:50%;max-width:min(520px,calc(100vw - 32px));color:#fff2c7;font-size:clamp(32px,5vw,64px);font-weight:900;letter-spacing:.12em;text-align:center;text-shadow:0 3px 0 #201707,0 0 20px rgba(228,189,88,.65),0 12px 28px #000;transform:translate(-46%,-50%);pointer-events:none!important}.initiative-result-enter-active,.initiative-result-leave-active{transition:opacity calc(160ms * var(--l12-animation-scale,1)) ease,transform calc(160ms * var(--l12-animation-scale,1)) ease}.initiative-result-enter-from,.initiative-result-leave-to{opacity:0;transform:translate(-46%,-45%) scale(.96)}
/* The overlay's content box excludes the desktop inspector. On rotated phones
   it follows the logical battlefield, including when the viewport changes. */
.l12-prompt-overlay.draft-open:not(.mobile-safe-overlay) { z-index:3150!important }
.l12-prompt-overlay.draft-open:not(.minimized) {
  padding:0!important;overflow:hidden;backdrop-filter:blur(6px);background:transparent!important;
}
.l12-prompt-overlay.mulligan-open {
  container-type:size; padding:0!important;
  background:radial-gradient(ellipse at 50% 47%,#12272b8c,#050d13f5 86%)!important;
  backdrop-filter:blur(6px);
}
.l12-prompt-overlay.mulligan-open.inspector-active:not(.mobile-safe-overlay) { padding-left:17.5vw!important }
.l12-prompt-overlay.mulligan-open.mobile-safe-overlay { padding:0!important }
.mulligan-stage {
  --gap:clamp(6px,1.15cqw,22px);
  --face:clamp(76px,min(29cqh,calc((100cqw - 28px + var(--gap)) / var(--deal-count) - var(--gap))),244px);
  --lift:clamp(10px,2.6cqh,24px);
  --check:clamp(18px,2.4cqw,36px);
  --headroom:calc(var(--lift) + var(--check) * .5 + 4px);
  --footroom:clamp(20px,3.3cqh,34px);
  display:grid; grid-template-columns:minmax(0,1fr); align-content:center; justify-items:center;
  gap:clamp(4px,1.8cqh,22px); width:100%; min-width:0; max-height:100%;
  box-sizing:border-box; text-align:center; color:#faf7f0; outline:none;
}
.mulligan-stage header {position:relative;width:100%;display:grid;justify-items:center;gap:1.1cqh;text-shadow:0 3px 9px #000}
.mulligan-stage header small {
  display:flex;align-items:center;gap:1em;color:#f4cf8b;font-size:clamp(13px,1.48cqw,23px);font-weight:800;letter-spacing:.09em;
}
.mulligan-stage header i {font-style:normal}
.mulligan-stage header small::before,.mulligan-stage header small::after {
  content:"";width:min(7cqw,calc(50cqw - 258px));height:1px;background:linear-gradient(90deg,transparent,#f0ca7e);
}
.mulligan-stage header small::after {transform:scaleX(-1)}
.mulligan-stage h2 {margin:0;color:#faf7f0;font-size:clamp(19px,min(3cqw,5.8cqh),44px);line-height:1.25}
.mulligan-stage .prompt-minimize {
  position:absolute;inset:50% 2cqw auto auto;transform:translateY(-50%);width:44px;height:44px;
  color:#d9e6e4;background:#0f1c20be;border:1px solid #57726f;font-size:24px;
}
.mulligan-stage .mulligan-card-row {
  position:relative;display:flex;box-sizing:border-box;width:100%;min-height:0;max-height:100%;
  height:calc(var(--face) * 1.4 + var(--headroom) + var(--footroom));
  padding:var(--headroom) 12px var(--footroom);margin:1.2cqh 0;gap:var(--gap);
  align-items:flex-start;justify-content:safe center;overflow-x:auto;overflow-y:hidden;
  scrollbar-width:none;touch-action:pan-x;overscroll-behavior-inline:contain;
}
.mulligan-card-row :deep(.mulligan-card.prompt-card-candidate) {
  display:block;position:relative;box-sizing:border-box;flex:0 0 var(--face);width:var(--face);min-width:var(--face);
  height:calc(var(--face) * 1.4)!important;min-height:0;max-height:none;padding:0;border:0;border-radius:5%;background:transparent;
  overflow:visible;box-shadow:0 1.1cqh 1.5cqh #000a;
  transition:transform calc(160ms * var(--l12-animation-scale,1)) ease,box-shadow calc(160ms * var(--l12-animation-scale,1));
}
.mulligan-card-row :deep(.mulligan-card .l12-card-image) {
  width:100%!important;height:100%!important;border-radius:5%;object-fit:contain;transform:none;
}
.mulligan-card-row :deep(.mulligan-card .prompt-card-candidate__name),
.mulligan-card-row :deep(.mulligan-card .prompt-card-candidate__meta),
.mulligan-card-row :deep(.mulligan-card .prompt-card-candidate__state) {display:none!important}
.mulligan-card-row :deep(.mulligan-card.selected) {
  transform:translateY(calc(-1 * var(--lift)));outline:2px solid #f4ce79;
  box-shadow:0 0 20px #efb04f66;z-index:1;
}
.mulligan-card-row :deep(.mulligan-card.selected)::before {
  content:"✓";position:absolute;z-index:2;top:calc(-.4 * var(--check));right:calc(-.28 * var(--check));
  width:var(--check);height:var(--check);display:grid;place-items:center;border-radius:50%;
  border:1px solid #544027;background:#f5ce7b;color:#1a1914;font-size:clamp(13px,1.6cqw,24px);font-weight:900;
}
.mulligan-card-row :deep(.mulligan-card .prompt-card-candidate__badge) {
  top:100%;left:50%;transform:translate(-50%,-20%);font-size:clamp(12px,1.3cqw,20px);
  padding:.22em .86em;white-space:nowrap;background:#2d2215;border:1px solid #edc772;color:#ffdc92;
}
.mulligan-card-row :deep(.mulligan-card:focus-visible) {outline:2px solid #9bf9f0;outline-offset:4px}
.mulligan-stage footer {display:flex;justify-content:center;gap:var(--gap)}
.mulligan-stage footer button {
  box-sizing:border-box;width:max(116px,15cqw);min-height:48px;height:6.45cqh;padding:4px 8px;
  font-size:clamp(15px,1.55cqw,23px);background:linear-gradient(#1b292c,#0f191c);
  color:#e1ebe9;border:1px solid #76908f;font-weight:800;cursor:pointer;
}
.mulligan-stage footer button.primary {background:linear-gradient(#276365,#1e4c50);border-color:#7fe2db;color:#e7fffc}
.mulligan-stage footer button:disabled {opacity:.48;cursor:default}
.mulligan-stage button:enabled:is(:hover,:focus-visible) {border-color:#ffe1a7;box-shadow:0 0 14px #f9c77344}
.mobile-safe-overlay .mulligan-stage {--face:clamp(76px,min(27cqh,calc((100cqw - 28px + var(--gap)) / var(--deal-count) - var(--gap))),190px);gap:1.25cqh}
.l12-prompt-overlay.mobile-safe-overlay .mulligan-stage .mulligan-card-row {max-height:100%;margin:0}
.mobile-safe-overlay .mulligan-stage .prompt-minimize {right:clamp(126px,16.5cqw,170px)}
/* Keep the normal action and hand accessible below the desktop log. */
@container (max-width:520px) and (max-height:360px) {
  .mobile-safe-overlay .mulligan-stage header { padding-right:32px; box-sizing:border-box }
}
.l12-prompt-overlay.minimized.mulligan-folded {
  right:calc(max(0px,(100vw - 177.7778vh) / 2) + 16px);
  bottom:calc(max(0px,(100vh - 56.25vw) / 2) + clamp(90px,11vh,132px));
}
/* The folded preparation slot is just 44px high, including both players. */
.prompt-minimized-bar .folded-draft-clock {
  display:grid !important; grid-template-columns:minmax(0,1fr); align-content:center;
  grid-auto-flow:row; gap:2px !important; padding:1px !important;
}
.prompt-minimized-bar .folded-draft-clock :deep(.setup-clock-entry) {
  flex-wrap:nowrap; gap:2px; line-height:1.1; white-space:nowrap;
}
.prompt-minimized-bar .folded-draft-clock :deep(.setup-clock-entry span) {
  display:block !important; font-size:9px; color:#f0df9d;
}
.prompt-minimized-bar .folded-draft-clock :deep(strong) {
  font-size:10px !important; letter-spacing:-.04em; white-space:nowrap;
}
.mulligan-folded .prompt-minimized-bar {display:flex;align-items:center;max-width:min(360px,15vw,27vh)}
.mulligan-folded .prompt-minimized-bar button {width:auto;min-width:0;min-height:42px;padding:6px;white-space:normal;text-wrap:balance}
.mulligan-folded .prompt-minimized-task,.mulligan-folded :deep(.setup-clock-entry span) {display:none}
.mulligan-folded :deep(.setup-decision-clock) {margin:0;min-height:42px;gap:2px}
.mulligan-card-row :deep(.mulligan-card:not(:has(.l12-card-image)) .prompt-card-candidate__name),
.mulligan-card-row :deep(.mulligan-card .l12-card-image[data-source="placeholder"] + .prompt-card-candidate__name) {
  display:grid!important;position:absolute;inset:0;place-items:center;height:auto;
  background:#0f1c20da;color:#faf7f0;white-space:normal;
}
@keyframes opening-dice-enter{0%,79%{opacity:0;transform:translate(-50%,-42%) scale(.8)}85%,100%{opacity:1;transform:translate(-50%,-50%) scale(1)}}
:global(html[data-l12-animation="off"] .opening-dice-row),:global(html[data-l12-animation="off"] .opening-die b){animation:none!important}
:global(html[data-l12-animation="off"] .initiative-result-enter-active),:global(html[data-l12-animation="off"] .initiative-result-leave-active){transition:none!important}
:global(html[data-l12-animation="off"] .opening-dice-row){opacity:1}
@media(max-width:900px) and (max-height:500px){.opening-dice-row{top:37%;width:min(580px,82vw);gap:clamp(110px,27vw,260px)}.opening-die{padding:5px 8px}.opening-die em{font-size:var(--l12-board-micro,9px)}.opening-die b{font-size:clamp(64px,13vw,92px)}.opening-action{bottom:8px}.opening-action>strong{font-size:max(17px,var(--l12-board-copy,13px))}.initiative-skip{right:8px;bottom:8px;min-height:46px}}
.l12-prompt-overlay,.l12-prompt-overlay.minimized{z-index:3000!important}
.l12-prompt-overlay.mobile-safe-overlay{inset:var(--l12-viewport-top,0px) auto auto var(--l12-viewport-left,0px)!important;width:var(--l12-viewport-width,100vw)!important;height:var(--l12-viewport-height,100vh)!important;padding:8px!important;overflow:hidden}.l12-prompt-overlay.mobile-safe-overlay .prompt-panel,.l12-prompt-overlay.mobile-safe-overlay .waiting-panel{box-sizing:border-box;max-width:100%!important;max-height:100%;overflow:auto}.l12-prompt-overlay.mobile-safe-overlay .prompt-panel{padding:12px}.l12-prompt-overlay.mobile-safe-overlay .prompt-card-strip{position:relative;max-height:54vh;overflow-x:auto;overflow-y:hidden;overscroll-behavior-inline:contain;scroll-behavior:smooth;scrollbar-width:none;touch-action:pan-x}.l12-prompt-overlay.mobile-safe-overlay .prompt-card-strip::-webkit-scrollbar{display:none}.l12-prompt-overlay.mobile-safe-overlay.minimized{inset:auto calc(var(--l12-viewport-left,0px) + 8px) calc(var(--l12-viewport-top,0px) + 8px) auto!important;width:auto!important;height:auto!important;padding:0!important}
/* Natural landscape belongs to the browser. Rotated candidate/history rows
   belong to the single touch owner above; neither direction may be stolen by
   the old pan-x rule. Keep placement workspaces' drag behavior unchanged. */
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .prompt-choice-panel .prompt-card-strip:not(.placement-row):not(.all-placement-row)),
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .disaster-preparation-history > section > div){touch-action:auto!important}
:global(html[data-l12-mobile="true"][data-l12-viewport][data-l12-rotated="true"] .l12-prompt-overlay.mobile-safe-overlay .prompt-choice-panel .prompt-card-strip:not(.placement-row):not(.all-placement-row)),
:global(html[data-l12-mobile="true"][data-l12-viewport][data-l12-rotated="true"] .l12-prompt-overlay.mobile-safe-overlay .disaster-preparation-history > section > div){touch-action:none!important}
/* Only battle choice dialogs grow with the available logical canvas. Keep
   their text/options in proportion while the footer remains a real touch
   target after the optional 90-degree canvas transform. */
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .prompt-panel.prompt-choice-panel){
  --l12-dialog-copy:clamp(12px,calc(var(--l12-viewport-width)*.0165),13px);
  --l12-dialog-title:clamp(13px,calc(var(--l12-viewport-width)*.0195),15px);
  --l12-dialog-action-w:clamp(72px,calc(var(--l12-viewport-width)*.14),104px);
  --l12-dialog-card-w:clamp(110px,calc(var(--l12-mobile-dialog-width)*.30),160px);
  --l12-dialog-card-h:clamp(160px,calc(var(--l12-mobile-dialog-height)*.75),220px);
}
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .prompt-panel.prompt-choice-panel > header .prompt-minimize){left:auto!important;right:0!important}
:global(html[data-l12-mobile="true"][data-l12-viewport="landscape"] #l12-landscape-teleports .l12-prompt-overlay.mobile-safe-overlay:not(.minimized) .prompt-panel.prompt-choice-panel){
  height:min(calc(var(--l12-viewport-height) - 16px),calc(var(--l12-mobile-dialog-height)*1.2))!important;
  max-height:min(calc(var(--l12-viewport-height) - 16px),calc(var(--l12-mobile-dialog-height)*1.2))!important;
}
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .prompt-panel.prompt-choice-panel .prompt-card-candidate:not(.size-featured)){
  grid-template-columns:minmax(0,1fr)!important;justify-items:stretch!important;
}
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .prompt-panel.prompt-choice-panel .prompt-card-candidate:not(.size-featured) .l12-card-image){
  width:100%!important;height:100%!important;max-width:100%;max-height:100%;aspect-ratio:auto!important;
}
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .prompt-panel.prompt-choice-panel .prompt-card-candidate:not(.size-featured) .l12-card-image__img){object-fit:contain!important}
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .prompt-panel.prompt-choice-panel .prompt-card-candidate__name){width:100%!important;min-width:0}
/* Center short candidate groups without hiding the start of overflowing rows. */
.prompt-choices.prompt-card-strip{justify-content:safe center}
.prompt-choices.effect-option-list{display:grid;width:100%;grid-template-columns:repeat(auto-fit,minmax(min(100%,180px),1fr));grid-auto-rows:1fr;align-items:stretch;justify-content:center}
.prompt-choices.effect-option-list>button{box-sizing:border-box;width:100%;height:auto;min-height:82px!important;max-height:none;overflow:visible;text-align:center}
.prompt-choices.effect-option-list>button>span{display:block;overflow:visible;overflow-wrap:anywhere}
.prompt-choices.effect-option-list>button.decline-action{height:auto;min-height:82px!important;max-height:none}
.prompt-choices.uniform-text-option-list{display:grid;width:100%;max-width:520px;grid-template-columns:repeat(auto-fit,minmax(min(100%,150px),1fr));grid-auto-rows:1fr;align-items:stretch;justify-content:center;gap:8px;margin:12px auto;padding:2px 1px 8px;overflow:visible}
.prompt-choices.uniform-text-option-list>button,.prompt-choices.uniform-text-option-list>button.decline-action{box-sizing:border-box;width:100%;min-width:0!important;max-width:none;height:auto;min-height:82px!important;max-height:none;padding:10px 16px!important;overflow:visible;font-size:var(--l12-board-copy,13px)!important;line-height:1.45;text-align:center;white-space:normal;text-wrap:balance}
.prompt-choices.uniform-text-option-list>button>span{display:block;overflow:visible;overflow-wrap:anywhere}
.prompt-choices.effect-option-list>button.unavailable-choice{border-color:#4b504e;background:#202423;color:#858b88;cursor:not-allowed;opacity:.72}.prompt-choices.effect-option-list>button.unavailable-choice small{display:block;margin-top:5px;color:#a56f73;font-size:var(--l12-board-micro,9px)}
.prompt-panel .prompt-action-footer{display:flex;flex-wrap:wrap;align-items:center;justify-content:flex-end;gap:8px}
.prompt-action-footer>span{order:-1;flex:1 1 160px;min-width:0;overflow-wrap:anywhere}
.prompt-action-footer>button{box-sizing:border-box;width:132px;min-width:132px;max-width:132px;height:48px;min-height:48px;max-height:48px;flex:0 0 132px;padding:7px 10px;font-size:var(--l12-board-copy,13px);line-height:1.25;text-align:center;white-space:normal;overflow:hidden;text-wrap:balance}.prompt-action-footer>.prompt-footer-choice,.prompt-action-footer>.prompt-confirm-choice{box-sizing:border-box;width:132px;min-width:132px;max-width:132px;height:48px;min-height:48px;max-height:48px;padding:7px 10px;font-size:var(--l12-board-copy,13px);line-height:1.25;text-align:center}
.prompt-action-footer>.prompt-footer-choice.selected{border-color:#70d7df;background:#174e54;color:#fff}
@media(max-width:520px){.prompt-action-footer>span{flex-basis:100%}}
.l12-prompt-overlay.mobile-safe-overlay.minimized{inset:auto max(8px,calc(100vw - var(--l12-viewport-left,0px) - var(--l12-viewport-width,100vw) + 8px)) max(8px,calc(100vh - var(--l12-viewport-top,0px) - var(--l12-viewport-height,100vh) + 8px)) auto!important}
.l12-prompt-overlay.mobile-safe-overlay .prompt-card-strip[data-more-start="false"][data-more-end="true"]{box-shadow:inset -16px 0 14px -13px #7adce5}
.l12-prompt-overlay.mobile-safe-overlay .prompt-card-strip[data-more-start="true"][data-more-end="false"]{box-shadow:inset 16px 0 14px -13px #7adce5}
.l12-prompt-overlay.mobile-safe-overlay .prompt-card-strip[data-more-start="true"][data-more-end="true"]{box-shadow:inset 16px 0 14px -13px #7adce5,inset -16px 0 14px -13px #7adce5}
/* Keep the total, selection count and consequence above the card strip on short screens. */
.l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.defense-cost-sources){
  display:grid;
  grid-template-columns:auto 1fr;
  grid-auto-rows:max-content;
  gap:0 6px;
  align-items:center;
}
.l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.defense-cost-sources) > :is(.prompt-situation,.prompt-instruction){
  margin:0;
  padding:2px 4px;
  line-height:1.35;
}
.l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.defense-cost-sources) > .prompt-instruction{
  grid-area:1 / 2;
}
.l12-prompt-overlay.mobile-safe-overlay .prompt-task-context:has(.defense-cost-sources){
  grid-column:1 / -1;
  margin:0;
  gap:0 4px;
}
.l12-prompt-overlay.mobile-safe-overlay .prompt-task-context:has(.defense-cost-sources) > span{
  flex-basis:auto;
  padding:2px 4px;
}
.l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.defense-cost-sources) > .prompt-choices{
  grid-column:1 / -1;
  min-width:0;
}
.l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.defense-cost-sources) :deep(.prompt-card-candidate){
  --l12-contained-card-h:max(102px,min(var(--l12-dialog-card-h),calc(100cqh - 63px))) !important;
  grid-template-rows:minmax(0,1fr) 2.7em;
}
.response-layers{min-width:0;overflow-wrap:anywhere}
/* Leave room for the full battlefield position when a short response row has spare space. */
@media (max-height:520px){
  .l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.response-layers) .prompt-card-strip:not(:has(> :nth-child(4))){
    --l12-dialog-card-w:max(86px,calc((100% - 32px) / 5));
  }
}
.response-layers summary{cursor:pointer;padding:5px;color:#a4e4ef}
.l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.response-layers){gap:0}
.l12-prompt-overlay.mobile-safe-overlay .prompt-task-context:has(.response-layers) > .prompt-actor{padding:2px 4px}
.response-layers p{white-space:pre-line;margin:6px 0;line-height:1.5}
.l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.response-layers) > :is(.prompt-situation,.prompt-task-context,.prompt-choices){
  margin:0;
  padding:1px 3px;
  line-height:1.35;
}
.l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body:has(.response-layers) :deep(.prompt-card-candidate){
  --l12-contained-card-h:max(92px,min(var(--l12-dialog-card-h),calc(100cqh - 82px))) !important;
}
.defense-cost-sources{min-width:0;overflow-wrap:anywhere}
.defense-cost-sources summary{cursor:pointer;padding:7px 5px;color:#a4e4ef}
.defense-cost-sources summary:focus-visible{outline:2px solid currentColor}
.prompt-task-context{display:flex;flex-wrap:wrap;align-items:center;gap:5px 10px;margin:8px 3px 0;color:#e8e2cc;font-size:var(--l12-board-copy,13px);font-weight:800;line-height:1.4}.prompt-task-context>span{padding:2px 0}
.task-first:not(.details-open) .prompt-choice-body>:is(.prompt-situation,.selection-summary){display:none}
.task-first .prompt-choice-body>:is(.prompt-task-context,.prompt-instruction,.prompt-payment-state,.prompt-exit-consequence){order:-1}
.prompt-task-context .prompt-more{background:none;border:0;padding:0 2px;min-height:28px;cursor:pointer;color:#91dce0;font:inherit}
.prompt-task-context .prompt-more:hover,.prompt-task-context .prompt-more:focus-visible{text-decoration:underline}
.task-first .prompt-task-context .prompt-selection-range{flex-basis:auto}
.task-first .prompt-task-context{column-gap:6px}
.l12-prompt-overlay.mobile-safe-overlay .prompt-panel.compact-pass{--l12-mobile-dialog-height:166px}
.l12-prompt-overlay.mobile-safe-overlay .task-first .prompt-choice-body{gap:2px}
.l12-prompt-overlay.mobile-safe-overlay .task-first .prompt-choice-body>:is(.prompt-task-context,.prompt-instruction,.prompt-payment-state,.prompt-exit-consequence){margin:0;padding-block:1px;line-height:1.3;flex:none}
.prompt-choice-body>.prompt-instruction,.prompt-choice-body>.prompt-submit-consequence{border:0;background:transparent;padding-inline:0}.prompt-task-context .prompt-selection-range{min-width:0;flex:1 1 180px;color:#e8e2cc}.prompt-task-context[data-actor-state="self"] .prompt-actor{color:#79e4a3}.prompt-task-context[data-actor-state="opponent"] .prompt-actor{color:#ef9297}
.response-targets {
  flex: none;
  max-height: min(34%, 8em);
  box-sizing: border-box;
  padding: 5px 8px;
  overflow: auto;
  overscroll-behavior: contain;
  overflow-wrap: anywhere;
  scrollbar-width: thin;
  border-inline-start: 3px solid #7fd4ff;
  background: #11232c;
  color: #f4f8fa;
  font-size: max(13px, var(--l12-board-copy, 13px));
  line-height: 1.4;
}
.response-target-group {display:flex;flex-wrap:wrap;column-gap:8px}
.response-target-group + .response-target-group {border-top:1px solid #38535f;margin-top:4px;padding-top:4px}
.response-target-group strong {color:#8cddff}
.response-target-group > span {min-width:0;text-wrap:balance}
.dock-left .task-first .response-targets + .prompt-choice-body > .prompt-task-context {margin:2px 0;gap:4px}
.dock-left .task-first .response-targets + .prompt-choice-body .prompt-selection-range {flex:1 1 auto}
/* Keep the response name and its slot beside the thumbnail in short landscape dialogs. */
:global(html[data-l12-mobile="true"][data-l12-viewport="landscape"] .l12-prompt-overlay.mobile-safe-overlay .prompt-panel.prompt-choice-panel.task-first .response-targets + .prompt-choice-body .prompt-card-candidate:not(.size-featured)) {
  --l12-contained-card-h:clamp(76px, 60cqh, 110px);
  --l12-dialog-card-w:158px;
  grid-template-columns: 36% minmax(0,1fr) !important;
  grid-template-rows: 1fr auto auto;
  align-items:center;
}
:global(html[data-l12-mobile="true"][data-l12-viewport="landscape"] .task-first .response-targets + .prompt-choice-body .prompt-card-candidate .l12-card-image) {
  grid-row:1 / -1;
  object-fit:contain;
}
.prompt-information-panel{display:flex;flex-direction:column;overflow:hidden}
.prompt-information-panel>.prompt-choice-body{min-height:0;flex:1 1 auto;overflow-x:hidden;overflow-y:auto}
.prompt-choice-body>.prompt-situation,.prompt-choice-body>.prompt-choices{flex:0 0 auto}
/* Sorting cards have an intrinsic height. Keep their grid from shrinking over
   operation/direction text; the existing mobile choice body owns overflow. */
:global(html[data-l12-mobile="true"][data-l12-viewport] .l12-prompt-overlay.mobile-safe-overlay .prompt-choice-body > :is(.all-placement-workspace,.placement-workspace)){
  flex:0 0 auto;
  min-height:min-content;
}
.prompt-information-panel>.prompt-action-footer{flex:0 0 auto}
.prompt-actor,.prompt-selection-range{overflow-wrap:anywhere}
.prompt-choice-detail{display:flex;flex-direction:column;gap:3px;min-width:0;margin:7px 3px 10px;padding:8px 10px;background:#0a1b1e;color:#e9f2ed;font-size:var(--l12-board-copy,13px);line-height:1.4;overflow-wrap:anywhere}
.prompt-choice-detail strong{color:#fff}.prompt-choice-detail .unavailable-reason{color:#ffb7ba}
.prompt-choice-detail.placement-detail-reserved{box-sizing:border-box;height:88px;overflow:auto}.prompt-choice-detail.placement-detail-reserved.is-empty{visibility:hidden}
.prompt-minimized-bar{max-width:min(360px,calc(var(--l12-viewport-width,100vw) - var(--l12-viewport-left,0px) - 16px))}
.prompt-minimized-task{box-sizing:border-box;display:block;max-width:100%;max-height:4.5em;overflow:auto;padding:5px 8px;border:1px solid #598c8c;background:#10191b;color:#fff;font-size:var(--l12-board-copy,13px);line-height:1.35;white-space:normal;overflow-wrap:anywhere;box-shadow:0 12px 35px #000}
.l12-prompt-overlay.mobile-safe-overlay .prompt-minimize,.l12-prompt-overlay.mobile-safe-overlay .prompt-minimized-bar button{min-width:44px;min-height:44px}
:global(#l12-landscape-teleports .mobile-battle-dock__context) .l12-prompt-overlay.mobile-safe-overlay.minimized{max-height:min(100%,calc(var(--l12-viewport-height,100vh) - var(--l12-viewport-top,0px) - 8px))!important;overflow:auto!important}
:global(#l12-landscape-teleports .mobile-battle-dock__context) .l12-prompt-overlay.mobile-safe-overlay.minimized .prompt-minimized-bar{max-width:100%}
:global(#l12-landscape-teleports .mobile-battle-dock__context) .l12-prompt-overlay.mobile-safe-overlay.minimized .prompt-minimized-bar button{min-height:44px!important}
.trigger-resolution-preview{margin:8px 3px;padding:8px 10px;border:1px solid #a58a46;background:#211c0e;color:#f7ead0;font-size:var(--l12-board-copy,13px);line-height:1.45}
.trigger-resolution-preview ol{display:flex;flex-wrap:wrap;gap:4px 18px;margin:5px 0 0;padding-left:23px}
.trigger-resolution-preview li{max-width:100%;overflow-wrap:anywhere}
.prompt-action-footer>.order-final-preview{max-height:4.4em;overflow:auto;line-height:1.4;overflow-wrap:anywhere}
/* Release the fade layer after entry so the scaled board renders the text sharply. */
.l12-prompt-overlay.passive-waiting{animation-fill-mode:backwards;position:relative!important;inset:auto!important;display:block!important;box-sizing:border-box;width:100%!important;height:auto!important;min-width:0!important;min-height:0!important;max-width:100%!important;max-height:none!important;margin:0!important;padding:0!important;overflow:visible;background:transparent!important;backdrop-filter:none;pointer-events:none}
.l12-prompt-overlay.passive-waiting .waiting-panel{position:relative!important;inset:auto!important;display:block!important;box-sizing:border-box;width:100%!important;height:auto!important;min-width:0!important;min-height:0!important;max-width:100%!important;max-height:none!important;margin:0!important;padding:0!important;overflow:visible;border:0;background:transparent;box-shadow:none;pointer-events:none}
/* 桌面卡效面板覆盖记录，保留记录的原始滚动位置。3100 是浮动详情层。 */
.l12-prompt-overlay.dock-left {
  z-index:3101!important;
  right:auto;bottom:auto;padding:0;overflow:hidden;
  background:transparent!important;backdrop-filter:none!important;
  container-type:inline-size;
}
.dock-left>.prompt-panel.prompt-choice-panel {
  box-sizing:border-box;width:100%;height:100%;max-width:100%!important;max-height:100%!important;
  min-width:0;min-height:0;margin:0;padding:var(--dock-inset);overflow:hidden;
  background-color:#090c0d;
}
.dock-left .prompt-choice-body {
  min-width:0;overflow-wrap:anywhere;overscroll-behavior:contain;scrollbar-width:thin;
}
.dock-left .prompt-situation {text-wrap:pretty}
.dock-left .prompt-source-image {
  box-sizing:border-box;width:var(--dock-image-width);max-width:100%;margin:0 auto 10px;
  overflow:hidden;flex-shrink:0;
}
.dock-left .prompt-dock-options {min-width:0;flex:none}
.dock-left .task-first .response-targets + .prompt-choice-body :deep(.prompt-card-candidate) {
  display:grid;grid-template-columns:40px minmax(0,1fr);grid-template-rows:auto auto auto;
  width:100%;min-width:100%;flex-basis:100%;height:auto;min-height:72px;gap:3px;padding:4px;
}
.dock-left .task-first .response-targets + .prompt-choice-body :deep(.prompt-card-candidate .l12-card-image) {
  grid-row:1 / -1;width:40px;height:56px;object-fit:contain;
}
.dock-left .task-first .response-targets + .prompt-choice-body :deep(.prompt-card-candidate__name) {
  min-height:0;height:auto;line-height:1.3;
}
.dock-left .task-first .response-targets + .prompt-choice-body :deep(.prompt-card-candidate__state.empty) {display:none}
.dock-left .prompt-dock-options .prompt-choices:not(.prompt-card-strip) {
  display:grid;grid-template-columns:repeat(2,minmax(0,1fr));grid-auto-rows:1fr;
  gap:5px;width:100%;min-height:0;max-height:none;overflow:visible;margin:5px 0 0;padding:0;
}
.dock-left .prompt-panel .prompt-action-footer {
  flex:0 0 auto;min-height:0;gap:5px;padding-top:5px;
  display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,64px),1fr));
  align-items:stretch;max-height:none;overflow:visible;
}
.dock-left .prompt-panel .prompt-action-footer:not(:has(> button)) {display:none}
.dock-left .prompt-action-footer > span {grid-column:1/-1}
.dock-left .prompt-dock-options .prompt-choices:not(.prompt-card-strip) button,
.dock-left .prompt-panel .prompt-action-footer > button {
  box-sizing:border-box;width:100%;min-width:0!important;max-width:100%;
  height:auto;min-height:34px!important;max-height:none;padding:5px 4px!important;
  font-size:var(--l12-board-copy,13px);line-height:1.3;white-space:normal;overflow-wrap:anywhere;overflow:visible;
}
.prompt-dock-options .prompt-choices:empty {display:none}
.dock-left .prompt-dock-options .prompt-choices > :last-child:nth-child(odd):not(.response-target-row) {grid-column:1/-1}
.l12-prompt-overlay:not(.dock-left) .prompt-dock-options .prompt-choices {
  display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,110px),1fr));
  margin:6px auto 0;gap:6px;max-height:none;
}
.l12-prompt-overlay:not(.dock-left) .prompt-dock-options .prompt-choices button {
  height:auto;min-height:44px!important;padding:6px!important;line-height:1.25;overflow-wrap:anywhere;
}
.prompt-dock-tools {display:flex;flex:none;justify-content:flex-end;padding-top:5px}
.dock-left .prompt-dock-tools .prompt-minimize--footer {
  width:34px!important;min-width:34px!important;max-width:34px!important;
  height:34px!important;min-height:34px!important;max-height:34px!important;
}
/* Share the last line with a single action. Leave long labels room to wrap. */
@media (pointer:fine) {
  .dock-left .prompt-action-footer:has(>button:only-of-type) {padding-right:39px}
  .dock-left .prompt-action-footer:has(>button:only-of-type) + .prompt-dock-tools {
    margin-top:-34px;padding:0;pointer-events:none;
  }
  .dock-left .prompt-dock-tools button {pointer-events:auto}
}
@media (pointer:coarse) {
  .dock-left .prompt-panel .prompt-action-footer > button,
  .dock-left .prompt-dock-options .prompt-choices:not(.prompt-card-strip) button,
  .dock-left .prompt-dock-tools .prompt-minimize--footer {min-height:44px!important}
  .dock-left .prompt-dock-tools .prompt-minimize--footer {min-width:44px!important}
}
@container (max-width:210px) {
  .dock-left>.prompt-panel.prompt-choice-panel {--l12-board-copy:13px;--l12-effect-copy:13px}
  .dock-left .prompt-situation {margin:0;padding:6px;line-height:1.5}
  .dock-left .prompt-task-context {margin:4px 0}
  .dock-left .prompt-task-context {gap:4px}
  .dock-left .prompt-task-context>span {padding:2px 4px}
  .dock-left .prompt-source-image {margin-bottom:6px}
}

.l12-prompt-overlay:has(.opening-presentation) { background:transparent!important; backdrop-filter:none!important }
.opening-presentation:not(.settled,.skipped) { overflow:visible; clip-path:inset(-22px) }
.opening-presentation:not(.settled,.skipped) .opening-action { animation:opening-caption calc(var(--opening-duration) * var(--l12-animation-scale,1)) linear both }
@keyframes opening-caption { 0%,79% {opacity:0} 85%,100% {opacity:1} }
.opening-presentation .opening-action { background:linear-gradient(90deg,transparent,#091624ed 15% 85%,transparent); padding:8px 22px }
.opening-presentation .opening-action button:first-child { background:linear-gradient(105deg,#c29151,#ffe5ab,#d2aa68); color:#271b0c; border-color:#e8cc8e }
.opening-presentation .opening-dice-row { background:radial-gradient(ellipse,#071320e3 26%,transparent 72%) }
.opening-presentation:is(.settled,.skipped) .opening-dice-row { top:34%; width:min(400px,72%); gap:15px }
.opening-presentation:is(.settled,.skipped) .opening-die b { font-size:clamp(48px,11vh,116px) }
.opening-presentation .initiative-skip { border-color:#caad77; color:#ffe7b8; background:#111b27cc }
@media(max-height:500px) {
 .opening-presentation:is(.settled,.skipped) .opening-dice-row { top:24% }
 .opening-presentation .opening-action { padding-block:2px }
}
</style>
